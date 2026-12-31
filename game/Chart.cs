using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

public enum Swatch { Fill, Line, Frame, None }

/// <summary>
/// Ein Graph über der Zeit: gestapelte Flächen, Säulen und Linien. Gezeichnet wird in halber Größe in ein Bild,
/// ein Bildpixel sind 2 x 2 Einheiten wie in der Welt. Beschriftung und Kasten am Mauszeiger liegen darüber.
/// </summary>
public partial class Chart : Control
{
    /// <summary>Ein Wert je Abschnitt aus Times.</summary>
    /// <param name="From">Vorher gibt es die Kurve noch nicht</param>
    public sealed record Curve(string Name, Color Color, double[] Values, float Strength = 1, int From = 0);
    public readonly record struct TipLine(string Name, string Value, Color Color, Swatch Kind);

    public string Title = "", Unit = "";
    /// <summary>Teiler für die Zahlen an der Skala, 1000 macht aus kW MW.</summary>
    public double UnitSize = 1;
    /// <summary>Beginn und Ende jedes Abschnitts in Spielsekunden.</summary>
    public (long from, long to)[] Times = [];
    public long Start, End;
    public List<Curve> Areas = [], Bars = [], Lines = [];
    /// <summary>Hier fehlte Strom.</summary>
    public bool[] Marks = [];
    public List<(long at, string text)> Ticks = [];
    /// <summary>Namen rechts neben den Enden der Kurven, sonst oben als Legende.</summary>
    public bool NamesAtEnd = true;
    /// <summary>Inhalt des Kastens für einen Abschnitt.</summary>
    public Func<int, (string title, List<TipLine> lines, string? warning)>? Tip;

    public static readonly Color Ground = new("1a1f25"), Warning = new("ec9152");
    static readonly Color Grid = new("2c343c"), Zero = new("4a555f"), Edge = new("14181d"), TipEdge = new("5d6a75");
    const int FontSize = 18;

    byte[] _pixels = [];
    int _w, _h;
    double _top = 1;
    ImageTexture? _picture;
    float? _mouse;

    public Chart()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        ClipContents = false;
        MouseExited += () => { _mouse = null; QueueRedraw(); };
        Resized += Update;
    }

    public override void _GuiInput(InputEvent ev) { if (ev is InputEventMouseMotion m) { _mouse = m.Position.X; QueueRedraw(); } }

    Rect2 Plot
    {
        get
        {
            float left = 92, right = NamesAtEnd ? 214 : 28, top = Title != "" ? 46 : 22, bottom = 38;
            return new(left, top, Math.Max(20, Size.X - left - right), Math.Max(20, Size.Y - top - bottom));
        }
    }

    /// <summary>Nach jeder Änderung der Daten aufrufen.</summary>
    public void Update()
    {
        var plot = Plot;
        (_w, _h) = ((int)plot.Size.X / 2, (int)plot.Size.Y / 2);
        double most = 0;
        for (int i = 0; i < Times.Length; i++)
        {
            most = Math.Max(most, Math.Max(Areas.Sum(a => a.Values[i]), Bars.Sum(b => b.Values[i])));
            foreach (var l in Lines) most = Math.Max(most, l.Values[i]);
        }
        (_top, _step) = Scale(most);
        Paint();
        QueueRedraw();
    }
    double _step = 1;

    /// <summary>Runde Skala mit drei bis fünf Linien. Sie springt nur in Stufen und zittert deshalb nicht.</summary>
    static new (double top, double step) Scale(double most)
    {
        if (most <= 0) return (1, 1);
        double unit = Math.Pow(10, Math.Floor(Math.Log10(most)) - 1);
        foreach (double f in new[] { 1, 2, 2.5, 5, 10, 20, 25, 50, 100 })
        {
            double step = f * unit, n = Math.Ceiling(most / step - 1e-9);
            if (n <= 5) return (step * n, step);
        }
        return (most, most);
    }

    // ---- Bild ----

    void Paint()
    {
        _pixels = new byte[_w * _h * 4];
        Fill(0, 0, _w, _h, Ground);
        for (double v = _step; v <= _top * 1.0001; v += _step) Fill(0, Row(v), _w, 1, Grid);
        if (Times.Length > 0 && End > Start)
        {
            var at = new double[_w]; // Stelle in den Abschnitten, dazwischen wird verbunden
            var cell = new int[_w];
            for (int x = 0, i = 0; x < _w; x++)
            {
                double t = Start + (x + 0.5) * (End - Start) / _w;
                while (i < Times.Length - 1 && Times[i].to <= t) i++;
                cell[x] = i;
                double middle = (Times[i].from + Times[i].to) / 2.0;
                int next = t < middle ? i - 1 : i + 1;
                if (next < 0 || next >= Times.Length) { at[x] = i; continue; }
                double other = (Times[next].from + Times[next].to) / 2.0;
                at[x] = i + (next - i) * (t - middle) / (other - middle);
            }
            double Read(double[] v, double p) { int i = Math.Clamp((int)p, 0, v.Length - 1), j = Math.Min(i + 1, v.Length - 1); return v[i] + (v[j] - v[i]) * (p - i); }

            var below = new double[Times.Length];
            foreach (var a in Areas)
            {
                var above = below.Zip(a.Values, (u, v) => u + v).ToArray();
                for (int x = 0; x < _w; x++)
                {
                    double lo = Read(below, at[x]), hi = Read(above, at[x]);
                    if (hi > lo) Fill(x, Row(hi), 1, Row(lo) - Row(hi) + (lo > 0 ? 0 : 1), Ground.Lerp(a.Color, a.Strength));
                }
                below = above;
            }
            below = new double[Times.Length];
            foreach (var b in Bars)
                for (int i = 0; i < Times.Length; i++)
                {
                    if (b.Values[i] <= 0) continue;
                    int x0 = Math.Max(0, Column(Times[i].from)), x1 = Math.Min(_w, Column(Times[i].to)), gap = x1 - x0 > 3 ? 1 : 0;
                    int top = Row(below[i] + b.Values[i]);
                    Fill(x0 + gap, top, Math.Max(1, x1 - x0 - 2 * gap), Row(below[i]) - top + 1, Ground.Lerp(b.Color, b.Strength));
                    below[i] += b.Values[i];
                }
            foreach (var l in Lines)
            {
                int last = -1;
                for (int x = 0; x < _w; x++)
                {
                    if (cell[x] < l.From || cell[x] >= l.Values.Length) { last = -1; continue; }
                    int y = Math.Min(Row(Read(l.Values, Math.Clamp(at[x], l.From, l.Values.Length - 1))), _h - 2);
                    if (last < 0) last = y;
                    Fill(x, Math.Min(y, last), 1, Math.Abs(y - last) + 2, Ground.Lerp(l.Color, l.Strength));
                    last = y;
                }
            }
            Fill(0, _h - 1, _w, 1, Zero);
            for (int i = 0; i < Marks.Length; i++)
                if (Marks[i]) { int x0 = Math.Max(0, Column(Times[i].from)); Fill(x0, _h - 3, Math.Max(1, Math.Min(_w, Column(Times[i].to)) - x0), 3, Warning); }
        }
        else Fill(0, _h - 1, _w, 1, Zero);

        var img = Image.CreateFromData(_w, _h, false, Image.Format.Rgba8, _pixels);
        if (_picture == null || _picture.GetWidth() != _w || _picture.GetHeight() != _h) _picture = ImageTexture.CreateFromImage(img);
        else _picture.Update(img);
    }

    int Row(double v) => (int)Math.Round((_h - 1) * (1 - Math.Clamp(v / _top, 0, 1)));
    int Column(long t) => (int)Math.Round((double)(t - Start) * _w / (End - Start));

    void Fill(int x, int y, int w, int h, Color c)
    {
        byte r = (byte)c.R8, g = (byte)c.G8, b = (byte)c.B8;
        for (int j = Math.Max(0, y); j < Math.Min(_h, y + h); j++)
            for (int i = Math.Max(0, x); i < Math.Min(_w, x + w); i++) { int p = (j * _w + i) * 4; _pixels[p] = r; _pixels[p + 1] = g; _pixels[p + 2] = b; _pixels[p + 3] = 255; }
    }

    // ---- Beschriftung ----

    static float Wide(string s, Font f) => f.GetStringSize(s, HorizontalAlignment.Left, -1, FontSize).X;
    /// <param name="middle">Höhe der Schriftmitte</param>
    /// <param name="side">0 = ab x nach rechts, 0,5 = mittig, 1 = bis x</param>
    void Write(string s, float x, float middle, Color c, float side = 0, Font? font = null)
    {
        font ??= UiTheme.Medium;
        DrawString(font, new Vector2(Mathf.Round(x - Wide(s, font) * side), Mathf.Round(middle + 6)), s, HorizontalAlignment.Left, -1, FontSize, c);
    }

    public static void DrawSwatch(CanvasItem on, Vector2 at, Color c, Swatch kind)
    {
        if (kind == Swatch.Line) on.DrawRect(new Rect2(at + new Vector2(0, 4), 12, 4), c);
        else if (kind == Swatch.Fill) on.DrawRect(new Rect2(at, 12, 12), c);
        else on.DrawRect(new Rect2(at + Vector2.One, 10, 10), c, false, 2);
    }

    public override void _Draw()
    {
        var plot = Plot;
        DrawRect(new Rect2(new Vector2(-2, -2), Size + new Vector2(4, 4)), Edge);
        DrawRect(new Rect2(Vector2.Zero, Size), Ground);
        if (_picture != null) DrawTextureRect(_picture, new Rect2(plot.Position, new Vector2(_w, _h) * 2), false);
        float Y(double v) => plot.Position.Y + Row(v) * 2 + 1;
        for (double v = 0; v <= _top * 1.0001; v += _step)
        {
            bool top = v + _step > _top * 1.0001;
            Write((v / UnitSize).ToString("#,0.##") + (top && Unit != "" ? " " + Unit : ""), plot.Position.X - 10, Y(v), UiTheme.Muted, 1);
        }
        if (Title != "") Write(Title, 16, 20, UiTheme.Text, 0, UiTheme.SemiBold);
        foreach (var (at, text) in Ticks)
        {
            float x = plot.Position.X + Column(at) * 2, wide = Wide(text, UiTheme.Medium);
            Write(text, Math.Clamp(x - wide / 2, plot.Position.X, plot.End.X - wide), plot.End.Y + 20, UiTheme.Muted);
        }
        if (Times.Length == 0) { Write(T("Die Aufzeichnung beginnt gerade"), plot.GetCenter().X, plot.GetCenter().Y, UiTheme.Muted, 0.5f); return; }
        if (NamesAtEnd) DrawNames(plot, Y);
        else
        {
            float x = Size.X - 20;
            foreach (var (c, kind) in Lines.Select(l => (c: l, kind: Swatch.Line)).Concat(Bars.Take(1).Select(b => (c: b, kind: Swatch.Fill))).Where(e => e.c.Name != "").Reverse())
            {
                x -= Wide(c.Name, UiTheme.SemiBold);
                Write(c.Name, x, 20, UiTheme.Text, 0, UiTheme.SemiBold);
                DrawSwatch(this, new Vector2(x - 20, 14), c.Color, kind);
                x -= 40;
            }
        }
        if (_mouse is { } mouse && Tip != null && mouse >= plot.Position.X && mouse < plot.Position.X + _w * 2) DrawTip(plot, mouse);
    }

    void DrawNames(Rect2 plot, Func<double, float> y)
    {
        var ends = new List<(float y, Curve c)>();
        double sum = 0;
        foreach (var a in Areas) { if (a.Values[^1] > 0) ends.Add((y(sum + a.Values[^1] / 2), a)); sum += a.Values[^1]; }
        foreach (var l in Lines) if (l.From < l.Values.Length) ends.Add((y(l.Values[^1]), l));
        ends = ends.Where(e => e.c.Name != "").OrderBy(e => e.y).ToList();
        const float room = 24;
        for (int round = 0; round < 60; round++)
            for (int i = 1; i < ends.Count; i++)
                if (ends[i].y - ends[i - 1].y is var d && d < room) { ends[i - 1] = (ends[i - 1].y - (room - d) / 2, ends[i - 1].c); ends[i] = (ends[i].y + (room - d) / 2, ends[i].c); }
        float over = ends.Count > 0 ? Math.Max(0, ends[^1].y - (plot.End.Y - 4)) : 0; // unten nicht hinausschieben
        foreach (var (at, c) in ends)
        {
            DrawSwatch(this, new Vector2(plot.End.X + 12, Mathf.Round(at - over) - 6), c.Color, Swatch.Fill);
            Write(c.Name, plot.End.X + 32, at - over, UiTheme.Text, 0, UiTheme.SemiBold);
        }
    }

    void DrawTip(Rect2 plot, float mouse)
    {
        double t = Start + (mouse - plot.Position.X) / (_w * 2) * (End - Start);
        int i = Array.FindIndex(Times, s => s.to > t);
        if (i < 0) i = Times.Length - 1;
        var (title, lines, warning) = Tip!(i);
        float x = Mathf.Floor((mouse - plot.Position.X) / 2) * 2 + plot.Position.X;
        DrawRect(new Rect2(x, plot.Position.Y, 2, _h * 2), UiTheme.Text);
        float wide = Math.Max(Wide(title, UiTheme.SemiBold), 210), row = 26;
        foreach (var l in lines) wide = Math.Max(wide, 20 + Wide(l.Name, UiTheme.Medium) + 24 + Wide(l.Value, UiTheme.SemiBold));
        var size = new Vector2(wide + 28, (1 + lines.Count + (warning != null ? 1 : 0)) * row + 20);
        var at = new Vector2(x - 20 - size.X, Math.Max(8, plot.Position.Y + 24));
        if (at.X < 8) at.X = x + 22;
        DrawRect(new Rect2(at - new Vector2(4, 4), size + new Vector2(8, 8)), TipEdge);
        DrawRect(new Rect2(at - new Vector2(2, 2), size + new Vector2(4, 4)), Edge);
        DrawRect(new Rect2(at, size), UiTheme.Surface);
        float y = at.Y + 10 + row / 2;
        Write(title, at.X + 14, y, UiTheme.Text, 0, UiTheme.SemiBold);
        foreach (var l in lines)
        {
            y += row;
            DrawSwatch(this, new Vector2(at.X + 14, Mathf.Round(y) - 6), l.Color, l.Kind);
            Write(l.Name, at.X + 34, y, UiTheme.Muted);
            Write(l.Value, at.X + size.X - 14, y, UiTheme.Text, 1, UiTheme.SemiBold);
        }
        if (warning != null) Write(warning, at.X + 14, y + row, Warning, 0, UiTheme.SemiBold);
    }
}
