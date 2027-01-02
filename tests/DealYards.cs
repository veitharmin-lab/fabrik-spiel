using Fabrik.Sim;
using static WindTests;

/// <summary>Kleine Anlagen für die Vertragstests: Bänder mit Minen, Splitter, Kraftwerke, dazu Städte, deren Größe festgehalten wird.</summary>
static class DealYards
{
    internal static void Line(World w, int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) Put<Belt>(w, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d); }
    /// <summary>Minen mit je 4 MW über und unter einem Band nach Osten.</summary>
    internal static void Mines(World w, int x, int y, int mines)
    {
        for (int i = 0; i < mines; i++)
        {
            int mx = x + i / 2 * 2, my = i % 2 == 0 ? y - 2 : y + 1;
            w.PutCoal(mx, my, 2); Put<Miner>(w, EntityKind.Miner, mx, my, i % 2 == 0 ? Dir.South : Dir.North).OwnPower = true;
        }
    }
    /// <summary>Ein Band mit Minen, an seinem Ende ein Kraftwerk mit vollem Bunker. Sein Kabel geht bis Spalte 149.</summary>
    internal static void Row(World w, int y, int mines, int cable = 149) { Line(w, 10, y, Dir.East, 40); Mines(w, 10, y, mines); Plant(w, 50, y - 1); Wire(w, 54, y, cable, y); }
    internal static Plant Plant(World w, int x, int y, EntityKind k = EntityKind.Plant2) { var p = Put<Plant>(w, k, x, y); p.Coal = p.Spec.Capacity; return p; }
    internal static City Town(int x, int y, int goal) => City.Square(x, y, CityPlans.Of(0, 1) with { GoalKw = goal });
    /// <summary>Eine Karte ohne Hindernisse mit schnellen Bändern und dicken Kabeln.</summary>
    internal static World Land(params City[] cities)
    {
        var w = new World(200, 130, 1, new MapData(200, 130, 1, Biomes.Meadow) { Start = (4, 124) }, [.. cities]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace, Tech.Solar);
        for (int i = 0; i < 8; i++) w.TryBuy(Upgrade.CableCapacity); for (int i = 0; i < 6; i++) w.TryBuy(Upgrade.BeltSpeed);
        return w;
    }
    internal static void Solar(World w, int x, int y) { for (int q = 0; q < 9; q++) if (q != 4) Put<SunModule>(w, EntityKind.Module, x + 3 * (q % 3), y + 3 * (q / 3)); Put<Inverter>(w, EntityKind.Inverter, x + 3, y + 3); }

    /// <summary>Ein Stammband mit Minen, dahinter ein Splitter auf zwei Kraftwerke. Am Ast des ersten liegen noch einmal Minen.</summary>
    internal static World Fork(int stem, int branch, bool sameNet, int goal, EntityKind first = EntityKind.Plant2)
    {
        var w = Land(Town(150, 16, 60_000), Town(150, 56, goal));
        Line(w, 10, 20, Dir.East, 30); Mines(w, 10, 20, stem); Put<Splitter>(w, EntityKind.Splitter, 40, 20); Line(w, 41, 20, Dir.East, 19); Mines(w, 42, 20, branch);
        Plant(w, 60, 19, first); Line(w, 40, 21, Dir.South, 39); Line(w, 40, 60, Dir.East, 20); Plant(w, 60, 59);
        Wire(w, 60 + World.SizeOf(first), 20, 149, 20); Wire(w, 64, 60, 149, 60); if (sameNet) Wire(w, 100, 20, 100, 60);
        w.Cities[0].SetSteps(3); return w;
    }

    /// <summary>Ein Band, an dem jede Mine ihre eigene Mühle hat, dahinter ein Splitter auf zwei Kraftwerke mit vollem Staubbunker.</summary>
    internal static World Dusty(int mines, EntityKind first, EntityKind second, int goal, bool dry = false)
    {
        var w = Land(Town(150, 16, goal), Town(150, 56, goal)); w.Learn(Tech.Purification); Line(w, 20, 40, Dir.East, 40);
        for (int i = 0; i < mines; i++)
        {
            int x = 20 + i / 2 * 2, y = i % 2 == 0 ? 36 : 43; var d = i % 2 == 0 ? Dir.South : Dir.North;
            w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y, d).OwnPower = true; Put<Mill>(w, EntityKind.Mill, x, i % 2 == 0 ? 38 : 41, d);
        }
        Put<Splitter>(w, EntityKind.Splitter, 60, 40); Line(w, 61, 40, Dir.East, 9); Plant(w, 70, 39, first);
        Line(w, 60, 41, Dir.South, 9); Line(w, 60, 50, Dir.East, 10); w.Wet = dry; Plant(w, 70, 49, second); w.Wet = false;
        Wire(w, 74, 40, 110, 40); Wire(w, 74, 50, 110, 50); Wire(w, 110, 20, 110, 60); Wire(w, 111, 20, 149, 20); Wire(w, 111, 60, 149, 60);
        for (int x = 20; x <= 69; x += 7) { Put<Pole>(w, EntityKind.Pole, x, 35); Put<Pole>(w, EntityKind.Pole, x, 45); }
        foreach (var p in w.Plants) (p.Coal, p.Dust) = (0, p.Spec.Capacity);
        return w;
    }

    /// <summary>Oben ein Kohlenetz, unten eines mit Wind oder Sonne. Öfen mit je 10 MW hängen an Masten, die beide versorgen.</summary>
    internal static World Masts(int mines, int turbines, int tiles, int furnaces, int goal)
    {
        var w = Land(Town(150, 16, goal), Town(150, 56, goal)); Row(w, 20, mines); Wire(w, 56, 60, 149, 60);
        for (int i = 0; i < turbines; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 14 * (i % 10), 70 + 14 * (i / 10));
        for (int r = 0; r * 10 < turbines; r++) Wire(w, 3, 71 + 14 * r, 145, 71 + 14 * r);
        for (int i = 0; i < tiles; i++) Solar(w, 4 + 9 * (i % 15), 65 + 9 * (i / 15));
        for (int r = 0; r * 15 < tiles; r++) Wire(w, 4, 69 + 9 * r, 145, 69 + 9 * r);
        if (turbines + tiles > 0) Wire(w, 145, 60, 145, tiles > 0 ? 69 + 9 * ((tiles - 1) / 15) : 71 + 14 * ((turbines - 1) / 10));
        for (int y = 21; y < 60; y += 6) Put<Pole>(w, EntityKind.Pole, 60, y); Put<Pole>(w, EntityKind.Pole, 60, 59);
        for (int i = 0; i < furnaces; i++) Put<Works>(w, EntityKind.ElectricFurnace, 62, 30 + 6 * i);
        w.Cities[0].SetSteps(5); return w;
    }

    /// <summary>Wartet, nimmt das Angebot der Stadt an und spielt weiter. Alle Städte behalten ihre Größe.</summary>
    /// <param name="grow">nur sie selbst behält ihre, die anderen wachsen weiter</param>
    /// <returns>ob sie eines machte, das passt, und ob der Vertrag danach ausfiel</returns>
    internal static (bool Signed, bool Failed, Offer? Offer) Try(World w, int city, int settle = 1_200, int days = 1, bool grow = false)
    {
        w = SaveGame.Read(SaveGame.Write(w)); int[] steps = [.. w.Cities.Select(c => c.Steps)]; w.Cities[city].Offered = true;
        void Step() { w.Step(); for (int i = 0; i < steps.Length; i++) if ((i == city || !grow) && w.Cities[i].Steps > steps[i]) w.Cities[i].SetSteps(steps[i]); }
        for (int i = 0; i < settle; i++) Step();
        var o = w.Cities[city].Offer; if (!w.TrySign(city)) return (false, false, o);
        for (int i = 0; i < days * World.DayTicks; i++) { Step(); if (w.Cities[city].Contract!.Failing) return (true, true, o); }
        return (true, false, o);
    }

    /// <summary>Spielt viele Anlagen durch und zählt: wie viele Angebote passten, wie viele davon ausfielen.</summary>
    internal static (int Signed, int Failed, string First) Count(IEnumerable<(string Name, Func<World> Build)> cases, int city = 0, int settle = 1_200, int days = 1, bool grow = false)
    {
        int signed = 0, failed = 0; string first = ""; var gate = new object();
        Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = 4 }, c =>
        {
            var (s, f, o) = Try(c.Build(), city, settle, days, grow);
            lock (gate) { if (s) signed++; if (f) { failed++; if (first == "") first = $"zuerst {c.Name}: {o}"; } }
        });
        return (signed, failed, first);
    }
}
