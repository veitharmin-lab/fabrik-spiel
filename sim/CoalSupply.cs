namespace Fabrik.Sim;

// Wie viel Kohle kommt auf Dauer bei welchen Kraftwerken an? Ein voller Bunker verrät das nicht: Solange wenig Strom gebraucht wird,
// füllen ihn auch zwei Minen. Wer dann einen Vertrag unterschriebe, stünde nach einer Minute im Dunkeln und zahlte Strafe.
// Gerechnet wird im Zweifel zu viel, damit nie Kohle fehlt, die in Wirklichkeit da ist: Was Fabriken und Städte unterwegs
// davon nehmen, zählt nicht, und ein Splitter gibt jedem Ausgang so viel, wie er braucht.

public sealed partial class World
{
    /// <summary>Je Kraftwerk die Nummer seines Kohlenwegs. Kraftwerke mit derselben Nummer teilen sich dieselben Minen.</summary>
    internal int[] _coalWay = [];
    /// <summary>Je Kohlenweg: So viel Strom ergibt auf Dauer höchstens, was darauf ankommt.</summary>
    internal long[] _coalWayKw = [];

    /// <summary>Nach jedem Umbau, jedem Upgrade und jeder Forschung. Hängt nur daran, was dasteht, deshalb kommt nach dem Laden dasselbe heraus.</summary>
    void FindCoalWays()
    {
        int belts = _order.Count, mills = belts + _plants.Count, all = mills + _mills.Count;
        var up = new int[all];
        for (int i = 0; i < all; i++) up[i] = i;
        for (int i = 0; i < belts; i++) _order[i].Number = i;
        var plants = new Dictionary<Entity, int>();
        for (int i = 0; i < _plants.Count; i++) plants[_plants[i]] = belts + i;
        for (int i = 0; i < _mills.Count; i++) plants[_mills[i]] = mills + i;

        var mouths = new List<int>(); // jedes Band, das in ein Kraftwerk führt
        for (int i = 0; i < belts; i++)
            for (int k = 0; k < _order[i].Ends; k++)
                Join(i, _order[i].After(k), _order[i] is Splitter s ? s.WayOf(k) : _order[i].Dir);
        for (int i = 0; i < _mills.Count; i++) Join(mills + i, _mills[i].Target, _mills[i].Dir);

        long[] steps = new long[all], coke = new long[all], energy = new long[all], most = new long[all];
        foreach (var m in _miners) if (m.Ore == ItemType.Coal && (m.OwnPower || m.Feeder != null) && At(m.Target, m.Dir) is >= 0 and var at) { steps[Root(at)] += (long)m.Cells * MinerSpeedPercent; if (m.Target is Plant) mouths.Add(at); }
        foreach (var r in _refiners) if (r.Spec.Coke > 0 && At(r.Target, r.Dir) is >= 0 and var at) { coke[Root(at)] += r.Most * r.Spec.Coke; if (r.Target is Plant) mouths.Add(at); }
        var ground = new HashSet<int>();
        for (int i = 0; i < _mills.Count; i++) ground.Add(Root(mills + i));
        _coalWay = new int[_plants.Count];
        var roots = new List<int>();
        for (int i = 0; i < _plants.Count; i++)
        {
            int root = Root(belts + i); var kind = _plants[i].Kind;
            if ((_coalWay[i] = roots.IndexOf(root)) < 0) { _coalWay[i] = roots.Count; roots.Add(root); }
            energy[root] = Math.Max(energy[root], Math.Max(EnergyOf(kind, ItemType.Coal), ground.Contains(root) ? EnergyOf(kind, ItemType.Dust) : 0));
        }
        foreach (int i in mouths) most[Root(i)] += BeltSpeed;
        _coalWayKw = [.. roots.Select(i => Math.Min(most[i] * energy[i] / Belt.Spacing, steps[i] * energy[i] / Miner.ProgressNeeded + coke[i] * energy[i] / ((long)OilRules.CokeGrams * OilRules.Hold)))];

        int At(Entity? e, Dir way) => !Takes(e, way) ? -1 : e is Conveyor c ? c.Number : plants.GetValueOrDefault(e!, -1);
        void Join(int from, Entity? to, Dir way) { if (At(to, way) is >= 0 and var at) { up[Root(from)] = Root(at); if (to is Plant) mouths.Add(at); } }
        int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
    }

    /// <summary>
    /// So viel mehr kann ein Kabelnetz auf Dauer geben als jetzt. Von der Kohle zählt nur, was die Minen nachliefern, sonst sähe ein voller Bunker nach
    /// mehr aus, als dahintersteckt. Was gerade aus dem Bunker kommt, geht ab. Hängt an denselben Masten ein anderes Netz, das übrig hat, kann es diesem
    /// die eigene Fabrik abnehmen, mehr aber nicht.
    /// </summary>
    /// <param name="calm">bei Flaute, mit der Last, die gerade dafür verteilt ist</param>
    /// <param name="free">was in Netzen mit Sonne der Tagesplan sagt</param>
    long LastingRoom(int net, int group, bool calm, int[]? free = null)
    {
        var left = new long[_coalWayKw.Length]; long own = 0, factory = 0; var others = new HashSet<int>();
        for (int i = 0; i < left.Length; i++) left[i] = _coalWayKw[i];
        for (int i = 0; i < _plants.Count; i++) if (!_plants[i].Endless) left[_coalWay[i]] -= _plants[i].LoadKw;
        for (int i = 0; i < _sources.Count; i++)
            if (_islandOf[i] == net) factory += _sources[i].FactoryKw;
            else if (_groupOf[_joints.Length + i] == group) others.Add(_islandOf[i]);
        own = Room(net);
        long help = 0;
        if (factory > 0) foreach (int other in others) help += Math.Max(0, Room(other));
        return own + Math.Min(factory, help);

        long Room(int at)
        {
            if (free != null && _sunny[at]) return free[at];
            long sum = 0; var can = new Dictionary<int, long>();
            for (int i = 0; i < _sources.Count; i++)
            {
                var p = _sources[i]; if (_islandOf[i] != at) continue;
                long more = !p.ReachesCity ? 0 : p is Plant || calm ? p.CalmKw - p.LoadKw : p.ReserveKw;
                if (p is Plant { Endless: false }) can[_coalWay[i]] = can.GetValueOrDefault(_coalWay[i]) + more; else sum += more;
            }
            foreach (var (way, kw) in can) sum += Math.Min(left[way], kw);
            return sum;
        }
    }
}
