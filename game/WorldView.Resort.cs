using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die reine Luft um einen Kurort: Zeigt man auf ihn oder hält man ein Kraftwerk mit Schornstein in der Hand, sieht man, wie weit sie reicht
// und welche Schornsteine zu nah stehen. Den Abstand selbst kennt nur sim/Cities/CleanAir.cs.
public partial class WorldView
{
    CleanAirView _air = null!;
    /// <summary>Nur für Prüfläufe: die Zonen und die zu nahen Kraftwerke, die gerade zu sehen sind.</summary>
    internal IReadOnlyList<CleanZone> ZonesShown => _air.Zones;
    internal IReadOnlyList<(EntityKind Kind, int X, int Y, Dir Dir)> TooNearShown => _air.Near.Shown;

    void BeginAir() { _air = new CleanAirView(this); AddChild(_air); }

    /// <summary>Kraftwerke mit Schornstein in der Hand, einzeln oder in einem Bauplan.</summary>
    IEnumerable<(EntityKind Kind, int X, int Y, Dir Dir)> HeldChimneys()
    {
        if (Main.IsFar || Main.HudCovers(Main.MouseScreen)) yield break;
        if (Main.KindOf(Main.Tool) is { } k) { if (CleanAir.HasChimney(k)) yield return (k, Main.Spot.X, Main.Spot.Y, Main.BuildDir); }
        else if (Main.Tool == Tool.Blueprint && Main.HeldTurned is { } plan)
            foreach (var p in plan.Parts) if (CleanAir.HasChimney(p.Kind)) yield return (p.Kind, p.X + Main.HeldCorner.X, p.Y + Main.HeldCorner.Y, p.Dir);
    }

    /// <summary>Hält man etwas mit Schornstein? Von Weitem sieht man dann die Zonen, aber noch kein Kraftwerk an der Maus.</summary>
    bool HoldsChimney => Main.KindOf(Main.Tool) is { } k ? CleanAir.HasChimney(k) : Main.Tool == Tool.Blueprint && Main.HeldTurned is { } plan && plan.Parts.Any(p => CleanAir.HasChimney(p.Kind));

    /// <summary>Der Kurort, dem das, was ein Klick jetzt baut, zu nahe käme. Was gar nicht passt, stört auch niemanden.</summary>
    City? TooNearTo()
    {
        if (!HoldsChimney || Main.IsFar || Main.KindOf(Main.Tool) == null && !HeldInSight) return null;
        var fits = HeldChimneys().Where(h => Main.KindOf(Main.Tool) != null ? Sim.FitsPlan(h.Kind, h.X, h.Y) : Sim.FitOf(new BlueprintPart(h.Kind, h.X, h.Y, h.Dir), 0, 0) == PartFit.Free).ToList();
        return fits.Count == 0 ? null : Sim.Cities.FirstOrDefault(c => !c.Built && fits.Exists(h => c.IsNear(h.X, h.Y, World.SizeOf(h.Kind))));
    }

    /// <summary>Eine Zeile an der Maus. Bauen darf man dort trotzdem.</summary>
    internal string AirTip => TooNearTo() is { } c ? T($"\nzu nah am {c.Name}, er wächst so nicht weiter") : "";

    void ShowAir()
    {
        if (Main.Traveling || Main.OnMap) { _air.Show([], []); return; }
        bool holds = HoldsChimney && (Main.IsFar || !Main.HudCovers(Main.MouseScreen)); var held = HeldChimneys();
        var at = (Main.Tool == Tool.None || Main.IsFar) && !Main.HudCovers(Main.MouseScreen) ? Main.Pointed : null;
        // Eine fertig gebaute Stadt wächst nicht mehr, dann stört sie auch kein Rauch
        var cities = Sim.Cities.Where(c => !c.Built && c.CleanZone != null && (holds || at == c || Main.Detail == c)).ToList();
        if (cities.Count == 0) { _air.Show([], []); return; }
        var chimneys = Sim.Plants.Select(p => (p.Kind, p.X, p.Y, p.Dir)).Concat(Sim.Burners.Where(b => CleanAir.HasChimney(b.Kind)).Select(b => (b.Kind, b.X, b.Y, b.Dir)))
            .Concat(Sim.Orders.Where(o => o.Type == OrderType.Build && CleanAir.HasChimney(o.Kind)).Select(o => (o.Kind, o.X, o.Y, o.Dir))).Concat(held);
        _air.Show([.. cities.Select(c => c.CleanZone!.Value)], [.. chimneys.Where(p => cities.Exists(c => c.IsNear(p.X, p.Y, World.SizeOf(p.Kind))))]);
    }

    /// <summary>Malt die Umrisse der Kraftwerke auf den Knoten, der daraus eine Kante macht.</summary>
    void PaintChimneys(CanvasItem on, IReadOnlyList<(EntityKind Kind, int X, int Y, Dir Dir)> all)
    {
        _on = on;
        foreach (var p in all) DrawBuilding(p.Kind, p.X, p.Y, p.Dir, null, 1);
        _on = null;
    }

    /// <summary>Liegt über der Fabrik und über der Region, denn beide sind deckungsgleich.</summary>
    partial class CleanAirView : Node2D
    {
        static readonly Color Air = new("cfe6e4");
        readonly WorldView _view;
        internal readonly Silhouettes Near;
        internal CleanZone[] Zones = [];

        internal CleanAirView(WorldView view)
        {
            (_view, ZIndex, Visible) = (view, 1, false);
            AddChild(Near = new Silhouettes(view));
        }

        internal void Show(CleanZone[] zones, (EntityKind, int, int, Dir)[] near)
        {
            Visible = zones.Length > 0;
            Near.Show(near);
            Zones = zones;
            if (Visible) QueueRedraw();
        }

        public override void _Draw()
        {
            float dot = 1 / GetCanvasTransform().Scale.X; // ein Punkt auf dem Schirm
            var light = _view._daylight.Bright;
            foreach (var z in Zones)
            {
                int x0 = Math.Max(0, z.X), y0 = Math.Max(0, z.Y), x1 = Math.Min(_view.Sim.Width, z.Right), y1 = Math.Min(_view.Sim.Height, z.Bottom);
                Vector2 a = new(x0 * TileW, y0 * TileH), b = new(x1 * TileW, y1 * TileH);
                DrawRect(new Rect2(a, b - a), new Color(Air * light, 0.05f));
                // Am Rand dichter, nach innen verläuft es: So sieht man, auf welcher Seite die reine Luft liegt
                float deep = Mathf.Clamp(40 * dot, 1.5f * TileH, (b.Y - a.Y) / 4);
                Vector2 ia = a + Vector2.One * deep, ib = b - Vector2.One * deep;
                Color edge = new(Air * light, 0.30f), none = new(Air * light, 0);
                void Side(Vector2 p, Vector2 q, Vector2 iq, Vector2 ip) => DrawPolygon([p, q, iq, ip], [edge, edge, none, none]);
                if (z.Y >= 0) Side(a, new(b.X, a.Y), new(ib.X, ia.Y), ia);
                if (z.Right <= _view.Sim.Width) Side(new(b.X, a.Y), b, ib, new(ib.X, ia.Y));
                if (z.Bottom <= _view.Sim.Height) Side(b, new(a.X, b.Y), new(ia.X, ib.Y), ib);
                if (z.X >= 0) Side(new(a.X, b.Y), a, ia, new(ia.X, ib.Y));
                DrawRect(new Rect2(a, b - a), new Color(Air * light, 0.65f), false, Mathf.Max(2, 2 * dot));
            }
        }
    }

    /// <summary>Nur die Außenkante der Kraftwerke, die Mitte bleibt, wie sie ist. Derselbe Strich wie beim Draufzeigen auf ein Band, nur in der Farbe der Glut.</summary>
    partial class Silhouettes : CanvasGroup
    {
        readonly ShaderMaterial _rim = new() { Shader = GD.Load<Shader>("res://game/pixel/kontur.gdshader") };
        readonly Node2D _shape = new() { TextureFilter = TextureFilterEnum.Linear };
        internal (EntityKind Kind, int X, int Y, Dir Dir)[] Shown = [];

        internal Silhouettes(WorldView view)
        {
            Material = _rim; (FitMargin, ClearMargin) = (12, 12);
            _shape.Material = Atlas.PixelMaterial();
            _shape.Draw += () => view.PaintChimneys(_shape, Shown);
            AddChild(_shape);
        }

        internal void Show((EntityKind, int, int, Dir)[] all)
        {
            Shown = all; Visible = all.Length > 0;
            if (!Visible) return;
            _rim.SetShaderParameter("farbe", Chart.Warning);
            float pixel = Atlas.Scale * (GetViewport().GetScreenTransform() * GetCanvasTransform()).Scale.X;
            _rim.SetShaderParameter("breite", Vector2.One * Mathf.Max(2, Mathf.Round(1.5f * pixel)));
            _shape.QueueRedraw();
        }
    }
}
