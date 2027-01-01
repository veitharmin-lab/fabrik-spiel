using Fabrik.Sim;
using static WindTests;

/// <summary>Solar: Sonnenlauf, Tagesrechnung, Module, Sandspeicher, Sonnenturm.</summary>
static class SunTests
{
    public static void Run(Action<string, bool, string> check)
    {
        TestParts.Run(check, c => Arc((n, ok, i) => c(n, ok, i)), c => Plan((n, ok, i) => c(n, ok, i)), Fields, Sand, Nights, Deals, Towers, Growing, Shared, Factories, Areas, Swap, Saves, Export, Fast);
    }

    // ---- Kleine Welten zum Ausprobieren ----

    /// <summary>Wiese mit einer Stadt rechts und allem, was Solar braucht, freigeschaltet.</summary>
    static World Sunny(int goal = 25_000, int width = 90, int height = 60, bool steady = true, Biome? biome = null)
    {
        var plan = CityPlans.Of(0, 1) with { GoalKw = goal, Type = steady ? CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } : CityTypes.Small };
        var map = new MapData(width, height, 1, biome ?? Biomes.Meadow) { Start = (4, height - 6) };
        var w = new World(width, height, 1, map, [City.Square(width - 12, height / 2 - 3, plan)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals);
        while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity); // hier geht es nicht um dicke Kabel
        return w;
    }
    /// <summary>Ein Wechselrichter mit acht Modulen darum, dazu das Kabel nach rechts hinaus.</summary>
    static Inverter Tile(World w, int x, int y, EntityKind kind = EntityKind.Module)
    {
        for (int i = 0; i < 9; i++) if (i != 4) Put<SunModule>(w, kind, x + 3 * (i % 3), y + 3 * (i / 3));
        var v = Put<Inverter>(w, EntityKind.Inverter, x + 3, y + 3);
        for (int i = 6; i < 9; i++) w.TryPlace(EntityKind.Cable, x + i, y + 4, Dir.East);
        return v;
    }
    /// <summary>Solarpark links von der Stadt: Kacheln in Reihen, Sandspeicher an der Sammelleitung.</summary>
    internal static World Park(int tiles, int sand, int goal, bool steady = true, int start = 0)
    {
        var w = Sunny(goal, 110, 90, steady); var c = w.City;
        for (int i = 0; i < tiles; i++) { int x = 4 + 9 * (i % 6), y = 3 + 9 * (i / 6); Tile(w, x, y); for (int j = 0; j < 3; j++) w.TryPlace(EntityKind.Cable, x + j, y + 4, Dir.East); }
        for (int r = 0; r * 6 < tiles; r++) Wire(w, 4 + 9 * Math.Min(6, tiles - r * 6), 7 + 9 * r, 60, 7 + 9 * r);
        Wire(w, 60, 1, 60, 86); Wire(w, 60, c.Y + 3, c.X - 1, c.Y + 3);
        for (int i = 0; i < sand; i++) Put<SandStore>(w, EntityKind.SandStore, i % 2 == 0 ? 61 : 57, 60 + 4 * (i / 2) - 4 * 12 * (i / 12) - (i >= 12 ? 0 : 0));
        c.SetSteps(start);
        return w;
    }
    /// <summary>Kohlekraftwerk am selben Netz mit einer einzigen Mine, die nicht für volle Leistung reicht.</summary>
    static Plant Coal(World w)
    {
        var p = Put<Plant>(w, EntityKind.Plant, 80, 60); Wire(w, 60, 58, 84, 58); Wire(w, 84, 58, 84, 61); w.TryPlace(EntityKind.Cable, 83, 61, Dir.East);
        w.PutCoal(70, 60, 4); Put<Miner>(w, EntityKind.Miner, 70, 60).OwnPower = true; for (int x = 72; x < 80; x++) Put<Belt>(w, EntityKind.Belt, x, 61);
        return p;
    }
    static void Day(World w, int dayTick) { while (w.DayTick != dayTick) w.Step(); }

    // ---- Fläche und Wechselrichter ----

    static void Fields(Checker Check)
    {
        {
            var w = Sunny(); var v = Tile(w, 20, 20); var c = w.City; Wire(w, 29, 24, c.X - 1, c.Y + 3); w.Step();
            var f = w.SunFields.Single();
            Check("Solar: acht Module liegen in einer Fläche", f.Modules.Count == 8 && f.Inverters.Single() == v && v.Fields.Single() == f);
            Check("Solar: ein Modul am Rand hat zwei gedeckte Seiten, eins am Wechselrichter drei", f.Modules.Count(m => m.Covered == 2 && m.YieldPercent == 90) == 4 && f.Modules.Count(m => m.Covered == 3 && m.YieldPercent == 95) == 4);
            int all = (4 * 90 + 4 * 95) * SunRules.ModuleKw / 100 * 90 / 100;
            Check("Solar: der Wechselrichter sammelt alles, auch mit 90 % Licht", v.ModulesKw == all, $"{v.ModulesKw} statt {all} kW");
            int low = 0; bool dark = true, right = true; long made = 0;
            for (int i = 0; i < World.DayTicks; i++)
            {
                w.Step(); int want = Math.Min(20_000, (int)((long)all * SunRules.ArcAt(w.DayTick) / SunRules.Full));
                if (v.AvailableKw != want) low++;
                if (w.DayTick >= SunRules.Sunset + 5) dark &= v.LoadKw == 0 && w.SunKw == 0;
                right &= v.LoadKw <= v.AvailableKw; made += v.LoadKw;
            }
            Check("Solar: den ganzen Tag folgt er dem Bogen", low <= 1 && right && dark && made > 0, $"{low} Ticks daneben");
            Check("Solar: über den Tag stimmt die Stromrechnung", w.PlantsKw == w.FactoryKw + w.SuppliedKw + w.LabKw + w.LossKw + w.ChargeKw + w.ExportKw);
            Check("Solar: nur Module, dann wächst die Stadt nicht, und sie sagt warum", c.NightShort && w.HasSun(c) && c.Limit is CityLimit.NoPower or CityLimit.NoNight, $"{c.Limit}");
            Day(w, 8_000); w.Step(); Check("Solar: mittags sagt sie, dass nachts Strom fehlt", c.Limit == CityLimit.NoNight, $"{c.Limit}");
        }
        {   // Kabel darunter, darüber laufen
            var w = Sunny(); Wire(w, 10, 21, 30, 21); w.GivePieces(EntityKind.Module, 3);
            Check("Solar: ein Modul liegt über einem Kabel", w.TryPlace(EntityKind.Module, 20, 20, Dir.East) && w.CableAt(20, 21) != null && w.CableAt(22, 21) != null);
            Check("Solar: ein Kabel passt auch nachträglich darunter", w.TryPlace(EntityKind.Cable, 21, 20, Dir.East) && !w.Fits(EntityKind.Inverter, 24, 20));
            w.Player.X = 19.5; w.Player.Y = 21.5; w.Player.MoveX = 1; Go(w, 40);
            Check("Solar: über Module kann man laufen", w.Player.X > 23, $"{w.Player.X:F1}");
            w.Player.MoveX = 0; bool a = w.TryPlan(EntityKind.Module, 40, 25, Dir.East), b = w.TryPlan(EntityKind.Cable, 41, 26, Dir.East);
            Check("Solar: auch geplant vertragen sich Kabel und Modul", a && b && w.Orders.Count == 2 && !w.FitsPlan(EntityKind.Inverter, 40, 25) && w.FitsPlan(EntityKind.Cable, 42, 26));
        }
        {   // Zwei Wechselrichter an einer Fläche
            var w = Sunny(); var a = Tile(w, 20, 20); var b = Tile(w, 29, 20); var c = w.City; w.Step();
            Check("Solar: ohne Anschluss teilen beide", w.SunFields.Count == 1 && a.ModulesKw == b.ModulesKw && a.Fields[0] == b.Fields[0]);
            Wire(w, 38, 24, c.X - 1, c.Y + 3); w.Step();
            Check("Solar: wer kein Netz hat, nimmt dem anderen nichts weg", !a.HasUse && a.ModulesKw == 0 && b.ModulesKw > 40_000, $"{a.ModulesKw}, {b.ModulesKw}");
            for (int x = 29; x < 32; x++) w.TryPlace(EntityKind.Cable, x, 24, Dir.East); w.Step();
            Check("Solar: hängen beide am Netz, teilen sie gleich", a.HasUse && Math.Abs(a.ModulesKw - b.ModulesKw) <= 1, $"{a.ModulesKw}, {b.ModulesKw}");
        }
        {   // Ruß
            var w = Sunny(); var v = Tile(w, 20, 20); w.Step(); int clean = v.ModulesKw;
            var p = Put<Plant>(w, EntityKind.Plant, 41, 20); w.Step(); int far = v.ModulesKw;
            w.Remove(41, 20); Put<Plant>(w, EntityKind.Plant, 40, 20); w.Step(); int near = v.ModulesKw, grey = w.Modules.Count(m => m.Sooty);
            Check("Solar: ein Kohlekraftwerk macht nur nahe Module grau", far == clean && grey == 3 && near < clean, $"{clean} {far} {near} kW, {grey} grau");
            w.Remove(40, 20); w.Step(); Check("Solar: ist es weg, sind sie wieder sauber", v.ModulesKw == clean);
        }
        {   // Wüste, Upgrade
            var w = Sunny(biome: Biomes.Desert); var v = Tile(w, 20, 20); w.Step();
            Check("Solar: in der Wüste kommt alles Licht an", v.ModulesKw == (4 * 90 + 4 * 95) * SunRules.ModuleKw / 100, $"{v.ModulesKw} kW");
            int before = v.ModulesKw; bool other = w.TryBuy(Upgrade.Plant1); w.Step(); other &= v.ModulesKw == before; while (w.TryBuy(Upgrade.Sun)) { } w.Step();
            Check("Solar: nur das eigene Upgrade wirkt, voll ausgebaut dreifach", other && v.ModulesKw == 3 * before && v.MaxKw == 3 * SunRules.InverterKw && w.ModuleKwOf(EntityKind.Module) == 3 * SunRules.ModuleKw, $"{v.ModulesKw} {v.MaxKw}");
        }
    }

    // ---- Sandspeicher ----

    static void Sand(Checker Check)
    {
        {
            var w = Park(2, 1, 15_000, start: 8); var s = w.SandStores[0]; var c = w.City; long took = 0, gave = 0, most = 0; bool sum = true;
            Go(w, World.DayTicks); s.Stored = 0; 
            for (int i = 0; i < World.DayTicks; i++) { w.Step(); took += s.ChargeKw; gave += s.LoadKw; most = Math.Max(most, s.Stored); sum &= w.PlantsKw == w.FactoryKw + w.SuppliedKw + w.LabKw + w.LossKw + w.ChargeKw + w.ExportKw; }
            Check("Sandspeicher: lädt am Tag, gibt in der Nacht", took > 0 && gave > 0 && most > 0);
            Check("Sandspeicher: 40 % kommen wieder heraus", Math.Abs(took * 40 / 100 - (s.Stored + gave)) < took / 200, $"hinein {took / 72_000_000.0:F2} MWh, heraus {gave / 72_000_000.0:F2}, übrig {s.Stored / 72_000_000.0:F2}");
            Check("Sandspeicher: in jedem Tick stimmt die Summe", sum);
        }
        {   // Kohle vor dem Speicher
            var w = Park(2, 2, 25_000, start: 20); var c = w.City; Coal(w); long order = 0, night = 0;
            Go(w, World.DayTicks, () => Fuel(w));
            for (int i = 0; i < World.DayTicks; i++) { Fuel(w); w.Step(); var p = w.Plants[0]; if (w.SandKw > 0 && p.LoadKw < p.AvailableKw) order++; if (w.SandKw > 0) night++; }
            Check("Sandspeicher: mit Sonne gibt erst die Kohle, dann der Sand", order == 0 && w.SandStores.All(s => s.Late), $"{night} Ticks Sand, {order} zu früh, Bedarf {c.DemandKw}");
        }
        {   // Ohne Sonne wie eine Batterie: vor der Kohle
            var w = Sunny(); Learn(w, Tech.Wind, Tech.Batteries); Put<SandStore>(w, EntityKind.SandStore, 40, 30); Wire(w, 43, 31, w.City.X - 1, 31); w.Step();
            Check("Sandspeicher: ohne Sonne im Netz hält er sich nicht zurück", !w.SandStores[0].Late);
        }
    }

    // ---- Wächst nur, was auch durch die Nacht kommt ----

    static void Nights(Checker Check)
    {
        foreach (var (tiles, sand, steady) in new[] { (5, 4, true), (5, 6, false), (3, 2, false), (10, 8, true) })
        {
            var w = Park(tiles, sand, 120_000, steady, 4); var c = w.City; int start = c.Steps; long dark = 0; int most = 0, row = 0; Go(w, 3_000);
            for (int i = 0; i < 12 * World.DayTicks; i++) { w.Step(); if (c.FullyLit) row = 0; else if (++row > 1) dark++; most = Math.Max(most, c.DemandKw); } // ein neues Stockwerk bekommt erst im nächsten Tick Strom
            Day(w, 8_000); w.Step();
            var p = w.PlanOf(c)!;
            Check($"Nacht: {tiles} Kacheln und {sand} Sandspeicher, die Stadt wächst bis an die Grenze und wird nie dunkel", c.Steps > start && dark == 0 && p.Lasts(-c.DemandKw / 100) && (c.NightShort ? p.Free < c.DemandKw / 20 + 2 * c.StepKw : true), $"von {start} auf {c.Steps} Stockwerke, {c.DemandKw} kW, {dark} Ticks dunkel, frei {p.Free} kW, {c.Limit}");
        }
        {   // Mit Kohle dazu, die nur halb so viel liefert, wie das Kraftwerk könnte
            var w = Park(4, 3, 120_000, start: 4); var c = w.City; var p = Coal(w);
            Go(w, World.DayTicks); long dark = 0; string log = ""; for (int i = 0; i < 12 * World.DayTicks; i++) { w.Step(); if (!c.FullyLit) { if (dark++ % 100 == 0) log += $"\n   Tag {w.Tick / World.DayTicks} {w.DayTick}: Bedarf {c.DemandKw} da {c.SuppliedKw}, Kohle {p.AvailableKw} {p.LoadKw} Vorrat {p.Coal} Dampf {p.Steam}, Sand {string.Join(" ", w.SandStores.Select(s => $"{s.LoadKw}/{s.Level:F3}"))}, Plan {w.PlanOf(c)!.SteadyKw}"; } }
            if (Environment.GetEnvironmentVariable("ZEITEN") != null) Console.WriteLine(log);
            Check("Nacht: Kohle zählt nur, so weit die Minen reichen", dark == 0 && c.DemandKw > 8_000, $"{c.DemandKw} kW, {dark} Ticks dunkel, Kraftwerk {p.Coal} Kohle");
        }
        {   // Steht der Speicher erst später, geht es weiter
            var w = Park(5, 0, 60_000, start: 4); var c = w.City; Go(w, 2 * World.DayTicks); int before = c.Steps;
            for (int i = 0; i < 4; i++) Put<SandStore>(w, EntityKind.SandStore, 61, 60 + 4 * i);
            Go(w, 4 * World.DayTicks); Check("Nacht: ohne Speicher Stillstand, mit Speicher geht es weiter", before == 4 && c.Steps > 10, $"{before} dann {c.Steps}");
        }
    }

    // ---- Verträge ----

    static void Deals(Checker Check)
    {
        int signed = 0, broken = 0; var all = new List<string>();
        for (int seed = 1; seed <= 16; seed++)
        {
            var r = new Random(seed); int tiles = r.Next(3, 13), sand = r.Next(0, 9);
            var w = Park(tiles, sand, r.Next(20, 90) * 1000, r.Next(2) == 0, r.Next(1, 20)); var c = w.City; c.Offered = true; int deals = 0; long shorts = 0;
            if (r.Next(3) == 0) Coal(w);
            Go(w, r.Next(World.DayTicks)); long before = w.Fines;
            for (int i = 0; i < 8 * World.DayTicks; i++)
            {
                w.Step();
                if (i % 1_397 == 0 && c.Offer is { Fits: true } && w.TrySign(0)) deals++;
                if (c.Contract is { } v && v.SuppliedKw < v.Kw) shorts++;
            }
            signed += deals; if (w.Fines > before) broken++;
            all.Add($"{seed}: {tiles} Kacheln {sand} Sand, Stadt {c.DemandKw}, {deals} Verträge bis {c.Contract?.Kw}, {shorts / 20} s zu wenig, {w.Fines} $ Strafe, {w.Plants.Count} Kohle");
        }
        if (Environment.GetEnvironmentVariable("ZEITEN") != null) foreach (string l in all) Console.WriteLine("       " + l);
        Check("Verträge: was mit Sonne als „Reicht“ gilt, kostet nie Strafe", signed >= 8 && broken == 0, $"{signed} Verträge, {broken} mit Strafe. {string.Join(" | ", all.Where(l => !l.Contains(", 0 $")))}");
        {
            var w = Park(5, 0, 25_000, start: 5); w.City.Offered = true; Day(w, 8_000); w.Step(); var o = w.City.Offer!.Value;
            Check("Verträge: nur mit Modulen passt keiner, und man sieht, was nachts fehlt", o is { Fits: false, Calm: false } && w.NightShortKw(w.City, o) > 5_000, $"{o}, es fehlen {w.NightShortKw(w.City, o)} kW");
        }
    }

    // ---- Sonnenturm ----

    internal static World TowerWorld(out SunTower t, int stores = 3, int goal = 25_000)
    {
        var w = Sunny(goal, 120, 80); t = Put<SunTower>(w, EntityKind.SunTower, 50, 50);
        for (int i = 0; i < stores; i++) Put<SandStore>(w, EntityKind.SandStore, 54 + 3 * i, 50);
        Put<Pole>(w, EntityKind.Pole, 54, 54);
        var c = w.City; int x = 54 + 3 * stores; Wire(w, x, 51, c.X - 1, c.Y + 3);
        return w;
    }

    static void Towers(Checker Check)
    {
        {
            var w = TowerWorld(out var t); w.GivePieces(EntityKind.Mirror, 200); w.Player.X = 52; w.Player.Y = 49; 
            var spots = w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48); var good = spots.All(p => w.TowerFor(p.x, p.y) == t);
            foreach (var (x, y) in spots) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            w.Step();
            Check("Turm: eine gezogene Fläche füllt sich mit Spiegeln, die alle gut sehen", spots.Count is > 60 and < 260 && good && w.Mirrors.Count == spots.Count && w.Mirrors.All(m => m.YieldPercent >= 85 * 85 / 100), $"{spots.Count} Spiegel, schwächster {w.Mirrors.Min(m => m.YieldPercent)} %");
            double near = Density(0, 10), far = Density(18, 24);
            Check("Turm: innen stehen sie dichter als außen, so entstehen Gassen", near > far * 1.2, $"{near:F2} und {far:F2}");
            Check("Turm: ein zweites Mal ziehen setzt keinen mehr", w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Count == 0);
            double Density(double from, double to)
            {
                int cells = 0, taken = 0;
                for (int y = 24; y < 47; y++) for (int x = 28; x < 78; x++) { double d = Math.Sqrt((x - 51.5) * (x - 51.5) + (y - 51.5) * (y - 51.5)); if (d < from || d >= to || w.At(x, y) is not (null or Mirror)) continue; cells++; if (w.At(x, y) is Mirror) taken++; }
                return (double)taken / cells;
            }
            long percent = w.Mirrors.Sum(m => m.YieldPercent);
            Check("Turm: Hitze am Mittag ist die Summe der Spiegel", Math.Abs(t.NoonKw - percent * 40 * 90 / 100 * 40 / 100) <= 2 && t.Mirrors.Count == w.Mirrors.Count && t.Stores.Count == 3, $"{t.NoonKw} kW, {t.Stores.Count} Speicher");
            Day(w, 0); Go(w, 3_000); int idle = t.Power; Day(w, 8_000);
            long before = w.SandStores.Sum(s => s.Stored); foreach (var s in w.SandStores) s.Stored = s.Capacity / 2; w.Step(); long one = w.SandStores.Sum(s => s.Stored - s.Capacity / 2 + s.LoadKw);
            Check("Turm: mittags kommt die ganze Hitze im Sand an", t.Power == 100 && t.HeatKw > t.NoonKw * 98 / 100 && one >= t.HeatKw * 9 / 10, $"{t.HeatKw} von {t.NoonKw} kW, Strom {t.Power} %");
            Go(w, World.DayTicks); int high = w.SandStores.Max(s => s.Stored) is var a && w.SandStores.Min(s => s.Stored) is var b ? (int)(100 * (a - b) / w.SandStores[0].Capacity) : 0;
            Check("Turm: die Speicher füllen sich gleichmäßig", high < 12, $"{high} % Unterschied");
        }
        {   // Trägt eine Stadt rund um die Uhr
            var w = TowerWorld(out var t, 6, 60_000); w.GivePieces(EntityKind.Mirror, 400);
            foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Take(80)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            var c = w.City; c.SetSteps(3); Go(w, 2 * World.DayTicks); int start = c.Steps; long dark = 0;
            for (int i = 0; i < 12 * World.DayTicks; i++) { w.Step(); if (!c.FullyLit) dark++; }
            Check("Turm: 80 Spiegel und 6 Sandspeicher tragen eine Stadt Tag und Nacht", dark == 0 && c.DemandKw > 30_000, $"{c.DemandKw} kW, {dark} Ticks dunkel, {c.Limit}, frei {w.PlanOf(c)?.Free}");
        }
        {   // Ohne jeden Strom läuft er wieder an
            var w = TowerWorld(out var t, 2); w.GivePieces(EntityKind.Mirror, 60); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 34, 30, 70, 46).Take(40)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            foreach (var s in w.SandStores) s.Stored = 0; w.City.SetSteps(2); Go(w, 200); int cold = t.Power; Day(w, 8_000);
            Check("Turm: nach einer ganz dunklen Nacht kommt er von allein wieder hoch", cold == 0 && t.Power == 100 && w.City.FullyLit, $"erst {cold} %, dann {t.Power} %");
        }
        {   // Schatten
            var w = TowerWorld(out var t); Put<Mirror>(w, EntityKind.Mirror, 51, 28); int free = w.MirrorYieldAt(51, 28, t);
            Put<Mirror>(w, EntityKind.Mirror, 51, 31); w.Step(); int shaded = w.Mirrors[0].YieldPercent; w.Remove(51, 31); Put<SandStore>(w, EntityKind.SandStore, 51, 33); w.Step(); int blocked = w.Mirrors[0].YieldPercent;
            w.Remove(51, 33); Put<SandStore>(w, EntityKind.SandStore, 50, 44); w.Step(); int over = w.Mirrors[0].YieldPercent;
            Check("Turm: ein Spiegel dicht davor nimmt Licht, ein Haus versperrt es, weiter vorn stört es nicht", free == 100 && shaded is > 20 and < 85 && blocked == 0 && over == 100, $"{free} {shaded} {blocked} {over}");
        }
    }

    // ---- Fabriken ----

    /// <summary>Die Stadt wächst in zufällig großen Solarparks, zu zufälliger Uhrzeit und mit zufällig vollen Speichern. Vom Wachsen allein darf der nächste Tag nicht dunkler werden.</summary>
    static void Growing(Checker Check)
    {
        const int cases = 300; var r = new Random(7); var all = Enumerable.Range(0, cases).Select(_ => r.Next(4, 18)).Select(tiles => (tiles, sand: r.Next(2, 14), start: r.Next(2, tiles * 3), at: r.Next(9_000, World.DayTicks) / 20 * 20, level: r.Next(0, 101))).ToList();
        int worse = 0, most = 0, grown = 0; string where = "";
        Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, c =>
        {
            int Dark(bool grows, out int steps)
            {
                var w = Park(c.tiles, c.sand, 120_000, false, c.start); w.Step(); w = SaveGame.Read(SaveGame.Write(w)); typeof(World).GetProperty("Tick")!.SetValue(w, (long)c.at);
                foreach (var s in w.SandStores) s.Planned = s.Stored = s.Capacity * c.level / 100;
                int first = w.City.Steps, dark = 0;
                for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (!w.City.FullyLit) dark++; if (!grows && w.City.Steps > first) w.City.SetSteps(first); }
                steps = w.City.Steps - first; return dark;
            }
            int still = Dark(false, out _), dark = Dark(true, out int more);
            lock (all) { grown += more > 0 ? 1 : 0; if (dark > still + 40) { worse++; if (dark - still > most) (most, where) = (dark - still, $", {c}"); } }
        });
        Check("Wachsen macht die Nacht nicht dunkel", worse <= cases / 50 && grown > cases / 5, $"{cases} zufällige Parks, in {grown} ist die Stadt gewachsen, in {worse} wurde es dadurch dunkler, höchstens {most} Ticks{where}");
    }

    /// <summary>Wohnstädte an einem Solarpark, alle an derselben Leitung.</summary>
    static World Homes(int tiles, int sand, int cable, params int[] goals)
    {
        int k = goals.Length, width = 110 + 40 * k;
        var w = new World(width, 90, 1, new MapData(width, 90, 1, Biomes.Meadow) { Start = (4, 84) }, goals.Select((goal, i) => City.Square(98 + 40 * i, 42, new(2, CityTypes.Find("wohnstadt")!, goal * 60, goal, 40, 360))).ToList()) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals);
        while (w.LevelOf(Upgrade.CableCapacity) < cable) w.TryBuy(Upgrade.CableCapacity);
        for (int i = 0; i < tiles; i++) { int x = 4 + 9 * (i % 6), y = 3 + 9 * (i / 6); Tile(w, x, y); for (int j = 0; j < 3; j++) w.TryPlace(EntityKind.Cable, x + j, y + 4, Dir.East); }
        for (int r = 0; r * 6 < tiles; r++) Wire(w, 4 + 9 * Math.Min(6, tiles - r * 6), 7 + 9 * r, 60, 7 + 9 * r);
        Wire(w, 60, 1, 60, 86); Wire(w, 60, 40, 101 + 40 * (k - 1), 40); for (int i = 0; i < k; i++) Wire(w, 101 + 40 * i, 40, 101 + 40 * i, 41);
        for (int i = 0; i < sand; i++) Put<SandStore>(w, EntityKind.SandStore, i % 2 == 0 ? 61 : 57, 60 + 4 * (i / 2) - 4 * 12 * (i / 12));
        return w;
    }

    static void Shared(Checker Check)
    {
        {   // Der Tagesplan kennt keine Kabel: Ist die gemeinsame Leitung voll, darf trotzdem keine auf Kosten der anderen wachsen
            var w = Homes(24, 12, 0, 200_000, 200_000); var (a, b) = (w.Cities[0], w.Cities[1]);
            for (int t = 0; t < 2 * World.DayTicks; t++) { if (t % 20 == 0) { a.SetSteps(3); b.SetSteps(3); } w.Step(); }
            int dark = 0, day = 0; int from = a.Steps + b.Steps;
            for (int t = 0; t < 2 * World.DayTicks; t++) { w.Step(); if (a.LoadPercent != 100 || w.DayTick is < 9_000 or > 13_000) continue; day++; if (!a.Lit || !b.Lit) dark++; }
            Check("Sonne: Ist die Leitung voll, wächst keine Stadt auf Kosten der anderen", dark < day / 20 && a.Steps + b.Steps > from, $"{dark} von {day} Ticks am Tag dunkel, {a.DayKw} und {b.DayKw} kW durch {w.CableMaxKw} kW");
        }
        {   // Der Tagesplan rechnet den Abend schon mit, dort ruht der Bau also nicht
            var w = Homes(10, 10, 8, 100_000); var c = w.City; int start = 0;
            for (int n = 1; c.DayKw < 40_000; n++) c.SetSteps(start = n);
            for (int t = 0; t < 2 * World.DayTicks || w.DayTick != 9_000; t++) { if (t % 20 == 0) c.SetSteps(start); w.Step(); }
            int said = c.TicksToLevel() ?? -1, level = c.Level, took = 0;
            while (c.Level == level && took < World.DayTicks) { w.Step(); took++; }
            Check("Sonne: Die angesagte Zeit bis zum nächsten Level stimmt etwa", said > 0 && Math.Abs(said - took) <= took / 5, $"gesagt {said / 20} s, gebraucht {took / 20} s, {c.DayKw} kW, {c.Limit}");
        }
    }

    static void Factories(Checker Check)
    {
        {   // Quarz, Glas, Module
            var w = Sunny(); w.PutOre(ItemType.Quartz, 10, 20, 2); w.PutOre(ItemType.Quartz, 13, 20, 2); w.PutOre(ItemType.CopperOre, 22, 28, 2);
            Put<Miner>(w, EntityKind.Miner, 10, 20, Dir.South); Put<Miner>(w, EntityKind.Miner, 13, 20, Dir.South);
            for (int x = 10; x < 18; x++) Put<Belt>(w, EntityKind.Belt, x, 22);
            var g = Put<Works>(w, EntityKind.GlassFurnace, 18, 21); var (ox, oy) = World.OutputCell(18, 21, 3, Dir.East);
            for (int x = ox; x < 28; x++) Put<Belt>(w, EntityKind.Belt, x, oy);
            var hall = Put<Works>(w, EntityKind.ModuleWorks, 28, oy - 1);
            Put<Miner>(w, EntityKind.Miner, 22, 28, Dir.East); var (cx, cy) = World.OutputCell(22, 28, 2, Dir.East);
            for (int x = cx; x < 27; x++) Put<Belt>(w, EntityKind.Belt, x, cy); for (int y = cy; y > oy + 1; y--) Put<Belt>(w, EntityKind.Belt, 27, y, Dir.North); Put<Belt>(w, EntityKind.Belt, 27, oy + 1);
            Put<Plant>(w, EntityKind.Plant, 14, 14); foreach (var (x, y) in new[] { (15, 18), (21, 19), (26, 21), (21, 27) }) Put<Pole>(w, EntityKind.Pole, x, y);
            Go(w, 20 * 60 * 4, () => Fuel(w)); long before = w.BuiltOf(EntityKind.Module); Go(w, 20 * 60 * 10, () => Fuel(w)); long made = w.BuiltOf(EntityKind.Module) - before;
            Check("Fabrik: zwei Quarzminen, eine Kupfermine, ein Glasofen: ein Modul je Minute", made is 9 or 10, $"{made} in 10 Minuten, Glas {g.Output}, Hof {hall.YardCount}, {w.PiecesOf(EntityKind.Module)} Stück");
            Check("Fabrik: Module liegen auf dem Hof bereit", w.PiecesOf(EntityKind.Module) == w.BuiltOf(EntityKind.Module) && w.CanPlace(EntityKind.Module, 60, 20));
        }
        {   // Kristallzieher
            var w = Sunny(); var k = Put<Works>(w, EntityKind.CrystalPuller, 20, 20); Put<Plant>(w, EntityKind.Plant, 14, 14); Put<Pole>(w, EntityKind.Pole, 18, 18); int lost;
            void Feed() { Fuel(w); while (k.TryInsert(w, ItemType.Silicon, Dir.West, 0, 0)) { } k.Output = 0; }
            Go(w, 20 * 60 * 5, Feed); long made = w.MadeOf(ItemType.Crystal); lost = k.Lost;
            Check("Kristall: mit vollem Strom einer je Minute", made is 4 or 5 && lost == 0, $"{made}, {lost} gerissen");
            Go(w, 20 * 20, Feed); int done = k.Done; w.Plants[0].Coal = 0; for (int i = 0; i < 20 * 90 && k.Lost == 0; i++) w.Step();
            Check("Kristall: reicht der Strom nicht, reißt er ab und fängt neu an", k.Lost == 1 && k.Done == 0 && !k.Working, $"{done} Schritte vorher");
            Go(w, 20 * 10); Check("Kristall: er reißt nur einmal, nicht dauernd", k.Lost == 1);
        }
        {   // Modulwerk nimmt den Kristall, wenn einer da ist
            var w = Sunny(); var h = Put<Works>(w, EntityKind.ModuleWorks, 20, 20); Put<Plant>(w, EntityKind.Plant, 14, 14); Put<Pole>(w, EntityKind.Pole, 18, 18);
            void Feed(bool crystal) { Fuel(w); foreach (var t in crystal ? new[] { ItemType.Glass, ItemType.CopperOre, ItemType.Crystal } : [ItemType.Glass, ItemType.CopperOre]) while (h.TryInsert(w, t, Dir.West, 0, 0)) { } }
            Go(w, 20 * 60 * 3, () => Feed(false)); long old = w.BuiltOf(EntityKind.Module); Go(w, 20 * 60 * 3, () => Feed(true));
            Check("Kristall: das Modulwerk baut damit das bessere Modul", old is 2 or 3 && w.BuiltOf(EntityKind.CrystalModule) is 2 or 3, $"{old} alte, {w.BuiltOf(EntityKind.CrystalModule)} neue");
        }
    }

    // ---- Flächen ziehen ----

    static void Areas(Checker Check)
    {
        var w = Sunny(); w.Player.X = 40; w.Player.Y = 30; int To(int x, int y) => y * w.Width + x;
        Put<Inverter>(w, EntityKind.Inverter, 36, 26);
        int n = w.Do(CommandType.PlanArea, 30, 20, EntityKind.Module, c: To(47, 34)); // 6 mal 5 Module, eins davon ist der Wechselrichter
        Check("Fläche: Module im Raster, der Wechselrichter bleibt ausgespart", n == 29 && w.Orders.Count == 29 && w.Orders.All(o => o.Site == w.Orders[0].Site) && w.Modules.Count == 0, $"{n}");
        Go(w, 10); Check("Fläche: ohne Stücke wartet alles, und es kostet nichts", w.Orders.Count == 29 && !w.OutOfMoney);
        w.HireForTest(4); w.GivePieces(EntityKind.Module, 12); Go(w, 20 * 30);
        Check("Fläche: jedes Stück vom Hof wird gleich verbaut", w.Modules.Count == 12 && w.Orders.Count == 17, $"{w.Modules.Count} gebaut, {w.Orders.Count} offen");
        Check("Fläche: noch einmal darüber gezogen kommt nichts doppelt", w.Do(CommandType.PlanArea, 30, 20, EntityKind.Module, c: To(47, 34)) == 0);
        var left = w.Orders[0]; w.Do(CommandType.Cancel, left.X, left.Y); Check("Fläche: ein Klick nimmt den ganzen Rest weg", w.Orders.Count == 0 && w.Modules.Count == 12);
        Check("Fläche: nach links oben gezogen", w.Do(CommandType.PlanArea, 24, 30, EntityKind.Module, c: To(20, 23)) == 6 && w.Orders.All(o => (24 - o.X) % 3 == 0 && (30 - o.Y) % 3 == 0));
        Check("Fläche: außer Sicht oder mit anderem geht es nicht", w.Do(CommandType.PlanArea, 80, 5, EntityKind.Module, c: To(83, 5)) == 0 && w.Do(CommandType.PlanArea, 30, 40, EntityKind.Belt, c: To(35, 40)) == 0 && w.Do(CommandType.PlanArea, 30, 40, EntityKind.Module, c: -5) == 0 && w.Do(CommandType.PlanArea, 30, 40, EntityKind.Module, c: int.MaxValue) == 0);
        Check("Fläche: Spiegel ohne Turm gibt es nicht", w.Do(CommandType.PlanArea, 30, 40, EntityKind.Mirror, c: To(50, 50)) == 0);
        {
            var v = TowerWorld(out var t); v.Player.X = 52; v.Player.Y = 40; int k = v.Do(CommandType.PlanArea, 40, 30, EntityKind.Mirror, c: 46 * v.Width + 66);
            Check("Fläche: Spiegel ordnen sich selbst an", k > 30 && v.Orders.Count == k, $"{k}"); v.HireForTest(4); v.GivePieces(EntityKind.Mirror, k); Go(v, 20 * 60 * 3);
            Check("Fläche: gebaut sehen sie so gut wie geplant", v.Mirrors.Count == k && v.Mirrors.All(m => m.YieldPercent >= 72), $"{v.Mirrors.Count} gebaut");
        }
    }

    /// <summary>Kristallmodule ersetzen alte an Ort und Stelle, auch per Bauplan.</summary>
    static void Swap(Checker Check)
    {
        var w = Sunny(); var v = Tile(w, 20, 20); w.Step(); int before = v.ModulesKw; w.Player.X = 24; w.Player.Y = 30; int To(int x, int y) => y * w.Width + x;
        w.GivePieces(EntityKind.CrystalModule, 8); w.HireForTest(4);
        int n = w.Do(CommandType.PlanArea, 21, 19, EntityKind.CrystalModule, c: To(28, 27)); // die Ecke liegt schief, sie rastet ein
        Check("Kristall: gezogen rastet es auf den alten Modulen ein", n == 8, $"{n}");
        Go(w, 20 * 20);
        Check("Kristall: alle ausgetauscht, die alten sind zurück", w.Modules.Count == 8 && w.Modules.All(m => m.Kind == EntityKind.CrystalModule) && w.PiecesOf(EntityKind.Module) == 8 && w.PiecesOf(EntityKind.CrystalModule) == 0);
        Check("Kristall: doppelter Ertrag auf demselben Platz", v.ModulesKw == 2 * before, $"{before} dann {v.ModulesKw}");
        Check("Kristall: das alte passt nicht auf das neue", !w.Fits(EntityKind.Module, 20, 20));
        w.BlueprintsFree = true; var plan = w.Capture(20, 20, 28, 28)!; int nr = w.Do(CommandType.SaveBlueprint, 20 * w.Width + 20, 28 * w.Width + 28);
        Check("Kristall: der Bauplan merkt sich Fläche, Wechselrichter und Kabel", nr == 1 && plan.Count(EntityKind.CrystalModule) == 8 && plan.Count(EntityKind.Inverter) == 1 && plan.Count(EntityKind.Cable) == 3);
        var other = Tile(w, 40, 40); w.Player.X = 44; w.Player.Y = 52;
        int added = w.Do(CommandType.PlaceBlueprint, 40, 40, c: 0); w.GivePieces(EntityKind.CrystalModule, 8); Go(w, 20 * 40);
        Check("Kristall: über einen alten Bauplan gelegt tauscht er nur die Module", added == 8 && other.Fields[0].Modules.All(m => m.Kind == EntityKind.CrystalModule), $"{added}");
        var old = new Blueprint([new(EntityKind.Module, 0, 0, Dir.East)]); Check("Kristall: ein alter Bauplan stört das bessere Modul nicht", w.FitOf(old.Parts[0], 40, 40) == PartFit.There);
        w.GivePieces(EntityKind.CrystalModule, 0); w.Do(CommandType.Remove, 41, 41); Go(w, 200); Check("Kristall: abgebaut kommt es zurück", w.PiecesOf(EntityKind.CrystalModule) == 1, $"{w.PiecesOf(EntityKind.CrystalModule)} {w.At(41, 41)?.Kind} {w.Orders.Count} {w.OrderAt(41, 41)?.Type}");
    }

    // ---- Speichern ----

    static void Saves(Checker Check)
    {
        foreach (int start in new[] { 3_000, 12_000, 19_000 })
        {
            var w = Park(4, 3, 40_000, false, 6); w.Player.X = 40; w.Player.Y = 60; Put<SunTower>(w, EntityKind.SunTower, 30, 70); Put<SandStore>(w, EntityKind.SandStore, 34, 70); Wire(w, 37, 71, 60, 71); Put<Pole>(w, EntityKind.Pole, 34, 74); w.GivePieces(EntityKind.Mirror, 20);
            foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 20, 50, 44, 66).Take(20)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            var k = Put<Works>(w, EntityKind.CrystalPuller, 70, 70); Put<Pole>(w, EntityKind.Pole, 68, 69); Wire(w, 60, 69, 67, 69); w.GivePieces(EntityKind.CrystalModule, 5); w.TryPlace(EntityKind.CrystalModule, 4, 3, Dir.East);
            Day(w, start); w.Do(CommandType.PlanArea, 40, 50, EntityKind.Module, c: 58 * w.Width + 52); while (k.TryInsert(w, ItemType.Silicon, Dir.West, 0, 0)) { }
            string text = SaveGame.Write(w); var copy = SaveGame.Read(text); string again = SaveGame.Write(copy);
            Check($"Speichern um {start / 1000}: laden und wieder speichern ergibt denselben Text", again == text, again == text ? "" : First(text, again));
            bool same = true; string where = "";
            for (int i = 0; i < 14_000 && same; i++)
            {
                w.Step(); copy.Step();
                if ((i < 30 || i % 250 == 0) && w.Checksum() != copy.Checksum()) { same = false; where = $"nach {i} Ticks: {First(SaveGame.Write(w), SaveGame.Write(copy))}"; }
            }
            Check($"Speichern um {start / 1000}: geladen läuft es genau gleich weiter", same && w.Mirrors.Count == 20 && copy.SandStores.Count == 4 && copy.Modules.Count(m => m.Kind == EntityKind.CrystalModule) == 1, where);
        }
        static string First(string a, string b) { int at = a.Zip(b).TakeWhile(p => p.First == p.Second).Count(); return $"{a.Substring(Math.Max(0, at - 60), Math.Min(120, a.Length - Math.Max(0, at - 60)))} <> {b.Substring(Math.Max(0, at - 60), Math.Min(120, b.Length - Math.Max(0, at - 60)))}"; }
    }

    // ---- Was ins Land geht ----

    static void Export(Checker Check)
    {
        var w = Park(10, 8, 25_000, start: 20); var c = w.City; w.City.SetSteps(c.MaxSteps); w.FinaleDone = true;
        Put<GridStation>(w, EntityKind.GridStation, 62, 20, Dir.North); Wire(w, 60, 22, 61, 22); Put<GridTower>(w, EntityKind.GridTower, 63, 8);
        Go(w, World.DayTicks); int least = int.MaxValue, most = 0;
        for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (i % 100 == 50) { least = Math.Min(least, w.ExportOfferKw); most = Math.Max(most, w.ExportOfferKw); } }
        Check("Export: das Angebot aus Sonne ist Tag und Nacht gleich", w.LineComplete && least > 5_000 && most - least < 4_000, $"{least} bis {most} kW, Netz {w.PlanOf(c)?.SpareFlat()}");
        foreach (int tiles in new[] { 5, 12 })
        {   // Abschlussaufgabe: Reicht es nicht, wird die Leitung nicht voll, aber die Stadt bleibt hell
            w = Park(tiles, tiles - 1, 25_000, start: 20); c = w.City; c.SetSteps(c.MaxSteps);
            Put<GridStation>(w, EntityKind.GridStation, 62, 20, Dir.North); Wire(w, 60, 22, 61, 22); Put<GridTower>(w, EntityKind.GridTower, 63, 8);
            foreach (var s in w.SandStores) s.Stored = s.Capacity / (tiles == 5 ? 6 : 2);
            int dark = 0; long sent = 0; for (int i = 0; i < 3 * World.DayTicks; i++) { w.Step(); if (!c.FullyLit) dark++; sent += w.ExportKw; }
            Check(tiles == 5 ? "Export: die Fernleitung lässt der Stadt den Strom für die Nacht" : "Export: ein großer Solarpark schafft die Abschlussaufgabe", dark == 0 && sent > 0 && w.FinaleDone == (tiles > 5), $"{dark} Ticks dunkel, im Schnitt {sent / 3 / World.DayTicks} kW von {w.FinaleKw}, dauerhaft {w.PlanOf(c)?.SpareFlat()}, Stand {w.Finale}, {w.FinaleTries} Abbrüche");
        }
    }

    // ---- Tempo ----

    static void Fast(Checker Check)
    {
        var w = Sunny(400_000, 260, 200); int tiles = 0;
        for (int y = 2; y + 9 < 150; y += 9) for (int x = 2; x + 9 < 160; x += 9) { if (tiles == 250) break; Tile(w, x, y); for (int j = 0; j < 3; j++) w.TryPlace(EntityKind.Cable, x + j, y + 4, Dir.East); tiles++; }
        Wire(w, 165, 6, 165, 190); for (int y = 6; y < 150; y += 9) Wire(w, 155, y, 165, y); Wire(w, 165, w.City.Y + 3, w.City.X - 1, w.City.Y + 3);
        var t = Put<SunTower>(w, EntityKind.SunTower, 200, 170); for (int i = 0; i < 10; i++) Put<SandStore>(w, EntityKind.SandStore, 204 + 3 * (i % 5), 170 + 3 * (i / 5)); Wire(w, 203, 176, 203, 190); w.GivePieces(EntityKind.Mirror, 400);
        var sw = new System.Diagnostics.Stopwatch(); var spots = w.AreaSpots(EntityKind.Mirror, 176, 146, 226, 196);
        double drag = Enumerable.Range(0, 3).Min(_ => { sw.Restart(); w.AreaSpots(EntityKind.Mirror, 176, 146, 226, 196); return sw.Elapsed.TotalMilliseconds; });
        foreach (var (x, y) in spots) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
        Go(w, 200); var rebuild = new List<double>(); var steps = new List<double>();
        for (int i = 0; i < 12; i++) { w.TryPlace(EntityKind.Pole, 240, 100 + 3 * i, Dir.East); w.Remove(240, 100 + 3 * i); Put<Inverter>(w, EntityKind.Inverter, 240, 60); sw.Restart(); w.Step(); rebuild.Add(sw.Elapsed.TotalMilliseconds); w.Remove(240, 60); w.Step(); }
        for (int i = 0; i < 4_000; i++) { sw.Restart(); w.Step(); steps.Add(sw.Elapsed.TotalMilliseconds); }
        rebuild.Sort(); steps.Sort();
        Check("Tempo: 2.000 Module und alle Spiegel eines Turms", w.Modules.Count >= 1_900 && rebuild[6] < 25 && steps[^40] < 12 && drag < 60, $"{w.Modules.Count} Module, {w.Mirrors.Count} Spiegel, Umbau {rebuild[6]:F1} ms, Tick im Mittel {steps.Average():F3} ms, 99 % unter {steps[^40]:F1} ms, Ziehen {drag:F0} ms");
    }

    static void Arc(Action<string, bool, string> check)
    {
        long sum = 0; int most = 0, night = 0;
        for (int t = 0; t < World.DayTicks; t++) { int a = SunRules.ArcAt(t); sum += a; most = Math.Max(most, a); if (t >= SunRules.Sunset) night += a; }
        double mean = 100.0 * sum / World.DayTicks / SunRules.Full;
        check("Sonne: im Schnitt 46 %, mittags voll, nachts nichts", Math.Abs(mean - SunRules.MeanPercent) < 0.5 && most is > 9_990 and <= 10_000 && night == 0, $"{mean:F1} %, höchstens {most}");
        check("Sonne: morgens und abends gleich", Enumerable.Range(0, SunRules.Sunset / SunRules.Hold).All(i => SunRules.ArcAt(i * SunRules.Hold) == SunRules.ArcAt(SunRules.Sunset - 1 - i * SunRules.Hold)), "");
        check("Spiegel: Norden am besten, Süden am schwächsten", (SunRules.DirectionPercent(0, -9), SunRules.DirectionPercent(9, 0), SunRules.DirectionPercent(-9, 0), SunRules.DirectionPercent(0, 9)) == (100, 85, 85, 60), "");
        check("Spiegel: dicht am Turm stören sie sich nicht, weit weg schon", SunRules.ShadePercent(8, 2, 0) == 0 && SunRules.ShadePercent(22, 2, 0) > 15 && SunRules.ShadePercent(22, 4, 0) == 0 && SunRules.ShadePercent(22, 2, 2) == 0, "");
    }

    /// <summary>Netz wie in energien/modell2/tag.py: Module mit 95 % Ertrag, je acht an einem Wechselrichter, Sandspeicher, Spiegel.</summary>
    static DayPlan Net(CityType type, int modules, int sand, int coalKw, int mirrors = 0)
    {
        var p = new DayPlan { SteadyKw = coalKw };
        for (int i = 0; i < modules / 8; i++) p.AddInverter(8 * 2_850, SunRules.InverterKw);
        if (sand > 0) p.Tanks.Add(new Tank { Room = sand * 1_500L * 3600 * World.TicksPerSecond, GiveKw = sand * 10_000, TakeKw = sand * 25_000, Percent = 40, Pot = mirrors > 0 ? 1 : 0 });
        if (sand > 0) p.AddHeat(mirrors * 4_000 * 9 / 10 * 40 / 100, 0);
        for (int i = 0; i < DayPlan.Steps; i++) p.Shape[i] = CityRules.LoadPercent(type, DayPlan.TickOf(i));
        return p;
    }

    static void Plan(Action<string, bool, string> check)
    {
        void Is(string name, DayPlan p, double mw, double off)
        {
            double got = p.Spare() / 1000.0;
            check($"Tagesrechnung: {name}", Math.Abs(got - mw) <= off, $"{got:F1} MW, Vorbild {mw:F1}");
        }
        var other = CityTypes.Find("industriestadt")!;
        var home = CityTypes.Find("wohnstadt")!;
        Is("nur Module tragen nichts durch die Nacht", Net(other, 40, 0, 0), 0, 0.1);
        Is("Kohle allein", Net(other, 0, 0, 30_000), 30, 0.2);
        Is("Kohle in der Wohnstadt, der Abend zählt", Net(home, 0, 0, 30_000), 20, 0.3);
        Is("40 Module und 4 Sandspeicher", Net(other, 40, 4, 0), 33, 3.5);
        Is("80 Spiegel und 6 Sandspeicher", Net(other, 0, 6, 0, 80), 50, 5);
        Is("80 Spiegel, 40 Module und 10 Sandspeicher", Net(other, 40, 10, 0, 80), 100, 9);
        var full = Net(other, 40, 4, 0);
        for (int i = 0; i < DayPlan.Steps; i++) full.LoadKw[i] = 60_000;
        long gap = full.Spare();
        check("Tagesrechnung: zu viel Bedarf ergibt genau das, was fehlt", Math.Abs(gap + 60_000 - Net(other, 40, 4, 0).Spare()) <= 300, $"{gap / 1000.0:F1} MW");
        var lack = Net(other, 40, 4, 0);
        for (int i = 0; i < DayPlan.Steps; i++) lack.LoadKw[i] = 60_000;
        long need = lack.Lacks(0); lack.SteadyKw += need;
        check("Tagesrechnung: mit dem Fehlenden geht es auf", lack.Lasts() && need is > 30_000 and < 45_000, $"{need / 1000.0:F1} MW");
        // Leere Speicher am Abend: auf Dauer reicht es, heute Nacht nicht
        var now = Net(other, 40, 4, 0);
        for (int i = 0; i < DayPlan.Steps; i++) now.LoadKw[i] = 25_000;
        check("Tagesrechnung: am Abend leere Speicher reichen nicht bis morgen, volle schon", now.Lasts() && !now.LastsFromNow(SunRules.Sunset, 0, 0) && With(now).LastsFromNow(SunRules.Sunset, 0, 0), "");
        static DayPlan With(DayPlan p) { var t = p.Tanks[0]; t.Now = t.Room; p.Tanks[0] = t; return p; }
        double best = double.MaxValue; // der schnellste von hundert kurzen Durchgängen: Was nebenher auf dem Rechner läuft, macht sie nur langsamer
        for (int k = 0; k < 100; k++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) Net(home, 40, 10, 30_000, 80).Spare();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds / 10);
        }
        check("Tagesrechnung: schnell genug", best < 0.4, $"{best:F3} ms");
    }
}
