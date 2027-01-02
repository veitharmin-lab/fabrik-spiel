using System.Text.RegularExpressions;

/// <summary>
/// Passen Teststarter, GitHub-Abläufe und Bauskript zusammen? Nach dem Zusammenführen zweier Stände war das zweimal still auseinander:
/// Die Abläufe riefen einen Testnamen auf, den der Starter nicht kannte, und suchten das Programm unter seinem alten Namen.
/// Dazu: Läuft wirklich alles, was es an Prüfungen gibt, und wartet die Veröffentlichung darauf? Liegen die Zeichenprogramme und Stände im Repository?
/// </summary>
static class SetupTests
{
    internal static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));

    /// <summary>Durchspielläufe, die auf GitHub fehlen dürfen, und warum.</summary>
    static readonly Dictionary<string, string> ByHand = new()
    {
        ["dauer"] = "Messlauf: Speicher und Knoten über zwei Stunden Spielzeit, gut zwei Minuten",
        ["ansammeln"] = "Messlauf: vor allem Grafikspeicher und Zeichenaufrufe, headless immer null, gut fünf Minuten",
    };

    public static void Run(Checker check, IReadOnlyList<string> modes)
    {
        string starter = File.ReadAllText(Path.Combine(Root, "tests/Program.cs"));
        var asked = Regex.Matches(starter, @"part (?:==|is(?: not)?) *\(?(""[a-z]+""(?: or ""[a-z]+"")*)").SelectMany(m => Regex.Matches(m.Groups[1].Value, "[a-z]{2,}")).Select(m => m.Value).Where(m => m != "or").ToHashSet();
        var closed = asked.Except(modes).ToList();
        check("Jeder Testteil lässt sich starten", asked.Count > 30 && closed.Count == 0, closed.Count == 0 ? $"{asked.Count} Teile" : $"fehlen in der Liste modes: {string.Join(", ", closed)}");
        var idle = modes.Except(asked).ToList();
        check("Jeder erlaubte Testname tut auch etwas", idle.Count == 0 && modes.Distinct().Count() == modes.Count, string.Join(", ", idle));

        var flows = Directory.GetFiles(Path.Combine(Root, ".github/workflows"), "*.yml").ToDictionary(f => Path.GetFileName(f), f => Regex.Replace(File.ReadAllText(f).Replace("\r", ""), @"(?m)^[ \t]*#.*\n", "")); // Auskommentiertes zählt nicht
        // Ein Name ist Absicht falsch: Er prüft, dass der Starter Tippfehler ablehnt
        var called = flows.SelectMany(f => Regex.Matches(f.Value, @"--project tests -c Release(?: --no-build)? -- ([a-z]+)").Select(m => (File: f.Key, Mode: m.Groups[1].Value))
            .Concat(Regex.Matches(f.Value, @"teile: '([^']+)'").SelectMany(m => m.Groups[1].Value.Split('|')).Select(t => (File: f.Key, Mode: t.Split(' ')[0])))).Where(c => c.Mode != "oellnad").ToList();
        var unknown = called.Where(c => !modes.Contains(c.Mode)).ToList();
        check("Die Abläufe auf GitHub rufen nur Testteile auf, die es gibt", called.Count > 5 && unknown.Count == 0, unknown.Count == 0 ? $"{called.Count} Aufrufe" : string.Join(", ", unknown));

        string exe = Regex.Match(File.ReadAllText(Path.Combine(Root, "tools/programm-bauen.sh")), @"exe=""([^""]+)""").Groups[1].Value + ".exe";
        var sought = flows.SelectMany(f => Regex.Matches(f.Value, @"-Filter (?:'([^'*]+\.exe)'|([^\s*]+\.exe))").Select(m => (File: f.Key, Name: m.Groups[1].Value + m.Groups[2].Value))).ToList();
        var wrong = sought.Where(s => s.Name != exe).ToList();
        check("Die Abläufe suchen das Programm unter seinem Namen", sought.Count > 0 && wrong.Count == 0, wrong.Count == 0 ? exe : $"{exe} heißt es, gesucht wird {string.Join(", ", wrong)}");

        // Veröffentlichen darf genau ein Ablauf, und nur, wenn vorher alles geprüft ist
        var publish = flows.Where(f => f.Value.Contains("gh release create") || f.Value.Contains("contents: write")).Select(f => f.Key).ToList();
        check("Nur ein Ablauf veröffentlicht", publish is ["windows.yml"] && !Regex.IsMatch(flows["windows.yml"], @"(?m)^  pull_request") && !Regex.IsMatch(flows["windows.yml"], "gh release (upload|delete|edit)|--clobber"), string.Join(", ", publish));
        string version = File.ReadAllText(Path.Combine(Root, "VERSION")).Trim();
        check("VERSION ist eine Versionsnummer", Regex.IsMatch(version, @"^\d+\.\d+(\.\d+)?$"), version);

        Publishing(check, flows["windows.yml"]);
        var parts = called.Where(c => c.File == "fabrik-tests.yml").Select(c => c.Mode);
        string[] must = ["ebenen", "ebenenforschung", "regionen", "naehte", "staende", "durchspiel", "vertraege", "vertragswert", "flaute"]; // stecken nicht im Gesamtlauf, würden also still fehlen
        check("Die ganze Prüfung enthält alle Pflichtteile", !must.Except(parts).Any(), Missing(must.Except(parts)));
        Runs(check, flows["fabrik-tests.yml"]);
        Systems(check, flows);
        Tools(check);
    }

    static string Missing(IEnumerable<string> what) => what.Any() ? $"es fehlen {string.Join(", ", what)}" : "";

    /// <summary>Erst die Nummer, dann die ganze Prüfung, dann das Hochladen.</summary>
    static void Publishing(Checker check, string flow)
    {
        var jobs = Regex.Matches(flow, @"(?m)^  (\w+):\n((?:(?:    .*)?\n)+)").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        bool Waits(string job, string first) => Regex.IsMatch(jobs.GetValueOrDefault(job, ""), $@"(?m)^    needs:.*\b{first}\b");
        var faults = new List<string>();
        var uploads = jobs.Where(j => j.Value.Contains("gh release create")).Select(j => j.Key).ToList();
        if (uploads.Count != 1 || !Waits(uploads[0], "pruefung")) faults.Add("das Hochladen wartet nicht auf pruefung");
        if (!Regex.IsMatch(jobs.GetValueOrDefault("pruefung", ""), @"(?m)^    uses: \./\.github/workflows/fabrik-tests\.yml$")) faults.Add("pruefung ruft fabrik-tests.yml nicht auf");
        if (!Waits("pruefung", "nummer")) faults.Add("pruefung wartet nicht auf nummer");
        if (!Regex.IsMatch(jobs.GetValueOrDefault("nummer", ""), @"if gh api ""[^""\n]*/git/ref/tags/v\$version""[^\n]*; then [^\n]*\bexit 1; fi")) faults.Add("nummer hält bei einer vergebenen Version nicht an");
        if (Regex.IsMatch(flow, @"(?m)^ +(?:- )?(?:if|continue-on-error):")) faults.Add("etwas läuft trotz eines Fehlers weiter"); // if: always() startet auch nach gescheiterter Prüfung
        check("Ohne bestandene Prüfung wird nichts veröffentlicht", faults.Count == 0, string.Join(", ", faults));
    }

    /// <summary>Jede Fassung für Windows und Linux: ein Bau, eine Liste von Läufen, beide im Release.</summary>
    static void Systems(Checker check, Dictionary<string, string> flows)
    {
        string presets = File.ReadAllText(Path.Combine(Root, "export_presets.cfg")).Replace("\r", "");
        var each = Regex.Split(presets, @"(?m)^(?=\[preset\.\d+\]$)").Where(p => p.Contains("name=")).ToDictionary(p => Regex.Match(p, @"name=""(\w+)""").Groups[1].Value);
        string Packed(string name) => string.Join("\n", Regex.Matches(each.GetValueOrDefault(name, name), @"(?m)^(?:export_filter|include_filter|exclude_filter|script_export_mode|dotnet/\w+)=.*$").Select(m => m.Value));
        check("Für Windows und Linux wird dasselbe eingepackt", each.Count == 2 && Packed("Windows").Length > 100 && Packed("Windows") == Packed("Linux"), string.Join(", ", each.Keys));
        string tests = flows["fabrik-tests.yml"];
        check("Beide spielen dieselbe Liste durch", tests.Contains("Get-Content durchspiele.txt") && tests.Contains("tools/durchspielen.sh") && File.ReadAllText(Path.Combine(Root, "tools/durchspielen.sh")).Contains("tests/durchspiele.txt"));
        check("Eine Veröffentlichung enthält beide", Regex.IsMatch(flows["windows.yml"], @"gh release create [^\n]*-Windows\.zip""[^\n]*-Linux\.tar\.gz"""));
    }

    /// <summary>Die Durchspielläufe mit dem fertigen Programm auf Windows und Linux.</summary>
    static void Runs(Checker check, string flow)
    {
        var runs = File.ReadAllLines(Path.Combine(Root, "tests/durchspiele.txt")).Select(l => Regex.Match(l, @"^!?(\w+) +(\S.*?)\s*$")).Where(m => m.Success).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        // Das Ende muss stimmen: fenster,,- prüft zum Beispiel nur einen Teil
        (string Name, string Ends)[] must = [("land", "-land-mitte.json --playtest=land"), ("kontinent", "-kontinent-mitte.json --playtest=land"), ("planet", "-planet-fertig.json --playtest=land"),
            ("speichern", "-planet-fertig.json --playtest=speichern"), ("anzeige", "-planet-fertig.json --playtest=anzeige"), ("team", "--playtest=team"), ("fenster", "--karte=3,wiese --playtest=fenster")];
        var gone = must.Where(m => !runs.GetValueOrDefault(m.Name, "").EndsWith(m.Ends)).Select(m => m.Name);
        check("Die Läufe für Ebenen, Speichern, Anzeige, Team und Fenster stehen in der ganzen Prüfung", !gone.Any(), Missing(gone));

        var known = Regex.Matches(File.ReadAllText(Path.Combine(Root, "game/DevTools.cs")), @"""--playtest=([a-z]+)""").Select(m => m.Groups[1].Value).ToHashSet();
        var played = runs.Values.SelectMany(r => Regex.Matches(r, "--playtest=([a-z]+)")).Select(m => m.Groups[1].Value).ToHashSet();
        var idle = known.Except(played).Except(ByHand.Keys).ToList();
        check("Jeder Durchspiellauf läuft auf GitHub oder hat einen Grund, warum nicht", known.Count > 10 && idle.Count == 0, idle.Count == 0 ? $"{known.Count} Läufe, davon {ByHand.Count} nur von Hand" : Missing(idle));
        var stale = ByHand.Keys.Where(k => !known.Contains(k) || played.Contains(k)).Concat(played.Except(known)).ToList();
        check("  und keine Ausnahme und kein Aufruf ist veraltet", stale.Count == 0, string.Join(", ", stale));
    }

    /// <summary>Womit Bilder und Clip entstehen, lag einmal nur im Projektordner. Ohne ihn war nichts davon neu zu machen.</summary>
    static void Tools(Checker check)
    {
        // Steht in derselben Zeile ein Skript in Backticks, liegt es in dem Ordner davor
        var named = new List<string>();
        foreach (string line in File.ReadLines(Path.Combine(Root, "game/pixel/pixelstil.md")))
        {
            var paths = Regex.Matches(line, @"tools/bilder[\w./-]*").Select(m => m.Value).ToList(); if (paths.Count == 0) continue;
            named.AddRange(paths); named.AddRange(Regex.Matches(line, @"`([\w.]+\.(?:sh|py|js))`").Select(m => Path.Combine(paths[0], m.Groups[1].Value)));
        }
        var lost = named.Where(p => !Path.Exists(Path.Combine(Root, p))).ToList();
        check("Jedes Zeichenprogramm aus pixelstil.md liegt im Repository", named.Count > 5 && lost.Count == 0, lost.Count == 0 ? $"{named.Count} Pfade" : Missing(lost));

        // Die Zeichenprogramme dürfen fertige Bilder im Projektordner ablegen und von dort zeigen, Stände holt niemand von dort
        string[] scripts = [".sh", ".py", ".ps1", ".js", ".mjs", ".cs"];
        var fixedTo = new List<string>(); int read = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "tools"), "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string name = Path.GetRelativePath(Root, file).Replace('\\', '/'); if (!scripts.Contains(Path.GetExtension(file)) || Regex.IsMatch(name, "/(node_modules|out|bin|obj)/")) continue;
            string text = File.ReadAllText(file); read++;
            if (text.Contains("/mnt/project-files") && (!name.StartsWith("tools/bilder/") || Regex.IsMatch(text, "/mnt/project-files[^\n]*staende"))) fixedTo.Add(name);
            fixedTo.AddRange(Regex.Matches(text, @"tests/spielstaende/[\w./-]+\.json").Where(m => !File.Exists(Path.Combine(Root, m.Value))).Select(m => $"{name}: {m.Value} gibt es nicht"));
        }
        check("Kein Skript braucht Stände, die nur im Projektordner liegen", read > 50 && fixedTo.Count == 0, fixedTo.Count == 0 ? $"{read} Skripte" : string.Join(", ", fixedTo));
    }
}
