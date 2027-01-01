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
    /// <summary>Was die Ebenen darunter je Minute einbringen. Damit spart er nicht ewig auf etwas Großes, 0 = unbekannt.</summary>
    public long Pocket;
    /// <summary>Verbindet getrennte Netze vor der Prüfung. In den Ständen für die Vorschau nicht: Dort gibt sie danach noch falschen Alarm (Stand vorschau-fehlalarm-land-6-120).</summary>
    public bool JoinsNets;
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

    // ---- Forschen ----

    RealmResearch Lab => w.Realm.Research;
    readonly long _start = w.Tick;
    /// <summary>Was wann erforscht wurde.</summary>
    public readonly List<(int Minute, RealmTechInfo Tech)> Learned = new();
    /// <summary>So viel Prozent vom Bedarf dürfen die Institute höchstens verbrauchen.</summary>
    public int StudyShare = 6;

    /// <summary>Jede Karte hat andere Vorlieben: ein Zweig ganz, ein zweiter danach, die anderen nur, wenn Zeit bleibt. Den Anfang jedes Zweigs nimmt jeder mit.</summary>
    public IEnumerable<RealmTechInfo> Wishes(Layer l)
    {
        int taste = Taste(l);
        var main = (RealmBranch)(taste % 4); var second = (RealmBranch)((taste % 4 + 1 + taste / 4) % 4);
        int Rank(RealmTechInfo t) => t.Step == 0 ? (t.Branch == main ? 0 : t.Branch == RealmBranch.Net ? 1 : 2)
            : t.Branch == main ? 3 + t.Step * 2 : t.Branch == second ? 6 + t.Step * 2 : 20 + t.Step;
        return RealmTree.In(l).Where(t => !Lab.Knows(t.Tech)).OrderBy(Rank).ThenBy(t => t.Branch);
    }

    long _darkAt = long.MinValue / 2;
    int Taste(Layer l) => (w.Regions.HomeSeed + (int)l * 5) % 12;
    /// <summary>Was zum liebsten Zweig passt, baut er auch dann, wenn etwas anderes ein wenig besser wäre.</summary>
    double Liking(StationKind k)
    {
        var branch = k == StationKind.Ocean ? RealmBranch.Industry : k.Spec().Group switch { StationGroup.Fossil => RealmBranch.Industry, StationGroup.Green => RealmBranch.Green, StationGroup.Tech => RealmBranch.Tech, _ => RealmBranch.Net };
        return (int)branch == Taste(layer) % 4 ? 1.3 : 1;
    }

    bool Study()
    {
        for (var l = Layer.Country; l <= layer; l++)
        {
            long saved = 0;
            // Fehlen nur Proben, geht solange etwas anderes. Vom Ersparten nur, was im Vergleich wenig kostet
            foreach (var t in Wishes(l).Where(t => Lab.StateOf(t.Tech) >= RealmTechState.Open))
            {
                var (points, probes) = Lab.Cost(t.Tech);
                if (Lab.Points(l) >= points && (Lab.Points(l) >= saved + points || points * 3 <= saved) && w.Do(CommandType.BoardResearch, (int)t.Tech, c: (int)l) > 0)
                {
                    Learned.Add(((int)((w.Tick - _start) / World.TicksPerSecond / 60), t));
                    return Note($"erforscht: {t.Name}");
                }
                // Fehlen vor allem Proben, kommen die Punkte bis dahin von selbst wieder zusammen
                double wait = Math.Max(0, probes - Lab.ProbesOf(l, t.Kind)) / Math.Max(0.1, Lab.ProbesPerMinute(l, t.Kind));
                saved += Math.Max(0, points - (long)(wait * Lab.PointsPerMinute(l) / 2));
            }
        }
        // Vorrang, solange nirgends das Licht ausgeht
        bool dark = _b.Places.Any(p => p.Connected && (!p.FullyLit || p.BoughtMw > 0));
        if (dark || _b.Exam is ExamState.Coming or ExamState.Running) _darkAt = w.Tick;
        var mode = w.Tick < _darkAt + 120 * World.TicksPerSecond ? LabMode.Rest : LabMode.First;
        if (Lab.ModeOf(layer) != mode) w.Do(CommandType.BoardResearch, (int)mode, 1, c: (int)layer);
        // Institute wachsen mit dem Bedarf, aber erst, wenn der erste Ort Strom hat
        if (!Lab.Left(layer) || !_b.Places.Any(p => !p.Own && p.Connected)) return false;
        var labs = _b.Stations.Where(s => s.Kind == StationKind.Institute).ToList();
        double have = labs.Sum(s => (double)_b.PeakMw(s)), aim = Math.Max(_b.PeakMw(StationKind.Institute), _b.DemandMw * StudyShare / 100.0);
        if (have >= aim || have > 0 && _b.IncomePerMinute <= 0) return false;
        if (labs.FirstOrDefault(s => s.Level < _b.LevelCap(s.Kind)) is { } small)
            return w.Money >= _b.CostOf(small.Kind, small.Level + 1) * (have > 0 ? 2 : 1) && Do(CommandType.BoardUpgrade, small.Cell) && Note("Institut ausgebaut");
        if (w.Money < _b.CostOf(StationKind.Institute) * (labs.Count > 0 ? 3 : 1)) return false;
        int site = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Map.FieldOn(c) == null && _b.Map.Dam[c] == 0 && _b.Why(StationKind.Institute, c) == BuildLimit.None && _b.Quote(StationKind.Institute, c).To >= 0)
            .OrderBy(c => _b.Map.Distance(c, _b.Places[0].Cell)).FirstOrDefault(-1);
        return site >= 0 && Do(CommandType.BoardBuild, site, (int)StationKind.Institute) && Note("Institut");
    }

    /// <summary>Für die Auswertung: was erforscht wurde und womit der Strom gemacht wird.</summary>
    public string Summary()
    {
        double all = Math.Max(1, _mix.Sum());
        return $"Forschung {Lab.PointsMade(layer):N0} Punkte: " + string.Join(", ", Learned.Select(x => $"{x.Minute} {(x.Tech.Layer == layer ? "" : x.Tech.Layer + ":")}{x.Tech.Name}"))
            + "\n  Mix: " + string.Join(", ", Stations.All.Where(s => _mix[(int)s.Kind] / all >= 0.005).OrderByDescending(s => _mix[(int)s.Kind]).Select(s => $"{s.Name} {_mix[(int)s.Kind] * 100 / all:0} %"))
            + "; gebaut " + string.Join(", ", Stations.All.Where(s => _b.Stations.Any(o => o.Kind == s.Kind)).Select(s => $"{s.Name} {string.Join("/", Enumerable.Range(1, 3).Select(i => _b.Stations.Count(o => o.Kind == s.Kind && o.Level == i)))}")) + $"; Leitungen {string.Join("/", Enumerable.Range(1, 3).Select(i => _b.Lines.Count(o => o.Kind == LineKind.Power && o.Level == i)))}";
    }
    /// <summary>Wie es gerade um die Forschung steht.</summary>
    public string Standing => $"Netze {_b.Places.Where(p => p.Connected).Select(p => Around(p.Cell).Min()).Distinct().Count()}, Punkte {Lab.Points(layer):N0} von bisher {Lab.PointsMade(layer):N0}, {Lab.PointsPerMinute(layer):0} je Minute, Institute {_b.Stations.Where(s => s.Kind == StationKind.Institute).Sum(s => (long)s.Taken):N0} von {_b.Stations.Where(s => s.Kind == StationKind.Institute).Sum(s => (long)_b.PeakMw(s)):N0} MW bei {_b.DemandMw:N0} MW Bedarf, Proben " + string.Join(" ", Enum.GetValues<Probe>().Select(p => $"{Lab.ProbesOf(layer, p)} (+{Lab.ProbesPerMinute(layer, p):0.0})"));
    readonly double[] _mix = new double[Enum.GetValues<StationKind>().Length];
    long _mixed;
    /// <summary>Zählt mit, womit der Strom im letzten Drittel gemacht wurde.</summary>
    void Mix() { if (w.Tick == _mixed) return; _mixed = w.Tick; for (int i = 0; i < _mix.Length; i++) _mix[i] = _mix[i] * 0.998 + _b.MwOf[i]; }

    /// <summary>Ein Zug. Gibt zurück, ob etwas passiert ist.</summary>
    public bool Act()
    {
        Mix();
        if (Study()) return true;
        if (w.Money < _saveFor && w.Tick < _saveUntil) return Wait();
        _saveFor = 0;
        foreach (var s in _b.Stations.Where(s => s.Kind == StationKind.Coal && _b.CanConvert(s)).ToList())
            if (Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert)) return Note("Kohle zu Wärmespeicher");
        if (!_b.IsUnlocked(StationKind.HeatStore) && _b.Stations.FirstOrDefault(s => s.Kind == StationKind.Coal && _b.CoalNear(s.Cell) == null) is { } dead && Lab.StateOf(RealmTech.SecondLife) < RealmTechState.Open)
            return Do(CommandType.BoardRemove, dead.Cell) && Note("leeres Kohlekraftwerk abgerissen");
        if (!_b.Stations.Any(s => s.Heat >= 0) && _b.Stations.FirstOrDefault(s => s.Kind == StationKind.Fusion && !s.Lit) is { } cold && SpareNow() > _b.IgnitionMw(cold)) Do(CommandType.BoardAct, cold.Cell, (int)Realm.Act.Ignite);
        if (_b.Stations.Any(s => s.Kind == StationKind.SpacePort) && _b.CanLaunch && _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(_b.PeakMw) > _b.SkyMw && w.Money >= _b.LaunchCost)
            if (Do(CommandType.BoardAct, _b.Stations.First(s => s.Kind == StationKind.SpacePort).Cell, (int)Realm.Act.Launch)) return Note("Satellit");
        if (_b.Places.Any(p => p.Limit == PlaceLimit.FullLine) || _b.AllBuilt)
        {
            bool dark = _b.Places.Any(p => p.Connected && !p.FullyLit);
            var full = _b.Lines.Where(l => l.Kind == LineKind.Power && l.Level < _b.LineCap && l.Limit > 0 && Math.Max(l.EveningFlow, dark ? Math.Abs(l.Flow) : 0) >= l.Limit * 97L / 100).OrderBy(l => _b.LineCost(l.Kind, l.A, l.B, l.Level + 1)).FirstOrDefault();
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
        // Mit Bauplan braucht es am Anfang keine Leitung. Auf den ersten spart er aber nicht eine Viertelstunde lang
        if (_b.CanCopy(p) && (w.Money >= _b.CopyCost(p) || _b.Places.Any(o => !o.Own && o.Connected))) return w.Money >= _b.CopyCost(p) ? Do(CommandType.BoardCopy, p.Index) && Note("Bauplan für " + p.Name) : null;
        var mine = Around(p.Cell);
        var net = _b.Places.Where(o => o != p && (o.Connected || o.IsHome)).Select(o => o.Cell).Concat(Plants).Where(c => !mine.Contains(c)).ToList();
        return Reach(p.Cell, net, "Leitung zu " + p.Name);
    }

    /// <summary>Werke, an die eine Stromleitung passt.</summary>
    IEnumerable<int> Plants => _b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)).Select(s => s.Cell);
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
        var fed = _b.Fed(p);
        var net = _b.Places.Where(o => o != p).Select(o => o.Cell).Concat(Plants)
            .Where(c => !have.Contains(c) && fed(c) && _b.Map.Distance(c, p.Cell) > LineRules.FreeCells * 150).ToList();
        return Reach(p.Cell, net, "Zweite Leitung zu " + p.Name);
    }

    /// <summary>Verbindet den ersten Ort, der nicht am größten Netz hängt, auf dem kürzesten Weg damit. False = alles hängt zusammen.</summary>
    bool? Bridge()
    {
        var places = _b.Places.Where(p => !p.IsHome && !p.Own && p.Connected).ToList();
        if (places.Count < 2) return false;
        var main = places.Select(p => Around(p.Cell)).MaxBy(n => n.Count)!;
        if (places.FirstOrDefault(p => !main.Contains(p.Cell)) is not { } lone) return false;
        var nodes = _b.Places.Select(p => p.Cell).Concat(Plants).Where(main.Contains).ToList();
        foreach (var (from, to) in Around(lone.Cell).SelectMany(a => nodes.Select(c => (a, c))).OrderBy(q => _b.Map.Distance(q.a, q.c)).Where(q => _b.CanJoin(LineKind.Power, q.a, q.c)).Take(1))
            return w.Money >= _b.LineCost(LineKind.Power, from, to) ? Do(CommandType.BoardJoin, from, to) && Note("Netz verbunden bei " + lone.Name) : null;
        return false;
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
    /// <summary>Wie voll die Speicher sind, 0 bis 1.</summary>
    double Filled => _filled ??= _b.Stations.Where(s => s.Spec.IsStore).Sum(s => (double)_b.StoreRoom(s)) is > 0 and var room ? _b.Stations.Where(s => s.Spec.IsStore).Sum(s => (double)s.Stock) / room : 1;
    double? _filled, _spare; List<int>? _wells; // gelten für einen Zug
    double SpareNow() => _b.Stations.Sum(s => (double)(s.Can - s.Load)) + _b.Places.Sum(p => _b.CopyMw(p) - p.CopyLoad + (p.Own ? p.OfferMw - p.TakenMw : 0));

    bool? Power(Place p, Need need, bool near = false)
    {
        bool firm = need is Need.Firm or Need.Steady, clean = need == Need.Clean;
        (_spare, _filled, _wells) = (null, null, null);
        var best = new List<(double Score, long Cost, Func<bool> Go, string Name)>();
        void Add(double mw, long cost, Func<bool> go, string name) { if (mw > 0) best.Add((mw / Math.Max(cost, 1) * Math.Pow(0.85, Tired(p, name)), cost, go, name)); }
        // Nur was am selben Netz hängt, hilft diesem Ort
        var mine = Around(p.Cell);
        if (_b.CanCopy(p) && !clean) Add((long)p.Site.GoalMw * Board.CopyPercent / 100, _b.CopyCost(p), () => Do(CommandType.BoardCopy, p.Index), "Bauplan " + p.Name);
        foreach (var s in _b.Stations)
        {
            if (s.Level >= _b.LevelCap(s.Kind) || clean && !s.Spec.Clean || need == Need.Steady && s.Spec.IsStore || s.Kind == StationKind.Fusion && !s.Lit || Avoid.Contains(s.Kind) || !mine.Contains(s.Cell)) continue;
            double now = Worth(s.Kind, s.Level, s.Cell, firm, s), then = Worth(s.Kind, s.Level + 1, s.Cell, firm, s);
            Add((then - now) * Near(p, s.Cell, clean || near) * Liking(s.Kind), _b.CostOf(s.Kind, s.Level + 1), () => Do(CommandType.BoardUpgrade, s.Cell), "Ausbau " + s.Spec.Name);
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
                var (join, to) = Join(c);
                if (to < 0 || !mine.Contains(to)) continue;
                long cost = _b.CostOf(k) + join;
                if (k == StationKind.Gas) { if (Well(c) < 0) continue; cost += GasExtra(c); }
                if (k == StationKind.Oil && OilLeft() < _b.PeakMw(k)) { if (!OilCells.Any()) continue; cost += _b.CostOf(StationKind.OilRig); }
                if (k == StationKind.Receiver) cost += (long)(_b.PeakMw(k) / (double)SatMw * (_b.LaunchCost + _b.CostOf(StationKind.SpacePort) / Board.SatellitesPerPort));
                double mw = Worth(k, 1, c, firm, null) * Near(p, c, clean || near) * Liking(k);
                if (mw / cost > top.score) top = (mw / cost, c, cost, mw);
            }
            if (top.cell >= 0) Add(top.mw, top.cost, () => Place(k, top.cell), spec.Name);
        }
        if (best.Count == 0 && firm) return Power(p, Need.Mean);
        if (best.Count == 0)
        {
            // Auf dieser Insel ist kein Platz mehr, dann muss eine Leitung zum nächsten Netz her
            var away = _b.Places.Where(o => o.Connected || o.IsHome).Select(o => o.Cell).Concat(Plants).Where(c => !mine.Contains(c)).ToList();
            if (away.Count > 0) return Reach(p.Cell, away, "Netze verbinden bei " + p.Name);
            Trouble = $"nichts hilft {p.Name} ({p.Limit}, {need})"; Log?.Invoke(Trouble);
            return false;
        }
        double Patience(long cost) => Pocket == 0 ? 1 : 1 / (1 + Math.Max(0, cost - w.Money) / (10.0 * (Pocket + Math.Max(0, _b.IncomePerMinute)))); // zehn Minuten warten zählt wie doppelt so teuer
        var pick = best.MaxBy(x => x.Score * Patience(x.Cost));
        if (w.Money < pick.Cost) { (_saveFor, _saveUntil) = (pick.Cost, w.Tick + 40 * World.TicksPerSecond); return null; }
        if (!pick.Go()) { Trouble = $"{pick.Name} ging nicht"; Log?.Invoke(Trouble); return false; }
        _tired[(p.Index, Bare(pick.Name))] = (p.Size, Tired(p, pick.Name) + 1);
        return Note($"{pick.Name} für {p.Name} ({p.Limit})");
    }

    readonly Dictionary<(int Place, string Name), (int Size, int Times)> _tired = new();
    static string Bare(string name) => name.Replace("Ausbau ", "");
    /// <summary>So oft hat er dasselbe für diesen Ort schon gebaut, ohne dass der gewachsen ist. Dann versucht er lieber etwas anderes.</summary>
    int Tired(Place p, string name) => _tired.TryGetValue((p.Index, Bare(name)), out var t) && t.Size == p.Size ? t.Times : 0;

    readonly (long Cost, int To)[] _join = new (long, int)[w.Realm[layer]!.Map.Count];
    int _joinAt = -1;
    /// <summary>Leitung von hier zum nächsten Knoten, gemerkt bis zum nächsten Umbau.</summary>
    (long Cost, int To) Join(int cell)
    {
        if (_joinAt != _b.Changes) { Array.Fill(_join, (-1, -1)); _joinAt = _b.Changes; }
        if (_join[cell].Cost < 0) { int to = _b.NearestNode(cell); _join[cell] = (to < 0 ? 0 : _b.LineCost(LineKind.Power, cell, to), to); }
        return _join[cell];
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
            StationKind.Kite => peak * 0.1, StationKind.Aurora => peak * 0.09, StationKind.Receiver => _b.StormSky < 50 ? peak : peak * 0.1,
            StationKind.Ocean => peak * _b.NeighbourPercent(k, cell) / 100,
            StationKind.Algae => peak * 0.9 * _b.NeighbourPercent(k, cell) / 200,
            _ => k.Spec().IsStore ? Spare() > 0 && Filled > 0.35 ? Math.Min(peak, peak * k.Spec().StoreSeconds / 330) : 0 : peak,
        };
    }
    /// <summary>Speicher helfen nur, wenn im Schnitt etwas übrig ist.</summary>
    double Spare() => _spare ??= _b.Stations.Sum(s => (double)_b.MeanMw(s)) + _b.Places.Sum(_b.CopyMw) - _b.Places.Where(p => !p.IsHome).Sum(p => p.DayMw * Board.MeanLoad(p.Type) / 100.0) * 1.15;
    long SatMw => (long)Board.SatelliteMw * _b.Spec.Scale;
    /// <summary>So viel Strom aus dem All kann mit den jetzigen Bahnhöfen noch dazukommen, für das es keinen Empfänger gibt.</summary>
    double SkyRoom => (double)_b.Stations.Count(s => s.Kind == StationKind.SpacePort) * Board.SatellitesPerPort * SatMw - _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(s => (double)_b.PeakMw(s));
    double Constant() => _b.Stations.Where(s => s.Spec.Merit == Merit.Constant).Sum(s => (double)_b.PeakMw(s));
    double OilLeft() => _b.Stations.Where(s => s.Kind == StationKind.OilRig).Sum(_b.RigMw) - _b.Stations.Where(s => s.Kind == StationKind.Oil).Sum(s => (double)_b.PeakMw(s));
    IEnumerable<int> OilCells => Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.OilRig, c) == BuildLimit.None);
    double GasLeft() => _b.Stations.Where(s => s.Kind == StationKind.GasWell).Sum(_b.WellMw) - _b.Stations.Where(s => s.Kind == StationKind.Gas).Sum(_b.PeakMw);

    int Well(int cell) => (_wells ??= Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.GasWell, c) == BuildLimit.None).ToList()).Where(c => _b.Map.Distance(c, cell) <= LineRules.MaxCells * 100).OrderBy(c => _b.Map.Distance(c, cell)).FirstOrDefault(-1);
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
                if (layer == Layer.Country && _tries > 1 && _repair == 1 && _b.ExamWorst is { } far && _b.Lines.Any(l => l.Kind == LineKind.Power && (l.A == far.Cell || l.B == far.Cell) && l.EveningFlow >= l.Limit * 97L / 100)) more = SecondLine(far); // die Leitung dorthin ist voll
                more ??= _repair % 2 == 0 && _b.ExamWorst is { } worst ? Power(worst, Need.Firm, near: true) : Power(_b.Places[1 + _repair % (_b.Places.Count - 1)], Lacking(true));
                if (more != true) return Wait();
                _repair++;
                return true;
            }
            var weak = _b.Places.FirstOrDefault(p => !p.IsHome && !p.Firm);
            if (weak != null) return Power(weak, Need.Firm) == true || Wait();
            // Erst antreten, wenn die Vorschau für den Prüfungstag hält
            var day = _b.Outlook(60, true); bool jams = layer == Layer.Continent && day.Any(a => a.Jam > 0);
            // Scheitert es nur noch daran, dass eine Leitung ausfällt, zeigt die Prüfung selbst am besten, an welchem Ort
            if (day.Any(a => a.Missing > (jams && _steady >= 8 ? a.Jam : 0)))
            {
                // Fällt eine Leitung aus und es reicht nur deshalb nicht, hilft kein Kraftwerk, sondern ein zweiter Weg
                if (jams)
                    foreach (var p in _b.Places.Where(p => !p.IsHome && _b.LinesTo(p) < 2 + Math.Min(2, _steady / 7)))
                        if (SecondLine(p) is var more && more != false) return more == true || Wait();
                // Hängt ein Ort an einem eigenen Netz, nützen ihm die vollen Speicher der anderen nichts
                if (JoinsNets && Bridge() is var bridge && bridge != false) return bridge == true || Wait();
                if (_filling == 0) _filling = w.Tick;
                if (w.Tick < _filling + World.DayTicks / 12) return false;
                // Reicht es nach mehreren Tagen noch immer nicht, baut er mehr auf einmal
                if (_steady % Math.Min(8, 1 + _steady / 7) == 0) _filling = 0;
                return Power(_b.Places[1 + _steady++ % (_b.Places.Count - 1)], Filled < 0.7 && Spare() < 0 ? Need.Mean : Lacking(true)) == true || Wait();
            }
            if (_b.ExamWorst is { } was) Log?.Invoke($"Zuletzt fehlte es in {was.Name} {_b.ExamWorstSeconds} s, höchstens {_b.ExamGapMw:N0} MW; Leitungen dort " + string.Join(", ", _b.Lines.Where(l => l.Kind == LineKind.Power && (l.A == was.Cell || l.B == was.Cell)).Select(l => $"Stufe {l.Level} {l.EveningFlow}/{l.Limit}")));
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
