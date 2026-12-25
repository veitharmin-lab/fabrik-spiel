using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Solar: Module, Wechselrichter, Sandspeicher, Spiegel und Sonnenturm.
public partial class DevTools
{
    static readonly EntityKind[] SunWorks = [EntityKind.GlassFurnace, EntityKind.ModuleWorks, EntityKind.MirrorWorks, EntityKind.SiliconFurnace, EntityKind.CrystalPuller];
    static readonly EntityKind[] SunHubs = [EntityKind.Inverter, EntityKind.SandStore];

    /// <summary>Wiese ohne Kohle. Erz muss von Anfang an daliegen, der Boden wird nur einmal gemalt.</summary>
    internal static World SunWorld(string what)
    {
        const int width = 120, height = 76;
        var p = what.Split(','); int[] start = p.Length > 2 ? p[2].Split('x').Select(int.Parse).ToArray() : [44, 18];
        var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (start[0], start[1]) }, [City.Square(width - 14, 26, CityPlans.Roll(1, 1)[0])])
            { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        w.PutOre(ItemType.Quartz, 5, 14, 5); w.PutOre(ItemType.CopperOre, 16, 22, 4);
        return w;
    }
    void LearnSun() { foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Solar, Tech.SunTower, Tech.Crystals }) Sim.Learn(t); }

    /// <summary>
    /// park: Module, Speicher, Turm mit Spiegeln und eine Modulfabrik. alle: jede Fabrik in allen vier Richtungen. turm: ein Turm mit Speichern auf jeder Seite
    /// und Spiegeln rundherum. Hinter einem Komma die Uhrzeit von 0 bis 1, 0.36 ist Mittag, dahinter das Feld, auf dem man steht.
    /// </summary>
    void BuildSolar(string what)
    {
        var p = what.Split(','); double time = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0.36;
        Main.Saving = false; LearnSun();
        Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        foreach (var k in Catalog.Pieces) Sim.GivePieces(k, 2_000);
        if (p[0] == "alle") BuildAllWorks([.. WorksSpec.All.Select(s => s.Kind).Except(SunWorks)], SunHubs);
        else if (p[0] == "turm") BuildTower(50, 36, 4);
        else BuildPark();
        Sim.JumpTo(World.DayTicks + (long)(time * World.DayTicks) / 100 * 100);
        for (int i = 0; i < 300; i++) Sim.Step();
    }

    void Solar(int x, int y, int wide, int tall, EntityKind kind) { for (int j = 0; j < tall; j++) for (int i = 0; i < wide; i++) Sim.TryPlace(kind, x + 3 * i, y + 3 * j, Dir.East); }

    void BuildPark()
    {
        int line = 12;
        Solar(28, 8, 7, 3, EntityKind.Module);
        Sim.TryPlace(EntityKind.Inverter, 49, 8, Dir.East); Sim.TryPlace(EntityKind.Inverter, 49, 14, Dir.East);
        for (int y = 9; y <= 15; y++) Sim.TryPlace(EntityKind.Cable, 52, y, Dir.South);
        Cables(53, Sim.City.X - 1, line);
        for (int y = line; y <= Sim.City.Y + 2; y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.South);
        Solar(60, 4, 4, 2, EntityKind.CrystalModule); Sim.TryPlace(EntityKind.Inverter, 72, 5, Dir.East);
        for (int y = 8; y < line; y++) Sim.TryPlace(EntityKind.Cable, 73, y, Dir.South);
        Sim.TryPlace(EntityKind.SandStore, 56, line + 1, Dir.East); Sim.TryPlace(EntityKind.SandStore, 60, line + 1, Dir.East);
        foreach (var s in Sim.SandStores) s.Stored = s.Capacity / 2;
        // Fabrik: Quarzsand und Kupfer werden Module
        for (int x = 5; x < 11; x += 2) Sim.TryPlace(EntityKind.Miner, x, 15, Dir.North);
        Belts(5, 14, Dir.East, 6); Sim.TryPlace(EntityKind.GlassFurnace, 11, 13, Dir.East); Belts(14, 14, Dir.East, 4);
        Sim.TryPlace(EntityKind.Miner, 16, 22, Dir.North); Belts(16, 16, Dir.East, 2); for (int y = 21; y > 16; y--) Sim.TryPlace(EntityKind.Belt, 16, y, Dir.North);
        Sim.TryPlace(EntityKind.ModuleWorks, 18, 13, Dir.East);
        foreach (var (x, y) in new[] { (9, 11), (15, 11), (12, 18), (15, 21), (23, 12), (30, 7), (38, 7), (46, 7) }) Sim.TryPlace(EntityKind.Pole, x, y, Dir.East);
        Sim.TryPlace(EntityKind.Plant, 86, 9, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity;
        foreach (var m in Sim.Factories) foreach (var part in m.Spec.Inputs) if (part != ItemType.Crystal) m.Stock[(int)part] = m.Spec.RoomFor(part) / 2;
        BuildTower(58, 46, 1);
        for (int y = line + 1; y < 45; y++) Sim.TryPlace(EntityKind.Cable, 66, y, Dir.South);
        Cables(65, 66, 45); Sim.TryPlace(EntityKind.Pole, 57, 45, Dir.East); Sim.TryPlace(EntityKind.Pole, 65, 43, Dir.East);
        Sim.City.SetSteps(30);
        for (int i = 0; i < 600; i++) { Sim.Plants[^1].Coal = Math.Max(Sim.Plants[^1].Coal, 10); Sim.Step(); }
    }

    void BuildTower(int x, int y, int sides)
    {
        Sim.TryPlace(EntityKind.SunTower, x, y, Dir.East);
        foreach (var (sx, sy) in new[] { (x + 4, y), (x, y + 4), (x - 3, y), (x, y - 3) }.Take(sides)) Sim.TryPlace(EntityKind.SandStore, sx, sy, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x - 1, y + 4, Dir.East);
        if (sides > 1) { Sim.TryPlace(EntityKind.Plant, x + 10, y + 14, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity; Cables(x + 13, Sim.City.X - 1, y + 15); for (int cy = Sim.City.Y + 2; cy <= y + 15; cy++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, cy, Dir.South); Sim.TryPlace(EntityKind.Pole, x + 9, y + 13, Dir.East); Sim.TryPlace(EntityKind.Pole, x + 5, y + 8, Dir.East); }
        foreach (var (mx, my) in Sim.AreaSpots(EntityKind.Mirror, x - 21, y - 19, x + 22, y + 18)) Sim.TryPlace(EntityKind.Mirror, mx, my, Dir.East);
        Sim.Step(); int n = 0; foreach (var s in Sim.SandStores) s.Stored = s.Capacity / 5 * (1 + n++ % 4);
    }

    /// <summary>Zieht eine Fläche und lässt die Maustaste unten: Art, von Feld bis Feld, etwa Module,30x20,45x29.</summary>
    async Task DragSolar(string what)
    {
        var p = what.Split(','); int[] From(string s) => s.Split('x').Select(int.Parse).ToArray(); int[] a = From(p[1]), b = From(p[2]);
        GetWindow().MousePassthrough = true; await Frames(3);
        Main.Select(Enum.Parse<Tool>(p[0])); Move(Screen(a[0], a[1])); await Frames(2);
        Mouse(Screen(a[0], a[1]), MouseButton.Left, true); await Frames(1); Move(Screen(b[0], b[1])); await Frames(4);
    }

    async Task PlaytestSolar() { await Frames(1); }
}
