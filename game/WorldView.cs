using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Platzhalter-Grafik im Blick von schräg oben. Das Raster bleibt 2D, aber Felder sind
/// gestaucht, Gebäude haben Oberseite, Vorderseite, Höhe und Schatten und verdecken,
/// was hinter ihnen liegt.
/// </summary>
public partial class WorldView : Node2D
{
    public const float TileW = 64, TileH = 50; // gestaucht = gekippte Kamera
    const float BeltHeight = 7;
    internal static readonly Color ShadowColor = new(0, 0, 0, 0.28f);

    public required Main Main;
    World Sim => Main.Sim;
    float _time, _beltPhase;
    double _beltTime;
    readonly List<Entity> _buildings = new();
    readonly List<(string text, Vector2 pos, float born)> _popups = new();

    public static Vector2I ToCell(Vector2 p) => new(Mathf.FloorToInt(p.X / TileW), Mathf.FloorToInt(p.Y / TileH));
    public static Vector2 CellCenter(float x, float y) => new((x + 0.5f) * TileW, (y + 0.5f) * TileH);
    public void Popup(string text, Vector2 pos) => _popups.Add((text, pos, _time));

    static float HeightOf(EntityKind k) => k switch { EntityKind.Miner => 14, EntityKind.Smelter => 34, EntityKind.Hub => 40, EntityKind.Market => 64, _ => BeltHeight };

    /// <summary>Gebäude unter dem Mauszeiger, auch wenn man auf Dach oder Vorderseite zeigt.</summary>
    public Entity? Pick(Vector2 p)
    {
        var c = ToCell(p);
        for (int dy = 2; dy >= 0; dy--)
            if (Sim.At(c.X, c.Y + dy) is { } e && e.Kind != EntityKind.Belt)
            {
                float h = HeightOf(e.Kind);
                if (new Rect2(e.X * TileW, e.Y * TileH - h, e.Size * TileW, e.Size * TileH + h).HasPoint(p)) return e;
            }
        return Sim.At(c.X, c.Y);
    }

    public override void _Ready()
    {
        for (int y = 0; y < Sim.Height; y += GroundChunk.Size)
            for (int x = 0; x < Sim.Width; x += GroundChunk.Size)
                AddChild(new GroundChunk { Sim = Sim, CellX = x, CellY = y, ZIndex = -1 });
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        // Strecke aufsummieren statt aus dem Tick berechnen, sonst springen die Rillen beim Tempo-Upgrade
        double now = Sim.Tick + Main.Alpha;
        _beltPhase = (float)((_beltPhase + (now - _beltTime) * Sim.BeltSpeed / Belt.Length * 2) % 1);
        _beltTime = now;
        ProcessCrew((float)delta);
        _popups.RemoveAll(p => _time - p.born > 0.8f);
    }

    public override void _Draw()
    {
        var view = GetCanvasTransform().AffineInverse() * GetViewportRect();
        var a = ToCell(view.Position) - new Vector2I(3, 3);
        var b = ToCell(view.End) + new Vector2I(3, 3);
        int x0 = Math.Max(a.X, 0), y0 = Math.Max(a.Y, 0), x1 = Math.Min(b.X, Sim.Width - 1), y1 = Math.Min(b.Y, Sim.Height - 1);

        _buildings.Clear();
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                switch (Sim.At(x, y))
                {
                    case Belt belt: DrawBelt(belt.X, belt.Y, belt.Dir); break;
                    // Das Feld unten links zählt, so entsteht die Reihenfolge von hinten nach vorn.
                    case { } e when x == e.X && y == e.Y + e.Size - 1: _buildings.Add(e); break;
                }
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Sim.At(x, y) is Belt belt) DrawRibs(x, y, belt.Dir);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Sim.At(x, y) is Belt belt) DrawItems(belt);

        DrawOrders();
        foreach (var e in _buildings) DrawShadow(e.X, e.Y, e.Size, HeightOf(e.Kind));
        DrawBuildingsAndPlayer();
        DrawOrderMarks();
        DrawHelpers();
        DrawSight();

        DrawCursor();
        foreach (var (text, pos, born) in _popups)
        {
            float t = (_time - born) / 0.8f;
            DrawString(ThemeDB.FallbackFont, pos - new Vector2(8, 10 + 30 * t), text, HorizontalAlignment.Left, -1, 22, new Color(1, 0.9f, 0.4f, 1 - t));
        }
    }

    /// <summary>Quader: Vorderseite dunkler, Oberseite um die Höhe nach oben versetzt.</summary>
    void Box(Vector2 pos, Vector2 size, float z, float h, Color top, float front = 0.62f)
    {
        var f = top.Darkened(1 - front);
        f.A = top.A;
        DrawRect(new Rect2(pos.X, pos.Y + size.Y - z - h, size.X, h), f);
        DrawRect(new Rect2(pos.X, pos.Y - z - h, size.X, size.Y), top);
        DrawRect(new Rect2(pos.X, pos.Y + size.Y - z - h, size.X, 2), new Color(top.Lightened(0.25f), top.A)); // Lichtkante
    }

    void DrawShadow(int x, int y, int size, float h)
    {
        float l = x * TileW + 4, r = (x + size) * TileW - 4, t = y * TileH + 6, b = (y + size) * TileH - 2, s = h * 0.55f;
        DrawColoredPolygon(new Vector2[] { new(l, b), new(l, t), new(r, t - s * 0.3f), new(r + s, t + s * 0.2f), new(r + s, b - s * 0.3f), new(r, b) }, ShadowColor);
    }

    void DrawBelt(int x, int y, Dir dir)
    {
        var p = new Vector2(x * TileW, y * TileH);
        var rubber = new Color(0.20f, 0.20f, 0.22f);
        var rail = new Color(0.52f, 0.50f, 0.42f);
        var from = EntrySide(x, y, dir);
        if (from != dir.Opposite()) { DrawBeltCurve(x, y, from, dir, rubber, rail); return; }

        if (Sim.At(x, y + 1) is not Belt) DrawRect(new Rect2(p.X, p.Y + TileH - BeltHeight, TileW, BeltHeight + 3), new Color(0, 0, 0, 0.25f));
        Box(p, new Vector2(TileW, TileH), 0, BeltHeight, rubber, 0.55f);
        for (int i = 0; i < 4; i++) // Geländer überall, wo nichts ein- oder ausläuft. Ein freier Anfang ist damit geschlossen.
        {
            var side = (Dir)i;
            if (side != dir && !FeedsFrom(x, y, side)) DrawRect(EdgeStrip(x, y, side, 5), rail);
        }
        var next = Sim.At(x + dir.Dx(), y + dir.Dy());
        if (next == null || next is Miner || (next is Belt b && b.Dir == dir.Opposite())) // freies Ende: Umlenkrolle
        {
            DrawRect(EdgeStrip(x, y, dir, 10), new Color(0.12f, 0.12f, 0.13f));
            DrawRect(EdgeStrip(x, y, dir, 7), Steel.Darkened(0.2f));
            DrawRect(EdgeStrip(x, y, dir, 3), Steel.Lightened(0.25f));
        }
    }

    static Rect2 EdgeStrip(int x, int y, Dir side, float w)
    {
        var top = new Vector2(x * TileW, y * TileH - BeltHeight);
        return side switch
        {
            Dir.East => new Rect2(top.X + TileW - w, top.Y, w, TileH),
            Dir.West => new Rect2(top.X, top.Y, w, TileH),
            Dir.South => new Rect2(top.X, top.Y + TileH - w * 0.8f, TileW, w * 0.8f),
            _ => new Rect2(top.X, top.Y, TileW, w * 0.8f),
        };
    }

    /// <summary>Kurvenstück als Viertelkreis um die innere Ecke.</summary>
    void DrawBeltCurve(int x, int y, Dir from, Dir to, Color rubber, Color rail)
    {
        var f = new Vector2(from.Dx(), from.Dy());
        var d = new Vector2(to.Dx(), to.Dy());
        const int n = 10;
        Vector2[] Arc(float r)
        {
            var pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.Pi / 2 / n;
                pts[i] = ToWorld(x, y, (f + d) * 0.5f - (d * Mathf.Cos(a) + f * Mathf.Sin(a)) * r);
            }
            return pts;
        }
        var shape = new Vector2[n + 2];
        Arc(1).CopyTo(shape, 0);
        shape[n + 1] = ToWorld(x, y, (f + d) * 0.5f);
        var low = Array.ConvertAll(shape, q => q + new Vector2(0, BeltHeight));
        DrawColoredPolygon(Array.ConvertAll(low, q => q + new Vector2(0, 3)), new Color(0, 0, 0, 0.25f));
        DrawColoredPolygon(low, rubber.Darkened(0.45f));
        DrawColoredPolygon(shape, rubber);
        DrawPolyline(Arc(0.96f), rail, 5);
        DrawPolyline(Arc(0.05f), rail, 5);
    }

    /// <summary>
    /// Weg über ein Feld in Feldbreiten ab der Mitte: gerade durch, in Kurven als Viertelkreis.
    /// t = 0 ist die Eintrittskante, t = 1 die Austrittskante und zugleich t = 0 des nächsten Feldes.
    /// </summary>
    public static Vector2 PathPoint(Dir from, Dir to, float t)
    {
        var d = new Vector2(to.Dx(), to.Dy());
        if (from == to.Opposite()) return d * (t - 0.5f);
        var f = new Vector2(from.Dx(), from.Dy());
        if (t < 0) return f * (0.5f - t); // noch auf dem Feld davor
        if (t > 1) return d * (t - 0.5f); // schon auf dem Feld dahinter
        float a = t * Mathf.Pi / 2;
        return (f + d - d * Mathf.Cos(a) - f * Mathf.Sin(a)) * 0.5f;
    }

    static Vector2 ToWorld(int x, int y, Vector2 offset) => CellCenter(x + offset.X, y + offset.Y) - new Vector2(0, BeltHeight);

    /// <summary>Seite, aus der das Band optisch kommt. Nur ein einzelner seitlicher Zulauf macht eine Kurve.</summary>
    Dir EntrySide(int x, int y, Dir dir)
    {
        Dir a = dir.Next(), b = a.Opposite();
        bool fa = FeedsFrom(x, y, a) && Sim.At(x + a.Dx(), y + a.Dy()) is Belt, fb = FeedsFrom(x, y, b) && Sim.At(x + b.Dx(), y + b.Dy()) is Belt;
        if (FeedsFrom(x, y, dir.Opposite()) || fa == fb) return dir.Opposite();
        return fa ? a : b;
    }

    /// <summary>Mitte der Rille i (0 oder 1), phase läuft von 0 bis 1.</summary>
    public Vector2 RibCenter(int x, int y, Dir dir, int i, float phase) =>
        ToWorld(x, y, PathPoint(EntrySide(x, y, dir), dir, (i + phase) * 0.5f));

    /// <summary>
    /// Position weich zwischen zwei Ticks. reach verlängert den Weg gleitend über die Austrittskante
    /// hinaus, damit Ware erst im Tor eines Gebäudes verschwindet.
    /// </summary>
    public static Vector2 ItemPosition(Belt belt, in BeltItem it, float alpha, float reach = 0)
    {
        float t = (it.Pos - it.Moved * (1 - alpha)) / Belt.Length;
        if (t > 0) t += reach * t * t;
        return ToWorld(belt.X, belt.Y, PathPoint(it.From, belt.Dir, t));
    }

    /// <summary>Gummirillen, die mitlaufen. Sie sind leicht gepfeilt wie das Profil echter Förderbänder.</summary>
    void DrawRibs(int x, int y, Dir dir)
    {
        var from = EntrySide(x, y, dir);
        for (int i = 0; i < 4; i++)
        {
            float t = (i * 0.25f + _beltPhase * 0.5f) % 1;
            var tip = PathPoint(from, dir, t);
            var along = (PathPoint(from, dir, t + 0.01f) - PathPoint(from, dir, t - 0.01f)).Normalized();
            var across = new Vector2(-along.Y, along.X) * 0.40f;
            var back = tip - along * 0.09f;
            var rib = new[] { ToWorld(x, y, back + across), ToWorld(x, y, tip), ToWorld(x, y, back - across) };
            DrawPolyline(Array.ConvertAll(rib, q => q + new Vector2(0, 2)), new Color(0.12f, 0.12f, 0.13f), 3);
            DrawPolyline(rib, new Color(0.33f, 0.33f, 0.36f), 2);
        }
    }

    bool FeedsFrom(int x, int y, Dir side)
    {
        var n = Sim.At(x + side.Dx(), y + side.Dy());
        if (n is Belt b) return b.Dir == side.Opposite();
        return (n is Machine || (n is Hub && Sim.Market.Open)) && n.Dir == side.Opposite() && World.OutputCell(n.X, n.Y, n.Size, n.Dir) == (x, y);
    }

    void DrawItems(Belt belt)
    {
        float reach = ReachInto(belt);
        foreach (var it in belt.Items) DrawItem(it.Type, ItemPosition(belt, it, Main.Alpha, reach));
    }

    /// <summary>alpha unter 1 zeichnet durchscheinend, etwa für die Bauvorschau.</summary>
    void DrawBuilding(EntityKind kind, int x, int y, Dir dir, Machine? m, float alpha)
    {
        _alpha = alpha;
        DrawShape(kind, x, y, dir, m);
        _alpha = 1;
    }

    // Alle Formen zeichnen über diese Aufrufe, damit die Durchsichtigkeit überall gilt.
    float _alpha = 1;
    Color Fade(Color c) => new(c, c.A * _alpha);
    new void DrawRect(Rect2 r, Color c, bool filled = true, float width = -1) => base.DrawRect(r, Fade(c), filled, width);
    void DrawLine(Vector2 a, Vector2 b, Color c, float width) => base.DrawLine(a, b, Fade(c), width);
    void DrawPolyline(Vector2[] p, Color c, float width) => base.DrawPolyline(p, Fade(c), width);
    void DrawColoredPolygon(Vector2[] p, Color c) => base.DrawColoredPolygon(p, Fade(c));
    void Ellipse(Vector2 c, float rx, float ry, Color col) => Shapes.Ellipse(this, c, rx, ry, Fade(col));

    void DrawShape(EntityKind kind, int x, int y, Dir dir, Machine? m)
    {
        switch (kind)
        {
            case EntityKind.Belt: DrawBelt(x, y, dir); DrawRibs(x, y, dir); break;
            case EntityKind.Miner: DrawMiner(x, y, dir, m as Miner); break;
            case EntityKind.Smelter: DrawSmelter(x, y, dir, m as Smelter); break;
            case EntityKind.Hub: DrawHub(x, y); break;
            case EntityKind.Market:
                DrawMarket(x, y, new Vector2(x * TileW + 4, y * TileH + 4), new Vector2(3 * TileW - 8, 3 * TileH - 6), HeightOf(kind));
                break;
        }
    }

    /// <summary>Rollenbahn auf Bandhöhe. Zeigt an der Form, wo ein Band anschließt.</summary>
    void DrawRollers(Rect2 r, bool alongX, float dim = 1)
    {
        DrawRect(r, new Color(0.15f * dim, 0.15f * dim, 0.17f * dim));
        var roller = new Color(0.55f * dim, 0.56f * dim, 0.58f * dim);
        for (float d = 3; d < (alongX ? r.Size.X : r.Size.Y) - 2; d += 7)
            DrawRect(alongX ? new Rect2(r.Position.X + d, r.Position.Y + 3, 3, r.Size.Y - 6)
                            : new Rect2(r.Position.X + 3, r.Position.Y + d, r.Size.X - 6, 3), roller);
    }

    /// <summary>
    /// Markthalle auf niedrigem Ladedeck. Rollenbahnen auf jedem Feld ringsum führen in die Halle,
    /// denn der Markt nimmt von allen Seiten an. Geschlossen sind die Tore mit Rollläden zu.
    /// </summary>
    void DrawMarket(int x, int y, Vector2 p, Vector2 s, float h)
    {
        var market = Sim.Market;
        float dim = market.Open ? 1 : 0.6f;
        Color C(float r, float g, float b) => new(r * dim, g * dim, b * dim);
        var cell = new Vector2(x * TileW, y * TileH);
        var size = new Vector2(3 * TileW, 3 * TileH);
        const float deck = BeltHeight;
        Box(cell, size, 0, deck, C(0.42f, 0.36f, 0.30f));

        var hallPos = cell + new Vector2(28, 24);
        var hall = size - new Vector2(56, 48);
        for (int i = 0; i < 3; i++)
        {
            float ry = cell.Y + i * TileH - deck + 7, rx = cell.X + i * TileW + 8;
            DrawRollers(new Rect2(cell.X, ry, 28, TileH - 14), true, dim);
            DrawRollers(new Rect2(cell.X + size.X - 28, ry, 28, TileH - 14), true, dim);
            DrawRollers(new Rect2(rx, cell.Y + size.Y - deck - 24, TileW - 16, 24), false, dim);
        }
        Box(hallPos, hall, deck, h - deck, C(0.62f, 0.30f, 0.26f));

        // Tore in der Vorderseite, dahinter stapelt sich das Lager
        float floor = hallPos.Y + hall.Y - deck, door = hall.X / 3;
        int crates = Mathf.CeilToInt(market.Stock * 6f / Market.Capacity);
        for (int i = 0; i < 3; i++)
        {
            var gate = new Rect2(hallPos.X + i * door + 4, floor - 34, door - 8, 34);
            DrawRect(gate, market.Open ? new Color(0.09f, 0.07f, 0.07f) : new Color(0.36f, 0.36f, 0.37f));
            if (!market.Open)
                for (int k = 1; k < 7; k++) DrawRect(new Rect2(gate.Position.X, gate.Position.Y + k * 5, gate.Size.X, 1), new Color(0.22f, 0.22f, 0.23f));
            else
                for (int k = 0; k < 2 && i * 2 + k < crates; k++)
                    Box(new Vector2(gate.Position.X + 1 + k * 18, floor - 7), new Vector2(16, 6), 0, 11, C(0.72f, 0.56f, 0.34f));
        }
        const int stripes = 9;
        float w = (hall.X + 8) / stripes;
        for (int i = 0; i < stripes; i++)
            DrawRect(new Rect2(hallPos.X - 4 + i * w, floor - 48, w, 14), i % 2 == 0 ? C(0.92f, 0.88f, 0.80f) : C(0.80f, 0.28f, 0.22f));
        DrawRect(new Rect2(hallPos.X - 4, floor - 34, hall.X + 8, 4), ShadowColor);

        var mid = hallPos + new Vector2(0, hall.Y / 2 - h);
        DrawString(ThemeDB.FallbackFont, mid, "MARKT", HorizontalAlignment.Center, hall.X, 24, new Color(1, 0.96f, 0.88f));
        DrawString(ThemeDB.FallbackFont, mid + new Vector2(0, 24), market.Open ? $"Kurs {market.Price} %" : "geschlossen", HorizontalAlignment.Center, hall.X, 18, new Color(1, 0.88f, 0.5f));
    }

    void DrawCursor()
    {
        var c = Main.Hover;
        if (!Sim.InBounds(c.X, c.Y)) return;
        if (Main.KindOf(Main.Tool) is { } kind)
        {
            int size = World.SizeOf(kind);
            bool ok = Sim.CanPlan(kind, c.X, c.Y);
            DrawReach(true);
            DrawBuilding(kind, c.X, c.Y, Main.BuildDir, null, 0.6f);
            var r = new Rect2(c.X * TileW, c.Y * TileH, size * TileW, size * TileH);
            var col = ok ? (Sim.InReach(c.X, c.Y, size) ? new Color(0.3f, 1, 0.4f) : new Color(0.45f, 0.75f, 1)) : new Color(1, 0.25f, 0.2f);
            DrawRect(r, new Color(col, 0.18f));
            DrawRect(r, col, false, 3);
        }
        else if (Main.Tool == Tool.Demolish)
        {
            if (Pick(Main.MouseWorld) is { } e && e is not (Hub or Market))
                DrawRect(new Rect2(e.X * TileW, e.Y * TileH - HeightOf(e.Kind), e.Size * TileW, e.Size * TileH + HeightOf(e.Kind)), new Color(1, 0.2f, 0.15f, 0.35f));
        }
        else
        {
            bool ore = Sim.HasOre(c.X, c.Y) && Sim.At(c.X, c.Y) == null, near = Sim.Player.CanReach(c.X, c.Y);
            if (ore && !near) DrawReach(false);
            DrawRect(new Rect2(c.X * TileW, c.Y * TileH, TileW, TileH), new Color(1, 1, 1, ore && near ? 0.6f : 0.15f), false, 2);
        }
    }
}
