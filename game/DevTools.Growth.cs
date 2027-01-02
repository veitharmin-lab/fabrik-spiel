using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüflauf für alles, was man einer Stadt beim Wachsen ansieht: --karte=3,wiese --playtest=wachstum, mit Bildern --playtest=wachstum,ORDNER
public partial class DevTools
{
    /// <summary>An jeden Anschluss dieser Stadt ein Kraftwerk mit Kohle ohne Ende, höchstens so viele.</summary>
    void PowerTown(City c, int most, EntityKind kind)
    {
        int size = World.SizeOf(kind), stood = 0;
        foreach (var s in c.Layout.Sockets)
        {
            int x = c.X + s.X, y = c.Y + s.Y; if (stood == most) return;
            var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
            int before = Sim.Plants.Count; Sim.TryPlace(kind, px, py, s.Dir.Opposite()); stood += Sim.Plants.Count - before;
        }
    }

    async Task PlaytestGrowth(string? to)
    {
        GetWindow().Size = new Vector2I(1600, 900); GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        void Stand(City c) { (Sim.Player.X, Sim.Player.Y) = (c.X + c.Layout.Width / 2, c.Y + c.Layout.Height / 2); (Sim.Player.PrevX, Sim.Player.PrevY) = (Sim.Player.X, Sim.Player.Y); }
        Sim.Money = 1_000_000_000; Sim.Wet = false; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        var c = Sim.Cities[0]; Main.View.TimeOfDay = 0.3f;

        // Das Spiel steht, und zwischen zwei Bildern laufen hier immer gleich viele Takte: So sieht auch ein langsamer Rechner jeden Schritt
        Main.Do(Act.Pause);
        async Task Play(int ticks) { for (int i = 0; i < ticks; i++) { Refuel(Sim); Sim.Step(); } await Frames(1); }
        async Task<(int Steps, int Last, int Glowing, bool Back)> LightUp(string? picture)
        {
            int steps = 0, last = 0, glowing = 0; bool back = false;
            for (int i = 0; i < 300 && (last == 0 || last < Lit()); i++)
            {
                await Play(2); var (glow, lit) = Main.View.SeenIn(c); back |= lit < last; if (lit > last) steps++; last = lit; glowing = Math.Max(glowing, glow);
                if (picture != null && lit == Lit() / 2 && glow > 0) await Picture(picture);
            }
            return (steps, last, glowing, back);
        }
        int Lit() => Enumerable.Range(0, c.LotCount).Count(i => c.LitFloors(i) > 0);

        // Der erste Strom: Die Häuser gehen von der Mitte nach außen nacheinander an
        c.SetSteps(8); Stand(c); Main.JumpTo(0.9f); await Frames(10); for (int i = 0; i < 25; i++) await Play(2);
        Check("Ohne Strom ist jedes Haus dunkel, und nichts leuchtet auf", Main.View.SeenIn(c) == (0, 0));
        PowerTown(c, 1, EntityKind.Plant); var (steps, last, glowing, back) = await LightUp("erster-strom"); int houses = Lit();
        Check($"Kommt der erste Strom, gehen {houses} Häuser nacheinander an ({steps} Schritte) und leuchten dabei auf ({glowing})", houses > 2 && steps > houses / 2 && !back && last == houses && glowing > 0);
        for (int i = 0; i < 30; i++) await Play(2);
        Check("Danach leuchtet es ruhig", Main.View.SeenIn(c) == (0, houses));

        // Kurz weg ist kein neuer Anfang
        foreach (var p in Sim.Plants) (p.Endless, p.Coal, p.Fire) = (false, 0, 0);
        for (int i = 0; i < 40 && c.SuppliedKw > 0; i++) { Sim.Step(); await Frames(1); }
        bool dark = c.SuppliedKw == 0; for (int i = 0; i < 40 && !c.FullyLit; i++) await Play(1);
        Check("Nach einem kurzen Ausfall sind gleich alle wieder an", dark && Main.View.SeenIn(c).Lit == houses);

        // Ein fertiges Stockwerk
        int before = c.Steps, most = 0, cranes = 0;
        for (int i = 0; i < 400 && c.Steps == before; i++) { for (int t = 0; t < 20 && c.Steps == before; t++) { Refuel(Sim); Sim.Step(); } await Frames(1); cranes = Math.Max(cranes, Main.View.Cranes); }
        for (int i = 0; i < 4; i++) { await Play(1); most = Math.Max(most, Main.View.SeenIn(c).Glowing); }
        await Picture("fertig"); Main.View.TimeOfDay = 0.95f; await Picture("fertig-nachts"); Main.View.TimeOfDay = 0.3f; for (int i = 0; i < 30; i++) await Play(2);
        Check($"Ist ein Stockwerk fertig, leuchtet sein Haus kurz auf ({most}), und ein Kran stand daneben ({cranes})", c.Steps > before && most == 1 && cranes > 0 && Main.View.SeenIn(c).Glowing == 0);

        // Geladen: Was schon da ist, fällt nicht auf
        var played = Sim; Main.Enter(SaveGame.Read(SaveGame.Write(Sim))); await Frames(3); c = Sim.Cities[0]; Main.View.TimeOfDay = 0.3f;
        Main.JumpTo(1.1f); await Play(1); await Play(1); var now = Main.View.SeenIn(c);
        Check($"Nach dem Laden leuchten alle Häuser gleich, keins auffällig ({now})", now.Glowing == 0 && now.Lit == Lit() && now.Lit > 0);

        // Ein Spielstand kurz vor dem ersten Strom, wie die Vorlage „Erster Anschluss“ im Testlabor: Da geht es auch gleich nach dem Laden nacheinander
        var early = SaveGame.Read(SaveGame.Write(played)); foreach (var p in early.Plants.ToList()) early.Remove(p.X, p.Y);
        early.Cities[0].Revenue = 0; Main.Enter(SaveGame.Read(SaveGame.Write(early))); c = Sim.Cities[0]; Main.View.TimeOfDay = 0.3f; PowerTown(c, 2, EntityKind.Plant);
        (steps, last, _, _) = await LightUp(null);
        Check($"Kurz vor dem ersten Strom geladen, gehen sie auch nacheinander an ({last} Häuser, {steps} Schritte)", last > 2 && steps > last / 2);
        Main.Enter(SaveGame.Read(SaveGame.Write(played))); c = Sim.Cities[0]; Main.View.TimeOfDay = 0.3f; await Frames(3);
        if (Main.Paused) Main.Do(Act.Pause);
        _refuel = true;

        // Von weit oben: ein Kran je Baustelle, auch in mehreren Städten, und keiner, wo nichts wächst
        PowerTown(c, 4, EntityKind.Plant); foreach (var other in Sim.Cities.Skip(1).Where(o => o.Type.Id != "kurort").Take(2)) { other.SetSteps(other.MaxSteps / 3); PowerTown(other, 6, EntityKind.Plant2); }
        await RegionReady(); await Wait(1);
        foreach (var (name, zoom) in new[] { ("ganz", 0f), ("halb", 0.16f) })
        {
            Main.JumpTo(zoom); await Frames(5); await Wait(0.9); int sites = Sim.Cities.Sum(o => o.ActiveSites), shown = Main.Region!.Cranes.Count;
            Check($"In der Regionsansicht ({name}) steht ein Kran je Baustelle: {shown} von {sites} in {Sim.Cities.Count(o => o.ActiveSites > 0)} Städten", sites > 5 && Sim.Cities.Count(o => o.ActiveSites > 0) > 1 && shown == sites);
            await Picture($"region-{name}");
        }
        // Zusehen ändert am Spiel nichts
        var twin = SaveGame.Read(SaveGame.Write(Sim)); foreach (var p in twin.Plants) p.Endless = true; long from = Sim.Tick; _refuel = false;
        Main.JumpTo(0.1f); await Wait(0.6); Main.JumpTo(1f); await Wait(0.6); Main.Do(Act.Pause); await Frames(3);
        while (twin.Tick < Sim.Tick) twin.Step();
        Check($"Nach {Sim.Tick - from} Takten mit Bild steht das Spiel genau wie ohne", Sim.Tick - from > 20 && twin.Checksum() == Sim.Checksum());
        Main.Do(Act.Pause);
        foreach (var p in Sim.Plants) (p.Endless, p.Coal, p.Fire) = (false, 0, 0);
        Main.JumpTo(0); await Until(() => Sim.Cities.All(o => o.ActiveSites == 0), 5); await Wait(0.9);
        Check($"Ohne Strom steht dort kein Kran ({Main.Region!.Cranes.Count})", Main.Region.Cranes.Count == 0 && Sim.Cities.All(o => o.ActiveSites == 0));
    }
}
