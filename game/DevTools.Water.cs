using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Bilder für Wasser: Pumpen, Druckstation, blaue Rohre und die Anschlüsse an den Kraftwerken.
public partial class DevTools
{
    /// <summary>Wiese mit einem See links oben, wie es die Tests auch nehmen, und einer Stadt rechts.</summary>
    internal static World WaterWorld()
    {
        const int width = 128, height = 72;
        var plan = CityPlans.Roll(1, 1)[0] with { GoalKw = 120_000 };
        var map = new MapData(width, height, 1, Biomes.Meadow) { Start = (40, 30) };
        for (int y = 0; y < 46; y++) for (int x = 0; x < 9 + (y * 7 % 5 == 0 ? 1 : 0); x++) map.Cells[y * width + x] = Terrain.Water;
        for (int y = 52; y < 58; y++) for (int x = 20; x < 46; x++) map.Cells[y * width + x] = Terrain.Water;
        return new World(width, height, 1, map, [City.Square(width - 16, 20, plan)]) { Money = 5_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true, Wet = true };
    }

    static World Dried(World w) { w.Wet = false; return w; }

    /// <summary>
    /// --wasser=alle: jede Maschine in allen vier Richtungen, darunter Kraftwerke mit Anschlüssen. werk: Ufer, lange Leitung, Druckstation und zwei Kraftwerke.
    /// Hinter einem Komma die Uhrzeit von 0 bis 1.
    /// </summary>
    void BuildWater(string what)
    {
        var p = what.Split(','); double time = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0.36;
        Main.Saving = false;
        while (Sim.LevelOf(Upgrade.CableCapacity) < 6 && Sim.TryBuy(Upgrade.CableCapacity)) { }
        Sim.Learn(Tech.Waterworks); Sim.Learn(Tech.Purification);
        Clear(12, 0, Sim.City.X - 1, 50);
        if (p[0] == "alle") BuildAllWater(); else BuildWaterWorks();
        Sim.City.SetSteps(Sim.City.MaxSteps);
        Sim.JumpTo(World.DayTicks + (long)(time * World.DayTicks) / 100 * 100);
        for (int i = 0; i < 2400; i++) { foreach (var q in Sim.Plants) q.Coal = Math.Max(q.Coal, 12); Sim.Step(); }
    }

    /// <summary>Mit Maus und Tasten: ein Kraftwerk ohne Wasser, dann Grundwasserpumpe, Uferpumpe, Rohr, Druckstation, Wasseraufbereitung und Kraftwerk 3, und was dabei am Zeiger und im Fenster steht.</summary>
    async Task PlaytestWater()
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        async Task Group(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact(name).GetGlobalRect().GetCenter()); await Frames(3); }
        async Task Take(string group, string name) { await Group(group); await Reveal(name); await Click(CardAt(name)); await Frames(3); }
        async Task Stand(double x, double y) { (Sim.Player.X, Sim.Player.Y) = (x, y); (Sim.Player.PrevX, Sim.Player.PrevY) = (x, y); await Frames(4); }
        async Task Run(int ticks) { for (int i = 0; i < ticks; i++) { foreach (var q in Sim.Plants) q.Coal = Math.Max(q.Coal, 12); Sim.Step(); if (i % 100 == 99) await Frames(1); } await Frames(2); }

        var w = Main.Sim = Dried(WaterWorld()); await Frames(3);
        await Group("Rohstoffe"); Check("Ohne Wasserregel steht im Baumenü nichts davon", FindLabel("Grundwasserpumpe") == null && FindLabel("Uferpumpe") == null);
        await Press(Key.Escape);
        w = Main.Sim = WaterWorld(); await Stand(16.5, 14.5); // See links bis Spalte 8
        await Group("Rohstoffe"); Check("Mit Wasserregel steht die Grundwasserpumpe da, die erste ist umsonst", FindLabel("Grundwasserpumpe") != null && w.StateOf(EntityKind.WellPump) == BuildState.Free && w.CostOf(EntityKind.WellPump) == 0);
        Check("Uferpumpe und Druckstation warten auf die Forschung", w.StateOf(EntityKind.ShorePump) != BuildState.Free && w.StateOf(EntityKind.Booster) != BuildState.Free);
        await Press(Key.Escape);

        // Kraftwerk ohne Wasser
        await Take("Kraftwerke", "Kraftwerk 1"); Move(Screen(20, 11)); await Frames(3);
        Check("Beim Platzieren steht da, wie viel Wasser es braucht", FindLabelWith("5 kg/s Wasser") != null);
        await Click(Screen(20, 11)); await Until(() => w.Plants.Count == 1, 3); await Press(Key.Q); await Frames(2);
        var plant = w.Plants[0]; await Run(80);
        Check("Ohne Wasser liefert es nichts", plant.NeedsWater && w.MaxKwOf(plant) == 0);
        await Look(plant, "kein Kabel"); // das fehlt auch noch und steht zuerst

        // Grundwasserpumpe direkt davor
        var port = plant.Ports.First(q => q.Side == Dir.South);
        await Take("Rohstoffe", "Grundwasserpumpe"); Check("Grundwasserpumpe liegt in der Hand", Main.Tool == Tool.WellPump);
        Move(Screen(4, 12)); await Frames(3); Check("Im See passt sie nicht", !w.Fits(EntityKind.WellPump, Main.Spot.X, Main.Spot.Y));
        Move(Screen(20, 18)); await Frames(3); Check("Ohne Mast in der Nähe steht da, dass sie nur ein Viertel schafft", FindLabelWith("ohne Strommast nur ein Viertel") != null);
        await Stand(19.5, 15.5); bool joined = false; // nah genug zum Bauen
        for (int turn = 0; turn < 4 && !joined; turn++) // drehen, bis der Auslass an das Kraftwerk passt
        {
            var fits = (from y in Enumerable.Range(port.Y, 3) from x in Enumerable.Range(port.X - 1, 2) where w.Fits(EntityKind.WellPump, x, y) && OilRules.PortsAt(EntityKind.WellPump, x, y, Main.BuildDir).Any(q => q.X + q.Side.Dx() == port.X && q.Y + q.Side.Dy() == port.Y && q.Side == Dir.North) select (x, y)).ToList();
            if (fits.Count == 0) { await Press(Key.R); await Frames(2); continue; }
            Move(Screen(fits[0].x, fits[0].y)); await Frames(3);
            foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) { Move(Screen(fits[0].x + dx, fits[0].y + dy)); await Frames(2); if (Main.Spot.X == fits[0].x && Main.Spot.Y == fits[0].y) { await Click(Screen(fits[0].x + dx, fits[0].y + dy)); break; } }
            await Until(() => w.WaterPumps.Count == 1, 3); joined = w.WaterPumps.Count == 1 && w.WaterPumps[0].Ports[0].Net == port.Net;
        }
        Check("Die Pumpe schließt ohne Rohr direkt an das Kraftwerk an", joined);
        await Press(Key.Q); await Run(200);
        Check($"Ohne Strom für die Pumpe schafft das Kraftwerk ein Viertel der Wassermenge: {w.MaxKwOf(plant)} kW", w.MaxKwOf(plant) is > 4_000 and < 6_000);
        await Look(w.WaterPumps[0]);

        // Uferpumpe, Rohr, Druckstation
        w.Learn(Tech.Waterworks); await Frames(3);
        await Take("Rohstoffe", "Uferpumpe"); Move(Screen(14, 20)); await Frames(3);
        Check("An Land sagt die Uferpumpe, wo sie hingehört", FindLabel("muss am Ufer stehen, halb im Wasser") != null);
        while (Main.BuildDir != Dir.East) { await Press(Key.R); await Frames(2); }
        var shore = (from y in Enumerable.Range(16, 8) from x in Enumerable.Range(6, 5) where w.Fits(EntityKind.ShorePump, x, y) select (x, y)).First();
        await Stand(shore.x + 4.5, shore.y + 3.5);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) { Move(Screen(shore.x + dx, shore.y + dy)); await Frames(2); if (Main.Spot.X == shore.x && Main.Spot.Y == shore.y) { await Click(Screen(shore.x + dx, shore.y + dy)); break; } }
        await Until(() => w.WaterPumps.Count == 2, 3); await Press(Key.Q); var pump = w.WaterPumps[^1];
        Check("Am Ufer steht sie", pump.Kind == EntityKind.ShorePump); await Look(pump, "kein Rohr am Auslass");
        var from = pump.Ports[0]; await Take("Verbindungen", "Rohr"); int px = from.X + from.Side.Dx(), py = from.Y + from.Side.Dy();
        await Stand(px + 3.5, py + 2.5); await LayPipes((px, py), (px + 6, py)); await Press(Key.Q); await Run(40);
        Check("Im gezogenen Rohr ist Wasser", w.PipeAt(px + 6, py)?.Main.Net is { Fluid: Fluid.Water, Grams: > 0 } net && net == from.Net);
        await Stand(px + 6.5, py + 2.5); await Take("Verbindungen", "Druckstation"); while (Main.BuildDir != Dir.East) { await Press(Key.R); await Frames(2); }
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) { Move(Screen(px + 7 + dx, py - 1 + dy)); await Frames(2); if (Main.Spot.X == px + 7 && Main.Spot.Y == py - 1) { await Click(Screen(px + 7 + dx, py - 1 + dy)); break; } }
        await Until(() => w.Boosters.Count == 1, 3); await Press(Key.Q); await Frames(3);
        Check("Die Druckstation sitzt in der Leitung", w.Boosters.Count == 1 && w.Boosters[0].In.Net == from.Net); await Look(w.Boosters[0], "kein Rohr am Auslass");

        // Wasseraufbereitung und Kraftwerk 3
        async Task Drop(int x, int y, int size) { foreach (var (dx, dy) in from dy in Enumerable.Range(0, size) from dx in Enumerable.Range(0, size) select (dx, dy)) { Move(Screen(x + dx, y + dy)); await Frames(2); if (Main.Spot.X == x && Main.Spot.Y == y) { await Click(Screen(x + dx, y + dy)); return; } } }
        async Task Face(Dir d) { for (int i = 0; i < 4 && Main.BuildDir != d; i++) { await Press(Key.R); await Frames(2); } }
        await Group("Kraftwerke"); Check($"Kraftwerk 3 steht schon da und wartet auf die Forschung: {w.StateOf(EntityKind.Plant3)}, {w.StateOf(EntityKind.Purifier)}", FindLabel("Kraftwerk 3") != null && w.StateOf(EntityKind.Plant3) == BuildState.Locked && w.StateOf(EntityKind.Purifier) != BuildState.Free);
        await Press(Key.Escape); w.Learn(Tech.Purification); await Frames(3);
        int cx = px + 9; await Stand(cx + 1.5, py + 3.5); await Take("Verbindungen", "Wasseraufbereitung"); await Face(Dir.East); await Drop(cx, py - 1, 3);
        await Until(() => w.Boosters.Count == 2, 3); await Press(Key.Q); await Frames(3); var cleaner = w.Boosters[^1];
        Check("Die Wasseraufbereitung sitzt hinter der Druckstation", cleaner.Cleans && cleaner.In.Net == w.Boosters[0].Out.Net); await Look(cleaner, "kein Rohr am Auslass");
        await Take("Kraftwerke", "Kraftwerk 3"); await Face(Dir.East); Move(Screen(cx + 6, py + 2)); await Frames(3);
        Check("Beim Platzieren steht da, dass es aufbereitetes Wasser braucht", FindLabelWith("20 kg/s aufbereitetes Wasser") != null);
        await Stand(cx + 2.5, py + 3.5); await Drop(cx + 3, py + 1, 4); await Until(() => w.Plants.Count == 2, 3); await Press(Key.Q); await Frames(3);
        await Run(WaterRules.Hold); // erst dann ist das Wasser neu eingeteilt
        var third = w.Plants[^1]; Check("Kraftwerk 3 steht und hat noch kein Wasser", third.Kind == EntityKind.Plant3 && w.MaxKwOf(third) == 0 && w.WaterLackOf(third) == WaterLack.NoPurifier);
        await Take("Verbindungen", "Rohr"); await LayPipes((cx + 3, py), (cx + 5, py)); await Press(Key.Q); await Run(200);
        Check($"Dahinter fließt aufbereitetes Wasser, und Kraftwerk 3 kann laufen: {w.MaxKwOf(third)} kW", w.PipeAt(cx + 4, py)?.Main.Net is { Fluid: Fluid.Pure, Grams: > 0 } && w.MaxKwOf(third) > 0); await Look(third, "kein Kabel"); await Look(cleaner);
        var south = third.Ports.First(q => q.Side == Dir.South); await Take("Rohstoffe", "Grundwasserpumpe"); string? no = null; // gewöhnliches Wasser an seinen anderen Anschluss
        for (int turn = 0; turn < 4 && no == null; turn++)
        {
            foreach (var (x, y) in from y in Enumerable.Range(south.Y + 1, 2) from x in Enumerable.Range(south.X - 1, 2) where OilRules.PortsAt(EntityKind.WellPump, x, y, Main.BuildDir).Any(q => q.X == south.X && q.Y == south.Y + 1 && q.Side == Dir.North) select (x, y))
                foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) { Move(Screen(x + dx, y + dy)); await Frames(2); if (Main.Spot.X == x && Main.Spot.Y == y && w.Clash(EntityKind.WellPump, x, y, Main.BuildDir) is { } mixed) no = Main.View.ClashText(x, y, mixed); }
            if (no == null) { await Press(Key.R); await Frames(2); }
        }
        Check($"Eine Pumpe direkt an Kraftwerk 3 geht nicht, und es steht da, warum: {no}", no == T("Kraftwerk 3 braucht aufbereitetes Wasser")); await Press(Key.Q);
        await Run(200); string save = SaveGame.Write(w);
        Check("Speichern und Laden behält alles", SaveGame.Read(save).Checksum() == w.Checksum());
    }

    /// <summary>Nach --wasser=werk. --wasser-plan=hand: Ufer mit Pumpe am Zeiger, kraftwerk: Druckstation und zwei Kraftwerke am Zeiger, liste: alle Baupläne im Baumenü.</summary>
    async Task WaterPlans(string what)
    {
        int w = Sim.Width; void Save(int x0, int y0, int x1, int y1) => Sim.Do(CommandType.SaveBlueprint, y0 * w + x0, y1 * w + x1);
        Save(7, 9, 20, 14); Save(70, 9, 88, 28);
        await Frames(3);
        if (what != "liste") { Main.TakeBlueprint(Sim.Blueprints[what == "hand" ? ^2 : ^1]); Move(new Vector2(800, 380)); await Frames(3); return; }
        Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); Move(new Vector2(700, 60)); await Frames(5);
    }

    void BuildAllWater()
    {
        for (Dir d = 0; d <= Dir.North; d++)
        {
            int i = (int)d;
            Put(EntityKind.WellPump, 16 + 6 * i, 8, d); Put(EntityKind.Booster, 16 + 6 * i, 14, d);
            foreach (int y in new[] { 8, 14 }) if (Sim.At(16 + 6 * i, y) is IPiped e) foreach (var q in e.Ports) { int x = q.X + q.Side.Dx(), v = q.Y + q.Side.Dy(); Pipes((x, v), (x + q.Side.Dx(), v + q.Side.Dy())); }
            Put(EntityKind.Plant, 44 + 9 * i, 8, d); Put(EntityKind.Plant2, 44 + 9 * i, 18, d);
            foreach (int y in new[] { 8, 18 }) if (Sim.At(44 + 9 * i, y) is Plant e) { var q = e.Ports[0]; int x = q.X + q.Side.Dx(), v = q.Y + q.Side.Dy(); Pipes((x, v), (x + q.Side.Dx(), v + q.Side.Dy())); }
        }
        Put(EntityKind.ShorePump, 8, 8, Dir.East); Put(EntityKind.ShorePump, 8, 14, Dir.East); Pipes((10, 9), (12, 9)); Pipes((10, 15), (12, 15));
        Put(EntityKind.ShorePump, 24, 51, Dir.North); Put(EntityKind.ShorePump, 30, 57, Dir.South); Put(EntityKind.ShorePump, 45, 54, Dir.East); Put(EntityKind.ShorePump, 19, 54, Dir.West);
        for (Dir d = 0; d <= Dir.North; d++) // Kraftwerk 3 und die Aufbereitung, jede mit einem Stück Rohr an jedem Anschluss
            foreach (var (kind, y) in new[] { (EntityKind.Plant3, 30), (EntityKind.Purifier, 41) })
            {
                Put(kind, 44 + 9 * (int)d, y, d);
                if (Sim.At(44 + 9 * (int)d, y) is IPiped e) foreach (var q in e.Ports) { int x = q.X + q.Side.Dx(), v = q.Y + q.Side.Dy(); Pipes((x, v), (x + q.Side.Dx(), v + q.Side.Dy())); }
            }
        // Jede Rohrform, und Brücken über und unter einer grauen Leitung
        Put(EntityKind.WellPump, 16, 24, Dir.East); Pipes((18, 25), (26, 25)); Pipes((22, 22), (22, 29)); Pipes((26, 25), (26, 28), (30, 28)); Put(EntityKind.Tank, 31, 28); Pipes((20, 31), (30, 31)); Pipes((24, 33), (24, 29)); Pipes((28, 28), (28, 33));
    }

    void BuildWaterWorks()
    {
        Put(EntityKind.ShorePump, 8, 10, Dir.East); Put(EntityKind.Pole, 10, 12); Pipes((10, 11), (70, 11));
        Put(EntityKind.Booster, 71, 10, Dir.East); Pipes((73, 11), (84, 11)); Pipes((84, 11), (84, 17)); Put(EntityKind.Plant, 83, 18, Dir.East); Put(EntityKind.Plant, 83, 21, Dir.East); Pipes((84, 24), (84, 27)); Put(EntityKind.Plant2, 82, 28, Dir.East);
        for (int y = 19; y <= 29; y++) Sim.TryPlace(EntityKind.Cable, 86, y, Dir.South);
        Wire(87, 23, Sim.City.X - 1, 23);
        for (int x = 14; x <= 80; x += 6) Put(EntityKind.Pole, x, 13); Put(EntityKind.Pole, 81, 17);
        // Ein Abzweig geht durch die Aufbereitung zu Kraftwerk 3
        Pipes((60, 11), (60, 30)); Put(EntityKind.Purifier, 59, 31, Dir.South); Pipes((60, 34), (60, 36)); Put(EntityKind.Plant3, 58, 37, Dir.East); foreach (int y in new[] { 21, 29, 35 }) Put(EntityKind.Pole, 57, y);
        Wire(62, 38, 88, 38); Wire(88, 38, 88, 23);
    }
}
