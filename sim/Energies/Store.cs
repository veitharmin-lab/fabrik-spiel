namespace Fabrik.Sim;

// Speicher: Batterien und Sandspeicher. Beide laden aus übrigem Wind und übriger Sonne, der Sandspeicher auch aus der Hitze eines
// Sonnenturms, der an ihm steht. In Netzen ohne Sonne geben sie vor der Kohle ab, denn eine Flaute ist kurz. Mit Sonne geben sie
// danach ab, sonst wären sie mitten in der Nacht leer.

public static class SandRules
{
    public const int Kw = 10_000;               // so viel Strom gibt er
    public const int HeatKw = 25_000;           // so viel Strom nimmt die Heizung auf
    public const long Capacity = 1_500L * 3600 * World.TicksPerSecond; // 1,5 MWh Strom in kW mal Tick, reicht neun Minuten
    public const double Price = 2_500, Growth = 1.15; public const int Calm = 8;
    /// <summary>So viel vom Strom kommt nach dem Umweg über die Hitze wieder heraus.</summary>
    public const int EfficiencyPercent = 40;
}

/// <summary>Gibt ab, was er vorher aufgenommen hat. Anschlüsse auf allen vier Seiten.</summary>
public abstract partial class Store(EntityKind kind, int x, int y) : Source(kind, x, y, Dir.East)
{
    /// <summary>Mit Upgrades: so viel gibt er, so viel nimmt er auf, so viel passt hinein (kW mal Tick).</summary>
    public int MaxKw { get; internal set; }
    public int TakeKw { get; internal set; }
    public long Capacity { get; internal set; }
    /// <summary>So viel vom Geladenen kommt wieder heraus.</summary>
    public abstract int EfficiencyPercent { get; }
    /// <summary>Alle mit derselben Nummer heizen dieselben Türme. 0 = ihn heizt keiner.</summary>
    internal int Pot;
    internal bool Heated => Pot > 0;
    /// <summary>Sein Netz lebt auch von der Sonne, dann hält er sich zurück, bis die Kohle nicht mehr reicht.</summary>
    internal bool Late;
    /// <summary>Wind oder Sonne kommen bis zu ihm. Durch eine Stadt geht kein Strom hindurch: Steht die Sonne auf ihrer anderen Seite, lädt sie ihn nie.</summary>
    internal bool InReach;

    public override bool IsHub => true;
    /// <summary>Vorrat in kW mal Tick.</summary>
    public long Stored { get; internal set; }
    public double Level => (double)Stored / Capacity;
    /// <summary>
    /// Vorrat beim letzten Blick auf die Uhr. Damit rechnet der Tagesplan: Er wird im selben Takt neu gerechnet, und ein geladenes Spiel kommt
    /// so auf genau dasselbe Ergebnis, auch mitten darin.
    /// </summary>
    internal long Planned;
    /// <summary>So viel lädt er gerade aus dem Netz.</summary>
    public int ChargeKw { get; internal set; }
    /// <summary>Hat genug Vorrat zum Abgeben. Leer bleibt er leer, bis wieder ein Polster da ist.</summary>
    internal bool Ready;
    /// <summary>Hat noch Platz. Voll bleibt er voll, bis etwas fehlt.</summary>
    internal bool Room = true;
    /// <summary>Fast voll und wird geheizt: Dann gibt er zuerst ab, sonst ginge die Hitze verloren.</summary>
    internal bool Over;
    /// <summary>Mindestens halb voll, danach bis er wieder darunter fällt. Ohne den Abstand spränge er mit der Fernleitung in jedem Tick zwischen Laden und Abgeben.</summary>
    internal bool Half;
    /// <summary>Nur mit gutem Vorrat hilft er einem Vertrag über die Flaute. In Netzen mit Sonne rechnet der Tagesplan nach, ob der Vorrat reicht.</summary>
    internal override int CalmKw => Late ? MaxKw : Half ? AvailableKw : 0;

    /// <summary>Was er gibt, muss erst wieder hinein.</summary>
    internal override int ReserveKw => -LoadKw;
    internal override int DayKw(World w) => 0; // er gibt nur zurück, die Hitze der Türme zählt World.DayLimit

    internal override void Decide() => Selling = false;
    internal override void Spend(int kw) => Stored = Math.Max(0, Stored - kw);
    internal void Charge() => Stored = Math.Min(Capacity, Stored + (long)ChargeKw * EfficiencyPercent / 100);

    /// <summary>Hat sich geändert, was er kann?</summary>
    internal bool Refresh()
    {
        // Leer heißt unter einer halben Sekunde Vorrat. Weiter geht es erst mit etwas Polster, sonst flackerte das Licht
        bool ready = Stored >= (Ready ? MaxKw * World.TicksPerSecond / 2 : Capacity / 20), room = Stored < (Room ? Capacity : Capacity / 100 * 97);
        bool half = Stored >= Capacity / 100 * (Half ? 50 : 53), over = Heated && Stored >= Capacity / 100 * (Over ? 90 : 97);
        bool holding = Keep > 0 && Stored < Keep + (Holding ? Capacity / 100 * ReserveRules.ReleasePercent : 0);
        bool changed = ready != Ready || room != Room || half != Half || over != Over || holding != Holding;
        (Ready, Room, Half, Over, Holding) = (ready, room, half, over, holding);
        AvailableKw = Ready ? MaxKw : 0;
        return changed;
    }
}

/// <summary>Runder Silo voller Sand. Heißer Sand hält die Wärme fast ohne Verlust und macht daraus Strom, wenn er gebraucht wird.</summary>
public sealed class SandStore : Store
{
    public SandStore(int x, int y) : base(EntityKind.SandStore, x, y) => (MaxKw, TakeKw, Capacity) = (SandRules.Kw, SandRules.HeatKw, SandRules.Capacity);
    public override int EfficiencyPercent => SandRules.EfficiencyPercent;
    internal override int Rank => Over ? 0 : Late || Holding || !Half ? 6 : 1;
}

public sealed partial class World
{
    readonly List<SandStore> _sandStores = new();
    public IReadOnlyList<SandStore> SandStores => _sandStores;
    /// <summary>Erst Batterien, dann Sandspeicher: Sie laden in dieser Reihenfolge, denn bei Batterien geht am wenigsten verloren.</summary>
    readonly List<Store> _stores = new();
    public IReadOnlyList<Store> Stores => _stores;

    /// <summary>So viel fließt gerade in alle Speicher, gemessen am Speicher.</summary>
    public int ChargeKw { get; private set; }
    /// <summary>Was Batterien gerade geben, ohne Sandspeicher.</summary>
    public int BatteryKw => _batteries.Sum(b => b.LoadKw);
    public int SandKw => _sandStores.Sum(b => b.LoadKw);
    /// <summary>Vorrat aller Speicher in kW mal Tick.</summary>
    public long Stored => _stores.Sum(b => b.Stored);

    /// <summary>Knoten, in den alle Speicher zusammen laden. Er kommt nach den Laboren.</summary>
    int ChargeNode => LabNode + 1;

    void ListStores() { _stores.Clear(); _stores.AddRange(_batteries); _stores.AddRange(_sandStores); }

    /// <summary>Nach jedem Umbau: Sandspeicher wachsen mit demselben Upgrade wie Kraftwerke, Türme und Module.</summary>
    void RebuildStores()
    {
        foreach (var s in _sandStores) Scale(s);
    }
    public int SandMaxKw => SandRules.Kw / 4 * (4 + LevelOf(Upgrade.PlantPower));
    public long SandCapacity => SandRules.Capacity / 4 * (4 + LevelOf(Upgrade.PlantPower));
    void Scale(SandStore s) => (s.MaxKw, s.TakeKw, s.Capacity) = (SandMaxKw, SandRules.HeatKw / 4 * (4 + LevelOf(Upgrade.PlantPower)), SandCapacity);

    /// <summary>Hat sich geändert, welcher Speicher abgeben oder laden kann?</summary>
    bool RefreshStores()
    {
        bool changed = false;
        foreach (var b in _stores) changed |= b.Refresh();
        return changed;
    }

    /// <summary>
    /// Neben Kohle laden Speicher nur, wenn der Wind allein mehr bringt, als das ganze Netz braucht. Trägt die Kohle fast alles, kommt das kaum vor: Dann hülfe
    /// ein halb voller Speicher einem neuen Vertrag durch die erste Flaute und wäre danach fast immer leer. Batterien geben sogar schon ab, wenn die Kohle noch
    /// Platz hätte. Zählt nach, wie oft welcher Wind weht, und gibt zurück, um wie viel zu groß der Vertrag dafür ist. Gilt nach einer Verteilung für die
    /// Flaute, in Netzen ohne Sonne.
    /// </summary>
    /// <param name="room">so viel hätten Kohle und Speicher in der Flaute noch übrig</param>
    int DrainKw(int net, long room)
    {
        long wind = 0, load = 0, first = 0, last = 0, takes = 0, kept = 0, calm = 0;
        for (int i = 0; i < _sources.Count; i++)
        {
            if (_islandOf[i] != net) continue;
            var p = _sources[i]; load += p.LoadKw;
            if (p is Turbine t) wind += t.MaxKw; else if (p is Store s) { calm += s.CalmKw; if (s is SandStore) last += s.MaxKw; else first += s.MaxKw; takes += s.TakeKw; kept += (long)s.TakeKw * s.EfficiencyPercent; }
        }
        long coal = room + load - calm; if (takes == 0 || coal >= load) return 0; // ginge auch ganz ohne Speicher
        long shop = -load; // Fabriken an gemeinsamen Masten, auch Labore, die vor den Städten drankommen: In der Flaute trägt sie das Kohlenetz daneben, bei Wind holen sie sich den Strom zuerst von hier
        for (int i = 0; i < _poleNets.Count; i++) if (_poleIslands[i].Contains(net)) shop += _poleNets[i].NeedKw + (LabMode == LabMode.First ? _poleNets[i].LabNeedKw : 0);
        for (int i = 0; i < _cities.Count; i++) if (IslandOf(i) == net) foreach (var e in _net[_joints.Length + _sources.Count + i]) shop += e.Back.Flow;
        load += Math.Max(0, shop);
        for (int i = 0; i < _cities.Count; i++) if (IslandOf(i) == net) load += _cities[i].DayKw; // auch die Städte leben davon
        bool Refills(long load)
        {
            long into = 0, from = 0;
            for (int p = 0; p <= 100; p++)
            {
                long now = wind * p / 100;
                into += WindRules.Often[p] * Math.Clamp(now - load, 0, takes); from += WindRules.Often[p] * (Math.Clamp(load - now, 0, first) + Math.Clamp(load - now - first - coal, 0, last));
            }
            return from <= into / takes * kept / 100 * (last == 0 ? 3 : 4) / 4; // Batterien allein sind klein: Kämen zwei Flauten kurz hintereinander, ginge es genau auf Kante schief
        }
        if (Refills(load)) return 0;
        long low = 0, high = load; // so viel weniger, und es ginge auf
        while (high - low > 100) { long half = (low + high) / 2; if (Refills(load - half)) high = half; else low = half; }
        return (int)Math.Min(high, int.MaxValue);
    }

    /// <summary>
    /// Verteilt übrigen Wind und übrige Sonne auf die Speicher. Fabrik, Verträge und Städte behalten genau, was sie haben. Was unterwegs verloren geht,
    /// fehlt beim Laden.
    /// </summary>
    void ChargeStores(bool[] seen)
    {
        ChargeKw = 0;
        if (_stores.Count == 0) return;
        int n = _joints.Length; var ends = _net[ChargeNode]; int Group(int store) => _groupOf[ends[store].To];
        for (int i = 0; i < _stores.Count; i++) { _stores[i].ChargeKw = 0; ends[i].Back.Cap = 0; }
        var left = new long[_groups + 1]; var came = new int[_groups + 1];
        for (int i = 0; i < _sources.Count; i++) { var p = _sources[i]; left[_groupOf[n + i]] += (p.OfferKw = p.Charges ? p.AvailableKw : p.LoadKw) - p.LoadKw; }
        var before = LossByGroup(); int[] closed = [.. _sinks, LabNode, ExportNode];
        for (int from = 0, to; from < _stores.Count; from = to)
        {
            var want = new int[_groups + 1];
            for (to = from; to < _stores.Count && _stores[to].EfficiencyPercent == _stores[from].EfficiencyPercent; to++)
                want[Group(to)] += ends[to].Back.Cap = _stores[to] is { Room: true, LoadKw: 0 } s ? s.TakeKw : 0;
            for (int g = 1; g <= _groups; g++)
            {
                long open = left[g] - came[g]; int got = 0;
                if (want[g] == 0 || open <= 0) continue;
                if (open < want[g]) // reicht es nicht für alle, bekommt jeder gleich viel
                {
                    for (int i = from; i < to; i++) if (Group(i) == g) ends[i].Back.Cap = (int)((ends[i].Back.Cap * open + want[g] - 1) / want[g]);
                    got = Distribute((int)open, ChargeNode, closed, seen, g);
                    for (int i = from; i < to; i++) if (Group(i) == g && ends[i].Back is { Cap: > 0 } e) e.Cap = _stores[i].TakeKw;
                }
                int rest = (int)Math.Min(want[g], open) - got; // kommt einer nicht an seinen Anteil, nehmen ihn die anderen
                if (rest > 0) got += Distribute(rest, ChargeNode, closed, seen, g);
                came[g] += got;
            }
        }
        if (!came.Any(kw => kw > 0)) return;
        CountLoss(new int[_cities.Count]);
        var after = LossByGroup();
        for (int i = 0; i < _stores.Count; i++)
            if (came[Group(i)] is > 0 and var kw) ChargeKw += _stores[i].ChargeKw = (int)((long)ends[i].Back.Flow * (kw - Math.Clamp(after[Group(i)] - before[Group(i)], 0, kw)) / kw);
    }
}
