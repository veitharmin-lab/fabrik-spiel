using System;
using System.Globalization;
using Fabrik.Sim;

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

    /// <summary>
    /// --wasser=alle: jede Maschine in allen vier Richtungen, darunter Kraftwerke mit Anschlüssen. werk: Ufer, lange Leitung, Druckstation und zwei Kraftwerke.
    /// Hinter einem Komma die Uhrzeit von 0 bis 1.
    /// </summary>
    void BuildWater(string what)
    {
        var p = what.Split(','); double time = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0.36;
        Main.Saving = false;
        while (Sim.LevelOf(Upgrade.CableCapacity) < 6 && Sim.TryBuy(Upgrade.CableCapacity)) { }
        Clear(12, 0, Sim.City.X - 1, 50);
        if (p[0] == "alle") BuildAllWater(); else BuildWaterWorks();
        Sim.City.SetSteps(Sim.City.MaxSteps);
        Sim.JumpTo(World.DayTicks + (long)(time * World.DayTicks) / 100 * 100);
        for (int i = 0; i < 2400; i++) { foreach (var q in Sim.Plants) q.Coal = Math.Max(q.Coal, 12); Sim.Step(); }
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
    }
}
