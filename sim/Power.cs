namespace Fabrik.Sim;

// Strom: Kraftwerk, Kabel und die Verteilung im Netz. Die Städte stehen in City.cs. Leistung steht in kW,
// Energie in kW mal Tick. Alle Stellschrauben stehen in PowerRules.

public static class PowerRules
{
    public const int MinesPerPlant = 3;         // so viele volle Minen braucht ein Kraftwerk, beides ohne Upgrades
    /// <summary>Ein Stück Kohle: 10 MW für zwei Drittel einer Sekunde. Aufgerundet, damit die Minen wirklich reichen.</summary>
    public const int CoalEnergy = (World.PlantBaseKw * (Miner.ProgressNeeded / 400) + MinesPerPlant - 1) / MinesPerPlant;
    public const int MinerKw = 300;             // Eigenverbrauch einer Mine, wächst mit ihrem Tempo. Die erste lässt genug für 3 MW Licht
    public const int KeepTicks = 3 * World.TicksPerSecond; // so lange reicht der Rest, den ein Kraftwerk für die Fabrik aufhebt
    public const int EnergyPerDollar = 200_000; // Preis der ersten Stadt: 1 MW bringt 6 $ pro Minute
    public const int BasePrice = CityPlans.BaseDollarsPerMwh; // derselbe Preis in $/MWh
    /// <summary>Was keiner braucht, kauft das Netz billig auf, in $/MWh. Städte müssen klar das bessere Geschäft bleiben.</summary>
    public const int SurplusPrice = BasePrice / 5;
    /// <summary>Verlust je Feld Standardkabel in Millionsteln. 1000 sind bei 5 m je Feld 20 % je Kilometer.</summary>
    public const int CableLossPpm = 1_000;
    public const int CableFreeCells = 30; // so weit kommt Strom ohne Verlust, das erste Kabel zur Stadt ist nie länger
    public const int HouseKw = 1_000;           // ein Stockwerk in der ersten Stadt, kleinere Reste zählen nirgends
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
    Enough,     // hier hängen nur Labore, und die sind satt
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
    internal int Stock => Coal + Dust;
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
    /// <summary>So viel käme nach Fabrik, Verträgen und Städten noch durch die Kabel.</summary>
    internal int OutletKw;
    /// <summary>
    /// Verkauft übrigen Strom, sobald der Bunker voll ist, bis er etwas geleert ist. So verbrennt dafür nur Kohle, die sonst
    /// keinen Platz mehr hätte, und die Reserve der Städte bleibt unberührt.
    /// </summary>
    internal bool Selling;
    internal void Decide(int stock) => Selling = OutletKw > 0 && (Coal >= Spec.Capacity || Dust >= Spec.Capacity || Selling && stock >= Spec.Capacity * 7 / 8);
    /// <summary>So viel ging in den letzten zehn Sekunden im Schnitt billig ins Netz. Reine Anzeige.</summary>
    public int SurplusKw { get; private set; }
    long _sold;
    internal void CountSold(long tick)
    {
        if (Selling) _sold += OutletKw;
        if (tick % (10 * World.TicksPerSecond) != 0) return;
        SurplusKw = (int)(_sold / (10 * World.TicksPerSecond)); _sold = 0;
    }
    /// <summary>
    /// Nur mit gut gefülltem Bunker zählt freie Leistung als Reserve. Sonst sähe eine einzige Mine nach viel
    /// Reserve aus, und die Stadt wüchse sofort über den Nachschub hinaus.
    /// </summary>
    internal bool Stocked => Stock >= Spec.Capacity * 3 / 4;
    /// <summary>Genug Vorrat, dass der Druck mit dem nächsten Stück steigt.</summary>
    internal bool Rising => Steam < FullSteam && Stock >= Steam + 4;
    /// <summary>Der Bunker ist voll genug, um mit dem Rest Labore zu versorgen. Die Schwellen liegen auseinander, damit es nicht flackert.</summary>
    internal bool FeedsLabs;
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
            Fire += w.EnergyOf(Kind, Fuel); w.CoalBurned++; if (Fuel == ItemType.Dust) w.DustBurned++;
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
        bool fed = FeedsLabs;
        FeedsLabs = Stock >= (fed ? Spec.Capacity * 3 / 4 + ResearchRules.StopAboveReserve : Spec.Capacity - ResearchRules.StartBelowFull);
        return AvailableKw != before || Saving != saved || fed != FeedsLabs && w.LabNeedKw > 0;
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
    internal int[] ToCity = [];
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

public sealed partial class World
{
    /// <summary>Alles Verbrannte, Kohle und Kohlenstaub.</summary>
    public long CoalBurned { get; internal set; }
    public long DustBurned { get; internal set; }
    /// <summary>So viele Sekunden lang bekam eine angeschlossene Stadt zu wenig Strom.</summary>
    public long ShortSeconds { get; internal set; }
    /// <summary>Gelieferte Energie in kW mal Tick.</summary>
    public long EnergySold { get; private set; }
    /// <summary>Dasselbe mal Preis in $/MWh, daraus wird das Geld.</summary>
    long _revenue;
    internal const long RevenuePerDollar = (long)PowerRules.EnergyPerDollar * PowerRules.BasePrice;

    /// <summary>Davon aus übrigem Strom, den keiner brauchte.</summary>
    public long SurplusIncome => _surplusRevenue / RevenuePerDollar;
    internal long _surplusRevenue;
    /// <summary>So viel geht gerade billig ins Netz, über zehn Sekunden gemittelt.</summary>
    public int SurplusKw => _plants.Sum(p => p.SurplusKw);
    /// <summary>Alles, was Städte für ein neues Level gezahlt haben.</summary>
    public long LevelBonus { get; internal set; }
    readonly List<(City City, long Bonus)> _levelUps = new();
    /// <summary>Für die Anzeige: alles seit dem letzten Aufruf.</summary>
    public (City City, long Bonus)[] TakeLevelUps() { var all = _levelUps.ToArray(); _levelUps.Clear(); return all; }

    /// <summary>Verbindung zwischen zwei Knoten. Flow ist in der Gegenrichtung immer das Negative.</summary>
    sealed class Edge(int to, int cap, Cable? cable, Dir side)
    {
        public readonly int To = to, Cap = cap;
        public readonly Cable? Cable = cable; // Kabel am Anfang der Verbindung, falls es eins ist
        public readonly Dir Side = side;
        public Edge Back = null!;
        public int Flow;
    }

    // Knoten: erst alle Kabel, dann alle Kraftwerke, die Städte, die Fabrik als Ganzes und zuletzt je ein Knoten für verbundene Masten
    List<Edge>[] _net = [];
    bool _gridDirty = true;
    int _solvedStock = -1;
    int[] _solvedDemand = [];
    bool _allLit; // jede angeschlossene Stadt hat genug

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
        int n = _cables.Count, cities = n + _plants.Count, factory = cities + _cities.Count;
        _net = new List<Edge>[factory + 2 + _poleNets.Count]; // ganz hinten die Labore
        for (int i = 0; i < _net.Length; i++) _net[i] = new List<Edge>(4);
        var index = new Dictionary<Entity, int>();
        for (int i = 0; i < n; i++) index[_cables[i]] = i;
        for (int i = 0; i < _plants.Count; i++) index[_plants[i]] = n + i;
        for (int i = 0; i < _cities.Count; i++) index[_cities[i]] = cities + i;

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
                else Join(i, index[At(nx, ny)!], cap, 0, c, null, d);                   // und geht nur hinein
            }
        }
        foreach (var p in _plants) // steht das Kraftwerk direkt an der Stadt, greifen die Isolatoren ineinander
            for (int i = 0; i < p.Size; i++)
            {
                int x = p.X + (p.Dir is Dir.East or Dir.West ? (p.Dir == Dir.East ? p.Size - 1 : 0) : i);
                int y = p.Y + (p.Dir is Dir.South or Dir.North ? (p.Dir == Dir.South ? p.Size - 1 : 0) : i);
                if (At(x + p.Dir.Dx(), y + p.Dir.Dy()) is City c && Wired(x, y, p.Dir)) Join(index[p], index[c], cap, 0, null, null, p.Dir);
            }
        const int plenty = int.MaxValue / 4; // Masten haben keine Grenze
        for (int i = 0; i < _poleNets.Count; i++) Join(factory + 1 + i, factory, _poleNets[i].NeedKw, 0, null, null, default);
        for (int i = 0; i < _poleNets.Count; i++) if (_poleNets[i].LabNeedKw > 0) Join(factory + 1 + i, LabNode, _poleNets[i].LabNeedKw, 0, null, null, default);
        _sinks = Enumerable.Range(cities, factory - cities + 1).ToArray();
        _keep = [factory, LabNode];
        foreach (var p in _plants)
            if (p.Feeder?.Net is { } net) Join(index[p], factory + 1 + _poleNets.IndexOf(net), plenty, 0, null, null, default);
        var reach = new bool[_net.Length]; // welche Kraftwerke haben überhaupt einen Weg zu einer Stadt?
        var queue = new Queue<int>();
        for (int i = cities; i < factory; i++) { reach[i] = true; queue.Enqueue(i); }
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (!reach[e.To] && e.Back.Cap > 0) { reach[e.To] = true; queue.Enqueue(e.To); }
        for (int i = 0; i < _plants.Count; i++) _plants[i].ReachesCity = reach[n + i];
        for (int i = 0; i < _cities.Count; i++) { _cities[i].Connected = _net[cities + i].Count > 0; _cities[i].Sooty = _plants.Exists(_cities[i].IsNear); }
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
            var line = new CableLine { ToCity = new int[_cities.Count] };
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
    public int CableLossPpmAt(int level) => PowerRules.CableLossPpm * 10 / (10 + level) * (Knows(Tech.HighVoltage) ? ResearchRules.CablePercent : 100) / 100;
    public int CableLossPpm => CableLossPpmAt(LevelOf(Upgrade.CableCapacity));
    /// <summary>So viel geht gerade in allen Kabeln verloren.</summary>
    public int LossKw { get; private set; }

    /// <summary>
    /// Verlust aller Kabel beim jetzigen Fluss, aufgeteilt auf die Städte. Jedes Feld hinter der freien Strecke kostet einen festen Anteil
    /// von dem, was hindurchläuft. Hängen mehrere Städte an einer Leitung, tragen sie ihn nach ihrem Anteil am Strom.
    /// </summary>
    int[] CountLoss(int[] sent)
    {
        foreach (var l in _lines) { l.InKw = 0; l.LossKw = 0; l.Through = 0; Array.Clear(l.ToCity); }
        int n = _cables.Count, cities = n + _plants.Count, ppm = CableLossPpm;
        for (int i = 0; i < n; i++)
        {
            long through = 0;
            var line = _cables[i].Line;
            foreach (var e in _net[i])
            {
                if (e.Flow > 0) through += e.Flow;
                else if (e.To >= n) line.InKw -= e.Flow; // kommt aus einem Kraftwerk
                if (e.To >= cities && e.To < cities + _cities.Count) line.ToCity[e.To - cities] += e.Flow;
            }
            line.Through += through;
        }
        var loss = new int[_cities.Count];
        int open = 0; // auf Leitungen, die nur zu Masten führen
        foreach (var line in _lines)
        {
            // Was hindurchläuft, geteilt durch den Zufluss, ist der mittlere Weg. Nur was über die freie Strecke hinausgeht, kostet
            line.LossKw = (int)((Math.Max(0, line.Through - (long)line.InKw * PowerRules.CableFreeCells) * ppm + 999_999) / 1_000_000);
            open += Split(line.LossKw, line.ToCity, loss);
        }
        Split(open, sent, loss);
        return loss;
    }

    /// <summary>Verteilt amount im Verhältnis der Anteile. Gibt zurück, was übrig bleibt: nichts, außer alle Anteile sind null.</summary>
    static int Split(int amount, int[] shares, int[] onto)
    {
        long total = 0;
        foreach (int s in shares) total += s;
        if (amount == 0 || total == 0) return amount;
        for (int i = 0; i < shares.Length && total > 0; i++)
        {
            int part = (int)((long)amount * shares[i] / total); // der letzte bekommt genau den Rest
            onto[i] += part; amount -= part; total -= shares[i];
        }
        return 0;
    }

    /// <summary>
    /// Bringt jeder Stadt so viel wie möglich vom Gewünschten, die früheren zuerst. Die Kraftwerke müssen den Verlust der Kabel zusätzlich liefern,
    /// deshalb wird so lange etwas draufgelegt, bis genug ankommt oder nichts mehr geht.
    /// </summary>
    /// <param name="first">So viel davon geht an Verträge und damit vor allem anderen</param>
    int[] Deliver(int[] wanted, int[] first, bool[] seen, out bool bottleneck)
    {
        var send = (int[])wanted.Clone();
        var arrived = new int[wanted.Length];
        for (int round = 0; ; round++)
        {
            var ahead = new int[first.Length]; // Verträge samt ihrem Anteil am Verlust
            for (int i = 0; i < ahead.Length; i++) if (first[i] > 0) ahead[i] = (int)(((long)first[i] * send[i] + wanted[i] - 1) / wanted[i]);
            var sent = Supply(send, ahead, seen, out bottleneck);
            var loss = _lastLoss = CountLoss(sent);
            bool done = true;
            for (int i = 0; i < wanted.Length; i++)
            {
                int came = Math.Max(0, sent[i] - loss[i]);
                arrived[i] = Math.Min(came, wanted[i]);
                if (came >= wanted[i] || sent[i] < send[i] || round == 6) continue;
                done = false;
                send[i] = came == 0 ? wanted[i] + loss[i] + 1 : (int)Math.Min((long)wanted[i] * sent[i] / came + 2, int.MaxValue / 8); // der Verlust wächst mit dem Strom
            }
            if (done) return arrived;
        }
    }

    int[] _lastLoss = [];
    int[] _keep = []; // Fabrik und Labore, durch sie hindurch fließt nichts zur Stadt
    int _stepKw; // so viel bräuchte die nächste dunkle Etage

    PlantLimit LimitOf(Plant p, bool wired, bool bottleneck)
    {
        if (!p.ReachesCity && LabNeedKw > 0 && p.LoadKw > p.FactoryKw) return p.LoadKw >= MaxKwOf(p) ? PlantLimit.None : LabsHungry ? PlantLimit.LittleCoal : PlantLimit.Enough;
        if (!p.ReachesCity) return wired ? PlantLimit.NoCity : PlantLimit.NoCable;
        if (p.AvailableKw == 0) return PlantLimit.NoCoal;
        if (p.Saving && !_allLit) return PlantLimit.LittleCoal;
        int max = MaxKwOf(p);
        if (p.LoadKw >= max) return PlantLimit.None;
        if (_allLit) return PlantLimit.CityFull;
        if (bottleneck && p.AvailableKw - p.LoadKw >= PowerRules.HouseKw) return PlantLimit.CableFull;
        // Brächte volle Leistung hier überhaupt ein Stockwerk mehr?
        int spare = max - p.AvailableKw;
        foreach (var q in _plants) if (q.ReachesCity) spare += q.AvailableKw - q.LoadKw;
        if (spare < _stepKw || p.AvailableKw >= max) return PlantLimit.Remainder;
        return PlantLimit.LittleCoal; // ob er schon wieder hochfährt, entscheidet LimitNow
    }

    void StepPower()
    {
        foreach (var p in _plants) _gridDirty |= p.Stoke(this);
        int stocked = 0;
        foreach (var p in _plants) if (p.Stocked) stocked += p.AvailableKw;
        bool changed = _solvedDemand.Length != _cities.Count;
        for (int i = 0; i < _cities.Count; i++) { _cities[i].SetTime(DayTick); changed |= !changed && _cities[i].DemandKw != _solvedDemand[i]; }
        if (_gridDirty || changed || stocked != _solvedStock) { _solvedStock = stocked; SolveGrid(); }

        long before = _revenue / RevenuePerDollar, now = _revenue;
        foreach (var p in _plants)
        {
            p.Fire -= p.LoadKw;
            p.Decide(p.Stock);
            p.CountSold(Tick);
            if (!p.Selling) continue;
            p.Fire -= p.OutletKw;
            long paid = (long)p.OutletKw * PowerRules.SurplusPrice;
            _revenue += paid; _surplusRevenue += paid;
        }
        foreach (var c in _cities)
        {
            var deal = c.Contract;
            long fixedPay = deal == null ? 0 : (long)deal.SuppliedKw * deal.Price;
            EnergySold += c.SuppliedKw + (deal?.SuppliedKw ?? 0);
            long paid = (long)c.SuppliedKw * c.Plan.DollarsPerMwh + fixedPay;
            _contractRevenue += fixedPay;
            _revenue += paid; c.Revenue += paid;
            c.Step();
            if (c.TakeLevelBonus() is > 0 and var bonus) { Credit(bonus); LevelBonus += bonus; if (_levelUps.Count < 100) _levelUps.Add((c, bonus)); }
        }
        _income[IncomeSlot] += _revenue - now;
        Credit(_revenue / RevenuePerDollar - before);
    }

    /// <summary>Verteilt den Strom neu. Städte nehmen nur ganze Stockwerke ab, damit Licht und Geld zusammenpassen.</summary>
    void SolveGrid()
    {
        _gridDirty = false;
        int n = _cables.Count, k = _cities.Count;
        _solvedDemand = _cities.Select(c => c.DemandKw).ToArray();
        var demand = _cities.Select(c => c.Connected ? c.DemandKw + (c.Contract?.Kw ?? 0) : 0).ToArray();
        var first = _cities.Select(c => c.Connected ? c.Contract?.Kw ?? 0 : 0).ToArray();
        var seen = new bool[_net.Length];
        // Was käme mit mehr Bedarf noch durch die Kabel? Davon zählt nur, was gut gefüllte Kraftwerke übrig haben.
        var most = Deliver(_cities.Select((c, i) => c.Connected ? demand[i] + c.UsefulReserveKw : 0).ToArray(), first, seen, out _);
        var tried = TryOffers(demand, first, seen);
        var supplied = Deliver(demand, first, seen, out bool bottleneck);
        SetOffers(tried, demand, supplied, PlantsKw);
        int free = 0;
        foreach (var p in _plants) if (p.ReachesCity && p.Stocked) free += p.AvailableKw - p.LoadKw;
        SpareKw = free;
        bool rest = false;
        for (int i = 0; i < k; i++)
        {
            free -= _cities[i].ReserveKw = Math.Clamp(most[i] - demand[i], 0, free); // dieselbe Reserve zählt nicht zweimal
            int deal = Math.Min(first[i], supplied[i]), whole = deal + _cities[i].WholeFloors(supplied[i] - deal);
            rest |= whole < supplied[i]; supplied[i] = whole;
        }
        if (rest) supplied = Deliver(supplied, Least(first, supplied), seen, out _);
        // Bremst ein Kabel, wird die Menge, die durchpasst, noch einmal gerecht auf alle verteilt
        if (bottleneck) supplied = Deliver(supplied, Least(first, supplied), seen, out _);
        static int[] Least(int[] a, int[] b) => a.Zip(b, Math.Min).ToArray();
        _allLit = true; _stepKw = int.MaxValue;
        for (int i = 0; i < k; i++)
        {
            var c = _cities[i];
            int deal = Math.Min(first[i], supplied[i]);
            if (c.Contract is { } v) { v.SuppliedKw = deal; if (deal < v.Kw) { _allLit = false; _stepKw = Math.Min(_stepKw, v.Kw - deal); } }
            c.Supply(supplied[i] - deal);
            if (c.Connected && !c.FullyLit) { _allLit = false; _stepKw = Math.Min(_stepKw, c.StepKw); }
        }
        int factory = n + _plants.Count + k;
        for (int i = 0; i < _poleNets.Count; i++)
        {
            _poleNets[i].SuppliedKw = _net[factory + 1 + i].Find(e => e.To == factory)!.Flow;
            _poleNets[i].Live = false;
        }
        PowerFactory();
        PossibleKw = PlantsKw + SpareKw;
        PowerLabs(seen);
        LossKw = PlantsKw - FactoryKw - SuppliedKw - LabKw;

        for (int i = 0; i < _plants.Count; i++) _plants[i].Limit = LimitOf(_plants[i], _net[n + i].Count > 0, bottleneck);

        // Unter Spannung steht alles, was mit einem laufenden Kraftwerk verbunden ist
        var queue = new Queue<int>();
        Array.Clear(seen);
        for (int i = 0; i < _plants.Count; i++) if (_plants[i].AvailableKw > 0) queue.Enqueue(n + i);
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (e.To == LabNode) continue;
                else if (e.To > factory) _poleNets[e.To - factory - 1].Live = true; // von dort geht es nicht zurück ins Kabel
                else if (e.To < n && !seen[e.To]) { seen[e.To] = true; queue.Enqueue(e.To); }

        for (int i = 0; i < n; i++)
        {
            var c = _cables[i];
            Array.Clear(c.Flow);
            c.LoadKw = 0;
            foreach (var e in _net[i]) { c.Flow[(int)e.Side] = e.Flow; c.LoadKw = Math.Max(c.LoadKw, Math.Abs(e.Flow)); }
            c.State = bottleneck && c.LoadKw >= CableMaxKw - PowerRules.HouseKw ? CableState.Strained : c.LoadKw > 0 ? CableState.Flowing : seen[i] ? CableState.Idle : CableState.Dead;
        }
        FindOutlets(seen);
    }

    /// <summary>
    /// Was könnte jedes Kraftwerk nach allem anderen noch bis zu einer Stadt bringen? Dort hängt das große Netz, das Übriges aufkauft.
    /// Wird nur gemessen: Last, Kabel und Verluste zeigen weiter, was wirklich gebraucht wird.
    /// </summary>
    void FindOutlets(bool[] seen)
    {
        int cities = _cables.Count + _plants.Count, left = 0;
        foreach (var p in _plants)
        {
            p.OutletKw = p.LoadKw; // merkt sich die echte Last
            p.OfferKw = p.ReachesCity && p.Stocked && !p.Saving ? p.AvailableKw : p.LoadKw;
            left += p.OfferKw - p.LoadKw;
        }
        for (int i = 0; i < _cities.Count && left > 0; i++)
            if (_cities[i].Connected) left -= Distribute(left, cities + i, _keep, seen, out _);
        foreach (var p in _plants) (p.LoadKw, p.OutletKw) = (p.OutletKw, p.LoadKw - p.OutletKw);
    }

    /// <summary>Was in allen Städten zusammen ankommt und was sie brauchen, mit Verträgen. Nur angeschlossene zählen.</summary>
    public int SuppliedKw => _cities.Sum(c => c.SuppliedKw + (c.Contract?.SuppliedKw ?? 0));
    public int DemandKw => _cities.Sum(c => (c.Connected ? c.DemandKw : 0) + (c.Contract?.Kw ?? 0));

    /// <summary>Erst die eigene Fabrik, sonst fehlte ihr gleich die Kohle, dann die Verträge, dann mit dem Rest die Städte der Reihe nach. Gibt zurück, was dort ankommt.</summary>
    int[] Supply(int[] cityKw, int[] first, bool[] seen, out bool bottleneck)
    {
        foreach (var edges in _net) foreach (var e in edges) e.Flow = 0;
        foreach (var p in _plants) p.LoadKw = 0;
        int cities = _cables.Count + _plants.Count, factory = cities + _cities.Count, need = 0;
        foreach (var net in _poleNets) need += net.NeedKw;
        foreach (var p in _plants) p.OfferKw = p.AvailableKw;
        if (need > 0) Distribute(need, factory, [], seen, out _);
        foreach (var p in _plants) { p.FactoryKw = p.LoadKw; if (p.Saving) p.OfferKw = p.LoadKw; }
        bottleneck = false;
        var came = new int[cityKw.Length];
        foreach (bool deals in new[] { true, false })
        {
            if (!deals && LabMode == LabMode.First && LabNeedKw > 0) Distribute(LabNeedKw, LabNode, _sinks, seen, out _);
            for (int i = 0; i < came.Length; i++)
            {
                int kw = deals ? Math.Min(first[i], cityKw[i]) : cityKw[i] - came[i];
                if (kw <= 0 || !deals && came[i] < Math.Min(first[i], cityKw[i])) continue; // kam schon der Vertrag nicht ganz an, geht auch nicht mehr
                came[i] += Distribute(kw, cities + i, _keep, seen, out bool narrow); bottleneck |= narrow;
            }
        }
        return came;
    }

    /// <summary>
    /// Größtmöglicher Fluss zum Ziel, zusätzlich zu dem, was schon fließt. Durch die Knoten in closed geht nichts, sie behalten ihren Anteil.
    /// Immer wieder den kürzesten Weg mit freiem Platz füllen. Dadurch ist erst
    /// die kurze Leitung voll, bevor der Rest einen Umweg nimmt. Alle Kraftwerke, die noch durchkommen,
    /// teilen sich die Last nach ihrer Leistung, so sieht man jedes davon einspeisen. bottleneck heißt: Ein Kraftwerk
    /// könnte noch liefern, aber eine volle Leitung lässt nichts mehr durch.
    /// </summary>
    int Distribute(int demand, int goal, int[] closed, bool[] seen, out bool bottleneck)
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
            foreach (int c in closed) seen[c] = true; seen[goal] = true; queue.Enqueue(goal);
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
            foreach (int c in closed) seen[c] = true;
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
