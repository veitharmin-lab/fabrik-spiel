using System.Text.Json;
using Fabrik.Sim;

/// <summary>
/// Echte Spielstände aus jeder ausgelieferten Version (spielstaende/alt und die von 0.8 bis 0.11 daneben) und späte Stände mit Land, Kontinent und Planet
/// (spielstaende/ebenen). Nichts darf beim Laden verloren gehen, und nach dem Speichern und Laden geht es genauso weiter.
/// </summary>
static class StandTests
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "../../../spielstaende");
    /// <summary>Weitere Stände liegen nur im Projektordner. Fehlt er, laufen die aus dem Repository allein.</summary>
    const string More = "/mnt/project-files/ebenen/staende";

    /// <summary>Alle Stände mit Karten: die aus dem Repository immer, die übrigen, wenn der Projektordner da ist.</summary>
    public static IEnumerable<(string Name, string Text)> Late()
    {
        foreach (string file in Directory.GetFiles(Path.Combine(Folder, "ebenen"), "*.json").Order(StringComparer.Ordinal)) yield return (Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
        if (!Directory.Exists(More)) { Console.WriteLine($"       {More} fehlt, geprüft werden nur die Stände aus dem Repository"); yield break; }
        foreach (string file in Directory.GetFiles(More, "*.json").Order(StringComparer.Ordinal)) yield return (Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
    }

    public static void Run(Checker check)
    {
        string[] versions = ["0.2", "0.3", "0.4", "0.5", "0.6", "0.7", "0.8", "0.9", "0.10", "0.11", "0.12"];
        foreach (string v in versions)
        {
            string old = Path.Combine(Folder, "alt", v + ".json");
            One(check, $"aus {v}", File.ReadAllText(File.Exists(old) ? old : Path.Combine(Folder, v + ".json")), 2_000);
        }
        foreach (string file in Directory.GetFiles(Path.Combine(Folder, "ebenen"), "*.json").Order(StringComparer.Ordinal)) One(check, Path.GetFileNameWithoutExtension(file), File.ReadAllText(file), 600);
    }

    static void One(Checker check, string name, string text, int ticks)
    {
        using var raw = JsonDocument.Parse(text); var d = raw.RootElement;
        var w = SaveGame.Read(text);
        int Count(string list) => d.TryGetProperty(list, out var l) && l.ValueKind == JsonValueKind.Array ? l.GetArrayLength() : 0;
        (string What, long Then, long Now)[] kept =
        [
            ("Zeit", d.GetProperty("Tick").GetInt64(), w.Tick), ("Geld", d.GetProperty("Money").GetInt64(), w.Money), ("verdient", d.GetProperty("Earned").GetInt64(), w.Earned),
            ("Bänder", Count("Belts"), w.Belts.Count), ("Minen", Count("Miners"), w.Miners.Count), ("Kraftwerke", Count("Plants"), w.Plants.Count), ("Kabel", Count("Cables"), w.Cables.Count),
            ("Mühlen", Count("Mills"), w.Mills.Count), ("Masten", Count("Poles"), w.Poles.Count), ("Städte", Math.Max(1, Count("Cities")), w.Cities.Count),
            ("Ebenen", d.TryGetProperty("Realm", out var realm) && realm.ValueKind == JsonValueKind.Object ? realm.GetProperty("Boards").EnumerateArray().Count(b => b.ValueKind == JsonValueKind.Object) : 0, w.Realm.Boards.Count()),
        ];
        var lost = kept.Where(k => k.Then != k.Now).Select(k => $"{k.What} {k.Then} statt {k.Now}").ToList();
        check($"Spielstand {name} lädt mit allem, was darin steht", lost.Count == 0, lost.Count == 0 ? $"{w.Belts.Count} Bänder, {w.Realm.Boards.Count()} Ebenen, {w.Money} $" : string.Join(", ", lost));

        for (int i = 0; i < ticks; i++) w.Step();
        string once = SaveGame.Write(w); var again = SaveGame.Read(once);
        bool same = SaveGame.Write(again) == once;
        for (int i = 0; i < ticks; i++) { w.Step(); again.Step(); }
        check($"  und rechnet nach Speichern und Laden genauso weiter ({name})", same && SaveGame.Write(w, false) == SaveGame.Write(again, false), same ? $"{2 * ticks} Schritte" : "schon beim Laden anders");
    }
}
