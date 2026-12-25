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
        if (w.Money < _saveFor && w.Tick < _saveUntil) return Wait();
        _saveFor = 0;
        foreach (var s in _b.Stations.Where(s => s.Kind == StationKind.Coal && _b.CanConvert(s)).ToList())
            if (Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert)) return Note("Kohle zu Wärmespeicher");
        if (!_b.Stations.Any(s => s.Heat >= 0) && _b.Stations.FirstOrDefault(s => s.Kind == StationKind.Fusion && !s.Lit) is { } cold && SpareNow() > _b.IgnitionMw(cold)) Do(CommandType.BoardAct, cold.Cell, (int)Realm.Act.Ignite);
        if (_b.Stations.Any(s => s.Kind == StationKind.SpacePort) && _b.CanLaunch && _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(_b.PeakMw) > _b.SkyMw && w.Money >= _b.LaunchCost)
            if (Do(CommandType.BoardAct, _b.Stations.First(s => s.Kind == StationKind.SpacePort).Cell, (int)Realm.Act.Launch)) return Note("Satellit");
        if (_b.Places.Any(p => p.Limit == PlaceLimit.FullLine) || _b.AllBuilt)
        {
            bool dark = _b.Places.Any(p => p.Connected && !p.FullyLit);
            var full = _b.Lines.Where(l => l.Kind == LineKind.Power && l.Level < LineRules.Levels && l.Limit > 0 && Math.Max(l.EveningFlow, dark ? Math.Abs(l.Flow) : 0) >= l.Limit * 97L / 100).OrderBy(l => _b.LineCost(l.Kind, l.A, l.B, l.Level + 1)).FirstOrDefault();
            if (full != null) return Do(CommandType.BoardUpgradeLine, full.A, full.B) ? Note("Leitung ausgebaut") : Wait();
        }
        if (_b.AllBuilt) return Prepare();
        foreach (var p in _b.Places.Where(p => !p.Built).OrderBy(p => p.Limit == PlaceLimit.None ? 1 : 0).ThenBy(p => p.Index))
        {
            bool? done = p.Limit switch
            {
                PlaceLimit.None => false,
                PlaceLimit.NoLine => Connect(p),
                PlaceLimit.SecondLine => SecondLine(p),
                PlaceLimit.FullLine => Power(p, Need.Firm, near: true),
                PlaceLimit.Average => Power(p, Need.Mean),
                PlaceLimit.Dirty => Power(p, Need.Clean),
                _ => Power(p, Lacking()),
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
        var mine = Around(p.Cell);
        var net = _b.Places.Where(o => o != p && (o.Connected || o.IsHome)).Select(o => o.Cell).Concat(_b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)).Select(s => s.Cell)).Where(c => !mine.Contains(c)).ToList();
        return Reach(p.Cell, net, "Leitung zu " + p.Name);
    }

    /// <summary>Alles, was schon mit diesem Feld verbunden ist.</summary>
    HashSet<int> Around(int cell)
    {
        var all = new HashSet<int> { cell }; var queue = new Queue<int>(all);
        while (queue.TryDequeue(out int at)) foreach (var l in _b.Lines) if (l.Kind == LineKind.Power && (l.A == at || l.B == at) && all.Add(l.A == at ? l.B : l.A)) queue.Enqueue(l.A == at ? l.B : l.A);
        return all;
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
        long cost = _b.Quote(StationKind.Hub, hub).Cost + _b.LineCost(LineKind.Power, hub, to);
        if (w.Money < cost) return null;
        if (!Do(CommandType.BoardBuild, hub, (int)StationKind.Hub)) return false;
        Do(CommandType.BoardJoin, hub, to);
        return Note("Umspannwerk für " + why);
    }

    /// <summary>Was fehlt: Energie im Schnitt, saubere Energie, Leistung am Abend oder Leistung, die einen ganzen Tag durchhält.</summary>
    enum Need { Mean, Clean, Firm, Steady }

    /// <summary>Schaut auf die Vorschau: Fehlt über den Tag mehr, als übrig ist, helfen keine Speicher.</summary>
    Need Lacking(bool exam = false)
    {
        var day = _b.Outlook(60, exam);
        double missing = day.Average(a => (double)a.Missing), spare = day.Average(a => (double)a.Spare);
        return missing > spare * 0.6 ? Need.Steady : Need.Firm;
    }
    bool Holds(bool exam) => _b.Outlook(60, exam).Count(a => a.Missing > 0) == 0;
    /// <summary>Wie voll die Speicher sind, 0 bis 1.</summary>
    double Filled => _b.Stations.Where(s => s.Spec.IsStore).Sum(s => (double)_b.StoreRoom(s)) is > 0 and var room ? _b.Stations.Where(s => s.Spec.IsStore).Sum(s => (double)s.Stock) / room : 1;
    double SpareNow() => _b.Stations.Sum(s => (double)(s.Can - s.Load)) + _b.Places.Sum(p => _b.CopyMw(p) - p.CopyLoad + (p.Own ? p.OfferMw - p.TakenMw : 0));

    bool? Power(Place p, Need need, bool near = false)
    {
        bool firm = need is Need.Firm or Need.Steady, clean = need == Need.Clean;
        var best = new List<(double Score, long Cost, Func<bool> Go, string Name)>();
        void Add(double mw, long cost, Func<bool> go, string name) { if (mw > 0) best.Add((mw / Math.Max(cost, 1), cost, go, name)); }
        if (_b.CanCopy(p) && !clean) Add((long)p.Site.GoalMw * Board.CopyPercent / 100, _b.CopyCost(p), () => Do(CommandType.BoardCopy, p.Index), "Bauplan " + p.Name);
        foreach (var s in _b.Stations)
        {
            if (s.Level >= Math.Min(s.Spec.Levels, _b.MaxLevel) || clean && !s.Spec.Clean || need == Need.Steady && s.Spec.IsStore || Avoid.Contains(s.Kind)) continue;
            double now = Worth(s.Kind, s.Level, s.Cell, firm, s), then = Worth(s.Kind, s.Level + 1, s.Cell, firm, s);
            Add((then - now) * Near(p, s.Cell, clean || near), _b.CostOf(s.Kind, s.Level + 1), () => Do(CommandType.BoardUpgrade, s.Cell), "Ausbau " + s.Spec.Name);
        }
        foreach (var k in Kinds)
        {
            var spec = k.Spec();
            if (clean && !spec.Clean || !spec.MakesPower || need == Need.Steady && spec.IsStore) continue;
            if (k == StationKind.Fusion && (_b.Stations.Any(o => o.Kind == k && !o.Lit) || SpareNow() < _b.PeakMw(k) * 0.45)) continue;
            (double score, int cell, long cost, double mw) top = (0, -1, 0, 0);
            for (int c = 0; c < _b.Map.Count; c++)
            {
                if (_b.Why(k, c) != BuildLimit.None) continue;
                var (cost, to) = _b.Quote(k, c);
                if (to < 0) continue;
                if (k == StationKind.Gas) { if (Well(c) < 0) continue; cost += GasExtra(c); }
                if (k == StationKind.Oil && OilLeft() < _b.PeakMw(k)) { if (!OilCells.Any()) continue; cost += _b.CostOf(StationKind.OilRig); }
if (k == StationKind.Receiver) cost += (long)((double)_b.LaunchCost * _b.PeakMw(k) / SatMw) + (SkyRoom < _b.PeakMw(k) ? _b.CostOf(StationKind.SpacePort) : 0);
                double mw = Worth(k, 1, c, firm, null) * Near(p, c, clean || near);
                if (mw / cost > top.score) top = (mw / cost, c, cost, mw);
            }
            if (top.cell >= 0) Add(top.mw, top.cost, () => Place(k, top.cell), spec.Name);
        }
        if (best.Count == 0 && firm) return Power(p, Need.Mean);
        if (best.Count == 0) { Trouble = $"nichts hilft {p.Name} ({p.Limit}, {need})"; Log?.Invoke(Trouble); return false; }
        var pick = best.MaxBy(x => x.Score);
        if (w.Money < pick.Cost) { (_saveFor, _saveUntil) = (pick.Cost, w.Tick + 40 * World.TicksPerSecond); return null; }
        if (!pick.Go()) { Trouble = $"{pick.Name} ging nicht"; Log?.Invoke(Trouble); return false; }
        return Note($"{pick.Name} für {p.Name} ({p.Limit})");
    }

    /// <summary>Ein Umweg über das halbe Land kostet Strom und Leitungen.</summary>
    double Near(Place p, int cell, bool clean = false) => 1.0 / (1 + _b.Map.Distance(p.Cell, cell) / (clean ? 500.0 : 2500.0));

    double Worth(StationKind k, int level, int cell, bool firm, Station? s)
    {
        double peak = _b.PeakMw(k, level), mean = k.Spec().IsStore ? 0 : peak * _b.MeanPercent(k, cell) / 100;
        double site = _b.SiteOf(k, cell) * _b.NeighbourPercent(k, cell) / 100_000.0;
        if (k == StationKind.Hydro) { mean = _b.PeakMw(k) / 2.0 * _b.SiteOf(k, cell) / 1000; return firm ? Math.Min(peak, mean * 3) : level == 1 ? mean : 0; }
        if (k == StationKind.Waste) { var t = _b.TownNear(cell); return t == null ? 0 : Math.Min(peak, t.DayMw * (2 + 2 * level) / 100); }
        if (k == StationKind.Geo) { var f = _b.Map.FieldOn(cell)!; double used = _b.Stations.Where(o => o != s && o.Kind == k && _b.Map.FieldOn(o.Cell) == f).Sum(_b.PeakMw); return Math.Max(0, Math.Min(peak, f.Max / 1200.0 - used)); }
        if (k == StationKind.Gas && s == null && GasLeft() < peak) return peak * 0.5;
        if (k == StationKind.Receiver && s != null && level > s.Level) peak = mean = Math.Min(peak, _b.PeakMw(s) + Math.Max(0, SkyRoom)) * 0.5; // die Satelliten kosten auch
        if (k == StationKind.Oil && s != null) peak = level == s.Level ? peak : Math.Min(peak, _b.PeakMw(s) + Math.Max(0, OilLeft()));
        if (k == StationKind.Gas && s != null && level > s.Level) peak = Math.Min(peak, _b.PeakMw(s) + Math.Max(0, GasLeft()));
        if (k == StationKind.Nuclear && Constant() + peak - (s != null ? _b.PeakMw(s) : 0) > _b.DemandMw * 0.65) peak = mean = s != null && level == s.Level ? peak : s != null ? _b.PeakMw(s) : 0;
        if (!firm) return k.IsFossil() ? mean * 0.6 : mean;
        return k switch
        {
            StationKind.Wind => peak * site * 0.15, StationKind.Solar or StationKind.Tide or StationKind.Lightning => 0, StationKind.Updraft => peak * site * 0.6,
            StationKind.Kite => peak * 0.1, StationKind.Aurora => peak * 0.09, StationKind.Receiver => peak * 0.1,
            StationKind.Algae => peak * 0.9 * _b.NeighbourPercent(k, cell) / 200,
            _ => k.Spec().IsStore ? Spare() > 0 && Filled > 0.35 ? Math.Min(peak, peak * k.Spec().StoreSeconds / 330) : 0 : peak,
        };
    }
    /// <summary>Speicher helfen nur, wenn im Schnitt etwas übrig ist.</summary>
    double Spare() => _b.Stations.Sum(s => (double)_b.MeanMw(s)) + _b.Places.Sum(_b.CopyMw) - _b.Places.Where(p => !p.IsHome).Sum(p => p.DayMw * Board.MeanLoad(p.Type) / 100.0) * 1.15;
    long SatMw => (long)Board.SatelliteMw * _b.Spec.Scale;
    /// <summary>So viel Strom aus dem All kann mit den jetzigen Bahnhöfen noch dazukommen, für das es keinen Empfänger gibt.</summary>
    double SkyRoom => (double)_b.Stations.Count(s => s.Kind == StationKind.SpacePort) * Board.SatellitesPerPort * SatMw - _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(s => (double)_b.PeakMw(s));
    double Constant() => _b.Stations.Where(s => s.Spec.Merit == Merit.Constant).Sum(s => (double)_b.PeakMw(s));
    double OilLeft() => _b.Stations.Where(s => s.Kind == StationKind.OilRig).Sum(_b.RigMw) - _b.Stations.Where(s => s.Kind == StationKind.Oil).Sum(s => (double)_b.PeakMw(s));
    IEnumerable<int> OilCells => Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.OilRig, c) == BuildLimit.None);
    double GasLeft() => _b.Stations.Where(s => s.Kind == StationKind.GasWell).Sum(_b.WellMw) - _b.Stations.Where(s => s.Kind == StationKind.Gas).Sum(_b.PeakMw);

    int Well(int cell) => Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.GasWell, c) == BuildLimit.None && _b.Map.Distance(c, cell) <= LineRules.MaxCells * 100).OrderBy(c => _b.Map.Distance(c, cell)).FirstOrDefault(-1);
    long GasExtra(int cell) => Well(cell) is >= 0 and var c ? _b.CostOf(StationKind.GasWell) + _b.LineCost(LineKind.Pipe, cell, c) : long.MaxValue / 1000;

    bool Place(StationKind k, int cell)
    {
        if (k == StationKind.Oil && OilLeft() < _b.PeakMw(k)) foreach (int c in OilCells.Take(1).ToList()) Do(CommandType.BoardBuild, c, (int)StationKind.OilRig);
        if (k == StationKind.Receiver && SkyRoom < _b.PeakMw(k))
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
                more ??= Power(_b.Places[1 + _repair % (_b.Places.Count - 1)], Lacking(true));
                if (more != true) return Wait();
                _repair++;
                return true;
            }
            var weak = _b.Places.FirstOrDefault(p => !p.IsHome && !p.Firm);
            if (weak != null) return Power(weak, Need.Firm) == true || Wait();
            // Erst antreten, wenn die Vorschau für den Prüfungstag hält
            if (!Holds(true))
            {
                if (_filling == 0) _filling = w.Tick;
                if (w.Tick < _filling + World.DayTicks / 12) return false;
                _filling = 0;
                return Power(_b.Places[1 + _steady++ % (_b.Places.Count - 1)], Filled < 0.7 && Spare() < 0 ? Need.Mean : Lacking(true)) == true || Wait();
            }
            _tries++; _repair = 0; _filling = 0;
            return Do(CommandType.BoardExam, 0) && Note($"Prüfung, Versuch {_tries}");
        }
        return false;
    }
    int _repair, _steady;
    long _filling;
    long _saveFor, _saveUntil; // spart gerade auf etwas, so lange nicht jedes Mal neu rechnen
    public int Tries => _tries;
}
