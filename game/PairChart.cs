using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

/// <summary>Vorher und nachher nebeneinander, in Prozent vom Wert davor. So passen Kohle, Strom und Geld auf dieselbe Skala.</summary>
public partial class PairChart : Control
{
    /// <param name="Values">beide Werte mit Einheit, steht unter dem Namen</param>
    public readonly record struct Pair(string Name, string Values, double Before, double After);

    public List<Pair> Pairs = [];
    public string YTitle = "", XTitle = "", Note = "", BeforeName = "", AfterName = "";
    static readonly Color Old = new("949b9b"), New = new("58a6e0"), Grid = new("2c343c"), Zero = new("4a555f");
    const int FontSize = 16, Line = 20;

    public PairChart() => MouseFilter = MouseFilterEnum.Ignore;

    void Write(string s, float x, float middle, Color c, float side = 0, Font? font = null)
    {
        font ??= UiTheme.Medium;
        float wide = font.GetStringSize(s, HorizontalAlignment.Left, -1, FontSize).X;
        DrawString(font, new Vector2(Mathf.Round(x - wide * side), Mathf.Round(middle + 6)), s, HorizontalAlignment.Left, -1, FontSize, c);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Chart.Ground);
        Chart.DrawSwatch(this, new Vector2(12, 8), Old, Swatch.Fill); Write(BeforeName, 30, 14, UiTheme.Text);
        float second = 46 + UiTheme.Medium.GetStringSize(BeforeName, HorizontalAlignment.Left, -1, FontSize).X;
        Chart.DrawSwatch(this, new Vector2(second, 8), New, Swatch.Fill); Write(AfterName, second + 18, 14, UiTheme.Text);
        Write(YTitle, 12, 14 + Line, UiTheme.Muted); Write(Note, Size.X - 12, 14 + Line, UiTheme.Muted, 1);
        var plot = new Rect2(52, 54, Size.X - 66, Size.Y - 54 - 3 * Line - 6);
        double most = Math.Max(100, Pairs.Select(Share).Where(v => !double.IsNaN(v)).DefaultIfEmpty(100).Max() * 1.12), step = most <= 125 ? 25 : most <= 250 ? 50 : most <= 500 ? 100 : Math.Ceiling(most / 500) * 100;
        float Y(double v) => plot.End.Y - (float)Math.Round(v / most * plot.Size.Y / 2) * 2;
        for (double v = 0; v <= most; v += step) { DrawRect(new Rect2(plot.Position.X, Y(v), plot.Size.X, 2), v == 0 ? Zero : Grid); Write(T($"{v:0} %"), plot.Position.X - 8, Y(v), UiTheme.Muted, 1); }
        float room = plot.Size.X / Math.Max(1, Pairs.Count), bar = Mathf.Clamp(Mathf.Floor(room / 8) * 2, 12, 64);
        for (int i = 0; i < Pairs.Count; i++)
        {
            var p = Pairs[i]; float middle = Mathf.Round(plot.Position.X + room * (i + 0.5f)); double share = Share(p);
            if (!double.IsNaN(share))
            {
                DrawRect(new Rect2(middle - bar - 1, Y(100), bar, plot.End.Y - Y(100)), Old);
                DrawRect(new Rect2(middle + 1, Y(share), bar, plot.End.Y - Y(share)), New);
                double more = Math.Round(share - 100);
                Write(more == 0 ? T("gleich") : more > 0 ? T($"+{more:N0} %") : T($"−{-more:N0} %"), middle + 1 + bar / 2, Y(share) - 12, UiTheme.Text, 0.5f, UiTheme.SemiBold);
            }
            Write(p.Name, middle, plot.End.Y + 14, UiTheme.Text, 0.5f); Write(p.Values, middle, plot.End.Y + 14 + Line, UiTheme.Muted, 0.5f);
        }
        Write(XTitle, plot.End.X, plot.End.Y + 14 + 2 * Line, UiTheme.Muted, 1);
    }

    /// <summary>Nachher in Prozent von vorher. War vorher nichts, gibt es keinen Anteil.</summary>
    static double Share(Pair p) => p.Before <= 0 || double.IsNaN(p.After) ? double.NaN : p.After / p.Before * 100;
}
