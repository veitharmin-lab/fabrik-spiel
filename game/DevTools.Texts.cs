using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// --texte[=ORDNER]: öffnet in der geladenen Welt jedes Fenster und jede Detailansicht einmal, schreibt alle Texte auf und meldet, was abgeschnitten ist.
// Zusammen mit --sprache=en, zum Beispiel --laden=stand.json. Mit Ordner entsteht von jedem Fenster auch ein Bild.
public partial class DevTools
{
    async Task ReadTexts(string? folder)
    {
        GetWindow().MousePassthrough = true;
        var seen = new HashSet<string>();
        await Frames(5);
        if (Main.Region != null) await RegionReady();
        var all = (from y in Enumerable.Range(0, Sim.Height) from x in Enumerable.Range(0, Sim.Width) from e in new Entity?[] { Sim.At(x, y), Sim.CableAt(x, y), Sim.PipeAt(x, y) } where e != null select e!).Distinct().ToList();

        async Task Say(string what)
        {
            await Frames(3);
            var texts = new List<string>();
            foreach (var c in GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree()))
            {
                string text = c switch { Button b => b.Text, Label l => l.Text, LineEdit e => e.Text == "" ? e.PlaceholderText : e.Text, _ => "" };
                if (text == "") continue;
                if (seen.Add(text)) texts.Add(text.Replace("\n", " / "));
                bool cut = c is Label { AutowrapMode: TextServer.AutowrapMode.Off } l2 && l2.Size.X + 2 < Wide(l2, text) || c is Button b2 && b2.Size.X + 2 < Wide(b2, text) + (b2.Alignment == HorizontalAlignment.Center ? 4 : 0);
                var r = c.GetGlobalRect();
                if (cut) Check($"{what}: passt nicht hinein: {text}", false);
                else if (r.Position.X < -1 || r.End.X > GetViewport().GetVisibleRect().Size.X + 1) Check($"{what}: ragt hinaus: {text}", false);
            }
            GD.Print($"# {what} [{string.Join(", ", Main.Hud.OpenWindows)}]: {string.Join(" | ", texts)}");
            if (folder == null) return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{what.Replace(' ', '-').ToLowerInvariant()}.png");
        }
        static float Wide(Control c, string text) => text.Split('\n').Max(s => c.GetThemeFont("font").GetStringSize(s, HorizontalAlignment.Left, -1, c.GetThemeFontSize("font_size")).X);

        await Say("Anfang");
        foreach (var kind in all.Select(e => e.Kind).Distinct().Order())
            foreach (var e in all.Where(e => e.Kind == kind).DistinctBy(e => (Main.Hud.TipFor(e).Problem, e is City c ? c.Type.Id : e is Works or Miner ? Main.Hud.TipFor(e).First.Split(' ')[^1] : "")).Take(12).ToList())
            {
                var tip = Main.Hud.TipFor(e);
                string pairs = tip.Pairs == null ? "" : string.Join(", ", tip.Pairs.Select(p => $"{p.word} {p.value}"));
                if (seen.Add($"{tip}")) GD.Print($"~ {kind}: {tip.First} | {tip.Rest} | {tip.Problem} | {tip.Right} | {pairs}");
                if (e is Belt) continue;
                Main.Hud.ShowDetail(e);
                await Say($"Klick {kind}");
            }
        Main.Hud.ShowDetail(null);
        foreach (var item in Catalog.Items) GD.Print($"~ Leiste {item.Kind}: {Main.Hud.SlotTip(item.Kind).Replace("\n", " / ")}");
        Main.ToggleCatalog(); await Frames(3);
        var letters = new Label { ThemeTypeVariation = "" }; Main.Hud.FindChildren("*", "GridContainer", true, false)[0].AddChild(letters);
        foreach (var item in Catalog.Items) // auch die Karten weiter unten und die, die noch verborgen sind
            if (Catalog.Facts(Sim, item.Kind) is { Count: > 0 } facts && facts.Max(f => Wide(letters, f.word)) + 4 + facts.Max(f => Wide(letters, f.value)) - 258 is > 8 and var over) // 14 Punkte Rand, ein paar davon dürfen es sein
                Check($"Katalog, {item.Name}: {over:0} Punkte zu breit: {string.Join(", ", facts.Select(f => $"{f.word} | {f.value}"))}", false);
        letters.QueueFree();
        foreach (var g in Enumerable.Range(0, Catalog.Groups.Count))
            if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == Catalog.Groups[g]) is { } tab) { await Click(tab.GetGlobalRect().GetCenter()); await Say($"Katalog {g}"); }
        Main.ToggleCatalog();
        await Press(Key.U); await Say("Upgrades"); await Press(Key.U);
        foreach (var page in Enum.GetValues<Overview.Page>()) { Main.OpenOverview(page); await Say($"Übersicht {page}"); }
        Main.ToggleContracts(); await Say("Verträge");
        Main.ToggleContracts();
        if (Sim.LabsFree) { Main.ToggleResearch(); await Say("Forschung"); Main.ToggleResearch(); }
        if (Main.Region != null) { Main.Hud.OpenRegions(); await Say("Regionen"); for (int i = 0; i < 9 && Main.Hud.OpenWindows.Any(); i++) await Press(Key.Escape); }
        foreach (var a in Lexicon.All) { Main.Hud.ReadAbout(a.Id); if (Main.Hud.ReadingOf == a.Id) await Say($"Lexikon {a.Id}"); }
        for (int i = 0; i < 9 && Main.Hud.OpenWindows.Any(); i++) await Press(Key.Escape);
        Main.Hud.OpenMenu(); await Say("Menü"); await Press(Key.Escape);
        if (Main.Region != null) { Main.JumpTo(0); await Frames(20); await Say("Region"); }
    }

    // --sprachwechsel: wechselt auf dem Startbildschirm (mit --startbild) oder in den Einstellungen auf Englisch und zurück. Die Welt darf davon nichts merken.
    async Task SwitchLanguage()
    {
        GetWindow().MousePassthrough = true;
        await Frames(5);
        async Task To(string name, string title)
        {
            var button = GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == name); // heißt in beiden Sprachen so
            await Click(button.GetGlobalRect().GetCenter()); await Frames(8);
            Check($"{name}: alles steht in der neuen Sprache", Labels().Contains(title));
            if (DisplayServer.GetName() != "headless") await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); // ohne Bild wird nie gezeichnet
        }
        List<string> Labels() => [.. GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree()).Select(c => c switch { Button b => b.Text, Label l => l.Text, _ => "" }).Where(t => t.Length > 2)];
        if (GetTree().Root.FindChildren("*", "LineEdit", true, false).Count > 0 && Main.Hud == null)
        {
            var first = Labels();
            await To("English", "New game");
            Check("Startbildschirm: kein deutscher Text bleibt stehen", !Labels().Intersect(first).Any(IsSentence));
            await To("Deutsch", "Neues Spiel");
            Check("Startbildschirm: zurück auf Deutsch ist alles wie vorher", Labels().Except(["English"]).SequenceEqual(first.Except(["English"])));
            return;
        }
        if (Main.Region != null) await RegionReady();
        var world = Sim; int things = Sim.Plants.Count + Sim.Cities.Count; long money = Sim.Money;
        Main.Hud.OpenMenu(); await Frames(3);
        var before = Labels();
        await To("English", "Settings");
        Check("Dieselbe Welt läuft weiter", ReferenceEquals(world, Sim) && things == Sim.Plants.Count + Sim.Cities.Count && Sim.Money >= money);
        Check("Kein deutscher Satz bleibt stehen", !Labels().Intersect(before).Any(IsSentence));
        if (Main.BoardUi is { } board) Check("Auch die Leiste der Landkarten, die gerade nicht zu sehen ist", board.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Storage"));
        await CheckArrows("Arrow keys");
        foreach (var t in Labels().Intersect(before).Distinct()) GD.Print($"~ gleich in beiden Sprachen: {t}");
        await Press(Key.Escape); await Frames(3);
        if (Main.Region != null) { await RegionReady(); Main.JumpTo(0); await Frames(20); foreach (var c in Sim.Cities.Take(3)) GD.Print($"~ {c.Name}"); Main.JumpTo(1); await Frames(5); }
        Main.Hud.OpenMenu(); await Frames(3);
        await To("Deutsch", "Einstellungen");
        Check("Zurück auf Deutsch ist alles wie vorher", !Labels().Except(before).Any(t => !t.Any(char.IsDigit)));
        await CheckArrows("Pfeiltasten");
        await Press(Key.Escape); await Frames(3);
        Check("Das Menü ist zu und das Spiel läuft", await Runs(world));
    }
    static bool IsSentence(string t) => t.Contains(' ') && t[0] != '[' && t.Count(char.IsLetter) > 4; // „1600 x 900“ und „[U] Upgrades“ heißen überall so
    async Task<bool> Runs(World w) { long tick = w.Tick; await Frames(30); return w.Tick > tick; }
}
