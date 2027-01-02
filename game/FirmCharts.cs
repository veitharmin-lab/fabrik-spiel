using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Die Diagramme im Reiter „Diagramme“ der Übersicht: Geld, Strom, Rohstoffe, Verträge und was sich mit einem Upgrade geändert hat. Alles gemessen, nichts gerechnet.</summary>
public sealed class FirmCharts(Func<World> game)
{
    public static readonly string[] Standard = ["geld", "strom", "kohle", "upgrade"];
    World Sim => game();
    ChartTime _time = null!;
    List<BoughtUpgrade> _bought = [];

    public IEnumerable<ChartModule> Modules() =>
    [
        new("geld", T("Einnahmen"), T("Einnahmen nach Quelle"), Sources),
        new("konto", T("Kontostand"), T("Kontostand"), Balance),
        new("strom", T("Strom"), T("Strom: nötig und möglich"), Power),
        new("abnehmer", T("Abnehmer"), T("Abnehmer deines Stroms"), c => { if (Ready(c, "strom.vertraege")) Takers(c, _time); }),
        new("kohle", T("Kohle"), T("Kohle: Abbau und Verbrauch"), Coal),
        new("bunker", T("Vorrat"), T("Vorrat in den Kraftwerken"), Bunkers, () => Sim.Plants.Count > 0),
        new("rohstoffe", T("Rohstoffe"), T("Rohstoffe außer Kohle"), Ores, () => Mined().Any()),
        new("vertraege", T("Verträge"), T("Verträge: Lieferung"), Deals, () => Sim.ContractsKnown),
        new("bonus", T("Bonus und Strafen"), T("Bonus und Strafen"), Extras, () => Sim.ContractsKnown),
        new("upgrade", T("Upgrade"), T("Upgrade: vorher und nachher"), Bought),
    ];

    public void Prepare(ChartTime time) { _time = time; _bought = time.Log.Bought(time.Spans); }

    bool Ready(ChartCard card, string id)
    {
        if (!_time.Knows(id)) { card.Empty = T("Wird erst ab jetzt gemessen. Gleich gibt es hier etwas zu sehen."); return false; }
        _time.Reset(card.Chart, 5);
        long since = _time.Partly(id) ? _time.Now - _time.Spans.First(s => _time.Log.Knows(id, s)).From : 0;
        card.Chart.Note = since > 0 ? T($"gemessen seit {ChartTime.Long(since)}") : T("gemessen");
        card.Chart.Events = [.. _bought.Select(b => (b.At, ChartTime.NameOf(b)))];
        return true;
    }
    double Last(double[] v) => v.Length == 0 || double.IsNaN(v[^1]) ? 0 : v[^1];

    // ---- Geld ----

    void Sources(ChartCard card)
    {
        if (!Ready(card, "geld.verdient")) return;
        var c = card.Chart;
        double[] Of(string id) => DealCharts.PerMinute(_time.Rate(id));
        // In geld.verdient steckt alles aus der Region, in geld.vertraege auch der Bonus. Einmaliges bliebe als Zacke stehen und gehört nicht in Geld je Minute
        double[] all = Of("geld.verdient"), deals = Of("geld.vertraege"), net = Of("geld.netz"), level = Of("geld.level"), bonus = Of("geld.bonus");
        double[] homes = all.Select((v, i) => Math.Max(0, v - deals[i] - net[i] - level[i])).ToArray(), paid = deals.Zip(bonus, (d, b) => Math.Max(0, d - (double.IsNaN(b) ? 0 : b))).ToArray();
        c.Areas = [new(T("Häuser"), Overview.Ochre, homes, 0.82f), new(T("Übriger Strom"), Overview.Blue, net, 0.82f)];
        if (Sim.ContractsKnown) c.Areas.Add(new(T("Verträge"), Overview.Deal, paid, 0.82f));
        // Landkarten und andere Regionen stecken nicht in geld.verdient. Wird dort gebaut, kostet es, und das ist keine Einnahme
        bool maps = Sim.Realm.Balance != 0, others = Sim.Regions.Earned != 0;
        double[] Extra(string id) => Of(id).Select(v => Math.Max(0, v)).ToArray();
        if (others) c.Areas.Add(new(T("Andere Regionen"), Overview.Green, Extra("geld.regionen"), 0.82f));
        if (maps) c.Areas.Add(new(T("Landkarten"), Overview.Violet, Extra("geld.landkarten"), 0.82f));
        var areas = c.Areas;
        c.YTitle = DealCharts.Scale(c, homes.Select((_, i) => areas.Sum(a => double.IsNaN(a.Values[i]) ? 0 : a.Values[i])), T("Geld je Minute"));
        c.Tip = i => (_time.Ago(i), areas.Select(a => new Chart.TipLine(a.Name, DealCharts.Money(a.Values[i]), a.Color, Swatch.Fill)).ToList(), null);
        var some = areas.Where(a => Math.Round(Last(a.Values)) >= 1).ToList(); string parts = some.Count < 2 ? "" : $" ({string.Join(", ", some.Select(a => $"{a.Name} {DealCharts.About((long)Math.Round(Last(a.Values)))}"))})"; // die Flächen liegen aufeinander, ihre Höhe allein täuscht
        card.Caption = T($"Zuletzt kommen {DealCharts.About((long)areas.Sum(a => Last(a.Values)))} je Minute herein{parts}. Bonus, Strafen und Level-Prämien zählen hier nicht mit.") + (maps ? T(" Von den Landkarten sind die Baukosten dort schon abgezogen.") : "");
    }

    void Balance(ChartCard card)
    {
        if (!Ready(card, "geld.stand")) return;
        var c = card.Chart; var money = _time.Values("geld.stand");
        c.YTitle = DealCharts.Scale(c, money, T("Geld"));
        c.Areas = [new("", Overview.Ochre, money, 0.16f)]; c.Lines = [new("", Overview.Ochre, money, Steps: true)];
        c.Tip = i => (_time.Ago(i), [new(T("Kontostand"), DealCharts.Money(money[i]), Overview.Ochre, Swatch.Line)], null);
        long change = _time.Log.MoneyChange(_time.Spans);
        card.Caption = change >= 0 ? T($"In dieser Zeit sind {DealCharts.About(change)} dazugekommen, alle Käufe schon abgezogen.") : T($"In dieser Zeit sind {DealCharts.About(-change)} weniger geworden, Käufe mitgezählt.");
    }

    void Extras(ChartCard card)
    {
        if (!Ready(card, "geld.bonus")) return;
        var c = card.Chart;
        // Strafen sind in älteren Spielständen länger gemessen als der Bonus. Beides zählt erst ab da, wo beides bekannt ist
        double[] got = _time.Values("geld.bonus"), lost = _time.Values("geld.strafen").Zip(got, (f, b) => double.IsNaN(b) ? double.NaN : f).ToArray(), bonus = DealCharts.Running(got), fines = DealCharts.Running(lost, -1);
        if (Last(bonus) == 0 && Last(fines) == 0) { card.Empty = T("In dieser Zeit gab es weder Bonus noch Strafe. Den Bonus zahlt jeder Vertrag nach einem ganzen Tag ohne Ausfall."); return; }
        c.YTitle = DealCharts.Scale(c, bonus.Concat(fines), T("Summe"));
        c.Lines = [new(T("Bonus"), Overview.Blue, bonus, Steps: true), new(T("Strafen"), Overview.Rose, fines, Steps: true)];
        c.Tip = i => (_time.Ago(i), [new(T("Bonus"), DealCharts.Plus(bonus[i]), Overview.Blue, Swatch.Line), new(T("Strafen"), DealCharts.Plus(fines[i]), Overview.Rose, Swatch.Line)], null);
        card.Caption = T($"Alle Verträge in dieser Zeit: Bonus {DealCharts.Plus(Last(bonus))}, Strafen {DealCharts.Plus(Last(fines))}.");
    }

    // ---- Strom ----

    void Power(ChartCard card)
    {
        if (!Ready(card, "strom.staedte")) return;
        var c = card.Chart;
        double[] can = _time.Values("strom.moeglich"), need = _time.Values("strom.bedarf"), got = _time.Values("strom.staedte");
        var lacks = DealCharts.Lacks(c, T("Städte bekommen"), Overview.Ochre, got, need);
        // Verträge gehören auch hier in ihre eigene Farbe, sonst sucht man ihren Strom bei den Häusern. Nur wo beides gemessen ist
        double[] deals = _time.Values("strom.vertraege"); bool split = deals.Any(v => v > 0) && !deals.Zip(got, (d, g) => double.IsNaN(d) && !double.IsNaN(g)).Any(v => v);
        double[] homes = split ? got.Zip(deals, (g, d) => Math.Max(0, g - d)).ToArray() : got;
        if (split) { c.Areas.RemoveAt(0); c.Areas.InsertRange(0, [new(T("Verträge"), Overview.Deal, deals, 0.82f), new(T("Häuser"), Overview.Ochre, homes, 0.82f)]); }
        (c.YTitle, c.UnitSize) = DealCharts.PowerTitle(T("Leistung"), can.Concat(need).Concat(got));
        c.Lines = [new(T("Städte brauchen"), Overview.Blue, need), new(T("möglich"), Overview.Light, can)];
        c.Tip = i => (_time.Ago(i), [new(T("möglich"), DealCharts.Kw(can[i]), Overview.Light, Swatch.Line), new(T("Städte brauchen"), DealCharts.Kw(need[i]), Overview.Blue, Swatch.Line), .. split ? new Chart.TipLine[] { new(T("Häuser"), DealCharts.Kw(homes[i]), Overview.Ochre, Swatch.Fill), new(T("Verträge"), DealCharts.Kw(deals[i]), Overview.Deal, Swatch.Fill) } : [new(T("Städte bekommen"), DealCharts.Kw(got[i]), Overview.Ochre, Swatch.Fill)], .. lacks[i] > 0 ? new Chart.TipLine[] { new(T("fehlt", "Strom"), DealCharts.Kw(lacks[i]), Chart.Warning, Swatch.Fill) } : []], null);
        long lacking = _time.Sum("strom.fehlt"), known = _time.Spans.Where(s => _time.Log.Knows("strom.fehlt", s)).Sum(s => s.Seconds);
        card.Caption = lacking == 0 ? T("Die Städte bekamen in dieser Zeit immer, was sie brauchten.") : lacking >= known ? T("Die ganze Zeit bekamen die Städte weniger, als sie brauchten. Das ist die orange Fläche.") : T($"{ChartTime.Long(lacking)} lang bekamen die Städte weniger, als sie brauchten. Das ist die orange Fläche.");
        // Warum fehlt etwas, wo doch mehr möglich wäre? Es zählt, was zuletzt war, als etwas fehlte
        int at = Array.FindLastIndex(lacks, v => v > 0);
        if (lacking == 0 || at < 0) return;
        double free = _time.Values("strom.frei")[at], rest = _time.Values("strom.fabrik")[at] + _time.Values("strom.labore")[at] + _time.Values("strom.verlust")[at];
        if (free >= Math.Max(PowerRules.HouseKw, can[at] / 50)) card.Caption += T($" Dabei sind zuletzt {Units.Power(free)} frei, die diese Städte nicht erreichen.");
        else if (rest >= 1 && can[at] >= need[at]) card.Caption += T($" Nicht alles Mögliche kommt bei den Städten an: Fabrik und Kabelverlust brauchen zuletzt {Units.Power(rest)}.");
    }

    /// <summary>Auch im Vertragsfenster: wer vom Strom der ganzen Firma wie viel bekommt.</summary>
    internal static void Takers(ChartCard card, ChartTime time)
    {
        var c = card.Chart;
        double[] deals = time.Values("strom.vertraege"), homes = time.Values("strom.staedte").Zip(deals, (a, d) => a - d).ToArray(), own = time.Values("strom.fabrik").Zip(time.Values("strom.labore"), (a, b) => a + b).ToArray(),
            loss = time.Values("strom.verlust"), net = time.Spans.Select(s => time.Value("strom.netz", s) / s.Seconds).ToArray(), land = time.Values("strom.land"), stored = time.Values("strom.laden");
        c.Areas = [new(T("Verträge"), Overview.Deal, deals, 0.82f), new(T("Häuser"), Overview.Ochre, homes, 0.82f), new(T("Fabrik"), Overview.Blue, own, 0.82f), new(T("Kabelverlust"), Overview.Rose, loss, 0.82f), new(T("Übriger Strom"), Overview.Off, net, 0.82f)];
        if (stored.Any(v => v > 0)) c.Areas.Add(new(T("Speicher laden"), Overview.Green, stored, 0.82f));
        if (land.Any(v => v > 0)) c.Areas.Add(new(T("Fernleitung ins Land"), Overview.Violet, land, 0.82f));
        var areas = c.Areas;
        (c.YTitle, c.UnitSize) = DealCharts.PowerTitle(T("Leistung"), deals.Select((_, i) => areas.Sum(a => double.IsNaN(a.Values[i]) ? 0 : a.Values[i])));
        c.Tip = i => (time.Ago(i), areas.Select(a => new Chart.TipLine(a.Name, DealCharts.Kw(a.Values[i]), a.Color, Swatch.Fill)).ToList(), null);
        card.Caption = T("Verträge gehen den Häusern vor. Übriger Strom geht zuletzt und billig ins Netz.");
    }

    void Deals(ChartCard card)
    {
        if (!Ready(card, "strom.zugesagt")) return;
        var c = card.Chart;
        double[] promised = _time.Values("strom.zugesagt"), got = _time.Values("strom.vertraege");
        var lacks = DealCharts.Lacks(c, T("geliefert"), Overview.Deal, got, promised);
        c.Lines = [new(T("zugesagt"), Overview.Light, promised)];
        c.Tip = i => (_time.Ago(i), [new(T("zugesagt"), DealCharts.Kw(promised[i]), Overview.Light, Swatch.Line), new(T("geliefert"), DealCharts.Kw(got[i]), Overview.Deal, Swatch.Fill), .. lacks[i] > 0 ? new Chart.TipLine[] { new(T("fehlt", "Strom"), DealCharts.Kw(lacks[i]), Chart.Warning, Swatch.Fill) } : []], null);
        card.Caption = lacks.Any(v => v > 0) ? T("Orange ist, was an der Zusage fehlte. Welcher Vertrag es war, steht unter „Verträge“.") : T("In dieser Zeit kam alles an, was du in Verträgen zugesagt hast.");
    }

    // ---- Rohstoffe ----

    static (string title, double size) MassTitle(string what, IEnumerable<double> values) =>
        values.Where(v => !double.IsNaN(v)).DefaultIfEmpty().Max() * Units.KgPerPiece >= 999.5 ? (T($"{what} in {T("t je Minute")}"), 1000 / Units.KgPerPiece) : (T($"{what} in {T("kg je Minute")}"), 1 / Units.KgPerPiece);
    static string PerMinute(double v) => double.IsNaN(v) ? T("nicht gemessen") : T($"{Units.Mass(v)} je Minute");

    void Coal(ChartCard card)
    {
        if (!Ready(card, "kohle.abgebaut")) return;
        var c = card.Chart;
        double[] Of(string id) => DealCharts.PerMinute(_time.Rate(id));
        double[] mined = Of("kohle.abgebaut"), parts = Of("kohle.verbrannt"), milled = Of("kohle.gemahlen"), towns = Of("kohle.staedte"), works = Of("kohle.stahl");
        double[] used = parts.Select((v, i) => v + milled[i] + towns[i] + works[i]).ToArray(); // verbrannt oder gemahlen, nie beides
        (c.YTitle, c.UnitSize) = MassTitle(T("Kohle"), mined.Concat(used));
        c.Lines = [new(T("abgebaut"), Overview.Blue, mined), new(T("verbraucht", "Kurve"), Overview.Ochre, used)];
        c.Tip = i => (_time.Ago(i), [new(T("abgebaut"), PerMinute(mined[i]), Overview.Blue, Swatch.Line), new(T("verbraucht", "Kurve"), PerMinute(used[i]), Overview.Ochre, Swatch.Line)], null);
        // Koks aus Öl ersetzt Kohle, deshalb sagt erst der Vorrat, ob sie reicht
        double[] stock = _time.Values("kohle.bunker").Zip(_time.Values("staub.bunker"), (x, y) => x + y).Where(v => !double.IsNaN(v)).ToArray();
        double change = stock.Length < 2 ? 0 : stock[^1] - stock[0];
        double Mean(double[] v) => Enumerable.Range(0, v.Length).Where(i => !double.IsNaN(mined[i]) && !double.IsNaN(used[i])).Select(i => v[i]).DefaultIfEmpty().Average();
        card.Caption = T($"Im Schnitt kamen {Units.Mass(Math.Round(Mean(mined)))} je Minute dazu, und {Units.Mass(Math.Round(Mean(used)))} wurden verbraucht.")
            + (Math.Abs(change) < 1 ? T(" Der Vorrat in den Kraftwerken blieb gleich.") : change > 0 ? T($" Der Vorrat in den Kraftwerken wuchs in dieser Zeit um {Units.Mass(Math.Round(change))}.") : T($" Der Vorrat in den Kraftwerken schrumpfte in dieser Zeit um {Units.Mass(Math.Round(-change))}."));
    }

    void Bunkers(ChartCard card)
    {
        if (!Ready(card, "kohle.bunker")) return;
        var c = card.Chart; bool dust = Sim.CoalMilled > 0;
        double[] coal = _time.Values("kohle.bunker"), fine = _time.Values("staub.bunker"); double most = coal.Zip(fine, (a, b) => a + b).Where(v => !double.IsNaN(v)).DefaultIfEmpty().Max() * Units.KgPerPiece;
        (c.YTitle, c.UnitSize) = most >= 999.5 ? (T("Vorrat in t"), 1000 / Units.KgPerPiece) : (T("Vorrat in kg"), 1 / Units.KgPerPiece);
        c.Areas = [new(T("Kohle"), Overview.Blue, coal, 0.82f), .. dust ? new Chart.Curve[] { new(T("Kohlenstaub"), Overview.Violet, fine, 0.82f) } : []];
        c.Tip = i => (_time.Ago(i), [new(T("Kohle"), Units.Mass(coal[i]), Overview.Blue, Swatch.Fill), .. dust ? new Chart.TipLine[] { new(T("Kohlenstaub"), Units.Mass(fine[i]), Overview.Violet, Swatch.Fill) } : []], null);
        double burn = Last(_time.Rate("kohle.verbrannt")) + Last(_time.Rate("staub.verbrannt")), left = burn <= 0 ? 0 : (Last(coal) + Last(fine)) / burn;
        card.Caption = burn <= 0 ? T("Gerade verbrennt nichts.") : T($"Käme nichts nach, wäre das zusammen nach {ChartTime.Long((long)left)} verbrannt.");
    }

    IEnumerable<(string id, string name, Color color)> Mined() => new (string, string, Color, ItemType)[]
    {
        ("eisen.abgebaut", T("Eisenerz"), Overview.Rust, ItemType.IronOre), ("kupfer.abgebaut", T("Kupfererz"), Overview.Green, ItemType.CopperOre), ("lithium.abgebaut", T("Lithium"), Overview.Pale, ItemType.Lithium), ("stahl.gemacht", T("Stahl"), Overview.Light, ItemType.Steel),
        ("quarz.abgebaut", T("Quarzsand"), Overview.Sand, ItemType.Quartz), ("glas.gemacht", T("Glas"), Overview.Glass, ItemType.Glass), ("silizium.gemacht", T("Silizium"), Overview.Slate, ItemType.Silicon), ("oel.gefoerdert", T("Rohöl"), Overview.Crude, ItemType.Oil),
    }.Where(e => Sim.MadeOf(e.Item4) > 0).Select(e => (e.Item1, e.Item2, e.Item3));

    void Ores(ChartCard card)
    {
        if (!Ready(card, "eisen.abgebaut")) return;
        // Mehr als vier Linien kann auf diesem Platz niemand auseinanderhalten: die mit der größten Menge in dieser Zeit
        var all = Mined().OrderByDescending(e => _time.Sum(e.id)).ToList(); var top = all.Take(4).ToList();
        var rates = top.Select(e => DealCharts.PerMinute(_time.Rate(e.id))).ToList(); var c = card.Chart;
        (c.YTitle, c.UnitSize) = MassTitle(T("Menge"), rates.SelectMany(r => r));
        c.Lines = top.Select((e, i) => new Chart.Curve(e.name, e.color, rates[i])).ToList();
        c.Tip = i => (_time.Ago(i), top.Select((e, k) => new Chart.TipLine(e.name, PerMinute(rates[k][i]), e.color, Swatch.Line)).ToList(), null);
        card.Caption = all.Count > 4 ? T($"Die vier größten von {all.Count}. Alle stehen im Reiter „Rohstoffe“.") : T("So viel wird davon gerade abgebaut oder hergestellt.");
    }

    // ---- Upgrade ----

    /// <summary>Das zuletzt gekaufte Upgrade: eine Minute davor gegen eine Minute danach. Ob es daran lag, kann das Spiel nicht wissen, und das steht auch da.</summary>
    void Bought(ChartCard card)
    {
        if (_time.Log.LastUpgrade() is not { } last) { card.Empty = T("Seit Beginn der Aufzeichnung hast du kein Upgrade gekauft. Nach dem nächsten steht hier, was sich geändert hat."); return; }
        var log = _time.Log; var (before, after) = log.Around(last.At, 60);
        if (after.Count == 0) { card.Empty = T("Eben gekauft. Gleich steht hier, was sich geändert hat."); return; }
        long b = before.Sum(s => s.Seconds), a = after.Sum(s => s.Seconds);
        double Mean(string id, List<History.Span> spans, long time) => time == 0 ? double.NaN : log[id].Type.Measure == Measure.Count ? spans.Sum(s => (double)log.Value(id, s)) / time * 60 : spans.Sum(s => (double)log.Value(id, s) * s.Seconds) / time;
        double Money(List<History.Span> spans, long time) => Mean("geld.verdient", spans, time) - Mean("geld.bonus", spans, time) - Mean("geld.level", spans, time);
        PairChart.Pair Row(string name, double x, double y, Func<double, string> show) => new(name, T($"{show(x)} auf {show(y)}"), x, y);
        var p = card.Pairs;
        PairChart.Pair Kw(string name, string id) => Row(name, Mean(id, before, b), Mean(id, after, a), v => Units.Power(v));
        p.Pairs =
        [
            // Zuerst das, was dieses Upgrade direkt verbessert. Ob davon mehr bei den Städten ankommt, zeigen die anderen beiden
            UpgradeRules.IsPower(last.What) ? Kw(T("Möglicher Strom"), "strom.moeglich") : last.What == Upgrade.CableCapacity ? Kw(T("Kabelverlust"), "strom.verlust")
                : Row(T("Kohle je Minute"), Mean("kohle.abgebaut", before, b), Mean("kohle.abgebaut", after, a), v => Units.Mass(Math.Round(v))),
            Kw(T("Strom an Städte"), "strom.staedte"),
            Row(T("Geld je Minute"), Money(before, b), Money(after, a), v => T($"{v:N0} $")),
        ];
        (p.BeforeName, p.AfterName, p.YTitle, p.Note, p.XTitle) = (T("vorher"), T("nachher"), T("Anteil von vorher in %"), ChartTime.NameOf(last), a < 60 ? T($"Minute davor und erste {a} s danach") : T($"{ChartTime.Long(b)} vor und {ChartTime.Long(a)} nach dem Kauf"));
        p.Visible = true;
        card.Caption = T("Zeigt, was sich geändert hat, nicht warum. Auch anderes kann in dieser Zeit neu gewesen sein.");
    }
}
