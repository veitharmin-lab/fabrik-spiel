using Fabrik.Sim;
using static ExportTests;

// Weggehen und Wiederkommen in den Fällen, die sich beim Prüfen als heikel gezeigt haben: volle Öfen, mehrere Netze, Türme, Sandspeicher am Abend, das Land als Käufer.
static partial class RegionTests
{
    static World Copied(World w) => SaveGame.Read(SaveGame.Write(w));
    static long Sold(World w) => w.Earned - w.LevelBonus - w.Fines - w.Regions.Earned;
    static CityPlan Even(int i, int kw) => CityPlans.Of(i, 2) with { GoalKw = kw, StartKw = Math.Min(kw, CityPlans.Of(i, 2).StartKw), Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } };

    // ---- Welten ----

    /// <summary>Acht Öfen mit dem Rezept für Stahl hängen am Strom, bekommen aber kein Erz. Sie stehen, ihre Kohle fehlt niemandem.</summary>
    static World Furnaces(World w)
    {
        w.Learn(Tech.Wind);
        for (int i = 0; i < 8; i++) Put<Works>(w, EntityKind.Furnace, 88 + 4 * (i % 4), 30 + 5 * (i / 4));
        for (int i = 0; i < 2; i++) { Put<Pole>(w, EntityKind.Pole, 91, 33 + 5 * i); Put<Pole>(w, EntityKind.Pole, 99, 33 + 5 * i); }
        Wire(w, 86, 25, 91, 25); Put<Pole>(w, EntityKind.Pole, 92, 25); Put<Pole>(w, EntityKind.Pole, 92, 29);
        return w;
    }

    /// <summary>Eine Stadt mit Sonne, Sandspeichern und zwei Kraftwerken in Reserve, daneben eine zweite Stadt, die nur von Kohle lebt.</summary>
    static World TwoNets(int mines = 2)
    {
        var w = new World(170, 110, 1, new MapData(170, 110, 1, Biomes.Meadow) { Start = (4, 104) }, [City.Square(90, 30, Even(0, 25_000)), City.Square(150, 30, Even(1, 25_000))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        Wire(w, 60, 1, 60, 86); Wire(w, 60, 33, 89, 33);
        for (int i = 0; i < 4; i++) SunTile(w, 4 + 9 * i, 3, EntityKind.CrystalModule);
        Wire(w, 40, 7, 60, 7); for (int i = 0; i < 5; i++) Put<SandStore>(w, EntityKind.SandStore, i % 2 == 0 ? 61 : 57, 40 + 4 * (i / 2));
        void Burn(int x, int n)
        {
            Put<Plant>(w, EntityKind.Plant2, x, 60, Dir.North).Coal = 1; Wire(w, x + 1, 59, x + 1, 57);
            for (int y = 64; y < 100; y++) w.TryPlace(EntityKind.Belt, x + 1, y, Dir.North);
            for (int m = 0; m < n; m++) { int y = 66 + m / 2 * 3, mx = m % 2 == 0 ? x - 1 : x + 2; w.PutCoal(mx, y, 2); Put<Miner>(w, EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West).OwnPower = true; }
        }
        Burn(70, mines); Burn(85, mines); Wire(w, 60, 57, 90, 57);
        Burn(130, 6); Wire(w, 131, 57, 131, 33); Wire(w, 131, 33, 149, 33);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        return w;
    }
    internal static void SunTile(World w, int x, int y, EntityKind kind = EntityKind.Module)
    {
        w.GivePieces(kind, 8);
        for (int k = 0; k < 9; k++) if (k != 4) Put<SunModule>(w, kind, x + 3 * (k % 3), y + 3 * (k / 3));
        Put<Inverter>(w, EntityKind.Inverter, x + 3, y + 3);
        foreach (int k in new[] { 0, 1, 2, 6, 7, 8 }) w.TryPlace(EntityKind.Cable, x + k, y + 4, Dir.East);
    }

    /// <summary>Ein Sonnenturm mit je drei Speichern links und rechts. Rechts hängt eine Stadt an ihrem eigenen Netz, bei zwei Städten auch links.</summary>
    static World TowerFor(int cities, bool pole, int otherKw = 25_000, int mirrors = 80)
    {
        List<City> all = [City.Square(105, 60, Even(0, 25_000))]; if (cities == 2) all.Add(City.Square(3, 60, Even(1, otherKw)));
        var w = new World(120, 90, 1, new MapData(120, 90, 1, Biomes.Meadow) { Start = (4, 84) }, all) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        Put<SunTower>(w, EntityKind.SunTower, 50, 50);
        for (int i = 0; i < 3; i++) { Put<SandStore>(w, EntityKind.SandStore, 54 + 3 * i, 50); Put<SandStore>(w, EntityKind.SandStore, 47 - 3 * i, 50); }
        if (pole) Put<Pole>(w, EntityKind.Pole, 54, 54);
        Wire(w, 63, 51, 63, 63); Wire(w, 63, 63, 104, 63);
        if (cities == 2) { Wire(w, 40, 51, 40, 63); Wire(w, 40, 63, 3 + w.Cities[1].Layout.Width, 63); }
        w.GivePieces(EntityKind.Mirror, 400); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Take(mirrors)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
        foreach (var c in w.Cities) c.SetSteps(3);
        return w;
    }

    /// <summary>Stadt A lebt vom Sonnenturm und hat ein Kraftwerk in Reserve. Stadt B hängt an einem eigenen Netz und lebt nur von Kohle.</summary>
    static World TowerCoal(int minesA, int minesB, int priceA = 360, int priceB = 360, bool tower = true)
    {
        var w = new World(170, 130, 1, new MapData(170, 130, 1, Biomes.Meadow) { Start = (4, 124) }, [City.Square(105, 40, Even(0, 25_000) with { DollarsPerMwh = priceA }), City.Square(150, 40, Even(1, 25_000) with { DollarsPerMwh = priceB })]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        if (tower)
        {
            Put<SunTower>(w, EntityKind.SunTower, 50, 50);
            for (int i = 0; i < 4; i++) Put<SandStore>(w, EntityKind.SandStore, 54 + 3 * i, 50);
            Put<Pole>(w, EntityKind.Pole, 54, 54);
            w.GivePieces(EntityKind.Mirror, 400); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Take(110)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
        }
        else w.TryPlace(EntityKind.Cable, 65, 51, Dir.East);
        Wire(w, 66, 51, 100, 51); Wire(w, 100, 51, 100, 43); Wire(w, 100, 43, 104, 43);
        void Burn(int x, int n)
        {
            Put<Plant>(w, EntityKind.Plant2, x, 80, Dir.North).Coal = 1; Wire(w, x + 1, 79, x + 1, 77);
            for (int y = 84; y < 120; y++) w.TryPlace(EntityKind.Belt, x + 1, y, Dir.North);
            for (int m = 0; m < n; m++) { int y = 86 + m / 2 * 3, mx = m % 2 == 0 ? x - 1 : x + 2; w.PutCoal(mx, y, 2); Put<Miner>(w, EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West).OwnPower = true; }
        }
        Burn(80, minesA); Wire(w, 81, 77, 81, 51);
        Burn(130, minesB); Wire(w, 131, 77, 131, 43); Wire(w, 131, 43, 149, 43);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        return w;
    }
    /// <summary>Vier Kraftwerke. Getrennt speist das letzte nur die Fernleitung, die Städte hängen an einem anderen Netz.</summary>
    static World OwnLine(bool apart)
    {
        var w = Ready(true, true, 120, 4); w.FinaleDone = true; w.Realm.RegionDone = true;
        Wire(w, 85, 25, 86, 25);
        for (int i = 0; i < 4; i++)
        {
            int x = 11 + 25 * i;
            for (int y = 34; y < 70; y++) w.TryPlace(EntityKind.Belt, x, y, Dir.North);
            for (int m = 0; m < 10; m++) { int y = 36 + m / 2 * 3, mx = m % 2 == 0 ? x - 2 : x + 1; w.PutCoal(mx, y, 2); if (w.TryPlace(EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West)) w.Miners[^1].OwnPower = true; }
        }
        if (apart) w.Remove(75, 25);
        w.Money = 100_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
        return w;
    }

    /// <summary>Zwei Ölkraftwerke hängen an einer Leitung, aber an getrennten Netzen. Das eine versorgt eine große Stadt, das andere eine kleine.</summary>
    static World OilNets(int upper = 28_000, int lower = 4_000, int pumps = 4)
    {
        var w = new World(120, 90, 1, new MapData(120, 90, 1, Biomes.Meadow) { Start = (4, 84) }, [City.Square(100, 10, Even(0, upper)), City.Square(100, 60, Even(1, lower))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.Blasting, Tech.Oil, Tech.Gas); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        w.PutOre(ItemType.Oil, 4, 4, 8);
        for (int i = 0; i < pumps; i++) { bool left = i % 2 == 0; Put<Pump>(w, EntityKind.Pump, left ? 5 : 8, 4 + 2 * (i / 2), left ? Dir.East : Dir.West); }
        OilTests.Draw(w, (7, 4), (7, 63)); Put<OilTank>(w, EntityKind.Tank, 5, 30);
        for (int i = 0; i < 2; i++) { int y = i == 0 ? 12 : 62; Put<Burner>(w, EntityKind.OilPlant, 14, y); OilTests.Draw(w, (7, y + 1), (13, y + 1)); Wire(w, 17, y + 1, 99, y + 1); }
        w.TryPlace(EntityKind.Pole, 10, 7, Dir.East); w.TryPlace(EntityKind.Pole, 17, 11, Dir.East);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        return w;
    }

    /// <summary>Zwei Türme teilen sich den Speicher in der Mitte, jeder hat außen noch eigene.</summary>
    static World TwoTowers(bool leftFirst, int leftOwn, int rightOwn, int mirrors, int goal)
    {
        var w = new World(150, 90, 1, new MapData(150, 90, 1, Biomes.Meadow) { Start = (4, 84) }, [City.Square(130, 60, Even(0, goal))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        foreach (bool left in leftFirst ? new[] { true, false } : new[] { false, true }) Put<SunTower>(w, EntityKind.SunTower, left ? 50 : 57, 50);
        Put<SandStore>(w, EntityKind.SandStore, 54, 50);
        for (int i = 0; i < leftOwn; i++) Put<SandStore>(w, EntityKind.SandStore, 47 - 3 * i, 50);
        for (int i = 0; i < rightOwn; i++) Put<SandStore>(w, EntityKind.SandStore, 61 + 3 * i, 50);
        Put<Pole>(w, EntityKind.Pole, 54, 55); 
        for (int x = 40; x < 80; x++) w.TryPlace(EntityKind.Cable, x, 54, Dir.East);
        foreach (var s in w.SandStores) w.TryPlace(EntityKind.Cable, s.X + 1, 53, Dir.East);
        Wire(w, 79, 54, 79, 63); Wire(w, 79, 63, 129, 63);
        w.GivePieces(EntityKind.Mirror, 400); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 22, 86, 46).Take(mirrors)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
        w.City.SetSteps(w.City.MaxSteps); return w;
    }

    /// <summary>Fertige Stadt, die nur von Sonne und Sandspeichern lebt, mit Umspannwerk und Fernleitung.</summary>
    static World SunExport(int tiles, int sand, bool done)
    {
        var w = SunTests.Park(tiles, sand, 25_000, true, 20); w.City.SetSteps(w.City.MaxSteps);
        Put<GridStation>(w, EntityKind.GridStation, 62, 20, Dir.North); Wire(w, 60, 22, 61, 22); Put<GridTower>(w, EntityKind.GridTower, 63, 8);
        if (done) { w.FinaleDone = true; w.Realm.RegionDone = true; Go(w, 40); w.Money = 1_000_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); }
        return w;
    }
    static int DarkIn(World w, int ticks) { int dark = 0; for (int i = 0; i < ticks; i++) { w.Step(); if (w.Cities.Any(c => c.Connected && !c.FullyLit)) dark++; } return dark; }
    static void Until(World w, int dayTick) { do w.Step(); while (w.DayTick != dayTick); }
    static void JoinCountry(World w, int lines = 1)
    {
        var b = w.Realm[Layer.Country]!; var home = b.Places[0];
        foreach (var p in b.Places.Skip(1).OrderByDescending(p => b.CanJoin(LineKind.Power, home.Cell, p.Cell)).ThenBy(p => b.Map.Distance(home.Cell, p.Cell))) if (Road(w, b, home.Cell, p.Cell) && --lines == 0) break;
    }

    // ---- Prüfungen ----

    /// <summary>Wer die Minen eben erst abreißt und gleich geht, darf dem Land nicht mehr die alte Kohle anbieten.</summary>
    static void Mines(Checker Check)
    {
        foreach (bool sun in new[] { false, true })
        {
            var w = Mined(10); w.Money = 100_000_000;
            if (sun) { WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar); SunTile(w, 95, 30); Wire(w, 103, 34, 105, 34); Wire(w, 105, 34, 105, 25); Wire(w, 86, 25, 105, 25); }
            w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); Go(w, World.DayTicks + 1_200); int to = FreePlace(w), before = w.Realm.FactoryMw;
            foreach (var m in w.Miners.ToList()) w.Remove(m.X, m.Y);
            w = Travel(w, to); int after = w.Realm.FactoryMw; Go(w, 2_400);
            Check($"Minen weg und gleich gegangen: Das Land bekommt nichts mehr{(sun ? ", auch mit etwas Sonne" : "")}", before > 5 && after == 0 && w.Realm.FactoryMw == 0, $"{before} dann {after} und {w.Realm.FactoryMw} MW");
        }
    }

    /// <summary>Dasselbe mit den Wasserpumpen. Und wer sie nur kurz versetzt, darf beim Weggehen nichts verlieren.</summary>
    static void Pumps(Checker Check)
    {
        World Wet()
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(Mined(10)))!.AsObject(); json["Wet"] = true;
            foreach (var p in json["Plants"]!.AsArray()) { p!["Dry"] = false; p["WaterKw"] = 0; }
            var w = SaveGame.Read(json.ToJsonString()); w.Money = 100_000_000; Set(w);
            w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); Go(w, World.DayTicks + 1_200); return w;
        }
        void Set(World w) { foreach (var p in w.Plants) foreach (var port in p.Ports) if (WaterTests.Offer(w, port) is { } pump) WaterTests.Mast(w, pump); }
        int Left(World w, out int income) { w = Travel(w, FreePlace(w)); Go(w, 2_400); income = (int)w.Regions.IncomePerMinute; return w.Realm.FactoryMw; }
        int mw = Left(Wet(), out int all);
        var w = Wet(); foreach (var p in w.WaterPumps.ToList()) w.Remove(p.X, p.Y); int none = Left(w, out int nothing);
        Check("Wasserpumpen weg und gleich gegangen: Die Region liefert und verdient nichts mehr", mw > 5 && all > 0 && none == 0 && nothing == 0, $"vorher {mw} MW und {all} $, dann {none} MW und {nothing} $");
        foreach (int wait in new[] { 0, 20, 45 })
        {
            w = Wet(); foreach (var p in w.WaterPumps.ToList()) w.Remove(p.X, p.Y); Go(w, 60); Set(w); Go(w, wait); int again = Left(w, out int back);
            Check($"Wasserpumpen kurz weg, {wait} Ticks später gegangen: Die Region verdient wie vorher", again >= mw - 2 && back >= all * 97 / 100, $"{again} von {mw} MW, {back} von {all} $");
        }
    }

    /// <summary>Morgens weg, abends zurück: Die Sandspeicher haben den Tag über geladen, die Nacht bleibt hell.</summary>
    static void Evening(Checker Check)
    {
        foreach (var (tiles, sand, export) in new[] { (16, 6, true), (16, 10, true), (10, 5, false) })
        {
            var w = SunExport(tiles, sand, true); if (!export) w.Remove(63, 8); Go(w, 3 * World.DayTicks); w = Copied(w); int to = FreePlace(w);
            int stay = DarkIn(Copied(w), 2 * World.DayTicks);
            foreach (var (go, back) in new[] { (1_000, 16_800), (22_000, 12_000), (6_000, 5_000) })
            {
                var a = Copied(w); Until(a, go); var twin = Copied(a); Until(twin, back); double kept = twin.SandStores.Average(s => s.Level);
                a = Travel(a, to); Until(a, back); a = Travel(a, 0); var again = Copied(a); double filled = a.SandStores.Average(s => s.Level);
                int dark = DarkIn(a, World.DayTicks); Go(again, World.DayTicks);
                string way = $"{tiles} Kacheln, {sand} Speicher{(export ? " und Fernleitung" : "")}, weg um {go}, zurück um {back}";
                Check($"Nach der Rückkehr bleibt es hell: {way}", dark <= stay, $"{dark} Ticks dunkel, ohne Reise {stay}, Speicher {filled:P0}, ohne Reise {kept:P0}");
                Check($"Die Speicher sind so voll, als wäre man geblieben: {way}", Math.Abs(filled - kept) < 0.12, $"{filled:P0} und {kept:P0}");
                Check($"Laden gleich nach der Rückkehr ergibt dasselbe: {way}", a.Checksum() == again.Checksum());
            }
        }
    }

    /// <summary>Die Fernleitung nimmt nur, was die Speicher bis zum Morgen übrig haben.</summary>
    static void Line(Checker Check)
    {
        var b = SunExport(16, 6, false); Until(b, 17_000); string save = SaveGame.Write(b);
        foreach (int percent in new[] { 24, 28, 30, 32, 34, 36, 40, 60, 90 })
        {
            World Night(bool line)
            {
                var w = SaveGame.Read(save); foreach (var s in w.SandStores) s.Planned = s.Stored = s.Capacity * percent / 100;
                if (!line) w.Remove(63, 8);
                return w;
            }
            var with = Night(true); int without = DarkIn(Night(false), 12_000), dark = 0; long sent = 0;
            for (int i = 0; i < 12_000; i++) { with.Step(); if (!with.City.FullyLit) dark++; sent += with.ExportKw; }
            Check($"Speicher am Abend zu {percent} % voll: Die Fernleitung macht die Nacht nicht dunkler", dark <= without + 20 && sent > 0, $"{dark} Ticks dunkel, ohne Leitung {without}, hinaus {sent / 12_000} kW");
            int stops = with.FinaleTries; Go(with, World.DayTicks);
            Check($"und die Abschlussaufgabe bricht nicht dauernd ab: {percent} %", stops <= (percent < 60 ? 2 : 0) && with.FinaleTries == stops && with.FinaleDone, $"{stops} Abbrüche");
        }
    }

    /// <summary>Nimmt das Land schon Strom ab, bringt Weggehen genauso viel wie Bleiben. Das gilt auch für Solarstrom, den es nur mittags übrig gibt.</summary>
    static void Country(Checker Check)
    {
        foreach (var (name, make) in new (string, Func<World>)[]
        {
            ("Kohle", () => { var w = Mined(10); w.Money = 100_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); return w; }),
            ("Solar mit vier Speichern", () => SunExport(16, 4, true)), ("Solar mit acht Speichern", () => SunExport(16, 8, true)),
        })
        {
            var w = make(); Go(w, 2 * World.DayTicks); w = Copied(w); JoinCountry(w); Go(w, 7 * World.DayTicks); int to = FreePlace(w); var home = w.Realm[Layer.Country]!.Places[0]; long said = w.Regions.IncomeIfLeft * 20;
            var gone = Travel(Copied(w), to); long start = Sold(w), sent = 0; for (int i = 0; i < World.DayTicks; i++) { w.Step(); sent += w.ExportKw; }
            long stay = Sold(w) - start; Go(gone, 1_200); long idle = gone.Regions.Idle[0].DayMoney; var there = gone.Realm[Layer.Country]!.Places[0];
            Check($"Das Land kauft mit, Gehen bringt so viel wie Bleiben: {name}", home.TakenMw > 0 && there.TakenMw > 0 && sent > 0 && stay > 0 && Math.Abs(idle - stay) * 100 <= stay * 8 && Math.Abs(said - stay) * 100 <= stay * 8,
                $"geblieben {stay}, gegangen {idle}, Anzeige {said} $ am Tag, ins Land {sent / World.DayTicks} kW, dann {there.TakenMw} von {there.OfferMw} MW");
        }
    }

    /// <summary>Eine Region, in der nichts steht und keine Stadt gewachsen ist, gehört wieder zur Landkarte, auch wenn dort kurz Licht brannte.</summary>
    static void Given(Checker Check)
    {
        var w = Open(); var b = w.Realm[Layer.Country]!; int to = FreePlace(w); Go(w, 200); w = Travel(w, to); var here = b.Places[to]; var c = w.Cities[0];
        Put<Pole>(w, EntityKind.Pole, w.StartX, w.StartY); c.Revenue = 5; typeof(City).GetProperty(nameof(City.CoalGot))!.SetValue(c, 40L);
        Go(w, 40); long coal = w.CoalToCities; w.Remove(w.StartX, w.StartY);
        var grown = Copied(w); w = Travel(w, 0); b = w.Realm[Layer.Country]!; Go(w, 40);
        Check("Nur kurz Licht gemacht und alles abgerissen: Der Ort ist wieder frei", !b.Places[to].Own && w.Regions.Idle.Count == 0 && w.Regions.CanFound(to), $"{b.Places[to].Own} {w.Regions.Idle.Count}");
        Check("Die gelieferte Kohle bleibt in der Übersicht", coal == 40 && w.CoalToCities == coal && Copied(w).CoalToCities == coal, $"{coal} dann {w.CoalToCities}");
        c = grown.Cities[0]; c.SetSteps(c.Steps + 1); grown = Travel(grown, 0);
        Check("Ist dort eine Stadt gewachsen, bleibt es deine Region", grown.Regions.IsIdle(to) && grown.Realm[Layer.Country]!.Places[to].Own);
    }

    /// <summary>Die Prüfung des Landes steht erst wieder bereit, wenn auch die neue eigene Region fertig ist.</summary>
    static void Exams(Checker Check)
    {
        foreach (var state in new[] { ExamState.Ready, ExamState.Failed, ExamState.Passed })
        {
            var w = Open(); var b = w.Realm[Layer.Country]!; int to = FreePlace(w); Go(w, 200); b.Exam = state;
            w = Travel(w, to); Put<Pole>(w, EntityKind.Pole, w.StartX, w.StartY); Go(w, 40); b = w.Realm[Layer.Country]!;
            Check(state == ExamState.Passed ? "Geschafft bleibt geschafft" : $"Neue eigene Region: Die Prüfung wartet, bis sie fertig ist ({state})", b.Places[to].Own && b.Exam == (state == ExamState.Passed ? state : ExamState.Locked) && !b.StartExam(), $"{b.Exam}");
        }
    }

    /// <summary>Ein Müllkraftwerk lebt von allen, die im Ort wohnen, nicht nur von denen, die deine Fabrik dort schon versorgt.</summary>
    static void Rubbish(Checker Check)
    {
        var w = Open(); w.Money = 1_000_000_000; var b = w.Realm[Layer.Country]!; Go(w, 200); foreach (var t in Enum.GetValues<RealmTech>()) w.Realm.Research.Learn(t);
        var spot = Enumerable.Range(0, b.Map.Count).Where(i => b.Why(StationKind.Waste, i) == BuildLimit.None && b.TownNear(i) is { } t && w.Regions.CanFound(t.Index)).Cast<int?>().FirstOrDefault();
        if (spot is not { } at || w.Do(CommandType.BoardBuild, at, (int)StationKind.Waste) != 1) { Check("Müllkraftwerk findet einen Platz", false, $"{spot}"); return; }
        var town = b.TownNear(at)!; Go(w, 400); int Can(World x) { var c = x.Realm[Layer.Country]!; return c.StationAt(at)!.Can; }
        foreach (var l in b.Lines.Where(l => l.A == at || l.B == at).ToList()) w.Do(CommandType.BoardCut, l.A, l.B); Go(w, 200); // sonst versorgst du den Ort schon über das Land
        int before = Can(w); string why = $"{town.Name} {town.Connected} {w.Regions.CanFound(town.Index)}";
        w = Travel(w, town.Index); Put<Pole>(w, EntityKind.Pole, w.StartX, w.StartY); Go(w, 200);
        Check("Müllkraftwerk läuft weiter, wenn du den Ort selbst übernimmst", before > 0 && w.Realm[Layer.Country]!.Places[town.Index].Own && Can(w) >= before, $"{before} dann {Can(w)} MW, {why}");
    }

    /// <summary>Geht zu einer Uhrzeit weg und kommt zu einer anderen wieder. Daneben läuft dieselbe Region, in der man geblieben ist.</summary>
    static (World Stay, World Back) Trip(World w, int go, int back, Action<World>? change = null)
    {
        w = Copied(w); int to = FreePlace(w); Until(w, go); change?.Invoke(w); var stay = Copied(w); Until(stay, back);
        w = Travel(w, to); Until(w, back); return (stay, Travel(w, 0));
    }
    static World Opened(World w) { w.Step(); w = Copied(w); Go(w, 3 * World.DayTicks); w.FinaleDone = true; w.Realm.RegionDone = true; w.Money = 1_000_000_000; w.Do(CommandType.RealmOpen, 0); return w; }
    static string Levels(World w) => string.Join(" ", w.SandStores.Select(s => $"{s.Level * 100:0}"));

    /// <summary>Türme mit geteilten Speichern, mit zwei Netzen und mit Speichern ohne Kabel: Nach der Rückkehr wird es nicht dunkler, als wenn man geblieben wäre.</summary>
    static void Towers(Checker Check)
    {
        void Same(string name, World w, (int, int)[] trips, Action<World>? change = null)
        {
            foreach (var (go, back) in trips)
            {
                var (stay, home) = Trip(w, go, back, change); string a = Levels(stay), b = Levels(home); 
                double less = stay.SandStores.Zip(home.SandStores).Max(p => p.First.Level - p.Second.Level);
                int dark = DarkIn(stay, World.DayTicks), late = DarkIn(home, World.DayTicks);
                Check($"{name}: weg um {go}, zurück um {back}", late <= dark + 60 || dark > 0 && less < 0.06, // wo es ohnehin jede Nacht dunkel wird, zählt nur der Vorrat
                     $"{late} Ticks dunkel, geblieben {dark}, Speicher {b}, geblieben {a}");
            }
        }
        foreach (var (left, right) in new[] { (2, 2), (0, 3), (3, 0) })
        {
            long? free = null;
            foreach (bool first in new[] { true, false })
            {
                var w = Opened(TwoTowers(first, left, right, 60, 25_000)); long now = w.PlanOf(w.City)!.Free; string name = $"Zwei Türme, eigene Speicher {left} und {right}, {(first ? "linker" : "rechter")} zuerst gebaut";
                Same(name, w, [(14_000, 13_000), (1_000, 16_800)]);
                if (free is { } f) Check($"Welcher Turm zuerst stand, ändert fast nichts ({left} und {right})", Math.Abs(now - f) <= 1_200, $"{f} und {now} kW frei"); else free = now;
            }
        }
        var two = TowerFor(2, true, 2_000, 56); foreach (var c in two.Cities) c.SetSteps(c.MaxSteps);
        Same("Ein Turm, zwei Netze, eins braucht kaum etwas", Opened(two), [(14_000, 13_000), (1_000, 16_800), (6_000, 5_000)]);
        var one = TowerFor(1, true, mirrors: 60); one.City.SetSteps(one.City.MaxSteps);
        Same("Drei Speicher eben erst gebaut, noch ohne Kabel", Opened(one), [(14_000, 13_000), (20_000, 12_000), (2_000, 8_000)], w => { foreach (var s in w.SandStores) if (s.X < 50) s.Stored = s.Planned = 0; });
    }

    /// <summary>Mehrere Netze mit verschiedenen Vorräten und Preisen: Die Grenze kürzt nicht, was dort wirklich verdient wird.</summary>
    static void Nets(Checker Check)
    {
        foreach (var (a, b, priceA, priceB, tower) in new[] { (2, 6, 360, 360, true), (2, 8, 300, 450, true), (2, 5, 300, 450, false), (2, 6, 300, 450, false), (2, 8, 450, 300, false) })
        {
            var w = Opened(TowerCoal(a, b, priceA, priceB, tower)); int to = FreePlace(w); long start = Sold(w); Go(w, World.DayTicks); long stay = Sold(w) - start, idle = Travel(w, to).Regions.Idle[0].DayMoney;
            Check($"Zwei Netze: {(tower ? "Turm und " : "")}{a} Minen zu {priceA} $, {b} Minen zu {priceB} $", stay > 0 && Math.Abs(idle - stay) * 100 <= stay * 6, $"geblieben {stay}, gegangen {idle} $ am Tag");
        }
    }

    /// <summary>Das Land kauft nicht mehr: Übriger Strom geht wieder ans große Netz, aber nur, wo auch eine Stadt hängt.</summary>
    static void Cut(Checker Check)
    {
        foreach (var (name, make, near) in new (string, Func<World>, int)[] { ("", () => OwnLine(false), 3), (", Fernleitung am eigenen Netz", () => OwnLine(true), 3), (", Strom aus Solar", () => SunExport(16, 6, true), 8) })
        {
            var w = make(); Go(w, 1_000); w = Copied(w); JoinCountry(w, 3); Go(w, 6 * World.DayTicks); int to = FreePlace(w);
            void Off(World x) { foreach (var l in x.Realm[Layer.Country]!.Lines.ToList()) x.Do(CommandType.BoardCut, l.A, l.B); Go(x, 2_400); }
            var gone = Travel(Copied(w), to); Off(gone); long idle = gone.Regions.Idle[0].DayMoney; Off(w); long start = Sold(w); Go(w, World.DayTicks); long stay = Sold(w) - start;
            Check($"Leitung im Land gekappt, während man weg ist{name}", w.ExportKw == 0 && Math.Abs(idle - stay) * 100 <= stay * near, $"geblieben {stay}, gegangen {idle} $ am Tag");
        }
    }

    /// <summary>Was das Land in der Zwischenzeit genommen hat, fehlt bei der Rückkehr in den Speichern.</summary>
    static void Drawn(Checker Check)
    {
        var w = SunExport(16, 6, true); Go(w, World.DayTicks); w = Copied(w); JoinCountry(w, 2); Go(w, 6 * World.DayTicks);
        foreach (var (go, back) in new[] { (6_000, 5_000), (15_000, 22_500), (17_000, 500), (1_000, 16_800) })
        {
            var (stay, home) = Trip(w, go, back); double a = stay.SandStores.Average(s => s.Level), b = home.SandStores.Average(s => s.Level); int dark = DarkIn(home, World.DayTicks);
            Check($"Das Land nahm mit, die Speicher wissen es: weg um {go}, zurück um {back}", Math.Abs(a - b) < 0.12 && dark == 0, $"{b:P0}, geblieben {a:P0}, {dark} Ticks dunkel");
        }
    }

    /// <summary>Rückkehr nach kurzer und langer Zeit: Wer dann speichert und lädt, spielt genau dasselbe Spiel weiter.</summary>
    static void Reload(Checker Check)
    {
        foreach (var (name, make) in new (string, Func<World>)[] { ("zwei Netze", () => TwoNets(4)), ("Turm für zwei Netze", () => TowerFor(2, true)), ("Turm und Kohle", () => TowerCoal(2, 8)), ("zwei Türme", () => TwoTowers(true, 2, 2, 60, 25_000)), ("Solar mit Fernleitung", () => SunExport(16, 6, true)), ("Öl, eine Leitung für zwei Netze", () => OilNets()), ("Raffinerie", () => OilTests.Works(true, true)) })
        {
            var w = make(); WindTests.Learn(w, Tech.Wind, Tech.Batteries); w.GivePieces(EntityKind.Battery, 8); w.GivePieces(EntityKind.Turbine, 20); int put = 0;
            foreach (var c in w.Cables.Where((_, i) => i % 9 == 4).ToList()) if (put < 14 && w.TryPlace(put % 3 == 0 ? EntityKind.Battery : EntityKind.Turbine, c.X + 1, c.Y, Dir.East)) put++;
            w = Opened(w); int to = FreePlace(w); var away = Travel(w, to); long left = away.Tick; var bad = new List<string>();
            foreach (int t in new[] { 1, 399, 401, 7_003, 24_000, 61_234 })
            {
                while (away.Tick < left + t) away.Step();
                var back = Travel(Copied(away), 0); var again = Copied(back);
                foreach (int more in new[] { 0, 1, 19, 300, 2_000 }) { Go(back, more); Go(again, more); if (back.Checksum() != again.Checksum()) { bad.Add($"{t}+{more}"); break; } }
                if (back.Stores.Any(s => s.Stored > s.Capacity || s.Stored < 0)) bad.Add($"{t}: Vorrat");
            }
            Check($"Nach der Rückkehr gespeichert und geladen: {name}", bad.Count == 0, bad.Count == 0 ? $"{put} Windräder und Batterien dabei" : string.Join(", ", bad));
        }
    }

    /// <summary>Verlassene Region mit Öl: zahlt nur, was noch dasteht, und nimmt nichts mit in die nächste, was dorthin gehört.</summary>
    static void Oil(Checker Check)
    {
        var w = Opened(OilTests.Stage1(4, 2, 2, 25_000)); int to = FreePlace(w); long Pays(Action<World> change) { var x = Copied(w); change(x); Go(x, 1); return Travel(x, to).Regions.Idle[0].DayMoney; }
        long all = Pays(_ => { }), one = Pays(x => { foreach (var p in x.Pumps.Skip(1).ToList()) x.Remove(p.X, p.Y); }), dry = Pays(x => { foreach (var p in x.Pumps.ToList()) x.Remove(p.X, p.Y); }),
            unlit = Pays(x => { foreach (var p in x.Poles.ToList()) x.Remove(p.X, p.Y); }), plant = Pays(x => { foreach (var b in x.Burners.ToList()) x.Remove(b.X, b.Y); });
        Check("Öl: Vor der Abreise Pumpen, Masten oder Kraftwerke abreißen bringt weniger", all > 0 && one < all * 9 / 10 && one > 0 && dry == 0 && unlit < all && unlit > 0 && plant == 0, $"alles {all}, eine Pumpe {one}, keine {dry}, kein Mast {unlit}, kein Kraftwerk {plant} $ am Tag");
        long burned = w.OilBurned; var next = Travel(Copied(w), to); var home = Travel(Copied(next), 0);
        Check("Öl: Zähler und Forschung gehen mit, Rohre und Felder bleiben dort", burned > 0 && next.OilBurned == burned && next.Knows(Tech.Oil) && next.Pipes.Count + next.Pumps.Count + next.Burners.Count == 0 && next.OilFields.All(f => f.Held == f.Room)
            && home.Pipes.Count == w.Pipes.Count && home.OilFields.Sum(f => f.Held) == w.OilFields.Sum(f => f.Held) && home.PipeNets.Sum(n => n.Grams) == w.PipeNets.Sum(n => n.Grams), $"{burned} kg, {next.OilFields.Count} Felder in der neuen Region");
        OilTests.Draw(next, (next.StartX, next.StartY), (next.StartX + 3, next.StartY)); int pipes = next.Pipes.Count; next = Travel(next, 0);
        Check("Öl: Schon ein Rohr hält die neue Region besetzt", pipes > 0 && next.Regions.Idle.Count == 1 && next.Regions.Idle[0].Place == to, $"{pipes} Rohre, {next.Regions.Idle.Count} ruhende Regionen");
    }

    /// <summary>Zufällig gemischte Region: Sonne, Sand, Batterien, Wind, Kohle, Öl, dazu manchmal eine zweite Stadt mit eigenem Netz an derselben Ölleitung.</summary>
    static World Mixed(Random r, out string what, int most = 130)
    {
        int tiles = r.Next(0, 9), sand = r.Next(0, 8), wind = r.Next(0, 3) * 4, bat = r.Next(0, 5), pumps = r.Next(0, 5), burners = r.Next(1, 4), tanks = r.Next(0, 5), coal = r.Next(0, 3); bool two = r.Next(2) == 0, steady = r.Next(2) == 0;
        int goal = r.Next(20, most) * 1000;
        var p0 = steady ? Even(0, goal) : CityPlans.Of(0, 2) with { GoalKw = goal, Type = CityTypes.Small, DollarsPerMwh = r.Next(250, 500) };
        var p1 = Even(1, r.Next(5, 40) * 1000) with { DollarsPerMwh = r.Next(250, 500) };
        var w = new World(200, 130, 1, new MapData(200, 130, 1, Biomes.Meadow) { Start = (4, 124) }, two ? [City.Square(170, 20, p0), City.Square(170, 100, p1)] : [City.Square(170, 20, p0)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals, Tech.Blasting, Tech.Oil, Tech.Gas, Tech.Wind, Tech.Batteries); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        w.PutOre(ItemType.Oil, 4, 4, 8);
        for (int i = 0; i < pumps; i++) { bool left = i % 2 == 0; Put<Pump>(w, EntityKind.Pump, left ? 5 : 8, 4 + 2 * (i / 2), left ? Dir.East : Dir.West); }
        OilTests.Draw(w, (7, 4), (7, 105)); for (int i = 0; i < tanks; i++) Put<OilTank>(w, EntityKind.Tank, 5, 30 + 2 * i);
        for (int i = 0; i < burners; i++) { int y = 14 + 5 * i; Put<Burner>(w, EntityKind.OilPlant, 14, y); OilTests.Draw(w, (7, y + 1), (13, y + 1)); w.TryPlace(EntityKind.Cable, 17, y + 1, Dir.East); }
        Wire(w, 18, 4, 18, 90); Wire(w, 18, 23, 169, 23); w.TryPlace(EntityKind.Pole, 10, 7, Dir.East); w.TryPlace(EntityKind.Pole, 17, 11, Dir.East);
        if (two) { Put<Burner>(w, EntityKind.OilPlant, 14, 102); OilTests.Draw(w, (7, 103), (13, 103)); Wire(w, 17, 103, 169, 103); }
        for (int i = 0; i < tiles; i++) { int x = 22 + 11 * (i % 8), y = 26 + 11 * (i / 8); SunTile(w, x, y, EntityKind.CrystalModule); Wire(w, x + 9, y + 4, x + 10, y + 4); Wire(w, x + 10, y + 4, x + 10, 23); }
        for (int i = 0; i < sand; i++) w.TryPlace(EntityKind.SandStore, 19, 50 + 4 * i, Dir.East);
        w.GivePieces(EntityKind.Battery, 9); w.GivePieces(EntityKind.Turbine, 30);
        for (int i = 0; i < bat; i++) w.TryPlace(EntityKind.Battery, 120 + 4 * i, 20, Dir.East); for (int i = 0; i < wind; i++) w.TryPlace(EntityKind.Turbine, 60 + 5 * i, 20, Dir.East);
        for (int i = 0; i < coal; i++) { int x = 30 + 14 * i; if (!w.TryPlace(EntityKind.Plant2, x, 60, Dir.North)) continue; w.Plants[^1].Coal = 1; Wire(w, x + 1, 59, x + 1, 57); for (int y = 64; y < 90; y++) w.TryPlace(EntityKind.Belt, x + 1, y, Dir.North); int n = r.Next(2, 8); for (int m = 0; m < n; m++) { int y = 66 + m / 2 * 3, mx = m % 2 == 0 ? x - 1 : x + 2; w.PutCoal(mx, y, 2); if (w.TryPlace(EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West)) w.Miners[^1].OwnPower = true; } }
        if (coal > 0) Wire(w, 18, 57, 60, 57);
        what = $"{w.Inverters.Count} Kacheln {w.SandStores.Count} Sand {w.Turbines.Count} Wind {w.Batteries.Count} Batt, Öl {pumps}/{burners}/{tanks}, {w.Plants.Count} Kohle mit {w.Miners.Count} Minen, {w.City.Plan.GoalKw / 1000} MW{(steady ? "" : " abends mehr")}{(two ? $", zweite {p1.GoalKw / 1000} MW" : "")}";
        return w;
    }
    /// <summary>Zufällig gemischte Regionen: weggehen, nach zufälliger Zeit wiederkommen, daneben dieselbe, in der man geblieben ist. Mehr Fälle mit FAELLE=100, andere mit SAAT=2.</summary>
    static void Mixes(Checker Check)
    {
        int n = int.Parse(Environment.GetEnvironmentVariable("FAELLE") ?? "12"), seed = int.Parse(Environment.GetEnvironmentVariable("SAAT") ?? "2"), money = 0; var odd = new List<string>(); var gate = new object();
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            var r = new Random(seed * 1_000 + k); var w = Mixed(r, out string what); w.City.SetSteps(Math.Max(1, w.City.MaxSteps * r.Next(10, 101) / 100)); foreach (var c in w.Cities.Skip(1)) c.SetSteps(c.MaxSteps);
            w = Opened(w); Go(w, r.Next(World.DayTicks)); int to = FreePlace(w), trip = r.Next(1_000, 60_000);
            var gone = Travel(Copied(w), to); long idle = gone.Regions.Idle[0].DayMoney;
            var stay = Copied(w); long start = Sold(stay); int steps = stay.Cities.Sum(c => c.Steps); Go(stay, World.DayTicks); long real = Sold(stay) - start;
            bool off = stay.Cities.Sum(c => c.Steps) == steps && Math.Abs(idle - real) * 100 > real * 15 + 1_000; // solange die Tanks noch voll sind, verdient man beim Bleiben etwas mehr als auf Dauer
            stay = Copied(w); Go(stay, trip); while (gone.Tick < stay.Tick) gone.Step(); var home = Travel(gone, 0); for (int i = 0; i < home.Cities.Count; i++) home.Cities[i].SetSteps(stay.Cities[i].Steps); // gleich große Städte
            var one = Copied(home); var two = Copied(home); Go(one, 700); two = Copied(two); Go(two, 700); bool same = one.Checksum() == two.Checksum();
            int dark = DarkIn(stay, World.DayTicks), late = DarkIn(home, World.DayTicks);
            lock (gate)
            {
                if (off) { money++; what += $", Geld {idle} statt {real}"; }
                if (!same || dark < 500 && late > dark + 200 || off) odd.Add($"\n   Fall {k}: {what}, {trip} Ticks weg, dunkel {late}, geblieben {dark}{(same ? "" : ", geladen anders")}");
            }
        });
        Check($"{n} zufällig gemischte Regionen verlassen und wiederbesucht", odd.Count == money && money <= n / 10, string.Concat(odd));
    }
}
