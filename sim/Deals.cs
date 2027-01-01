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
    void LoadDealMoney(long[]? v) { if (v is { Length: >= 3 }) (_dealPaid, DealBonus, DealFines) = (v[0], v[1], v[2]); }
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

    /// <summary>So viele Ticks muss noch Strom fehlen, bis die nächste Strafe fällig wird. Zählt nur, während etwas fehlt.</summary>
    public static int TicksToFine(Contract c) => c.Failing
        ? ContractRules.FineEvery - (c.ShortTicks - ContractRules.GraceTicks) % ContractRules.FineEvery
        : ContractRules.GraceTicks - c.ShortTicks;

    /// <summary>Und so viel kostet sie dann. Weniger als vereinbart, wenn kaum Geld da ist.</summary>
    public long NextFine(Contract c) => Math.Clamp(Money - PlantReserve, 0, c.Fine);

    /// <summary>So lange muss der Strom noch fließen, bis der Ausfall vorbei ist.</summary>
    public static int TicksToSteady(Contract c) => Math.Max(0, ContractRules.SteadyTicks - c.Steady);
}
