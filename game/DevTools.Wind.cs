using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Wind, Erze, Fabriken und Batterien.
public partial class DevTools
{
    void Clear(int x0, int y0, int x1, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) while (Sim.Remove(x, y)) { } }
    void Belts(int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) Sim.TryPlace(EntityKind.Belt, x + d.Dx() * i, y + d.Dy() * i, d); }
    void Cables(int x0, int x1, int y) { for (int x = x0; x <= x1; x++) Sim.TryPlace(EntityKind.Cable, x, y, Dir.East); }

    /// <summary>
    /// kette: Eisen, Kohle und Kupfer werden zu Windrädern, vier davon stehen am Kabel zur Stadt.
    /// alle: jede Fabrik in allen vier Richtungen, mit Teilen und Fertigem, darunter Windräder und Batterien mit Kabeln auf jeder Seite.
    /// </summary>
    void BuildWind(string what)
    {
        Sim.Money = 1_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace }) Sim.Learn(t);
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery }) Sim.GivePieces(k, 20);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) Sim.CountBuilt(EntityKind.Turbine);
        if (what == "alle") BuildAllWorks(); else BuildChain();
    }

    void BuildAllWorks()
    {
        int x0 = 3, y0 = 3, row = 0;
        Clear(0, 0, 50, 39);
        foreach (var spec in WorksSpec.All.Where(s => Atlas.Works.ContainsKey(s.Kind)))
        {
            foreach (Dir d in Enum.GetValues<Dir>())
            {
                int x = x0 + (row % 2) * 26 + (int)d * 6, y = y0 + row / 2 * 7;
                if (!Sim.TryPlace(spec.Kind, x, y, d)) { GD.PrintErr($"{spec.Kind} {d} passt nicht auf {x}, {y}"); continue; }
                Sim.TryPlace(EntityKind.Pole, x + spec.Size, y + (d == Dir.East ? 0 : 1), d);
                var (dx, dy) = (d.Dx(), d.Dy());
                if (spec.HasChute) { var (ox, oy) = World.OutputCell(x, y, spec.Size, d); Belts(ox, oy, d, 1); }
                for (int i = 0; i < spec.Size; i++) // Bänder in die Rückseite
                {
                    var (cx, cy) = d switch { Dir.East => (x - 1, y + i), Dir.West => (x + spec.Size, y + i), Dir.South => (x + i, y - 1), _ => (x + i, y + spec.Size) };
                    if (i != 1) Sim.TryPlace(EntityKind.Belt, cx, cy, d);
                }
            }
            row++;
        }
        int ty = y0 + (row + 1) / 2 * 7 + 3, tx = x0 + 2;
        foreach (var k in Atlas.Hubs.Keys)
        {
            int size = World.SizeOf(k);
            Sim.TryPlace(k, tx, ty, Dir.East);
            for (int i = 0; i < size; i++) { Sim.TryPlace(EntityKind.Cable, tx + size, ty + i, Dir.East); Sim.TryPlace(EntityKind.Cable, tx - 1, ty + i, Dir.East); Sim.TryPlace(EntityKind.Cable, tx + i, ty - 1, Dir.East); Sim.TryPlace(EntityKind.Cable, tx + i, ty + size, Dir.East); }
            Sim.TryPlace(k, tx + 9, ty, Dir.East); // eins ohne Kabel
            tx += 18;
        }
        Sim.TryPlace(EntityKind.Plant, 45, 34, Dir.East);
        for (int i = 0; i < 500; i++)
        {
            foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity;
            foreach (var m in Sim.Factories)
            {
                m.Power = 100;
                if (m.Dir != Dir.North) foreach (var part in m.Spec.Inputs) m.Stock[(int)part] = Math.Max(m.Stock[(int)part], m.Spec.RoomFor(part) / (m.Dir == Dir.West ? 3 : 1));
                if (!m.Spec.HasChute) m.Yard[^1] = (int)m.Dir;
            }
            foreach (var b in Sim.Batteries) b.Stored = BatteryRules.Capacity * 2 / 3;
            Sim.Step();
        }
    }

    void BuildChain()
    {
        int x0 = 6, y0 = 6, by = y0 + 2;
        Clear(0, 0, Sim.City.X - 2, 34);
        for (int y = 0; y < 35; y++) for (int x = 0; x < Sim.City.X - 1; x++) if (Sim.HasCoal(x, y)) Sim.PutOre(ItemType.None, x, y, 1);
        Sim.PutOre(ItemType.IronOre, x0, y0, 5); Sim.PutOre(ItemType.CopperOre, x0 + 8, y0 - 2, 4); Sim.PutCoal(x0 + 1, by + 4, 4);
        Sim.TryPlace(EntityKind.Miner, x0, y0, Dir.South); Sim.TryPlace(EntityKind.Miner, x0 + 2, y0, Dir.South); Sim.TryPlace(EntityKind.Miner, x0, y0 + 3, Dir.North);
        Belts(x0, by, Dir.East, 6);
        Sim.TryPlace(EntityKind.Miner, x0 + 3, by + 4, Dir.East);
        Belts(x0 + 5, by + 5, Dir.North, 3); Belts(x0 + 5, by + 2, Dir.East, 1);
        Sim.TryPlace(EntityKind.Furnace, x0 + 6, by, Dir.East);
        Belts(x0 + 9, by + 2, Dir.East, 4);
        Sim.TryPlace(EntityKind.Miner, x0 + 8, y0 - 1, Dir.South); Sim.TryPlace(EntityKind.Miner, x0 + 10, y0 - 1, Dir.South);
        Belts(x0 + 8, y0 + 1, Dir.East, 5);
        Sim.TryPlace(EntityKind.Hall, x0 + 13, by - 1, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x0 + 3, y0 + 4, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 10, by + 1, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 12, y0 - 1, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x0 + 14, by + 4, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 14, by + 8, Dir.East); // der letzte steht am Kabel
        // Ein Kraftwerk für den Anfang, dann vier Windräder in einer Kette bis zur Stadt
        int line = by + 9;
        Sim.TryPlace(EntityKind.Plant, x0 + 10, line - 1, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity;
        Cables(x0 + 13, Sim.City.X - 1, line);
        for (int y = Math.Min(line, Sim.City.Y + 2); y <= Math.Max(line, Sim.City.Y + 2); y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.South);
        foreach (var (tx, ty) in new[] { (x0 + 16, line + 1), (x0 + 26, line + 1), (x0 + 30, line - 9), (x0 + 38, line - 9) }) Sim.TryPlace(EntityKind.Turbine, tx, ty, Dir.East);
        for (int y = line - 7; y < line; y++) Sim.TryPlace(EntityKind.Cable, x0 + 30, y, Dir.South);
        Cables(x0 + 32, x0 + 37, line - 8);
        if (Atlas.Hubs.ContainsKey(EntityKind.Battery)) Sim.TryPlace(EntityKind.Battery, x0 + 20, line + 1, Dir.East);
        Sim.City.SetSteps(30);
        for (int i = 0; i < 4000; i++) { if (i < 3000) Sim.Plants[^1].Coal = Math.Max(Sim.Plants[^1].Coal, 10); Sim.Step(); }
    }
}
