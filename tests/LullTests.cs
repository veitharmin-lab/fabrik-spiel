using Fabrik.Sim;
using static WindTests;

/// <summary>
/// Stromverteilung und Wachstum, wenn der Wind ausbleibt: Mit Sonne und Speichern wächst eine Stadt nur so weit, wie sie auch in einer Flaute hell
/// bleibt, Speicher sparen Kohle, Verträge halten jede Flaute durch, und derselbe Strom wird nicht zweimal versprochen. Mehr Karten: tests flaute 60
/// </summary>
static class LullTests
{
    public static void Run(Action<string, bool, string> check, int cases) => TestParts.Run(check, Order, Deals, Masts, Labs, Thin, Empty, Apart, Reserve, Few, Shown, Twice, c => Growing(c, cases));

    /// <summary>Ein Hauptkabel, daran Solarflächen, Speicher, Windräder, Kraftwerke mit eigenen Minen und eine Stadt.</summary>
    internal sealed record Site(int Seed, int Tiles, int Sand, int Batteries, int Turbines, int Plants, int Mines, string Type, int Start, int Goal = 150_000);
    internal static World Build(Site s, int cables = 8)
    {
        const int width = 230, height = 130; var type = s.Type == "" ? CityTypes.Small : CityTypes.Find(s.Type)!;
        var w = new World(width, height, s.Seed, new MapData(width, height, s.Seed, Biomes.Meadow) { Start = (4, height - 6) }, [City.Square(205, 60, new(2, type, 5_000, s.Goal, 20, 360))]) { Money = 1_000_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.SmokeFilters, Tech.Solar, Tech.SunTower, Tech.Crystals, Tech.Wind, Tech.Batteries);
        while (w.LevelOf(Upgrade.CableCapacity) < cables) w.TryBuy(Upgrade.CableCapacity); // meist geht es hier nicht um dicke Kabel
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

    // ---- Was im Vertragsfenster steht ----

    /// <summary>Mit Sonne im Netz: Passt ein Vertrag, reicht auch der Balken. Und „Speicher zu leer“ steht nur da, wo sie wirklich nicht durch die Nacht reichen, nicht bei zu dünnen Kabeln.</summary>
    static void Shown(Checker Check)
    {
        int seen = 0, fits = 0, thin = 0, blamed = 0; string first = ""; var gate = new object();
        Parallel.For(0, 48, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            int seed = i / 2; var r = new Random(seed * 31 + 5);
            var s = new Site(seed, r.Next(4, 20), r.Next(0, 5), r.Next(0, 5), r.Next(2) * r.Next(0, 12), r.Next(0, 3), r.Next(2, 9), "", r.Next(2, 8)); var w = Build(s, i % 2 * 8);
            w.City.Offered = true; w.City.Trust = r.Next(0, 6);
            for (int t = 0; t < World.DayTicks; t++)
            {
                w.Step(); if (t % 487 != 0 || w.City.Offer is not { } o || !w.HasSun(w.City)) continue;
                bool less = o.Fits && Math.Min(o.FreeKw, o.LastsKw) < o.NeedKw, wrong = !o.Fits && !o.Calm && w.NightHolds(0, o.NeedKw);
                lock (gate) { seen++; if (o.Fits) fits++; if (less) thin++; if (wrong) blamed++; if ((less || wrong) && first == "") first = $"{s}, Schritt {w.Tick}: {o}"; }
            }
        });
        Check("Mit Sonne im Netz stimmen Balken und Grund im Vertragsfenster", seen > 1_000 && fits > 50 && thin == 0 && blamed == 0, $"{seen} Angebote, {fits} passen, {thin} mit zu kurzem Balken, {blamed} mit falschem Grund {first}");
    }

    // ---- Wer gibt zuerst ----

    static void Order(Checker Check)
    {
        foreach (var (name, sand, batteries) in new[] { ("Batterie", 0, 1), ("Sandspeicher", 1, 0) })
        {
            (long gave, long coal, double least) Days(int stores)
            {
                var w = Build(new Site(1, 0, sand * stores, batteries * stores, 6, 2, 4, "", 8)); long gave = 0, coal = 0; int steps = w.City.Steps; double least = 1; bool half = false;
                for (int i = 0; i < 6 * World.DayTicks; i++)
                {
                    Fuel(w); w.Step(); if (w.City.Steps != steps) w.City.SetSteps(steps); gave += w.Stores.Sum(s => s.LoadKw); coal += w.Plants.Sum(p => p.LoadKw);
                    half |= w.Stores.Any(s => s.Half); if (half) least = Math.Min(least, w.Stores.Min(s => s.Level));
                }
                return (gave, coal, least);
            }
            var (none, with) = (Days(0), Days(1));
            Check($"{name}: Ohne Sonne im Netz gibt der Speicher vor der Kohle ab und spart sie", with.gave > none.coal / (sand > 0 ? 30 : 10) && none.coal - with.coal > with.gave * 9 / 10, $"gab {with.gave / 72_000_000.0:F2} MWh, Kohle {none.coal / 72_000_000.0:F2} statt {with.coal / 72_000_000.0:F2} MWh");
            if (sand > 0) Check("Seine untere Hälfte hebt er dabei für die Flaute auf", with.least is > 0.49 and < 0.51, $"nie unter {with.least:P1}");
        }
        {   // Die Kohle trägt nur einen Teil der Stadt. Wäre der Sand schon vorher verbraucht, fehlte er genau in der Flaute
            var dark = new int[4];
            Parallel.For(0, dark.Length, seed =>
            {
                var w = Build(new Site(seed + 1, 0, 4, 0, 16, 1, 8, "", 4, 32_000)); w.City.SetSteps(w.City.MaxSteps);
                for (int i = 0; i < 6 * World.DayTicks; i++) { w.Step(); if (i > 2 * World.DayTicks && !w.City.Lit && !w.City.ShortAtEvening) dark[seed]++; }
            });
            Check("Kohle, Wind und Sandspeicher: Die Stadt bleibt auch in jeder Flaute hell", dark.Sum() == 0, $"dunkle Ticks in vier Tagen: {string.Join(", ", dark)}");
        }
    }

    // ---- Verträge an Speichern ----

    /// <summary>Kohle allein reicht nicht für den Vertrag, die Speicher müssten in jeder Flaute helfen. Das geht nur, wenn genug Wind weht, um sie wieder zu füllen.</summary>
    static void Deals(Checker Check)
    {
        foreach (var (name, sand, batteries) in new[] { ("Sandspeicher", 3, 0), ("Batterien", 0, 3) })
        {
            int signed = 0, seen = 0, lack = 0; string where = ""; var gate = new object();
            Parallel.ForEach(new[] { (9, 1), (9, 2), (14, 1), (20, 1), (20, 2), (28, 1), (28, 2), (40, 1) }, new ParallelOptions { MaxDegreeOfParallelism = 4 }, c =>
            {
                var (turbines, seed) = c; var w = Build(new Site(seed, 0, sand, batteries, turbines, 1, 4, "", 4)); int steps = w.City.Steps, at = -1, off = 0; w.City.Offered = true; bool shown = false; string offer = "";
                for (int i = 0; i < 8 * World.DayTicks; i++)
                {
                    Fuel(w); w.Step(); if (w.City.Steps > steps) w.City.SetSteps(steps);
                    shown |= w.City.Offer is { } o && o.FreeKw >= o.NeedKw; if (at < 0 && w.City.Offer is { Fits: true } q && w.TrySign(0)) (at, offer) = (i, $"{q}");
                    if (w.City.Contract is { } v && v.SuppliedKw < v.Kw) off++;
                }
                lock (gate) { if (shown) seen++; if (at >= 0) signed++; lack += off; if (off > 0) where += $"\n   {turbines} Windräder, Karte {seed}, ab {at} fehlten {off} Ticks: {offer}"; }
            });
            Check($"Verträge an Kohle, Wind und {name}: Was angeboten wird, hält auch die zehnte Flaute", seen >= 6 && lack == 0, $"{seen} Netze mit Angebot, {signed} unterschrieben{where}");
        }
    }

    /// <summary>Zwei Kabelnetze an denselben Masten. Solange Wind weht oder die Sonne scheint, tragen sie die Fabrik gemeinsam, danach muss es das Kohlenetz allein. Und umgekehrt zehrt die Fabrik an den Speichern des Windnetzes.</summary>
    static void Masts(Checker Check)
    {
        var coal = new List<(string, Func<World>)>();
        foreach (var (mines, turbines, tiles, furnaces, goal) in new[] { (12, 20, 0, 2, 75_000), (12, 20, 0, 2, 50_000), (12, 20, 0, 1, 100_000), (6, 20, 0, 2, 60_000), (12, 0, 20, 2, 75_000), (12, 0, 20, 2, 50_000), (12, 0, 15, 1, 100_000), (6, 0, 15, 2, 60_000) })
            coal.Add(($"{mines} Minen, {turbines} Windräder, {tiles} Solarflächen, {furnaces} Öfen, Stadt {goal} kW", () => DealYards.Masts(mines, turbines, tiles, furnaces, goal)));
        var easy = new List<(string, Func<World>)> { ("Kohle für alles, Wind", () => DealYards.Masts(12, 20, 0, 1, 50_000)), ("Kohle für alles, Sonne", () => DealYards.Masts(12, 0, 15, 1, 50_000)) };
        var (_, failed, first) = DealYards.Count(coal, settle: 3_000); var (good, bad, odd) = DealYards.Count(easy, settle: 3_000);
        Check("Kohlenetz an gemeinsamen Masten mit Wind oder Sonne: Ein Vertrag hält auch die Flaute und die Nacht", failed == 0 && good > 0 && bad == 0, $"{failed} von {coal.Count} ausgefallen {first}, mit genug Kohle {good} von {easy.Count} unterschrieben, {bad} ausgefallen {odd}");

        var wind = new List<(string, Func<World>)>(); foreach (var (turbines, batteries, mines, furnaces, deal) in new[] { (21, 3, 0, 3, 15), (26, 2, 5, 3, 30), (28, 2, 2, 1, 10), (30, 1, 3, 1, 15), (20, 4, 0, 1, 10), (24, 3, 4, 1, 20), (30, 3, 6, 2, 30) })
            wind.Add(($"{turbines} Windräder, {batteries} Batterien, {mines} Minen, {furnaces} Öfen, {deal} MW", () => Beside(turbines, batteries, mines, furnaces, deal)));
        var (signed, lost, name) = DealYards.Count(wind, city: 1, settle: 400, days: 8);
        Check("Windnetz mit Batterien an gemeinsamen Masten: Auch die Fabrik zehrt daran", signed > 1 && lost == 0, $"{wind.Count} Netze, {signed} unterschrieben, {lost} ausgefallen {name}");

        World Poor(int mines, int beside, int turbines, int furnaces, int goal) { var w = DealYards.Masts(mines, turbines, 0, furnaces, goal); DealYards.Row(w, 60, beside, 55); w.Cities[0].SetSteps(3); w.Cities[1].SetSteps(3); return w; }
        var poor = new List<(string, Func<World>)>(); foreach (var (mines, beside, goal) in new[] { (12, 1, 100_000), (12, 2, 100_000), (12, 9, 100_000), (12, 2, 75_000) })
            poor.Add(($"{mines} Minen, daneben {beside} Minen und 14 Windräder, Stadt {goal} kW", () => Poor(mines, beside, 14, 3, goal)));
        var (held, fell, which) = DealYards.Count(poor, settle: 12_000, days: 2);
        Check("Geht dem Netz nebenan die Kohle aus, zählt sein Teil der Fabrik schon vorher mit", held > 0 && fell == 0, $"{poor.Count} Netze, {held} unterschrieben, {fell} ausgefallen {which}");

        var far = SaveGame.Read(SaveGame.Write(Poor(9, 9, 14, 3, 75_000))); far.Cities[1].Offered = true; int seen = 0, less = 0; string odd2 = "";
        for (int i = 0; i < World.DayTicks; i++) { far.Step(); foreach (var c in far.Cities) if (c.Steps > 3) c.SetSteps(3); if (far.Cities[1].Offer is not { Calm: true } o || far.Cities[1].Contract != null) continue; seen++; if (o.NeedKw < o.Kw && less++ == 0) odd2 = $"{o}"; }
        Check("Ein Angebot braucht nie weniger Strom, als es liefert, auch nicht an langen Mastkabeln", seen > 1_000 && less == 0, $"{seen} Angebote, {less} mal weniger {odd2}");

        var lone = DealYards.Masts(12, 0, 15, 2, 100_000); Put<Turbine>(lone, EntityKind.Turbine, 180, 5); lone.Step(); var city = lone.Cities[0];
        Check("Ein Windrad ohne Kabel zählt nicht zu dieser Stadt, die Sonne an denselben Masten schon", !lone.Near<Turbine>(city) && lone.Near<Inverter>(city) && !lone.HasSun(city), "");
    }

    /// <summary>Labore, die vor den Städten drankommen, leeren die Batterien genauso wie eine Fabrik.</summary>
    static void Labs(Checker Check)
    {
        World Lab(int labs, int turbines, int batteries, int mines, int furnaces, int deal, bool first)
        {
            var w = Beside(turbines, batteries, mines, furnaces, deal, 14); w.Cities[1].SetSteps(1); w.LabsFree = true; int put = 0;
            for (int y = 22; y < 58 && put < labs; y++) if (w.TryPlace(EntityKind.Lab, 58 - World.SizeOf(EntityKind.Lab), y, Dir.East)) put++;
            w.Do(CommandType.SetLabs, (int)(first ? LabMode.First : LabMode.Rest)); return put == labs && w.LabMode == (first ? LabMode.First : LabMode.Rest) ? w : throw new Exception("Labor steht nicht");
        }
        var cases = new List<(string, Func<World>)>(); var rest = new List<(string, Func<World>)>();
        foreach (int labs in new[] { 1, 2 }) foreach (var (batteries, mines, furnaces, deal) in new[] { (4, 0, 1, 25), (4, 0, 0, 15), (4, 3, 1, 25), (4, 3, 2, 15) })
        {
            string name = $"{labs} Labore, 28 Windräder, {batteries} Batterien, {mines} Minen, {furnaces} Öfen, {deal} MW";
            cases.Add((name, () => Lab(labs, 28, batteries, mines, furnaces, deal, true))); rest.Add((name, () => Lab(labs, 28, batteries, mines, furnaces, deal, false)));
        }
        var (signed, failed, first) = DealYards.Count(cases, city: 1, settle: 400, days: 8); var (good, bad, odd) = DealYards.Count(rest, city: 1, settle: 400, days: 8);
        Check("Labore vor den Städten: Auch sie zehren an den Speichern, bevor ein Vertrag passt", failed == 0 && good > 4 && bad == 0, $"{cases.Count} Netze, {signed} unterschrieben, {failed} ausgefallen {first}, mit Laboren am Rest {good}, davon {bad} ausgefallen {odd}");
    }
    static World Beside(int turbines, int batteries, int mines, int furnaces, int deal, int above = 12)
    {
        var w = DealYards.Masts(above, turbines, 0, furnaces, deal * 5_000); if (mines > 0) DealYards.Row(w, 60, mines, 55);
        for (int i = 0; i < batteries; i++) Put<Battery>(w, EntityKind.Battery, 84 + 4 * i, 61);
        w.Cities[0].SetSteps(3); foreach (var s in w.Stores) s.Planned = s.Stored = s.Capacity * 9 / 10; return w;
    }

    /// <summary>Mit Sonne im Netz zählt die Kohle im Schnitt der ganzen Region. Für einen Vertrag gilt trotzdem nur, was an den eigenen Kraftwerken ankommt.</summary>
    static void Thin(Checker Check)
    {
        World Sunny(int own, int far, int goal)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, goal), DealYards.Town(150, 56, 60_000)); DealYards.Row(w, 20, own); DealYards.Row(w, 60, far);
            for (int i = 0; i < 6; i++) DealYards.Solar(w, 60 + 9 * i, 21); Wire(w, 58, 20, 58, 25); Wire(w, 58, 25, 120, 25);
            w.Cities[0].SetSteps(2); w.Cities[1].SetSteps(2); return w;
        }
        var few = new List<(string, Func<World>)>(); foreach (var (own, far) in new[] { (1, 16), (2, 16) }) foreach (int goal in new[] { 50_000, 75_000, 100_000 }) few.Add(($"{own} Minen, woanders {far}, Stadt {goal} kW", () => Sunny(own, far, goal)));
        var (_, failed, first) = DealYards.Count(few); var (good, bad, odd) = DealYards.Count([("genug eigene Minen", () => Sunny(12, 2, 50_000))]);
        Check("Mit Sonne im Netz helfen einem Vertrag keine Minen, die ganz woanders liegen", failed == 0 && good == 1 && bad == 0, $"{failed} von {few.Count} ausgefallen {first}, mit eigenen Minen {good} unterschrieben, {bad} ausgefallen {odd}");
        World Two(int a, int b, int goal)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, goal), DealYards.Town(150, 56, 60_000)); DealYards.Row(w, 20, a); DealYards.Row(w, 34, b, 56); Wire(w, 56, 21, 56, 33);
            DealYards.Solar(w, 60, 21); Wire(w, 58, 20, 58, 25); Wire(w, 58, 25, 62, 25); w.Cities[0].SetSteps(2); w.Cities[1].SetSteps(2); return w;
        }
        var uneven = new List<(string, Func<World>)>(); foreach (var (a, b, goal) in new[] { (8, 1, 100_000), (8, 1, 125_000), (8, 2, 125_000), (7, 2, 125_000), (6, 1, 100_000) }) uneven.Add(($"{a} und {b} Minen, Stadt {goal} kW", () => Two(a, b, goal)));
        var see = Two(8, 1, 100_000); see.Step(); bool sunny = see.HasSun(see.Cities[0]);
        var (taken, lost, which) = DealYards.Count(uneven, settle: 9_000, days: 3);
        Check("Ein Kraftwerk mit vielen Minen gleicht im selben Netz eins mit wenigen aus", sunny && taken == uneven.Count && lost == 0, $"{uneven.Count} Netze, {taken} unterschrieben, {lost} ausgefallen {which}");
        var show = Sunny(1, 16, 75_000); show.Cities[0].Offered = true; for (int i = 0; i < 1_200; i++) show.Step(); var o = show.Cities[0].Offer!.Value;
        Check("Das Fenster nennt dann, was nachts fehlt", !o.Fits && show.NightShortKw(show.Cities[0], o) is > 5_000 && o.LastsKw < o.NeedKw, $"{o}, nachts fehlen {show.NightShortKw(show.Cities[0], o)} kW");
    }

    /// <summary>Fehlt es nur für eine Nacht ohne Wind, sagt das Fenster, ob Warten hilft oder ob die Speicher zu klein sind.</summary>
    static void Empty(Checker Check)
    {
        int small = 0, empty = 0, wrong = 0; string first = "";
        for (int i = 0; i < 30; i++)
        {
            var w = Build(new Site(i, 8 + i % 5 * 3, i % 4, 1 + i % 3, 6 + i % 4 * 5, i % 2, 4, "", 1)); w.City.SetSteps(2 + i % 6); w.City.Offered = true; w.City.Trust = i % 6; w = SaveGame.Read(SaveGame.Write(w)); var c = w.City; int steps = c.Steps;
            for (int t = 0; t < World.DayTicks; t++)
            {
                w.Step(); if (c.Steps > steps) c.SetSteps(steps); if (t % 2_900 != 0) continue;
                World With(int percent) { var q = SaveGame.Read(SaveGame.Write(w)); foreach (var s in q.Stores) s.Planned = s.Stored = s.Capacity / 100 * percent; q._gridDirty = true; q.Step(); return q; }
                var low = With(15); if (low.City.Offer is not { Fits: false, Calm: false } o || low.NightShortKw(low.City, o) > 0) continue;
                bool tight = low.StoresTooSmall(low.City, o); var full = With(100).City.Offer; if (tight) small++; else empty++;
                if (full is { Calm: var calm } && calm == tight && wrong++ == 0) first = $"Karte {i}, Tick {t}: zu klein {tight}, {o}, voll {full}";
            }
        }
        Check("Zu leer oder zu klein: Volle Speicher reichen genau dann, wenn es das Spiel sagt", small > 5 && empty > 5 && wrong <= (small + empty) / 20, $"{small} mal zu klein, {empty} mal nur zu leer, {wrong} mal falsch {first}");
    }

    /// <summary>In eine Stadt geht Strom nur hinein. Hängen die Speicher links an ihr und die Sonne rechts, lädt die Sonne sie nie.</summary>
    static void Apart(Checker Check)
    {
        World Sides(bool right, int mines, int batteries, int sand, int tiles, int goal)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, goal)); DealYards.Row(w, 20, mines);
            for (int i = 0; i < batteries; i++) Put<Battery>(w, EntityKind.Battery, 104 + 4 * i, 21);
            for (int i = 0; i < sand; i++) Put<SandStore>(w, EntityKind.SandStore, 60 + 5 * i, 21);
            for (int i = 0; i < tiles; i++) DealYards.Solar(w, 4 + 9 * i, 100); Wire(w, 4, 104, 160, 104);
            if (right) { Wire(w, 160, 20, 160, 103); Wire(w, 157, 20, 159, 20); } else Wire(w, 147, 21, 147, 103);
            foreach (var s in w.Stores) s.Planned = s.Stored = s.Capacity * 9 / 10; w.Cities[0].SetSteps(3); return w;
        }
        var apart = new List<(string, Func<World>)>(); var joined = new List<(string, Func<World>)>();
        foreach (var (mines, batteries, sand, tiles) in new[] { (3, 6, 0, 8), (3, 4, 2, 10), (5, 0, 3, 10) }) foreach (int goal in new[] { 75_000, 150_000, 200_000 })
        {
            string name = $"{mines} Minen, {batteries} Batterien, {sand} Sandspeicher, {tiles} Solarflächen, Stadt {goal} kW";
            apart.Add((name, () => Sides(true, mines, batteries, sand, tiles, goal))); joined.Add((name, () => Sides(false, mines, batteries, sand, tiles, goal)));
        }
        var (signed, failed, first) = DealYards.Count(apart, settle: 3_000, days: 4); var (good, bad, odd) = DealYards.Count(joined, settle: 3_000, days: 4);
        Check("Speicher auf der einen und Sonne auf der anderen Seite der Stadt: Dort zählt nur, was wirklich geladen wird", failed == 0 && good > 6 && bad == 0, $"{apart.Count} Netze, {signed} unterschrieben, {failed} ausgefallen {first}, am selben Kabel {good}, davon {bad} ausgefallen {odd}");
    }

    // ---- Reserve für Verträge ----

    /// <summary>Die Stadt wächst nach dem Unterschreiben weiter und zehrt an denselben Speichern. Werden sie knapp, bleibt der Rest dem Vertrag.</summary>
    static void Reserve(Checker Check)
    {
        (int Turbines, int Sand, int Batteries, int Mines, int Deal)[] nets = [(31, 4, 2, 4, 25), (30, 2, 0, 3, 15), (24, 2, 2, 6, 25), (23, 0, 1, 4, 20), (28, 1, 1, 7, 40), (25, 3, 2, 4, 25), (27, 4, 1, 6, 30), (29, 2, 2, 6, 40)];
        int signed = 0, lost = 0, over = 0, late = 0, kept = 0, turns = 0, other = 0, same = 0; string where = ""; var gate = new object();
        Parallel.For(0, nets.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var s = nets[n]; var w = Full(new Site(n + 1, 0, s.Sand, s.Batteries, s.Turbines, 1, s.Mines, "", 2, s.Deal * 5_000)); var c = w.City; c.Offered = true;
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

        {   // Die Sonne füllt die Speicher jeden Tag, und sie reichen für die ganze Nacht. Dann hält auch kein Vertrag etwas zurück, und die Stadt bleibt hell. Hielten sie immer die Hälfte, wären es 38.000 Ticks
            int nights = 0, dark = 0, deep = 0, held = 0; string first = "";
            Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 3 }, n =>
            {
                var w = Full(new Site(n + 1, 16 + n, n % 3 * 2, 6 - n % 3, 0, n % 2, 4, "", 2, 50_000)); var c = w.City; c.Offered = true; int at = -1, off = 0, less = 0, keep = 0; double least = 1;
                for (int i = 0; i < 6 * World.DayTicks; i++)
                {
                    w.Step(); if (at < 0 && i > 200 && c.Offer is { Fits: true } && w.TrySign(0)) at = i;
                    if (c.Contract is not { } v || i < 2 * World.DayTicks) continue;
                    if (v.SuppliedKw < v.Kw) off++; if (!c.Lit && !c.ShortAtEvening) less++; least = Math.Min(least, w.Stores.Min(b => b.Level)); if (w.Stores.Any(b => b.Keep > 0)) keep++;
                }
                lock (first) { if (at < 0) return; nights++; dark += off + less; if (least < 0.45) deep++; held += keep; if (off + less > 0) first += $" Netz {n}: {off} Vertrag, {less} Stadt, Stadt {c.DayKw}"; }
            });
            Check("Mit genug Sonne leuchtet die Stadt auch mit Vertrag die ganze Nacht, obwohl die Speicher unter die Hälfte fallen", nights >= 4 && dark < 1_000 && deep >= 2 && held > 0, $"{nights} unterschrieben, {deep} davon unter 45 %, {dark} Ticks dunkel{first}");
        }
        {   // Die Kohle trägt den Vertrag allein
            var w = Full(new Site(3, 0, 1, 2, 12, 1, 8, "", 2, 25_000)); var c = w.City; c.Offered = true; int at = -1, keep = 0;
            for (int i = 0; i < 3 * World.DayTicks; i++) { w.Step(); if (at < 0 && i > 200 && c.Offer is { Fits: true } && w.TrySign(0)) at = i; if (w.Stores.Any(b => b.Keep > 0)) keep++; }
            Check("Trägt die Kohle den Vertrag allein, geben die Speicher der Stadt alles", at >= 0 && keep == 0, $"unterschrieben bei {at}, {keep} Ticks mit Reserve, Vertrag {c.Contract?.Kw}");
        }

        static World Full(Site s) { var w = Build(s); foreach (var b in w.Stores) b.Planned = b.Stored = b.Capacity * 9 / 10; return SaveGame.Read(SaveGame.Write(w)); }
    }

    /// <summary>Wenige Batterien, die eine Flaute gerade so schaffen. Kommen zwei kurz hintereinander, sind sie bei der zweiten noch nicht wieder voll.</summary>
    static void Few(Checker Check)
    {
        var cases = new List<(string, Func<World>)>();
        foreach (var (turbines, batteries, mines, town, deal) in new[] { (30, 2, 6, 21, 30), (26, 4, 3, 1, 35), (28, 2, 6, 6, 40), (24, 2, 4, 8, 20), (28, 3, 5, 6, 25), (28, 4, 4, 3, 25), (29, 2, 3, 19, 20) }) for (int seed = 1; seed <= 3; seed++)
        {
            int n = seed; cases.Add(($"{turbines} Windräder, {batteries} Batterien, {mines} Minen, Stadt {town} MW, Vertrag {deal} MW, Karte {n}", () =>
            {
                var w = Build(new Site(n, 0, 0, batteries, turbines, 1, mines, "", 1, deal * 5_000)); w.City.SetSteps(Math.Max(1, w.City.MaxSteps * town / (deal * 5))); foreach (var s in w.Stores) s.Planned = s.Stored = s.Capacity * 9 / 10; return w;
            }));
        }
        var (signed, failed, first) = DealYards.Count(cases, settle: 300, days: 10);
        Check("Verträge an zwei bis vier Batterien halten fast immer auch zwei Flauten kurz hintereinander", signed > 5 && failed <= signed / 10, $"{cases.Count} Netze, {signed} unterschrieben, {failed} ausgefallen {first}");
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
            all.AddRange([new(seed, 16, 3, 0, 0, 0, 0, type, 6), new(seed, 16, 3, 0, 10, 0, 0, type, 6), new(seed, 22, 5, 0, 15, 0, 0, type, 6), new(seed, 16, 0, 9, 10, 0, 0, type, 6)]);
        {
            int bad = 0, most = 0, small = 0; string where = "";
            Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, s =>
            {
                var (dark, w) = Days(s, 6); int start = Build(s).City.DayKw, worst = dark.Max();
                lock (all) { if (w.City.DayKw < start * 3 / 2) small++; if (worst > 20) { bad++; if (worst > most) (most, where) = (worst, $"{s}: dunkel {string.Join(", ", dark)}, {w.City.DayKw} kW, Speicher {w.Stores.Sum(b => b.MaxKw)} kW"); } }
            });
            Check("Sonne und Wind: Städte wachsen nur so weit, wie die Speicher auch eine Flaute in der Nacht überbrücken",
                bad == 0 && small == 0, $"{all.Count} Netze, in {bad} wird es dunkel, höchstens {most} Ticks am Tag, {small} kaum gewachsen {where}");
        }

        {   // Wind zählt auch ohne Reserve für die Flaute mit, so ist die Regel. Wer dann Speicher dazustellt, darf damit nichts verlieren
            var sites = new List<Site>(); foreach (var (tiles, turbines, plants) in new[] { (0, 40, 0), (0, 16, 0), (0, 20, 1), (6, 20, 1), (12, 30, 0), (3, 20, 2) }) foreach (string type in new[] { "", "wohnstadt" }) sites.Add(new(1, tiles, 0, 0, turbines, plants, 6, type, 2));
            var bad = new List<string>(); int more = 0;
            Parallel.ForEach(sites, new ParallelOptions { MaxDegreeOfParallelism = 4 }, s =>
            {
                var sizes = new List<int>(); var darks = new List<int>();
                for (int n = 0; n <= 4; n++)
                {
                    var w = Build(s); for (int i = 0; i < World.DayTicks / 4; i++) w.Step(); // erst wächst sie ohne, dann kommen Speicher dazu
                    for (int i = 0; i < n; i++) if (i % 2 == 0) Put<Battery>(w, EntityKind.Battery, i % 4 == 0 ? 71 : 67, 90); else Put<SandStore>(w, EntityKind.SandStore, i % 4 == 1 ? 71 : 67, 58);
                    int dark = 0; for (int i = 0; i < 3 * World.DayTicks; i++) { w.Step(); if (!w.City.Lit && !w.City.ShortAtEvening) dark++; }
                    sizes.Add(w.City.DayKw); darks.Add(dark);
                }
                lock (sites) { if (sizes[^1] > sizes[0]) more++; for (int i = 1; i < sizes.Count; i++) if (sizes[i] < sizes[i - 1] * 97 / 100) { bad.Add($"{s}: mit 0 bis 4 Speichern {string.Join("/", sizes)} kW, dunkel {string.Join("/", darks)}"); break; } }
            });
            Check("Ein Speicher mehr hält keine Stadt auf", bad.Count == 0, $"{sites.Count} Netze, in {more} wird sie mit vier Speichern größer {string.Join("; ", bad)}");
        }

        {   // Zufällige Netze zu zufälliger Zeit mit zufällig vollen Speichern: Vom Wachsen allein darf es nicht dunkler werden
            var r = new Random(11); string[] types = ["", "wohnstadt", "rechenstadt", "kurort"]; int worse = 0, grown = 0; long most = 0; string where = "";
            var sites = Enumerable.Range(1, cases).Select(i => (Site: new Site(i, r.Next(6, 26), r.Next(0, 6), r.Next(1, 6), r.Next(4, 24), 0, 0, types[r.Next(types.Length)], r.Next(2, 12)), At: r.Next(0, World.DayTicks) / 20 * 20, Level: r.Next(20, 101))).ToList();
            sites = [.. sites.Where(s => (s.Site.Sand + s.Site.Batteries) * 10_000 >= s.Site.Turbines * WindRules.TurbineKw * WindRules.CountPercent / 100)]; // sonst wächst sie mit dem gezählten Wind auch ohne Reserve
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
