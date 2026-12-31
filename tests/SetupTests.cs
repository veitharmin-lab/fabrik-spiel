using System.Text.RegularExpressions;

/// <summary>
/// Passen Teststarter, GitHub-Abläufe und Bauskript zusammen? Nach dem Zusammenführen zweier Stände war das zweimal still auseinander:
/// Die Abläufe riefen einen Testnamen auf, den der Starter nicht kannte, und suchten das Programm unter seinem alten Namen.
/// </summary>
static class SetupTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));

    public static void Run(Checker check, IReadOnlyList<string> modes)
    {
        string starter = File.ReadAllText(Path.Combine(Root, "tests/Program.cs"));
        var asked = Regex.Matches(starter, @"part (?:==|is(?: not)?) *\(?(""[a-z]+""(?: or ""[a-z]+"")*)").SelectMany(m => Regex.Matches(m.Groups[1].Value, "[a-z]{2,}")).Select(m => m.Value).Where(m => m != "or").ToHashSet();
        var closed = asked.Except(modes).ToList();
        check("Jeder Testteil lässt sich starten", asked.Count > 30 && closed.Count == 0, closed.Count == 0 ? $"{asked.Count} Teile" : $"fehlen in der Liste modes: {string.Join(", ", closed)}");
        var idle = modes.Except(asked).ToList();
        check("Jeder erlaubte Testname tut auch etwas", idle.Count == 0 && modes.Distinct().Count() == modes.Count, string.Join(", ", idle));

        var flows = Directory.GetFiles(Path.Combine(Root, ".github/workflows"), "*.yml").ToDictionary(f => Path.GetFileName(f), File.ReadAllText);
        // Ein Name ist Absicht falsch: Er prüft, dass der Starter Tippfehler ablehnt
        var called = flows.SelectMany(f => Regex.Matches(f.Value, @"--project tests -c Release(?: --no-build)? -- ([a-z]+)").Select(m => (File: f.Key, Mode: m.Groups[1].Value))
            .Concat(Regex.Matches(f.Value, @"teile: '([^']+)'").SelectMany(m => m.Groups[1].Value.Split('|')).Select(t => (File: f.Key, Mode: t.Split(' ')[0])))).Where(c => c.Mode != "oellnad").ToList();
        var unknown = called.Where(c => !modes.Contains(c.Mode)).ToList();
        check("Die Abläufe auf GitHub rufen nur Testteile auf, die es gibt", called.Count > 5 && unknown.Count == 0, unknown.Count == 0 ? $"{called.Count} Aufrufe" : string.Join(", ", unknown));

        string exe = Regex.Match(File.ReadAllText(Path.Combine(Root, "tools/windows-bauen.sh")), @"exe=""([^""]+)""").Groups[1].Value + ".exe";
        var sought = flows.SelectMany(f => Regex.Matches(f.Value, @"-Filter (?:'([^'*]+\.exe)'|([^\s*]+\.exe))").Select(m => (File: f.Key, Name: m.Groups[1].Value + m.Groups[2].Value))).ToList();
        var wrong = sought.Where(s => s.Name != exe).ToList();
        check("Die Abläufe suchen das Programm unter seinem Namen", sought.Count > 0 && wrong.Count == 0, wrong.Count == 0 ? exe : $"{exe} heißt es, gesucht wird {string.Join(", ", wrong)}");

        // Veröffentlichen darf genau ein Ablauf, und nur, wenn vorher alles geprüft ist
        var publish = flows.Where(f => f.Value.Contains("gh release create") || f.Value.Contains("contents: write")).Select(f => f.Key).ToList();
        check("Nur ein Ablauf veröffentlicht", publish is ["windows.yml"] && !Regex.IsMatch(flows["windows.yml"], @"(?m)^  pull_request") && !Regex.IsMatch(flows["windows.yml"], "gh release (upload|delete|edit)|--clobber"), string.Join(", ", publish));
        string version = File.ReadAllText(Path.Combine(Root, "VERSION")).Trim();
        check("VERSION ist eine Versionsnummer", Regex.IsMatch(version, @"^\d+\.\d+(\.\d+)?$"), version);
    }
}
