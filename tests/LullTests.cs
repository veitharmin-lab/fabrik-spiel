using Fabrik.Sim;
using static WindTests;

/// <summary>
/// Stromverteilung und Wachstum, wenn der Wind ausbleibt: Eine Stadt wächst nur so weit, wie Speicher und Kraftwerke sie auch in einer Flaute
/// hell halten, Speicher geben vor der Kohle ab, und derselbe Strom wird nicht zweimal versprochen. Mehr Karten: tests flaute 60
/// </summary>
static class LullTests
{
    public static void Run(Action<string, bool, string> check, int cases) => TestParts.Run(check, Order, Twice, c => Growing(c, cases));

    /// <summary>Ein Hauptkabel, daran Solarflächen, Speicher, Windräder, Kraftwerke mit eigenen Minen und eine Stadt.</summary>
    internal sealed record Site(int Seed, int Tiles, int Sand, int Batteries, int Turbines, int Plants, int Mines, string Type, int Start, int Goal = 150_000);
    internal static World Build(Site s)
    {
        const int width = 230, height = 130; var type = s.Type == "" ? CityTypes.Small : CityTypes.Find(s.Type)!;
        var w = new World(width, height, s.Seed, new MapData(width, height, s.Seed, Biomes.Meadow) { Start = (4, height - 6) }, [City.Square(205, 60, new(2, type, 5_000, s.Goal, 20, 360))]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals, Tech.Wind, Tech.Batteries);
        while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity); // hier geht es nicht um dicke Kabel
        Wire(w, 70, 1, 70, 126);
        for (int i = 0; i < s.Tiles; i++)
        {
            int x = 4 + 9 * (i % 6), y = 3 + 9 * (i / 6);
            for (int k = 0; k < 9; k++) if (k != 4) Put<SunModule>(w, EntityKind.Module, x + 3 * (k % 3), y + 3 * (k / 3));
            Put<Inverter>(w, EntityKind.Inverter, x + 3, y + 3);
        }
        for (int row = 0; row * 6 < s.Tiles; row++) Wire(w, 4, 7 + 9 * row, 70, 7 + 9 * row);
        for (int i = 0; i < s.Sand; i++) Put<SandStore>(w, EntityKind.SandStore, i % 2 == 0 ? 71 : 67, 60 + 4 * (i / 2) + (i > 1 ? 3 : 0));
        for (int i = 0; i < s.Batteries; i++) Put<Battery>(w, EntityKind.Battery, i % 2 == 0 ? 71 : 67, 90 + 4 * (i / 2));
        for (int i = 0; i < s.Turbines; i++) Put<Turbine>(w, EntityKind.Turbine, 80 + 14 * (i % 8), 4 + 14 * (i / 8));
        for (int row = 0; row * 8 < s.Turbines; row++) Wire(w, 70, 5 + 14 * row, 184, 5 + 14 * row);
        for (int i = 0; i < s.Plants; i++)
        {
            int x = 90 + 24 * i; w.PutCoal(x - 8, 106, 8);
            for (int k = 0; k < 8; k++) Put<Belt>(w, EntityKind.Belt, x - 8 + k, 108);
            for (int k = 0; k < s.Mines; k++) Put<Miner>(w, EntityKind.Miner, x - 8 + k / 2 * 2, k % 2 == 0 ? 106 : 109, k % 2 == 0 ? Dir.South : Dir.North).OwnPower = true;
            Put<Plant>(w, EntityKind.Plant2, x, 107).Coal = 48; Wire(w, x + 4, 104, x + 4, 108);
        }
        if (s.Plants > 0) Wire(w, 70, 104, 94 + 24 * s.Plants, 104);
        Wire(w, 70, 63, 204, 63);
        w.City.SetSteps(s.Start); w.Step(); return w;
    }

    // ---- Wer gibt zuerst ----

    static void Order(Checker Check)
    {
        foreach (var (name, sand, batteries) in new[] { ("Batterie", 0, 1), ("Sandspeicher", 1, 0) })
        {
            (long gave, long coal) Days(int stores)
            {
                var w = Build(new Site(1, 0, sand * stores, batteries * stores, 6, 2, 4, "", 8)); long gave = 0, coal = 0; int steps = w.City.Steps;
                for (int i = 0; i < 6 * World.DayTicks; i++) { Fuel(w); w.Step(); if (w.City.Steps != steps) w.City.SetSteps(steps); gave += w.Stores.Sum(s => s.LoadKw); coal += w.Plants.Sum(p => p.LoadKw); }
                return (gave, coal);
            }
            var (none, with) = (Days(0), Days(1));
            Check($"{name}: Ohne Sonne im Netz gibt der Speicher vor der Kohle ab und spart sie", with.gave > none.coal / 10 && none.coal - with.coal > with.gave * 9 / 10, $"gab {with.gave / 72_000_000.0:F2} MWh, Kohle {none.coal / 72_000_000.0:F2} statt {with.coal / 72_000_000.0:F2} MWh");
        }
    }

    // ---- In der Pause ----

    /// <summary>Zwei Städte an einem Kabel, beide mit Angebot. Reicht der Strom nur für eins, darf auch in der Pause nur eins gelingen.</summary>
    static void Twice(Checker Check)
    {
        int both = 0, bad = 0, lost = 0; string first = "", odd = "";
        for (int plants = 1; plants <= 14; plants++) for (int part = 60; part <= 100; part += 2)
        {
            CityPlan P(int i) => CityPlans.Of(i, 1) with { GoalKw = 40_000, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } };
            var w = new World(160, 60, 3, new MapData(160, 60, 3, Biomes.Meadow) { Start = (4, 54) }, [City.Square(60, 20, P(0)), City.Square(120, 20, P(1))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 1000 };
            while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
            Wire(w, 67, 23, 119, 23); Wire(w, 90, 23, 90, 50); Wire(w, 90, 50, 6, 50);
            for (int i = 0; i < plants; i++) { Put<Plant>(w, EntityKind.Plant, 8 + 5 * i, 46); Wire(w, 11 + 5 * i, 47, 11 + 5 * i, 50); }
            foreach (var c in w.Cities) { c.SetSteps(c.MaxSteps * part / 100); c.Offered = true; }
            void Go(int n) { for (int i = 0; i < n; i++) { Fuel(w); w.Step(); foreach (var c in w.Cities) if (c.Steps != c.MaxSteps * part / 100) c.SetSteps(c.MaxSteps * part / 100); } }
            Go(40); if (!w.Cities.All(c => c.Offer is { Fits: true })) continue;
            both++; var other = SaveGame.Read(SaveGame.Write(w)); Fuel(other); other.Step(); // dasselbe mit einem Schritt dazwischen
            int a = w.Do(CommandType.SignContract, 0), b = w.Do(CommandType.SignContract, 1); string offers = $"{w.Cities[1].Offer}"; Go(200);
            int a2 = other.Do(CommandType.SignContract, 0); Fuel(other); other.Step(); int b2 = other.Do(CommandType.SignContract, 1);
            if (a != 1 || a2 != 1 || b != b2) { if (lost++ == 0) odd = $"{plants} Kraftwerke, {part} %: {a}/{b}, mit Schritt {a2}/{b2}, {offers} statt {other.Cities[1].Offer}"; }
            if (w.Cities.Any(c => !c.FullyLit || c.Contract is { } v && v.SuppliedKw < v.Kw)) { bad++; if (first == "") first = $"{plants} Kraftwerke, Ausbau {part} %, unterschrieben {a}/{b}, mit Schritt {a2}/{b2}, {offers}"; }
        }
        Check("In der Pause wird derselbe Strom nicht zweimal versprochen", both > 100 && bad == 0, $"{both} mal beide Angebote offen, {bad} mal reicht es danach nicht {first}");
        Check("Und es gelingt genau, was mit einem Schritt dazwischen gelänge", lost == 0, $"{lost} von {both} anders {odd}");
    }

    // ---- Wachsen ----

    /// <summary>
    /// Dunkle Ticks je Tag, während die Stadt von selbst wächst, in den letzten Tagen. Ein neues Stockwerk bekommt erst im nächsten Tick Strom, das zählt nicht.
    /// Ohne Sonne im Netz darf abends der Aufschlag fehlen, das ist mit Kohle genauso.
    /// </summary>
    internal static (int[] Dark, World World) Days(Site s, int days, int settle = 1)
    {
        var w = Build(s); var c = w.City; var dark = new int[days];
        for (int d = -settle; d < days; d++) for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (!c.Lit && d >= 0 && (s.Tiles > 0 || !c.ShortAtEvening)) dark[d]++; }
        return (dark, w);
    }

    static void Growing(Checker Check, int cases)
    {
        {   // So viel fehlt in einer Flaute gegenüber dem, womit der Wind gezählt ist, umgerechnet in Ticks ganz ohne Wind
            int holes = 0, deep = 0; double most = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                double open = 0, deepest = 0;
                for (long t = 0; t < 60L * World.DayTicks; t += WindRules.Hold)
                {
                    open = Math.Max(0, open + (WindRules.CountPercent - WindRules.At(seed, t)) * WindRules.Hold / (double)WindRules.CountPercent); deepest = Math.Max(deepest, open);
                    if (open > 0 || deepest < 1_000) { if (open == 0) deepest = 0; continue; }
                    holes++; if (deepest > DayPlan.CalmTicks) deep++; most = Math.Max(most, deepest); deepest = 0;
                }
            }
            Check("Der Vorrat im Tagesplan reicht für fast jede Flaute", holes > 10_000 && deep < holes / 500, $"{holes} Flauten, {deep} mal zu knapp, längste {most:F0} statt {DayPlan.CalmTicks} Ticks");
        }

        var all = new List<Site>();
        foreach (string type in new[] { "", "wohnstadt" }) for (int seed = 1; seed <= 3; seed++)
            all.AddRange([new(seed, 16, 3, 0, 0, 0, 0, type, 6), new(seed, 16, 3, 0, 10, 0, 0, type, 6), new(seed, 22, 5, 0, 15, 0, 0, type, 6), new(seed, 16, 0, 9, 10, 0, 0, type, 6),
                new(seed, 0, 0, 1, 10, 0, 0, type, 2), new(seed, 0, 0, 4, 10, 0, 0, type, 2), new(seed, 0, 1, 0, 10, 0, 0, type, 2), new(seed, 0, 0, 1, 20, 0, 0, type, 2)]);
        foreach (bool sun in new[] { true, false })
        {
            var some = all.Where(s => s.Tiles > 0 == sun).ToList(); int bad = 0, most = 0, small = 0; string where = "";
            Parallel.ForEach(some, new ParallelOptions { MaxDegreeOfParallelism = 4 }, s =>
            {
                var (dark, w) = Days(s, 6); int start = Build(s).City.DayKw, worst = dark.Max();
                lock (all) { if (w.City.DayKw < start * 3 / 2) small++; if (worst > 20) { bad++; if (worst > most) (most, where) = (worst, $"{s}: dunkel {string.Join(", ", dark)}, {w.City.DayKw} kW, Speicher {w.Stores.Sum(b => b.MaxKw)} kW"); } }
            });
            Check(sun ? "Sonne und Wind: Städte wachsen nur so weit, wie die Speicher auch eine Flaute in der Nacht überbrücken" : "Reiner Wind mit Speichern: Städte wachsen nur so weit, wie die Speicher eine Flaute überbrücken",
                bad == 0 && small == 0, $"{some.Count} Netze, in {bad} wird es dunkel, höchstens {most} Ticks am Tag, {small} kaum gewachsen {where}");
        }

        {   // Zufällige Netze zu zufälliger Zeit mit zufällig vollen Speichern: Vom Wachsen allein darf es nicht dunkler werden
            var r = new Random(11); string[] types = ["", "wohnstadt", "rechenstadt", "kurort"]; int worse = 0, grown = 0; long most = 0; string where = "";
            var sites = Enumerable.Range(1, cases).Select(i => (Site: new Site(i, r.Next(4) == 0 ? 0 : r.Next(6, 26), r.Next(0, 6), r.Next(1, 6), r.Next(4, 24), 0, 0, types[r.Next(types.Length)], r.Next(2, 12)), At: r.Next(0, World.DayTicks) / 20 * 20, Level: r.Next(20, 101))).ToList();
            sites = [.. sites.Where(s => s.Site.Type == "" || CityTypes.Find(s.Site.Type) != null)];
            Parallel.ForEach(sites, new ParallelOptions { MaxDegreeOfParallelism = 4 }, c =>
            {
                long Dark(bool grows, out int more)
                {
                    var w = Build(c.Site); w = SaveGame.Read(SaveGame.Write(w)); w.JumpTo(c.At);
                    foreach (var s in w.Stores) s.Planned = s.Stored = s.Capacity / 100 * c.Level;
                    int first = w.City.Steps; long dark = 0;
                    for (int i = 0; i < 4 * World.DayTicks; i++) { w.Step(); if (!w.City.Lit && (c.Site.Tiles > 0 || !w.City.ShortAtEvening)) dark++; if (!grows && w.City.Steps > first) w.City.SetSteps(first); }
                    more = w.City.Steps - first; return dark;
                }
                long still = Dark(false, out _), dark = Dark(true, out int more);
                lock (sites) { if (more > 0) grown++; if (dark > still + 100) { worse++; if (dark - still > most) (most, where) = (dark - still, $"{c}"); } }
            });
            Check("Zufällige Netze mit Wind und Speichern: Wachsen macht keine Flaute dunkel", worse <= sites.Count / 50 && grown > sites.Count / 3, $"{sites.Count} Netze, in {grown} ist die Stadt gewachsen, in {worse} wurde es dadurch dunkler, höchstens {most} Ticks in vier Tagen {where}");
        }
    }
}
