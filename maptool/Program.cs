using System.Diagnostics;
using Fabrik.Sim;

// Aufrufe:
//   dotnet run -c Release -- bild <ordner> <seed> [<seed> ...]   Übersichtsbild je Seed
//   dotnet run -c Release -- pruefen <anzahl> [erster seed]      viele Seeds prüfen
//   dotnet run -c Release -- selbsttest                          prüft die Prüfung
// Optional überall: --biom=wueste --schwierigkeit=leicht|mittel|schwer, feste Werte: --staedte=3 --groesse=320x256 (ohne --biom teilt der Seed das Biom zu)

// Ohne Angabe eine ganze Region: Zahl der Städte und Größe kommen aus Seed und Schwierigkeit
MapSettings? fixedSettings = null;
var difficulty = Difficulty.Normal;
MapSettings For(int seed) => fixedSettings ?? MapSettings.Region(seed, difficulty);
Biome? biome = null;
foreach (string a in args.Where(a => a.StartsWith("--")))
{
    string[] p = a[2..].Split('=');
    if (p[0] == "biom") { biome = Biomes.Find(p[1]); if (biome == null) { Console.WriteLine("Biome: " + string.Join(", ", Biomes.All.Select(b => b.Id))); return 2; } }
    else if (p[0] == "staedte") fixedSettings = (fixedSettings ?? new()) with { Cities = int.Parse(p[1]) };
    else if (p[0] == "groesse") { var g = p[1].Split('x').Select(int.Parse).ToArray(); fixedSettings = (fixedSettings ?? new()) with { Width = g[0], Height = g[1] }; }
    else if (p[0] == "schwierigkeit") difficulty = p[1] switch { "leicht" => Difficulty.Easy, "schwer" => Difficulty.Hard, _ => Difficulty.Normal };
    else { Console.WriteLine($"Unbekannt: {a}"); return 2; }
}
args = args.Where(a => !a.StartsWith("--")).ToArray();

switch (args.FirstOrDefault())
{
    case "bild":
        Directory.CreateDirectory(args[1]);
        foreach (string text in args[2..])
        {
            var m = MapGenerator.Generate(MapGenerator.SeedFromText(text), biome, For(MapGenerator.SeedFromText(text)));
            string file = Path.Combine(args[1], $"karte-{m.Biome.Id}-{m.Seed}.png");
            var cities = CityLayouts.BuildAll(m, CityPlans.Roll(m.Seed, m.Cities.Count));
            CityLayouts.TidyRoads(m, cities);
            MapImage.Save(m, file, cities);
            Console.WriteLine($"{file};{m.Seed};{m.Biome.Id};{string.Join(' ', m.Cities.Select(c => $"{c.X},{c.Y},{c.Size}"))};{m.Start.X},{m.Start.Y};" +
                string.Join(' ', m.Coal.Select(c => $"{c.Size}:{c.X},{c.Y},{c.Radius}")) + ";" +
                string.Join('|', CityPlans.Roll(m.Seed, m.Cities.Count).Select(p => $"{p.Type.Name}#{p.Type.Wish}#{p.StartKw / 1000}#{p.GoalKw / 1000}#{p.MinutesToGoal}#{p.DollarsPerMwh}#{p.CoalGramsPerSecondAtGoal}#{p.Type.CleanAirRadius}")));
        }
        return 0;
    case "grundriss": // grundriss <ordner> <seed> <stadt 1-4> <typ>: eine Stadt als JSON, mit Gelände drumherum
    {
        Directory.CreateDirectory(args[1]);
        var m = MapGenerator.Generate(MapGenerator.SeedFromText(args[2]), biome, For(MapGenerator.SeedFromText(args[2])));
        int city = int.Parse(args[3]) - 1;
        var layout = CityLayouts.Build(m, city, args[4], []);
        CityLayouts.TidyRoads(m, [layout]);
        MapImage.Save(m, Path.Combine(args[1], $"karte-{m.Biome.Id}-{m.Seed}.png"), []);
        File.WriteAllText(Path.Combine(args[1], $"{args[4]}-{m.Biome.Id}-{m.Seed}-{city + 1}.json"), LayoutJson.Write(m, layout));
        return 0;
    }
    case "staedte": // staedte <anzahl> [erster seed]: jeden Typ an jedem Platz versuchen
        return CheckLayouts(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 1);
    case "pruefen":
        return Check(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 1);
    case "tempo": // tempo <anzahl>: Dauer für eine Karte und ihre vier Städte auf einem Kern
        foreach (var b in Biomes.All)
        {
            MapGenerator.Generate(1, b, For(1));
            var times = Enumerable.Range(1, int.Parse(args[1])).Select(seed =>
            {
                var w = Stopwatch.StartNew(); var m = MapGenerator.Generate(seed, b, For(seed)); double map = w.Elapsed.TotalSeconds;
                CityLayouts.BuildAll(m, CityPlans.Roll(seed, m.Cities.Count)); return (Map: map, Cities: w.Elapsed.TotalSeconds - map);
            }).ToList();
            Console.WriteLine($"{b.Name}: Karte {times.Average(t => t.Map):0.00} s, längste {times.Max(t => t.Map):0.00} s, Städte {times.Average(t => t.Cities):0.00} s, längste {times.Max(t => t.Cities):0.00} s");
        }
        return 0;
    case "selbsttest":
        return SelfTest();
    default:
        Console.WriteLine("bild <ordner> <seed> ... | pruefen <anzahl> [erster] | staedte <anzahl> [erster] | tempo <anzahl> | selbsttest");
        return 2;
}

int Check(int count, int first)
{
    var watch = Stopwatch.StartNew();
    var rows = new (MapData? Map, MapCheck.Stats? Stats, string? Error)[count];
    Parallel.For(0, count, i =>
    {
        int seed = first + i;
        try
        {
            var m = MapGenerator.Generate(seed, biome, For(seed));
            var problems = MapCheck.Problems(m, For(m.Seed), out var stats);
            string? error = problems.Count > 0 ? $"Seed {seed}: {string.Join(", ", problems.Distinct())}" : null;
            if (i % 10 == 0 && MapGenerator.Generate(seed, biome, For(seed)).Fingerprint() != m.Fingerprint()) error = "zweimal erzeugt, zwei verschiedene Karten";
            rows[i] = (m, stats, error);
        }
        catch (Exception e) { rows[i] = (null, null, $"Seed {seed}: {e.Message}"); }
    });
    var good = rows.Where(r => r.Map != null).ToList();
    Console.WriteLine($"{count} Seeds ab {first}, {watch.Elapsed.TotalSeconds:0} s");
    Console.WriteLine($"Durchgefallen: {rows.Count(r => r.Error != null)}");
    foreach (var r in rows.Where(r => r.Error != null).Take(10)) Console.WriteLine("  " + r.Error);
    Console.WriteLine($"Verschiedene Karten: {good.Select(r => r.Map!.Fingerprint()).Distinct().Count()}");
    foreach (var g in good.GroupBy(r => r.Map!.Biome.Name)) Console.WriteLine($"  {g.Key}: {g.Count()}");
    void Row(string name, Func<MapCheck.Stats, double> f, string format)
    {
        var v = good.Select(r => f(r.Stats!)).Order().ToList();
        Console.WriteLine($"  {name,-28} {v[0].ToString(format),8} {v[v.Count / 2].ToString(format),8} {v[^1].ToString(format),8}");
    }
    Console.WriteLine("  Wert                         kleinster  mittlerer   größter");
    Row("Wasser", s => s.Water, "P1"); Row("Fels", s => s.Rock, "P1"); Row("Wald", s => s.Forest, "P1");
    Row("Bauplatz ganze Karte", s => s.Open, "P0"); Row("Bauplatz um die Stadt", s => s.FreeNearCity, "P0"); Row("Zu Fuß erreichbar", s => s.Reachable, "P1");
    Row("Startkohle Felder", s => s.StartCoal, "0"); Row("Minen auf Startkohle", s => s.StartMines, "0"); Row("Kabel Startkohle-Stadt", s => s.StartCable, "0");
    Row("Große Felder zusammen", s => s.LargeCoal, "0"); Row("Längste Brücke", s => s.LongestBridge, "0"); Row("Größter Umweg", s => s.WorstDetour, "0.00");
    Row("Städte", s => s.Cities, "0"); Row("Zweite Stadt", s => s.SecondCity, "0"); Row("Dritte Stadt", s => s.ThirdCity, "0");
    Row("Minenplätze ganze Karte", s => s.Mines, "0"); Row("Fernste Stadt", s => s.FarthestCity, "0"); Row("Umweg zwischen Städten", s => s.CityDetour, "0.00");
    return rows.Any(r => r.Error != null) ? 1 : 0;
}

// Baut auf jeder Karte jeden Stadttyp auf jeden Platz, dazu einmal alle vier echten Städte zusammen
int CheckLayouts(int count, int first)
{
    var watch = Stopwatch.StartNew();
    var errors = new System.Collections.Concurrent.ConcurrentBag<string>();
    int tidied = 0;
    var shapes = new System.Collections.Concurrent.ConcurrentBag<(string Type, int W, int H, int Lots, string Print)>();
    Parallel.For(first, first + count, seed =>
    {
        MapData m;
        try { m = MapGenerator.Generate(seed, biome, For(seed)); } catch (Exception e) { errors.Add(e.Message); return; }
        void Try(Action a) { try { a(); } catch (InvalidOperationException e) { errors.Add(e.Message); } }
        for (int city = 0; city < m.Cities.Count; city++)
            foreach (var type in city == 0 ? [CityTypes.Small] : CityTypes.Drawn)
                Try(() =>
                {
                    var l = CityLayouts.Build(m, city, type.Id, []);
                    string print = string.Join(' ', l.Lots.Select(b => $"{b.X},{b.Y},{b.Kind}"));
                    if (seed % 10 == 0 && string.Join(' ', CityLayouts.Build(m, city, type.Id, []).Lots.Select(b => $"{b.X},{b.Y},{b.Kind}")) != print) errors.Add("zweimal gebaut, zwei verschiedene Städte");
                    shapes.Add((type.Id, l.Width, l.Height, l.Lots.Count, print));
                });
        Try(() =>
        {
            ulong before = m.Fingerprint();
            var all = CityLayouts.BuildAll(m, CityPlans.Roll(seed, m.Cities.Count));
            for (int i = 0; i < all.Count; i++)
                foreach (string p in CityLayoutCheck.Problems(m, i, all[i], all.Where((_, k) => k != i).ToList())) errors.Add($"Seed {seed}, alle zusammen, Stadt {i + 1}: {p}");
            if (m.Fingerprint() != before) errors.Add("Grundriss hat die Karte verändert");
            CityLayouts.TidyRoads(m, all);
            if (m.Fingerprint() != before) Interlocked.Increment(ref tidied);
            foreach (string p in MapCheck.Problems(m, For(m.Seed))) errors.Add($"Seed {seed}, nach dem Aufräumen der Wege: {p}");
            foreach (var l in all) foreach (var a in l.Sockets.Where(a => a.Dir == Dir.North && l.Lots.Any(b => b.Y == a.Y + 1 && a.X >= b.X && a.X < b.X + b.W))) errors.Add($"Seed {seed}: Haus verdeckt Anschluss");
        });
    });
    Console.WriteLine($"{count} Karten, {shapes.Count} einzelne Städte, {watch.Elapsed.TotalSeconds:0} s, Fehler: {errors.Count}");
    Console.WriteLine($"Wegreste entfernt auf {tidied} Karten");
    foreach (string e in errors.Take(15)) Console.WriteLine("  " + e);
    foreach (var g in shapes.GroupBy(s => s.Type)) Console.WriteLine($"  {g.Key,-15} {g.Count(),4} gebaut, {g.Select(s => s.Print).Distinct().Count(),4} verschieden, lange Seite {g.Average(s => Math.Max(s.W, s.H)):0}, kurze {g.Average(s => Math.Min(s.W, s.H)):0}, Gebäude {g.Min(s => s.Lots)} bis {g.Max(s => s.Lots)}");
    return errors.IsEmpty ? 0 : 1;
}

// Macht gute Karten absichtlich kaputt. Die Prüfung muss jeden Schaden melden.
int SelfTest()
{
    var settings = new MapSettings();
    int failed = 0;
    void Expect(string what, string wanted, Action<MapData> harm)
    {
        var m = MapGenerator.Generate(5, Biomes.Meadow, settings);
        harm(m);
        bool ok = MapCheck.Problems(m, settings).Any(p => p.Contains(wanted));
        if (!ok) failed++;
        Console.WriteLine($"{(ok ? "ok    " : "FEHLER")} {what}");
    }
    void Fill(MapData m, int x, int y, int r, Terrain t, Terrain? only = null)
    {
        for (int cy = y - r; cy <= y + r; cy++) for (int cx = x - r; cx <= x + r; cx++)
            if (m.InBounds(cx, cy) && (only == null || m[cx, cy] == only)) m[cx, cy] = t;
    }
    Expect("Fels neben der Stadt", "Stadt nicht frei", m => m[m.Cities[0].X - 2, m.Cities[0].Y + 3] = Terrain.Rock);
    Expect("Wasser auf dem Startplatz", "Startplatz", m => m[m.Start.X, m.Start.Y] = Terrain.Water);
    Expect("Startkohle fehlt", "Startkohle zu klein", m => Fill(m, m.Coal[0].X, m.Coal[0].Y, 9, Terrain.Meadow, Terrain.Coal));
    Expect("Großes Feld vom Wasser umschlossen", "nicht an", m =>
    {
        var f = m.Coal.First(c => c.Size == CoalSize.Large); int r = f.Radius * 2;
        for (int i = -r; i <= r; i++) foreach (var (x, y) in new[] { (f.X + i, f.Y - r), (f.X + i, f.Y + r), (f.X - r, f.Y + i), (f.X + r, f.Y + i) })
            if (m.InBounds(x, y)) m[x, y] = Terrain.Water;
    });
    Expect("Alle Brücken weg", "nicht erreichbar", m => { for (int i = 0; i < m.Cells.Length; i++) if (m.Cells[i] == Terrain.Bridge) m.Cells[i] = Terrain.Water; });
    Expect("Alles bewaldet", "Bauplatz", m => { for (int i = 0; i < m.Cells.Length; i++) if (m.Cells[i] == Terrain.Meadow) m.Cells[i] = Terrain.Forest; });

    // Ein neues Biom besteht nur aus Werten. Dieses hier gibt es im Spiel nicht, es zeigt, dass der Generator es ohne Änderung kann.
    var lakes = new Biome("test-seen", "Seenland", "Nur für diesen Test")
    {
        Lakes = (6, 8), LakeRadius = (10, 18), Ridges = (2, 4), Forest = 0.2,
        StartCoal = new(1, (10, 14), (4, 5)), MediumCoal = new(3, (24, 50), (5, 7)), LargeCoal = new(4, (52, 999), (9, 12)),
        WaterShare = (0.03, 0.2),
    };
    for (int seed = 1; seed <= 10; seed++)
        try { MapGenerator.Generate(seed, lakes, settings); }
        catch (Exception e) { failed++; Console.WriteLine("FEHLER Zusätzliches Biom: " + e.Message); }
    if (failed == 0) Console.WriteLine("ok     Zusätzliches Biom ohne Änderung am Generator, 10 Seeds");

    // Extreme Biome: Hier findet der Zufall oft keinen Platz, dann müssen die festen Regeln greifen. Nur das Aussehen darf abweichen.
    foreach (var hard in new[]
    {
        lakes with { Name = "Fast nur Wasser", Lakes = (40, 45), LakeRadius = (14, 24), RiverChance = 1 },
        Biomes.Mountains with { Name = "Fast nur Fels", Mountains = 0.6, Lakes = (5, 8), RiverChance = 1 },
        Biomes.Desert with { Name = "Kohle dicht an dicht", MediumCoal = new(14, (20, 40), (5, 7)), MediumCoalAtNextCities = 10 },
        Biomes.Meadow with { Name = "Fast nur Wald", Forest = 0.75 },
    })
    {
        int broken = 0;
        Parallel.For(1, 25, seed =>
        {
            string text;
            try { text = string.Join(", ", MapCheck.Problems(MapGenerator.Generate(seed, hard, settings), settings).Distinct().Where(p => !p.EndsWith("unpassend") && p != "Brücke zu lang")); }
            catch (Exception e) { text = e.Message; }
            if (text != "") { Interlocked.Increment(ref broken); Console.WriteLine($"         Seed {seed}: {text}"); }
        });
        if (broken > 0) failed++;
        Console.WriteLine($"{(broken == 0 ? "ok    " : "FEHLER")} {hard.Name}: 24 Seeds spielbar");
    }

    // Notlösung der Stadtformen, sie kommt sonst nie vor
    int unplain = 0;
    foreach (var land in Biomes.All)
        for (int seed = 1; seed <= 4; seed++)
        {
            var m = MapGenerator.Generate(seed, land, settings);
            for (int city = 0; city < m.Cities.Count; city++)
                foreach (string p in CityLayoutCheck.Problems(m, city, CityLayouts.Plain(m.Cities[city], "wohnstadt", 1), [])) { unplain++; Console.WriteLine($"         {land.Id} {seed}, Stadt {city + 1}: {p}"); }
        }
    if (unplain > 0) failed++;
    Console.WriteLine($"{(unplain == 0 ? "ok    " : "FEHLER")} Schlichte Notlösung passt auf jeden Platz");

    // Städte je Region
    foreach (var d in Enum.GetValues<Difficulty>())
    {
        var counts = Enumerable.Range(0, 10000).Select(seed => MapSettings.Region(seed, d).Cities).ToList();
        bool fine = counts.Min() == 8 && counts.Max() == 12; if (!fine) failed++;
        Console.WriteLine($"{(fine ? "ok    " : "FEHLER")} {d}: " + string.Join(", ", counts.GroupBy(c => c).OrderBy(g => g.Key).Select(g => $"{g.Key} Städte {g.Count() / 100.0:0} %")) + $", im Mittel {counts.Average():0.0}");
    }

    // Stadtwerte: für viele Seeds in den Grenzen, jede Stadt größer als die davor, die ersten vier verschieden
    int wrong = 0;
    var seen = new HashSet<string>();
    for (int seed = 0; seed < 5000; seed++)
    {
        var plans = CityPlans.Roll(seed, 12);
        seen.Add(string.Join(',', plans.Take(4).Select(p => $"{p.Type.Id}{p.GoalKw}")));
        bool fine = plans[0] == CityPlans.Of(12345, 1) && plans.Take(5).Select(p => p.Type.Id).Distinct().Count() == 5
            && plans.Zip(plans.Skip(1)).All(p => p.First.GoalKw < p.Second.GoalKw) && plans.All(p => p.StartKw > 0 && p.StartKw < p.GoalKw && p.DollarsPerMwh > 0)
            && plans.Zip(plans.Skip(1)).All(p => p.First.Type != p.Second.Type) && plans.Take(4).SequenceEqual(CityPlans.Roll(seed, 4));
        for (int i = 0; i < 4; i++)
        {
            var (goal, minutes) = (CityPlans.Stages[i].GoalMw, CityPlans.Stages[i].Minutes);
            fine &= plans[i].GoalKw / 1000 >= goal.Min && plans[i].GoalKw / 1000 <= goal.Max && plans[i].MinutesToGoal >= minutes.Min && plans[i].MinutesToGoal <= minutes.Max;
        }
        if (!fine) wrong++;
    }
    if (wrong > 0) failed++;
    Console.WriteLine($"{(wrong == 0 ? "ok    " : "FEHLER")} Stadtwerte bei 5000 Seeds in den Grenzen, {seen.Count} verschiedene Zusammenstellungen");
    return failed == 0 ? 0 : 1;
}
