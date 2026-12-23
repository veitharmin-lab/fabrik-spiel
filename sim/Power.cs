namespace Fabrik.Sim;

// Strom: Kraftwerk, Kabel, Stadt und die Verteilung im Netz. Leistung steht in kW,
// Energie in kW mal Tick. Alle Stellschrauben stehen in PowerRules.

public static class PowerRules
{
    public const int MinesPerPlant = 3;         // so viele volle Minen braucht ein Kraftwerk, beides ohne Upgrades
    /// <summary>Ein Stück Kohle: 10 MW für zwei Drittel einer Sekunde. Aufgerundet, damit die Minen wirklich reichen.</summary>
    public const int CoalEnergy = (World.PlantBaseKw * (Miner.ProgressNeeded / 400) + MinesPerPlant - 1) / MinesPerPlant;
    public const int MinerKw = 300;             // Eigenverbrauch einer Mine, wächst mit ihrem Tempo. Die erste lässt genug für 3 MW Licht
    public const int KeepTicks = 3 * World.TicksPerSecond; // so lange reicht der Rest, den ein Kraftwerk für die Fabrik aufhebt
    public const int EnergyPerDollar = 200_000; // fester Preis: 1 MW bringt 6 $ pro Minute
    /// <summary>Verlust je Feld Standardkabel in Millionsteln. 1000 sind bei 5 m je Feld 20 % je Kilometer.</summary>
    public const int CableLossPpm = 1_000;
    public const int CableFreeCells = 30; // so weit kommt Strom ohne Verlust, das erste Kabel zur Stadt ist nie länger
    public const int HouseKw = 1_000;           // ein Stockwerk
    public const int StartSteps = 3;
    public const int GrowthNeeded = 40_000;     // ein neues Stockwerk
    /// <summary>Wachstum je Tick und Baustelle. Je größer die Stadt, desto schneller: ein Stockwerk dauert erst gut zwei Minuten, am Ende eine. Reserve zählt deshalb viel.</summary>
    public static int GrowthPerTick(int steps) => 14 + steps / 6;
    public const int MaxSites = 5;              // so viele Häuser wachsen höchstens zugleich
    public const int ReservePerSite = 4_000;    // so viel Strom in Reserve braucht jede weitere Baustelle
}

/// <summary>Warum ein Kraftwerk gerade nicht mehr liefert.</summary>
public enum PlantLimit : byte
{
    None,       // läuft voll
    NoCable,    // am Ausgang hängt nichts
    NoCity,     // das Kabel endet irgendwo
    NoCoal,     // Ofen aus
    LittleCoal, // Nachschub reicht nicht für mehr
    Starting,   // Vorrat ist wieder da, der Druck steigt noch
    Remainder,  // was übrig ist, reicht für kein weiteres Stockwerk
    CableFull,
    CityFull,   // die Stadt braucht nicht mehr
}

/// <summary>Kohle kommt hinten in den Bunker (gegenüber von Dir), Strom geht vorn auf der Seite Dir ins Kabel.</summary>
public sealed class Plant(int x, int y, Dir dir, EntityKind kind = EntityKind.Plant) : Entity(kind, x, y, dir)
{
    public readonly PlantSpec Spec = PlantSpec.Of(kind);
    public const int CoalCapacity = 24;
    public const int FullSteam = 10;
    public int Coal { get; internal set; }
    /// <summary>Kohlenstaub liegt in einer eigenen Kammer und wird zuerst verbrannt.</summary>
    public int Dust { get; internal set; }
    /// <summary>Womit der Ofen zuletzt gefüttert wurde.</summary>
    public ItemType Fuel { get; internal set; } = ItemType.Coal;
    int Stock => Coal + Dust;
    /// <summary>Energie, die gerade im Ofen brennt.</summary>
    public int Fire { get; internal set; }
    /// <summary>Dampfdruck von 1 bis FullSteam, 0 = kalt.</summary>
    public int Steam { get; internal set; }
    /// <summary>So viel könnte es gerade liefern.</summary>
    public int AvailableKw { get; internal set; }
    /// <summary>So viel nimmt das Netz wirklich ab.</summary>
    public int LoadKw { get; internal set; }
    internal PlantLimit Limit;
    /// <summary>Der Vorrat ändert sich öfter als das Netz, deshalb wird das Hochfahren erst beim Ablesen erkannt.</summary>
    public PlantLimit LimitNow => Limit == PlantLimit.LittleCoal && Rising ? PlantLimit.Starting : Limit;
    /// <summary>So viele Ticks ist der Ofen schon aus.</summary>
    internal int Cold;
    /// <summary>Der Ofen hat auf das nächste Stück gewartet. Reicht der Nachschub für die Last, kommt das nicht vor.</summary>
    internal bool Hungry;
    /// <summary>Anteil, der gerade in die eigene Fabrik geht.</summary>
    public int FactoryKw { get; internal set; }
    /// <summary>
    /// Der letzte Rest im Ofen bleibt den eigenen Minen, die Stadt bekommt solange nichts. Sonst blieben sie bei jeder
    /// kleinen Lücke stehen, brächten noch weniger Kohle, und am Ende stünde alles.
    /// </summary>
    internal bool Saving;
    /// <summary>So viel darf im jetzigen Rechenschritt verteilt werden.</summary>
    internal int OfferKw;
    internal bool ReachesCity;
    /// <summary>
    /// Nur mit gut gefülltem Bunker zählt freie Leistung als Reserve. Sonst sähe eine einzige Mine nach viel
    /// Reserve aus, und die Stadt wüchse sofort über den Nachschub hinaus.
    /// </summary>
    internal bool Stocked => Stock >= Spec.Capacity * 3 / 4;
    /// <summary>Genug Vorrat, dass der Druck mit dem nächsten Stück steigt.</summary>
    internal bool Rising => Steam < FullSteam && Stock >= Steam + 4;
    const int CoolTicks = 12 * World.TicksPerSecond;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from != Dir.Opposite()) return false;
        if (type == ItemType.Coal && Coal < Spec.Capacity) { Coal++; return true; }
        if (type == ItemType.Dust && Spec.DustPercent > 0 && Dust < Spec.Capacity) { Dust++; return true; }
        return false;
    }

    /// <summary>
    /// Schon das erste Stück Kohle bringt volle Leistung. Muss der Ofen auf Kohle warten, sinkt mit
    /// jedem Stück der Dampfdruck, statt dass das Licht flackert: Knapper Nachschub
    /// pendelt sich bei einer kleineren Leistung ein. Der Druck steigt erst wieder, wenn sich
    /// ein Polster angesammelt hat, sonst ginge es bei jedem Stück Kohle auf und ab.
    /// </summary>
    internal bool Stoke(World w)
    {
        int max = w.MaxKwOf(this);
        if (Fire < max && Stock > 0)
        {
            if (Dust > 0) { Dust--; Fuel = ItemType.Dust; } else { Coal--; Fuel = ItemType.Coal; }
            Fire += Spec.EnergyOf(Fuel); w.CoalBurned++;
            if (Hungry && Steam > 2 * Stock + 1) Steam--;
            else if (Steam > 0 && Rising) Steam++;
            Hungry = false;
        }
        else Hungry |= Fire < max;
        bool lit = Fire >= PowerRules.HouseKw; // ein kleinerer Rest reicht für kein Licht mehr
        if (!lit) { if (++Cold >= CoolTicks) Steam = 0; } // erst nach einer Weile gilt der nächste Start als neu
        else { Cold = 0; if (Steam == 0) Steam = FullSteam; }
        int before = AvailableKw; bool saved = Saving;
        Saving = Stock == 0 && Fire < FactoryKw * PowerRules.KeepTicks;
        Hungry |= Saving; // sonst bliebe der Druck hoch, und das Licht ginge bei jedem Stück Kohle an und aus
        AvailableKw = !lit ? 0 : Math.Min(Fire, max * Steam / FullSteam);
        return AvailableKw != before || Saving != saved;
    }
}

public enum CableState : byte
{
    Dead,     // hängt an keinem laufenden Kraftwerk
    Idle,     // unter Spannung, aber niemand nimmt hier Strom ab
    Flowing,
    Strained, // voll, und deshalb fehlt in der Stadt Strom
}

/// <summary>Zusammenhängende Kabel mit ihrem gemeinsamen Verlust.</summary>
public sealed class CableLine
{
    public int Cells { get; internal set; }
    /// <summary>Was die Kraftwerke hineingeben und was davon unterwegs verloren geht.</summary>
    public int InKw { get; internal set; }
    public int LossKw { get; internal set; }
    internal long Through; // Summe über alle Felder von dem, was hindurchläuft
    public double LossPercent => InKw == 0 ? 0 : 100.0 * LossKw / InKw;
}

public sealed class Cable(int x, int y) : Entity(EntityKind.Cable, x, y, Dir.East)
{
    internal readonly int[] Flow = new int[4];
    internal int Links; // ein Bit je Richtung
    public CableState State { get; internal set; }
    /// <summary>Größter Strom an einer der vier Seiten.</summary>
    public int LoadKw { get; internal set; }
    /// <summary>Alles, was über Kabel zusammenhängt.</summary>
    public CableLine Line { get; internal set; } = new();

    public bool Linked(Dir d) => (Links & 1 << (int)d) != 0;
    /// <summary>Strom über diese Seite in kW. Positiv fließt hinaus, negativ herein.</summary>
    public int FlowTo(Dir d) => Flow[(int)d];

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>
/// Stadt auf festem Grundstück. Sie wächst Stockwerk für Stockwerk, solange alle Lichter an sind.
/// Fehlt Strom, wird es Stockwerk für Stockwerk dunkel und das Wachstum hält an.
/// </summary>
public sealed class City : Entity
{
    public const int Cells = 7;      // Kantenlänge auf der Karte
    public const int LotsPerSide = 5, LotCount = LotsPerSide * LotsPerSide, MaxFloors = 4;
    public const int MaxSteps = LotCount * MaxFloors;

    /// <summary>Ein Haus, das gerade ein Stockwerk bekommt.</summary>
    internal sealed class Site(int lot, int growth = 0) { public readonly int Lot = lot; public int Growth = growth; }

    readonly int[] _sequence = new int[MaxSteps]; // in dieser Reihenfolge kommen die Grundstücke dran
    readonly int[] _priority;                     // Reihenfolge, in der das Licht bleibt
    readonly int[] _floors = new int[LotCount];
    readonly int[] _lit = new int[LotCount];
    readonly List<Site> _sites = new();

    public int Steps { get; private set; }
    public int SuppliedKw { get; internal set; }
    /// <summary>So viel mehr könnte ankommen, höchstens so viel, wie für alle Baustellen nötig ist.</summary>
    public int ReserveKw { get; internal set; }
    public int DemandKw => Steps * PowerRules.HouseKw;
    public bool FullyLit => SuppliedKw >= DemandKw;
    public bool Complete => Steps == MaxSteps && FullyLit;
    public const int GoalKw = MaxSteps * PowerRules.HouseKw;
    public const int UsefulReserveKw = (PowerRules.MaxSites - 1) * PowerRules.ReservePerSite;
    /// <summary>So viele Häuser wachsen gerade. Fehlt Strom, ruht der Bau.</summary>
    public int ActiveSites => FullyLit ? _sites.Count : 0;
    /// <summary>Wie weit das neue Stockwerk hier ist, von 0 bis 1. Negativ, wenn hier nichts wächst.</summary>
    public float BuildingProgress(int lot)
    {
        if (FullyLit) foreach (var s in _sites) if (s.Lot == lot) return (float)s.Growth / PowerRules.GrowthNeeded;
        return -1;
    }

    public City(int x, int y, int seed) : base(EntityKind.City, x, y, Dir.South)
    {
        var rng = new Random(seed + 1);
        double Far(int lot) => Math.Sqrt(Math.Pow(lot % LotsPerSide - 2, 2) + Math.Pow(lot / LotsPerSide - 2, 2));
        _priority = Enumerable.Range(0, LotCount).OrderBy(l => Far(l) + rng.NextDouble()).ToArray();
        var planned = new int[LotCount];
        for (int i = 0; i < MaxSteps; i++)
        {
            int lot = Enumerable.Range(0, LotCount).Where(l => planned[l] < MaxFloors)
                .MinBy(l => Far(l) + planned[l] * 1.2 + rng.NextDouble());
            planned[lot]++;
            _sequence[i] = lot;
        }
        SetSteps(PowerRules.StartSteps);
    }

    public int Floors(int lot) => _floors[lot];
    /// <summary>So viele Stockwerke haben Licht, von unten gezählt.</summary>
    public int LitFloors(int lot) => _lit[lot];
    public bool IsLit(int lot) => _lit[lot] > 0 && _lit[lot] == _floors[lot];

    /// <summary>Kabel schließen an den drei mittleren Feldern jeder Seite an.</summary>
    public bool IsSocket(int x, int y, Dir side)
    {
        int i = side is Dir.East or Dir.West ? y - Y : x - X;
        return i is >= 2 and <= 4;
    }

    /// <summary>Stadt mit so vielen Stockwerken, ohne Baustellen.</summary>
    internal void SetSteps(int steps)
    {
        var floors = new int[LotCount];
        for (int i = 0; i < Math.Clamp(steps, 0, MaxSteps); i++) floors[_sequence[i]]++;
        Load(floors, []);
    }

    internal void Load(int[] floors, int[][] sites)
    {
        for (int i = 0; i < LotCount; i++) _floors[i] = Math.Clamp(floors[i], 0, MaxFloors);
        Steps = _floors.Sum();
        _sites.Clear();
        foreach (var s in sites) _sites.Add(new Site(s[0], s[1]));
    }
    internal int[] SaveFloors() => (int[])_floors.Clone();
    internal int[][] SaveSites() => _sites.Select(s => new[] { s.Lot, s.Growth }).ToArray();

    /// <summary>Das nächste Grundstück, auf dem noch nicht gebaut wird, -1 wenn keins mehr frei ist.</summary>
    internal int NextLot()
    {
        Span<int> seen = stackalloc int[LotCount];
        foreach (int lot in _sequence)
            if (++seen[lot] > _floors[lot] && !_sites.Exists(s => s.Lot == lot)) return lot;
        return -1;
    }

    internal void UpdateLights()
    {
        int left = SuppliedKw / PowerRules.HouseKw;
        foreach (int lot in _priority) left -= _lit[lot] = Math.Min(left, _floors[lot]);
    }

    /// <summary>
    /// Eine Baustelle läuft immer, weitere kommen mit Strom in Reserve dazu. Was angefangen ist, wird fertig, auch wenn
    /// die Reserve inzwischen weg ist. Gibt true zurück, wenn ein Stockwerk dazukam.
    /// </summary>
    internal bool Grow()
    {
        if (!FullyLit || Steps == MaxSteps) return false;
        int wanted = Math.Min(PowerRules.MaxSites, 1 + ReserveKw / PowerRules.ReservePerSite);
        while (_sites.Count < wanted && NextLot() is >= 0 and var lot) _sites.Add(new Site(lot));
        int perTick = PowerRules.GrowthPerTick(Steps);
        foreach (var s in _sites) s.Growth += perTick;
        foreach (var s in _sites) if (s.Growth >= PowerRules.GrowthNeeded) { _floors[s.Lot]++; Steps++; }
        return _sites.RemoveAll(s => s.Growth >= PowerRules.GrowthNeeded) > 0;
    }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

public sealed partial class World
{
    public long CoalBurned { get; internal set; }
    /// <summary>Gelieferte Energie in kW mal Tick.</summary>
    public long EnergySold { get; private set; }

    /// <summary>Verbindung zwischen zwei Knoten. Flow ist in der Gegenrichtung immer das Negative.</summary>
    sealed class Edge(int to, int cap, Cable? cable, Dir side)
    {
        public readonly int To = to, Cap = cap;
        public readonly Cable? Cable = cable; // Kabel am Anfang der Verbindung, falls es eins ist
        public readonly Dir Side = side;
        public Edge Back = null!;
        public int Flow;
    }

    // Knoten: erst alle Kabel, dann alle Kraftwerke, die Stadt, die Fabrik als Ganzes und zuletzt je ein Knoten für verbundene Masten
    List<Edge>[] _net = [];
    bool _gridDirty = true;
    int _solvedDemand = -1, _solvedStock = -1;

    /// <summary>Ist das Kabel auf dieser Seite mit einem Kabel, Kraftwerk oder der Stadt verbunden?</summary>
    public bool Links(int x, int y, Dir d)
    {
        int nx = x + d.Dx(), ny = y + d.Dy();
        if (CableAt(nx, ny) != null) return true;
        return At(nx, ny) switch
        {
            Plant p => p.Dir == d.Opposite(),
            City c => c.IsSocket(nx, ny, d.Opposite()),
            Pole => true,
            _ => false,
        };
    }

    /// <summary>Hängt am Isolator auf diesem Randfeld etwas, ein Kabel oder direkt Kraftwerk an Stadt?</summary>
    public bool Wired(int x, int y, Dir side)
    {
        int nx = x + side.Dx(), ny = y + side.Dy();
        if (CableAt(nx, ny) != null) return true;
        return (At(x, y), At(nx, ny)) switch
        {
            (Plant p, City c) => p.Dir == side && c.IsSocket(nx, ny, side.Opposite()),
            (City c, Plant p) => p.Dir == side.Opposite() && c.IsSocket(x, y, side),
            _ => false,
        };
    }

    void RebuildGrid()
    {
        RebuildPoles();
        int n = _cables.Count, city = n + _plants.Count, factory = city + 1;
        _net = new List<Edge>[factory + 1 + _poleNets.Count];
        for (int i = 0; i < _net.Length; i++) _net[i] = new List<Edge>(4);
        var index = new Dictionary<Entity, int>();
        for (int i = 0; i < n; i++) index[_cables[i]] = i;
        for (int i = 0; i < _plants.Count; i++) index[_plants[i]] = n + i;
        index[City] = city;

        int cap = CableMaxKw;
        void Join(int a, int b, int ab, int ba, Cable? ca, Cable? cb, Dir side)
        {
            var e = new Edge(b, ab, ca, side);
            var f = new Edge(a, ba, cb, side.Opposite());
            e.Back = f; f.Back = e;
            _net[a].Add(e); _net[b].Add(f);
        }
        for (int i = 0; i < n; i++)
        {
            var c = _cables[i];
            c.Links = 0;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                if (!Links(c.X, c.Y, d)) continue;
                c.Links |= 1 << (int)d;
                int nx = c.X + d.Dx(), ny = c.Y + d.Dy();
                if (CableAt(nx, ny) is { } other) { if (d is Dir.East or Dir.South) Join(i, index[other], cap, cap, c, other, d); }
                else if (At(nx, ny) is Pole pole) Join(i, factory + 1 + _poleNets.IndexOf(pole.Net!), cap, 0, c, null, d); // nie zurück ins Kabel
                else if (At(nx, ny) is Plant p) Join(i, index[p], 0, cap, c, null, d); // Strom kommt nur heraus
                else Join(i, city, cap, 0, c, null, d);                                 // und geht nur hinein
            }
        }
        foreach (var p in _plants) // steht das Kraftwerk direkt an der Stadt, greifen die Isolatoren ineinander
            for (int i = 0; i < p.Size; i++)
            {
                int x = p.X + (p.Dir is Dir.East or Dir.West ? (p.Dir == Dir.East ? p.Size - 1 : 0) : i);
                int y = p.Y + (p.Dir is Dir.South or Dir.North ? (p.Dir == Dir.South ? p.Size - 1 : 0) : i);
                if (At(x + p.Dir.Dx(), y + p.Dir.Dy()) is City && Wired(x, y, p.Dir)) Join(index[p], city, cap, 0, null, null, p.Dir);
            }
        const int plenty = int.MaxValue / 4; // Masten haben keine Grenze
        for (int i = 0; i < _poleNets.Count; i++) Join(factory + 1 + i, factory, _poleNets[i].NeedKw, 0, null, null, default);
        foreach (var p in _plants)
            if (p.Feeder?.Net is { } net) Join(index[p], factory + 1 + _poleNets.IndexOf(net), plenty, 0, null, null, default);
        var reach = new bool[_net.Length]; // welche Kraftwerke haben überhaupt einen Weg zur Stadt?
        var queue = new Queue<int>();
        reach[city] = true; queue.Enqueue(city);
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (!reach[e.To] && e.Back.Cap > 0) { reach[e.To] = true; queue.Enqueue(e.To); }
        for (int i = 0; i < _plants.Count; i++) _plants[i].ReachesCity = reach[n + i];
        FindLines();
        _gridDirty = true;
    }

    readonly List<CableLine> _lines = new();

    void FindLines()
    {
        _lines.Clear();
        int n = _cables.Count;
        foreach (var c in _cables) c.Line = null!;
        var queue = new Queue<int>();
        for (int i = 0; i < n; i++)
        {
            if (_cables[i].Line != null) continue;
            var line = new CableLine();
            _lines.Add(line);
            _cables[i].Line = line; queue.Enqueue(i);
            while (queue.Count > 0)
            {
                line.Cells++;
                foreach (var e in _net[queue.Dequeue()])
                    if (e.To < n && _cables[e.To].Line == null) { _cables[e.To].Line = line; queue.Enqueue(e.To); }
            }
        }
    }

    /// <summary>Verlust je Feld in Millionsteln. Dickere Kabel verlieren etwas weniger.</summary>
    public int CableLossPpmAt(int level) => PowerRules.CableLossPpm * 10 / (10 + level);
    public int CableLossPpm => CableLossPpmAt(LevelOf(Upgrade.CableCapacity));
    /// <summary>So viel geht gerade in allen Kabeln verloren.</summary>
    public int LossKw { get; private set; }

    /// <summary>Verlust aller Kabel beim jetzigen Fluss. Jedes Feld hinter der freien Strecke kostet einen festen Anteil von dem, was hindurchläuft.</summary>
    int CountLoss()
    {
        foreach (var l in _lines) { l.InKw = 0; l.LossKw = 0; }
        int n = _cables.Count, ppm = CableLossPpm;
        long all = 0;
        foreach (var line in _lines) line.Through = 0;
        for (int i = 0; i < n; i++)
        {
            long through = 0;
            foreach (var e in _net[i])
            {
                if (e.Flow > 0) through += e.Flow;
                else if (e.To >= n) _cables[i].Line.InKw -= e.Flow; // kommt aus einem Kraftwerk
            }
            _cables[i].Line.Through += through;
        }
        // Was hindurchläuft, geteilt durch den Zufluss, ist der mittlere Weg. Nur was über die freie Strecke hinausgeht, kostet
        foreach (var line in _lines) { line.LossKw = (int)((Math.Max(0, line.Through - (long)line.InKw * PowerRules.CableFreeCells) * ppm + 999_999) / 1_000_000); all += line.LossKw; }
        return (int)all;
    }

    /// <summary>
    /// Bringt der Stadt so viel wie möglich vom Gewünschten. Die Kraftwerke müssen den Verlust der Kabel zusätzlich liefern,
    /// deshalb wird so lange etwas draufgelegt, bis genug ankommt oder nichts mehr geht. Zählt alles der Stadt an, auch was auf dem Weg zu Masten verloren geht.
    /// </summary>
    int Deliver(int wanted, bool[] seen, out bool bottleneck)
    {
        int send = wanted;
        for (int round = 0; ; round++)
        {
            int sent = Supply(send, seen, out bottleneck);
            int loss = CountLoss(), arrived = Math.Max(0, sent - loss);
            if (arrived >= wanted || sent < send || round == 6) return Math.Min(arrived, wanted);
            send = arrived == 0 ? wanted + loss + 1 : (int)Math.Min((long)wanted * sent / arrived + 2, int.MaxValue / 8); // der Verlust wächst mit dem Strom
        }
    }

    PlantLimit LimitOf(Plant p, bool wired, bool bottleneck)
    {
        if (!p.ReachesCity) return wired ? PlantLimit.NoCity : PlantLimit.NoCable;
        if (p.AvailableKw == 0) return PlantLimit.NoCoal;
        if (p.Saving && !City.FullyLit) return PlantLimit.LittleCoal;
        int max = MaxKwOf(p);
        if (p.LoadKw >= max) return PlantLimit.None;
        if (City.FullyLit) return PlantLimit.CityFull;
        if (bottleneck && p.AvailableKw - p.LoadKw >= PowerRules.HouseKw) return PlantLimit.CableFull;
        // Brächte volle Leistung hier überhaupt ein Stockwerk mehr?
        int spare = max - p.AvailableKw;
        foreach (var q in _plants) if (q.ReachesCity) spare += q.AvailableKw - q.LoadKw;
        if (spare < PowerRules.HouseKw || p.AvailableKw >= max) return PlantLimit.Remainder;
        return PlantLimit.LittleCoal; // ob er schon wieder hochfährt, entscheidet LimitNow
    }

    void StepPower()
    {
        foreach (var p in _plants) _gridDirty |= p.Stoke(this);
        int stocked = 0;
        foreach (var p in _plants) if (p.Stocked) stocked += p.AvailableKw;
        if (_gridDirty || City.DemandKw != _solvedDemand || stocked != _solvedStock) { _solvedStock = stocked; SolveGrid(); }

        foreach (var p in _plants) p.Fire -= p.LoadKw;
        long before = EnergySold / PowerRules.EnergyPerDollar;
        EnergySold += City.SuppliedKw;
        _income[IncomeSlot] += City.SuppliedKw;
        Credit(EnergySold / PowerRules.EnergyPerDollar - before);
        if (City.Grow()) City.UpdateLights();
    }

    /// <summary>Verteilt den Strom neu. Die Stadt nimmt nur ganze Stockwerke ab, damit Licht und Geld zusammenpassen.</summary>
    void SolveGrid()
    {
        _gridDirty = false;
        _solvedDemand = City.DemandKw;
        int n = _cables.Count;
        var seen = new bool[_net.Length];
        // Was käme mit mehr Bedarf noch durch die Kabel? Davon zählt nur, was gut gefüllte Kraftwerke übrig haben.
        int most = Deliver(City.DemandKw + City.UsefulReserveKw, seen, out _);
        int supplied = Deliver(City.DemandKw, seen, out bool bottleneck);
        int free = 0;
        foreach (var p in _plants) if (p.ReachesCity && p.Stocked) free += p.AvailableKw - p.LoadKw;
        SpareKw = free;
        City.ReserveKw = Math.Max(0, Math.Min(most - City.DemandKw, free));
        if (supplied % PowerRules.HouseKw is > 0 and var rest) supplied = Deliver(supplied - rest, seen, out _);
        // Bremst ein Kabel, wird die Menge, die durchpasst, noch einmal gerecht auf alle verteilt
        if (bottleneck) supplied = Deliver(supplied, seen, out _);
        City.SuppliedKw = supplied;
        City.UpdateLights();
        int factory = n + _plants.Count + 1;
        for (int i = 0; i < _poleNets.Count; i++)
        {
            _poleNets[i].SuppliedKw = _net[factory + 1 + i].Find(e => e.To == factory)!.Flow;
            _poleNets[i].Live = false;
        }
        PowerFactory();
        LossKw = PlantsKw - FactoryKw - supplied;

        for (int i = 0; i < _plants.Count; i++) _plants[i].Limit = LimitOf(_plants[i], _net[n + i].Count > 0, bottleneck);

        // Unter Spannung steht alles, was mit einem laufenden Kraftwerk verbunden ist
        var queue = new Queue<int>();
        Array.Clear(seen);
        for (int i = 0; i < _plants.Count; i++) if (_plants[i].AvailableKw > 0) queue.Enqueue(n + i);
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (e.To > factory) _poleNets[e.To - factory - 1].Live = true; // von dort geht es nicht zurück ins Kabel
                else if (e.To < n && !seen[e.To]) { seen[e.To] = true; queue.Enqueue(e.To); }

        for (int i = 0; i < n; i++)
        {
            var c = _cables[i];
            Array.Clear(c.Flow);
            c.LoadKw = 0;
            foreach (var e in _net[i]) { c.Flow[(int)e.Side] = e.Flow; c.LoadKw = Math.Max(c.LoadKw, Math.Abs(e.Flow)); }
            c.State = bottleneck && c.LoadKw >= CableMaxKw - PowerRules.HouseKw ? CableState.Strained : c.LoadKw > 0 ? CableState.Flowing : seen[i] ? CableState.Idle : CableState.Dead;
        }
    }

    /// <summary>Erst die eigene Fabrik, sonst fehlte ihr gleich die Kohle, dann mit dem Rest die Stadt. Gibt zurück, was dort ankommt.</summary>
    int Supply(int cityKw, bool[] seen, out bool bottleneck)
    {
        foreach (var edges in _net) foreach (var e in edges) e.Flow = 0;
        foreach (var p in _plants) p.LoadKw = 0;
        int city = _cables.Count + _plants.Count, need = 0;
        foreach (var net in _poleNets) need += net.NeedKw;
        foreach (var p in _plants) p.OfferKw = p.AvailableKw;
        if (need > 0) Distribute(need, city + 1, city, seen, out _);
        foreach (var p in _plants) { p.FactoryKw = p.LoadKw; if (p.Saving) p.OfferKw = p.LoadKw; }
        return Distribute(cityKw, city, city + 1, seen, out bottleneck);
    }

    /// <summary>
    /// Größtmöglicher Fluss zum Ziel, zusätzlich zu dem, was schon fließt. Durch den Knoten closed geht nichts, er behält seinen Anteil.
    /// Immer wieder den kürzesten Weg mit freiem Platz füllen. Dadurch ist erst
    /// die kurze Leitung voll, bevor der Rest einen Umweg nimmt. Alle Kraftwerke, die noch durchkommen,
    /// teilen sich die Last nach ihrer Leistung, so sieht man jedes davon einspeisen. bottleneck heißt: Ein Kraftwerk
    /// könnte noch liefern, aber eine volle Leitung lässt nichts mehr durch.
    /// </summary>
    int Distribute(int demand, int goal, int closed, bool[] seen, out bool bottleneck)
    {
        bottleneck = false;
        int n = _cables.Count, open = demand;
        var via = new Edge?[_net.Length];
        var queue = new Queue<int>();
        var limit = new int[_plants.Count];
        int rounds = 0;
        Share();

        // Anteil jedes Kraftwerks am offenen Bedarf. Bremst ein Kabel, übernehmen in der nächsten Runde die anderen.
        void Share()
        {
            bool all = ++rounds > 4; // danach darf jedes, was es kann
            Array.Clear(seen); queue.Clear();
            seen[closed] = seen[goal] = true; queue.Enqueue(goal);
            while (queue.Count > 0) // rückwärts vom Ziel: Wer kommt noch durch?
                foreach (var e in _net[queue.Dequeue()])
                    if (!seen[e.To] && e.Back.Cap > e.Back.Flow) { seen[e.To] = true; queue.Enqueue(e.To); }
            long spare = 0;
            for (int i = 0; i < _plants.Count; i++) if (seen[n + i]) spare += _plants[i].OfferKw - _plants[i].LoadKw;
            for (int i = 0; i < _plants.Count; i++)
            {
                var p = _plants[i];
                long free = p.OfferKw - p.LoadKw;
                limit[i] = all || spare <= open ? p.OfferKw : p.LoadKw + (seen[n + i] ? (int)((free * open + spare - 1) / spare) : 0);
            }
        }

        while (open > 0)
        {
            Array.Clear(via); Array.Clear(seen); queue.Clear();
            seen[closed] = true;
            for (int i = 0; i < _plants.Count; i++)
                if (limit[i] > _plants[i].LoadKw) { seen[n + i] = true; queue.Enqueue(n + i); }
            while (queue.Count > 0 && !seen[goal])
                foreach (var e in _net[queue.Dequeue()])
                    if (!seen[e.To] && e.Cap > e.Flow) { seen[e.To] = true; via[e.To] = e; queue.Enqueue(e.To); }
            if (!seen[goal] && rounds <= 4) { Share(); continue; }
            if (!seen[goal])
            {
                for (int i = 0; i < _net.Length; i++)
                    if (seen[i]) foreach (var e in _net[i]) bottleneck |= !seen[e.To] && e.Cap > 0;
                break;
            }

            int amount = open, node = goal;
            for (; via[node] is { } e; node = e.Back.To) amount = Math.Min(amount, e.Cap - e.Flow);
            var source = _plants[node - n];
            amount = Math.Min(amount, limit[node - n] - source.LoadKw);
            for (node = goal; via[node] is { } e; node = e.Back.To) { e.Flow += amount; e.Back.Flow -= amount; }
            source.LoadKw += amount;
            open -= amount;
        }
        return demand - open;
    }
}
