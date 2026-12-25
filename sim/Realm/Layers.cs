namespace Fabrik.Sim;

// Über der Region: Land, Kontinent und Planet. Alle drei sind dieselbe Art Brett mit anderen Werten. Ein Feld ist je Ebene zehnmal so breit,
// alles andere wächst mit Scale mit. Gerechnet wird in MW, Energie in MW mal Sekunde.

public enum Layer : byte { Country, Continent, Planet }

/// <param name="KmPerCell">Breite eines Felds</param>
/// <param name="Scale">So viel mal größer als auf der Landkarte sind Werke, Leitungen und Preise</param>
/// <param name="ZoneTicks">Zeitunterschied zwischen ganz links und ganz rechts</param>
/// <param name="Minutes">So lange wächst ein Ort mindestens, wenn immer genug Strom da ist</param>
public sealed record LayerSpec(Layer Layer, string Id, string Name, string PlaceName, string PlacesName, int Width, int Height, int KmPerCell, int Scale, int Places, int ZoneTicks, int Minutes)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string PlaceName { get => T(field); init; } = PlaceName;
    public string PlacesName { get => T(field); init; } = PlacesName;
    /// <summary>Rechts geht es links weiter.</summary>
    public bool Wraps => Layer == Layer.Planet;
    /// <summary>So klein fangen die Orte an, in Prozent von ihrem Ziel, die nächsten zuerst. Der letzte Wert gilt für alle weiteren.</summary>
    public int[] StartPercent { get; init; } = [12];
    public int StartOf(int place) => StartPercent[Math.Clamp(place - 1, 0, StartPercent.Length - 1)];
    public string Exam { get => T(field); init; } = "";
    public string ExamText { get => T(field); init; } = "";
}

public static class Layers
{
    public static readonly LayerSpec Country = new(Layer.Country, "land", "Land", "Region", "Regionen", 44, 28, 10, 1, 8, 0, 60)
    {
        StartPercent = [5, 9, 12],
        Exam = "Dunkelflaute", ExamText = "Ein Tag fast ohne Wind und Sonne. Keine Region darf dunkel werden.",
    };
    public static readonly LayerSpec Continent = new(Layer.Continent, "kontinent", "Kontinent", "Land", "Länder", 44, 28, 100, 8, 8, World.DayTicks / 6, 125)
    {
        Exam = "Belastungsprobe", ExamText = "Einen Tag lang fällt eine Leitung nach der anderen aus. Jedes Land braucht einen zweiten Weg.",
    };
    public static readonly LayerSpec Planet = new(Layer.Planet, "planet", "Planet", "Kontinent", "Kontinente", 56, 28, 714, 100, 7, World.DayTicks, 145)
    {
        Exam = "Ein Tag für alle", ExamText = "Einen Tag lang Strom für die ganze Welt. Mittendrin kommt ein Sonnensturm.",
    };
    public static readonly IReadOnlyList<LayerSpec> All = [Country, Continent, Planet];
    public static LayerSpec Of(Layer l) => All[(int)l];
}

public enum Ground : byte { Sea, Lake, Plain, Forest, Hills, Mountain, Desert, Ice }

public enum Deposit : byte { None, Coal, Gas, Oil, Heat }

/// <summary>Klima eines Orts. Ein Bauplan passt überall, wo es gleich ist.</summary>
public enum Climate : byte { Meadow, Desert, Mountains, Coast, Forest, Cold }

public static class Climates
{
    static readonly TextList Names = ["Wiesen", "Wüste", "Bergland", "Küste", "Wald", "Eis"];
    public static string Name(this Climate c) => Names[(int)c];
    /// <summary>Biom einer Fabrikregion in diesem Klima. Küste, Wald und Eis haben noch keine eigenen Karten.</summary>
    public static Biome BiomeOf(Climate c) => c switch { Climate.Desert => Biomes.Desert, Climate.Mountains => Biomes.Mountains, _ => Biomes.Meadow };
    /// <summary>Klima der Region, in der alles anfing.</summary>
    public static Climate Of(string biomeId) => biomeId == Biomes.Desert.Id ? Climate.Desert : biomeId == Biomes.Mountains.Id ? Climate.Mountains : Climate.Meadow;
}

/// <summary>Was ein Ort will. Dieselben vier Arten wie bei den Städten, nur größer.</summary>
/// <param name="Id">Steht im Spielstand, nie ändern</param>
public sealed record PlaceType(string Id, string Name, string Wish)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Wish { get => T(field); init; } = Wish;
    public int PricePercent { get; init; } = 100;
    public int EveningPercent { get; init; } = 110;
    public int NightPercent { get; init; } = 70;
    /// <summary>So viel vom Strom muss sauber sein, damit er wächst.</summary>
    public int CleanPercent { get; init; }
    /// <summary>So viel Strom muss über den Bedarf hinaus bereitstehen.</summary>
    public int ReservePercent { get; init; } = 5;
    /// <summary>So viele Leitungen müssen ankommen.</summary>
    public int Lines { get; init; } = 1;
}

public static class PlaceTypes
{
    public static readonly PlaceType Homes = new("wohnen", "Wohngebiet", "Braucht abends viel mehr Strom") { EveningPercent = 145, NightPercent = 55, PricePercent = 105 };
    public static readonly PlaceType Industry = new("industrie", "Industriegebiet", "Wächst nur mit einer zweiten Leitung") { EveningPercent = 100, NightPercent = 85, PricePercent = 110, Lines = 2 };
    public static readonly PlaceType Holiday = new("ferien", "Feriengebiet", "Will vor allem sauberen Strom") { EveningPercent = 125, NightPercent = 65, PricePercent = 130, CleanPercent = 50 };
    public static readonly PlaceType Computing = new("rechnen", "Rechengebiet", "Wächst nur mit viel Strom in Reserve") { EveningPercent = 100, NightPercent = 100, PricePercent = 120, ReservePercent = 25 };
    public static readonly IReadOnlyList<PlaceType> All = [Homes, Industry, Holiday, Computing];
    public static PlaceType Find(string id) => All.FirstOrDefault(t => t.Id == id) ?? throw new InvalidDataException($"Art „{id}“ ist unbekannt");
}

/// <summary>Was in einem Ort nicht gebaut werden darf.</summary>
public enum Law : byte { None, NoCoal, NoNuclear, NoFossil }

public static class Laws
{
    static readonly TextList Texts = ["", "Kohle ist hier verboten", "Atomkraft ist hier verboten", "Kohle, Öl und Gas sind hier verboten"];
    public static string Text(this Law l) => Texts[(int)l];
    public static bool Forbids(this Law l, StationKind k) => l switch
    {
        Law.NoCoal => k == StationKind.Coal,
        Law.NoNuclear => k == StationKind.Nuclear,
        Law.NoFossil => k is StationKind.Coal or StationKind.Oil or StationKind.Gas,
        _ => false,
    };
}
