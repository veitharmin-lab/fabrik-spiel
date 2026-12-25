namespace Fabrik.Sim;

// Was bringt eine Region weiter, wenn man weggeht? Der Schnitt ihres letzten Tages, aber nie mehr, als so, wie sie jetzt dasteht,
// an einem Tag möglich ist. Sonst zahlte auch eine abgerissene Fabrik noch ewig.

public sealed partial class World
{
    /// <summary>Alles, was auf dem Gelände von dir ist oder schon geplant. Städte zählen nicht.</summary>
    internal bool HasBuildings => _cables.Count + _orders.Count > 0 || Array.Exists(_grid, e => e is { Kind: not EntityKind.City });
    /// <summary>Eine leere Region ohne Städte, die je Strom oder Kohle bekamen. Dort wartet nichts auf dich.</summary>
    internal bool Untouched => !HasBuildings && _cities.TrueForAll(c => c.Revenue == 0 && c.CoalGot == 0);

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
        RefreshBatteries();
        SolveGrid();
    }

    /// <summary>
    /// So viel ist an einem Tag höchstens zu holen: Geld der Städte in $, Verkauf von Übrigem in $, Forschung in kW mal Tick.
    /// Kohle zählt nur, soweit die Minen nachkommen, Wind mit seinem Schnitt. Was nur in diesem Augenblick fehlt, zählt nicht: Dafür ist der Schnitt
    /// des letzten Tages da, die Grenze hier fängt nur ab, was nicht mehr steht.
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
        long mined = all == 0 ? 0 : Math.Min(all, MinedKw(best: true));
        for (int n = 0; n < nets; n++) if (all > 0) can[n] += coal[n] * mined / all;
        foreach (var c in _cities) if (c.Connected && c.Contract is { } v) bonus += v.Bonus;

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

    /// <summary>Braucht keinen Strom oder hängt an einem Mast. Ob gerade genug kommt, ist eine Frage des Augenblicks.</summary>
    bool Powered(Entity e) => NeedKw(e) == 0 || e.Feeder != null;

    /// <summary>
    /// So viele Stück je Minute kann die Fabrik von jedem Teil höchstens machen, so wie sie jetzt dasteht: Minen, Öfen und Werke hintereinander,
    /// das schwächste Glied zählt. Teilen sich mehrere dieselben Vorräte, ist es in Wahrheit weniger.
    /// </summary>
    internal double[] MakesPerMinute()
    {
        var can = new double[FreightRules.Items]; var known = new bool[can.Length];
        double Of(ItemType t)
        {
            int i = (int)t;
            if (known[i]) return can[i];
            known[i] = true; // kein Rezept braucht am Ende sich selbst
            double n = 0;
            foreach (var m in _miners) if (m.Ore == t && Powered(m)) n += MinerRate(m.Cells) * 60;
            foreach (var spec in WorksSpec.All)
                foreach (var r in spec.Recipes)
                {
                    if (r.Out != t || _works.Count(m => m.Kind == spec.Kind && Powered(m)) is var count && count == 0) continue;
                    double times = count * 60 / r.Seconds;
                    foreach (var part in r.In) times = Math.Min(times, Of(part.Item) / part.Count);
                    n += times * r.Count;
                }
            return can[i] = n;
        }
        for (int i = 0; i < can.Length; i++) Of((ItemType)i);
        return can;
    }

    /// <summary>Wer geht, bevor die Abschlussaufgabe geschafft ist, fängt den Tag später neu an.</summary>
    internal void BreakFinale()
    {
        if (!FinaleDone) (FinaleClean, _finaleShort, _finaleSteady) = (0, ContractRules.GraceTicks, 0);
    }
}
