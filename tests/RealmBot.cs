using Fabrik.Sim;

/// <summary>
/// Spielt eine Ebene so, wie es ein vernünftiger Mensch täte: schaut, woran der nächste Ort hängt, und baut das Günstigste, was dagegen hilft.
/// Daran sieht man, ob jede Karte zu schaffen ist, wie lange es dauert und welche Energien sich lohnen.
/// </summary>
sealed class RealmBot(World w, Layer layer)
{
    readonly Board _b = w.Realm[layer]!;
    public readonly Dictionary<StationKind, int> Built = new();
    public long Spent, WaitedForMoney;
    public string? Trouble;
    /// <summary>Diese Energien rührt er nicht an, um zu sehen, ob es auch ohne geht.</summary>
    public HashSet<StationKind> Avoid = new();
    string _last = "";
    public Action<string>? Log;

    bool Do(CommandType t, int a, int b = 0, int c = 0)
    {
        long before = w.Money;
        bool ok = w.Do(t, a, b, c: c + (int)layer) > 0;
        if (ok) Spent += Math.Max(0, before - w.Money);
        return ok;
    }

    IEnumerable<StationKind> Kinds => Stations.All.Where(s => s.Buildable && s.On.Contains(layer) && _b.IsUnlocked(s.Kind) && !Avoid.Contains(s.Kind)).Select(s => s.Kind);

    /// <summary>Ein Zug. Gibt zurück, ob etwas passiert ist.</summary>
    public bool Act()
    {
        foreach (var s in _b.Stations.Where(s => s.Kind == StationKind.Coal && _b.CanConvert(s)).ToList())
            if (Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert)) return Note("Kohle zu Wärmespeicher");
        foreach (var s in _b.Stations.Where(s => s.Kind == StationKind.Fusion && !s.Lit && s.Heat < 0).ToList()) Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Ignite);
        if (_b.Stations.Any(s => s.Kind == StationKind.SpacePort) && _b.CanLaunch && _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(_b.PeakMw) > _b.SkyMw && w.Money >= _b.LaunchCost)
            if (Do(CommandType.BoardAct, _b.Stations.First(s => s.Kind == StationKind.SpacePort).Cell, (int)Realm.Act.Launch)) return Note("Satellit");
        if (_b.AllBuilt) return Prepare();
        // Leitungen, die am Abend voll wären
        var full = _b.Lines.Where(l => l.Kind == LineKind.Power && l.Level < LineRules.Levels && l.EveningFlow >= l.Limit * 97L / 100 && l.Limit > 0).OrderBy(l => _b.LineCost(l.Kind, l.A, l.B, l.Level + 1)).FirstOrDefault();
        if (full != null && _b.Places.Any(p => p.Limit is PlaceLimit.NoPower or PlaceLimit.Evening))
        {
            if (Do(CommandType.BoardUpgradeLine, full.A, full.B)) return Note("Leitung ausgebaut");
            return Wait();
        }
        foreach (var p in _b.Places.Where(p => !p.Built).OrderBy(p => p.Limit == PlaceLimit.None ? 1 : 0).ThenBy(p => p.Index))
        {
            bool? done = p.Limit switch
            {
                PlaceLimit.None => false,
                PlaceLimit.NoLine => Connect(p),
                PlaceLimit.SecondLine => SecondLine(p),
                PlaceLimit.Average => Power(p, firm: false, clean: false),
                PlaceLimit.Dirty => Power(p, firm: false, clean: true),
                _ => Power(p, firm: true, clean: false),
            };
            if (done == null) return Wait();
            if (done == true) return true;
        }
        return false;
    }

    bool Wait() { WaitedForMoney++; return false; }
    bool Note(string what) { _last = what; Log?.Invoke($"{what}, Geld {w.Money:N0}"); return true; }

    /// <summary>Leitung zum nächsten Netz, notfalls über Umspannwerke. null = Geld fehlt.</summary>
    bool? Connect(Place p)
    {
        // Mit Bauplan braucht es am Anfang keine Leitung
        if (_b.CanCopy(p)) return w.Money >= _b.CopyCost(p) ? Do(CommandType.BoardCopy, p.Index) && Note("Bauplan für " + p.Name) : null;
        var net = _b.Places.Where(o => o != p && (o.Connected || o.IsHome)).Select(o => o.Cell).Concat(_b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)).Select(s => s.Cell)).ToList();
        return Reach(p.Cell, net, "Leitung zu " + p.Name);
    }

    bool? SecondLine(Place p)
    {
        var have = _b.Lines.Where(l => l.A == p.Cell || l.B == p.Cell).Select(l => l.A == p.Cell ? l.B : l.A).ToHashSet();
        var net = _b.Places.Where(o => o != p).Select(o => o.Cell).Concat(_b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)).Select(s => s.Cell))
            .Where(c => !have.Contains(c) && _b.Map.Distance(c, p.Cell) > LineRules.FreeCells * 150).ToList();
        return Reach(p.Cell, net, "Zweite Leitung zu " + p.Name);
    }

    bool? Reach(int from, List<int> net, string why)
    {
        if (net.Count == 0) return false;
        int to = net.OrderBy(c => _b.Map.Distance(c, from)).First();
        if (_b.Map.Distance(to, from) <= LineRules.MaxCells * 100)
        {
            if (!_b.CanJoin(LineKind.Power, from, to)) return false;
            return w.Money >= _b.LineCost(LineKind.Power, from, to) ? Do(CommandType.BoardJoin, from, to) && Note(why) : null;
        }
        // Umspannwerk auf dem Weg
        int steps = _b.Map.Distance(to, from) / 100;
        var hub = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.Hub, c) == BuildLimit.None && _b.Map.Distance(c, to) <= LineRules.MaxCells * 100)
            .OrderBy(c => _b.Map.Distance(c, from)).ThenBy(c => _b.Map.Distance(c, to)).FirstOrDefault(-1);
        if (hub < 0) { Trouble = $"kein Weg nach {from}"; return false; }
        long cost = _b.Quote(StationKind.Hub, hub).Cost;
        if (w.Money < cost) return null;
        return Do(CommandType.BoardBuild, hub, (int)StationKind.Hub) && Note("Umspannwerk für " + why);
    }

    bool? Power(Place p, bool firm, bool clean)
    {
        var best = new List<(double Score, long Cost, Func<bool> Go, string Name)>();
        void Add(double mw, long cost, Func<bool> go, string name) { if (mw > 0) best.Add((mw / Math.Max(cost, 1), cost, go, name)); }
        if (_b.CanCopy(p) && !clean) Add((long)p.Site.GoalMw * Board.CopyPercent / 100, _b.CopyCost(p), () => Do(CommandType.BoardCopy, p.Index), "Bauplan " + p.Name);
        foreach (var s in _b.Stations)
        {
            if (s.Level >= Math.Min(s.Spec.Levels, _b.MaxLevel) || clean && !s.Spec.Clean || Avoid.Contains(s.Kind)) continue;
            double now = Worth(s.Kind, s.Level, s.Cell, firm, s), then = Worth(s.Kind, s.Level + 1, s.Cell, firm, s);
            Add((then - now) * Near(p, s.Cell), _b.CostOf(s.Kind, s.Level + 1), () => Do(CommandType.BoardUpgrade, s.Cell), "Ausbau " + s.Spec.Name);
        }
        foreach (var k in Kinds)
        {
            var spec = k.Spec();
            if (clean && !spec.Clean || !spec.MakesPower) continue;
            (double score, int cell, long cost, double mw) top = (0, -1, 0, 0);
            for (int c = 0; c < _b.Map.Count; c++)
            {
                if (_b.Why(k, c) != BuildLimit.None) continue;
                var (cost, to) = _b.Quote(k, c);
                if (to < 0) continue;
                if (k == StationKind.Gas) cost += GasExtra(c);
                if (k == StationKind.Oil && !_b.Stations.Any(s => s.Kind == StationKind.OilRig)) cost += _b.CostOf(StationKind.OilRig);
                if (k == StationKind.Receiver) cost += _b.LaunchCost * _b.PeakMw(k) / ((long)Board.SatelliteMw * _b.Spec.Scale) + (_b.Stations.Any(s => s.Kind == StationKind.SpacePort) ? 0 : _b.CostOf(StationKind.SpacePort));
                double mw = Worth(k, 1, c, firm, null) * Near(p, c);
                if (mw / cost > top.score) top = (mw / cost, c, cost, mw);
            }
            if (top.cell >= 0) Add(top.mw, top.cost, () => Place(k, top.cell), spec.Name);
        }
        if (best.Count == 0) { Trouble = $"nichts hilft {p.Name} ({p.Limit})"; return false; }
        var pick = best.MaxBy(x => x.Score);
        if (w.Money < pick.Cost) return null;
        if (!pick.Go()) return false;
        return Note($"{pick.Name} für {p.Name} ({p.Limit})");
    }

    /// <summary>Ein Umweg über das halbe Land kostet Strom und Leitungen.</summary>
    double Near(Place p, int cell) => 1.0 / (1 + _b.Map.Distance(p.Cell, cell) / 2500.0);

    double Worth(StationKind k, int level, int cell, bool firm, Station? s)
    {
        double peak = _b.PeakMw(k, level), mean = k.Spec().IsStore ? 0 : peak * _b.MeanPercent(k, cell) / 100;
        double site = _b.SiteOf(k, cell) * _b.NeighbourPercent(k, cell) / 100_000.0;
        if (k == StationKind.Hydro) { mean = _b.PeakMw(k) / 2.0 * _b.SiteOf(k, cell) / 1000; return firm ? Math.Min(peak, mean * 3) : level == 1 ? mean : 0; }
        if (k == StationKind.Waste) { var t = _b.TownNear(cell); return t == null ? 0 : Math.Min(peak, t.DayMw * (2 + 2 * level) / 100); }
        if (k == StationKind.Geo) { var f = _b.Map.FieldOn(cell)!; double used = _b.Stations.Where(o => o != s && o.Kind == k && _b.Map.FieldOn(o.Cell) == f).Sum(_b.PeakMw); return Math.Max(0, Math.Min(peak, f.Max / 1200.0 - used)); }
        if (k == StationKind.Gas && s == null && GasLeft() < peak) return peak * 0.5;
        if (!firm) return k.IsFossil() ? mean * 0.6 : k == StationKind.Nuclear ? _b.DemandMw + 1000 > peak * 2.5 ? mean : 0 : mean;
        return k switch
        {
            StationKind.Wind => peak * site * 0.15, StationKind.Solar or StationKind.Tide or StationKind.Lightning => 0, StationKind.Updraft => peak * site * 0.6,
            StationKind.Kite => peak * 0.1, StationKind.Aurora => peak * 0.18,
            StationKind.Nuclear => _b.DemandMw + 1000 > peak * 2.5 ? peak : 0,
            StationKind.Algae => peak * 0.9 * _b.NeighbourPercent(k, cell) / 200,
            _ => k.Spec().IsStore ? Spare() > 0 ? Math.Min(peak, peak * k.Spec().StoreSeconds / 330) : 0 : peak,
        };
    }
    /// <summary>Speicher helfen nur, wenn im Schnitt etwas übrig ist.</summary>
    double Spare() => _b.Stations.Sum(s => (double)_b.MeanMw(s)) + _b.Places.Sum(_b.CopyMw) - _b.Places.Where(p => !p.IsHome).Sum(p => p.DayMw * Board.MeanLoad(p.Type) / 100.0) * 1.15;
    double GasLeft() => _b.Stations.Where(s => s.Kind == StationKind.GasWell).Sum(_b.WellMw) - _b.Stations.Where(s => s.Kind == StationKind.Gas).Sum(_b.PeakMw);

    int Well(int cell) => Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.GasWell, c) == BuildLimit.None && _b.Map.Distance(c, cell) <= LineRules.MaxCells * 100).OrderBy(c => _b.Map.Distance(c, cell)).FirstOrDefault(-1);
    long GasExtra(int cell) => Well(cell) is >= 0 and var c ? _b.CostOf(StationKind.GasWell) + _b.LineCost(LineKind.Pipe, cell, c) : long.MaxValue / 1000;

    bool Place(StationKind k, int cell)
    {
        if (k == StationKind.Oil && !_b.Stations.Any(s => s.Kind == StationKind.OilRig))
            for (int c = 0; c < _b.Map.Count; c++) if (Do(CommandType.BoardBuild, c, (int)StationKind.OilRig)) break;
        if (k == StationKind.Receiver && !_b.Stations.Any(s => s.Kind == StationKind.SpacePort))
            for (int c = 0; c < _b.Map.Count; c++) if (Do(CommandType.BoardBuild, c, (int)StationKind.SpacePort)) break;
        int well = k == StationKind.Gas ? Well(cell) : -1;
        if (!Do(CommandType.BoardBuild, cell, (int)k)) return false;
        if (well >= 0 && Do(CommandType.BoardBuild, well, (int)StationKind.GasWell)) Do(CommandType.BoardJoin, cell, well, 8);
        Built[k] = Built.GetValueOrDefault(k) + 1;
        return true;
    }

    int _tries;
    /// <summary>Alles steht, jetzt auf die Prüfung vorbereiten.</summary>
    bool Prepare()
    {
        if (_b.Exam == ExamState.Ready || _b.Exam == ExamState.Failed)
        {
            if (_b.Exam == ExamState.Failed && _tries > 0 && _repair < 6 * _tries)
            {
                bool? more = null;
                if (layer == Layer.Continent) foreach (var p in _b.Places.Where(p => !p.IsHome && _b.LinesTo(p) < 2 + _tries / 2)) if ((more = SecondLine(p)) != null) break;
                more ??= Power(_b.Places[1 + _repair % (_b.Places.Count - 1)], true, false);
                if (more != true) return Wait();
                _repair++;
                return true;
            }
            var weak = _b.Places.FirstOrDefault(p => !p.IsHome && !p.Firm);
            if (weak != null) return Power(weak, true, false) == true || Wait();
            if (layer == Layer.Continent && _b.Places.FirstOrDefault(p => !p.IsHome && _b.LinesTo(p) < 2) is { } lone) return SecondLine(lone) == true || Wait();
            _tries++; _repair = 0;
            return Do(CommandType.BoardExam, 0) && Note($"Prüfung, Versuch {_tries}");
        }
        return false;
    }
    int _repair;
    public int Tries => _tries;
}
