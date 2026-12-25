using Fabrik.Sim;
using static ExportTests;

// Weggehen und Wiederkommen in den Fällen, die sich beim Prüfen als heikel gezeigt haben: volle Öfen, mehrere Netze, Türme, Sandspeicher am Abend, das Land als Käufer.
static partial class RegionTests
{
    static World Copied(World w) => SaveGame.Read(SaveGame.Write(w));
    static long Sold(World w) => w.Earned - w.LevelBonus - w.Fines - w.Regions.Earned;
    static CityPlan Even(int i, int kw) => CityPlans.Of(i, 2) with { GoalKw = kw, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } };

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
    static void SunTile(World w, int x, int y, EntityKind kind = EntityKind.Module)
    {
        w.GivePieces(kind, 8);
        for (int k = 0; k < 9; k++) if (k != 4) Put<SunModule>(w, kind, x + 3 * (k % 3), y + 3 * (k / 3));
        Put<Inverter>(w, EntityKind.Inverter, x + 3, y + 3);
        foreach (int k in new[] { 0, 1, 2, 6, 7, 8 }) w.TryPlace(EntityKind.Cable, x + k, y + 4, Dir.East);
    }

    /// <summary>Ein Sonnenturm mit je drei Speichern links und rechts. Rechts hängt eine Stadt an ihrem eigenen Netz, bei zwei Städten auch links.</summary>
    static World TowerFor(int cities, bool pole)
    {
        List<City> all = [City.Square(105, 60, Even(0, 25_000))]; if (cities == 2) all.Add(City.Square(3, 60, Even(1, 25_000)));
        var w = new World(120, 90, 1, new MapData(120, 90, 1, Biomes.Meadow) { Start = (4, 84) }, all) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        Put<SunTower>(w, EntityKind.SunTower, 50, 50);
        for (int i = 0; i < 3; i++) { Put<SandStore>(w, EntityKind.SandStore, 54 + 3 * i, 50); Put<SandStore>(w, EntityKind.SandStore, 47 - 3 * i, 50); }
        if (pole) Put<Pole>(w, EntityKind.Pole, 54, 54);
        Wire(w, 63, 51, 63, 63); Wire(w, 63, 63, 104, 63);
        if (cities == 2) { Wire(w, 40, 51, 40, 63); Wire(w, 40, 63, 3 + w.Cities[1].Layout.Width, 63); }
        w.GivePieces(EntityKind.Mirror, 400); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Take(80)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
        foreach (var c in w.Cities) c.SetSteps(3);
        return w;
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
}
