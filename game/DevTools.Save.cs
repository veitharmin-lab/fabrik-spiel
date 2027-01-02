using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Speichern im laufenden Spiel zu ungünstigen Zeiten: auf jeder Ebene, im Flug, in der Prüfung, auf Reisen, beim Schließen und nach einem Fehler beim Rechnen.
// Aufruf: --laden=STAND.json --playtest=speichern. Schreibt in einen eigenen Ordner, der echte Spielstand bleibt unberührt.
// Dass Dateien früherer Formate unberührt liegen bleiben, prüft --playtest=team.
public partial class DevTools
{
    /// <summary>So beginnen alle Dateien dieser Version.</summary>
    static readonly string SaveStem = Path.GetFileNameWithoutExtension(SaveFile.Name);

    /// <summary>Läuft in einem eigenen leeren Ordner, der echte Spielstand bleibt unberührt.</summary>
    static void InOwnFolder(Action<string> test)
    {
        string real = SaveFile.FilePath, dir = Directory.CreateTempSubdirectory("fabrik-test").FullName;
        SaveFile.Unlock(); SaveFile.FilePath = Path.Combine(dir, SaveFile.Name);
        try { test(dir); }
        finally { SaveFile.Unlock(); SaveFile.FilePath = real; Directory.Delete(dir, true); }
    }

    /// <summary>Dateien früherer Formate bleiben liegen: Das Spiel liest, ändert, verschiebt und bietet sie nie an.</summary>
    void PlaytestOldFiles()
    {
        string now = SaveGame.Write(Sim), old = now.Replace($"\"Version\":{SaveGame.Version},", $"\"Version\":{SaveGame.Version - 1},");
        Check("Der Name des Spielstands nennt sein Format und hat keinen Bindestrich", SaveStem == $"spielstand{SaveGame.Version}");
        InOwnFolder(dir =>
        {
            // Auch solche, die sich lesen ließen: Gefragt wird nur nach dem Namen
            foreach (int n in Enumerable.Range(1, SaveGame.Version - 1)) foreach (var (kind, text) in new[] { ("", old), (".alt-20261221-090000", now), (".sicherung-20261220-101500-abcdef12", now), (".defekt-20261219-090000", "{ kaputt") }) File.WriteAllText(Path.Combine(dir, (n == 1 ? "spielstand" : $"spielstand{n}") + kind + ".json"), text);
            string[] theirs = [.. Directory.GetFiles(dir).Order()];
            string Look() => string.Join("\n", theirs.Select(p => File.Exists(p) ? $"{p} {File.GetLastWriteTimeUtc(p).Ticks} {File.ReadAllText(p)}" : $"{p} fehlt"));
            string before = Look();
            var held = theirs.Select(p => new FileStream(p, FileMode.Open, System.IO.FileAccess.Read, FileShare.None)).ToList(); // wer sie lesen wollte, käme nicht heran
            Check("Mit alten Dateien beginnt ein neues Spiel, angeboten werden sie nicht", SaveFile.Open().State == SaveFile.State.None && SaveFile.Backup() == null && SaveFile.LastGames().Length == 0);
            Check("  der Startbildschirm weiß, dass es sie gibt", SaveFile.Outdated);
            Check("Speichern, laden, neu anfangen und zurückholen geht daneben wie immer", SaveFile.Write(Sim) && SaveFile.Open().World is { } w && SaveGame.Write(w) == now && SaveFile.SetAside("alt") && SaveFile.Open().State == SaveFile.State.None
                && SaveFile.LastGames() is [var mine] && SaveFile.BringBack(mine.Path) && File.ReadAllText(SaveFile.FilePath) == now);
            held.ForEach(f => f.Dispose());
            File.WriteAllText(SaveFile.FilePath, old);
            Check("Ein alter Stand unter dem neuen Namen wird gemeldet und bleibt liegen", SaveFile.Open().State == SaveFile.State.Unreadable && File.ReadAllText(SaveFile.FilePath) == old);
            Check("  neu anfangen: Er liegt als defekt daneben", SaveFile.SetAside("defekt") && Directory.GetFiles(dir, SaveStem + ".defekt-*") is [var broken] && File.ReadAllText(broken) == old && SaveFile.Open().State == SaveFile.State.None);
            Check("Hinter --laden= ist er genauso unlesbar", SaveFile.Read(theirs.First(p => p.EndsWith("spielstand2.json"))).State == SaveFile.State.Unreadable);
            Check("Die alten Dateien sind danach noch genau dieselben", Look() == before && theirs.Length == 4 * (SaveGame.Version - 1));
        });
    }

    /// <summary>Zweimal „Neues Spiel“: Der Startbildschirm bietet auch das lange Spiel davor noch an. Und im Fenstertitel steht, dass ein Prüflauf nicht speichert.</summary>
    async Task PlaytestBefore()
    {
        SaveFile.Found[] games = [];
        InOwnFolder(dir =>
        {
            string text = SaveGame.Write(Sim); int[] days = [12, 1, 3, 7];
            for (int i = 0; i < days.Length; i++) File.WriteAllText(Path.Combine(dir, $"{SaveStem}.alt-2026122{i}-120000.json"), text.Replace($"\"Tick\":{Sim.Tick},", $"\"Tick\":{(days[i] - 1L) * World.DayTicks + 9},"));
            File.WriteAllText(Path.Combine(dir, $"{SaveStem}.alt-20261225-120000.json"), "{ kaputt");
            games = SaveFile.LastGames();
        });
        Check("Die letzten drei weggelegten Spiele, das neueste zuerst, Kaputtes zählt nicht", games.Select(g => g.Tick / World.DayTicks + 1).SequenceEqual([7L, 3, 1]));
        var screen = new StartScreen { Chosen = _ => { }, Again = () => { }, Before = games };
        Main.AddChild(screen); await Frames(4);
        var back = screen.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text.StartsWith("Zurück zum alten Spiel vom ")).ToArray();
        Check("Der Startbildschirm bietet sie an, mit Datum und Spieltag", back.Length == 3 && back[0].Text.EndsWith("Spieltag 7") && back[2].Text.EndsWith("Spieltag 1"));
        var room = GetViewport().GetVisibleRect(); var panel = screen.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>().First().GetGlobalRect();
        Check($"  und alles passt ins Bild ({panel.Position.Y:0} bis {panel.End.Y:0} von {room.Size.Y:0})", panel.Position.Y >= 0 && panel.End.Y <= room.End.Y);
        screen.QueueFree(); await Frames(2);
        Check("Im Fenstertitel steht, dass ein Prüflauf nicht speichert", GetWindow().Title.Contains("Es wird nicht gespeichert"));
    }

    /// <summary>Die Fragen, wenn das Rechnen stehen bleibt oder die Datei klemmt: Immer führt ein Weg weiter, und keiner legt aus Versehen etwas beiseite.</summary>
    async Task PlaytestSaveProblems()
    {
        while (Sim.Tick < 5 * 60 * World.TicksPerSecond + 100) Sim.Step(); // sonst kann keine Sicherung alt genug sein
        string real = SaveFile.FilePath, dir = Directory.CreateTempSubdirectory("fabrik-test").FullName;
        SaveFile.Unlock(); SaveFile.FilePath = Path.Combine(dir, SaveFile.Name);
        var restart = Main.Restart; int restarts = 0; Main.Restart = () => restarts++;
        string[] Aside() => Directory.GetFiles(dir, "*.defekt-*");
        async Task<string> Ask(SaveFile.State state, string? press = null, bool mine = true)
        {
            var ask = Main.ShowSaveProblem(state, mine); await Frames(3);
            var buttons = ask.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Visible && b.Text != "").ToArray();
            string all = string.Join(" / ", buttons.Select(b => b.Text).Order());
            if (press != null) { buttons.FirstOrDefault(b => b.Text == press)?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); }
            if (IsInstanceValid(ask)) ask.QueueFree(); await Frames(2);
            return all;
        }
        try
        {
            SaveFile.Open(); SaveFile.Write(Sim); SaveFile.Open(); string saved = File.ReadAllText(SaveFile.FilePath);
            foreach (var state in new[] { SaveFile.State.OtherWindow, SaveFile.State.Busy })
                Check($"{state}: noch einmal versuchen verändert nichts", await Ask(state, "Nochmal versuchen") == "Beenden / Nochmal versuchen" && restarts-- == 1 && Aside().Length == 0 && File.ReadAllText(SaveFile.FilePath) == saved);
            Check("Unlesbar hinter --laden=: weiter ohne ihn, der eigene Stand und seine Sicherung bleiben aus dem Spiel", await Ask(SaveFile.State.Unreadable, "Neues Spiel anfangen", mine: false) == "Beenden / Neues Spiel anfangen" && restarts == 0 && Aside().Length == 0 && File.ReadAllText(SaveFile.FilePath) == saved);
            Check("Erster Stillstand: neu laden", await Ask(SaveFile.State.Broken, "Spielstand neu laden") == "Beenden / Spielstand neu laden" && restarts-- == 1 && Aside().Length == 0 && File.ReadAllText(SaveFile.FilePath) == saved);
            string again = await Ask(SaveFile.State.Broken, "Neues Spiel anfangen");
            Check($"Zweiter Stillstand ohne ältere Sicherung: Es gibt auch ein neues Spiel ({again})", again == "Beenden / Neues Spiel anfangen / Spielstand neu laden" && restarts-- == 1);
            Check("  der Stand liegt als defekt daneben, der Startbildschirm kommt", Aside() is [var aside] && File.ReadAllText(aside) == saved && SaveFile.Open().State == SaveFile.State.None);
            SaveFile.Write(Sim); File.WriteAllText(Path.Combine(dir, $"{SaveStem}.sicherung-20261220-101500-abcdef12.json"), SaveGame.Write(new World(64, 40, 7)));
            Check("Das neue Spiel beginnt dabei wieder beim ersten", await Ask(SaveFile.State.Broken) == "Beenden / Spielstand neu laden");
            Check("Mit älterer Sicherung bleibt es bei ihr und beim letzten Stand", await Ask(SaveFile.State.Broken, "Spielstand neu laden") == "Beenden / Sicherung laden / Spielstand neu laden" && restarts-- == 1 && Aside().Length == 1 && File.Exists(SaveFile.FilePath));
            Main.Saving = true; Main.NewGame(); SaveFile.Write(Sim); // Restart ist hier abgeklemmt, die Welt bleibt also
            Check("Nach „Neues Spiel“ im Menü auch", await Ask(SaveFile.State.Broken) == "Beenden / Spielstand neu laden" && restarts == 1);
        }
        finally { Main.Restart = restart; SaveFile.Unlock(); SaveFile.FilePath = real; Directory.Delete(dir, true); }
    }

    async Task PlaytestSaving()
    {
        string real = SaveFile.FilePath, dir = Directory.CreateTempSubdirectory("fabrik-test").FullName;
        var leave = Main.Leave; int left = 0;
        SaveFile.FilePath = Path.Combine(dir, SaveFile.Name); SaveFile.Open();
        (Main.Saving, Main.Leave) = (true, () => left++);
        Sim.Realm.EndingSeen = true; // sonst käme die Schrift vom Ende dazwischen
        World Saved() => SaveGame.Read(File.ReadAllText(SaveFile.FilePath));
        // Was in der Datei steht, rechnet genau so weiter wie das laufende Spiel
        async Task Keeps(string when)
        {
            bool ok = Main.Save(true); string now = SaveGame.Write(Sim); var copy = Saved(); bool same = SaveGame.Write(copy) == now;
            for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 20_000 && Sim.Tick < copy.Tick + 60 && !Main.Traveling;) await Frames(1);
            while (copy.Tick < Sim.Tick) copy.Step();
            Check($"Gespeichert {when}: lädt gleich und läuft gleich weiter", ok && same && copy.Checksum() == Sim.Checksum() && SaveGame.Write(copy) == SaveGame.Write(Sim));
        }
        try
        {
            await Keeps("in der Fabrik");
            if (Sim.Realm.Top is { } top)
            {
                await MapsReady(); Maps.SkipLift(); await Frames(5);
                Main.FlyTo(top.Spec.Layer); await Frames(6);
                await Keeps("im Flug hinaus"); await Speed(); await Frames(5);
                foreach (var b in Sim.Realm.Boards.Reverse()) { Main.FlyTo(b.Spec.Layer); await Speed(); await Frames(3); await Keeps($"auf der Ebene {b.Spec.Name}"); }
                var kept = (top.Exam, top.ExamStart, top.ExamDark);
                (top.Exam, top.ExamStart, top.ExamDark) = (ExamState.Coming, top.Now + 40, 0);
                await Keeps("kurz bevor die Prüfung beginnt"); Check("  dann läuft sie", top.Exam == ExamState.Running);
                await Keeps("in der Prüfung");
                (top.Exam, top.ExamStart, top.ExamDark) = kept;
                if (Sim.Realm[Layer.Country]!.Places.FirstOrDefault(p => Sim.Regions.CanTravel(p.Index)) is { } goal)
                {
                    var old = Sim; int home = Sim.Regions.Active; Main.Travel(goal.Index); await Frames(3);
                    Check("Gespeichert beim Aufbruch: man ist noch daheim", Main.Traveling && Main.Save() && Saved().Regions.Active == home);
                    Main.Notification((int)NotificationWMCloseRequest);
                    Check("Schließen auf der Reise speichert die alte Region", left == 1 && Saved().Regions.Active == home && Saved().Checksum() == old.Checksum());
                    for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 90_000 && (Main.Traveling || Sim == old);) { OS.DelayMsec(5); await Frames(1); }
                    Check("Nach der Ankunft steht sie schon in der Datei", Sim != old && Saved().Regions.Active == goal.Index && Saved().Regions.IsIdle(home));
                    await Keeps($"in {goal.Name}");
                }
                else GD.Print("--     kein Ort zum Hinreisen in diesem Stand");
            }
            // Ein Fehler mitten im Schritt: Die halb gerechnete Welt darf den guten Stand nicht ersetzen
            Main.Save(); string good = File.ReadAllText(SaveFile.FilePath);
            Sim.Step(); int before = left;
            ((System.Collections.IList)typeof(World).GetField("_order", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Sim)!).Add(null);
            await Wait(0.5); long tick = Sim.Tick; await Wait(0.3);
            Check("Nach einem Fehler beim Rechnen steht alles, und es wird gefragt", Main.Stopped && Sim.Tick == tick && FindLabelWith("so kann es nicht weiterrechnen") != null);
            Check("  gespeichert wird nichts mehr", !Main.Save() && File.ReadAllText(SaveFile.FilePath) == good);
            Main.Notification((int)NotificationWMCloseRequest);
            Check("  und schließen geht", left == before + 1);
        }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
        finally { Main.Saving = false; Main.Leave = leave; SaveFile.Unlock(); SaveFile.FilePath = real; Directory.Delete(dir, true); }
    }

    /// <summary>
    /// Stunden am Stück im Schnelllauf, dabei wechselt der Blick durch alle Ebenen und Fenster, es wird gebaut, abgerissen und gespeichert, und dreimal wird die Welt neu aufgebaut
    /// wie nach einer Reise. Speicher und Knoten dürfen dabei nicht immer weiter wachsen. Aufruf: --laden=STAND.json --playtest=dauer,120[,SCHRITTE JE BILD], Minuten Spielzeit.
    /// </summary>
    async Task PlaytestLong(int minutes, int speed)
    {
        string real = SaveFile.FilePath, dir = Directory.CreateTempSubdirectory("fabrik-test").FullName;
        SaveFile.FilePath = Path.Combine(dir, SaveFile.Name); SaveFile.Open(); Main.Saving = true;
        GetWindow().MousePassthrough = true;
        Engine.MaxFps = 0; await Frames(3);
        long start = Sim.Tick, end = start + minutes * 60L * World.TicksPerSecond; ulong since = Time.GetTicksMsec(), frames = Engine.GetProcessFrames(); int round = 0, saved = 0, built = 0, entered = 0;
        // Gleich nach dem Aufbau fehlen die Fenster, die erst beim ersten Öffnen entstehen, deshalb zwei Reihen
        System.Collections.Generic.List<(double Heap, double Nodes, double Objects, double Orphans)> fresh = [], marks = []; bool rebuilt = true;
        void Mark()
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            double heap = GC.GetTotalMemory(true) / 1e6, nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), objects = Performance.GetMonitor(Performance.Monitor.ObjectCount), orphans = Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
            if (rebuilt) marks.Clear();
            (rebuilt ? fresh : marks).Add((heap, nodes, objects, orphans)); rebuilt = false;
            GD.Print($"       {(Sim.Tick - start) / 1200,4} min, Bild {Engine.GetProcessFrames() - frames,6}: Programm {System.Environment.WorkingSet / 1e6:0} MB, Spiel {heap:0.0} MB, Godot {OS.GetStaticMemoryUsage() / 1e6:0} MB, Bilder {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1e6:0} MB, {objects} Objekte, {nodes} Knoten, {orphans} lose, Stand {SaveGame.Write(Sim).Length / 1024} KB");
        }
        async Task Play(int n) { for (int i = 0; i < n && Sim.Tick < end; i++) { for (int k = 0; k < speed && !Main.Stopped; k++) Sim.Step(); await Frames(1); } }
        async Task Window(Action toggle) { toggle(); await Frames(6); Move(new Vector2(700, 400)); await Frames(4); await Press(Key.Escape); await Frames(3); if (Main.Hud.WindowOpen || Main.Stopped) await Press(Key.Escape); }
        try
        {
            await RegionReady(); if (Sim.Realm.Top != null) { await MapsReady(); Maps.SkipLift(); }
            while (Sim.Tick < end)
            {
                if (round % 12 == 0) { Main.JumpTo(0.7f); await Frames(5); Mark(); }
                int step = round++ % 12;
                if (step == 1) for (int i = 0; i < 6; i++) { Main.ToggleCityView(); await Play(4); }
                if (step == 2) { Main.JumpTo(0); await Play(5); }
                if (step is >= 3 and <= 5 && Sim.Realm[(Layer)(step - 3)] != null) Main.FlyTo((Layer)(step - 3));
                if (step == 6) { Main.JumpTo(0.7f); await Frames(3); await Window(Main.ToggleResearch); await Window(Main.ToggleContracts); }
                if (step == 7) foreach (var page in Enum.GetValues<Overview.Page>()) await Window(() => Main.OpenOverview(page));
                if (step == 8) { await Window(Main.ToggleCatalog); await Press(Key.U); await Play(3); await Press(Key.U); }
                if (step == 9) for (int i = 0; i < 200; i++) { int x = Sim.StartX + i % 20 - 10, y = Sim.StartY + i / 20 - 5; if (Sim.TryPlace(EntityKind.Belt, x, y, Dir.East)) { built++; await Play(1); Sim.Remove(x, y); } }
                if (step == 10 && Main.Save()) saved++;
                if (step == 11 && entered < 2 && Sim.Tick - start > (end - start) * (entered + 1) / 8) { entered++; rebuilt = true; Main.Enter(SaveGame.Read(File.ReadAllText(SaveFile.FilePath))); await RegionReady(); if (Sim.Realm.Top != null) { await MapsReady(); Maps.SkipLift(); } }
                await Play(40);
            }
            Main.JumpTo(0.7f); await Frames(5); Mark();
            GD.Print($"       {minutes} Minuten Spielzeit in {(Time.GetTicksMsec() - since) / 1000} s, {round} Runden, {saved} mal gespeichert, {built} mal gebaut, {entered} mal neu aufgebaut");
            foreach (var (what, row) in new[] { ("Welt neu aufbauen", fresh), ("Umlauf um Umlauf", marks) })
            {
                if (row.Count < 2) { Check($"{what}: zu kurz zum Vergleichen, ab 120 Minuten reicht es", false); continue; }
                var (first, last) = (row[0], row[^1]);
                Check($"{what}, {row.Count} mal gemessen: Knoten und Objekte wachsen nicht ({first.Nodes} zu {last.Nodes}, {first.Objects} zu {last.Objects}, lose {first.Orphans} zu {last.Orphans})", last.Nodes < first.Nodes * 1.1 + 50 && last.Objects < first.Objects * 1.1 + 500 && last.Orphans <= first.Orphans + 20);
                Check($"{what}: der Speicher des Spiels auch nicht ({first.Heap:0} zu {last.Heap:0} MB)", last.Heap < first.Heap * 1.3 + 20);
            }
        }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
        finally { Main.Saving = false; SaveFile.Unlock(); SaveFile.FilePath = real; Directory.Delete(dir, true); }
    }
}
