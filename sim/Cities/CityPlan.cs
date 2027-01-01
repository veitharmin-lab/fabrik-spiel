namespace Fabrik.Sim;

// Was eine Stadt will. Kennt weder Karte noch Gelände: Beides kommt aus demselben Seed, aber aus getrennten
// Zufallsströmen. Neue Zahlen hier verändern also nie eine Karte, und eine neue Karte nie die Städte.
// Einheiten: kW und MW, MWh, 1 Stück Kohle = 1 kg, Entfernungen in Feldern (Meter je Feld legt das Spiel fest).
// Nur ganze Zahlen, damit jeder Rechner dasselbe Ergebnis bekommt.

/// <summary>Art einer Stadt. Besteht nur aus Werten, eine neue ist ein weiterer Eintrag in CityTypes.</summary>
/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="Wish">Was sie Besonderes will, ein kurzer Satz für den Spieler</param>
public sealed record CityType(string Id, string Name, string Wish)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Wish { get => T(field); init; } = Wish;
    /// <summary>Bezahlung im Vergleich zum Festpreis.</summary>
    public int PricePercent { get; init; } = 100;
    /// <summary>Bedarf am Abend und in der Nacht, 100 = wie am Tag.</summary>
    public int EveningPercent { get; init; } = 100;
    public int NightPercent { get; init; } = 100;
    /// <summary>Zusätzlich zum Strom: Gramm Kohle pro Sekunde je MW Bedarf, geliefert per Band.</summary>
    public int CoalGramsPerMw { get; init; }
    /// <summary>So viele Felder um die Stadt darf kein Kraftwerk mit Schornstein stehen, also keins mit Kohle oder Öl.</summary>
    public int CleanAirRadius { get; init; }
    /// <summary>So viel Strom muss über den Bedarf hinaus bereitstehen, damit sie wächst.</summary>
    public int ReservePercent { get; init; }
    /// <summary>So viele Level mehr oder weniger als andere Städte ihrer Größe.</summary>
    public int ExtraLevels { get; init; }
}

public static class CityTypes
{
    /// <summary>Immer die erste Stadt, ohne Sonderwunsch.</summary>
    public static readonly CityType Small = new("kleinstadt", "Kleinstadt", "Will nur Strom") { EveningPercent = 110 };

    /// <summary>Hieraus lost der Seed ab der zweiten Stadt. Erst wenn alle dran waren, wiederholt sich eine Art. Neue hinten anhängen.</summary>
    public static readonly IReadOnlyList<CityType> Drawn =
    [
        new("wohnstadt", "Wohnstadt", "Braucht abends viel mehr Strom") { EveningPercent = 150, NightPercent = 50, PricePercent = 110 },
        new("industriestadt", "Industriestadt", "Will auch Kohle für ihre Öfen") { CoalGramsPerMw = 35, PricePercent = 120 },
        new("kurort", "Kurort", "Duldet kein Kraftwerk mit Schornstein in der Nähe") { ExtraLevels = -1, CleanAirRadius = 35, PricePercent = 150 },
        new("rechenstadt", "Rechenstadt", "Wächst nur mit Strom in Reserve") { ExtraLevels = 1, ReservePercent = 25, PricePercent = 130 },
    ];

    public static CityType? Find(string id) => id == Small.Id ? Small : Drawn.FirstOrDefault(t => t.Id == id);
}

/// <summary>Grenzen, in denen der Seed würfeln darf. So bleibt jede Karte fair.</summary>
/// <param name="GoalMw">Bei so viel Strom ist die Stadt fertig, in Schritten von 5 MW</param>
/// <param name="Minutes">So lange wächst sie mindestens, wenn immer genug Strom da ist</param>
/// <param name="StartPercent">So viel vom Ziel braucht sie schon am Anfang</param>
public sealed record CityStage((int Min, int Max) GoalMw, (int Min, int Max) Minutes, int StartPercent);

/// <summary>Fertige Werte einer Stadt.</summary>
/// <param name="Stage">1 = erste Stadt</param>
/// <param name="DollarsPerMwh">Preis für eine Megawattstunde</param>
public sealed record CityPlan(int Stage, CityType Type, int StartKw, int GoalKw, int MinutesToGoal, int DollarsPerMwh)
{
    /// <summary>Kohle in Gramm pro Sekunde, die sie am Ziel zusätzlich zum Strom bekommt.</summary>
    public int CoalGramsPerSecondAtGoal => GoalKw / 1000 * Type.CoalGramsPerMw;
}

public static class CityPlans
{
    /// <summary>Erhöhen, sobald derselbe Seed andere Stadtwerte ergibt.</summary>
    public const int Version = 3;
    public const int BaseDollarsPerMwh = 360; // wie der Festpreis im Spiel: 1 MW bringt 6 $ pro Minute
    public const int PriceSpreadPercent = 10;

    /// <summary>Stadt 1 ist auf jeder Karte gleich, damit der Einstieg immer gleich leicht ist.</summary>
    public static readonly IReadOnlyList<CityStage> Stages =
    [
        new((100, 100), (40, 40), 3),
        new((150, 200), (35, 50), 6),
        new((260, 350), (45, 65), 6),
        new((400, 550), (55, 80), 6),
    ];
    /// <summary>Ab Stadt 5 wächst das Ziel je Stadt um so viel Prozent, vom Ziel der vierten Stadt aus. Die Dauer bleibt wie bei Stufe 4.</summary>
    public const int GrowthAfterLastStage = 25;
    /// <summary>Damit die Reihe nicht zu glatt wird, weicht jedes dieser Ziele um bis zu so viel Prozent ab.</summary>
    public const int GoalSpreadPercent = 5;

    public static List<CityPlan> Roll(int seed, int count) => Enumerable.Range(1, count).Select(stage => Of(seed, stage)).ToList();

    /// <summary>Hängt nur an Seed und Stufe. Weitere Städte ändern die vorherigen nicht.</summary>
    public static CityPlan Of(int seed, int stage)
    {
        var rng = Stream(seed, stage);
        var s = Stages[Math.Min(stage, Stages.Count) - 1];
        long goal = rng.Int(s.GoalMw.Min / 5, s.GoalMw.Max / 5) * 5;
        if (stage > Stages.Count)
        {
            goal = Of(seed, Stages.Count).GoalKw / 1000;
            for (int i = Stages.Count; i < stage; i++) goal = Math.Min(goal * (100 + GrowthAfterLastStage) / 100, 1_000_000);
            goal = goal * (100 + rng.Int(-GoalSpreadPercent, GoalSpreadPercent)) / 100 / 5 * 5;
        }
        int minutes = rng.Int(s.Minutes.Min, s.Minutes.Max);
        var type = TypeOf(seed, stage);
        int spread = stage == 1 ? 0 : rng.Int(-PriceSpreadPercent, PriceSpreadPercent);
        int price = BaseDollarsPerMwh * type.PricePercent * (100 + spread) / 10_000 / 10 * 10; // glatte Zehner
        return new CityPlan(stage, type, (int)Math.Max(goal * s.StartPercent / 100, 1) * 1000, (int)goal * 1000, minutes, price);
    }

    static CityType TypeOf(int seed, int stage)
    {
        if (stage == 1) return CityTypes.Small;
        int n = CityTypes.Drawn.Count;
        var order = Order(seed, (stage - 2) / n);
        return CityTypes.Drawn[order[(stage - 2) % n]];
    }

    /// <summary>Reihenfolge der Arten in einer Runde. Nie zweimal dieselbe hintereinander, auch nicht von Runde zu Runde.</summary>
    static int[] Order(int seed, int round)
    {
        int n = CityTypes.Drawn.Count;
        var order = Enumerable.Range(0, n).ToArray(); // je Runde einmal mischen
        var rng = Stream(seed, -1 - round);
        for (int i = n - 1; i > 0; i--) { int j = rng.Int(0, i); (order[i], order[j]) = (order[j], order[i]); }
        if (round > 0 && order[0] == Order(seed, round - 1)[^1]) (order[0], order[1]) = (order[1], order[0]);
        return order;
    }

    /// <summary>Eigener Zufallsstrom, getrennt von dem der Karte.</summary>
    static Rng Stream(int seed, int part) => new(Rng.Mix(Rng.Mix((uint)seed ^ 0x5354414454UL << 24) + (ulong)(uint)part));
}
