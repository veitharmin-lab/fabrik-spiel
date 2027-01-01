namespace Fabrik.Sim;

// Was fällt aus, wenn dieser Bereich verschwindet? Statt es zu schätzen, laufen zwei Kopien der Welt ein kurzes Stück weiter, eine mit und eine
// ohne den Abriss. Was nur der einen fehlt, liegt am Abriss. Die echte Welt merkt davon nichts.

/// <param name="City">Nummer der Stadt in World.Cities</param>
/// <param name="LackKw">so viel fehlt ihr am Ende mehr als ohne Abriss</param>
public readonly record struct CityLoss(int City, int LackKw);

/// <param name="Fine">Strafe für jede angefangene Minute</param>
public readonly record struct DealLoss(int City, long Fine);

public sealed class ClearingOutlook
{
    /// <summary>So weit sehen die Kopien höchstens voraus. Danach ist auch ein voller Kessel leer.</summary>
    public const int Seconds = 120;
    const int Look = 5, Part = 50; // verglichen werden die letzten Blicke, kleiner als ein Fünfzigstel zählt nicht

    /// <summary>Städten, denen danach Strom fehlt, die schlimmste zuerst.</summary>
    public readonly List<CityLoss> Cities = new();
    /// <summary>Verträge, die danach platzen und Strafe kosten.</summary>
    public readonly List<DealLoss> Deals = new();
    /// <summary>So viele Maschinen daneben stehen danach ohne Strom da.</summary>
    public int Idle { get; private set; }
    public bool Any => Cities.Count + Deals.Count + Idle > 0;

    /// <summary>
    /// Rechnet die Folgen aus. Läuft auch neben dem Spiel her, denn beide Kopien entstehen aus dem Spielstand und gehören niemandem sonst.
    /// </summary>
    /// <param name="save">der Spielstand in diesem Augenblick, mit Gelände</param>
    /// <param name="stop">Ende der Geduld. Verglichen wird dann so weit, wie beide gekommen sind</param>
    public static ClearingOutlook Of(string save, int x0, int y0, int x1, int y1, Func<bool>? stop = null)
    {
        World kept = SaveGame.Read(save), cleared = SaveGame.Read(save);
        var gone = cleared.ClearingOf(x0, y0, x1, y1);
        cleared.Clear(gone, all: true);
        var before = new Queue<int[]>(); var after = new Queue<int[]>();
        for (int s = 0; s < Seconds && !(s > Look && stop?.Invoke() == true); s++)
        {
            for (int i = 0; i < World.TicksPerSecond; i++) { kept.Step(); cleared.Step(); }
            Note(before, kept); Note(after, cleared);
        }

        var o = new ClearingOutlook();
        for (int i = 0; i < kept.Cities.Count; i++)
        {
            int lack = after.Min(l => l[i]) - before.Max(l => l[i]); // was nur kurz flackert, zählt nicht
            if (lack > cleared.Cities[i].DemandKw / Part) o.Cities.Add(new(i, lack));
            if (cleared.Cities[i].Contract is { Failing: true } c && kept.Cities[i].Contract is { Failing: false }) o.Deals.Add(new(i, c.Fine));
        }
        o.Cities.Sort((a, b) => (b.LackKw, a.City).CompareTo((a.LackKw, b.City)));
        var dark = new HashSet<(EntityKind, int, int)>();
        foreach (var (e, power) in cleared.Users()) if (power == 0) dark.Add((e.Kind, e.X, e.Y));
        foreach (var (e, power) in kept.Users()) if (power > 0 && dark.Contains((e.Kind, e.X, e.Y))) o.Idle++;
        return o;

        static void Note(Queue<int[]> looks, World w)
        {
            looks.Enqueue([.. w.Cities.Select(c => Math.Max(0, c.DemandKw - c.SuppliedKw))]);
            if (looks.Count > Look) looks.Dequeue();
        }
    }
}

public sealed partial class World
{
    /// <summary>Alles, was an Masten hängt und Strom verbraucht, mit dem Anteil in Prozent, den es gerade bekommt.</summary>
    internal IEnumerable<(Entity User, int Power)> Users()
    {
        foreach (var m in _miners) if (NeedKw(m) > 0) yield return (m, m.Power);
        foreach (var m in _mills) yield return (m, m.Power);
        foreach (var m in _works) yield return (m, m.Power);
        foreach (var t in _sunTowers) yield return (t, t.Power);
        foreach (var f in _yards) yield return (f, f.Power);
        foreach (var p in _pumps) yield return (p, p.Power);
        foreach (var r in _refiners) yield return (r, r.Power);
        foreach (var i in _injectors) yield return (i, i.Power);
        foreach (var l in _labs) yield return (l, l.Power);
    }
}
