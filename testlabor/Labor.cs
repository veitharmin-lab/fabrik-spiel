using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;

namespace Fabrik.Testlabor;

// Das Testlabor ohne Anzeige: welche Vorlagen es gibt und wie daraus eine eigene Partie wird. Gehört zum Spiel und zu den Tests (tests labor),
// die Auswahl am Bildschirm ist game/TestlabScreen.cs. Was hier gilt, steht in testlabor/LIESMICH.md.

/// <summary>Ein Text in beiden Sprachen. Steht im Katalog und nicht in sim/texte, damit eine Vorlage aus genau zwei Dingen besteht: Datei und Eintrag.</summary>
public sealed record Words(string De, string En)
{
    public override string ToString() => Languages.Current == Language.German ? De : En;
}

/// <summary>Eine Vorlage: ein gewöhnlicher Spielstand mit einer kurzen Testfrage.</summary>
/// <param name="Datei">Ab testlabor/vorlagen. Was unter einer Versionsnummer liegt, wird nie geändert.</param>
/// <param name="Halt">Nach so vielen Sekunden Spielzeit hält die Partie von selbst an und merkt sich das Ergebnis, so sind zwei Läufe vergleichbar.</param>
/// <param name="Ort">Wohin die Figur gestellt wird. Ohne Angabe steht sie, wo sie im Spielstand steht.</param>
public sealed record LabEntry(string Id, string Datei, string Gruppe, Words Titel, Words Frage, int? Halt = null, int[]? Ort = null);

/// <summary>Was eine Partie ergeben hat, als sie angehalten hat.</summary>
public sealed record LabResult(int Seconds, long Money, long Contracts, long Fines, long Points = 0);

/// <summary>Eine angefangene Partie. Ihr Ordner enthält den Spielstand und diese Angaben in partie.json.</summary>
/// <param name="StartContracts">Was Verträge in der Vorlage schon eingebracht hatten. Zum Ergebnis zählt nur, was danach kommt, ebenso bei den Strafen.</param>
public sealed record LabGame(string Template, string Title, DateTime Begun, long StartTick, long StartContracts, long StartFines, LabResult? Result = null)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Folder { get; init; } = "";
}

public sealed class LabCatalog
{
    sealed record Data(Dictionary<string, Words> Gruppen, LabEntry[] Vorlagen);
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public required string Folder { get; init; }
    public required IReadOnlyDictionary<string, Words> Groups { get; init; }
    public required IReadOnlyList<LabEntry> Entries { get; init; }

    /// <summary>Liest testlabor/katalog.json. Ohne Ordner kein Testlabor, dann null.</summary>
    public static LabCatalog? Load(string folder)
    {
        string path = Path.Combine(folder, "katalog.json");
        if (!File.Exists(path)) return null;
        var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("katalog.json ist leer");
        return new() { Folder = folder, Groups = data.Gruppen, Entries = data.Vorlagen };
    }

    public LabEntry? Find(string id) => Entries.FirstOrDefault(e => e.Id == id);
    public string PathOf(LabEntry e) => Path.Combine(Folder, "vorlagen", e.Datei.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Spielstand für eine neue Partie. Ohne Wünsche ist es die Vorlage Byte für Byte, sonst wäre ein Vergleich zweier Läufe nichts wert.</summary>
    public string Prepare(LabEntry e, out World world, long? money = null, (int x, int y)? at = null)
    {
        string text = File.ReadAllText(PathOf(e));
        world = SaveGame.Read(text);
        if (at == null && e.Ort is [var x, var y]) at = (x, y);
        if (money == null && at == null) return text;
        if (money is { } m) world.Money = m is >= 0 and <= 10_000_000_000 ? m : throw new ArgumentException("Budget: 0 bis 10 Milliarden $");
        if (at is { } p)
        {
            if (p.x < 3 || p.y < 3 || p.x >= world.Width - 3 || p.y >= world.Height - 3) throw new ArgumentException("Der Ort liegt außerhalb der Karte.");
            foreach (var w in world.Helpers.Append<Worker>(world.Player)) (w.X, w.Y, w.PrevX, w.PrevY) = (p.x + 0.5, p.y + 0.5, p.x + 0.5, p.y + 0.5);
        }
        return SaveGame.Write(world);
    }

    /// <summary>Legt unter root einen eigenen Ordner mit einer Kopie an. Die Vorlage und andere Partien bleiben, wie sie sind.</summary>
    /// <param name="save">Wie der Spielstand dieser Version heißt.</param>
    public LabGame Begin(string root, string save, LabEntry e, long? money = null, (int x, int y)? at = null, string? title = null)
    {
        string text = Prepare(e, out var world, money, at);
        Directory.CreateDirectory(root);
        string name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{e.Id}", folder = Path.Combine(root, name);
        for (int i = 2; Directory.Exists(folder); i++) folder = Path.Combine(root, $"{name}-{i}"); // zwei in derselben Sekunde
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, save), text);
        var game = new LabGame(e.Id, string.IsNullOrWhiteSpace(title) ? "" : title.Trim(), DateTime.Now, world.Tick, world.ContractIncome, world.Fines) { Folder = folder };
        Note(game);
        return game;
    }

    public static void Note(LabGame game) => File.WriteAllText(Path.Combine(game.Folder, "partie.json"), JsonSerializer.Serialize(game, Json));

    /// <summary>Alle angefangenen Partien, die zuletzt gespielte zuerst. Was sich nicht lesen lässt, fehlt in der Liste, gelöscht wird nichts.</summary>
    public static List<LabGame> Games(string root, string save)
    {
        var all = new List<(LabGame, DateTime)>();
        if (!Directory.Exists(root)) return [];
        foreach (string folder in Directory.GetDirectories(root))
        {
            string stand = Path.Combine(folder, save);
            try { if (File.Exists(stand) && JsonSerializer.Deserialize<LabGame>(File.ReadAllText(Path.Combine(folder, "partie.json")), Json) is { } g) all.Add((g with { Folder = folder }, File.GetLastWriteTimeUtc(stand))); }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        }
        return [.. all.OrderByDescending(g => g.Item2).ThenByDescending(g => g.Item1.Begun).Select(g => g.Item1)];
    }
}
