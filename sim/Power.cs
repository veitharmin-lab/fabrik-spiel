namespace Fabrik.Sim;

// Strom: Kraftwerk, Kabel, Stadt und die Verteilung im Netz. Leistung steht in kW,
// Energie in kW mal Tick. Alle Stellschrauben stehen in PowerRules.

public static class PowerRules
{
    public const int CoalEnergy = 400_000;      // ein Stück Kohle: 10 MW für 2 Sekunden
    public const int EnergyPerDollar = 100_000; // fester Preis: ein Stück Kohle bringt als Strom 4 $
    public const int HouseKw = 1_000;           // ein Stockwerk
    public const int StartSteps = 3;
    public const int GrowthNeeded = 40_000;     // ein neues Stockwerk
    /// <summary>Wachstum je Tick. Je größer die Stadt, desto schneller: erst alle 18 Sekunden, am Ende alle 5.</summary>
    public static int GrowthPerTick(int steps) => 100 + 3 * steps;
}

/// <summary>Kohle kommt hinten in den Bunker (gegenüber von Dir), Strom geht vorn auf der Seite Dir ins Kabel.</summary>
public sealed class Plant(int x, int y, Dir dir) : Entity(EntityKind.Plant, x, y, dir)
{
    public const int CoalCapacity = 24;
    const int FullSteam = 4;
    public int Coal { get; internal set; }
    /// <summary>Energie, die gerade im Ofen brennt.</summary>
    public int Fire { get; internal set; }
    /// <summary>So viel könnte es gerade liefern.</summary>
    public int AvailableKw { get; internal set; }
    /// <summary>So viel nimmt das Netz wirklich ab.</summary>
    public int LoadKw { get; internal set; }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (type != ItemType.Coal || from != Dir.Opposite() || Coal >= CoalCapacity) return false;
        Coal++;
        return true;
    }

    /// <summary>
    /// Mit wenig Vorrat sinkt der Dampfdruck, statt dass das Licht flackert: Knapper Nachschub
    /// pendelt sich bei einer kleineren Leistung ein.
    /// </summary>
    internal bool Stoke(World w)
    {
        if (Fire < w.PlantMaxKw && Coal > 0) { Coal--; Fire += PowerRules.CoalEnergy; w.CoalBurned++; }
        int before = AvailableKw;
        AvailableKw = Math.Min(Fire, w.PlantMaxKw / FullSteam * Math.Min(Coal + 1, FullSteam));
        return AvailableKw != before;
    }
}

public enum CableState : byte
{
    Dead,     // hängt an keinem laufenden Kraftwerk
    Idle,     // unter Spannung, aber niemand nimmt hier Strom ab
    Flowing,
    Strained, // an der Grenze, mehr geht nicht durch
}

public sealed class Cable(int x, int y) : Entity(EntityKind.Cable, x, y, Dir.East)
{
    internal readonly int[] Flow = new int[4];
    internal int Links; // ein Bit je Richtung
    public CableState State { get; internal set; }
    /// <summary>Größter Strom an einer der vier Seiten.</summary>
    public int LoadKw { get; internal set; }

    public bool Linked(Dir d) => (Links & 1 << (int)d) != 0;
    /// <summary>Strom über diese Seite in kW. Positiv fließt hinaus, negativ herein.</summary>
    public int FlowTo(Dir d) => Flow[(int)d];

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>
/// Stadt auf festem Grundstück. Sie wächst Stockwerk für Stockwerk, solange alle Lichter an sind.
/// Fehlt Strom, werden ganze Häuser dunkel und das Wachstum hält an.
/// </summary>
public sealed class City : Entity
{
    public const int Cells = 7;      // Kantenlänge auf der Karte
    public const int LotsPerSide = 5, LotCount = LotsPerSide * LotsPerSide, MaxFloors = 4;
    public const int MaxSteps = LotCount * MaxFloors;

    readonly int[] _sequence = new int[MaxSteps]; // welches Grundstück bei welchem Schritt wächst
    readonly int[] _priority;                     // Reihenfolge, in der das Licht bleibt
    readonly int[] _floors = new int[LotCount];
    readonly bool[] _lit = new bool[LotCount];

    public int Steps { get; private set; }
    public int Growth { get; internal set; }
    public int SuppliedKw { get; internal set; }
    public int DemandKw => Steps * PowerRules.HouseKw;
    public bool FullyLit => SuppliedKw >= DemandKw;
    public bool Complete => Steps == MaxSteps && FullyLit;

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
    public bool IsLit(int lot) => _lit[lot];

    /// <summary>Kabel schließen an den drei mittleren Feldern jeder Seite an.</summary>
    public bool IsSocket(int x, int y, Dir side)
    {
        int i = side is Dir.East or Dir.West ? y - Y : x - X;
        return i is >= 2 and <= 4;
    }

    internal void SetSteps(int steps)
    {
        Steps = Math.Clamp(steps, 0, MaxSteps);
        Array.Clear(_floors);
        for (int i = 0; i < Steps; i++) _floors[_sequence[i]]++;
    }

    internal void UpdateLights()
    {
        int left = SuppliedKw;
        foreach (int lot in _priority)
        {
            int need = _floors[lot] * PowerRules.HouseKw;
            _lit[lot] = need > 0 && need <= left;
            if (_lit[lot]) left -= need;
        }
    }

    /// <summary>Gibt true zurück, wenn ein Stockwerk dazukam.</summary>
    internal bool Grow()
    {
        if (!FullyLit || Steps == MaxSteps) return false;
        Growth += PowerRules.GrowthPerTick(Steps);
        if (Growth < PowerRules.GrowthNeeded) return false;
        Growth = 0;
        SetSteps(Steps + 1);
        return true;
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

    // Knoten: erst alle Kabel, dann alle Kraftwerke, zuletzt die Stadt
    List<Edge>[] _net = [];
    bool _gridDirty = true;

    /// <summary>Ist das Kabel auf dieser Seite mit einem Kabel, Kraftwerk oder der Stadt verbunden?</summary>
    public bool Links(int x, int y, Dir d)
    {
        int nx = x + d.Dx(), ny = y + d.Dy();
        if (CableAt(nx, ny) != null) return true;
        return At(nx, ny) switch
        {
            Plant p => p.Dir == d.Opposite(),
            City c => c.IsSocket(nx, ny, d.Opposite()),
            _ => false,
        };
    }

    void RebuildGrid()
    {
        int n = _cables.Count, city = n + _plants.Count;
        _net = new List<Edge>[city + 1];
        for (int i = 0; i < _net.Length; i++) _net[i] = new List<Edge>(4);
        var index = new Dictionary<Entity, int>();
        for (int i = 0; i < n; i++) index[_cables[i]] = i;
        for (int i = 0; i < _plants.Count; i++) index[_plants[i]] = n + i;
        index[City] = city;

        int cap = CableMaxKw;
        void Join(int a, int b, int ab, int ba, Cable ca, Cable? cb, Dir side)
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
                else if (At(nx, ny) is Plant p) Join(i, index[p], 0, cap, c, null, d); // Strom kommt nur heraus
                else Join(i, city, cap, 0, c, null, d);                                 // und geht nur hinein
            }
        }
        _gridDirty = true;
    }

    void StepPower()
    {
        foreach (var p in _plants) _gridDirty |= p.Stoke(this);
        if (_gridDirty) SolveGrid();

        foreach (var p in _plants) p.Fire -= p.LoadKw;
        long before = EnergySold / PowerRules.EnergyPerDollar;
        EnergySold += City.SuppliedKw;
        Credit(EnergySold / PowerRules.EnergyPerDollar - before);
        if (City.Grow()) { _gridDirty = true; City.UpdateLights(); }
    }

    /// <summary>
    /// Größtmöglicher Fluss: immer wieder den kürzesten Weg mit freiem Platz füllen. Dadurch ist erst
    /// die kurze Leitung voll, bevor der Rest einen Umweg nimmt.
    /// </summary>
    void SolveGrid()
    {
        _gridDirty = false;
        int n = _cables.Count, city = n + _plants.Count;
        foreach (var edges in _net) foreach (var e in edges) e.Flow = 0;
        foreach (var p in _plants) p.LoadKw = 0;
        int open = City.DemandKw;
        var via = new Edge?[_net.Length];
        var seen = new bool[_net.Length];
        var queue = new Queue<int>();

        while (open > 0)
        {
            Array.Clear(via); Array.Clear(seen); queue.Clear();
            for (int i = 0; i < _plants.Count; i++)
                if (_plants[i].AvailableKw > _plants[i].LoadKw) { seen[n + i] = true; queue.Enqueue(n + i); }
            while (queue.Count > 0 && !seen[city])
                foreach (var e in _net[queue.Dequeue()])
                    if (!seen[e.To] && e.Cap > e.Flow) { seen[e.To] = true; via[e.To] = e; queue.Enqueue(e.To); }
            if (!seen[city]) break;

            int amount = open, node = city;
            for (; via[node] is { } e; node = e.Back.To) amount = Math.Min(amount, e.Cap - e.Flow);
            var source = _plants[node - n];
            amount = Math.Min(amount, source.AvailableKw - source.LoadKw);
            for (node = city; via[node] is { } e; node = e.Back.To) { e.Flow += amount; e.Back.Flow -= amount; }
            source.LoadKw += amount;
            open -= amount;
        }
        City.SuppliedKw = City.DemandKw - open;
        City.UpdateLights();

        // Unter Spannung steht alles, was mit einem laufenden Kraftwerk verbunden ist
        Array.Clear(seen); queue.Clear();
        for (int i = 0; i < _plants.Count; i++) if (_plants[i].AvailableKw > 0) queue.Enqueue(n + i);
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (e.To < n && !seen[e.To]) { seen[e.To] = true; queue.Enqueue(e.To); }

        for (int i = 0; i < n; i++)
        {
            var c = _cables[i];
            Array.Clear(c.Flow);
            c.LoadKw = 0;
            foreach (var e in _net[i]) { c.Flow[(int)e.Side] = e.Flow; c.LoadKw = Math.Max(c.LoadKw, Math.Abs(e.Flow)); }
            c.State = c.LoadKw >= CableMaxKw ? CableState.Strained : c.LoadKw > 0 ? CableState.Flowing : seen[i] ? CableState.Idle : CableState.Dead;
        }
    }
}
