using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Was in einer Stadt gerade neu ist, ohne Text und ohne Fenster: Kommt der Strom, gehen die Häuser von der Mitte nach außen nacheinander an.
// Ist ein Stockwerk fertig, leuchten die Fenster des Hauses kurz auf. Reine Anzeige: Die Simulation weiß davon nichts, und in keinem Spielstand steht etwas.
public partial class WorldView
{
    const double Second = World.TicksPerSecond;

    /// <summary>Was man einer Stadt beim letzten Hinsehen angesehen hat.</summary>
    sealed class TownLook(int lots)
    {
        /// <summary>So lange war sie dunkel, und seit wann geht das Licht an. In Ticks.</summary>
        public double SeenAt = double.NegativeInfinity, Dark, SweepAt = double.NegativeInfinity;
        public readonly int[] Floors = new int[lots];
        /// <summary>So viele Häuser mit Licht kommen vor diesem an die Reihe.</summary>
        public readonly int[] Turn = new int[lots];
        public readonly double[] DoneAt = Enumerable.Repeat(double.NegativeInfinity, lots).ToArray();
        public double Pause;
    }
    readonly Dictionary<City, TownLook> _towns = new();

    /// <summary>Kürzer dunkel ist ein Flackern und kein neuer Anfang.</summary>
    const double DarkBefore = 2 * Second;
    /// <summary>Wer so lange weggeschaut hat, sieht einfach, wie es jetzt ist.</summary>
    const double Forgets = 30 * Second;
    const double PerHouse = 0.45 * Second, WholeSweep = 4 * Second, Glows = 2.4 * Second;

    TownLook Look(City c)
    {
        double now = Sim.Tick + Main.Alpha;
        bool first = !_towns.TryGetValue(c, out var t); if (first) _towns[c] = t = new TownLook(c.LotCount);
        if (now == t!.SeenAt) return t;
        bool away = first || now < t.SeenAt || now - t.SeenAt > Forgets; // geladen, zurückgespult oder lange nicht hingesehen
        if (c.SuppliedKw == 0) // ein geladener Stand ist bis zum ersten Takt dunkel, das zählt nicht
            (t.Dark, t.SweepAt) = (away ? 0 : t.Dark + now - t.SeenAt, double.NegativeInfinity);
        else
        {
            if (!away && t.Dark >= DarkBefore || c.NewToLight && double.IsNegativeInfinity(t.SweepAt)) // der allererste Strom zählt auch gleich nach dem Laden
            {
                int n = 0; for (int i = 0; i < c.LotCount; i++) { t.Turn[i] = n; if (c.LitFloors(i) > 0) n++; } // die Häuser stehen schon von der Mitte nach außen
                (t.SweepAt, t.Pause) = (now, Math.Min(PerHouse, WholeSweep / Math.Max(1, n)));
            }
            t.Dark = 0;
        }
        for (int i = 0; i < c.LotCount; i++)
        {
            if (c.Floors(i) > t.Floors[i] && !away) t.DoneAt[i] = now;
            t.Floors[i] = c.Floors(i);
        }
        t.SeenAt = now;
        return t;
    }

    /// <summary>So viele Stockwerke dieses Hauses leuchten im Bild.</summary>
    int LitNow(CityPart p)
    {
        int lit = p.City.LitFloors(p.Lot); if (lit == 0) return 0;
        var t = Look(p.City);
        return t.SeenAt < t.SweepAt + t.Turn[p.Lot] * t.Pause ? 0 : lit;
    }

    /// <summary>Wie hell dieses Haus gerade aufleuchtet, 0 bis 1: weil sein Licht eben angeht oder ein Stockwerk fertig ist.</summary>
    float GlowOf(CityPart p)
    {
        var t = Look(p.City);
        double since = t.SeenAt - Math.Max(t.DoneAt[p.Lot], t.SweepAt + t.Turn[p.Lot] * t.Pause);
        if (since is < 0 or >= Glows) return 0;
        return Mathf.Clamp(1.3f * (1 - (float)(since / Glows)), 0, 1); // erst ganz hell, dann langsam wieder ruhig
    }

    /// <summary>Die Fenster noch einmal darüber und ein warmer Schein vor der Tür, auch am Tag.</summary>
    void DrawGlow(CityPart p, int stage, int lit)
    {
        float glow = GlowOf(p); if (glow <= 0 || lit == 0) return;
        var o = p.Origin; var day = _daylight.Bright; var bright = new Color(1.5f * day.R, 1.5f * day.G, 1.4f * day.B, glow);
        void Shine(float y, float much) => Pic(p.W > 1 ? Atlas.LightPoolWide : Atlas.LightPool, o + new Vector2(p.W * TileW / 2, y * TileH), new Color(1.1f * day.R, 0.72f * day.G, 0.36f * day.B, much * glow));
        Shine(p.H - 0.35f, 0.35f); Shine(p.H + 0.05f, 0.7f); // an der Wand und vor der Tür
        if (p.OneLight) Pic(LowerFloors(p.Light[stage - 1], stage - lit), o, bright);
        else for (int i = 0; i < lit; i++) Pic(p.Light[i], o, bright);
    }

    /// <summary>So viele Häuser dieser Stadt leuchten gerade auf, und in so vielen ist im Bild Licht. Für Prüfläufe.</summary>
    internal (int Glowing, int Lit) SeenIn(City c)
    {
        var houses = _cityParts.First(parts => parts[0].City == c).Where(p => p.Lot >= 0).ToList();
        return (houses.Count(p => LitNow(p) > 0 && GlowOf(p) > 0), houses.Count(p => LitNow(p) > 0));
    }
}
