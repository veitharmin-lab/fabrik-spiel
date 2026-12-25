namespace Fabrik.Sim;

// Wer eine Meinung über die eigene Firma hat. Jede Gruppe ist eine Zeile in Factions.All: Sie urteilt nach denselben Gründen (Reason),
// nur wiegen sie bei jeder anders. Am Anfang sind es drei, mit jeder Ebene kommen drei dazu.

/// <summary>Woraus Strom gemacht wird, so grob, wie Leute darüber reden.</summary>
public enum PowerClass : byte { Coal, OilGas, Green, Nuclear, Tech }

/// <summary>Die Nummern stehen im Spielstand, Neues nur hinten anhängen.</summary>
public enum Faction : byte { Towns, Industry, Greens, Military, Scholars, Farmers, Governments, Investors, Coast, Space, Islands, Council }

/// <summary>Wonach Leute urteilen. Die ersten fünf sind die Anteile am Strom in derselben Reihenfolge wie PowerClass. Alles in Prozent, 100 = voll.</summary>
public enum Reason : byte
{
    Coal, OilGas, Green, Nuclear, Tech,
    Steady,    // 100 = nie dunkel, 0 = ein Zehntel fehlt, bis -100
    Price,     // 100 = überall günstig, -100 = überall teuer
    Alone,     // wie sehr eine Firma allein alles versorgt
    Variety,   // wie viele Energien etwas beitragen
    Crowd,     // wie vollgebaut die Karte ist
    Dependent, // zugekaufter Strom
    Profit,    // was von den Einnahmen übrig bleibt
    Everyone,  // so viele Orte haben Strom, egal von wem
    Sea,       // Öl aus dem Meer
    Orbit,     // Satelliten
}

/// <summary>Was eine Gruppe oder eine übernommene Firma mitbringt.</summary>
public enum Perk : byte { None, Growth, Cost, GreenPower, TechPower, FossilPower, LineLoad, LineLoss, Store, Firms, Campaigns }

/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="From">Ab dieser Ebene gibt es sie, null = schon in der ersten Region</param>
/// <param name="Want">Was sie will, ein kurzer Satz für den Spieler</param>
public sealed record FactionInfo(Faction Faction, string Id, string Name, Layer? From, string Want)
{
    /// <summary>So denkt sie, bevor irgendetwas zählt.</summary>
    public int Base { get; init; }
    public (Reason Reason, int Points)[] Cares { get; init; } = [];
    /// <summary>Kauft auch bei schlechtem Ansehen.</summary>
    public bool Always { get; init; }
    public Perk Perk { get; init; }
    public int PerkSize { get; init; }
    public string PerkText { get; init; } = "";
    public int PointsFor(Reason r) { foreach (var (reason, points) in Cares) if (reason == r) return points; return 0; }
}

public static class Factions
{
    public static readonly IReadOnlyList<FactionInfo> All =
    [
        new(Faction.Towns, "staedte", "Städte", null, "Wollen Strom, der nie ausfällt und wenig kostet.")
            { Always = true, Cares = [(Reason.Steady, 45), (Reason.Price, 30)], Perk = Perk.Growth, PerkSize = 10, PerkText = "Orte wachsen 10 % schneller" },
        new(Faction.Industry, "industrie", "Industrie", null, "Mag Kraftwerke, die immer laufen. Kohle stört sie nicht.")
            { Cares = [(Reason.Coal, 50), (Reason.OilGas, 45), (Reason.Nuclear, 45), (Reason.Tech, 25), (Reason.Green, -5), (Reason.Steady, 10), (Reason.Price, 15)], Perk = Perk.Cost, PerkSize = 6, PerkText = "Bauen kostet 6 % weniger" },
        new(Faction.Greens, "gruene", "Grüne", null, "Wollen Strom aus Wind, Wasser und Sonne. Kohle nehmen sie dir übel.")
            { Cares = [(Reason.Coal, -60), (Reason.OilGas, -50), (Reason.Green, 60), (Reason.Nuclear, -25), (Reason.Tech, 20)], Perk = Perk.GreenPower, PerkSize = 6, PerkText = "Grüne Kraftwerke leisten 6 % mehr" },

        new(Faction.Military, "militaer", "Militär", Layer.Country, "Will Strom, der auch im Ernstfall da ist, und niemanden, der bei anderen kaufen muss.")
            { Cares = [(Reason.Steady, 35), (Reason.Nuclear, 25), (Reason.OilGas, 20), (Reason.Coal, 10), (Reason.Dependent, -60)], Perk = Perk.Store, PerkSize = 15, PerkText = "Speicher fassen 15 % mehr" },
        new(Faction.Scholars, "forscher", "Forscher", Layer.Country, "Lieben neue Technik und viele verschiedene Energien.")
            { Base = -10, Cares = [(Reason.Tech, 60), (Reason.Nuclear, 25), (Reason.Green, 15), (Reason.Coal, -15), (Reason.Variety, 50)], Perk = Perk.TechPower, PerkSize = 8, PerkText = "Technik-Kraftwerke leisten 8 % mehr" },
        new(Faction.Farmers, "landleute", "Landleute", Layer.Country, "Wollen Strom in jedem Dorf, aber keine Masten vor dem Fenster.")
            { Base = 20, Cares = [(Reason.Everyone, 55), (Reason.Crowd, -100), (Reason.Coal, -20)], Perk = Perk.LineLoad, PerkSize = 12, PerkText = "Leitungen tragen 12 % mehr" },

        new(Faction.Governments, "regierungen", "Regierungen", Layer.Continent, "Mögen es nicht, wenn eine Firma alles allein versorgt.")
            { Base = 40, Cares = [(Reason.Alone, -90), (Reason.Steady, 20)], Perk = Perk.Cost, PerkSize = 6, PerkText = "Genehmigungen gehen schneller, Bauen kostet 6 % weniger" },
        new(Faction.Investors, "anleger", "Anleger", Layer.Continent, "Wollen Gewinn sehen und finden billigen Strom schade.")
            { Base = -25, Cares = [(Reason.Profit, 95), (Reason.Price, -20)], Perk = Perk.Firms, PerkSize = 20, PerkText = "Firmen kosten beim Kauf 20 % weniger" },
        new(Faction.Coast, "kuestenleute", "Küstenleute", Layer.Continent, "Leben vom Meer und fürchten Öl.")
            { Base = 35, Cares = [(Reason.Sea, -100), (Reason.OilGas, -20), (Reason.Green, 20)], Perk = Perk.GreenPower, PerkSize = 5, PerkText = "Grüne Kraftwerke leisten 5 % mehr" },

        new(Faction.Space, "raumfahrer", "Raumfahrer", Layer.Planet, "Wollen hoch hinaus. Satelliten begeistern sie.")
            { Base = -15, Cares = [(Reason.Orbit, 65), (Reason.Tech, 35)], Perk = Perk.TechPower, PerkSize = 10, PerkText = "Technik-Kraftwerke leisten 10 % mehr" },
        new(Faction.Islands, "inselvoelker", "Inselvölker", Layer.Planet, "Das Meer steigt bei ihnen zuerst. Sie zählen jeden Schornstein.")
            { Base = 50, Cares = [(Reason.Coal, -130), (Reason.OilGas, -110)], Perk = Perk.Growth, PerkSize = 10, PerkText = "Orte wachsen 10 % schneller" },
        new(Faction.Council, "weltrat", "Weltrat", Layer.Planet, "Will Strom für alle, und dass niemand allein die Welt beliefert.")
            { Base = -40, Cares = [(Reason.Everyone, 100), (Reason.Alone, -30)], Perk = Perk.LineLoss, PerkSize = 15, PerkText = "Leitungen verlieren 15 % weniger" },
    ];

    public static FactionInfo Of(Faction f) => All[(int)f];

    /// <summary>Wer in dieser Art Stadt das Sagen hat.</summary>
    public static Faction Of(CityType t) => t.Id switch { "industriestadt" => Faction.Industry, "kurort" => Faction.Greens, _ => Faction.Towns };
    public static Faction Of(PlaceType t) => t.Id switch { "industrie" => Faction.Industry, "ferien" => Faction.Greens, "rechnen" => Faction.Scholars, _ => Faction.Towns };

    /// <summary>Quellen in der Fabrik. Neue Energien, die nicht grün sind, hier eintragen.</summary>
    public static PowerClass ClassOf(EntityKind k) => k is EntityKind.Plant or EntityKind.Plant2 ? PowerClass.Coal : PowerClass.Green;
    /// <summary>Null bei Speichern, Knoten und allem, was von einer Ebene darunter kommt.</summary>
    public static PowerClass? ClassOf(StationKind k) => k switch
    {
        StationKind.Coal => PowerClass.Coal,
        StationKind.Gas or StationKind.Oil => PowerClass.OilGas,
        StationKind.Nuclear => PowerClass.Nuclear,
        StationKind.Fusion or StationKind.Receiver or StationKind.Aurora or StationKind.Lightning => PowerClass.Tech,
        _ => k.Spec() is { MakesPower: true, IsStore: false, Group: StationGroup.Green } ? PowerClass.Green : null,
    };

    static readonly (int From, string Text)[] Words = [(58, "stehen hinter dir"), (45, "verlassen sich auf dich"), (10, "lassen mit sich reden"), (-20, "warten ab"), (-45, "misstrauen dir"), (-101, "meiden dich")];
    /// <summary>Die Meinung in Worten, passt hinter „Die Grünen“.</summary>
    public static string Word(int opinion) { foreach (var (from, text) in Words) if (opinion >= from) return text; return ""; }
}
