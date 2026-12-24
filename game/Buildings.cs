using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Mine und Kraftwerk. Regel fürs ganze Spiel: Anschlüsse und Funktion
/// zeigt die Form (Rutsche, Trichter, Isolatoren), nie ein aufgemalter Pfeil.
/// </summary>
public partial class WorldView
{
    static readonly Vector2 CellHalf = new(TileW / 2, TileH / 2);

    /// <summary>c ist die Mitte des Kohlestücks.</summary>
    void DrawItem(ItemType type, Vector2 c)
    {
        bool dust = type == ItemType.Dust;
        Pic(dust ? Atlas.DustShadow : Atlas.CoalShadow, c - CellHalf);
        Pic(dust ? Atlas.Dust : Atlas.Coal, c - CellHalf);
    }

    /// <summary>Arbeitsfortschritt 0 bis 1, weich zwischen zwei Ticks.</summary>
    float SmoothProgress(Miner m, int perTick) =>
        Mathf.Max(0, m.Progress - (m.Working ? perTick * (1 - Main.Alpha) : 0)) / Miner.ProgressNeeded;

    // ---- Mine: Förderturm mit Rad, Rutsche zum Band ----

    void DrawMiner(Vector2 o, Dir dir, Miner? m)
    {
        // Das Rad dreht nur, solange gefördert wird, und bleibt sonst stehen, wo es war
        int frame = m == null ? 0 : (int)(SmoothProgress(m, Sim.MinerStep(m)) * 12) % 6;
        Pic(Atlas.Mine[(int)dir][frame], o);
        if (m == null) return;
        if (OnPole(m)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Miner, dir));

        DrawChute(o, dir, ItemType.Coal, m.Output, SmoothProgress(m, Sim.MinerStep(m)));
    }

    /// <summary>Wartende Ware staut sich sichtbar auf der Rutsche, frische rutscht nach.</summary>
    void DrawChute(Vector2 o, Dir dir, ItemType type, int waiting, float progress)
    {
        var (from, to) = dir switch
        {
            Dir.East => (new Vector2(87, 55), new Vector2(130, 63)),
            Dir.West => (new Vector2(41, 55), new Vector2(-2, 63)),
            Dir.South => (new Vector2(32, 35), new Vector2(32, 90)),
            _ => (new Vector2(32, 24), new Vector2(32, -14)),
        };
        waiting = Math.Min(waiting, 4); // mehr passt nicht darauf
        float end = 1 - 0.24f * waiting;
        float t = (progress - 0.6f) / 0.4f;
        if (t > 0 && end > 0) DrawItem(type, o + from.Lerp(to, Mathf.Min(t, end)));
        for (int i = waiting - 1; i >= 0; i--) DrawItem(type, o + from.Lerp(to, 1 - 0.24f * i));
    }

    // ---- Kohlemühle: hinten der Trog, in der Mitte die Trommel, vorn dieselbe Rutsche wie bei der Mine ----

    void DrawMill(Vector2 o, Dir dir, Mill? m)
    {
        int d = (int)dir;
        float progress = m == null ? 0 : Mathf.Max(0, m.Progress - (m.Working ? Sim.MillStep(m) * (1 - Main.Alpha) : 0)) / Mill.ProgressNeeded;
        // Ein Stück braucht nur zwei Drittel einer Sekunde, deshalb eine Umdrehung auf zwei Stück
        int frame = m == null ? 0 : (int)((m.Turns + progress) * 3) % 6;
        Pic(Atlas.Mill[d][frame], o);
        if (m == null) return;
        if (m.Input > 0) Pic(Atlas.MillStock[d][Math.Min(2, (m.Input * 3 - 1) / MillRules.Capacity)], o);
        if (OnPole(m)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Mill, dir));
        DrawChute(o, dir, ItemType.Dust, m.Output, progress);
    }

    // ---- Labor: kein Ein- oder Ausgang, nur der Isolator auf dem Dach. Licht heißt, es kommt Strom an ----

    void DrawLab(Vector2 o, Lab? l)
    {
        Pic(Atlas.Lab, o);
        if (l == null) return;
        if (l.Power > 0) Pic(Atlas.LabLight, o, _daylight.Bright);
        if (OnPole(l)) Pic(Atlas.RoofInsulator, o + LabRoof);
    }

    // ---- Kraftwerk 2: zwei Kammern, untere Ofenreihe für Kohle, obere für Staub ----

    void DrawPlant2(Vector2 o, Dir dir, Plant? p)
    {
        int d = (int)dir;
        Pic(Atlas.Plant2[d], o);
        if (p == null) return;
        int Level(int n) => Math.Min(3, (n * 4 - 1) / p.Spec.Capacity);
        if (p.Coal > 0) Pic(Atlas.Plant2Coal[d][Level(p.Coal)], o);
        if (p.Dust > 0) Pic(Atlas.Plant2Dust[d][Level(p.Dust)], o);
        float load = (float)p.LoadKw / Sim.MaxKwOf(p);
        if (p.AvailableKw > 0) Pic((p.Fuel == ItemType.Dust ? Atlas.Plant2Burner : Atlas.Plant2Glow)[d][Math.Clamp(Mathf.CeilToInt(load * 3) - 1, 0, 2)], o, _daylight.Bright);
        if (load > 0)
        {
            var (a, b) = dir switch
            {
                Dir.East => (new Vector2(190, -84), new Vector2(218, -66)),
                Dir.West => (new Vector2(66, -84), new Vector2(38, -66)),
                Dir.South => (new Vector2(212, 6), new Vector2(238, 6)),
                _ => (new Vector2(134, 14), new Vector2(160, 14)),
            };
            DrawSmoke(o + a, load);
            DrawSmoke(o + b, load, 0.37f);
        }
        DrawLeads(p.X, p.Y, p.Size, dir);
    }

    // ---- Kraftwerk: hinten Kohlebunker mit Trichtern, vorn Isolatoren für die Kabel ----

    void DrawPlant(Vector2 o, Dir dir, Plant? p)
    {
        int d = (int)dir;
        Pic(Atlas.Plant[d], o);
        if (p == null) return;
        if (p.Coal > 0) Pic(Atlas.PlantStock[d][Math.Min(3, (p.Coal * 4 - 1) / Plant.CoalCapacity)], o);
        float load = (float)p.LoadKw / Sim.PlantMaxKw;
        // Glut ohne Rauch: Der Ofen ist an, aber niemand nimmt Strom ab
        if (p.AvailableKw > 0) Pic(Atlas.PlantGlow[d][Math.Clamp(Mathf.CeilToInt(load * 3) - 1, 0, 2)], o, _daylight.Bright);
        if (load > 0)
        {
            DrawSmoke(o + dir switch { Dir.East => new Vector2(127, -80), Dir.West => new(65, -80), Dir.South => new(168, -34), _ => new(128, -4) }, load);
        }
        DrawLeads(p.X, p.Y, p.Size, dir);
    }

    /// <summary>Rauch wird mit der Last dichter.</summary>
    void DrawSmoke(Vector2 mouth, float load, float phase = 0)
    {
        const int puffs = 8;
        int shown = 3 + Mathf.RoundToInt(5 * load);
        for (int i = 0; i < puffs; i++)
        {
            if (i * 5 % puffs >= shown) continue; // verteilt auslassen, damit keine Lücke entsteht
            float t = (_time * 0.22f + (float)i / puffs + phase) % 1;
            Pic(Atlas.Smoke[(int)(t * 6)], mouth + new Vector2(t * 60, -4 - t * (75 + 40 * t)), new Color(1, 1, 1, Mathf.Min(1, (1 - t) * 2.5f)));
        }
    }

    /// <summary>Kurze Leitungen vom Isolator zu jedem anliegenden Kabel.</summary>
    void DrawLeads(int x, int y, int size, Dir side)
    {
        for (int i = 0; i < size; i++)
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
}
