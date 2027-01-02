using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fabrik.Sim;
using Fabrik.Testlabor;

/// <summary>
/// Das Testlabor (testlabor/): Jede Vorlage muss sich spielen lassen, nicht nur laden. Die Vorlagen ändert niemand aus Versehen (PRUEFSUMMEN.txt),
/// und der Vertragsvergleich A bis D ergibt noch dieselben Zahlen. Ändert eine neue Regel sie mit Absicht, kommt eine neue Messung daneben.
/// </summary>
static class LabTests
{
    static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../testlabor"));
    const int Second = World.TicksPerSecond;

    public static void Run(Checker check)
    {
        if (LabCatalog.Load(Folder) is not { } lab) { check("Das Testlabor ist da", false, Folder); return; }
        Catalog(check, lab);
        foreach (var e in lab.Entries) Playable(check, lab, e);
        Healthy(check, lab);
        FactorySceneTests.Run(check, lab);
        PowerScenes.Run(check, lab);
        PurifierScenes.Run(check, lab);
        OwnCopies(check, lab);
        Contracts(check, lab);
        DealSceneTests.Run(check, lab);
    }

    static void Catalog(Checker check, LabCatalog lab)
    {
        var faults = new List<string>();
        foreach (var e in lab.Entries)
        {
            if (!Regex.IsMatch(e.Id, "^[a-z0-9-]+$")) faults.Add($"{e.Id}: Kennung nur aus Kleinbuchstaben, Ziffern, Bindestrich");
            if (!File.Exists(lab.PathOf(e))) faults.Add($"{e.Id}: {e.Datei} fehlt");
            if (!lab.Groups.ContainsKey(e.Gruppe)) faults.Add($"{e.Id}: Gruppe {e.Gruppe} gibt es nicht");
            foreach (string text in new[] { e.Titel.De, e.Titel.En, e.Frage.De, e.Frage.En }) if (string.IsNullOrWhiteSpace(text)) faults.Add($"{e.Id}: ein Text ist leer");
            if (e.Titel.De.Length > 40 || e.Titel.En.Length > 40 || e.Frage.De.Length > 130 || e.Frage.En.Length > 130) faults.Add($"{e.Id}: ein Text ist zu lang");
            if (!e.Frage.De.Contains('?') || !e.Frage.En.Contains('?')) faults.Add($"{e.Id}: Die Testfrage ist keine Frage");
        }
        faults.AddRange(lab.Entries.GroupBy(e => e.Id).Where(g => g.Count() > 1).Select(g => $"{g.Key} steht doppelt da"));
        string root = Path.Combine(Folder, "vorlagen");
        var listed = lab.Entries.Select(lab.PathOf).ToHashSet();
        faults.AddRange(Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Where(f => !listed.Contains(f)).Select(f => $"{Path.GetRelativePath(root, f)} steht nicht im Katalog"));
        check("Katalog und Vorlagen passen zusammen", lab.Entries.Count >= 24 && faults.Count == 0, faults.Count == 0 ? $"{lab.Entries.Count} Vorlagen" : string.Join(", ", faults));

        int kept = 0; var changed = new List<string>();
        foreach (string sums in Directory.GetFiles(root, "PRUEFSUMMEN.txt", SearchOption.AllDirectories))
        {
            var open = Directory.GetFiles(Path.GetDirectoryName(sums)!, "*.json").Select(f => Path.GetFileName(f)!).ToHashSet();
            foreach (string line in File.ReadLines(sums).Where(l => l.Trim() != ""))
            {
                string file = Path.Combine(Path.GetDirectoryName(sums)!, line[66..].Trim()); kept++; open.Remove(line[66..].Trim());
                if (!File.Exists(file) || Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))) != line[..64]) changed.Add(Path.GetRelativePath(root, file));
            }
            changed.AddRange(open.Order().Select(f => $"{f} ohne Prüfsumme"));
        }
        check("Die Vorlagen sind unverändert, und jede hat ihre Prüfsumme", kept >= 24 && changed.Count == 0, changed.Count == 0 ? $"{kept} Dateien" : string.Join(", ", changed));
    }

    /// <summary>Eine Minute spielen, speichern, laden, weiterspielen. Und die Figur kann dort auch etwas tun.</summary>
    static void Playable(Checker check, LabCatalog lab, LabEntry e)
    {
        World w;
        try { w = SaveGame.Read(lab.Prepare(e, out _)); } catch (Exception ex) { check($"Vorlage {e.Id} lädt", false, ex.Message); return; }
        long money = w.Money, sold = w.EnergySold, tick = w.Tick;
        for (int i = 0; i < 60 * Second; i++) w.Step();
        long after = w.Money;
        string once = SaveGame.Write(w); var again = SaveGame.Read(once);
        bool same = SaveGame.Write(again) == once;
        for (int i = 0; i < 10 * Second; i++) { w.Step(); again.Step(); }
        same &= SaveGame.Write(w, false) == SaveGame.Write(again, false);
        string info = $"{money} $ und nach einer Minute {after} $, {(w.EnergySold - sold > 0 ? "Strom fließt" : "kein Strom")}, {w.Cities.Count} Städte, hell {w.Cities.Count(c => c.FullyLit && c.SuppliedKw > 0)}, Ebenen {w.Realm.Boards.Count()}";
        check($"Vorlage {e.Id} lässt sich spielen, speichern und weiterspielen", same && w.Tick == tick + 70 * Second && (w.Money != money || w.EnergySold != sold || w.CoalMined > 0), info);
        check($"  und die Figur kann dort etwas bauen ({e.Id})", CanBuild(w), $"bei {w.Player.X:0} {w.Player.Y:0}");
    }

    /// <summary>In diesen Lagen ist es dunkel, weil die Frage davon handelt. Überall sonst lenkt eine dunkle Stadt nur ab.</summary>
    static readonly Dictionary<string, string> Dark = new()
    {
        ["trocken"] = "das Kraftwerk steht still", ["ufer"] = "vier Kraftwerke ohne Wasser", ["reinwasser"] = "Kraftwerk 3 ohne Aufbereitung", ["bruch"] = "ein Stück Kabel fehlt", ["ausfall"] = "die Lieferung ist unterbrochen",
        ["rechenstadt-dunkel"] = "drei Kraftwerke sind ab", ["ausfall-hell"] = "der Ausfall, den man beheben soll", ["ausfall-dunkel"] = "derselbe Ausfall",
        ["windpark"] = "die Flaute kommt", ["abend"] = "am Abend reicht es nicht mehr", ["nacht"] = "die Sonne geht ohne Speicher unter", ["ausbau"] = "der Bedarf liegt weit über dem Angebot",
    };

    /// <summary>Fünf Minuten zusehen, ohne etwas zu tun: Wo es nicht um einen Ausfall geht, bleibt jede angeschlossene Stadt hell.</summary>
    static void Healthy(Checker check, LabCatalog lab)
    {
        var seen = lab.Entries.DistinctBy(e => e.Datei).AsParallel().AsOrdered().Select(e =>
        {
            var w = SaveGame.Read(File.ReadAllText(lab.PathOf(e))); var dark = new int[w.Cities.Count];
            for (int s = 0; s < 300; s++) { for (int i = 0; i < Second; i++) w.Step(); if (s >= 10) for (int c = 0; c < dark.Length; c++) if (w.Cities[c] is { Connected: true, FullyLit: false }) dark[c]++; }
            return (e.Id, Bad: string.Join(", ", dark.Select((n, c) => (n, c)).Where(d => d.n > 15).Select(d => $"{w.Cities[d.c].Name} {d.n} s dunkel")));
        }).ToList();
        check("Nur wo es um einen Ausfall geht, fehlt einer Stadt Strom", seen.All(s => s.Bad == "" || Dark.ContainsKey(s.Id)), string.Join("; ", seen.Where(s => s.Bad != "" && !Dark.ContainsKey(s.Id)).Select(s => $"{s.Id}: {s.Bad}")));
        var calm = Dark.Keys.Where(k => seen.Find(s => s.Id == k).Bad is null or "").ToList();
        check("  und dort fehlt er wirklich", calm.Count == 0, string.Join(", ", calm));
    }

    static bool CanBuild(World w)
    {
        if (w.Money < 100) w.Money = 100; // ohne Geld liegt es nicht am Ort
        w.Do(CommandType.Walk, 0, 0);
        for (int d = 1; d <= 12; d++)
            for (int y = (int)w.Player.Y - d; y <= (int)w.Player.Y + d; y++)
                for (int x = (int)w.Player.X - d; x <= (int)w.Player.X + d; x++)
                    if (w.TryPlan(EntityKind.Belt, x, y, Dir.East)) return true;
        return false;
    }

    static void OwnCopies(Checker check, LabCatalog lab)
    {
        string root = Directory.CreateTempSubdirectory("fabrik-labor").FullName;
        try
        {
            var e = lab.Find("nacht")!; string template = File.ReadAllText(lab.PathOf(e));
            var a = lab.Begin(root, "stand.json", e); var b = lab.Begin(root, "stand.json", e, 50_000, (228, 270), "Nachtpark");
            string Stand(LabGame g) => Path.Combine(g.Folder, "stand.json");
            var w = SaveGame.Read(File.ReadAllText(Stand(b)));
            check("Jede Partie hat ihren eigenen Ordner mit einer Kopie der Vorlage", a.Folder != b.Folder && File.ReadAllText(Stand(a)) == template && File.ReadAllText(lab.PathOf(e)) == template);
            check("  Budget und Ort gelten nur für diese Partie", w.Money == 50_000 && (int)w.Player.X == 228 && (int)w.Player.Y == 270 && w.Helpers.All(h => (int)h.X == 228));
            File.SetLastWriteTimeUtc(Stand(a), DateTime.UtcNow.AddMinutes(1)); // in a zuletzt gespielt
            LabCatalog.Note(a with { Result = new(60, 1273, 0, 0) });
            Directory.CreateDirectory(Path.Combine(root, "fremd")); Directory.CreateDirectory(Path.Combine(root, "kaputt")); File.WriteAllText(Path.Combine(root, "kaputt", "stand.json"), "{}"); File.WriteAllText(Path.Combine(root, "kaputt", "partie.json"), "{ kaputt");
            var games = LabCatalog.Games(root, "stand.json");
            check("  die Liste zeigt die zuletzt gespielte zuerst und übergeht Kaputtes", games is [{ Result.Money: 1273, Title: "" }, { Title: "Nachtpark", Template: "nacht" }] && games[0].Folder == a.Folder, $"{games.Count} Partien");
            bool Refused(Action run) { try { run(); return false; } catch (ArgumentException) { return true; } }
            int before = Directory.GetDirectories(root).Length;
            check("  unsinniges Budget oder ein Ort außerhalb wird abgelehnt, ohne etwas anzulegen", Refused(() => lab.Begin(root, "stand.json", e, -1)) && Refused(() => lab.Begin(root, "stand.json", e, null, (0, 9999))) && Directory.GetDirectories(root).Length == before);
        }
        finally { Directory.Delete(root, true); }
    }

    static readonly string[] Compared = ["frei", "gebunden", "bruch", "bonus"];
    /// <summary>Je Sekunde und Lauf: Kontostand, Vertragsumsatz mit Bonus, Bonus, Strafen (alles in $), gelieferte Vertragsleistung in kW, Vertrauen.</summary>
    static long[][][] Measure(LabCatalog lab)
    {
        var worlds = Compared.Select(k => SaveGame.Read(File.ReadAllText(lab.PathOf(lab.Find(k)!)))).ToArray();
        var frames = new long[61][][];
        for (int s = 0; s <= 60; s++)
        {
            frames[s] = [.. worlds.Select(w => new long[] { w.Money, w.ContractIncome, w.ContractBonus, w.Fines, w.Cities[1].Contract?.SuppliedKw ?? 0, w.Cities[1].Trust })];
            if (s < 60) for (int i = 0; i < Second; i++) foreach (var w in worlds) w.Step();
        }
        return frames;
    }

    static void Contracts(Checker check, LabCatalog lab)
    {
        var was = JsonSerializer.Deserialize<long[][][]>(File.ReadAllText(Path.Combine(Folder, "vergleich", "vertraege-0.14.json")))!;
        var now = Measure(lab);
        var off = (from s in Enumerable.Range(0, 61) from k in Enumerable.Range(0, 4) where !was[s][k].SequenceEqual(now[s][k]) select $"{Compared[k]} ab Sekunde {s}: {string.Join("/", now[s][k])} statt {string.Join("/", was[s][k])}").ToList();
        check("Der Vertragsvergleich A bis D ergibt dieselben Zahlen wie gemessen", was.Length == 61 && off.Count == 0, off.Count == 0 ? $"nach einer Minute A {now[60][0][0]} $, B {now[60][1][0]} $, C {now[60][2][0]} $, D {now[60][3][0]} $" : $"{off.Count} von 244 anders, {off[0]}");
    }

    /// <summary>
    /// Je Vorlage und halbe Minute eine Zeile mit Prüfwert. Zwei Fassungen mit denselben Regeln schreiben dieselbe Datei, auch auf verschiedenen Betriebssystemen:
    /// GitHub vergleicht so Windows mit Linux, von Hand zeigt es, ob ein Umbau das Spiel verändert hat. Die Figur läuft und baut dabei, ihre Lage rechnet mit Kommazahlen.
    /// </summary>
    public static void Marks(string path)
    {
        var lab = LabCatalog.Load(Folder)!;
        var each = lab.Entries.AsParallel().AsOrdered().Select(e =>
        {
            var w = SaveGame.Read(File.ReadAllText(lab.PathOf(e))); var lines = new List<string>();
            for (int i = 0; i <= 120 * Second; i++)
            {
                if (i % (30 * Second) == 0) lines.Add($"{e.Id} {i / Second} s {w.Checksum():x16}");
                if (i % (7 * Second) == 0) w.Do(CommandType.Walk, i / Second % 3 - 1, i / Second % 2 * 2 - 1);
                if (i % (20 * Second) == Second) CanBuild(w);
                w.Step();
            }
            return lines;
        });
        // Dazu neue Karten: Der Kartengenerator rechnet am meisten mit Kommazahlen
        var maps = Biomes.All.SelectMany(b => new[] { 3, 17 }.Select(seed => (b, seed))).AsParallel().AsOrdered()
            .Select(m => $"Karte {m.b.Id} {m.seed} {Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(SaveGame.Write(World.NewRegion(m.seed, m.b, Difficulty.Normal)))))[..16]}");
        File.WriteAllText(path, string.Join("\n", each.SelectMany(l => l).Concat(maps)) + "\n");
        Console.WriteLine($"Prüfwerte liegen in {path}");
    }

    /// <summary>Schreibt eine neue Messung, wenn sich eine Regel mit Absicht geändert hat.</summary>
    public static void Write(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(Measure(LabCatalog.Load(Folder)!)));
        Console.WriteLine($"Messung liegt in {path}");
    }
}
