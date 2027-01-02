namespace Fabrik.Sim;

// Der Weg aus der Region hinaus: Umspannwerk, Fernmasten bis zum Kartenrand und die Abschlussaufgabe. Danach geht über dieselbe
// Leitung ins Land, was die Fabrik übrig hat. Alle Stellschrauben stehen in ExportRules, der Strom läuft durch das Netz in Power.cs.

public static class ExportRules
{
    public const long StationPrice = 400_000, TowerPrice = 40_000;
    public const int Span = 40;          // Felder von Mast zu Mast, 200 m
    public const int EdgeReach = 20;     // so nah am Kartenrand spannt sich die Leitung von selbst hinaus
    /// <summary>So viel vom Tagesbedarf aller fertigen Städte muss während der Aufgabe zusätzlich hinaus.</summary>
    public const int SharePercent = 10;
    public const int RoundKw = 10_000;
    /// <summary>Ein Tag und eine Nacht.</summary>
    public const int CleanTicks = World.DayTicks;
}

/// <summary>Nimmt an drei Seiten Kabel auf und gibt den Strom an der vierten über ein Portal auf die Fernleitung.</summary>
public sealed class GridStation(int x, int y, Dir dir) : Entity(EntityKind.GridStation, x, y, dir)
{
    /// <summary>Isolatoren sitzen überall außer unter dem Portal.</summary>
    public bool TakesOn(Dir side) => side != Dir;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Gittermast. Er hängt sich von selbst an das nächste Stück Fernleitung in Reichweite.</summary>
public sealed class GridTower(int x, int y) : Entity(EntityKind.GridTower, x, y, Dir.East)
{
    /// <summary>Umspannwerk oder Mast, von dem die Leitung kommt. Null, solange er zu weit weg steht.</summary>
    public Entity? From { get; internal set; }
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Wie weit man auf dem Weg aus der Region ist.</summary>
public enum FinaleStage : byte
{
    Cities,  // noch nicht alle Städte fertig gebaut
    Line,    // die Fernleitung reicht noch nicht hinaus
    Power,   // irgendwo fehlt Strom
    Running, // die Zeit läuft
    Done,
}

public sealed partial class World
{
    readonly List<GridTower> _towers = new();
    public IReadOnlyList<GridTower> Towers => _towers;
    /// <summary>Es gibt höchstens eins.</summary>
    public GridStation? Station { get; private set; }

    public bool CitiesBuilt { get { foreach (var c in _cities) if (!c.Built) return false; return true; } }
    static bool IsExport(EntityKind k) => k is EntityKind.GridStation or EntityKind.GridTower;
    BuildState StateOfExport() => CitiesBuilt ? BuildState.Free : Realm.RegionDone || _cities.Count(c => c.Built) * 2 >= _cities.Count ? BuildState.Locked : BuildState.Hidden;

    // ---- Leitung ----

    /// <summary>Der letzte Mast vor dem Kartenrand. Null, solange die Leitung nicht hinausreicht.</summary>
    public GridTower? ExitTower { get; private set; }
    /// <summary>Über diese Seite der Karte geht sie hinaus.</summary>
    public Dir ExitSide { get; private set; }
    public bool LineComplete => ExitTower != null;
    /// <summary>Hängt das Umspannwerk an einem Kabel?</summary>
    public bool StationWired => Station != null && _exportNets.Length > 0;
    /// <summary>Alle Masten vom Umspannwerk bis zum Kartenrand.</summary>
    public List<GridTower> LineWay()
    {
        var way = new List<GridTower>();
        for (var t = ExitTower; t != null; t = t.From as GridTower) way.Add(t);
        way.Reverse();
        return way;
    }

    /// <summary>Doppelte Koordinaten der Mitte, so bleibt es bei ganzen Zahlen.</summary>
    static (int x, int y) Center(Entity e) => (2 * e.X + e.Size, 2 * e.Y + e.Size);
    static bool Spans(int ax, int ay, int bx, int by, out long square)
    {
        long dx = ax - bx, dy = ay - by;
        return (square = dx * dx + dy * dy) <= 4L * ExportRules.Span * ExportRules.Span;
    }
    /// <summary>Reicht die Leitung von hier bis zu einem Mast an dieser Stelle? Vom Umspannwerk geht sie nur auf der Seite mit dem Portal weg.</summary>
    static bool Hangs(Entity from, int x, int y, out long square)
    {
        var (fx, fy) = Center(from); int size = SizeOf(EntityKind.GridTower), tx = 2 * x + size, ty = 2 * y + size;
        return Spans(fx, fy, tx, ty, out square) && (from is not GridStation || (tx - fx) * from.Dir.Dx() + (ty - fy) * from.Dir.Dy() >= from.Size + size);
    }

    /// <summary>Woran sich ein Mast an dieser Stelle hängen würde. Nur was schon mit dem Umspannwerk verbunden ist, zählt.</summary>
    public Entity? LineFrom(int x, int y) => LineFrom(Station, _towers, x, y);
    static Entity? LineFrom(GridStation? station, List<GridTower> towers, int x, int y)
    {
        Entity? best = null; long least = long.MaxValue;
        if (station != null && Hangs(station, x, y, out long d)) (best, least) = (station, d);
        foreach (var t in towers) if (t.From != null && Hangs(t, x, y, out d) && d < least) (best, least) = (t, d);
        return best;
    }

    /// <summary>Die Fernleitung, wie sie aussähe, wenn alles Geplante schon stünde. Umspannwerk und Masten sind nur Abbilder, sie gehören nicht zur Welt.</summary>
    public sealed record LinePlan(GridStation? Station, List<GridTower> Towers)
    {
        /// <summary>Woran sich ein weiterer Mast hängen würde.</summary>
        public Entity? From(int x, int y) => LineFrom(Station, Towers, x, y);
    }
    public LinePlan PlanLine()
    {
        var station = Station == null ? null : new GridStation(Station.X, Station.Y, Station.Dir);
        var towers = _towers.ConvertAll(t => new GridTower(t.X, t.Y));
        foreach (var o in _orders)
            if (o.Type != OrderType.Build) continue;
            else if (o.Kind == EntityKind.GridTower) towers.Add(new(o.X, o.Y));
            else if (o.Kind == EntityKind.GridStation) station = new(o.X, o.Y, o.Dir);
        Connect(station, towers);
        return new(station, towers);
    }

    /// <summary>Die Seite, über die eine Leitung von einem Mast an dieser Stelle hinausginge. Null, wenn der Kartenrand zu weit weg ist.</summary>
    public Dir? EdgeAt(int x, int y)
    {
        var (side, far) = MapEdge(x, y);
        return far <= 2 * ExportRules.EdgeReach ? side : null;
    }
    /// <summary>Der nächste Kartenrand, von der Mitte eines Masts aus in halben Feldern.</summary>
    public (Dir side, int far) MapEdge(int x, int y)
    {
        int size = SizeOf(EntityKind.GridTower), cx = 2 * x + size, cy = 2 * y + size;
        var best = (Dir.East, 2 * Width - cx);
        foreach (var next in new[] { (Dir.South, 2 * Height - cy), (Dir.West, cx), (Dir.North, cy) }) if (next.Item2 < best.Item2) best = next;
        return best;
    }

    /// <summary>Hängt jeden Mast an das nächste verbundene Stück.</summary>
    static void Connect(GridStation? station, List<GridTower> towers)
    {
        foreach (var t in towers) t.From = null;
        if (station == null) return;
        var open = new List<GridTower>(towers);
        while (open.Count > 0)
        {
            GridTower? next = null; Entity? from = null; long least = long.MaxValue;
            foreach (var t in open)
            {
                if (Hangs(station, t.X, t.Y, out long d) && d < least) (next, from, least) = (t, station, d);
                foreach (var o in towers) if (o.From != null && Hangs(o, t.X, t.Y, out d) && d < least) (next, from, least) = (t, o, d);
            }
            if (next == null) break;
            next.From = from; open.Remove(next);
        }
    }

    /// <summary>Verbindet alle Masten neu und sucht, wo die Leitung hinausgeht.</summary>
    void RebuildLine()
    {
        ExitTower = null;
        Connect(Station, _towers);
        int near = 2 * ExportRules.EdgeReach + 1;
        foreach (var t in _towers) if (t.From != null && MapEdge(t.X, t.Y) is var (side, far) && far < near) (ExitTower, ExitSide, near) = (t, side, far);
    }

    // ---- Strom ----

    /// <summary>Knoten des Umspannwerks, der letzte im Netz.</summary>
    int ExportNode => ChargeNode + 1;
    /// <summary>So viel soll hinaus, und so viel kommt am Umspannwerk an.</summary>
    public int ExportWantKw { get; private set; }
    public int ExportKw { get; private set; }
    /// <summary>So viel könnte auf Dauer hinaus, auch am Abend. Erst nach der Abschlussaufgabe.</summary>
    public int ExportOfferKw { get; private set; }
    /// <summary>Und so viel ist es gerade jetzt. In einer Flaute weniger, denn was nicht hinausgeht, zahlt auch keiner.</summary>
    public int ExportNowKw { get; private set; }
    public bool ExportFull => ExportKw >= ExportWantKw;

    /// <summary>Bringt dem Umspannwerk, was nach Fabrik, Verträgen und Städten noch da ist, höchstens aber so viel, wie hinaussoll. Der Verlust im Kabel kommt obendrauf.</summary>
    /// <param name="narrow">je Kabelnetz: Eine volle Leitung ließ nicht mehr durch</param>
    void PowerExport(bool[] seen, bool[] narrow)
    {
        ExportKw = 0; _sunExport = new int[_plans.Length]; KeepForCalm();
        if (ExportWantKw == 0 || Station == null) return;
        for (int i = 0; i < _sources.Count; i++) { var p = _sources[i]; p.OfferKw = p.LoadKw + (p.Saving || p.Holding ? 0 : p.RestKw - _forCalm[i]); }
        int want = ExportWantKw; HoldForNight();
        for (int i = 0; i < _sources.Count; i++) if (PlanAt(_islandOf[i]) != null) _sunExport[_islandOf[i]] -= _sources[i].LoadKw;
        int[] closed = [.. _sinks, LabNode, ChargeNode];
        long before = _lines.Sum(l => (long)l.LossKw);
        int came = 0, there = 0; var full = new bool[narrow.Length];
        for (int round = 0; round < 10 && there < want; round++)
        {
            // Der Verlust wächst mit dem Strom, deshalb im selben Verhältnis etwas mehr
            int more = there <= 0 ? want : (int)Math.Min((long)(want - there) * came / there + 2, int.MaxValue / 8);
            Array.Clear(full);
            int got = Distribute(more, ExportNode, closed, seen, narrow: full);
            if (got == 0) break;
            came += got;
            CountLoss(new int[_cities.Count]);
            there = came - Math.Clamp((int)(_lines.Sum(l => (long)l.LossKw) - before), 0, came);
        }
        ExportKw = Math.Min(there, want);
        for (int i = 0; i < _sources.Count; i++) if (PlanAt(_islandOf[i]) != null) _sunExport[_islandOf[i]] += _sources[i].LoadKw;
        if (ExportKw < want) for (int i = 0; i < full.Length; i++) narrow[i] |= full[i];
    }

    /// <summary>So viel jeder Quelle bleibt in der Region, obwohl es gerade übrig ist.</summary>
    int[] _forCalm = [];
    /// <summary>
    /// Ohne Sonne sind die Speicher für die Flaute da: Dem Land geben sie nur ihre obere Hälfte, und was der Wind übrig hat, füllt sie erst bis dorthin.
    /// Heben sie etwas für Verträge auf, bekommt es gar nichts aus ihnen, und der Wind füllt sie ganz. Sonst stünden die eigenen Städte in der nächsten Flaute im Dunkeln, weil das Land die Speicher geleert hat. Mit Sonne teilt HoldForNight ein, und
    /// in der Abschlussaufgabe darf alles helfen. Ein Netz nur für die Fernleitung muss nichts aufheben.
    /// </summary>
    void KeepForCalm()
    {
        _forCalm = new int[_sources.Count];
        if (!FinaleDone || _stores.Count == 0) return;
        foreach (int net in _exportNets)
        {
            if (PlanAt(net) != null || !_poleIslands.Any(nets => nets.Contains(net)) && !_cities.Exists(c => c.Connected && IslandOf(_cities.IndexOf(c)) == net)) continue;
            long want = 0, wind = 0;
            for (int i = 0; i < _sources.Count; i++)
                if (_islandOf[i] != net) continue;
                else if (_sources[i] is Store s && (!s.Half || s.Keep > 0)) { _forCalm[i] = s.RestKw; if (s is { LoadKw: 0, Room: true }) want += s.TakeKw; }
                else if (_sources[i].Charges) wind += _sources[i].AvailableKw - _sources[i].LoadKw;
            long keep = Math.Min(want, wind);
            for (int i = 0; i < _sources.Count && keep > 0; i++)
            {
                if (_islandOf[i] != net || !_sources[i].Charges) continue;
                long free = _sources[i].AvailableKw - _sources[i].LoadKw, part = free == 0 ? 0 : free * keep / wind;
                _forCalm[i] = (int)part; wind -= free; keep -= part;
            }
        }
    }

    /// <summary>So viel geben die Quellen jedes Netzes mit Sonne davon, mit dem Verlust. Die eines anderen helfen manchmal über die Masten.</summary>
    int[] _sunExport = [];
    int[] _flows = [], _loads = [];

    /// <summary>
    /// Was könnte auf Dauer hinaus? Gemessen wird, was die Kraftwerke übrig haben und die Kabel durchlassen.
    /// Abgezogen ist, was die Städte am Abend mehr brauchen, und was die Minen auf Dauer nicht nachliefern. Alle Flüsse stehen danach wieder wie vorher.
    /// </summary>
    void MeasureExport(bool[] seen)
    {
        ExportOfferKw = ExportNowKw = 0;
        if (!FinaleDone || !LineComplete) return;
        // Netze mit Sonne rechnen den ganzen Tag voraus, dort stecken Abend, Nacht und Kohle schon mit drin
        // je Netz mit Sonne: left auf Dauer, today heute, wenn die Speicher noch nicht voll sind. Mehr lässt HoldForNight nicht hinaus
        long sun = 0, low = 0; bool plain = false; long[] left = new long[_plans.Length], today = new long[_plans.Length], oil = OilForOthers();
        for (int i = 0; i < _plans.Length; i++)
        {
            if (_plans[i] is not { } plan || !_exportNets.Contains(i)) continue;
            sun += left[i] = plan.SpareFlat() - _sunExport[i] - oil[i]; // der Tagesplan rechnet ohne die Fernleitung
            low += left[i] - (today[i] = plan.SpareFlatNow(DayTick) - _sunExport[i] - oil[i]);
        }
        foreach (int net in _exportNets) plain |= !Planned(net);
        bool Planned(int net) => PlanAt(net) != null;
        long rest = plain ? -MissingCoalKw() : 0;
        foreach (int net in _exportNets) if (!Planned(net)) rest -= oil[net];
        // Nur was am selben Netz hängt. Eine Stadt mit eigenem Netz lebt nicht von diesem Strom und gibt auch nichts dazu
        for (int i = 0; i < _sources.Count; i++) if (_sources[i].ReachesCity && !Planned(_islandOf[i]) && _exportNets.Contains(_islandOf[i])) rest += SteadyKw(_sources[i]);
        for (int i = 0; i < _cities.Count; i++) if (_cities[i].Connected && !Planned(IslandOf(i)) && _exportNets.Contains(IslandOf(i))) rest -= Math.Max(0, _cities[i].EveningKw - _cities[i].DemandKw);
        rest += sun;
        long most = rest - low;
        if (rest > 0) rest = Math.Min(rest, PassKw(seen, p => Planned(_islandOf[p]) ? MostKw(_sources[p]) - _sources[p].LoadKw : SteadyKw(_sources[p]), left));
        ExportOfferKw = (int)Math.Clamp(ExportKw + rest, 0, int.MaxValue);
        long now = 0; var nets = new long[left.Length];
        for (int i = 0; i < _sources.Count; i++)
            if (_sources[i].ReachesCity && _exportNets.Contains(_islandOf[i])) if (Planned(_islandOf[i])) nets[_islandOf[i]] += NowKw(i); else now += NowKw(i);
        foreach (int net in _exportNets) if (Planned(net)) now += Math.Min(nets[net], today[net]);
        now = Math.Min(Math.Min(rest, most), Math.Max(0, now));
        // Ein leerer Speicher neben dem Umspannwerk hilft gerade nichts, und was nur an einer Stadt hängt, kommt nicht bis hierher
        if (now > 0) now = Math.Min(now, PassKw(seen, NowKw, today));
        ExportNowKw = (int)Math.Clamp(ExportKw + now, 0, int.MaxValue);
    }
    /// <summary>
    /// Kraftwerke an einer Ölleitung bekommen alle gleich viel, auch wenn sie an verschiedenen Kabelnetzen hängen. Brauchen die Städte eines Netzes ohne
    /// Fernleitung mehr als dessen Teil, geben die anderen dem Land so viel weniger. Je Netz, in kW.
    /// </summary>
    long[] OilForOthers()
    {
        var leave = new long[_islandOf.Length + 1];
        foreach (var pipe in _pipeNets)
        {
            var at = pipe.Burners.Where(b => b.ReachesCity).Select(b => (Net: _islandOf[_sources.IndexOf(b)], b.SteadyKw, More: b.MaxKw - b.SteadyKw)).ToList();
            long have = at.Where(b => _exportNets.Contains(b.Net)).Sum(b => (long)b.SteadyKw);
            if (have == 0) continue;
            long lack = Math.Min(have, at.Where(b => !_exportNets.Contains(b.Net)).GroupBy(b => b.Net).Sum(n => Math.Min(LackOf(n.Key), n.Sum(b => (long)b.More))));
            foreach (var (net, kw, _) in at) if (_exportNets.Contains(net)) leave[net] += kw * lack / have;
        }
        return leave;
    }
    /// <summary>So viel fehlt den Städten dieses Netzes am Abend, wenn jedes Kraftwerk nur gibt, was es auf Dauer hat.</summary>
    long LackOf(int net)
    {
        if (PlanAt(net) is { } plan) return plan.Lacks(0);
        long lack = 0;
        for (int i = 0; i < _sources.Count; i++) if (_islandOf[i] == net && _sources[i].ReachesCity) lack -= _sources[i].ReserveKw;
        for (int i = 0; i < _cities.Count; i++)
            if (_cities[i] is { Connected: true } c && IslandOf(i) == net) lack += Math.Max(c.EveningKw, c.DemandKw) - c.SuppliedKw + (c.Contract is { } v ? v.Kw - v.SuppliedKw : 0);
        return Math.Max(0, lack);
    }
    int NowKw(int source) => _sources[source] is var p && p is Plant ? SteadyKw(p) : p.RestKw - _forCalm[source];

    /// <summary>So viel käme zusätzlich am Umspannwerk an, wenn jede Quelle so viel mehr anbietet, jedes Netz mit Sonne aber höchstens left. Danach steht alles wieder wie vorher.</summary>
    long PassKw(bool[] seen, Func<int, int> more, long[] left)
    {
        int edges = 0, at = 0;
        foreach (var list in _net) edges += list.Count;
        if (_flows.Length < edges) _flows = new int[edges];
        if (_loads.Length < _sources.Count) _loads = new int[_sources.Count];
        foreach (var list in _net) foreach (var e in list) _flows[at++] = e.Flow;
        long ask = 0;
        for (int i = 0; i < _sources.Count; i++)
        {
            var p = _sources[i];
            _loads[i] = p.LoadKw; p.OfferKw = p.LoadKw + Math.Max(0, more(i));
        }
        foreach (int net in _exportNets) if (PlanAt(net) != null) Hold(net, left[net]);
        foreach (var p in _sources) ask += p.OfferKw - p.LoadKw;
        long before = _lines.Sum(l => (long)l.LossKw);
        int came = Distribute((int)Math.Min(ask, int.MaxValue / 8), ExportNode, [.. _sinks, LabNode, ChargeNode], seen);
        CountLoss(new int[_cities.Count]);
        came -= Math.Clamp((int)(_lines.Sum(l => (long)l.LossKw) - before), 0, came);
        at = 0;
        foreach (var list in _net) foreach (var e in list) e.Flow = _flows[at++];
        for (int i = 0; i < _sources.Count; i++) _sources[i].LoadKw = _loads[i];
        CountLoss(new int[_cities.Count]);
        return came;
    }

    /// <summary>Dieses Netz gibt zusammen höchstens so viel mehr her, zuerst das, was ohnehin zuerst dran ist. Gleiche teilen sich das, sonst wäre ein Speicher lange vor den anderen leer.</summary>
    void Hold(int net, long kw)
    {
        for (int rank = 0; rank < Source.Ranks; rank++)
        {
            long spare = 0;
            for (int i = 0; i < _sources.Count; i++) if (_islandOf[i] == net && _sources[i].Rank == rank) spare += Math.Max(0, _sources[i].OfferKw - _sources[i].LoadKw);
            long give = Math.Clamp(kw, 0, spare); kw -= give;
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_islandOf[i] != net || _sources[i] is not { } p || p.Rank != rank) continue;
                long free = Math.Max(0, p.OfferKw - p.LoadKw), part = spare == 0 ? 0 : free * give / spare;
                p.OfferKw = p.LoadKw + (int)part; spare -= free; give -= part;
            }
        }
    }

    /// <summary>Was eine Quelle zu ihrer besten Zeit gibt. In Netzen mit Sonne misst das, was die Kabel durchlassen: am Tag von den Modulen, nachts von den Speichern.</summary>
    static int MostKw(Source p) => p switch { Inverter i => i.NoonKw, Store s => s.MaxKw, _ => p.AvailableKw };
    /// <summary>Freie Leistung auf Dauer. Anders als bei den Städten darf der Bunker abends etwas leerer werden, denn was die Minen schaffen, wird eigens nachgerechnet.</summary>
    static int SteadyKw(Source p) => p is Plant q ? q.Stock * 4 >= q.Spec.Capacity ? q.RestKw : 0 : p.ReserveKw;

    /// <summary>So viel mehr verbrauchten alle Kohlekraftwerke bei voller Reserve, als die Minen auf Dauer fördern. Ein voller Bunker sähe sonst nach mehr aus, als dahintersteckt.</summary>
    internal long MissingCoalKw()
    {
        long could = 0;
        foreach (var p in _plants) could += LastingKw(p);
        return Math.Max(0, could - MinedKw());
    }
    /// <summary>So viel gäbe ein Kraftwerk mit seiner Reserve auf Dauer. Was an keiner Stadt hängt, hat nichts übrig.</summary>
    static int LastingKw(Plant p) => p.LoadKw + (p.ReachesCity ? SteadyKw(p) : 0);

    /// <summary>So viel Strom ergibt die Kohle, die die Minen auf Dauer fördern. Jedes Kraftwerk verbrennt seinen Teil davon, und was nur ungenutzt herumsteht, zählt nicht.</summary>
    /// <param name="best">wie viel es höchstens sein kann: jede Mine am Netz mit vollem Strom, und alles in dem Kraftwerk, das am meisten daraus macht, wo es Mühlen gibt als Staub</param>
    long MinedKw(bool best = false)
    {
        if (_plants.Count == 0) return 0;
        const long Parts = 1_000_000; // so fein wird ein Stück Kohle beim Teilen gerechnet
        long energy = 0, kw = 0, coal = 0, steps = 0;
        foreach (var p in _plants)
        {
            if (best) { if (p.ReachesCity && p.DayKw(this) > 0) energy = Math.Max(energy, Math.Max(EnergyOf(p.Kind, ItemType.Coal), _mills.Count > 0 ? EnergyOf(p.Kind, ItemType.Dust) : 0)); continue; }
            kw += LastingKw(p); coal += LastingKw(p) * Parts / EnergyOf(p.Kind, p.Fuel);
        }
        if (coal > 0) energy = kw * Parts / coal;
        foreach (var m in _miners) if (m.Ore == ItemType.Coal) steps += best ? Powered(m) ? m.Cells * MinerSpeedPercent : 0 : MinerStep(m);
        long mined = steps * energy / Miner.ProgressNeeded;
        if (best) return mined + CokePower(energy); // ob die Öfen wirklich etwas davon verbrauchen, weiß niemand, sie können auch stehen
        foreach (var m in _works)
            foreach (var part in m.Recipe.In)
                if (part.Item == ItemType.Coal) mined -= (long)part.Count * m.Power * energy / (100L * m.Recipe.Steps * m.Recipe.StepTicks);
        return Math.Max(0, mined + CokePower(energy));
    }

    /// <summary>So viel Strom ergibt der Koks, den die Koker auf Dauer machen.</summary>
    /// <param name="energy">aus einem Stück</param>
    long CokePower(long energy) { long sum = 0; foreach (var r in _refiners) sum += r.Runs * r.Spec.Coke * energy / ((long)OilRules.CokeGrams * OilRules.Hold); return sum; }

    // ---- Abschlussaufgabe ----

    /// <summary>Diese Region ist geschafft. Das bleibt so, auch wenn später etwas ausfällt.</summary>
    public bool FinaleDone { get; internal set; }
    /// <summary>So lange läuft schon alles ohne Ausfall.</summary>
    public long FinaleClean { get; private set; }
    int _finaleShort = ContractRules.GraceTicks, _finaleSteady;
    /// <summary>Wo beim letzten Abbruch der Strom fehlte: Nummer der Stadt, -1 = an der Fernleitung, null = noch kein Abbruch.</summary>
    public int? FinaleOutage { get; private set; }
    /// <summary>Steigt mit jedem Abbruch, daran merkt die Anzeige ihn.</summary>
    public int FinaleTries { get; private set; }

    /// <summary>So viel muss während der Aufgabe hinaus.</summary>
    public int FinaleKw
    {
        get
        {
            long all = 0;
            foreach (var c in _cities) all += c.GoalKw;
            return (int)Math.Max(1, (all * ExportRules.SharePercent / 100 + ExportRules.RoundKw / 2) / ExportRules.RoundKw) * ExportRules.RoundKw;
        }
    }
    public FinaleStage Finale => FinaleDone ? FinaleStage.Done : !CitiesBuilt ? FinaleStage.Cities : !LineComplete ? FinaleStage.Line : _finaleShort >= ContractRules.GraceTicks ? FinaleStage.Power : FinaleStage.Running;
    public double FinaleProgress => FinaleDone ? 1 : (double)FinaleClean / ExportRules.CleanTicks;

    /// <summary>Wo gerade Strom fehlt: Nummer der ersten Stadt, -1 = an der Fernleitung, null = nirgends.</summary>
    public int? DarkSpot()
    {
        for (int i = 0; i < _cities.Count; i++)
            if (_cities[i] is var c && (!c.Connected || !c.FullyLit || c.Contract is { } v && v.SuppliedKw < v.Kw)) return i;
        return ExportFull ? null : -1;
    }

    /// <summary>
    /// Dem Land wird in festem Takt gesagt, was möglich ist, und genau dann wird auch gerechnet. Zwischendurch rechnet das Netz nur, wenn sich etwas tut, und nach dem
    /// Laden sofort. Gälte einfach der letzte Wert, ginge es nach dem Laden anders weiter als ohne.
    /// </summary>
    bool OfferDue => Tick % WindRules.Hold == 0;
    /// <summary>Was dem Land zuletzt gesagt wurde, und wann. Wer aus einer anderen Region zurückkommt, rechnet gleich neu.</summary>
    (int Steady, int Now, long At)? _offered;

    void StepExport()
    {
        int want = 0;
        if (FinaleDone)
        {
            want = !LineComplete ? 0 : Tick % CityRules.DemandStep == 0 ? Regions.TakenMw * 1000 : ExportWantKw; // im selben Takt wie die Städte, sonst rechnete das Netz dauernd neu
            if (OfferDue || !LineComplete || _offered is not { } last || Tick - last.At is < 0 or > WindRules.Hold) _offered = (ExportOfferKw, ExportNowKw, Tick);
            if (Tick % TicksPerSecond == 0) Regions.SetOffer(_offered.Value.Steady, _offered.Value.Now);
        }
        else if (LineComplete && CitiesBuilt) { want = FinaleKw; StepFinale(want); if (FinaleDone) want = 0; }
        else { FinaleClean = 0; _finaleShort = ContractRules.GraceTicks; _finaleSteady = 0; if (Station == null) (FinaleTries, FinaleOutage) = (0, null); }
        if (want != ExportWantKw) { ExportWantKw = want; _gridDirty = true; }
    }

    /// <summary>Dieselbe Regel wie bei Verträgen: Ein kurzes Flackern zählt nicht, alles darüber fängt von vorn an.</summary>
    void StepFinale(int want)
    {
        int? dark = want == ExportWantKw ? DarkSpot() : -1; // eben erst angeschlossen
        if (dark != null)
        {
            _finaleSteady = 0;
            if (_finaleShort < ContractRules.GraceTicks && ++_finaleShort == ContractRules.GraceTicks) { FinaleClean = 0; FinaleOutage = dark; FinaleTries++; }
        }
        else if (_finaleShort > 0 && ++_finaleSteady >= ContractRules.SteadyTicks) _finaleShort = _finaleSteady = 0;
        if (_finaleShort >= ContractRules.GraceTicks) return;
        if (FinaleClean < ExportRules.CleanTicks) FinaleClean++;
        if (FinaleClean < ExportRules.CleanTicks || _finaleShort > 0) return; // sie endet nicht mitten in der Schonfrist
        FinaleDone = true;
        Regions.Finish();
    }

    // ---- Spielstand ----

    /// <param name="Station">x, y, Richtung</param>
    /// <param name="Finale">ohne Ausfall, Ausfall, wieder da, Zahl der Abbrüche, wo zuletzt</param>
    /// <param name="Offered">was dem Land zuletzt gesagt wurde: auf Dauer, gerade jetzt, wann</param>
    internal sealed record ExportData(int[]? Station, int[][] Towers, int WantKw, bool Done, long[] Finale, long[]? Offered = null);

    internal ExportData? SaveExport() => Station == null && _towers.Count == 0 && !FinaleDone ? null
        : new(Station is { } s ? [s.X, s.Y, (int)s.Dir] : null, _towers.Select(t => new[] { t.X, t.Y }).ToArray(), ExportWantKw, FinaleDone,
            [FinaleClean, _finaleShort, _finaleSteady, FinaleTries, FinaleOutage ?? -2], _offered is { } o ? [o.Steady, o.Now, o.At] : null);

    internal void LoadExport(ExportData? d)
    {
        if (d == null) return;
        if (d.Station is { } s) Add(new GridStation(s[0], s[1], (Dir)s[2]));
        foreach (var t in d.Towers) Add(new GridTower(t[0], t[1]));
        (ExportWantKw, FinaleDone) = (d.WantKw, d.Done);
        _offered = d.Offered is [var steady, var now, var at] ? ((int)steady, (int)now, at) : null;
        (FinaleClean, _finaleShort, _finaleSteady, FinaleTries, FinaleOutage) = (d.Finale[0], (int)d.Finale[1], (int)d.Finale[2], (int)d.Finale[3], d.Finale[4] == -2 ? null : (int)d.Finale[4]);
    }
}
