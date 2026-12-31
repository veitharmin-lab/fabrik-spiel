using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Graph der Vorschau: gestapelte Flächen bis zum Bedarf, der Bedarf als helle Linie, darunter die Zeitwörter. Links ist jetzt, rechts in einem Tag.
/// Ein Bildpixel sind 2 x 2 Einheiten, wie in der Welt.
/// </summary>
public partial class ForecastGraph : Control
{
    public static readonly Color Steady = new("b98528"), Weather = new("58a6e0"), Store = new("7f58b8"), Spare = new("33424f");
    static readonly Color Night = new("12161a"), Edge = new("14181d"), TipEdge = new("5d6a75"), Grid = new(0.886f, 0.875f, 0.824f, 0.1f);

    /// <summary>Groß: mit Skala, mit dem Strom, der übrig wäre, und mit einem Kasten unter der Maus.</summary>
    public readonly bool Fine;
    /// <summary>Höhe des Bilds, darunter kommen noch die Zeitwörter.</summary>
    public float High { get; private set; }
    ForecastDay? _day;
    double _top;
    ImageTexture? _picture;
    readonly List<Label> _words = new();
    int _used;
    readonly Control _over = new() { MouseFilter = MouseFilterEnum.Ignore };
    float? _mouse;

    public ForecastGraph(bool fine)
    {
        Fine = fine;
        MouseFilter = fine ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(_over);
        _over.Draw += DrawTip;
        MouseExited += () => { _mouse = null; _over.QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent ev) { if (Fine && ev is InputEventMouseMotion m) { _mouse = m.Position.X; _over.QueueRedraw(); } }

    /// <summary>Zeigt diesen Tag. Breite und Höhe in Einheiten, beide gerade.</summary>
    public void Show(ForecastDay day, float wide, float high)
    {
        _day = day; High = high;
        Size = new Vector2(wide, high + (Fine ? 30 : 22));
        _top = TopFor(day);
        Paint((int)wide / 2, (int)high / 2);
        Write();
        QueueRedraw(); _over.QueueRedraw();
    }

    // ---- Skala ----

    static readonly double[] Round = [1, 1.2, 1.5, 2, 2.5, 3, 4, 5, 6, 8, 10];

    /// <summary>Rundes oberes Ende. Es bleibt, solange es noch halbwegs passt, damit die Skala nicht hin und her springt.</summary>
    double TopFor(ForecastDay day)
    {
        double most = 1, all = 0;
        foreach (var a in day.At) { most = Math.Max(most, a.Demand); all = Math.Max(all, a.Demand + a.Spare); }
        // Groß: Sehr viel Überschuss würde sonst alles andere flach drücken. Klein: Über der Lücke steht noch Schrift
        double want = Fine ? Math.Max(most * 1.15, Math.Min(all * 1.04, most * 2)) : most * (day.Worst < 0 ? 1.3 : 1.45);
        if (want <= _top && want > _top * 0.75) return _top;
        double unit = Math.Pow(10, Math.Floor(Math.Log10(want)));
        return unit * Array.Find(Round, r => r * unit >= want * 0.9999);
    }

    /// <summary>Abstand der Linien, höchstens fünf davon.</summary>
    double Step
    {
        get
        {
            double unit = Math.Pow(10, Math.Floor(Math.Log10(_top)) - 1);
            foreach (double f in new[] { 1, 2, 5, 10, 20, 50 }) if (_top / (f * unit) <= 5.0001) return f * unit;
            return _top;
        }
    }

    // ---- Bild ----

    void Paint(int cols, int rows)
    {
        var day = _day!;
        var img = Image.CreateEmpty(cols, rows, false, Image.Format.Rgba8);
        img.Fill(Chart.Ground);
        int Row(double v) => rows - (int)Math.Round(Math.Clamp(v / _top, 0, 1) * rows);
        var line = new int[cols];
        for (int x = 0; x < cols; x++)
        {
            double at = (double)x / cols;
            if (day.IsNight(at)) img.FillRect(new Rect2I(x, 0, 1, rows), Night);
            double p = at * ForecastDay.Steps; int i = (int)p, j = Math.Min(i + 1, ForecastDay.Steps - 1); p -= i;
            var (a, b) = (day.At[i], day.At[j]);
            double Between(int u, int v) => u + (v - u) * p;
            double sum = 0; int drawn = rows;
            void Band(double mw, Color c)
            {
                sum += mw;
                if (mw <= _top * 0.004) return; // zu dünn, den Platz bekommt die nächste Fläche
                int high = Math.Min(Row(sum), drawn - 1);
                img.FillRect(new Rect2I(x, high, 1, drawn - high), c);
                drawn = high;
            }
            Band(Between(a.Steady, b.Steady), Steady);
            Band(Between(a.Weather, b.Weather), Weather);
            Band(Between(a.Store, b.Store), Store);
            Band(Between(a.Missing, b.Missing), Chart.Warning);
            line[x] = Math.Clamp(Row(sum) - 1, 0, rows - 1);
            if (Fine) Band(Between(a.Spare, b.Spare), Spare);
        }
        foreach (int fat in Fine ? new[] { 1, 0 } : [0]) // dunkler Rand, damit die Linie auf jeder Farbe steht
            for (int x = 0; x < cols; x++)
            {
                int y = line[x], last = x > 0 ? line[x - 1] : y;
                img.FillRect(new Rect2I(x, Math.Min(y, last) - fat, 1, Math.Abs(y - last) + 1 + 2 * fat), fat > 0 ? Edge : UiTheme.Text);
            }
        foreach (var (from, to) in day.Gaps)
        {
            int x0 = from * cols / ForecastDay.Steps, x1 = to * cols / ForecastDay.Steps;
            if (!Fine) img.FillRect(new Rect2I(x0, rows - 3, Math.Max(1, x1 - x0), 3), Chart.Warning); // auch eine kurze Lücke soll man sehen
        }
        if (_picture == null || _picture.GetWidth() != cols || _picture.GetHeight() != rows) _picture = ImageTexture.CreateFromImage(img);
        else _picture.Update(img);
    }

    public override void _Draw()
    {
        if (_picture == null || _day == null) return;
        var area = new Rect2(0, 0, Size.X, High);
        DrawTextureRect(_picture, area, false);
        if (Fine) for (double v = Step; v < _top * 0.97; v += Step) DrawRect(new Rect2(0, Y(v), Size.X, 2), Grid);
        if (_day.Exam is not { } e) return;
        float x0 = MathF.Round(e.From * Size.X / 2) * 2, x1 = MathF.Round(e.To * Size.X / 2) * 2;
        if (x1 - x0 >= 4) DrawRect(new Rect2(x0 + 1, 1, x1 - x0 - 2, High - 2), UiTheme.Text, false, 2);
    }
    float Y(double v) => High - MathF.Round((float)(v / _top) * High / 2) * 2;

    // ---- Wörter ----

    void Write()
    {
        var day = _day!;
        _used = 0;
        float under = High + (Fine ? 4 : 1);
        Put(T("jetzt"), 2, under, 0);
        foreach (var (at, name) in day.Words) Put(name, at * Size.X, under, 0.5f);
        if (Fine)
        {
            // Die Zahl steht über ihrem Strich, läuft dort die Linie vom Bedarf durch, darunter
            bool Crossed(float y) => day.At.Take(ForecastDay.Steps * 80 / Math.Max(80, (int)Size.X)).Any(a => Y(a.Demand) > y + 1 && Y(a.Demand) < y + 23);
            for (double v = Step; v < _top * 0.97; v += Step) if (Y(v) >= 24) Put(BoardText.Mw(v), 6, Crossed(Y(v) - 23) && !Crossed(Y(v) + 1) && Y(v) + 24 < High ? Y(v) + 1 : Y(v) - 23, 0, rim: true);
        }
        else if (day.Worst >= 0)
        {
            var gap = day.Gaps.Find(g => g.From <= day.Worst && day.Worst < g.To);
            float wide = Wide(day.Missing, UiTheme.SemiBold), left = gap.From * Size.X / ForecastDay.Steps - 8 - wide, right = gap.To * Size.X / ForecastDay.Steps + 8;
            var (from, to) = day.Exam is { } e ? (e.From * Size.X, e.To * Size.X) : (0, Size.X);
            bool Free(float x) => x >= 4 && x + wide <= Size.X - 4 && !(x < from + 4 && x + wide > from - 4 && from > 0) && !(x < to + 4 && x + wide > to - 4 && to < Size.X); // nicht über den Rahmen der Prüfung
            float[] spots = left > Size.X * 0.4f ? [left, right, to + 8, from - 8 - wide, to - 8 - wide] : [right, left, to + 8, from - 8 - wide, to - 8 - wide];
            int spot = Array.FindIndex(spots, Free);
            Put(day.Missing, spot < 0 ? (Size.X - wide) / 2 : spots[spot], -1, 0, true);
        }
        else if (day.Stuck > 0) Put(T("Leitungen zu voll"), 8, -1, 0, true); // sonst sähe es hier so aus, als reichte der Strom
        for (int i = _used; i < _words.Count; i++) _words[i].Visible = false;
    }

    static float Wide(string s, Font f, int size = 18) => f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;

    /// <param name="side">0 = ab x nach rechts, 0,5 = mittig, 1 = bis x</param>
    /// <param name="rim">Dunkler Rand, weil die Schrift über den Flächen liegt</param>
    void Put(string text, float x, float y, float side, bool warn = false, bool rim = false)
    {
        if (_used == _words.Count) { var made = BoardMoney.Word(16); _words.Add(made); AddChild(made); MoveChild(_over, -1); }
        var l = _words[_used++];
        l.AddThemeFontOverride("font", warn ? UiTheme.SemiBold : UiTheme.Medium);
        l.AddThemeFontSizeOverride("font_size", warn ? 18 : 16);
        l.AddThemeColorOverride("font_color", warn ? Chart.Warning : UiTheme.Muted);
        l.AddThemeColorOverride("font_outline_color", Edge);
        l.AddThemeConstantOverride("outline_size", rim ? 6 : 0);
        l.Text = text; l.Visible = true;
        float wide = Wide(text, warn ? UiTheme.SemiBold : UiTheme.Medium, warn ? 18 : 16);
        l.Position = new Vector2(MathF.Round(Math.Clamp(x - wide * side, 0, Math.Max(0, Size.X - wide))), y);
    }

    // ---- Unter der Maus ----

    void DrawTip()
    {
        if (!Fine || _mouse is not { } mouse || _day == null || mouse < 0 || mouse >= Size.X) return;
        float x = MathF.Floor(mouse / 2) * 2;
        _over.DrawRect(new Rect2(x, 0, 2, High), UiTheme.Text);
        var a = _day.At[Math.Clamp((int)(mouse / Size.X * ForecastDay.Steps), 0, ForecastDay.Steps - 1)];
        var rows = new List<Chart.TipLine>
        {
            new(T("Bedarf"), BoardText.Mw(a.Demand), UiTheme.Text, Swatch.Line), new(T("aus Speichern"), BoardText.Mw(a.Store), Store, Swatch.Fill),
            new(T("Wind und Sonne"), BoardText.Mw(a.Weather), Weather, Swatch.Fill), new(T("jederzeit"), BoardText.Mw(a.Steady), Steady, Swatch.Fill),
        };
        bool gap = a.Missing * 100L > a.Demand;
        if (gap) rows.Add(new(T("fehlt"), BoardText.Mw(a.Missing), Chart.Warning, Swatch.Fill)); else rows.Add(new(T("übrig"), BoardText.Mw(a.Spare), Spare, Swatch.Fill));
        const float row = 26;
        var size = new Vector2(250, rows.Count * row + 16);
        var at = new Vector2(x > size.X + 40 ? x - 12 - size.X : x + 14, Math.Min(60, High - size.Y + 20));
        _over.DrawRect(new Rect2(at, size), TipEdge);
        _over.DrawRect(new Rect2(at + new Vector2(2, 2), size - new Vector2(4, 4)), UiTheme.Surface);
        float y = at.Y + 8;
        foreach (var r in rows)
        {
            bool warn = r.Color == Chart.Warning;
            Chart.DrawSwatch(_over, new Vector2(at.X + 14, y + 7), r.Color, r.Kind);
            _over.DrawString(UiTheme.Medium, new Vector2(at.X + 34, y + 19), r.Name, HorizontalAlignment.Left, -1, 18, UiTheme.Muted);
            _over.DrawString(UiTheme.SemiBold, new Vector2(at.X + size.X - 14 - Wide(r.Value, UiTheme.SemiBold), y + 19), r.Value, HorizontalAlignment.Left, -1, 18, warn ? Chart.Warning : UiTheme.Text);
            y += row;
        }
    }
}
