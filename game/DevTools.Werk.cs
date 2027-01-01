using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Bilder für Mine, Band, Kraftwerk, Kabel und Stadt im neuen Stil: jede Richtung, jede Stufe, jede Versorgungslage.
public partial class DevTools
{
    /// <summary>Wiese mit viel Kohle und einer Stadt rechts.</summary>
    internal static World WorkWorld()
    {
        const int width = 96, height = 60;
        var plan = CityPlans.Roll(1, 1)[0] with { GoalKw = 180_000 };
        var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (24, 18) }, [City.Square(width - 20, 14, plan)])
            { Money = 500_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        for (int i = 0; i < 4; i++) w.PutCoal(5 + 10 * i, 5, 4);
        return w;
    }

    /// <summary>
    /// Oben vier Minen in allen Richtungen (ihre Bänder laufen voll), darunter vier Kraftwerke in allen Richtungen am gemeinsamen Kabel zur Stadt,
    /// unten Kurven, Splitter und Brücke, über die Kabel laufen. Jeder Aufruf darf an einer anderen Stufe stehen, siehe --stufen.
    /// </summary>
    void BuildWorks()
    {
        Main.Saving = false; Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        for (int i = 0; i < 4; i++)
        {
            var d = (Dir)i; int x = 6 + 10 * i;
            Put(EntityKind.Miner, x, 6, d);
            var (ox, oy) = World.OutputCell(x, 6, 2, d);
            Belts(ox, oy, d, 3);
            Put(EntityKind.Plant, x, 18, d);
            var (cx, cy) = (x + 1 + d.Dx() * 2, 19 + d.Dy() * 2);
            Belts(x + 1 - d.Dx() * 4, 19 - d.Dy() * 4, d, 3);
            // Jede Leitung sucht sich den Weg nach unten zur Sammelleitung
            int down = d == Dir.West ? cx - 1 : d == Dir.North ? cx + 3 : cx + (d == Dir.East ? 1 : 0);
            Wire(cx, cy, down, cy); Wire(down, cy, down, 26);
        }
        foreach (var m in Sim.Miners) m.OwnPower = true;
        Wire(4, 26, Sim.City.X - 1, 26);
        Wire(Sim.City.X - 1, 26, Sim.City.X - 1, Sim.City.Y + 2);
        Lay(6, 23,
            "  v    >>>>v      ",
            "  v    ^   v  v   ",
            ">>>>>E>^   >>>+>> ",
            "  v  v        v   ",
            "  v  >>>>>>v  v   ",
            "  v        v  v   ");
        foreach (var p in Sim.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; }
        Main.View.TimeOfDay = 0.3f;
        var open = Sim.Belts.Where(b => !Sim.Hands(b.X, b.Y, b.Dir) && !Sim.Hands(b.X, b.Y, b.Dir.Next()) && !Sim.Hands(b.X, b.Y, b.Dir.Next().Opposite())).ToList();
        for (int i = 0; i < 400; i++)
        {
            if (Sim.Tick % 14 == 0) foreach (var b in open) b.TryInsert(Sim, b.Dir.Dy() == 0 || b.Y < 23 ? ItemType.Coal : ItemType.IronOre, b.Dir.Opposite(), 0, 0); // Zuläufe der Kraftwerke nur mit Kohle
            Sim.Step();
        }
    }

    /// <summary>Verbesserungen setzen, Level 0 bis 8 für Mine, Band, Kraftwerk, Kabel. Zeigt, wie jede Stufe aussieht.</summary>
    void SetStages(string levels)
    {
        long money = Sim.Money; Sim.Money = long.MaxValue / 4;
        var all = new[] { Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.PlantPower, Upgrade.CableCapacity };
        var to = levels.Split(',').Select(int.Parse).ToArray();
        for (int i = 0; i < to.Length; i++) while (Sim.LevelOf(all[i]) < to[i] && Sim.TryBuy(all[i])) { }
        Sim.Money = money;
    }

    /// <summary>Stadt im Verhältnis zu dem, was die Kraftwerke liefern können: mangel, genau, etwas (kleine Reserve) oder viel.</summary>
    void SetSupply(string what)
    {
        var c = Sim.City;
        void Set(int steps, int ticks) { c.SetSteps(Math.Clamp(steps, 1, c.MaxSteps)); for (int i = 0; i < ticks; i++) { Refuel(Sim); Sim.Step(); } }
        int step = c.GoalKw / c.MaxSteps, full = Sim.Plants.Sum(p => Sim.MaxKwOf(p.Kind)) / step, most = Math.Min(full, c.MaxSteps) + 1;
        do Set(--most, 300); while (!c.FullyLit && most > 1); // so viel kommt nach dem Kabelverlust wirklich an
        Set(what switch { "mangel" => most * 3 / 2 + 1, "genau" => most, "etwas" => most - 2, _ => most / 3 }, 20 * World.TicksPerSecond);
        GD.Print($"Lage {what}: Bedarf {c.DemandKw} kW, Kraftwerke {full * step} kW, hell {c.FullyLit}, Reserve {c.ReserveKw}, Baustellen {c.ActiveSites}, {c.Limit}");
    }
}
