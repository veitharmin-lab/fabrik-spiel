using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfläufe für Fenster, die schon einmal etwas Falsches gesagt haben: Geld, gleichnamige Forschung, das Ende. Dazu eigene Prüfungen für die Hilfezeile.
// Aufruf: --laden=STAND.json --playtest=anzeige oder mit Bildern --playtest=anzeige,ORDNER. Der Stand braucht ein offenes Land, für das Ende den Planeten.
public partial class DevTools
{
    async Task PlaytestDisplay(string? folder)
    {
        async Task Shot(string name)
        {
            if (folder == null) return;
            await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
        }
        GetWindow().Size = new Vector2I(1600, 900); GetWindow().MousePassthrough = true;
        await MapsReady(); Maps.SkipLift(); await Frames(5);
        await PlaytestMoneyPage(Shot);
        await PlaytestNamesakes(Shot);
        await PlaytestEnding(Shot);
    }

    /// <summary>
    /// Reiter Geld: Die Zeile Kontostand zeigt, was sich wirklich getan hat, und die anderen Zeilen ergeben zusammen dasselbe, ebenso die Kurve daneben.
    /// Darin steckt auch Geld von den Landkarten, einmal mehr Kosten als Einnahmen, und von einer ruhenden Region. Beides steht nicht in geld.verdient.
    /// </summary>
    async Task PlaytestMoneyPage(Func<string, Task> shot)
    {
        // Kein mitgelieferter Stand hat eine ruhende Region. Diese hier bringt nur Geld, hinreisen kann man nicht
        Sim.Regions.Load(Sim.Regions.Save(true) with { Idle = [new(1, Sim.BiomeId, 4, 4, true, 10_000_000, 0, [], 0, 0, "")] });
        long before = Sim.Realm.Balance; (int X, int Y) mast = default;
        for (int i = 0; i < 601 * World.TicksPerSecond; i++) // zehn Minuten, von denen auch ein älterer Stand alles weiß
        {
            if (i == 590 * World.TicksPerSecond) Sim.Realm.Book(-Math.Max(0, Sim.Realm.Balance - before)); // ein großer Kauf auf der Karte
            if (i == 400 * World.TicksPerSecond) mast = Enumerable.Range(1, 60).Select(d => (X: Sim.StartX + d, Y: Sim.StartY)).First(p => Sim.Fits(EntityKind.Pole, p.X, p.Y) && Sim.TryPlace(EntityKind.Pole, p.X, p.Y, Dir.East));
            if (i == 570 * World.TicksPerSecond) Sim.Remove(mast.X, mast.Y); // der Abriss gibt mehr zurück, als in dieser Zeit gebaut wurde
            Sim.Step();
        }
        async Task Look(string when)
        {
            Main.OpenOverview(Overview.Page.Money); await Frames(3);
            foreach (var (name, seconds) in new[] { ("1 min", 60), ("10 min", 600) })
            {
                await Click(Mid(FindExact(name))); await Frames(3);
                var stand = Sim.History.Read("geld.stand", 0); long real = stand[^1] - stand[^(seconds + 1)];
                var rows = MoneyRows(); long shown = rows[^1].Value, sum = rows.SkipLast(1).Sum(r => r.Value);
                Check($"Geld{when}, {name}: Zeile „{rows[^1].Name}“ {shown:N0}, wirklich {real:N0}, die anderen Zeilen zusammen {sum:N0}", shown == real && sum == real);
                CheckMoneyChart($"Kurve{when}, {name}", shown);
                await shot($"geld-{seconds / 60}{when.Replace(' ', '-')}");
            }
        }
        await Look("");
        Check("Geld der Landkarten hat seine eigene Zeile", FindLabel("Landkarten, abzüglich aller Kosten") != null == (Sim.Realm.Balance != 0));
        Main.OpenOverview(Overview.Page.Money); await Frames(2);
        Main.Enter(SaveGame.Read(SaveGame.Write(Sim))); await MapsReady(); Maps.SkipLift(); await Frames(5);
        await Look(" nach dem Laden");
        Main.OpenOverview(Overview.Page.Money); await Frames(2);
    }
    /// <summary>Name und erste Zahl jeder Zeile, wie sie dastehen. Auch die, zu denen man erst rollen muss.</summary>
    List<(string Name, long Value)> MoneyRows() => FindLabel("Kontostand")!.GetParent().GetParent().GetParent().GetParent().GetChildren().OfType<Control>().Where(r => r.Visible).Select(r =>
    {
        var all = r.FindChildren("*", "Label", true, false).OfType<Label>().ToList();
        return (all[0].Text, Dollars(all[1].Text));
    }).ToList();
    static long Dollars(string text) => long.Parse(string.Concat(text.Where(char.IsDigit))) * (text.StartsWith('−') ? -1 : 1);

    /// <summary>
    /// Einnahmen und Ausgaben: Linie minus Säulen ergibt über alle Abschnitte die Zeile Kontostand. Vor dem angebrochenen letzten Abschnitt endet die Linie,
    /// was er schon gebracht hat, steht nur im Kasten am Mauszeiger. Überall sonst sagt der Kasten dasselbe wie Linie und Säule.
    /// Hier wird nichts abgerissen: Kommt in einem Abschnitt dadurch mehr zurück, als er kostet, endet die Säule trotzdem bei null, und es fehlt der Rest.
    /// </summary>
    void CheckMoneyChart(string name, long change)
    {
        var chart = GetTree().Root.FindChildren("*", "Control", true, false).OfType<Chart>().Single(c => c.IsVisibleInTree() && c.Bars.Count > 0);
        double[] line = chart.Lines[0].Values, bars = chart.Bars[0].Values; int last = bars.Length - 1;
        var tips = bars.Select((_, i) => chart.Tip!(i).lines).ToList();
        long In(int i, Swatch kind) => tips[i].Where(l => l.Kind == kind).Sum(l => Dollars(l.Value));
        double came = line[..last].Sum() + In(last, Swatch.Line), went = bars.Sum();
        Check($"{name}: Linie {came:N0} minus Säulen {went:N0} sind {came - went:N0}, Zeile Kontostand {change:N0}", came - went == change);
        var off = Enumerable.Range(0, bars.Length).Where(i => In(i, Swatch.Fill) != -bars[i] || i < last && In(i, Swatch.Line) != line[i]).ToList();
        Check($"{name}: Der Kasten am Mauszeiger sagt in allen {bars.Length} Abschnitten dasselbe{(off.Count > 0 ? $", außer in {string.Join(", ", off)}" : "")}", off.Count == 0);
        bool Has(string what, Swatch kind) => tips.Any(t => t.Any(l => l.Name == T(what) && l.Kind == kind));
        Check($"{name}: Abriss, Landkarten auf beiden Seiten und andere Regionen kommen vor", Has("Abriss, Geld zurück", Swatch.Line) && Has("Landkarten", Swatch.Line) && Has("Landkarten", Swatch.Fill) && Has("Andere Regionen", Swatch.Line));
    }

    /// <summary>Hochspannung, Öl und Atomkraft gibt es zweimal. Nach einem Blick in den anderen Baum steht trotzdem die eigene Beschreibung da.</summary>
    async Task PlaytestNamesakes(Func<string, Task> shot)
    {
        var research = Sim.Realm.Research; var known = research.Save(); Sim.LabsFree = true;
        var twins = RealmTree.All.Where(t => Sim.Realm[t.Layer] != null).SelectMany(t => ResearchTree.All.Where(r => r.Name == t.Name).Select(r => (Above: t, Here: r))).ToList();
        // Die Namen sind schon übersetzt, und unter einem Kästchen steht jedes Wort in einer eigenen Zeile
        Label? Shown(string text) => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.Replace('\n', ' ') == text);
        Button Node(string name) { var label = Shown(name)!; return label.GetParent().GetChildren().OfType<Button>().Where(b => b.Visible).MinBy(b => b.GetGlobalRect().GetCenter().DistanceTo(label.GetGlobalRect().GetCenter()))!; }
        Button Tab(string name) => GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == name);
        foreach (var (above, here) in twins)
        {
            // Beide sollen offen sein, sonst bleibt die Stufe beim Wechsel nicht gewählt
            research.Load(known with { Known = RealmTree.In(above.Layer, above.Branch).Take(above.Step).Select(t => t.Id).ToArray() });
            foreach (var t in ResearchTree.In(here.Branch)) if (t.Step < here.Step) Sim.Learn(t.Tech);
            string layer = Layers.Of(above.Layer).Name;
            Main.ToggleResearch(); await Frames(3);
            await Click(Mid(Tab(layer))); await Frames(2); await Click(Mid(Node(above.Name))); await Frames(2);
            bool first = Shown(above.Text) != null;
            await Click(Mid(FindExact("Region"))); await Frames(2); await Click(Mid(Node(here.Name))); await Frames(2);
            Check($"„{here.Name}“ in der Region beschreibt die der Region", first && Shown(here.Effect) != null && Shown(above.Text) == null);
            await shot($"forschung-{here.Id}-region");
            if (here.Tech == Tech.Nuclear) Check("Atomkraft: Der Hinweis sagt, dass es sie ab dem Land gibt", Shown($"{T("In der Region gibt es das noch nicht, es kommt in einer späteren Version.")} {T("Ab dem Land kannst du Atomkraft erforschen.")}") != null);
            await Click(Mid(Tab(layer))); await Frames(2);
            Check($"Zurück beim Reiter {layer} beschreibt „{above.Name}“ wieder die von dort", Shown(above.Text) != null && Shown(here.Effect) == null);
            await shot($"forschung-{here.Id}-{above.Layer}");
            Main.ToggleResearch(); await Frames(2);
        }
        Check($"Gleichnamige Stufen gefunden: {string.Join(", ", twins.Select(t => t.Here.Name))}", twins.Count >= (Sim.Realm[Layer.Continent] == null ? 2 : 3));
        research.Load(known); Sim.Realm.Refit();
    }

    /// <summary>Die letzte Prüfung besteht, während man woanders ist: gleich eine kurze Meldung, die große Schrift beim nächsten Blick auf den Planeten, und nur einmal.</summary>
    async Task PlaytestEnding(Func<string, Task> shot)
    {
        if (Sim.Realm[Layer.Planet] == null) { GD.Print("--     kein Planet in diesem Stand, das Ende bleibt ungeprüft"); return; }
        BoardOpening Opening() => Desk.Part<BoardOpening>();
        async Task Pass()
        {
            var b = Sim.Realm[Layer.Planet]!; Sim.Realm.EndingSeen = false;
            (b.Exam, b.ExamStart, b.ExamDark) = (ExamState.Running, b.Now, 0); await Frames(4); b.Exam = ExamState.Passed; await Frames(4);
        }
        async Task Leave() { Opening().Skip(); Opening().LetGo(); Main.FlyTo((Layer?)null); await Speed(); await Frames(5); }
        await Leave(); await Pass();
        Check("Geschafft, während man in der Fabrik ist: kurze Meldung statt Schrift", !Main.OnMap && !Opening().Busy && FindLabel("Die ganze Welt hat Strom") != null);
        await shot("ende-fabrik");
        Main.Enter(SaveGame.Read(SaveGame.Write(Sim))); await MapsReady(); Maps.SkipLift(); await Frames(5);
        Check("Nach dem Laden bleibt es in der Fabrik ruhig", !Opening().Busy);
        Main.FlyTo(Layer.Planet); await Until(() => Opening().Busy, 20);
        Check("Beim nächsten Blick auf den Planeten kommt die Schrift, auch nach dem Laden", Opening().Busy);
        await Wait(3); await shot("ende-planet");
        await Leave(); Main.FlyTo(Layer.Planet); await Speed(); await Frames(10);
        Check("Und danach nie wieder", Desk.Layer == Layer.Planet && !Opening().Busy);
        Main.OpenOverview(Overview.Page.Money); await Frames(3); await Pass();
        bool hidden = !Opening().Busy;
        Main.OpenOverview(Overview.Page.Money); await Frames(4);
        Check("Liegt gerade ein Fenster über dem Planeten, wartet sie, bis es zu ist", hidden && Opening().Busy);
        await Leave();
    }

    /// <summary>Liegen alle vier Richtungen auf Pfeilen, nennt die Hilfezeile sie nur einmal, in jeder Sprache.</summary>
    async Task CheckArrows(string word)
    {
        foreach (var (act, key) in new[] { (Act.Up, Key.Up), (Act.Left, Key.Left), (Act.Down, Key.Down), (Act.Right, Key.Right) }) Settings.Bind(act, key);
        await Frames(3);
        string line = GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text).FirstOrDefault(t => t.Contains("  |  ")) ?? "";
        Check($"Hilfezeile mit Pfeiltasten: {line.Split("  |  ")[0]}", line.StartsWith(word + " "));
        Settings.ResetKeys(); await Frames(3);
    }
}
