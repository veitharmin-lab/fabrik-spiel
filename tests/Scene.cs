using Fabrik.Sim;

/// <summary>
/// Baut für Bilder und Filme einen Spielstand, wie er nach ein paar Stunden aussehen könnte: echte Karte, echte Kohlefelder und Erze,
/// Städte an eigenen Fabriken, eine Windradfertigung. Nichts wird auf die Karte gemalt. Aufruf: szene ORDNER [Seed] [Biom]
/// </summary>
static class Scene
{
   

    public static void Run(string dir, int first, int last, string biome)
    {
        Directory.CreateDirectory(dir);
        Parallel.For(first, last + 1, seed =>
        {
            try { Console.WriteLine($"{biome} {seed}: {Build(dir, seed, biome)}"); }
            catch (Exception e) { Console.WriteLine($"{biome} {seed}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        });
    }

    static string Build(string dir, int seed, string biome)
    {
        var site = new Site(seed, Biomes.Find(biome)!);
        var w = site.World;
        w.Money = 50_000_000; w.SecondStageSeen = true; w.CoalMined = MillRules.CoalToUnlock;
        var info = new List<string>();
        void Save(string name) { long keep = w.Money; w.Money = Purse(w); File.WriteAllText(Path.Combine(dir, $"{biome}-{seed}-{name}.json"), SaveGame.Write(w)); w.Money = keep; }

        info.Add(Empty(dir, seed, biome));
        // Anfang: eine Fabrik mit Kraftwerk 1, Stadt klein
        Plants(site, w.Cities[0], EntityKind.Plant, 1, 6);
        Go(w, 240); Save("a-anfang");
        Plants(site, w.Cities[0], EntityKind.Plant, 1, 6); Go(w, 60);
        w.TryBuy(Upgrade.MinerSpeed); w.TryBuy(Upgrade.PlantPower);
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 45 / 100);
        Go(w, 120); Save("b-stadt");

        // Zeitraffer: Reserve für viele Baustellen, damit man die Stadt wachsen sieht
        {
            for (int i = 0; i < 3; i++) { w.TryBuy(Upgrade.PlantPower); w.TryBuy(Upgrade.CableCapacity); w.TryBuy(Upgrade.MinerSpeed); }
            Plants(site, w.Cities[0], EntityKind.Plant, 2, 6); w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 30 / 100);
            while (w.DayTick < World.DayTicks * 40 / 100 || w.DayTick > World.DayTicks * 45 / 100) Go(w, 5);
            w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 30 / 100); w.HireForTest(1); Save("f-wachsen");
        }

        // Mitte: Kraftwerke 2, mehrere Städte
        for (int i = 0; i < 3; i++) { w.TryBuy(Upgrade.MinerSpeed); w.TryBuy(Upgrade.PlantPower); w.TryBuy(Upgrade.CableCapacity); w.TryBuy(Upgrade.BeltSpeed); }
        int[] share = [92, 62, 48, 30], lines = [2, 3, 3, 2];
        for (int c = 0; c < 4; c++) { int n = Plants(site, w.Cities[c], EntityKind.Plant2, lines[c], 8); info.Add($"{w.Cities[c].Name} {n}"); w.Cities[c].SetSteps(w.Cities[c].MaxSteps * share[c] / 100); }
        w.HireForTest(3);
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind }) w.Learn(t);
        var hall = Chain(w, info);
        Go(w, 900);
        if (hall != null) { int up = Park(w, hall, info); info.Add($"{up} Windräder"); }
        Go(w, 300); Save("c-mitte");
        while (w.DayTick < World.DayTicks * 66 / 100 || w.DayTick > World.DayTicks * 70 / 100) Go(w, 5);
        Save("d-abend");
        w.City.SetSteps(w.City.MaxSteps);
        while (w.DayTick < World.DayTicks * 76 / 100) Go(w, 5);
        Save("e-nacht");
        info.Add(hall == null ? "keine Halle" : $"Halle bei {hall.X},{hall.Y} Hof {hall.YardCount} Stahl {w.MadeOf(ItemType.Steel)} Kupfer {w.MadeOf(ItemType.CopperOre)}");
        info.Add($"Stadt 1 bei {w.City.X},{w.City.Y}, {w.SuppliedKw / 1000} von {w.Cities.Sum(c => c.Connected ? c.DemandKw : 0) / 1000} MW, {w.IncomePerMinute} $/min");
        return string.Join("; ", info);
    }

    /// <summary>Zwei Stände für die Bauszene: "0-leer" ganz am Anfang mit der Figur am Kohlefeld und "0-ziel" mit der fertigen ersten Fabrik.</summary>
    static string Empty(string dir, int seed, string biome)
    {
        var goal = new Site(seed, Biomes.Find(biome)!); var w = goal.World; w.Money = 5_000;
        if (goal.Find(EntityKind.Plant, 4, Site.Middle(w.City, true), Site.Middle(w.City, false), 60, 12) is not { } line || goal.Build(line) is not { } p) return "keine Bauszene";
        int wires = goal.Connect(p, w.City);
        File.WriteAllText(Path.Combine(dir, $"{biome}-{seed}-0-ziel.json"), SaveGame.Write(w));
        var start = new Site(seed, Biomes.Find(biome)!).World; start.Money = 640;
        start.Player.X = start.Player.PrevX = (line.X + p.X) / 2.0 + 1; start.Player.Y = start.Player.PrevY = line.Y + 4.5;
        start.HireForTest(3);
        File.WriteAllText(Path.Combine(dir, $"{biome}-{seed}-0-leer.json"), SaveGame.Write(start));
        return $"Bauszene bei {line.X},{line.Y} {(line.East ? "nach Osten" : "nach Westen")}, {wires} Felder Kabel";
    }

    /// <summary>So viel hat man in dieser Phase ungefähr auf dem Konto: Einnahmen von zwei bis drei Minuten.</summary>
    static long Purse(World w) => Math.Max(87, w.IncomePerMinute * 27 / 10);

    static void Go(World w, int seconds)
    {
        for (int i = 0; i < seconds * World.TicksPerSecond; i++) w.Step();
        foreach (var p in w.Plants) if (p.Coal + p.Dust < 4) p.Coal = 8; // ausgegangen: von Hand anschaufeln, wie im Spiel
    }

    static int Plants(Site site, City c, EntityKind kind, int count, int mines)
    {
        int built = 0;
        for (int i = 0; i < count; i++)
            if (site.Find(kind, mines, Site.Middle(c, true), Site.Middle(c, false), 90, mines * 2) is { } line && site.Build(line) is { } p && site.Connect(p, c) > 0) built++;
        return built;
    }

    // ---- Bänder, Masten ----

    static bool Free(World w, int x, int y) => w.InBounds(x, y) && w.At(x, y) == null && w.Fits(EntityKind.Belt, x, y);

    /// <summary>Kürzester Bandweg von einem Feld zu einem anderen, das letzte Band zeigt in die Richtung last.</summary>
    static List<(int x, int y, Dir d)>? Route(World w, (int x, int y) from, (int x, int y) to, Dir last, HashSet<(int, int)>? blocked = null)
    {
        var before = new Dictionary<(int, int), (int, int)>(); var queue = new Queue<(int x, int y)>();
        if (!Free(w, from.x, from.y) || !Free(w, to.x, to.y)) return null;
        before[from] = (-1, -1); queue.Enqueue(from);
        while (queue.Count > 0 && before.Count < 20_000)
        {
            var at = queue.Dequeue();
            if (at == to)
            {
                var path = new List<(int x, int y)>();
                for (var k = at; k != (-1, -1); k = before[k]) path.Add(k);
                path.Reverse();
                return path.Select((p, i) => (p.x, p.y, i == path.Count - 1 ? last : DirOf(p, path[i + 1]))).ToList();
            }
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                var next = (x: at.x + d.Dx(), y: at.y + d.Dy());
                if (before.ContainsKey(next) || !Free(w, next.x, next.y) || blocked?.Contains(next) == true) continue;
                before[next] = at; queue.Enqueue(next);
            }
        }
        return null;
    }
    static Dir DirOf((int x, int y) a, (int x, int y) b) => b.x > a.x ? Dir.East : b.x < a.x ? Dir.West : b.y > a.y ? Dir.South : Dir.North;

    /// <summary>Minen beiderseits eines waagerechten Bandes auf einem Erz. Gibt das Feld zurück, auf dem das Band endet.</summary>
    static (int x, int y)? Dig(World w, ItemType ore, int mines, double nearX, double nearY, int reach, bool commit)
    {
        (int x, int y, bool east)? best = null; double score = double.MaxValue;
        int length = mines / 2 * 2 + 1;
        for (int y = Math.Max(4, (int)nearY - reach); y < Math.Min(w.Height - 4, nearY + reach); y++)
            for (int x = Math.Max(4, (int)nearX - reach); x < Math.Min(w.Width - 20, nearX + reach); x++)
            {
                if (w.OreAt(x, y - 1) != ore && w.OreAt(x, y + 1) != ore) continue;
                double far = Math.Abs(x - nearX) + Math.Abs(y - nearY);
                if (far - 30 > score) continue;
                foreach (bool east in new[] { true, false })
                {
                    int cells = 0; bool ok = true;
                    for (int i = 0; i < length && ok; i++) ok = Free(w, x + i, y);
                    for (int m = 0; m < mines && ok; m++)
                    {
                        int mx = x + m / 2 * 2 + (east ? 0 : 1), my = m % 2 == 0 ? y - 2 : y + 1;
                        ok = w.Fits(EntityKind.Miner, mx, my) && w.OreUnder(mx, my).Item == ore;
                        if (ok) cells += w.OreUnder(mx, my).Cells;
                    }
                    if (!ok || cells < mines * 3) continue;
                    double s = far - cells;
                    if (s < score) (score, best) = (s, (x, y, east));
                }
            }
        if (best is not { } b) return null;
        if (commit)
        {
            for (int i = 0; i < length; i++) w.TryPlace(EntityKind.Belt, b.x + i, b.y, b.east ? Dir.East : Dir.West);
            for (int m = 0; m < mines; m++) w.TryPlace(EntityKind.Miner, b.x + m / 2 * 2 + (b.east ? 0 : 1), m % 2 == 0 ? b.y - 2 : b.y + 1, m % 2 == 0 ? Dir.South : Dir.North);
        }
        return b.east ? (b.x + length, b.y) : (b.x - 1, b.y);
    }

    static void Lay(World w, List<(int x, int y, Dir d)> path) { foreach (var (x, y, d) in path) w.TryPlace(EntityKind.Belt, x, y, d); }

    /// <summary>Masten in höchstens acht Feldern Abstand, bis alles Strom hat.</summary>
    static int PowerUp(World w, IEnumerable<Entity> users)
    {
        int put = 0;
        foreach (var e in users)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (w.Poles.Any(p => Near(p.X, p.Y, e))) { w.Step(); if (w.Poles.Any(p => p.Live && Near(p.X, p.Y, e))) break; }
                // vom nächsten lebenden Mast einen Schritt auf das Gebäude zu
                w.Step();
                var from = w.Poles.Where(p => p.Live).OrderBy(p => Dist(p.X, p.Y, e)).FirstOrDefault();
                if (from == null) return put;
                (int x, int y)? spot = null; double best = Dist(from.X, from.Y, e);
                for (int y = from.Y - 8; y <= from.Y + 8; y++)
                    for (int x = from.X - 8; x <= from.X + 8; x++)
                        if (Math.Sqrt((x - from.X) * (x - from.X) + (y - from.Y) * (y - from.Y)) <= 8.5 && w.InBounds(x, y) && w.Fits(EntityKind.Pole, x, y) && !BesideBelt(w, x, y) && Dist(x, y, e) is var d && d < best - 0.5) (best, spot) = (d, (x, y));
                if (spot is not { } s) break;
                w.TryPlace(EntityKind.Pole, s.x, s.y, Dir.East); put++;
            }
        }
        return put;
        static double Dist(int x, int y, Entity e) => Math.Abs(e.X + e.Size / 2.0 - x - 0.5) + Math.Abs(e.Y + e.Size / 2.0 - y - 0.5);
        static bool Near(int x, int y, Entity e) => Worker.Distance(x + 0.5, y + 0.5, e.X, e.Y, e.Size) <= PoleRules.Reach;
    }
    static bool BesideBelt(World w, int x, int y) => w.At(x + 1, y) is Belt { Dir: Dir.West } || w.At(x - 1, y) is Belt { Dir: Dir.East };

    // ---- Windradfertigung ----

    static Works? Chain(World w, List<string> info)
    {
        double cx = Site.Middle(w.City, true), cy = Site.Middle(w.City, false);
        if (Dig(w, ItemType.IronOre, 6, cx, cy, 90, true) is not { } iron) { info.Add("kein Eisen"); return null; }
        if (Dig(w, ItemType.CopperOre, 4, iron.x, iron.y, 70, true) is not { } copper) { info.Add("kein Kupfer"); return null; }
        if (Dig(w, ItemType.Coal, 2, iron.x, iron.y, 60, true) is not { } coal) { info.Add("keine Kohle"); return null; }
        // Ofen: möglichst kurze Wege zu Eisen und Kohle
        var oven = Settle(w, EntityKind.Furnace, 3, [iron, coal], iron);
        if (oven == null) { info.Add("kein Platz für den Ofen"); return null; }
        var steel = World.OutputCell(oven.X, oven.Y, 3, oven.Dir);
        var hall = Settle(w, EntityKind.Hall, 4, [steel, copper], steel);
        if (hall == null) { info.Add("kein Platz für die Halle"); return null; }
        int poles = PowerUp(w, [oven, hall, .. w.Miners.Where(m => m.Ore != ItemType.Coal), .. w.Miners.TakeLast(2)]);
        info.Add($"Eisen {iron}, Kupfer {copper}, Kohle {coal}, Ofen {oven.X},{oven.Y}, {poles} Masten");
        return hall;
    }

    static Works? Settle(World w, EntityKind kind, int size, (int x, int y)[] from, (int x, int y) near)
    {
        double mx = from.Average(f => f.x), my = from.Average(f => f.y);
        (int x, int y, Dir d, bool swap)? best = null; int least = int.MaxValue;
        for (int y = (int)my - 16; y <= my + 16; y += 2)
            for (int x = (int)mx - 20; x <= mx + 20; x += 2)
                foreach (var d in new[] { Dir.East, Dir.West, Dir.South })
                    foreach (bool swap in new[] { false, true })
                    {
                        if (!Room(w, x - 2, y - 2, size + 4, size + 4)) continue;
                        int len = 0; var used = new HashSet<(int, int)>();
                        for (int i = 0; i < 2 && len < least; i++)
                        {
                            var to = Back(x, y, size, d, (i == 0) == swap ? size - 1 : 0);
                            for (int by = y; by < y + size; by++) for (int bx = x; bx < x + size; bx++) used.Add((bx, by));
                            var path = Route(w, from[i], to, d, used);
                            if (path == null) { len = int.MaxValue; break; }
                            len += path.Count + path.Zip(path.Skip(1)).Count(p => p.First.d != p.Second.d) * 2;
                            foreach (var p in path) used.Add((p.x, p.y));
                        }
                        if (len < least) (least, best) = (len, (x, y, d, swap));
                    }
        if (best is not { } b || !w.TryPlace(kind, b.x, b.y, b.d)) return null;
        var made = (Works)w.At(b.x, b.y)!;
        for (int i = 0; i < 2; i++) if (Route(w, from[i], Back(b.x, b.y, size, b.d, (i == 0) == b.swap ? size - 1 : 0), b.d) is { } path) Lay(w, path);
        return made;
    }
    static (int, int) Back(int x, int y, int size, Dir d, int i) => d switch { Dir.East => (x - 1, y + i), Dir.West => (x + size, y + i), Dir.South => (x + i, y - 1), _ => (x + i, y + size) };
    static bool Room(World w, int x, int y, int width, int height) { for (int cy = y; cy < y + height; cy++) for (int cx = x; cx < x + width; cx++) if (!Free(w, cx, cy) || w.CableAt(cx, cy) != null || w.OreAt(cx, cy) != ItemType.None) return false; return true; }

    /// <summary>Zwei Reihen Windräder auf freiem Land, mit einem Kabel verbunden und an die nächste Leitung gehängt.</summary>
    static int Park(World w, Works hall, List<string> info)
    {
        const int gap = 12; int up = 0;
        (int x, int y, int cols)? best = null; double score = double.MaxValue;
        foreach (int cols in new[] { 5, 4, 3 })
        {
            for (int y = Math.Max(6, hall.Y - 60); y < Math.Min(w.Height - 24, hall.Y + 60); y++)
                for (int x = Math.Max(6, hall.X - 80); x < Math.Min(w.Width - 70, hall.X + 80); x++)
                {
                    double far = Math.Abs(x + cols * 6 - hall.X) + Math.Abs(y + 8 - hall.Y);
                    if (far >= score) continue;
                    bool ok = true;
                    for (int r = 0; r < 2 && ok; r++) for (int c = 0; c < cols && ok; c++) ok = Room(w, x + c * gap + r * 6, y + r * 11, 2, 2);
                    for (int r = 0; r < 2 && ok; r++) for (int cx = x + r * 6; cx < x + (cols - 1) * gap + r * 6 && ok; cx++) ok = Room(w, cx, y + r * 11, 1, 1);
                    if (ok) (score, best) = (far, (x, y, cols));
                }
            if (best != null) break;
        }
        if (best is not { } b) return 0;
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < b.cols; c++)
            {
                w.GivePieces(EntityKind.Turbine, 1);
                int x = b.x + c * gap + r * 6, y = b.y + r * 11;
                if (!w.TryPlace(EntityKind.Turbine, x, y, Dir.East)) continue;
                up++; w.CountBuilt(EntityKind.Turbine);
                if (c > 0) for (int cx = x - gap + 2; cx < x; cx++) w.TryPlace(EntityKind.Cable, cx, y + 1, Dir.East);
            }
        for (int cy = b.y + 2; cy < b.y + 12; cy++) w.TryPlace(EntityKind.Cable, b.x + gap + 1, cy, Dir.South); // die Reihen verbinden
        info.Add($"Park bei {b.x},{b.y} mit {b.cols} Spalten");
        Hook(w, b.x, b.y, b.cols * gap);
        return up;
    }

    /// <summary>Kürzestes Kabel vom Park zur nächsten Leitung, die schon zu einer Stadt führt.</summary>
    static void Hook(World w, int px, int py, int width)
    {
        w.Step();
        var own = new HashSet<Cable>(w.Cables.Where(c => c.X >= px - 1 && c.X <= px + width + 8 && c.Y >= py - 1 && c.Y <= py + 14));
        var before = new Dictionary<int, int>(); var queue = new Queue<int>();
        void Visit(int x, int y, int from) { int k = y * w.Width + x; if (w.InBounds(x, y) && w.At(x, y) == null && w.CableAt(x, y) == null && w.Fits(EntityKind.Cable, x, y) && before.TryAdd(k, from)) queue.Enqueue(k); }
        foreach (var c in own) for (var d = Dir.East; d <= Dir.North; d++) Visit(c.X + d.Dx(), c.Y + d.Dy(), -1);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue(), x = at % w.Width, y = at / w.Width;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int nx = x + d.Dx(), ny = y + d.Dy();
                if (w.CableAt(nx, ny) is not { } hit || own.Contains(hit)) { Visit(nx, ny, at); continue; }
                for (int k = at; k >= 0; k = before[k]) w.TryPlace(EntityKind.Cable, k % w.Width, k / w.Width, Dir.East);
                return;
            }
        }
    }
}
