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
public partial class DevTools
{
    async Task PlaytestSaving()
    {
        string real = SaveFile.FilePath, dir = Directory.CreateTempSubdirectory("fabrik-test").FullName;
        var leave = Main.Leave; int left = 0;
        SaveFile.FilePath = Path.Combine(dir, "spielstand.json"); SaveFile.Open();
        (Main.Saving, Main.Leave) = (true, () => left++);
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
        SaveFile.FilePath = Path.Combine(dir, "spielstand.json"); SaveFile.Open(); Main.Saving = true;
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
