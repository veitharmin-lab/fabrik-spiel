namespace Fabrik.Sim;

/// <summary>Städte mit eigenem Grundriss, eigenen Werten und Wünschen, auch mehrere zugleich.</summary>
static class CityTests
{
    static CityPlan Plan(string type, int goalMw, int price = 360) => new(2, CityTypes.Find(type)!, goalMw * 60, goalMw * 1000, 40, price);

    /// <summary>Eine kleine Wiese mit quadratischen Städten, an jeder ein Kraftwerk 2 mit reichlich Kohle.</summary>
    static World With(params CityPlan[] plans)
    {
        var w = new World(40 + plans.Length * 40, 60, 1, null, plans.Select((p, i) => City.Square(30 + i * 40, 25, p)).ToList()) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        return w;
    }
    static void PlantAt(World w, City c) => w.TryPlace(EntityKind.Plant2, c.X - 4, c.Y + 1, Dir.East);
    static void Run(World w, int ticks, Action? each = null)
    {
        for (int i = 0; i < ticks; i++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } each?.Invoke(); w.Step(); }
    }
    /// <summary>Zwei Städte an einer Leitung, dazwischen zwei Kraftwerke mit zusammen 60 MW, so viel trägt auch das Kabel. Die vordere will am Ende 200 MW, die hintere 100.</summary>
    static World Pair(string type, int steps, int behind)
    {
        var w = With(Plan(type, 200), Plan("kleinstadt", 100)); w.Money = 1_000_000_000; var (a, b) = (w.Cities[0], w.Cities[1]);
        while (w.LevelOf(Upgrade.CableCapacity) < 4) w.TryBuy(Upgrade.CableCapacity);
        a.SetSteps(steps); b.SetSteps(behind);
        for (int x = a.X + City.Cells; x < b.X; x++) w.TryPlace(EntityKind.Cable, x, a.Y + 3, Dir.East);
        for (int i = 0; i < 2; i++) w.TryPlace(EntityKind.Plant2, a.X + 9 + 5 * i, a.Y + 4, Dir.North);
        return w;
    }
    const int Noon = World.DayTicks * 3 / 10, Evening = World.DayTicks * 7 / 10;

    public static void Run(Action<string, bool, string> check)
    {
        foreach (int seed in new[] { 3, 77 })
        {
            var region = World.NewRegion(seed, Biomes.Meadow, Difficulty.Hard);
            var ends = region.Cities.Select(c => { int first = c.Level; c.SetSteps(c.MaxSteps); return (first, last: c.Level, c.MaxLevel, c.Built); }).ToList();
            check($"Level: von 1 bis zum Höchsten, größere Städte haben mehr (Karte {seed})", ends[0].MaxLevel == 5 && ends[^1].MaxLevel >= 9 && ends.All(e => e.first == 1 && e.last == e.MaxLevel && e.Built), string.Join(" ", ends.Select(e => e.MaxLevel)));
        }
        void Check(string name, bool ok, string info = "") => check(name, ok, info);

        foreach (var biome in Biomes.All)
            for (int seed = 1; seed <= 4; seed++)
            {
                var map = MapGenerator.Generate(seed, biome);
                var w = new World(map);
                string where = $"({biome.Name}, Karte {seed})";
                bool start = w.Cities.All(c => c.DemandKw <= c.Plan.StartKw + c.StepKw && c.DemandKw > 0) && w.City.DemandKw == 3000 && w.City.GoalKw == 100_000;
                Check($"Vier Städte mit ihrem Anfangsbedarf {where}", w.Cities.Count == 4 && start, string.Join(" ", w.Cities.Select(c => $"{c.Type.Id} {c.DemandKw} von {c.GoalKw} kW")));
                bool closed = true;
                foreach (var c in w.Cities)
                    for (int y = c.Y; y < c.Y + c.Layout.Height; y++)
                        for (int x = c.X; x < c.X + c.Layout.Width; x++) if (c.Layout.Occupies(x, y)) closed &= w.At(x, y) == c && !w.Fits(EntityKind.Belt, x, y) && !w.Fits(EntityKind.Cable, x, y);
                Check($"In der Stadt baut man nicht {where}", closed);
                Check($"Alle Anschlüsse lassen sich verkabeln {where}", w.Cities.All(c => c.Layout.Sockets.All(s =>
                    w.Fits(EntityKind.Cable, c.X + s.X + s.Dir.Dx(), c.Y + s.Y + s.Dir.Dy()) && w.Links(c.X + s.X + s.Dir.Dx(), c.Y + s.Y + s.Dir.Dy(), s.Dir.Opposite()))));
                foreach (var c in w.Cities) c.SetSteps(c.MaxSteps / 2);
                Run(w, 30);
                string json = SaveGame.Write(w);
                var again = SaveGame.Read(json);
                Check($"Städte überstehen Speichern {where}", SaveGame.Write(again) == json && again.Checksum() == w.Checksum(), $"{json.Length / 1024} KB");
                foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
                Check($"Fertig gebaut heißt Ziel erreicht {where}", w.Cities.All(c => c.Built && c.DemandKw == c.GoalKw * c.LoadPercent / 100));
            }

        {
            var w = With(Plan("kleinstadt", 100), Plan("kleinstadt", 100, 720));
            Run(w, 20);
            Check("Ohne Kabel bekommt keine Stadt etwas", w.SuppliedKw == 0 && w.Cities.All(c => c.Limit == CityLimit.NoCable));
            PlantAt(w, w.Cities[1]); Run(w, 20);
            Check("Die zweite Stadt geht auch allein", w.Cities[1].FullyLit && w.City.SuppliedKw == 0 && w.Plants[0].LoadKw == w.Cities[1].DemandKw);
            w = With(Plan("kleinstadt", 100), Plan("kleinstadt", 100, 720));
            foreach (var c in w.Cities) { PlantAt(w, c); c.SetSteps(10); }
            Run(w, 20); long money = w.Money, rest = w.SurplusIncome;
            for (int i = 0; i < 1200; i++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } foreach (var c in w.Cities) c.SetSteps(10); w.Step(); }
            Check("Jede Stadt zahlt ihren eigenen Preis", w.Money - money - (w.SurplusIncome - rest) is >= 179 and <= 181 && Math.Abs(w.IncomePerMinute - (w.Money - money)) <= 1, $"{w.Money - money} $, davon übriger Strom {w.SurplusIncome - rest}, in einer Minute, Anzeige {w.IncomePerMinute}");
        }
        foreach (var biome in Biomes.All)
            foreach (var difficulty in Enum.GetValues<Difficulty>())
            {
                // Eine ganze Region, wie sie ein neues Spiel erzeugt
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var w = World.NewRegion(77, biome, difficulty);
                long made = clock.ElapsedMilliseconds; clock.Restart();
                string json = SaveGame.Write(w);
                var again = SaveGame.Read(json);
                long saved = clock.ElapsedMilliseconds;
                string where = $"({biome.Name}, {difficulty})";
                Check($"Region mit 8 bis 12 Städten {where}", w.Cities.Count is >= 8 and <= 12 && w.Cities.Select(c => c.Name).Distinct().Count() == w.Cities.Count, $"{w.Cities.Count} Städte, {w.Width} Felder, erzeugt in {made} ms");
                Check($"Speichern behält Karte, Namen und Schwierigkeit {where}", SaveGame.Write(again) == json && again.Difficulty == difficulty && again.Cities.Select(c => c.Name).SequenceEqual(w.Cities.Select(c => c.Name)), $"{json.Length / 1024} KB, {saved} ms");
                Check($"Gleiche Angaben, gleiche Region {where}", SaveGame.Write(World.NewRegion(77, biome, difficulty)) == json);
            }
        {
            // Ein Kraftwerk zwischen zwei Städten: Bei Mangel kommt die frühere zuerst
            var w = With(Plan("kleinstadt", 100), Plan("kleinstadt", 100));
            foreach (var c in w.Cities) c.SetSteps(20);
            var (a, b) = (w.Cities[0], w.Cities[1]);
            int y = a.Y + 3;
            for (int x = a.X + City.Cells; x < b.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            w.TryPlace(EntityKind.Plant2, a.X + 20, y + 1, Dir.North);
            Run(w, 5);
            Check("Reicht der Strom nicht für beide, kommt die frühere zuerst", a.FullyLit && b.SuppliedKw == 10_000, $"{a.SuppliedKw} und {b.SuppliedKw} kW");
            Check("Nichts geht verloren oder entsteht aus dem Nichts", w.Plants.Sum(p => p.LoadKw) == w.SuppliedKw + w.FactoryKw + w.LossKw, $"Verlust {w.LossKw} kW");
            Check("Es fehlt Strom, die zweite baut nicht", b.Limit == CityLimit.NoPower && b.ActiveSites == 0);
            Check("Und die erste wächst nicht auf Kosten der zweiten", a.Limit == CityLimit.NoSpare && a.ActiveSites == 0);
        }
        {
            // Level und Strom sind dieselbe Größe: Ein Level beginnt bei seinem Strombedarf am Tag, und sie wächst nur in Strom hinein, der übrig ist
            var w = With(Plan("kleinstadt", 100));
            var c = w.City; PlantAt(w, c); w.TryPlace(EntityKind.Plant2, c.X + City.Cells, c.Y + 1, Dir.West);
            Check("Jedes Level beginnt bei seinem Strombedarf", Enumerable.Range(1, 5).Select(c.KwAtLevel).SequenceEqual([0, 25_000, 50_000, 75_000, 100_000]));
            foreach (int steps in new[] { 1, 24, 25, 49, 50, 99, 100 }) { c.SetSteps(steps); if (c.KwAtLevel(c.Level) > c.DayKw || c.Level < c.MaxLevel && c.KwAtLevel(c.Level + 1) <= c.DayKw) Check($"Level passt zum Bedarf bei {steps} Stufen", false, $"Level {c.Level}"); }
            c.SetSteps(45); Run(w, 5);
            Check("Bis zum nächsten Level reicht der Strom", c.Level == 2 && c.ReachKw == 60_000 && c.LacksForLevelKw == 0 && c.ReserveKw == 15_000, $"reicht für {c.ReachKw} kW");
            int said = c.TicksToLevel() ?? -1, took = 0;
            while (c.Level == 2 && took < 20 * 3600) { Run(w, 1); took++; }
            Check("Die angesagte Zeit bis zum nächsten Level stimmt etwa", said > 0 && Math.Abs(said - took) <= took / 8, $"gesagt {said / 20} s, gebraucht {took / 20} s");
            c.SetSteps(55); Run(w, 5);
            Check("Fürs übernächste fehlt Strom, und zwar so viel", c.Level == 3 && c.LacksForLevelKw == 15_000 && c.TicksToLevel() == null && c.Limit == CityLimit.None);
            c.SetSteps(59); Run(w, 20 * 120);
            Check("Sie wächst, bis der Strom verteilt ist, und bleibt am Tag hell", c.DayKw == 60_000 && (c.FullyLit || c.LoadPercent > 100) && !c.CableShort, $"{c.DayKw} kW, {c.Limit}");
        }
        {
            var w = With(Plan("rechenstadt", 100));
            var c = w.City; PlantAt(w, c); w.TryPlace(EntityKind.Plant2, c.X + City.Cells, c.Y + 1, Dir.West);
            c.SetSteps(45); Run(w, 5);
            int to = c.GrowsToKw;
            Check("Rechenstadt: Die Reserve bleibt übrig, so weit wächst sie", c.ReachKw == 60_000 && to is 48_000 or 49_000 && c.LacksForLevelKw == (c.NextLevelKw - 1000) * 5 / 4 - 60_000, $"bis {to} kW, fehlt {c.LacksForLevelKw} kW");
            Run(w, 20 * 400);
            Check("Und genau dort hört sie auf", c.DayKw == to && c.FullyLit && c.Limit == CityLimit.NoReserve, $"{c.DayKw} kW, {c.Limit}");
        }
        {
            // Groß genug, dass ihre verlangte Reserve alles andere übersteigt: Ein fertiges Stockwerk darf trotzdem nicht wie ein Stillstand aussehen
            var w = With(Plan("rechenstadt", 100)); var c = w.City; PlantAt(w, c);
            w.TryPlace(EntityKind.Plant2, c.X + City.Cells, c.Y + 1, Dir.West); w.TryPlace(EntityKind.Plant2, c.X + 1, c.Y - 4, Dir.South); w.TryPlace(EntityKind.Plant2, c.X + 1, c.Y + City.Cells, Dir.North);
            c.SetSteps(70); Run(w, 5); int odd = 0, built = c.Steps;
            Run(w, 20 * 120, () => { if (c.Limit != CityLimit.None) odd++; });
            Check("Ist ein Stockwerk fertig, springt die Anzeige nicht", odd == 0 && c.Steps > built + 1, $"{odd} Ticks, {built} bis {c.Steps} Stufen, {w.PlantsKw} kW");
        }
        {
            // Ein halbvoller Bunker gibt nachts nicht weniger her als am Tag
            var w = With(Plan("wohnstadt", 100)); var c = w.City; w.TryPlace(EntityKind.Plant2, c.X - 4, c.Y + 1, Dir.East);
            c.SetSteps(20); int low = int.MaxValue;
            for (int t = 0; t < World.DayTicks; t++) { w.Plants[0].Coal = 8; w.Plants[0].Endless = true; w.Step(); if (t > 5 && c.FullyLit) low = Math.Min(low, c.ReachKw - c.DayKw); }
            Check("Was noch fehlt, hängt nicht an der Uhrzeit", low >= 0, $"{low} kW unter dem Tagesbedarf");
        }
        {
            var w = With(Plan("kleinstadt", 60));
            var c = w.City; PlantAt(w, c); w.TryPlace(EntityKind.Plant2, c.X + City.Cells, c.Y + 1, Dir.West);
            c.SetSteps(c.MaxSteps - 3); Run(w, 20 * 400);
            Check("Genau so viel Strom wie das Ziel reicht bis zum letzten Stockwerk", c.Complete, $"{c.Steps} von {c.MaxSteps}, {c.Limit}");
        }
        {
            var w = With(Plan("wohnstadt", 200));
            var c = w.City; PlantAt(w, c); w.TryPlace(EntityKind.Plant2, c.X + City.Cells, c.Y + 1, Dir.West);
            Run(w, Noon, () => c.SetSteps(20));
            while (c.DayKw < 57_000) c.SetSteps(c.Steps + 1);
            int most = 0;
            Run(w, 2 * World.DayTicks, () => most = Math.Max(most, c.DayKw));
            Check("Eine Wohnstadt wächst nachts nicht über den Strom vom Tag hinaus", most is > 57_000 and <= 60_000, $"{most} kW");
        }
        {
            var w = With(Plan("kleinstadt", 100), Plan("kleinstadt", 100));
            var (a, b) = (w.Cities[0], w.Cities[1]);
            a.SetSteps(16); b.SetSteps(9);
            for (int x = a.X + City.Cells; x < b.X; x++) w.TryPlace(EntityKind.Cable, x, a.Y + 3, Dir.East);
            w.TryPlace(EntityKind.Plant2, a.X + 20, a.Y + 4, Dir.North);
            Run(w, 20 * 400);
            Check("Zwei Städte teilen sich, was übrig ist, keine verliert dabei", a.Steps > 16 && b.Steps > 9 && a.Steps + b.Steps is >= 28 and <= 30 && (a.FullyLit && b.FullyLit || a.LoadPercent > 100), $"{a.Steps} und {b.Steps} Stufen, {a.Limit}, {b.Limit}, Verlust {w.LossKw} kW");
        }
        foreach (var (type, why, stands) in new[] { ("industriestadt", "ohne Kohle", CityLimit.NoCoal), ("kurort", "mit Ruß", CityLimit.Soot) })
        {
            // Die vordere kann nicht bauen, weil ihr etwas anderes fehlt als Strom. Was sie sonst frei hielte, gehört so lange der hinteren
            var w = Pair(type, 3, 40); var (a, b) = (w.Cities[0], w.Cities[1]);
            Run(w, 5); bool enough = b.LacksForLevelKw == 0 && b.TicksToLevel() != null; int wrong = 0;
            Run(w, 20 * 1200, () => { if (b.LacksForLevelKw > 0 && b.DayKw < 45_000) wrong++; });
            Check($"Eine Stadt {why} hält keinen Strom für sich frei", a.Limit == stands && enough && wrong == 0 && b.DayKw >= 53_000, $"{a.Limit}, daneben {b.DayKw} kW von {w.PossibleKw - a.DayKw}, {b.Limit}, {wrong} Ticks falsch");
        }
        {
            // Mittags reicht es für beide genau, abends will die erste halb so viel dazu
            var w = Pair("wohnstadt", 22, 12); var (a, b) = (w.Cities[0], w.Cities[1]);
            int least = int.MaxValue, evening = 0, noon = 0; bool both = true;
            for (int t = 0; t < 2 * World.DayTicks; t++)
            {
                Run(w, 1); if (t < 20) continue;
                least = Math.Min(least, b.SuppliedKw * 100 / Math.Min(b.DayKw, b.DemandKw)); if (a.LoadPercent == 100) { both &= a.Lit && (b.Lit || b.LoadPercent > 100); noon = Math.Max(noon, a.ReachKw); } else if (!a.FullyLit) { evening = Math.Max(evening, a.ReachKw); both &= a.LoadPercent < 110 || a.ShortAtEvening; }
            }
            Check("Reicht der Strom abends nicht für alle, bleibt keine Stadt dafür dunkel, dass eine andere abends mehr braucht", both && least >= 90 && evening > 0, $"die zweite hatte mindestens {least} % von ihrem Strom am Tag");
            Check("Abends steht nicht da, dass die Stadt weiter wachsen könnte als am Tag", evening <= noon, $"{evening} statt {noon} kW");
        }
        {
            // Dasselbe über eine lange Leitung: Der Verlust darf der hinteren Stadt nicht das nächste Stockwerk kosten
            var w = new World(200, 60, 1, null, [City.Square(30, 25, Plan("kleinstadt", 100)), City.Square(120, 25, Plan("kleinstadt", 100))]) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
            var (a, b) = (w.Cities[0], w.Cities[1]);
            a.SetSteps(8); b.SetSteps(8);
            for (int x = a.X + City.Cells; x < b.X; x++) w.TryPlace(EntityKind.Cable, x, a.Y + 3, Dir.East);
            w.TryPlace(EntityKind.Plant2, a.X + 9, a.Y + 4, Dir.North);
            Run(w, World.DayTicks / 2);
            Check("Auch die Stadt am Ende einer langen Leitung wächst mit", b.Steps > 9 && a.FullyLit && b.FullyLit && !b.CableShort, $"{a.Steps} und {b.Steps} Stufen, {b.Limit}, Verlust {w.LossKw} kW");
        }
        {
            // Der Verlust muss auf das Kilowatt genau ausgeglichen sein, sonst steht die hintere Stadt still, obwohl noch viel frei ist
            int tried = 0; var still = new List<string>();
            foreach (int gap in new[] { 90, 130, 170 }) foreach (int near in new[] { 5, 9 }) for (int far = 5; far <= 16; far++)
            {
                var w = new World(gap + 80, 60, 1, null, [City.Square(30, 25, Plan("kleinstadt", 100)), City.Square(30 + gap, 25, Plan("kleinstadt", 100))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
                while (w.LevelOf(Upgrade.CableCapacity) < 4) w.TryBuy(Upgrade.CableCapacity);
                w.Cities[0].SetSteps(near); w.Cities[1].SetSteps(far);
                for (int x = 30 + City.Cells; x < 30 + gap; x++) w.TryPlace(EntityKind.Cable, x, 28, Dir.East);
                w.TryPlace(EntityKind.Plant2, 39, 29, Dir.North);
                Run(w, 3); tried++;
                if (w.Cities.Any(c => c.Limit == CityLimit.NoSpare)) still.Add($"{gap}/{near}/{far}");
            }
            Check("Auf langen Leitungen fehlt am nächsten Stockwerk kein einzelnes Kilowatt", still.Count == 0, $"{still.Count} von {tried} still {string.Join(' ', still.Take(5))}");
        }
        {
            // Ein großes Haus steht an und braucht mehr, als frei ist: Dann muss dastehen, wie viel fehlt
            var region = World.NewRegion(12, Biomes.Meadow, Difficulty.Normal);
            int silent = 0;
            foreach (var c in region.Cities)
                for (int n = 1; n < c.MaxSteps; n += 7)
                {
                    c.SetSteps(n); if (c.Built) break;
                    c.ReachKw = c.DayKw + c.NextFloorKw - 1; // gerade nicht genug fürs nächste Haus
                    if (c.LacksForLevelKw == 0) silent++;
                }
            Check("Steht eine Stadt still, sagt sie immer, wie viel fehlt", silent == 0, $"{silent} Mal nicht");
        }
        {
            // Wohnstadt am Abend: Die Ansage rechnet mit, dass der Bau so lange ruht
            var w = With(Plan("wohnstadt", 100));
            var c = w.City; PlantAt(w, c); w.Step(); Run(w, World.DayTicks * 62 / 100, () => c.SetSteps(19));
            int said = c.TicksToLevel() ?? -1, took = 0, level = c.Level;
            while (c.Level == level && took < World.DayTicks) { Run(w, 1); took++; }
            Check("Die Zeit bis zum nächsten Level zählt die Pause am Abend mit", said > 0 && Math.Abs(said - took) <= took / 8, $"gesagt {said / 20} s, gebraucht {took / 20} s");
        }
        {
            var w = With(Plan("wohnstadt", 100));
            var c = w.City; PlantAt(w, c); c.SetSteps(10);
            Run(w, Noon, () => c.SetSteps(10));
            Check("Wohnstadt am Mittag", c.LoadPercent == 100 && c.DemandKw == 10_000);
            Run(w, Evening - Noon, () => c.SetSteps(10));
            Check("Wohnstadt am Abend: halb so viel dazu", c.DemandKw == 15_000 && c.FullyLit && c.PeakKw == 150_000, $"{c.DemandKw} kW");
            Run(w, World.DayTicks / 5, () => c.SetSteps(10));
            Check("Wohnstadt in der Nacht: die Hälfte", c.DemandKw == 5_000 && c.FullyLit, $"{c.DemandKw} kW");
            var small = CityTypes.Small;
            Check("Kleinstadt braucht abends nur wenig mehr", CityRules.LoadPercent(small, Evening) == 110 && CityRules.LoadPercent(small, Noon) == 100);
            bool smooth = true; int last = CityRules.LoadPercent(c.Type, World.DayTicks - 1);
            for (int t = 0; t < World.DayTicks; t++) { int now = CityRules.LoadPercent(c.Type, t); smooth &= Math.Abs(now - last) <= 13; last = now; }
            Check("Der Bedarf springt nie", smooth);
        }
        {
            var w = With(Plan("industriestadt", 100));
            var c = w.City; PlantAt(w, c); Run(w, 20 * 60);
            int before = c.Steps;
            Check("Industriestadt ohne Kohle wächst nicht, ist aber hell", c.FullyLit && c.Limit == CityLimit.NoCoal && c.ActiveSites == 0);
            w.TryPlace(EntityKind.Belt, c.X + 3, c.Y - 1, Dir.South);
            int used = 0;
            Run(w, 20 * 600, () => { if (w.Belts[0].TryInsert(w, ItemType.Coal, Dir.North, 0, 0)) used++; });
            Check("Mit Kohle vom Band wächst sie", c.Steps > before && c.Limit == CityLimit.None && used > 0, $"{c.Steps} Schritte, {used} kg Kohle");
            double expected = 0.035 * c.DemandKw / 1000;
            Check("Sie verbraucht nach Bedarf", Math.Abs(c.CoalNeed - expected) < 0.001 && used > c.Coal);
        }
        {
            var w = With(Plan("kurort", 100));
            var c = w.City; PlantAt(w, c); Run(w, 20);
            Check("Kurort mag kein Kraftwerk vor der Tür", c.FullyLit && c.Limit == CityLimit.Soot);
            w = With(Plan("kleinstadt", 100), Plan("kurort", 100)); c = w.Cities[1];
            for (int x = 20; x < c.X; x++) w.TryPlace(EntityKind.Cable, x, 40, Dir.East);
            for (int y = 40; y >= c.Y + 3; y--) w.TryPlace(EntityKind.Cable, c.X - 1, y, Dir.East);
            w.TryPlace(EntityKind.Plant2, 16, 39, Dir.East); Run(w, 20);
            Check("Weit weg stört es nicht", c.Limit == CityLimit.None && c.ActiveSites > 0, $"{c.Limit}");
        }
        {
            var w = With(Plan("rechenstadt", 100));
            var c = w.City; PlantAt(w, c); c.SetSteps(26); Run(w, 20);
            Check("Rechenstadt ohne genug Reserve wächst nicht", c.FullyLit && c.Limit == CityLimit.NoReserve && c.NeededReserveKw == 6_500, $"{c.ReserveKw} kW");
            c.SetSteps(20); Run(w, 20);
            Check("Mit einem Viertel Reserve wächst sie", c.Limit == CityLimit.None && c.ActiveSites > 0, $"{c.ReserveKw} kW");
        }
        {
            // Spielstand von 0.4: Häuser zeilenweise, ein Stockwerk waren 40.000 Punkte, nur ein Preis
            var w = new World(64, 40, 1);
            var node = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!.AsObject();
            node.Remove("Cities"); node.Remove("Revenue"); node["EnergySold"] = 1_000_000;
            var floors = new int[25]; floors[12] = 3; floors[1] = 2; floors[24] = 1;
            node["CitySteps"] = 6;
            node["CityFloors"] = System.Text.Json.JsonSerializer.SerializeToNode(floors);
            node["CitySites"] = System.Text.Json.JsonSerializer.SerializeToNode(new[] { new[] { 1, 10_000 } });
            var c = SaveGame.Read(node.ToJsonString()).City;
            int At(int x, int y) => c.Layout.Lots.FindIndex(l => l.X == x && l.Y == y);
            Check("Stadt aus Version 0.4 steht wieder genauso da", c.Steps == 6 && c.Floors(At(3, 3)) == 3 && c.Floors(At(2, 1)) == 2 && c.Floors(At(5, 5)) == 1
                && c.SaveSites() is [[var lot, 60_000]] && lot == At(2, 1));
        }
    }
}
