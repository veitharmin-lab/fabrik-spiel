using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Die Diagramme im Vertragsfenster, alle für die gewählte Stadt. Die Vorhersage kommt aus DealTwin und schaut ab jetzt nach vorn, „gemessen“ aus World.History
/// und schaut zurück. Beides steht an jedem Diagramm dabei. Bei einem Angebot gibt es noch nichts zu messen, dort ist alles Vorhersage.
/// </summary>
public sealed class DealCharts
{
    public static readonly string[] Standard = ["mehr", "konto", "lieferung", "bonus"], First = ["mehr", "konto", "lieferung"];
    /// <summary>Zeiträume, 0 = alles. Gerechnet wird nie weiter als einen Tag.</summary>
    public static readonly (int seconds, string name)[] Ranges = [(60, "1 min"), (600, "10 min"), (DealTwin.DaySeconds, "1 Tag (20 min)"), (0, "Alles")];
    public int Range = 2;

    readonly Func<World> _game;
    public int City;
    public TwinResult? Twin;
    public bool Busy, Stale; // Stale: in der Pause umgebaut, gerechnet wird erst danach
    ChartTime _time = null!, _deal = null!; // _deal beginnt frühestens mit der Unterschrift

    public DealCharts(Func<World> game) => _game = game;
    World Sim => _game();
    City Town => Sim.Cities[City];
    bool Signed => Town.Contract != null;

    public IEnumerable<ChartModule> Modules() =>
    [
        new("mehr", T("Unterschied"), T("Was der Vertrag ändert"), Gain),
        new("konto", T("Kontostand"), T("Kontostand im Vergleich"), Balance),
        new("lieferung", T("Lieferung"), T("Lieferung und Zusage"), Delivery),
        new("bonus", T("Bonus und Strafe"), T("Bonus und Strafe"), Extras),
        new("einnahmen", T("Einnahmen"), T("Einnahmen aus dieser Stadt"), Income),
        new("abnehmer", T("Abnehmer"), T("Abnehmer deines Stroms"), Takers),
    ];

    /// <summary>Vor ChartBoard.Refresh: Alle Karten zeigen denselben Zeitraum.</summary>
    public void Prepare()
    {
        var log = Sim.History;
        _time = new(log, Ranges[Range].seconds);
        long signed = (Town.Contract?.SignedAt ?? 0) / World.TicksPerSecond, known = Math.Max(log[Id("geliefert")].From, log[Id("bonus")].From);
        ChartTime Since(long at) => new(log, Ranges[Range].seconds, at, at > signed ? T("Messbeginn") : T("Unterschrift"));
        _deal = Since(Math.Max(signed, known));
        if (_deal.Partly(Id("geliefert"))) _deal = Since(known = _deal.Spans.First(s => log.Knows(Id("geliefert"), s)).From); // war man länger in einer anderen Region, gibt es aus dieser Zeit nichts
        _period = !_deal.Late ? T("In dieser Zeit") : known > signed ? T($"Seit Beginn der Messung vor {ChartTime.Long(_deal.Now - _deal.From)}") : T("Seit der Unterschrift");
    }
    string _period = ""; // so beginnt jeder Satz über die Zeit in _deal

    // ---- Vorhersage, ab jetzt ----

    /// <summary>Bereitet eine Vorhersage vor. Null, wenn es nichts gibt, dann steht der Grund da.</summary>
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
        (c.Note, c.XTitle) = (T($"Vorhersage, nächste {ChartTime.Long(span)}"), ChartTime.TitleAhead(span, 4)); // daneben stehen Diagramme, die zurückschauen
        return points;
    }

    public string Why => Stale ? T("Das wird gerechnet, sobald das Spiel wieder läuft.") : Busy ? T("Wird gerade gerechnet. Dafür läuft eine Kopie deiner Welt einmal mit und einmal ohne den Vertrag.")
        : Town.Contract == null && Town.Offer is null ? T("Hier gibt es gerade keinen Vertrag und kein Angebot zu vergleichen.")
        : Town.Contract == null ? T("Rechnen lässt sich das erst, wenn dein Strom für diesen Vertrag reicht.")
        : T("Der Vergleich geht gerade nicht, gleich noch einmal.");

    static string In(long s) => s == 0 ? T("jetzt") : T($"in {ChartTime.Long(s)}", "Zeit");

    void Gain(ChartCard card)
    {
        if (Ahead(card) is not { } p) return;
        var c = card.Chart;
        double[] pays = p.Select(x => (double)Pays(x)).ToArray(), gain = p.Select(x => (double)x.Gain).ToArray();
        bool same = pays.SequenceEqual(gain); // dann lägen beide Linien aufeinander, und man sähe nur eine
        c.YTitle = Scale(c, pays.Concat(gain), same ? T("Unterschied") : T("Geld"));
        c.Lines = [.. same ? new Chart.Curve[] { } : [new(T("Geld vom Vertrag"), Overview.Violet, pays, Steps: true)], new(T("Unterschied auf dem Konto"), Overview.Deal, gain, Steps: true)];
        c.Tip = i => (In(i), [new(T("Geld vom Vertrag"), Plus(pays[i]), Overview.Violet, Swatch.Line), new(T("Unterschied auf dem Konto"), Plus(gain[i]), Overview.Deal, Swatch.Line)], null);
        var end = p[^1]; string when = ChartTime.Long(p.Count - 1); long paid = Pays(end);
        string extra = end.Bonus > 0 && end.Fines > 0 ? T(" mit Bonus und nach Abzug der Strafen") : end.Bonus > 0 ? T(" mit Bonus") : end.Fines > 0 ? T(" nach Abzug der Strafen") : "";
        // Wie groß der Unterschied ist, steht schon groß im Blatt. Hier steht, woher er kommt
        long other = paid - end.Gain;
        card.Caption = paid == 0 && end.Gain == 0 ? T($"In {when} bringt der Vertrag nichts und kostet nichts.")
            : paid < 0 ? end.Paid + end.Bonus <= 0 ? T("Jede Stufe nach unten ist eine Strafe.") : T($"Die Strafen kosten {About(-paid)} mehr, als der Vertrag zahlt.")
            : T($"Der Vertrag zahlt {About(paid)}{extra}") + (Math.Abs(other) <= paid / 100 ? T(", nichts davon fehlt an anderer Stelle.") : other > 0 ? T($", dafür fehlen {About(other)} an anderer Stelle.") : T($", dazu kommen {About(-other)} an anderer Stelle."));
    }
    static long Pays(TwinPoint p) => p.Paid + p.Bonus - p.Fines;

    void Balance(ChartCard card)
    {
        if (Ahead(card) is not { } p) return;
        var c = card.Chart;
        double[] with = p.Select(x => (double)x.With).ToArray(), without = p.Select(x => (double)x.Without).ToArray();
        double least = Math.Min(with.Min(), without.Min()), range = Math.Max(with.Max(), without.Max()) - least, now = with[0];
        // Ist viel Geld da, wären beide Linien ab null gleich hoch und flach. Dann zählt, was ab jetzt dazukommt
        bool change = least > range;
        double[] Show(double[] v) => change ? v.Select(x => x - now).ToArray() : v;
        if (change) card.Title = T("Kontostand ab jetzt");
        c.YTitle = Scale(c, Show(with).Concat(Show(without)), change ? T("Veränderung") : T("Geld"));
        c.Lines = [new(T("ohne Vertrag"), Overview.Light, Show(without), Steps: true), new(T("mit Vertrag"), Overview.Deal, Show(with), Steps: true)];
        c.Tip = i => (In(i), [new(T("mit Vertrag"), Money(with[i]), Overview.Deal, Swatch.Line), new(T("ohne Vertrag"), Money(without[i]), Overview.Light, Swatch.Line)], null);
        var end = p[^1];
        // Beide Beträge, nicht noch einmal der Unterschied. Ist viel Geld da, rundete er sich sonst weg
        card.Caption = change ? T($"Mit Vertrag sind es am Ende {WithSign(end.With - p[0].With)}, ohne {WithSign(end.Without - p[0].With)}.")
            : end.With <= 0 ? T($"Mit Vertrag ist dein Konto am Ende leer, ohne sind es {About(end.Without)}.") : T($"Mit Vertrag sind es am Ende {About(end.With)}, ohne {About(end.Without)}.");
        if (end.Bonus > p[p.Count - 1 - p.Count / 20].Bonus) card.Caption += T(" Der Sprung ist der Bonus.");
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
    /// <summary>Dasselbe für alles, was es erst seit dem Vertrag gibt: Die Achse beginnt frühestens mit der Unterschrift.</summary>
    bool Since(ChartCard card, string id)
    {
        if (!_deal.Knows(id)) { card.Empty = T("Wird erst ab jetzt gemessen. Gleich gibt es hier etwas zu sehen."); return false; }
        _deal.Reset(card.Chart, 4); card.Chart.Note = T($"gemessen, letzte {ChartTime.Long(Math.Max(1, _deal.Now - _deal.From))}");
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
            Show(c, asked, came, i => In(i), T("kommt an"));
            int gaps = came.Count(v => v < t.Kw);
            card.Caption = gaps > 0 && (t.FailsAt < 0 || t.FailsAt >= n) ? T($"In dieser Zeit fehlt {ChartTime.Long(gaps)} lang Strom, das ist die orange Fläche.") : gaps == 0 ? T($"Die zugesagten {Units.Power(t.Kw)} kommen in dieser Zeit immer ganz an.") : T($"Nach {ChartTime.Long(t.FailsAt)} fällt der Vertrag aus, dann fehlen {Units.Power(t.ShortKw)}.");
            return;
        }
        if (!Since(card, Id("geliefert"))) return;
        double[] promised = _deal.Values(Id("zugesagt")), got = _deal.Values(Id("geliefert"));
        Show(card.Chart, promised, got, _deal.Ago, T("geliefert"));
        // Ein grober Abschnitt ist ein Durchschnitt: Ob darin eine Sekunde fehlte oder zehn Minuten, weiß dann niemand mehr
        bool exact = _deal.Spans.All(s => s.Seconds == 1); int missing = got.Where((v, i) => v < promised[i]).Count();
        var deal = Town.Contract!;
        card.Caption = deal.SuppliedKw < deal.Kw ? T($"Gerade fehlen {Units.Power(deal.Kw - deal.SuppliedKw)}, das ist die orange Fläche.")
            : missing == 0 ? T($"{_period} kam die zugesagte Leistung immer ganz an.")
            : exact ? T($"{_period} fehlte {ChartTime.Long(missing)} lang Strom, das ist die orange Fläche.") : T($"{_period} fehlte zeitweise Strom, das ist die orange Fläche.");

        static void Show(Chart c, double[] promised, double[] got, Func<int, string> when, string arrives)
        {
            var lacks = Lacks(c, arrives, Overview.Deal, got, promised);
            c.Lines = [new(T("zugesagt"), Overview.Light, promised)];
            c.Tip = i => (when(i), [new(T("zugesagt"), Kw(promised[i]), Overview.Light, Swatch.Line), new(arrives, Kw(got[i]), Overview.Deal, Swatch.Fill), .. lacks[i] > 0 ? new Chart.TipLine[] { new(T("fehlt", "Strom"), Kw(lacks[i]), Chart.Warning, Swatch.Fill) } : []], null);
        }
    }

    /// <summary>Was ankommt, und darüber in Orange, was zum Ganzen fehlt. Fehlt nie etwas, steht es auch nicht in den Namen.</summary>
    internal static double[] Lacks(Chart c, string name, Color color, double[] got, double[] whole)
    {
        var lacks = got.Zip(whole, (g, w) => Math.Max(0, w - g)).ToArray();
        (c.YTitle, c.UnitSize) = PowerTitle(T("Leistung"), whole.Concat(got));
        c.Areas = [new(name, color, got, 0.82f), .. lacks.Any(v => v > 0) ? new Chart.Curve[] { new(T("fehlt", "Strom"), Chart.Warning, lacks, 0.9f) } : []];
        return lacks;
    }

    void Extras(ChartCard card)
    {
        double[] bonus, fines; Func<int, string> when; var deal = Town.Contract;
        string next = deal == null ? T($"Den Bonus gibt es nach jedem ganzen Tag ({ChartTime.Long(DealTwin.DaySeconds)}) ohne Ausfall: {Town.Offer?.Bonus ?? 0:N0} $.")
            : Sim.StandOf(Town) == DealStand.Runs ? T($"Nächster Bonus in {Left(World.DayTicks - deal.CleanTicks % World.DayTicks)}: {deal.NextBonus:N0} $.") : T("Den nächsten Bonus gibt es nach einem ganzen Tag ohne Ausfall.");
        string costs = T($"Ein Ausfall über {ContractRules.GraceTicks / World.TicksPerSecond} s kostet {deal?.Fine ?? Town.Offer?.Fine ?? 0:N0} $ je angefangene Minute.");
        if (deal == null)
        {
            if (Ahead(card) is not { } p) return;
            if (p[^1] is { Bonus: 0, Fines: 0 }) { card.Empty = T("In dieser Zeit gibt es weder Bonus noch Strafe.") + " " + next + " " + costs; return; }
            (bonus, fines, when) = (p.Select(x => (double)x.Bonus).ToArray(), p.Select(x => -(double)x.Fines).ToArray(), i => In(i));
            card.Caption = T($"In {ChartTime.Long(p.Count - 1)}: Bonus {Plus(p[^1].Bonus)}, Strafen {Plus(-p[^1].Fines)}.") + " " + costs;
        }
        else
        {
            if (!Since(card, Id("bonus"))) return;
            long got = _deal.Sum(Id("bonus")), lost = _deal.Sum(Id("strafe"));
            if (got == 0 && lost == 0) { card.Empty = T($"{_period} gab es weder Bonus noch Strafe.") + " " + next + " " + costs; return; }
            (bonus, fines, when) = (Running(_deal.Values(Id("bonus"))), Running(_deal.Values(Id("strafe")), -1), _deal.Ago);
            card.Caption = T($"{_period}: Bonus {Plus(got)}, Strafen {Plus(-lost)}.");
        }
        var c = card.Chart;
        c.YTitle = Scale(c, bonus.Concat(fines), T("Summe"));
        c.Lines = [new(T("Bonus"), Overview.Blue, bonus, Steps: true), new(T("Strafen"), Overview.Rose, fines, Steps: true)];
        c.Tip = i => (when(i), [new(T("Bonus"), Plus(bonus[i]), Overview.Blue, Swatch.Line), new(T("Strafen"), Plus(fines[i]), Overview.Rose, Swatch.Line)], null);
    }

    void Income(ChartCard card)
    {
        if (!Behind(card, Id("vertragsgeld"))) return;
        // „verdient“ ist alles, was die Stadt für Strom zahlt, das Geld aus dem Vertrag steckt schon darin
        double[] deal = PerMinute(_time.Rate(Id("vertragsgeld"))), all = PerMinute(_time.Rate(Id("verdient"))), homes = all.Zip(deal, (a, d) => Math.Max(0, a - d)).ToArray(); // kennt niemand das Geld aus dem Vertrag, bleibt auch hier eine Lücke
        var c = card.Chart;
        c.YTitle = Scale(c, all, T("Geld je Minute"));
        c.Areas = [new(T("Häuser"), Overview.Ochre, homes, 0.82f), new(T("Vertrag"), Overview.Deal, deal, 0.82f)];
        c.Tip = i => (_time.Ago(i), [new(T("Häuser"), Money(homes[i]), Overview.Ochre, Swatch.Fill), new(T("Vertrag"), Money(deal[i]), Overview.Deal, Swatch.Fill)], null);
        card.Caption = Signed ? T($"Zuletzt zahlen die Häuser {About((long)homes[^1])} und der Vertrag {About((long)deal[^1])} je Minute, ohne Bonus und Strafe.") : T($"Zuletzt zahlen die Häuser {About((long)homes[^1])} je Minute.");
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
    /// <summary>Gerundet und immer mit Vorzeichen.</summary>
    public static string WithSign(long v) => v > 0 ? "+" + About(v) : About(v);
    /// <summary>„12 min“, unter einer Minute in Sekunden, immer aufgerundet.</summary>
    public static string Left(long ticks) => (ticks + World.TicksPerSecond - 1) / World.TicksPerSecond is var s && s < 60 ? T($"{s} s") : T($"{(s + 59) / 60} min");
}
