namespace Fabrik.Sim;

// Eine Stadt: Grundriss, Werte und Wachstum. Typen und Zahlen kommen aus CityPlan, die Form aus CityLayout.

public static class CityRules
{
    public const int GrowthNeeded = 60_000_000; // teilt sich mit der Dauer aus dem Plan auf alle Felder und Stufen auf
    public const int MaxSites = 5;              // so viele Häuser wachsen höchstens zugleich
    public const int ReserveShare = 25;         // jede weitere Baustelle braucht diesen Teil vom Ziel als Strom in Reserve, in der ersten Stadt 4 MW
    /// <summary>Bedarf ändert sich nur in Schritten von zehn Sekunden, sonst müsste das Netz am Abend in jedem Tick neu gerechnet werden.</summary>
    public const int DemandStep = 10 * World.TicksPerSecond;

    /// <summary>Tagesverlauf in Tausendsteln eines Tages: Anfang des Abends, Spitze, Ende der Spitze, Nacht, nach 1000 beginnt der Morgen.</summary>
    const int Dusk = 580, Peak = 680, Late = 800, Night = 900, Morning = 50;

    /// <summary>Bedarf in Prozent des Tagesbedarfs. Abends steigt er, nachts gilt der Nachtwert, bis es hell ist.</summary>
    public static int LoadPercent(CityType type, int dayTick) => LoadPercent(type.EveningPercent, type.NightPercent, dayTick);
    public static int LoadPercent(int evening, int night, int dayTick)
    {
        int t = (int)((long)(dayTick / DemandStep * DemandStep) * 1000 / World.DayTicks);
        static int Between(int from, int to, int a, int b, int t) => from + (to - from) * (t - a) / (b - a);
        return t < Morning ? Between(night, 100, 0, Morning, t)
            : t < Dusk ? 100
            : t < Peak ? Between(100, evening, Dusk, Peak, t)
            : t < Late ? evening
            : t < Night ? Between(evening, night, Late, Night, t)
            : night;
    }
}

/// <summary>Warum eine Stadt gerade nicht wächst.</summary>
public enum CityLimit : byte { None, NoCable, NoPower, NoReserve, NoCoal, Soot, Done, NoWind, NoNight, NoSpare }

/// <summary>
/// Stadt auf ihrem Grundriss. Sie wächst Stockwerk für Stockwerk in den Strom hinein, der übrig ist, solange alle Lichter an sind und ihr
/// Sonderwunsch erfüllt ist. Ist er verteilt, bleibt sie, wie sie ist. Fehlt Strom, wird es Stockwerk für Stockwerk dunkel. Gezählt wird
/// in Schritten: ein Feld, eine Stufe höher. Level, Schritte und Strom am Tag sind dieselbe Größe.
/// </summary>
public sealed partial class City : Entity
{
    public const int Cells = 7; // Kantenlänge der alten quadratischen Stadt
    public const int MaxFloors = 4;

    public string Name => Number == 1 ? Type.Name : $"{Type.Name} {Number}";
    /// <summary>Die wievielte Stadt dieser Art.</summary>
    public int Number { get; internal set; } = 1;

    /// <summary>Ein Haus, das gerade ein Stockwerk bekommt.</summary>
    internal sealed class Site(int lot, int growth = 0) { public readonly int Lot = lot; public int Growth = growth; }

    public readonly CityPlan Plan;
    public readonly CityLayout Layout;
    readonly int[] _sequence; // in dieser Reihenfolge kommen die Grundstücke dran
    readonly int[] _floors, _lit;
    readonly List<Site> _sites = new();
    readonly int _growthPerCell;

    public CityType Type => Plan.Type;
    public int LotCount => _floors.Length;
    public int MaxSteps { get; }
    public int Steps { get; private set; }
    /// <summary>So groß ist sie, bevor sie je Strom bekam.</summary>
    internal int FirstSteps => Math.Max(1, (int)((long)Plan.StartKw * MaxSteps / Plan.GoalKw));
    /// <summary>Bedarf nach der Uhrzeit, 100 = wie am Tag.</summary>
    public int LoadPercent { get; private set; } = 100;
    public int SuppliedKw { get; internal set; }
    /// <summary>So viel mehr könnte ankommen, höchstens so viel, wie ihr etwas nützt.</summary>
    public int ReserveKw { get; internal set; }
    /// <summary>Höchstens so viel mehr käme gerade durch die Kabel, ohne dass einer anderen Stadt etwas fehlt. Nur dort hinein wächst sie. Gerechnet mit dem Tagesbedarf, abends mit dem höheren.</summary>
    internal int RoomKw = int.MaxValue;
    /// <summary>So viel davon kommt aus Kraftwerken, deren Bunker gut gefüllt ist. Nur damit fängt sie ein Haus an, wenn sie gerade an keinem baut. Was angefangen ist, baut sie mit RoomKw fertig, sonst verschwände das Gerüst bei jedem Stück Kohle.</summary>
    internal int StartKw = int.MaxValue;
    /// <summary>Für so viel Bedarf am Tag reicht auf Dauer, was für sie da ist: was sie hat und was in ihrem Netz noch übrig ist.</summary>
    public int ReachKw { get; internal set; }
    /// <summary>So viel davon ist auf Dauer noch frei, höchstens so viel, wie die Kabel zu ihr tragen.</summary>
    public int SpareKw { get; internal set; }
    /// <summary>So weit wächst sie damit, in ganzen Häusern: bis das nächste nicht mehr passt oder die Reserve fehlt, die sie verlangt.</summary>
    public int GrowsToKw
    {
        get
        {
            int steps = Steps;
            foreach (int area in Coming()) { if (WithReserve(KwOf(steps, 100)) > ReachKw || KwOf(steps + area, 100) > ReachKw) break; steps += area; }
            return KwOf(steps, 100);
        }
    }
    int WithReserve(int kw) => (int)((long)kw * (100 + Type.ReservePercent) / 100);
    /// <summary>In ihrem Netz ist mehr übrig, als durch die Kabel zu ihr passt.</summary>
    public bool CableShort { get; internal set; }
    /// <summary>In ihrem Kabelnetz frei: gerade jetzt, und auf Dauer. Ohne Kabel zählt, was es überhaupt gibt.</summary>
    public int NetFreeKw { get; internal set; }
    public int NetSpareKw { get; internal set; }
    /// <summary>Hängen Windräder oder Batterien an ihrem Netz?</summary>
    public bool OnWind { get; internal set; }
    /// <summary>Auch Sonne speist ihr Netz. Dann entscheidet der Tagesplan, wie weit sie wächst, und er rechnet den Abend schon mit.</summary>
    internal bool OnSun;
    /// <summary>Ihr Netz braucht schon mehr, als Wind auf Dauer und Kohle zusammen hergeben. Dann wächst sie nicht weiter, sonst säße sie nach der nächsten Flaute im Dunkeln.</summary>
    internal bool Windy;
    /// <summary>Alles, was sie je gezahlt hat, in kW mal Tick mal Preis.</summary>
    internal long Revenue;
    public long Earned => Revenue / World.RevenuePerDollar;
    /// <summary>Hier brannte noch nie Licht, oder erst seit höchstens einer Sekunde.</summary>
    public bool NewToLight => Revenue <= (long)SuppliedKw * Plan.DollarsPerMwh * World.TicksPerSecond;
    public bool Connected { get; internal set; }
    /// <summary>Ein Kohlekraftwerk steht näher, als sie duldet.</summary>
    internal bool Sooty;
    /// <summary>Der Bau ruht, weil ihr etwas anderes fehlt als Strom. So lange hält sie für sich keinen frei, die Städte neben ihr dürfen ihn haben.</summary>
    public bool Held => WantsCoal && Coal == 0 || Sooty;

    public int DemandKw => KwOf(Steps, LoadPercent);
    /// <summary>So viel braucht sie am Tag, wie sie jetzt dasteht. Daran hängt das Level.</summary>
    public int DayKw => KwOf(Steps, 100);
    /// <summary>So viel muss für sie da sein, damit sie nicht schon morgen früh zu groß ist: nachts zählt der Tag, abends der Abend.</summary>
    internal int NeedKw => KwOf(Steps, BusyPercent);
    int BusyPercent => Math.Max(100, LoadPercent);
    /// <summary>Fertig gebaut am Tag und zur teuersten Stunde.</summary>
    public int GoalKw => Plan.GoalKw;
    public int PeakKw => KwOf(MaxSteps, Math.Max(100, Type.EveningPercent));
    /// <summary>So viel braucht sie heute Abend, wie sie jetzt dasteht.</summary>
    public int EveningKw => KwOf(Steps, Math.Max(100, Type.EveningPercent));
    public int StepKw => KwOf(Layout.Lots.Min(AreaOf), LoadPercent);
    public bool FullyLit => SuppliedKw >= DemandKw;
    /// <summary>Am Tag würde der Strom reichen, nur abends braucht sie mehr. Dunkel sind dann höchstens so viele Stockwerke, wie der Abend mehr kostet.</summary>
    public bool ShortAtEvening => LoadPercent > 100 && !FullyLit && SuppliedKw >= WholeFloors(DayKw) - StepKw;
    public bool Built => Steps == MaxSteps;
    public bool Complete => Built && FullyLit;
    /// <summary>Wie FullyLit, nur zählt ein eben fertiges Stockwerk noch nicht als dunkel: Es bekommt im nächsten Schritt Strom.</summary>
    public bool Lit => FullyLit || _fresh;
    bool _fresh; // gerade kam ein Stockwerk dazu, Reserve und Raum gelten noch für die Stadt davor

    // ---- Level: zeigt, wie weit sie gebaut ist, und damit, wie viel Strom sie nimmt. Das höchste hängt an Größe und Art ----

    static readonly int[] LevelGoalsMw = [100, 200, 350, 550, 1100, 2200];
    public int MaxLevel => 5 + LevelGoalsMw.Count(mw => Plan.GoalKw > mw * 1000) + Type.ExtraLevels;
    public int Level => LevelAt(Steps);
    int LevelAt(int steps) => 1 + (int)((long)(MaxLevel - 1) * steps / MaxSteps);

    int StepsOf(int level) => (int)(((long)(level - 1) * MaxSteps + MaxLevel - 2) / (MaxLevel - 1));
    /// <summary>So viel braucht sie am Tag, wenn sie dieses Level erreicht.</summary>
    public int KwAtLevel(int level) => KwOf(StepsOf(level), 100);
    /// <summary>Damit beginnt für sie das nächste Level: so viel braucht sie am Tag, wenn das Haus steht, das sie über die Schwelle bringt.</summary>
    public int NextLevelKw => KwOf(ToNextLevel().Then, 100);
    /// <summary>So viel Strom muss dafür da sein. Ihre Reserve will sie haben, bis das letzte Haus davor steht.</summary>
    public int NextLevelNeedsKw => ToNextLevel() is var (before, then) ? Math.Max(KwOf(then, 100), WithReserve(KwOf(before, 100))) : 0;
    /// <summary>So viel Strom fehlt ihr dafür noch. Null, wenn er reicht.</summary>
    public int LacksForLevelKw => Built ? 0 : Math.Max(0, NextLevelNeedsKw - ReachKw);
    /// <summary>Wie viele Felder stehen vor und nach dem Haus, das sie über die Schwelle bringt?</summary>
    (int Before, int Then) ToNextLevel()
    {
        int steps = Steps, before = Steps, end = StepsOf(Level + 1);
        foreach (int area in Coming()) { if (steps >= end) break; before = steps; steps += area; }
        return (before, steps);
    }

    /// <summary>Felder der nächsten Häuser, zuerst die, an denen schon gebaut wird.</summary>
    IEnumerable<int> Coming()
    {
        foreach (var s in _sites) yield return AreaOf(s.Lot);
        var have = (int[])_floors.Clone(); var seen = new int[LotCount];
        foreach (var s in _sites) have[s.Lot]++;
        foreach (int lot in _sequence) if (++seen[lot] > have[lot]) yield return AreaOf(lot);
    }

    /// <summary>So viele Ticks dauert es bis zum nächsten Level, wenn der Strom bleibt, wie er ist. Ruht der Bau am Abend, zählt das mit. Null, wenn sie so nicht dorthin kommt.</summary>
    public int? TicksToLevel()
    {
        bool evening = Limit == CityLimit.NoSpare && LoadPercent > 100;
        if (Limit != CityLimit.None && !evening || LacksForLevelKw > 0) return null;
        // Dieselben Baustellen wie in Grow(), nur in großen Schritten: bis das nächste Haus steht oder sich der Bedarf ändert
        var open = _sites.Select(s => (left: NeededFor(s.Lot) - s.Growth, area: AreaOf(s.Lot))).ToList();
        var coming = new Queue<int>(Coming().Skip(open.Count));
        int steps = Steps, end = StepsOf(Level + 1), ticks = 0;
        while (steps < end)
        {
            if (ticks > 10 * World.DayTicks) return null;
            int time = _dayTick + ticks, load = OnSun ? 100 : Math.Max(100, CityRules.LoadPercent(Type, time % World.DayTicks)), perTick = PerTick(steps);
            int wanted = Math.Min(CityRules.MaxSites, 1 + Math.Max(0, ReachKw - KwOf(steps, load)) / ReservePerSite);
            while (open.Count < wanted && coming.TryDequeue(out int area)) open.Add((_growthPerCell * area, area));
            int wait = CityRules.DemandStep - time % CityRules.DemandStep, busy = 0, sum = steps;
            while (busy < open.Count && KwOf(sum += open[busy].area, load) <= ReachKw) wait = Math.Min(wait, Math.Max(1, (open[busy++].left + perTick - 1) / perTick));
            ticks += wait;
            for (int i = busy - 1; i >= 0; i--)
                if (open[i].left <= wait * perTick) { steps += open[i].area; open.RemoveAt(i); }
                else open[i] = (open[i].left - wait * perTick, open[i].area);
        }
        return ticks;
    }

    /// <summary>Bis zu diesem Level ist der Bonus schon gezahlt.</summary>
    int _paidLevel;
    /// <summary>Für jedes neue Level einmal so viel, wie sie am Tag in einer halben Minute für ihren Strom zahlt.</summary>
    internal long TakeLevelBonus()
    {
        if (Level <= _paidLevel) return 0;
        _paidLevel = Level; RoseNow = true;
        return LevelBonusAt(DayKw);
    }
    long LevelBonusAt(int kw) => World.IncomeAt(kw, Plan.DollarsPerMwh) / 2;

    internal int KwAt(int steps) => KwOf(steps, LoadPercent);
    /// <summary>Bedarf zu dieser Tageszeit, wie sie jetzt dasteht.</summary>
    internal int KwAtTime(int dayTick) => KwOf(Steps, CityRules.LoadPercent(Type, dayTick));
    /// <summary>Aufgerundet, damit aus der Leistung wieder genau die Schritte werden.</summary>
    int KwOf(int steps, int percent) => (int)(((long)Plan.GoalKw * steps * percent + MaxSteps * 100L - 1) / (MaxSteps * 100L));
    static int AreaOf(CityLot l) => l.W * l.H;
    int AreaOf(int lot) => AreaOf(Layout.Lots[lot]);

    // ---- Sonderwünsche ----

    public int ReservePerSite => Plan.GoalKw / CityRules.ReserveShare;
    /// <summary>So viel Reserve will sie haben, damit sie überhaupt wächst.</summary>
    public int NeededReserveKw => (int)((long)DemandKw * Type.ReservePercent / 100);
    public int UsefulReserveKw => Built ? 0 : Math.Max((CityRules.MaxSites - 1) * ReservePerSite, NeededReserveKw);

    /// <summary>Kohle im Lager der Stadt, kommt per Band.</summary>
    public int Coal { get; private set; }
    /// <summary>Alle Kohle, die je ankam.</summary>
    public long CoalGot { get; private set; }
    long _burnt; // Gramm mal kW, noch nicht als ganzes Stück abgezogen
    internal RateMeter Meter;
    /// <summary>So viel Kohle kommt gerade an, in Stück pro Sekunde.</summary>
    public double CoalRate(long tick) => Meter.PerSecond(tick) ?? 0;
    public bool HasFreeLot => NextLot() >= 0;
    const long BurntPerCoal = 1000L * 1000 * World.TicksPerSecond;
    /// <summary>Kohle in Stück pro Sekunde beim jetzigen und beim höchsten Bedarf.</summary>
    public double CoalNeed => DemandKw / 1000.0 * Type.CoalGramsPerMw / 1000;
    public double CoalNeedAtPeak => PeakKw / 1000.0 * Type.CoalGramsPerMw / 1000;
    public bool WantsCoal => Type.CoalGramsPerMw > 0;
    public int CoalCapacity => Math.Max(40, Plan.GoalKw / 1000 * Type.CoalGramsPerMw * 20 / 1000);

    public CityLimit Limit => Built ? CityLimit.Done : !Connected ? CityLimit.NoCable : !Lit ? CityLimit.NoPower
        : Windy ? CityLimit.NoWind : NightShort ? CityLimit.NoNight : !_fresh && ReserveKw < NeededReserveKw ? CityLimit.NoReserve : WantsCoal && Coal == 0 ? CityLimit.NoCoal : Sooty ? CityLimit.Soot
        : !_fresh && NextFloorKw > (_sites.Count > 0 ? RoomKw : StartKw) ? CityLimit.NoSpare : CityLimit.None;

    /// <summary>So viel mehr braucht sie mit so vielen Feldern mehr.</summary>
    int MoreKw(int area) => KwOf(Steps + area, BusyPercent) - NeedKw;
    int NextArea => _sites.Count > 0 ? AreaOf(_sites[0].Lot) : NextLot() is >= 0 and var lot ? AreaOf(lot) : 0;
    /// <summary>So viel braucht das nächste Stockwerk.</summary>
    internal int NextFloorKw => MoreKw(NextArea);

    /// <summary>So viele Häuser wachsen gerade. Wird der Strom knapp, etwa am Abend, warten die letzten.</summary>
    public int ActiveSites => Limit == CityLimit.None ? Fed() : 0;
    /// <summary>Wächst dieses Haus gerade?</summary>
    public bool GrowsAt(int lot) => Limit == CityLimit.None && _sites.FindIndex(s => s.Lot == lot) is >= 0 and var at && at < Fed();
    /// <summary>Für so viele ihrer Baustellen ist Strom übrig, der Reihe nach.</summary>
    int Fed()
    {
        int room = NightRoomKw, area = 0, n = 0;
        foreach (var s in _sites) { if ((room -= KwFor(s.Lot)) < 0 || MoreKw(area += AreaOf(s.Lot)) > RoomKw) break; n++; }
        return n;
    }
    internal bool Builds => _sites.Count > 0;
    /// <summary>Auf Dauer ist für das nächste Haus genug Kohle da. Sie fängt an, sobald ein Bunker gut gefüllt ist.</summary>
    public bool WaitsForBunker => Limit == CityLimit.NoSpare && NextFloorKw <= RoomKw;
    /// <summary>Wie weit das neue Stockwerk hier ist, von 0 bis 1. Negativ, wenn hier nichts wächst.</summary>
    public float BuildingProgress(int lot)
    {
        if (_sites.Count > 0 && Limit == CityLimit.None) foreach (var s in _sites) if (s.Lot == lot) return (float)s.Growth / NeededFor(lot);
        return -1;
    }

    // ---- Aufbau ----

    public City(CityLayout layout, CityPlan plan) : base(EntityKind.City, layout.X, layout.Y, Dir.South)
    {
        (Layout, Plan) = (layout, plan);
        int n = layout.Lots.Count;
        (_floors, _lit) = (new int[n], new int[n]);
        MaxSteps = layout.BuiltCells * MaxFloors;
        _growthPerCell = Math.Max(1, (int)((long)CityRules.GrowthNeeded / 100 * plan.MinutesToGoal / MaxSteps));
        // Von der Mitte nach außen. Was viel größer ist als der Rest, etwa das Rathaus, kommt eine Runde später, sonst stünde der Anfang lange still. Innen kommt schon das nächste Stockwerk, bevor außen das erste Haus steht
        _sequence = Enumerable.Range(0, n * MaxFloors).OrderBy(i => (i % MaxFloors + (AreaOf(i / MaxFloors) * n > 2 * layout.BuiltCells ? 1 : 0)) * 1000 + i / MaxFloors * 2400 / n).ThenBy(i => i).Select(i => i / MaxFloors).ToArray();
        SetSteps(FirstSteps);
    }

    /// <summary>Quadratische Stadt mit 25 Häusern, wie bis Version 0.4. Für alte Spielstände und die Tests, dort bleibt der Bedarf auch abends gleich.</summary>
    internal static City Square(int x, int y, CityPlan? plan = null)
    {
        var l = new CityLayout(CityTypes.Small.Id, x, y, Cells, Cells);
        Array.Fill(l.Ground, CityGround.Street);
        for (int i = 0; i < 25; i++) l.Ground[(i / 5 + 1) * Cells + i % 5 + 1] = CityGround.Square;
        // Feste, etwas unregelmäßige Reihenfolge nach Abstand zur Mitte
        foreach (int i in Enumerable.Range(0, 25).OrderBy(i => ((i % 5 - 2) * (i % 5 - 2) + (i / 5 - 2) * (i / 5 - 2)) * 4 + i * 7 % 5))
            l.Lots.Add(new CityLot(i % 5 + 1, i / 5 + 1, 1, 1, "haus", (i % 5 + i / 5 * 2 + i / 10) % 4));
        for (int i = 2; i <= 4; i++) { l.Sockets.Add(new(Cells - 1, i, Dir.East)); l.Sockets.Add(new(i, Cells - 1, Dir.South)); l.Sockets.Add(new(0, i, Dir.West)); l.Sockets.Add(new(i, 0, Dir.North)); }
        l.Finish();
        return new City(l, plan ?? CityPlans.Of(0, 1) with { Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } });
    }

    public int Floors(int lot) => _floors[lot];
    /// <summary>So viele Stockwerke haben Licht, von unten gezählt.</summary>
    public int LitFloors(int lot) => _lit[lot];
    public bool IsLit(int lot) => _lit[lot] > 0 && _lit[lot] == _floors[lot];

    /// <summary>Steht hier ein Umspannhaus, das zu dieser Seite offen ist? Kartenkoordinaten.</summary>
    public bool IsSocket(int x, int y, Dir side)
    {
        foreach (var s in Layout.Sockets) if (s.Dir == side && s.X == x - X && s.Y == y - Y) return true;
        return false;
    }

    /// <summary>Stadt mit so vielen Schritten, ohne Baustellen. Passt ein großes Haus nicht mehr hinein, werden es etwas weniger.</summary>
    internal void SetSteps(int steps)
    {
        var floors = new int[LotCount];
        int built = 0;
        foreach (int lot in _sequence) { if (built + AreaOf(lot) > steps) { if (built > 0) break; continue; } floors[lot]++; built += AreaOf(lot); }
        Load(floors, []);
        _paidLevel = Level; // Geld gibt es nur fürs Wachsen
    }

    void Load(int[] floors, int[][] sites)
    {
        Steps = 0;
        for (int i = 0; i < LotCount; i++) { _floors[i] = Math.Clamp(floors[i], 0, MaxFloors); Steps += _floors[i] * AreaOf(i); }
        _sites.Clear();
        foreach (var s in sites) _sites.Add(new Site(s[0], s[1]));
    }

    /// <summary>Das nächste Grundstück, auf dem noch nicht gebaut wird, -1 wenn keins mehr frei ist.</summary>
    internal int NextLot()
    {
        Span<int> seen = stackalloc int[LotCount];
        seen.Clear();
        foreach (var s in _sites) seen[s.Lot] = -MaxFloors; // dort wird schon gebaut
        foreach (int lot in _sequence)
            if (++seen[lot] > _floors[lot]) return lot;
        return -1;
    }

    // ---- Strom ----

    int _dayTick;
    internal void SetTime(int dayTick) { _dayTick = dayTick; LoadPercent = CityRules.LoadPercent(Type, dayTick); }

    /// <summary>So viel davon reicht für ganze Stockwerke.</summary>
    internal int WholeFloors(int kw) => kw >= DemandKw ? DemandKw : KwOf(Light(kw, false), LoadPercent);

    internal void Supply(int kw)
    {
        _fresh = false;
        int steps = Light(kw, true);
        SuppliedKw = steps == Steps ? DemandKw : KwOf(steps, LoadPercent);
    }

    /// <summary>Verteilt Licht von der Mitte nach außen und gibt die beleuchteten Schritte zurück.</summary>
    int Light(int kw, bool set)
    {
        int left = kw >= DemandKw ? Steps : (int)((long)kw * MaxSteps * 100 / ((long)Plan.GoalKw * LoadPercent)), lit = 0;
        for (int lot = 0; lot < LotCount; lot++)
        {
            int area = AreaOf(lot), floors = Math.Min((left - lit) / area, _floors[lot]);
            lit += floors * area;
            if (set) _lit[lot] = floors;
        }
        return lit;
    }

    // ---- Wachstum ----

    int NeededFor(int lot) => _growthPerCell * AreaOf(lot);

    internal void Step()
    {
        if (WantsCoal && !Built && Coal > 0) // fertig gebaut braucht sie keine mehr
        {
            _burnt += (long)SuppliedKw * Type.CoalGramsPerMw;
            if (_burnt >= BurntPerCoal) { _burnt -= BurntPerCoal; Coal--; }
        }
        if (Grow()) { Supply(SuppliedKw); _fresh = true; }
    }

    int PerTick(int steps) => 84 + 100 * steps / MaxSteps;

    /// <summary>
    /// Eine Baustelle läuft immer, weitere kommen mit Strom in Reserve dazu. Was angefangen ist, wird fertig, auch wenn
    /// die Reserve inzwischen weg ist, aber nur, solange für das Stockwerk noch Strom übrig ist. Gibt true zurück, wenn eins dazukam.
    /// </summary>
    internal bool Grow()
    {
        if (Limit != CityLimit.None) return false;
        int wanted = Math.Min(CityRules.MaxSites, 1 + ReserveKw / ReservePerSite);
        while (_sites.Count < wanted && NextLot() is >= 0 and var lot) _sites.Add(new Site(lot));
        // Je größer die Stadt, desto schneller: Am Ende dauert ein Stockwerk weniger als halb so lange. Reserve zählt deshalb viel
        int perTick = PerTick(Steps);
        for (int i = 0, n = Fed(); i < n; i++) _sites[i].Growth += perTick;
        foreach (var s in _sites) if (s.Growth >= NeededFor(s.Lot)) { _floors[s.Lot]++; Steps += AreaOf(s.Lot); }
        return _sites.RemoveAll(s => s.Growth >= NeededFor(s.Lot)) > 0;
    }

    /// <summary>Nur die Industriestadt nimmt Kohle, und zwar von jedem Band, das auf sie zuläuft.</summary>
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (!WantsCoal || Built || type is not (ItemType.Coal or ItemType.Coke) || Coal >= CoalCapacity) return false;
        Coal++; CoalGot++; Meter.Mark(w.Tick);
        return true;
    }

    // ---- Spielstand ----

    internal int[][] SaveSites() => _sites.Select(s => new[] { s.Lot, s.Growth }).ToArray();

    /// <param name="past">auch, was ihr Vertrag bisher gebracht hat. Das ist reine Anzeige und gehört wie die Verläufe nicht in den Prüfwert</param>
    internal SaveGame.CityData Save(bool layout, bool past = true) => new(Type.Id, Plan.StartKw, Plan.GoalKw, Plan.MinutesToGoal, Plan.DollarsPerMwh,
        (int[])_floors.Clone(), SaveSites(), Coal, _burnt, Meter.Save(), layout ? Pack(Layout) : null, Revenue, CoalGot,
        Offered ? new(Trust, TrustDays, NoOfferUntil, Contract is { } c ? [c.Kw, c.Price, c.SignedAt, c.ShortTicks, c.CleanTicks, c.Extra, c.Steady, c.BonusShift] : null, past ? SaveDealMoney() : null) : null, _paidLevel);

    internal void Load(SaveGame.CityData d)
    {
        Load(d.Floors, d.Sites);
        (Coal, _burnt, Revenue, CoalGot) = (d.Coal, d.Burnt, d.Revenue, d.CoalGot);
        Meter.Load(d.Rate);
        _paidLevel = d.PaidLevel ?? Level;
        if (d.Deal is not { } deal) return;
        (Offered, Trust, TrustDays, NoOfferUntil) = (true, deal.Trust, deal.Days, deal.NoOfferUntil); LoadDealMoney(deal.Money);
        if (deal.Contract is { } v) Contract = new() { Kw = (int)v[0], Price = (int)v[1], SignedAt = v[2], ShortTicks = (int)v[3], CleanTicks = v[4], Extra = v[5], Steady = v.Length > 6 ? (int)v[6] : 0, BonusShift = v.Length > 7 ? v[7] : 0 };
    }

    /// <summary>Stadt aus einem Spielstand bis 0.4: Häuser zeilenweise gezählt, ein Stockwerk waren 40.000 Punkte.</summary>
    internal void LoadOld(SaveGame.Data d)
    {
        int Lot(int old) => Layout.Lots.FindIndex(l => (l.Y - 1) * 5 + l.X - 1 == old);
        int Growth(int old) => (int)((long)old * _growthPerCell / 40_000);
        if (d.CityFloors?.Length == LotCount)
        {
            var floors = new int[LotCount];
            for (int i = 0; i < LotCount; i++) floors[Lot(i)] = d.CityFloors[i];
            Load(floors, (d.CitySites ?? []).Select(s => new[] { Lot(s[0]), Growth(s[1]) }).ToArray());
            _paidLevel = Level;
            return;
        }
        SetSteps(d.CitySteps); // noch früher wuchs immer nur ein Haus
        if (NextLot() is >= 0 and var lot) _sites.Add(new Site(lot, Growth(d.CityGrowth)));
    }

    internal static City Restore(SaveGame.CityData d, int index)
    {
        var type = CityTypes.Find(d.Type) ?? throw new InvalidDataException($"Stadttyp „{d.Type}“ ist unbekannt");
        var layout = Unpack(d.Type, d.Layout ?? throw new InvalidDataException("Grundriss fehlt"));
        // Eine Null hier fiele erst mitten im Spiel auf
        if (d.StartKw <= 0 || d.GoalKw < d.StartKw || d.Minutes <= 0 || d.Price < 0 || layout.Lots.Count == 0 || layout.Lots.Any(l => l.W <= 0 || l.H <= 0)
            || layout.Lots.Any(l => l.X < 0 || l.Y < 0 || l.X + l.W > layout.Width || l.Y + l.H > layout.Height) || d.Floors.Length != layout.Lots.Count || d.Sites.Any(s => s[0] < 0 || s[0] >= layout.Lots.Count))
            throw new InvalidDataException("Stadtwerte im Spielstand sind beschädigt");
        return new City(layout, new CityPlan(index + 1, type, d.StartKw, d.GoalKw, d.Minutes, d.Price));
    }

    static SaveGame.LayoutData Pack(CityLayout l)
    {
        var kinds = l.Lots.Select(q => q.Kind).Concat(l.Decor.Select(q => q.Kind)).Distinct().ToArray();
        return new(l.X, l.Y, l.Width, l.Height, string.Concat(l.Ground.Select(g => (char)('0' + (int)g))), kinds,
            l.Lots.Select(q => new[] { q.X, q.Y, q.W, q.H, Array.IndexOf(kinds, q.Kind), q.Variant }).ToArray(),
            l.Sockets.Select(q => new[] { q.X, q.Y, (int)q.Dir }).ToArray(),
            l.Decor.Select(q => new[] { q.X, q.Y, Array.IndexOf(kinds, q.Kind) }).ToArray());
    }

    static CityLayout Unpack(string type, SaveGame.LayoutData d)
    {
        var l = new CityLayout(type, d.X, d.Y, d.Width, d.Height);
        if (d.Ground.Length != l.Ground.Length) throw new InvalidDataException("Grundriss passt nicht zu seiner Größe");
        for (int i = 0; i < l.Ground.Length; i++) l.Ground[i] = (CityGround)(d.Ground[i] - '0');
        foreach (var q in d.Lots) l.Lots.Add(new(q[0], q[1], q[2], q[3], d.Kinds[q[4]], q[5]));
        foreach (var q in d.Sockets) l.Sockets.Add(new(q[0], q[1], (Dir)q[2]));
        foreach (var q in d.Decor) l.Decor.Add(new(q[0], q[1], d.Kinds[q[2]]));
        l.Finish();
        return l;
    }
}
