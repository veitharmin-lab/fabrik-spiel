using System.Reflection;
using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>
/// Teil "ebenenfunde", läuft auch in "logic": Fehler auf Land, Kontinent und Planet, die es schon einmal gab. Jede Prüfung schlägt auf dem Stand davor fehl.
/// </summary>
static class RealmFixTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Kinds, Deposits, Branches, Evenings, Nights, Repairs);

    // ---- Werkzeug ----

    static readonly Climate[] Homes = [Climate.Meadow, Climate.Desert, Climate.Mountains]; // mehr Landschaften gibt es für eine Heimat nicht
    /// <summary>Welche Arten fehlen neben der Heimat? Sie selbst liefert keine Proben.</summary>
    static List<PlaceType> Lacking(IEnumerable<PlaceType> places) => [.. PlaceTypes.All.Except(places.Skip(1))];
    static void Go(World w, int seconds) { for (int t = 0; t < seconds * World.TicksPerSecond; t++) w.Step(); }

    /// <summary>
    /// Alle Orte des Planeten bekommen Strom, und zwar nur von dir. So wird mit Punkten im Überfluss vier Stunden lang geforscht. Übrig bleibt, was nie geht.
    /// </summary>
    static List<RealmTech> Unreachable(World w)
    {
        var (r, b) = (w.Realm.Research, w.Realm[Layer.Planet]!);
        r.Give(Layer.Planet, 1_000_000, 0);
        var left = RealmTree.In(Layer.Planet).Select(t => t.Tech).ToList();
        for (int s = 0; s < 4 * 3600 && left.Count > 0; s++)
        {
            foreach (var p in b.Places.Skip(1)) (p.Connected, p.SuppliedMw, p.BoughtMw, p.RivalPermille) = (true, p.DemandMw, 0, 0);
            r.Step(b); left.RemoveAll(t => r.Knows(t) || r.Research(Layer.Planet, (int)t));
        }
        return left;
    }
    static World WithPlanet(int seed)
    {
        var w = new World(16, 16, seed) { Money = 1_000_000_000_000 };
        w.Realm.RegionDone = true; w.Realm.FactoryMw = 3_000;
        foreach (var l in Layers.All) w.Realm.Start(l.Layer);
        return w;
    }

    /// <summary>Einer der eingebauten Spielstände.</summary>
    static string Stand(string name) { using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".json")!; return new StreamReader(stream).ReadToEnd(); }

    // ---- Jede Ortsart kommt vor ----

    static void Kinds(Checker Check)
    {
        var without = new SortedDictionary<string, int>(); var gate = new object(); int maps = 0, first = int.MaxValue;
        Parallel.For(0, 120 * Homes.Length, n =>
        {
            foreach (var l in Layers.All)
            {
                int seed = n / Homes.Length + 1; if (l.Layer != Layer.Planet && seed > 20) continue;
                var home = Homes[n % Homes.Length]; var lacks = Lacking(BoardGenerator.Generate(seed, l.Layer, home, 9_000 * l.Scale).Places.Select(p => p.Type));
                lock (gate) { maps++; foreach (var t in lacks) { string x = $"{l.Name} ohne {t.Name}"; without[x] = without.GetValueOrDefault(x) + 1; first = Math.Min(first, seed); } }
            }
        });
        Check("Neben der Heimat gibt es auf jeder Karte alle vier Ortsarten", without.Count == 0, $"{maps} Karten{(without.Count == 0 ? "" : $": {string.Join(", ", without.Select(x => $"{x.Value} mal {x.Key}"))}, zuerst Karte {first}")}");

        // Die Planeten der ersten zehn Karten, Anfangsbuchstabe der Art und Preis. Alle, denen nichts fehlte, sind wie vor der Korrektur, bei 1, 9 und 10 ist nur der letzte Ort anders
        string[] planets = ["I415 F455 R435 I390 F445 W375", "W360 R410 W380 F485 I395 F440", "I375 F465 W390 R420 W385 R440", "F460 I405 W390 F465 W385 R440", "F445 I395 I380 W390 R440 W355",
            "I395 F470 R440 W370 F485 W380", "F450 R445 I390 F475 W385 I415", "F455 I395 F465 W355 W375 R410", "F455 W390 I410 F470 I380 R445", "F460 I390 I385 R420 R435 W370"];
        var apart = new List<string>();
        for (int seed = 1; seed <= planets.Length; seed++)
        {
            string now = string.Join(" ", BoardGenerator.Generate(seed, Layer.Planet, Climate.Meadow, 800_000).Places.Skip(1).Select(p => $"{char.ToUpperInvariant(p.Type.Id[0])}{p.Price}"));
            if (now != planets[seed - 1]) apart.Add($"Karte {seed}: {now} statt {planets[seed - 1]}");
        }
        Check("Die ersten zehn Planeten sind wie immer, und wo eine Art fehlte, ist nur der letzte Ort anders", apart.Count == 0, string.Join("; ", apart));
    }

    // ---- Öl und Gas liegen getrennt ----

    static void Deposits(Checker Check)
    {
        var wrong = new SortedDictionary<string, int>(); var gate = new object(); string first = ""; int maps = 0, oils = 0;
        var homes = Enum.GetValues<Climate>();
        Parallel.For(0, 300 * homes.Length, n =>
        {
            int seed = n / homes.Length + 1; var home = homes[n % homes.Length];
            foreach (var l in new[] { Layers.Country, Layers.Continent })
            {
                if (l.Layer == Layer.Country && seed > 20) continue; // dort gibt es kein Öl
                var m = BoardGenerator.Generate(seed, l.Layer, home, 9_000 * l.Scale);
                int[] Cells(Deposit kind) => [.. m.Fields.Where(f => f.Kind == kind).SelectMany(f => f.Cells)];
                int[] gas = Cells(Deposit.Gas), oil = Cells(Deposit.Oil); var bad = new List<string>();
                if (m.Fields.SelectMany(f => f.Cells).GroupBy(c => c).Any(g => g.Count() > 1)) bad.Add("eine Zelle mit zwei Vorkommen");
                int gap = oil.SelectMany(o => gas.Select(g => Math.Max(Math.Abs(m.X(o) - m.X(g)), Math.Abs(m.Y(o) - m.Y(g))) - 1)).DefaultIfEmpty(9).Min();
                if (gap < 2) bad.Add($"{gap} freie Zellen zwischen Öl und Gas");
                if (l.Layer == Layer.Continent && (m.Fields.Count(f => f.Kind == Deposit.Oil) != 4 || m.Fields.Any(f => f.Kind == Deposit.Oil && f.Cells.Length < 3))) bad.Add("ein Ölfeld zu wenig oder zu klein");
                lock (gate) { maps++; oils += oil.Length; foreach (string b in bad) { string x = $"{l.Name}: {b}"; wrong[x] = wrong.GetValueOrDefault(x) + 1; if (first == "") first = $", zuerst Karte {seed} {home}"; } }
            }
        });
        Check("Jede Zelle hat höchstens ein Vorkommen, zwischen Öl und Gas bleiben zwei Zellen frei, und jeder Kontinent hat seine vier Ölfelder", wrong.Count == 0, $"{maps} Karten, {oils} Zellen Öl{(wrong.Count == 0 ? "" : $": {string.Join(", ", wrong.Select(x => $"{x.Value} mal {x.Key}"))}{first}")}");
    }

    static void Branches(Checker Check)
    {
        var closed = new List<string>(); int[] seeds = [1, 25, 35, 157, 2]; // vier Welten, denen früher je eine andere Art fehlte, und eine mit allen
        foreach (int seed in seeds) if (Unreachable(WithPlanet(seed)) is { Count: > 0 } left) closed.Add($"Karte {seed}: {string.Join(", ", left)}");
        Check("Auf dem Planeten lässt sich jeder Zweig bis zum Ende erforschen", closed.Count == 0, closed.Count == 0 ? $"{seeds.Length} Welten" : string.Join("; ", closed));
    }
    // ---- Was eine Leitung abends bräuchte ----

    /// <summary>Ist es noch nicht gerechnet, steht dort -1, und die Tafel lässt die Zeile weg. Eine 0 hieße, dass sie abends leer ist.</summary>
    static void Evenings(Checker Check)
    {
        foreach (string stand in new[] { "land-mitte", "planet-mitte", "ebenen" })
        {
            var w = SaveGame.Read(Stand(stand)); Go(w, 20);
            var l = SaveGame.Read(SaveGame.Write(w)); int lies = 0, open = 0, seconds = 0; string first = ""; long before = Lines(w).Sum(x => (long)x.EveningFlow);
            for (; seconds <= 6; seconds++)
            {
                if (seconds > 0) { Go(w, 1); Go(l, 1); }
                var pairs = Lines(w).Zip(Lines(l)).ToList(); open = pairs.Count(x => x.Second.EveningFlow < 0);
                foreach (var (was, now) in pairs) if (now.EveningFlow >= 0 && now.EveningFlow != was.EveningFlow) { lies++; if (first == "") first = $", zuerst nach {seconds} s {now.EveningFlow} statt {was.EveningFlow} MW"; }
            }
            Check($"Nach dem Laden zeigt keine Leitung eine falsche Zahl für den Abend ({stand})", lies == 0 && open == 0 && before > 0, $"{Lines(l).Count()} Leitungen, zusammen {before} MW, {lies} mal falsch{first}, am Ende {open} offen");
            Check($"Und es geht genauso weiter wie ohne Laden ({stand})", SaveGame.Write(w) == SaveGame.Write(l));
        }
        {
            var w = WithPlanet(2); var b = w.Realm[Layer.Country]!; Go(w, 5); int home = b.Places[0].Cell;
            int cell = b.Map.Around(home, 3).First(c => b.Why(StationKind.Hub, c) == BuildLimit.None), at = b.Map.Around(cell, 2).First(c => b.Why(StationKind.Hub, c) == BuildLimit.None);
            b.Build(StationKind.Hub, cell); b.Build(StationKind.Hub, at); var line = b.Lines[^1]; int fresh = line.EveningFlow; Go(w, 5);
            Check("Eine frisch gebaute Leitung weiß es erst nach dem nächsten Rechnen", fresh < 0 && line.EveningFlow == 0, $"{fresh}, danach {line.EveningFlow} MW");
        }
        static IEnumerable<Line> Lines(World w) => w.Realm.Boards.SelectMany(b => b.Lines);
    }
    // ---- Wann es Nacht ist ----

    /// <summary>
    /// Der dunkle Streifen der Vorschau kommt aus NightAhead. Ein Solarfeld am Heimatort muss genau dann nichts mehr geben, auf jeder Breite und zu jeder
    /// Jahreszeit. Wolken und Runden schlucken am Rand höchstens die ersten Sekunden Sonne. Dass die Vorschau NightAhead auch benutzt, prüft --playtest=land.
    /// </summary>
    static void Nights(Checker Check)
    {
        foreach (var layer in Layers.All)
        {
            int days = 0, wrong = 0; string first = ""; var (shortest, longest) = (int.MaxValue, 0);
            foreach (int row in new[] { 2, 4, 7, 10, 14, 18, 21, 25 })
                for (int day = 0; day < Weather.YearDays; day += layer.Wraps ? 1 : 6)
                {
                    var m = new BoardMap(layer); Array.Fill(m.Ground, Ground.Plain); Array.Clear(m.Owner);
                    m.Places.Add(new PlaceSite(20, row, "Heimat", PlaceTypes.Homes, Climate.Meadow, 1_000, 10_000, 80, Law.None));
                    var b = new Board(1, m); var park = new Station(StationKind.Solar, b.Places[0].Cell); b.Add(park);
                    const int seconds = World.DayTicks / World.TicksPerSecond;
                    long start = (long)day * World.DayTicks; int clock = day * 5_000 % World.DayTicks; // jeden Tag zu einer anderen Uhrzeit
                    b.Step(start, clock);
                    var night = Enumerable.Range(0, seconds).Select(i => b.NightAhead(i * World.TicksPerSecond)).ToArray(); int off = 0, dark = night.Count(n => n);
                    for (int i = 0; i < seconds; i++)
                    {
                        if (i > 0) b.Step(start + i * World.TicksPerSecond, (clock + i * World.TicksPerSecond) % World.DayTicks);
                        if (night[i] != (park.Can == 0)) off++;
                    }
                    days++; (shortest, longest) = (Math.Min(shortest, dark), Math.Max(longest, dark));
                    if (off <= 8) continue;
                    wrong++; if (first == "") first = $", zuerst Breite {m.LatOf(row):0}, Tag {day}: {off} s daneben";
                }
            bool usual = layer.Wraps || shortest is > 330 and < 342 && longest == shortest; // unten sind alle Nächte gleich lang, 28 Hundertstel des Tages
            Check($"{layer.Name}: Der Nachtstreifen der Vorschau passt zu dem, was ein Solarfeld gibt", wrong == 0 && usual, $"{days} Tage, Nächte von {shortest} bis {longest} s, {wrong} falsch{first}");
        }
    }

    // ---- Schon geöffnete Planeten, denen eine Art fehlt ----

    static string[] TypesIn(string json) => [.. Planet(JsonNode.Parse(json)!).Select(p => (string)p!["Type"]!)];
    static JsonArray Planet(JsonNode save) => save["Realm"]!["Boards"]![(int)Layer.Planet]!["Places"]!.AsArray();

    static void Repairs(Checker Check)
    {
        // Je eine Art fehlt, die anderen drei gibt es zweimal. Der kleinste Ort bekommt die fehlende, sonst bleibt jedes Zeichen im Spielstand gleich
        var planet = WithPlanet(2); Go(planet, 6); string whole = SaveGame.Write(planet); var wrong = new List<string>();
        foreach (var lacks in PlaceTypes.All)
            foreach (int small in new[] { 0, 1, 4, 6 }) // 0 = alle gleich groß, dann der letzte
            {
                var save = JsonNode.Parse(whole)!; var places = Planet(save); var others = PlaceTypes.All.Where(t => t != lacks).ToArray();
                for (int i = 1; i < places.Count; i++) (places[i]!["Type"], places[i]!["Size"]) = (others[i % 3].Id, i == small ? 200_000 : 500_000);
                string before = save.ToJsonString(); places[small == 0 ? places.Count - 1 : small]!["Type"] = lacks.Id; string want = save.ToJsonString();
                string once = SaveGame.Write(SaveGame.Read(before)), twice = SaveGame.Write(SaveGame.Read(once));
                if (once != want || twice != want || SaveGame.Write(SaveGame.Read(before)) != once) wrong.Add($"ohne {lacks.Name}, Ort {small}: {string.Join(" ", TypesIn(once))} statt {string.Join(" ", TypesIn(want))}");
            }
        Check("Fehlt einem geladenen Planeten eine Ortsart, bekommt sie der kleinste Ort, der sie abgeben kann, und sonst ändert sich nichts", wrong.Count == 0, string.Join("; ", wrong.Take(2)));

        var stands = new List<(string Name, string Json)> { ("ebenen", Stand("ebenen")), ("ebenen-ohne-forschung", Stand("ebenen-ohne-forschung")), ("planet-mitte", Stand("planet-mitte")) };
        const string folder = "/mnt/project-files/ebenen/staende/echt";
        if (Directory.Exists(folder)) foreach (string file in Directory.GetFiles(folder, "wiese-1-planet-*.json").Order()) stands.Add((Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)));
        else Console.WriteLine($"       {folder} fehlt, geprüft werden nur die Stände aus dem Repository");
        foreach (var (name, json) in stands)
        {
            var w = SaveGame.Read(json); var types = TypesIn(json); var now = w.Realm[Layer.Planet]!.Places.Select(p => p.Type).ToList(); bool full = Lacking(types.Select(PlaceTypes.Find)).Count == 0;
            var other = Enumerable.Range(0, types.Length).Where(i => now[i].Id != types[i]).ToList();
            var left = Lacking(now).Count > 0 ? RealmTree.In(Layer.Planet).Select(t => t.Tech).ToList() : Unreachable(w);
            Check($"Stand {name}: {(full ? "Alle Arten waren da, also bleibt alles" : "Ein Ort wechselt die Art")}, und jeder Zweig lässt sich erforschen", other.Count == (full ? 0 : 1) && Lacking(now).Count == 0 && left.Count == 0,
                string.Join(", ", other.Select(i => $"{w.Realm[Layer.Planet]!.Places[i].Name} war {PlaceTypes.Find(types[i]).Name}, ist {now[i].Name}")) + (Lacking(now).Count > 0 ? $"es fehlt {Lacking(now)[0].Name}" : string.Join(", ", left)));
        }
    }
}
