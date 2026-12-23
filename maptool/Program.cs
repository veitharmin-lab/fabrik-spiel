using System.Diagnostics;
using Fabrik.Sim;

// Aufrufe:
//   dotnet run -c Release -- bild <ordner> <seed> [<seed> ...]   Übersichtsbild je Seed
//   dotnet run -c Release -- pruefen <anzahl> [erster seed]      viele Seeds prüfen
//   dotnet run -c Release -- selbsttest                          prüft die Prüfung
// Optional überall: --biom=wueste --staedte=3 --groesse=320x256 (ohne --biom teilt der Seed das Biom zu)

var settings = new MapSettings();
Biome? biome = null;
foreach (string a in args.Where(a => a.StartsWith("--")))
{
    string[] p = a[2..].Split('=');
    if (p[0] == "biom") { biome = Biomes.Find(p[1]); if (biome == null) { Console.WriteLine("Biome: " + string.Join(", ", Biomes.All.Select(b => b.Id))); return 2; } }
    else if (p[0] == "staedte") settings = settings with { Cities = int.Parse(p[1]) };
    else if (p[0] == "groesse") { var g = p[1].Split('x').Select(int.Parse).ToArray(); settings = settings with { Width = g[0], Height = g[1] }; }
    else { Console.WriteLine($"Unbekannt: {a}"); return 2; }
}
args = args.Where(a => !a.StartsWith("--")).ToArray();

switch (args.FirstOrDefault())
{
    case "bild":
        Directory.CreateDirectory(args[1]);
        foreach (string text in args[2..])
        {
            var m = MapGenerator.Generate(MapGenerator.SeedFromText(text), biome, settings);
            string file = Path.Combine(args[1], $"karte-{m.Biome.Id}-{m.Seed}.png");
            MapImage.Save(m, file, CityLayouts.BuildAll(m, CityPlans.Roll(m.Seed, m.Cities.Count)));
            Console.WriteLine($"{file};{m.Seed};{m.Biome.Id};{string.Join(' ', m.Cities.Select(c => $"{c.X},{c.Y},{c.Size}"))};{m.Start.X},{m.Start.Y};" +
                string.Join(' ', m.Coal.Select(c => $"{c.Size}:{c.X},{c.Y},{c.Radius}")) + ";" +
                string.Join('|', CityPlans.Roll(m.Seed, m.Cities.Count).Select(p => $"{p.Type.Name}#{p.Type.Wish}#{p.StartKw / 1000}#{p.GoalKw / 1000}#{p.MinutesToGoal}#{p.DollarsPerMwh}#{p.CoalGramsPerSecondAtGoal}#{p.Type.CleanAirRadius}")));
        }
        return 0;
    case "grundriss": // grundriss <ordner> <seed> <stadt 1-4> <typ>: eine Stadt als JSON, mit Gelände drumherum
    {
        Directory.CreateDirectory(args[1]);
        var m = MapGenerator.Generate(MapGenerator.SeedFromText(args[2]), biome, settings);
        int city = int.Parse(args[3]) - 1;
        MapImage.Save(m, Path.Combine(args[1], $"karte-{m.Biome.Id}-{m.Seed}.png"), []);
        File.WriteAllText(Path.Combine(args[1], $"{args[4]}-{m.Biome.Id}-{m.Seed}-{city + 1}.json"), LayoutJson.Write(m, CityLayouts.Build(m, city, args[4], [])));
        return 0;
    }
    case "staedte": // staedte <anzahl> [erster seed]: jeden Typ an jedem Platz versuchen
        return CheckLayouts(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 1);
    case "pruefen":
        return Check(int.Parse(args[1]), args.Length > 2 ? int.Parse(args[2]) : 1);
    case "selbsttest":
        return SelfTest();
    default:
        Console.WriteLine("bild <ordner> <seed> ... | pruefen <anzahl> [erster] | selbsttest");
        return 2;
}

int Check(int count, int first)
{
    var watch = Stopwatch.StartNew();
    var rows = new (MapData? Map, MapCheck.Stats? Stats, string? Error, List<string> Rejected)[count];
    Parallel.For(0, count, i =>
    {
        int seed = first + i;
        var rejected = new List<string>();
        try
        {
            var m = MapGenerator.Generate(seed, biome, settings);
            for (int a = 0; a < m.Attempt; a++)
                rejected.AddRange(MapGenerator.TryOnce(seed, a, m.Biome, settings) is { } r ? MapCheck.Problems(r, settings).Distinct() : ["Verteilen ging nicht auf"]);
            var problems = MapCheck.Problems(m, settings, out var stats);
            string? error = problems.Count > 0 ? string.Join(", ", problems) : null;
            if (i % 10 == 0 && MapGenerator.Generate(seed, biome, settings).Fingerprint() != m.Fingerprint()) error = "zweimal erzeugt, zwei verschiedene Karten";
            rows[i] = (m, stats, error, rejected);
        }
        catch (Exception e) { rows[i] = (null, null, e.Message, rejected); }
    });
    var good = rows.Where(r => r.Map != null).ToList();
    Console.WriteLine($"{count} Seeds ab {first}, {watch.Elapsed.TotalSeconds:0} s");
    Console.WriteLine($"Durchgefallen: {rows.Count(r => r.Error != null)}");
    foreach (var r in rows.Where(r => r.Error != null).Take(10)) Console.WriteLine("  " + r.Error);
    Console.WriteLine($"Verschiedene Karten: {good.Select(r => r.Map!.Fingerprint()).Distinct().Count()}");
    Console.WriteLine($"Beim ersten Wurf gut: {good.Count(r => r.Map!.Attempt == 0)}, meiste Würfe: {good.Max(r => r.Map!.Attempt) + 1}");
    foreach (var g in good.SelectMany(r => r.Rejected).GroupBy(x => x).OrderByDescending(g => g.Count())) Console.WriteLine($"  aussortiert: {g.Count(),5} x {g.Key}");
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
    Row("Minenplätze ganze Karte", s => s.Mines, "0"); Row("Nächste Stadt", s => s.NearestCity, "0"); Row("Fernste Stadt", s => s.FarthestCity, "0"); Row("Umweg zwischen Städten", s => s.CityDetour, "0.00");
    return rows.Any(r => r.Error != null) ? 1 : 0;
}

// Baut auf jeder Karte jeden Stadttyp auf jeden Platz, dazu einmal alle vier echten Städte zusammen
int CheckLayouts(int count, int first)
{
    var watch = Stopwatch.StartNew();
    var errors = new System.Collections.Concurrent.ConcurrentBag<string>();
    var shapes = new System.Collections.Concurrent.ConcurrentBag<(string Type, int W, int H, int Lots, string Print)>();
    Parallel.For(first, first + count, seed =>
    {
        MapData m;
        try { m = MapGenerator.Generate(seed, biome, settings); } catch (Exception e) { errors.Add(e.Message); return; }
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
        });
    });
    Console.WriteLine($"{count} Karten, {shapes.Count} einzelne Städte, {watch.Elapsed.TotalSeconds:0} s, Fehler: {errors.Count}");
    foreach (string e in errors.Take(15)) Console.WriteLine("  " + e);
    foreach (var g in shapes.GroupBy(s => s.Type)) Console.WriteLine($"  {g.Key,-15} {g.Count(),4} gebaut, {g.Select(s => s.Print).Distinct().Count(),4} verschieden, lange Seite {g.Average(s => Math.Max(s.W, s.H)):0}, kurze {g.Average(s => Math.Min(s.W, s.H)):0}, Gebäude {g.Min(s => s.Lots)} bis {g.Max(s => s.Lots)}");
    return errors.IsEmpty ? 0 : 1;
}

// Macht gute Karten absichtlich kaputt. Die Prüfung muss jeden Schaden melden.
int SelfTest()
{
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

    // Stadtwerte: für viele Seeds in den Grenzen, jede Stadt größer als die davor, die ersten vier verschieden
    int wrong = 0;
    var seen = new HashSet<string>();
    for (int seed = 0; seed < 5000; seed++)
    {
        var plans = CityPlans.Roll(seed, 8);
        seen.Add(string.Join(',', plans.Take(4).Select(p => $"{p.Type.Id}{p.GoalKw}")));
        bool fine = plans[0] == CityPlans.Of(12345, 1) && plans.Take(5).Select(p => p.Type.Id).Distinct().Count() == 5
            && plans.Zip(plans.Skip(1)).All(p => p.First.GoalKw < p.Second.GoalKw) && plans.All(p => p.StartKw > 0 && p.StartKw < p.GoalKw && p.DollarsPerMwh > 0)
            && plans.Take(4).SequenceEqual(CityPlans.Roll(seed, 4));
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
