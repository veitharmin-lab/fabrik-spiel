namespace Fabrik.Sim;

// Was bringt eine Region weiter, wenn man weggeht? Der Schnitt ihres letzten Tages, aber nie mehr, als so, wie sie jetzt dasteht,
// an einem Tag möglich ist. Sonst zahlte auch eine abgerissene Fabrik noch ewig.

public sealed partial class World
{
    /// <summary>Alles, was auf dem Gelände von dir ist oder schon geplant. Städte zählen nicht.</summary>
    internal bool HasBuildings => _cables.Count + _pipes.Count + _orders.Count > 0 || Array.Exists(_grid, e => e is { Kind: not EntityKind.City });
    /// <summary>Eine leere Region, in der noch keine Stadt gewachsen ist. Dort wartet nichts auf dich, auch wenn kurz einmal Licht brannte.</summary>
    internal bool Untouched => !HasBuildings && _cities.TrueForAll(c => c.Steps <= c.FirstSteps);

    internal long CoalToCitiesHere => _cities.Sum(c => c.CoalGot);
    /// <summary>Kohle, die alle Regionen zusammen an Städte geliefert haben.</summary>
    public long CoalToCities => CoalToCitiesHere + Regions.CoalElsewhere;

    /// <summary>Seit dem letzten Umbau ist das Netz neu gerechnet. Davor passen Quellen und Netze nicht zusammen.</summary>
    internal bool Settled => !_dirty;
    /// <summary>
    /// Rechnet den Strom im selben Augenblick neu, ohne dass Zeit vergeht. Nötig nach einem Umbau und direkt nach dem Laden,
    /// und damit in beiden Fällen dasselbe herauskommt, immer von Grund auf.
    /// </summary>
    internal void Settle()
    {
        Rebuild();
        SettleWater(); // und Wasser aus Pumpen, die nicht mehr stehen, oder keines aus denen, die erst anlaufen
        LookAhead(); // sonst gälte noch die Kohle von Minen, die eben erst abgerissen wurden
        foreach (var p in _plants) p.Guess(this);
        foreach (var c in _cities) c.SetTime(DayTick);
        RefreshStores();
        SolveGrid();
    }

    /// <summary>
    /// So viel ist an einem Tag höchstens zu holen: Geld der Städte in $, Verkauf von Übrigem in $, Forschung in kW mal Tick.
    /// Kohle zählt nur, soweit die Minen nachkommen, Öl, soweit es aus dem Boden kommt, Wind mit seinem Schnitt. Was nur in diesem Augenblick fehlt, zählt nicht:
    /// Dafür ist der Schnitt des letzten Tages da, die Grenze hier fängt nur ab, was nicht mehr steht. Deshalb im Zweifel lieber zu viel: Kohle, Öl und
    /// Turmhitze gehen dorthin und werden dann verbraucht, wo und wann sie gebraucht werden, jede aber nur einmal.
    /// </summary>
    internal (long Cities, long Surplus, long Study) DayLimit()
    {
        const int steps = DayTicks / CityRules.DemandStep;
        int nets = _islandOf.Length == 0 ? 1 : _islandOf.Max() + 1;
        long[] can = new long[nets], coal = new long[nets];
        long bonus = 0;
        // Vorräte, aus denen mehrere Netze schöpfen: je Netz und Augenblick höchstens so viel, alle zusammen im Schnitt über den Tag höchstens Total
        var pools = new List<(long[] Most, long Total, bool Sells)>();
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is { ReachesCity: true } and not Burner) (_sources[i] is Plant ? coal : can)[_islandOf[i]] += _sources[i].DayKw(this);
        foreach (var t in _sunTowers)
        {
            var most = new long[nets];
            foreach (var s in t.Stores) if (s.ReachesCity) most[_islandOf[_sources.IndexOf(s)]] += s.MaxKw;
            pools.Add((most, t.DayHeatKw, false)); // Speicher verkaufen nichts, sie heben es auf
        }
        foreach (var pipe in _pipeNets) // alle Kraftwerke an einer Leitung teilen sich, was darin ankommt
        {
            if (pipe.Burners.Count == 0) continue;
            var most = new long[nets];
            foreach (var b in pipe.Burners) if (b.ReachesCity) most[_islandOf[_sources.IndexOf(b)]] += b.MaxKw;
            pools.Add((most, pipe.Burners.Sum(b => (long)b.SteadyKw), true));
        }
        pools.Add((coal, coal.Sum() == 0 ? 0 : MinedKw(best: true), true));
        // Wer nur einen Vorrat hat, soll nicht leer ausgehen, weil ein anderer ihn unnötig anzapft: zuerst leeren, was die wenigsten erreichen, Kohle zuletzt
        pools = [.. pools.OrderBy(p => p.Most.Count(kw => kw > 0))];
        foreach (var c in _cities) if (c.Connected && c.Contract is { } v) bonus += v.Bonus;

        // Was die Städte über den Tag brauchen. Reicht es nicht für alle, zählt der bessere Preis
        long[] deals = new long[nets], dealPay = new long[nets], use = new long[nets], pay = new long[nets]; long[,] houses = new long[steps, nets], housePay = new long[steps, nets];
        for (int i = 0; i < _cities.Count; i++)
        {
            var c = _cities[i];
            if (!c.Connected) continue;
            int n = IslandOf(i); long deal = c.Contract?.Kw ?? 0;
            deals[n] += deal; dealPay[n] += deal * (c.Contract?.Price ?? 0);
            use[n] += c.DemandKw + deal; pay[n] += (long)c.DemandKw * c.Plan.DollarsPerMwh + deal * (c.Contract?.Price ?? 0);
            for (int at = 0; at < steps; at++) { long kw = c.KwAtTime(at * CityRules.DemandStep); houses[at, n] += kw; housePay[at, n] += kw * c.Plan.DollarsPerMwh; }
        }
        int[] order = [.. Enumerable.Range(0, nets).Where(n => use[n] > 0).OrderByDescending(n => pay[n] / use[n])];

        long paid = 0, sold = 0;
        long[,] left = new long[steps, nets]; var open = new long[pools.Count, steps, nets]; long[] whole = [.. pools.Select(p => p.Total * steps)];
        for (int at = 0; at < steps; at++) foreach (int n in order) { left[at, n] = can[n]; for (int p = 0; p < pools.Count; p++) open[p, at, n] = pools[p].Most[n]; }
        foreach (int n in order) for (int at = 0; at < steps; at++) paid += Part(dealPay[n], deals[n], at, n);
        foreach (int n in order) for (int at = 0; at < steps; at++) paid += Part(housePay[at, n], houses[at, n], at, n);
        foreach (int n in order) for (int at = 0; at < steps; at++) sold += Take(long.MaxValue, at, n, sell: true) * PowerRules.SurplusPrice; // das große Netz hängt an den Städten
        return (paid * CityRules.DemandStep / RevenuePerDollar + bonus, sold * CityRules.DemandStep / RevenuePerDollar,
            can.Sum() + pools.Sum(p => Math.Min(p.Total, p.Most.Sum())) == 0 ? 0 : (long)_labs.Count * ResearchRules.LabKw * (Knows(Tech.Instruments) ? ResearchRules.LabPercent : 100) / 100 * DayTicks);

        long Take(long need, int at, int n, bool sell = false)
        {
            long got = Math.Min(need, left[at, n]); left[at, n] -= got;
            for (int p = 0; p < pools.Count && got < need; p++)
            {
                if (sell && !pools[p].Sells) continue;
                long more = Math.Min(need - got, Math.Min(whole[p], open[p, at, n]));
                got += more; whole[p] -= more; open[p, at, n] -= more;
            }
            return got;
        }
        long Part(long pay, long need, int at, int n) => need == 0 ? 0 : pay * Take(need, at, n) / need;
    }

    /// <summary>
    /// Braucht keinen Strom oder hängt an Masten, zu denen auch ein Kraftwerk, Wind oder Sonne gehört. Ob gerade genug kommt, ist eine Frage des Augenblicks.
    /// </summary>
    bool Powered(Entity e)
    {
        if (NeedKw(e) == 0) return true;
        if (e.Feeder?.Net is not { } net || _poleNets.IndexOf(net) is not (>= 0 and var at)) return false;
        for (int i = 0; i < _sources.Count; i++) if (_groupOf[_joints.Length + i] == GroupOfPoles(at) && (_sources[i].DayKw(this) > 0 || _sources[i] is SandStore { Heated: true })) return true;
        return false;
    }

    /// <summary>
    /// So viele Stück je Minute kann die Fabrik von jedem Teil höchstens machen, so wie sie jetzt dasteht: Minen, Öfen und Werke hintereinander,
    /// das schwächste Glied zählt. Teilen sich mehrere dieselben Vorräte, ist es in Wahrheit weniger.
    /// </summary>
    internal double[] MakesPerMinute()
    {
        var can = new double[FreightRules.Items]; var known = new bool[can.Length];
        if (!_yards.Exists(Powered)) return can; // ohne Bahnhof fährt nichts ab
        double Of(ItemType t)
        {
            int i = (int)t;
            if (known[i]) return can[i];
            known[i] = true; // kein Rezept braucht am Ende sich selbst
            double n = 0;
            foreach (var m in _miners) if (m.Ore == t && Powered(m)) n += MinerRate(m.Cells) * 60;
            if (t is ItemType.Coal or ItemType.Coke) foreach (var r in _refiners) n += (double)r.Runs * r.Spec.Coke / OilRules.CokeGrams * 60 * TicksPerSecond / OilRules.Hold; // Koks brennt genauso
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
