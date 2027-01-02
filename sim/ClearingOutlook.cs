namespace Fabrik.Sim;

// Was fällt aus, wenn dieser Bereich verschwindet? Statt es zu schätzen, laufen zwei Kopien der Welt ein Stück weiter, eine mit und eine
// ohne den Abriss. Was nur der einen fehlt, liegt am Abriss. Was der anderen ein paar Sekunden später genauso fehlt, nicht: Deshalb zählt,
// was über die Zeit zusammenkommt. Die echte Welt merkt davon nichts.

/// <param name="City">Nummer der Stadt in World.Cities</param>
/// <param name="LackKw">so viel fehlt ihr mehr als ohne Abriss: in der Hälfte der Zeit ist es mehr, in der anderen weniger</param>
/// <param name="From">nach so vielen Sekunden fängt es an</param>
public readonly record struct CityLoss(int City, int LackKw, int From);

/// <param name="Fine">Strafe für jede angefangene Minute</param>
public readonly record struct DealLoss(int City, long Fine, int From);

public sealed class ClearingOutlook
{
    /// <summary>So weit sehen die Kopien höchstens voraus. So lange versorgt auch eine volle Batterie oder ein Sandspeicher weiter, ein voller Öltank noch länger.</summary>
    public const int Seconds = 600;
    /// <summary>So viele Sekunden am Stück muss etwas mindestens fehlen, und so viele müssen zusammenkommen. Um beides laufen die Kopien weiter, als die Antwort reicht. Gemessen an allen Vorlagen: Was auch ohne Abriss ausfällt, kommt dadurch höchstens 44 Sekunden früher.</summary>
    const int Look = 5, Enough = 45;
    internal const int Beyond = Look + Enough;
    const int Part = 50; // weniger als ein Fünfzigstel des Bedarfs zählt nicht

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
    /// <summary>Einer Stadt, die jetzt Strom hat, fehlt er bald auch ohne den Abriss.</summary>
    public bool Anyway { get; private init; }
    public bool Any => Cities.Count + Deals.Count + Idle + Slow + ExportKw > 0 || LineCut || FinaleLost;
    /// <summary>So viele Sekunden weit gilt die Antwort: Was bis dahin anfängt, steht darin.</summary>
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
        while (run.Ran < Seconds + Beyond && !(run.Ran > Beyond && stop?.Invoke() == true))
        {
            run.Second();
            if (run.Ran > Beyond && run.Ran % Look == 0) soFar?.Invoke(run.Result());
        }
        return run.Result();
    }

    /// <summary>Was der Kopie mit Abriss über die Zeit mehr fehlt als der anderen. Holt sie es wieder auf, beginnt es von vorn.</summary>
    internal struct Toll
    {
        long _sum; int _dark, _worst; List<int>? _seen;
        internal int From { get; private set; }
        /// <param name="more">so viel fehlte ihr in dieser Sekunde mehr, auch weniger als nichts</param>
        /// <param name="steady">so viel fehlt ihr seit einer Weile durchgehend mehr, 0 = nicht der Rede wert</param>
        /// <param name="dark">1 = ihr fehlt es, und der anderen nicht, -1 = umgekehrt</param>
        /// <param name="least">bis hierhin ist auch eine einzelne Sekunde nicht der Rede wert</param>
        internal void Add(int more, int steady, int at, int dark, int least = 0, int seconds = 1)
        {
            _sum += (long)more * seconds; _dark += dark * seconds;
            if (_sum <= 0) { this = default; return; }
            if (more > least) (_seen ??= new()).Add(more);
            if (steady <= 0) return;
            if (_worst == 0) From = at;
            _worst = Math.Max(_worst, steady);
        }
        /// <summary>Es fehlt lange genug, wo es ohne Abriss nicht fehlte, oder zusammen so viel, als hätte das Schlimmste so lange gedauert.</summary>
        internal readonly bool Counts => _worst > 0 && (_dark >= Enough || _sum >= (long)_worst * Enough);
        /// <summary>So viel fehlt, wenn etwas fehlt: der mittlere Wert, denn der höchste hält oft nur ein paar Sekunden.</summary>
        internal readonly int Usual => _seen is { Count: > 0 } all ? all.Order().ElementAt(all.Count / 2) : 0;
    }

    /// <summary>Beide Welten im Gleichschritt, und was ihr bis hierhin fehlt.</summary>
    sealed class Run(World kept, World cleared)
    {
        readonly int _cities = kept.Cities.Count;
        readonly Queue<int[]> _before = new(), _after = new(); // die letzten Blicke: was jeder Stadt fehlt, zuletzt was hinausgeht
        readonly Toll[] _lack = new Toll[kept.Cities.Count + 1], _deals = new Toll[kept.Cities.Count]; Toll _finale;
        readonly int[] _dark = new int[kept.Cities.Count]; readonly bool[] _lit = new bool[kept.Cities.Count]; // wie lange es wem ohne Abriss fehlt, und wer am Anfang versorgt ist
        readonly Dictionary<(EntityKind, int, int), (Toll Idle, Toll Slow)> _machines = new();
        internal int Ran { get; private set; }

        internal void Second()
        {
            for (int i = 0; i < World.TicksPerSecond; i++) { kept.Step(); cleared.Step(); }
            Ran++;
            int[] had = Note(_before, kept), has = Note(_after, cleared); bool full = _before.Count == Look;
            for (int i = 0; i <= _cities; i++)
            {
                int steady = full ? _after.Min(l => l[i]) - _before.Max(l => l[i]) : 0, least = (i < _cities ? cleared.Cities[i].DemandKw : kept.ExportKw) / Part; // was nur kurz flackert, zählt nicht
                _lack[i].Add(has[i] - had[i], steady > least ? steady : 0, Ran - Look, i < _cities ? (has[i] > least ? 1 : 0) - (had[i] > least ? 1 : 0) : 0, least);
                if (i == _cities) break;
                if (Ran == 1) _lit[i] = had[i] <= least;
                if (full && _before.Min(l => l[i]) > least) _dark[i]++;
            }
            for (int i = 0; i < _cities; i++) { int off = Fails(cleared.Cities[i]) - Fails(kept.Cities[i]); _deals[i].Add(off, off, Ran, off); }
            int lost = kept.FinaleClean - cleared.FinaleClean > Enough * World.TicksPerSecond ? 1 : -Enough; _finale.Add(lost, lost, Ran, lost);
            if (Ran % Look == 0) Machines();
        }

        static int Fails(City c) => c.Contract is { Failing: true } ? 1 : 0;

        static int[] Note(Queue<int[]> looks, World w)
        {
            int[] now = [.. w.Cities.Select(c => Math.Max(0, c.DemandKw - c.SuppliedKw)), -w.ExportKw];
            looks.Enqueue(now);
            if (looks.Count > Look) looks.Dequeue();
            return now;
        }

        void Machines()
        {
            var power = cleared.Users().ToDictionary(u => (u.User.Kind, u.User.X, u.User.Y), u => u.Power);
            foreach (var (e, had, least) in kept.Users())
            {
                var key = (e.Kind, e.X, e.Y);
                if (!power.TryGetValue(key, out int now)) continue;
                int idle = (now < least ? 1 : 0) - (had < least ? 1 : 0), slow = now * 4 < had * 3 ? 1 : had * 4 < now * 3 ? -1 : 0;
                if (idle <= 0 && slow <= 0 && !_machines.ContainsKey(key)) continue;
                var m = _machines.GetValueOrDefault(key);
                m.Idle.Add(idle, idle, Ran, idle, seconds: Look); m.Slow.Add(slow, slow, Ran, slow, seconds: Look);
                _machines[key] = m;
            }
        }

        internal ClearingOutlook Result()
        {
            var o = new ClearingOutlook
            {
                Idle = _machines.Values.Count(m => m.Idle.Counts), Slow = _machines.Values.Count(m => m.Slow.Counts && !m.Idle.Counts),
                ExportKw = _lack[_cities].Counts ? _lack[_cities].Usual : 0, LineCut = kept.LineComplete && !cleared.LineComplete, FinaleLost = _finale.Counts,
                Anyway = Enumerable.Range(0, _cities).Any(i => _lit[i] && _dark[i] >= Enough),
                Reached = Math.Clamp(Ran - Beyond, 0, Seconds),
            };
            for (int i = 0; i < _cities; i++)
            {
                if (_lack[i].Counts) o.Cities.Add(new(i, _lack[i].Usual, _lack[i].From));
                if (_deals[i].Counts) o.Deals.Add(new(i, kept.Cities[i].Contract?.Fine ?? 0, _deals[i].From));
            }
            o.Cities.Sort((a, b) => (b.LackKw, a.City).CompareTo((a.LackKw, b.City)));
            o.Deals.Sort((a, b) => (b.Fine, a.City).CompareTo((a.Fine, b.City)));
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
