namespace Fabrik.Sim;

/// <summary>Alles, was man auf ein Brett setzen kann. Die Nummern stehen im Spielstand, Neues nur hinten anhängen.</summary>
public enum StationKind : byte
{
    Home, Copy, Hub, Institute,
    Coal, Gas, GasWell, Wind, Solar, Hydro, Geo, Waste, Nuclear,
    Oil, OilRig, Algae, Tide, Updraft, Kite, Lightning,
    Ocean, Aurora, Fusion, SpacePort, Receiver,
    Battery, Pumped, Hydrogen, HeatStore,
}

public enum StationGroup : byte { Fossil, Green, Tech, Storage, Net }

/// <summary>Wann eine Quelle drankommt. Wer nicht warten kann, zuerst, teurer Brennstoff zuletzt.</summary>
public enum Merit : byte { Constant, Weather, Cheap, Fuel, Dear, Reserve, None }

/// <summary>
/// Werte eines Werks auf der Landkarte, Stufe 1. Auf den größeren Ebenen wird alles mit Scale malgenommen.
/// </summary>
/// <param name="Mw">Höchste Leistung</param>
/// <param name="Cost">Preis in Dollar</param>
/// <param name="Run">Laufende Kosten in $/MWh, Brennstoff und Wartung</param>
/// <param name="Merit">Reihenfolge im Netz</param>
/// <param name="Tip">Woran man denken muss, ein kurzer Satz</param>
public sealed record StationSpec(StationKind Kind, string Id, string Name, StationGroup Group, int Mw, int Cost, int Run, Merit Merit, string Tip)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Tip { get => T(field); init; } = Tip;
    /// <summary>Auf diesen Ebenen gibt es das.</summary>
    public Layer[] On { get; init; } = [Layer.Country, Layer.Continent, Layer.Planet];
    public bool Clean { get; init; } = true;
    /// <summary>Speicher: so viele Sekunden volle Leistung passen hinein.</summary>
    public int StoreSeconds { get; init; }
    /// <summary>So viel Prozent vom Gespeicherten kommen wieder heraus.</summary>
    public int Efficiency { get; init; } = 90;
    /// <summary>So viele Ausbaustufen.</summary>
    public int Levels { get; init; } = 3;
    /// <summary>Näher darf kein zweites davon stehen.</summary>
    public int Apart { get; init; }
    /// <summary>Kann man es selbst hinsetzen?</summary>
    public bool Buildable { get; init; } = true;
    public bool IsStore => StoreSeconds > 0;
    public bool MakesPower => Mw > 0 && Merit != Merit.None;

    /// <summary>Leistung je Stufe im Vergleich zur ersten, in Prozent.</summary>
    public static readonly int[] LevelPercent = [0, 100, 210, 350];
    /// <summary>Preis für den Schritt auf diese Stufe, in Prozent vom ersten.</summary>
    public static readonly int[] LevelCostPercent = [0, 100, 95, 110];
    /// <summary>Zusammen bezahlt bis zu dieser Stufe.</summary>
    public static int PaidPercent(int level) { int sum = 0; for (int i = 1; i <= level; i++) sum += LevelCostPercent[i]; return sum; }
}

public static class Stations
{
    static readonly Layer[] CountryOnly = [Layer.Country], Lower = [Layer.Country, Layer.Continent], Upper = [Layer.Continent, Layer.Planet], PlanetOnly = [Layer.Planet];

    public static readonly IReadOnlyList<StationSpec> All =
    [
        new(StationKind.Home, "heimat", "Heimat", StationGroup.Net, 0, 0, 0, Merit.Fuel, "Was du zu Hause übrig hast, geht von hier hinaus.") { Buildable = false, Levels = 1 },
        new(StationKind.Copy, "bauplan", "Bauplan", StationGroup.Net, 0, 0, 80, Merit.Fuel, "Versorgt einen Ort mit gleichem Klima so, wie du es schon einmal gebaut hast.") { Clean = false, Buildable = false },
        new(StationKind.Hub, "umspannwerk", "Umspannwerk", StationGroup.Net, 0, 10_000, 0, Merit.None, "Knoten für Leitungen, wo sonst nichts steht.") { Levels = 1 },
        new(StationKind.Institute, "institut", "Institut", StationGroup.Net, 200, 30_000, 0, Merit.None, "Macht aus übrigem Strom Forschungspunkte."),

        new(StationKind.Coal, "kohle", "Kohlekraftwerk", StationGroup.Fossil, 800, 90_000, 60, Merit.Fuel, "Steht am Kohlefeld und baut es leer. Regelt langsam.") { On = Lower, Clean = false },
        new(StationKind.Gas, "gas", "Gaskraftwerk", StationGroup.Fossil, 900, 78_000, 140, Merit.Dear, "Braucht ein Rohr vom Gasfeld. Springt sofort an.") { On = Lower, Clean = false },
        new(StationKind.GasWell, "gasbohrung", "Gasbohrung", StationGroup.Fossil, 1_800, 40_000, 0, Merit.None, "Holt Gas aus dem Feld. Mit einem Rohr geht es zum Kraftwerk.") { On = Lower },
        new(StationKind.Wind, "wind", "Windpark", StationGroup.Green, 700, 52_000, 8, Merit.Weather, "Mit Abstand bauen, sonst nehmen sie sich den Wind."),
        new(StationKind.Solar, "solar", "Solarfeld", StationGroup.Green, 600, 36_000, 5, Merit.Weather, "Nebeneinander bauen, dann wird jedes besser. Nachts nichts."),
        new(StationKind.Hydro, "wasser", "Staudamm", StationGroup.Green, 700, 76_000, 5, Merit.Cheap, "Nur am Fluss. Der Stausee ist ein Speicher.") { On = Lower, Apart = 3 },
        new(StationKind.Geo, "erdwaerme", "Erdwärme", StationGroup.Green, 500, 72_000, 10, Merit.Constant, "Wer zu viel holt, kühlt den Boden aus.") { On = Lower },
        new(StationKind.Waste, "muell", "Müllkraftwerk", StationGroup.Green, 300, 38_000, 30, Merit.Constant, "Neben einem Ort. Der liefert den Müll.") { On = CountryOnly },
        new(StationKind.Nuclear, "atom", "Atomkraftwerk", StationGroup.Tech, 3_000, 760_000, 25, Merit.Constant, "Läuft immer voll und braucht Wasser. Nimmt keiner den Strom, schaltet es ab.") { Apart = 4 },

        new(StationKind.Oil, "oel", "Ölkraftwerk", StationGroup.Fossil, 900, 58_000, 160, Merit.Dear, "An jeder Küste. Schiffe bringen das Öl von deiner Ölförderung.") { On = [Layer.Continent], Clean = false },
        new(StationKind.OilRig, "bohrinsel", "Ölförderung", StationGroup.Fossil, 1_600, 50_000, 0, Merit.None, "Je leerer das Feld, desto weniger kommt heraus.") { On = [Layer.Continent] },
        new(StationKind.Algae, "algen", "Algenfarm", StationGroup.Green, 400, 84_000, 15, Merit.Constant, "Wächst langsam heran. Neben Schornsteinen doppelt so gut.") { On = Upper },
        new(StationKind.Tide, "gezeiten", "Gezeitenwerk", StationGroup.Green, 1_300, 60_000, 8, Merit.Weather, "Kommt pünktlich, aber in Schüben. An jeder Küste zu einer anderen Zeit.") { On = Upper },
        new(StationKind.Updraft, "aufwind", "Aufwindturm", StationGroup.Green, 600, 95_000, 5, Merit.Weather, "Liefert auch nachts. Braucht rundum freie Fläche in der Sonne.") { On = Upper, Apart = 2 },
        new(StationKind.Kite, "drachen", "Höhendrachen", StationGroup.Green, 1_000, 85_000, 12, Merit.Weather, "Fliegt im Starkwind weit oben. Der wandert nach Norden und Süden.") { On = Upper, Apart = 2 },
        new(StationKind.Lightning, "blitz", "Blitzfänger", StationGroup.Tech, 3_000, 50_000, 5, Merit.Weather, "Liefert nur bei Gewitter, dann gewaltig. Genau dann fehlt die Sonne.") { On = [Layer.Continent] },

        new(StationKind.Ocean, "meereswaerme", "Meereswärme", StationGroup.Green, 500, 160_000, 8, Merit.Constant, "Nur in warmen Meeren, Tag und Nacht gleich. Mit viel Abstand bauen, sonst kühlt das Wasser aus.") { On = PlanetOnly, Apart = 3 },
        new(StationKind.Aurora, "polarlicht", "Polarlichtnetz", StationGroup.Tech, 2_500, 76_000, 8, Merit.Weather, "Nur im Eis. Im Sonnensturm wird es richtig stark.") { On = PlanetOnly },
        new(StationKind.Fusion, "fusion", "Fusionskraftwerk", StationGroup.Tech, 4_000, 740_000, 12, Merit.Cheap, "Braucht zum Zünden sehr viel Strom auf einmal. Danach fast endlos.") { On = PlanetOnly },
        new(StationKind.SpacePort, "raumhafen", "Weltraumbahnhof", StationGroup.Tech, 0, 900_000, 0, Merit.None, "Nahe am Äquator. Startet Solarsatelliten.") { On = PlanetOnly, Levels = 1 },
        new(StationKind.Receiver, "empfang", "Empfangsstation", StationGroup.Tech, 6_000, 150_000, 5, Merit.Weather, "Fängt den Strahl der Satelliten. Im Sonnensturm schalten die sich fast ganz ab.") { On = PlanetOnly },

        new(StationKind.Battery, "batterie", "Batteriepark", StationGroup.Storage, 500, 45_000, 2, Merit.Reserve, "Passt überall hin, hält aber nur kurz.") { StoreSeconds = 240 },
        new(StationKind.Pumped, "pumpspeicher", "Pumpspeicher", StationGroup.Storage, 900, 85_000, 2, Merit.Reserve, "Am Hang mit Wasser daneben. Groß und günstig.") { StoreSeconds = 480, Efficiency = 80, On = Lower },
        new(StationKind.Hydrogen, "wasserstoff", "Wasserstoffspeicher", StationGroup.Storage, 900, 78_000, 5, Merit.Reserve, "Im leeren Gasfeld. Hält sehr lange, verliert aber viel.") { StoreSeconds = 1_800, Efficiency = 55, On = Lower },
        new(StationKind.HeatStore, "waermespeicher", "Wärmespeicher", StationGroup.Storage, 1_000, 40_000, 4, Merit.Reserve, "Aus einem alten Kohlekraftwerk.") { StoreSeconds = 420, Efficiency = 70, On = Lower, Buildable = false },
    ];

    public static StationSpec Of(StationKind k) => All[(int)k];
    public static StationSpec Spec(this StationKind k) => All[(int)k];
    public static bool IsFossil(this StationKind k) => k is StationKind.Coal or StationKind.Gas or StationKind.Oil;
}

/// <summary>Stromleitung oder Gasrohr zwischen zwei Knoten.</summary>
public enum LineKind : byte { Power, Pipe }

public static class LineRules
{
    public const int Levels = 3, MaxCells = 12;
    /// <summary>Höchste Last je Stufe in MW auf der Landkarte.</summary>
    static readonly int[] Mw = [0, 3_000, 7_000, 16_000];
    static readonly int[] CostPercent = [0, 100, 120, 200];
    /// <summary>Verlust je Feld in Millionsteln.</summary>
    static readonly int[] LossPpm = [0, 6_000, 4_500, 3_000];
    public const int CostPerCell = 3_000, PipeCostPerCell = 2_000;
    public const int SeaPercent = 300; // so viel kostet ein Feld über Wasser
    /// <summary>So nah am Ort braucht es keine Leitung.</summary>
    public const int FreeCells = 2;

    public static int MwOf(int level, LayerSpec s) => Mw[level] * s.Scale;
    public static int LossOf(int level) => LossPpm[level];
    public static int StepPercent(int level) => CostPercent[level];
    public static int PaidPercent(int level) { int sum = 0; for (int i = 1; i <= level; i++) sum += CostPercent[i]; return sum; }
}
