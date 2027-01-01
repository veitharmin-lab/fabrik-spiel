namespace Fabrik.Sim;

// Was fällt aus, wenn dieser Bereich verschwindet? Statt es zu schätzen, laufen zwei Kopien der Welt ein Stück weiter, eine mit und eine
// ohne den Abriss. Was nur der einen fehlt, liegt am Abriss. Die echte Welt merkt davon nichts.

/// <param name="City">Nummer der Stadt in World.Cities</param>
/// <param name="LackKw">so viel fehlt ihr im schlimmsten Augenblick mehr als ohne Abriss</param>
/// <param name="From">nach so vielen Sekunden fängt es an</param>
public readonly record struct CityLoss(int City, int LackKw, int From);

/// <param name="Fine">Strafe für jede angefangene Minute</param>
public readonly record struct DealLoss(int City, long Fine, int From);

public sealed class ClearingOutlook
{
    /// <summary>So weit sehen die Kopien höchstens voraus. So lange versorgt auch eine volle Batterie oder ein Sandspeicher weiter, ein voller Öltank noch länger.</summary>
    public const int Seconds = 600;
    const int Look = 5, Part = 50; // ein Blick je Sekunde, fünf hintereinander müssen sich einig sein, kleiner als ein Fünfzigstel zählt nicht

    /// <summary>Städten, denen danach Strom fehlt, die schlimmste zuerst.</summary>
    public readonly List<CityLoss> Cities = new();
    /// <summary>Verträge, die danach nicht mehr erfüllt werden und Strafe kosten.</summary>
    public readonly List<DealLoss> Deals = new();
    /// <summary>So viele Maschinen daneben stehen danach still, und so viele laufen deutlich langsamer.</summary>
    public int Idle { get; private init; }
    public int Slow { get; private init; }
    /// <summary>Die Fernleitung reicht danach nicht mehr hinaus, und so viel Strom fehlt dem Land.</summary>
    public bool LineCut { get; private init; }
    public int ExportKw { get; private init; }
    /// <summary>Die Abschlussaufgabe der Region beginnt dadurch von vorn.</summary>
    public bool FinaleLost { get; private init; }
    public bool Any => Cities.Count + Deals.Count + Idle + Slow + ExportKw > 0 || LineCut || FinaleLost;
    /// <summary>So viele Sekunden weit sind beide gekommen.</summary>
    public int Reached { get; private init; }

    /// <summary>
    /// Rechnet die Folgen aus. Läuft auch neben dem Spiel her, denn beide Kopien entstehen aus dem Spielstand und gehören niemandem sonst.
    /// </summary>
    /// <param name="save">der Spielstand in diesem Augenblick, mit Gelände</param>
    /// <param name="stop">Ende der Geduld. Die Antwort reicht dann nur so weit, wie beide gekommen sind</param>
    /// <param name="soFar">hört zwischendurch, was bis dahin feststeht</param>
    public static ClearingOutlook Of(string save, int x0, int y0, int x1, int y1, Func<bool>? stop = null, Action<ClearingOutlook>? soFar = null)
    {
        World kept = SaveGame.Read(save), cleared = SaveGame.Read(save);
        cleared.Clear(cleared.ClearingOf(x0, y0, x1, y1), all: true);
        var run = new Run(kept, cleared);
        while (run.Reached < Seconds && !(run.Reached > Look && stop?.Invoke() == true))
        {
            run.Second();
            if (run.Reached % Look == 0) soFar?.Invoke(run.Result());
        }
        return run.Result();
    }

    /// <summary>Beide Welten im Gleichschritt, und was ihr bis hierhin fehlt.</summary>
    sealed class Run(World kept, World cleared)
    {
        readonly int _cities = kept.Cities.Count;
        readonly Queue<int[]> _before = new(), _after = new(); // die letzten Blicke: was jeder Stadt fehlt, zuletzt was hinausgeht
        readonly Dictionary<int, CityLoss> _worst = new(); readonly Dictionary<int, DealLoss> _deals = new();
        readonly HashSet<(EntityKind, int, int)> _idle = new(), _slow = new(); HashSet<(EntityKind, int, int)> _idleNow = new(), _slowNow = new();
        int _exportKw; bool _finale;
        internal int Reached { get; private set; }

        internal void Second()
        {
            for (int i = 0; i < World.TicksPerSecond; i++) { kept.Step(); cleared.Step(); }
            Reached++;
            Note(_before, kept); Note(_after, cleared);
            for (int i = 0; i < _cities; i++) if (cleared.Cities[i].Contract is { Failing: true } c && kept.Cities[i].Contract is { Failing: false }) _deals.TryAdd(i, new(i, c.Fine, Reached));
            _finale |= kept.FinaleClean - cleared.FinaleClean > 30 * World.TicksPerSecond;
            if (_before.Count < Look) return;
            for (int i = 0; i < _cities; i++)
            {
                int lack = _after.Min(l => l[i]) - _before.Max(l => l[i]); // was nur kurz flackert, zählt nicht
                if (lack > cleared.Cities[i].DemandKw / Part && lack > _worst.GetValueOrDefault(i).LackKw) _worst[i] = new(i, lack, _worst.TryGetValue(i, out var old) ? old.From : Reached - Look);
            }
            int less = _before.Min(l => l[_cities]) - _after.Max(l => l[_cities]);
            if (less > kept.ExportKw / Part) _exportKw = Math.Max(_exportKw, less);
            if (Reached % Look == 0) Machines();
        }

        void Note(Queue<int[]> looks, World w)
        {
            looks.Enqueue([.. w.Cities.Select(c => Math.Max(0, c.DemandKw - c.SuppliedKw)), w.ExportKw]);
            if (looks.Count > Look) looks.Dequeue();
        }

        void Machines()
        {
            var power = new Dictionary<(EntityKind, int, int), int>(); HashSet<(EntityKind, int, int)> idle = new(), slow = new();
            foreach (var (e, now, _) in cleared.Users()) power[(e.Kind, e.X, e.Y)] = now;
            foreach (var (e, had, least) in kept.Users())
                if (had >= least && power.TryGetValue((e.Kind, e.X, e.Y), out int now))
                    if (now < least) idle.Add((e.Kind, e.X, e.Y)); else if (now * 4 < had * 3) slow.Add((e.Kind, e.X, e.Y));
            foreach (var m in idle) if (_idleNow.Contains(m)) _idle.Add(m);
            foreach (var m in slow) if (_slowNow.Contains(m)) _slow.Add(m);
            (_idleNow, _slowNow) = (idle, slow);
        }

        internal ClearingOutlook Result()
        {
            var o = new ClearingOutlook { Idle = _idle.Count, Slow = _slow.Count(m => !_idle.Contains(m)), ExportKw = _exportKw, LineCut = kept.LineComplete && !cleared.LineComplete, FinaleLost = _finale, Reached = Reached };
            o.Cities.AddRange(_worst.Values.OrderByDescending(c => c.LackKw).ThenBy(c => c.City));
            o.Deals.AddRange(_deals.Values.OrderByDescending(d => d.Fine).ThenBy(d => d.City));
            return o;
        }
    }
}

public sealed partial class World
{
    /// <summary>Alles, was an Masten hängt und Strom verbraucht: wie viel Prozent es gerade bekommt und wie viel es mindestens braucht, um nicht stillzustehen.</summary>
    internal IEnumerable<(Entity User, int Power, int Least)> Users()
    {
        foreach (var m in _miners) if (NeedKw(m) > 0) yield return (m, m.Power, 1);
        foreach (var m in _mills) yield return (m, m.Power, 1);
        foreach (var m in _works) yield return (m, m.Power, Math.Max(1, m.Spec.LeastPower));
        foreach (var t in _sunTowers) yield return (t, t.Power, 1);
        foreach (var f in _yards) yield return (f, f.Power, 1);
        foreach (var p in _pumps) yield return (p, p.Power, 1);
        foreach (var r in _refiners) yield return (r, r.Power, 1);
        foreach (var i in _injectors) yield return (i, i.Power, 1);
        foreach (var l in _labs) yield return (l, l.Power, 1);
        foreach (var p in _waterPumps) yield return (p, p.Power, 0); // ohne Strom fördern sie noch ein Viertel, stehen also nie still
        foreach (var b in _boosters) yield return (b, b.Power, 0);
    }
}
