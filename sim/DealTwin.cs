namespace Fabrik.Sim;

// Was ein Vertrag wirklich bringt, lässt sich im laufenden Spiel nicht ablesen: Sein Strom fehlt vielleicht woanders. Deshalb läuft die Welt zweimal
// als Kopie weiter, einmal mit und einmal ohne ihn, sonst ist alles gleich. Der Unterschied im Kontostand ist genau das, was er zusätzlich bringt.
// Gerechnet wird auf Kopien und neben dem Spiel her, die echte Welt bleibt, wie sie ist.

/// <summary>Worum es geht.</summary>
public enum TwinCase : byte
{
    Offer,  // das Angebot annehmen oder nicht
    Runs,   // der laufende Vertrag oder keiner mehr
    More,   // den laufenden erweitern oder lassen, wie er ist
}

/// <summary>Ein Kontostand in beiden Welten, dazu was der Vertrag gezahlt hat. Alles seit Beginn der Rechnung.</summary>
/// <param name="With">Kontostand mit Vertrag</param>
/// <param name="Without">Kontostand ohne ihn</param>
/// <param name="Paid">für den Strom bezahlt</param>
/// <param name="Net">So viel mehr oder weniger brachte der übrige Strom, im Netz oder über die Fernleitung im Land</param>
/// <param name="Homes">So viel mehr oder weniger brachten die Häuser aller Städte, samt Prämien für neue Stadtlevel</param>
public readonly record struct TwinPoint(long With, long Without, long Paid, long Bonus, long Fines, long Net, long Homes)
{
    /// <summary>Das bringt der Vertrag zusätzlich.</summary>
    public long Gain => With - Without;
    /// <summary>Was sonst noch anders lief, zum Beispiel andere Verträge. Damit geht die Rechnung genau auf.</summary>
    public long Rest => Gain - Paid - Bonus + Fines - Net - Homes;
}

/// <summary>Das Ergebnis. Points hat einen Eintrag je Sekunde, der erste ist der Anfang.</summary>
/// <param name="Delivered">So viel bekommt die Stadt in jeder Sekunde aus dem Vertrag, in kW</param>
/// <param name="FailsAt">In dieser Sekunde fiele er zum ersten Mal länger als erlaubt aus, -1 heißt nie</param>
/// <param name="ShortKw">So viel fehlte ihm dabei</param>
/// <param name="HomesKw">So viel Strom bekommen die Häuser aller Städte mit ihm im Durchschnitt, in kW</param>
/// <param name="HomesKwWithout">und so viel ohne ihn</param>
/// <param name="StartKw">So viel Strom ist am Anfang im Netz dieser Stadt möglich. Was nur andere Netze betrifft, hat mit ihrem Vertrag nichts zu tun</param>
/// <param name="EndKw">und so viel am Ende mit ihm</param>
/// <param name="CoalAt">Kraftwerken in ihrem Netz geht die Kohle aus, und es bleibt deutlich weniger möglich: In dieser Sekunde ist die Hälfte des Rückgangs erreicht. -1 heißt, das passiert nicht</param>
/// <param name="CoalAnyway">Das passiert auch ohne ihn</param>
/// <param name="GrowthKw">So viel größer oder kleiner sind alle Städte am Ende mit ihm, gemessen am Bedarf ihrer Häuser</param>
public sealed record TwinResult(TwinCase Case, int City, long Tick, int Kw, int Price, IReadOnlyList<TwinPoint> Points, IReadOnlyList<int> Delivered, int FailsAt, int ShortKw, int HomesKw, int HomesKwWithout, int StartKw, int EndKw, int CoalAt, bool CoalAnyway, int GrowthKw)
{
    public int Seconds => Points.Count - 1;
    public TwinPoint End => Points[^1];
}

public static class DealTwin
{
    /// <summary>Ein ganzer Tag: So lange dauert es bis zum ersten Bonus.</summary>
    public const int DaySeconds = World.DayTicks / World.TicksPerSecond;

    /// <summary>Die Kopie für Run. Nur das hier braucht die echte Welt, es geht schnell, und danach darf sie weiterlaufen.</summary>
    public static string Copy(World w) => System.Text.Json.JsonSerializer.Serialize(w.ToData(true, past: false));

    /// <summary>Gibt es hier etwas zu vergleichen?</summary>
    public static TwinCase? CaseOf(City c, bool more = false) => c.Contract == null ? c.Offer is { Fits: true } ? TwinCase.Offer : null : !more ? TwinCase.Runs : c.Offer is { Fits: true } ? TwinCase.More : null;

    /// <summary>
    /// Lässt beide Welten laufen, ohne dass jemand etwas baut. Null, wenn die Kopie den Vertrag nicht schließen kann, zum Beispiel weil sich gerade etwas geändert hat.
    /// Darf neben dem Spiel in einem eigenen Thread laufen.
    /// </summary>
    public static TwinResult? Run(string copy, int city, TwinCase kind, int seconds = DaySeconds, CancellationToken stop = default)
    {
        World with = SaveGame.Read(copy), without = SaveGame.Read(copy);
        with.DropUnpaid(); without.DropUnpaid(); // sonst kaufte die reichere Welt mehr Bauplan, und der Kauf sähe aus wie ein Verlust durch den Vertrag
        if (city < 0 || city >= with.Cities.Count || with.Cities[city].Contract == null != (kind == TwinCase.Offer)) return null;
        if (kind == TwinCase.Runs) without.DropDeal(city);
        else
        {
            with.Step(); without.Step(); // Angebote gibt es nach dem Laden erst mit dem ersten Tick
            if (!with.TrySign(city)) return null;
        }
        long tick = with.Tick; var deal = with.Cities[city].Contract!; int kw = deal.Kw, price = deal.Price;
        Side a = new(with, city, seconds), b = new(without, city, seconds);
        Parallel.Invoke(new ParallelOptions { CancellationToken = stop }, () => a.Run(stop), () => b.Run(stop));
        stop.ThrowIfCancellationRequested();

        var points = new TwinPoint[seconds + 1];
        for (int i = 0; i <= seconds; i++)
        {
            long net = a.Net[i] - b.Net[i];
            points[i] = new(a.Money[i], b.Money[i], a.Paid[i] - b.Paid[i], a.Bonus[i] - b.Bonus[i], a.Fines[i] - b.Fines[i], net, a.Homes[i] - b.Homes[i]);
            if (Math.Abs(points[i].Rest) <= 2) points[i] = points[i] with { Net = net + points[i].Rest }; // jede Einnahme zählt nur ganze Dollar, das ist nur der Rest davon
        }
        return new(kind, city, tick, kw, price, points, a.Kw, a.FailsAt, a.ShortKw, a.MeanKw, b.MeanKw, a.StartKw, a.EndKw, a.CoalAt, b.CoalAt >= 0, a.SizeKw - b.SizeKw);
    }

    /// <summary>Eine der beiden Welten.</summary>
    sealed class Side(World w, int city, int seconds)
    {
        public readonly long[] Money = new long[seconds + 1], Paid = new long[seconds + 1], Bonus = new long[seconds + 1], Fines = new long[seconds + 1], Net = new long[seconds + 1], Homes = new long[seconds + 1];
        public readonly int[] Kw = new int[seconds + 1], Possible = new int[seconds + 1];
        public int FailsAt = -1, ShortKw, SizeKw, MeanKw, StartKw, EndKw, CoalAt = -1;

        public void Run(CancellationToken stop)
        {
            long homes = 0; int dry = 0;
            Note(0);
            for (int i = 1; i <= seconds && !stop.IsCancellationRequested; i++)
            {
                for (int t = 0; t < World.TicksPerSecond; t++) w.Step();
                Note(i); homes += w.SuppliedKw - w.Cities.Sum(c => (long)(c.Contract?.SuppliedKw ?? 0));
                if (i == 1) (StartKw, dry) = w.NetOf(city); // gleich nach dem Laden ist das Netz noch nicht gerechnet
                Possible[i] = w.NetOf(city).Kw;
                if (FailsAt < 0 && w.Cities[city].Contract is { Lacking: true } c) (FailsAt, ShortKw) = (i, c.Kw - c.SuppliedKw);
            }
            (SizeKw, MeanKw) = (w.Cities.Sum(c => c.DayKw), (int)(homes / seconds));
            (EndKw, int still) = w.NetOf(city);
            if (still > dry && EndKw < StartKw * 0.9) CoalAt = Array.FindIndex(Possible, 1, kw => kw <= (StartKw + EndKw) / 2);
        }

        void Note(int i)
        {
            var c = w.Cities[city];
            (Money[i], Paid[i], Bonus[i], Fines[i], Net[i]) = (w.Money, c.DealPaid, c.DealBonus, c.DealFines, w.SurplusIncome + w.Realm.Balance);
            Kw[i] = c.Contract?.SuppliedKw ?? 0;
            Homes[i] = w.Cities.Sum(o => o.Revenue - o._dealPaid) / World.RevenuePerDollar + w.LevelBonus;
        }
    }
}

public sealed partial class World
{
    /// <summary>Nur für die Vergleichsrechnung: Der Vertrag ist weg, als hätte es ihn ab jetzt nicht mehr gegeben, und es kommt auch kein neuer. Im Spiel kostet eine Kündigung Vertrauen, das ist TryCancel. Die Strafe, die dort in der Schonfrist fällig wird, zählt auch hier.</summary>
    internal void DropDeal(int city)
    {
        var c = _cities[city];
        if (c.Contract is { ShortTicks: > 0, Failing: false } late) PayFine(c, late);
        (c.Contract, c.Offer, c.NoOfferUntil) = (null, null, long.MaxValue);
        CountDeals(); _gridDirty = true;
    }

    /// <summary>Was im Kabelnetz dieser Stadt möglich ist, und wie vielen Kraftwerken darin die Kohle fehlt.</summary>
    internal (int Kw, int Dry) NetOf(int city)
    {
        if (!_cities[city].Connected || _islandOf.Length != _sources.Count + _cities.Count) return (0, 0);
        int net = IslandOf(city), kw = _cities[city].NetFreeKw, dry = 0;
        for (int i = 0; i < _sources.Count; i++) if (_islandOf[i] == net) { kw += _sources[i].LoadKw; if (_sources[i] is Plant { Limit: PlantLimit.NoCoal }) dry++; }
        return (kw, dry);
    }

    /// <summary>Nur für die Vergleichsrechnung: Was im Bauplan noch auf Geld wartet, wird nicht gebaut.</summary>
    internal void DropUnpaid() { foreach (var o in _orders.ToArray()) if (o.Unpaid) Drop(o); }
}
