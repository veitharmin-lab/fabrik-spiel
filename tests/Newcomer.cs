using Fabrik.Sim;

/// <summary>
/// Spielt eine Ebene wie jemand, der zum ersten Mal auf dieser Karte steht: denkt langsam, baut meist das Billigste an irgendein Feld, oft zu weit weg,
/// vergisst Speicher, forscht querbeet und tritt unvorbereitet zur Prüfung an. Er liest aber, was am Ort steht, und merkt sich, was nicht geholfen hat.
/// Daran sieht man, ob man sich mit Fehlern festfahren kann.
/// </summary>
sealed class Newcomer(World w, Layer layer, int nature = 0)
{
    readonly Board _b = w.Realm[layer]!;
    readonly Rng _r = new(Rng.Mix((ulong)(uint)w.Seed * 1009 + (ulong)(uint)nature * 31 + (ulong)layer));
    public readonly Dictionary<StationKind, int> Built = new();
    public readonly List<(int Second, string What)> Log = new();
    public long Spent;
    public int Tries;
    int _second, _next, _repair, _starved;
    (long Cost, Func<bool> Go, string Name, int Until)? _saving;
    readonly Dictionary<(int Place, StationKind Kind), (int Size, int Times)> _tried = new();
    readonly Dictionary<int, int> _held = new(); // seit wann führt dort ein anderer

    bool Do(CommandType t, int a, int b = 0, int c = 0)
    {
        long before = w.Money;
        bool ok = w.Do(t, a, b, c: c + (int)layer) > 0;
        if (ok) Spent += Math.Max(0, before - w.Money);
        return ok;
    }
    bool Note(string what) { Log.Add((_second, what)); return true; }
    bool Luck(int percent) => _r.Int(0, 99) < percent;
    T Any<T>(IReadOnlyList<T> from) => from[_r.Int(0, from.Count - 1)];

    /// <summary>Einmal je Sekunde.</summary>
    public void Act()
    {
        _second++;
        if (_second < _next) return;
        _next = _second + _r.Int(12, 35);
        if (_saving is { } s)
        {
            if (w.Money >= s.Cost) { _saving = null; if (s.Go()) Note(s.Name); return; }
            if (_second < s.Until) { Study(false); return; }
            _saving = null;
        }
        if (Study(true)) return;
        Prices();
        Sky();
        if (_b.AllBuilt) { Exam(); return; }
        // Erst, was schon Strom von ihm bekommt und klemmt, dann der nächste Ort
        var stuck = _b.Places.Where(p => !p.Own && !p.Built && !p.Held && p.Connected && p.Limit != PlaceLimit.None).ToList();
        var next = _b.Places.FirstOrDefault(p => !p.Own && !p.Connected);
        if (next != null && (stuck.Count == 0 || Luck(5))) { Join(next); return; } // manchmal zu früh weiter
        if (stuck.Count > 0) Help(Any(stuck));
    }

    void Prices()
    {
        foreach (var p in _b.Places)
        {
            if (p.Own) continue;
            bool lost = p.Connected && w.Realm.Rivals.LeaderAt(_b, p) != null || _b.AllBuilt && !_b.MarketReady;
            if (!lost) { _held.Remove(p.Index); continue; }
            if (_second - (_held.TryGetValue(p.Index, out int since) ? since : _held[p.Index] = _second) > 600 && w.Realm.Rivals.PriceStepOf(layer, p.Index) == 0) Do(CommandType.PlacePrice, p.Index, -1);
        }
    }

    void Sky()
    {
        if (_b.Stations.FirstOrDefault(s => s.Kind == StationKind.SpacePort) is { } port && _b.CanLaunch && _b.Stations.Where(s => s.Kind == StationKind.Receiver).Sum(_b.PeakMw) > _b.SkyMw && w.Money > _b.LaunchCost) Do(CommandType.BoardAct, port.Cell, (int)Realm.Act.Launch);
        if (!_b.Stations.Any(s => s.Heat >= 0) && _b.Stations.FirstOrDefault(s => s.Kind == StationKind.Fusion && !s.Lit) is { } cold && Luck(30)) Do(CommandType.BoardAct, cold.Cell, (int)Realm.Act.Ignite);
        foreach (var s in _b.Stations.Where(_b.CanConvert).ToList()) if (Luck(30) && Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert)) { Note("Wärmespeicher"); return; }
    }

    /// <summary>Nimmt, was gerade bereit ist, ohne Plan. Ein Institut kommt erst, wenn irgendwo Licht brennt.</summary>
    bool Study(bool build)
    {
        for (var l = Layer.Country; l <= layer; l++)
        {
            var ready = RealmTree.In(l).Where(t => w.Realm.Research.StateOf(t.Tech) == RealmTechState.Ready).ToList();
            if (ready.Count > 0) { var t = Any(ready); if (w.Do(CommandType.BoardResearch, (int)t.Tech, c: (int)l) > 0) return Note("erforscht: " + t.Name); }
        }
        if (!build || !w.Realm.Research.Left(layer) || !_b.Places.Any(p => !p.Own && p.Connected && p.FullyLit)) return false;
        var labs = _b.Stations.Where(s => s.Kind == StationKind.Institute).ToList();
        // Steht das Institut lange ohne Strom da, gibt er ihm Vorrang, bis irgendwo das Licht flackert
        _starved = labs.Any(s => s.Taken * 2 < _b.PeakMw(s)) ? _starved + 1 : 0;
        bool dark = _b.Places.Any(p => p.Connected && !p.Own && (!p.FullyLit || p.BoughtMw > 0)); var mode = w.Realm.Research.ModeOf(layer);
        if (mode == LabMode.First ? dark : _starved > 20 && !dark) { _starved = 0; w.Do(CommandType.BoardResearch, (int)(dark ? LabMode.Rest : LabMode.First), 1, c: (int)layer); }
        if (labs.Count > 0 && (labs.Sum(s => (long)_b.PeakMw(s)) > _b.DemandMw / 25 || labs.Any(s => s.Taken < _b.PeakMw(s)))) return false;
        if (labs.FirstOrDefault(s => s.Level < _b.LevelCap(s.Kind)) is { } small) return w.Money > _b.CostOf(small.Kind, small.Level + 1) * 3 && Do(CommandType.BoardUpgrade, small.Cell) && Note("Institut ausgebaut");
        if (w.Money < _b.CostOf(StationKind.Institute) * (labs.Count == 0 ? 3 : 5) / 2) return false;
        var free = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.Institute, c) == BuildLimit.None && _b.Map.Distance(c, _b.Places[0].Cell) < 500 && _b.Quote(StationKind.Institute, c).To >= 0).ToList();
        return free.Count > 0 && Do(CommandType.BoardBuild, Any(free), (int)StationKind.Institute) && Note("Institut");
    }

    void Save(long cost, Func<bool> go, string name)
    {
        if (w.Money >= cost) { if (go()) Note(name); return; }
        _saving = (cost, go, name, _second + _r.Int(120, 420)); // so lange spart er darauf, dann überlegt er neu
    }

    HashSet<int> Around(int cell)
    {
        var all = new HashSet<int> { cell }; var queue = new Queue<int>(all);
        while (queue.TryDequeue(out int at)) foreach (var l in _b.Lines) if (l.Kind == LineKind.Power && (l.A == at || l.B == at) && all.Add(l.A == at ? l.B : l.A)) queue.Enqueue(l.A == at ? l.B : l.A);
        return all;
    }

    void Join(Place p)
    {
        if (_b.CanCopy(p) && nature % 3 != 0 && w.Money * 5 > _b.CopyCost(p) * 3) { Save(_b.CopyCost(p), () => Do(CommandType.BoardCopy, p.Index), "Bauplan " + p.Name); return; }
        var mine = Around(p.Cell);
        Line(p, _b.Places.Where(o => o != p && (o.Connected || o.Own)).Select(o => o.Cell).Concat(_b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)).Select(s => s.Cell)).Where(c => !mine.Contains(c)).ToList(), "Leitung zu " + p.Name);
    }

    void Line(Place p, List<int> net, string name)
    {
        if (net.Count == 0) return;
        int to = net.MinBy(c => _b.Map.Distance(c, p.Cell));
        if (_b.Map.Distance(to, p.Cell) <= LineRules.MaxCells * 100) { if (_b.CanJoin(LineKind.Power, p.Cell, to)) Save(_b.LineCost(LineKind.Power, p.Cell, to), () => Do(CommandType.BoardJoin, p.Cell, to), name); return; }
        int hub = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.Hub, c) == BuildLimit.None && _b.Map.Distance(c, to) <= LineRules.MaxCells * 100).OrderBy(c => _b.Map.Distance(c, p.Cell)).FirstOrDefault(-1);
        if (hub >= 0) Save(_b.Quote(StationKind.Hub, hub).Cost + _b.LineCost(LineKind.Power, hub, to), () => { if (!Do(CommandType.BoardBuild, hub, (int)StationKind.Hub)) return false; Do(CommandType.BoardJoin, hub, to); return true; }, "Umspannwerk für " + name);
    }

    void Help(Place p)
    {
        if (p.Limit == PlaceLimit.SecondLine) { Second(p); return; }
        if (p.Limit == PlaceLimit.FullLine || Luck(10))
        {
            var full = _b.Lines.Where(l => l.Kind == LineKind.Power && l.Level < _b.LineCap && l.Limit > 0 && Math.Max(l.EveningFlow, Math.Abs(l.Flow)) >= l.Limit * 95L / 100).ToList();
            if (full.Count > 0) { var l = Any(full); Save(_b.LineCost(l.Kind, l.A, l.B, l.Level + 1), () => Do(CommandType.BoardUpgradeLine, l.A, l.B), "Leitung ausgebaut"); return; }
            if (p.Limit == PlaceLimit.FullLine && Luck(60)) { Second(p); return; } // dicker geht nicht, dann eben noch eine daneben
        }
        Power(p, p.Limit == PlaceLimit.Dirty, p.Limit == PlaceLimit.Evening);
    }

    /// <summary>Noch eine Leitung vom Ort zum nächsten Nachbarn oder Werk, zu dem er keine hat.</summary>
    void Second(Place p)
    {
        var have = _b.Lines.Where(l => l.A == p.Cell || l.B == p.Cell).Select(l => l.A == p.Cell ? l.B : l.A).ToHashSet();
        Line(p, _b.Places.Where(o => o != p && !have.Contains(o.Cell)).Select(o => o.Cell).Concat(_b.Stations.Where(s => s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort) && !have.Contains(s.Cell)).Select(s => s.Cell)).Where(c => _b.Map.Distance(c, p.Cell) > LineRules.FreeCells * 150).ToList(), "Noch eine Leitung " + p.Name);
    }

    int Times(Place p, StationKind k) => _tried.TryGetValue((p.Index, k), out var t) && t.Size == p.Size ? t.Times : 0;

    void Power(Place p, bool clean, bool evening, bool calm = false)
    {
        var mine = Around(p.Cell);
        int fails = Enum.GetValues<StationKind>().Sum(k => Times(p, k));
        if (_b.CanCopy(p) && !clean && nature % 3 != 0 && w.Money * 5 > _b.CopyCost(p) * 3) { Save(_b.CopyCost(p), () => Do(CommandType.BoardCopy, p.Index), "Bauplan " + p.Name); return; }
        if (Luck(40))
        {
            var up = _b.Stations.Where(s => s.Level < _b.LevelCap(s.Kind) && mine.Contains(s.Cell) && !(calm && s.Kind is StationKind.Wind or StationKind.Solar) && (s.Spec.MakesPower || fails > 3 && s.Spec.IsStore) && (!clean || s.Spec.Clean) && Times(p, s.Kind) < 3).ToList();
            if (up.Count > 0) { var s = Any(up); Save(_b.CostOf(s.Kind, s.Level + 1), () => Do(CommandType.BoardUpgrade, s.Cell) && Tried(p, s.Kind), "Ausbau " + s.Spec.Name); return; }
        }
        bool learnt = evening && Luck(70); // nach Sonnenuntergang hilft kein Solarfeld, das merkt er meistens
        var kinds = Stations.All.Where(s => s.Buildable && s.On.Contains(layer) && _b.IsUnlocked(s.Kind) && s.MakesPower && (!clean || s.Clean) && Times(p, s.Kind) < 3 && !(calm && s.Kind is StationKind.Wind or StationKind.Solar) && !(learnt && s.Kind == StationKind.Solar)
            && (!s.IsStore || evening && fails >= 4)).OrderBy(s => s.Cost).ToList(); // Speicher fallen ihm erst ein, wenn sonst nichts hilft
        if (kinds.Count == 0) { foreach (var k in _tried.Keys.Where(k => k.Place == p.Index).ToList()) _tried.Remove(k); return; }
        for (int go = 0; go < 6; go++)
        {
            var k = (go == 0 && Luck(60) ? kinds[0] : Any(kinds)).Kind;
            int far = Luck(25) ? 1200 : 600;
            var cells = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Map.Distance(c, p.Cell) <= far && _b.Why(k, c) == BuildLimit.None && _b.NearestNode(c) is >= 0 and var to && mine.Contains(to)).ToList();
            if (cells.Count == 0) continue;
            int cell = Any(cells);
            if (Luck(50)) for (int i = 0; i < 3; i++) if (Any(cells) is var other && _b.MeanPercent(k, other) > _b.MeanPercent(k, cell)) cell = other; // schaut manchmal auf die Zahl am Zeiger
            if (Put(p, k, cell)) return;
        }
    }
    bool Tried(Place p, StationKind k) { _tried[(p.Index, k)] = (p.Size, Times(p, k) + 1); return true; }

    bool Put(Place p, StationKind k, int cell)
    {
        long cost = _b.Quote(k, cell).Cost; int well = -1, port = -1;
        if (k == StationKind.Gas)
        {
            var wells = Enumerable.Range(0, _b.Map.Count).Where(c => _b.Why(StationKind.GasWell, c) == BuildLimit.None && _b.Map.Distance(c, cell) <= LineRules.MaxCells * 100).ToList();
            if (wells.Count == 0) return false;
            well = Any(wells); cost += _b.CostOf(StationKind.GasWell) + _b.LineCost(LineKind.Pipe, cell, well);
        }
        if (k == StationKind.Oil && _b.Stations.Count(s => s.Kind == StationKind.OilRig) <= _b.Stations.Count(s => s.Kind == StationKind.Oil))
        {
            well = Enumerable.Range(0, _b.Map.Count).FirstOrDefault(c => _b.Why(StationKind.OilRig, c) == BuildLimit.None, -1);
            if (well < 0) return false;
            cost += _b.CostOf(StationKind.OilRig);
        }
        if (k == StationKind.Receiver && !_b.Stations.Any(s => s.Kind == StationKind.SpacePort))
        {
            port = Enumerable.Range(0, _b.Map.Count).FirstOrDefault(c => _b.Why(StationKind.SpacePort, c) == BuildLimit.None, -1);
            if (port < 0) return false;
            cost += _b.CostOf(StationKind.SpacePort);
        }
        Save(cost, () =>
        {
            if (port >= 0) Do(CommandType.BoardBuild, port, (int)StationKind.SpacePort);
            if (!Do(CommandType.BoardBuild, cell, (int)k)) return false;
            if (k == StationKind.Gas && Do(CommandType.BoardBuild, well, (int)StationKind.GasWell)) Do(CommandType.BoardJoin, cell, well, 8);
            if (k == StationKind.Oil && well >= 0) Do(CommandType.BoardBuild, well, (int)StationKind.OilRig);
            Built[k] = Built.GetValueOrDefault(k) + 1;
            return Tried(p, k);
        }, $"{k.Spec().Name} für {p.Name} ({p.Limit})");
        return true;
    }

    /// <summary>Tritt einfach an. Danach baut er dort etwas, wo es am dunkelsten war, jedes Mal mehr.</summary>
    void Exam()
    {
        if (_b.Exam is not (ExamState.Ready or ExamState.Failed)) return;
        if (_repair > 0)
        {
            _repair--;
            var worst = _b.ExamWorst ?? _b.Places[^1];
            var weak = _b.Places.Where(p => !p.Own && (_b.LinesTo(p) < 2)).ToList();
            if (layer == Layer.Continent && weak.Count > 0 && Luck(50)) { Second(Any(weak)); return; }
            Power(Luck(60) ? worst : _b.Places[_r.Int(1, _b.Places.Count - 1)], false, true, layer == Layer.Country && Luck(80)); // die Prüfung heißt Dunkelflaute, meistens zieht er den Schluss
            return;
        }
        if (Do(CommandType.BoardExam, 0)) { Tries++; _repair = 3 + Tries * 3; Note($"Prüfung, Versuch {Tries}"); }
        else if (_b.MarketReady == false && Luck(20)) _repair = 1; // es fehlen Kunden, solange baut er weiter
    }
}
