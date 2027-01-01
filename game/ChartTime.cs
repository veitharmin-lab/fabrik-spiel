using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

/// <summary>
/// Ein Zeitraum aus World.History, fertig für ein Diagramm: Abschnitte, Werte, Beschriftung der Zeitachse.
/// Was nicht gemessen ist, kommt als NaN heraus, damit dort eine Lücke bleibt und keine falsche Null steht.
/// </summary>
public sealed class ChartTime
{
    readonly History _log;
    readonly int _seconds;
    public readonly long From;
    public readonly List<History.Span> Spans;
    /// <summary>Seit Beginn der Aufzeichnung, dann zählt die Achse ab dem Start statt zurück.</summary>
    public bool All => _seconds == 0;
    public long Now => _log.Seconds;
    public History Log => _log;

    /// <param name="seconds">so weit zurück, 0 = alles</param>
    public ChartTime(History log, int seconds)
    {
        (_log, _seconds) = (log, seconds);
        From = All ? log.Since : Math.Max(log.Since, log.Seconds - seconds);
        Spans = log.Spans(From);
    }

    /// <summary>Setzt ein Diagramm zurück und gibt ihm diesen Zeitraum.</summary>
    public void Reset(Chart c, int ticks, IEnumerable<(long, long)>? times = null)
    {
        c.Times = (times ?? Spans.Select(s => (s.From, s.To))).ToArray();
        (c.Start, c.End) = (From, Math.Max(From + 1, Now));
        c.Areas = []; c.Bars = []; c.Lines = []; c.Marks = []; c.Events = []; c.Tip = null; c.Title = c.Unit = c.YTitle = c.Note = ""; c.XTitle = Title(ticks); c.UnitSize = 1; c.FromZero = true;
        c.Ticks = Ticks(ticks);
    }

    // ---- Werte ----

    public double Value(string id, History.Span s) => _log.Knows(id, s) ? _log.Value(id, s) : double.NaN;
    public double[] Values(string id) => Spans.Select(s => Value(id, s)).ToArray();
    /// <summary>Summe über alles, was gemessen ist.</summary>
    public long Sum(string id) => Spans.Sum(s => _log.Knows(id, s) ? _log.Value(id, s) : 0);
    public bool Knows(string id) => Spans.Exists(s => _log.Knows(id, s));
    /// <summary>Fehlt am Anfang etwas, weil es diese Messung in einem älteren Spielstand noch nicht gab?</summary>
    public bool Partly(string id) => Knows(id) && !_log.Knows(id, Spans[0]);

    /// <summary>
    /// Menge je Sekunde. Sekundenweise sind das nur einzelne Brocken, deshalb zählt immer der Schnitt der letzten zehn Sekunden.
    /// </summary>
    public double[] Rate(string id)
    {
        if (Spans.Count == 0) return [];
        var all = Spans[0].Level > 0 ? Spans : _log.Spans(From - 10, 0);
        var rates = new double[Spans.Count];
        for (int i = 0, skip = all.Count - Spans.Count; i < rates.Length; i++)
        {
            long amount = 0, time = 0;
            for (int j = i + skip; j >= 0 && time < 10 && _log.Knows(id, all[j]); j--) { amount += _log.Value(id, all[j]); time += all[j].Seconds; }
            rates[i] = time == 0 ? double.NaN : (double)amount / time;
        }
        return rates;
    }

    // ---- Achse ----

    /// <summary>„vor 10 min, 8, 6 … jetzt“, bei „Alles“ die Spielzeit ab dem Start.</summary>
    public List<(long, string)> Ticks(int most)
    {
        long start = From, end = Math.Max(From + 1, Now), span = end - start, step = StepFor(span, most);
        var all = new List<(long, string)>();
        long near = Math.Max(1, span / 9); // so nah am Rand ist kein Platz mehr
        if (All)
        {
            all.Add((start, start == 0 ? T("Start") : T("ab hier aufgezeichnet")));
            for (long t = (start / step + 1) * step; t < end - near; t += step) if (t - start > (start == 0 ? near : near * 2)) all.Add((t, Clock(t)));
        }
        else
        {
            bool whole = span < _seconds; // das Spiel ist jünger als der Zeitraum
            if (whole) all.Add((start, start == 0 ? T("Start") : T("ab hier aufgezeichnet")));
            bool first = true;
            for (long back = span / step * step; back > 0; back -= step)
            {
                if (back < near || whole && end - back - start < near * (start == 0 ? 1 : 2)) continue;
                string number = step < 60 ? $"{back}" : $"{back / 60}";
                all.Add((end - back, first ? T($"vor {number} {(step < 60 ? T("s") : T("min"))}") : number));
                first = false;
            }
        }
        all.Add((end, T("jetzt")));
        return all;
    }

    static long StepFor(long span, int most) => new long[] { 5, 10, 20, 60, 120, 300, 600, 1200, 1800, 3600, 7200, 18000, 36000, 72000, 180000, 360000 }.FirstOrDefault(s => span / s < most, 720000);

    /// <summary>Und für eine Rechnung, die jetzt beginnt: „jetzt, 5, 10 … in 20 min“.</summary>
    public static List<(long, string)> TicksAhead(long span, int most)
    {
        long step = StepFor(span, most), near = Math.Max(1, span / 9);
        var all = new List<(long, string)> { (0, T("jetzt")) };
        for (long t = step; t < span - near; t += step) if (t >= near) all.Add((t, step < 60 ? $"{t}" : $"{t / 60}"));
        all.Add((span, T($"in {Long(span)}", "Zeit")));
        return all;
    }

    /// <summary>Was die Zeitachse zeigt. „Alles“ zählt ab dem Spielstart, sonst geht es von jetzt zurück.</summary>
    public string Title(int ticks) => All ? T("Spielzeit seit dem Start") : StepFor(Math.Max(From + 1, Now) - From, ticks) < 60 ? T("Spielzeit bis jetzt, in Sekunden") : T("Spielzeit bis jetzt, in Minuten");
    public static string TitleAhead(long span, int ticks) => StepFor(span, ticks) < 60 ? T("Spielzeit ab jetzt, in Sekunden") : T("Spielzeit ab jetzt, in Minuten");

    public static string Clock(long t) => t < 60 ? T($"{t} s") : t < 3600 ? T($"{t / 60} min") : t % 3600 == 0 ? T($"{t / 3600} Std") : T($"{t / 3600} Std {t % 3600 / 60}");
    public static string Long(long s) => s < 60 ? T($"{s} s") : s < 3600 ? T($"{s / 60} min") + (s % 60 > 0 ? T($" {s % 60} s") : "") : T($"{s / 3600} Std") + (s % 3600 >= 60 ? T($" {s % 3600 / 60} min") : "");

    public string Ago(int i) => Ago(Spans[i].From, Spans[i].To);
    public string Ago(long from, long to)
    {
        if (All) return T($"nach {Long(from)}");
        long back = Now - to;
        return back <= 0 ? T("jetzt") : T($"vor {Long(back)}");
    }

    // ---- Upgrades ----

    static string NameOf(Upgrade u) => u switch
    {
        Upgrade.MinerSpeed => T("Schnellere Minen"),
        Upgrade.BeltSpeed => T("Schnellere Bänder"),
        Upgrade.Plant1 => T("Kraftwerk 1"),
        Upgrade.Plant2 => T("Kraftwerk 2"),
        Upgrade.Wind => T("Windräder"),
        Upgrade.Sun => T("Solarstrom"),
        Upgrade.Oil => T("Ölkraftwerke"),
        _ => T("Dickere Kabel"),
    };
    /// <summary>Mit derselben Stufe wie im Fenster der Upgrades: Kraftwerke beginnen dort bei Stufe 1.</summary>
    public static string NameOf(BoughtUpgrade b) => T($"{NameOf(b.What)}, Stufe {(UpgradeRules.IsPower(b.What) ? b.Level + 1 : b.Level)}");
}
