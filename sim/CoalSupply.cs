namespace Fabrik.Sim;

// Wie viel Kohle kommt auf Dauer bei welchen Kraftwerken an? Ein voller Bunker verrät das nicht: Solange wenig Strom gebraucht wird,
// füllen ihn auch zwei Minen. Wer dann einen Vertrag unterschriebe, stünde nach einer Minute im Dunkeln und zahlte Strafe.
// Bänder und Mühlen lassen nur durch, was sie schaffen. Sonst wird im Zweifel zu viel gerechnet, damit nie Kohle fehlt, die in Wirklichkeit
// da ist: Was Fabriken und Städte unterwegs davon nehmen, zählt nicht, und ein Splitter gibt jedem Ausgang so viel, wie er braucht.

public sealed partial class World
{
    /// <summary>Je Kraftwerk die Nummer seines Kohlenwegs. Kraftwerke mit derselben Nummer teilen sich dieselben Minen.</summary>
    internal int[] _coalWay = [];
    /// <summary>Je Kohlenweg: So viel Strom ergibt auf Dauer höchstens, was darauf ankommt.</summary>
    internal long[] _coalWayKw = [];
    /// <summary>Je Kraftwerk: So viel davon gelangt höchstens bis zu ihm. Kohle, die erst hinter dem Splitter am Ast des Nachbarn dazukommt, hilft ihm nicht.</summary>
    internal long[] _plantCoalKw = [];
    /// <summary>Je Kraftwerk: So viel davon bekommt es, wenn alle an seinem Kohlenweg gleichmäßig laufen.</summary>
    long[] _plantShareKw = [];

    /// <summary>Nach jedem Umbau, jedem Upgrade und jeder Forschung. Hängt nur daran, was dasteht, deshalb kommt nach dem Laden dasselbe heraus.</summary>
    void FindCoalWays()
    {
        const long Piece = 1000L * Miner.ProgressNeeded; // ein Stück je Tick
        int belts = _order.Count, mills = belts + _plants.Count, all = mills + _mills.Count;
        long lane = BeltSpeed * Piece / Belt.Spacing, grind = 3L * (Knows(Tech.FastMills) ? ResearchRules.MillPercent : 100) * Piece / Mill.ProgressNeeded;
        int[] up = new int[all], next = new int[belts]; long[] own = new long[all];
        for (int i = 0; i < all; i++) up[i] = i;
        for (int i = 0; i < belts; i++) _order[i].Number = i;
        var places = new Dictionary<Entity, int>();
        for (int i = 0; i < _plants.Count; i++) places[_plants[i]] = belts + i;
        for (int i = 0; i < _mills.Count; i++) places[_mills[i]] = mills + i;
        for (int i = 0; i < belts; i++)
        {
            if (_order[i] is not Splitter) { Join(i, next[i] = At(_order[i].Target, _order[i].Dir)); continue; }
            for (int k = 0; k < Splitter.Ways; k++) Join(i, Next(i, k));
        }
        foreach (var m in _miners) if (m.Ore == ItemType.Coal && (m.OwnPower || m.Feeder != null) && At(m.Target, m.Dir) is >= 0 and var at) own[at] += 1000L * m.Cells * MinerSpeedPercent;
        foreach (var r in _refiners) if (r.Spec.Coke > 0 && At(r.Target, r.Dir) is >= 0 and var at) own[at] += r.Runs * r.Spec.Coke * Piece / ((long)OilRules.CokeGrams * OilRules.Hold);

        // So viel könnte überall höchstens ankommen, erst die Kohle, dann was die Mühlen daraus machen
        long[] coal = Along(own), ground = new long[all];
        for (int i = 0; i < _mills.Count; i++) if (At(_mills[i].Target, _mills[i].Dir) is >= 0 and var at) { Join(mills + i, at); ground[at] += Grinds(mills + i, coal); }
        long[] dust = Along(ground);
        // Und so viel gibt es davon überhaupt, jedes Stück nur einmal gezählt. Durch einen Splitter kommt nie mehr als ein Band voll
        long[] once = (long[])own.Clone(), pool = new long[all], staub = new long[all];
        for (int i = belts - 1; i >= 0; i--)
        {
            long flow = Math.Min(lane, once[i]);
            if (flow > 0 && _order[i] is not Splitter && next[i] >= 0 && (next[i] < i || next[i] >= belts)) once[next[i]] += flow; else if (flow > 0) pool[Root(i)] += flow;
        }
        for (int i = belts; i < all; i++) pool[Root(i)] += i < mills ? once[i] : Grinds(i, once);
        for (int i = mills; i < all; i++) staub[Root(i)] += Grinds(i, coal);

        _coalWay = new int[_plants.Count];
        var roots = new List<int>(); var kw = new long[_plants.Count]; long[] sum = new long[all], best = new long[all], bestDust = new long[all];
        for (int i = 0; i < belts; i++)
            for (int k = 0; k < _order[i].Ends; k++)
                if (Next(i, k) is var at && at >= belts && at < mills) { long d = TakesDust(at) ? Math.Min(lane, dust[i]) : 0; kw[at - belts] += Energy(at, d, Math.Min(lane - d, coal[i])); }
        for (int i = 0; i < _plants.Count; i++)
        {
            int at = belts + i, root = Root(at);
            if ((_coalWay[i] = roots.IndexOf(root)) < 0) { _coalWay[i] = roots.Count; roots.Add(root); }
            sum[root] += kw[i] += Energy(at, TakesDust(at) ? ground[at] : 0, own[at]); // was ohne Band gleich hineinfällt
            best[root] = Math.Max(best[root], EnergyOf(_plants[i].Kind, ItemType.Coal)); if (TakesDust(at)) bestDust[root] = Math.Max(bestDust[root], EnergyOf(_plants[i].Kind, ItemType.Dust));
        }
        _plantCoalKw = kw;
        _coalWayKw = [.. roots.Select(r => Math.Min(sum[r], Math.Min(pool[r], staub[r]) * Math.Max(best[r], bestDust[r]) / Piece + Raw(r, Math.Max(0, pool[r] - staub[r]))))];
        var most = new long[roots.Count]; for (int i = 0; i < _plants.Count; i++) most[_coalWay[i]] += MaxKwOf(_plants[i].Kind);
        _plantShareKw = [.. _plants.Select((p, i) => Math.Min(kw[i], _coalWayKw[_coalWay[i]] * MaxKwOf(p.Kind) / most[_coalWay[i]]))];

        long Raw(int root, long coal) // Hängen verschiedene Kraftwerke daran, holt das schwächere aus seinem Anteil weniger heraus
        {
            long most = coal * best[root] / Piece; int share = 0;
            for (int i = 0; i < _plants.Count; i++) if (Root(belts + i) == root) share++;
            for (int i = 0; i < _plants.Count; i++)
                if (Root(belts + i) == root && EnergyOf(_plants[i].Kind, ItemType.Coal) is var e && e < best[root])
                    most -= Math.Min(coal / share, Math.Min(MaxKwOf(_plants[i].Kind), kw[i]) * Piece / e) * (best[root] - e) / Piece;
            return most;
        }
        long Grinds(int mill, long[] into) => _mills[mill - mills].Feeder == null ? 0 : Math.Min(grind, into[mill]); // ohne Strom steht sie

        bool TakesDust(int plant) => _plants[plant - belts].Spec.DustPercent > 0;
        long Energy(int plant, long dust, long coal) { var kind = _plants[plant - belts].Kind; return dust * EnergyOf(kind, ItemType.Dust) / Piece + coal * EnergyOf(kind, ItemType.Coal) / Piece; }
        int At(Entity? e, Dir way) => !Takes(e, way) ? -1 : e is Conveyor c ? c.Number : places.GetValueOrDefault(e!, -1);
        int Next(int i, int k) => _order[i] is Splitter s ? At(s.After(k), s.WayOf(k)) : next[i];
        void Join(int from, int to) { if (to >= 0) up[Root(from)] = Root(to); }
        int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }

        // In _order steht jedes Band hinter dem, wohin es führt. Rückwärts gelesen ist also alles schon da, was hineinkommt, außer im Kreis: Dort gilt das Band als voll
        long[] Along(long[] from)
        {
            for (var ring = new HashSet<int>(); ; )
            {
                var into = (long[])from.Clone(); int known = ring.Count;
                foreach (int i in ring) into[i] = lane;
                for (int i = belts - 1; i >= 0; i--)
                {
                    long flow = Math.Min(lane, into[i]); if (flow == 0) continue;
                    for (int k = 0; k < _order[i].Ends; k++) if (Next(i, k) is >= 0 and var to) { if (to < belts && to >= i) ring.Add(to); else into[to] += flow; }
                }
                if (ring.Count == known) return into;
            }
        }
    }

    /// <summary>Je Kabelnetz: So viel mehr brauchen seine Städte am Tag wieder, so viel fehlt ihnen schon jetzt. Kann dort noch eine wachsen, und wird gerade gebaut?</summary>
    (int Later, int Short, bool Grows, bool Builds)[] _owed = [];
    /// <summary>So viel vom freien Strom steht bei zwei Netzen zugleich: Eine fertige Stadt könnte es für einen Vertrag brauchen, ihre Nachbarin zum Wachsen.</summary>
    long _twice;

    /// <summary>Merkt sich bei jeder Verteilung, was anderen Netzen an denselben Minen noch zusteht.</summary>
    void CountOwed(int[] need, int[] demand, int[] supplied)
    {
        _owed = new (int, int, bool, bool)[_islandOf.Length + 1]; var rest = new long[_owed.Length];
        for (int i = 0; i < _plants.Count; i++) if (_plants[i].ReachesCity) rest[_islandOf[i]] += _plants[i].RestKw;
        for (int i = 0; i < _cities.Count; i++)
        {
            ref var o = ref _owed[IslandOf(i)];
            o.Later += need[i] - demand[i]; o.Short += Math.Max(0, demand[i] - supplied[i]); o.Builds |= _cities[i].Builds; o.Grows |= _cities[i] is { Connected: true, Built: false, Held: false };
        }
        for (int i = 0; i < _owed.Length; i++) if (rest[i] >= _owed[i].Short) _owed[i].Short = 0; // dann hält ein Kabel es auf, nicht die Kohle
    }

    /// <summary>
    /// Je Kabelnetz: So viel mehr geben seine Kohlekraftwerke, und zwar auf Dauer. Keines mehr, als es gerade kann, und alle zusammen nicht mehr, als die Minen
    /// nachliefern. Unter null läuft dort schon mehr, als an Kohle nachkommt. Danach richtet sich, wie weit Städte wachsen und was als frei angezeigt wird.
    /// </summary>
    /// <param name="proven">Nur gut gefüllte Bunker zählen mit, was sie übrig haben. Die Rechnung nimmt im Zweifel zu viel Kohle an, ein Bunker, der nicht voll wird, verrät das</param>
    long[] CoalRoom(bool proven)
    {
        var room = new long[_islandOf.Length + 1]; var size = new long[room.Length]; var load = new long[_coalWayKw.Length];
        var can = new Dictionary<(int Way, int Net), (long Kw, long Sure, long Load, long Size, long Lacks)>();
        for (int i = 0; i < _plants.Count; i++)
        {
            var p = _plants[i]; if (!p.ReachesCity && p.LoadKw == 0) continue;
            long most = p.ReachesCity ? p.RestKw : 0, sure = p.Stocked ? most : 0; int net = _islandOf[i];
            if (p.Endless) { room[net] += proven ? sure : most; continue; }
            long comes = _plantCoalKw[i] - p.LoadKw, full = p.ReachesCity ? MaxKwOf(p) : 0; var key = (_coalWay[i], net); var v = can.GetValueOrDefault(key);
            can[key] = (v.Kw + Math.Min(most, comes), v.Sure + Math.Min(sure, comes), v.Load + p.LoadKw, v.Size + full, v.Lacks + Math.Max(0, Math.Min(full - p.LoadKw, comes)));
            load[key.Item1] += p.LoadKw; size[net] += full;
        }
        if (proven) _twice = 0;
        foreach (var way in can.GroupBy(c => c.Key.Way))
        {
            long left = _coalWayKw[way.Key] - load[way.Key];
            if (way.Count() == 1 || left < 0) // jedes Netz trägt seinen Teil vom Mangel
            {
                foreach (var (key, v) in way) room[key.Net] += Math.Min(proven ? v.Sure : v.Kw, left >= 0 ? left : left * v.Load / load[way.Key]);
                continue;
            }
            // Hängen mehrere Netze an denselben Minen, gehört jedem zuerst, was seine Städte am Tag wieder brauchen oder was ihnen jetzt schon fehlt. Den Rest teilen
            // sich die, die damit bauen können: Sonst finge eine Stadt ein Haus an und bekäme den Strom dafür nicht, weil die Hälfte auf einen leeren Bunker wartet
            long later = way.Sum(c => Later(c.Key.Net, c.Value.Size)), lacks = way.Sum(c => Lacks(c.Key.Net, c.Value.Size, c.Value.Lacks));
            bool any = way.Any(c => _owed[c.Key.Net].Grows), nobody = way.Sum(c => Wants(c.Key.Net, c.Value.Kw, c.Value.Sure)) == 0; long want = way.Sum(c => _owed[c.Key.Net].Grows || !any ? Mine(c.Key.Net, c.Value.Kw, c.Value.Sure) : 0), given = 0;
            foreach (var (key, v) in way)
            {
                long rest = Math.Max(0, left - later - (lacks - Lacks(key.Net, v.Size, v.Lacks))), mine = Mine(key.Net, v.Kw, v.Sure), all = _owed[key.Net].Grows || !any ? want : want + mine; // wo nichts mehr wächst, nimmt es den anderen nichts weg
                long got = Math.Min(proven ? v.Sure : v.Kw, Later(key.Net, v.Size) + (mine == 0 ? 0 : rest * mine / all)); // das eigene Später zieht ab, wer danach fragt
                room[key.Net] += got; given += Math.Max(0, got - Later(key.Net, v.Size));
            }
            if (proven) _twice += Math.Max(0, given - Math.Max(0, left - later));
            long Mine(int net, long kw, long sure) => nobody ? Math.Max(0, kw) : Wants(net, kw, sure);
        }
        return room;

        long Part(int net, long part, long kw) => size[net] == 0 ? 0 : kw * part / size[net]; // ein Netz kann an mehreren Kohlenwegen hängen
        long Later(int net, long part) => Part(net, part, _owed[net].Later);
        long Lacks(int net, long part, long most) => Math.Min(most, Part(net, part, _owed[net].Short)); // mehr gäben seine Kraftwerke auch mit mehr Kohle nicht
        long Wants(int net, long kw, long sure) => Math.Max(0, _owed[net].Builds ? kw : sure);
    }

    /// <summary>
    /// Je Kohlenweg und Kabelnetz: So viel übrigen Strom dürfen seine Kraftwerke billig verkaufen. Nur gefragt, wo mehrere Netze an denselben Minen hängen: Ein
    /// volles Kraftwerk nähme sonst der Stadt nebenan die Kohle weg. Füllt sich dort noch ein Bunker, verkauft keins.
    /// </summary>
    Dictionary<(int Way, int Net), long> SaleLimits()
    {
        var limit = new Dictionary<(int, int), long>();
        var ways = Enumerable.Range(0, _plants.Count).Where(i => !_plants[i].Endless && (_plants[i].ReachesCity || _plants[i].LoadKw > 0)).GroupBy(i => _coalWay[i]);
        foreach (var way in ways)
        {
            if (way.All(i => _islandOf[i] == _islandOf[way.First()])) continue;
            bool fills = way.Any(i => _plants[i] is { Stocked: false, ReachesCity: true, AvailableKw: > 0 } p && _plantCoalKw[i] > p.LoadKw);
            long left = fills ? 0 : Math.Max(0, _coalWayKw[way.Key] - way.Sum(i => (long)_plants[i].LoadKw)), all = way.Sum(Rest);
            foreach (var net in way.GroupBy(i => _islandOf[i])) limit[(way.Key, net.Key)] = all == 0 ? 0 : left * net.Sum(Rest) / all;
        }
        return limit;
        long Rest(int i) => _plants[i] is { ReachesCity: true } p ? Math.Max(0, p.RestKw) : 0;
    }

    /// <summary>
    /// So viel mehr kann ein Kabelnetz auf Dauer geben als jetzt. Von der Kohle zählt nur, was die Minen nachliefern, sonst sähe ein voller Bunker nach
    /// mehr aus, als dahintersteckt. Was gerade aus dem Bunker kommt, geht ab. Hängt an denselben Masten ein anderes Netz, das übrig hat, kann es diesem
    /// abnehmen, was es gerade noch in die eigene Fabrik gibt, mehr aber nicht. Fehlt dem anderen Kohle, bekommt dieses die Fabrik später dazu.
    /// </summary>
    /// <param name="calm">bei Flaute, mit der Last, die gerade dafür verteilt ist</param>
    /// <param name="free">was in Netzen mit Sonne der Tagesplan sagt</param>
    long LastingRoom(int net, int group, bool calm, int[]? free = null)
    {
        var left = new long[_coalWayKw.Length]; long factory = 0, help = 0; var others = new HashSet<int>();
        for (int i = 0; i < left.Length; i++) left[i] = _coalWayKw[i];
        for (int i = 0; i < _plants.Count; i++) if (!_plants[i].Endless) left[_coalWay[i]] -= _plants[i].LoadKw;
        for (int i = 0; i < _sources.Count; i++)
            if (_islandOf[i] == net) factory += _sources[i].LoadKw;
            else if (_groupOf[_joints.Length + i] == group) others.Add(_islandOf[i]);
        for (int i = 0; i < _cities.Count; i++) if (IslandOf(i) == net) foreach (var e in _net[_joints.Length + _sources.Count + i]) factory -= e.Back.Flow; // mit dem Verlust bis dorthin
        long own = Room(net); // zuerst, was hier an Kohle übrig ist, hilft den anderen nicht mehr
        foreach (int other in others)
        {
            long room = Room(other); if (room >= 0) { help += room; continue; }
            long shop = 0, towns = 0; // dort geht die Kohle aus: Erst werden dessen Städte dunkel, dann fällt sein Teil der Fabrik auf dieses Netz zurück
            for (int i = 0; i < _sources.Count; i++) if (_islandOf[i] == other) shop += _sources[i].LoadKw;
            for (int i = 0; i < _cities.Count; i++) if (IslandOf(i) == other) foreach (var e in _net[_joints.Length + _sources.Count + i]) { shop -= e.Back.Flow; towns += e.Back.Flow; }
            for (int i = 0; i < _cities.Count; i++) if (IslandOf(i) == other) towns -= Math.Min(towns, _cities[i].Contract?.Kw ?? 0);
            help -= Math.Clamp(-room - towns, 0, Math.Max(0, shop));
        }
        return own + Math.Min(Math.Max(0, factory), help);

        long Room(int at)
        {
            if (free != null && _sunny[at]) return FreeForDeals(at, free);
            long sum = 0; var can = new Dictionary<int, long>();
            for (int i = 0; i < _sources.Count; i++)
            {
                var p = _sources[i]; if (_islandOf[i] != at) continue;
                long more = p is Plant || calm ? p.CalmKw - p.LoadKw : p.ReserveKw;
                if (p is Plant { Endless: false }) can[_coalWay[i]] = can.GetValueOrDefault(_coalWay[i]) + Math.Min(more, _plantCoalKw[i] - p.LoadKw); else sum += more;
            }
            foreach (var (way, kw) in can) { long take = Math.Min(left[way], kw); left[way] -= take; sum += take; }
            return sum;
        }
    }
}
