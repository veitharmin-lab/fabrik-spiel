namespace Fabrik.Sim;

/// <summary>Von wo bis wo ein Wert liegen darf, beide Grenzen eingeschlossen.</summary>
public readonly record struct Span(double Min, double Max)
{
    public bool Has(double v) => v >= Min && v <= Max;
    public static implicit operator Span((double, double) t) => new(t.Item1, t.Item2);
}

/// <param name="Count">beim Startfeld je Stadt, bei mittleren Feldern an der ersten Stadt, bei großen je 256 x 256 Felder Karte</param>
/// <param name="Distance">bei großen Feldern von der ersten Stadt aus gemessen, vom Stadtrand bis zum Rand des Feldes</param>
public readonly record struct CoalRule(int Count, Span Distance, Span Radius);

/// <summary>
/// Ein Biom besteht nur aus Werten. Der Generator kennt keine einzelnen Biome,
/// ein neues ist deshalb ein weiterer Eintrag in Biomes und braucht keine Änderung am Generator.
/// </summary>
/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="Name">Anzeigename</param>
public sealed record Biome(string Id, string Name, string Description)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Description { get => T(field); init; } = Description;
    // Wasser
    public double RiverChance { get; init; }
    /// <summary>So nah fließt der Fluss an der Stadt vorbei.</summary>
    public Span RiverDistance { get; init; } = (15, 28);
    public Span RiverHalfWidth { get; init; } = (1.7, 3.6);
    public Span Lakes { get; init; }
    public Span LakeRadius { get; init; } = (9, 19);

    // Felsen
    /// <summary>Anteil der Karte, den zusammenhängendes Gebirge bedeckt, mit Tälern dazwischen.</summary>
    public double Mountains { get; init; }
    /// <summary>Größe der Täler im Gebirge.</summary>
    public double ValleySize { get; init; } = 34;
    /// <summary>Einzelne Felsrücken.</summary>
    public Span Ridges { get; init; }

    // Wald
    public double Forest { get; init; }
    /// <summary>0: überall, 1: fast nur am Wasser.</summary>
    public double ForestAtWater { get; init; }

    // Kohle
    public CoalRule StartCoal { get; init; }
    public CoalRule MediumCoal { get; init; }
    public CoalRule LargeCoal { get; init; }
    /// <summary>So viele mittlere Felder bekommt jede weitere Stadt.</summary>
    public int MediumCoalAtNextCities { get; init; } = 3;
    public int MediumCount(int city) => city == 0 ? MediumCoal.Count : MediumCoalAtNextCities;

    // Was die Prüfung in diesem Biom erwartet, als Anteile von 0 bis 1
    public Span WaterShare { get; init; } = (0, 1);
    public Span RockShare { get; init; } = (0, 1);
    public Span ForestShare { get; init; } = (0, 1);
    /// <summary>Anteil der Karte, auf dem man bauen kann.</summary>
    public Span OpenShare { get; init; } = (0, 1);
    public double MinOpenNearCity { get; init; } = 0.7;
    /// <summary>So viel länger als der direkte Weg darf die Leitung zu einem Kohlefeld werden.</summary>
    public double MaxDetour { get; init; } = 2.5;
}

/// <summary>Alle Biome. Für ein neues hier einen Eintrag ergänzen und in All aufnehmen.</summary>
public static class Biomes
{
    public static readonly Biome Meadow = new("wiese", "Wiese mit Fluss", "Viel Platz und Kohle in der Nähe. Der Fluss zwingt zu Umwegen.")
    {
        RiverChance = 1, Lakes = (1, 2), Ridges = (3, 5), Forest = 0.20,
        StartCoal = new(1, (10, 14), (4, 5)),
        MediumCoal = new(4, (24, 48), (5, 7)),
        LargeCoal = new(5, (52, 999), (9, 13)),
        WaterShare = (0.015, 0.14), RockShare = (0.005, 0.06), ForestShare = (0.12, 0.26), OpenShare = (0.6, 0.85),
    };

    public static readonly Biome Desert = new("wueste", "Wüste", "Riesige freie Flächen, aber die Kohle liegt weit weg. Lange Bänder und Kabel zählen.")
    {
        Lakes = (2, 3), LakeRadius = (4, 7), Ridges = (5, 8), Forest = 0.012, ForestAtWater = 1,
        StartCoal = new(1, (15, 18), (4, 4)),
        MediumCoal = new(2, (52, 68), (6, 8)),
        LargeCoal = new(5, (74, 999), (13, 17)),
        WaterShare = (0.0005, 0.015), RockShare = (0.005, 0.06), ForestShare = (0.002, 0.02), OpenShare = (0.9, 1), MinOpenNearCity = 0.9, MaxDetour = 1.6,
    };

    public static readonly Biome Mountains = new("bergland", "Bergland", "Viel Kohle, aber wenig Bauplatz zwischen den Felsen. Eng und clever bauen.")
    {
        RiverChance = 0.5, RiverDistance = (17, 30), RiverHalfWidth = (1.4, 2.4), Lakes = (0, 2), LakeRadius = (6, 11), Mountains = 0.36, Forest = 0.12,
        StartCoal = new(1, (10, 14), (4, 5)),
        MediumCoal = new(8, (20, 50), (5, 7)),
        LargeCoal = new(7, (52, 999), (9, 12)), MediumCoalAtNextCities = 4,
        WaterShare = (0, 0.08), RockShare = (0.26, 0.42), ForestShare = (0.06, 0.18), OpenShare = (0.35, 0.62), MinOpenNearCity = 0.5, MaxDetour = 3,
    };

    /// <summary>Reihenfolge für die Auswahl vor dem Spiel. Neue Biome hinten anhängen.</summary>
    public static readonly IReadOnlyList<Biome> All = [Meadow, Desert, Mountains];

    public static Biome? Find(string id) => All.FirstOrDefault(b => b.Id == id);

    /// <summary>
    /// Zuteilung durch den Seed. Kommen Biome dazu, fällt sie anders aus,
    /// deshalb gehört das Biom der fertigen Karte immer mit in den Spielstand.
    /// </summary>
    public static Biome Random(int seed) => All[(int)(Rng.Mix((uint)seed) % (ulong)All.Count)];
}
