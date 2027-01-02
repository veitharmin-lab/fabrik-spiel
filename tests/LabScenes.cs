using Fabrik.Sim;

/// <summary>
/// Baut die Vorlagen „Bandklick“ und die beiden zu Kraftwerk 3 des Testlabors auf echten Karten und mit demselben Aufruf die Szenen aus DealScenes, FactoryScenes und PowerScenes: "labor vorlagen ORDNER".
/// Ändern sich Regeln so, dass eine ihren Zweck verliert, entsteht sie hier neu.
/// Jede Lage zeigt in wenigen Sekunden, worum es geht. Die Fragen dazu stehen in testlabor/katalog.json.
/// </summary>
static class LabScenes
{
    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        void Save(string name, World w) { File.WriteAllText(Path.Combine(folder, name + ".json"), SaveGame.Write(w)); Console.WriteLine($"{name}: {w.Cities[0].Name}, {w.Money} $, Kraftwerke {w.Plants.Count}, Pumpen {w.WaterPumps.Count}, Stufe {w.LevelOf(Upgrade.Plant1) + 1}, {w.SuppliedKw / 1000.0:0.0} MW, {w.Tick / 1200} min, Figur bei {w.Player.X:0} {w.Player.Y:0}"); }
        Save("bandklick", Belt()); Save("kraftwerk3", Third(true)); Save("reinwasser", Third(false));
        DealScenes.Write(folder);
        Save("anschluss", FactoryScenes.First()); Save("stadt", FactoryScenes.Town(2)); Save("wachstum", FactoryScenes.Town(4)); Save("band", FactoryScenes.Belts()); Save("forschung", FactoryScenes.Research()); Save("konkurrenz", FactoryScenes.Rivals());
        PowerScenes.Write(Save);
    }

    /// <summary>Auf das nächste freie Feld.</summary>
    static void Stand(World w, int x, int y)
    {
        for (int d = 0; d < 20; d++) for (int cy = y - d; cy <= y + d; cy++) for (int cx = x - d; cx <= x + d; cx++)
            if (w.InBounds(cx, cy) && w.At(cx, cy) == null && w.Fits(EntityKind.Belt, cx, cy)) { (w.Player.X, w.Player.Y) = (w.Player.PrevX, w.Player.PrevY) = (cx + 0.5, cy + 0.5); return; }
    }
    static void Go(World w, int seconds) { for (int i = 0; i < seconds * World.TicksPerSecond; i++) w.Step(); }

    static (World w, Plant p, Site.Line line) Works(int seed, EntityKind kind, int mines, bool wet)
    {
        for (; ; seed++)
        {
            var site = new Site(seed, Biomes.Meadow, Difficulty.Easy); var w = site.World; (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet) = (1_000_000, true, MillRules.CoalToUnlock, wet);
            if (site.Find(kind, mines, Site.Middle(w.City, true), Site.Middle(w.City, false), 60, mines * 3) is { } line && site.Build(line) is { } p && site.Connect(p, w.City) > 0) return (w, p, line);
        }
    }

    /// <summary>Ein Band zu Kraftwerk 2, auf dem Kohle und Kohlenstaub gemischt fahren: Statt zweier Minen stehen Mühlen am Band, jede mit ihrer Mine dahinter.</summary>
    internal static World Belt()
    {
        for (int seed = 1; ; seed++)
        {
            var (w, p, _) = Works(seed, EntityKind.Plant2, 6, true); int mills = 0;
            foreach (var m in w.Miners.Where(m => m.Dir is Dir.South or Dir.North).ToList())
            {
                int behind = m.Dir == Dir.South ? m.Y - 2 : m.Y + 2;
                if (mills == 2 || w.CoalUnder(m.X, behind) < 2 || !w.Fits(EntityKind.Miner, m.X, behind)) continue;
                w.Remove(m.X, m.Y);
                if (w.TryPlace(EntityKind.Mill, m.X, m.Y, m.Dir) && w.TryPlace(EntityKind.Miner, m.X, behind, m.Dir)) mills++;
                else { w.Remove(m.X, m.Y); w.TryPlace(EntityKind.Miner, m.X, m.Y, m.Dir); }
            }
            if (mills < 2 || !Water(w, p)) continue;
            // Die Minen hinter den Mühlen stehen weiter vom Band weg als die anderen, dorthin reicht kein Mast der Reihe
            foreach (var m in w.Miners) for (int k = 0; k < 81 && w.PoleFor(m.X, m.Y, 2) == null; k++) if (w.PolesNear(m.X - 4 + k % 9, m.Y - 4 + k / 9).Any() && Pole.DistanceTo(m.X - 4 + k % 9, m.Y - 4 + k / 9, m.X, m.Y, 2) <= PoleRules.Reach) w.TryPlace(EntityKind.Pole, m.X - 4 + k % 9, m.Y - 4 + k / 9, Dir.East);
            if (!FactoryScenes.Frame(w, [.. w.Belts.Concat<Entity>(w.Miners).Concat(w.Mills).Append(p).Select(FactoryScenes.Of)], [])) continue;
            w.TryBuy(Upgrade.CableCapacity); w.City.SetSteps(w.City.MaxSteps * 16 / 100); // ein dickeres Kabel, sonst wird der Bunker voll, und das Band steht
            for (int k = 0; k < 4; k++) { p.Coal = Math.Max(p.Coal, 20); Go(w, 60); }
            if (w.Belts.SelectMany(b => b.Items.ToArray()).Select(i => i.Type).Distinct().Count() < 2 || w.Mills.Any(m => m.Turns == 0 && m.Output == 0 && m.Input == 0) || w.Miners.Any(m => m.Power < 100)) continue;
            w.Money = 2_000; return w;
        }
    }

    /// <summary>Genug Grundwasserpumpen direkt an das Kraftwerk, eine hinter die andere.</summary>
    internal static bool Water(World w, Plant p)
    {
        int need = (w.ThirstOf(p.Kind) + WaterRules.WellGrams - 1) / WaterRules.WellGrams;
        foreach (var port in p.Ports) if (Wells(w, port, need)) return true;
        return false;
    }
    /// <summary>So viele Grundwasserpumpen hinter diesen Anschluss, eine hinter die andere.</summary>
    static bool Wells(World w, Port on, int need)
    {
        for (; need > 0; need--)
        {
            int ax = on.X + on.Side.Dx(), ay = on.Y + on.Side.Dy(); bool found = false;
            for (var d = Dir.East; d <= Dir.North && !found; d++) for (int k = 0; k < 4 && !found; k++)
            {
                int x = ax - k % 2, y = ay - k / 2; var side = on.Side.Opposite();
                if (OilRules.PortsAt(EntityKind.WellPump, x, y, d).Any(o => o.X == ax && o.Y == ay && o.Side == side) && w.TryPlace(EntityKind.WellPump, x, y, d)) { found = true; on = w.WaterPumps[^1].Ports.First(o => o.X != ax || o.Y != ay || o.Side != side); }
            }
            if (!found) return false;
            Wire(w, w.WaterPumps[^1]);
        }
        return true;
    }
    static void Wire(World w, Entity e) { for (int k = 0; k < 64 && w.PoleFor(e.X, e.Y, e.Size) == null; k++) w.TryPlace(EntityKind.Pole, e.X - 3 + k % 8, e.Y - 3 + k / 8, Dir.East); }

    /// <summary>Kraftwerk 2 und Kraftwerk 3 nebeneinander an einer Stadt, jedes mit vier Minen und vier Mühlen. Einmal läuft alles, einmal fehlt zwischen den Pumpen und Kraftwerk 3 die Aufbereitung.</summary>
    static World Third(bool runs)
    {
        for (int seed = 1; ; seed++)
        {
            var site = new Site(seed, Biomes.Meadow, Difficulty.Easy); var w = site.World; (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet, w.LabsFree) = (1_000_000, true, MillRules.CoalToUnlock, true, true);
            foreach (var t in new[] { Tech.Waterworks, Tech.Purification }) w.Learn(t);
            w.Do(CommandType.BuyUpgrade, (int)Upgrade.CableCapacity); // sonst ist an Kraftwerk 3 das Kabel voll
            Plant? Line(EntityKind kind) => site.Find(kind, 4, Site.Middle(w.City, true), Site.Middle(w.City, false), 70, 14, true) is { } l && site.Build(l) is { } p && site.Connect(p, w.City) > 0 ? p : null;
            if (Line(EntityKind.Plant2) is not { } two || !Water(w, two) || Line(EntityKind.Plant3) is not { } three) continue;
            if (Math.Abs(two.X - three.X) + Math.Abs(two.Y - three.Y) > 45 || Clean(w, three) is not { } cleaner) continue; // beide sollen auf ein Bild passen
            w.City.SetSteps(Math.Min(w.City.MaxSteps, 60));
            for (int k = 0; k < 6; k++) { foreach (var p in new[] { two, three }) p.Coal = Math.Max(p.Coal, 12); Go(w, 30); }
            Go(w, 180); if (w.WaterPumps.Any(u => u.Power < 100) || cleaner.Power < 100 || three.LoadKw <= two.LoadKw || two.LoadKw == 0) continue;
            long got = 0; for (int s = 0; s < 120; s++) { Go(w, 1); got += w.City.SuppliedKw; }
            while (w.City.NeedKw > got / 120 * 9 / 10) w.City.SetSteps(w.City.Steps - 1); // so groß, dass beide sie auch abends hell halten
            Go(w, 120); if (!w.City.FullyLit || three.LoadKw <= two.LoadKw) continue;
            if (!runs) { w.Remove(cleaner.X, cleaner.Y); Go(w, 60); if (three.LoadKw > 0) continue; }
            w.Money = 5_000; Stand(w, (two.X + three.X) / 2 + 2, (two.Y + three.Y) / 2 + 5); return w;
        }
    }

    /// <summary>Eine Aufbereitung direkt an das Kraftwerk, dahinter die Pumpen.</summary>
    static Booster? Clean(World w, Plant p)
    {
        foreach (var port in p.Ports)
        {
            int ax = port.X + port.Side.Dx(), ay = port.Y + port.Side.Dy();
            for (var d = Dir.East; d <= Dir.North; d++) for (int k = 0; k < 9; k++)
            {
                int x = ax - k % 3, y = ay - k / 3;
                if (!OilRules.PortsAt(EntityKind.Purifier, x, y, d).Any(o => o.Gives && o.X == ax && o.Y == ay && o.Side == port.Side.Opposite()) || !w.TryPlace(EntityKind.Purifier, x, y, d)) continue;
                var c = w.Boosters[^1]; Wire(w, c);
                if (Wells(w, c.In, (w.ThirstOf(p.Kind) + WaterRules.WellGrams - 1) / WaterRules.WellGrams)) return c;
                w.Remove(c.X, c.Y);
            }
        }
        return null;
    }
}
