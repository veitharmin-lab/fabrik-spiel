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
    readonly Regions _all;
    internal IdleRegion(Regions.IdleData d, Regions all) => (_d, _all, RestMoney, RestStudy) = (d, all, d.RestMoney, d.RestStudy);

    public int Place => _d.Place;
    public string BiomeId => _d.Biome;
    public int Cities => _d.Cities;
    public int Built => _d.Built;
    /// <summary>Ihre Abschlussaufgabe ist geschafft.</summary>
    public bool Done => _d.Done;
    /// <summary>So viel verdient sie am Tag, in $. Was sie ans Land liefert, zahlt das Land.</summary>
    public long DayMoney => Regions.WithLand(_d.DayMoney, _d.DaySurplus, _d.DayRoom, _d.DaySent, LandKw);
    public long IncomePerMinute => DayMoney * World.TicksPerSecond * 60 / World.DayTicks;
    /// <summary>So viel nimmt das Land gerade von ihr.</summary>
    internal int LandKw => _all.LandKwAt(Place);
    internal long CoalToCities => _d.Coal;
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
    internal long CoalElsewhere => _idle.Sum(r => r.CoalToCities) + _coalGone;
    long _coalGone; // Kohle an Städte in Regionen, die man wieder ganz aufgegeben hat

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

    /// <param name="steady">auf Dauer möglich, in kW. Das gilt weiter, wenn man weggeht</param>
    /// <param name="now">gerade jetzt möglich</param>
    internal void SetOffer(int steady, int now)
    {
        _offer += (steady - _offer) / (_offer == 0 ? 1 : 60); // etwa eine Minute geglättet, damit zählt, was sie wirklich halten kann
        PutOffer(now / 1000);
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

    const int MinuteTicks = World.TicksPerSecond * 60, Minutes = World.DayTicks / MinuteTicks;
    /// <summary>Je Minute des Tages, was sie zuletzt um diese Zeit brachte. Wer nur abends vorbeischaut, macht daraus keinen ganzen Tag voll Abend.</summary>
    readonly Share?[] _day = new Share?[Minutes];
    int _second;                    // so viele Sekunden der laufenden Minute war man da
    long _money, _surplus, _study;  // Stand am Anfang der laufenden Minute
    long _sent;                     // was in dieser Minute ans Land ging, in kW mal Tick
    long _offer;                    // geglättetes Angebot in kW
    static readonly int Classes = Enum.GetValues<PowerClass>().Length;
    /// <summary>Genauso je Minute, woraus ihr Strom kam, in kW mal Sekunde je PowerClass. Null, wenn sie noch nicht gemessen ist.</summary>
    readonly long[]?[] _made = new long[Minutes][];
    readonly long[] _madeNow = new long[Classes];

    /// <param name="Surplus">Davon Verkauf an das große Netz</param>
    /// <param name="Sent">ans Land geliefert, in kW mal Tick. Das zahlt das Land selbst</param>
    /// <param name="Room">so viel mehr könnte das große Netz höchstens noch abkaufen. Steht erst fest, wenn man geht</param>
    readonly record struct Share(long Money, long Surplus, long Study, long Sent, long Room = 0)
    {
        public Share Times(long a, long b) => new(Money * a / b, Surplus * a / b, Study * a / b, Sent * a / b);
    }

    /// <summary>
    /// Was das Land jetzt mehr nimmt als am gemessenen Tag, fehlt beim Verkauf an das große Netz, und was es weniger nimmt, kommt dort dazu.
    /// Der übrige Strom ist damit immer genau einmal bezahlt.
    /// </summary>
    /// <param name="room">so viel könnte das große Netz ihr höchstens noch dazu abkaufen, in $</param>
    internal static long WithLand(long money, long surplus, long room, long sent, int landKw) => money - Math.Clamp(((long)landKw * World.DayTicks - sent) * PowerRules.SurplusPrice / World.RevenuePerDollar, -room, surplus);

    long MoneyNow => _w.Earned - _w.LevelBonus - _w.Fines;
    Share Since => new(MoneyNow - _money, _w.SurplusIncome - _surplus, _w.StudyMade - _study, _sent);
    void StartMinute() { (_second, _money, _surplus, _study, _sent) = (0, MoneyNow, _w.SurplusIncome, _w.StudyMade, 0); Array.Clear(_madeNow); }

    void Note()
    {
        _second++;
        if (_w.FinaleDone) _sent += (long)_w.ExportKw * World.TicksPerSecond;
        _w.AddMix(_madeNow);
        if (_w.DayTick % MinuteTicks != 0) return;
        int at = (_w.DayTick / MinuteTicks + Minutes - 1) % Minutes;
        if (_second >= 30) (_day[at], _made[at]) = (Since.Times(60, _second), _madeNow.Select(kw => kw * 60 / _second).ToArray()); // angebrochene Minuten zählen erst ab der Hälfte
        StartMinute();
    }

    /// <summary>Hochgerechnet auf einen Tag, wenn sie noch keinen ganzen gelaufen ist.</summary>
    Share DayMean()
    {
        long money = 0, surplus = 0, study = 0, sent = 0; int n = 0;
        foreach (var d in _day) if (d is { } m) { money += m.Money; surplus += m.Surplus; study += m.Study; sent += m.Sent; n++; }
        return n > 0 ? new Share(money, surplus, study, sent).Times(Minutes, n) : _second > 0 ? Since.Times(Minutes * 60, _second) : default;
    }

    /// <summary>Woraus diese Region am letzten Tag ihren Strom gemacht hat, je PowerClass. Mittags wäre es sonst nur Sonne und nachts nur Kohle.</summary>
    internal long[] DayMix()
    {
        var sum = (long[])_madeNow.Clone();
        foreach (var m in _made) if (m != null) for (int c = 0; c < sum.Length; c++) sum[c] += m[c];
        return sum;
    }

    /// <summary>Was sie allein weiter bringt: der Schnitt, aber höchstens das, was jetzt noch dasteht.</summary>
    /// <param name="offerKw">so viel gibt sie von jetzt an höchstens ab</param>
    Share DayAlone(int offerKw)
    {
        var mean = DayMean(); var most = _w.DayLimit();
        long surplus = Math.Clamp(mean.Surplus, 0, most.Surplus);
        return new(Math.Clamp(mean.Money - mean.Surplus, 0, most.Cities) + surplus, surplus, Math.Clamp(mean.Study, 0, most.Study), Math.Clamp(mean.Sent, 0, (long)offerKw * World.DayTicks), most.Surplus - surplus);
    }
    /// <summary>So viel nimmt das Land von diesem Ort gerade.</summary>
    internal int LandKwAt(int place) => Country is { } b && place < b.Places.Count ? Math.Min(b.Places[place].TakenMw, b.Places[place].OfferMw) * 1000 : 0;

    /// <summary>Einmal je Sekunde, vor den Ebenen darüber.</summary>
    internal void Step()
    {
        Note();
        Claim();
        if (Here is { IsHome: false, Own: true } here && !here.Built) here.Size = SizeNow();
        foreach (var r in _idle)
        {
            r.RestMoney += r.DayMoney; r.RestStudy += r.DayStudy;
            long money = r.RestMoney / (Minutes * 60), study = r.RestStudy / (Minutes * 60), before = _w.StudyMade;
            r.RestMoney -= money * Minutes * 60; r.RestStudy -= study * Minutes * 60;
            _w.Money += money; Earned += money;
            _w.AddResearch(study, r.Probes);
            _study += _w.StudyMade - before; // das hat nicht diese Region erforscht
        }
    }

    /// <summary>Umsehen kostet nichts und ändert nichts. Erst wenn hier etwas von dir steht, versorgst du die Region selbst.</summary>
    void Claim()
    {
        if (Here is { Own: false } here && _w.HasBuildings) Country!.TakeOver(here);
    }

    /// <summary>So groß ist sie auf der Landkarte: der gebaute Anteil aller Städte, die schon Strom von dir bekamen. Ganz voll ist sie erst mit der Abschlussaufgabe.</summary>
    int SizeNow()
    {
        long built = 0, all = 0;
        foreach (var c in _w.Cities) { if (c.Revenue > 0) built += (long)c.GoalKw * c.Steps / c.MaxSteps; all += c.GoalKw; }
        return _w.FinaleDone ? Place.Full : (int)Math.Min(Place.Full - 1, built * Place.Full / all);
    }

    /// <summary>So viel bringt diese Region ungefähr weiter, wenn man weggeht, in $ pro Minute.</summary>
    public long IncomeIfLeft
    {
        get
        {
            var day = _w.Settled ? DayAlone(OfferKw) : DayMean();
            return WithLand(day.Money, day.Surplus, day.Room, day.Sent, Math.Min(LandKwAt(Active), OfferKw)) / Minutes;
        }
    }
    /// <summary>Was sie von jetzt an auf Dauer ans Land abgibt.</summary>
    int OfferKw => (int)Math.Min(_offer, _w.ExportOfferKw);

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
        SaveGame.Data land, now = _w.ToData(true); World next;
        try
        {
            land = idle != null ? Unpack(idle.Packed) : Found(PlanOf(place)!).ToData(true);
            next = World.FromData(Merge(land, now));
        }
        catch (Exception e) when (idle != null && e is not OutOfMemoryException) { return null; } // was hier alles kaputt sein kann, weiß man vorher nicht

        // Erst jetzt kann nichts mehr schiefgehen
        var old = _w;
        _home ??= new(old.Seed, old.BiomeId, HomeGoalMw, old.Difficulty);
        old.Settle(); // vielleicht wurde eben noch umgebaut
        old.BreakFinale();
        old.Realm.Depot.Limit(Active, old.MakesPerMinute());
        Claim();
        int offer = OfferKw;
        PutOffer(offer / 1000);
        if (Here is { IsHome: false, Own: true } here) here.Size = SizeNow();
        var day = DayAlone(offer); int landKw = LandKwAt(place);
        var probes = new int[Enum.GetValues<Probe>().Length];
        foreach (var c in old.Cities) probes[(int)ResearchTree.ProbeOf(c.Type)] += old.ProbeSpeed(c);
        if (idle != null) _idle.Remove(idle);
        if (Active > 0 && old.Untouched) // dort war man nur zu Besuch
        {
            _coalGone += old.CoalToCitiesHere;
            Country!.Release(Here!, _w.Realm.Rivals.SizeBefore(Here!));
        }
        else _idle.Add(new(new(Active, old.BiomeId, old.Cities.Count, old.Cities.Count(c => c.Built), old.FinaleDone, day.Money, day.Study, probes, 0, 0,
            Pack(now with { History = old.History.Save(cities: true), Blueprints = null, Realm = null, Rivals = null, Freight = now.Freight?.OfRegion(), Regions = SaveOwn() }),
            day.Surplus, old.CoalToCitiesHere, day.Sent, day.Room), this));
        _idle.Sort((a, b) => a.Place.CompareTo(b.Place));

        next.History.Follow(old.History);
        old.MoveTo(next);
        _w = next; Active = place; _ready = null;
        LoadOwn(land.Regions);
        StartMinute();
        if (idle != null) next.CatchUp(old.Tick - land.Tick, landKw);
        next.Realm.Judge(); // ein Ort gehört jetzt vielleicht wieder zur Landkarte
        return next;
    }

    World Found(RegionPlan plan)
    {
        var made = _ready is { } r && r.Place == plan.Place ? r.World : plan.Build();
        made.Wet = _w.Wet; // dieselben Regeln wie dort, wo man herkommt
        return made;
    }

    /// <summary>
    /// Setzt zusammen, was der Region gehört (land) und was der Firma gehört (firm). Ein neues Feld im Spielstand kommt von selbst aus der Region.
    /// Zählt es für die ganze Firma, gehört es hier dazu.
    /// </summary>
    internal static SaveGame.Data Merge(SaveGame.Data land, SaveGame.Data firm) => Later(land, firm.Tick - land.Tick) with
    {
        Tick = firm.Tick, Money = firm.Money, Earned = firm.Earned, Revenue = firm.Revenue, Levels = firm.Levels, Income = null,
        CoalMined = firm.CoalMined, CoalBurned = firm.CoalBurned, CoalMilled = firm.CoalMilled, DustBurned = firm.DustBurned, EnergySold = firm.EnergySold, ShortSeconds = firm.ShortSeconds,
        ContractRevenue = firm.ContractRevenue, ContractBonus = firm.ContractBonus, Fines = firm.Fines, SurplusRevenue = firm.SurplusRevenue, LevelBonus = firm.LevelBonus,
        Player = firm.Player with { X = land.Player.X, Y = land.Player.Y },
        HelperLevel = firm.HelperLevel, Helpers = firm.Helpers.Select(_ => new[] { land.Player.X, land.Player.Y, -1 }).ToArray(), Post = null,
        SecondStageSeen = firm.SecondStageSeen, Bar = firm.Bar,
        BlueprintsFree = firm.BlueprintsFree, Blueprints = firm.Blueprints, Placed = Math.Max(land.Placed, firm.Placed),
        Research = firm.Research with { Labs = land.Research.Labs, Rate = [] },
        Parts = firm.Parts with { Works = land.Parts.Works, Turbines = land.Parts.Turbines, Batteries = land.Parts.Batteries },
        Freight = land.Freight?.OfRegion(), // das Lager hängt an Realm
        Sight = land.Sight with { Rule = firm.Sight.Rule },
        Realm = null, Rivals = null, // ziehen als Ganzes mit um, siehe World.MoveTo
    };

    /// <summary>Messwerte wie „0,5 je Sekunde“ merken sich Zeitpunkte. Die Zeit, in der niemand da war, zählt nicht mit.</summary>
    internal static SaveGame.Data Later(SaveGame.Data land, long ticks)
    {
        long[]? Move(long[]? marks) => marks?.Select(t => t + ticks).ToArray();
        return land with
        {
            Belts = land.Belts.Select(b => b with { Rate = Move(b.Rate) }).ToArray(), Miners = land.Miners.Select(m => m with { Rate = Move(m.Rate) }).ToArray(),
            Mills = land.Mills.Select(m => m with { Rate = Move(m.Rate) }).ToArray(), Cities = land.Cities.Select(c => c with { Rate = Move(c.Rate) }).ToArray(),
            Parts = land.Parts with { Works = land.Parts.Works.Select(m => m with { Rate = Move(m.Rate) }).ToArray() },
            Junctions = land.Junctions == null ? null : new(land.Junctions.Splitters.Select(s => s with { Rates = s.Rates.Select(Move).ToArray() }).ToArray(), land.Junctions.Crossings.Select(c => c with { Rates = c.Rates.Select(Move).ToArray() }).ToArray()),
        };
    }

    // ---- Spielstand ----

    /// <param name="Export">Umspannwerk und Fernleitung der Region, in der man gerade ist</param>
    /// <param name="Now">laufende Sekunde, Stand von Geld und Forschung am Anfang der Minute, geglättetes Angebot, Stand vom Verkauf an das große Netz, ans Land geliefert, Strom je Art</param>
    /// <param name="DayMinutes">je gemessener Minute des Tages: welche, Geld, davon Verkauf an das große Netz, Forschung, ans Land geliefert, Strom je Art</param>
    /// <param name="CoalGone">siehe _coalGone</param>
    internal sealed record Data(int Active, IdleData[] Idle, World.ExportData? Export, long[] Now, HomeData? Home, long Earned, long[][] DayMinutes, long CoalGone);
    internal sealed record IdleData(int Place, string Biome, int Cities, int Built, bool Done, long DayMoney, long DayStudy, int[] Probes, long RestMoney, long RestStudy, string Packed, long DaySurplus, long Coal, long DaySent, long DayRoom);
    internal sealed record HomeData(int Seed, string Biome, int GoalMw, Difficulty Difficulty);

    /// <summary>Nur was zu dieser einen Region gehört.</summary>
    Data SaveOwn() => new(Active, [], _w.SaveExport(), [_second, _money, _study, _offer, _surplus, _sent, .. _madeNow], null, 0,
        Enumerable.Range(0, Minutes).Where(i => _day[i] != null).Select(i => (long[])[i, _day[i]!.Value.Money, _day[i]!.Value.Surplus, _day[i]!.Value.Study, _day[i]!.Value.Sent, .. _made[i] ?? []]).ToArray(), 0);
    void LoadOwn(Data d)
    {
        Array.Clear(_day); Array.Clear(_made); _offer = 0;
        foreach (var m in d.DayMinutes) (_day[m[0]], _made[m[0]]) = (new(m[1], m[2], m[3], m[4]), m.Length == 5 + Classes ? m[5..] : null); // ohne Strom je Art: diese Minute noch nicht neu gemessen
        (_second, _money, _study, _offer, _surplus, _sent) = ((int)d.Now[0], d.Now[1], d.Now[2], d.Now[3], d.Now[4], d.Now[5]);
        d.Now[6..].CopyTo(_madeNow, 0);
    }

    /// <param name="land">Ohne: nur ein Prüfwert statt der gepackten Karten</param>
    internal Data Save(bool land) => SaveOwn() with
    {
        Idle = _idle.Select(r => r.Save(land)).ToArray(), Home = _home, Earned = Earned, CoalGone = _coalGone,
    };

    internal void Load(Data d)
    {
        LoadOwn(d);
        (Active, _home, Earned, _coalGone) = (d.Active, d.Home, d.Earned, d.CoalGone);
        _w.LoadExport(d.Export);
        foreach (var r in d.Idle) _idle.Add(new(r, this));
    }

    static string Pack(SaveGame.Data d)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Optimal, true)) JsonSerializer.Serialize(zip, d);
        return Convert.ToBase64String(packed.ToArray());
    }

    /// <summary>Eine gepackte Region zum Prüfen. Null, wenn sie beschädigt ist: Das verhindert nur die Reise dorthin, alles andere läuft weiter.</summary>
    internal static SaveGame.Data? Opened(string text)
    {
        try { return Unpack(text); }
        catch (Exception e) when (e is FormatException or InvalidDataException or JsonException or IOException) { return null; }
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
        if (Exam != ExamState.Passed) Exam = ExamState.Locked; // erst muss auch diese Region fertig sein, sonst wäre man in der Prüfung jeden Ort los, den man nicht versorgen kann
        Touch();
    }
    /// <summary>Dort steht nichts mehr von dir. Der Ort gehört wieder zur Landkarte wie jeder andere.</summary>
    /// <param name="size">So groß war er, bevor du gekommen bist</param>
    internal void Release(Place p, int size)
    {
        if (!p.Own) return;
        (p.Own, p.Size, p.OfferMw, p.Connected) = (false, size, 0, _lines.Exists(l => l.A == p.Cell || l.B == p.Cell));
        Touch();
    }
}
