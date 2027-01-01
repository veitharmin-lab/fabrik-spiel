using Fabrik.Sim;

/// <summary>Teil "wind": Wind, Erze, Fabriken, Windräder und Batterien.</summary>


static class WindTests
{
    internal static void Go(World w, int ticks, Action? each = null) { for (int i = 0; i < ticks; i++) { each?.Invoke(); w.Step(); } }
    internal static void Fuel(World w) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } }
    internal static void Learn(World w, params Tech[] all) { foreach (var t in all) w.Learn(t); }

    /// <summary>Kleine Wiese mit allem Freigeschalteten. Die Stadt steht rechts.</summary>
    internal static World Small(int goal = 25_000, int width = 90, int height = 60, bool steady = true)
    {
        var plan = CityPlans.Of(0, 1) with { GoalKw = goal, Type = steady ? CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } : CityTypes.Small };
        var map = new MapData(width, height, 1, Biomes.Meadow) { Start = (4, height - 6) };
        var w = new World(width, height, 1, map, [City.Square(width - 12, height / 2 - 3, plan)]) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Wind);
        return w;
    }
    internal static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity
    {
        if (World.NeedsPiece(k)) w.GivePieces(k, 1);
        if (!w.TryPlace(k, x, y, d)) throw new Exception($"{k} passt nicht auf {x},{y}");
        return (T)w.At(x, y)!;
    }
    internal static void Wire(World w, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x != x1; x += Math.Sign(x1 - x0)) w.TryPlace(EntityKind.Cable, x, y0, Dir.East);
        for (int y = y0; y != y1; y += Math.Sign(y1 - y0)) w.TryPlace(EntityKind.Cable, x1, y, Dir.East);
        w.TryPlace(EntityKind.Cable, x1, y1, Dir.East);
    }
    /// <summary>Springt zu einem Tick, an dem der Wind so weht, und rechnet neu.</summary>
    static void Until(World w, Func<int, bool> wind) { for (int i = 0; i < 40_000 && !wind(w.WindPercent); i++) w.Step(); if (!wind(w.WindPercent)) throw new Exception("Wind kommt nicht"); }

    /// <summary>Ein Tick ganz ohne Wind.</summary>
    static long Still(World w) { long t = 0; while (WindRules.At(w.Seed, t) > 0) t += WindRules.Hold; return t; }

    public static void Run(Action<string, bool, string> check, int maps = 12)
    {
        TestParts.Run(check, Wind, Night, Recipes, c => Ores(c, maps), Line, Grid, Shared, c => Deals(c, maps), Pieces, Storage, Saves);
    }

    // ---- Wind ----

    static void Wind(Checker Check)
    {
        double worst = 0, sum = 0, least = 1, most = 0; int longest = 0, shortest = int.MaxValue, longestBlow = 0, shortestBlow = int.MaxValue, jump = 0; bool range = true, held = true;
        const int seeds = 60, steps = 20_000;
        for (int seed = 0; seed < seeds; seed++)
        {
            long total = 0; int run = 0, last = -1, blow = 0;
            for (int i = 0; i < steps; i++)
            {
                int now = WindRules.At(seed * 7919, (long)i * WindRules.Hold);
                total += now; range &= now is >= 0 and <= 100;
                if (i % 50 == 0) held &= WindRules.At(seed * 7919, (long)i * WindRules.Hold + WindRules.Hold - 1) == now;
                if (last >= 0) jump = Math.Max(jump, Math.Abs(now - last));
                last = now;
                // Am Rand einer Flaute schwankt es kurz hin und her, das zählt als eine
                if (WindRules.IsCalm(now)) { if (blow >= 12) { if (i > 200 && run > 0) { longest = Math.Max(longest, run); shortest = Math.Min(shortest, run); longestBlow = Math.Max(longestBlow, blow); shortestBlow = Math.Min(shortestBlow, blow); } run = 0; } else run += blow; run++; blow = 0; }
                else blow++;
            }
            double mean = total / (double)steps / 100;
            sum += mean; least = Math.Min(least, mean); most = Math.Max(most, mean); worst = Math.Max(worst, Math.Abs(mean - WindRules.MeanPercent / 100.0));
        }
        Check("Wind weht im Schnitt wie versprochen", Math.Abs(sum / seeds * 100 - WindRules.MeanPercent) < 0.6 && worst < 0.015, $"{sum / seeds:P1}, einzelne Karten {least:P1} bis {most:P1}");
        Check("Wind bleibt zwischen 0 und 100 Prozent und ändert sich nur alle fünf Sekunden", range && held, $"größter Sprung {jump} %");
        Check("Flauten dauern anderthalb bis gut drei Minuten", shortest * 5 >= 85 && longest * 5 <= 240, $"{shortest * 5} bis {longest * 5} s");
        Check("Windphasen dauern vier bis zehn Minuten", shortestBlow * 5 >= 240 && longestBlow * 5 <= 620, $"{shortestBlow * 5} bis {longestBlow * 5} s");
        Check("Jede Karte hat ihren eigenen Wind", Enumerable.Range(0, 50).Select(s => string.Join(",", Enumerable.Range(0, 40).Select(i => WindRules.At(s, i * 400)))).Distinct().Count() == 50);
        Check("Ertrag nach Abstand", WindRules.YieldAt(2, 12) == 40 && WindRules.YieldAt(7, 12) == 70 && WindRules.YieldAt(12, 12) == 100 && WindRules.YieldAt(double.MaxValue, 12) == 100);
    }

    /// <summary>Wohnstadt an 42 Windrädern: Nachts braucht sie halb so viel und oft weht mehr als im Schnitt. Trotzdem wächst sie nur, so weit der Wind auf Dauer reicht.</summary>
    static void Night(Checker Check)
    {
        var w = new World(120, 90, 1, null, [City.Square(100, 27, new(2, CityTypes.Find("wohnstadt")!, 12_000, 200_000, 40, 360))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 1_000_000 };
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries }) w.Learn(t);
        while (w.LevelOf(Upgrade.CableCapacity) < 8 && w.TryBuy(Upgrade.CableCapacity)) { }
        for (int i = 0; i < 42; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 12 * (i % 7), 4 + 12 * (i / 7));
        for (int r = 0; r < 6; r++) Wire(w, 3, 6 + 12 * r, 90, 6 + 12 * r);
        Wire(w, 90, 1, 90, 88); Wire(w, 90, 30, 99, 30);
        w.Step(); var c = w.City; int steady = w.Turbines.Sum(t => t.MaxKw) * WindRules.CountPercent / 100, wrong = 0, low = int.MaxValue, high = 0;
        for (int n = 1; c.DayKw < steady - 7_000; n++) c.SetSteps(n);
        for (int t = 0; t < 4 * World.DayTicks; t++) { w.Step(); if (!c.FullyLit) continue; if (c.CableShort) wrong++; (low, high) = (Math.Min(low, c.ReachKw), Math.Max(high, c.ReachKw)); }
        Check("Wohnstadt am Wind wächst auch nachts nicht über die Dauerleistung hinaus", c.DayKw <= steady && c.DayKw >= steady - 5_000, $"{c.DayKw} von {steady} kW");
        Check("Schwacher Wind heißt nicht, dass ein Kabel voll ist, und die Anzeige springt nicht mit ihm", wrong == 0 && high - low < 3_000, $"{wrong} Ticks, reicht für {low} bis {high} kW");
        // Zwei Städte an Wind und Kohle: In der Flaute darf die zweite nicht mitzählen, was die erste schon als Reserve hat
        var flat = CityTypes.Find("kleinstadt")! with { EveningPercent = 100, NightPercent = 100 };
        w = new World(160, 90, 1, null, [City.Square(100, 27, new(2, flat, 12_000, 200_000, 40, 360)), City.Square(130, 27, new(2, flat, 12_000, 200_000, 40, 360))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 1_000_000 };
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries }) w.Learn(t);
        while (w.LevelOf(Upgrade.CableCapacity) < 8 && w.TryBuy(Upgrade.CableCapacity)) { }
        for (int i = 0; i < 14; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 12 * (i % 7), 4 + 12 * (i / 7));
        for (int r = 0; r < 2; r++) Wire(w, 3, 6 + 12 * r, 90, 6 + 12 * r);
        Wire(w, 90, 1, 90, 88); Wire(w, 90, 24, 133, 24); Wire(w, 103, 24, 103, 26); Wire(w, 133, 24, 133, 26);
        for (int i = 0; i < 2; i++) { Put<Plant>(w, EntityKind.Plant2, 94, 50 + 6 * i, Dir.West); Wire(w, 91, 51 + 6 * i, 93, 51 + 6 * i); }
        (low, high) = (int.MaxValue, 0); var b = w.Cities[1];
        for (int t = 0; t < 2 * World.DayTicks; t++)
        {
            if (t % 20 == 0) foreach (var x in w.Cities) x.SetSteps(10);
            Fuel(w); w.Step(); if (t > 5 && b.FullyLit) (low, high) = (Math.Min(low, b.ReachKw), Math.Max(high, b.ReachKw));
        }
        Check("Zwei Städte an Wind und Kohle: Auch für die zweite springt die Anzeige nicht", high > 0 && high - low < 3_000, $"reicht für {low} bis {high} kW");
    }

    // ---- Tabellen ----

    static void Recipes(Checker Check)
    {
        bool sums = true, first = true, room = true;
        foreach (var s in WorksSpec.All)
            foreach (var r in s.Recipes)
                for (int i = 0; i < r.In.Length; i++)
                {
                    sums &= Enumerable.Range(0, r.Steps).Sum(k => r.Takes(i, k)) == r.In[i].Count;
                    first &= r.Takes(i, 0) > 0;
                    room &= Enumerable.Range(0, r.Steps).Max(k => r.Takes(i, k)) <= r.In[i].Room;
                }
        Check("Rezepte: Die Schritte verbrauchen zusammen genau die Teile", sums);
        Check("Rezepte: Ohne ein Teil jeder Sorte beginnt nichts", first);
        Check("Rezepte: Was ein Schritt braucht, passt hinein", room);
        Check("Jedes Gebäude hat einen Preis und eine Größe", Enum.GetValues<EntityKind>().Where(k => k != EntityKind.City).All(k => World.SizeOf(k) is >= 1 and <= 5 && (World.NeedsPiece(k) ? World.PriceOf(k, 3) == 0 : k is EntityKind.Belt or EntityKind.Splitter or EntityKind.Crossing or EntityKind.Cable or EntityKind.Pole or EntityKind.GridStation or EntityKind.GridTower || World.PriceOf(k, 3) > World.PriceOf(k, 0))));
    }

    // ---- Erze ----

    static void Ores(Checker Check, int maps)
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); int least = int.MaxValue, farthest = 0; object sync = new();
        long ticks = System.Diagnostics.Stopwatch.GetTimestamp();
        Parallel.For(1, maps + 1, seed =>
        {
            var map = MapGenerator.Generate(seed, Biomes.All[seed % 3], MapSettings.Region(seed));
            var before = (Terrain[])map.Cells.Clone();
            var twin = MapGenerator.Generate(seed, Biomes.All[seed % 3], MapSettings.Region(seed));
            var w = new World(map); var again = new World(twin);
            var cells = new Dictionary<ItemType, List<(int x, int y)>>();
            for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++)
            {
                var ore = w.OreAt(x, y);
                if (ore != again.OreAt(x, y)) { bad.Add($"{seed}: zweimal erzeugt, zweimal anders"); return; }
                var old = before[y * w.Width + x];
                if (ore is ItemType.None or ItemType.Coal) continue;
                if (old != Terrain.Meadow) { bad.Add($"{seed}: Erz auf {old}"); return; }
                if (w.At(x, y) != null) { bad.Add($"{seed}: Erz unter der Stadt"); return; }
                if (!cells.TryGetValue(ore, out var list)) cells[ore] = list = [];
                list.Add((x, y));
            }
            foreach (var ore in OreRules.All.Where(o => o.FromCity <= 2)) // Öl prüft OilTests
            {
                if (!cells.TryGetValue(ore.Item, out var list)) { bad.Add($"{seed}: kein {ore.Item}"); return; }
                foreach (var c in w.Cities.Skip(1))
                {
                    var near = list.Where(p => Away(c, p.x, p.y) <= OreRules.Farthest + 20).ToList();
                    int plots = Plots(near);
                    if (plots < 8) bad.Add($"{seed}: {c.Name} hat nur Platz für {plots} Minen auf {ore.Item}");
                    lock (sync) { least = Math.Min(least, plots); if (near.Count > 0) farthest = Math.Max(farthest, near.Min(p => Away(c, p.x, p.y))); }
                }
            }
            if (cells.Values.Any(l => l.Any(p => w.Cities.Any(c => Away(c, p.x, p.y) < 12)))) bad.Add($"{seed}: Erz zu nah an einer Stadt");
        });
        Check("Jede Stadt ab der zweiten hat Eisen, Kupfer, Lithium und Quarzsand in der Gegend", bad.IsEmpty, $"{maps} Karten, mindestens {least} Minen, höchstens {farthest * 5} m weit, {(System.Diagnostics.Stopwatch.GetTimestamp() - ticks) / (double)System.Diagnostics.Stopwatch.Frequency:0} s. {string.Join(" | ", bad.Take(5))}");

        static int Away(City c, int x, int y) => Math.Max(0, Math.Max(c.X - x, x - c.X - c.Layout.Width + 1)) + Math.Max(0, Math.Max(c.Y - y, y - c.Y - c.Layout.Height + 1));
        static int Plots(List<(int x, int y)> cells)
        {
            var left = cells.ToHashSet(); int n = 0;
            foreach (var (x, y) in cells)
            {
                (int, int)[] four = [(x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1)];
                if (four.All(left.Contains)) { foreach (var p in four) left.Remove(p); n++; }
            }
            return n;
        }

        var w = Small();
        w.PutOre(ItemType.IronOre, 10, 10, 2); w.PutOre(ItemType.CopperOre, 20, 10, 2); w.PutOre(ItemType.Lithium, 30, 10, 2); w.PutOre(ItemType.IronOre, 40, 10, 2); w.PutOre(ItemType.CopperOre, 41, 10, 1);
        Check("Eine Mine fördert, wovon am meisten unter ihr liegt", w.OreUnder(40, 10) == (ItemType.IronOre, 3) && w.OreUnder(20, 10) == (ItemType.CopperOre, 4));
        Check("Lithium geht erst mit den Batterien", !w.Fits(EntityKind.Miner, 30, 10) && w.Fits(EntityKind.Miner, 10, 10));
        var plain = new World(60, 40, 1); plain.PutOre(ItemType.IronOre, 10, 10, 2);
        Check("Ohne Forschung kann man Erz nicht abbauen", !plain.Fits(EntityKind.Miner, 10, 10) && plain.OreAt(10, 10) == ItemType.IronOre && !plain.CanMine(10, 10));
        var m = Put<Miner>(w, EntityKind.Miner, 10, 10); m.OwnPower = true; long coal = w.CoalMined;
        Put<Belt>(w, EntityKind.Belt, 12, 11);
        Go(w, 400);
        Check("Eisenmine legt Eisenerz aufs Band und zählt nicht als Kohle", w.CoalMined == coal && w.MadeOf(ItemType.IronOre) >= 8 && w.Belts[0].Items[0].Type == ItemType.IronOre, $"{w.MadeOf(ItemType.IronOre)} Stück");
    }

    // ---- Fertigung ----

    /// <summary>Kraftwerk mit Mast, das alles in der Nähe versorgt.</summary>
    static void Power(World w, int x, int y) { Put<Plant>(w, EntityKind.Plant, x, y); Put<Pole>(w, EntityKind.Pole, x + 3, y - 1); }

    static void Line(Checker Check)
    {
        {   // Schmelzofen allein
            var w = Small(); var f = Put<Works>(w, EntityKind.Furnace, 20, 20); Power(w, 16, 24);
            Put<Belt>(w, EntityKind.Belt, 23, 22); for (int i = 24; i < 40; i++) Put<Belt>(w, EntityKind.Belt, i, 22);
            Check("Schmelzofen nimmt Erz und Kohle nur von hinten", f.TryInsert(w, ItemType.IronOre, Dir.West, 0, 0) && f.TryInsert(w, ItemType.Coal, Dir.West, 0, 0) && !f.TryInsert(w, ItemType.Coal, Dir.North, 0, 0) && !f.TryInsert(w, ItemType.IronOre, Dir.East, 0, 0));
            Check("Anderes nimmt er nicht", !f.TryInsert(w, ItemType.CopperOre, Dir.West, 0, 0) && !f.TryInsert(w, ItemType.Dust, Dir.West, 0, 0) && !f.TryInsert(w, ItemType.Steel, Dir.West, 0, 0));
            long steel = 0; int ticks = 20 * 120; double low = 9, high = 0;
            for (int i = 0; i < ticks; i++)
            {
                Fuel(w); while (f.TryInsert(w, ItemType.IronOre, Dir.West, 0, 0)) { }
                while (f.TryInsert(w, ItemType.Coal, Dir.West, 0, 0)) { }
                if (w.Belts[^1].Count > 0) { w.Belts[^1].Count = 0; steel++; }
                w.Step();
                if (i > 1200) { low = Math.Min(low, w.RateOf(f)); high = Math.Max(high, w.RateOf(f)); }
            }
            Check("Die Anzeige springt nicht, wenn er gleichmäßig läuft", high - low < 0.01, $"{low:0.00} bis {high:0.00}");
            Check("Ein Schmelzofen macht 1 Stahl je Sekunde", Math.Abs(w.MadeOf(ItemType.Steel) - 120) <= 3 && steel > 95, $"{w.MadeOf(ItemType.Steel)} in 120 s");
            Check("Drei Erz und ein Stück Kohle geben zwei Stahl", w.UsedOf(ItemType.IronOre) * 2 == w.MadeOf(ItemType.Steel) * 3 && w.UsedOf(ItemType.Coal) * 2 == w.MadeOf(ItemType.Steel));
            Check("Anzeige stimmt", Math.Abs(w.RateOf(f) - 1) < 0.05 && Math.Abs(World.MaxRateOf(f.Recipe) - 1) < 1e-9, $"{w.RateOf(f):0.00}");
            f.Stock[(int)ItemType.Coal] = 0; Go(w, 200, () => Fuel(w));
            Check("Ohne Kohle steht er und sagt, was fehlt", !f.Working && f.Missing().SequenceEqual([ItemType.Coal]));
        }
        {   // Ein Generator dauert eine Minute, so lange zählt der Strom
            var w = Small(); w.CountBuilt(EntityKind.Turbine); for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
            var g = Put<Works>(w, EntityKind.GeneratorWorks, 20, 20); Power(w, 16, 24); double least = 9;
            for (int i = 0; i < 20 * 180; i++) { Fuel(w); foreach (var t in new[] { ItemType.Steel, ItemType.CopperOre }) while (g.TryInsert(w, t, Dir.West, 0, 0)) { } g.Output = 0; w.Step(); if (i > 100) least = Math.Min(least, w.RateOf(g) * 60); }
            Check("Ein neues Generatorwerk zeigt nicht minutenlang null", least > 0.95 && w.MadeOf(ItemType.Generator) >= 2, $"{least:0.00} je Minute");
        }
        {   // Ganze Linie aus der Tabelle: 3 Eisen, 1 Kohle, 1 Kupfer, 1 Ofen, 1 Halle geben alle zwei Minuten ein Windrad
            var w = Chain(out var hall);
            Go(w, 20 * 120, () => Fuel(w)); long after = w.Tick; int before = hall.YardCount;
            Go(w, 20 * 60 * 20, () => { Fuel(w); if (hall.YardCount > 8) { w.GivePieces(EntityKind.Turbine, hall.Yard[1]); hall.Yard[1] = 0; } });
            long built = w.BuiltOf(EntityKind.Turbine);
            Check("Drei Eisen-, eine Kohle- und eine Kupfermine geben alle zwei Minuten ein Windrad", built is >= 10 and <= 11, $"{built} in 22 Minuten");
            Check("Kein Teil geht verloren oder entsteht aus dem Nichts", Lost(w) is null, Lost(w) ?? "");
            Go(w, 20 * 60 * 30, () => Fuel(w));
            Check("Voller Hof hält die Halle an", hall.YardCount == WorksSpec.YardRoom && !hall.Working && hall.Full);
            long made = w.MadeOf(ItemType.IronOre); Go(w, 20 * 60, () => Fuel(w));
            Check("Dann staut es sich bis zu den Minen", w.MadeOf(ItemType.IronOre) == made);
            Check("Buch stimmt auch im Stau", Lost(w) is null, Lost(w) ?? "");
        }
        {   // Halle wählt selbst
            var w = Small(); var hall = Put<Works>(w, EntityKind.Hall, 20, 20); Power(w, 16, 25);
            void Feed(ItemType t) { while (hall.TryInsert(w, t, Dir.West, 0, 0)) { } }
            Go(w, 20 * 61, () => { Fuel(w); Feed(ItemType.Steel); Feed(ItemType.CopperOre); });
            Check("Aus Stahl und Kupfer wird ein kleines Windrad", w.BuiltOf(EntityKind.Turbine) == 1 && w.BuiltOf(EntityKind.Turbine2) == 0 && w.UsedOf(ItemType.Steel) is >= 120 and < 126, $"{w.UsedOf(ItemType.Steel)} Stahl");
            long small = w.BuiltOf(EntityKind.Turbine);
            Go(w, 20 * 125, () => { Fuel(w); Feed(ItemType.Steel); Feed(ItemType.CopperOre); Feed(ItemType.Generator); Feed(ItemType.Blade); });
            Check("Mit Generator und Blättern wird das große daraus, angefangenes erst fertig", w.BuiltOf(EntityKind.Turbine) == small + 1 && w.BuiltOf(EntityKind.Turbine2) == 1 && w.UsedOf(ItemType.Generator) >= 1 && w.UsedOf(ItemType.Blade) >= 3, $"{w.BuiltOf(EntityKind.Turbine)} kleine, {w.BuiltOf(EntityKind.Turbine2)} große");
        }
        {   // Freischaltung
            var w = Small();
            Check("Große Teile erst nach zehn Windrädern", w.StateOf(EntityKind.GeneratorWorks) == BuildState.Hidden && w.StateOf(EntityKind.Turbine2) == BuildState.Hidden);
            w.CountBuilt(EntityKind.Turbine);
            Check("Nach dem ersten sieht man sie grau", w.StateOf(EntityKind.RotorWorks) == BuildState.Locked);
            for (int i = 0; i < 9; i++) w.CountBuilt(EntityKind.Turbine);
            Check("Nach zehn sind sie frei", w.StateOf(EntityKind.RotorWorks) == BuildState.Free && w.StateOf(EntityKind.Turbine2) == BuildState.Free);
            var fresh = new World(60, 40, 1);
            Check("Am Anfang ist von all dem nichts zu sehen", WorksSpec.All.All(s => fresh.StateOf(s.Kind) == BuildState.Hidden) && fresh.StateOf(EntityKind.Turbine) == BuildState.Hidden && fresh.StateOf(EntityKind.Battery) == BuildState.Hidden);
        }
    }

    /// <summary>Die Linie aus dem Entwurf, mit echten Bändern: Eisen und Kohle auf einem Band in den Ofen, Stahl und Kupfer in die Halle.</summary>
    internal static World Chain(out Works hall)
    {
        var w = Small(steady: false); // ein Spielstand kennt nur die echten Stadtarten
        for (int i = 0; i < 3; i++) w.PutOre(ItemType.IronOre, 10 + 3 * i, 20, 2);
        w.PutCoal(19, 20, 2); w.PutOre(ItemType.CopperOre, 30, 27, 2);
        foreach (int x in new[] { 10, 13, 16, 19 }) Put<Miner>(w, EntityKind.Miner, x, 20, Dir.South);
        for (int x = 10; x < 24; x++) Put<Belt>(w, EntityKind.Belt, x, 22);
        Put<Works>(w, EntityKind.Furnace, 24, 21);             // Ausgang bei 27, 23
        for (int x = 27; x < 34; x++) Put<Belt>(w, EntityKind.Belt, x, 23);
        hall = Put<Works>(w, EntityKind.Hall, 34, 22);
        Put<Miner>(w, EntityKind.Miner, 30, 27, Dir.East); // Ausgang bei 32, 28
        Put<Belt>(w, EntityKind.Belt, 32, 28, Dir.North); for (int y = 27; y > 25; y--) Put<Belt>(w, EntityKind.Belt, 32, y, Dir.North);
        Put<Belt>(w, EntityKind.Belt, 32, 25); Put<Belt>(w, EntityKind.Belt, 33, 25);
        Put<Plant>(w, EntityKind.Plant, 28, 17); foreach (var (x, y) in new[] { (29, 21), (33, 20), (12, 18), (18, 18), (25, 19), (29, 25) }) Put<Pole>(w, EntityKind.Pole, x, y);
        return w;
    }

    internal static long Found(World w, ItemType t)
    {
        long n = w.UsedOf(t);
        foreach (var b in w.Belts.Concat<Entity>(w.Splitters).Concat(w.Crossings)) foreach (var i in World.ItemsOn(b)) if (i.Type == t) n++;
        foreach (var m in w.Factories) n += m.StockOf(t) + (m.Recipe.Out == t ? m.Output : 0);
        foreach (var m in w.Miners) if (m.Ore == t) n += m.Output;
        foreach (var f in w.FreightYards) n += f.TroughOf(t) + f.WagonOf(t);
        return n + w.Realm.Depot.CameOf(t);
    }

    /// <summary>Jedes Teil muss irgendwo sein: auf einem Band, in einem Gebäude oder verbraucht. Kohle zählt nicht mit.</summary>
    internal static string? Lost(World w)
    {
        foreach (var t in new[] { ItemType.IronOre, ItemType.CopperOre, ItemType.Steel, ItemType.Generator, ItemType.Blade, ItemType.Lithium, ItemType.Cell })
        {
            long there = Found(w, t);
            if (there != w.MadeOf(t)) return $"{t}: hergestellt {w.MadeOf(t)}, gefunden {there}";
        }
        return null;
    }

    // ---- Netz ----

    static void Grid(Checker Check)
    {
        {
            var w = Small(18_000); var c = w.City; c.SetSteps(c.MaxSteps);
            var t = Put<Turbine>(w, EntityKind.Turbine, 40, 29); Wire(w, 42, 30, c.X - 1, 30);
            Until(w, p => p > 60); Go(w, 2);
            Check("Ein Windrad gibt Strom nach der Windstärke", t.AvailableKw == 5_000 * w.WindPercent / 100 && t.LoadKw <= t.AvailableKw && t.LoadKw > t.AvailableKw - c.StepKw && c.SuppliedKw > 0, $"{t.LoadKw} kW bei {w.WindPercent} %");
            Until(w, WindRules.IsCalm); Go(w, 2);
            Check("In der Flaute steht nicht da, dass noch Strom frei wäre", w.FreeKw <= w.Turbines.Sum(t => t.AvailableKw) && w.SpareKw > w.FreeKw, $"frei {w.FreeKw}, auf Dauer {w.SpareKw}");
            Check("In der Flaute kaum etwas", t.LoadKw <= 400 && t.AvailableKw <= 400, $"{t.AvailableKw} kW");
            var p = Put<Plant>(w, EntityKind.Plant2, 30, 40); Wire(w, 34, 41, 42, 31);
            Until(w, x => x > 60); Go(w, 200, () => Fuel(w));
            int coal = p.LoadKw, wind = t.LoadKw;
            Check("Wind geht vor Kohle", wind == t.AvailableKw && coal > 0 && w.PlantsKw == wind + coal && c.FullyLit, $"Wind {wind}, Kohle {coal}");
            Until(w, WindRules.IsCalm); Go(w, 2, () => Fuel(w));
            Check("In der Flaute springt Kohle ein", c.FullyLit && p.LoadKw > coal, $"{p.LoadKw} kW");
        }
        {   // Kette: Strom läuft durch Windräder hindurch, die freie Strecke fängt dabei nicht neu an
            int Loss(bool through)
            {
                var w = Small(5_000, 160); var c = w.City; c.SetSteps(c.MaxSteps);
                var p = Put<Plant>(w, EntityKind.Plant, 4, 29); Wire(w, 7, 30, c.X - 1, 30);
                foreach (int x in new[] { 40, 70, 100 })
                {
                    if (!through) continue;
                    for (int i = 0; i < 2; i++) w.Remove(x + i, 30);
                    Put<Turbine>(w, EntityKind.Turbine, x, 30);
                }
                w.JumpTo(Still(w)); Go(w, 5, () => Fuel(w));
                return w.LossKw + (c.FullyLit && w.WindKw == 0 ? 0 : 100_000);
            }
            int plain = Loss(false), chained = Loss(true);
            Check("Windräder in der Leitung sparen keinen Verlust", plain > 100 && Math.Abs(plain - chained) <= plain / 10 + 15, $"ohne {plain} kW, durch drei Windräder {chained} kW");
        }
        {   // Kabel hinter einem Windrad steht unter Spannung, ein Mast daneben bekommt Strom aus dem ganzen Netz
            var w = Small(); var p = Put<Plant>(w, EntityKind.Plant, 10, 29); Wire(w, 13, 30, 29, 30);
            var t = Put<Turbine>(w, EntityKind.Turbine, 30, 30); Put<Pole>(w, EntityKind.Pole, 33, 33); var f = Put<Works>(w, EntityKind.Furnace, 34, 34);
            w.JumpTo(Still(w)); Go(w, 5, () => Fuel(w));
            Check("Mast am Windrad bekommt auch Strom vom Kraftwerk dahinter", f.Power == 100 && p.LoadKw > 0 && w.FactoryKw == 500, $"{f.Power} %");
            p.Coal = 0; Go(w, 20 * 20); Until(w, x => x > 50); Go(w, 5);
            Check("Und ohne Kohle vom Wind allein", f.Power == 100 && p.LoadKw == 0, $"{f.Power} %");
        }
        {   // Abstand
            var w = Small(); var a = Put<Turbine>(w, EntityKind.Turbine, 20, 20); Go(w, 1); int alone = a.MaxKw;
            var b = Put<Turbine>(w, EntityKind.Turbine, 26, 20); Go(w, 1);
            Check("Zu nah nehmen sie sich Wind weg", alone == 5_000 && a.YieldPercent == 64 && b.YieldPercent == 64 && a.MaxKw == 3_200 && w.YieldAt(EntityKind.Turbine, 38, 20) == 100, $"{a.YieldPercent} %");
            w.Remove(26, 20); Go(w, 1);
            Check("Nach dem Abbau weht es wieder voll", a.YieldPercent == 100);
            w.Money = 1_000_000_000; while (w.TryBuy(Upgrade.Plant1)) { } Go(w, 1); bool other = a.MaxKw == 5_000; while (w.TryBuy(Upgrade.Wind)) { } Go(w, 1);
            Check("Windräder haben ihr eigenes Upgrade", other && a.MaxKw == 15_000 && w.TurbineKwOf(EntityKind.Turbine2) == 30_000);
        }
        {   // Die Vorschau verspricht genau, was danach passiert, auch für Geplantes
            int wrong = 0, steal = 0, free = 0, near = 0; string first = "";
            for (int seed = 1; seed <= 30; seed++)
            {
                var r = new Random(seed); var w = Small(); w.GivePieces(EntityKind.Turbine, 0);
                for (int i = 0; i < 25; i++)
                {
                    var k = r.Next(3) == 0 ? EntityKind.Turbine2 : EntityKind.Turbine; int x = r.Next(4, 60), y = r.Next(4, 50);
                    if (!w.Fits(k, x, y)) continue;
                    var (yield, steals) = w.WindPreview(k, x, y); var before = w.Turbines.ToDictionary(t => t, t => t.YieldPercent);
                    var t = Put<Turbine>(w, k, x, y); Go(w, 1); bool lost = before.Any(b => b.Key.YieldPercent < b.Value);
                    if (steals) steal++; else if (yield < 100) near++; else free++;
                    if (yield == t.YieldPercent && steals == lost) continue;
                    wrong++; if (first == "") first = $"Karte {seed}, {k} {x},{y}: {yield} statt {t.YieldPercent}, {steals} statt {lost}";
                }
            }
            Check("Die Vorschau beim Hinstellen stimmt mit dem Ergebnis überein", wrong == 0 && steal > 50 && free > 20 && near > 5, $"{steal} nehmen Wind weg, {near} stehen nur selbst schlechter, {free} frei, {wrong} falsch {first}");
            var plan = Small(); plan.Player.X = 20; plan.Player.Y = 28; bool two = plan.TryPlan(EntityKind.Turbine, 20, 20, Dir.East) && plan.TryPlan(EntityKind.Turbine, 24, 20, Dir.East);
            Check("Auch Geplantes zählt, aber nur, wenn es wirklich verliert", two && plan.Turbines.Count == 0 && plan.WindPreview(EntityKind.Turbine, 20, 26).steals == false && plan.WindPreview(EntityKind.Turbine, 20, 23).steals && plan.WindPreview(EntityKind.Turbine, 20, 23).yield < 100, $"{two} {plan.WindPreview(EntityKind.Turbine, 20, 26)} {plan.WindPreview(EntityKind.Turbine, 20, 23)}");
        }
        {   // Wachstum mit Wind
            var w = Small(60_000); var c = w.City; int start = c.Steps;
            for (int i = 0; i < 12; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 12 * (i % 6), 14 + 14 * (i / 6));
            for (int x = 4; x < c.X; x++) w.TryPlace(EntityKind.Cable, x, 16, Dir.East); for (int y = 16; y < 31; y++) w.TryPlace(EntityKind.Cable, c.X - 2, y, Dir.East); w.TryPlace(EntityKind.Cable, c.X - 1, 30, Dir.East);
            for (int x = 4; x < c.X - 1; x++) w.TryPlace(EntityKind.Cable, x, 30, Dir.East);
            Go(w, 20 * 60 * 150);
            int counted = 12 * 5_000 * WindRules.CountPercent / 100;
            Check("Eine Stadt wächst auch nur mit Wind, aber nicht über das hinaus, was er auf Dauer trägt", c.DemandKw > c.KwAt(start) + 3_000 && c.DemandKw <= counted + 2 * c.StepKw + 1_500, $"{c.DemandKw} kW, dauerhaft zählen {counted} kW");
        }
        foreach (var (name, sand, batteries) in new[] { ("Batterie", 0, 1), ("Sandspeicher", 1, 0) })
        {   // So hat es Veith am 31.12.2026 entschieden, die Regel steht in docs/fabrik.md. Mit Sonne im Netz ist es anders, siehe LullTests
            var w = LullTests.Build(new(1, 0, sand, batteries, 20, 0, 0, "", 2)); var c = w.City; int start = c.DayKw, dark = 0;
            Go(w, World.DayTicks); int grown = c.DayKw, counted = w.Turbines.Sum(t => t.MaxKw) * 23 / 100;
            for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (WindRules.IsCalm(w.WindPercent) && !c.Lit) dark++; }
            Check($"Nur Wind und ein Speicher ({name}): Die Stadt wächst bis zu 23 % der Windleistung, auch wenn sie dann in der Flaute dunkel wird", start < 5_000 && grown >= counted * 3 / 4 && c.DayKw <= counted && dark > 1_000, $"{start} auf {grown} kW, es zählen {counted} kW, {dark} dunkle Ticks in Flauten");
        }
        {   // Übriger Wind wird verkauft und versorgt Labore
            var w = Small(); var c = w.City; var t = new[] { 10, 24, 38 }.Select(x => Put<Turbine>(w, EntityKind.Turbine, x, 29)).ToArray(); Wire(w, 12, 30, c.X - 1, 30); for (int x = 12; x < c.X; x++) w.TryPlace(EntityKind.Cable, x, 30, Dir.East);
            Until(w, x => x > 60); long before = w.SurplusIncome; Go(w, 20 * 40);
            Check("Was keiner braucht, kauft das Netz", w.SurplusKw > 1_000 && w.SurplusIncome > before, $"{w.SurplusKw} kW");
            w.LabsFree = true; Put<Lab>(w, EntityKind.Lab, 24, 33); Put<Pole>(w, EntityKind.Pole, 27, 32); Until(w, x => x > 60); Go(w, 5);
            Check("Labore nehmen übrigen Wind, die Stadt behält ihren", w.LabKw > 1_000 && c.FullyLit && w.PlantsKw == w.FactoryKw + w.SuppliedKw + w.LabKw + w.LossKw, $"{w.LabKw} kW");
        }
    }

    // ---- Zwei Städte: Wer bekommt was, und was zählt für wen ----

    /// <summary>Breite Wiese mit einer Stadt in der Mitte und einer rechts, beide am Anfang ohne Kabel.</summary>
    internal static World Two(int seed, int goalA, int goalB, CityType? typeB = null)
    {
        City Town(int x, int goal, CityType? type) => City.Square(x, 27, CityPlans.Of(0, 1) with { GoalKw = goal, Type = (type ?? CityTypes.Small) with { EveningPercent = 100, NightPercent = 100 } });
        var map = new MapData(140, 60, seed, Biomes.Meadow) { Start = (4, 54) };
        var w = new World(140, 60, seed, map, [Town(60, goalA, null), Town(120, goalB, typeB)]) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries);
        return w;
    }
    /// <summary>Kohlekraftwerk direkt über der rechten Stadt.</summary>
    static Plant CoalAtB(World w, EntityKind kind = EntityKind.Plant2) { var p = Put<Plant>(w, kind, 121, kind == EntityKind.Plant2 ? 19 : 20, Dir.South); Wire(w, 122, 23, 122, 26); return p; }
    /// <summary>Leitung mit Windrädern links von der mittleren Stadt, alle mit vollem Wind.</summary>
    internal static void Park(World w, int turbines)
    {
        Wire(w, 1, 30, 59, 30);
        for (int i = 0; i < turbines; i++) { int x = 2 + 13 * (i % 4), row = i / 4; Put<Turbine>(w, EntityKind.Turbine, x + 6 * (row % 2), row == 0 ? 31 : row == 1 ? 18 : 43); if (row > 0) Wire(w, x + 6 * (row % 2), row == 1 ? 20 : 42, x + 6 * (row % 2), 30); }
    }

    static void Shared(Checker Check)
    {
        {   // Park, Batterie und Kohle an einem Kabel, das nicht für alle reicht
            var w = Two(1, 1_000, 36_000); var c = w.Cities[1]; c.SetSteps(c.MaxSteps); w.Remove(60, 27);
            for (int x = 1; x < 60; x++) w.TryPlace(EntityKind.Cable, x, 34, Dir.East);
            Wire(w, 59, 34, 80, 34); Wire(w, 80, 34, 119, 30);
            for (int i = 0; i < 6; i++) Put<Turbine>(w, EntityKind.Turbine, 2 + 12 * i, 35);
            var b = Put<Battery>(w, EntityKind.Battery, 100, 35); var near = Put<Plant>(w, EntityKind.Plant, 90, 30, Dir.South); w.TryPlace(EntityKind.Cable, 91, 33, Dir.East); var p = CoalAtB(w);
            void Full() { Fuel(w); b.Stored = BatteryRules.Capacity; }
            for (int i = 0; i < 40_000 && w.WindPercent < 80; i++) { Full(); w.Step(); }
            Full(); Go(w, 1);
            Check("An einem vollen Kabel geht erst der Wind, dann Batterie und Kohle", w.Turbines.Sum(t => t.AvailableKw) > w.CableMaxKw && w.WindKw > w.CableMaxKw - 100 && b.LoadKw + near.LoadKw < 100 && c.FullyLit, $"Wind {w.WindKw} von {w.Turbines.Sum(t => t.AvailableKw)}, Batterie {b.LoadKw}, Kohle davor {near.LoadKw}, an der Stadt {p.LoadKw}, Kabel {w.CableMaxKw}, {c.SuppliedKw} von {c.DemandKw}");
        }
        {   // Zwei Netze, die nichts miteinander zu tun haben
            var type = CityTypes.Drawn.First(t => t.Id == "rechenstadt"); int Growth(bool wind)
            {
                var w = Two(1, 40_000, 25_000, type); w.Cities[0].SetSteps(w.Cities[0].MaxSteps); if (wind) Park(w, 8);
                CoalAtB(w, EntityKind.Plant); int still = 0;
                for (int i = 0; i < 20 * 60 * 30; i++) { Fuel(w); if (i % 20 == 0) w.Cities[1].SetSteps(20); w.Step(); if (w.Cities[1].Limit == CityLimit.NoReserve) still++; }
                return still;
            }
            int alone = Growth(false), beside = Growth(true);
            Check("Starker Wind in einem Netz nimmt den Städten in einem anderen keine Reserve", alone == 0 && beside == 0, $"{alone} und {beside} Ticks ohne Reserve");
        }
        {   // Vertrag im Windnetz, neues Angebot im Kohlenetz
            var w = Two(1, 25_000, 25_000); var (a, c) = (w.Cities[0], w.Cities[1]); a.SetSteps(5); c.SetSteps(5); Park(w, 8); var b = Put<Battery>(w, EntityKind.Battery, 54, 31); CoalAtB(w);
            a.Offered = c.Offered = true; for (int i = 0; i < 40_000 && w.WindPercent < 60; i++) { Fuel(w); w.Step(); }
            b.Stored = BatteryRules.Capacity * 9 / 10; Go(w, 200, () => Fuel(w)); bool signed = w.TrySign(0);
            b.Stored = BatteryRules.Capacity * 4 / 10; Go(w, 100, () => Fuel(w));
            Check("Eine leere Batterie im Windnetz sperrt keinen Vertrag im Kohlenetz", signed && c.Offer is { Fits: true, Calm: true }, $"{signed} {c.Offer}");
        }
        {   // Jede Stadt zeigt die Zahlen ihres eigenen Netzes
            var w = Two(1, 25_000, 25_000); var (a, c) = (w.Cities[0], w.Cities[1]); a.SetSteps(5); c.SetSteps(5); Go(w, 2);
            bool none = a.NetFreeKw == w.FreeKw && !a.OnWind && !w.SameNet(a, c);
            Park(w, 8); CoalAtB(w, EntityKind.Plant); a.Offered = c.Offered = true; int wrong = 0, apart = 0, calmHere = 0, calmThere = 0; string first = "";
            for (int i = 0; i < 20 * 60 * 40; i++)
            {
                Fuel(w); w.Step(); bool ok = w.FreeKw == a.NetFreeKw + c.NetFreeKw && w.SpareKw == a.NetSpareKw + c.NetSpareKw && a.OnWind && !c.OnWind && a.NetFreeKw <= a.NetSpareKw;
                if (a.NetFreeKw != c.NetFreeKw) apart++;
                if (a.Offer is { } x && x.CalmShortKw > 0) calmHere++;
                if (c.Offer is { } y) { if (y.CalmShortKw > 0 || !y.Calm) calmThere++; if (!y.Fits && c.NetFreeKw >= y.NeedKw) ok = false; }
                if (!ok) { wrong++; if (first == "") first = $"Tick {i}: frei {w.FreeKw} = {a.NetFreeKw} + {c.NetFreeKw}, Dauer {w.SpareKw} = {a.NetSpareKw} + {c.NetSpareKw}, {a.Offer} {c.Offer}"; }
            }
            Check("Jede Stadt rechnet mit ihrem eigenen Netz", none && wrong == 0 && apart > 1000 && calmHere > 1000 && calmThere == 0, $"{wrong} falsch, {calmHere} Ticks Mangel bei Flaute im Windnetz, {calmThere} im Kohlenetz {first}");
        }
        {   // Zwei Kraftwerke, eins nur am Mast. Es soll die Fabrik übernehmen, damit das andere ganz für die Stadt da ist
            var w = Small(90_000); var c = w.City; c.SetSteps(c.MaxSteps); Learn(w, Tech.Batteries, Tech.ElectricFurnace); int y = 30; for (int i = 0; i < 8; i++) w.TryBuy(Upgrade.CableCapacity);
            var b = Put<Plant>(w, EntityKind.Plant2, 10, y - 1); Wire(w, 14, y, c.X - 1, y); Put<Pole>(w, EntityKind.Pole, 30, y + 1);
            var a = Put<Plant>(w, EntityKind.Plant2, 32, y + 2); var f = Put<Works>(w, EntityKind.ElectricFurnace, 27, y + 3); Fuel(w); Go(w, 20 * 60, () => Fuel(w));
            Check("Ein Kraftwerk am Mast nimmt dem an der Stadt die Fabrik ab", !a.ReachesCity && b.ReachesCity && f.Power == 100 && a.LoadKw == w.FactoryKw && b.LoadKw >= w.MaxKwOf(b.Kind) - c.StepKw && b.LoadKw == c.SuppliedKw + w.LossKw,
                $"am Mast {a.LoadKw} von {a.AvailableKw}, an der Stadt {b.LoadKw} von {b.AvailableKw}, Fabrik {w.FactoryKw}, Stadt {c.SuppliedKw} von {c.DemandKw}");
        }
        {   // Ein volles Kabel zum Mast bremst die Stadt nebenan, weil das andere Kraftwerk den Rest der Fabrik tragen muss
            foreach (bool own in new[] { false, true }) // das Kraftwerk am vollen Kabel hat dazu eine eigene, satte Stadt
            {
                City Town(int x, int y, int goal) => City.Square(x, y, CityPlans.Of(0, 1) with { GoalKw = goal, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } });
                var w = new World(90, 60, 1, new MapData(90, 60, 1, Biomes.Meadow) { Start = (4, 54) }, own ? [Town(12, 8, 5_000), Town(78, 27, 60_000)] : [Town(78, 27, 60_000)]) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500 };
                Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace); foreach (var q in w.Cities) q.SetSteps(q.MaxSteps); var c = w.Cities[^1];
                var s = Put<Plant>(w, EntityKind.Plant2, 4, 29); Wire(w, 4 + s.Size, 30, 19, 30); foreach (int x in new[] { 20, 28, 36 }) Put<Pole>(w, EntityKind.Pole, x, 30);
                if (own) for (int cy = 29; w.At(14, cy) is not City; cy--) Put<Cable>(w, EntityKind.Cable, 14, cy);
                foreach (var (x, fy) in new[] { (19, 26), (19, 33), (26, 26), (26, 33) }) Put<Works>(w, EntityKind.ElectricFurnace, x, fy);
                var t = Put<Plant>(w, EntityKind.Plant2, 38, 29); Wire(w, 38 + t.Size, 30, c.X - 1, 30); Go(w, 20 * 90, () => Fuel(w));
                var tight = w.CableAt(10, 30)!; // vor dem Abzweig zur eigenen Stadt
                Check($"Volles Kabel zum Mast bremst die Stadt nebenan und zeigt es{(own ? ", auch mit eigener satter Stadt" : "")}", tight.State == CableState.Strained && w.CableAt(60, 30)!.State == CableState.Flowing && s.LimitNow == (own ? PlantLimit.CableFull : PlantLimit.NoCity) && !c.FullyLit && (!own || w.City.FullyLit),
                    $"Kabel {tight.LoadKw} {tight.State}, {s.LoadKw} von {s.AvailableKw} {s.LimitNow}, daneben {t.LoadKw} von {t.AvailableKw} {t.LimitNow}, Stadt {c.SuppliedKw} von {c.DemandKw}");
            }
        }
        {   // Der Verlust einer Leitung, die nur zu Masten führt, geht eine Stadt in einem anderen Netz nichts an
            var w = Small(90_000); var c = w.City; c.SetSteps(c.MaxSteps); Learn(w, Tech.Batteries, Tech.ElectricFurnace);
            var b = Put<Plant>(w, EntityKind.Plant2, 60, 29); Wire(w, 60 + b.Size, 30, c.X - 1, 30);
            var far = Put<Plant>(w, EntityKind.Plant2, 4, 49); Wire(w, 4 + far.Size, 50, 69, 50); Put<Pole>(w, EntityKind.Pole, 70, 50); var f = Put<Works>(w, EntityKind.ElectricFurnace, 71, 52);
            Go(w, 20 * 60, () => Fuel(w)); var line = w.CableAt(30, 50)!.Line; int lost = w.CableAt(70, 30)!.Line.LossKw;
            Check("Verlust auf dem Weg zu fremden Masten trägt nicht die Stadt", f.Power == 100 && line.LossKw > 0 && b.LoadKw == c.SuppliedKw + lost, $"{line.LossKw} kW Verlust nebenan, Kraftwerk {b.LoadKw}, Stadt {c.SuppliedKw} und {lost} auf ihrem Kabel");
        }
        {   // In der Pause Gebautes meldet noch nichts
            var w = Two(1, 5_000, 5_000); var t = Put<Turbine>(w, EntityKind.Turbine, 20, 20); bool before = t.HasUse; Go(w, 1); bool lonely = t.HasUse; Wire(w, 22, 21, 59, 30); Go(w, 1);
            Check("Ob ein Windrad zu etwas führt, steht erst nach dem Rechnen fest", before && !lonely && t.HasUse, $"{before} {lonely} {t.HasUse}");
        }
        {   // Fällt der Vorrat unter die Hälfte, gilt das Angebot sofort nicht mehr, geladen oder nicht
            var w = Two(1, 25_000, 25_000); var a = w.Cities[0]; a.SetSteps(5); Park(w, 8); var b = Put<Battery>(w, EntityKind.Battery, 54, 31); a.Offered = true;
            int stale = 0, seen = 0;
            for (int i = 0; i < 20 * 60 * 60; i++) { w.Step(); if (a.Offer is not { } o) continue; seen++; if (o.Calm ? b.Level < 0.5 : b.Level > 0.531) stale++; } // beim Füllen erst mit etwas Abstand, siehe Store.Half
            Check("Angebote folgen dem Vorrat ohne Verzug", seen > 1000 && stale < seen / 1000, $"{stale} von {seen} Ticks veraltet"); // ein Tick Unterschied, wenn sie ihn gerade überschreitet
        }
    }

    // ---- Was „Reicht“ heißt ----

    static void Deals(Checker Check, int rounds)
    {
        int signed = 0, broken = 0, lost = 0; string worst = "";
        var all = new List<string>();
        for (int seed = 1; seed <= rounds; seed++)
        {
            var r = new Random(seed); int turbines = r.Next(5, 13), batteries = r.Next(0, 5); bool coal = r.Next(4) == 0;
            var w = Two(seed, r.Next(2, 13) * 1000, 25_000); var a = w.Cities[0]; a.SetSteps(r.Next(1, a.MaxSteps)); Park(w, turbines);
            for (int i = 0; i < batteries; i++) Put<Battery>(w, EntityKind.Battery, 6 + 13 * i, 31);
            if (coal) { Put<Plant>(w, EntityKind.Plant, 40, 24, Dir.South); Wire(w, 41, 27, 41, 29); }
            a.Offered = true; a.Trust = r.Next(0, 2); int short1 = 0, since = -1, trust = 0, deals = 0; long fines = 0;
            for (int i = 0; i < 20 * 60 * 90; i++)
            {
                Fuel(w); w.Step();
                if (a.Offer is { Fits: true } && i % 97 == 0 && w.TrySign(0)) { deals++; trust = a.Trust; since = i; }
                if (a.Contract is { } v && v.SuppliedKw < v.Kw) short1++;
            }
            fines = w.Fines; signed += deals; if (fines > 0) broken++;
            all.Add($"{seed}: {turbines} Räder {batteries} Batterien {(coal ? "Kohle" : "")}, Stadt {a.DemandKw}, {deals} Verträge bis {a.Contract?.Kw}, {short1 / 20} s zu wenig, {fines} $ Strafe, Vertrauen {a.Trust}");
        }
        if (Environment.GetEnvironmentVariable("ZEITEN") != null) foreach (string l in all) Console.WriteLine("       " + l);
        Check("Was als „Reicht“ unterschrieben wurde, übersteht auch die Flauten", signed > rounds / 2 && broken == 0, $"{signed} Verträge auf {rounds} Karten, {broken} mit Strafe");
    }

    // ---- Fertige Stücke ----

    static void Pieces(Checker Check)
    {
        var w = Small(); w.Player.X = 30; w.Player.Y = 30; long money = w.Money;
        Check("Ohne fertiges Windrad steht keins, aber es ist geplant", w.TryPlan(EntityKind.Turbine, 31, 28, Dir.East) && w.Turbines.Count == 0 && w.Orders.Count == 1);
        Go(w, 40); Check("Und es wartet", w.Orders.Count == 1 && !w.OutOfMoney);
        w.GivePieces(EntityKind.Turbine, 2); Go(w, 2);
        Check("Kommt eins aus der Halle, wird es gebaut", w.Turbines.Count == 1 && w.Orders.Count == 0 && w.PiecesOf(EntityKind.Turbine) == 1);
        Check("Eins auf Lager steht sofort", w.TryPlan(EntityKind.Turbine, 27, 28, Dir.East) && w.Turbines.Count == 2 && w.PiecesOf(EntityKind.Turbine) == 0);
        Check("Abriss gibt es zurück", w.TryPlanRemove(27, 28) && w.PiecesOf(EntityKind.Turbine) == 1 && w.Money == money);
        var hall = Put<Works>(w, EntityKind.Hall, 40, 40); hall.Yard[1] = 4; long price = World.PriceOf(EntityKind.Hall, 0);
        Check("Mit der Halle verschwinden die fertigen nicht", w.PiecesOf(EntityKind.Turbine) == 5 && w.Remove(40, 40) && w.PiecesOf(EntityKind.Turbine) == 5 && w.Money == money, $"{w.PiecesOf(EntityKind.Turbine)}, {price} $");
        w.HireForTest(4); w.BlueprintsFree = true;
        foreach (var o in w.Turbines.ToArray()) w.Remove(o.X, o.Y);
        w.GivePieces(EntityKind.Turbine, 0); int have = w.PiecesOf(EntityKind.Turbine);
        for (int i = 0; i < 10; i++) w.TryPlan(EntityKind.Turbine, 14 + 3 * i, 20, Dir.East);
        Go(w, 20 * 60);
        Check("Gehilfen bauen so viele, wie es gibt, der Rest wartet", w.Turbines.Count == have && w.Orders.Count == 10 - have, $"{w.Turbines.Count} von {have}");
        w.Player.X = 80; w.GivePieces(EntityKind.Turbine, 10); Go(w, 20 * 60);
        Check("Auch wenn die Figur weg ist", w.Turbines.Count == 10 && w.Orders.Count == 0, $"{w.Turbines.Count}");
    }

    // ---- Batterien ----

    static void Storage(Checker Check)
    {
        var w = Small(4_000); Learn(w, Tech.Batteries); var c = w.City; c.SetSteps(c.MaxSteps); int need = c.DemandKw;
        for (int i = 0; i < 6; i++) Put<Turbine>(w, EntityKind.Turbine, 4 + 12 * i, 29 - 14 * (i % 2)); // 30 MW
        for (int x = 4; x < c.X; x++) { w.TryPlace(EntityKind.Cable, x, 31, Dir.East); w.TryPlace(EntityKind.Cable, x, 17, Dir.East); }
        for (int y = 17; y < 32; y++) w.TryPlace(EntityKind.Cable, c.X - 1, y, Dir.East);
        var b = Put<Battery>(w, EntityKind.Battery, 40, 32); var b2 = Put<Battery>(w, EntityKind.Battery, 43, 32);
        Until(w, x => x > 60); Go(w, 20);
        string? wrong = null; long stored = w.Stored; int dark = 0, coal = 0; double low = 1, high = 0;
        Check("Übriger Wind lädt", w.ChargeKw > 0 && b.ChargeKw > 0 && Math.Abs(b.ChargeKw - b2.ChargeKw) <= 1 && c.FullyLit, $"{w.ChargeKw} kW, {b.ChargeKw} und {b2.ChargeKw}");
        for (int i = 0; i < 20 * 60 * 60; i++)
        {
            long before = w.Stored; w.Step();
            wrong ??= Balance(w) ?? (w.Stored - before > (long)w.ChargeKw * BatteryRules.EfficiencyPercent / 100 + 2 || w.Batteries.Any(q => q.Stored < 0 || q.Stored > BatteryRules.Capacity || q.ChargeKw > 0 && q.LoadKw > 0) ? $"Batterie {w.Stored} nach {before}, lädt {w.ChargeKw}, gibt {w.BatteryKw}" : null);
            if (i > 20 * 600) { if (!c.FullyLit) dark++; low = Math.Min(low, b.Level); high = Math.Max(high, b.Level); }
        }
        Check("Mit genug Batterien bleibt es auch in der Flaute hell, ganz ohne Kohle", dark == 0 && coal == 0 && low < high && high == 1, $"{dark} Ticks dunkel, Vorrat {low:P0} bis {high:P0}, Bedarf {need} kW");
        Check("Bilanz mit Batterien stimmt in jedem Tick", wrong == null, wrong ?? "");
        var p = Put<Plant>(w, EntityKind.Plant, 50, 40); Wire(w, 53, 41, 60, 32);
        Until(w, WindRules.IsCalm); foreach (var q in w.Batteries) q.Stored = BatteryRules.Capacity / 2; Go(w, 20, () => Fuel(w));
        Check("Batterie geht vor Kohle", w.BatteryKw > 0 && p.LoadKw == 0, $"Batterie {w.BatteryKw}, Kohle {p.LoadKw}");
        foreach (var q in w.Batteries) q.Stored = 0; Go(w, 20, () => Fuel(w));
        Check("Leer gibt sie nichts mehr, Kohle springt ein", w.BatteryKw == 0 && p.LoadKw > 0 && c.FullyLit && w.ChargeKw < 700, $"Kohle {p.LoadKw}, lädt {w.ChargeKw}");
    }

    static string Grid(World w) => $"Wind {w.WindPercent} {string.Join("/", w.Turbines.Select(t => t.LoadKw))}, Batterie {string.Join("/", w.Batteries.Select(b => $"{b.LoadKw} {b.ChargeKw} {b.Stored} {b.Ready} {b.Room}"))}, Kohle {string.Join("/", w.Plants.Select(p => $"{p.LoadKw} {p.AvailableKw} {p.Saving} {p.Selling}"))}, Stadt {w.City.SuppliedKw} von {w.City.DemandKw} {w.City.Limit} {w.City.ReserveKw}, Verlust {w.LossKw}";
    internal static string? Balance(World w) => w.PlantsKw == w.FactoryKw + w.SuppliedKw + w.LabKw + w.ChargeKw + w.ExportKw + w.LossKw && w.LossKw >= 0 && w.FreeKw <= w.SpareKw && w.PossibleKw >= w.PlantsKw ? null : $"liefern {w.PlantsKw} von {w.PossibleKw}, frei {w.FreeKw} und {w.SpareKw}, Fabrik {w.FactoryKw}, Städte {w.SuppliedKw}, Labore {w.LabKw}, laden {w.ChargeKw}, hinaus {w.ExportKw}, Verlust {w.LossKw}";

    // ---- Spielstand ----

    static void Saves(Checker Check)
    {
        var w = Chain(out var hall); Learn(w, Tech.Batteries); for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
        Put<Turbine>(w, EntityKind.Turbine, 50, 20); var b = Put<Battery>(w, EntityKind.Battery, 53, 20); b.Stored = 123_456; Put<Turbine>(w, EntityKind.Turbine2, 60, 20); w.GivePieces(EntityKind.Battery, 2);
        Wire(w, 56, 21, 59, 21); Wire(w, 63, 22, w.City.X - 1, 30);
        Go(w, 3000, () => Fuel(w)); w.TryPlan(EntityKind.Turbine, 6, 50, Dir.East);
        string text = SaveGame.Write(w); var copy = SaveGame.Read(text);
        Check("Laden und wieder speichern ergibt denselben Text", SaveGame.Write(copy) == text);
        bool same = true;
        string differs = "";
        for (int i = 0; i < 12_000 && same; i++)
        {
            Fuel(w); Fuel(copy); w.Step(); copy.Step();
            if ((i < 20 || i % 200 == 0) && w.Checksum() != copy.Checksum()) { same = false; string a = SaveGame.Write(w), b2 = SaveGame.Write(copy); int at = a.Zip(b2).TakeWhile(p => p.First == p.Second).Count(); differs = $", nach {i} Ticks: {Grid(w)} statt {Grid(copy)} "+$"{a[Math.Max(0, at - 200)..Math.Min(a.Length, at + 60)]} statt {b2[Math.Max(0, at - 20)..Math.Min(b2.Length, at + 60)]}"; }
        }
        Check("Geladen läuft es genau gleich weiter", same && w.BuiltOf(EntityKind.Turbine) > 11 && copy.PiecesOf(EntityKind.Battery) == 2, $"{w.BuiltOf(EntityKind.Turbine)} Windräder{differs}");
        {   // Mine am Rand eines Kohlefelds, daneben liegt mehr Lithium, das sie beim Bauen noch nicht kennt
            (World w, Miner m)? Mixed()
            {
                for (int seed = 1; seed < 40; seed++)
                {
                    var v = World.NewRegion(seed, Biomes.All[seed % Biomes.All.Count], Difficulty.Normal); v.Money = 1_000_000;
                    for (int y = 1; y < v.Height - 2; y++) for (int x = 1; x < v.Width - 2; x++)
                    {
                        int coal = v.CoalUnder(x, y); if (coal is 0 or > 1 || !v.Fits(EntityKind.Miner, x, y)) continue;
                        int ore = 0; for (int i = 0; i < 4; i++) if (v.OreAt(x + i % 2, y + i / 2) == ItemType.IronOre) ore++;
                        if (ore > coal && v.TryPlace(EntityKind.Miner, x, y, Dir.East)) return (v, (Miner)v.At(x, y)!);
                    }
                }
                return null;
            }
            if (Mixed() is not var (v, m)) Check("Es gibt Minen auf gemischtem Boden", false);
            else
            {
                Learn(v, Tech.SmokeFilters, Tech.Wind); var back = SaveGame.Read(SaveGame.Write(v)); var again = (Miner)back.At(m.X, m.Y)!;
                Check("Eine Kohlemine bleibt nach dem Laden eine Kohlemine, auch wenn unter ihr mehr Erz liegt", m.Ore == ItemType.Coal && v.OreUnder(m.X, m.Y).Item == ItemType.IronOre && (again.Ore, again.Cells) == (m.Ore, m.Cells), $"{m.Ore} {m.Cells}, geladen {again.Ore} {again.Cells}, heute wäre es {v.OreUnder(m.X, m.Y)}");
            }
        }
        foreach (string file in new[] { "0.8", "0.9" })
        {
            string path = Path.Combine(AppContext.BaseDirectory, "../../../spielstaende", file + ".json");
            var old = SaveGame.Read(File.ReadAllText(path));
            var found = new int[PartRules.ItemTypes]; int under = 0;
            for (int y = 0; y < old.Height; y++) for (int x = 0; x < old.Width; x++) { var t = old.OreAt(x, y); found[(int)t]++; if (t is not (ItemType.None or ItemType.Coal) && (old.At(x, y) != null || old.CableAt(x, y) != null)) under++; }
            Check($"Spielstand aus {file} bekommt Erz, nichts Gebautes ändert sich", OreRules.All.All(o => found[(int)o.Item] > 45 * (old.Cities.Count - 2)) && under == 0, $"{found[(int)ItemType.IronOre]} Eisen, {found[(int)ItemType.CopperOre]} Kupfer, {found[(int)ItemType.Lithium]} Lithium, {found[(int)ItemType.Quartz]} Quarzsand");
            var once = SaveGame.Write(old);
            Check($"Beim zweiten Laden bleibt es, wo es ist ({file})", SaveGame.Write(SaveGame.Read(once)) == once);
        }
    }
}
delegate void Checker(string name, bool ok, string info = "");

static class TestParts
{
    /// <summary>Teile, die nicht voneinander abhängen, gleichzeitig. Ihre Zeilen stehen am Ende trotzdem der Reihe nach da.</summary>
    public static void Run(Action<string, bool, string> check, params Action<Checker>[] parts)
    {
        if (Environment.GetEnvironmentVariable("NUR") is { Length: > 0 } only && parts.Any(p => only.Split(',').Contains(p.Method.Name))) parts = parts.Where(p => only.Split(',').Contains(p.Method.Name)).ToArray(); // etwa NUR=Stay
        var lines = parts.Select(_ => new List<(string, bool, string)>()).ToArray();
        Parallel.For(0, parts.Length, i =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { parts[i]((name, ok, info) => lines[i].Add((name, ok, info))); }
            catch (Exception e) { lines[i].Add(($"{parts[i].Method.Name} läuft durch", false, e.ToString())); }
            if (Environment.GetEnvironmentVariable("ZEITEN") != null) Console.WriteLine($"       Teil {i}: {clock.Elapsed.TotalSeconds:0} s");
        });
        foreach (var (name, ok, info) in lines.SelectMany(l => l)) check(name, ok, info);
    }
}
