namespace Fabrik.Sim;

public enum Upgrade { MinerSpeed, BeltSpeed, PlantPower, CableCapacity }

/// <summary>Alle Preise in $. Jedes weitere Gebäude und jede weitere Stufe kostet um den Faktor Growth mehr, Gebäude nur bis zur Stückzahl Calm.</summary>
public static class Prices
{
    public const int Belt = 1, Cable = 2, Pole = 4, Pipe = 10;
    public const double Mine = 10, MineGrowth = 1.13;
    public const double Plant = 50, PlantGrowth = 1.25;
    public const double Mill = 60, MillGrowth = 1.15;
    public const double Plant2 = 300, Plant2Growth = 1.35;
    public const double Lab = 1_500, LabGrowth = 1.3;
    public const int LabCalm = 5;
    public const int MineCalm = 30, MillCalm = 15, PlantCalm = 10, Plant2Calm = 5; // ab hier steigt der Preis nur noch gleichmäßig, siehe Scaled
    public const double MinerSpeed = 300, BeltSpeed = 250, PlantPower = 500, CableCapacity = 200, UpgradeGrowth = 1.8;
}

/// <summary>
/// Kompletter Spielzustand. Kennt Godot nicht und läuft in festen Ticks,
/// die Grafik liest nur mit. Strom steht in Power.cs, Figur und Gehilfen in Crew.cs, Speichern in Save.cs.
/// </summary>
/// <summary>Geld, das ein Abriss oder abgebrochener Bauplan gerade zurückgab, und Kohle, die dabei verloren ging.</summary>
public readonly record struct Refund(int X, int Y, int Size, long Money, int CoalLost);

public sealed partial class World
{
    readonly List<Refund> _refunds = new();
    /// <summary>Für die Anzeige: alles seit dem letzten Aufruf.</summary>
    public Refund[] TakeRefunds() { var all = _refunds.ToArray(); _refunds.Clear(); return all; }
    void Note(Refund r) { if (_refunds.Count < 1000) _refunds.Add(r); }

    /// <summary>So viel gibt es für den Abriss zurück: den vollen Preis des zuletzt gekauften.</summary>
    public long RefundOf(EntityKind k) => k switch
    {
        _ when IsFlat(k) || k == EntityKind.City => CostOf(k),
        _ => PriceOf(k, Owned(k) - 1),
    };
    /// <summary>Kostet immer gleich viel, egal wie viele man schon hat.</summary>
    static bool IsFlat(EntityKind k) => k is EntityKind.Cable or EntityKind.Pole or EntityKind.Pipe || IsBelting(k);
    /// <summary>Gebaut oder geplant.</summary>
    int Owned(EntityKind k) => _planned[(int)k] + (k switch { EntityKind.Miner => _miners.Count, EntityKind.Mill => _mills.Count, EntityKind.WellPump or EntityKind.ShorePump => _waterPumps.Count(p => p.Kind == k), EntityKind.Booster => _boosters.Count, EntityKind.Lab => _labs.Count, EntityKind.Plant or EntityKind.Plant2 => _plants.Count(p => p.Kind == k), EntityKind.Battery => _batteries.Count, EntityKind.Turbine or EntityKind.Turbine2 => _turbines.Count(t => t.Kind == k), EntityKind.Inverter => _inverters.Count, EntityKind.SandStore => _sandStores.Count, EntityKind.SunTower => _sunTowers.Count, EntityKind.Module or EntityKind.CrystalModule => _modules.Count(m => m.Kind == k), EntityKind.Mirror => _mirrors.Count, EntityKind.Pump => _pumps.Count, EntityKind.Tank => _tanks.Count, EntityKind.OilPlant or EntityKind.MotorHall => _burners.Count(b => b.Kind == k), EntityKind.Column or EntityKind.Coker => _refiners.Count(r => r.Kind == k), EntityKind.Injector => _injectors.Count, EntityKind.GridStation => Station == null ? 0 : 1, EntityKind.GridTower => _towers.Count, EntityKind.Freight => _yards.Count, _ => _works.Count(m => m.Kind == k) });
    /// <summary>Windräder und Batterien kosten kein Geld, sondern ein fertiges Stück.</summary>
    internal static long PriceOf(EntityKind k, int n) => WorksSpec.Of(k) is { } s ? Scaled(s.Price, s.Growth, n, s.Calm) : k switch
    {
        _ when NeedsPiece(k) => 0,
        _ when OilRules.PriceOf(k) is var (price, growth, calm) => Scaled(price, growth, n, calm),
        EntityKind.WellPump => n == 0 ? 0 : Scaled(WaterRules.WellPrice, WaterRules.WellGrowth, n - 1, WaterRules.Calm), // die erste jeder Region ist umsonst, damit niemand ohne Wasser dasteht
        EntityKind.ShorePump => Scaled(WaterRules.ShorePrice, WaterRules.ShoreGrowth, n, WaterRules.Calm),
        EntityKind.Booster => Scaled(WaterRules.BoosterPrice, WaterRules.BoosterGrowth, n, WaterRules.Calm),
        EntityKind.Inverter => Scaled(SunRules.InverterPrice, SunRules.InverterGrowth, n, SunRules.InverterCalm),
        EntityKind.SandStore => Scaled(SandRules.Price, SandRules.Growth, n, SandRules.Calm),
        EntityKind.SunTower => Scaled(TowerRules.Price, TowerRules.Growth, n, TowerRules.Calm),
        EntityKind.Miner => Scaled(Prices.Mine, Prices.MineGrowth, n, Prices.MineCalm),
        EntityKind.Mill => Scaled(Prices.Mill, Prices.MillGrowth, n, Prices.MillCalm),
        EntityKind.Plant2 => Scaled(Prices.Plant2, Prices.Plant2Growth, n, Prices.Plant2Calm),
        EntityKind.Lab => Scaled(Prices.Lab, Prices.LabGrowth, n, Prices.LabCalm),
        EntityKind.GridStation => ExportRules.StationPrice,
        EntityKind.GridTower => ExportRules.TowerPrice,
        EntityKind.Freight => Scaled(FreightRules.Price, FreightRules.Growth, n, FreightRules.Calm),
        _ => Scaled(Prices.Plant, Prices.PlantGrowth, n, Prices.PlantCalm),
    };
    public static int CoalIn(Entity e) => e switch { Belt or Splitter or Crossing => ItemsOn(e).Count(i => i.Type is ItemType.Coal or ItemType.Dust or ItemType.Coke), Miner m => m.Ore == ItemType.Coal ? m.Output : 0, Plant p => p.Coal + p.Dust, Mill m => m.Input + m.Output, Works m => m.StockOf(ItemType.Coal), Refiner r => r.Coke, _ => 0 };

    public const int TicksPerSecond = 20;
    public const int MaxUpgradeLevel = 8;
    public const int UpgradeCount = 4;

    public readonly int Width, Height, Seed;
    /// <summary>Ecke des freien Platzes (3 x 3 Felder), neben dem die Figur anfängt.</summary>
    public readonly int StartX, StartY;
    readonly List<City> _cities = new();
    public IReadOnlyList<City> Cities => _cities;
    public History History { get; private set; } = null!;
    /// <summary>Die erste und kleinste.</summary>
    public City City => _cities[0];
    public long Tick { get; private set; }
    /// <summary>Für Prüfungen.</summary>
    internal void JumpTo(long tick) { Tick = tick; WindPercent = SunArc = -1; _offered = null; _gridDirty = true; }
    /// <summary>Ein Tag dauert 20 Minuten, davon rund 6 Minuten Nacht. Das Spiel beginnt kurz nach Sonnenaufgang.</summary>
    public const int DayTicks = 20 * 60 * TicksPerSecond;
    const int FirstMorning = DayTicks / 20;
    /// <summary>Land, Kontinent und Planet.</summary>
    public Realm Realm => _realm ??= new Realm(this);
    Realm? _realm;
    /// <summary>Alle Regionen mit eigener Fabrik.</summary>
    public Regions Regions => _regions ??= new Regions(this);
    Regions? _regions;
    /// <summary>Ticks seit dem letzten Sonnenaufgang.</summary>
    public int DayTick => (int)((Tick + FirstMorning) % DayTicks);
    public long Money { get; internal set; } = StartMoney;
    /// <summary>Alles, was je eingenommen wurde.</summary>
    public long Earned { get; private set; }
    public long CoalMined { get; internal set; }

    readonly bool[] _coal;
    readonly Entity?[] _grid;
    readonly Cable?[] _cableGrid; // eigene Ebene, Kabel laufen unter Bändern durch
    readonly Pipe?[] _pipeGrid; // noch eine darunter
    readonly List<Belt> _belts = new();
    readonly List<Miner> _miners = new();
    readonly List<Plant> _plants = new();
    readonly List<Cable> _cables = new();
    readonly List<Conveyor> _order = new();
    readonly int[] _levels = new int[UpgradeCount];
    readonly long[] _income = new long[11]; // je Sekunde, in Energie mal Preis: 10 volle und die laufende
    bool _dirty = true;

    public IReadOnlyList<Belt> Belts => _belts;
    public IReadOnlyList<Miner> Miners => _miners;
    public IReadOnlyList<Plant> Plants => _plants;
    public IReadOnlyList<Cable> Cables => _cables;

    /// <summary>Kleine Wiese ohne Gelände, für die Tests und alte Spielstände.</summary>
    public World(int width, int height, int seed) : this(width, height, seed, null, null) { }

    internal World(int width, int height, int seed, MapData? map, List<City>? cities)
    {
        Width = width; Height = height; Seed = seed;
        (StartX, StartY) = map?.Start ?? (width / 2 - 1, height / 2 - 1);
        _coal = new bool[width * height];
        _ore = new ItemType[width * height];
        _grid = new Entity?[width * height];
        _cableGrid = new Cable?[width * height];
        _pipeGrid = new Pipe?[width * height];
        if (map != null)
        {
            _land = map.Cells; BiomeId = map.Biome.Id; _sites = map.Cities.ToArray();
            for (int i = 0; i < _coal.Length; i++) { _coal[i] = _land[i] == Terrain.Coal; if (!_coal[i]) _ore[i] = OreRules.ItemIn(_land[i]); }
            _cities.AddRange(cities ?? NewCities(map));
            NameCities(_cities);
            foreach (var c in _cities) Settle(c);
            if (cities == null) PlaceOres(0);
            Player.X = Player.PrevX = StartX + 1.5;
            Player.Y = Player.PrevY = StartY + 1.5;
            ApplyResearch();
            History = new History(this);
            return;
        }
        Player.X = Player.PrevX = StartX - 2.5;
        Player.Y = Player.PrevY = StartY + 1.5;

        var rng = new Random(seed);
        AddCoalPatch(rng, width / 2 - 8, height / 2 - 1, 3); // sicheres Startfeld neben der Figur
        for (int i = 0, n = width * height / 300; i < n; i++)
            AddCoalPatch(rng, rng.Next(width), rng.Next(height), rng.Next(2, 5));

        // Erst nach der Kohle setzen, damit die Karte gleich bleibt
        _cities.AddRange(cities ?? [City.Square(width * 3 / 4 - 2, height / 2 - City.Cells / 2)]);
        NameCities(_cities);
        foreach (var c in _cities) Settle(c);
        ApplyResearch();
        History = new History(this);
    }

    void AddCoalPatch(Random rng, int cx, int cy, int r)
    {
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (InBounds(x, y) && !(x >= StartX && x < StartX + 3 && y >= StartY && y < StartY + 3) && d <= r * r - rng.Next(0, r + 1))
                    _coal[y * Width + x] = true;
            }
    }

    /// <summary>Kohle für Prüfungen.</summary>
    internal void PutCoal(int x, int y, int size) { for (int i = 0; i < size * size; i++) { int at = (y + i / size) * Width + x + i % size; _coal[at] = true; if (_land != null) _land[at] = Terrain.Coal; } }

    // ---- Abfragen ----

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public bool HasCoal(int x, int y) => InBounds(x, y) && _coal[y * Width + x];
    public bool CanMine(int x, int y) => HasCoal(x, y) && At(x, y) == null;
    public Entity? At(int x, int y) => InBounds(x, y) ? _grid[y * Width + x] : null;
    public Cable? CableAt(int x, int y) => InBounds(x, y) ? _cableGrid[y * Width + x] : null;
    public Pipe? PipeAt(int x, int y) => InBounds(x, y) ? _pipeGrid[y * Width + x] : null;
    /// <summary>Was oben liegt: Gebäude oder Band, sonst das Kabel, sonst das Rohr.</summary>
    public Entity? Top(int x, int y) => At(x, y) ?? CableAt(x, y) ?? (Entity?)PipeAt(x, y);
    /// <summary>In welcher Ebene etwas liegt: 0 oben, 1 Kabel, 2 Rohre.</summary>
    internal static int LayerOf(EntityKind k) => k switch { EntityKind.Cable => 1, EntityKind.Pipe => 2, _ => 0 };
    /// <summary>Was in der Ebene dieser Art hier liegt.</summary>
    public Entity? EntityOn(EntityKind k, int x, int y) => LayerOf(k) switch { 1 => CableAt(x, y), 2 => PipeAt(x, y), _ => At(x, y) };

    public static int SizeOf(EntityKind k) => k switch
    {
        EntityKind.Belt or EntityKind.Cable or EntityKind.Pole or EntityKind.Pipe or EntityKind.Splitter or EntityKind.Crossing => 1,
        EntityKind.Miner or EntityKind.Mill or EntityKind.Turbine or EntityKind.GridTower or EntityKind.Mirror or EntityKind.Pump or EntityKind.Tank or EntityKind.Injector or EntityKind.WellPump or EntityKind.ShorePump or EntityKind.Booster => 2,
        EntityKind.Plant2 or EntityKind.SunTower or EntityKind.Coker => 4,
        EntityKind.GridStation or EntityKind.Freight => 5,
        EntityKind.City => City.Cells, // nur die alte quadratische, sonst gilt der Grundriss
        _ => WorksSpec.Of(k)?.Size ?? 3,
    };
    /// <summary>Hat es eine Vorderseite, oder sieht es von allen Seiten gleich aus?</summary>
    public static bool Turns(EntityKind k) => k is not (EntityKind.Cable or EntityKind.Pole or EntityKind.Lab or EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.Battery or EntityKind.GridTower or EntityKind.Module or EntityKind.CrystalModule or EntityKind.Inverter or EntityKind.SandStore or EntityKind.Mirror or EntityKind.SunTower or EntityKind.Pipe or EntityKind.Tank or EntityKind.City);
    /// <summary>Gibt es vorn etwas über eine Rutsche aus?</summary>
    public static bool HasChute(EntityKind k) => k is EntityKind.Miner or EntityKind.Mill or EntityKind.Coker || WorksSpec.Of(k) is { HasChute: true };

    public static (int x, int y) OutputCell(int x, int y, int size, Dir dir) => dir switch
    {
        Dir.East => (x + size, y + size - 1),
        Dir.West => (x - 1, y + size - 1),
        Dir.South => (x, y + size),
        _ => (x, y - 1),
    };

    /// <summary>Hochgerechnet aus den letzten 10 vollen Sekunden, die angefangene zählt noch nicht mit.</summary>
    /// <summary>So viel bringt diese Leistung in einer Minute.</summary>
    public static long IncomeAt(int kw, int dollarsPerMwh = PowerRules.BasePrice) => (long)kw * dollarsPerMwh * TicksPerSecond * 60 / RevenuePerDollar;
    public long IncomePerMinute => (long)Math.Round((_income.Sum() - _income[IncomeSlot]) * 6.0 / RevenuePerDollar);
    long IncomeSlot => Tick / TicksPerSecond % _income.Length;

    // ---- Preise und Upgrades ----

    /// <summary>Preis des nächsten Gebäudes. Maschinen werden mit jeder weiteren teurer.</summary>
    public long CostOf(EntityKind k) => k switch
    {
        EntityKind.Belt => Prices.Belt,
        EntityKind.Cable => Prices.Cable,
        EntityKind.Pole => Prices.Pole,
        EntityKind.Pipe => Prices.Pipe,
        EntityKind.Splitter => JunctionRules.SplitterPrice,
        EntityKind.Crossing => JunctionRules.CrossingPrice,
        EntityKind.City => 0,
        _ => PriceOf(k, Owned(k)),
    };

    /// <param name="calm">Ab so vielen Stück wird jedes weitere nur noch um denselben Betrag teurer, sonst bezahlt später niemand eine große Fabrik</param>
    static long Scaled(double basis, double growth, int n, int calm = int.MaxValue) =>
        (long)Math.Round(basis * Math.Pow(growth, Math.Min(n, calm)) * (1 + Math.Max(0L, (long)n - calm) * (growth - 1)));

    public int LevelOf(Upgrade u) => _levels[(int)u];

    /// <summary>Preis der nächsten Stufe oder -1, wenn die höchste Stufe erreicht ist.</summary>
    public long CostOf(Upgrade u) => LevelOf(u) >= MaxUpgradeLevel ? -1 : CostOf(u, LevelOf(u));
    internal static long CostOf(Upgrade u, int level) => Scaled(u switch
    {
        Upgrade.MinerSpeed => Prices.MinerSpeed,
        Upgrade.BeltSpeed => Prices.BeltSpeed,
        Upgrade.PlantPower => Prices.PlantPower,
        _ => Prices.CableCapacity,
    }, Prices.UpgradeGrowth, level);

    internal const long StartMoney = 120;
    /// <summary>Bisher ausgegeben. Aus dem Stand gerechnet, damit es auch für ältere Spielstände stimmt.</summary>
    public long SpentOnUpgrades { get { long sum = 0; for (int u = 0; u < UpgradeCount; u++) for (int l = 0; l < _levels[u]; l++) sum += CostOf((Upgrade)u, l); return sum; } }
    public long SpentOnHelpers => CrewRules.Helpers.Take(HelperLevel).Sum(h => h.Cost);
    /// <summary>Gebäude samt Planungen. Was der Abriss zurückgibt, ist schon abgezogen.</summary>
    public long SpentOnBuildings => StartMoney + Earned + Realm.Balance + Regions.Earned - Money - SpentOnUpgrades - SpentOnHelpers - Fines;

    /// <summary>Ein Upgrade taucht erst auf, wenn es in Reichweite kommt. So bleibt der Anfang übersichtlich.</summary>
    public bool IsVisible(Upgrade u) => LevelOf(u) > 0 || Earned * 2 >= CostOf(u);
    public bool HelperVisible => HelperLevel > 0 || Earned * 2 >= CrewRules.Helpers[0].Cost;

    public int MinerSpeedPercent => (100 + 25 * LevelOf(Upgrade.MinerSpeed)) * (Knows(Tech.Blasting) ? ResearchRules.MinePercent : 100) / 100;
    public int BeltSpeed => 12 + 3 * LevelOf(Upgrade.BeltSpeed); // Einheiten pro Tick
    public const int PlantBaseKw = 10_000;
    /// <summary>Kraftwerk 1.</summary>
    public int PlantMaxKw => MaxKwOf(EntityKind.Plant);
    public int CableMaxKw => CableMaxKwAt(LevelOf(Upgrade.CableCapacity));
    /// <summary>Oben steigt sie schneller: An die größten Städte passen nur 18 Leitungen, und sie wollen abends samt Reserve fast 4 GW.</summary>
    static readonly int[] CableKw = [20_000, 30_000, 40_000, 50_000, 60_000, 85_000, 120_000, 170_000, 250_000];
    public int CableMaxKwAt(int level) => CableKw[level];

    /// <summary>
    /// Reicht das Geld für ein Upgrade oder einen Gehilfen? Solange kein Kraftwerk steht, bleibt der Preis für
    /// eines übrig. Alles andere gibt es beim Abriss zurück, so kann man sich nie festfahren.
    /// </summary>
    public bool CanAfford(long cost) => cost >= 0 && cost + PlantReserve <= Money;
    long PlantReserve => _plants.Count + _planned[(int)EntityKind.Plant] + _planned[(int)EntityKind.Plant2] > 0 ? 0 : CostOf(EntityKind.Plant);

    /// <summary>Ältere Spielstände können ohne Kraftwerk und ohne Geld sein, dort half der Kohleverkauf.</summary>
    void HelpIfStuck()
    {
        if (PlantReserve == 0) return;
        long worth = Money + _belts.Count * CostOf(EntityKind.Belt) + _cables.Count * CostOf(EntityKind.Cable) + _pipes.Count * CostOf(EntityKind.Pipe) + _poles.Count * CostOf(EntityKind.Pole) + _splitters.Count * CostOf(EntityKind.Splitter) + _crossings.Count * CostOf(EntityKind.Crossing);
        foreach (var o in _orders) if (o.Type == OrderType.Build && !o.Unpaid && o.Kind is EntityKind.Belt or EntityKind.Splitter or EntityKind.Crossing or EntityKind.Cable or EntityKind.Pole or EntityKind.Pipe or EntityKind.Plant or EntityKind.Plant2) worth += CostOf(o.Kind);
        for (int i = 0; i < _miners.Count + _planned[(int)EntityKind.Miner]; i++) worth += PriceOf(EntityKind.Miner, i);
        for (int i = 0; i < Owned(EntityKind.Mill); i++) worth += PriceOf(EntityKind.Mill, i);
        for (int i = 0; i < Owned(EntityKind.Lab); i++) worth += PriceOf(EntityKind.Lab, i);
        foreach (var s in WorksSpec.All.Select(s => s.Kind).Concat([EntityKind.Freight, EntityKind.Inverter, EntityKind.SandStore, EntityKind.SunTower]).Concat(OilRules.Machines).Concat(WaterRules.Machines)) for (int i = 0; i < Owned(s); i++) worth += PriceOf(s, i);
        worth += Owned(EntityKind.GridStation) * ExportRules.StationPrice + Owned(EntityKind.GridTower) * ExportRules.TowerPrice;
        Money += Math.Max(0, PlantReserve - worth);
    }

    // ---- Kohle pro Sekunde, für die Anzeige ----

    public double MinerRate(int coalCells) => (double)coalCells * MinerSpeedPercent * TicksPerSecond / Miner.ProgressNeeded;
    /// <summary>Fortschritt je Tick.</summary>
    public int MinerStep(Miner m) => m.Cells * MinerSpeedPercent * m.Power / 100;
    public double PlantMaxRate => MaxRateOf(EntityKind.Plant, ItemType.Coal);
    public double BeltMaxRate => (double)BeltSpeed * TicksPerSecond / Belt.Spacing;
    /// <summary>So viel fördert die Mine wirklich. Staut es sich davor, ist es weniger als möglich.</summary>
    public double RateOf(Miner m) => Math.Min(MinerRate(m.Cells), m.Meter.PerSecond(Tick) ?? (m.Working ? MinerRate(m.Cells) : 0));
    /// <summary>So viel verbrennt das Kraftwerk für den Strom, den es gerade liefert.</summary>
    public double RateOf(Plant p) => (double)(p.LoadKw + p.SurplusKw) * TicksPerSecond / EnergyOf(p.Kind, p.Fuel);
    public double RateOf(Belt b) => Math.Min(BeltMaxRate, b.Meter.PerSecond(Tick) ?? 0);

    /// <summary>Kohlefelder unter einer Mine an dieser Stelle.</summary>
    public int CoalUnder(int x, int y)
    {
        int coal = 0;
        for (int i = 0; i < 4; i++) if (HasCoal(x + i % 2, y + i / 2)) coal++;
        return coal;
    }

    // ---- Befehle des Spielers ----

    public bool TryBuy(Upgrade u)
    {
        long cost = CostOf(u);
        if (!CanAfford(cost)) return false;
        Money -= cost;
        _levels[(int)u]++;
        foreach (var b in _burners) Scale(b);
        _dirty = _waterDirty = true; // Kabelgrenzen ändern sich, und wer mehr leistet, trinkt mehr
        return true;
    }

    public bool CanPlace(EntityKind k, int x, int y) => Fits(k, x, y) && Money >= CostOf(k) && (!NeedsPiece(k) || PiecesOf(k) > 0);

    /// <summary>Ist der Platz geeignet? Das Geld spielt hier keine Rolle.</summary>
    public bool Fits(EntityKind k, int x, int y)
    {
        if (k == EntityKind.City || StateOf(k) != BuildState.Free || k == EntityKind.GridStation && Owned(k) > 0) return false;
        int size = SizeOf(k);
        for (int cy = y; cy < y + size; cy++)
            for (int cx = x; cx < x + size; cx++)
            {
                if (!InBounds(cx, cy) || !GroundFits(k, cx, cy)) return false;
                bool free = k switch
                {
                    EntityKind.Cable => (At(cx, cy) is not { } e || OverCables(e.Kind)) && CableAt(cx, cy) == null,
                    EntityKind.CrystalModule when At(cx, cy) is SunModule { Kind: EntityKind.Module } old && old.X == x && old.Y == y => true, // tauscht das alte an Ort und Stelle aus
                    EntityKind.Pipe => (At(cx, cy) is not { } e || OverCables(e.Kind)) && PipeAt(cx, cy) == null,
                    _ when IsJunction(k) => At(cx, cy) is null or Belt, // kommt an die Stelle des Bandes
                    _ when OverCables(k) => At(cx, cy) == null,
                    _ => At(cx, cy) == null && CableAt(cx, cy) == null && PipeAt(cx, cy) == null,
                };
                if (!free) return false;
            }
        return k == EntityKind.ShorePump ? WaterUnder(x, y) is > 0 and < 4 : k == EntityKind.Miner ? OreUnder(x, y).Cells > 0 : !OilRules.NeedsField(k) || OilUnder(x, y).Cells > 0;
    }

    public bool TryPlace(EntityKind k, int x, int y, Dir dir)
    {
        if (IsBelting(k) && At(x, y) is { } same && same.Kind == k) { SetDir(same, dir); return true; }
        if (!CanPlace(k, x, y) || Clash(k, x, y, dir) != null) return false;
        Money -= CostOf(k);
        if (NeedsPiece(k)) TakePiece(k);
        if (k == EntityKind.CrystalModule && At(x, y) is SunModule replaced) Remove(replaced);
        var e = Create(k, x, y, dir);
        if (IsJunction(k) && At(x, y) is Belt under)
        {
            (e as Splitter)?.TakeOver(under); (e as Crossing)?.TakeOver(under);
            _belts.Remove(under); Money += CostOf(EntityKind.Belt);
        }
        Add(e);
        return true;
    }

    Entity Create(EntityKind k, int x, int y, Dir dir)
    {
        switch (k)
        {
            case EntityKind.Belt: return new Belt(x, y, dir);
            case EntityKind.Splitter: return new Splitter(x, y, dir);
            case EntityKind.Crossing: return new Crossing(x, y, dir);
            case EntityKind.Plant or EntityKind.Plant2: return new Plant(x, y, dir, k, Wet);
            case EntityKind.Mill: return new Mill(x, y, dir);
            case EntityKind.WellPump or EntityKind.ShorePump: return new WaterPump(x, y, dir, k);
            case EntityKind.Booster: return new Booster(x, y, dir);
            case EntityKind.Cable: return new Cable(x, y);
            case EntityKind.Pole: return new Pole(x, y);
            case EntityKind.Lab: return new Lab(x, y);
            case EntityKind.Miner: { var (ore, cells) = OreUnder(x, y); return new Miner(x, y, dir, cells, ore); }
            case EntityKind.Turbine or EntityKind.Turbine2: return new Turbine(x, y, k);
            case EntityKind.Battery: return new Battery(x, y);
            case EntityKind.Module or EntityKind.CrystalModule: return new SunModule(x, y, k);
            case EntityKind.Inverter: return new Inverter(x, y);
            case EntityKind.SandStore: return new SandStore(x, y);
            case EntityKind.Mirror: return new Mirror(x, y);
            case EntityKind.SunTower: return new SunTower(x, y);
            case EntityKind.Pipe: return new Pipe(x, y, dir);
            case EntityKind.Tank: return new OilTank(x, y);
            case EntityKind.Pump: { var (field, cells) = OilUnder(x, y); return new Pump(x, y, dir, field, cells); }
            case EntityKind.OilPlant or EntityKind.MotorHall: return new Burner(x, y, dir, k);
            case EntityKind.Column or EntityKind.Coker: return new Refiner(x, y, dir, k);
            case EntityKind.Injector: return new Injector(x, y, dir, OilUnder(x, y).Field);
            case EntityKind.GridStation: return new GridStation(x, y, dir);
            case EntityKind.GridTower: return new GridTower(x, y);
            case EntityKind.Freight: return new FreightYard(x, y, dir);
            case var _ when WorksSpec.Of(k) != null: return new Works(k, x, y, dir);
            default: throw new ArgumentException($"{k} kann man nicht bauen");
        }
    }

    void Add(Entity e)
    {
        switch (e)
        {
            case Cable c: _cables.Add(c); _cableGrid[c.Y * Width + c.X] = c; _dirty = true; return;
            case Pipe p: _pipes.Add(p); _pipeGrid[p.Y * Width + p.X] = p; RebuildPipes(); return;
            case Belt b: _belts.Add(b); break;
            case Splitter s: _splitters.Add(s); break;
            case Crossing c: _crossings.Add(c); break;
            case Miner m: _miners.Add(m); break;
            case Mill m: _mills.Add(m); break;
            case WaterPump p: _waterPumps.Add(p); break;
            case Booster b: _boosters.Add(b); break;
            case Plant p: _plants.Add(p); NoteStage(); break;
            case Pole p: _poles.Add(p); break;
            case Lab l: _labs.Add(l); break;
            case Works m: _works.Add(m); break;
            case Turbine t: _turbines.Add(t); break;
            case Battery b: _batteries.Add(b); ListStores(); break;
            case SunModule m: _modules.Add(m); break;
            case Inverter i: _inverters.Add(i); break;
            case SandStore s: _sandStores.Add(s); Scale(s); ListStores(); break;
            case Mirror m: _mirrors.Add(m); break;
            case SunTower t: _sunTowers.Add(t); break;
            case OilTank t: _tanks.Add(t); break;
            case Pump p: _pumps.Add(p); break;
            case Burner b: Scale(b); _burners.Add(b); break;
            case Refiner r: _refiners.Add(r); break;
            case Injector i: _injectors.Add(i); break;
            case GridStation g: Station = g; break;
            case GridTower t: _towers.Add(t); break;
            case FreightYard f: AddYard(f); break;
        }
        Occupy(e, e);
        if (IsPiped(e.Kind)) RebuildPipes();
        _sunDirty |= e.Kind != EntityKind.Pole && !IsBelting(e.Kind);
        _dirty = true;
    }

    void SetDir(Entity e, Dir dir)
    {
        if (e.Dir == dir) return;
        _dirty = true;
        if (e is Splitter s) { s.SetDir(dir); return; }
        if (e is Crossing c) { c.SetDir(dir); return; }
        var b = (Belt)e;
        b.Dir = dir;
        // Items, die jetzt aus der neuen Laufrichtung kämen, von hinten einlaufen lassen
        for (int i = 0; i < b.Count; i++)
            if (b.Slots[i].From == dir) b.Slots[i].From = dir.Opposite();
    }

    public static bool CanRemove(Entity? e) => e != null && e.Kind != EntityKind.City;

    /// <summary>Reißt ab, was oben liegt, und erstattet den vollen Preis. Kohle darin geht verloren.</summary>
    public bool Remove(int x, int y) => Remove(Top(x, y));

    bool Remove(Entity? e)
    {
        if (e == null || !CanRemove(e)) return false;
        Note(new Refund(e.X, e.Y, e.Size, RefundOf(e.Kind), CoalIn(e)));
        switch (e)
        {
            case Cable c: _cables.Remove(c); _cableGrid[c.Y * Width + c.X] = null; break;
            case Belt b: _belts.Remove(b); break;
            case Splitter s: _splitters.Remove(s); break;
            case Crossing c: _crossings.Remove(c); break;
            case Miner m: _miners.Remove(m); break;
            case Mill m: _mills.Remove(m); break;
            case WaterPump p: _waterPumps.Remove(p); break;
            case Booster b: _boosters.Remove(b); break;
            case Plant p: _plants.Remove(p); break;
            case Pole p: _poles.Remove(p); break;
            case Lab l: _labs.Remove(l); break;
            case Works m: // was schon auf dem Hof liegt, behält man
                _works.Remove(m);
                for (int i = 0; i < m.Yard.Length; i++) if (m.Spec.Recipes[i].Builds is { } big) GivePieces(big, m.Yard[i]);
                break;
            case Turbine t: _turbines.Remove(t); GivePieces(t.Kind, 1); break;
            case Battery b: _batteries.Remove(b); ListStores(); GivePieces(b.Kind, 1); break;
            case SunModule m: _modules.Remove(m); GivePieces(m.Kind, 1); break;
            case Inverter i: _inverters.Remove(i); break;
            case SandStore s: _sandStores.Remove(s); ListStores(); break;
            case Mirror m: _mirrors.Remove(m); GivePieces(m.Kind, 1); break;
            case SunTower t: _sunTowers.Remove(t); break;
            case Pipe p: _pipes.Remove(p); _pipeGrid[p.Y * Width + p.X] = null; break;
            case OilTank t: _tanks.Remove(t); break;
            case Pump p: _pumps.Remove(p); break;
            case Burner b: _burners.Remove(b); break;
            case Refiner r: _refiners.Remove(r); Spilled += r.CokeGrams; break;
            case Injector i: _injectors.Remove(i); break;
            case GridStation: Station = null; break;
            case GridTower t: _towers.Remove(t); break;
            case FreightYard f: RemoveYard(f); break;
        }
        if (LayerOf(e.Kind) == 0) Occupy(e, null);
        if (IsPiped(e.Kind)) RebuildPipes();
        Money += CostOf(e.Kind);
        _sunDirty |= e is not (Pole or Cable or Pipe) && !IsBelting(e.Kind);
        _dirty = true;
        return true;
    }

    void Occupy(Entity e, Entity? value)
    {
        for (int cy = e.Y; cy < e.Y + e.Size; cy++)
            for (int cx = e.X; cx < e.X + e.Size; cx++)
                _grid[cy * Width + cx] = value;
    }

    internal void Credit(long value)
    {
        Money += value;
        Earned += value;
    }

    // ---- Ablauf ----

    public void Step()
    {
        if (Successor != null) throw new InvalidOperationException("Diese Region ruht, es gilt World.Successor");
        if (_dirty) Rebuild();
        Tick++;
        if (Tick % TicksPerSecond == 0) _income[IncomeSlot] = 0;
        int speed = BeltSpeed;
        foreach (var b in _order) b.Step(this, speed);
        StepPower();
        DrinkWater();
        StepWater();
        StepContracts();
        StepExport();
        StepResearch();
        foreach (var m in _miners) m.Step(this);
        foreach (var m in _mills) m.Step(this);
        foreach (var m in _works) m.Step(this);
        StepOil();
        PumpWater();
        StepFreight();
        StepCrew();
        if (Tick % TicksPerSecond != 0) return;
        if (!BlueprintsFree) NoteBlueprints();
        if (!LabsFree) NoteLabs();
        if (SuppliedKw < DemandKw) ShortSeconds++;
        Regions.Step();
        Realm.Step();
        FreshOffers();
        History.Record(this);
    }

    /// <summary>Verbindungen neu bestimmen und Bänder so ordnen, dass das vorderste zuerst läuft.</summary>
    void Rebuild()
    {
        _dirty = false;
        Aim();
        OrderBelts();
        RebuildGrid();
        FindCoalWays();
    }

    /// <summary>Wer gibt wem etwas?</summary>
    void Aim()
    {
        AlignCrossings();
        AimSplitters();
        foreach (var b in _belts.Concat(_crossings.SelectMany(c => new[] { c.Over, c.Under })))
        {
            b.Target = Ahead(b.X + b.Dir.Dx(), b.Y + b.Dir.Dy(), b.Dir);
            b.Visited = false;
        }
        foreach (var s in _splitters) s.Visited = false;
        foreach (var m in _miners.Concat<Entity>(_mills).Concat(_works.Where(m => m.Spec.HasChute)).Concat(_refiners))
        {
            var (ox, oy) = OutputCell(m.X, m.Y, m.Size, m.Dir);
            m.Target = Ahead(ox, oy, m.Dir);
        }
    }
}
