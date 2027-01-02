using Fabrik.Sim;

/// <summary>Kameras (sim/Sight.cs): was hell wird, was bei Ausfall und gekapptem Kabel geschieht, Bauen aus der Ferne, Laden. Aufruf: tests sicht, tests sicht vorlagen schreibt die Vorlagen fürs Testlabor neu</summary>
static class SightTests
{
    public static void Run(Checker check) => TestParts.Run((a, b, i) => check(a, b, i), Tree, Area, Changes, Outage, Tower, Remote, Plans, Demolish, Same, Wild, Travel, Speed, Lab);

    static World Small(bool cameras = true, int width = 120) { var w = new World(width, 40, 1) { Money = 10_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = true }; if (cameras) w.Learn(Tech.Cameras); return w; }
    static void Go(World w, int ticks, bool fuel = false) { for (int i = 0; i < ticks; i++) { if (fuel) foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); } }
    /// <summary>Kraftwerk ganz rechts, von dort ein Kabel bis x = 60 und daran ein Mast. Die Figur steht weit weg.</summary>
    static World Far(SightRule rule = SightRule.Stays, bool cameras = true)
    {
        var w = Small(cameras); w.SightRule = rule;
        w.TryPlace(EntityKind.Plant, 100, 5, Dir.West);
        for (int x = 99; x > 60; x--) w.TryPlace(EntityKind.Cable, x, 6, Dir.East);
        w.TryPlace(EntityKind.Pole, 60, 6, Dir.East);
        (w.Player.X, w.Player.Y) = (10.5, 30.5);
        return w;
    }
    static int Bright(World w) { int n = 0; for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++) if (w.Watched(x + 0.5, y + 0.5)) n++; return n; }

    static void Tree(Checker Check)
    {
        var w = Small(false); w.BlueprintsFree = false; var t = ResearchTree.Of(Tech.Cameras);
        Check("Kameras sind mit dem ersten Labor zu haben, ohne Proben", w.StateOf(Tech.Cameras) == TechState.Open && t.Points == 150 && t.Probes == 0, $"{t.Points} Punkte, {t.Probes} Proben");
        w.Points = 150;
        Check("  und lassen sich erforschen", w.Do(CommandType.Research, (int)Tech.Cameras) == 1 && w.HasCameras);
        var all = Small(false); foreach (var o in ResearchTree.All) if (o.Branch is Branch.Bots && o.Ready && o.Step < RealmResearchRules.FactorySteps - 1) all.Learn(o.Tech);
        all.Learn(Tech.Cameras);
        Check("Für den Vorsprung auf dem Land zählen sie nicht", !all.Realm.Research.HasHeadStart(RealmBranch.Net));
    }

    static void Area(Checker Check)
    {
        var w = Far(); Go(w, 1);
        Check("Ein Kraftwerk, das noch nie lief, macht nichts hell", Bright(w) == 0, $"{Bright(w)} Felder");
        Go(w, 20, true);
        Check("Läuft es, wird es hell: um Kraftwerk und Mast weit, am Kabel schmal", w.Watched(60.5, 6.5) && w.Watched(60.5, 17.5) && !w.Watched(60.5, 19.5) && w.Watched(80.5, 9.5) && !w.Watched(80.5, 11.5) && w.Watched(114.5, 5.5) && !w.Watched(116.5, 5.5), $"{Bright(w)} Felder");
        bool edge = true; // genau die Felder, deren Mitte nah genug liegt
        for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                double px = x + 0.5, py = y + 0.5;
                bool near = Worker.Distance(px, py, 100, 5, w.Plants[0].Size) <= SightRules.Around || Worker.Distance(px, py, 60, 6, 1) <= SightRules.Around || w.Cables.Any(c => Worker.Distance(px, py, c.X, c.Y, 1) <= SightRules.AlongCable);
                edge &= near == w.Watched(px, py);
            }
        Check("  auf das Feld genau", edge);
        Check("Neben der Karte ist nichts zu sehen", !w.Watched(-1, 5) && !w.Watched(5, -0.1) && !w.Watched(w.Width, 5) && !w.Watched(5, w.Height));
        bool lone = w.TryPlace(EntityKind.Pole, 80, 8, Dir.East); Go(w, 5, true);
        Check("Ein Mast ohne Leitung zum Kraftwerk hat keine Kamera, auch wo es hell ist", lone && w.At(80, 8) is Pole { Live: false } p && w.Watched(80.5, 8.5) && !w.LooksOut(p) && w.At(60, 6) is Pole o && w.LooksOut(o));
        w.Remove(80, 8); Go(w, 5, true);
        var none = Far(cameras: false); Go(none, 20, true);
        Check("Ohne die Forschung bleibt alles, wie es war", Bright(none) == 0 && !none.InSight(60.5, 6.5) && none.InSight(20.5, 30.5));
        none.Learn(Tech.Cameras);
        Check("  und mit ihr ist es sofort hell", Bright(none) == Bright(w) && none.InSight(60.5, 6.5));
        var two = Small(); two.TryPlace(EntityKind.Plant, two.City.X + two.City.Layout.Width, two.City.Y, Dir.West);
        var s = two.City.Layout.Sockets.First(q => q.Dir == Dir.East); two.Remove(two.City.X + two.City.Layout.Width, two.City.Y);
        two.TryPlace(EntityKind.Plant, two.City.X + s.X + 1, two.City.Y + s.Y - 1, Dir.West); Go(two, 20, true);
        Check("Um eine Stadt am Netz ist es auch hell", two.City.Connected && two.Watched(two.City.X - 10.5, two.City.Y + 1.5) && !two.Watched(two.City.X - 13.5, two.City.Y + 1.5));
    }

    /// <summary>Die Grafik rechnet das Licht nur neu, wenn sich dafür etwas geändert hat.</summary>
    static void Changes(Checker Check)
    {
        var w = Far(); Go(w, 20, true); int was = w.WatchVersion, before = Bright(w);
        for (int i = 0; i < 20; i++) { w.TryPlace(EntityKind.Belt, 20 + i, 20, Dir.East); Go(w, 1, true); }
        w.TryPlace(EntityKind.Miner, 30, 25, Dir.East); Go(w, 5, true);
        Check("Bauen ohne neue Leitung rechnet das Licht nicht neu", w.WatchVersion == was && Bright(w) == before, $"{w.WatchVersion - was} mal neu");
        w.TryPlace(EntityKind.Pole, 58, 10, Dir.East); Go(w, 5, true); int more = w.WatchVersion;
        Check("  ein neuer Mast am Netz schon, aber nur einmal", more == was + 1 && Bright(w) > before);
        w.Remove(58, 10); Go(w, 5, true);
        Check("  und sein Abriss auch", w.WatchVersion == more + 1 && Bright(w) == before);
    }

    /// <summary>Ein Sonnenturm ist selbst keine Quelle, sein Strom kommt aus dem heißen Sand. Ist der nachts leer, steht die Leitung trotzdem noch.</summary>
    static void Tower(Checker Check)
    {
        foreach (var rule in Enum.GetValues<SightRule>())
        {
            var w = Small(); w.SightRule = rule; (w.Player.X, w.Player.Y) = (10.5, 30.5);
            foreach (var t in new[] { Tech.SmokeFilters, Tech.Solar, Tech.SunTower }) w.Learn(t);
            w.GivePieces(EntityKind.Mirror, 99); w.TryPlace(EntityKind.SunTower, 80, 20, Dir.East);
            var tower = w.SunTowers[0]; w.TryPlace(EntityKind.SandStore, tower.X + tower.Size, tower.Y, Dir.East); var sand = w.SandStores[0];
            w.TryPlace(EntityKind.Pole, sand.X + sand.Size, sand.Y, Dir.East); // der Turm braucht selbst etwas Strom
            foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 60, 4, 78, 18).Take(30).ToList()) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            sand.Stored = sand.Capacity; Go(w, 20); int before = Bright(w), dark = 0, night = 0;
            for (int t = 0; t < World.DayTicks; t++) { if (tower.HeatKw == 0) { sand.Stored = 0; night++; } w.Step(); if (Bright0(w, sand) == 0) dark++; }
            bool stays = rule == SightRule.Stays;
            Check(stays ? "Sonnenturm: Sind die Sandspeicher nachts leer, bleibt es hell" : "  mit der anderen Regel wird es dunkel", before > 0 && night > World.DayTicks / 5 && (stays ? dark == 0 : dark > World.DayTicks / 5), $"{before} Felder, {night} Schritte Nacht, {dark} dunkel, {w.Mirrors.Count} Spiegel");
        }
        var cold = Small(); foreach (var t in new[] { Tech.SmokeFilters, Tech.Solar, Tech.SunTower }) cold.Learn(t);
        cold.TryPlace(EntityKind.SandStore, 80, 20, Dir.East); cold.TryPlace(EntityKind.Pole, 79, 20, Dir.East);
        cold.SandStores[0].Stored = cold.SandStores[0].Capacity; Go(cold, 20); int full = Bright(cold);
        cold.SandStores[0].Stored = 0; Go(cold, 20);
        Check("Ein Speicher ohne Turm ist kein Kraftwerk: Leer macht er nichts mehr hell", full > 0 && Bright(cold) == 0, $"{full} dann {Bright(cold)} Felder");
    }
    static int Bright0(World w, Entity at) => w.Watched(at.X + 0.5, at.Y + 0.5) ? 1 : 0;

    static void Outage(Checker Check)
    {
        foreach (var rule in Enum.GetValues<SightRule>())
        {
            var w = Far(rule); Go(w, 20, true); int before = Bright(w);
            (w.Plants[0].Coal, w.Plants[0].Fire) = (0, 0); Go(w, 20 * 60); // ohne Abnehmer brennt das Feuer sonst ewig
            bool stays = rule == SightRule.Stays;
            Check(stays ? "Ausfall, Vorschlag: Es bleibt hell, solange die Leitung steht" : "Ausfall, Vergleich: Es wird sofort dunkel", w.Plants[0].AvailableKw == 0 && Bright(w) == (stays ? before : 0), $"{before} dann {Bright(w)} Felder");
            var back = SaveGame.Read(SaveGame.Write(w));
            Check("  nach dem Laden genauso", back.SightRule == rule && Bright(back) == Bright(w));
            Go(w, 20, true);
            Check("  und mit neuer Kohle wieder wie vorher", Bright(w) == before);
            w.Remove(80, 6);
            Check("Gekapptes Kabel: Dahinter wird es dunkel, davor nicht", !w.Watched(60.5, 6.5) && !w.Watched(70.5, 6.5) && w.Watched(90.5, 6.5) && w.Watched(100.5, 6.5));
            w.TryPlace(EntityKind.Cable, 80, 6, Dir.East);
            Check("  und mit neuem Kabel wieder hell", Bright(w) == before);
            w.Remove(100, 5); w.TryPlace(EntityKind.Plant, 100, 5, Dir.West);
            Check("Ein neues Kraftwerk an derselben Stelle muss erst laufen", Bright(w) == 0);
        }
    }

    static void Remote(Checker Check)
    {
        World Start(bool cameras, int level) { var w = Far(cameras: cameras); if (level > 0) w.HireForTest(level); Go(w, 20, true); return w; }
        Check("Ohne Kameras kann man dort nichts planen", Start(false, 1).Do(CommandType.Plan, 62, 10, EntityKind.Pole, Dir.East) == 0);
        foreach (int level in new[] { 1, 3 })
        {
            var w = Start(true, level); double x = w.Player.X;
            bool ok = w.Do(CommandType.Plan, 62, 10, EntityKind.Pole, Dir.East) == 1 && w.Orders.Count == 1;
            int t = 0; while (w.Orders.Count > 0 && t < 20 * 180) { Go(w, 1, true); t++; }
            Check($"Mit Kameras fliegt der Gehilfe hin und baut (Stufe {level})", ok && w.At(62, 10) is Pole && w.Player.X == x, $"{t / 20} s für {Worker.Distance(w.Player.X, w.Player.Y, 62, 10, 1) * 5:0} m");
            Go(w, 20 * 60, true);
            Check("  danach kommt er zurück", w.Helpers.All(h => Worker.Distance(h.X, h.Y, w.Player.X, w.Player.Y, 0) < 3));
            w.Do(CommandType.Remove, 62, 10); Go(w, 20 * 60, true);
            Check("  und reißt es auch wieder ab", w.At(62, 10) == null && w.Orders.Count == 0);
            w.Do(CommandType.SendHelpers, 62 * Command.Fine, 8 * Command.Fine); Go(w, 20 * 60, true);
            Check("  Dorthin geschickt, bleibt er dort", w.Post != null && w.Helpers.All(h => Worker.Distance(h.X, h.Y, 62, 8, 0) < 3));
            w.Remove(80, 6); Go(w, 20 * 60, true);
            Check("  bis es dort dunkel wird", w.Post == null && w.Helpers.All(h => Worker.Distance(h.X, h.Y, w.Player.X, w.Player.Y, 0) < 3));
        }
        var cut = Start(true, 1);
        for (int i = 0; i < 5; i++) cut.Do(CommandType.Plan, 58 + i, 12, EntityKind.Belt, Dir.East);
        cut.Remove(80, 6); Go(cut, 1);
        bool dark = !cut.InSight(60.5, 12.5) && cut.Do(CommandType.Plan, 64, 12, EntityKind.Belt, Dir.East) == 0;
        Go(cut, 20 * 60, true);
        Check("Was schon in Auftrag ist, wird auch im Dunkeln zu Ende gebaut", dark && cut.Orders.Count == 0 && cut.At(58, 12) is Belt && cut.At(62, 12) is Belt);
        var alone = Start(true, 0); long money = alone.Money;
        bool planned = alone.Do(CommandType.Plan, 62, 10, EntityKind.Pole, Dir.East) == 1; Go(alone, 20 * 60, true);
        Check("Ohne Gehilfen wartet der Auftrag, bis man selbst kommt", planned && alone.Orders.Count == 1);
        (alone.Player.X, alone.Player.Y) = (62.5, 12.5); Go(alone, 1);
        Check("  dann steht es", alone.At(62, 10) is Pole && alone.Orders.Count == 0);
    }

    /// <summary>Baupläne und Flächen gehen dort, wo ihre Mitte hell ist. Danach werden sie fertig, auch wenn es dort dunkel wird.</summary>
    static void Plans(Checker Check)
    {
        World Start() { var w = Far(); w.BlueprintsFree = true; w.Learn(Tech.SmokeFilters); w.Learn(Tech.Solar); w.GivePieces(EntityKind.Module, 99); w.HireForTest(3); Go(w, 20, true); for (int i = 0; i < 6; i++) w.TryPlace(EntityKind.Belt, 10 + i, 20, Dir.East); w.Do(CommandType.SaveBlueprint, 20 * w.Width + 10, 20 * w.Width + 15); return w; }
        int Place(World w, int x, int y) => w.Do(CommandType.PlaceBlueprint, x, y, dir: Dir.East, c: 0);
        var w = Start();
        Check("Ferner Bauplan: Im Dunkeln geht er nicht, am Rand entscheidet seine Mitte", Place(w, 40, 20) == 0 && Place(w, 43, 7) == 0 && Place(w, 46, 7) == 6 && !w.InSight(46.5, 7.5) && w.InSight(49, 7.5), $"{w.Orders.Count} Teile");
        w.Remove(80, 6); Go(w, 1, true); bool dark = !w.InSight(49, 7.5); Go(w, 20 * 120, true);
        Check("  Einmal hingelegt, wird er auch im Dunkeln fertig", dark && w.Orders.Count == 0 && Enumerable.Range(46, 6).All(x => w.At(x, 7) is Belt), $"noch {w.Orders.Count} Teile");
        w = Start(); int Area(int x0, int y0, int x1, int y1) => w.Do(CommandType.PlanArea, x0, y0, EntityKind.Module, Dir.East, y1 * w.Width + x1);
        int none = Area(20, 8, 40, 14), some = Area(52, 10, 64, 16);
        w.Remove(80, 6); Go(w, 1, true); dark = !w.InSight(58, 13); Go(w, 20 * 180, true);
        Check("Eine ferne Fläche Module genauso", none == 0 && some >= 8 && dark && w.Orders.Count == 0 && w.Modules.Count == some, $"{none} und {some} Module, {w.Modules.Count} gebaut");
    }

    /// <summary>Einen Bereich in der Ferne abreißen: genau das, was die Kameras beim Markieren sehen, und das dann ganz, auch wenn dabei die eigene Leitung fällt.</summary>
    static void Demolish(Checker Check)
    {
        // Links vom Mast bei x = 60 ist es bis x = 48 hell, das Band ragt ins Dunkle
        World Start(SightRule rule, int level) { var w = Far(rule); for (int x = 40; x < 60; x++) w.TryPlace(EntityKind.Belt, x, 8, Dir.East); w.TryPlace(EntityKind.Lab, 52, 10, Dir.East); if (level > 0) w.HireForTest(level); Go(w, 20, true); return w; }
        int Clear(World w, int x0, int y0, int x1, int y1) => w.Do(CommandType.RemoveArea, x0, y0, c: y1 * w.Width + x1);
        foreach (var rule in Enum.GetValues<SightRule>())
        {
            var w = Start(rule, 3); var c = w.ClearingOf(40, 4, 70, 14); int lit = w.Belts.Count(b => w.Watched(b.X + 0.5, b.Y + 0.5)), cables = w.Cables.Count(k => k.X <= 70); long money = w.Money;
            bool right = lit is > 8 and < 20 && c.Hidden == 20 - lit && c.Parts.Count == lit + cables + 2 && c.Parts.All(e => w.InSight(e.X + e.Size / 2.0, e.Y + e.Size / 2.0));
            int n = Clear(w, 40, 4, 70, 14); bool waiting = w.Orders.Count == n && w.Poles.Count == 1;
            Check(rule == SightRule.Stays ? "Ferner Bereich: Abgerissen wird, was die Kameras sehen, der Rest bleibt" : "  auch wenn nur mit Strom hell ist", right && n == c.Count && waiting, $"{n} Teile, {c.Hidden} im Dunkeln");
            int dark = -1; for (int t = 0; t < 20 * 240 && w.Orders.Count > 0; t++) { Go(w, 1, true); if (dark < 0 && !w.InSight(60.5, 6.5)) dark = w.Orders.Count; }
            Check("  Mit dem Kabel wird es dort dunkel, geräumt wird trotzdem bis zum Ende", dark > 0 && w.Orders.Count == 0 && w.Belts.Count == 20 - lit && w.Poles.Count == 0 && w.Labs.Count == 0 && w.Money - money == c.Money, $"dunkel bei noch {dark} Teilen, {w.Money - money} $ statt {c.Money} $");
            Check("  und das Übrige lässt sich von hier aus nicht mehr räumen", w.ClearingOf(40, 4, 70, 14) is { Count: 0 } rest && rest.Hidden == 20 - lit && Clear(w, 40, 4, 70, 14) == 0);
        }
        var alone = Start(SightRule.Stays, 0); int all = Clear(alone, 48, 7, 62, 14); Go(alone, 20 * 30, true); bool still = all > 8 && alone.Orders.Count == all;
        (alone.Player.X, alone.Player.Y) = (55.5, 9.5); Go(alone, 20, true);
        Check("  Ohne Gehilfen wartet auch das, bis man selbst kommt", still && alone.Orders.Count < all, $"{all} Teile, noch {alone.Orders.Count}");
        // Die Vorschau der Folgen rechnet auf einer Kopie aus dem Spielstand: Sie muss dort dieselbe Sicht haben
        var town = SaveGame.Read(File.ReadAllText(Path.Combine(LabFolder, "kameras-an.json"))); Go(town, 20); var second = town.Cities[1];
        var feed = town.Cables.Where(k => town.Watched(k.X, k.Y) && Worker.Distance(k.X, k.Y, second.X, second.Y, second.Layout.Width) < 12 && Worker.Distance(k.X, k.Y, town.Player.X, town.Player.Y, 0) > 60).ToList();
        int s = 0; var o = ClearingOutlook.Of(SaveGame.Write(town), feed.Min(k => k.X), feed.Min(k => k.Y), feed.Max(k => k.X), feed.Max(k => k.Y), () => ++s >= 60);
        Check("  Die Vorschau der Folgen sieht dort dasselbe: der zweiten Stadt fehlt danach Strom", feed.Count > 0 && o.Cities.Any(l => l.City == 1), $"{feed.Count} Kabel, es fehlen {o.Cities.FirstOrDefault(l => l.City == 1).LackKw} kW");
    }

    /// <summary>Wild gebaute Netze. Mit der Regel „nur mit Strom“ muss genau das hell sein, was laut Strom unter Spannung steht, denn beides zählt dieselben Wege.</summary>
    static World Random(int seed, SightRule rule)
    {
        var r = new Random(seed); var w = Small(width: 64); w.SightRule = rule; w.BlueprintsFree = true;
        if (r.Next(3) == 0) w.Learn(Tech.WidePoles);
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries }) w.Learn(t);
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Battery }) w.GivePieces(k, 99);
        return w;
    }
    static void Build(World w, Random r)
    {
        EntityKind[] kinds = [EntityKind.Plant, EntityKind.Plant, EntityKind.Turbine, EntityKind.Battery, EntityKind.Pole, EntityKind.Pole, EntityKind.Miner, EntityKind.Mill, EntityKind.Lab];
        int x = r.Next(w.Width), y = r.Next(w.Height);
        // Wo ein Auftrag liegt, setzt auch das Spiel nichts daneben hin: Sonst lägen zwei Aufträge auf demselben Feld
        bool Free(EntityKind k, int ax, int ay) { int size = World.SizeOf(k); for (int i = 0; i < size * size; i++) if (w.OrderOn(k, ax + i % size, ay + i / size) != null) return false; return true; }
        void Put(EntityKind k, int ax, int ay, Dir d) { if (Free(k, ax, ay)) w.TryPlace(k, ax, ay, d); }
        if (r.Next(3) == 0) { var d = (Dir)r.Next(4); for (int i = 0; i < 12; i++) Put(EntityKind.Cable, x + i * d.Dx(), y + i * d.Dy(), d); }
        else if (r.Next(5) == 0) { if (w.Top(x, y) is { } e && Free(e.Kind, e.X, e.Y)) w.Remove(x, y); }
        else Put(kinds[r.Next(kinds.Length)], x, y, (Dir)r.Next(4));
    }

    static void Same(Checker Check)
    {
        int nets = 0, live = 0; string? wrong = null;
        for (int seed = 0; seed < 40; seed++)
        {
            var w = Random(seed, SightRule.Live); var r = new Random(seed);
            for (int t = 0; t < 400 && wrong == null; t++)
            {
                if (t % 3 == 0) Build(w, r);
                foreach (var p in w.Plants) if (r.Next(40) == 0) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + r.Next(6));
                w.Step();
                var seen = w.OnLine(); nets++; live += seen.Count;
                if (w.Poles.FirstOrDefault(p => p.Live != seen.Contains(p)) is { } pole) wrong = $"Karte {seed}, Tick {t}: Mast {pole.X}, {pole.Y} unter Strom {pole.Live}";
                if (w.Cables.FirstOrDefault(c => c.State != CableState.Dead != seen.Contains(c)) is { } cable) wrong = $"Karte {seed}, Tick {t}: Kabel {cable.X}, {cable.Y} ist {cable.State}";
            }
        }
        Check("Hell ist genau, was auch der Strom erreicht", wrong == null && live > nets * 5, wrong ?? $"{nets} Netze, im Schnitt {live / Math.Max(1, nets)} Teile unter Strom");
    }

    static void Wild(Checker Check)
    {
        int apart = 0, compared = 0, remote = 0; string first = "";
        Parallel.For(0, 20, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var rule = seed % 2 == 0 ? SightRule.Stays : SightRule.Live;
            var w = Random(seed, rule); var r = new Random(seed); w.HireForTest(1 + seed / 2 % 4); World? twin = null;
            for (int t = 0; t < 1600; t++)
            {
                if (t % 400 == 300) { twin = SaveGame.Read(SaveGame.Write(w)); Interlocked.Increment(ref compared); }
                int kind = r.Next(4), x = r.Next(w.Width), y = r.Next(w.Height), some = r.Next(1 << 20);
                foreach (var one in twin == null ? [w] : new[] { w, twin })
                {
                    if (kind == 0) Build(one, new Random(some));
                    else if (kind == 1 && one.Do(CommandType.Plan, x, y, some % 2 == 0 ? EntityKind.Pole : EntityKind.Cable, Dir.East) == 1 && one == w && Worker.Distance(w.Player.X, w.Player.Y, x, y, 1) > CrewRules.Sight) Interlocked.Increment(ref remote);
                    else if (kind == 2 && some % 5 > 0) one.Do(CommandType.Remove, x, y);
                    else if (kind == 2) one.Do(CommandType.RemoveArea, x, y, c: Math.Min(w.Height - 1, y + 6) * w.Width + Math.Min(w.Width - 1, x + 8));
                    if (some % 9 == 0) one.Do(CommandType.SendHelpers, x * Command.Fine, y * Command.Fine);
                    foreach (var p in one.Plants) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + some % 2);
                    one.Step();
                }
                if (twin != null && t % 20 == 0 && (w.Checksum() != twin.Checksum() || Bright(w) != Bright(twin))) { Interlocked.Increment(ref apart); first = $"{rule}, Karte {seed}, Tick {t}"; break; }
            }
        });
        Check("Geladen geht es genauso weiter, auch beim Bauen aus der Ferne", apart == 0 && remote > 100, apart == 0 ? $"{compared} Vergleiche, {remote} ferne Aufträge" : $"{apart} auseinander, {first}");
    }

    static void Travel(Checker Check)
    {
        var land = Far(SightRule.Stays); Go(land, 20, true); var firm = Small(); firm.SightRule = SightRule.Live;
        var mix = Regions.Merge(land.ToData(true), firm.ToData(true));
        Check("Beim Reisen bleibt in der Region, was dort schon lief. Die Regel reist mit", mix.Sight is { Ran: [[100, 5]], Rule: SightRule.Live });
        var back = SaveGame.Read(SaveGame.Write(land)); Go(back, 1);
        Check("Nach dem Laden ist dasselbe hell", Bright(back) == Bright(land));
        bool Refused(string from, string to) { string text = SaveGame.Write(land); try { SaveGame.Read(text.Replace(from, to)); return !text.Contains(from); } catch (InvalidDataException) { return true; } }
        Check("Beschädigt wird er abgelehnt", Refused("\"Ran\":[[100,5]]", "\"Ran\":[[9999,5]]") && Refused("\"Rule\":0}", "\"Rule\":7}"));
    }

    // ---- Vorlagen fürs Testlabor ----

    static string LabFolder => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../testlabor/vorlagen"));
    /// <summary>Alle aus demselben Stand: zwei Städte, jede mit eigenen Kraftwerken, mehr als 500 m auseinander. Die Figur steht bei der ersten, mit Baudrohnen.</summary>
    static readonly (string Name, Action<World> Set)[] Templates =
    [
        ("kameras-aus", w => { }),
        ("kameras-an", w => w.Learn(Tech.Cameras)),
        ("ausfall-hell", w => { w.Learn(Tech.Cameras); Blackout(w); }),
        ("ausfall-dunkel", w => { w.SightRule = SightRule.Live; w.Learn(Tech.Cameras); Blackout(w); }),
        ("forschungsbaum", w => { foreach (var t in new[] { Tech.FastMills, Tech.SmokeFilters }) w.Learn(t); w.Points = 900; w.GiveProbes(Probe.Red, 12); w.GiveProbes(Probe.Green, 20); }),
    ];
    /// <summary>Bei der zweiten Stadt fehlt auf beiden Kohlebändern ein Stück, und die Bunker sind leer.</summary>
    static void Blackout(World w)
    {
        Go(w, 20);
        foreach (var (x, y) in Gaps) w.Remove(x, y);
        foreach (var p in w.Plants.Where(p => p.Y < 200)) (p.Coal, p.Fire, p.Dust) = (0, 0, 0);
        Go(w, 20);
    }
    static readonly (int X, int Y)[] Gaps = [(268, 132), (276, 101)];
    static World Template(Action<World> set) { var w = SaveGame.Read(File.ReadAllText(Path.Combine(LabFolder, "0.14", "forschung.json"))); w.HireForTest(3); Settle(w); set(w); Go(w, 20); return w; }
    /// <summary>Beide Städte so groß, dass ihr Strom auf Dauer reicht, sonst sähe man auch nach der Reparatur dunkle Fenster.</summary>
    static void Settle(World w)
    {
        Go(w, 60); int[] had = [.. w.Cities.Select(c => c.Connected ? c.SuppliedKw : int.MaxValue)];
        for (int s = 0; s < 120; s++) { Go(w, 1); for (int i = 0; i < had.Length; i++) if (w.Cities[i].Connected) had[i] = Math.Min(had[i], w.Cities[i].SuppliedKw); }
        for (int i = 0; i < had.Length; i++) { var c = w.Cities[i]; for (int n = c.Steps; c.Connected && n > 1 && c.DemandKw > had[i] * 0.9;) c.SetSteps(--n); }
    }
    /// <summary>Aufruf: tests sicht vorlagen. Schreibt sie neu, etwa wenn sich das Format der Spielstände geändert hat.</summary>
    public static void WriteTemplates() { foreach (var (name, set) in Templates) { File.WriteAllText(Path.Combine(LabFolder, name + ".json"), SaveGame.Write(Template(set))); Console.WriteLine($"{name}.json"); } }

    static void Lab(Checker Check)
    {
        World Of(string name) => SaveGame.Read(File.ReadAllText(Path.Combine(LabFolder, name + ".json")));
        var (off, on, bright, dark) = (Of("kameras-aus"), Of("kameras-an"), Of("ausfall-hell"), Of("ausfall-dunkel"));
        foreach (var w in new[] { off, on, bright, dark }) w.Step();
        bool Far(World w) => w.InSight(w.Cities[1].X + 0.5, w.Cities[1].Y + 0.5);
        Check("Testlabor: Erst mit Kameras sieht man von der ersten Stadt aus die zweite", !Far(off) && Far(on) && on.Helpers.Count == 3 && off.Helpers.Count == 3);
        Check("  Beim Ausfall bleibt es in der einen Vorlage hell, in der anderen dunkel", Far(bright) && !Far(dark) && bright.Cities[1].SuppliedKw == 0 && dark.Cities[1].SuppliedKw == 0 && bright.Cities[0].SuppliedKw > 0, $"{bright.Cities[0].SuppliedKw} und {bright.Cities[1].SuppliedKw} kW");
        foreach (var (x, y) in Gaps) bright.Do(CommandType.Plan, x, y, EntityKind.Belt, Dir.East);
        int t = 0; while (!(bright.Cities[1] is { SuppliedKw: > 0, FullyLit: true }) && t < 20 * 180) { bright.Step(); t++; }
        int dim = 0; for (int i = 0; i < 20 * 300; i++) { bright.Step(); if (bright.Cities.Any(c => c.Connected && !c.Lit)) dim++; }
        Check("  Danach sind beide Städte fünf Minuten lang ganz hell", dim < 20 * 5, $"{dim / 20} s zu wenig Strom, {string.Join(" und ", bright.Cities.Where(c => c.Connected).Select(c => $"{c.SuppliedKw} von {c.DemandKw} kW"))}");
        Check("  Von dort aus lässt es sich beheben", t < 20 * 180, $"{bright.Cities[1].SuppliedKw} kW nach {t / 20} s, noch {bright.Orders.Count} Aufträge, Kohle {string.Join(", ", bright.Plants.Select(p => p.Coal))}");
        var tree = Of("forschungsbaum");
        Check("  Im Forschungsbaum steht der Sonnenturm als Übernächstes da", tree.StateOf(Tech.Solar) == TechState.Open && tree.StateOf(Tech.SunTower) == TechState.Next && !tree.CanResearch(Tech.Solar));
    }

    static void Speed(Checker Check)
    {
        var w = new World(400, 300, 1) { Money = 1_000_000_000, LabsFree = true }; w.Learn(Tech.Cameras);
        w.TryPlace(EntityKind.Plant, 200, 150, Dir.West);
        for (int y = 4; y < 296; y += 8) for (int x = 4; x < 396; x += 8) w.TryPlace(EntityKind.Pole, x, y, Dir.East);
        for (int y = 8; y < 296; y += 8) for (int x = 2; x < 396; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
        Go(w, 5, true); Bright(w);
        double ms = double.MaxValue; // der schnellste von zwanzig, daneben rechnen oft noch andere Tests
        for (int i = 0; i < 20; i++) { var clock = System.Diagnostics.Stopwatch.StartNew(); w.Learn(Tech.Cameras); w.Watched(1, 1); ms = Math.Min(ms, clock.Elapsed.TotalMilliseconds); } // Learn heißt: neu nachsehen
        Check("Neu nachsehen dauert auch in einer riesigen Fabrik nicht lang", ms < 25, $"{w.Poles.Count} Masten, {w.Cables.Count} Kabel, {ms:0.0} ms");
    }
}
