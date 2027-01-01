using Fabrik.Sim;
using static WindTests;
using Yard = LullTests.Site;

/// <summary>
/// Speicher heben einen Rest für Verträge auf, und die Städte werden zuerst dunkel: ohne Sonne immer die untere Hälfte, mit Sonne nur, was bis zum Morgen
/// noch gebraucht wird. Die Städte sind hier absichtlich zu groß, damit der Strom knapp wird. Läuft mit tests flaute.
/// </summary>
static class ReserveTests
{
    internal static readonly Action<Checker>[] Parts = [Wind, Nights, Dawn, Uneven, Far, Towns, Behind, Clogged, Tower, Poles, Country, LabsFirst, Cancelled, Told];

    static World Full(Yard s) => Full(LullTests.Build(s));
    /// <summary>Alle Speicher fast voll, und einmal gespeichert und geladen.</summary>
    internal static World Full(World w) { foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity * 9 / 10; return SaveGame.Read(SaveGame.Write(w)); }
    /// <summary>Ein Vertrag, ohne zu fragen, ob er passt.</summary>
    internal static void Promise(World w, City c, int kw) { c.Offered = true; c.Contract = new Contract { Kw = kw, Price = 500, SignedAt = w.Tick }; w._gridDirty = true; }

    /// <summary>So groß, in Prozent, und dabei bleibt es in <see cref="Short"/>.</summary>
    internal static World Sized(World w, int percent) { foreach (var c in w.Cities) c.SetSteps(c.MaxSteps * percent / 100); return w; }
    /// <summary>So viele Ticks kommt ein Vertrag zu kurz, ohne die ersten 300.</summary>
    internal static int Short(World w, int days)
    {
        int late = 0; var steps = w.Cities.Select(c => c.Steps).ToArray();
        for (int i = 0; i < days * World.DayTicks; i++) { w.Step(); for (int c = 0; c < steps.Length; c++) if (w.Cities[c].Steps > steps[c]) w.Cities[c].SetSteps(steps[c]); if (i > 300 && w.Cities.Any(c => c.Contract is { } v && v.SuppliedKw < v.Kw)) late++; }
        return late;
    }
    /// <summary>Rechnet alle Netze und sagt, wo ein Vertrag zu kurz kam.</summary>
    internal static (int Late, long Fines, string Where) All(int count, int days, Func<int, World> make)
    {
        var got = new (int Late, long Fines)[count]; Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n => { var w = make(n); int late = Short(w, days); got[n] = (late, w.Fines); });
        return (got.Sum(g => g.Late), got.Sum(g => g.Fines), $"{count} Netze, " + string.Concat(got.Select((g, n) => g.Late > 0 ? $"Netz {n}: {g.Late} Ticks zu wenig, {g.Fines} $. " : "")));
    }

    /// <summary>Die Stadt wächst nach dem Unterschreiben weiter und zehrt an denselben Speichern. Werden sie knapp, bleibt der Rest dem Vertrag.</summary>
    static void Wind(Checker Check)
    {
        (int Turbines, int Sand, int Batteries, int Mines, int Deal)[] nets = [(31, 4, 2, 4, 25), (30, 2, 0, 3, 15), (24, 2, 2, 6, 25), (23, 0, 1, 4, 20), (28, 1, 1, 7, 40), (25, 3, 2, 4, 25), (27, 4, 1, 6, 30), (29, 2, 2, 6, 40)];
        int signed = 0, lost = 0, over = 0, late = 0, kept = 0, turns = 0, other = 0, same = 0; string where = ""; var gate = new object();
        Parallel.For(0, nets.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var s = nets[n]; var w = Full(new Yard(n + 1, 0, s.Sand, s.Batteries, s.Turbines, 1, s.Mines, "", 2, s.Deal * 5_000)); var c = w.City; c.Offered = true;
            int at = -1, off = 0, wrong = 0, low = 0, flips = 0, odd = 0, saves = 0; World? twin = null; bool was = false;
            for (int i = 0; i < 8 * World.DayTicks; i++)
            {
                if (c.Contract != null && twin == null && saves < 12 && i % 1_777 == n * 31) twin = SaveGame.Read(SaveGame.Write(w)); // mitten darin gespeichert
                w.Step(); twin?.Step(); if (at < 0 && i > 200 && c.Offer is { Fits: true } && w.TrySign(0)) { at = i; twin = null; }
                if (twin != null && i % 1_777 == n * 31 + 700) { saves++; if (SaveGame.Write(twin) != SaveGame.Write(w)) odd++; twin = null; }
                if (c.Contract is not { } v) { if (w.Stores.Any(b => b.Keep > 0)) wrong++; continue; }
                if (v.Failing) off++;
                foreach (var b in w.Stores) if (b.Keeps && (b.Stored > b.Keep + b.Capacity / 10 || b.LoadKw > b.FirmKw)) wrong++; // darunter bekommt die Stadt nichts mehr daraus
                bool keeps = w.Stores.Any(b => b.Keeps); if (keeps) low++; if (keeps != was) flips++; was = keeps;
            }
            lock (gate) { if (at >= 0) signed++; if (w.Fines > 0) lost++; late += off; over += wrong; kept += low; turns += flips; other += odd; same += saves; if (off > 0 || wrong > 0 || odd > 0) where += $"\n   Netz {n}, ab {at}: {off} Ticks Ausfall, {wrong} falsch, {odd} anders nach dem Laden, Stadt {c.DayKw}"; }
        });
        Check("Wächst die Stadt nach dem Unterschreiben, heben die Speicher ihre untere Hälfte für den Vertrag auf", signed == nets.Length && lost == 0 && over == 0 && kept > 10_000, $"{signed} unterschrieben, {lost} mit Strafe, {late} Ticks Ausfall, {over} falsch, {kept} Ticks zurückgehalten{where}");
        Check("Dabei geht das Licht nicht dauernd an und aus", turns < signed * 8 * 12, $"{turns} Wechsel in {signed} Netzen und acht Tagen");
        Check("Mitten in der Reserve gespeichert und geladen geht es genauso weiter", same > 50 && other == 0, $"{same} Vergleiche, {other} anders");
    }

    static void Nights(Checker Check)
    {
        {   // Die Sonne füllt die Speicher jeden Tag, und sie reichen für die ganze Nacht. Dann hält auch kein Vertrag etwas zurück, und die Stadt bleibt hell. Hielten sie immer die Hälfte, wären es 38.000 Ticks
            int nights = 0, dark = 0, deep = 0, held = 0; string first = ""; var gate = new object();
            Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 3 }, n =>
            {
                var w = Full(new Yard(n + 1, 16 + n, n % 3 * 2, 6 - n % 3, 0, n % 2, 4, "", 2, 50_000)); var c = w.City; c.Offered = true; int at = -1, off = 0, less = 0, keep = 0; double least = 1;
                for (int i = 0; i < 6 * World.DayTicks; i++)
                {
                    w.Step(); if (at < 0 && i > 200 && c.Offer is { Fits: true } && w.TrySign(0)) at = i;
                    if (c.Contract is not { } v || i < 2 * World.DayTicks) continue;
                    if (v.SuppliedKw < v.Kw) off++; if (!c.Lit && !c.ShortAtEvening) less++; least = Math.Min(least, w.Stores.Min(b => b.Level)); if (w.Stores.Any(b => b.Keep > 0)) keep++;
                }
                lock (gate) { if (at < 0) return; nights++; dark += off + less; if (least < 0.45) deep++; held += keep; if (off + less > 0) first += $" Netz {n}: {off} Vertrag, {less} Stadt, Stadt {c.DayKw}"; }
            });
            Check("Mit genug Sonne leuchtet die Stadt auch mit Vertrag die ganze Nacht, obwohl die Speicher unter die Hälfte fallen", nights >= 4 && dark < 1_000 && deep >= 2 && held > 0, $"{nights} unterschrieben, {deep} davon unter 45 %, {dark} Ticks dunkel{first}");
        }
        {   // Einer der Speicher ist fast leer, alle zusammen haben reichlich: Dann hält auch der leere nichts zurück
            int stuck = 0, dark = 0, held = 0; var w = Full(new Yard(3, 14, 1, 12, 0, 0, 0, "wohnstadt", 20, 100_000)); var c = w.City; Promise(w, c, 20_000);
            for (int i = 0; i < 2 * World.DayTicks; i++)
            {
                if (w.DayTick == SunRules.Sunset) foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity / 100 * (b is SandStore ? 9 : 85);
                int steps = c.Steps; w.Step(); if (c.Steps > steps) c.SetSteps(steps); if (w.DayTick < SunRules.Sunset + 200) continue;
                if (w.Stores.Any(b => b.Keep > 0)) held++; if (w.Stores.Any(b => b.Keeps)) stuck++; if (!c.Lit || c.Contract!.SuppliedKw < c.Contract.Kw) dark++;
            }
            Check("Haben alle Speicher zusammen genug, hält auch der leerste nichts zurück", held > 5_000 && stuck == 0 && dark == 0, $"{held} Ticks mit Reserve, {stuck} davon hält einer zurück, {dark} dunkel");
        }
        {   // Die Kohle trägt den Vertrag allein
            var w = Full(new Yard(3, 0, 1, 2, 12, 1, 8, "", 2, 25_000)); var c = w.City; c.Offered = true; int at = -1, keep = 0;
            for (int i = 0; i < 3 * World.DayTicks; i++) { w.Step(); if (at < 0 && i > 200 && c.Offer is { Fits: true } && w.TrySign(0)) at = i; if (w.Stores.Any(b => b.Keep > 0)) keep++; }
            Check("Trägt die Kohle den Vertrag allein, geben die Speicher der Stadt alles", at >= 0 && keep == 0, $"unterschrieben bei {at}, {keep} Ticks mit Reserve, Vertrag {c.Contract?.Kw}");
        }
    }

    /// <summary>Die Stadt ist zu groß geworden, die Speicher werden jede Nacht knapp. Der Vertrag muss trotzdem halten, bis die Sonne ihn allein trägt. Ein paar Sekunden kurz vor Sonnenaufgang verzeiht jeder Vertrag.</summary>
    static void Dawn(Checker Check)
    {
        int late = 0, fines = 0, kept = 0, nets = 0; string where = ""; var gate = new object();
        Parallel.For(0, 12, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var w = Full(new Yard(n + 1, 6 + n % 4, n % 2, 3 + n % 3, 0, 0, 0, n % 3 == 0 ? "wohnstadt" : "", 2, 50_000)); var c = w.City; Promise(w, c, 5_000 + n % 2 * 5_000); c.SetSteps(c.MaxSteps * (50 + n % 4 * 10) / 100);
            int off = 0, held = 0, first = -1;
            for (int i = 0; i < 4 * World.DayTicks; i++)
            {
                w.Step(); if (w.Stores.Any(b => b.Keeps)) held++;
                if (c.Contract!.SuppliedKw < c.Contract.Kw && i > World.DayTicks) { off++; if (first < 0) first = w.DayTick; }
            }
            lock (gate) { nets++; late += off; fines += w.Fines > 0 ? 1 : 0; kept += held; if (off > 0) where += $"\n   Netz {n + 1}: {off} Ticks zu wenig, zuerst um {first}, {w.Fines} $"; }
        });
        Check("Mit Sonne reicht der Rest für den Vertrag auch noch über den Sonnenaufgang", kept > 20_000 && late < 400 && fines == 0, $"{nets} Netze, {kept} Ticks zurückgehalten, {late} Ticks zu wenig, {fines} mit Strafe{where}");
    }

    /// <summary>Alle Speicher geben gleich viel ab. Eine Batterie ist deshalb vor dem Sand leer, und der allein schafft einen großen Vertrag nicht.</summary>
    static void Uneven(Checker Check)
    {
        (int Tiles, int Sand, int Batteries, int Deal)[] nets = [(9, 1, 4, 15), (12, 1, 5, 20), (12, 2, 4, 25), (10, 1, 3, 15)];
        var (late, fines, where) = All(nets.Length, 3, n => { var s = nets[n]; var w = Sized(Full(new Yard(1, s.Tiles, s.Sand, s.Batteries, 0, 0, 0, "", 2, 100_000)), 75); Promise(w, w.City, s.Deal * 1_000); return w; });
        Check("Sand und Batterien zusammen: Auch ein großer Vertrag hält bis zum Morgen, obwohl die Batterien zuerst leer sind", late == 0 && fines == 0, where);
    }

    /// <summary>Durch ein sehr langes volles Kabel geht mehr verloren, als für einen Vertrag gerechnet ist. Dafür ist das Polster da.</summary>
    static void Far(Checker Check)
    {
        var (late, fines, where) = All(1, 4, _ =>
        {
            const int width = 325, height = 130; var type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 };
            var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (4, height - 6) }, [City.Square(295, 60, new(2, type, 5_000, 100_000, 20, 360))]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
            Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.Solar); while (w.LevelOf(Upgrade.CableCapacity) < 5) w.TryBuy(Upgrade.CableCapacity);
            for (int i = 0; i < 18; i++) DealYards.Solar(w, 4 + 9 * (i % 6), 3 + 9 * (i / 6)); for (int k = 0; k < 3; k++) Wire(w, 4, 7 + 9 * k, 60, 7 + 9 * k); Wire(w, 60, 1, 60, 63); Wire(w, 60, 63, 294, 63);
            for (int i = 0; i < 6; i++) Put<Battery>(w, EntityKind.Battery, 62 + 4 * i, 64); w = Sized(Full(w), 35); Promise(w, w.City, 20_000); return w;
        });
        Check("Auch durch ein sehr langes Kabel reicht es bis zum Morgen", late == 0 && fines == 0, where);
    }

    /// <summary>Zwei Städte am selben Netz, beide mit Vertrag. Und Städte, die auch mittags mehr nehmen, als die Sonne bringt.</summary>
    static void Towns(Checker Check)
    {
        var (late, fines, where) = All(6, 3, n => { var w = Sized(Full(LullTests.Build(new Yard(n + 1, 6 + n, n % 2, 4 + n % 3, 0, 0, 0, "", 2, 50_000), two: true)), 50 + n % 3 * 10); foreach (var c in w.Cities) Promise(w, c, 5_000); return w; });
        Check("Zwei Verträge am selben Netz: Die Speicher heben für beide etwas auf", late < 400 && fines == 0, where);
        (late, fines, where) = All(6, 3, n => { var w = Sized(Full(new Yard(n + 1, 5 + n % 3, 0, 4 + n % 2, 0, 0, 0, "", 2, 75_000)), 80 + n % 3 * 10); Promise(w, w.City, 5_000); return w; });
        Check("Nimmt die Stadt auch mittags alles, hält der Vertrag trotzdem durch die Nacht", late < 400 && fines == 0, where);
    }

    /// <summary>Links ein Netz, rechts eins, dazwischen Stadt A. Nur Stadt B ganz rechts hat einen Vertrag, und durch A geht kein Strom hindurch.</summary>
    static World Between(int seed, int mines, int leftBatteries, int leftTurbines, int rightBatteries, int rightTurbines)
    {
        const int width = 250, height = 110; var type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 }; City Town(int x, int goal) => City.Square(x, 60, new(2, type, 5_000, goal, 20, 360));
        var w = new World(width, height, seed, new MapData(width, height, seed, Biomes.Meadow) { Start = (4, height - 6) }, [Town(100, 20_000), Town(225, 15_000)]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        int east = w.Cities[0].X + w.Cities[0].Layout.Width; Wire(w, 60, 63, 99, 63); Wire(w, 60, 63, 60, 4); Wire(w, east, 63, 224, 63); Wire(w, 130, 63, 130, 4);
        for (int i = 0; i < leftTurbines; i++) { int x = 4 + 14 * (i % 4), y = 2 + 13 * (i / 4); Put<Turbine>(w, EntityKind.Turbine, x, y); Wire(w, x, y + 2, 60, y + 2); }
        for (int i = 0; i < rightTurbines; i++) { int x = 132 + 14 * (i % 6), y = 2 + 13 * (i / 6); Put<Turbine>(w, EntityKind.Turbine, x, y); Wire(w, 130, y + 2, x, y + 2); }
        for (int i = 0; i < leftBatteries; i++) Put<Battery>(w, EntityKind.Battery, 62 + 4 * i, 64);
        for (int i = 0; i < rightBatteries; i++) Put<Battery>(w, EntityKind.Battery, 132 + 4 * i, 64);
        if (mines > 0) { DealYards.Line(w, 10, 80, Dir.East, 40); DealYards.Mines(w, 10, 80, mines); DealYards.Plant(w, 50, 79); Wire(w, 54, 80, 60, 80); Wire(w, 60, 80, 60, 64); }
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps); w = Full(w); Promise(w, w.Cities[1], 5_000); return w;
    }
    static void Behind(Checker Check)
    {
        int near = 0, far = 0, dark = 0, late = 0, ticks = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            var w = Between(seed, 0, 4, 6, 3, 14);
            for (int i = 0; i < 2 * World.DayTicks; i++)
            {
                w.Step(); if (i < 200) continue; ticks++; if (w.Batteries.Any(b => b.X < 100 && b.Keep > 0)) far++; if (w.Batteries.All(b => b.X < 100 || b.Keep == b.Capacity / 2)) near++;
                if (!w.Cities[0].Lit && w.Batteries.Any(b => b.X < 100 && b.Keeps)) dark++; if (w.Cities[1].Contract!.SuppliedKw < 5_000) late++;
            }
        }
        Check("Hinter einer anderen Stadt heben Speicher nichts für einen Vertrag auf, den sie nie erreichen", near == ticks && far == 0 && dark == 0 && late == 0, $"{ticks} Ticks, rechts {near} mit Reserve, links {far}, {dark} dunkel deshalb, {late} Vertrag zu kurz");

        int kept = 0, all = 0, off = 0; for (int seed = 1; seed <= 4; seed++) { var w = Between(seed, 8, 0, 0, 3, 14); for (int i = 0; i < 2 * World.DayTicks; i++) { w.Step(); if (i < 200) continue; all++; if (w.Batteries.All(b => b.Keep > 0)) kept++; if (w.Cities[1].Contract!.SuppliedKw < 5_000) off++; } }
        Check("Kohle hinter einer anderen Stadt trägt den Vertrag nicht, also heben die Speicher daneben etwas auf", kept == all && off == 0, $"{all} Ticks, {kept} mit Reserve, {off} Vertrag zu kurz");
        var (both, fines, where) = All(4, 2, n => { var w = Between(n + 1, 8, 0, 0, 3, 14); Promise(w, w.Cities[0], 5_000); return w; });
        Check("Auch dann nicht, wenn die Stadt davor selbst einen Vertrag hat", both == 0 && fines == 0, where);
        var sun = Between(1, 0, 4, 0, 3, 14); sun.Learn(Tech.Solar); for (int i = 0; i < 12; i++) DealYards.Solar(sun, 4 + 9 * (i % 6), 2 + 9 * (i / 6)); for (int k = 0; k < 2; k++) Wire(sun, 4, 6 + 9 * k, 60, 6 + 9 * k);
        sun = Full(sun); Promise(sun, sun.Cities[0], 5_000); Promise(sun, sun.Cities[1], 5_000); int less = 0, left = 0;
        for (int i = 0; i < World.DayTicks; i++) { sun.Step(); if (i < 200) continue; if (sun.Batteries.Any(b => b.X > 100 && b.Keep != b.Capacity / 2)) less++; if (sun.Batteries.Any(b => b.X < 100 && b.Keep is > 0 and var k && k < b.Capacity / 2)) left++; }
        Check("Sonne hinter einer anderen Stadt füllt die Speicher nicht, also bleibt es bei der Hälfte", less == 0 && left > 5_000, $"{less} Ticks weniger als die Hälfte, links {left} Ticks nur der Rest für die Nacht");
    }

    /// <summary>Die Minen brächten genug für den Vertrag, aber durch das Kabel passt nur so viel, wie er ohne den Verlust braucht.</summary>
    static void Clogged(Checker Check)
    {
        var (late, fines, where) = All(3, 3, n =>
        {
            const int width = 250, height = 130; var type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 };
            var w = new World(width, height, n + 1, new MapData(width, height, n + 1, Biomes.Meadow) { Start = (4, height - 6) }, [City.Square(205, 60, new(2, type, 5_000, 100_000, 20, 360))]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
            Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries); while (w.LevelOf(Upgrade.BeltSpeed) < 4) w.TryBuy(Upgrade.BeltSpeed);
            for (int k = 0; k < 2; k++) { int y = 90 + 12 * k; DealYards.Line(w, 10, y, Dir.East, 40); DealYards.Mines(w, 10, y, 8 - 4 * k); DealYards.Plant(w, 50, y - 1); Wire(w, 54, y, 60, y); Wire(w, 60, y, 60, 64); }
            Wire(w, 60, 64, 204, 64); // die Kohle hat ein eigenes Kabel
            for (int i = 0; i < 22; i++) Put<Turbine>(w, EntityKind.Turbine, 62 + 14 * (i % 10), 4 + 14 * (i / 10)); for (int k = 0; k < 3; k++) Wire(w, 60, 5 + 14 * k, 202, 5 + 14 * k);
            Wire(w, 60, 1, 60, 62); Wire(w, 60, 62, 204, 62); Wire(w, 202, 1, 202, 58); Wire(w, 202, 58, 207, 58); Wire(w, 207, 58, 207, 59); for (int i = 0; i < 4; i++) Put<Battery>(w, EntityKind.Battery, 62 + 3 * i, 59);
            w.City.SetSteps(2); for (int i = 0; i < 3_000; i++) w.Step(); w = Sized(Full(w), 30); Promise(w, w.City, w.CableMaxKw); return w;
        });
        Check("Kohle zählt nur mit dem, was durch ihr Kabel passt", late == 0 && fines == 0, where);
    }

    /// <summary>Mittags bringt der Turm viel mehr Hitze in den Sand, als der abgeben kann. Den Rest müssen in der Flaute die Batterien geben.</summary>
    static void Tower(Checker Check)
    {
        var (late, fines, where) = All(3, 4, n =>
        {
            var w = LullTests.Build(new Yard(n + 2, 0, 0, 3, 20, 0, 0, "", 2, 100_000)); Put<SunTower>(w, EntityKind.SunTower, 40, 95); Put<SandStore>(w, EntityKind.SandStore, 44, 95); Wire(w, 47, 96, 70, 96); Put<Pole>(w, EntityKind.Pole, 47, 97);
            w.Player.X = 40; w.Player.Y = 80; w.GivePieces(EntityKind.Mirror, 30); foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 20, 66, 64, 93).Take(30)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            w.Step(); w = Sized(Full(w), 28); Promise(w, w.City, 20_000); return w;
        });
        Check("Die Hitze vom Turm zählt nur mit dem, was der Sandspeicher abgeben kann", late == 0 && fines == 0, where);
    }

    /// <summary>Die Fabrik an den Masten nimmt ihren Strom vor dem Vertrag. Einzelne Windräder an denselben Masten nehmen ihr nachts nichts ab.</summary>
    static void Poles(Checker Check)
    {
        var (late, fines, where) = All(4, 3, n =>
        {
            var w = LullTests.Build(new Yard(n / 2 + 1, 12, 0, 8, 0, 0, 0, "", 2, 100_000)); w.Learn(Tech.ElectricFurnace); for (int x = 71; x <= 190; x += 7) Put<Pole>(w, EntityKind.Pole, x, 112);
            for (int i = 0; i < 2; i++) Put<Works>(w, EntityKind.ElectricFurnace, 73, 108 + 6 * i); for (int i = 0; i < n % 2 * 3; i++) Put<Turbine>(w, EntityKind.Turbine, 130 + 14 * i, 114);
            w = Sized(Full(w), 70); Promise(w, w.City, 10_000); return w;
        });
        Check("Die Fabrik an den Masten zählt ganz mit, auch neben einzelnen Windrädern", late == 0 && fines == 0, where);
    }

    /// <summary>Nach der Abschlussaufgabe geht ins Land, was übrig ist. Die obere Hälfte ist dann alles, was die eigenen Städte in der Flaute noch haben.</summary>
    static void Country(Checker Check)
    {
        World Make(int seed, bool land)
        {
            var w = LullTests.Build(new Yard(seed, 0, 1, 2, 32, 0, 0, "", 2, 50_000)); w.City.SetSteps(w.City.MaxSteps * 3 / 10);
            if (land) { w.LoadExport(new([150, 64, (int)Dir.South], [[152, 88], [152, 120]], 0, true, [0, 0, 0, 0, -2])); w.Realm.RegionDone = true; }
            w = Full(w); Promise(w, w.City, 10_000); if (!land) return w;
            w.Money = 100_000_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); var b = w.Realm[Layer.Country]!; var home = b.Places[0]; int n = 0;
            foreach (var p in b.Places.Skip(1).OrderBy(p => b.Map.Distance(home.Cell, p.Cell))) if (ExportTests.Road(w, b, home.Cell, p.Cell) && ++n >= 6) break;
            return w;
        }
        long[] dark = [0, 0], sent = [0, 0]; int late = 0; var gate = new object();
        Parallel.For(0, 12, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            int land = k % 2; var w = Make(k / 2 + 6, land == 1); int steps = w.City.Steps, off = 0, less = 0; long outside = 0;
            for (int i = 0; i < 3 * World.DayTicks; i++) { w.Step(); if (w.City.Steps > steps) w.City.SetSteps(steps); if (!w.City.Lit && !w.City.ShortAtEvening) off++; if (w.City.Contract!.SuppliedKw < w.City.Contract.Kw) less++; outside += w.ExportKw; }
            lock (gate) { dark[land] += off; sent[land] += outside; late += less; }
        });
        Check("Das Land bekommt nichts aus Speichern, die für Verträge etwas aufheben", sent[1] / 6 / 3 / World.DayTicks > 1_000 && dark[1] <= dark[0] + 100 && late == 0, $"dunkel {dark[0]} Ticks ohne und {dark[1]} mit Fernleitung, hinaus {sent[1] / 6 / 3 / World.DayTicks} kW, {late} Vertrag zu kurz");
    }

    /// <summary>Kommen die Labore vor den Städten dran, verschiebt ihr Verlust den der Städte. Ein Vertrag bekommt trotzdem jedes Kilowatt, solange ein Speicher noch kann.</summary>
    static void LabsFirst(Checker Check)
    {
        int shorts = 0, ticks = 0; string first = ""; var gate = new object();
        Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var w = LullTests.Build(new Yard(n + 1, 0, n % 3, 2 + n % 4, 14 + n % 5 * 4, 1, 1 + n % 3, "", 2, 100_000)); w.LabsFree = true;
            for (int y = 64; y <= 103; y += 3) Put<Pole>(w, EntityKind.Pole, 190, y); for (int i = 0; i <= n % 3; i++) Put<Lab>(w, EntityKind.Lab, 191, 66 + 4 * i);
            w.Do(CommandType.SetLabs, (int)LabMode.First); w = Full(w); Promise(w, w.City, 5_000 * (1 + n % 4)); int seen = 0, less = 0; string odd = "";
            for (int i = 0; i < 2 * World.DayTicks; i++)
            {
                w.Step(); if (i < 5 || !w.Stores.Any(b => b.Keeps)) continue; seen++; var v = w.City.Contract!;
                if (v.SuppliedKw < v.Kw && w.Stores.Any(b => b.AvailableKw - b.LoadKw > 100) && less++ == 0) odd = $"Netz {n + 1}, Tick {i}: {v.SuppliedKw} von {v.Kw} kW";
            }
            lock (gate) { ticks += seen; shorts += less; if (odd != "" && first == "") first = odd; }
        });
        var (late, fines, where) = All(6, 2, n =>
        {
            var w = LullTests.Build(new Yard(n + 1, 0, n % 3, 2 + n % 4, 16 + n % 5 * 3, 0, 0, "", 2, 50_000)); w.LabsFree = true; for (int y = 64; y <= 103; y += 3) Put<Pole>(w, EntityKind.Pole, 190, y); for (int i = 0; i <= 1 + n % 3; i++) Put<Lab>(w, EntityKind.Lab, 191, 66 + 4 * i);
            w.Do(CommandType.SetLabs, (int)LabMode.First); w = Sized(Full(w), 30); Promise(w, w.City, 10_000); return w;
        });
        Check("Und die Labore zehren nicht an dem, was die Speicher für den Vertrag aufheben", late == 0 && fines == 0, where);
        Check("Mit Laboren vor den Städten fehlt dem Vertrag kein Kilowatt, das ein Speicher noch hätte", ticks > 20_000 && shorts == 0, $"{ticks} Ticks mit Reserve, {shorts} zu wenig, {first}");
    }

    /// <summary>Ohne Vertrag gibt es nichts aufzuheben, und zwar sofort, auch in der Pause.</summary>
    static void Cancelled(Checker Check)
    {
        var w = Full(new Yard(2, 0, 2, 2, 20, 0, 0, "", 2, 75_000)); var c = w.City; Promise(w, c, 15_000); foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity * 4 / 10; int i = 0;
        for (; i < World.DayTicks && !(w.Tick % 100 == 37 && w.Stores.All(b => b.Keeps)); i++) w.Step();
        bool before = w.Stores.All(b => b is { Keeps: true, Keep: > 0 }); w.Do(CommandType.CancelContract, 0); var twin = SaveGame.Read(SaveGame.Write(w)); bool after = w.Stores.Any(b => b.Keeps || b.Keep > 0);
        for (int k = 0; k < 500; k++) { w.Step(); twin.Step(); }
        Check("Gekündigt: Die Speicher geben sofort wieder alles her", before && !after && c.Contract == null, $"nach {i} Ticks: vorher {before}, nachher {after}");
        Check("Und nach dem Laden geht es genauso weiter", SaveGame.Write(w) == SaveGame.Write(twin), "");
    }

    /// <summary>Den Satz „Die Speicher heben ihren Rest für Verträge auf“ gibt es genau dann, wenn die Stadt ohne die Reserve heller wäre. Hängen zwei am selben Netz, zählt, wer zuerst drankommt.</summary>
    static void Told(Checker Check)
    {
        var t = Ask(16, 2 * World.DayTicks, n =>
        {
            bool thin = n % 2 == 1, two = n % 4 > 1; var w = Sized(Full(LullTests.Build(new Yard(n + 1, 0, n % 3, 2 + n % 3, 26, 0, 0, "", 2, 75_000), thin ? 2 : 8, two)), thin ? 95 : 80); Promise(w, w.City, 15_000);
            foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity * (n % 4 < 2 ? 4 : 9) / 10; return w;
        });
        Check("Dass Speicher für Verträge zurückhalten, steht nur an einer dunklen Stadt, der das auch Strom nimmt", t.Said > 200 && t.Second > 50 && t.Full > 200 && t.Blamed <= t.Said / 100 && t.Wrong <= t.Said / 50 && t.Missing <= t.Said / 50, t.ToString());
    }

    /// <param name="Second">davon an der zweiten Stadt</param>
    /// <param name="Full">mit einem vollen Kabel gefragt, und wie oft der Satz dort falsch war</param>
    internal readonly record struct Answers(int Said, int Second, int Wrong, int Missing, int Full, int Blamed, string First);
    /// <summary>Fragt an jeder dunklen Stadt, ob sie auf Verträge wartet, und vergleicht es mit derselben Welt ohne Reserve.</summary>
    internal static Answers Ask(int nets, int ticks, Func<int, World> make)
    {
        int said = 0, wrong = 0, missing = 0, full = 0, blamed = 0, second = 0; string first = ""; var gate = new object();
        Parallel.For(0, nets, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var w = make(n); int next = 200;
            for (int i = 0; i < ticks; i++)
            {
                w.Step(); if (i < next || w.Cities.All(c => c.FullyLit) || w.Tick % SunRules.Hold == SunRules.Hold - 1) continue; // im nächsten Schritt setzt das Spiel die Reserve sonst gleich wieder
                next = i + 131; bool cable = w.Cables.Any(k => k.State == CableState.Strained); var free = SaveGame.Read(SaveGame.Write(w)); var same = SaveGame.Read(SaveGame.Write(w)); // dieselbe Welt ohne Reserve
                foreach (var b in free.Stores) { b.Keep = 0; b.Holding = false; } free.Step(); same.Step();
                for (int c = 0; c < w.Cities.Count; c++)
                {
                    if (w.Cities[c].FullyLit) continue; int gain = free.Cities[c].SuppliedKw - same.Cities[c].SuppliedKw; bool says = w.WaitsForDeals(w.Cities[c]), helps = gain >= w.Cities[c].StepKw * 9 / 10; // ein, zwei Stockwerke bringt auch der Verlust, den dann eine andere mitträgt
                    lock (gate) { if (says) { said++; second += c; } if (cable) { full++; if (says && !helps) blamed++; } if (says && !helps) { wrong++; if (first == "") first = $"Netz {n + 1}, Tick {i}, Stadt {c}: {same.Cities[c].SuppliedKw} von {same.Cities[c].DemandKw} kW, ohne Reserve {free.Cities[c].SuppliedKw}"; } if (!says && gain > w.Cities[c].DemandKw / 20) missing++; }
                }
            }
        });
        return new(said, second, wrong, missing, full, blamed, first);
    }
}
