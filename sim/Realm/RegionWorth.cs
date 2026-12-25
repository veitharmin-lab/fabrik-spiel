namespace Fabrik.Sim;

// Was bringt eine Region weiter, wenn man weggeht? Der Schnitt ihres letzten Tages, aber nie mehr, als so, wie sie jetzt dasteht,
// an einem Tag möglich ist. Sonst zahlte auch eine abgerissene Fabrik noch ewig.

public sealed partial class World
{
    /// <summary>Alles, was auf dem Gelände von dir ist oder schon geplant. Städte zählen nicht.</summary>
    internal bool HasBuildings => _cables.Count + _pipes.Count + _orders.Count > 0 || Array.Exists(_grid, e => e is { Kind: not EntityKind.City });
    /// <summary>Eine leere Region ohne Städte, die je Strom bekamen. Dort wartet nichts auf dich.</summary>
    internal bool Untouched => !HasBuildings && _cities.TrueForAll(c => c.Revenue == 0);

    /// <summary>Kohle, die alle Regionen zusammen an Städte geliefert haben.</summary>
    public long CoalToCities => _cities.Sum(c => c.CoalGot) + Regions.CoalElsewhere;

    /// <summary>Seit dem letzten Umbau ist das Netz neu gerechnet. Davor passen Quellen und Netze nicht zusammen.</summary>
    internal bool Settled => !_dirty;
    /// <summary>
    /// Rechnet den Strom im selben Augenblick neu, ohne dass Zeit vergeht. Nötig nach einem Umbau und direkt nach dem Laden,
    /// und damit in beiden Fällen dasselbe herauskommt, immer von Grund auf.
    /// </summary>
    internal void Settle()
    {
        Rebuild();
        foreach (var p in _plants) p.Guess(this);
        foreach (var c in _cities) c.SetTime(DayTick);
        RefreshStores();
        SolveGrid();
    }

    /// <summary>
    /// So viel ist an einem Tag höchstens zu holen: Geld der Städte in $, Verkauf von Übrigem in $, Forschung in kW mal Tick.
    /// Städte mit Lücken zählen nur so weit, wie sie gerade versorgt sind, Kohle nur, soweit die Minen nachkommen, Wind mit seinem Schnitt.
    /// </summary>
    internal (long Cities, long Surplus, long Study) DayLimit()
    {
        int nets = _islandOf.Length + 1;
        long[] coal = new long[nets], can = new long[nets];
        long all = 0, bonus = 0;
        for (int i = 0; i < _sources.Count; i++)
        {
            if (!_sources[i].ReachesCity) continue;
            int kw = _sources[i].DayKw(this);
            if (_sources[i] is Plant) { coal[_islandOf[i]] += kw; all += kw; } else can[_islandOf[i]] += kw;
        }
        long mined = all == 0 ? 0 : Math.Min(all, MinedKw());
        for (int n = 0; n < nets; n++) if (all > 0) can[n] += coal[n] * mined / all;
        foreach (var c in _cities) if (c.Contract is { } v && v.SuppliedKw >= v.Kw) bonus += v.Bonus;

        long paid = 0, sold = 0;
        long[] deals = new long[nets], houses = new long[nets], dealPay = new long[nets], housePay = new long[nets];
        for (int at = 0; at < DayTicks; at += CityRules.DemandStep)
        {
            Array.Clear(deals); Array.Clear(houses); Array.Clear(dealPay); Array.Clear(housePay);
            for (int i = 0; i < _cities.Count; i++)
            {
                var c = _cities[i]; int n = IslandOf(i);
                if (!c.Connected) continue;
                long kw = c.KwAtTime(at), deal = c.Contract?.Kw ?? 0;
                if (!c.OnWind) { if (!c.FullyLit) kw = Math.Min(kw, c.SuppliedKw); deal = c.Contract?.SuppliedKw ?? 0; } // eine Flaute geht vorbei, dort begrenzt nur der Schnitt
                deals[n] += deal; dealPay[n] += deal * (c.Contract?.Price ?? 0);
                houses[n] += kw; housePay[n] += kw * c.Plan.DollarsPerMwh;
            }
            for (int n = 0; n < nets; n++)
            {
                long left = can[n];
                paid += Part(dealPay[n], deals[n], ref left) + Part(housePay[n], houses[n], ref left);
                sold += left * PowerRules.SurplusPrice;
            }
        }
        return (paid * CityRules.DemandStep / RevenuePerDollar + bonus, sold * CityRules.DemandStep / RevenuePerDollar,
            can.Sum() == 0 ? 0 : (long)_labs.Count * ResearchRules.LabKw * (Knows(Tech.Instruments) ? ResearchRules.LabPercent : 100) / 100 * DayTicks);

        static long Part(long pay, long need, ref long left)
        {
            if (need <= left) { left -= need; return pay; }
            long part = pay * left / need; left = 0;
            return part;
        }
    }

    /// <summary>Wer geht, bevor die Abschlussaufgabe geschafft ist, fängt den Tag später neu an.</summary>
    internal void BreakFinale()
    {
        if (!FinaleDone) (FinaleClean, _finaleShort, _finaleSteady) = (0, ContractRules.GraceTicks, 0);
    }
}
