using Fabrik.Sim;
using Godot;

namespace Fabrik;

public static class Shapes
{
    static ImageTexture? _disc;

    /// <summary>Weiche Scheibe als Textur, weil Godot Texturen bündelt, gezeichnete Kreise aber nicht.</summary>
    static ImageTexture Disc()
    {
        if (_disc != null) return _disc;
        const int n = 64;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).Length();
                img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(n / 2f - d, 0, 1)));
            }
        return _disc = ImageTexture.CreateFromImage(img);
    }

    public static void Ellipse(CanvasItem on, Vector2 c, float rx, float ry, Color col) =>
        on.DrawTextureRect(Disc(), new Rect2(c.X - rx, c.Y - ry, rx * 2, ry * 2), false, col);
}

/// <summary>Ein Stück Boden mit Kohle. Wird nur einmal gezeichnet, Godot blendet unsichtbare Stücke aus.</summary>
public partial class GroundChunk : Node2D
{
    public const int Size = 8;
    public required World Sim;
    public required int CellX, CellY;

    public override void _Draw()
    {
        const float w = WorldView.TileW, h = WorldView.TileH;
        for (int y = CellY; y < Mathf.Min(CellY + Size, Sim.Height); y++)
            for (int x = CellX; x < Mathf.Min(CellX + Size, Sim.Width); x++)
            {
                uint r = Hash(x, y);
                float n = (r & 255) / 255f * 0.025f;
                DrawRect(new Rect2(x * w, y * h, w, h), new Color(0.33f + n, 0.30f + n, 0.23f + n));
            }
        for (int y = CellY; y < Mathf.Min(CellY + Size, Sim.Height); y++)
            for (int x = CellX; x < Mathf.Min(CellX + Size, Sim.Width); x++)
            {
                if (!Sim.HasCoal(x, y)) continue;
                for (int i = 0; i < 4; i++) // Kohlebrocken mit Oberseite und Schatten
                {
                    uint r = Hash(x, y) >> (i * 7);
                    var q = new Vector2(x * w + 10 + i % 2 * 28 + (r & 7) * 2, y * h + 14 + i / 2 * 22 + (r >> 3 & 3) * 2);
                    float s = 7 + (r >> 5 & 3);
                    Shapes.Ellipse(this, q + new Vector2(3, 3), s + 1, s * 0.6f, WorldView.ShadowColor);
                    Shapes.Ellipse(this, q, s, s * 0.75f, new Color(0.14f, 0.14f, 0.16f));
                    Shapes.Ellipse(this, q - new Vector2(1, 3), s * 0.7f, s * 0.4f, new Color(0.29f, 0.30f, 0.33f));
                }
            }
    }

    static uint Hash(int x, int y)
    {
        uint h = unchecked((uint)(x * 73856093 ^ y * 19349663));
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995);
        return h ^ h >> 15;
    }
}
