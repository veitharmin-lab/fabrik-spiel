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
    /// <summary>Welche Leitung gerade ausgefallen ist.</summary>
    public Line? Broken { get; private set; }

    internal bool StartExam()
    {
        if (Exam is not (ExamState.Ready or ExamState.Failed) || !AllBuilt) return false;
        (Exam, ExamStart, ExamDark) = (ExamState.Coming, Now + ExamNotice, 0);
        return true;
    }

    void StepExam()
    {
        if (Exam == ExamState.Locked && AllBuilt) Exam = ExamState.Ready;
        if (Exam == ExamState.Coming && Now >= ExamStart) Exam = ExamState.Running;
        Broken = null;
        if (Exam != ExamState.Running) return;
        if (_places.Any(p => !p.Own && p.SuppliedMw * 100L < p.DemandMw * 99L) && Now > ExamStart) ExamDark++;
        if (ExamDark > ExamSlack) { Exam = ExamState.Failed; return; }
        if (Now >= ExamStart + ExamLength) { Exam = ExamState.Passed; return; }
        if (Spec.Layer != Layer.Continent) return;
        // Reihum fällt für eine halbe Minute je eine lange Leitung aus, die vollste zuerst
        int second = (int)((Now - ExamStart) / World.TicksPerSecond), turn = second / 40;
        var lines = _lines.Where(l => l.Kind == LineKind.Power && l.Length > LineRules.FreeCells * 150).ToList();
        if (lines.Count == 0) return;
        var broken = lines.FirstOrDefault(l => l.OutUntil > Now);
        if (broken == null && second % 40 == 10) { broken = lines[turn % lines.Count]; broken.OutUntil = Now + 25 * World.TicksPerSecond; }
        Broken = broken;
    }

    /// <summary>So viel Prozent von Wind und Sonne bleiben zu dieser Zeit.</summary>
    int ExamCalm(long tick)
    {
        if (Spec.Layer != Layer.Country || Exam is not (ExamState.Coming or ExamState.Running)) return 100;
        const int fade = 60 * World.TicksPerSecond, low = 8;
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

    /// <summary>
    /// Was zu einem späteren Zeitpunkt gebraucht wird und was die Werke dann hergeben: vom Wetter abhängig, regelbar und aus Speichern.
    /// Das Netz bleibt dabei außen vor. Das Wetter kennt das Spiel im Voraus, die Vorhersage stimmt also.
    /// </summary>
    public (int Demand, int Weather, int Steady, int Store) Forecast(long tick, int dayTick)
    {
        int demand = _places.Sum(p => p.Own ? 0 : DemandAt(p, dayTick)), weather = 0, steady = _places.Sum(p => CopyMw(p) + (p.Own ? p.OfferMw : 0)), store = 0;
        foreach (var s in _stations)
        {
            if (s.Kind == StationKind.Receiver || !s.Spec.MakesPower && !s.Spec.IsStore) continue;
            if (s.Spec.IsStore) store += FirmMw(s);
            else if (s.Spec.Merit == Merit.Weather) weather += WeatherMw(s, PeakMw(s), Map.X(s.Cell), Map.Y(s.Cell), tick, dayTick);
            else steady += FirmMw(s);
        }
        steady += Math.Min(SkyMw, _stations.Where(s => s.Kind == StationKind.Receiver).Sum(PeakMw));
        return (demand, weather, steady, store);
    }
}
