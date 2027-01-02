using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Aufträge und Baupläne auf der Karte.
public partial class WorldView
{
    static readonly Color Ghost = new(1, 1, 1, 0.35f), Fitting = new(1, 1, 1, 0.65f), InTheWay = new(1, 0.35f, 0.28f, 0.75f);

    PlanArt? _orderArt;
    int _orderVersion = -1;
    World? _orderWorld;

    /// <summary>Geplantes als blasse Vorschau, nur was im Bild ist.</summary>
    void DrawOrders()
    {
        if (Sim.Orders.Count == 0) return;
        if (_orderVersion != Sim.OrderVersion || _orderWorld != Sim)
        {
            (_orderVersion, _orderWorld) = (Sim.OrderVersion, Sim);
            _orderArt = new PlanArt(Sim.Orders.Where(o => o.Type == OrderType.Build).Select(o => new BlueprintPart(o.Kind, o.X, o.Y, o.Dir)));
        }
        var (x0, y0, x1, y1) = InView();
        bool Seen(int x, int y) => x >= x0 - 3 && y >= y0 - 3 && x <= x1 && y <= y1;
        bool Towers(BlueprintPart p) => p.Kind is EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.SunTower or EntityKind.Column or EntityKind.Coker && p.X >= x0 - 3 && p.Y >= y0 - 3 && p.X <= x1 + 1 && p.Y <= y1 + 6; // ragt von unten ins Bild
        _orderArt!.Draw(this, Sim, 0, 0, p => Seen(p.X, p.Y) || Towers(p) ? Ghost : null);
        foreach (var o in Sim.Orders)
            if (o.Type == OrderType.Build && Seen(o.X, o.Y) && (o.Site == 0 || o.Size > 1 && !World.IsArea(o.Kind))) // an jedem Band eines Bauplans und jedem Modul einer Fläche wäre es ein Gitter
                DrawRect(new Rect2(o.X * TileW + 2, o.Y * TileH + 2, o.Size * TileW - 4, o.Size * TileH - 4), new Color(0.55f, 0.8f, 1, 0.45f), false, 2);
    }

    // ---- Bauplan in der Hand ----

    /// <summary>Was an dieser Stelle aus jedem Teil würde. Neu gerechnet nur, wenn sich etwas geändert haben kann.</summary>
    readonly Dictionary<BlueprintPart, PartFit> _fits = new();
    (Blueprint? plan, Vector2I at, int orders, long second, World? world) _fitsFor;
    PlanArt? _heldArt;
    long _heldCost;

    internal bool HeldInSight => Main.HeldTurned is { } b && Sim.InSight(Main.HeldCorner.X + b.Width / 2.0, Main.HeldCorner.Y + b.Height / 2.0);

    void CheckHeld(Blueprint plan, Vector2I at)
    {
        var now = (plan, at, Sim.OrderVersion, Sim.Tick / 5, Sim);
        if (_fitsFor == now) return;
        if (_fitsFor.plan != plan) _heldArt = new PlanArt(plan.Parts);
        _fitsFor = now;
        _fits.Clear();
        var fits = Sim.FitsOf(plan, at.X, at.Y); for (int i = 0; i < fits.Length; i++) _fits[plan.Parts[i]] = fits[i];
        _heldCost = Sim.CostOf(plan, fits);
    }

    void DrawHeldBlueprint()
    {
        if (Main.HeldTurned is not { } plan) return;
        var at = Main.HeldCorner;
        CheckHeld(plan, at);
        bool near = HeldInSight;
        _heldArt!.Draw(this, Sim, at.X, at.Y, p => _fits[p] switch { PartFit.There => null, PartFit.Free when near => Fitting, _ => InTheWay });
        var r = new Rect2(at.X * TileW, at.Y * TileH, plan.Width * TileW, plan.Height * TileH);
        DrawRect(r.Grow(3), new Color(0.75f, 0.85f, 0.95f, 0.6f), false, 3);

        if (_fits.Values.All(f => f == PartFit.There)) return;
        int blocked = _fits.Values.Count(f => f == PartFit.Blocked), mines = _fits.Count(f => f.Key.Kind == EntityKind.Miner && f.Value == PartFit.Blocked);
        string text = !near ? T("zu weit weg") : Catalog.PriceOf(_fits.Where(f => f.Value == PartFit.Free).Select(f => f.Key.Kind).ToList(), _heldCost);
        if (near && blocked > 0) text += blocked == mines ? T($", {mines} {(mines == 1 ? T("Mine passt") : T("Minen passen"))} hier nicht") : T($", {blocked} {(blocked == 1 ? T("Teil passt") : T("Teile passen"))} hier nicht");
        // Unter dem Rahmen, bei großen Bauplänen am unteren Rand des Bildes über der Leiste
        var view = GetCanvasTransform().AffineInverse() * GetViewportRect();
        int size = Mathf.RoundToInt(20 / GetCanvasTransform().Scale.X);
        var line = new Vector2(Mathf.Max(r.Position.X, view.Position.X + size) + size * 0.4f, Mathf.Min(r.End.Y + size * 1.6f, view.End.Y - 200 * Settings.UiScale / 100f / GetCanvasTransform().Scale.X));
        DrawRect(new Rect2(line - new Vector2(size * 0.4f, size * 1.1f), new Vector2(UiTheme.SemiBold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + size * 0.8f, size * 1.5f)), new Color(UiTheme.Surface, 0.92f));
        _texts.Add(text, line, size, UiTheme.Text);
    }

    // ---- Bereich umranden ----

    void DrawMarking()
    {
        var m = Main.Marked;
        var seen = new HashSet<Entity>();
        for (int y = m.Position.Y; y < m.End.Y; y++)
            for (int x = m.Position.X; x < m.End.X; x++)
                foreach (var e in new[] { Sim.At(x, y), Sim.CableAt(x, y), Sim.PipeAt(x, y) })
                    if (e is { Kind: not EntityKind.City } && seen.Add(e)) DrawRect(e.Size == 1 ? new Rect2(e.X * TileW, e.Y * TileH, TileW, TileH) : BoxOf(e.Kind, e.X, e.Y), new Color(0.75f, 0.85f, 0.95f, 0.22f));
        var r = new Rect2(m.Position.X * TileW, m.Position.Y * TileH, m.Size.X * TileW, m.Size.Y * TileH);
        DrawRect(r, new Color(0.75f, 0.85f, 0.95f, 0.07f));
        DrawRect(r, new Color(0.75f, 0.85f, 0.95f, 0.9f), false, 3);
    }
}
