namespace Fabrik.Sim;

// Wer die anderen Stromfirmen sind. Jede ist eine Zeile in RivalTable.All. Namen und Zahlen darf man frei ändern, die Id steht im Spielstand.

/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="Said">Name im Satz, am Satzanfang</param>
/// <param name="Layer">Hier ist sie zu Hause</param>
/// <param name="Motto">Ein Satz, der zeigt, was für eine Firma das ist</param>
/// <param name="Power">Womit sie ihren Strom macht</param>
public sealed record RivalInfo(string Id, string Name, string Said, Layer Layer, string Motto, PowerClass[] Power)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Said { get => T(field); init; } = Said;
    public string Motto { get => T(field); init; } = Motto;
    /// <summary>Ihr Preis, 100 = so viel wie im Vertrag üblich.</summary>
    public int PricePercent { get; init; } = 100;
    /// <summary>So verlässlich gilt sie, in Punkten.</summary>
    public int Steady { get; init; }
    /// <summary>So beliebt ist sie überall, egal was aus ihren Schornsteinen kommt.</summary>
    public int Fame { get; init; }
    /// <summary>So viele Punkte bringt ihr ein Kampfpreis, wenn du ihr Kunden nimmst. 0 = macht sie nicht.</summary>
    public int Fight { get; init; }
    /// <summary>So steht sie von sich aus zu dir.</summary>
    public int Friendly { get; init; }
    /// <summary>Pause zwischen zwei neuen Orten, 100 = normal, mehr ist langsamer.</summary>
    public int PacePercent { get; init; } = 100;

    public bool Sells { get; init; } = true;
    /// <summary>Was sie kostet, 100 = üblich.</summary>
    public int ValuePercent { get; init; } = 100;
    /// <summary>Sie verkauft nur an jemanden, dem diese Gruppe vertraut.</summary>
    public (Faction Faction, int Opinion)? Asks { get; init; }
    /// <summary>Sie verkauft erst, wenn sie selbst weniger als so viel Prozent versorgt.</summary>
    public int SellsBelow { get; init; } = 100;
    /// <summary>Was man bekommt: ganz und für immer beim Kauf, zur Hälfte im Bündnis.</summary>
    public Perk Perk { get; init; }
    public int PerkSize { get; init; }
    public string PerkText { get => T(field); init; } = "";
    /// <summary>Das bekommt ein Partner: die Hälfte, oder alles, wenn sie nie zu kaufen ist.</summary>
    public int PartnerPerk => Sells ? PerkSize / 2 : PerkSize;
    public string PartnerText => Factions.WithSize(PerkText, PerkSize, PartnerPerk);
}

public static class RivalTable
{
    public static readonly IReadOnlyList<RivalInfo> All =
    [
        new("haferkamp", "Haferkamp & Töchter", "Haferkamp & Töchter", Layer.Country, "Seit hundert Jahren Kohle. Kennt jeden Kunden mit Vornamen.", [PowerClass.Coal])
            { Steady = 10, Fame = 5, Fight = 10, ValuePercent = 110, Asks = (Faction.Industry, 10), Perk = Perk.Cost, PerkSize = 5, PerkText = "Bauen kostet 5 % weniger" },
        new("luftikus", "Luftikus", "Luftikus", Layer.Country, "Tolle Werbung, wenig Strom.", [PowerClass.Green])
            { PricePercent = 105, Steady = -10, Fame = 15, Friendly = 20, PacePercent = 70, ValuePercent = 80, Perk = Perk.Campaigns, PerkSize = 25, PerkText = "Kampagnen kosten 25 % weniger" },
        new("stromamt", "Stromamt", "Das Stromamt", Layer.Country, "Gehört dem Staat. Kommt langsam, geht aber nie pleite.", [PowerClass.OilGas, PowerClass.Nuclear])
            { Steady = 15, Friendly = 10, PacePercent = 160, Sells = false, Perk = Perk.LineLoad, PerkSize = 10, PerkText = "Leitungen tragen 10 % mehr" },

        new("kolossal", "Kolossal", "Kolossal", Layer.Continent, "Die größten Gruben des Kontinents. Wer ihr Kunden nimmt, bekommt es mit Kampfpreisen zu tun.", [PowerClass.Coal])
            { PricePercent = 92, Steady = 5, Fame = -5, Fight = 25, Friendly = -25, PacePercent = 80, ValuePercent = 130, SellsBelow = 15, Perk = Perk.FossilPower, PerkSize = 10, PerkText = "Fossile Kraftwerke leisten 10 % mehr" },
        new("blitzblank", "Blitzblank", "Blitzblank", Layer.Continent, "Schmutziger Strom, glänzende Plakate.", [PowerClass.OilGas])
            { PricePercent = 105, Fame = 25, Fight = 5, Perk = Perk.Campaigns, PerkSize = 30, PerkText = "Kampagnen kosten 30 % weniger" },
        new("nordlicht", "Nordlicht eG", "Die Nordlicht eG", Layer.Continent, "Gehört allen, die dort Strom kaufen. Deshalb ist sie auch nicht zu haben.", [PowerClass.Green])
            { PricePercent = 97, Steady = 10, Fame = 10, Friendly = 30, PacePercent = 140, Sells = false, Perk = Perk.LineLoss, PerkSize = 12, PerkText = "Leitungen verlieren 12 % weniger" },
        new("tiefgang", "Tiefgang", "Tiefgang", Layer.Continent, "Holt Öl vom Meeresgrund und hat für jeden Notfall einen Tanker übrig.", [PowerClass.OilGas])
            { PricePercent = 96, Steady = 5, Fame = -5, Fight = 10, Friendly = -5, Asks = (Faction.Investors, 0), Perk = Perk.Store, PerkSize = 12, PerkText = "Speicher fassen 12 % mehr" },

        new("sternwerk", "Sternwerk", "Sternwerk", Layer.Planet, "Strom aus dem All, Rechnung von der Erde.", [PowerClass.Tech])
            { PricePercent = 105, Fame = 15, Fight = 5, Friendly = 10, Asks = (Faction.Space, 15), Perk = Perk.TechPower, PerkSize = 8, PerkText = "Technik-Kraftwerke leisten 8 % mehr" },
        new("urgestein", "Urgestein", "Urgestein", Layer.Planet, "War vor allen anderen da und will auch als Letzte gehen.", [PowerClass.Coal])
            { PricePercent = 92, Steady = 10, Fame = -5, Fight = 20, Friendly = -20, ValuePercent = 120, SellsBelow = 15, Perk = Perk.Cost, PerkSize = 6, PerkText = "Bauen kostet 6 % weniger" },
        new("sonnenhof", "Sonnenhof", "Sonnenhof", Layer.Planet, "Felder bis zum Horizont. Abends wird es dünn.", [PowerClass.Green])
            { Steady = -10, Fame = 10, Fight = 5, Friendly = 20, PacePercent = 80, Asks = (Faction.Greens, 10), Perk = Perk.GreenPower, PerkSize = 8, PerkText = "Grüne Kraftwerke leisten 8 % mehr" },
        new("konsortium", "Konsortium Sieben", "Das Konsortium Sieben", Layer.Planet, "Sieben Firmen, ein Schreibtisch, keine Namen.", [PowerClass.Nuclear, PowerClass.OilGas])
            { PricePercent = 97, Steady = 10, Fight = 15, Friendly = -10, ValuePercent = 110, Asks = (Faction.Investors, 10), Perk = Perk.Growth, PerkSize = 10, PerkText = "Orte wachsen 10 % schneller" },
    ];

    /// <summary>So denkt eine Gruppe über diese Firma, aus dem, was sie verbrennt, und ihrem Ruf.</summary>
    public static int OpinionOf(this RivalInfo r, Faction f)
    {
        int sum = 0;
        foreach (var c in r.Power) sum += Factions.Of(f).PointsFor((Reason)c);
        return Math.Clamp(sum / r.Power.Length + r.Fame, -100, 100);
    }
}
