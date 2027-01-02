using System.Text.Json;
using Fabrik.Sim;

/// <summary>
/// Gespielte Spielstände: ganze Fabriken (spielstaende) und späte Stände mit Land, Kontinent und Planet (spielstaende/ebenen).
/// Nichts darf beim Laden verloren gehen, und nach dem Speichern und Laden geht es genauso weiter.
/// </summary>
static class StandTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "../../../spielstaende");

    /// <param name="name">etwa „fabrik“ oder „ebenen/wueste-2-land-mitte“</param>
    public static string Text(string name) => File.ReadAllText(Path.Combine(Folder, name + ".json"));
    static IEnumerable<(string Name, string Text)> In(string folder) => Directory.GetFiles(Path.Combine(Folder, folder), "*.json").Order(StringComparer.Ordinal).Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllText(f)));
    /// <summary>Eine Lage für Prüfungen: Die liegt in spielstaende/labor, wenn die Vorlage im Testlabor inzwischen etwas anderes zeigt, sonst ist es die Vorlage selbst.</summary>
    public static string Scene(string name) => File.ReadAllText(Path.Combine(Folder, "labor", name + ".json") is var own && File.Exists(own) ? own : Path.Combine(Folder, "../../testlabor/vorlagen/0.14", name + ".json"));
    /// <summary>Die späten Stände mit Karten.</summary>
    public static IEnumerable<(string Name, string Text)> Late() => In("ebenen");

    public static void Run(Checker check) { foreach (var (name, text) in In("").Concat(Late())) One(check, name, text); }

    /// <summary>
    /// <c>tests staende schreiben</c>: schreibt alle Stände und die Vorlagen des Testlabors so neu, wie das Programm sie jetzt speichert, samt PRUEFSUMMEN.txt.
    /// Nötig nach einer Änderung des Formats. Lesen muss das Programm sie dafür noch können, der Weg steht in docs/fabrik.md.
    /// </summary>
    public static void Rewrite()
    {
        string lab = Path.Combine(Folder, "../../testlabor/vorlagen"); int all = 0, changed = 0;
        foreach (string file in new[] { Folder, lab }.SelectMany(f => Directory.GetFiles(f, "*.json", SearchOption.AllDirectories)).Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(file), now = SaveGame.Write(SaveGame.Read(text)); all++;
            if (now == text) continue;
            File.WriteAllText(file, now); changed++; Console.WriteLine($"neu: {Path.GetFileName(file)}");
        }
        foreach (string sums in Directory.GetFiles(lab, "PRUEFSUMMEN.txt", SearchOption.AllDirectories))
            File.WriteAllLines(sums, File.ReadAllLines(sums).Select(l => l.Trim() == "" ? l : $"{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(sums)!, l[66..].Trim()))))}  {l[66..].Trim()}"));
        Console.WriteLine($"{all} Stände gelesen, {changed} neu geschrieben.");
    }

    static void One(Checker check, string name, string text)
    {
        using var raw = JsonDocument.Parse(text); var d = raw.RootElement;
        var w = SaveGame.Read(text); int ticks = w.Realm.Top == null ? 2_000 : 600;
        int Count(string list) => d.GetProperty(list).GetArrayLength();
        (string What, long Then, long Now)[] kept =
        [
            ("Zeit", d.GetProperty("Tick").GetInt64(), w.Tick), ("Geld", d.GetProperty("Money").GetInt64(), w.Money), ("verdient", d.GetProperty("Earned").GetInt64(), w.Earned),
            ("Bänder", Count("Belts"), w.Belts.Count), ("Minen", Count("Miners"), w.Miners.Count), ("Kraftwerke", Count("Plants"), w.Plants.Count), ("Kabel", Count("Cables"), w.Cables.Count),
            ("Mühlen", Count("Mills"), w.Mills.Count), ("Masten", Count("Poles"), w.Poles.Count), ("Städte", Count("Cities"), w.Cities.Count),
            ("Labore", d.GetProperty("Research").GetProperty("Labs").GetArrayLength(), w.Labs.Count), ("Windräder", d.GetProperty("Parts").GetProperty("Turbines").GetArrayLength(), w.Turbines.Count),
            ("Aufträge", Count("Orders"), w.Orders.Count), ("Baupläne", Count("Blueprints"), w.Blueprints.Count),
            ("Ebenen", d.GetProperty("Realm") is { ValueKind: JsonValueKind.Object } realm ? realm.GetProperty("Boards").EnumerateArray().Count(b => b.ValueKind == JsonValueKind.Object) : 0, w.Realm.Boards.Count()),
        ];
        var lost = kept.Where(k => k.Then != k.Now).Select(k => $"{k.What} {k.Then} statt {k.Now}").ToList();
        check($"Spielstand {name} lädt mit allem, was darin steht", lost.Count == 0, lost.Count == 0 ? $"{w.Belts.Count} Bänder, {w.Realm.Boards.Count()} Ebenen, {w.Money} $" : string.Join(", ", lost));

        for (int i = 0; i < ticks; i++) w.Step();
        string once = SaveGame.Write(w); var again = SaveGame.Read(once);
        bool same = SaveGame.Write(again) == once;
        for (int i = 0; i < ticks; i++) { w.Step(); again.Step(); }
        check($"  und rechnet nach Speichern und Laden genauso weiter ({name})", same && w.Checksum() == again.Checksum() && SaveGame.Write(w) == SaveGame.Write(again), same ? $"{2 * ticks} Schritte" : "schon beim Laden anders");
    }
}
