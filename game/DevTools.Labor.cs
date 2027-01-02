using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Fabrik.Testlabor;
using Godot;

namespace Fabrik;

// Das Testlabor am Bildschirm: Auswahl, eigene Ordner, Anhalten, Ergebnis, Weiterspielen. Aufruf: --playtest=labor, mit ,ORDNER auch Bilder, mit --labor-ordner= für ein fertiges Programm.
// Schreibt in einen eigenen Ordner. Ob jede Vorlage spielbar ist, prüft "tests labor".
public partial class DevTools
{
    async Task PlaytestLab(string? pictures)
    {
        string real = SaveFile.FilePath, root = Testlab.Root, dir = Directory.CreateTempSubdirectory("fabrik-labor").FullName;
        var restart = Main.Restart; int restarts = 0;
        Main.Restart = () => restarts++; Testlab.Root = dir;
        async Task Picture(string name) { if (pictures != null && DisplayServer.GetName() != "headless") { await Frames(4); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(pictures, name + ".png")); } }
        try
        {
            Testlab.Catalog = LabCatalog.Load(Testlab.FindFolder());
            Check($"Katalog gefunden ({Testlab.FindFolder()})", Testlab.Catalog?.Entries.Count >= 24);
            TestlabScreen Open() { var s = new TestlabScreen { Again = () => { }, Play = () => restarts++ }; Main.AddChild(s); return s; }
            var screen = Open(); await Frames(4);
            var room = GetViewport().GetVisibleRect();
            Rect2 Panel(Node of) => of.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>().First().GetGlobalRect();
            Check($"Die Auswahl passt ins Bild ({Panel(screen)} in {room.Size})", room.Encloses(Panel(screen)));
            Check("Jede Vorlage steht zur Wahl", Testlab.Catalog!.Entries.All(e => screen.FindChild(e.Id, true, false) is Button b && b.Text == e.Titel.ToString()));
            await Picture("auswahl");
            await Click(Mid((Button)screen.FindChild("frei", true, false)));
            Check("Ein Klick wählt die Vorlage", screen.Chosen?.Id == "frei");
            await Click(Mid((Button)screen.FindChild("Start", true, false)));
            var game = Testlab.Current;
            Check("Der Start legt eine eigene Partie an", restarts == 1 && game != null && game.Folder.StartsWith(dir) && SaveFile.FilePath.StartsWith(game.Folder) && File.Exists(SaveFile.FilePath));
            screen.QueueFree(); await Frames(2);

            // So ginge es nach dem Neustart der Szene weiter
            var open = SaveFile.Open();
            Check("  sie öffnet wie ein gewöhnlicher Spielstand", open.State == SaveFile.State.Loaded && open.World!.Money == 1000);
            Main.Enter(open.World!); Main.Saving = true; await RegionReady();
            long start = game!.StartTick;
            Main.StopAt = TestlabNote.StopAt(game!);
            var note = new TestlabNote { Main = Main }; Main.AddChild(note); await Frames(4);
            var corner = Main.Hud.CornerRect;
            Check($"Der Zettel verdeckt weder Kasse noch Knöpfe ({Panel(note)})", room.Encloses(Panel(note)) && !Main.HudPanels.Any(r => r.Intersects(Panel(note))));
            await Picture("partie");
            await PlaytestNoteBesideWindows(note, () => Panel(note), Picture);
            while (Sim.Tick < Main.StopAt - 5) Sim.Step();
            for (int i = 0; i < 300 && Testlab.Current!.Result == null; i++) await Frames(1);
            var result = Testlab.Current!.Result;
            var alone = SaveGame.Read(File.ReadAllText(Testlab.Catalog.PathOf(Testlab.Catalog.Find("frei")!))); for (int i = 0; i < 60 * World.TicksPerSecond; i++) alone.Step(); // dieselbe Minute ohne Bildschirm
            Check("Nach einer Minute Spielzeit hält die Partie an", Sim.Tick == start + 60 * World.TicksPerSecond && Main.Stopped);
            Check($"  mit dem Ergebnis ohne Vertrag ({result})", result is { Seconds: 60, Contracts: 0, Fines: 0 } && result.Money == alone.Money);
            await Picture("ergebnis");
            await Click(Mid(note.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == T("Weiterspielen"))));
            await Frames(20);
            Check("  und läuft nach einem Klick weiter", Sim.Tick > start + 60 * World.TicksPerSecond && !Main.Stopped);
            Main.NewGame();
            Check("Zurück zum Testlabor: gespeichert, die Partie bleibt liegen", restarts == 2 && Testlab.Current == null && Testlab.Saved() is [{ Template: "frei" } left] && left.Result?.Money == alone.Money && SaveGame.Read(File.ReadAllText(Path.Combine(left.Folder, SaveFile.Name))).Tick >= start + 60 * World.TicksPerSecond);
            note.QueueFree(); await Frames(2);
            screen = Open(); await Frames(4);
            Check("  und die Auswahl nennt sie mit ihrem Ergebnis", screen.Chosen?.Id == "frei" && screen.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == T($"Zuletzt: {alone.Money:N0} $ nach {60} Sekunden")) && screen.FindChildren("*", "Button", true, false).OfType<Button>().Any(b => b.Text.EndsWith(" · " + Testlab.Catalog!.Find("frei")!.Titel)));
            await Picture("danach");
            screen.QueueFree(); await Frames(2);
        }
        finally { Main.Restart = restart; Main.Saving = false; Main.StopAt = long.MaxValue; Testlab.Close(); Testlab.Root = root; SaveFile.FilePath = real; Directory.Delete(dir, true); }
    }

    /// <summary>Was die Testfrage verlangt, darf der Zettel nicht verdecken: Werte eines Gebäudes, Katalog, Upgrades, Lexikon, die Vorschau über den Landkarten.</summary>
    async Task PlaytestNoteBesideWindows(TestlabNote note, Func<Rect2> panel, Func<string, Task> picture)
    {
        var old = GetWindow().Size; int scale = Settings.UiScale; var bad = new List<string>(); int seen = 0, away = 0; bool paused = Main.Paused; if (!paused) Main.Do(Act.Pause);
        async Task Look(string what)
        {
            await Frames(8); seen++; if (!note.Visible) { away++; return; }
            var mine = panel(); var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size / note.Scale);
            if (!screen.Encloses(mine) || Main.PanelsHere.Any(r => r.Grow(-1).Intersects(mine))) bad.Add(what);
        }
        foreach (var (size, percent) in new[] { (new Vector2I(1600, 900), 100), (new Vector2I(1280, 720), 125) })
        {
            GetWindow().Size = size; Settings.SetUiScale(percent); await Frames(8); string at = $"{size.X}x{size.Y} {percent} %";
            await Look($"Fabrik {at}"); Main.Hud.ShowDetail(Sim.Cities[0]); await Look($"Stadt {at}"); if (percent == 100) await picture("zettel-neben-stadt"); Main.Hud.ShowDetail(null);
            foreach (var key in new[] { Key.B, Key.U, Key.T }) { await Press(key); await Look($"{key} {at}"); await Press(Key.Escape); await Frames(4); }
        }
        GetWindow().Size = old; Settings.SetUiScale(scale); await Frames(8); if (!paused) Main.Do(Act.Pause);
        Check($"Der Zettel verdeckt auch kein offenes Fenster ({seen} Ansichten, {away} Mal weg{string.Concat(bad.Select(b => "; " + b))})", bad.Count == 0 && away < seen / 2);
    }
}
