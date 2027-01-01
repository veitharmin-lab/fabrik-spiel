namespace Fabrik.Sim;

// Labor und Forschung. Ein Labor macht aus viel Strom Forschungspunkte, Städte liefern dazu Proben, je Art eine Sorte.
// Der Baum ist eine Tabelle: Eine neue Stufe ist eine weitere Zeile in ResearchTree, ihre Wirkung hängt an Knows(...).

/// <summary>Alle Stellschrauben der Forschung.</summary>
public static class ResearchRules
{
    public const int FromCity = 2;           // ab so vielen Städten am Netz gibt es das Labor
    public const int LabKw = 10_000;         // so viel wie ein ganzes Kraftwerk 1
    /// <summary>Ein Forschungspunkt kostet 1 MW für eine Minute. Verkauft brächte dieser Strom 6 $.</summary>
    public const long EnergyPerPoint = 1_000L * 60 * World.TicksPerSecond;
    public const int ProbeTicks = 2 * 60 * World.TicksPerSecond; // so lange braucht eine versorgte Stadt für eine Probe
    public const int DealFactor = 2;         // mit einem Vertrag ohne Ausfall geht es so viel schneller
    public const int StepsAhead = 2;         // für so viele Stufen eines Zweigs passen Proben ins Lager
    /// <summary>Preis je Stufe eines Zweigs. Die erste braucht keine Proben, sonst käme niemand hinein.</summary>
    public static readonly (int Points, int Probes)[] Costs = [(150, 0), (1_500, 30), (10_000, 90), (30_000, 200)];

    // Ein Kraftwerk versorgt Labore mit dem Rest erst bei fast vollem Bunker und hört auf, bevor der Stadt die Reserve fehlt
    public const int StartBelowFull = 1, StopAboveReserve = 2;

    public const int MillPercent = 150, SavingPercent = 75, BoilerPercent = 110, MinePercent = 115, CablePercent = 50, LabPercent = 150;
    public const int HelperSpeedPercent = 140, HelperReach = 2, MoreHelpers = 4;
    public const double PoleReach = 5.5, PoleLink = 12;
    public const int CleanAirPercent = 60;
}

/// <summary>Sorte der Proben.</summary>
public enum Probe : byte { Red, Green, Blue, White }

/// <summary>Richtungen im Baum. Kohle steht in der Mitte.</summary>
public enum Branch : byte { Coal, Bots, Tech, Dirty, Green, Sun, Water, Sight }

public enum Tech : byte
{
    FastMills, ThriftyMotors, HotBoilers, Steam,
    FastRotors, LongArms, BigSwarm, Depot,
    Instruments, HighVoltage, WidePoles, Nuclear,
    Blasting, Oil, Gas,
    SmokeFilters, Wind, Batteries, ElectricFurnace,
    Solar, SunTower, Crystals,
    Waterworks,
    Cameras,
    Purification,
}

/// <summary>Was man von einer Stufe sieht: die nächste ganz, die danach grau, die übernächste schwarz, weiter nichts.</summary>
public enum TechState : byte { Hidden, Dark, Next, Open, Done }

/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="Effect">Was sie bringt, ein Satz für den Spieler. Welche Gebäude und Zahlen sich ändern, zeigt das Fenster selbst</param>
/// <param name="Cost">Eigener Preis, wenn die Stufe früher gebraucht wird als in den anderen Richtungen</param>
/// <param name="Ready">Falsch, solange es im Spiel noch keine Wirkung gibt. Dann sieht man sie, kann sie aber nicht erforschen</param>
public sealed record TechInfo(Tech Tech, Branch Branch, string Id, string Name, string Effect, bool Ready = true, (int Points, int Probes)? Cost = null)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Effect { get => T(field); init; } = Effect;
    /// <summary>Wo es das schon gibt, solange es in der Region fehlt.</summary>
    public string Elsewhere { get => T(field); init; } = "";
    /// <summary>Platz im Zweig, ab 0.</summary>
    public int Step { get; internal init; }
    (int Points, int Probes) Price => Cost ?? ResearchRules.Costs[Math.Min(Step, ResearchRules.Costs.Length - 1)];
    public int Points => Price.Points;
    public int Probes => Price.Probes;
    public Probe Kind => ResearchTree.ProbeOf(Branch);
    /// <summary>Was es nirgends im Spiel gibt, steht auch nicht im Baum, nicht einmal geschwärzt.</summary>
    public bool Planned => !Ready && Elsewhere == "";
}

public static class ResearchTree
{
    /// <summary>Je Zweig in der Reihenfolge, in der man sie erforscht.</summary>
    public static readonly TechInfo[] All = Number(
    [
        new(Tech.FastMills, Branch.Coal, "muehlen", "Schnelle Mühlen", "Kohlemühlen mahlen 50 % schneller."),
        new(Tech.ThriftyMotors, Branch.Coal, "motoren", "Sparsame Motoren", "Minen und Kohlemühlen brauchen 25 % weniger Strom."),
        new(Tech.HotBoilers, Branch.Coal, "kessel", "Heißer Kessel", "Kraftwerke machen aus jedem Stück Kohle 10 % mehr Strom."),
        new(Tech.Steam, Branch.Coal, "dampf", "Dampf", "Kessel und Turbine als eigene Gebäude.", false),

        new(Tech.FastRotors, Branch.Bots, "rotoren", "Schnelle Rotoren", "Gehilfen fliegen 40 % schneller."),
        new(Tech.LongArms, Branch.Bots, "arme", "Lange Arme", "Gehilfen bauen 10 m weiter um sich herum."),
        new(Tech.BigSwarm, Branch.Bots, "schwarm", "Großer Schwarm", "Vier Gehilfen mehr."),
        new(Tech.Depot, Branch.Bots, "depot", "Eigenes Depot", "Gehilfen mit einem festen Zuhause.", false),

        new(Tech.Instruments, Branch.Tech, "messtechnik", "Messtechnik", "Labore machen aus demselben Strom 50 % mehr Forschungspunkte."),
        new(Tech.HighVoltage, Branch.Tech, "hochspannung", "Hochspannung", "Kabel verlieren nur noch halb so viel Strom."),
        new(Tech.WidePoles, Branch.Tech, "masten", "Weite Masten", "Strommasten versorgen und verbinden sich weiter."),
        new(Tech.Nuclear, Branch.Tech, "atom", "Atomkraft", "Sehr viel Strom aus sehr wenig Brennstoff.", false) { Elsewhere = "Ab dem Land kannst du Atomkraft erforschen." }, // RealmTech.Nuclear

        new(Tech.Blasting, Branch.Dirty, "sprengen", "Sprengtrupp", "Minen fördern 15 % mehr und brauchen dafür mehr Strom."),
        new(Tech.Oil, Branch.Dirty, "oel", "Öl", "Ein neuer Brennstoff aus der Tiefe."),
        new(Tech.Gas, Branch.Dirty, "erdgas", "Gas nutzen", "Gas zurück ins Ölfeld pressen und aus Schweröl mehr Diesel machen.", Cost: (9_000, 90)),

        // Wer auf Wind setzt, soll Batterien und Elektro-Ofen schon mit der vierten und fünften Stadt haben
        new(Tech.SmokeFilters, Branch.Green, "rauchfilter", "Rauchfilter", "Kurorte dulden Kraftwerke mit Schornstein näher an der Stadt."),
        new(Tech.Wind, Branch.Green, "wind", "Windrad", "Strom ganz ohne Kohle, solange der Wind weht."),
        new(Tech.Batteries, Branch.Green, "batterien", "Batterien", "Speichern Strom für die Flaute.", Cost: (4_000, 50)),
        new(Tech.ElectricFurnace, Branch.Green, "elektroofen", "Elektro-Ofen", "Stahl ohne Kohle.", Cost: (9_000, 90)),

        // Der andere grüne Weg: kostet gleich viel wie Wind, ist aber unabhängig davon
        new(Tech.Solar, Branch.Sun, "solar", "Solarmodule", "Strom aus Licht, solange die Sonne scheint.", Cost: (1_500, 30)),
        new(Tech.SunTower, Branch.Sun, "sonnenturm", "Sonnenturm", "Spiegel erhitzen Sand, bis er glüht. Er macht auch nachts Strom.", Cost: (4_000, 50)),
        new(Tech.Crystals, Branch.Sun, "kristalle", "Kristallmodule", "Module aus Silizium. Sie bringen auf demselben Platz doppelt so viel.", Cost: (9_000, 90)),

        // Neben der Kohle statt in ihrer Reihe: Wer schon am Fluss bauen will, soll dafür keine Mühlen erforschen müssen
        new(Tech.Waterworks, Branch.Water, "wasserbau", "Wasserbau", "Viel Wasser aus Fluss und See, auch über weite Wege."),

        // Vorschlag: erster Kauf mit dem ersten Labor, denn mit der zweiten Stadt werden die Wege lang. Regeln in Sight.cs
        new(Tech.Cameras, Branch.Sight, "kameras", "Kameras", "Am Stromnetz wird es hell. Dort lässt du aus der Ferne bauen."),
        new(Tech.Purification, Branch.Water, "aufbereitung", "Wasseraufbereitung", "Sauberes Wasser für Kraftwerk 3. Es holt aus Kohlenstaub am meisten Strom."),
    ]);

    static TechInfo[] Number(TechInfo[] all)
    {
        var next = new int[Enum.GetValues<Branch>().Length];
        var done = all.Select(t => t with { Step = next[(int)t.Branch]++ }).ToArray();
        for (int i = 0; i < done.Length; i++) if ((int)done[i].Tech != i) throw new InvalidOperationException($"{done[i].Id} steht an der falschen Stelle");
        return done;
    }

    public static TechInfo Of(Tech t) => All[(int)t];
    public static IEnumerable<TechInfo> In(Branch b) => All.Where(t => t.Branch == b);

    /// <summary>Kohle, Wasser und Schmutziges teilen sich die roten.</summary>
    public static Probe ProbeOf(Branch b) => b switch { Branch.Bots or Branch.Sight => Probe.White, Branch.Tech => Probe.Blue, Branch.Green or Branch.Sun => Probe.Green, _ => Probe.Red };
    /// <summary>Welche Proben eine Stadt liefert. Jede Art kommt in jeder Region vor.</summary>
    public static Probe ProbeOf(CityType type) => type.Id switch { "industriestadt" => Probe.Red, "kurort" => Probe.Green, "rechenstadt" => Probe.Blue, _ => Probe.White };
}

/// <summary>Macht aus Strom Forschungspunkte. Es hat keinen Ein- oder Ausgang, nur den Anschluss am Mast.</summary>
public sealed class Lab(int x, int y) : Entity(EntityKind.Lab, x, y, Dir.East)
{
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Welchen Strom die Labore bekommen.</summary>
public enum LabMode : byte
{
    Rest,  // was nach Fabrik, Verträgen und Städten übrig ist
    First, // gleich nach Fabrik und Verträgen, vor den Städten
    Off,
}

public sealed partial class City
{
    /// <summary>So weit weg muss ein Kraftwerk mit Schornstein stehen, in Feldern.</summary>
    public int SmokeRadius { get; internal set; }
}

public sealed partial class World
{
    static readonly int Probes = Enum.GetValues<Probe>().Length;

    readonly List<Lab> _labs = new();
    public IReadOnlyList<Lab> Labs => _labs;
    readonly bool[] _known = new bool[ResearchTree.All.Length];
    readonly long[] _probeTicks = new long[Probes];
    long _studied; // Strom in den Laboren, noch nicht ausgegeben, in kW mal Tick
    readonly long[] _study = new long[11]; // je Sekunde wie _income

    /// <summary>Ganze Forschungspunkte auf dem Konto.</summary>
    public long Points { get => _studied / ResearchRules.EnergyPerPoint; internal set => _studied = value * ResearchRules.EnergyPerPoint; }
    /// <summary>Alles, was je erforscht wurde, in Punkten.</summary>
    public long PointsMade => (_studied + _spent) / ResearchRules.EnergyPerPoint;
    long _spent;
    public double PointsPerMinute => (_study.Sum() - _study[IncomeSlot]) * 6.0 / ResearchRules.EnergyPerPoint;
    public int ProbesOf(Probe p) => (int)(_probeTicks[(int)p] / ResearchRules.ProbeTicks);
    internal void GiveProbes(Probe p, int n) => _probeTicks[(int)p] = (long)n * ResearchRules.ProbeTicks;

    public LabMode LabMode { get; private set; }
    /// <summary>Einmal freigeschaltet bleibt es dabei.</summary>
    public bool LabsFree { get; internal set; }
    /// <summary>Technik, Schmutzig und Grün zeigen sich mit der dritten Stadt, genau wie die Baupläne.
    /// Die Sonne kommt erst mit dem Rauchfilter dazu, zugleich mit dem Windrad: Sonst steht der Katalog schon voller Solar, bevor man den ersten Schritt gemacht hat.</summary>
    public bool IsVisible(Branch b) => b == Branch.Water ? Wet : b is Branch.Coal or Branch.Bots or Branch.Sight || BlueprintsFree && (b != Branch.Sun || Knows(Tech.SmokeFilters) || Knows(Tech.Solar));

    /// <summary>Bedarf aller Labore am Mast und was sie bekommen.</summary>
    public int LabNeedKw { get; private set; }
    public int LabKw { get; private set; }

    public bool Knows(Tech t) => _known[(int)t];

    public TechState StateOf(Tech tech)
    {
        var t = ResearchTree.Of(tech);
        if (Knows(tech)) return TechState.Done;
        if (!IsVisible(t.Branch) || t.Planned) return TechState.Hidden;
        int ahead = ResearchTree.In(t.Branch).Count(o => o.Step < t.Step && !Knows(o.Tech));
        return ahead switch { 0 => TechState.Open, 1 => TechState.Next, 2 => TechState.Dark, _ => TechState.Hidden };
    }

    public bool CanResearch(Tech tech) => ResearchTree.Of(tech) is var t && t.Ready && StateOf(tech) == TechState.Open && Points >= t.Points && ProbesOf(t.Kind) >= t.Probes;

    /// <summary>Gibt es noch etwas, wofür man Punkte braucht?</summary>
    public bool ResearchLeft => ResearchTree.All.Any(t => t.Ready && !Knows(t.Tech) && (Wet || t.Branch != Branch.Water));

    bool TryResearch(int tech)
    {
        if (tech < 0 || tech >= _known.Length || !CanResearch((Tech)tech)) return false;
        var t = ResearchTree.Of((Tech)tech);
        _studied -= t.Points * ResearchRules.EnergyPerPoint;
        _spent += t.Points * ResearchRules.EnergyPerPoint;
        _probeTicks[(int)t.Kind] -= (long)t.Probes * ResearchRules.ProbeTicks;
        Learn(t.Tech);
        return true;
    }

    internal void Learn(Tech t)
    {
        _known[(int)t] = true;
        if (HelperLevel > 0) HireHelpers();
        ApplyResearch();
    }

    /// <summary>Was nicht laufend nachgesehen wird, sondern an anderer Stelle steht.</summary>
    void ApplyResearch()
    {
        foreach (var c in _cities) c.SmokeRadius = CleanAirOf(c.Type);
        _dirty = true;
    }

    bool SetLabMode(int mode)
    {
        if (mode < 0 || mode > (int)LabMode.Off) return false;
        LabMode = (LabMode)mode;
        _dirty = true;
        return true;
    }

    // ---- Wirkung ----

    public double PoleReach => Knows(Tech.WidePoles) ? ResearchRules.PoleReach : PoleRules.Reach;
    public double PoleLink => Knows(Tech.WidePoles) ? ResearchRules.PoleLink : PoleRules.Link;
    int Saving => Knows(Tech.ThriftyMotors) ? ResearchRules.SavingPercent : 100;
    public int MillKw => MillRules.Kw * Saving / 100;
    /// <summary>So viel mahlt eine Mühle bei vollem Strom, in Stück pro Sekunde.</summary>
    public double MillRate => MillMaxRate * (Knows(Tech.FastMills) ? ResearchRules.MillPercent : 100) / 100;
    /// <summary>Forschungspunkte pro Minute aus einem Labor bei vollem Strom.</summary>
    public double LabPoints => ResearchRules.LabKw * 60.0 * TicksPerSecond / ResearchRules.EnergyPerPoint * LabRate / 10_000;
    /// <summary>Energie aus einem Stück Brennstoff.</summary>
    public int EnergyOf(EntityKind plant, ItemType fuel) => (int)((long)PlantSpec.Of(plant).EnergyOf(fuel) * (Knows(Tech.HotBoilers) ? ResearchRules.BoilerPercent : 100) / 100);

    // ---- Ablauf ----

    void NoteLabs() => LabsFree |= _cities.Count(c => c.Connected) >= ResearchRules.FromCity;

    /// <summary>So viel darf eine Sorte höchstens werden: genug für die nächsten Stufen des teuersten Zweigs.</summary>
    public int ProbeRoom(Probe p)
    {
        int most = 0;
        foreach (var b in Enum.GetValues<Branch>())
            if (ResearchTree.ProbeOf(b) == p)
                most = Math.Max(most, ResearchTree.In(b).Where(t => !Knows(t.Tech)).Take(ResearchRules.StepsAhead).Sum(t => t.Probes));
        return most;
    }

    /// <summary>So schnell liefert eine Stadt Proben: 0, 1 oder mit Vertrag mehr.</summary>
    public int ProbeSpeed(City c) => !LabsFree || !c.Connected || !c.FullyLit ? 0 : c.Contract is { } d && d.SuppliedKw >= d.Kw ? ResearchRules.DealFactor : 1;

    void StepResearch()
    {
        if (Tick % TicksPerSecond == 0) _study[IncomeSlot] = 0;
        GiveLevelProbes();
        if (!LabsFree) return;
        long made = (long)LabKw * LabRate / 10_000;
        _studied += made;
        _study[IncomeSlot] += made;
        if (Tick % TicksPerSecond != 0) return;
        Span<long> room = stackalloc long[Probes];
        for (int p = 0; p < Probes; p++) room[p] = (long)ProbeRoom((Probe)p) * ResearchRules.ProbeTicks;
        foreach (var c in _cities)
        {
            int p = (int)ResearchTree.ProbeOf(c.Type);
            AddProbes(p, (long)ProbeSpeed(c) * TicksPerSecond, room[p]);
        }
    }

    // ---- Strom ----

    /// <summary>Knoten, in den alle Labore zusammen ihren Strom ziehen. Er kommt nach den Masten.</summary>
    int LabNode => _joints.Length + _sources.Count + _cities.Count + 1 + _poleNets.Count;
    /// <summary>Durch diese Knoten darf bei den Laboren nichts hindurch: Fabrik und Städte behalten genau, was sie haben.</summary>
    int[] _sinks = [];

    void PowerLabs(bool[] seen)
    {
        LabKw = 0;
        if (_labs.Count == 0) return;
        if (LabNeedKw > 0 && LabMode == LabMode.Rest)
        {
            foreach (var p in _sources) p.OfferKw = p.FeedsLabs ? Math.Max(p.LoadKw, p.AvailableKw) : p.LoadKw;
            var before = LossByGroup(); var came = new int[_groups + 1]; int[] closed = [.. _sinks, ChargeNode, ExportNode];
            for (int g = 1; g <= _groups; g++) if (_groupLabs[g] > 0) came[g] = Distribute(_groupLabs[g], LabNode, closed, seen, g);
            if (came.Any(kw => kw > 0)) { CountLoss(new int[_cities.Count]); ShareLabs(came, before); return; }
        }
        ShareLabs(new int[_groups + 1], []);
    }

    int[] _labsGot = []; // je Gruppe

    /// <param name="before">Verlust ohne die Labore, je Gruppe. Heben sich Ströme im Kabel auf, kann es mit ihnen auch weniger sein</param>
    void ShareLabs(int[] came, long[] before)
    {
        _labsGot = new int[_groups + 1]; var after = LossByGroup();
        int factory = LabNode - _poleNets.Count - 1;
        for (int i = 0; i < _poleNets.Count; i++)
        {
            var net = _poleNets[i]; int g = GroupOfPoles(i);
            long flow = net.LabNeedKw == 0 ? 0 : _net[factory + 1 + i].Find(e => e.To == LabNode)!.Flow;
            net.LabKw = (int)(came[g] == 0 ? flow : flow * Math.Clamp(came[g] - (after[g] - before[g]), 0, came[g]) / came[g]);
            LabKw += net.LabKw; _labsGot[g] += net.LabKw;
        }
        foreach (var l in _labs) l.Power = l.Feeder?.Net is { LabNeedKw: > 0 } n ? (int)(100L * n.LabKw / n.LabNeedKw) : 0;
    }

    // ---- Spielstand ----

    SaveGame.ResearchData SaveResearch() => new(LabsFree, LabMode, _studied, _spent, (long[])_probeTicks.Clone(),
        ResearchTree.All.Where(t => Knows(t.Tech)).Select(t => t.Id).ToArray(), _labs.Select(l => new[] { l.X, l.Y }).ToArray(), (long[])_study.Clone(), Perks == CityPerkRules.Standard ? null : [Perks.LabsPercent, Perks.Probes]);

    void LoadResearch(SaveGame.ResearchData? d)
    {
        if (d == null) return;
        (LabsFree, LabMode, _studied, _spent) = (d.Free, d.Mode, d.Studied, d.Spent);
        for (int i = 0; i < Math.Min(Probes, d.Probes.Length); i++) _probeTicks[i] = d.Probes[i];
        foreach (var t in ResearchTree.All) _known[(int)t.Tech] = d.Known.Contains(t.Id);
        if (d.Rate.Length == _study.Length) d.Rate.CopyTo(_study, 0);
        if (d.Perks is [var labs, var probes]) Perks = new(labs, probes);
        ApplyResearch();
    }
}
