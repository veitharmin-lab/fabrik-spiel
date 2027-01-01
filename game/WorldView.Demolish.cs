using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Bereich, den man zum Abreißen aufzieht: was darin verschwände, ist rötlich getönt, der Rahmen zeigt die Auswahl. Umrandet wie ein
// vorgemerkter Abriss wird noch nichts, denn vorgemerkt ist es erst nach der Antwort.
public partial class WorldView
{
    static readonly Color Going = new(1, 0.2f, 0.15f, 0.30f), ClearEdge = new(0.95f, 0.72f, 0.62f, 0.9f);

    void DrawDemolish()
    {
        if (Main.Clearing is { } c) DrawClearing(c);
        else if (Main.CancelTarget is null && Pick(Main.MouseWorld) is { } e && World.CanRemove(e)) DrawRect(MarkOf(e.Kind, e.X, e.Y), new Color(1, 0.2f, 0.15f, 0.35f));
    }

    void DrawClearing(Clearing c)
    {
        var (x0, y0, x1, y1) = InView();
        bool Seen(int x, int y, int size) => x + size > x0 && y + size > y0 && x <= x1 && y <= y1 + 3;
        foreach (var e in c.Parts) if (Seen(e.X, e.Y, e.Size)) DrawRect(MarkOf(e.Kind, e.X, e.Y), Going);
        foreach (var o in c.Plans) if (Seen(o.X, o.Y, o.Size)) DrawRect(new Rect2(o.X * TileW, o.Y * TileH, o.Size * TileW, o.Size * TileH), Going);
        var r = new Rect2(c.X * TileW, c.Y * TileH, c.Width * TileW, c.Height * TileH);
        float line = Mathf.Max(3, 2 / GetCanvasTransform().Scale.X); // auch von Weitem noch zu sehen
        DrawRect(r, new Color(ClearEdge, 0.05f));
        DrawRect(r, ClearEdge, false, line);
    }
}
