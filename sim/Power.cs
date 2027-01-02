using System.Runtime.InteropServices;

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
    Filling,    // die Kohle reicht für mehr, der Bunker füllt sich nur noch
    CableFull,
    CityFull,   // die Stadt braucht nicht mehr
    Enough,     // hier hängen nur Labore, und die sind satt
    NoWater,    // Kohle ist da, aber kein Wasser
    LittleWater,
}

/// <summary>Kohle kommt hinten in den Bunker (gegenüber von Dir), Strom geht vorn auf der Seite Dir ins Kabel.</summary>
public sealed class Plant(int x, int y, Dir dir, EntityKind kind = EntityKind.Plant, bool wet = false) : Source(kind, x, y, dir), IPiped
{
    /// <summary>Anschlüsse für Wasser auf beiden Seiten, innen verbunden. Keiner in einer Welt ohne Wasserregel, siehe World.Wet.</summary>
    public Port[] Ports { get; } = wet ? Port.Join(PortSpec.Build(OilRules.PortsOf(kind), x, y, World.SizeOf(kind), dir)) : [];
    public bool NeedsWater => Ports.Length > 0;
    /// <summary>So viel Leistung lässt das Wasser gerade zu, das ankommt.</summary>
    public int WaterKw { get; internal set; } = wet ? 0 : int.MaxValue;
    /// <summary>Verbrauchtes unter einem Gramm.</summary>
    internal int Thirst;
    /// <summary>Wie viel Wasser es zuletzt wollte, und davor, siehe World.Kept.</summary>
    internal int Lately, Before;
    public readonly PlantSpec Spec = PlantSpec.Of(kind);
    public const int CoalCapacity = 24;
    public const int FullSteam = 12;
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
    /// <summary>Der Vorrat ändert sich öfter als das Netz, deshalb wird das Hochfahren erst beim Ablesen erkannt.</summary>
    public PlantLimit LimitNow => Limit == PlantLimit.LittleCoal && Rising && !Scarce ? PlantLimit.Starting : Limit;
    /// <summary>Die Stadt ist hell und wüchse gern, aber dafür liefern die Minen auf Dauer zu wenig. Mehr Druck ändert daran nichts.</summary>
    internal bool Scarce;
    /// <summary>So viele Ticks ist der Ofen schon aus.</summary>
    internal int Cold;
    /// <summary>Der Ofen hat auf das nächste Stück gewartet. Reicht der Nachschub für die Last, kommt das nicht vor.</summary>
    internal bool Hungry;
    /// <summary>Nur für Tests und Vorführungen, die ihn in jedem Tick von Hand füllen: Seine Kohle reicht ewig.</summary>
    internal bool Endless;
    /// <summary>
    /// Verkauft übrigen Strom, sobald der Bunker voll ist, bis er etwas geleert ist. So verbrennt dafür nur Kohle, die sonst
    /// keinen Platz mehr hätte, und die Reserve der Städte bleibt unberührt.
    /// </summary>
    internal override void Decide() => Selling = OutletKw > 0 && (Coal >= Spec.Capacity || Dust >= Spec.Capacity || Selling && Stock >= Spec.Capacity * 7 / 8);
    internal override void Spend(int kw) => Fire -= kw;
    internal override bool MaySell => Stocked && !Saving;
    internal override int ReserveKw => Stocked ? RestKw : 0;
    internal override int DayKw(World w) => Steam > 0 || Stock > 0 ? w.MaxKwOf(this) : 0; // knapp gefüttert ist er oft leer, ob die Minen es schaffen, prüft World.DayLimit
    /// <summary>
    /// Gut gefüllter Bunker. Nur damit fängt eine Stadt neue Häuser an: Was die Minen auf Dauer bringen, rechnet World.CoalRoom im Zweifel zu hoch,
    /// ein Bunker, der nicht voll wird, verrät es.
    /// </summary>
    internal bool Stocked => Stock >= Spec.Capacity * 3 / 4;
    /// <summary>Genug Vorrat, dass der Druck mit dem nächsten Stück steigt.</summary>
    internal bool Rising => Steam < FullSteam && Stock >= Steam + 4;
    const int CoolTicks = 12 * World.TicksPerSecond;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from != Dir.Opposite()) return false;
        if (type is ItemType.Coal or ItemType.Coke && Coal < Spec.Capacity) { Coal++; return true; }
        if (type == ItemType.Dust && Spec.DustPercent > 0 && Dust < Spec.Capacity) { Dust++; return true; }
        return false;
    }

    /// <summary>
    /// Schon das erste Stück Kohle bringt volle Leistung. Muss der Ofen auf Kohle warten, sinkt mit
    /// jedem Stück der Dampfdruck, statt dass das Licht flackert: Knapper Nachschub
    /// pendelt sich bei einer kleineren Leistung ein. Der Druck steigt erst wieder, wenn sich
    /// ein Polster angesammelt hat, sonst ginge es bei jedem Stück Kohle auf und ab.
    /// </summary>
    /// <param name="group">Was alles an seinen Kabeln und Masten hängt</param>
    /// <param name="deals">Darunter ist ein Vertrag</param>
    /// <param name="lasts">So viel ergibt die Kohle, die seine Minen nachliefern</param>
    internal bool Stoke(World w, int group, bool deals, long lasts)
    {
        int max = w.MaxKwOf(this), least = max > 0 ? Math.Max(max, PowerRules.HouseKw) : 0; // auch mit sehr wenig Wasser muss das Feuer bis zum ersten Licht reichen
        if (Fire < least && Stock > 0)
        {
            if (Dust > 0) { Dust--; Fuel = ItemType.Dust; } else { Coal--; Fuel = ItemType.Coal; }
            Fire += w.EnergyOf(Kind, Fuel); w.CoalBurned++; if (Fuel == ItemType.Dust) w.DustBurned++;
            if (Hungry && !Eased && Steam > 2 * Stock + 3 && (deals || lasts < FactoryKw || PressedAt(w, Steam - 1) >= FactoryKw)) Steam--; // die Fabrik soll es nicht treffen, solange die Minen wenigstens für sie reichen
            else if (Steam > 0 && Rising) Steam++;
            Hungry = Eased = false;
        }
        else Hungry |= Fire < least;
        Ease(w, group, deals, lasts);
        // Reicht der Druck für kein einziges Stockwerk, brennt nichts, und er käme nie wieder hoch. Ist der Bunker voll, steigt er deshalb auch so
        if (Steam is > 0 and < FullSteam && Stock >= Spec.Capacity && LoadKw <= Math.Max(FactoryKw, deals ? FirmKw : 0)) Steam++;
        bool lit = Fire >= PowerRules.HouseKw; // ein kleinerer Rest reicht für kein Licht mehr
        if (!lit)
        {
            if (Holding && Pushed) Steam = Math.Max(Steam, FullSteam / 2); // der niedrige Druck galt der Stadt. Geht nun auch ein Vertrag aus, soll er ihm mit dem nächsten Stück nicht fehlen
            if (++Cold >= CoolTicks) Steam = 0; // erst nach einer Weile gilt der nächste Start als neu
        }
        else { Cold = 0; if (Steam == 0) Steam = FullSteam; }
        int before = AvailableKw, had = DealKw; bool saved = Saving, held = Holding;
        Saving = Stock == 0 && Fire < FactoryKw * PowerRules.KeepTicks;
        // Wieder für alle da ist er erst mit ein paar Stück Vorrat, sonst ginge das Licht mit jedem Stück an und aus
        Holding = deals && (held ? Stock < HoldStock : Stock == 0 && FirmKw > FactoryKw && Fire < (long)FirmKw * PowerRules.KeepTicks);
        if (Holding && !held && Steam > 1) Steam--; // mit jedem Leerlaufen eine Stufe, bis er zum Nachschub passt. Sonst gingen die Städte alle zwei Sekunden an und aus
        Hungry |= Saving || Holding; // sonst bliebe der Druck hoch, und das Licht ginge bei jedem Stück Kohle an und aus
        AvailableKw = !lit ? 0 : Math.Min(Fire, Pressed(w));
        DealKw = !lit ? 0 : Fire >= FirmKw ? max : Fire; // nicht jeder kleine Rest: Reicht es für seinen Anteil, bleibt die Verteilung, wie sie ist
        bool fed = FeedsLabs;
        FeedsLabs = Stock >= (fed ? Spec.Capacity * 3 / 4 + ResearchRules.StopAboveReserve : Spec.Capacity - ResearchRules.StartBelowFull);
        return AvailableKw != before || Saving != saved || Holding != held || Pushed && DealKw != had || fed != FeedsLabs && (w.LabNeedKw > 0 || w.Plants.Count > 1);
    }

    /// <summary>
    /// Geht der Vorrat zu Ende, nimmt er den Druck zurück, solange noch Feuer da ist. So gehen in der Stadt ein paar Fenster aus und nicht alle auf einmal, bis
    /// das nächste Stück kommt. Je Stück Kohle einmal ein Schritt: auf das, was die Minen liefern, mindestens knapp unter die Last von eben. Kommt dann immer
    /// noch nichts, mit dem Rest immer weiter. Fabrik und Verträge behalten ihren Anteil.
    /// </summary>
    void Ease(World w, int group, bool deals, long lasts)
    {
        int kept = Math.Max(FactoryKw, deals ? FirmKw : 0); if (LoadKw <= kept || Steam <= 1) return;
        long one = w.EnergyOf(Kind, Fuel), left = Math.Max(0, Fire + Stock * one - (long)kept * PowerRules.KeepTicks), to = long.MaxValue;
        if (!Eased && left < Math.Max(one / 2, (long)LoadKw * EaseTicks)) to = lasts > kept ? Math.Min(lasts, LoadKw - 1) : LoadKw - 1;
        else if (Eased && left / EaseTicks < LoadKw - kept) to = kept + left / EaseTicks;
        if (PressedAt(w, Steam) <= to) return;
        int had = Steam;
        for (int floor = w.FloorKw(group); Steam > 1 && PressedAt(w, Steam) > to && PressedAt(w, Steam - 1) >= kept + floor;) Steam--;
        Eased |= Steam < had; // war schon nur noch ein Stockwerk hell, entscheidet das nächste Stück Kohle, siehe Stoke: Sonst ginge es mit jedem Stück an und aus
    }
    const int EaseTicks = 6;
    /// <summary>Für dieses Stück Kohle hat er den Druck schon zurückgenommen.</summary>
    internal bool Eased;

    /// <summary>So viel gibt der Ofen für Verträge her, auch wenn der Druck gerade niedrig ist. Mehr, als an Kohle nachkommt, versprechen sie nicht.</summary>
    internal int DealKw;
    /// <summary>Bei der letzten Verteilung reichte der Druck für die Verträge nicht, und DealKw zählte.</summary>
    internal bool Pushed;
    const int HoldStock = 3;

    /// <summary>Was es im nächsten Tick könnte, ohne schon Kohle nachzulegen.</summary>
    internal void Guess(World w) => AvailableKw = Fire < PowerRules.HouseKw && Stock == 0 ? 0 : Math.Min(Stock > 0 ? int.MaxValue : Fire, Pressed(w));

    /// <summary>Was der Dampf gerade hergibt. Wenig Kohle und wenig Wasser begrenzen jedes für sich. Miteinander malgenommen ginge das Licht an und aus.</summary>
    int Pressed(World w) => Math.Min(w.MaxKwOf(this), PressedAt(w, Steam == 0 ? FullSteam : Steam));
    /// <summary>In Zehnteln der vollen Leistung, darunter noch ein halbes und ein viertel: Sonst ginge an einem großen Kraftwerk mit einer einzigen Mine bei jedem Stück Kohle die ganze Stadt an und aus.</summary>
    int PressedAt(World w, int steam) => w.MaxKwOf(Kind) / 40 * (steam > 2 ? 4 * (steam - 2) : steam);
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
    internal int Island, Group; // zu welchem Kabelnetz sie gehört, und was über Masten noch dazugehört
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
    public int SurplusKw => AllSources.Sum(p => p.SurplusKw);
    /// <summary>Alles, was Städte für ein neues Level gezahlt haben.</summary>
    public long LevelBonus { get; internal set; }
    readonly List<(City City, long Bonus)> _levelUps = new();
    /// <summary>Für die Anzeige: alles seit dem letzten Aufruf.</summary>
    public (City City, long Bonus)[] TakeLevelUps() { var all = _levelUps.ToArray(); _levelUps.Clear(); return all; }

    /// <summary>Verbindung zwischen zwei Knoten. Flow ist in der Gegenrichtung immer das Negative.</summary>
    sealed class Edge(int to, int cap, Dir side, int cells = 0)
    {
        public readonly int To = to;
        public int Cap { get; set { int flow = Flow; field = value; Flow = flow; } } = cap; // nur beim Laden der Batterien ändert sie sich noch
        public readonly Dir Side = side;     // auf dieser Seite verlässt sie das Kabel am Anfang
        public readonly int Cells = cells;   // so viele Kabelfelder liegen dazwischen
        public Edge Back = null!;
        public int Flow { get => _in == null ? 0 : Cap - _in.Room[Nr]; set => _in?.Set(Nr, Cap - value); }
        public int OwnFlow, OwnFlowCalm; // davon für die eigene Fabrik, auch bei Flaute
        /// <summary>Platz in Rooms, die Gegenrichtung hat immer den daneben.</summary>
        public int Nr { get; private set; } = -1;
        Rooms? _in;
        public void Enter(Rooms rooms, int nr) { (_in, Nr) = (rooms, nr); rooms.Ends[nr] = To; Flow = 0; }
    }

    /// <summary>
    /// Wie viel durch jede Verbindung noch passt, dicht beieinander: Distribute läuft dieselben Wege tausendfach ab. Aus Room und Cap ergibt sich der Fluss.
    /// </summary>
    sealed partial class Rooms(int count)
    {
        public readonly int[] Ends = new int[count], Room = new int[count];
        public readonly ulong[] Full = new ulong[(count + 63) / 64]; // ein Bit je Verbindung, durch die nichts mehr passt
        public void Set(int nr, int room)
        {
            Room[nr] = room;
            if (room > 0) Full[nr >> 6] &= ~(1UL << nr); else Full[nr >> 6] |= 1UL << nr;
        }
        /// <summary>So viel mehr fließt hier. Die Gegenrichtung hat danach um genau das mehr Platz.</summary>
        public void Push(int nr, int kw) { Set(nr, Room[nr] - kw); Set(nr ^ 1, Room[nr ^ 1] + kw); }
    }

    /// <summary>Gerades Stück Leitung ohne Abzweig zwischen zwei Knoten. Darin ist der Strom überall gleich.</summary>
    sealed class Run(Edge edge, List<(Cable cable, Dir from, Dir to)> cells)
    {
        public readonly Edge Edge = edge;
        public readonly List<(Cable cable, Dir from, Dir to)> Cells = cells;
        public required CableLine Line;
    }

    // Knoten: erst die Kabel, an denen etwas endet oder abzweigt, dann alle Quellen, die Städte, die Fabrik als Ganzes und zuletzt je ein
    // Knoten für verbundene Masten. Alle anderen Kabel stecken in den Stücken dazwischen, sonst dauerte das Rechnen in großen Fabriken zu lange
    List<Edge>[] _net = [];
    Cable[] _joints = [];
    readonly List<Run> _runs = new();
    internal bool _gridDirty = true;
    int _solvedStock = -1;
    int[] _solvedDemand = []; bool[] _solvedHeld = [], _solvedBuilds = [];

    /// <summary>Ist das Kabel auf dieser Seite mit einem Kabel, einer Quelle oder der Stadt verbunden?</summary>
    public bool Links(int x, int y, Dir d)
    {
        int nx = x + d.Dx(), ny = y + d.Dy();
        if (CableAt(nx, ny) != null) return true;
        return At(nx, ny) switch
        {
            Source p => p.GivesOn(d.Opposite()),
            City c => c.IsSocket(nx, ny, d.Opposite()),
            GridStation g => g.TakesOn(d.Opposite()),
            Pole => true,
            _ => false,
        };
    }

    /// <summary>Hängt am Isolator auf diesem Randfeld etwas, ein Kabel oder direkt eine Quelle an der Stadt oder an einer anderen?</summary>
    public bool Wired(int x, int y, Dir side)
    {
        int nx = x + side.Dx(), ny = y + side.Dy();
        if (CableAt(nx, ny) != null) return true;
        return (At(x, y), At(nx, ny)) switch
        {
            (Source p, City c) => p.GivesOn(side) && c.IsSocket(nx, ny, side.Opposite()),
            (City c, Source p) => p.GivesOn(side.Opposite()) && c.IsSocket(x, y, side),
            (Source p, GridStation g) => p.GivesOn(side) && g.TakesOn(side.Opposite()),
            (GridStation g, Source p) => p.GivesOn(side.Opposite()) && g.TakesOn(side),
            (Source a, Source b) => a != b && (a.IsHub || b.IsHub) && a.GivesOn(side) && b.GivesOn(side.Opposite()),
            _ => false,
        };
    }

    void RebuildGrid()
    {
        RebuildPoles();
        RebuildWind();
        RebuildSun();
        RebuildLine();
        _sources.Clear(); _sources.AddRange(AllSources);
        int n = _cables.Count, cities = n + _sources.Count, factory = cities + _cities.Count;
        _net = new List<Edge>[factory + 4 + _poleNets.Count]; // ganz hinten die Labore, die Batterien und das Umspannwerk
        for (int i = 0; i < _net.Length; i++) _net[i] = new List<Edge>(4);
        var index = new Dictionary<Entity, int>();
        for (int i = 0; i < n; i++) index[_cables[i]] = i;
        for (int i = 0; i < _sources.Count; i++) index[_sources[i]] = n + i;
        for (int i = 0; i < _cities.Count; i++) index[_cities[i]] = cities + i;
        if (Station != null) index[Station] = _net.Length - 1;

        int cap = CableMaxKw;
        void Join(int a, int b, int ab, int ba, Dir side)
        {
            var e = new Edge(b, ab, side);
            var f = new Edge(a, ba, side.Opposite());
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
                if (CableAt(nx, ny) is { } other) { if (d is Dir.East or Dir.South) Join(i, index[other], cap, cap, d); }
                else if (At(nx, ny) is Pole pole) Join(i, factory + 1 + _poleNets.IndexOf(pole.Net!), cap, 0, d); // nie zurück ins Kabel
                else if (At(nx, ny) is Source p) Join(i, index[p], p.IsHub ? cap : 0, cap, d); // Strom kommt nur heraus, außer er darf hindurch
                else Join(i, index[At(nx, ny)!], cap, 0, d);                   // und geht nur hinein
            }
        }
        foreach (var p in _sources) // steht eine Quelle direkt an der Stadt oder an einer anderen, greifen die Isolatoren ineinander
            for (var side = Dir.East; side <= Dir.North; side++)
            {
                if (!p.GivesOn(side)) continue;
                Source? joined = null;
                for (int i = 0; i < p.Size; i++)
                {
                    int x = p.X + (side is Dir.East or Dir.West ? (side == Dir.East ? p.Size - 1 : 0) : i);
                    int y = p.Y + (side is Dir.South or Dir.North ? (side == Dir.South ? p.Size - 1 : 0) : i);
                    var next = At(x + side.Dx(), y + side.Dy());
                    if (next is Sim.City or GridStation && Wired(x, y, side)) Join(index[p], index[next], cap, 0, side);
                    // Zwei Durchlässige findet man von beiden Seiten, ein Kraftwerk nur von seiner
                    else if (next is Source q && q != joined && q.IsHub && (!p.IsHub || side is Dir.East or Dir.South) && Wired(x, y, side)) { Join(index[p], index[q], cap, p.IsHub ? cap : 0, side); joined = q; }
                }
            }
        foreach (var b in _stores) Join(index[b], factory + 2 + _poleNets.Count, 0, 0, default); // wie viel, sagt ChargeStores
        const int plenty = int.MaxValue / 4; // Masten haben keine Grenze
        for (int i = 0; i < _poleNets.Count; i++) Join(factory + 1 + i, factory, _poleNets[i].NeedKw, 0, default);
        for (int i = 0; i < _poleNets.Count; i++) if (_poleNets[i].LabNeedKw > 0) Join(factory + 1 + i, factory + 1 + _poleNets.Count, _poleNets[i].LabNeedKw, 0, default);
        foreach (var p in _sources)
            if (p.Feeder?.Net is { } net) Join(index[p], factory + 1 + _poleNets.IndexOf(net), plenty, 0, default);
        var reach = new bool[_net.Length]; // welche Quellen haben überhaupt einen Weg zu einer Stadt?
        var queue = new Queue<int>();
        for (int i = cities; i < factory; i++) { reach[i] = true; queue.Enqueue(i); }
        reach[^1] = true; queue.Enqueue(_net.Length - 1); // das Umspannwerk zählt wie eine Stadt
        void Back() { while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()]) if (!reach[e.To] && e.Back.Cap > 0) { reach[e.To] = true; queue.Enqueue(e.To); } }
        Back();
        for (int i = 0; i < _sources.Count; i++) _sources[i].ReachesCity = reach[n + i];
        for (int i = factory + 1; i <= factory + _poleNets.Count; i++) { reach[i] = true; queue.Enqueue(i); }
        Back();
        for (int i = 0; i < _sources.Count; i++) _sources[i].HasUse = reach[n + i];
        PlanOil();
        ShareSun();
        FindIslands(n, factory);
        FindSun();
        for (int i = 0; i < _cities.Count; i++) { _cities[i].Connected = _net[cities + i].Count > 0; _cities[i].Sooty = Chimneys().Any(_cities[i].IsNear); }
        FindLines();
        Contract(cap);
        FindGroups();
        // Erst jetzt stimmen die Nummern der Knoten
        _sinks = Enumerable.Range(_joints.Length + _sources.Count, _cities.Count + 1).ToArray();
        _keep = [LabNode - _poleNets.Count - 1, LabNode, ChargeNode, ExportNode];
        _rooms = new Rooms(_net.Sum(edges => edges.Count)); int nr = 0;
        foreach (var edges in _net) foreach (var e in edges) if (e.Nr < 0) { e.Enter(_rooms, nr++); e.Back.Enter(_rooms, nr++); }
        _rooms.Order(_net);
        _ways.Clear(); _waysLeft.Clear(); _lastWays = null;
        _gridDirty = true;
    }

    /// <summary>Fasst Kabel, durch die Strom nur hindurchläuft, zu je einer Verbindung zusammen. Die Länge bleibt darin erhalten.</summary>
    void Contract(int cap)
    {
        int n = _cables.Count;
        var full = _net;
        bool Through(int i) => i < n && full[i].Count == 2 && full[i][0].To < n && full[i][1].To < n;
        var number = new int[full.Length];
        int joints = 0;
        for (int i = 0; i < n; i++) number[i] = Through(i) ? -1 : joints++;
        for (int i = n; i < full.Length; i++) number[i] = joints + i - n;
        _joints = new Cable[joints];
        _runs.Clear();
        _net = new List<Edge>[joints + full.Length - n];
        for (int i = 0; i < _net.Length; i++) _net[i] = new List<Edge>(4);
        var twin = new Dictionary<Edge, Edge>(); // für Verbindungen, die einfach übernommen werden
        for (int i = 0; i < full.Length; i++)
        {
            if (number[i] < 0) continue;
            if (i < n) _joints[number[i]] = _cables[i];
            foreach (var e in full[i])
            {
                if (twin.Remove(e, out var known)) { _net[number[i]].Add(known); continue; }
                var cells = new List<(Cable, Dir, Dir)>();
                var last = e;
                while (Through(last.To))
                {
                    var next = full[last.To][0] == last.Back ? full[last.To][1] : full[last.To][0];
                    cells.Add((_cables[last.To], last.Back.Side, next.Side));
                    last = next;
                }
                var there = new Edge(number[last.To], cells.Count > 0 ? cap : e.Cap, e.Side, cells.Count);
                var back = new Edge(number[i], cells.Count > 0 ? cap : e.Back.Cap, last.Back.Side, cells.Count);
                there.Back = back; back.Back = there;
                _net[number[i]].Add(there);
                twin[last.Back] = back; // kommt an die Reihe, wenn der andere Knoten dran ist, auch bei einer Schleife zu sich selbst
                if (cells.Count > 0) _runs.Add(new Run(there, cells) { Line = _cables[i].Line });
            }
        }
    }

    readonly List<CableLine> _lines = new();

    void FindLines()
    {
        _lines.Clear();
        int n = _cables.Count;
        foreach (var c in _cables) c.Line = null!;
        foreach (var p in _sources) p.Line = null;
        var queue = new Queue<int>();
        for (int i = 0; i < n; i++)
        {
            if (_cables[i].Line != null) continue;
            var line = new CableLine { ToCity = new int[_cities.Count], Island = _cableIsland[i] };
            _lines.Add(line);
            _cables[i].Line = line; queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                if (at < n) line.Cells++;
                foreach (var e in _net[at])
                    if (e.To < n) { if (_cables[e.To].Line == null) { _cables[e.To].Line = line; queue.Enqueue(e.To); } }
                    // Was durch ein Windrad läuft, bleibt dieselbe Leitung, sonst finge die freie Strecke dort neu an
                    else if (e.To < n + _sources.Count && _sources[e.To - n] is { IsHub: true, Line: null } hub) { hub.Line = line; queue.Enqueue(e.To); }
            }
        }
    }

    int[] _islandOf = []; // für alle Quellen, danach alle Städte: Was dieselbe Nummer hat, ist verbunden
    int[] _exportNets = []; // Nummern der Netze, die bis zum Umspannwerk reichen
    int[] _cableIsland = []; // dasselbe für alle Kabel, 0 = führt nirgendwohin
    int IslandOf(int city) => _islandOf[_sources.Count + city];

    /// <summary>Hängen beide Städte am selben Kabelnetz? Direkt nach einem Umbau noch nicht, bis neu gerechnet ist.</summary>
    public bool SameNet(City a, City b) => a == b || a.Connected && b.Connected && _islandOf.Length == _sources.Count + _cities.Count && IslandOf(_cities.IndexOf(a)) == IslandOf(_cities.IndexOf(b));

    /// <summary>
    /// Wartet diese Stadt auf fremde Bunker? An ihrem eigenen Netz sind alle gut gefüllt, aber dieselben Minen versorgen noch ein Kraftwerk an einem anderen, und
    /// dort füllt er sich nicht.
    /// </summary>
    public bool WaitsForOthers(City c)
    {
        if (!c.WaitsForBunker || !c.Connected || _coalWay.Length != _plants.Count || _islandOf.Length != _sources.Count + _cities.Count) return false;
        int net = IslandOf(_cities.IndexOf(c)); var ways = new HashSet<int>();
        for (int i = 0; i < _plants.Count; i++) if (_islandOf[i] == net && _plants[i] is { ReachesCity: true, Endless: false } p) { if (!p.Stocked) return false; ways.Add(_coalWay[i]); }
        for (int i = 0; i < _plants.Count; i++) if (_islandOf[i] != net && _plants[i] is { ReachesCity: true, Stocked: false, Endless: false } && ways.Contains(_coalWay[i])) return true;
        return false;
    }

    void FindIslands(int cables, int factory)
    {
        var seen = new int[factory]; var queue = new Queue<int>(); int islands = 0;
        for (int i = cables; i < factory; i++)
        {
            if (seen[i] > 0) continue;
            seen[i] = ++islands; queue.Enqueue(i);
            while (queue.Count > 0)
                foreach (var e in _net[queue.Dequeue()])
                    if (e.To < factory && seen[e.To] == 0) { seen[e.To] = islands; queue.Enqueue(e.To); }
        }
        _islandOf = seen[cables..]; _cableIsland = seen[..cables];
        _exportNets = [.. _net[^1].Select(e => seen[e.To]).Distinct()];
        _poleIslands = [.. _poleNets.Select((_, i) => _net[factory + 1 + i].Where(e => e.To < factory).Select(e => seen[e.To]).Distinct().ToArray())];
        var windy = new bool[_net.Length + 1];
        for (int i = 0; i < _sources.Count; i++) windy[_islandOf[i]] |= _sources[i] is Turbine or Inverter or Store or Burner;
        for (int i = 0; i < _cities.Count; i++) _cities[i].OnWind = windy[IslandOf(i)];
    }

    // Masten verbinden mehr als Kabel: Hängen zwei Kabelnetze an denselben Masten, teilen sie sich Fabrik und Labore, aber keine Stadt
    int[] _groupOf = []; // je Knoten, ab 1
    int _groups;
    int[] _groupNeed = [], _groupLabs = []; // Bedarf der Fabrik und der Labore darin
    bool[] _exportGroup = []; // reicht bis zum Umspannwerk

    void FindGroups()
    {
        int n = _joints.Length, factory = LabNode - _poleNets.Count - 1; var queue = new Queue<int>();
        _groupOf = new int[_net.Length]; _groups = 0;
        for (int i = 0; i < LabNode; i++)
        {
            if (i == factory || _groupOf[i] > 0) continue;
            _groupOf[i] = ++_groups; queue.Enqueue(i);
            while (queue.Count > 0)
                foreach (var e in _net[queue.Dequeue()])
                    if (e.To != factory && e.To < LabNode && _groupOf[e.To] == 0) { _groupOf[e.To] = _groups; queue.Enqueue(e.To); }
        }
        for (int i = 0; i < n; i++) _joints[i].Line.Group = _groupOf[i];
        _groupNeed = new int[_groups + 1]; _groupLabs = new int[_groups + 1]; _exportGroup = new bool[_groups + 1];
        foreach (var e in _net[ExportNode]) _exportGroup[_groupOf[e.To]] = true;
        for (int i = 0; i < _poleNets.Count; i++) { _groupNeed[GroupOfPoles(i)] += _poleNets[i].NeedKw; _groupLabs[GroupOfPoles(i)] += _poleNets[i].LabNeedKw; }
        CountDeals();
    }

    /// <summary>Je Gruppe: Hängt dort eine Stadt mit Vertrag?</summary>
    bool[] _dealGroups = [];
    void CountDeals()
    {
        _dealGroups = new bool[_groups + 1];
        for (int i = 0; i < _cities.Count; i++) if (_cities[i] is { Connected: true, Contract: not null }) _dealGroups[GroupOf(i)] = true;
    }

    int GroupOf(int city) => _groupOf[_joints.Length + _sources.Count + city];
    int GroupOfPoles(int net) => _groupOf[LabNode - _poleNets.Count + net];

    long[] LossByGroup()
    {
        var loss = new long[_groups + 1];
        foreach (var l in _lines) loss[l.Group] += l.LossKw;
        return loss;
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
        int n = _joints.Length, cities = n + _sources.Count, ppm = CableLossPpm;
        for (int i = 0; i < n; i++)
        {
            long through = 0;
            var line = _joints[i].Line;
            foreach (var e in _net[i])
            {
                if (e.Flow > 0) through += e.Flow;
                else if (e.To >= n && !IsHub(e.To)) line.InKw -= e.Flow; // kommt aus einem Kraftwerk
                if (e.To >= cities && e.To < cities + _cities.Count) line.ToCity[e.To - cities] += e.Flow;
            }
            line.Through += through;
        }
        foreach (var r in _runs) r.Line.Through += (long)Math.Abs(r.Edge.Flow) * r.Cells.Count;
        for (int i = n; i < cities; i++) // Windräder und Batterien: Was nur hindurchläuft, zählt nicht als Zufluss
        {
            if (_sources[i - n] is not { IsHub: true, Line: { } line }) continue;
            int net = 0;
            foreach (var e in _net[i])
            {
                if (e.To < n || IsHub(e.To) || e.To >= cities && e.To < cities + _cities.Count || e.To == ExportNode) net += e.Flow; // vom Kraftwerk daneben kommt es neu dazu
                if (e.To >= cities && e.To < cities + _cities.Count) line.ToCity[e.To - cities] += e.Flow;
            }
            line.InKw += Math.Max(0, net);
        }
        var loss = new int[_cities.Count];
        var open = new int[_groups + 1]; // auf Leitungen, die nur zu Masten führen. Den tragen die Städte, die sich mit ihnen die Fabrik teilen
        foreach (var line in _lines)
        {
            // Was hindurchläuft, geteilt durch den Zufluss, ist der mittlere Weg. Nur was über die freie Strecke hinausgeht, kostet
            line.LossKw = (int)((Math.Max(0, line.Through - (long)line.InKw * PowerRules.CableFreeCells) * ppm + 999_999) / 1_000_000);
            open[line.Group] += Split(line.LossKw, line.ToCity, loss);
        }
        for (int g = 1; g <= _groups; g++) if (open[g] > 0) Split(open[g], sent.Select((kw, i) => _groupOf[cities + i] == g ? kw : 0).ToArray(), loss);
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
    /// <param name="narrow">je Kabelnetz: Eine volle Leitung bremst</param>
    /// <param name="second">Bis hierhin kommt danach jede Stadt dran, bevor eine noch mehr bekommt</param>
    /// <param name="capped">je Stadt: Auf dem Weg zu ihr ist eine Leitung voll</param>
    /// <param name="real">So wird wirklich verteilt, nicht nur ausprobiert</param>
    int[] Deliver(int[] wanted, int[] first, bool[] seen, out bool[] narrow, int[]? second = null, bool[]? capped = null, bool real = false)
    {
        var send = (int[])wanted.Clone();
        int n = wanted.Length;
        int[] arrived = new int[n], firstToo = new int[n], secondToo = second == null ? [] : new int[n], sent = new int[n];
        narrow = new bool[_islandOf.Length + 1]; var full = capped == null ? null : new bool[narrow.Length];
        for (int round = 0; ; round++)
        {
            Supply(sent, send, WithLoss(first, firstToo), seen, narrow, second == null ? null : WithLoss(second, secondToo), capped, full, real);
            var loss = _lastLoss = CountLoss(sent);
            bool done = true;
            for (int i = 0; i < wanted.Length; i++)
            {
                int came = Math.Max(0, sent[i] - loss[i]);
                arrived[i] = Math.Min(came, wanted[i]);
                // Mehr war nicht da. Kam deshalb nicht einmal an, was ihr vor der Reserve der anderen zusteht, oder nicht der ganze Vertrag, geht es mit Aufschlag für den Verlust noch einmal los
                bool again = loss[i] > 0 && came < (second ?? first)[i];
                bool owed = real && came < first[i]; // einem Vertrag fehlt noch etwas, das ihm zurückgehaltene Speicher geben könnten: Ein paar Kilowatt zu wenig kosten schon Strafe
                if (came >= wanted[i] || sent[i] < send[i] && !again || round >= (owed ? 14 : 6)) continue;
                int more = came == 0 ? wanted[i] + loss[i] + 1 : (int)Math.Min((long)wanted[i] * sent[i] / came + 2, int.MaxValue / 8); // der Verlust wächst mit dem Strom
                done &= more == send[i]; // dasselbe noch einmal zu schicken brächte auch nur dasselbe
                send[i] = more;
            }
            if (done) return arrived;
        }
        int[] WithLoss(int[] part, int[] all) // samt ihrem Anteil am Verlust
        {
            for (int i = 0; i < all.Length; i++) all[i] = part[i] > 0 ? (int)(((long)part[i] * send[i] + wanted[i] - 1) / wanted[i]) : 0;
            return all;
        }
    }

    int[] _lastLoss = [];
    int[] _keep = []; // Fabrik, Labore, Batterien und Umspannwerk, durch sie hindurch fließt nichts zur Stadt

    /// <summary>Warum ein Kraftwerk nicht mehr liefert. Alle Angaben gelten nur für sein eigenes Netz.</summary>
    /// <param name="dark">Eine Stadt hat nicht genug</param>
    /// <param name="step">so viel bräuchte die nächste dunkle Etage</param>
    /// <param name="left">so viel haben alle Quellen noch übrig</param>
    /// <param name="lasts">So viel ergibt die Kohle, die seine Minen nachliefern</param>
    /// <param name="grows">Alle Städte sind hell, und eine wüchse gern, bekommt dafür aber auf Dauer zu wenig</param>
    /// <param name="scarce">Eine Stadt ist nicht hell, und dafür reicht die Kohle in diesem Netz auch auf Dauer nicht</param>
    /// <param name="fills">Eine Stadt baut weiter, sobald ein Bunker gut gefüllt ist</param>
    PlantLimit LimitOf(Plant p, int group, bool wired, bool narrow, bool dark, int step, int left, long lasts, bool grows, bool scarce, bool fills)
    {
        p.Scarce = false;
        if (!p.ReachesCity && _groupLabs[group] > 0 && p.WaterKw == 0 && p.Stock > 0) return PlantLimit.NoWater;
        if (!p.ReachesCity && _groupLabs[group] > 0 && p.LoadKw > p.FactoryKw) return p.LoadKw >= MaxKwOf(p) ? p.WaterKw < MaxKwOf(p.Kind) && _labsGot[group] < _groupLabs[group] ? PlantLimit.LittleWater : PlantLimit.None : _labsGot[group] < _groupLabs[group] ? PlantLimit.LittleCoal : PlantLimit.Enough;
        if (!p.ReachesCity) return wired ? PlantLimit.NoCity : PlantLimit.NoCable;
        if (p.WaterKw == 0 && p.Stock > 0) return PlantLimit.NoWater;
        if (p.AvailableKw == 0) return PlantLimit.NoCoal;
        if ((p.Saving || p.Holding) && dark) return PlantLimit.LittleCoal;
        int max = MaxKwOf(p); bool dry = MaxKwOf(p.Kind) - max is > 0 and var lack && lack + left >= step; // käme mit genug Wasser wenigstens ein Stockwerk dazu?
        if (p.LoadKw >= max) return dry && dark ? PlantLimit.LittleWater : PlantLimit.None;
        if (!dark) return fills && !p.Stocked ? PlantLimit.Filling : PlantLimit.CityFull;
        if (narrow && p.RestKw >= PowerRules.HouseKw) return PlantLimit.CableFull;
        if (dry && p.AvailableKw >= max) return PlantLimit.LittleWater;
        bool little = !p.Endless && lasts < max && (lasts < (long)p.LoadKw + step || grows && p.RestKw >= step); p.Scarce = little && (grows || scarce); // bekommt es mehr, als es verbrennen kann, fehlt die Kohle woanders
        if (left >= step && little) return PlantLimit.LittleCoal; // gerade ginge noch ein Stockwerk, auf Dauer fehlt die Kohle dafür
        // Brächte volle Leistung hier überhaupt ein Stockwerk mehr?
        if (max - p.AvailableKw + left < step || p.AvailableKw >= max) return PlantLimit.Remainder;
        return PlantLimit.LittleCoal; // ob er schon wieder hochfährt, entscheidet LimitNow
    }

    /// <summary>So viel braucht dort ein Stockwerk gerade, in der Stadt, wo es am wenigsten ist. Mit weniger Druck bliebe alles dunkel, und niemand nähme den Rest.</summary>
    internal int FloorKw(int group)
    {
        int kw = int.MaxValue; for (int i = 0; i < _cities.Count; i++) if (GroupOf(i) == group) kw = Math.Min(kw, _cities[i].StepKw);
        return kw == int.MaxValue ? PowerRules.HouseKw : kw;
    }

    void StepPower()
    {
        foreach (var c in _cities) c.SetTime(DayTick); // vor den Öfen: Wie viel ein Stockwerk gerade braucht, zählt dort mit
        for (int i = 0; i < _plants.Count; i++) { int group = _groupOf[_joints.Length + i]; _gridDirty |= _plants[i].Stoke(this, group, _dealGroups[group], i < _plantShareKw.Length ? _plantShareKw[i] : 0); }
        _gridDirty |= StepWind() | StepSun() | RefreshStores() | StepBurners();
        _gridDirty |= OfferDue && FinaleDone && LineComplete; // das Angebot ans Land hängt auch an Bunkern und Tageszeit
        int stocked = 0;
        foreach (var p in _plants) stocked = unchecked(stocked * 31 + (p.Stocked ? p.AvailableKw + 1 : 0)); // auch wenn zwei Kraftwerke die Rollen tauschen
        bool changed = _solvedDemand.Length != _cities.Count;
        for (int i = 0; i < _cities.Count; i++) changed |= !changed && (_cities[i].DemandKw != _solvedDemand[i] || _cities[i].Held != _solvedHeld[i] || _cities[i].Builds != _solvedBuilds[i]);
        if (_gridDirty || changed || stocked != _solvedStock)
        {
            _solvedStock = stocked; SolveGrid();
            while (Overdrawn()) SolveGrid(); // selten: Jemand bekam für einen Vertrag mehr zugeteilt, als noch im Ofen brennt
        }

        long before = _revenue / RevenuePerDollar, now = _revenue;
        foreach (var b in _stores) b.Charge();
        HeatStores();
        foreach (var p in _sources)
        {
            p.Spend(p.LoadKw);
            p.Decide();
            p.CountSold(Tick);
            if (!p.Selling) continue;
            p.Spend(p.OutletKw);
            long paid = (long)p.OutletKw * PowerRules.SurplusPrice;
            _revenue += paid; _surplusRevenue += paid;
        }
        foreach (var c in _cities)
        {
            var deal = c.Contract;
            long fixedPay = deal == null ? 0 : (long)deal.SuppliedKw * deal.Price;
            EnergySold += c.SuppliedKw + (deal?.SuppliedKw ?? 0);
            long paid = (long)c.SuppliedKw * c.Plan.DollarsPerMwh + fixedPay;
            _contractRevenue += fixedPay; c._dealPaid += fixedPay;
            _revenue += paid; c.Revenue += paid;
            c.Step();
            if (c.TakeLevelBonus() is > 0 and var bonus) { Credit(bonus); LevelBonus += bonus; if (_levelUps.Count < 100) _levelUps.Add((c, bonus)); }
        }
        EnergySold += ExportKw;
        if (!FinaleDone) { long paid = (long)ExportKw * PowerRules.SurplusPrice; _revenue += paid; _surplusRevenue += paid; } // danach zahlt das Land
        _income[IncomeSlot] += _revenue - now;
        Credit(_revenue / RevenuePerDollar - before);
    }

    bool Overdrawn()
    {
        bool any = false;
        foreach (var p in _plants) if (Math.Max(0, p.Fire) is var most && p.LoadKw > most && p.DealKw > most) { p.DealKw = most; any = true; } // jedes höchstens einmal, sonst käme man hier nie wieder heraus
        return any;
    }

    /// <summary>Verteilt den Strom neu. Städte nehmen nur ganze Stockwerke ab, damit Licht und Geld zusammenpassen.</summary>
    void SolveGrid()
    {
        _gridDirty = _fedCalm = _fed = false; CountDeals();
        foreach (var p in _plants) p.Pushed = false;
        FollowTowns();
        FindSharedWays();
        int n = _joints.Length, k = _cities.Count;
        _solvedDemand = _cities.Select(c => c.DemandKw).ToArray(); _solvedHeld = _cities.Select(c => c.Held).ToArray(); _solvedBuilds = _cities.Select(c => c.Builds).ToArray();
        var demand = _cities.Select(c => c.Connected ? c.DemandKw + (c.Contract?.Kw ?? 0) : 0).ToArray();
        var first = _cities.Select(c => c.Connected ? c.Contract?.Kw ?? 0 : 0).ToArray();
        var seen = new bool[_net.Length];
        // Was käme mit mehr Bedarf noch durch die Kabel? Erst bekommt jede Stadt, was sie auch am Tag noch braucht, dann jede ihr nächstes Stockwerk, dann
        // jede ihre Reserve. So wächst keine auf Kosten einer anderen, und nachts keine in Strom hinein, der morgens wieder gebraucht wird. Ruht der Bau einer
        // Stadt, weil ihr etwas anderes fehlt als Strom, hält sie nichts frei.
        var need = _cities.Select((c, i) => c.Connected ? c.NeedKw + first[i] : 0).ToArray();
        var floors = _cities.Select((c, i) => c.Connected ? need[i] + (c.Held ? 0 : c.NextFloorKw) : 0).ToArray();
        var capped = new bool[k];
        var most = Deliver(_cities.Select((c, i) => c.Connected ? need[i] + (c.Held ? 0 : Math.Max(c.UsefulReserveKw, c.NextFloorKw)) : 0).ToArray(), need, seen, out var tight, floors, capped);
        // Reicht es abends nicht für alles, bekommt erst jede Stadt so viel wie am Tag. Sonst säße eine im Dunkeln, weil eine andere abends mehr braucht
        var day = _cities.Exists(c => c.Connected && c.DemandKw > c.DayKw) ? _cities.Select((c, i) => c.Connected ? first[i] + Math.Min(c.DemandKw, c.DayKw) : 0).ToArray() : null;
        var tried = TryOffers(demand, first, day, seen);
        var supplied = Deliver(demand, first, seen, out var narrow, day, real: true);
        PlanDays(supplied);
        CountOwed(need, demand, supplied, most);
        var (free, now) = CountFree(); // was übrig ist, zählt nur für die Städte im selben Netz
        SetOffers(tried, demand, supplied, PlantsKw, free, now);
        for (int i = 0; i < free.Length; i++) if (PlanAt(i) is { } plan) free[i] = Math.Min(free[i], (int)Math.Clamp(plan.FreeInCalm, int.MinValue / 4, int.MaxValue / 4)); // wachsen dürfen Städte nur so weit, wie es auch in der Flaute reicht
        // Lebt ein Netz gerade von mehr Wind, als auf Dauer weht, wachsen seine Städte nicht weiter
        for (int i = 0; i < k; i++) _cities[i].Windy = _cities[i].OnWind && !_sunny[IslandOf(i)] && free[IslandOf(i)] < 0;
        LimitGrowth(free);
        for (int i = 0; i < free.Length; i++) free[i] = Math.Max(0, free[i]);
        // Vor der Fernleitung gezählt: Verträge gehen ihr vor
        for (int i = 0; i < k; i++) { var c = _cities[i]; (c.NetFreeKw, c.NetSpareKw) = c.Connected ? (now[IslandOf(i)], free[IslandOf(i)]) : (FreeKw, SpareKw); }
        int[] room = CountRoom(), lasting = (int[])room.Clone(), lull = new int[free.Length]; var needs = new long[free.Length];
        for (int i = 0; i < free.Length; i++) lull[i] = Math.Max(0, free[i] - now[i]);
        for (int i = 0; i < k; i++) if (IslandOf(i) is var net && !_sunny[net]) { int later = need[i] - demand[i]; free[net] = Math.Max(0, free[net] - later); room[net] -= later; lasting[net] -= later; needs[net] += need[i]; } // was nachts nur bis zum Morgen frei ist. Mit Sonne steckt das schon im Tagesplan
        var proven = (int[])free.Clone();
        bool rest = false;
        for (int i = 0; i < k; i++)
        {
            CountReach(i, most[i] - need[i], free[IslandOf(i)], room[IslandOf(i)], proven[IslandOf(i)], lull[IslandOf(i)], capped[i]);
            if (!_cities[i].Held) { room[IslandOf(i)] -= Math.Min(_cities[i].RoomKw, _cities[i].NextFloorKw); proven[IslandOf(i)] -= Math.Min(_cities[i].StartKw, _cities[i].NextFloorKw); }
            if (!_cities[i].Held) free[IslandOf(i)] -= Math.Max(_cities[i].ReserveKw, Math.Min(_cities[i].SpareKw, _cities[i].UsefulReserveKw)); // dieselbe Reserve zählt nicht zweimal, auch wenn sie nur gerade nicht weht
            int deal = Math.Min(first[i], supplied[i]), whole = deal + _cities[i].WholeFloors(supplied[i] - deal);
            rest |= whole < supplied[i]; supplied[i] = whole;
        }
        if (rest) Again();
        // Bremst ein Kabel, wird die Menge, die durchpasst, noch einmal gerecht auf alle verteilt
        if (narrow.Contains(true)) Again();
        // Auch hier gilt die Regel vom Abend, sonst fiele der Verlust in einem Netz anders aus, nur weil ein ganz anderes neu verteilt wird
        void Again() => supplied = Deliver(supplied, Least(first, supplied), seen, out _, day == null ? null : Least(day, supplied), real: true);
        static int[] Least(int[] a, int[] b) => a.Zip(b, Math.Min).ToArray();
        var dark = new bool[free.Length]; var lacking = new bool[_groups + 1]; var step = new int[free.Length]; Array.Fill(step, int.MaxValue); // je Netz: Fehlt einer Stadt etwas, und wie viel mindestens?
        var unlit = new bool[free.Length]; var fills = new bool[free.Length];
        void Short(int city, int kw) { dark[IslandOf(city)] = lacking[GroupOf(city)] = true; step[IslandOf(city)] = Math.Min(step[IslandOf(city)], kw); }
        for (int i = 0; i < k; i++)
        {
            var c = _cities[i];
            int deal = Math.Min(first[i], supplied[i]);
            if (c.Contract is { } v) { v.SuppliedKw = deal; if (deal < v.Kw) { Short(i, v.Kw - deal); unlit[IslandOf(i)] = true; } }
            c.Supply(supplied[i] - deal);
            // Lebt das Netz gerade von mehr, als es auf Dauer hat, etwa von Sturm, zählt das nicht mit: Jede Stadt trägt davon ihren Teil
            long owed = needs[IslandOf(i)] > 0 ? Math.Min(0L, lasting[IslandOf(i)]) * c.NeedKw / needs[IslandOf(i)] : 0;
            c.ReachKw = !c.Connected ? 0 : !c.FullyLit ? (int)Math.Min(c.DayKw, (long)c.SuppliedKw * 100 / c.LoadPercent) : (int)Math.Max(0, (_sunny[IslandOf(i)] ? c.DayKw : c.NeedKw + owed) + c.SpareKw);
            if (c.Connected && !c.FullyLit) { Short(i, c.StepKw); unlit[IslandOf(i)] = true; }
            else if (c.WaitsForBunker) fills[IslandOf(i)] = true;
            else if (c.Limit == CityLimit.NoSpare) { Short(i, c.NextFloorKw); narrow[IslandOf(i)] |= tight[IslandOf(i)]; } // sie wüchse gern: Auch dann sagt das Kraftwerk, woran es liegt
        }
        int factory = n + _sources.Count + k;
        for (int i = 0; i < _poleNets.Count; i++)
        {
            _poleNets[i].SuppliedKw = _net[factory + 1 + i].Find(e => e.To == factory)!.Flow;
            _poleNets[i].Live = false;
        }
        PowerFactory();
        PowerExport(seen, narrow);
        if (!ExportFull) // dann fehlt auch dort etwas
        {
            foreach (int net in _exportNets) { dark[net] = true; step[net] = Math.Min(step[net], ExportWantKw - ExportKw); }
            for (int g = 1; g <= _groups; g++) lacking[g] |= _exportGroup[g];
        }
        if (ExportKw > 0) CountFree();
        MeasureExport(seen);
        PossibleKw = PlantsKw + FreeKw;
        ChargeStores(seen); // vor den Laboren, die warten eher
        PowerLabs(seen);
        PossibleKw = Math.Max(PossibleKw, PlantsKw); // Labore und Batterien nehmen auch, was nicht als frei zählt
        LossKw = PlantsKw - FactoryKw - SuppliedKw - LabKw - ChargeKw - ExportKw;

        var left = new int[free.Length];
        for (int i = 0; i < _sources.Count; i++) if (_sources[i].ReachesCity) left[_islandOf[i]] += _sources[i].RestKw;
        var coal = new long[free.Length]; // so viel gäben die Minen auf Dauer noch her, nachdem alle Städte hell sind
        for (int i = 0; i < _plants.Count; i++) if (_plants[i].ReachesCity) coal[_islandOf[i]] += (_plants[i].Endless ? MaxKwOf(_plants[i]) : _plantShareKw[i]) - _plants[i].LoadKw;
        for (int i = 0; i < k; i++) coal[IslandOf(i)] -= Math.Max(0, demand[i] - supplied[i]);
        for (int i = 0; i < _plants.Count; i++)
        {
            int at = _islandOf[i], group = _groupOf[n + i];
            // Über Masten hilft es vielleicht einer Stadt nebenan. Bremst dabei sein Kabel, fehlt auch hier etwas
            _plants[i].Limit = LimitOf(_plants[i], group, _net[n + i].Count > 0, narrow[at], dark[at] || narrow[at] && lacking[group], step[at], left[at], _plantShareKw[i], grows: !unlit[at], scarce: coal[at] < 0, fills[at]);
        }

        // Unter Spannung steht alles, was mit einem laufenden Kraftwerk verbunden ist
        var queue = new Queue<int>();
        Array.Clear(seen);
        for (int i = 0; i < _sources.Count; i++) if (_sources[i].AvailableKw > 0) { seen[n + i] = true; queue.Enqueue(n + i); }
        while (queue.Count > 0)
            foreach (var e in _net[queue.Dequeue()])
                if (e.To == LabNode || e.To == ChargeNode || e.To == ExportNode) continue;
                else if (e.To > factory) _poleNets[e.To - factory - 1].Live = true; // von dort geht es nicht zurück ins Kabel
                else if ((e.To < n || IsHub(e.To)) && !seen[e.To]) { seen[e.To] = true; queue.Enqueue(e.To); }

        foreach (var c in _cables) { Array.Clear(c.Flow); c.LoadKw = 0; c.State = CableState.Dead; } // ein Ring ohne Abzweig gehört zu keinem Knoten
        for (int i = 0; i < n; i++)
        {
            var c = _joints[i];
            Array.Clear(c.Flow);
            c.LoadKw = 0;
            foreach (var e in _net[i]) { c.Flow[(int)e.Side] = e.Flow; c.LoadKw = Math.Max(c.LoadKw, Math.Abs(e.Flow)); }
            Judge(c, seen[i]);
        }
        foreach (var r in _runs)
            foreach (var (c, from, to) in r.Cells)
            {
                Array.Clear(c.Flow);
                c.Flow[(int)from] = -r.Edge.Flow; c.Flow[(int)to] = r.Edge.Flow;
                c.LoadKw = Math.Abs(r.Edge.Flow);
                Judge(c, seen[r.Edge.To]);
            }
        FindOutlets(seen);

        void Judge(Cable c, bool live) => c.State = narrow[c.Line.Island] && c.LoadKw >= CableMaxKw - PowerRules.HouseKw ? CableState.Strained : c.LoadKw > 0 ? CableState.Flowing : live ? CableState.Idle : CableState.Dead;
    }

    /// <summary>
    /// Dort hinein dürfen die Städte eines Netzes wachsen. Wind und Öl zählen nur mit dem, was sie auf Dauer geben, sonst wüchse eine Stadt in einer
    /// stürmischen Nacht. Kohlekraftwerke zählen nur mit dem, was die Minen auf Dauer nachliefern, sonst wüchse sie in den Vorrat eines Bunkers hinein.
    /// </summary>
    int[] CountRoom()
    {
        var room = CoalRoom(proven: false);
        for (int i = _plants.Count; i < _sources.Count; i++) if (_sources[i] is { ReachesCity: true } p) room[_islandOf[i]] += p.ReserveKw;
        return [.. room.Select(Fit)];
    }
    static int Fit(long kw) => (int)Math.Clamp(kw, int.MinValue / 4, int.MaxValue / 4);

    /// <summary>Wie viel mehr kann diese Stadt bekommen? Setzt, wie schnell und wie weit sie wächst.</summary>
    /// <param name="more">käme gerade noch durch die Kabel, höchstens so viel, wie ihr etwas nützt</param>
    /// <param name="free">ist in ihrem Netz auf Dauer noch übrig</param>
    /// <param name="room">so weit dürfen die Städte in ihrem Netz noch wachsen</param>
    /// <param name="proven">dasselbe, aber nur aus gut gefüllten Bunkern</param>
    /// <param name="lull">so viel weniger als auf Dauer gibt es gerade, weil wenig Wind weht</param>
    /// <param name="capped">Auf dem Weg zu ihr ist eine Leitung voll</param>
    void CountReach(int i, int more, int free, int room, int proven, int lull, bool capped)
    {
        var c = _cities[i];
        bool sunny = _sunny[IslandOf(i)]; // dann entscheidet der Tagesplan, siehe NightRoomKw
        c.OnSun = sunny;
        c.RoomKw = !c.Connected ? 0 : !sunny ? Math.Clamp(more, 0, Math.Max(0, room)) : capped ? Math.Max(0, more) : int.MaxValue; // Kabel kennt der Tagesplan nicht
        c.StartKw = sunny ? c.RoomKw : Math.Clamp(more, 0, Math.Max(0, proven));
        c.ReserveKw = Math.Clamp(more, 0, free);
        int spare = capped ? c.ReserveKw : (int)Math.Clamp((long)more + lull, 0, free);
        if (spare >= c.UsefulReserveKw)
        {
            // Weiter ist nicht gerechnet. Bis dahin ging es durch, darüber hinaus begrenzen es die Kabel, die an der Stadt ankommen
            long wires = -(long)(c.NeedKw - c.DemandKw);
            foreach (var e in _net[_joints.Length + _sources.Count + i]) wires += e.Back.Cap - e.Back.Flow;
            capped |= wires < free;
            spare = (int)Math.Max(spare, Math.Min(free, wires));
        }
        c.CableShort = capped && free - spare > PowerRules.HouseKw;
        c.SpareKw = sunny ? c.NightShort ? 0 : Math.Min(spare, c.NightRoomKw) : spare;
    }

    /// <summary>Was die Quellen mit Anschluss noch übrig haben, je Netz: auf Dauer (auch unter null) und davon gerade jetzt. Setzt auch die Summen.</summary>
    (int[] free, int[] now) CountFree()
    {
        int[] free = [.. CoalRoom(proven: true).Select(Fit)], now = new int[free.Length];
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is { ReachesCity: true } p) { if (p is not Plant) free[_islandOf[i]] += p.ReserveKw; now[_islandOf[i]] += p.RestKw; }
        CountNights(free);
        SpareKw = FreeKw = 0;
        for (int i = 0; i < free.Length; i++)
        {
            SpareKw += Math.Max(0, free[i]);
            FreeKw += now[i] = Math.Clamp(now[i], 0, Math.Max(0, free[i])); // in der Flaute ist auf Dauer mehr frei als gerade jetzt
        }
        if (_twice > 0) (SpareKw, FreeKw) = ((int)Math.Max(free.Max(), SpareKw - _twice), (int)Math.Max(now.Max(), FreeKw - _twice)); // nie weniger als allein in einem Netz
        return (free, now);
    }

    /// <summary>
    /// Was könnte jedes Kraftwerk nach allem anderen noch bis zu einer Stadt bringen? Dort hängt das große Netz, das Übriges aufkauft.
    /// Wird nur gemessen: Last, Kabel und Verluste zeigen weiter, was wirklich gebraucht wird.
    /// </summary>
    void FindOutlets(bool[] seen)
    {
        int cities = _joints.Length + _sources.Count, left = 0; var limit = SaleLimits();
        foreach (var p in _sources) p.OutletKw = p.LoadKw; // merkt sich die echte Last
        // Erst verkauft jedes, was seine Minen nachliefern, und dann aus dem Bunker. Sonst belegte ein großes Kraftwerk mit einer Mine das ganze Kabel
        for (int round = 0; round < 2; round++)
        {
            left = 0;
            for (int i = 0; i < _sources.Count; i++)
            {
                var p = _sources[i]; long most = p.ReachesCity && p.MaySell ? Math.Min(Math.Max(0, p.AvailableKw - p.OutletKw), LimitAt(i)) : 0;
                if (round == 0 && p is Plant { Endless: false }) most = Math.Clamp(_plantCoalKw[i] - p.OutletKw, 0, most);
                p.OfferKw = p.OutletKw + (int)most;
                left += p.OfferKw - p.LoadKw;
            }
            for (int i = 0; i < _cities.Count && left > 0; i++)
                if (_cities[i].Connected) left -= Distribute(left, cities + i, _keep, seen);
        }
        foreach (var p in _sources) (p.LoadKw, p.OutletKw) = (p.OutletKw, p.LoadKw - p.OutletKw);
        // Erst hier geteilt: Wer vor einem vollen Kabel steht, soll den anderen an denselben Minen nichts vorenthalten
        var sold = new long[limit.Length];
        for (int i = 0; i < _plants.Count; i++) if (LimitAt(i) < long.MaxValue) sold[_coalWay[i]] += _plants[i].OutletKw;
        for (int i = 0; i < _plants.Count; i++) if (LimitAt(i) is var most && most < long.MaxValue && sold[_coalWay[i]] > most) _plants[i].OutletKw = (int)(_plants[i].OutletKw * most / sold[_coalWay[i]]);

        long LimitAt(int i) => i < _plants.Count && !_plants[i].Endless ? limit[_coalWay[i]] : long.MaxValue;
    }

    /// <summary>Was in allen Städten zusammen ankommt und was sie brauchen, mit Verträgen. Nur angeschlossene zählen.</summary>
    public int SuppliedKw => _cities.Sum(c => c.SuppliedKw + (c.Contract?.SuppliedKw ?? 0));
    public int DemandKw => _cities.Sum(c => (c.Connected ? c.DemandKw : 0) + (c.Contract?.Kw ?? 0));

    /// <summary>Erst die eigene Fabrik, sonst fehlte ihr gleich die Kohle, dann die Verträge, dann mit dem Rest die Städte der Reihe nach. In came steht, was dort ankommt.</summary>
    /// <param name="real">Verträge bekommen dann auch, was der niedrige Druck den Städten vorenthält</param>
    void Supply(int[] came, int[] cityKw, int[] first, bool[] seen, bool[] narrow, int[]? second, bool[]? capped, bool[]? full, bool real)
    {
        foreach (var p in _sources) p.OfferKw = _calm ? p.CalmKw : p.AvailableKw;
        FeedFactory(seen);
        // Wie weit eine Stadt wachsen kann, entscheidet, was auf Dauer durch die Kabel kommt. Kohle, die hinter einem vollen Kabel liegt, ersetzt nicht, was einem anderen Kraftwerk fehlt
        if (capped != null) for (int i = 0; i < _plants.Count; i++) if (_plants[i] is { Endless: false } p) p.OfferKw = (int)Math.Max(p.LoadKw, Math.Min(p.OfferKw, _plantCoalKw[i]));
        foreach (var p in _sources) { p.FactoryKw = p.LoadKw; if (p.Saving || real && p is Plant { Holding: true }) p.OfferKw = p.LoadKw; } // wo der Bunker leer ist, übernehmen erst die anderen
        int cities = _joints.Length + _sources.Count;
        Array.Clear(came); Array.Clear(narrow);
        if (capped != null) Array.Clear(capped);
        Fill(first, null, narrow);
        if (real) Push();
        foreach (var p in _sources) { p.FirmKw = p.LoadKw; if (p.Holding) p.OfferKw = p.LoadKw; }
        if (LabMode == LabMode.First && LabNeedKw > 0) for (int g = 1; g <= _groups; g++) if (_groupLabs[g] > 0) Distribute(_groupLabs[g], LabNode, _sinks, seen, g);
        if (second != null) Fill(second, first, narrow);
        Fill(cityKw, second ?? first, second == null ? narrow : null); // passt nur die Reserve nicht mehr durch, bremst das niemanden

        // Der Druck bremst die Städte, nicht die Verträge. Fällt einer trotzdem aus, reicht die Kohle auch für ihn allein nicht: Dann pendelt er sich wie eine
        // Stadt mit dem Druck ein, sonst ginge er mit jedem Stück Kohle ganz an und aus.
        void Push()
        {
            bool Short(int i) => came[i] < Math.Min(first[i], cityKw[i]);
            for (int i = 0; i < came.Length; i++)
            {
                if (!Short(i) || _cities[i].Contract is not { Failing: false }) continue;
                for (int k = 0; k < _plants.Count; k++) if (_plants[k] is { Saving: false } p && _groupOf[_joints.Length + k] == GroupOf(i)) { p.OfferKw = Math.Max(p.LoadKw, p.DealKw); p.Pushed = true; }
            }
            Fill(first, null, narrow, i => _cities[i].Contract is { Failing: false });
            foreach (var p in _plants) if (!p.Saving) p.OfferKw = Math.Max(p.LoadKw, p.AvailableKw);
            Fill(first, null, narrow);
        }

        void Fill(int[] upTo, int[]? before, bool[]? narrow, Func<int, bool>? only = null)
        {
            for (int i = 0; i < came.Length; i++)
            {
                if (only != null && !only(i)) continue;
                int kw = Math.Min(upTo[i], cityKw[i]) - came[i];
                if (kw <= 0 || before != null && came[i] < Math.Min(before[i], cityKw[i])) continue; // kam schon das davor nicht ganz an, geht auch nicht mehr
                if (full != null) Array.Clear(full); // sonst zählte noch ein volles Kabel in einem anderen Netz vom letzten Mal
                came[i] += Distribute(kw, cities + i, _keep, seen, narrow: full ?? narrow);
                if (full == null || !full[IslandOf(i)]) continue;
                capped![i] = true; if (narrow != null) narrow[IslandOf(i)] = true;
            }
        }
    }

    bool _fed, _fedCalm; // für diesen Stand des Netzes schon gerechnet

    /// <summary>Strom für die eigene Fabrik, jede Gruppe für sich. Er geht allem vor und fließt bei jedem Versuch gleich, einmal rechnen reicht also.</summary>
    void FeedFactory(bool[] seen)
    {
        if (_calm ? _fedCalm : _fed)
        {
            foreach (var edges in _net) foreach (var e in edges) e.Flow = _calm ? e.OwnFlowCalm : e.OwnFlow;
            foreach (var p in _sources) p.LoadKw = _calm ? p.OwnKwCalm : p.OwnKw;
            return;
        }
        foreach (var edges in _net) foreach (var e in edges) e.Flow = 0;
        foreach (var p in _sources) p.LoadKw = 0;
        int factory = LabNode - _poleNets.Count - 1; int[] got = new int[_groups + 1];
        if (_poleNets.Exists(p => p.WaterNeedKw > 0)) // erst das Wasser: Teilten sich die Pumpen den Strom mit allen anderen, käme eine große Anlage nach einem Ausfall nicht mehr hoch
        {
            int[] water = new int[_groups + 1];
            for (int i = 0; i < _poleNets.Count; i++) { water[GroupOfPoles(i)] += _poleNets[i].WaterNeedKw; ToFactory(i).Cap = _poleNets[i].WaterNeedKw; }
            for (int g = 1; g <= _groups; g++) if (water[g] > 0) got[g] = Distribute(water[g], factory, [], seen, g);
            for (int i = 0; i < _poleNets.Count; i++) ToFactory(i).Cap = _poleNets[i].NeedKw;
        }
        for (int g = 1; g <= _groups; g++) if (_groupNeed[g] > got[g]) Distribute(_groupNeed[g] - got[g], factory, [], seen, g);
        foreach (var edges in _net) foreach (var e in edges) if (_calm) e.OwnFlowCalm = e.Flow; else e.OwnFlow = e.Flow;
        foreach (var p in _sources) if (_calm) p.OwnKwCalm = p.LoadKw; else p.OwnKw = p.LoadKw;
        if (_calm) _fedCalm = true; else _fed = true;
        Edge ToFactory(int poles) => _net[factory + 1 + poles].Find(e => e.To == factory)!;
    }

    // Zettel für Distribute, immer dieselben: In einer großen Fabrik fiele sonst je Rechnung über 1 MB Müll an, und das Aufräumen ruckelt
    int[] _limit = [], _blocked = []; // _blocked: ab diesem Knoten ist der Weg in der Runde _turn schon voll
    int _turn;
    readonly Queue<int> _queue = new();
    readonly List<long> _ranked = [];
    static long Ranked(int rank, int way, int source) => (long)rank << 56 | (long)way << 20 | (uint)source;

    Rooms _rooms = new(0);

    const int Depths = 3; // siehe Part
    /// <summary>
    /// Größtmöglicher Fluss zum Ziel, zusätzlich zu dem, was schon fließt. Durch die Knoten in closed geht nichts, sie behalten ihren Anteil.
    /// Immer wieder den kürzesten Weg mit freiem Platz füllen. Dadurch ist erst
    /// die kurze Leitung voll, bevor der Rest einen Umweg nimmt. Wind geht vor Batterien, die vor Kohle. Alle Quellen
    /// derselben Art, die noch durchkommen, teilen sich die Last nach ihrer Leistung, so sieht man jede davon einspeisen.
    /// Kohlekraftwerke geben dabei zuerst, was ihre Minen nachliefern: Sonst liefe das mit der einen Mine leer, während das mit dreien Übriges verkauft.
    /// Quellen in anderen Netzen zählen nicht mit, sonst verschöben sie die Anteile und meldeten ihre vollen Kabel hier.
    /// </summary>
    /// <param name="group">Fabrik, Labore und Laden sind je ein Ziel für alle Netze. Damit zählt nur diese Gruppe</param>
    /// <param name="narrow">je Kabelnetz: Dort liegt eine volle Leitung, hinter der eine Quelle noch liefern könnte</param>
    int Distribute(int demand, int goal, int[] closed, bool[] seen, int group = 0, bool[]? narrow = null)
    {
        int n = _joints.Length, open = demand, city = goal - n - _sources.Count, island = city >= 0 && city < _cities.Count ? IslandOf(city) : 0;
        if (island > 0) group = _groupOf[goal]; // nicht nur das Kabelnetz: Wer nur an Masten hängt, kann anderen die Fabrik abnehmen und so der Stadt helfen
        bool Mine(int source) => goal == ExportNode ? _exportGroup[_groupOf[n + source]] : group == 0 || _groupOf[n + source] == group;
        bool strangers = island == 0 && group > 0; // direkt am Ziel hängen auch andere Gruppen
        int Island(int node) => node < n ? _joints[node].Line.Island : node < n + _sources.Count ? _islandOf[node - n] : 0;
        if (_limit.Length < _sources.Count) _limit = new int[_sources.Count];
        var (limit, queue, sources) = (_limit, _queue, _ranked);
        var rooms = _rooms; int[] ends = rooms.Ends, room = rooms.Room;
        int rounds = 0;
        Share();

        // Anteil jedes Kraftwerks am offenen Bedarf. Bremst ein Kabel, übernehmen in der nächsten Runde die anderen.
        void Share()
        {
            bool all = ++rounds > 4; // danach darf jedes, was es kann
            FindWays(goal, group, closed, strangers).Reaches.CopyTo(seen, 0); // wer kommt noch durch?
            Span<long> spares = stackalloc long[Source.Ranks], parts = stackalloc long[Source.Ranks * Depths];
            spares.Clear(); parts.Clear();
            for (int i = 0; i < _sources.Count; i++) if (seen[n + i]) { spares[_sources[i].Rank] += _sources[i].OfferKw - _sources[i].LoadKw; for (int d = 0; d < Depths; d++) parts[_sources[i].Rank * Depths + d] += Part(i, d); }
            Span<long> wants = stackalloc long[Source.Ranks]; // so viel bleibt für jede Art, wenn die davor alles geben
            wants[0] = open;
            for (int r = 1; r < Source.Ranks; r++) wants[r] = Math.Max(0, wants[r - 1] - spares[r - 1]);
            for (int i = 0; i < _sources.Count; i++)
            {
                var p = _sources[i]; long want = wants[p.Rank], give = 0;
                if (!Mine(i) || !all && (!seen[n + i] || spares[p.Rank] == 0)) { limit[i] = p.LoadKw; continue; }
                if (all || spares[p.Rank] <= want && want > 0) { limit[i] = p.OfferKw; continue; }
                for (int d = 0; d < Depths && want > 0; d++) if (parts[p.Rank * Depths + d] is > 0 and var sum) { give += want >= sum ? Part(i, d) : (Part(i, d) * want + sum - 1) / sum; want -= sum; }
                limit[i] = p.LoadKw + (int)give;
            }
        }

        // Kohlekraftwerke geben erst, was ihre eigenen Minen nachliefern (0), dann, was Minen liefern, an denen auch ein anderes Netz hängt (1), und zuletzt aus dem
        // Bunker (2). Ein voller Bunker zeigt, dass mehr ankommt, als es braucht. Wird einer nicht voll, geben die anderen mehr, bis er sich gefüllt hat
        long Part(int i, int depth)
        {
            long free = _sources[i].OfferKw - _sources[i].LoadKw; if (i >= _plants.Count || _plants[i].Endless) return depth == 0 ? free : 0;
            long calm = Math.Clamp((_plants[i].FeedsLabs ? _plantCoalKw[i] : _plantShareKw[i] * 7 / 8) - _sources[i].LoadKw, 0, Math.Max(0, free));
            return depth == 2 ? free - calm : depth == 1 == _sharedWay[_coalWay[i]] ? calm : 0;
        }

        while (open > 0)
        {
            var ways = FindWays(goal, group, closed, strangers); var next = ways.Next;
            sources.Clear();
            for (int i = 0; i < _sources.Count; i++) if (limit[i] > _sources[i].LoadKw && next[n + i] >= 0) sources.Add(Ranked(_sources[i].Rank, ways.Far[n + i], i));
            if (sources.Count == 0 && rounds <= 4) { Share(); continue; }
            if (sources.Count == 0) { if (narrow != null) Blocked(narrow); break; }
            // Erst aller Wind, dann Batterien, dann Kohle, sonst nähme die nähere Batterie dem Wind das Kabel weg. Innerhalb einer Art das nächste
            // zuerst. Ist ein Weg inzwischen voll, sucht die nächste Runde einen anderen, und solange wartet die nächste Art
            sources.Sort();
            if (_blocked.Length < next.Length) _blocked = new int[next.Length];
            _turn++;
            int turn = (int)(sources[0] >> 56); bool stuck = false;
            foreach (long one in sources)
            {
                if (open == 0) break;
                int rank = (int)(one >> 56), i = (int)(one & 0xFFFFF);
                if (rank != turn) { if (stuck) break; turn = rank; }
                var source = _sources[i];
                int amount = Math.Min(open, limit[i] - source.LoadKw);
                for (int at = n + i, e; (e = next[at]) >= 0 && amount > 0; at = ends[e]) amount = _blocked[at] == _turn ? 0 : Math.Min(amount, room[e]);
                if (amount <= 0) // wer später hierher kommt, muss den Weg bis zur vollen Leitung nicht noch einmal ablaufen
                {
                    for (int at = n + i, e; (e = next[at]) >= 0 && _blocked[at] != _turn; at = ends[e]) { _blocked[at] = _turn; if (room[e] <= 0) break; }
                    stuck = true; continue;
                }
                for (int e = next[n + i]; e >= 0; e = next[ends[e]]) rooms.Push(e, amount);
                source.LoadKw += amount;
                open -= amount;
                stuck |= source.LoadKw < limit[i];
            }
        }

        // Käme ein Kraftwerk, das noch kann, weiter, wenn eine Leitung nicht voll wäre?
        void Blocked(bool[] narrow)
        {
            Array.Clear(seen); queue.Clear();
            foreach (int c in closed) seen[c] = true;
            for (int i = 0; i < _sources.Count; i++) if (limit[i] > _sources[i].LoadKw) { seen[n + i] = true; queue.Enqueue(n + i); }
            while (queue.Count > 0)
                foreach (var e in _net[queue.Dequeue()])
                    if (!seen[e.To] && e.Cap > e.Flow) { seen[e.To] = true; queue.Enqueue(e.To); }
            for (int i = 0; i < _net.Length; i++)
                if (seen[i]) foreach (var e in _net[i]) if (!seen[e.To] && e.Cap > 0) narrow[Island(i)] = true;
        }
        return demand - open;
    }
}
