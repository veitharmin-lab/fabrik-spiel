namespace Fabrik.Sim;

// Was ein Vertrag bisher gebracht hat und wie es gerade um ihn steht. Reine Anzeige: Die Regeln stehen in Contracts.cs, hier ändert nichts das Spiel.

/// <summary>Wie es um eine Stadt und ihren Vertrag steht.</summary>
public enum DealStand : byte
{
    None,       // hat sich noch nicht gemeldet
    Unwelcome,  // ihre Leute wollen dich gerade nicht
    Waiting,    // nach einer Kündigung: Das nächste Angebot dauert noch
    NoCable,    // Angebot da, aber kein Kabel
    TooMuch,    // Angebot da, aber der Strom reicht nicht
    Ready,      // Angebot da, und es geht
    Runs,       // läuft
    Slips,      // es fehlt Strom, noch ohne Strafe
    Fails,      // es fehlt Strom, jede angefangene Minute kostet
    Recovers,   // der Strom ist wieder da, aber noch nicht lange genug
}

public sealed partial class City
{
    /// <summary>Was ihre Verträge für den Strom gezahlt haben, in kW mal Tick mal Preis.</summary>
    internal long _dealPaid;
    /// <summary>Was ihre Verträge bisher für den Strom gezahlt haben, ohne Bonus. Steckt in Earned und in World.ContractIncome.</summary>
    public long DealPaid => _dealPaid / World.RevenuePerDollar;
    public long DealBonus { get; internal set; }
    public long DealFines { get; internal set; }

    long[]? SaveDealMoney() => _dealPaid == 0 && DealBonus == 0 && DealFines == 0 ? null : [_dealPaid, DealBonus, DealFines];
    void LoadDealMoney(long[]? v) { if (v != null) (_dealPaid, DealBonus, DealFines) = (v[0], v[1], v[2]); }
}

public sealed partial class World
{
    public DealStand StandOf(City c)
    {
        if (c.Contract is { } deal)
        {
            if (deal.ShortTicks == 0 && deal.SuppliedKw >= deal.Kw) return DealStand.Runs;
            return deal.SuppliedKw >= deal.Kw ? DealStand.Recovers : deal.Failing ? DealStand.Fails : DealStand.Slips;
        }
        if (!c.Offered) return DealStand.None;
        if (!Welcome(c)) return DealStand.Unwelcome;
        if (Tick < c.NoOfferUntil) return DealStand.Waiting;
        return !c.Connected ? DealStand.NoCable : c.Offer is { Fits: true } ? DealStand.Ready : DealStand.TooMuch;
    }

    /// <summary>Gebaut oder abgerissen, aber seitdem ist noch nichts weitergelaufen: Angebote und freie Leistung gelten noch für das Netz von vorher. In der Pause bleibt das so.</summary>
    public bool Unchecked => _dirty;

    /// <summary>So viele Ticks muss noch Strom fehlen, bis die nächste Strafe fällig wird. Zählt nur, während etwas fehlt.</summary>
    public static int TicksToFine(Contract c) => c.Failing
        ? ContractRules.FineEvery - (c.ShortTicks - ContractRules.GraceTicks) % ContractRules.FineEvery
        : ContractRules.GraceTicks - c.ShortTicks;

    /// <summary>Und so viel kostet sie dann. Weniger als vereinbart, wenn kaum Geld da ist.</summary>
    public long NextFine(Contract c) => Math.Clamp(Money - PlantReserve, 0, c.Fine);

    /// <summary>So lange muss der Strom noch fließen, bis der Ausfall vorbei ist.</summary>
    public static int TicksToSteady(Contract c) => Math.Max(0, ContractRules.SteadyTicks - c.Steady);
}

// ---- Upgrades im Verlauf ----

/// <summary>Ein gekauftes Upgrade, abgelesen an den Verläufen.</summary>
/// <param name="At">Spielsekunde, ab der die neue Stufe gilt</param>
public readonly record struct BoughtUpgrade(long At, Upgrade What, int Level);

public sealed partial class History
{
    static readonly (string Id, Upgrade What)[] Stages = [("stufe.minen", Upgrade.MinerSpeed), ("stufe.baender", Upgrade.BeltSpeed), ("stufe.kabel", Upgrade.CableCapacity), ("stufe.kohle1", Upgrade.Plant1), ("stufe.kohle2", Upgrade.Plant2), ("stufe.kohle3", Upgrade.Plant3), ("stufe.wind", Upgrade.Wind), ("stufe.sonne", Upgrade.Sun), ("stufe.oel", Upgrade.Oil)];

    /// <summary>Gekaufte Upgrades in diesen Abschnitten, das älteste zuerst. Abgelesen an der Stufe, die sich von einem zum nächsten ändert.</summary>
    public List<BoughtUpgrade> Bought(List<Span> spans)
    {
        var all = new List<BoughtUpgrade>();
        foreach (var (id, what) in Stages)
            for (int i = 1; i < spans.Count; i++)
                if (Knows(id, spans[i - 1]) && Knows(id, spans[i]) && Value(id, spans[i]) is var now && now > Value(id, spans[i - 1])) all.Add(new(spans[i].From, what, (int)now));
        return [.. all.OrderBy(e => e.At)];
    }

    /// <summary>Das zuletzt gekaufte, so genau, wie es noch aufgezeichnet ist: in den letzten elf Minuten auf die Sekunde.</summary>
    public BoughtUpgrade? LastUpgrade()
    {
        for (int l = 0; l < Levels.Length; l++) if (Bought(Spans(FirstOf(l) * Levels[l].Seconds, l)) is { Count: > 0 } found) return found[^1];
        return null;
    }

    /// <summary>
    /// Die Abschnitte vor und nach einem Zeitpunkt, je so viele Sekunden lang oder einen Abschnitt, wenn der länger ist. Nach ihm darf es weniger sein, solange er erst kurz her ist.
    /// Ist er nur noch auf die Minute genau bekannt, zählt die Minute, in der er liegt, zu keiner Seite.
    /// </summary>
    public (List<Span> Before, List<Span> After) Around(long at, int seconds)
    {
        int l = LevelFor(at - seconds), step = Math.Max(seconds, Levels[l].Seconds);
        int grid = Levels[l].Seconds; long start = at / grid * grid, next = l == 0 ? at : start + grid;
        var all = Spans(start - step, l);
        return ([.. all.Where(s => s.From >= start - step && s.To <= start)], [.. all.Where(s => s.From >= next && s.To <= next + step)]);
    }
}
