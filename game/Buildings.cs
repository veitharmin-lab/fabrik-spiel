using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Formen von Mine, Kraftwerk und Firmensitz. Regel fürs ganze Spiel: Anschlüsse und Funktion
/// zeigt die Form (Rutsche, Trichter, Isolatoren), nie ein aufgemalter Pfeil.
/// </summary>
public partial class WorldView
{
    static readonly Color OreDark = new(0.13f, 0.13f, 0.15f), OreLight = new(0.30f, 0.31f, 0.35f);
    static readonly Color Steel = new(0.56f, 0.57f, 0.60f), Dark = new(0.07f, 0.06f, 0.07f), Ceramic = new(0.72f, 0.66f, 0.58f);

    void DrawItem(Vector2 c)
    {
        Ellipse(c + new Vector2(3, 3), 10, 6, ShadowColor);
        Ellipse(c - new Vector2(0, 2), 9, 7, OreDark);
        Ellipse(c - new Vector2(1, 5), 6, 3.5f, OreLight);
    }

    /// <summary>Arbeitsfortschritt 0 bis 1, weich zwischen zwei Ticks.</summary>
    float SmoothProgress(Miner m, int perTick) =>
        Mathf.Max(0, m.Progress - (m.Working ? perTick * (1 - Main.Alpha) : 0)) / Miner.ProgressNeeded;

    // ---- Mine: Bohrturm über offener Kohle, Rutsche zum Band ----

    void DrawMiner(int x, int y, Dir dir, Miner? m)
    {
        var o = new Vector2(x * TileW, y * TileH);
        Box(o + new Vector2(3, 3), new Vector2(2 * TileW - 6, 2 * TileH - 5), 0, BeltHeight, new Color(0.45f, 0.37f, 0.22f));
        o.Y -= BeltHeight; // ab hier auf der Platte, gleich hoch wie ein Band

        bool side = dir is Dir.East or Dir.West;
        var drill = o + (side ? new Vector2(dir == Dir.East ? 44 : 84, 36) : new Vector2(88, 52));
        var from = o + (side ? new Vector2(dir == Dir.East ? 62 : 66, 75) : new Vector2(32, dir == Dir.South ? 40 : 62));
        var to = o + dir switch { Dir.East => new(2 * TileW, 75), Dir.West => new(0, 75), Dir.South => new(32, 2 * TileH), _ => new Vector2(32, 0) };

        if (side) { DrawDerrick(drill, m); DrawChute(from, to, dir, m); }
        else { DrawChute(from, to, dir, m); DrawDerrick(drill, m); }
    }

    void DrawDerrick(Vector2 b, Miner? m)
    {
        bool on = m is { Working: true } && !Main.Paused;
        Ellipse(b, 33, 21, new Color(0.30f, 0.24f, 0.15f));
        Ellipse(b + new Vector2(0, 2), 29, 17, new Color(0.13f, 0.11f, 0.10f));
        foreach (var q in new Vector2[] { new(-15, -3), new(13, -5), new(-7, 9), new(14, 7) }) // Kohle im Bohrloch
        {
            Ellipse(b + q, 8, 6, OreDark);
            Ellipse(b + q - new Vector2(1, 2), 5, 3, OreLight);
        }
        var leg = new Color(0.72f, 0.53f, 0.18f);
        const float top = 42;
        void Leg(int sx, int sy) => DrawLine(b + new Vector2(sx * 27, sy * 16), b + new Vector2(sx * 10, sy * 5 - top), sy < 0 ? leg.Darkened(0.35f) : leg, 5);
        Leg(-1, -1); Leg(1, -1);

        float bob = on ? Mathf.Sin(_time * 5) * 3 : 0;
        var shaft = new Rect2(b.X - 5, b.Y - top, 10, top + bob - 2);
        DrawRect(shaft, Steel.Darkened(0.3f));
        float turn = on ? _time * 22 % 8 : 0;
        for (float d = turn; d < shaft.Size.Y - 5; d += 8) // Bohrgewinde
            DrawLine(shaft.Position + new Vector2(-2, d + 4), shaft.Position + new Vector2(12, d), Steel.Lightened(0.2f), 3);
        var tip = new Vector2(b.X, shaft.End.Y);
        DrawColoredPolygon(new[] { tip + new Vector2(-7, 0), tip + new Vector2(7, 0), tip + new Vector2(0, 9) }, Steel);

        Leg(-1, 1); Leg(1, 1);
        Box(b + new Vector2(-16, -10), new Vector2(32, 20), top - 4, 13, new Color(0.88f, 0.65f, 0.22f)); // Motor
    }

    void DrawChute(Vector2 from, Vector2 to, Dir dir, Miner? m)
    {
        const float h = 26;
        var up = new Vector2(0, -h);
        bool side = dir is Dir.East or Dir.West;
        var w = side ? new Vector2(0, 14) : new Vector2(16, 0);
        var metal = new Color(0.50f, 0.51f, 0.54f);

        if (side) DrawColoredPolygon(new[] { from + w + up, to + w, from + w }, metal.Darkened(0.5f)); // schräge Seitenwand
        DrawColoredPolygon(new[] { from - w + up, to - w, to + w, from + w + up }, metal);
        var inner = w * 0.62f;
        DrawColoredPolygon(new[] { from - inner + up, to - inner, to + inner, from + inner + up }, metal.Darkened(0.28f));
        DrawLine(from - w + up, to - w, metal.Lightened(0.35f), 3);
        DrawLine(from + w + up, to + w, metal.Lightened(0.35f), 3);

        if (m != null)
        {
            // Wartende Kohle staut sich sichtbar auf der Rutsche, frische rutscht nach
            float end = 1;
            for (int i = 0; i < m.Output; i++, end -= 0.24f) DrawItem((from + up).Lerp(to, end));
            float t = (SmoothProgress(m, m.CoalCells * Sim.MinerSpeedPercent) - 0.6f) / 0.4f;
            if (t > 0 && end > 0) DrawItem((from + up).Lerp(to, Mathf.Min(t, end)));
        }

        // Sammeltrichter, aus dem die Rutsche kommt
        var size = side ? new Vector2(24, 34) : new Vector2(38, 22);
        Box(from - size / 2, size, 0, h + 7, new Color(0.62f, 0.46f, 0.18f));
        Ellipse(from - new Vector2(0, h + 7), size.X * 0.38f, size.Y * 0.36f, Dark);
    }

    // ---- Kraftwerk: hinten Kohlebunker mit Trichtern, vorn Isolatoren für die Kabel ----

    static Rect2 Part(Vector2 o, Dir dir, float from, float to, float margin)
    {
        // from und to zählen vom Bunker (0) zur Stromseite (1)
        float w = 3 * TileW, d = 3 * TileH;
        return dir switch
        {
            Dir.East => new Rect2(o.X + from * w, o.Y + margin, (to - from) * w, d - 2 * margin),
            Dir.West => new Rect2(o.X + (1 - to) * w, o.Y + margin, (to - from) * w, d - 2 * margin),
            Dir.South => new Rect2(o.X + margin, o.Y + from * d, w - 2 * margin, (to - from) * d),
            _ => new Rect2(o.X + margin, o.Y + (1 - to) * d, w - 2 * margin, (to - from) * d),
        };
    }

    void DrawPlant(int x, int y, Dir dir, Plant? p)
    {
        var o = new Vector2(x * TileW, y * TileH);
        float load = p == null ? 0 : (float)p.LoadKw / Sim.PlantMaxKw;
        Box(o + new Vector2(3, 3), new Vector2(3 * TileW - 6, 3 * TileH - 5), 0, 4, new Color(0.40f, 0.40f, 0.41f));

        void Bunker()
        {
            DrawFunnels(x, y, dir.Opposite());
            var r = Part(o, dir, 0.09f, 0.34f, 10);
            const float h = 24;
            Box(r.Position, r.Size, 0, h, new Color(0.40f, 0.36f, 0.33f));
            var pit = new Rect2(r.Position - new Vector2(-6, h - 6), r.Size - new Vector2(12, 12));
            DrawRect(pit, Dark); // oben offen, man sieht den Vorrat
            float fill = p == null ? 0 : (float)p.Coal / Plant.CoalCapacity;
            int heaps = Mathf.CeilToInt(fill * 8);
            bool wide = pit.Size.X > pit.Size.Y;
            for (int i = 0; i < heaps; i++)
            {
                var at = pit.Position + (wide ? new Vector2((i / 2 + 0.5f) / 4, (i % 2 + 0.6f) / 2) : new Vector2((i % 2 + 0.5f) / 2, (i / 2 + 0.6f) / 4)) * pit.Size;
                Ellipse(at, 13, 8, OreDark); Ellipse(at - new Vector2(2, 3), 8, 4, OreLight);
            }
        }
        void Hall()
        {
            var r = Part(o, dir, 0.36f, 0.76f, 14);
            const float h = 40;
            Box(r.Position, r.Size, 0, h, new Color(0.47f, 0.44f, 0.42f));
            // Ofenfenster in der Vorderseite, so hell wie die Last
            var glow = new Color(0.14f, 0.12f, 0.12f).Lerp(new Color(0.86f, 0.50f, 0.22f), load == 0 ? 0 : 0.35f + 0.65f * load);
            int n = (int)(r.Size.X / 22);
            for (int i = 0; i < n; i++) DrawRect(new Rect2(r.Position.X + (i + 0.5f) * r.Size.X / n - 6, r.End.Y - 24, 12, 13), glow);
            var c = r.GetCenter() - new Vector2(13, 14);
            Box(c, new Vector2(26, 20), h, 52, new Color(0.52f, 0.42f, 0.38f));
            var top = c + new Vector2(13, 10 - h - 52);
            Ellipse(top, 9, 6, Dark);
            if (load > 0) // Rauch wird mit der Last dichter
                for (int i = 0; i < 4; i++)
                {
                    float t = (_time * 0.35f + i / 4f) % 1;
                    Ellipse(top + new Vector2(t * 26, -4 - t * 58), 7 + t * 13, 6 + t * 10, new Color(0.62f, 0.62f, 0.63f, (0.2f + 0.35f * load) * (1 - t)));
                }
        }
        void Yard()
        {
            var r = Part(o, dir, 0.79f, 0.93f, 12);
            Box(r.Position, r.Size, 0, 12, new Color(0.44f, 0.49f, 0.50f));
            for (int i = 0; i < 3; i++)
            {
                var (cx, cy) = Edge(x, y, 3, dir, i);
                DrawTerminal(cx, cy, dir, Sim.CableAt(cx + dir.Dx(), cy + dir.Dy()) != null && p != null);
            }
        }
        if (dir == Dir.North) { Yard(); Hall(); Bunker(); } // von hinten nach vorn
        else { Bunker(); Hall(); Yard(); }
    }

    /// <summary>Randfeld i einer Gebäudeseite.</summary>
    static (int x, int y) Edge(int x, int y, int n, Dir side, int i) => side switch
    {
        Dir.East => (x + n - 1, y + i), Dir.West => (x, y + i), Dir.South => (x + i, y + n - 1), _ => (x + i, y),
    };

    /// <summary>Trichter an jedem Feld der Bunkerseite. Sie werden zum Bunker hin enger und liegen auf Bandhöhe.</summary>
    void DrawFunnels(int x, int y, Dir side)
    {
        for (int i = 0; i < 3; i++)
        {
            var (cx, cy) = Edge(x, y, 3, side, i);
            var c = CellCenter(cx, cy) - new Vector2(0, BeltHeight);
            Vector2 P(float along, float across) => c + new Vector2((side.Dx() * along + side.Dy() * across) * TileW, (side.Dy() * along + side.Dx() * across) * TileH);
            DrawColoredPolygon(new[] { P(0.5f, -0.42f), P(0.5f, 0.42f), P(0.12f, 0.24f), P(0.12f, -0.24f) }, new Color(0.17f, 0.16f, 0.17f));
            foreach (int s in new[] { -1, 1 })
                DrawLine(P(0.5f, 0.44f * s), P(0.12f, 0.26f * s), Steel, 5);
        }
    }

    /// <summary>Isolator auf einem Mast. Von seiner Spitze hängt eine Leitung zum Kabel, sobald eins anliegt.</summary>
    void DrawTerminal(int cx, int cy, Dir side, bool wired)
    {
        var foot = CellCenter(cx + side.Dx() * 0.22f, cy + side.Dy() * 0.22f);
        DrawRect(new Rect2(foot.X - 9, foot.Y - 4, 18, 8), Steel.Darkened(0.35f));
        DrawRect(new Rect2(foot.X - 3, foot.Y - 34, 6, 34), Steel.Darkened(0.15f));
        for (int k = 0; k < 3; k++) Ellipse(foot - new Vector2(0, 16 + k * 7), 8 - k, 3.5f, Ceramic);
        var tip = foot - new Vector2(0, 36);
        Ellipse(tip, 4, 4, Steel.Lightened(0.2f));
        if (!wired) return;
        var end = CellCenter(cx + side.Dx() * 0.5f, cy + side.Dy() * 0.5f) - new Vector2(0, CableHeight);
        var sag = (tip + end) / 2 + new Vector2(0, 7);
        DrawPolyline(new[] { tip, sag, end }, new Color(0.16f, 0.16f, 0.17f), 4);
        Ellipse(end, 6, 5, Steel.Darkened(0.2f));
    }

    // ---- Firmensitz: geschlossene Halle mit Annahmeluke für Kohle aus dem Rucksack ----

    void DrawHub(int x, int y)
    {
        const float h = 34;
        var o = new Vector2(x * TileW, y * TileH);
        var wall = new Color(0.33f, 0.41f, 0.47f);
        Box(o + new Vector2(10, 12), new Vector2(172, 122), 0, h, wall);
        Box(o + new Vector2(36, 34), new Vector2(120, 60), h, 26, wall.Lightened(0.14f));
        DrawString(ThemeDB.FallbackFont, o + new Vector2(36, 70 - h - 26), "FIRMA", HorizontalAlignment.Center, 120, 20, new Color(0.90f, 0.92f, 0.93f));
        float ground = o.Y + 134;
        for (int i = 0; i < 2; i++) DrawRect(new Rect2(o.X + 22 + i * 26, ground - 25, 16, 12), new Color(0.62f, 0.66f, 0.62f));
        // offene Luke, davor ein Tresen mit Waage und etwas Kohle
        DrawRect(new Rect2(o.X + 96, ground - 28, 66, 20), Dark);
        DrawRect(new Rect2(o.X + 92, ground - 33, 74, 5), Steel);
        Box(new Vector2(o.X + 92, ground - 4), new Vector2(74, 14), 0, 9, new Color(0.50f, 0.42f, 0.32f));
        Ellipse(new Vector2(o.X + 128, ground - 5), 17, 5, Steel.Lightened(0.1f));
        Ellipse(new Vector2(o.X + 124, ground - 9), 7, 5, OreDark); Ellipse(new Vector2(o.X + 133, ground - 8), 6, 4, OreLight);
    }
}
