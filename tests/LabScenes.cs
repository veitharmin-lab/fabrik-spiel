using Fabrik.Sim;

/// <summary>
/// Baut die eigenen Vorlagen des Testlabors auf echten Karten: "labor vorlagen ORDNER". Ändern sich Regeln so, dass eine Vorlage ihren Zweck verliert, entsteht sie hier neu.
/// Jede Lage zeigt in wenigen Sekunden, worum es geht. Die Fragen dazu stehen in testlabor/katalog.json.
/// </summary>
static class LabScenes
{
    sealed class Enough : Exception;

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        void Save(string name, World w) { File.WriteAllText(Path.Combine(folder, name + ".json"), SaveGame.Write(w)); Console.WriteLine($"{name}: {w.Cities[0].Name}, {w.Money} $, Kraftwerke {w.Plants.Count}, Pumpen {w.WaterPumps.Count}, {w.SuppliedKw / 1000.0:0.0} MW, Figur bei {w.Player.X:0} {w.Player.Y:0}"); }
        Save("bandklick", Belt()); Save("wasser-durst", Thirsty());
        foreach (var (name, w) in Played()) Save(name, w);
    }

    static void Stand(World w, Entity e, int size) => Stand(w, e.X + size / 2, e.Y + size + 2);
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

    /// <summary>Ein Band zu Kraftwerk 2, auf dem Kohle und Kohlenstaub gemischt fahren: Neben dem Band steht eine Mühle mit eigener Mine.</summary>
    static World Belt()
    {
        for (int seed = 1; ; seed++)
        {
            var (w, p, line) = Works(seed, EntityKind.Plant2, 6, true); int step = line.East ? 1 : -1;
            foreach (var (mill, mine) in from i in Enumerable.Range(0, line.Length) from y in new[] { line.Y - 2, line.Y + 1 } from x in new[] { 0, -1 } let d = y < line.Y ? Dir.South : Dir.North
                                         select ((x: line.X + i * step + x, y, d), (x: line.X + i * step + x, y: y < line.Y ? y - 2 : y + 2, d)))
            {
                if (w.CoalUnder(mine.x, mine.y) < 3 || !w.TryPlace(EntityKind.Mill, mill.x, mill.y, mill.d)) continue;
                if (!w.TryPlace(EntityKind.Miner, mine.x, mine.y, mine.d)) { w.Remove(mill.x, mill.y); continue; }
                if (!Water(w, p)) break;
                w.City.SetSteps(Math.Min(w.City.MaxSteps, 20)); for (int k = 0; k < 4; k++) { p.Coal = Math.Max(p.Coal, 20); Go(w, 60); }
                if (!w.Belts.Any(b => b.Items.ToArray().Select(t => t.Type).Distinct().Count() > 1) && w.Belts.SelectMany(b => b.Items.ToArray()).Select(t => t.Type).Distinct().Count() < 2) { w.Remove(mine.x, mine.y); w.Remove(mill.x, mill.y); continue; }
                w.Money = 2_000; Stand(w, line.X + line.Length * step / 2, line.Y + 4); return w;
            }
        }
    }

    /// <summary>Genug Grundwasserpumpen direkt an das Kraftwerk, eine hinter die andere.</summary>
    static bool Water(World w, Plant p)
    {
        foreach (var port in p.Ports)
        {
            var on = port; int need = (w.ThirstOf(p.Kind) + WaterRules.WellGrams - 1) / WaterRules.WellGrams;
            for (; need > 0; need--)
            {
                int ax = on.X + on.Side.Dx(), ay = on.Y + on.Side.Dy(); bool found = false;
                for (var d = Dir.East; d <= Dir.North && !found; d++) for (int k = 0; k < 4 && !found; k++)
                {
                    int x = ax - k % 2, y = ay - k / 2; var side = on.Side.Opposite();
                    if (OilRules.PortsAt(EntityKind.WellPump, x, y, d).Any(o => o.X == ax && o.Y == ay && o.Side == side) && w.TryPlace(EntityKind.WellPump, x, y, d)) { found = true; on = w.WaterPumps[^1].Ports.First(o => o.X != ax || o.Y != ay || o.Side != side); }
                }
                if (!found) break;
                var u = w.WaterPumps[^1]; if (w.PoleFor(u.X, u.Y, 2) == null) for (int k = 0; k < 64 && w.PoleFor(u.X, u.Y, 2) == null; k++) w.TryPlace(EntityKind.Pole, u.X - 3 + k % 8, u.Y - 3 + k / 8, Dir.East);
            }
            if (need == 0) return true;
        }
        return false;
    }

    /// <summary>Minen, Band, Kraftwerk und Kabel stehen, der Bunker ist voll, nur Wasser fehlt.</summary>
    static World Thirsty()
    {
        var (w, p, _) = Works(5, EntityKind.Plant, 4, true);
        p.Coal = p.Spec.Capacity; w.Money = 150; (w.SecondStageSeen, w.CoalMined) = (false, 12); Go(w, 2); Stand(w, p, 3); return w;
    }

    /// <summary>Eine Region, wie sie nach einer knappen und nach zwei Stunden aussieht, gespielt vom Testspieler.</summary>
    static IEnumerable<(string, World)> Played()
    {
        var map = MapGenerator.Generate(24, Biomes.Meadow, MapSettings.Region(24, Difficulty.Normal)); var w = World.NewRegion(24, Biomes.Meadow, Difficulty.Normal, true);
        var found = new List<(string, World)>(); var player = new RegionPlayer(w, map);
        player.EachSecond = () =>
        {
            if (found.Count == 0 && w.Tick > 50 * 1200 && w.StateOf(EntityKind.Plant2) == BuildState.Free && w.LevelOf(Upgrade.Plant1) <= 2)
            {
                var v = SaveGame.Read(SaveGame.Write(w)); v.Money = 3_000; Stand(v, v.Plants[0], 3); found.Add(("ausbau", v));
            }
            if (w.Tick < 2 * 72_000) return;
            var late = SaveGame.Read(SaveGame.Write(w)); late.Learn(Tech.Waterworks); late.Money = 40_000;
            // Zum Kraftwerk, das dem Ufer am nächsten steht
            var near = (from p in late.Plants from d in Enumerable.Range(1, 90) from q in new[] { (p.X + d, p.Y), (p.X - d, p.Y), (p.X, p.Y + d), (p.X, p.Y - d) } where late.InBounds(q.Item1, q.Item2) && map.Cells[q.Item2 * map.Width + q.Item1] == Terrain.Water orderby d select p).FirstOrDefault() ?? late.Plants[0];
            Stand(late, near, near.Size); found.Add(("wasser-fluss", late)); throw new Enough();
        };
        try { player.BuildCities(); } catch (Enough) { }
        return found;
    }
}
