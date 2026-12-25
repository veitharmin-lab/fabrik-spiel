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
}
