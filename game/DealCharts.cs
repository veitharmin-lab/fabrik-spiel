using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Die Diagramme im Vertragsfenster, alle für die gewählte Stadt. „Gerechnet“ kommt aus DealTwin und schaut ab jetzt nach vorn, „gemessen“ aus World.History
/// und schaut zurück. Beides steht an jedem Diagramm dabei. Bei einem Angebot gibt es noch nichts zu messen, dort ist alles gerechnet.
/// </summary>
public sealed class DealCharts
{
    public static readonly string[] Standard = ["mehr", "konto", "lieferung", "bonus"], First = ["mehr", "lieferung", "bonus"];
    /// <summary>Zeiträume, 0 = alles. Gerechnet wird nie weiter als einen Tag.</summary>
    public static readonly (int seconds, string name)[] Ranges = [(60, "1 min"), (600, "10 min"), (DealTwin.DaySeconds, "1 Tag"), (0, "Alles")];
    public int Range = 2;

    readonly Func<World> _game;
    public int City;
    public TwinResult? Twin;
    public bool Busy;
    ChartTime _time = null!;

    public DealCharts(Func<World> game) => _game = game;
    World Sim => _game();
    City Town => Sim.Cities[City];
    bool Signed => Town.Contract != null;

    public IEnumerable<ChartModule> Modules() =>
    [
        new("mehr", T("Mehrerlös"), T("Mehr als ohne Vertrag"), Gain),
        new("konto", T("Kontostand"), T("Kontostand im Vergleich"), Balance),
        new("lieferung", T("Lieferung"), T("Zugesagt und geliefert"), Delivery),
        new("bonus", T("Bonus und Strafe"), T("Bonus und Strafe"), Extras),
        new("einnahmen", T("Einnahmen"), T("Was diese Stadt zahlt"), Income),
        new("abnehmer", T("Abnehmer"), T("Wer den Strom bekommt"), Takers),
    ];

    /// <summary>Vor ChartBoard.Refresh: Alle Karten zeigen denselben Zeitraum.</summary>
    public void Prepare() => _time = new(Sim.History, Ranges[Range].seconds);

    // ---- Gerechnet, ab jetzt ----

    /// <summary>Bereitet ein gerechnetes Diagramm vor. Null, wenn es nichts gibt, dann steht der Grund da.</summary>
    IReadOnlyList<TwinPoint>? Ahead(ChartCard card)
    {
        if (Twin == null) { card.Empty = Why; return null; }
        int span = Ranges[Range].seconds is var s and > 0 ? Math.Min(s, Twin.Seconds) : Twin.Seconds;
        var points = Twin.Points.Take(span + 1).ToArray();
        var c = card.Chart;
        _time.Reset(c, 4);
        // Ein Punkt gilt für die Sekunde bis zu ihm, der erste ist der Anfang
        c.Times = Enumerable.Range(0, points.Length).Select(i => ((long)i, (long)i + 1)).ToArray();
        (c.Start, c.End, c.Ticks) = (0, points.Length, ChartTime.TicksAhead(span, 4));
        (c.Note, c.XTitle) = (T("gerechnet"), ChartTime.TitleAhead(span, 4));
        return points;
    }

    public string Why => Busy ? T("Wird gerade gerechnet. Dafür läuft eine Kopie deiner Welt einmal mit und einmal ohne den Vertrag.")
        : Town.Contract == null && Town.Offer is null ? T("Hier gibt es gerade keinen Vertrag und kein Angebot zu vergleichen.")
        : Town.Contract == null ? T("Rechnen lässt sich das erst, wenn dein Strom für diesen Vertrag reicht.")
        : T("Der Vergleich geht gerade nicht, gleich noch einmal.");

    static string In(long s) => s == 0 ? T("jetzt") : T($"in {ChartTime.Long(s)}", "Zeit");

    void Gain(ChartCard card)
    {
        if (Ahead(card) is not { } p) return;
        var c = card.Chart;
        double[] pays = p.Select(x => (double)Pays(x)).ToArray(), gain = p.Select(x => (double)x.Gain).ToArray();
        c.YTitle = Scale(c, pays.Concat(gain), T("Geld"));
        c.Lines = [new(T("zahlt der Vertrag"), Overview.Light, pays), new(T("bleibt dir mehr"), Overview.Deal, gain)];
        c.Tip = i => (In(i), [new(T("zahlt der Vertrag"), Plus(pays[i]), Overview.Light, Swatch.Line), new(T("bleibt dir mehr"), Plus(gain[i]), Overview.Deal, Swatch.Line)], null);
        bool same = pays.SequenceEqual(gain);
        var end = p[^1]; string when = ChartTime.Long(p.Count - 1);
        card.Caption = end.Gain < 0 ? T($"Nach {when} hast du mit Vertrag {About(-end.Gain)} weniger.") + (same ? T(" Beide Linien liegen aufeinander.") : "")
            : end.Gain >= Pays(end) ? T($"Was der Vertrag zahlt, kommt ganz dazu: nach {when} {About(end.Gain)}.")
            : T($"Nach {when} zahlt der Vertrag {About(Pays(end))}. Mehr als ohne ihn hast du {About(end.Gain)}.");
    }
    static long Pays(TwinPoint p) => p.Paid + p.Bonus - p.Fines;

    void Balance(ChartCard card)
    {
        if (Ahead(card) is not { } p) return;
        var c = card.Chart;
        double[] with = p.Select(x => (double)x.With).ToArray(), without = p.Select(x => (double)x.Without).ToArray();
        c.FromZero = false;
        c.YTitle = Scale(c, with.Concat(without), T("Geld"));
        c.Lines = [new(Twin!.Case == TwinCase.More ? T("wie bisher") : T("ohne Vertrag"), Overview.Light, without), new(T("mit Vertrag"), Overview.Deal, with)];
        c.Tip = i => (In(i), [new(T("mit Vertrag"), T($"{with[i]:N0} $"), Overview.Deal, Swatch.Line), new(T("ohne Vertrag"), T($"{without[i]:N0} $"), Overview.Light, Swatch.Line)], null);
        card.Caption = T($"Nach {ChartTime.Long(p.Count - 1)}: mit Vertrag {About(p[^1].With)}, ohne ihn {About(p[^1].Without)}, wenn du nichts umbaust.");
    }

    // ---- Gemessen, bis jetzt ----

    /// <summary>Bereitet ein gemessenes Diagramm vor. Falsch, wenn es dazu noch keine Messung gibt.</summary>
    bool Behind(ChartCard card, string id)
    {
        if (!_time.Knows(id)) { card.Empty = T("Wird erst ab jetzt gemessen. Gleich gibt es hier etwas zu sehen."); return false; }
        _time.Reset(card.Chart, 4);
        long since = _time.Partly(id) ? _time.Now - _time.Spans.First(s => _time.Log.Knows(id, s)).From : 0;
        card.Chart.Note = since > 0 ? T($"gemessen seit {ChartTime.Long(since)}") : T("gemessen");
        return true;
    }
    string Id(string what) => "stadt" + (City + 1) + "." + what;

    void Delivery(ChartCard card)
    {
        if (!Signed)
        {
            if (Ahead(card) == null) return;
            var t = Twin!; var c = card.Chart; int n = c.Times.Length;
            double[] asked = Enumerable.Repeat((double)t.Kw, n).ToArray(), came = t.Delivered.Take(n).Select(v => (double)v).ToArray();
            Show(c, asked, came, i => In(i));
            card.Caption = t.FailsAt < 0 || t.FailsAt >= n ? T($"Die zugesagten {Units.Power(t.Kw)} kommen in dieser Zeit immer ganz an.") : T($"Nach {ChartTime.Long(t.FailsAt)} fällt der Vertrag aus, dann fehlen {Units.Power(t.ShortKw)}.");
            return;
        }
        if (!Behind(card, Id("geliefert"))) return;
        double[] promised = _time.Values(Id("zugesagt")), got = _time.Values(Id("geliefert"));
        Show(card.Chart, promised, got, _time.Ago);
        long missing = 0; for (int i = 0; i < got.Length; i++) if (got[i] < promised[i]) missing += _time.Spans[i].Seconds;
        var deal = Town.Contract!;
        card.Caption = deal.SuppliedKw < deal.Kw ? T($"Gerade fehlen {Units.Power(deal.Kw - deal.SuppliedKw)}. Reicht die Fläche nicht bis zur Linie, kostet das Strafe.")
            : missing == 0 ? T("Die zugesagte Leistung kam in dieser Zeit immer ganz an.")
            : T($"In {ChartTime.Long(missing)} dieser Zeit fehlte Strom. Dort reicht die Fläche nicht bis zur Linie.");

        static void Show(Chart c, double[] promised, double[] got, Func<int, string> when)
        {
            (c.YTitle, c.UnitSize) = PowerTitle(T("Leistung"), promised.Concat(got));
            c.Areas = [new(T("geliefert"), Overview.Deal, got, 0.8f)];
            c.Lines = [new(T("zugesagt"), Overview.Light, promised)];
            c.Marks = got.Select((v, i) => v < promised[i]).ToArray();
            c.Tip = i => (when(i), [new(T("zugesagt"), Kw(promised[i]), Overview.Light, Swatch.Line), new(T("geliefert"), Kw(got[i]), Overview.Deal, Swatch.Fill)], got[i] < promised[i] ? T("Zu wenig Strom") : null);
        }
    }

    void Extras(ChartCard card)
    {
        double[] bonus, fines; Func<int, string> when;
        if (!Signed)
        {
            if (Ahead(card) is not { } p) return;
            (bonus, fines, when) = (p.Select(x => (double)x.Bonus).ToArray(), p.Select(x => -(double)x.Fines).ToArray(), i => In(i));
            card.Caption = p[^1].Fines > 0 ? T($"Nach {ChartTime.Long(p.Count - 1)}: {About(p[^1].Bonus)} Bonus und {About(p[^1].Fines)} Strafe.")
                : p[^1].Bonus > 0 ? T($"Nach einem Tag ohne Ausfall kommen {About(p[^1].Bonus)} Bonus. Ein Ausfall kostet {Town.Offer?.Fine ?? 0:N0} $ je Minute.")
                : T($"Den Bonus gibt es erst nach einem ganzen Tag. Ein Ausfall kostet {Town.Offer?.Fine ?? 0:N0} $ je Minute.");
        }
        else
        {
            if (!Behind(card, Id("bonus"))) return;
            (bonus, fines, when) = (Running(_time.Values(Id("bonus"))), Running(_time.Values(Id("strafe")), -1), _time.Ago);
            var deal = Town.Contract!; long got = _time.Sum(Id("bonus")), lost = _time.Sum(Id("strafe"));
            string past = got == 0 && lost == 0 ? T("Noch kein Bonus und keine Strafe in dieser Zeit.") : T($"Bonus {Plus(got)}, Strafen {Plus(-lost)} in dieser Zeit.");
            card.Caption = Sim.StandOf(Town) == DealStand.Runs ? past + T($" Nächster Bonus in {Left(World.DayTicks - deal.CleanTicks % World.DayTicks)}.") : past;
        }
        var c = card.Chart;
        c.YTitle = Scale(c, bonus.Concat(fines), T("Summe"));
        c.Lines = [new(T("Bonus"), Overview.Blue, bonus), new(T("Strafe"), Overview.Rose, fines)];
        c.Tip = i => (when(i), [new(T("Bonus"), Plus(bonus[i]), Overview.Blue, Swatch.Line), new(T("Strafe"), Plus(fines[i]), Overview.Rose, Swatch.Line)], null);
    }

    void Income(ChartCard card)
    {
        if (!Behind(card, Id("vertragsgeld"))) return;
        // „verdient“ ist alles, was die Stadt für Strom zahlt, das Geld aus dem Vertrag steckt schon darin
        double[] deal = PerMinute(_time.Rate(Id("vertragsgeld"))), all = PerMinute(_time.Rate(Id("verdient"))), homes = all.Zip(deal, (a, d) => double.IsNaN(d) ? a : Math.Max(0, a - d)).ToArray();
        var c = card.Chart;
        c.YTitle = Scale(c, all, T("Geld je Minute"));
        c.Areas = [new(T("Häuser"), Overview.Ochre, homes, 0.82f), new(T("Vertrag"), Overview.Deal, deal, 0.82f)];
        c.Tip = i => (_time.Ago(i), [new(T("Häuser"), Money(homes[i]), Overview.Ochre, Swatch.Fill), new(T("Vertrag"), Money(deal[i]), Overview.Deal, Swatch.Fill)], null);
        card.Caption = T($"Zuletzt zahlen die Häuser {About((long)homes[^1])} und der Vertrag {About((long)deal[^1])} je Minute, ohne Bonus und Strafe.");
    }

    void Takers(ChartCard card)
    {
        if (!Behind(card, "strom.vertraege")) return;
        FirmCharts.Takers(card, _time);
    }

    // ---- Zahlen ----

    internal static double[] PerMinute(double[] perSecond) => perSecond.Select(v => v * 60).ToArray();
    /// <summary>Zählt zusammen. Vor der ersten Messung bleibt die Lücke.</summary>
    internal static double[] Running(double[] v, int sign = 1) { double sum = 0; return v.Select(x => double.IsNaN(x) ? double.NaN : sign * (sum += x)).ToArray(); }

    /// <summary>Stellt die Skala ein und nennt sie: „Geld in $“, ab 5 Millionen kürzer.</summary>
    internal static string Scale(Chart c, IEnumerable<double> values, string what)
    {
        double most = values.Where(v => !double.IsNaN(v)).Select(Math.Abs).DefaultIfEmpty().Max();
        (c.UnitSize, string unit) = most > 5e8 ? (1e9, T("Mrd. $")) : most > 5e6 ? (1e6, T("Mio. $")) : (1, "$");
        return T($"{what} in {unit}");
    }
    internal static (string title, double size) PowerTitle(string what, IEnumerable<double> values)
    {
        double most = values.Where(v => !double.IsNaN(v)).DefaultIfEmpty().Max();
        var (unit, size) = most >= 999_999.5 ? ("GW", 1e6) : most >= 999.5 ? ("MW", 1000.0) : ("kW", 1.0);
        return (T($"{what} in {unit}"), size);
    }
    internal static string Kw(double v) => double.IsNaN(v) ? T("nicht gemessen") : Units.Power(v);
    internal static string Money(double v) => double.IsNaN(v) ? T("nicht gemessen") : T($"{v:N0} $");
    internal static string Plus(double v) => double.IsNaN(v) ? T("nicht gemessen") : Math.Round(v) == 0 ? T("0 $") : v > 0 ? T($"+{v:N0} $") : T($"−{-v:N0} $");
    /// <summary>Gerechnet für eine Welt, in der niemand etwas baut: Mehr als drei Stellen wären vorgetäuscht genau.</summary>
    public static string About(long v)
    {
        long size = Math.Abs(v), step = 1; while (size / step >= 1000) step *= 10;
        long round = (size + step / 2) / step * step;
        return round >= 10_000_000 ? T($"{(v < 0 ? "−" : "")}{round / 1e6:#,0.#} Mio. $") : T($"{(v < 0 ? "−" : "")}{round:N0} $");
    }
    /// <summary>„12 min“, unter einer Minute in Sekunden, immer aufgerundet.</summary>
    public static string Left(long ticks) => (ticks + World.TicksPerSecond - 1) / World.TicksPerSecond is var s && s < 60 ? T($"{s} s") : T($"{(s + 59) / 60} min");
}
