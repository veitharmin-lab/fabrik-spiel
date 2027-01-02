namespace Fabrik.Sim;

// Wie viel Kohle kommt auf Dauer bei welchen Kraftwerken an? Ein voller Bunker verrät das nicht: Solange wenig Strom gebraucht wird,
// füllen ihn auch zwei Minen. Wer dann einen Vertrag unterschriebe, stünde nach einer Minute im Dunkeln und zahlte Strafe.
// Bänder und Mühlen lassen nur durch, was sie schaffen, und was eine Industriestadt von einem Band nimmt, geht ab. Sonst wird im Zweifel zu viel
// gerechnet, damit nie Kohle fehlt, die in Wirklichkeit da ist: Was Öfen unterwegs davon nehmen, zählt nur in Netzen mit Sonne, und ein Splitter
// gibt jedem Ausgang so viel, wie er braucht.

public sealed partial class World
{
    /// <summary>Je Kraftwerk die Nummer seines Kohlenwegs. Kraftwerke mit derselben Nummer teilen sich dieselben Minen.</summary>
    internal int[] _coalWay = [];
    /// <summary>Je Kohlenweg: So viel Strom ergibt auf Dauer höchstens, was darauf ankommt und keine Industriestadt für ihre Öfen nimmt.</summary>
    internal long[] _coalWayKw = [];
    /// <summary>Je Kraftwerk: So viel davon gelangt höchstens bis zu ihm. Kohle, die erst hinter dem Splitter am Ast des Nachbarn dazukommt, hilft ihm nicht.</summary>
    internal long[] _plantCoalKw = [];
    /// <summary>Je Kraftwerk: So viel davon bekommt es, wenn alle an seinem Kohlenweg gleichmäßig laufen.</summary>
    internal long[] _plantShareKw = [];
    /// <summary>Je Kohlenweg: So viel bleibt davon, wenn alle Öfen an seinen Bändern laufen. In Netzen mit Sonne fiele ihr Verbrauch sonst erst nachts auf.</summary>
    internal long[] _coalWayRestKw = [];
    /// <summary>Städte, die Kohle von so einem Band nehmen, und für wie viel Strom das zuletzt gerechnet wurde.</summary>
    readonly List<(City City, int Kw)> _coalTowns = [];
    /// <summary>Ist so eine Stadt gewachsen, nimmt sie mehr.</summary>
    void FollowTowns() { if (_coalTowns.Exists(t => t.City.CoalForKw != t.Kw)) FindCoalWays(); }

    /// <summary>Nach jedem Umbau, jedem Upgrade und jeder Forschung, und wenn eine Industriestadt am Band wächst. Hängt nur daran, was dasteht, deshalb kommt nach dem Laden dasselbe heraus.</summary>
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

        // Ein Kraftwerk, zu dem gar keine Pumpe führt, steht still, und eins ohne Kabel auch. Was nicht mehr in seinen Bunker passt, verbrennen die anderen
        var fed = Fed(); var runs = _plants.Select(p => !p.NeedsWater || fed.Contains(p.Ports[0].Net)).ToArray();
        var live = new HashSet<int>(); for (int i = 0; i < runs.Length; i++) if (runs[i] && _plants[i].HasUse) live.Add(Root(belts + i));
        for (int i = 0; i < runs.Length; i++) runs[i] &= _plants[i].HasUse || !live.Contains(Root(belts + i));
        var dusty = new long[_plants.Count]; // so viel Staub kommt höchstens bis zu ihm
        _coalWay = new int[_plants.Count];
        var roots = new List<int>(); var kw = new long[_plants.Count]; long[] sum = new long[all], best = new long[all], bestDust = new long[all];
        for (int i = 0; i < belts; i++)
            for (int k = 0; k < _order[i].Ends; k++)
                if (Next(i, k) is var at && at >= belts && at < mills && runs[at - belts]) { long d = TakesDust(at) ? Math.Min(lane, dust[i]) : 0; dusty[at - belts] += d; kw[at - belts] += Energy(at, d, Math.Min(lane - d, coal[i])); }
        for (int i = 0; i < _plants.Count; i++)
        {
            int at = belts + i, root = Root(at);
            if ((_coalWay[i] = roots.IndexOf(root)) < 0) { _coalWay[i] = roots.Count; roots.Add(root); }
            if (!runs[i]) continue;
            long falls = TakesDust(at) ? ground[at] : 0; dusty[i] += falls; sum[root] += kw[i] += Energy(at, falls, own[at]); // was ohne Band gleich hineinfällt
            best[root] = Math.Max(best[root], EnergyOf(_plants[i].Kind, ItemType.Coal)); if (dusty[i] > 0) bestDust[root] = Math.Max(bestDust[root], EnergyOf(_plants[i].Kind, ItemType.Dust));
        }
        _plantCoalKw = kw;
        _coalTowns.Clear(); long[] towns = Eaten(false), eats = Eaten(true);
        _coalWayKw = [.. roots.Select(r => Worth(r, Math.Max(0, pool[r] - towns[r])))];
        _coalWayRestKw = [.. roots.Select(r => Worth(r, Math.Max(0, pool[r] - eats[r])))];
        var most = new long[roots.Count]; for (int i = 0; i < _plants.Count; i++) if (runs[i]) most[_coalWay[i]] += MaxKwOf(_plants[i].Kind);
        _plantShareKw = [.. _plants.Select((p, i) => runs[i] ? Math.Min(kw[i], _coalWayKw[_coalWay[i]] * MaxKwOf(p.Kind) / most[_coalWay[i]]) : 0)];

        long Worth(int root, long pieces) { long ground = Math.Min(pieces, staub[root]); return Math.Min(sum[root], Burnt(root, ground, bestDust[root] > 0 ? ItemType.Dust : ItemType.Coal) + Burnt(root, pieces - ground, ItemType.Coal)); }
        // So viel nehmen Öfen und Industriestädte höchstens von einem Weg. Liegt ein Ofen an zwei Bändern, kann er alles von einem holen. Hinter einem Splitter
        // bleibt dem Ast zum Kraftwerk aber immer sein gleicher Anteil, auch wenn die Öfen am anderen Ast mehr wollen
        long[] Eaten(bool ovens)
        {
            var wants = new long[belts]; var room = new long[belts]; var ring = new HashSet<int>(); long[] into = (long[])own.Clone(), sums = new long[all];
            var got = new Dictionary<(Entity, int), (long Most, long Wants)>(); var grinds = new long[_mills.Count]; bool any = false;
            for (int pass = 0; pass < 2; pass++) // von vorn nach hinten: Was wollen sie, und was nimmt ein Kraftwerk? Beim zweiten Mal steht auch fest, wohin die Mühlen mahlen
            {
                for (int i = 0; i < belts; i++)
                {
                    wants[i] = room[i] = 0;
                    for (int k = 0; k < _order[i].Ends; k++) { var (w, r) = Ask(i, k); wants[i] += w; room[i] += r; if (Next(i, k) is var to && to < belts && to >= i) ring.Add(Root(i)); }
                    (wants[i], room[i]) = (Math.Min(lane, wants[i]), Math.Min(lane, room[i])); any |= wants[i] > 0;
                }
                if (!any) return sums;
                for (int m = 0; m < _mills.Count; m++) grinds[m] = _mills[m].Feeder == null ? 0 : Math.Min(grind, RoomAt(At(_mills[m].Target, _mills[m].Dir)));
            }
            for (int i = belts - 1; i >= 0; i--) // von hinten nach vorn: Was kommt davon höchstens bei ihnen an?
            {
                long flow = Math.Min(lane, into[i]); if (flow == 0) continue;
                int ends = _order[i].Ends, open = 0; long want = 0, keeps = 0;
                for (int k = 0; k < ends; k++) if (Ask(i, k) is var (w, r) && w + r > 0) { open++; if (r == 0) want += w; }
                for (int k = 0; k < ends; k++) if (Ask(i, k) is var (w, r) && r > 0) keeps += Math.Min(w + r, flow / open);
                long gone = Math.Min(want, flow - keeps);
                for (int k = 0; k < ends; k++)
                {
                    var (w, r) = Ask(i, k); long part = r > 0 ? flow - gone : want == 0 ? 0 : gone * w / want; if (part == 0) continue;
                    if (Next(i, k) is >= 0 and var to) { if (to < belts) into[to] += part; }
                    else if (w > 0) { var key = (Goal(i, k)!, Root(i)); got[key] = (got.GetValueOrDefault(key).Most + part, w); }
                }
            }
            foreach (var ((goal, way), (most, want)) in got)
            {
                sums[way] += ring.Contains(way) ? want : Math.Min(most, want);
                if (!ovens && goal is City c && !_coalTowns.Exists(t => t.City == c)) _coalTowns.Add((c, c.CoalForKw));
            }
            return sums;

            (long Wants, long Room) Ask(int i, int k) => Next(i, k) is >= 0 and var to ? (to < belts ? wants[to] : 0, RoomAt(to)) : (Hunger(Goal(i, k), _order[i] is Splitter s ? s.WayOf(k) : _order[i].Dir), 0);
            long RoomAt(int at) => at < 0 ? 0 : at < belts ? room[at] : at >= mills ? grinds[at - mills] : !runs[at - belts] ? 0
                : MaxKwOf(_plants[at - belts].Kind) * Piece / EnergyOf(_plants[at - belts].Kind, TakesDust(at) ? ItemType.Dust : ItemType.Coal);
            long Hunger(Entity? goal, Dir way) => !Takes(goal, way) ? 0 : goal is City c ? (long)c.CoalForKw * c.Type.CoalGramsPerMw * Piece / City.BurntPerCoal : ovens && goal is Works { Feeder: not null } f ? CoalFor(f.Recipe) : 0;
        }
        long CoalFor(Recipe r) => r.In.Where(p => p.Item == ItemType.Coal).Sum(p => p.Count * Piece / (r.Steps * r.StepTicks));
        long Burnt(int root, long pieces, ItemType fuel) // Hängen verschiedene Kraftwerke daran, holt das schwächere aus seinem Anteil weniger heraus
        {
            long top = fuel == ItemType.Dust ? bestDust[root] : best[root], most = pieces * top / Piece; int share = 0;
            bool Burns(int i) => runs[i] && Root(belts + i) == root && (fuel == ItemType.Coal || dusty[i] > 0);
            for (int i = 0; i < _plants.Count; i++) if (Burns(i)) share++;
            for (int i = 0; i < _plants.Count; i++)
                if (Burns(i) && EnergyOf(_plants[i].Kind, fuel) is var e && e < top)
                    most -= Math.Min(fuel == ItemType.Dust ? Math.Min(pieces / share, dusty[i]) : pieces / share, Math.Min(MaxKwOf(_plants[i].Kind), kw[i]) * Piece / e) * (top - e) / Piece;
            return most;
        }
        long Grinds(int mill, long[] into) => _mills[mill - mills].Feeder == null ? 0 : Math.Min(grind, into[mill]); // ohne Strom steht sie

        bool TakesDust(int plant) => _plants[plant - belts].Spec.DustPercent > 0;
        long Energy(int plant, long dust, long coal) { var kind = _plants[plant - belts].Kind; return dust * EnergyOf(kind, ItemType.Dust) / Piece + coal * EnergyOf(kind, ItemType.Coal) / Piece; }
        int At(Entity? e, Dir way) => !Takes(e, way) ? -1 : e is Conveyor c ? c.Number : places.GetValueOrDefault(e!, -1);
        int Next(int i, int k) => _order[i] is Splitter s ? At(s.After(k), s.WayOf(k)) : next[i];
        Entity? Goal(int i, int k) => _order[i] is Splitter s ? s.After(k) : _order[i].Target;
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

    /// <summary>Je Kohlenweg: Hängen Kraftwerke in verschiedenen Kabelnetzen daran?</summary>
    bool[] _sharedWay = [];
    void FindSharedWays()
    {
        _sharedWay = new bool[_coalWayKw.Length]; var net = new int[_sharedWay.Length];
        for (int i = 0; i < _plants.Count; i++)
            if (_plants[i].Endless || _net[_joints.Length + i].Count == 0) continue;
            else if (net[_coalWay[i]] == 0) net[_coalWay[i]] = _islandOf[i];
            else _sharedWay[_coalWay[i]] |= net[_coalWay[i]] != _islandOf[i];
    }

    /// <summary>
    /// Je Kabelnetz: So viel mehr brauchen seine Städte am Tag wieder, so viel fehlt ihnen schon jetzt. Kann dort noch eine wachsen, wird gerade gebaut, und
    /// wie viel braucht das nächste Stockwerk, das dafür am wenigsten braucht?
    /// </summary>
    (int Later, int Short, bool Grows, bool Builds, int Step)[] _owed = [];
    /// <summary>So viel vom freien Strom steht bei zwei Netzen zugleich: Eine fertige Stadt könnte es für einen Vertrag brauchen, ihre Nachbarin zum Wachsen.</summary>
    long _twice;
    /// <summary>Je Kohlenweg und Kabelnetz, wo sich mehrere Netze die Minen teilen: So viel steht diesem Netz davon noch zu.</summary>
    readonly Dictionary<(int Way, int Net), long> _kept = new();

    /// <summary>Merkt sich bei jeder Verteilung, was anderen Netzen an denselben Minen noch zusteht.</summary>
    /// <param name="most">So viel käme höchstens an. Passt kein Stockwerk mehr durchs Kabel, wächst dort nichts</param>
    void CountOwed(int[] need, int[] demand, int[] supplied, int[] most)
    {
        _owed = new (int, int, bool, bool, int)[_islandOf.Length + 1]; var rest = new long[_owed.Length];
        for (int i = 0; i < _plants.Count; i++) rest[_islandOf[i]] += _plants[i].RestKw;
        for (int i = 0; i < _cities.Count; i++)
        {
            ref var o = ref _owed[IslandOf(i)]; var c = _cities[i];
            o.Later += need[i] - demand[i]; o.Short += Math.Max(0, demand[i] - supplied[i]);
            if (!c.Connected || c.Built || c.Held || most[i] - need[i] < c.NextFloorKw) continue;
            o.Step = o.Grows ? Math.Min(o.Step, c.NextFloorKw) : c.NextFloorKw; o.Grows = true; o.Builds |= c.Builds;
        }
        // Ein Kraftwerk, an dem nur die Fabrik hängt: Auch was ihr fehlt, steht der Stadt am Nachbarkabel nicht zum Wachsen zu
        int factory = _joints.Length + _sources.Count + _cities.Count; var shop = new long[_groups + 1]; var size = new long[_groups + 1];
        for (int i = 0; i < _poleNets.Count; i++) shop[GroupOfPoles(i)] += Math.Max(0, _poleNets[i].NeedKw - _net[factory + 1 + i].Find(e => e.To == factory)!.Flow);
        for (int i = 0; i < _plants.Count; i++) if (Group(i) is var at && _plants[i].ReachesCity) shop[at] = 0; else size[at] += MaxKwOf(_plants[i]);
        for (int i = 0; i < _plants.Count; i++) if (Group(i) is var at && shop[at] > 0 && size[at] > 0) _owed[_islandOf[i]].Short += (int)(shop[at] * MaxKwOf(_plants[i]) / size[at]);
        var only = new bool[_owed.Length]; for (int i = 0; i < _plants.Count; i++) only[_islandOf[i]] |= !_plants[i].ReachesCity; // eine Stadt nimmt nur ganze Stockwerke, der Fabrik hilft jedes Kilowatt
        for (int i = 0; i < _owed.Length; i++) if (rest[i] >= (only[i] ? 1 : _owed[i].Short)) _owed[i].Short = 0; // dann hält ein Kabel es auf, nicht die Kohle
        int Group(int plant) => _groupOf[_joints.Length + plant];
    }

    /// <summary>
    /// Je Kabelnetz: So viel mehr geben seine Kohlekraftwerke, und zwar auf Dauer. Keines mehr, als es gerade kann, und alle zusammen nicht mehr, als die Minen
    /// nachliefern. Unter null läuft dort schon mehr, als an Kohle nachkommt. Danach richtet sich, wie weit Städte wachsen und was als frei angezeigt wird.
    /// </summary>
    /// <param name="proven">Nur gut gefüllte Bunker zählen mit, was sie übrig haben. Die Rechnung nimmt im Zweifel zu viel Kohle an, ein Bunker, der nicht voll wird, verrät das</param>
    long[] CoalRoom(bool proven)
    {
        var room = new long[_islandOf.Length + 1]; var size = new long[room.Length]; var sures = new long[room.Length]; var load = new long[_coalWayKw.Length];
        var can = new Dictionary<(int Way, int Net), (long Kw, long Sure, long Load, long Size, long Lacks)>();
        var fills = new bool[_coalWayKw.Length]; // wird an einem Kohlenweg ein Bunker nicht voll, obwohl es nach der Rechnung reichte, bleibt dort nichts liegen, womit ein neues Haus auskäme
        for (int i = 0; i < _plants.Count; i++) fills[_coalWay[i]] |= _plants[i] is { ReachesCity: true, Stocked: false, Endless: false } p && _plantCoalKw[i] > p.LoadKw;
        for (int i = 0; i < _plants.Count; i++)
        {
            var p = _plants[i]; int net = _islandOf[i]; if (!p.ReachesCity && p.LoadKw == 0 && _owed[net].Short == 0) continue;
            long most = p.ReachesCity ? p.RestKw : 0, sure = p.Stocked && (p.Endless || !fills[_coalWay[i]]) ? most : 0;
            if (p.Endless) { room[net] += proven ? sure : most; sures[net] += sure; continue; }
            long comes = _plantCoalKw[i] - p.LoadKw, full = MaxKwOf(p); var key = (_coalWay[i], net); var v = can.GetValueOrDefault(key); sure = Math.Min(sure, comes);
            can[key] = (v.Kw + Math.Min(most, comes), v.Sure + sure, v.Load + p.LoadKw, v.Size + full, v.Lacks + Math.Max(0, Math.Min(full - p.LoadKw, comes)));
            load[key.Item1] += p.LoadKw; size[net] += full; sures[net] += sure;
        }
        if (proven) { _twice = 0; _kept.Clear(); }
        foreach (var way in can.GroupBy(c => c.Key.Way))
        {
            long left = _coalWayKw[way.Key] - load[way.Key];
            if (way.Count() == 1 || left < 0) // jedes Netz trägt seinen Teil vom Mangel
            {
                foreach (var (key, v) in way) room[key.Net] += Math.Min(proven ? v.Sure : v.Kw, left >= 0 ? left : left * v.Load / load[way.Key]);
                continue;
            }
            if (proven) foreach (var (key, v) in way) _kept[key] = Later(key.Net, v.Size) + Lacks(key.Net, v.Lacks);
            Share([.. way.Select(c => (c.Key.Net, c.Value.Kw, c.Value.Sure, Later(c.Key.Net, c.Value.Size), Lacks(c.Key.Net, c.Value.Lacks)))], left);
        }
        return room;

        long Later(int net, long part) => Part(net, part, _owed[net].Later);
        // Mehr gäben seine Kraftwerke auch mit mehr Kohle nicht. Nicht nach ihrer Größe geteilt: An einem anderen Kohlenweg ist vielleicht gar nichts mehr zu holen
        long Lacks(int net, long most) => Math.Min(most, _owed[net].Short);
        long Part(int net, long part, long kw) => size[net] == 0 ? 0 : kw * part / size[net]; // ein Netz kann an mehreren Kohlenwegen hängen

        // Hängen mehrere Netze an denselben Minen, gehört jedem zuerst, was seine Städte am Tag wieder brauchen (Later) oder was ihnen jetzt schon fehlt (Lacks). Vom
        // Rest bekommt erst jedes ein ganzes Stockwerk, das damit bauen kann, solange es reicht: Wo schon gebaut wird, zuerst, danach das kleinste. Zu gleichen
        // Teilen bekäme sonst jedes etwas weniger als ein Haus, und alle Städte stünden still. Was dann noch bleibt, teilen sie sich
        void Share((int Net, long Kw, long Sure, long Later, long Lacks)[] nets, long left)
        {
            long later = nets.Sum(n => n.Later), lacks = nets.Sum(n => n.Lacks), rest = Math.Max(0, left - later - lacks), given = 0;
            bool any = nets.Any(n => _owed[n.Net].Grows), nobody = nets.All(n => Wants(n) == 0);
            var step = new long[nets.Length]; long open = rest;
            foreach (int i in Enumerable.Range(0, nets.Length).Where(i => Ready(nets[i])).OrderBy(i => _owed[nets[i].Net].Builds ? 0 : 1).ThenBy(i => _owed[nets[i].Net].Step).ThenBy(i => nets[i].Net))
                if (Floor(nets[i]) is var kw && kw <= open) { step[i] = kw; open -= kw; }
            long want = nets.Select((n, i) => _owed[n.Net].Grows || !any ? More(i) : 0).Sum();
            for (int i = 0; i < nets.Length; i++)
            {
                var n = nets[i]; bool grows = _owed[n.Net].Grows;
                long share = grows || !any ? want == 0 ? 0 : open * More(i) / want : want + More(i) == 0 ? 0 : rest * More(i) / (want + More(i)); // wo nichts mehr wächst, nimmt es den anderen nichts weg
                long got = Math.Min(proven ? n.Sure : n.Kw, n.Later + Math.Min(n.Lacks, Math.Max(0, left - later - lacks + n.Lacks)) + step[i] + share); // das eigene Später zieht ab, wer danach fragt
                if (!proven && grows && !Ready(n) && open >= Floor(n)) got = Math.Max(got, Math.Min(n.Kw, n.Later + Floor(n))); // das bekommt es, sobald sein Bunker gut gefüllt ist
                room[n.Net] += got; given += Math.Max(0, got - n.Later);
            }
            if (proven) _twice += Math.Max(0, given - Math.Max(0, left - later));

            long More(int i) => Math.Max(0, (nobody ? nets[i].Kw : Wants(nets[i])) - step[i]);
        }
        long Wants((int Net, long Kw, long Sure, long Later, long Lacks) n) => Math.Max(0, _owed[n.Net].Builds ? n.Kw : n.Sure);
        bool Ready((int Net, long Kw, long Sure, long Later, long Lacks) n) => _owed[n.Net].Grows && (_owed[n.Net].Builds || sures[n.Net] >= _owed[n.Net].Step) && Wants(n) > 0;
        long Floor((int Net, long Kw, long Sure, long Later, long Lacks) n) => Math.Min(_owed[n.Net].Step, Math.Max(0, n.Kw)); // den Rest vom Stockwerk gibt ein anderer Kohlenweg
    }

    /// <summary>
    /// Je Kohlenweg: So viel übrigen Strom dürfen seine Kraftwerke billig verkaufen. Nur gefragt, wo mehrere Netze an denselben Minen hängen: Ein
    /// volles Kraftwerk nähme sonst der Stadt oder der Fabrik nebenan die Kohle weg. Füllt sich dort noch ein Bunker, verkauft keins. Ist er einmal voll,
    /// gilt das bis knapp über drei Viertel, sonst hielte der Verkauf ihn genau an der Grenze, ab der eine Stadt bauen darf, und alles spränge hin und her.
    /// </summary>
    long[] SaleLimits()
    {
        var limit = new long[_coalWayKw.Length]; var net = new int[limit.Length]; var load = new long[limit.Length]; var fills = new bool[limit.Length]; Array.Fill(limit, long.MaxValue);
        for (int i = 0; i < _plants.Count; i++)
        {
            var p = _plants[i]; int way = _coalWay[i]; if (p.Endless || !p.ReachesCity && p.LoadKw == 0 && _owed[_islandOf[i]].Short == 0) continue;
            if (net[way] == 0) net[way] = _islandOf[i]; else if (net[way] != _islandOf[i]) limit[way] = 0;
            load[way] += p.LoadKw; fills[way] |= !p.FeedsLabs && (p.ReachesCity ? p.AvailableKw > 0 : _owed[_islandOf[i]].Short > 0) && _plantCoalKw[i] > p.LoadKw;
        }
        for (int i = 0; i < limit.Length; i++) if (limit[i] == 0 && !fills[i]) limit[i] = Math.Max(0, _coalWayKw[i] - load[i]);
        return limit;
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
        if (!calm) foreach (var (key, kw) in _kept) left[key.Way] -= kw; // ein Vertrag soll der Stadt am Nachbarkabel nicht nehmen, was sie morgens wieder braucht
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
            if (free != null && _sunny[at]) return free[at];
            long sum = 0; var can = new Dictionary<int, long>();
            for (int i = 0; i < _sources.Count; i++)
            {
                var p = _sources[i]; if (_islandOf[i] != at) continue;
                long more = p is Plant || calm ? p.CalmKw - p.LoadKw : p.ReserveKw;
                if (p is Plant { Endless: false }) can[_coalWay[i]] = can.GetValueOrDefault(_coalWay[i]) + Math.Min(more, _plantCoalKw[i] - p.LoadKw); else sum += more;
            }
            foreach (var (way, kw) in can) { long own = calm ? 0 : _kept.GetValueOrDefault((way, at)), take = Math.Min(left[way] + own, kw); left[way] -= Math.Max(0, take - own); sum += take; }
            return sum;
        }
    }
}
