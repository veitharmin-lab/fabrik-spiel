using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Formen von Mine, Schmelzofen und Basis. Regel fürs ganze Spiel: Anschlüsse und Funktion
/// zeigt die Form (Rutsche, Trichter, Rollenbahn, Klappe), nie ein aufgemalter Pfeil.
/// </summary>
public partial class WorldView
{
    enum Port { None, Closed, In, Out }

    static readonly Color OreDark = new(0.30f, 0.40f, 0.52f), OreLight = new(0.52f, 0.64f, 0.76f);
    static readonly Color Steel = new(0.56f, 0.57f, 0.60f), Dark = new(0.07f, 0.06f, 0.07f);

    const float Inset = 14, Back = 16, Front = 12, Hood = 22, PortWidth = 36;
    const float Bay = 26; // so tief ist die Ausgabe in die Halle eingeschnitten

    void DrawItem(ItemType type, Vector2 c)
    {
        Ellipse(c + new Vector2(3, 3), 10, 6, ShadowColor);
        if (type == ItemType.IronOre)
        {
            Ellipse(c - new Vector2(0, 2), 9, 7, OreDark);
            Ellipse(c - new Vector2(1, 5), 6, 3.5f, OreLight);
        }
        else Box(c - new Vector2(10, 5), new Vector2(20, 10), 0, 5, new Color(0.80f, 0.83f, 0.87f));
    }

    /// <summary>Arbeitsfortschritt 0 bis 1, weich zwischen zwei Ticks.</summary>
    float SmoothProgress(Machine m, int perTick) =>
        Mathf.Max(0, m.Progress - (m.Working ? perTick * (1 - Main.Alpha) : 0)) / m.ProgressNeeded;

    // ---- Mine: Bohrturm über offenem Erz, Rutsche zum Band ----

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
        foreach (var q in new Vector2[] { new(-15, -3), new(13, -5), new(-7, 9), new(14, 7) }) // Erz im Bohrloch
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
            // Wartendes Erz staut sich sichtbar auf der Rutsche, frisches rutscht nach
            float end = 1;
            for (int i = 0; i < m.Output; i++, end -= 0.24f) DrawItem(ItemType.IronOre, (from + up).Lerp(to, end));
            float t = (SmoothProgress(m, m.OreCells * Sim.MinerSpeedPercent) - 0.6f) / 0.4f;
            if (t > 0 && end > 0) DrawItem(ItemType.IronOre, (from + up).Lerp(to, Mathf.Min(t, end)));
        }

        // Sammeltrichter, aus dem die Rutsche kommt
        var size = side ? new Vector2(24, 34) : new Vector2(38, 22);
        Box(from - size / 2, size, 0, h + 7, new Color(0.62f, 0.46f, 0.18f));
        Ellipse(from - new Vector2(0, h + 7), size.X * 0.38f, size.Y * 0.36f, Dark);
    }

    // ---- Hallen mit Anschlüssen: Schmelzofen und Basis ----

    static (int x, int y) Inner(int x, int y, int n, Dir side, int i) => side switch
    {
        Dir.East => (x + n - 1, y + i), Dir.West => (x, y + i), Dir.South => (x + i, y + n - 1), _ => (x + i, y),
    };

    /// <summary>Liefert der Nachbar an dieser Stelle in das Gebäude hinein?</summary>
    bool Delivers(int x, int y, int n, Dir side, int i)
    {
        var (cx, cy) = Inner(x, y, n, side, i);
        return FeedsFrom(cx, cy, side);
    }

    Port PortAt(EntityKind kind, int x, int y, int n, Dir dir, Dir side, int i)
    {
        var (cx, cy) = Inner(x, y, n, side, i);
        bool exit = side == dir && World.OutputCell(x, y, n, dir) == (cx + side.Dx(), cy + side.Dy());
        if (kind == EntityKind.Hub) return exit && Sim.Market.Open ? Port.Out : Port.In; // nimmt überall an
        if (exit) return Port.Out;
        if (Delivers(x, y, n, side, i)) return Port.In;
        return side == dir ? Port.None : Port.Closed;
    }

    /// <summary>
    /// Halle mit einem möglichen Anschluss je Randfeld. Eingang = Trichter vor offenem Tor,
    /// Ausgang = gerade Rollenbahn mit Ware, unbenutzter Eingang = geschlossene Klappe.
    /// </summary>
    void DrawHall(EntityKind kind, int x, int y, Dir dir, float h, Color color, int waiting, float slide)
    {
        int n = World.SizeOf(kind);
        var o = new Vector2(x * TileW, y * TileH);
        float w = n * TileW, d = n * TileH;
        Port At(Dir side, int i) => PortAt(kind, x, y, n, dir, side, i);

        // Die Ausgabe sitzt in einer offenen Nische mit langer Rollenbahn, damit sie sofort auffällt.
        // Nutzt ein Band von vorn genau diese Ecke, bleibt die Ecke stehen.
        int corner = dir == Dir.East ? n - 1 : 0;
        bool sideBay = dir is Dir.East or Dir.West && At(dir, n - 1) == Port.Out && !Delivers(x, y, n, Dir.South, corner);

        DrawRect(new Rect2(o.X + 5, o.Y + 6, w - 10, d - 8), new Color(0.24f, 0.23f, 0.22f)); // Fundament

        // Hinten: Aussparungen im Dach, sonst wären Anschlüsse vom Gebäude verdeckt
        float notch = At(Dir.North, 0) == Port.Out ? 60 : 44;
        for (int i = 0; i < n; i++)
            if (At(Dir.North, i) is Port.In or Port.Out)
            {
                var r = new Rect2(o.X + i * TileW + 14, o.Y - BeltHeight, PortWidth, notch);
                DrawApron(r, Dir.North, At(Dir.North, i));
                DrawPortItem(x, y, n, Dir.North, i, At(Dir.North, i), waiting, slide);
            }
        float left = o.X + Inset, right = o.X + w - Inset, roofTop = o.Y + Back - h, roofEnd = o.Y + d - Front - h, cut = o.Y + notch - h;
        float cursor = left;
        for (int i = 0; i <= n; i++)
        {
            bool open = i < n && At(Dir.North, i) is Port.In or Port.Out;
            if (i < n && !open) continue;
            float until = i == n ? right : o.X + i * TileW + 14;
            DrawRect(new Rect2(cursor, roofTop, until - cursor, cut - roofTop), color);
            cursor = until + PortWidth;
        }
        DrawRect(new Rect2(left, cut, right - left, roofEnd - cut), color);
        DrawRect(new Rect2(left, roofEnd, right - left, h), color.Darkened(0.38f));
        DrawRect(new Rect2(left, roofEnd, right - left, 2), color.Lightened(0.25f));
        for (int i = 0; i < n; i++)
        {
            float px = o.X + i * TileW + 14;
            if (At(Dir.North, i) is Port.In or Port.Out)
                Box(new Vector2(px - 3, o.Y + notch - 2), new Vector2(PortWidth + 6, 12), h, 5, color.Lightened(0.12f), 0.8f);
            else if (At(Dir.North, i) == Port.Closed)
                Box(new Vector2(px + 4, o.Y + Back), new Vector2(PortWidth - 8, 7), h, 3, Steel.Darkened(0.15f));
        }

        if (sideBay)
        {
            float bx = dir == Dir.East ? right - Bay : left, g = o.Y + (n - 1) * TileH;
            DrawRect(new Rect2(bx, g - h, Bay, h), color.Darkened(0.45f)); // Rückwand der Nische
            DrawRect(new Rect2(bx, g - h, Bay, 2), color.Lightened(0.25f));
            DrawRect(new Rect2(bx, g, Bay, TileH - Front), new Color(0.24f, 0.23f, 0.22f));
        }

        // Seiten: Vordach über dem Tor, davor Trichter oder Rollenbahn
        foreach (var side in new[] { Dir.West, Dir.East })
            for (int i = 0; i < n; i++)
            {
                var port = At(side, i);
                if (port == Port.None) continue;
                bool east = side == Dir.East;
                float ly = o.Y + i * TileH + 7 - BeltHeight, wall = east ? right : left, depth = Inset;
                if (port == Port.Out && sideBay) { wall += east ? -Bay : Bay; depth += Bay; }
                if (port == Port.Closed)
                {
                    Box(new Vector2(east ? wall : wall - 5, ly + 10), new Vector2(5, TileH - 20), BeltHeight, 12, Steel.Darkened(0.15f));
                    continue;
                }
                DrawApron(new Rect2(east ? wall - Hood : o.X, ly, depth + Hood, TileH - 14), side, port);
                DrawPortItem(x, y, n, side, i, port, waiting, slide);
                float hx = east ? wall - Hood : wall - 2;
                DrawRect(new Rect2(east ? wall - 1 : wall - 5, ly, 6, TileH - 14), Dark); // dunkles Tor
                Box(new Vector2(hx, ly + BeltHeight - 2), new Vector2(Hood + 2, TileH - 10), 11, 14, color.Lightened(0.12f), 0.8f);
            }

        // Vorn: Tore in der sichtbaren Wand
        float ground = o.Y + d - Front;
        for (int i = 0; i < n; i++)
        {
            var port = At(Dir.South, i);
            if (port == Port.None) continue;
            if (sideBay && i == corner) continue;
            float foot = ground - (port == Port.Out ? Bay : 0);
            var gate = new Rect2(o.X + i * TileW + 14, foot - 25, PortWidth, 25);
            if (port == Port.Out)
            {
                DrawRect(new Rect2(gate.Position.X - 3, foot - h, PortWidth + 6, h + Bay), color.Darkened(0.45f));
                DrawRect(new Rect2(gate.Position.X - 3, foot - h, PortWidth + 6, 2), color.Lightened(0.25f));
            }
            DrawRect(gate.Grow(2), color.Darkened(0.6f));
            if (port == Port.Closed)
            {
                DrawRect(gate, Steel.Darkened(0.3f));
                for (int k = 5; k < 25; k += 5) DrawRect(new Rect2(gate.Position.X, gate.Position.Y + k, PortWidth, 1), Steel.Darkened(0.55f));
                continue;
            }
            DrawRect(gate, Dark);
            DrawApron(new Rect2(gate.Position.X, foot - 12, PortWidth, ground - foot + Front + 12 - BeltHeight), Dir.South, port);
            DrawPortItem(x, y, n, Dir.South, i, port, waiting, slide);
            DrawRect(new Rect2(gate.Position, new Vector2(PortWidth, 11)), Dark); // Ware verschwindet im Dunkeln
            DrawRect(new Rect2(gate.Position.X - 2, gate.Position.Y - 5, PortWidth + 4, 5), color.Lightened(0.12f));
        }
    }

    /// <summary>Fläche vor dem Tor. Ein Eingang wird zum Tor hin enger, ein Ausgang ist eine gerade Rollenbahn.</summary>
    void DrawApron(Rect2 r, Dir side, Port port)
    {
        bool alongX = side is Dir.East or Dir.West;
        DrawRollers(r, alongX, port == Port.In ? 0.62f : 1);
        var rail = Steel.Lightened(0.1f);
        // a = Außenkante, b = Tor, across = quer zur Laufrichtung
        var mid = r.GetCenter();
        var outward = new Vector2(side.Dx(), side.Dy()) * r.Size / 2;
        var across = alongX ? new Vector2(0, r.Size.Y / 2) : new Vector2(r.Size.X / 2, 0);
        var a = mid + outward;
        float reach = port == Port.In ? Inset : side switch { Dir.South => r.Size.Y - 12, Dir.North => r.Size.Y, _ => r.Size.X - Hood };
        var b = a - new Vector2(side.Dx(), side.Dy()) * reach;
        float narrow = port == Port.In ? 0.55f : 1;
        foreach (int s in new[] { -1, 1 })
            if (port == Port.In)
                DrawColoredPolygon(new[] { a + across * s * 1.12f, b + across * s * 1.12f, b + across * s * narrow }, rail);
            else
                DrawLine(a + across * s, b + across * s, rail, 4);
    }

    /// <summary>Ware im Anschluss: läuft ins Tor hinein oder schiebt sich heraus und stapelt sich bei Stau.</summary>
    void DrawPortItem(int x, int y, int n, Dir side, int i, Port port, int waiting, float slide)
    {
        var (ix, iy) = Inner(x, y, n, side, i);
        if (port == Port.In)
        {
            if (Sim.At(ix + side.Dx(), iy + side.Dy()) is Belt b && b.Dir == side.Opposite())
                foreach (var it in b.Items)
                    if (it.Pos > Belt.Length / 2) DrawItem(it.Type, ItemPosition(b, it, Main.Alpha, ReachInto(b)));
            return;
        }
        var edge = CellCenter(ix + side.Dx() * 0.5f, iy + side.Dy() * 0.5f) - new Vector2(0, BeltHeight);
        for (int k = 0; k < Mathf.Min(waiting, 4); k++) // Stapel zeigt den Stau
            DrawItem(ItemType.IronPlate, edge - new Vector2(side.Dx() * 10, side.Dy() * 5 + k * 6));
        if (waiting == 0 && slide > 0)
            DrawItem(ItemType.IronPlate, edge - new Vector2(side.Dx(), side.Dy()) * (side is Dir.South ? 51 : side is Dir.North ? 40 : 52) * (1 - slide));
    }

    /// <summary>Wie weit Ware vom Band aus noch ins Gebäude hinein gezeichnet wird, in Feldern.</summary>
    float ReachInto(Belt b)
    {
        var next = Sim.At(b.X + b.Dir.Dx(), b.Y + b.Dir.Dy());
        return next is Smelter or Hub ? (b.Dir is Dir.East or Dir.West ? 0.375f : 0.5f) : 0;
    }

    void DrawSmelter(int x, int y, Dir dir, Smelter? m)
    {
        bool on = m is { Working: true } && !Main.Paused;
        float slide = m == null ? 0 : (SmoothProgress(m, Sim.SmelterSpeedPercent) - 0.4f) / 0.6f;
        const float h = 32;
        DrawHall(EntityKind.Smelter, x, y, dir, h, new Color(0.52f, 0.43f, 0.40f), m?.Output ?? 0, slide);

        // Schmelzturm mit Glut, raucht nur bei der Arbeit
        var o = new Vector2(x * TileW, y * TileH);
        float glow = on ? 0.8f + 0.2f * Mathf.Sin(_time * 9) : 0;
        var fire = new Color(0.15f + 0.85f * glow, 0.08f + 0.44f * glow, 0.07f);
        Box(o + new Vector2(55, 40), new Vector2(28, 22), h, 34, new Color(0.42f, 0.34f, 0.33f));
        var top = o + new Vector2(69, 51 - h - 34);
        Ellipse(top, 12, 8, Dark);
        Ellipse(top + new Vector2(0, 1), 9, 5, fire);
        DrawRect(new Rect2(o.X + 60, o.Y + 62 - h - 22, 18, 16), Dark);
        DrawRect(new Rect2(o.X + 62, o.Y + 62 - h - 20, 14, 12), fire);
        if (!on) return;
        for (int i = 0; i < 3; i++)
        {
            float t = (_time * 0.6f + i / 3f) % 1;
            Ellipse(top + new Vector2(t * 14, -4 - t * 46), 7 + t * 10, 6 + t * 8, new Color(0.75f, 0.75f, 0.75f, 0.35f * (1 - t)));
        }
    }

    void DrawHub(int x, int y)
    {
        const float h = 32;
        DrawHall(EntityKind.Hub, x, y, Dir.East, h, new Color(0.24f, 0.38f, 0.50f), Sim.Hub.Stock, 0);
        var o = new Vector2(x * TileW, y * TileH);
        Box(o + new Vector2(50, 50), new Vector2(92, 60), h, 34, new Color(0.32f, 0.55f, 0.72f));
        var mid = o + new Vector2(96, 80 - h - 34);
        Ellipse(mid, 34, 20, new Color(0.16f, 0.26f, 0.34f));
        DrawString(ThemeDB.FallbackFont, mid + new Vector2(-40, 7), "BASIS", HorizontalAlignment.Center, 80, 19, new Color(0.95f, 0.97f, 1));
    }
}
