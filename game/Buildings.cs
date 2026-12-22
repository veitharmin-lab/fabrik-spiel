using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Mine, Kraftwerk und Firmensitz. Regel fürs ganze Spiel: Anschlüsse und Funktion
/// zeigt die Form (Rutsche, Trichter, Isolatoren), nie ein aufgemalter Pfeil.
/// </summary>
public partial class WorldView
{
    static readonly Vector2 CellHalf = new(TileW / 2, TileH / 2);

    /// <summary>c ist die Mitte des Kohlestücks.</summary>
    void DrawItem(Vector2 c)
    {
        Pic(Atlas.CoalShadow, c - CellHalf);
        Pic(Atlas.Coal, c - CellHalf);
    }

    /// <summary>Arbeitsfortschritt 0 bis 1, weich zwischen zwei Ticks.</summary>
    float SmoothProgress(Miner m, int perTick) =>
        Mathf.Max(0, m.Progress - (m.Working ? perTick * (1 - Main.Alpha) : 0)) / Miner.ProgressNeeded;

    // ---- Mine: Förderturm mit Rad, Rutsche zum Band ----

    void DrawMiner(Vector2 o, Dir dir, Miner? m)
    {
        // Das Rad dreht nur, solange gefördert wird, und bleibt sonst stehen, wo es war
        int frame = m == null ? 0 : (int)(SmoothProgress(m, m.CoalCells * Sim.MinerSpeedPercent) * 12) % 6;
        Pic(Atlas.Mine[(int)dir][frame], o);
        if (m == null) return;

        var (from, to) = dir switch
        {
            Dir.East => (new Vector2(87, 55), new Vector2(130, 63)),
            Dir.West => (new Vector2(41, 55), new Vector2(-2, 63)),
            Dir.South => (new Vector2(32, 35), new Vector2(32, 90)),
            _ => (new Vector2(32, 24), new Vector2(32, -14)),
        };
        // Wartende Kohle staut sich sichtbar auf der Rutsche, frische rutscht nach
        float end = 1 - 0.24f * m.Output;
        float t = (SmoothProgress(m, m.CoalCells * Sim.MinerSpeedPercent) - 0.6f) / 0.4f;
        if (t > 0 && end > 0) DrawItem(o + from.Lerp(to, Mathf.Min(t, end)));
        for (int i = m.Output - 1; i >= 0; i--) DrawItem(o + from.Lerp(to, 1 - 0.24f * i));
    }

    // ---- Kraftwerk: hinten Kohlebunker mit Trichtern, vorn Isolatoren für die Kabel ----

    void DrawPlant(Vector2 o, Dir dir, Plant? p)
    {
        int d = (int)dir;
        Pic(Atlas.Plant[d], o);
        if (p == null) return;
        if (p.Coal > 0) Pic(Atlas.PlantStock[d][Math.Min(3, (p.Coal * 4 - 1) / Plant.CoalCapacity)], o);
        float load = (float)p.LoadKw / Sim.PlantMaxKw;
        if (load > 0)
        {
            Pic(Atlas.PlantGlow[d][Math.Clamp(Mathf.CeilToInt(load * 3) - 1, 0, 2)], o);
            DrawSmoke(o + dir switch { Dir.East => new Vector2(127, -80), Dir.West => new(65, -80), Dir.South => new(168, -34), _ => new(116, -4) }, load);
        }
        DrawLeads(p.X, p.Y, 3, dir, 0);
    }

    /// <summary>Rauch wird mit der Last dichter.</summary>
    void DrawSmoke(Vector2 mouth, float load)
    {
        const int puffs = 8;
        int shown = 3 + Mathf.RoundToInt(5 * load);
        for (int i = 0; i < puffs; i++)
        {
            if (i * 5 % puffs >= shown) continue; // verteilt auslassen, damit keine Lücke entsteht
            float t = (_time * 0.22f + (float)i / puffs) % 1;
            Pic(Atlas.Smoke[(int)(t * 6)], mouth + new Vector2(t * 60, -4 - t * (75 + 40 * t)), new Color(1, 1, 1, Mathf.Min(1, (1 - t) * 2.5f)));
        }
    }

    /// <summary>Kurze Leitungen vom Isolator zu jedem anliegenden Kabel.</summary>
    void DrawLeads(int x, int y, int size, Dir side, int skip)
    {
        for (int i = skip; i < size - skip; i++)
        {
            var (cx, cy) = Edge(x, y, size, side, i);
            if (Sim.Wired(cx, cy, side)) Pic(Atlas.Lead[(int)side], new Vector2(cx * TileW, cy * TileH));
        }
    }

    /// <summary>Randfeld i einer Gebäudeseite.</summary>
    static (int x, int y) Edge(int x, int y, int n, Dir side, int i) => side switch
    {
        Dir.East => (x + n - 1, y + i), Dir.West => (x, y + i), Dir.South => (x + i, y + n - 1), _ => (x + i, y),
    };

    // ---- Firmensitz: Halle mit Annahmeluke für Kohle aus dem Rucksack ----

    static readonly string[] Sign =
    {
        "####  #  ####   #   #   ### ",
        "#     #  #   #  ## ##  #   #",
        "###   #  ####   # # #  #####",
        "#     #  #  #   #   #  #   #",
        "#     #  #   #  #   #  #   #",
    };

    void DrawHub(Vector2 o)
    {
        Pic(Atlas.Hub, o);
        var at = o + Atlas.Hub.Offset + new Vector2(32, 37) * Atlas.Scale; // leeres Schild an der Halle
        for (int y = 0; y < Sign.Length; y++)
            for (int x = 0; x < Sign[y].Length; x++)
                if (Sign[y][x] == '#') DrawRect(new Rect2(at + new Vector2(x, y) * Atlas.Scale, Vector2.One * Atlas.Scale), new Color(0.84f, 0.83f, 0.76f));
    }
}
