namespace Fabrik.Sim;

// Was bringt eine Region weiter, wenn man weggeht? Der Schnitt ihres letzten Tages, aber nie mehr, als so, wie sie jetzt dasteht,
// an einem Tag möglich ist. Sonst zahlte auch eine abgerissene Fabrik noch ewig.

public sealed partial class World
{
    /// <summary>Alles, was auf dem Gelände von dir ist oder schon geplant. Städte zählen nicht.</summary>
    internal bool HasBuildings => _cables.Count + _orders.Count > 0 || Array.Exists(_grid, e => e is { Kind: not EntityKind.City });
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
        LookAhead(); // sonst gälte noch die Kohle von Minen, die eben erst abgerissen wurden
        foreach (var p in _plants) p.Guess(this);
        foreach (var c in _cities) c.SetTime(DayTick);
        RefreshStores();
        SolveGrid();
    }

    /// <summary>
    /// So viel ist an einem Tag höchstens zu holen: Geld der Städte in $, Verkauf von Übrigem in $, Forschung in kW mal Tick.
    /// Kohle zählt nur, soweit die Minen nachkommen, Wind mit seinem Schnitt. Was nur in diesem Augenblick fehlt, zählt nicht: Dafür ist der Schnitt
    /// des letzten Tages da, die Grenze hier fängt nur ab, was nicht mehr steht. Deshalb im Zweifel lieber zu viel: Kohle und Turmhitze gehen
    /// dorthin, wo sie gebraucht werden, jede aber nur einmal.
    /// </summary>
    internal (long Cities, long Surplus, long Study) DayLimit()
    {
        int nets = _islandOf.Length == 0 ? 1 : _islandOf.Max() + 1;
        long[] coal = new long[nets], can = new long[nets];
        long bonus = 0;
        for (int i = 0; i < _sources.Count; i++) if (_sources[i].ReachesCity) (_sources[i] is Plant ? coal : can)[_islandOf[i]] += _sources[i].DayKw(this);
        // Vorräte, aus denen mehrere Netze schöpfen: je Netz höchstens so viel, alle zusammen höchstens Total
        var pools = new List<(long[] Most, long Total)> { (coal, coal.Sum() == 0 ? 0 : MinedKw(best: true)) };
        foreach (var t in _sunTowers)
        {
            var most = new long[nets];
            foreach (var s in t.Stores) if (s.ReachesCity) most[_islandOf[_sources.IndexOf(s)]] = t.DayHeatKw;
            pools.Add((most, t.DayHeatKw));
        }
        // Wer nur einen Vorrat hat, soll nicht leer ausgehen, weil ein anderer ihn unnötig anzapft: zuerst leeren, was die wenigsten erreichen, Kohle zuletzt
        pools = [.. pools.Skip(1).Append(pools[0]).OrderBy(p => p.Most.Count(kw => kw > 0))];
        foreach (var c in _cities) if (c.Connected && c.Contract is { } v) bonus += v.Bonus;
        // Reicht es nicht für alle, zählt der bessere Preis
        long[] use = new long[nets], pay = new long[nets];
        for (int i = 0; i < _cities.Count; i++)
        {
            if (!_cities[i].Connected) continue;
            int n = IslandOf(i), kw = _cities[i].DemandKw, deal = _cities[i].Contract?.Kw ?? 0;
            use[n] += kw + deal; pay[n] += (long)kw * _cities[i].Plan.DollarsPerMwh + (long)deal * (_cities[i].Contract?.Price ?? 0);
        }
        int[] order = [.. Enumerable.Range(0, nets).Where(n => use[n] > 0).OrderByDescending(n => pay[n] / use[n])];

        long paid = 0, sold = 0;
        long[] left = new long[nets], whole = new long[pools.Count]; long[][] each = [.. pools.Select(_ => new long[nets])];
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
            can.CopyTo(left, 0);
            for (int p = 0; p < pools.Count; p++) { whole[p] = pools[p].Total; pools[p].Most.CopyTo(each[p], 0); }
            foreach (int n in order) paid += Part(dealPay[n], deals[n], n);
            foreach (int n in order) paid += Part(housePay[n], houses[n], n);
            foreach (int n in order) sold += Take(long.MaxValue, n) * PowerRules.SurplusPrice; // das große Netz hängt an den Städten
        }
        return (paid * CityRules.DemandStep / RevenuePerDollar + bonus, sold * CityRules.DemandStep / RevenuePerDollar,
            can.Sum() + pools.Sum(p => Math.Min(p.Total, p.Most.Sum())) == 0 ? 0 : (long)_labs.Count * ResearchRules.LabKw * (Knows(Tech.Instruments) ? ResearchRules.LabPercent : 100) / 100 * DayTicks);

        long Take(long need, int n)
        {
            long got = Math.Min(need, left[n]); left[n] -= got;
            for (int p = 0; p < pools.Count && got < need; p++)
            {
                long more = Math.Min(need - got, Math.Min(whole[p], each[p][n]));
                got += more; whole[p] -= more; each[p][n] -= more;
            }
            return got;
        }
        long Part(long pay, long need, int n) => need == 0 ? 0 : pay * Take(need, n) / need;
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
