using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüflauf für die Liste der Verträge, die Rechnung mit und ohne Vertrag und die Diagramme zum Zusammenstellen, hier und in der Übersicht.
// Aufruf: --laden=tests/spielstaende/labor/frei.json --playtest=vertraege
public partial class DevTools
{
    ContractsWindow DealWindow => GetTree().Root.FindChildren("*", "", true, false).OfType<ContractsWindow>().First();
    List<ChartCard> Modules() => GetTree().Root.FindChildren("*", "", true, false).OfType<ChartCard>().Where(c => c.IsVisibleInTree()).OrderBy(c => c.GetGlobalRect().Position.Y).ThenBy(c => c.GetGlobalRect().Position.X).ToList();
    ChartBoard Board() => GetTree().Root.FindChildren("*", "", true, false).OfType<ChartBoard>().First(b => b.IsVisibleInTree());

    async Task PlaytestDeals()
    {
        string dir = System.IO.Directory.CreateTempSubdirectory("fabrik-diagramme").FullName, path = System.IO.Path.Combine(dir, "einstellungen.cfg"); // eigener Ordner, daneben liegt ansichten.cfg
        Settings.Load(path); Settings.SetLanguage(Fabrik.Sim.Language.German); // gibt es noch nicht, es gilt der Anfang, die Sprache nicht die des Rechners
        GetWindow().Size = new Vector2I(1600, 900); GetWindow().MousePassthrough = true;
        var w = Sim; Main.Saving = false;
        void Run(int seconds) { for (int i = 0; i < seconds * World.TicksPerSecond; i++) w.Step(); }
        if (!Main.Paused) await Press(Key.Space); // steht das Spiel, muss dieselbe Rechnung dasselbe ergeben
        Run(5); await Frames(3);
        string begin = SaveGame.Write(w);
        int at = w.Cities.ToList().FindIndex(c => c.Offer != null); var city = w.Cities[at]; long start = w.Tick;

        // ---- Angebot ----
        await Press(Key.V); await Frames(3);
        var offer = city.Offer!.Value;
        Check($"Die Liste nennt Leistung, Preis, Bonus und Strafe ({Units.Power(offer.Kw)}, {offer.Price} $)", FindLabel(Units.Power(offer.Kw)) != null && FindLabel($"{offer.Price:N0} $ je MWh") != null && FindLabel($"{offer.Bonus:N0} $") != null && FindLabel($"{offer.Fine:N0} $") != null);
        Check($"Ob der Strom reicht, steht in der Zeile ({FindLabelWith("Kabelverlust ")?.Text})", offer.Fits && FindLabel("Lieferbar") != null && FindLabelWith("Kabelverlust ") != null);
        var twin = await Calculated();
        var again = DealTwin.Run(DealTwin.Copy(w), at, TwinCase.Offer);
        Check($"Im Fenster steht, was die Rechnung auf der Kopie ergibt ({DealCharts.About(Math.Abs(again!.End.Gain))})", twin?.End == again.End && FindLabelWith(Units.Together("In einem Tag (20 min) hast du mit Vertrag rund")) is { } says && says.Text.Contains(Units.Together(DealCharts.About(Math.Abs(again.End.Gain)))));
        Check("Das echte Spiel ist dabei keinen Schritt gelaufen, und niemand hat unterschrieben", w.Tick == start && city.Contract == null);
        Check($"Vor dem ersten Vertrag stehen drei Diagramme da ({Ids()})", Ids() == string.Join(",", DealCharts.First) && Modules().Count == 3);
        await Readable("Angebot", "Vorhersage");
        float tall = DealWindow.Paged.At.Size.Y;
        Check($"Nichts im Vertragsfenster ist kleiner als 18 ({Small(DealWindow)})", Small(DealWindow) == "");

        // ---- Auswählen, ordnen, merken ----
        await Click(Mid(FindExact("Bonus und Strafe"))); await Frames(3);
        Check($"Ein Klick holt ein Diagramm dazu ({Ids()})", Ids() == "mehr,konto,lieferung,bonus" && Modules().Count == 4);
        await Click(Mid(Modules()[3].Left)); await Frames(3);
        Check($"Es lässt sich nach vorn schieben ({Ids()})", Ids() == "mehr,konto,bonus,lieferung");
        await Click(Mid(Modules()[0].Away)); await Frames(3);
        Check($"Und ausblenden ({Ids()})", Ids() == "konto,bonus,lieferung" && Modules().Count == 3 && !FindExact("Unterschied").ButtonPressed);
        Check("Ganz links und ganz rechts geht es nicht weiter", Modules()[0].Left.Disabled && Modules()[^1].Right.Disabled && !Modules()[1].Left.Disabled);
        Settings.Load(path); Layouts.Reread();
        var fresh = new ChartBoard("vertraege", new DealCharts(() => w).Modules(), DealCharts.Standard);
        Check($"Auswahl und Reihenfolge überstehen einen Neustart ({string.Join(",", fresh.Chosen)})", fresh.Chosen.SequenceEqual(["konto", "bonus", "lieferung"]));
        fresh.Free();
        Layouts.Set("diagramme_vertraege", ["gibtesnicht", "konto", "konto", "mehr"]); fresh = new ChartBoard("vertraege", new DealCharts(() => w).Modules(), DealCharts.Standard);
        Check("Was es nicht mehr gibt oder doppelt ist, fällt weg", fresh.Chosen.SequenceEqual(["konto", "mehr"]));
        fresh.Free();

        // ---- Unterschreiben, liefern ----
        foreach (string name in new[] { "Unterschied", "Einnahmen", "Abnehmer" }) { await Click(Mid(FindExact(name))); await Frames(2); }
        await Click(Mid(FindExact("Unterschreiben"))); await Frames(3);
        if (city.Contract == null) { await Press(Key.Space); await Frames(5); await Press(Key.Space); } // ein Befehl wirkt erst mit dem nächsten Schritt
        Run(90); await Frames(3);
        twin = await Calculated();
        Check("Der Vertrag läuft, der nächste Bonus steht in der Zeile", city.Contract is { ShortTicks: 0 } && FindLabel("Läuft ohne Ausfall") != null && FindLabelWith("Nächster Bonus in ") is { } soon && soon.Text.Contains($": {city.Contract.NextBonus:N0} $"));
        Check($"Alle sechs Diagramme zugleich ({Modules().Count})", Modules().Count == 6);
        foreach (var (_, range) in DealCharts.Ranges) { await Click(Mid(FindExact(range))); await Frames(3); await Readable($"Vertrag, {range}", null); }
        Check("Gemessenes und Vorhersage stehen getrennt da", Modules().Exists(c => c.Chart.Note.StartsWith("gemessen")) && Modules().Exists(c => c.Chart.Note.StartsWith("Vorhersage")));
        var income = Modules().First(c => Shows(c, "Einnahmen aus dieser Stadt")).Chart; double homes = income.Areas[0].Values[^1], deal = income.Areas[1].Values[^1];
        Check($"Häuser und Vertrag zusammen sind, was die Stadt zahlt ({homes:N0} + {deal:N0} $ je Minute)", Math.Abs(homes + deal - World.IncomeAt(city.SuppliedKw, city.Plan.DollarsPerMwh) - World.IncomeAt(city.Contract!.SuppliedKw, city.Contract.Price)) < 15 && deal > 0);

        await Click(Mid(FindExact("Alles"))); await Frames(3);
        var sent = Modules().First(c => Shows(c, "Lieferung und Zusage")); long signed = city.Contract.SignedAt / World.TicksPerSecond;
        Check($"Was es erst seit dem Vertrag gibt, beginnt mit der Unterschrift ({sent.Caption})", sent.Chart.Start == signed && sent.Chart.Ticks[0].text == "Unterschrift vor 1 min 30 s" && sent.Chart.Times[0].from == signed && sent.Caption.StartsWith("Seit der Unterschrift kam") && sent.Chart.Areas.Count == 1);
        var extras = Modules().First(c => Shows(c, "Bonus und Strafe"));
        Check($"Ohne Bonus und Strafe steht da, wann und wofür es sie gibt ({extras.Empty})", extras.Empty is { } none && none.Contains("weder Bonus noch Strafe") && none.Contains($"{city.Contract.NextBonus:N0} $") && none.Contains($"{city.Contract.Fine:N0} $"));
        var takers = Modules().First(c => Shows(c, "Abnehmer deines Stroms")).Chart;
        double spread = takers.Areas.Where(a => a.Name != "Übriger Strom").Sum(a => a.Values[^1]);
        Check($"Die Abnehmer ergeben zusammen den verteilten Strom ({spread:N0} von {w.PlantsKw:N0} kW)", Math.Abs(spread - w.PlantsKw) < 20);

        // Bei einem älteren Vertrag zählt nur der gewählte Zeitraum, auch wenn die groben Abschnitte nicht genau dort beginnen
        await Click(Mid(FindExact("1 Tag (20 min)"))); Run(1230); var wrong = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            Run(1); await Frames(2); sent = Modules().First(c => Shows(c, "Lieferung und Zusage"));
            if (!sent.Caption.StartsWith("In dieser Zeit ") || !sent.Chart.Ticks[0].text.StartsWith("vor ") || w.History.Seconds - sent.Chart.Start != 1200) wrong.Add($"{w.History.Seconds}: {sent.Chart.Ticks[0].text}, {sent.Caption}");
        }
        Check($"Nach einem Tag steht nicht mehr „seit der Unterschrift“ da ({string.Join("; ", wrong.Take(2))})", wrong.Count == 0);
        extras = Modules().First(c => Shows(c, "Bonus und Strafe"));
        Check($"Der Bonus ist gezahlt und steht im Diagramm ({extras.Caption})", extras.Empty == null && extras.Caption.Contains(Units.Together($"Bonus {DealCharts.Plus(city.DealBonus)}")) && city.DealBonus > 0);
        await Click(Mid(FindExact("Alles"))); await Frames(3);

        // ---- Ausfall ----
        void Starve(int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
        foreach (var p in w.Plants.ToList()) w.Remove(p.X, p.Y);
        Starve(10); while (w.StandOf(city) is DealStand.Runs && w.Tick < start + 50_000) Starve(1);
        await Frames(3);
        Check($"Fehlt Strom, steht in der Zeile wie viel und wann es kostet ({FindLabelWith("kostet das")?.Text})", FindLabelWith("Es fehlen ") != null && FindLabelWith($"kostet das {city.Contract!.Fine:N0} $ Strafe") != null);
        long before = city.DealFines; Starve(ContractRules.GraceTicks + 20); await Frames(3);
        Check($"Nach der Schonfrist ist es ein Ausfall, die Strafe ist gezählt ({city.DealFines - before} $)", city.DealFines - before == city.Contract!.Fine && FindLabelWith("Ausfall seit ") != null && FindLabelWith("Fällt gerade aus") != null && FindLabelWith($" wieder {w.NextFine(city.Contract):N0} $ Strafe") != null);
        var place = DealWindow.Paged.At;
        twin = await Calculated(t => t.FailsAt is 0 or 1); // bis dahin steht noch das Ergebnis aus der Schonfrist da
        Check($"Jetzt kostet er mehr, als er bringt ({twin?.End.Gain} $)", twin is { End.Gain: < 0, FailsAt: >= 0 } && FindLabelWith("weniger, als wenn du jetzt kündigst.") != null);
        var gap = Modules().First(c => Shows(c, "Lieferung und Zusage"));
        Check($"Was fehlt, ist eine eigene Fläche über dem, was ankommt ({gap.Caption})", gap.Chart.Areas.Count == 2 && gap.Chart.Areas[1].Name == "fehlt" && gap.Chart.Areas[0].Values[^1] + gap.Chart.Areas[1].Values[^1] == city.Contract.Kw && gap.Chart.Areas[1].Values[0] == 0);
        await Readable("Ausfall", null);
        Check($"Die Rechnung ist aus dem Ausfall und nicht mehr aus der Schonfrist ({twin?.FailsAt} s)", twin is { FailsAt: <= 1 } && FindLabelWith("fällt er in rund") == null);
        Check($"Das Blatt ist so hoch wie beim Angebot, und beim Neurechnen rückt nichts ({tall} hoch)", DealWindow.Paged.At == place && Math.Abs(place.Size.Y - tall) < 0.1f);
        Check("Auf dem Blatt stehen Ursache und nächste Strafe", GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().Count(l => l.IsVisibleInTree() && l.Text.Contains(" wieder ") && l.Text.Contains("Strafe")) == 2); // und in der Zeile
        long money = w.Money; w.Money = 0; await Frames(3);
        Check($"Ist kein Geld mehr da, steht nicht „0 $ Strafe“ da ({FindLabelWith("keine weitere Strafe")?.Text})", FindLabelWith("Gerade kostet das keine weitere Strafe.") != null && FindLabelWith(" 0 $ Strafe") == null);
        w.Money = money;

        // ---- Keine Zahl, wo keine ist ----
        foreach (string name in new[] { "Einnahmen", "Abnehmer" }) { await Click(Mid(FindExact(name))); await Frames(2); } // die messen auch ohne Vertrag
        city.Contract = null; city.Offer = offer with { Fits = false, FreeKw = 0 }; await Frames(3);
        Check("Reicht der Strom nicht, steht der Grund einmal da statt leerer Diagramme", Modules().Count == 0 && FindLabelWith("Rechnen lässt sich das erst") != null && FindLabelWith("Ohne Ausfall zahlt er an einem Tag") != null && FindLabel("Noch nicht lieferbar") != null && FindExact("Unterschreiben").Disabled);
        await Press(Key.Escape); await Frames(2);

        // ---- Übersicht ----
        foreach (var page in Enum.GetValues<Overview.Page>().Where(p => p is not (Overview.Page.Charts or Overview.Page.Depot)))
        {
            Main.OpenOverview(page); await Frames(3);
            var charts = GetTree().Root.FindChildren("*", "", true, false).OfType<Chart>().Where(c => c.IsVisibleInTree()).ToList();
            Check($"Übersicht {page}: beide Achsen haben einen Namen mit Einheit, darunter steht ein Satz ({string.Join("; ", charts.Select(c => $"{c.YTitle}, {c.XTitle}"))})", charts.Count > 0 && charts.All(c => c.YTitle.Contains(" in ") && c.XTitle != "" && c.GetParent().GetChildren().OfType<Label>().First().Text.EndsWith('.')));
        }
        Main.OpenOverview(Overview.Page.Charts); await Frames(3);
        Check($"Auch in den Diagrammen der Übersicht ist nichts kleiner als 18 ({Small(Board())})", Small(Board()) == "");
        Check("Ohne Kraftwerk gibt es kein Diagramm für ihren Vorrat", Board().Bar.GetChildren().OfType<Button>().Single(b => b.Text == "Vorrat").Visible == false);
        // Noch einmal von vorn, mit weniger Stufen, damit es etwas zu kaufen gibt
        w = SaveGame.Read(System.Text.RegularExpressions.Regex.Replace(begin, @"""Levels"":\[\d+", @"""Levels"":[3")); w.Money = 1_000_000;
        Main.Sim = w; await Frames(3); Run(60);
        Check($"Übersicht, Diagramme: Auswahl am Anfang ({Ids()})", Ids() == string.Join(",", FirmCharts.Standard));
        foreach (string chip in new[] { "Kontostand", "Abnehmer", "Vorrat", "Verträge", "Bonus und Strafen" }) { await Click(Mid(ChipOf(chip))); await Frames(2); }
        Check("Upgrade gekauft", w.TryBuy(Upgrade.MinerSpeed)); Run(65); await Frames(3);
        foreach (string range in new[] { "1 min", "10 min", "1 Std", "Alles" }) { await Click(Mid(FindExact(range))); await Frames(3); await Readable($"Übersicht, {range}", null); }
        var shown = Modules(); var pairs = shown.FirstOrDefault(c => c.Pairs.Visible);
        Check($"Neun Diagramme, das Upgrade mit vorher und nachher ({shown.Count}, {pairs?.Pairs.Note}: {string.Join("; ", pairs?.Pairs.Pairs.Select(p => $"{p.Name} {p.Values}") ?? [])})", shown.Count == 9 && pairs?.Pairs.Pairs.Count == 3 && pairs.Pairs.Note.StartsWith("Schnellere Minen"));
        await Click(Mid(FindExact("1 min"))); await Frames(3);
        Check("Beim Kauf steht ein Strich in den anderen Diagrammen, solange er in der Zeit liegt", Modules().Where(c => c.Chart.Visible).All(c => c.Chart.Events.Count == 0));
        await Click(Mid(FindExact("10 min"))); await Frames(3);
        Check("  und weiter zurück ist er da", Modules().Where(c => c.Chart.Visible).All(c => c.Chart.Events.Count > 0));
        await Press(Key.Escape); await Frames(2);

        // ---- Umbau in der Pause ----
        w = SaveGame.Read(begin); Main.Sim = w; await Frames(2); w.Step(); w.Step(); await Frames(2);
        await Press(Key.V); await Frames(3); await Calculated();
        Check("Vor dem Umbau ist das Angebot lieferbar und gerechnet", FindLabel("Lieferbar") != null && DealWindow.Twin != null && Main.Paused);
        foreach (var p in w.Plants.ToList()) w.Remove(p.X, p.Y);
        await Frames(3); int changes = DealWindow.Changes; var clock = System.Diagnostics.Stopwatch.StartNew(); while (clock.Elapsed.TotalSeconds < 2.5) await Frames(1);
        Check($"In der Pause umgebaut: nicht mehr „Lieferbar“, keine alte Vorhersage, und nichts flackert ({DealWindow.Changes - changes} Wechsel)", FindLabel("Noch nicht geprüft") != null && FindLabel("Lieferbar") == null && DealWindow.Twin == null && DealWindow.Changes == changes && FindLabelWith("Ob dein Strom dafür reicht") != null);
        w.Step(); w.Step(); await Frames(3);
        Check("Danach steht fest, dass es nicht reicht", FindLabel("Noch nicht lieferbar") != null && FindExact("Unterschreiben").Disabled);
        await Press(Key.Escape); await Frames(2);

        Settings.FilePath = null; System.IO.Directory.Delete(dir, true);
        if (Main.Paused) await Press(Key.Space);
        await Frames(2);

        string Ids() => string.Join(",", Board().Chosen);
        Button ChipOf(string text) => Board().Bar.GetChildren().OfType<Button>().First(b => b.Text == text && b.IsVisibleInTree());
        static string Small(Control of) => string.Join("; ", of.FindChildren("*", "", true, false).OfType<Control>().Where(c => c.IsVisibleInTree() && c is Label { Text: not "" } or Button { Text: not "" }).Where(c => c.GetThemeFontSize("font_size") < 18).Select(c => c is Label l ? l.Text : ((Button)c).Text).Distinct());
        static bool Shows(ChartCard c, string title) => c.GetChildren().OfType<Label>().First().Text == title;
        async Task<TwinResult?> Calculated(Func<TwinResult, bool>? until = null) { var clock = System.Diagnostics.Stopwatch.StartNew(); while (clock.Elapsed.TotalSeconds < 120) { await Frames(1); if (DealWindow.Twin is { } done && !DealWindow.Calculating && until?.Invoke(done) != false) { await Frames(2); return done; } } return null; }
        async Task Readable(string when, string? note)
        {
            await Frames(1);
            var bad = new List<string>();
            foreach (var c in Modules())
            {
                string title = c.GetChildren().OfType<Label>().First().Text;
                if (c.Empty != null) { if (c.Empty.Length < 10) bad.Add($"{title}: leer ohne Grund"); continue; }
                if (!c.Caption.TrimEnd().EndsWith('.')) bad.Add($"{title}: kein Satz darunter");
                var said = c.GetChildren().OfType<Label>().Last(); if (said.GetLineCount() * said.GetLineHeight() > c.Foot) bad.Add($"{title}: Satz abgeschnitten ({said.Text})");
                if (c.Pairs.Visible) { if (!c.Pairs.YTitle.Contains(" in ")) bad.Add($"{title}: Achse ohne Einheit"); continue; }
                var (x, y) = (c.Chart.XTitle, c.Chart.YTitle);
                if (!y.Contains(" in ") || x == "" || !x.Contains(" in ") && x != "Zeit seit Spielbeginn") bad.Add($"{title}: Achsen „{y}“ und „{x}“");
                if (note != null && !c.Chart.Note.StartsWith(note)) bad.Add($"{title}: {c.Chart.Note} statt {note}");
                if (c.Chart.Times.Length == 0 || c.Chart.Ticks.Count < 2) bad.Add($"{title}: keine Zeit");
                foreach (var curve in c.Chart.Areas.Concat(c.Chart.Lines).Concat(c.Chart.Bars)) if (curve.Values.Length > 0 && curve.Values.Any(double.IsInfinity)) bad.Add($"{title}: {curve.Name} unendlich");
            }
            foreach (var c in Modules()) if (c.GetChildren().OfType<Label>().First() is var head && head.GetThemeFont("font").GetStringSize(head.Text, HorizontalAlignment.Left, -1, head.GetThemeFontSize("font_size")).X > head.Size.X) bad.Add($"{head.Text}: Überschrift abgeschnitten");
            if (DealWindow.Visible && DealWindow.Paged is var (_, holds) && !holds) bad.Add("Das Blatt ist zu klein für seinen Text");
            foreach (string b in bad) GD.Print($"       {b}");
            Check($"{when}: {Modules().Count} Diagramme, jedes mit beiden Achsen, Einheit und einem ganzen Satz", bad.Count == 0 && Modules().Count > 0);
        }
    }
}
