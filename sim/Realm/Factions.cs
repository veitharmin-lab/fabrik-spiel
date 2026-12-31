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
/// <param name="Said">Name im Satz, am Satzanfang</param>
/// <param name="From">Ab dieser Ebene gibt es sie, null = schon in der ersten Region</param>
/// <param name="Want">Was sie will, ein kurzer Satz für den Spieler</param>
public sealed record FactionInfo(Faction Faction, string Id, string Name, string Said, Layer? From, string Want)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Said { get => T(field); init; } = Said;
    public string Want { get => T(field); init; } = Want;
    /// <summary>So denkt sie, bevor irgendetwas zählt.</summary>
    public int Base { get; init; }
    public (Reason Reason, int Points)[] Cares { get; init; } = [];
    /// <summary>Kauft auch bei schlechtem Ansehen.</summary>
    public bool Always { get; init; }
    public Perk Perk { get; init; }
    public int PerkSize { get; init; }
    public string PerkText { get => T(field); init; } = "";
    /// <summary>„Verträge mit …“, wenn ganze Städte ihr gehören. Alle anderen helfen ab dem Zugang mit dem halben Vorteil.</summary>
    public string? Cities { get => field is { } s ? T(s) : null; init; }
    public int HalfPerk => PerkSize / 2;
    public string HalfText => Factions.WithSize(PerkText, PerkSize, HalfPerk);
    /// <summary>„Die Industrie steht“, aber „die Grünen stehen“.</summary>
    public bool One => Faction is Faction.Industry or Faction.Military or Faction.Council;
    public int PointsFor(Reason r) { foreach (var (reason, points) in Cares) if (reason == r) return points; return 0; }
}

public static class Factions
{
    public static readonly IReadOnlyList<FactionInfo> All =
    [
        new(Faction.Towns, "staedte", "Städte", "Die Städte", null, "Wollen Strom, der nie ausfällt und wenig kostet.")
            { Always = true, Cities = "allen Städten", Cares = [(Reason.Steady, 48), (Reason.Price, 30)], Perk = Perk.Growth, PerkSize = 10, PerkText = "Orte wachsen 10 % schneller" },
        new(Faction.Industry, "industrie", "Industrie", "Die Industrie", null, "Mag Kraftwerke, die immer laufen. Kohle stört sie nicht.")
            { Cities = "Industriestädten", Cares = [(Reason.Coal, 50), (Reason.OilGas, 45), (Reason.Nuclear, 45), (Reason.Tech, 25), (Reason.Green, -5), (Reason.Steady, 10), (Reason.Price, 15)], Perk = Perk.Cost, PerkSize = 6, PerkText = "Bauen kostet 6 % weniger" },
        new(Faction.Greens, "gruene", "Grüne", "Die Grünen", null, "Wollen Strom aus Wind, Wasser und Sonne. Kohle nehmen sie dir übel.")
            { Cities = "Kurorten", Cares = [(Reason.Coal, -60), (Reason.OilGas, -50), (Reason.Green, 60), (Reason.Nuclear, -25), (Reason.Tech, 20)], Perk = Perk.GreenPower, PerkSize = 6, PerkText = "Grüne Kraftwerke leisten 6 % mehr" },

        new(Faction.Military, "militaer", "Militär", "Das Militär", Layer.Country, "Will Strom, der auch im Ernstfall da ist, und niemanden, der bei anderen kaufen muss.")
            { Cares = [(Reason.Steady, 35), (Reason.Nuclear, 25), (Reason.OilGas, 20), (Reason.Coal, 10), (Reason.Dependent, -60)], Perk = Perk.Store, PerkSize = 15, PerkText = "Speicher fassen 15 % mehr" },
        new(Faction.Scholars, "forscher", "Forscher", "Die Forscher", Layer.Country, "Lieben neue Technik und viele verschiedene Energien.")
            { Base = -10, Cares = [(Reason.Tech, 60), (Reason.Nuclear, 25), (Reason.Green, 15), (Reason.Coal, -15), (Reason.Variety, 50)], Perk = Perk.TechPower, PerkSize = 8, PerkText = "Technik-Kraftwerke leisten 8 % mehr" },
        new(Faction.Farmers, "landleute", "Landleute", "Die Landleute", Layer.Country, "Wollen Strom in jedem Dorf, aber keine Masten vor dem Fenster.")
            { Base = 20, Cares = [(Reason.Everyone, 55), (Reason.Crowd, -100), (Reason.Coal, -20)], Perk = Perk.LineLoad, PerkSize = 12, PerkText = "Leitungen tragen 12 % mehr" },

        new(Faction.Governments, "regierungen", "Regierungen", "Die Regierungen", Layer.Continent, "Mögen es nicht, wenn eine Firma alles allein versorgt.")
            { Base = 40, Cares = [(Reason.Alone, -90), (Reason.Steady, 20)], Perk = Perk.Cost, PerkSize = 6, PerkText = "Bauen kostet 6 % weniger" },
        new(Faction.Investors, "anleger", "Anleger", "Die Anleger", Layer.Continent, "Wollen Gewinn sehen und finden billigen Strom schade.")
            { Base = -25, Cares = [(Reason.Profit, 95), (Reason.Price, -20)], Perk = Perk.Firms, PerkSize = 20, PerkText = "Firmen kosten beim Kauf 20 % weniger" },
        new(Faction.Coast, "kuestenleute", "Küstenleute", "Die Küstenleute", Layer.Continent, "Leben vom Meer und fürchten Öl.")
            { Base = 35, Cares = [(Reason.Sea, -100), (Reason.OilGas, -20), (Reason.Green, 20)], Perk = Perk.GreenPower, PerkSize = 5, PerkText = "Grüne Kraftwerke leisten 5 % mehr" },

        new(Faction.Space, "raumfahrer", "Raumfahrer", "Die Raumfahrer", Layer.Planet, "Wollen hoch hinaus. Satelliten begeistern sie.")
            { Base = -15, Cares = [(Reason.Orbit, 65), (Reason.Tech, 35)], Perk = Perk.TechPower, PerkSize = 10, PerkText = "Technik-Kraftwerke leisten 10 % mehr" },
        new(Faction.Islands, "inselvoelker", "Inselvölker", "Die Inselvölker", Layer.Planet, "Das Meer steigt bei ihnen zuerst. Sie zählen jeden Schornstein.")
            { Base = 50, Cares = [(Reason.Coal, -130), (Reason.OilGas, -110)], Perk = Perk.Growth, PerkSize = 10, PerkText = "Orte wachsen 10 % schneller" },
        new(Faction.Council, "weltrat", "Weltrat", "Der Weltrat", Layer.Planet, "Will Strom für alle, und dass niemand allein die Welt beliefert.")
            { Base = -40, Cares = [(Reason.Everyone, 100), (Reason.Alone, -30)], Perk = Perk.LineLoss, PerkSize = 15, PerkText = "Leitungen verlieren 15 % weniger" },
    ];

    public static FactionInfo Of(Faction f) => All[(int)f];

    /// <summary>Wer in dieser Art Stadt das Sagen hat.</summary>
    public static Faction Of(CityType t) => t.Id switch { "industriestadt" => Faction.Industry, "kurort" => Faction.Greens, _ => Faction.Towns };
    public static Faction Of(PlaceType t) => t.Id switch { "industrie" => Faction.Industry, "ferien" => Faction.Greens, "rechnen" => Faction.Scholars, _ => Faction.Towns };

    /// <summary>Quellen in der Fabrik. Neue Energien, die nicht grün sind, hier eintragen.</summary>
    public static PowerClass ClassOf(EntityKind k) => k is EntityKind.Plant or EntityKind.Plant2 ? PowerClass.Coal : k is EntityKind.OilPlant or EntityKind.MotorHall ? PowerClass.OilGas : PowerClass.Green;
    /// <summary>Null bei Speichern, Knoten und allem, was von einer Ebene darunter kommt.</summary>
    public static PowerClass? ClassOf(StationKind k) => k switch
    {
        StationKind.Coal => PowerClass.Coal,
        StationKind.Gas or StationKind.Oil => PowerClass.OilGas,
        StationKind.Nuclear => PowerClass.Nuclear,
        StationKind.Fusion or StationKind.Receiver or StationKind.Aurora or StationKind.Lightning => PowerClass.Tech,
        _ => k.Spec() is { MakesPower: true, IsStore: false, Group: StationGroup.Green } ? PowerClass.Green : null,
    };

    internal static string WithSize(string text, int size, int other) => text.Replace($"{size} %", $"{other} %").Replace($"{size}%", $"{other}%");

    /// <summary>Ein Grund in Worten. Der Prozentwert kommt aus Deeds.</summary>
    public static string TextOf(Reason r, int percent)
    {
        string much = percent >= 50 ? T("Viel Strom aus") : percent >= 15 ? T("Strom aus") : T("Etwas Strom aus");
        return r switch
        {
            Reason.Coal => T($"{much} Kohle"),
            Reason.OilGas => T($"{much} Öl und Gas"),
            Reason.Green => T($"{much} Wind, Wasser und Sonne"),
            Reason.Nuclear => T($"{much} Atomkraft"),
            Reason.Tech => T($"{much} neuer Technik"),
            Reason.Steady => percent >= 95 ? T("Bei dir wird es nie dunkel") : percent >= 0 ? T("Bei dir wird es selten dunkel") : T("Bei dir wird es oft dunkel"),
            Reason.Price => percent >= 0 ? T("Günstige Preise") : T("Hohe Preise"),
            // 0 sind 40 % aller Kunden, 100 sind alle
            Reason.Alone => percent >= 75 ? T("Du versorgst fast alles allein") : percent >= 35 ? T("Du versorgst die meisten allein") : T("Du versorgst schon sehr viele"),
            Reason.Variety => T("Viele verschiedene Energien"),
            Reason.Crowd => percent >= 50 ? T("Die Landschaft ist zugebaut") : T("Masten und Werke in der Landschaft"),
            Reason.Dependent => T("Du kaufst Strom bei anderen"),
            Reason.Profit => percent >= 0 ? T("Guter Gewinn") : T("Verluste"),
            Reason.Everyone => percent >= 90 ? T("Überall gibt es Strom") : T($"{percent} % haben verlässlich Strom"),
            Reason.Sea => T("Öl aus dem Meer"),
            Reason.Orbit => T("Satelliten im All"),
            _ => "",
        };
    }

    static readonly (int From, string Many, string One)[] Words =
    [
        (58, "stehen hinter dir", "steht hinter dir"), (45, "verlassen sich auf dich", "verlässt sich auf dich"), (10, "reden mit dir", "redet mit dir"),
        (-20, "warten ab", "wartet ab"), (-45, "misstrauen dir", "misstraut dir"), (-101, "meiden dich", "meidet dich"),
    ];
    /// <summary>Die Meinung in Worten, passt hinter FactionInfo.Said.</summary>
    public static string Word(this FactionInfo f, int opinion) { foreach (var (from, many, one) in Words) if (opinion >= from) return T(f.One ? one : many); return ""; }
}
