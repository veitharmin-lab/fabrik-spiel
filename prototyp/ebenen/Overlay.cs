using System;
using System.Collections.Generic;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>Was man gerade gewählt hat: eine Anlage mit einem Teil darin, oder ein Ort.</summary>
public readonly record struct Pick(Pick.Kind What, int Id, PartPath Path = default)
{
    public enum Kind : byte { None, Facility, Town, Solar }
    public static readonly Pick None = default;
}

/// <summary>Schrift und Auswahlrahmen über der Welt, unabhängig von Zoom und Tageslicht.</summary>
public partial class Overlay : Control
{
    public readonly record struct Label(Vector2 At, string Text, string? Second, Color Color, Color SecondColor, int Size = 18);
    public readonly List<Label> Labels = new();
    public Rect2? Chosen, Hovered;

    public override void _Draw()
    {
        if (Hovered is { } h && h != Chosen) Corners(h, new Color(0.95f, 0.93f, 0.86f, 0.55f));
        if (Chosen is { } c) Corners(c, new Color(0.97f, 0.95f, 0.88f));
        foreach (var l in Labels) { Line(l.Text, l.At, UiTheme.SemiBold, l.Size, l.Color); if (l.Second != null) Line(l.Second, l.At + new Vector2(0, l.Size + 3), UiTheme.Medium, l.Size - 2, l.SecondColor); }
    }

    void Line(string text, Vector2 at, Font font, int size, Color color)
    {
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X; var p = (at - new Vector2(w / 2, 0)).Round();
        DrawStringOutline(font, p, text, HorizontalAlignment.Left, -1, size, 6, new Color(0.10f, 0.12f, 0.14f, 0.85f * color.A));
        DrawString(font, p, text, HorizontalAlignment.Left, -1, size, color);
    }

    void Corners(Rect2 r, Color color)
    {
        r = new Rect2(r.Position.Round(), r.Size.Round()); float l = Math.Clamp(Math.Min(r.Size.X, r.Size.Y) * 0.22f, 8, 34);
        foreach (var (shift, c) in new[] { (Vector2.One, new Color(0, 0, 0, 0.5f * color.A)), (Vector2.Zero, color) })
            foreach (var (p, x, y) in new[] { (r.Position, 1, 1), (new Vector2(r.End.X, r.Position.Y), -1, 1), (new Vector2(r.Position.X, r.End.Y), 1, -1), (r.End, -1, -1) })
            {
                DrawLine(p + shift, p + shift + new Vector2(l * x, 0), c, 2); DrawLine(p + shift, p + shift + new Vector2(0, l * y), c, 2);
            }
    }
}
