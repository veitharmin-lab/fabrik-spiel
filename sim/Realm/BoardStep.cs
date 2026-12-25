namespace Fabrik.Sim;

// Eine Sekunde auf dem Brett: Was können die Werke gerade, wer bekommt den Strom, was kostet das, wer wächst.

public sealed partial class Board
{
    readonly FlowNet _net = new();
    int _realNodes;                 // danach kommen Rohrnetze und der Himmel für die Satelliten
    int _skyNode = -1;
    readonly List<int[]> _pipes = new(); // je Rohrnetz: Nummern der Bohrungen in _stations
    int[] _component = [];
    int[] _give = [], _want = [], _spare = [], _spareFuel = [], _study = [];
    long _cents;                    // Rest unter einem Dollar, in MW mal Preis
    /// <summary>Tick der letzten Rechnung und die Uhrzeit der Heimat dazu.</summary>
    public long Now { get; private set; }
    public int DayTick { get; private set; }

    // ---- Von unten und nach oben ----

    /// <summary>So viel nimmt diese Ebene gerade von der darunter.</summary>
    public int HomeTaken => _places[0].TakenMw;
    /// <summary>So viel will die Ebene darüber haben, sie kommt nach allen eigenen Orten dran.</summary>
    public int ExportWish;
    public int ExportMw { get; private set; }
    /// <summary>So viel könnte die Ebene darüber höchstens bekommen.</summary>
    public int ExportOffer { get; private set; }

    // ---- Zähler ----

    public int DemandMw { get; private set; }
    public int SuppliedMw { get; private set; }
    public int LostMw { get; private set; }
    /// <summary>Leistung je Werksart in der letzten Sekunde.</summary>
    public readonly int[] MwOf = new int[Enum.GetValues<StationKind>().Length];
    /// <summary>Einnahmen abzüglich Brennstoff, in Dollar.</summary>
    public long Earned { get; internal set; }
    public long IncomePerMinute { get; private set; }
    long _minute; int _minuteSeconds;
    /// <summary>Forschung aus Instituten, in MW mal Sekunde. Realm holt sie ab.</summary>
    internal long Study;
    public long ShortSeconds { get; internal set; }
    public int Satellites { get; internal set; }
    /// <summary>Startfertige Raketen: zu welchem Tick der nächste Satellit oben ist, 0 = keiner unterwegs.</summary>
    public long LaunchDone { get; internal set; }
    /// <summary>Ein Ort ist gerade ein Level gewachsen, wartet auf die Oberfläche.</summary>
    public readonly Queue<(Place place, int level)> News = new();

    /// <summary>So viele Satelliten können alle Weltraumbahnhöfe zusammen steuern.</summary>
    public int SatelliteRoom { get { int ports = 0; foreach (var s in _stations) if (s.Kind == StationKind.SpacePort) ports++; return SatellitesPerPort * ports; } }
    /// <summary>Wer einen Bahnhof abreißt, behält die Satelliten am Himmel. Sie liefern aber erst wieder, wenn sie jemand steuert.</summary>
    public int SatellitesLed => Math.Min(Satellites, SatelliteRoom);
    /// <summary>Leistung aller gesteuerten Satelliten zusammen.</summary>
    public int SkyMw => (int)Math.Min(int.MaxValue / 4, (long)SatellitesLed * SatelliteMw * Spec.Scale * (100 + PowerBonus[(int)StationGroup.Tech]) / 100);
    /// <summary>Im Sonnensturm schützen sie sich und liefern fast nichts.</summary>
    public int SkyAt(long tick) => (int)((long)SkyMw * (1000 - SolarStorm(tick) * StormSky / 100) / 1000);
    public const int SatelliteMw = 2_500, LaunchSeconds = 45, SatellitesPerPort = 12;
    public long LaunchCost => Scaled(300_000);
    public bool CanLaunch => LaunchDone == 0 && Satellites < SatelliteRoom;

    // ---- Netz aufbauen ----

    /// <summary>Sofort nach jedem Umbau und vor jeder Sekunde, damit niemand mit einem alten Netz rechnet, egal wer wann hinschaut.</summary>
    void Wire()
    {
        _dirty = false;
        int n = _places.Count;
        foreach (var p in _places) p.Connected = false;
        foreach (var s in _stations) { s.Node = HasPower(s.Kind) ? n++ : -1; s.Edge = -1; s.Beside = NeighbourPercent(s.Kind, s.Cell); }
        _realNodes = n;
        // Rohrnetze: alles, was über Rohre zusammenhängt, teilt sich das Gas
        _pipes.Clear();
        var pipeOf = _pipeOf; pipeOf.Clear();
        foreach (var s in _stations.Where(s => s.Kind == StationKind.GasWell && !pipeOf.ContainsKey(s.Cell)))
        {
            var queue = new Queue<int>([s.Cell]); pipeOf[s.Cell] = _pipes.Count;
            while (queue.TryDequeue(out int at))
                foreach (var l in _lines.Where(l => l.Kind == LineKind.Pipe && (l.A == at || l.B == at)))
                {
                    int other = l.A == at ? l.B : l.A;
                    if (pipeOf.TryAdd(other, _pipes.Count)) queue.Enqueue(other);
                }
            _pipes.Add(Enumerable.Range(0, _stations.Count).Where(i => _stations[i].Kind == StationKind.GasWell && pipeOf.TryGetValue(_stations[i].Cell, out int g) && g == _pipes.Count).ToArray());
        }
        int nodes = n + _pipes.Count;
        _skyNode = nodes++;
        int plants = _stations.Count(s => s.Kind is StationKind.Gas or StationKind.Receiver);
        _net.Reset(nodes, _lines.Count(l => l.Kind == LineKind.Power) + plants);
        foreach (var l in _lines)
        {
            l.Edge = -1; l.Far = l.Kind == LineKind.Power && !IsLocal(l, TownReach); l.Exposed = l.Kind == LineKind.Power && !IsLocal(l, StormReach);
            if (l.Kind != LineKind.Power || NodeAt(l.A) is not (>= 0 and var a) || NodeAt(l.B) is not (>= 0 and var b)) continue;
            l.Edge = _net.Add(a, b, (int)((long)LineRules.LossOf(l.Level) * l.Length / 100 * LossPercent / 100));
        }
        foreach (var s in _stations)
        {
            if (s.Kind == StationKind.Gas && pipeOf.TryGetValue(s.Cell, out int g)) s.Edge = _net.Add(_realNodes + g, s.Node, 0, true);
            if (s.Kind == StationKind.Receiver) s.Edge = _net.Add(_skyNode, s.Node, 0, true);
        }
        (_give, _want, _spare, _spareFuel, _study) = (new int[nodes], new int[nodes], new int[nodes], new int[nodes], new int[nodes]);
        // Was über Stromleitungen zusammenhängt, damit jeder Ort weiß, ob er überhaupt an etwas hängt. Ein gemeinsames Rohr oder derselbe Satellit verbindet nichts
        _component = Enumerable.Range(0, nodes).ToArray();
        int Root(int x) { while (_component[x] != x) x = _component[x] = _component[_component[x]]; return x; }
        foreach (var l in _lines) if (l.Edge >= 0) _component[Root(NodeAt(l.A))] = Root(NodeAt(l.B));
        for (int i = 0; i < nodes; i++) _component[i] = Root(i);
        _idle = new long[nodes]; // bis zur nächsten Sekunde weiß man es nicht
        foreach (var s in _stations) if (s.Node >= 0 && s.Spec.MakesPower) foreach (var p in _places) if (_component[p.Index] == _component[s.Node]) p.Connected = true;
        foreach (var p in _places) if (p.Copy > 0 || p.Own) foreach (var q in _places) if (_component[q.Index] == _component[p.Index]) q.Connected = true;
    }

    /// <summary>
    /// Hier fehlt Strom, und Werke in einem einzigen anderen, nicht verbundenen Netz hätten genug davon übrig. Im eigenen springen höchstens noch Speicher ein,
    /// sonst läge es an einer Leitung.
    /// </summary>
    public bool OtherNetHelps(Place p)
    {
        if (p.Own || !p.Connected) return false;
        Settle();
        int net = _component[p.Index]; long gap = p.DemandMw - p.SuppliedMw;
        return gap > 0 && _idle[net] < gap && _places.Where(q => !q.Own || q.Connected).Select(q => _component[q.Index]).Any(n => n != net && _idle[n] >= gap);
    }

    /// <summary>So viel hatten die Werke jedes Stromnetzes übrig, als die Orte versorgt waren und bevor der Rest nach oben, in Speicher und in Institute ging. Ohne Speicher und Stauseen, die sind bald leer.</summary>
    long[] _idle = [];
    void CountIdle(int[] gas, int sky)
    {
        Array.Clear(_idle);
        foreach (var s in _stations)
        {
            if (s.Node < 0 || !s.Spec.MakesPower || s.Spec.IsStore || s.Kind == StationKind.Hydro) continue;
            int idle = s.Can - s.Load;
            if (s.Edge >= 0)
            {
                // Hier begrenzt, was Bohrungen und Satelliten noch hergeben
                ref int left = ref sky; if (s.Kind == StationKind.Gas) left = ref gas[_pipeOf[s.Cell]];
                left -= idle = Math.Min(left, _net.Cap[s.Edge] - _net.Flow[s.Edge]);
            }
            _idle[_component[s.Node]] += idle;
        }
        foreach (var q in _places) _idle[_component[q.Index]] += (q.Own ? q.OfferMw - q.TakenMw : 0) + CopyMw(q) - q.CopyLoad;
    }

    int NodeAt(int cell) => _at[cell]?.Node ?? (PlaceAt(cell) is { } p && p.Cell == cell ? p.Index : -1);

    // ---- Eine Sekunde ----

    /// <summary>Rechnet eine Sekunde weiter und gibt zurück, was sie an Geld gebracht hat.</summary>
    public long Step(long tick, int dayTick)
    {
        (Now, DayTick) = (tick, dayTick);
        Settle();
        Watch();
        StepExam();
        StepStations();
        SetDemand();
        SetLimits();
        long cents = Distribute();
        Use();
        if (tick / World.TicksPerSecond % 5 == 0) Plan();
        long dollars = 0;
        _cents += cents;
        dollars += _cents / 3600; _cents %= 3600;
        _minute += dollars; // ohne den Bonus fürs Wachsen, den gibt es nur einmal
        dollars += Grow();
        Earned += dollars;
        if (++_minuteSeconds == 10) { IncomePerMinute = _minute * 6; _minute = 0; _minuteSeconds = 0; }
        if (tick / World.TicksPerSecond % 10 == 0) Record();
        return dollars;
    }

    /// <summary>Wie schnell wächst jeder Ort, und wohin laufen die Kunden? Beides macht auch die Welt draußen, deshalb wird es gemessen.</summary>
    void Watch()
    {
        bool share = Now / World.TicksPerSecond % DriftSeconds == DriftSeconds / 2;
        foreach (var p in _places)
        {
            p.Pace = p.SizeWas < 0 ? 0 : p.Size - p.SizeWas; p.SizeWas = p.Size;
            if (!share) continue;
            int gone = p.ShareWas < 0 ? 0 : p.RivalPermille - p.ShareWas;
            p.Drift = Math.Abs(gone) > 10 ? 0 : gone; p.ShareWas = p.RivalPermille; // größere Sprünge sind Verträge und Käufe, die kommen nicht noch einmal
        }
    }
    const int DriftSeconds = 10;

    void SetDemand()
    {
        DemandMw = 0;
        foreach (var p in _places)
        {
            p.DemandMw = p.Own ? 0 : DemandAt(p, DayTick);
            DemandMw += p.DemandMw;
        }
    }
    public int DemandAt(Place p, int dayTick) => DemandAt(p, dayTick, p.YourDayMw);
    int DemandAt(Place p, int dayTick, long dayMw) => (int)(dayMw * LoadPercent(p.Type, Weather.LocalDayTick(p.Site.X, dayTick)) / 100);

    /// <summary>Tagesverlauf in Prozent, derselbe Takt wie bei den Städten.</summary>
    static int LoadPercent(PlaceType type, int localTick) => CityRules.LoadPercent(type.EveningPercent, type.NightPercent, localTick);

    void SetLimits()
    {
        int storm = SolarStorm(Now);
        foreach (var l in _lines)
        {
            if (l.Edge < 0) continue;
            long cap = (long)LineRules.MwOf(l.Level, Spec) * LinePercent / 100;
            if (storm > 0 && l.Exposed) cap = cap * (1000 - storm * StormLines / 100) / 1000;
            _net.Cap[l.Edge] = l.OutUntil > Now ? 0 : (int)cap;
            l.Limit = _net.Cap[l.Edge];
        }
    }

    // ---- Was jedes Werk gerade kann ----

    void StepStations()
    {
        // Erdwärme: Alle Bohrungen auf einem Feld teilen sich die Wärme
        foreach (var f in Map.Fields)
            if (f.Kind == Deposit.Heat) f.Left = Math.Min(f.Max, f.Left + f.Max / 1200);
        long burners = OilNeed(); // Alle Ölkraftwerke teilen sich, was in den Tanks ist
        foreach (var s in _stations)
        {
            int peak = PeakMw(s);
            int x = Map.X(s.Cell), y = Map.Y(s.Cell);
            switch (s.Kind)
            {
                case StationKind.Coal: s.Can = Fullest(s.Coal) == null ? 0 : Math.Min(peak, s.Last + peak / 150 + 1); break;
                case StationKind.Gas: s.Can = s.Edge >= 0 ? peak : 0; break;
                case StationKind.Oil: s.Can = (int)(OilStock >= burners ? peak : OilStock * peak / burners); break;
                case StationKind.Geo: s.Can = (int)(peak * (Map.FieldOn(s.Cell) is { } f ? Math.Min(1000, f.Left * 1000 / f.Max) : 0) / 1000); break;
                case StationKind.Waste: s.Can = TownNear(s.Cell) is { } t ? (int)Math.Min(peak, (long)PeopleMw(t) * (2 + 2 * s.Level) / 100) : 0; break;
                case StationKind.Nuclear: s.Can = s.Rest > 0 ? 0 : peak; if (s.Rest > 0) s.Rest--; break;
                case StationKind.Ocean: s.Can = (int)((long)peak * s.Beside / 100); break;
                case StationKind.Hydro:
                    s.Stock = Math.Min(LakeRoom(s), s.Stock + Inflow(s));
                    s.Can = (int)Math.Min(peak, s.Stock);
                    break;
                case StationKind.Algae:
                    // Wächst wie alles Lebendige: erst langsam, dann schnell, dann ist der Platz voll
                    s.Stock = Math.Min(1_000_000, s.Stock + s.Stock * (1_050_000 - s.Stock) / 1_000_000 / 170 + 1);
                    s.Beside = AlgaePercent(s.Cell);
                    s.Can = (int)((long)peak * s.Stock / 1_000_000 * s.Beside / 200);
                    break;
                case StationKind.Fusion: s.Can = s.Lit ? peak : 0; break;
                case StationKind.Receiver: s.Can = peak; break;
                case StationKind.SpacePort: case StationKind.Hub: case StationKind.Institute: case StationKind.GasWell: case StationKind.OilRig: s.Can = 0; break;
                default:
                    s.Can = s.Spec.IsStore ? (int)Math.Min(peak, s.Stock) : WeatherMw(s, peak, x, y, Now, DayTick);
                    break;
            }
            (s.Load, s.Taken) = (0, 0);
        }
        if (LaunchDone > 0 && Now >= LaunchDone) { LaunchDone = 0; Satellites++; }
    }

    /// <summary>So viel gäbe dieses Werk zu einer anderen Zeit.</summary>
    public int WeatherAt(Station s, long tick, int dayTick) { Settle(); return WeatherMw(s, PeakMw(s), Map.X(s.Cell), Map.Y(s.Cell), tick, dayTick); }

    /// <summary>Alles, was am Wetter hängt. Auch für die Vorschau, deshalb mit eigener Zeit.</summary>
    int WeatherMw(Station s, int peak, int x, int y, long tick, int dayTick)
    {
        int calm = s.Kind is StationKind.Wind or StationKind.Solar or StationKind.Updraft or StationKind.Kite ? ExamCalm(tick) : 100; // Prozent, in der Dunkelflaute fast nichts
        long mw = (long)peak * WeatherPermille(s.Kind, x, y, tick, dayTick) / 1000 * s.Site / 1000 * s.Beside / 100 * calm / 100;
        if (s.Kind == StationKind.Lightning && mw > 0) mw = mw * (400 + (long)(Rng.Mix((ulong)tick * 7919 + (ulong)s.Cell) % 601)) / 700; // jeder Einschlag ist anders
        return (int)mw;
    }

    /// <summary>Was das Wetter an dieser Stelle gerade hergibt, in Tausendsteln, noch ohne Güte des Platzes und Nachbarn.</summary>
    int WeatherPermille(StationKind kind, int x, int y, long tick, int dayTick) => WeatherPermille(kind, x, y, tick, dayTick, kind == StationKind.Aurora ? SolarStorm(tick) : 0);
    int WeatherPermille(StationKind kind, int x, int y, long tick, int dayTick, int solarStorm)
    {
        switch (kind)
        {
            case StationKind.Wind: return Weather.Wind(x, y, tick);
            case StationKind.Solar: return Weather.Sun(x, y, tick, dayTick) * (1000 - Weather.Cloud(x, y, tick) * 3 / 4) / 1000;
            case StationKind.Tide: return Weather.Tide(x, y, tick);
            case StationKind.Updraft: // das Glasdach hält die Wärme vom Tag fest
                return 600 + (Weather.Sun(x, y, tick, dayTick) + Weather.Sun(x, y, tick, dayTick - World.DayTicks / 8)) / 5;
            case StationKind.Kite: return Weather.Storm(x, y, tick) ? 0 : Math.Clamp(7000 - Math.Abs(y * 1000 - Weather.Jet(tick)), 0, 4000) / 4;
            case StationKind.Lightning: return Weather.Storm(x, y, tick) ? 700 : 0;
            case StationKind.Aurora: return 90 + solarStorm * 91 / 100;
            default: return 0;
        }
    }

    readonly Dictionary<StationKind, int[]> _rowMean = new();
    /// <summary>Womit das Wetter in dieser Zeile der Karte im Schnitt über viele Tage zu rechnen gibt, in Tausendsteln.</summary>
    int RowMean(StationKind kind, int y)
    {
        if (!_rowMean.TryGetValue(kind, out var rows))
        {
            rows = new int[Map.Height];
            const int samples = 240;
            for (int row = 0; row < rows.Length; row++)
            {
                long sum = 0;
                for (int i = 0; i < samples; i++) { long tick = i * 7_919L; sum += WeatherPermille(kind, (i * 7 + 3) % Map.Width, row, tick, (int)(tick % World.DayTicks), Weather.SolarStorm(tick)); } // ohne den Sturm einer Prüfung, das hier wird nur einmal gerechnet
                rows[row] = (int)(sum / samples);
            }
            _rowMean[kind] = rows;
        }
        return rows[y];
    }

    /// <summary>Öl in den Tanks aller Häfen, in MW mal Sekunde.</summary>
    public long OilStock { get; internal set; }
    public long OilRoom => 600L * _stations.Where(s => s.Kind is StationKind.Oil or StationKind.OilRig).Sum(s => (long)PeakMw(s));
    long OilNeed() { long need = 0; foreach (var s in _stations) if (s.Kind == StationKind.Oil) need += PeakMw(s); return need; }
    public int RigMw(Station s) => Map.FieldOn(s.Cell) is { Empty: false } f ? (int)(PeakMw(s) * (200 + 800 * f.Left / f.Max) / 1000) : 0;
    public int WellMw(Station s) => Map.FieldOn(s.Cell) is { Empty: false } ? PeakMw(s) : 0;

    // ---- Verteilen ----

    Station?[] _source = [];
    int _phase;

    /// <summary>Gibt zurück, was die Sekunde gebracht hat, in MW mal $/MWh. 3600 davon sind ein Dollar.</summary>
    long Distribute()
    {
        long cents = 0;
        int lost = 0;
        _net.Clear();
        Array.Clear(_want); Array.Clear(_spare); Array.Clear(_spareFuel); Array.Clear(MwOf);
        if (_source.Length != _give.Length) _source = new Station?[_give.Length];
        Array.Clear(_source);
        foreach (var s in _stations) if (s.Node >= 0) _source[s.Node] = s;
        foreach (var p in _places) { _want[p.Index] = p.DemandMw; (p.SuppliedMw, p.CleanMw, p.CopyLoad, p.TakenMw, p.LostMw) = (0, 0, 0, 0, 0); }

        void Sent(int from, int to, int sent, int got)
        {
            lost += sent - got;
            bool clean = true; int run = 0, partly = 0;
            if (from >= _realNodes) { bool sky = from == _skyNode; clean = sky; run = (sky ? StationKind.Receiver : StationKind.Gas).Spec().Run; partly = FossilClean; MwOf[(int)(sky ? StationKind.Receiver : StationKind.Gas)] += sent; }
            else if (_source[from] is { } s) { s.Load += sent; clean = s.Spec.Clean; run = s.Spec.Run; partly = FossilClean; MwOf[(int)s.Kind] += sent; }
            else if (_phase == PhaseCopy) { _places[from].CopyLoad += sent; clean = false; partly = _places[from].CopyClean; run = StationKind.Copy.Spec().Run; MwOf[(int)StationKind.Copy] += sent; }
            else { _places[from].TakenMw += sent; clean = false; partly = _places[from].OfferClean; MwOf[(int)StationKind.Home] += sent; }
            cents -= (long)sent * run;
            if (_phase >= PhaseExport) { Received(to, got); return; }
            var p = _places[to];
            p.SuppliedMw += got; p.LostMw += sent - got; p.CleanMw += clean ? got : got * partly / 100;
            long paid = (long)got * p.Site.Price * p.PricePercent / 100;
            cents += paid; _paid[p.Index] += paid;
        }
        void Offer(Merit rank)
        {
            Array.Clear(_give);
            foreach (var s in _stations)
            {
                if (s.Node < 0 || s.Kind is StationKind.Gas or StationKind.Receiver) continue;
                int left = s.Can - s.Load, kept = 0;
                if (s.Kind == StationKind.Coal && rank == Merit.Fuel) left -= _spare[s.Node]; // das hat vorhin schon keiner genommen und zählt als Überschuss
                var merit = s.Spec.Merit;
                if (s.Kind == StationKind.Coal && rank == Merit.Constant) { kept = Math.Max(0, Math.Min(s.Can, s.Last - PeakMw(s) / 150)); if (kept > 0) _give[s.Node] = kept; continue; } // so schnell geht es nicht herunter
                if (merit == Merit.Reserve || s.Kind == StationKind.Hydro)
                {
                    // Die obere Hälfte wird im Alltag gebraucht, die untere bleibt für den Notfall
                    long room = s.Kind == StationKind.Hydro ? LakeRoom(s) : StoreRoom(s), above = s.Stock - room / 2;
                    if (rank == Merit.Cheap) left = (int)Math.Clamp(above, 0, left); else if (rank != Merit.Reserve) continue;
                }
                else if (merit != rank) continue;
                if (left > 0) _give[s.Node] += left;
            }
            if (rank == Merit.Weather && SkyMw > 0) _give[_skyNode] = SkyAt(Now);
            if (rank == Merit.Dear)
                for (int i = 0; i < _pipes.Count; i++) _give[_realNodes + i] = (int)Math.Min(int.MaxValue / 4, _pipes[i].Sum(w => (long)WellMw(_stations[w])));
        }
        // Mit Vorrang nehmen sich die Institute von jeder Quelle zuerst, nur die Reserve bleibt den Orten
        void Serve(bool study = true)
        {
            if (study && Labs == LabMode.First) { _phase = PhaseUse; _net.Run(_give, _study, Sent); _phase = PhasePlaces; }
            _net.Run(_give, _want, Sent);
        }
        void Keep(int[] to) { for (int i = 0; i < _give.Length; i++) to[i] += _give[i]; }

        foreach (var s in _stations) if (s.Edge >= 0) _net.Cap[s.Edge] = s.Can;
        WishStudy();
        _phase = PhasePlaces; var gasLeft = new int[_pipes.Count]; int skyLeft = 0;
        foreach (var rank in Ranks)
        {
            Offer(rank);
            Serve(rank != Merit.Reserve);
            if (rank == Merit.Weather) skyLeft = _give[_skyNode]; else if (rank == Merit.Dear) Array.Copy(_give, _realNodes, gasLeft, 0, gasLeft.Length);
            if (rank is Merit.Constant or Merit.Weather or Merit.Cheap) Keep(_spare);
            else if (rank == Merit.Fuel) Keep(_spareFuel);
            if (rank == Merit.Fuel)
            {
                // Eigene Fabriken und Baupläne sitzen im Ort selbst und dürfen auch den Nachbarn helfen
                Array.Clear(_give);
                foreach (var p in _places) if (p.Own) _give[p.Index] = p.OfferMw;
                Serve();
                Keep(_spareFuel);
                Array.Clear(_give);
                foreach (var p in _places) if (p.Copy > 0) _give[p.Index] = CopyMw(p);
                _phase = PhaseCopy;
                _net.Run(_give, _want, Sent);
                _phase = PhasePlaces;
            }
        }
        CountIdle(gasLeft, skyLeft);
        cents += Trade();
        // Von den Speichern selbst nicht noch einmal laden
        foreach (var s in _stations) if (s.Node >= 0 && (s.Spec.IsStore || s.Kind == StationKind.Hydro)) _spare[s.Node] = s.Kind == StationKind.Hydro && s.Stock >= LakeRoom(s) ? Math.Max(0, Math.Min(s.Can, Inflow(s)) - s.Load) : 0;

        // Danach nach oben, dann in die Speicher, zuletzt zünden und forschen
        _phase = PhaseExport;
        ExportMw = 0;
        if (ExportWish > 0) { Array.Clear(_want); _want[0] = ExportWish; _net.Run(_spare, _want, Sent); _net.Run(_spareFuel, _want, Sent); }
        _phase = PhaseStore;
        Array.Clear(_want);
        bool igniting = _stations.Any(s => s.Kind == StationKind.Fusion && !s.Lit && s.Heat >= 0); // dann wird nicht geladen
        if (!igniting) foreach (var s in _stations) if (s.Spec.IsStore && s.Load == 0) _want[s.Node] = StoreWish(s);
        _net.Run(_spare, _want, Sent);
        foreach (var s in _stations) if (s.Spec.IsStore && s.Node >= 0 && s.Stock * 2 >= StoreRoom(s)) _want[s.Node] = 0; // mit Kohle nur bis zur Hälfte
        _net.Run(_spareFuel, _want, Sent);
        _phase = PhaseUse;
        Array.Clear(_want);
        foreach (var s in _stations)
            if (s.Kind == StationKind.Fusion && !s.Lit && s.Heat >= 0) _want[s.Node] = IgnitionMw(s);
        _net.Run(_spare, _want, Sent); _net.Run(_spareFuel, _want, Sent);
        if (igniting)
        {
            Array.Clear(_give);
            foreach (var s in _stations) if (s.Spec.IsStore) _give[s.Node] = s.Can - s.Load;
            _net.Run(_give, _want, Sent);
        }
        _net.Run(_spare, _study, Sent); _net.Run(_spareFuel, _study, Sent);
        // Was jetzt noch übrig ist, könnte nach oben gehen, soweit es durch die Leitungen bis zur Heimat passt. Auch was die Institute nur als Rest bekommen
        for (int i = 0; i < _spare.Length; i++) _spareFuel[i] += _spare[i];
        if (Labs == LabMode.Rest) foreach (var s in _stations) if (s.Kind == StationKind.Institute) _spareFuel[s.Node] += s.Taken;
        ExportOffer = (int)Math.Min((ExportMw + _net.Reach(_spareFuel, 0)) * 95 / 100, int.MaxValue / 4);

        foreach (var s in _stations) if (s.Edge >= 0) { s.Load = _net.Flow[s.Edge]; if (s.Kind == StationKind.Gas) TakeGas(s); }
        foreach (var l in _lines) l.Flow = l.Edge >= 0 ? _net.Flow[l.Edge] : 0;
        LostMw = lost; SuppliedMw = _places.Sum(p => p.SuppliedMw);
        if (_places.Any(p => p.Connected && !p.FullyLit)) ShortSeconds++;
        foreach (var p in _places)
        {
            if (p.Own) continue;
            if (p.SuppliedMw > 0) p.Clean += (int)(((long)p.CleanMw * 1_000_000 / p.SuppliedMw - p.Clean) / 400);
            p.Earned += _paid[p.Index] / 3600; _paid[p.Index] %= 3600;
        }
        return cents;
    }
    const int PhasePlaces = 0, PhaseCopy = 1, PhaseExport = 2, PhaseStore = 3, PhaseUse = 4;
    static readonly Merit[] Ranks = [Merit.Constant, Merit.Weather, Merit.Cheap, Merit.Fuel, Merit.Dear, Merit.Reserve];
    readonly long[] _paid = new long[16];

    void WishStudy()
    {
        Array.Clear(_study);
        if (Labs != LabMode.Off) foreach (var s in _stations) if (s.Kind == StationKind.Institute) _study[s.Node] = PeakMw(s);
    }
    int StoreWish(Station s) => (int)Math.Clamp((StoreRoom(s) - s.Stock) * 100 / s.Spec.Efficiency, 0, PeakMw(s));
    public int IgnitionMw(Station s) => (int)((long)PeakMw(s) * IgnitePercent / 100);

    void Received(int node, int got)
    {
        if (_phase == PhaseExport) { ExportMw += got; return; }
        if (_source[node] is { } s) s.Taken += got;
    }

    void TakeGas(Station s)
    {
        for (int i = 0; i < _pipes.Count; i++)
        {
            if (!SharesPipe(s, i)) continue;
            long wells = _pipes[i].Sum(w => (long)WellMw(_stations[w]));
            if (wells == 0) return;
            foreach (int w in _pipes[i]) if (Map.FieldOn(_stations[w].Cell) is { } f) f.Left = Math.Max(0, f.Left - (s.Load * (long)WellMw(_stations[w]) * FieldUse / 100 + wells - 1) / wells);
            return;
        }
    }
    readonly Dictionary<int, int> _pipeOf = new();
    bool SharesPipe(Station s, int pipe) => _pipeOf.TryGetValue(s.Cell, out int g) && g == pipe;

    /// <summary>So träge folgen die Algen dem Schornstein nebenan. Ein Gaskraftwerk, das nur abends läuft, zählt entsprechend wenig.</summary>
    const int SmokeSeconds = 240;

    /// <summary>Vorräte nach dem Verteilen anpassen.</summary>
    void Use()
    {
        long oil = 0, pumped = 0;
        foreach (var s in _stations)
        {
            if (s.Kind.IsFossil()) { int more = (int)((long)s.Load * 1_000_000 / PeakMw(s)) - s.Smoke; s.Smoke += Math.Sign(more) * ((Math.Abs(more) + SmokeSeconds - 1) / SmokeSeconds); }
            switch (s.Kind)
            {
                case StationKind.Coal:
                    s.Last = s.Load;
                    if (Fullest(s.Coal) is { } f && s.Load > 0) { int before = f.Dug; f.Left = Math.Max(0, f.Left - (s.Load * (long)FieldUse + 99) / 100); if (f.Dug != before) Changes++; }
                    break;
                case StationKind.Geo: if (Map.FieldOn(s.Cell) is { } h) h.Left = Math.Max(h.Max / 10, h.Left - s.Can); break; // die Wärme kommt heraus, ob sie einer nimmt oder nicht
                case StationKind.Hydro: s.Stock -= s.Load; break;
                case StationKind.Oil: oil += s.Load; break;
                case StationKind.OilRig:
                    if (OilStock + pumped < OilRoom && Map.FieldOn(s.Cell) is { } o) { int mw = (int)Math.Min(RigMw(s), o.Left); o.Left -= mw * (long)FieldUse / 100; pumped += mw; }
                    break;
                case StationKind.Nuclear:
                    if (s.Can == 0) { s.Unsold = 0; break; }
                    s.Unsold = s.Load * 100L < s.Can * 70L ? s.Unsold + 1 : Math.Max(0, s.Unsold - 2);
                    if (s.Unsold >= 60) { s.Unsold = 0; s.Rest = NuclearRest; }
                    break;
                case StationKind.Fusion:
                    if (s.Lit)
                    {
                        s.Unsold = s.Load * 100L < s.Can * 15L ? s.Unsold + 1 : 0;
                        if (s.Unsold >= 60) { s.Lit = false; s.Heat = -1; s.Unsold = 0; }
                    }
                    else if (s.Heat >= 0)
                    {
                        // Eine Minute lang braucht sie den vollen Strom, sonst kühlt sie wieder ab
                        s.Heat = s.Taken * 100L >= IgnitionMw(s) * 98L ? s.Heat + IgniteSpeed : Math.Max(0, s.Heat - 2);
                        if (s.Heat >= 60) { s.Lit = true; s.Heat = -1; }
                    }
                    break;
                case StationKind.Institute: Study += s.Taken; break;
                default:
                    if (s.Spec.IsStore) s.Stock = Math.Clamp(s.Stock - s.Load + (long)s.Taken * s.Spec.Efficiency / 100, 0, StoreRoom(s));
                    break;
            }
        }
        OilStock = Math.Clamp(OilStock + pumped - oil, 0, Math.Max(OilRoom, 0));
    }

    // ---- Reicht es auch heute Abend? ----

    /// <summary>
    /// Rechnet den schlimmsten Abend durch: alle Orte zugleich am teuersten Punkt des Tages, Sonne weg, wenig Wind. Ein Ort wächst nur,
    /// wenn er auch dann alles bekäme. So wird es nie dunkel, nur weil er gewachsen ist.
    /// </summary>
    void Plan()
    {
        var flows = (int[])_net.Flow.Clone();
        _net.Clear();
        Array.Clear(_give); Array.Clear(_want);
        var average = new long[_give.Length]; var need = new long[_give.Length];
        foreach (var s in _stations)
        {
            if (s.Node < 0) continue;
            int firm = FirmMw(s);
            if (s.Edge >= 0) _net.Cap[s.Edge] = firm; else _give[s.Node] += firm;
            average[_component[s.Node]] += MeanMw(s);
        }
        for (int i = 0; i < _pipes.Count; i++) _give[_realNodes + i] = (int)Math.Min(int.MaxValue / 4, _pipes[i].Sum(w => (long)WellMw(_stations[w])));
        _give[_skyNode] = (int)((long)SkyMw * (100 - StormSky) / 100);
        foreach (var p in _places) if (CopyMw(p) + (p.Own ? p.OfferMw : 0) is > 0 and var own) { _give[p.Index] += own; average[_component[p.Index]] += own; }
        var wish = new int[_places.Count];
        foreach (var p in _places)
        {
            if (p.Own) continue;
            wish[p.Index] = _want[p.Index] = (int)((long)PlanMw(p) * (100 + (p.Built ? 0 : p.Type.ReservePercent)) / 100);
            need[_component[p.Index]] += (long)p.YourDayMw * MeanLoad(p.Type) / 100;
        }
        if (Labs == LabMode.First)
        {
            // Institute mit Vorrang fehlen den Orten auch am Abend
            WishStudy();
            foreach (var s in _stations) if (s.Kind == StationKind.Institute) need[_component[s.Node]] += PeakMw(s);
            _net.Run(_give, _study);
        }
        _net.Run(_give, _want);
        // Was in jedem Netz am schlimmsten Abend übrig bliebe. Fehlt trotzdem etwas, liegt es an einer vollen Leitung
        var left = new long[_give.Length];
        for (int i = 0; i < _realNodes; i++) left[_component[i]] += _give[i];
        foreach (var s in _stations) if (s.Edge >= 0) left[_component[s.Node]] += Math.Min(_net.Cap[s.Edge] - _net.Flow[s.Edge], _give[s.Kind == StationKind.Receiver ? _skyNode : _realNodes + _pipeOf[s.Cell]]);
        foreach (var p in _places)
        {
            bool jam = _want[p.Index] > 0 && left[_component[p.Index]] >= _want[p.Index];
            p.Firm = _want[p.Index] * 100L <= wish[p.Index];
            p.Limit = p.Own || p.Built ? PlaceLimit.Done : !p.Connected ? PlaceLimit.NoLine : !p.FullyLit || p.BoughtMw > 0 ? jam ? PlaceLimit.FullLine : PlaceLimit.NoPower
                : !p.Firm ? jam ? PlaceLimit.FullLine : PlaceLimit.Evening
                : average[_component[p.Index]] * 93 < need[_component[p.Index]] * 100 ? PlaceLimit.Average
                : p.CleanMean < p.Type.CleanPercent * 100 ? PlaceLimit.Dirty
                : p.Type.Lines > 1 && LinesTo(p) < p.Type.Lines ? PlaceLimit.SecondLine : PlaceLimit.None;
        }
        foreach (var l in _lines) l.EveningFlow = l.Edge >= 0 ? Math.Abs(_net.Flow[l.Edge]) : 0;
        flows.CopyTo(_net.Flow, 0);
    }
    /// <summary>Größter Bedarf am Abend. Mit Zeitzonen haben nicht alle zugleich Abend, das zählt hier nicht als Reserve.</summary>
    static int PlanMw(Place p) => p.PeakMw;
    public static int MeanLoad(PlaceType t) => (100 * 63 + (100 + t.EveningPercent) / 2 * 20 + t.EveningPercent * 12 + t.NightPercent * 5) / 100;
    /// <summary>Fernleitungen, die hier ankommen und jede für sich Strom bringen könnten. Kurze Kabel im Ortsnetz zählen nicht, tote Enden auch nicht.</summary>
    public int LinesTo(Place p)
    {
        var fed = Fed(p);
        return _lines.Count(l => l.Kind == LineKind.Power && l.Length > TownReach && (l.A == p.Cell || l.B == p.Cell) && fed(l.A == p.Cell ? l.B : l.A));
    }
    /// <summary>Führt eine Leitung zu diesem Feld zu einem Kraftwerk, ohne über den Ort selbst zu gehen?</summary>
    public Predicate<int> Fed(Place p)
    {
        Settle();
        var root = Enumerable.Range(0, _realNodes).ToArray(); var power = new bool[_realNodes];
        int Root(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        foreach (var l in _lines) if (l.Edge >= 0 && l.A != p.Cell && l.B != p.Cell) root[Root(NodeAt(l.A))] = Root(NodeAt(l.B));
        foreach (var s in _stations) if (s.Node >= 0 && s.Spec.MakesPower && !s.Spec.IsStore) power[Root(s.Node)] = true;
        foreach (var q in _places) if (q != p && (q.Own || q.Copy > 0)) power[Root(q.Index)] = true;
        return cell => NodeAt(cell) is >= 0 and var n && n != p.Index && power[Root(n)];
    }

    /// <summary>Darauf ist auch an einem schlechten Abend Verlass.</summary>
    public int FirmMw(Station s)
    {
        int peak = PeakMw(s);
        return s.Kind switch
        {
            StationKind.Coal => Fullest(s.Coal) == null ? 0 : peak,
            StationKind.Gas => s.Edge >= 0 ? peak : 0,
            StationKind.Oil => (int)(peak * OilPermille(OilStock / 400) / 1000),
            StationKind.Wind => (int)((long)peak * s.Site / 1000 * s.Beside / 100 * 15 / 100),
            StationKind.Solar or StationKind.Tide or StationKind.Lightning => 0,
            StationKind.Updraft => (int)((long)peak * s.Site / 1000 * 60 / 100),
            StationKind.Kite => peak * 10 / 100,
            StationKind.Aurora => peak * 9 / 100,
            StationKind.Hydro => (int)Math.Min(peak, (long)Inflow(s) * 3),
            StationKind.Geo or StationKind.Waste or StationKind.Algae or StationKind.Fusion => s.Can,
            StationKind.Nuclear => peak,
            StationKind.Ocean => (int)((long)peak * s.Beside / 100),
            StationKind.Receiver => (int)((long)peak * (100 - StormSky) / 100),
            _ => s.Spec.IsStore ? (int)Math.Min(peak, StoreRoom(s) / 330) : 0, // so lang ist ein Abend
        };
    }

    /// <summary>So weit reicht das Öl für alle Ölkraftwerke zusammen, mit einem Zuschuss aus den Tanks.</summary>
    long OilPermille(long extraMw)
    {
        long need = OilNeed(), have = extraMw;
        foreach (var s in _stations) if (s.Kind == StationKind.OilRig) have += RigMw(s);
        return need == 0 ? 0 : Math.Min(1000, have * 1000 / need);
    }
    /// <summary>So weit reichen die Satelliten für alle Empfänger.</summary>
    long SkyPermille()
    {
        long need = 0;
        foreach (var s in _stations) if (s.Kind == StationKind.Receiver) need += PeakMw(s);
        return need == 0 ? 0 : Math.Min(1000, SkyMw * 1000L / need);
    }
    /// <summary>So weit reichen die Bohrungen am selben Rohr.</summary>
    long GasPermille(Station gas)
    {
        if (!_pipeOf.TryGetValue(gas.Cell, out int g) || g >= _pipes.Count) return 0;
        long need = 0;
        foreach (var s in _stations) if (s.Kind == StationKind.Gas && SharesPipe(s, g)) need += PeakMw(s);
        return need == 0 ? 0 : Math.Min(1000, _pipes[g].Sum(w => (long)WellMw(_stations[w])) * 1000 / need);
    }

    /// <summary>So viel bringt es im Schnitt über viele Tage.</summary>
    public int MeanMw(Station s) => s.Kind switch
    {
        StationKind.Oil => (int)(PeakMw(s) * OilPermille(0) / 1000),
        StationKind.Gas => (int)(PeakMw(s) * GasPermille(s) / 1000),
        StationKind.Coal or StationKind.Geo or StationKind.Waste or StationKind.Fusion => FirmMw(s),
        StationKind.Algae => s.Can,
        StationKind.Receiver => (int)(PeakMw(s) * SkyPermille() / 1000),
        StationKind.Hydro => Inflow(s),
        _ => s.Spec.IsStore || !s.Spec.MakesPower ? 0 : (int)((long)PeakMw(s) * MeanPercent(s.Kind, s.Cell, s.Site, s.Beside) / 100),
    };

    // ---- Wachsen ----

    long Grow()
    {
        long bonus = 0;
        foreach (var p in _places)
        {
            if (p.Own) { if (p.Built) Learned.Add(p.Site.Climate); continue; }
            if (p.Limit != PlaceLimit.None || !p.FullyLit || p.BoughtMw > 0) continue;
            p.Size = Math.Min(Place.Full, p.Size + GrowthAt(p));
            if (p.Built) { Learned.Add(p.Site.Climate); Changes++; }
            if (p.Level <= p.PaidLevel) continue;
            p.PaidLevel = p.Level;
            bonus += (long)p.YourDayMw * p.Site.Price / 60 * 2; // zwei Minuten Einnahmen mit deinen Kunden
            News.Enqueue((p, p.Level));
        }
        return bonus;
    }
    public int GrowthPercent = 100;
    /// <summary>So viel wächst er in einer Sekunde.</summary>
    int GrowthAt(Place p) => Place.Full / (Spec.Minutes * 60) * GrowthPercent / 100 * p.GrowthPercent / 100;
    /// <summary>Alles ist gewachsen. Orte, die eine fremde Firma führt, zählen, sobald sie von dir nichts mehr brauchen.</summary>
    public bool AllBuilt => _places.All(p => p.Built || p.Held);
}
