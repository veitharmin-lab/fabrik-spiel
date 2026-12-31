using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fabrik.Sim;

/// <summary>
/// Das Format des Spielstands: Alte laden, geschrieben wird immer das neueste, und was aus einer neueren Version stammt, wird abgelehnt.
/// Was mit den Dateien geschieht, prüft --playtest=team in game/DevTools.Save.cs. Aufruf: tests spielstand
/// </summary>
static class SaveFormatTests
{
    /// <summary>Alle Felder der obersten Ebene, die Format 2 kennt.</summary>
    static readonly string[] Known = ["Version", "Width", "Height", "Seed", "Tick", "Money", "Earned", "CoalMined", "CoalBurned", "EnergySold", "Levels", "Coal", "Belts", "Miners", "Plants", "Cables",
        "CitySteps", "CityGrowth", "Player", "HelperLevel", "Helpers", "Post", "Orders", "Income", "CityFloors", "CitySites", "Poles", "Mills", "SecondStageSeen", "CoalMilled", "Bar", "Land", "Cities", "Revenue",
        "DustBurned", "ShortSeconds", "ContractRevenue", "ContractBonus", "Fines", "History", "BlueprintsFree", "Blueprints", "Placed", "SurplusRevenue", "LevelBonus", "Research", "Parts", "Realm", "Regions",
        "Rivals", "Energies", "Freight", "Junctions"];

    public static void Run(Checker Check)
    {
        Check("Geschrieben wird Format 2", SaveGame.Version == 2 && NumberOf(SaveGame.Write(new World(64, 40, 7))) == 2, $"{SaveGame.Version}");
        foreach (string name in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "../../../spielstaende"), "*.json").Order(StringComparer.Ordinal))
        {
            string old = File.ReadAllText(name);
            var w = SaveGame.Read(old); string text = SaveGame.Write(w); var again = SaveGame.Read(text);
            bool same = SaveGame.Write(again) == text;
            for (int i = 0; i < 400; i++) { w.Step(); again.Step(); }
            Check($"{Path.GetFileName(name)}: Format {NumberOf(old)} lädt, Format {NumberOf(text)} rechnet genauso weiter", NumberOf(text) == SaveGame.Version && same && w.Checksum() == again.Checksum() && SaveGame.Write(w) == SaveGame.Write(again));
        }

        string good = SaveGame.Write(new World(64, 40, 7));
        // Ein neueres Format darf auch anders gebaut sein, die Meldung muss trotzdem stimmen
        int next = SaveGame.Version + 1;
        foreach (var (what, text) in new[] { ($"Format {next}", With(good, next)), ($"Format {next} mit anders gebauten Feldern", With(good, next).Replace("\"Belts\":[]", "\"Belts\":{\"neu\":1}")), ("Format 999", With(good, 999)) })
            Check($"{what} wird abgelehnt, und es steht da, warum", Refused(text) is InvalidDataException e && e.Message.Contains("neueren Version"), Refused(text)?.Message ?? "geladen");
        foreach (var (what, text) in new[] { ("Format 0", With(good, 0)), ("Format -1", With(good, -1)), ("Ohne Nummer", With(good, null)), ("Eine Nummer als Wort", With(good, "zwei")), ("Leerer Text", ""), ("null", "null"), ("Halber Stand", good[..(good.Length / 2)]), ("Etwas anderes", "[1,2,3]") })
            Check($"{what} wird abgelehnt", Refused(text) is { } e && !e.Message.Contains("neueren Version"), Refused(text)?.Message ?? "geladen");

        var fields = typeof(SaveGame.Data).GetProperties().Select(p => p.Name).ToArray();
        string[] added = [.. fields.Except(Known)], gone = [.. Known.Except(fields)];
        Check("Die Felder im Spielstand sind die von Format 2", added.Length == 0 && gone.Length == 0, added.Length + gone.Length == 0 ? $"{fields.Length} Felder"
            : $"neu: {string.Join(", ", added)}; fehlt: {string.Join(", ", gone)}. Kostet es Fortschritt, wenn eine ältere Version das Feld übergeht und den Stand ohne es zurückschreibt? Dann SaveGame.Version erhöhen. Danach die Liste Known hier anpassen.");
    }

    static int NumberOf(string text) => (int)JsonNode.Parse(text)!["Version"]!;
    static string With(string text, JsonNode? number) { var n = JsonNode.Parse(text)!; if (number == null) n.AsObject().Remove("Version"); else n["Version"] = number; return n.ToJsonString(); }
    static Exception? Refused(string text) { try { SaveGame.Read(text); return null; } catch (Exception e) when (e is InvalidDataException or JsonException) { return e; } }
}
