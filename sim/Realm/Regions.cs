using System.IO.Compression;
using System.Text.Json;

namespace Fabrik.Sim;

// Mehrere Regionen mit eigener Fabrik. Nur eine rechnet, alle anderen ruhen gepackt im Spielstand. Dort wächst nichts weiter, aber sie
// verdienen, forschen und liefern jede Sekunde so viel wie an ihrem letzten Tag im Schnitt. Was der Firma gehört, reist mit: Geld,
// Upgrades, Forschung, Bots, Baupläne und fertige Stücke. Was wohin gehört, steht nur in Regions.Merge.

/// <summary>Was in einer Region wartet, bevor man hingeht. Seed, Biom und Zahl der Städte ergeben immer dieselbe Karte.</summary>
public sealed record RegionPlan(int Place, int Seed, Biome Biome, Difficulty Difficulty, int CityCount)
{
    public IReadOnlyList<CityPlan> Cities { get; } = CityPlans.Roll(Seed, CityCount);
    public int GoalMw => Cities.Sum(c => c.GoalKw / 1000);
    /// <summary>Die leere Region, wie man sie beim ersten Besuch vorfindet. Dauert etwa eine Sekunde, deshalb nebenher bauen und dann an Regions.Supply geben.</summary>
    public World Build() => World.NewRegion(MapGenerator.Generate(Seed, Biome, MapSettings.WithCities(CityCount)), Difficulty);
}

/// <summary>Eine Region, in der man gerade nicht ist.</summary>
public sealed class IdleRegion
{
    readonly Regions.IdleData _d;
    internal IdleRegion(Regions.IdleData d) => (_d, RestMoney, RestStudy) = (d, d.RestMoney, d.RestStudy);

    public int Place => _d.Place;
    public string BiomeId => _d.Biome;
    public int Cities => _d.Cities;
    public int Built => _d.Built;
    /// <summary>Ihre Abschlussaufgabe ist geschafft.</summary>
    public bool Done => _d.Done;
    /// <summary>So viel verdient sie am Tag, in $.</summary>
    public long DayMoney => _d.DayMoney;
    public long IncomePerMinute => DayMoney * World.TicksPerSecond * 60 / World.DayTicks;
    internal long DayStudy => _d.DayStudy;
    internal int[] Probes => _d.Probes;
    internal string Packed => _d.Packed;
    internal long RestMoney, RestStudy;

    string? _mark;
    /// <param name="land">Ohne: statt der gepackten Karte nur ein kurzer Prüfwert</param>
    internal Regions.IdleData Save(bool land) => _d with { RestMoney = RestMoney, RestStudy = RestStudy, Packed = land ? _d.Packed : _mark ??= World.Hash(_d.Packed).ToString("x") };
}

public sealed class Regions(World world)
{
    World _w = world;
    readonly List<IdleRegion> _idle = new();
    /// <summary>Alle, in denen man gerade nicht ist, nach Nummer.</summary>
    public IReadOnlyList<IdleRegion> Idle => _idle;
    /// <summary>In dieser Region ist man gerade, als Nummer des Orts auf der Landkarte. 0 = hier fing alles an.</summary>
    public int Active { get; private set; }
    /// <summary>Alles, was ruhende Regionen verdient haben.</summary>
    public long Earned { get; private set; }
    /// <summary>So viel bringen sie alle zusammen, in $ pro Minute.</summary>
    public long IncomePerMinute => _idle.Sum(r => r.IncomePerMinute);

    // ---- Heimat: danach richten sich alle Karten darüber ----

    HomeData? _home; // solange man nie weg war, steht alles in der Welt selbst
    public int HomeSeed => _home?.Seed ?? _w.Seed;
    public string HomeBiomeId => _home?.Biome ?? _w.BiomeId;
    /// <summary>Bedarf der fertigen Heimatregion in MW.</summary>
    public int HomeGoalMw => _home?.GoalMw ?? _w.Cities.Sum(c => c.GoalKw / 1000);
    Difficulty HomeDifficulty => _home?.Difficulty ?? _w.Difficulty;

    // ---- Landkarte ----

    Board? Country => _w.Realm[Layer.Country];
    Place? Here => Country is { } b && Active < b.Places.Count ? b.Places[Active] : null;
    internal int TakenMw => Here?.TakenMw ?? 0;

    internal void SetOffer(int mw)
    {
        _offer += (mw * 1000L - _offer) / (_offer == 0 ? 1 : 60); // etwa eine Minute geglättet, damit zählt, was sie wirklich halten kann
        PutOffer(mw);
    }
    void PutOffer(int mw)
    {
        if (Active == 0) _w.Realm.FactoryMw = mw;
        else if (Here is { } p) p.OfferMw = mw;
    }

    /// <summary>Die Abschlussaufgabe ist geschafft.</summary>
    internal void Finish()
    {
        if (Active == 0) _w.Realm.RegionDone = true;
        else if (Here is { } p) p.Size = Place.Full;
    }

    // ---- Was die Region am Tag bringt ----

    const int Minutes = World.DayTicks / World.TicksPerSecond / 60;
    readonly List<(long Money, long Study)> _day = new(); // die letzten Minuten, die älteste zuerst
    int _second;
    long _money, _study; // Stand am Anfang der laufenden Minute
    long _offer;         // geglättetes Angebot in kW

    long MoneyNow => _w.Earned - _w.LevelBonus - _w.Fines;

    void Note()
    {
        if (++_second < 60) return;
        _second = 0;
        _day.Add((MoneyNow - _money, _w.StudyMade - _study));
        if (_day.Count > Minutes) _day.RemoveAt(0);
        (_money, _study) = (MoneyNow, _w.StudyMade);
    }

    /// <summary>Hochgerechnet auf einen Tag, wenn sie noch keinen ganzen gelaufen ist.</summary>
    (long Money, long Study) DayMean()
    {
        if (_day.Count == 0) return _second == 0 ? (0, 0) : (Math.Max(0, (MoneyNow - _money) * Minutes * 60 / _second), (_w.StudyMade - _study) * Minutes * 60 / _second);
        long money = 0, study = 0;
        foreach (var (m, s) in _day) { money += m; study += s; }
        return (Math.Max(0, money * Minutes / _day.Count), study * Minutes / _day.Count);
    }

    /// <summary>Einmal je Sekunde, vor den Ebenen darüber.</summary>
    internal void Step()
    {
        Note();
        if (Here is { IsHome: false } here && !here.Built) here.Size = SizeNow();
        foreach (var r in _idle)
        {
            r.RestMoney += r.DayMoney; r.RestStudy += r.DayStudy;
            long money = r.RestMoney / (Minutes * 60), study = r.RestStudy / (Minutes * 60);
            r.RestMoney -= money * Minutes * 60; r.RestStudy -= study * Minutes * 60;
            _w.Money += money; Earned += money;
            _w.AddResearch(study, r.Probes);
        }
    }

    /// <summary>So groß ist sie auf der Landkarte: der gebaute Anteil aller Städte. Ganz voll ist sie erst mit der Abschlussaufgabe.</summary>
    int SizeNow()
    {
        long built = 0, all = 0;
        foreach (var c in _w.Cities) { built += (long)c.GoalKw * c.Steps / c.MaxSteps; all += c.GoalKw; }
        return _w.FinaleDone ? Place.Full : (int)Math.Min(Place.Full - 1, built * Place.Full / all);
    }

    /// <summary>So viel bringt diese Region ungefähr weiter, wenn man weggeht, in $ pro Minute.</summary>
    public long IncomeIfLeft => DayMean().Money / Minutes;

    // ---- Reisen ----

    /// <summary>Eine ruhende Region zum Ansehen, etwa für ihre Karte. Sie hängt an nichts und darf nebenher entstehen. Null, wenn dort keine ruht.</summary>
    public World? Look(int place) => _idle.Find(r => r.Place == place) is { } idle ? World.FromData(Unpack(idle.Packed)) : null;

    /// <summary>Was an diesem Ort wartet. Für Orte, an denen schon eine Fabrik steht, gilt die Welt selbst.</summary>
    public RegionPlan? PlanOf(int place)
    {
        if (place <= 0 || _w.Realm.MapOf(Layer.Country) is not { } map || place >= map.Places.Count) return null;
        var site = map.Places[place];
        int seed = (int)(Rng.Mix(Rng.Mix((uint)HomeSeed ^ 0x524547494F4E0000UL) + (ulong)place) % 1_000_000_000);
        // So viele Städte, dass sie zusammen etwa so viel brauchen, wie auf der Landkarte steht
        int cities = Enumerable.Range(MapSettings.MinRegionCities, MapSettings.MaxRegionCities - MapSettings.MinRegionCities + 1)
            .MinBy(n => Math.Abs(CityPlans.Roll(seed, n).Sum(c => c.GoalKw / 1000) - site.GoalMw));
        return new RegionPlan(place, seed, Climates.BiomeOf(site.Climate), HomeDifficulty, cities);
    }

    (int Place, World World)? _ready;
    /// <summary>Region, die nebenher schon fertig wurde. Ändert nichts am Ergebnis, nur die Wartezeit. Sie darf noch keinen Schritt gerechnet haben.</summary>
    public void Supply(RegionPlan plan, World empty)
    {
        if (empty.Tick == 0 && empty.Seed == plan.Seed && empty.BiomeId == plan.Biome.Id && empty.Cities.Count == plan.CityCount) _ready = (plan.Place, empty);
    }

    /// <summary>Steht diese Region schon fertig bereit?</summary>
    public bool HasReady(int place) => _ready is { } r && r.Place == place;

    public bool IsIdle(int place) => _idle.Exists(r => r.Place == place);

    /// <summary>
    /// Darf man hier eine neue Region selbst aufbauen? Nur wo weder eine Leitung noch ein Bauplan liegt, sonst gehört sie schon zur Landkarte. In der Prüfung
    /// auch nicht, sonst wäre man dort jeden Ort los, den man nicht versorgen kann.
    /// </summary>
    public bool CanFound(int place) => Country is { Exam: not (ExamState.Coming or ExamState.Running) } b && place > 0 && place < b.Places.Count && b.Places[place] is { Own: false, Copy: 0 } p && !p.Connected
        && !b.Lines.Any(l => l.A == p.Cell || l.B == p.Cell);
    public bool CanTravel(int place) => place != Active && (IsIdle(place) || CanFound(place));

    /// <summary>Packt diese Region ein und gibt die Welt der anderen zurück. Von da an gilt nur noch die neue. Null, wenn es nicht geht.</summary>
    internal World? Travel(int place)
    {
        if (!CanTravel(place)) return null;
        var idle = _idle.Find(r => r.Place == place);
        SaveGame.Data land;
        try { land = idle != null ? Unpack(idle.Packed) : Found(PlanOf(place)!).ToData(true); }
        catch (Exception e) when (e is InvalidDataException or JsonException or FormatException) { return null; }
        var now = _w.ToData(true);
        var next = World.FromData(Merge(land, now));

        // Erst jetzt kann nichts mehr schiefgehen
        var old = _w;
        _home ??= new(old.Seed, old.BiomeId, HomeGoalMw, old.Difficulty);
        PutOffer((int)(_offer / 1000));
        if (Here is { IsHome: false } here) here.Size = SizeNow();
        var (money, study) = DayMean();
        var probes = new int[Enum.GetValues<Probe>().Length];
        foreach (var c in old.Cities) probes[(int)ResearchTree.ProbeOf(c.Type)] += old.ProbeSpeed(c);
        if (idle != null) _idle.Remove(idle);
        _idle.Add(new(new(Active, old.BiomeId, old.Cities.Count, old.Cities.Count(c => c.Built), old.FinaleDone, money, study, probes, 0, 0,
            Pack(now with { History = old.History.Save(cities: true), Blueprints = null, Realm = null, Rivals = null, Freight = now.Freight?.OfRegion(), Regions = SaveOwn() }))));
        _idle.Sort((a, b) => a.Place.CompareTo(b.Place));

        next.History.Follow(old.History);
        old.MoveTo(next);
        _w = next; Active = place; _ready = null;
        LoadOwn(land.Regions);
        (_second, _money, _study) = (0, MoneyNow, next.StudyMade);
        if (idle == null) Country!.TakeOver(Here!);
        return next;
    }

    World Found(RegionPlan plan) => _ready is { } r && r.Place == plan.Place ? r.World : plan.Build();

    /// <summary>
    /// Setzt zusammen, was der Region gehört (land) und was der Firma gehört (firm). Ein neues Feld im Spielstand kommt von selbst aus der Region.
    /// Zählt es für die ganze Firma, gehört es hier dazu.
    /// </summary>
    internal static SaveGame.Data Merge(SaveGame.Data land, SaveGame.Data firm) => land with
    {
        Tick = firm.Tick, Money = firm.Money, Earned = firm.Earned, Revenue = firm.Revenue, Levels = firm.Levels, Income = null,
        CoalMined = firm.CoalMined, CoalBurned = firm.CoalBurned, CoalMilled = firm.CoalMilled, DustBurned = firm.DustBurned, EnergySold = firm.EnergySold, ShortSeconds = firm.ShortSeconds,
        ContractRevenue = firm.ContractRevenue, ContractBonus = firm.ContractBonus, Fines = firm.Fines, SurplusRevenue = firm.SurplusRevenue, LevelBonus = firm.LevelBonus,
        Player = firm.Player with { X = land.Player.X, Y = land.Player.Y },
        HelperLevel = firm.HelperLevel, Helpers = firm.Helpers.Select(_ => new[] { land.Player.X, land.Player.Y, -1 }).ToArray(), Post = null,
        SecondStageSeen = firm.SecondStageSeen, Bar = firm.Bar,
        BlueprintsFree = firm.BlueprintsFree, Blueprints = firm.Blueprints, Placed = Math.Max(land.Placed, firm.Placed),
        Research = firm.Research! with { Labs = land.Research?.Labs ?? [], Rate = [] },
        Parts = firm.Parts! with { Works = land.Parts?.Works ?? [], Turbines = land.Parts?.Turbines ?? [], Batteries = land.Parts?.Batteries ?? [] },
        Freight = land.Freight?.OfRegion(), // das Lager hängt an Realm
        Realm = null, Rivals = null, // ziehen als Ganzes mit um, siehe World.MoveTo
    };

    // ---- Spielstand ----

    /// <param name="Export">Umspannwerk und Fernleitung der Region, in der man gerade ist</param>
    /// <param name="Day">Geld und Forschung der letzten Minuten, abwechselnd</param>
    /// <param name="Now">laufende Sekunde, Stand von Geld und Forschung am Anfang der Minute, geglättetes Angebot</param>
    internal sealed record Data(int Active, IdleData[] Idle, World.ExportData? Export, long[] Day, long[] Now, HomeData? Home = null, long Earned = 0);
    internal sealed record IdleData(int Place, string Biome, int Cities, int Built, bool Done, long DayMoney, long DayStudy, int[] Probes, long RestMoney, long RestStudy, string Packed);
    internal sealed record HomeData(int Seed, string Biome, int GoalMw, Difficulty Difficulty);

    /// <summary>Nur was zu dieser einen Region gehört.</summary>
    Data SaveOwn() => new(Active, [], _w.SaveExport(), _day.SelectMany(d => new[] { d.Money, d.Study }).ToArray(), [_second, _money, _study, _offer]);
    void LoadOwn(Data? d)
    {
        _day.Clear(); (_second, _money, _study, _offer) = (0, 0, 0, 0);
        if (d == null) { (_money, _study) = (MoneyNow, _w.StudyMade); return; } // aus einem älteren Spielstand: ab jetzt zählen
        for (int i = 0; i + 1 < d.Day.Length; i += 2) _day.Add((d.Day[i], d.Day[i + 1]));
        (_second, _money, _study, _offer) = ((int)d.Now[0], d.Now[1], d.Now[2], d.Now[3]);
    }

    /// <param name="land">Ohne: nur ein Prüfwert statt der gepackten Karten</param>
    internal Data Save(bool land) => SaveOwn() with
    {
        Idle = _idle.Select(r => r.Save(land)).ToArray(), Home = _home, Earned = Earned,
    };

    internal void Load(Data? d)
    {
        LoadOwn(d);
        if (d == null) return;
        (Active, _home, Earned) = (d.Active, d.Home, d.Earned);
        _w.LoadExport(d.Export);
        foreach (var r in d.Idle) _idle.Add(new(r));
    }

    static string Pack(SaveGame.Data d)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Optimal, true)) JsonSerializer.Serialize(zip, d);
        return Convert.ToBase64String(packed.ToArray());
    }

    static SaveGame.Data Unpack(string text)
    {
        using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<SaveGame.Data>(zip) ?? throw new InvalidDataException("leere Region");
    }
}

public sealed partial class World
{
    /// <summary>Nach einer Reise gilt nur noch diese Welt. Wer Befehle gibt, macht dort weiter.</summary>
    public World? Successor { get; private set; }

    bool TryTravel(int place) => (Successor = Regions.Travel(place)) != null;

    internal void MoveTo(World next)
    {
        next._realm = Realm; next._regions = Regions;
        Realm.MoveTo(next);
        next.Log = Log;
    }

    /// <summary>Alles, was je geforscht wurde, in kW mal Tick.</summary>
    internal long StudyMade => _studied + _spent;

    /// <summary>Was ruhende Regionen in dieser Sekunde beisteuern.</summary>
    internal void AddResearch(long study, int[] probes)
    {
        if (!LabsFree) return;
        if (ResearchLeft) _studied += study;
        for (int p = 0; p < probes.Length; p++) if (probes[p] > 0) AddProbes(p, (long)probes[p] * TicksPerSecond, (long)ProbeRoom((Probe)p) * ResearchRules.ProbeTicks);
    }
    void AddProbes(int kind, long ticks, long room) { if (_probeTicks[kind] < room) _probeTicks[kind] = Math.Min(room, _probeTicks[kind] + ticks); }

    /// <summary>Neue Welt auf einer fertigen Karte, mit dieser Schwierigkeit.</summary>
    internal static World NewRegion(MapData map, Difficulty difficulty) => new(map) { Difficulty = difficulty };
}

public sealed partial class Board
{
    /// <summary>Hier entsteht eine eigene Fabrik, ab jetzt kümmert sich die Landkarte nicht mehr um diesen Ort.</summary>
    internal void TakeOver(Place p)
    {
        (p.Own, p.Size, p.OfferMw) = (true, 0, 0);
        Touch();
    }
}
