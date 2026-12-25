using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Eine Stadt oder ein Ort auf der Karte als Balken: der Strombedarf am Tag, ganz lang heißt fertig gebaut. An jeder Kerbe beginnt ein Level.
/// Kupfer leuchtet, der helle Strich ist die Stadt, wie sie jetzt dasteht. Blasses Kupfer dahinter ist Strom, der für sie noch frei ist:
/// So weit wächst sie. Bleibt vor dem Strich etwas leer, ist es dort dunkel.
/// </summary>
public sealed partial class LevelBar : Control
{
    /// <summary>Alles als Anteil der fertigen Stadt. Damit wandert nichts mit der Tageszeit.</summary>
    /// <param name="First">so viel braucht sie schon, bevor sie wächst</param>
    public readonly record struct Reading(float Lit, float Here, float Free, int Parts, bool Built, float First = 0)
    {
        /// <summary>Dort beginnt ein Level.</summary>
        public float Start(int level) => level <= 1 ? 0 : First + (1 - First) * (level - 1) / Parts;

        public static Reading Of(City c)
        {
            float all = c.GoalKw, here = c.DayKw / all;
            return new(c.Lit ? here : Math.Min(here, c.SuppliedKw * 100f / c.LoadPercent / all), here, c.GrowsToKw / all, c.MaxLevel - 1, c.Built);
        }

        /// <summary>Region, Land oder Kontinent auf der Karte. Selbst gebaute versorgen sich selbst, bei den anderen leuchtet auch, was Konkurrenten liefern.</summary>
        public static Reading Of(Place p)
        {
            float first = p.Site.GoalMw > 0 ? (float)p.Site.StartMw / p.Site.GoalMw : 0, here = first + (1 - first) * p.Size / Place.Full;
            float others = p.Own ? 1 : p.RivalPermille / 1000f, mine = p.DemandMw > 0 ? Math.Min(1, (float)p.SuppliedMw / p.DemandMw) : p.Connected ? 1 : 0;
            return new(here * (others + (1 - others) * mine), here, 0, Place.MaxLevel - 1, p.Built, first);
        }
    }

    public static readonly Color Copper = new("c47c50"), Pale = new("5c4235"), Groove = new("14181d"), Edge = new("414c56");

    /// <summary>Die Level stehen unter den Kerben.</summary>
    public bool Numbers;
    Reading _now;

    public LevelBar() => MouseFilter = MouseFilterEnum.Ignore;
    public void Set(City c) => Set(Reading.Of(c));
    public void Set(Reading r) { if (r == _now) return; _now = r; QueueRedraw(); }

    const int NumberSize = 15;
    const float NumberLine = 19;

    public override void _Draw()
    {
        if (_now.Parts == 0) return;
        var r = new Rect2(0, 0, Size.X, Size.Y - (Numbers ? NumberLine : 0));
        Paint(this, r, _now, notch: 3, mark: 4, UiTheme.Surface);
        if (!Numbers) return;
        int level = 1; while (level <= _now.Parts && _now.Here >= _now.Start(level + 1) - 1e-5f) level++;
        for (int l = 1; l <= _now.Parts + 1; l++)
        {
            string text = $"{l}";
            float wide = UiTheme.SemiBold.GetStringSize(text, HorizontalAlignment.Left, -1, NumberSize).X, x = r.Size.X * _now.Start(l);
            DrawString(UiTheme.SemiBold, new Vector2(Math.Clamp(x - wide / 2, 0, r.Size.X - wide), Size.Y - 3), text, HorizontalAlignment.Left, -1, NumberSize, l == level ? UiTheme.Text : UiTheme.Muted);
        }
    }

    /// <summary>Zeichnet den Balken irgendwohin, auch klein auf die Schilder der Regionsansicht.</summary>
    /// <param name="notch">so breit ist eine Kerbe</param>
    /// <param name="mark">so breit ist der helle Strich, 0 lässt ihn weg</param>
    /// <param name="behind">Farbe dahinter, sie scheint durch die Kerben</param>
    /// <param name="ink">kleiner als 1: verblasst</param>
    public static void Paint(CanvasItem on, Rect2 r, Reading now, float notch, float mark, Color behind, float ink = 1)
    {
        float over = mark > 0 ? 3 : 0, rim = mark > 0 ? 4 : 0; // der Strich steht etwas über, das Kupfer liegt in einer Rinne
        var groove = new Rect2(r.Position.X, r.Position.Y + over, r.Size.X, r.Size.Y - 2 * over);
        on.DrawRect(groove, new Color(Groove, ink));
        if (mark > 0) on.DrawRect(new Rect2(groove.Position.X, groove.End.Y - 2, groove.Size.X, 2), Edge);
        float At(float part) => groove.Position.X + groove.Size.X * part;
        void Fill(float from, float to, Color color)
        {
            float a = Math.Max(At(from), groove.Position.X + rim), b = Math.Min(At(to), groove.End.X - rim);
            if (b > a) on.DrawRect(new Rect2(a, groove.Position.Y + rim, b - a, groove.Size.Y - 2 * rim - (rim > 0 ? 1 : 0)), new Color(color, ink));
        }
        Fill(0, now.Lit, Copper);
        if (now.Lit >= now.Here) Fill(now.Here, now.Free, Pale);
        for (int l = 2; l <= now.Parts; l++) on.DrawRect(new Rect2(Mathf.Round(At(now.Start(l)) - notch / 2), groove.Position.Y, notch, groove.Size.Y), new Color(behind, ink));
        if (mark > 0 && !(now.Built && now.Lit >= now.Here)) on.DrawRect(new Rect2(Math.Clamp(At(now.Here) - mark / 2, r.Position.X, r.End.X - mark), r.Position.Y, mark, r.Size.Y), UiTheme.Text);
    }
}
