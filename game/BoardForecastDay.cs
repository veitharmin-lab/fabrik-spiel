using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

/// <summary>
/// Der nächste Tag so, wie ihn die Vorschau zeigt. Rechnet Board.Outlook um: Die Leitungsverluste sind abgezogen, damit Bedarf und Strom zu den Zahlen
/// auf der Karte passen, und Orte ohne Leitung zählen nicht mit.
/// </summary>
public sealed class ForecastDay
{
    /// <summary>Alle zehn Sekunden ein Punkt. Feiner ändert sich auch der Bedarf nicht, und 280 Punkte dauern auf vollen Karten bis zu 15 ms.</summary>
    public const int Steps = 120;

    /// <summary>In MW. Steady, Weather, Store und Missing ergeben zusammen genau Demand.</summary>
    /// <param name="CanSteady">So viel gäbe es jederzeit, auch wenn es keiner braucht</param>
    /// <param name="CanWeather">So viel geben Wind und Sonne her</param>
    /// <param name="Jam">So viel von Missing gäbe es, es kommt nur nicht durch die Leitungen</param>
    /// <param name="Apart">So viel von Missing hat ein anderes Netz übrig, das nicht verbunden ist</param>
    public readonly record struct Point(int Demand, int Steady, int Weather, int Store, int Missing, int Spare, int CanSteady, int CanWeather, int Jam, int Apart);

    public readonly Point[] At = new Point[Steps];
    /// <summary>Wann Strom fehlt, von Punkt bis Punkt (der letzte gehört nicht mehr dazu).</summary>
    public readonly List<(int From, int To)> Gaps = new();
    /// <summary>Hier fehlt am meisten, -1 = es reicht immer.</summary>
    public readonly int Worst = -1;
    /// <summary>Teil des Tages, in dem Prüfung ist, von 0 bis 1.</summary>
    public readonly (float From, float To)? Exam;
    /// <summary>So viel fehlt gerade mehr, als die Vorschau meint, und Leitungen sind voll. Sie rechnet grob, was wirklich ankommt, geht vor.</summary>
    public readonly int Stuck;
    readonly int _now; // Uhrzeit der Heimat in Tausendsteln, Sonnenaufgang bei 0
    readonly bool _globe;
    readonly bool _alone; // keiner der fremden Orte hängt an einem Werk

    readonly bool[] _night = new bool[1000]; // je Tausendstel des Tages, ab jetzt. Auf dem Planeten sind die Nächte im Winter länger
    static readonly (int at, string name)[] Names = [(30, "Morgen"), (360, "Mittag"), (720, "Abend"), (900, "Nacht")];

    /// <param name="exam">So, als liefe ab sofort die Prüfung</param>
    public ForecastDay(Board b, bool exam)
    {
        _now = (int)(b.Weather.LocalDayTick(b.Places[0].Site.X, b.DayTick) * 1000L / World.DayTicks);
        for (int i = 0; i < _night.Length; i++) _night[i] = b.NightAhead(i * World.DayTicks / _night.Length);
        _globe = b.Spec.Layer == Layer.Planet;
        _alone = b.Places.Any(p => !p.Own) && !b.Places.Any(p => !p.Own && p.Connected);
        if (exam) Exam = (0, 1);
        else if (b.Exam is ExamState.Coming or ExamState.Running)
        {
            float start = (float)(b.ExamStart - b.Now) / World.DayTicks, end = start + (float)Board.ExamLength / World.DayTicks;
            Exam = (Math.Clamp(start, 0, 1), Math.Clamp(end, 0, 1));
        }
        var ahead = b.Outlook(Steps, exam);
        var alone = b.Places.Where(p => !p.Own && !p.Connected).ToList();
        for (int i = 0; i < Steps; i++)
        {
            var a = ahead[i];
            int dayTick = (b.DayTick + i * (World.DayTicks / Steps)) % World.DayTicks, none = alone.Sum(p => b.DemandAt(p, dayTick)); // dort fehlt immer alles
            int demand = a.Demand - none, missing = Math.Max(0, a.Missing - none);
            double sent = (double)a.Steady + a.Weather + a.Store + missing - a.Spare, share = sent > demand ? demand / sent : 1;
            int Left(double mw) => (int)Math.Round(mw * share);
            (missing, int store) = (Math.Min(Left(missing), demand), Left(a.Store));
            store = Math.Min(store, demand - missing);
            int weather = Math.Min(Left(a.Weather), demand - missing - store);
            At[i] = new Point(demand, demand - missing - store - weather, weather, store, missing, Left(a.Spare), Left(a.Steady), Left(a.Weather), Math.Min(Left(a.Jam), missing), Math.Min(Left(a.Apart), missing));
            if (missing * 100L <= demand) continue; // Kleinkram, den sieht man auch auf der Karte nicht
            if (Gaps.Count > 0 && Gaps[^1].To == i) Gaps[^1] = (Gaps[^1].From, i + 1); else Gaps.Add((i, i + 1));
            if (Worst < 0 || missing > At[Worst].Missing) Worst = i;
        }
        int gone = b.Places.Where(p => p.Connected && !p.Own).Sum(p => Math.Max(0, p.DemandMw - p.SuppliedMw)) - At[0].Missing;
        if (!exam && gone * 20L > At[0].Demand && b.Lines.Any(BoardUi.IsFull)) Stuck = gone;
    }

    /// <summary>Uhrzeit der Heimat in Tausendsteln an dieser Stelle des Tages, 0 = jetzt, 1 = in einem Tag.</summary>
    int Clock(double share) => (int)(_now + share * 1000) % 1000;
    public bool IsNight(double share) => _night[Math.Clamp((int)(share * _night.Length), 0, _night.Length - 1)];

    /// <summary>Wo Morgen, Mittag, Abend und Nacht liegen, von 0 bis 1. Nah am linken Rand steht schon „jetzt“.</summary>
    public IEnumerable<(float At, string Name)> Words => Names.Select(n => (At: (n.at - _now + 1000) % 1000 / 1000f, Name: T(n.name))).Where(w => w.At is > 0.12f and < 0.94f);

    /// <summary>Der Punkt am Abend und der in der Nacht, auf die es ankommt: wo am meisten fehlt, sonst wo die Speicher am meisten geben, sonst wo es am engsten ist.</summary>
    public Point Evening => Pick(680, 800);
    public Point Night => Pick(900, 1000);
    Point Pick(int from, int to) => Enumerable.Range(0, Steps).Where(i => Clock((double)i / Steps) is var t && t >= from && t < to).Select(i => At[i]).OrderByDescending(a => a.Missing).ThenByDescending(a => a.Store).ThenBy(a => a.Spare).First();

    /// <summary>Am schlimmsten Punkt gäbe es den Strom, er kommt nur nicht an. Dann hilft eine Leitung und kein Kraftwerk.</summary>
    public bool Jammed => Worst >= 0 && !Split && At[Worst].Jam * 2L > At[Worst].Missing;
    /// <summary>Am schlimmsten Punkt hätte ein anderes Netz genug. Dann hilft eine Leitung dorthin mehr als alles andere.</summary>
    public bool Split => Worst >= 0 && At[Worst].Apart * 10L >= At[Worst].Missing * 9L;
    public string Missing => Jammed ? T($"{BoardText.Mw(At[Worst].Jam)} stecken fest") : T($"es fehlen {BoardText.Mw(At[Worst].Missing)}");

    /// <summary>Wenn neben einer laufenden Prüfung für den ganzen Satz kein Platz ist. Wann es fehlt, zeigt der Graph.</summary>
    public string Brief => _alone ? Sentence : Stuck > 0 && (Worst < 0 || Stuck > At[Worst].Missing) ? T($"{BoardText.Mw(Stuck)} stecken fest") : Worst < 0 ? T("Der Strom reicht") : Split ? T("Ein anderes Netz hätte genug") : Jammed ? Missing : T($"Es fehlen bis zu {BoardText.Mw(At[Worst].Missing)}");

    /// <summary>Der ganze Tag in einem Satz.</summary>
    public string Sentence => _alone ? T("Kein Ort bekommt Strom von dir") : Split && !(Stuck > At[Worst].Missing) ? T($"{Plain}, ein anderes Netz hätte genug") : Plain;
    string Plain
    {
        get
        {
            if (Stuck > 0 && (Worst < 0 || Stuck > At[Worst].Missing)) return T($"Volle Leitungen halten gerade {BoardText.Mw(Stuck)} auf");
            if (Worst < 0) return T("Der Strom reicht den ganzen Tag");
            string much = Jammed ? T($"stecken bis zu {BoardText.Mw(At[Worst].Jam)} in vollen Leitungen fest") : T($"fehlen bis zu {BoardText.Mw(At[Worst].Missing)}");
            if (Gaps.Sum(g => g.To - g.From) > Steps * 6 / 10) return T($"Fast den ganzen Tag {much}");
            if (_globe) return Gaps[0].From < 6 ? T($"Gerade {much}") : T($"In {BoardForecast.Span(Gaps[0].From * World.DayTicks / Steps / World.TicksPerSecond)} {much}"); // Abend ist dort immer irgendwo
            int t = Clock((double)Worst / Steps);
            return $"{(t < 200 ? T("Morgens") : t < 580 ? T("Mittags") : t < 860 ? T("Abends") : T("Nachts"))} {much}";
        }
    }
}
