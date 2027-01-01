using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüflauf für die Liste der Verträge, die Rechnung mit und ohne Vertrag und die Diagramme zum Zusammenstellen, hier und in der Übersicht.
// Aufruf: --playtest=vertraege
public partial class DevTools
{
    ContractsWindow DealWindow => GetTree().Root.FindChildren("*", "", true, false).OfType<ContractsWindow>().First();
    List<ChartCard> Modules() => GetTree().Root.FindChildren("*", "", true, false).OfType<ChartCard>().Where(c => c.IsVisibleInTree()).OrderBy(c => c.GetGlobalRect().Position.Y).ThenBy(c => c.GetGlobalRect().Position.X).ToList();
    ChartBoard Board() => GetTree().Root.FindChildren("*", "", true, false).OfType<ChartBoard>().First(b => b.IsVisibleInTree());

    async Task PlaytestDeals()
    {
        var old = Sim;
        string path = ProjectSettings.GlobalizePath("user://pruefung-diagramme.cfg");
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        Settings.Load(path); // gibt es noch nicht, es gilt der Anfang
        var w = new World(old.Width, old.Height, 1, null, CityPlans.Roll(1, 2).Select((p, i) => City.Square(6 + i * 40, 16, p)).ToList()) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps);
        for (int i = 0; i < 4; i++) { w.TryBuy(Upgrade.PlantPower); w.TryBuy(Upgrade.CableCapacity); }
        foreach (var (x, y, d) in new[] { (53, 17, Dir.West), (42, 17, Dir.East), (47, 23, Dir.North), (47, 12, Dir.South) }) w.TryPlace(EntityKind.Plant2, x, y, d);
        void Run(int ticks) { for (int i = 0; i < ticks; i++) { Refuel(w); w.Step(); } }
        Run(100);
        Main.Sim = w; Main.Saving = false;
        if (!Main.Paused) await Press(Key.Space); // steht das Spiel, muss dieselbe Rechnung dasselbe ergeben
        await Frames(3);
        var city = w.Cities[1];

        // ---- Angebot ----
        await Press(Key.V); await Frames(3);
        var offer = city.Offer!.Value;
        Check($"Die Liste nennt Leistung, Preis, Bonus und Strafe ({Units.Power(offer.Kw)}, {offer.Price} $)", FindLabel(Units.Power(offer.Kw)) != null && FindLabel($"{offer.Price:N0} $ je MWh") != null && FindLabel($"{offer.Bonus:N0} $") != null && FindLabel($"{offer.Fine:N0} $") != null);
        Check($"Ob der Strom reicht, steht in der Zeile ({FindLabelWith("bleiben übrig")?.Text})", offer.Fits && FindLabel("Lieferbar") != null && FindLabelWith("bleiben übrig") != null);
        var twin = await Calculated();
        var again = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.Offer);
        Check($"Im Fenster steht, was die Rechnung auf der Kopie ergibt ({DealCharts.About(Math.Abs(again!.End.Gain))})", twin?.End == again.End && FindLabelWith("Nach einem Tag hast du mit Vertrag rund") is { } says && says.Text.Contains(DealCharts.About(Math.Abs(again.End.Gain))));
        Check("Das echte Spiel ist dabei keinen Schritt gelaufen, und niemand hat unterschrieben", w.Tick == 100 && city.Contract == null);
        Check($"Vor dem ersten Vertrag stehen drei Diagramme da ({Ids()})", Ids() == string.Join(",", DealCharts.First) && Modules().Count == 3);
        await Readable("Angebot", "gerechnet");

        // ---- Auswählen, ordnen, merken ----
        await Click(Mid(FindExact("Kontostand"))); await Frames(3);
        Check($"Ein Klick holt ein Diagramm dazu ({Ids()})", Ids() == "mehr,lieferung,bonus,konto" && Modules().Count == 4);
        await Click(Mid(Modules()[3].Left)); await Frames(3);
        Check($"Es lässt sich nach vorn schieben ({Ids()})", Ids() == "mehr,lieferung,konto,bonus");
        await Click(Mid(Modules()[0].Away)); await Frames(3);
        Check($"Und ausblenden ({Ids()})", Ids() == "lieferung,konto,bonus" && Modules().Count == 3 && !FindExact("Mehrerlös").ButtonPressed);
        Check("Ganz links und ganz rechts geht es nicht weiter", Modules()[0].Left.Disabled && Modules()[^1].Right.Disabled && !Modules()[1].Left.Disabled);
        Settings.Load(path);
        var fresh = new ChartBoard("vertraege", new DealCharts(() => w).Modules(), DealCharts.Standard);
        Check($"Auswahl und Reihenfolge überstehen einen Neustart ({string.Join(",", fresh.Chosen)})", fresh.Chosen.SequenceEqual(["lieferung", "konto", "bonus"]));
        fresh.Free();
        Settings.SetCharts("vertraege", "gibtesnicht,konto,konto,mehr"); fresh = new ChartBoard("vertraege", new DealCharts(() => w).Modules(), DealCharts.Standard);
        Check("Was es nicht mehr gibt oder doppelt ist, fällt weg", fresh.Chosen.SequenceEqual(["konto", "mehr"]));
        fresh.Free();

        // ---- Unterschreiben, liefern ----
        foreach (string name in new[] { "Mehrerlös", "Einnahmen", "Abnehmer" }) { await Click(Mid(FindExact(name))); await Frames(2); }
        await Click(Mid(FindExact("Unterschreiben"))); await Frames(3);
        if (city.Contract == null) { await Press(Key.Space); await Frames(5); await Press(Key.Space); } // ein Befehl wirkt erst mit dem nächsten Schritt
        Run(90 * World.TicksPerSecond); await Frames(3);
        twin = await Calculated();
        Check("Der Vertrag läuft, der nächste Bonus steht in der Zeile", city.Contract is { ShortTicks: 0 } && FindLabel("Läuft ohne Ausfall") != null && FindLabelWith($"Bonus von {city.Contract.NextBonus:N0} $ in ") != null);
        Check($"Alle sechs Diagramme zugleich ({Modules().Count})", Modules().Count == 6);
        foreach (var (_, range) in DealCharts.Ranges) { await Click(Mid(FindExact(range))); await Frames(3); await Readable($"Vertrag, {range}", null); }
        Check("Gemessen und gerechnet stehen getrennt da", Modules().Exists(c => c.Chart.Note.StartsWith("gemessen")) && Modules().Exists(c => c.Chart.Note == "gerechnet"));
        var income = Modules().First(c => Shows(c, "Was diese Stadt zahlt")).Chart; double homes = income.Areas[0].Values[^1], deal = income.Areas[1].Values[^1];
        Check($"Häuser und Vertrag zusammen sind, was die Stadt zahlt ({homes:N0} + {deal:N0} $ je Minute)", Math.Abs(homes + deal - World.IncomeAt(city.SuppliedKw, city.Plan.DollarsPerMwh) - World.IncomeAt(city.Contract!.SuppliedKw, city.Contract.Price)) < 15 && deal > 0);

        // ---- Ausfall ----
        foreach (var p in w.Plants) { p.Endless = false; p.Coal = 0; p.Dust = 0; }
        void Starve(int ticks) { for (int i = 0; i < ticks; i++) { foreach (var p in w.Plants) p.Coal = 0; w.Step(); } }
        Starve(10); while (w.StandOf(city) is DealStand.Runs && w.Tick < 50_000) Starve(1);
        await Frames(3);
        Check($"Fehlt Strom, steht in der Zeile wie viel und wann es kostet ({FindLabelWith("kostet das")?.Text})", FindLabelWith("Es fehlen ") != null && FindLabelWith($"kostet das {city.Contract!.Fine:N0} $ Strafe") != null);
        long before = city.DealFines; Starve(ContractRules.GraceTicks + 20); await Frames(3);
        Check($"Nach der Schonfrist ist es ein Ausfall, die Strafe ist gezählt ({city.DealFines - before} $)", city.DealFines - before == city.Contract!.Fine && FindLabelWith("Ausfall seit 0:0") != null && FindLabelWith("fällt gerade aus") != null && FindLabelWith($" wieder {w.NextFine(city.Contract):N0} $ Strafe") != null);
        twin = await Calculated();
        Check($"Jetzt kostet er mehr, als er bringt ({twin?.End.Gain} $)", twin is { End.Gain: < 0, FailsAt: >= 0 } && FindLabelWith("weniger als ohne.") != null);
        await Readable("Ausfall", null);

        // ---- Keine Zahl, wo keine ist ----
        w.Cities[1].Contract = null; w.Cities[1].Offer = offer with { Fits = false, FreeKw = 0 }; await Frames(3);
        Check("Reicht der Strom nicht, steht der Grund einmal da statt leerer Diagramme", Modules().Count == 0 && FindLabelWith("Rechnen lässt sich das erst") != null && FindLabelWith("Ohne Ausfall zahlt er an einem Tag") != null && FindLabel("Noch nicht lieferbar") != null && FindExact("Unterschreiben").Disabled);
        foreach (string id in DealWindow.FindChildren("*", "", true, false).OfType<ChartBoard>().First().Chosen.ToList()) Settings.SetCharts("vertraege", "");
        await Press(Key.Escape); await Frames(2);

        // ---- Übersicht ----
        foreach (var page in Enum.GetValues<Overview.Page>().Where(p => p is not (Overview.Page.Charts or Overview.Page.Depot)))
        {
            Main.OpenOverview(page); await Frames(3);
            var charts = GetTree().Root.FindChildren("*", "", true, false).OfType<Chart>().Where(c => c.IsVisibleInTree()).ToList();
            Check($"Übersicht {page}: beide Achsen haben einen Namen mit Einheit, darunter steht ein Satz ({string.Join("; ", charts.Select(c => $"{c.YTitle}, {c.XTitle}"))})", charts.Count > 0 && charts.All(c => c.YTitle.Contains(" in ") && c.XTitle != "" && c.GetParent().GetChildren().OfType<Label>().First().Text.EndsWith('.')));
        }
        Main.OpenOverview(Overview.Page.Charts); await Frames(3);
        Check($"Übersicht, Diagramme: Auswahl am Anfang ({Ids()})", Ids() == string.Join(",", FirmCharts.Standard));
        foreach (string chip in new[] { "Kontostand", "Abnehmer", "Vorrat", "Verträge", "Bonus und Strafen" }) { await Click(Mid(ChipOf(chip))); await Frames(2); }
        w.TryBuy(Upgrade.MinerSpeed); Run(65 * World.TicksPerSecond); await Frames(3);
        foreach (string range in new[] { "1 min", "10 min", "1 Std", "Alles" }) { await Click(Mid(FindExact(range))); await Frames(3); await Readable($"Übersicht, {range}", null); }
        var shown = Modules(); var pairs = shown.FirstOrDefault(c => c.Pairs.Visible);
        Check($"Neun Diagramme, das Upgrade mit vorher und nachher ({shown.Count}, {pairs?.Pairs.Note}: {string.Join("; ", pairs?.Pairs.Pairs.Select(p => $"{p.Name} {p.Values}") ?? [])})", shown.Count == 9 && pairs?.Pairs.Pairs.Count == 3 && pairs.Pairs.Note.StartsWith("Schnellere Minen"));
        await Click(Mid(FindExact("1 min"))); await Frames(3);
        Check("Beim Kauf steht ein Strich in den anderen Diagrammen, solange er in der Zeit liegt", Modules().Where(c => c.Chart.Visible).All(c => c.Chart.Events.Count == 0));
        await Click(Mid(FindExact("10 min"))); await Frames(3);
        Check("  und weiter zurück ist er da", Modules().Where(c => c.Chart.Visible).All(c => c.Chart.Events.Count > 0));
        await Press(Key.Escape); await Frames(2);

        Settings.ForgetCharts(); System.IO.File.Delete(path); Settings.FilePath = null;
        if (Main.Paused) await Press(Key.Space);
        Main.Sim = old; await Frames(2);

        string Ids() => string.Join(",", Board().Chosen);
        Button ChipOf(string text) => Board().Bar.GetChildren().OfType<Button>().First(b => b.Text == text && b.IsVisibleInTree());
        static bool Shows(ChartCard c, string title) => c.GetChildren().OfType<Label>().First().Text == title;
        async Task<TwinResult?> Calculated() { for (int i = 0; i < 600; i++) { await Frames(1); if (DealWindow.Twin is { } done && !DealWindow.Calculating) { await Frames(2); return done; } } return null; }
        async Task Readable(string when, string? note)
        {
            await Frames(1);
            var bad = new List<string>();
            foreach (var c in Modules())
            {
                string title = c.GetChildren().OfType<Label>().First().Text;
                if (c.Empty != null) { if (c.Empty.Length < 10) bad.Add($"{title}: leer ohne Grund"); continue; }
                if (!c.Caption.TrimEnd().EndsWith('.')) bad.Add($"{title}: kein Satz darunter");
                var said = c.GetChildren().OfType<Label>().Last(); if (said.GetLineCount() > said.GetVisibleLineCount()) bad.Add($"{title}: Satz abgeschnitten ({said.Text})");
                if (c.Pairs.Visible) { if (!c.Pairs.YTitle.Contains(" in ")) bad.Add($"{title}: Achse ohne Einheit"); continue; }
                var (x, y) = (c.Chart.XTitle, c.Chart.YTitle);
                if (!y.Contains(" in ") || x == "" || !x.Contains(" in ") && x != "Spielzeit seit dem Start") bad.Add($"{title}: Achsen „{y}“ und „{x}“");
                if (note != null && c.Chart.Note != note) bad.Add($"{title}: {c.Chart.Note} statt {note}");
                if (c.Chart.Times.Length == 0 || c.Chart.Ticks.Count < 2) bad.Add($"{title}: keine Zeit");
                foreach (var curve in c.Chart.Areas.Concat(c.Chart.Lines).Concat(c.Chart.Bars)) if (curve.Values.Length > 0 && curve.Values.Any(double.IsInfinity)) bad.Add($"{title}: {curve.Name} unendlich");
            }
            foreach (string b in bad) GD.Print($"       {b}");
            Check($"{when}: {Modules().Count} Diagramme, jedes mit beiden Achsen, Einheit und einem ganzen Satz", bad.Count == 0 && Modules().Count > 0);
        }
    }
}
