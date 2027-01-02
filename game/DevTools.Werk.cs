using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
            Belts(ox, oy, d, 1); Belts(ox + 2 * d.Dx(), oy + 2 * d.Dy(), d, 1);
            if (i == 0) Put(EntityKind.Crossing, ox + 1, oy); else Belts(ox + d.Dx(), oy + d.Dy(), d, 1);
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
        Wire(20, 26, 20, 23); // auch über die Brücke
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
            if (Sim.Tick % 14 == 0) foreach (var b in open) b.TryInsert(Sim, b.Dir.Dy() == 0 || b.Y < 23 || b.X > 30 ? ItemType.Coal : ItemType.IronOre, b.Dir.Opposite(), 0, 0); // Zuläufe der Kraftwerke nur mit Kohle
            Sim.Step();
        }
    }

    /// <summary>Verbesserungen setzen für Mine, Band, Kraftwerk 1, Kabel, Kraftwerk 2 (ohne Angabe wie Kraftwerk 1). Minen, Bänder und Kabel 0 bis 8, Kraftwerke 0 bis 5. Zeigt, wie jede Stufe aussieht.</summary>
    void SetStages(string levels)
    {
        long money = Sim.Money; Sim.Money = long.MaxValue / 4;
        var all = new[] { Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.Plant1, Upgrade.CableCapacity, Upgrade.Plant2 };
        var to = levels.Split(',').Select(int.Parse).ToList(); if (to.Count == 4) to.Add(to[2]);
        for (int i = 0; i < to.Count; i++) while (Sim.LevelOf(all[i]) < to[i] && Sim.TryBuy(all[i])) { }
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

    /// <summary>Prüft die Kette Mine, Band, Kraftwerk, Kabel, Stadt: gleiche Grundfläche bei jeder Stufe, Stau, Stromlage der Stadt, und dass Zeichnen am Spiel nichts ändert.</summary>
    async Task PlaytestWorks(string? to)
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        void Stand(int x, int y) { (Sim.Player.X, Sim.Player.Y) = (x, y); (Sim.Player.PrevX, Sim.Player.PrevY) = (x, y); }

        // Grundfläche und Anschlüsse bleiben, wo sie sind, egal wie weit etwas ausgebaut ist
        static float Foot(Sprite s) => s.Offset.Y + s.Source.Size.Y * Atlas.Scale;
        for (int d = 0; d < 4; d++)
        {
            var mines = Atlas.Mine.Body.Select(s => s[d]).ToList(); var plants = Atlas.Plant.Body.Select(s => s[d]).ToList();
            Check($"Mine nach {(Dir)d}: sechs Stufen, dieselbe Vorderkante", mines.Count == 6 && mines.Distinct().Count() == 6 && mines.All(m => Mathf.Abs(Foot(m) - Foot(mines[0])) < 0.1f));
            foreach (var big in new[] { EntityKind.Plant2, EntityKind.Plant3 })
            {
            var seconds = Atlas.DustPlant.Of(big).Body.Select(s => s[d]).ToList();
            var now = seconds[Looks.Plant(Sim, big)]; bool whole = new PlanArt([new BlueprintPart(big, 0, 0, (Dir)d)]).Bounds(Sim).Encloses(new Rect2(now.Offset, now.Source.Size * Atlas.Scale));
            Check($"{Catalog.Of(big).Name} nach {(Dir)d}: sechs Stufen, dieselbe Vorderkante, als Bauplan ganz im Bild", whole && seconds.Count == 6 && seconds.Distinct().Count() == 6 && seconds.All(m => Mathf.Abs(Foot(m) - Foot(seconds[0])) < 0.1f));
            }
            Check($"Kraftwerk nach {(Dir)d}: sechs Stufen, dieselbe Vorderkante", plants.Count == 6 && plants.Distinct().Count() == 6 && plants.All(m => Mathf.Abs(Foot(m) - Foot(plants[0])) < 0.1f));
        }
        var levels = Enumerable.Range(0, World.MaxUpgradeLevel + 1).ToList();
        BuildWorks(); // immer dieselbe Welt: Die Anzeige merkt sich die Stadt, mit der sie angefangen hat
        var seen = new List<(int Mine, int Belt, int Plant, int Cable)>();
        foreach (int l in levels) { SetStages($"{l},{l},{l},{l}"); seen.Add((Looks.Mine(Sim), Looks.Belt(Sim), Looks.Plant(Sim), Looks.Cable(Sim))); }
        Check($"Jede Verbesserung macht das Aussehen nie schlechter, am Ende steht die letzte Stufe: {string.Join(" ", seen)}",
            seen[0] == (0, 0, 0, 0) && seen[^1] == (5, 2, 5, 2) && seen.Zip(seen.Skip(1)).All(p => p.Second.Mine >= p.First.Mine && p.Second.Belt >= p.First.Belt && p.Second.Plant >= p.First.Plant && p.Second.Cable >= p.First.Cable));

        // Stau: Die Bänder der Minen laufen voll und stehen, frei laufende Bänder laufen weiter
        BuildWorks();
        for (int i = 0; i < 1_500; i++) Sim.Step();
        Stand(22, 10); Main.JumpTo(0.55f); await Frames(10); await Wait(0.8); // alle vier Minen im Bild, nur gezeichnete Bänder laufen aus
        var full = Sim.Belts.Concat(Sim.Crossings.Select(c => c.Over)).Where(b => b.Y < 11 && b.Count == Belt.Capacity).ToList(); var free = Sim.Belts.Where(b => b.Count == 0).ToList();
        var stood = full.Select(b => Main.View.FrameOf(b)).ToList(); var ran = new HashSet<int>();
        for (int i = 0; i < 12; i++) { await Wait(0.07); if (free.Count > 0) ran.Add(Main.View.FrameOf(free[0])); }
        Check($"Gestaute Bänder stehen ({full.Count}, auch auf der Brücke), leere laufen weiter ({ran.Count} Bilder)", full.Count == 12 && full.Select(b => Main.View.FrameOf(b)).SequenceEqual(stood) && stood.Distinct().Count() == 1 && ran.Count > 2);
        Check("Die Minen daran stehen mit voller Rutsche", Sim.Miners.All(m => m is { Working: false, Output: Miner.OutputCapacity }));
        await Picture("stau"); Main.JumpTo(1);

        // Stadt je nach Stromlage
        var cranes = new Dictionary<string, int>(); var lit = new Dictionary<string, bool>();
        foreach (var what in new[] { "mangel", "genau", "etwas", "viel" })
        {
            SetSupply(what); _refuel = true;
            Stand(Sim.City.X - 3, Sim.City.Y + 8); await Frames(6); await Wait(1.6);
            (cranes[what], lit[what]) = (Main.View.Cranes, Sim.City.FullyLit);
            await Picture($"stadt-{what}");
        }
        Check($"Zu wenig Strom: dunkle Fenster, kein Kran ({cranes["mangel"]})", !lit["mangel"] && cranes["mangel"] == 0);
        Check($"Gerade genug: alles hell, kein Kran ({cranes["genau"]})", lit["genau"] && cranes["genau"] == 0);
        Check($"Mit Reserve kommen Kräne, mit mehr Reserve mehr ({cranes["etwas"]}, {cranes["viel"]})", lit["etwas"] && cranes["etwas"] > 0 && cranes["viel"] > cranes["etwas"]);
        Sim.City.SetSteps(Sim.City.MaxSteps); await Wait(1.6);
        Check($"Fertige Stadt: kein Kran ({Main.View.Cranes})", Main.View.Cranes == 0);
        _refuel = false; foreach (var p in Sim.Plants) p.Endless = false; // ab jetzt zählt nur, was im Bunker liegt, wie beim Zwilling

        // Zeichnen, Zoomen und die Tageszeit ändern am Spiel nichts: Ein Zwilling ohne Bild kommt beim selben Takt genau so an
        Sim.City.SetSteps(3); SetStages("3,3,3,3"); Stand(22, 14); await Frames(3);
        var twin = SaveGame.Read(SaveGame.Write(Sim)); long from = Sim.Tick;
        foreach (float zoom in new[] { 0.45f, 2.2f, 0.7f }) { Main.JumpTo(zoom); foreach (float time in new[] { 0.3f, 0.75f, 0f }) { Main.View.TimeOfDay = time; await Wait(0.5); } }
        Main.View.TimeOfDay = null; Main.Do(Act.Pause); await Frames(3);
        while (twin.Tick < Sim.Tick) twin.Step();
        Check($"Nach {Sim.Tick - from} Takten mit Bild steht das Spiel genau wie ohne", Sim.Tick - from > 40 && SaveGame.Write(twin) == SaveGame.Write(Sim));
        Main.Do(Act.Pause);
    }
}
