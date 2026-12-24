using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Kleine Schilder an den Städten der Regionsansicht: Name, Level und ein Balken aus Kupfer, sobald Strom ankommt.
/// Orange steht nur dort, wo eine angeschlossene Stadt etwas vermisst. Städte ohne Kabel bleiben blass.
/// </summary>
public partial class RegionPlates : Control
{
    public required RegionView Region;
    public required Main Main;

    static readonly Color Border = new("5d6a75"), Copper = new("c47c50"), Groove = new("14181d");
    const int NameSize = 18, TextSize = 16, Gap = 10;
    const float Pad = 9, NameLine = 23, TextLine = 20, BarLine = 9;

    /// <summary>Wohin das Schild von der Stadt aus zeigt. Bleibt so lange es geht, damit beim Zoomen nichts springt.</summary>
    readonly Dictionary<City, int> _side = new();
    readonly List<(City city, Rect2 rect, Vector2 foot)> _plates = new();
    static readonly Vector2[] Sides = [new(0, -1), new(0, 1), new(1, 0), new(-1, 0), new(1, -1), new(-1, -1), new(1, 1), new(-1, 1)];

    public RegionPlates() => MouseFilter = MouseFilterEnum.Ignore;

    float Unit => Settings.UiScale / 100f;

    public City? At(Vector2 screen)
    {
        foreach (var p in _plates) if (p.rect.Grow(2).HasPoint(screen / Unit)) return p.city;
        return null;
    }

    /// <summary>Platz eines Schilds auf dem Schirm, für Prüfläufe.</summary>
    internal Rect2? RectOf(City c)
    {
        foreach (var p in _plates) if (p.city == c) return new Rect2(p.rect.Position * Unit, p.rect.Size * Unit);
        return null;
    }
    internal int Count => _plates.Count;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) { _plates.Clear(); return; }
        Scale = Vector2.One * Unit;
        Place();
        QueueRedraw();
    }

    static string LevelOf(City c) => $"Level {c.Level} von {c.MaxLevel}";
    static string? Trouble(City c) => c.Connected ? Hud.Problem(c) : null;

    static Vector2 SizeOf(City c)
    {
        float Wide(string text, Font font, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        float w = Math.Max(Wide(c.Name, UiTheme.SemiBold, NameSize), Wide(LevelOf(c), UiTheme.Medium, TextSize));
        float h = NameLine + TextLine + (c.Connected ? BarLine : 0);
        if (Trouble(c) is { } t) { w = Math.Max(w, Wide(t, UiTheme.SemiBold, TextSize)); h += TextLine; }
        return new Vector2(Mathf.Ceil(w) + 2 * Pad, h + 11);
    }

    void Place()
    {
        _plates.Clear();
        var toScreen = Main.ToScreen;
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size / Unit);
        var panels = new List<Rect2>(Main.HudPanels);
        var figure = toScreen * Region.World.PositionOf(Main.Sim.Player) / Unit;
        panels.Add(new Rect2(figure - new Vector2(16, 44), new Vector2(32, 48))); // sich selbst soll man auch sehen
        var towns = new List<Rect2>();
        foreach (var c in Main.Sim.Cities) { var r = toScreen * RegionView.RectOf(c); towns.Add(new Rect2(r.Position / Unit, r.Size / Unit)); }
        for (int i = 0; i < towns.Count; i++)
        {
            var c = Main.Sim.Cities[i];
            var town = towns[i];
            if (!screen.Intersects(town)) continue;
            var size = SizeOf(c);
            int kept = _side.GetValueOrDefault(c, 0), best = kept;
            float least = float.MaxValue;
            for (int k = 0; k < Sides.Length; k++)
            {
                int side = (kept + k) % Sides.Length;
                var rect = Beside(town, size, side);
                float cost = rect.Area - rect.Intersection(screen).Area;
                foreach (var p in _plates) cost += 3 * p.rect.Grow(4).Intersection(rect).Area;
                foreach (var p in panels) cost += 3 * p.Intersection(rect).Area;
                for (int j = 0; j < towns.Count; j++) if (j != i) cost += towns[j].Intersection(rect).Area;
                if (cost < least - 1) (least, best) = (cost, side);
                if (cost <= 0) break;
            }
            _side[c] = best;
            var at = Beside(town, size, best);
            _plates.Add((c, new Rect2(at.Position.Round(), size), town.GetCenter() + Sides[best] * town.Size / 2));
        }
    }

    static Rect2 Beside(Rect2 town, Vector2 size, int side)
    {
        var d = Sides[side];
        return new Rect2(town.GetCenter() + d * (town.Size / 2 + size / 2 + new Vector2(Gap, Gap)) - size / 2, size);
    }

    public override void _Draw()
    {
        var pointed = Main.Pointed as City;
        foreach (var (c, rect, foot) in _plates)
        {
            bool off = !c.Connected, bright = c == pointed || c == Main.Detail;
            var ink = off && !bright ? 0.72f : 1f;
            var line = bright ? UiTheme.Text : Border;
            // Kurzer Strich zur Stadt
            DrawLine(foot, foot.Clamp(rect.Position, rect.End), new Color(line, ink), 2);
            DrawRect(rect, new Color(UiTheme.Surface, off && !bright ? 0.66f : 0.94f));
            DrawRect(rect.Grow(-1), new Color(line, ink * (off && !bright ? 0.7f : 1)), false, 2);
            float x = rect.Position.X + Pad, y = rect.Position.Y + 5;
            void Write(string text, Font font, int size, Color color, float height)
            {
                DrawString(font, new Vector2(x, y + height - 6), text, HorizontalAlignment.Left, -1, size, new Color(color, ink));
                y += height;
            }
            Write(c.Name, UiTheme.SemiBold, NameSize, UiTheme.Text, NameLine);
            Write(LevelOf(c), UiTheme.Medium, TextSize, UiTheme.Muted, TextLine);
            if (!off)
            {
                var bar = new Rect2(x, y + 1, rect.Size.X - 2 * Pad, 6);
                DrawRect(bar, Groove);
                float most = Math.Max(1, c.DemandKw);
                DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(c.SuppliedKw / most, 0, 1), bar.Size.Y)), Copper);
                y += BarLine;
            }
            if (Trouble(c) is { } t) Write(t, UiTheme.SemiBold, TextSize, Chart.Warning, TextLine);
        }
    }
}
