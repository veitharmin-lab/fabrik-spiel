namespace Fabrik.Sim;

public enum ExamState : byte { Locked, Ready, Coming, Running, Failed, Passed }

// Prüfung am Ende jeder Ebene. Sie testet genau das, was auf dieser Ebene neu war, und kündigt sich vorher an.
public sealed partial class Board
{
    public const int ExamNotice = World.DayTicks / 4, ExamLength = World.DayTicks;
    /// <summary>So viele Sekunden darf es zusammen irgendwo dunkel sein.</summary>
    public const int ExamSlack = 40;

    public ExamState Exam { get; internal set; }
    /// <summary>Ab diesem Tick läuft die Prüfung.</summary>
    public long ExamStart { get; internal set; }
    /// <summary>So viele Sekunden war es während der Prüfung schon dunkel.</summary>
    public int ExamDark { get; internal set; }
    /// <summary>Wo es in der letzten Prüfung am längsten dunkel war, wie lange dort, und wie viel MW im schlimmsten Moment gefehlt haben.</summary>
    public Place? ExamWorst => _examDark.Length > 0 && _examDark.Max() is > 0 and var most ? _places[Array.IndexOf(_examDark, most)] : null;
    public int ExamWorstSeconds => _examDark.Length > 0 ? _examDark.Max() : 0;
    public int ExamGapMw { get; private set; }
    int[] _examDark = [];
    /// <summary>Welche Leitung gerade ausgefallen ist.</summary>
    public Line? Broken { get; private set; }
    // Beides gilt für die Verbindung von Feld zu Feld, sonst wäre ein Ausfall mit Abreißen und Neubauen vorbei
    readonly Dictionary<(int A, int B), long> _outages = new(); // bis zu diesem Tick ist sie weg
    readonly HashSet<(int A, int B)> _tested = new();           // war in dieser Prüfung schon dran
    const int OutageSeconds = 25, OutageEvery = 40;
    bool Tests => Exam == ExamState.Running && Spec.Layer == Layer.Continent;

    /// <summary>Lässt sich die Prüfung jetzt starten?</summary>
    public bool CanStartExam => Exam is ExamState.Ready or ExamState.Failed && AllBuilt && MarketReady;
    /// <summary>Bereit ist sie nur, solange alles fertig ist. Wer einen fertigen Ort als Region übernimmt, muss den erst wieder aufbauen.</summary>
    internal void Judge()
    {
        if (Exam == ExamState.Locked && AllBuilt) Exam = ExamState.Ready;
        else if (Exam is ExamState.Ready or ExamState.Failed && !AllBuilt) Exam = ExamState.Locked;
    }

    internal bool StartExam()
    {
        if (!CanStartExam) return false;
        (Exam, ExamStart, ExamDark, ExamGapMw, _examDark) = (ExamState.Coming, Now + ExamNotice, 0, 0, new int[_places.Count]);
        _outages.Clear(); _tested.Clear();
        return true;
    }

    void StepExam()
    {
        Judge();
        if (Exam == ExamState.Coming && Now >= ExamStart) Exam = ExamState.Running;
        Broken = null;
        if (Exam != ExamState.Running) return;
        if (Now > ExamStart)
        {
            if (_examDark.Length != _places.Count) _examDark = new int[_places.Count];
            bool dark = false; int gap = 0;
            foreach (var p in _places)
            {
                if (p.Own || p.SuppliedMw * 100L >= p.DemandMw * 99L) continue;
                dark = true; gap += p.DemandMw - p.SuppliedMw; _examDark[p.Index]++;
            }
            if (dark) ExamDark++;
            ExamGapMw = Math.Max(ExamGapMw, gap);
        }
        if (ExamDark > ExamSlack) { Exam = ExamState.Failed; return; }
        if (Now >= ExamStart + ExamLength) { Exam = ExamState.Passed; return; }
        if (!Tests) return;
        if ((Now - ExamStart) / World.TicksPerSecond % OutageEvery == 10 && NextOutage() is { } next)
        {
            _tested.Add(next.Ends); _outages[next.Ends] = Now + OutageSeconds * World.TicksPerSecond;
            foreach (var l in _lines) if (l.Kind == LineKind.Power && l.Ends == next.Ends) l.OutUntil = _outages[next.Ends];
        }
        Broken = _lines.FirstOrDefault(l => l.OutUntil > Now);
    }

    /// <summary>Als Nächstes fällt die Fernleitung aus, durch die gerade am meisten fließt. War jede einmal dran, geht es von vorn los.</summary>
    Line? NextOutage()
    {
        for (int round = 0; round < 2; round++)
        {
            Line? most = null;
            foreach (var l in _lines) if (l.Far && l.Flow != 0 && !_tested.Contains(l.Ends) && (most == null || Math.Abs(l.Flow) > Math.Abs(most.Flow))) most = l;
            if (most != null) return most;
            _tested.Clear();
        }
        return null;
    }

    long[][] SaveOutages() => _outages.Where(o => o.Value > Now).Select(o => o.Key).Union(_tested).Order().Select(k => new[] { k.A, k.B, Math.Max(0, _outages.GetValueOrDefault(k) - Now), _tested.Contains(k) ? 1 : 0 }).ToArray();
    void LoadOutages(long[][]? d)
    {
        foreach (var o in d ?? [])
        {
            var ends = ((int)o[0], (int)o[1]);
            if (o[2] > 0) _outages[ends] = Now + o[2];
            if (o[3] != 0) _tested.Add(ends);
        }
    }

    /// <summary>So viel Prozent von Wind und Sonne bleiben zu dieser Zeit.</summary>
    const int CalmPercent = 8;
    int ExamCalm(long tick)
    {
        if (Spec.Layer != Layer.Country || Exam is not (ExamState.Coming or ExamState.Running)) return 100;
        const int fade = 60 * World.TicksPerSecond, low = CalmPercent;
        if (tick < ExamStart - fade || tick > ExamStart + ExamLength) return 100;
        return tick >= ExamStart ? low : low + (100 - low) * (int)(ExamStart - tick) / fade;
    }

    // ---- Verlauf und Vorschau ----

    /// <summary>Ein Messpunkt alle zehn Sekunden: Bedarf, geliefert, dann je Gruppe die Leistung.</summary>
    public readonly record struct Sample(long Tick, int Demand, int Supplied, int Fossil, int Green, int Tech, int Store, int Net);
    public const int SamplesKept = 120; // ein Tag
    readonly Queue<Sample> _samples = new();
    public IReadOnlyCollection<Sample> Samples => _samples;

    void Record()
    {
        var g = new int[5];
        for (int i = 0; i < MwOf.Length; i++) g[(int)((StationKind)i).Spec().Group] += MwOf[i];
        _samples.Enqueue(new Sample(Now, DemandMw, SuppliedMw, g[0], g[1], g[2], g[3], g[4]));
        while (_samples.Count > SamplesKept) _samples.Dequeue();
    }

    /// <summary>Ein Punkt der Vorschau in MW. Missing fehlt trotz allem, Spare bliebe übrig und könnte in Speicher.</summary>
    public readonly record struct Ahead(int Demand, int Steady, int Weather, int Store, int Missing, int Spare);

    /// <summary>
    /// Der nächste Tag in Schritten: was gebraucht wird und was die Werke dann hergeben. Speicher zählen nur, soweit etwas drin ist, und
    /// getrennte Netze helfen einander nicht. Volle Leitungen bleiben außen vor, die meldet der Ort selbst.
    /// </summary>
    /// <param name="exam">So, als liefe ab sofort die Prüfung</param>
    public Ahead[] Outlook(int steps = 120, bool exam = false)
    {
        Settle();
        _whatIf = exam && Spec.Layer == Layer.Planet;
        var all = new Ahead[steps];
        int seconds = World.DayTicks / World.TicksPerSecond / steps;
        long allDishes = Math.Max(1, _stations.Where(s => s.Kind == StationKind.Receiver).Sum(s => (long)PeakMw(s)));
        double loss = SuppliedMw > 0 ? 1 + Math.Min(0.3, (double)LostMw / SuppliedMw) : 1.03;
        foreach (int net in _places.Where(p => p.Connected || !p.Own).Select(p => _component[p.Index]).Distinct().ToList())
        {
            var places = _places.Where(p => _component[p.Index] == net).ToList();
            var here = _stations.Where(s => s.Node >= 0 && _component[s.Node] == net).ToList();
            var windy = here.Where(s => s.Spec.Merit == Merit.Weather && s.Kind != StationKind.Receiver).ToList();
            var lakes = here.Where(s => s.Kind == StationKind.Hydro).ToList();
            var stores = here.Where(s => s.Spec.IsStore).ToList();
            long fixedMw = places.Sum(p => (long)CopyMw(p) + (p.Own ? p.OfferMw : 0)), dishes = here.Where(s => s.Kind == StationKind.Receiver).Sum(s => (long)PeakMw(s));
            foreach (var s in here) if (s.Kind != StationKind.Hydro && s.Spec.MakesPower && s.Spec.Merit is Merit.Constant or Merit.Fuel or Merit.Dear or Merit.Cheap && !lakes.Contains(s)) fixedMw += MeanMw(s);
            long lakeMw = lakes.Sum(s => (long)PeakMw(s)), lakeIn = lakes.Sum(s => (long)Inflow(s)), lakeRoom = lakes.Sum(LakeRoom), lake = lakes.Sum(s => s.Stock);
            long storeMw = stores.Sum(s => (long)PeakMw(s)), room = stores.Sum(StoreRoom), stock = stores.Sum(s => s.Stock);
            double back = room == 0 ? 0 : stores.Sum(s => (double)StoreRoom(s) * s.Spec.Efficiency) / room / 100;
            for (int i = 0; i < steps; i++)
            {
                int ahead = i * seconds * World.TicksPerSecond, dayTick = (DayTick + ahead) % World.DayTicks;
                long demand = places.Sum(p => p.Own ? 0L : DemandAt(p, dayTick)), need = (long)(demand * loss);
                long weather = windy.Sum(s => (long)WeatherMw(s, PeakMw(s), Map.X(s.Cell), Map.Y(s.Cell), Now + ahead, dayTick));
                weather += Math.Min(dishes, SkyAt(Now + ahead) * dishes / allDishes);
                if (exam && Spec.Layer == Layer.Country && ExamCalm(Now + ahead) == 100) weather = weather * CalmPercent / 100;
                lake = Math.Min(lakeRoom, lake + lakeIn * seconds);
                long water = Math.Clamp(need - fixedMw - weather, Math.Min(lakeMw, Math.Max(0, lake + lakeIn * seconds - lakeRoom) / seconds), Math.Min(lakeMw, lake / seconds));
                lake -= water * seconds;
                long steady = fixedMw + water, gap = need - steady - weather, give = 0, spare = 0;
                if (gap > 0) { give = Math.Min(gap, Math.Min(storeMw, stock / seconds)); stock -= give * seconds; gap -= give; }
                else { spare = -gap; gap = 0; stock = Math.Min(room, stock + (long)(Math.Min(spare, storeMw) * back) * seconds); }
                ref var a = ref all[i];
                a = new Ahead(a.Demand + (int)demand, a.Steady + (int)steady, a.Weather + (int)weather, a.Store + (int)give, a.Missing + (int)Math.Min(gap, demand), a.Spare + (int)spare);
            }
        }
        _whatIf = false;
        return all;
    }
    bool _whatIf; // die Vorschau tut so, als wäre Prüfung

    /// <summary>Stärke des Sonnensturms in Tausendsteln. In der Prüfung des Planeten kommt er immer, zur Mitte des Tages.</summary>
    public int SolarStorm(long tick)
    {
        int natural = _whatIf && Math.Abs(tick - Now - ExamLength / 2) < 90 * World.TicksPerSecond ? 1000 : Weather.SolarStorm(tick);
        if (Spec.Layer != Layer.Planet || Exam is not (ExamState.Coming or ExamState.Running)) return natural;
        const int edge = 20 * World.TicksPerSecond, half = 100 * World.TicksPerSecond;
        long off = half - Math.Abs(tick - ExamStart - ExamLength / 2);
        return Math.Max(natural, (int)Math.Clamp(off * 1000 / edge, 0, 1000));
    }
}
