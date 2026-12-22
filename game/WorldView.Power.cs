using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kabel und Stadt. Ob etwas läuft, zeigen Bewegung, Dicke und Farbe des Materials, keine Symbole.
public partial class WorldView
{
    const float CableHeight = 4;
    static readonly Color Sheath = new(0.15f, 0.15f, 0.16f);

    /// <summary>
    /// Offene Litze in einer Gummihülle.
    /// Tot: grau, dünn und still. Unter Spannung ohne Abnehmer: matt gefärbt und still.
    /// Läuft: helle Abschnitte wandern in Stromrichtung, mehr Strom macht sie länger und das Kabel dicker.
    /// An der Grenze: prall, durchgehend hell, und es zittert.
    /// </summary>
    void DrawCable(int x, int y, Cable? c, float alpha)
    {
        float old = _alpha; _alpha = alpha;
        var state = c?.State ?? CableState.Dead;
        float load = c == null ? 0 : Mathf.Min(1, (float)c.LoadKw / Sim.CableMaxKw);
        bool strained = state == CableState.Strained;
        float width = 6 + 7 * load;
        var core = state switch
        {
            CableState.Dead => new Color(0.38f, 0.38f, 0.38f),
            CableState.Idle => new Color(0.46f, 0.38f, 0.27f),
            CableState.Flowing => new Color(0.60f, 0.45f, 0.23f),
            _ => new Color(0.86f, 0.55f, 0.26f),
        };
        var bright = strained ? new Color(1, 0.86f, 0.62f) : new Color(0.93f, 0.76f, 0.44f);
        float phase = (float)((Sim.Tick + Main.Alpha) / World.TicksPerSecond * 0.9 % 1) * 0.5f;

        var mid = CellCenter(x, y) - new Vector2(0, CableHeight);
        if (strained && !Main.Paused) mid += new Vector2(Mathf.Sin(_time * 47 + x * 3), Mathf.Cos(_time * 53 + y * 5)) * 1.3f;
        int links = 0;
        for (int pass = 0; pass < 3; pass++) // erst Schatten, dann Hülle, dann Litze, damit Ecken sauber verschmelzen
        {
            links = 0;
            for (int i = 0; i < 4; i++)
            {
                var d = (Dir)i;
                if (!Sim.Links(x, y, d)) continue;
                links++;
                var end = CellCenter(x + d.Dx() * 0.5f, y + d.Dy() * 0.5f) - new Vector2(0, CableHeight);
                if (pass == 0) { DrawLine(mid + new Vector2(2, 6), end + new Vector2(2, 6), ShadowColor, width + 5); continue; }
                if (pass == 1) { DrawLine(mid, end, Sheath, width + 6); continue; }
                DrawLine(mid, end, core, width);
                int flow = c?.FlowTo(d) ?? 0;
                if (flow == 0) continue;
                // Weg über das Feld: 0 bis 0,5 herein, 0,5 bis 1 hinaus. Alle halben Felder beginnt ein heller Abschnitt.
                float length = 0.07f + 0.38f * Mathf.Min(1, Math.Abs(flow) / (float)Sim.CableMaxKw);
                float from = flow > 0 ? 0.5f : 0;
                for (float s = phase - 0.5f; s < 1; s += 0.5f)
                {
                    float a = Mathf.Max(s, from), b = Mathf.Min(s + length, from + 0.5f);
                    if (b <= a) continue;
                    Vector2 At(float t) => flow > 0 ? mid.Lerp(end, (t - 0.5f) * 2) : end.Lerp(mid, t * 2);
                    DrawLine(At(a), At(b), bright, width * 0.55f);
                }
            }
            if (pass == 1) Ellipse(mid, width / 2 + 3, width / 2 + 3, Sheath);
            if (pass == 2) Ellipse(mid, width / 2, width / 2, core);
        }
        if (links <= 1) // loses Ende: blanker Stecker
        {
            Ellipse(mid, width / 2 + 4, width / 2 + 3, Steel.Darkened(0.35f));
            Ellipse(mid - new Vector2(0, 1), width / 2 + 1, width / 2, Steel);
        }
        _alpha = old;
    }

    // ---- Stadt ----

    static readonly Color[] Roofs = { new(0.50f, 0.36f, 0.32f), new(0.44f, 0.42f, 0.41f), new(0.42f, 0.45f, 0.40f), new(0.52f, 0.45f, 0.36f) };

    void DrawCity(City city)
    {
        var o = new Vector2(city.X * TileW, city.Y * TileH);
        var size = new Vector2(City.Cells * TileW, City.Cells * TileH);
        DrawRect(new Rect2(o, size), new Color(0.35f, 0.37f, 0.31f));
        DrawRect(new Rect2(o + new Vector2(TileW - 14, TileH - 11), size - new Vector2(2 * TileW - 28, 2 * TileH - 22)), new Color(0.38f, 0.38f, 0.38f));

        // Trafohäuschen in der Mitte jeder Seite, dort schließen Kabel an
        void Station(Dir side)
        {
            bool tall = side is Dir.East or Dir.West;
            var c = o + size / 2 + new Vector2(side.Dx() * (size.X - TileW), side.Dy() * (size.Y - TileH)) / 2;
            var box = tall ? new Vector2(24, 2.6f * TileH) : new Vector2(2.7f * TileW, 18);
            Box(c - box / 2, box, 0, 12, new Color(0.44f, 0.49f, 0.50f));
            for (int i = 2; i <= 4; i++)
            {
                var (cx, cy) = Edge(city.X, city.Y, City.Cells, side, i);
                DrawTerminal(cx, cy, side, Sim.Wired(cx, cy, side));
            }
        }
        Station(Dir.North); Station(Dir.West); Station(Dir.East);
        for (int lot = 0; lot < City.LotCount; lot++) DrawHouse(city, lot, o);
        Station(Dir.South);
    }

    void DrawHouse(City city, int lot, Vector2 o)
    {
        int lx = lot % City.LotsPerSide, ly = lot / City.LotsPerSide, floors = city.Floors(lot);
        var p = o + new Vector2((lx + 1) * TileW, (ly + 1) * TileH);
        if (floors == 0)
        {
            DrawRect(new Rect2(p + new Vector2(7, 6), new Vector2(TileW - 14, TileH - 12)), new Color(0.37f, 0.40f, 0.32f)); // freies Grundstück
            return;
        }
        int litFloors = city.LitFloors(lot);
        bool lit = litFloors > 0;
        const float floor = 15;
        float w = TileW - 18, h = floors * floor;
        var at = p + new Vector2(9, 12);
        var roof = Roofs[(lot * 7 + lx) % Roofs.Length];
        if (!lit) roof = roof.Lerp(new Color(0.10f, 0.12f, 0.16f), 0.62f);
        DrawColoredPolygon(new[] { at + new Vector2(w, 0), at + new Vector2(w + h * 0.35f, 8), at + new Vector2(w + h * 0.35f, 30), at + new Vector2(w, 30) }, ShadowColor);
        if (lit) Ellipse(at + new Vector2(w / 2, 34), w * 0.62f, 9, new Color(0.95f, 0.80f, 0.50f, 0.22f)); // Licht auf dem Gehweg
        Box(at, new Vector2(w, 30), 0, h, roof, 0.78f);
        for (int f = 0; f < floors; f++)
            for (int i = 0; i < 3; i++)
                DrawRect(new Rect2(at.X + 6 + i * 13, at.Y + 30 - (f + 1) * floor + 4, 8, 8), f < litFloors ? new Color(0.97f, 0.84f, 0.55f) : new Color(0.07f, 0.08f, 0.11f));
    }
}
