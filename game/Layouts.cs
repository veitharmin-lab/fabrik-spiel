using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

/// <summary>
/// Was man sich in der Oberfläche selbst zurechtgelegt hat: welche Anzeigen oben stehen, was in der Bauleiste liegt, welche Gebäude Lieblinge sind, welche Diagramme in einem Fenster stehen.
/// Je Fläche ein Name und eine Liste von Ids. Liegt neben den Einstellungen in ansichten.cfg, damit ältere Versionen, die ihre Einstellungen neu schreiben, nichts davon verlieren.
/// In Prüfläufen ohne Einstellungsdatei bleibt alles im Speicher.
/// </summary>
public static class Layouts
{
    const string Section = "ansichten";
    static readonly Dictionary<string, string[]> All = new();
    static string? _from = "-"; // Einstellungsdatei, zu der das Gelesene gehört
    /// <summary>Zählt bei jeder Änderung hoch, daran erkennen Anzeigen, dass sie sich neu aufbauen müssen.</summary>
    public static int Version { get; private set; }

    static string? File => Settings.FilePath is { } path ? path.GetBaseDir().PathJoin("ansichten.cfg") : null;

    static void Read()
    {
        if (_from == Settings.FilePath) return;
        _from = Settings.FilePath;
        All.Clear(); Version++;
        var file = new ConfigFile();
        if (File == null || file.Load(File) != Error.Ok || !file.HasSection(Section)) return;
        foreach (string board in file.GetSectionKeys(Section))
            if (file.GetValue(Section, board) is { VariantType: Variant.Type.String } v) All[board] = v.AsString().Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
    }

    /// <summary>Was für diese Fläche gewählt ist, null = nie geändert. Unbekannte Ids sortiert aus, wer sie liest.</summary>
    public static IReadOnlyList<string>? Of(string board) { Read(); return All.GetValueOrDefault(board); }

    public static void Set(string board, IEnumerable<string>? ids)
    {
        Read();
        if (ids == null) All.Remove(board); else All[board] = ids.ToArray();
        Version++;
        if (File == null) return;
        var file = new ConfigFile();
        foreach (var (name, list) in All) file.SetValue(Section, name, string.Join(',', list));
        if (file.Save(File) is not Error.Ok and var err) GD.PushWarning($"Ansichten nicht gespeichert: {err}");
    }

    /// <summary>Nummer der gewählten Ansicht einer Fläche, zum Beispiel 0 bis 2.</summary>
    public static int Chosen(string board, int count) => Of(board) is [var one] && int.TryParse(one, out int n) && n >= 0 && n < count ? n : 0;
    public static void Choose(string board, int number) => Set(board, [$"{number}"]);

    /// <summary>Nur für Prüfläufe: alles wie am ersten Tag, ohne etwas zu schreiben.</summary>
    internal static void Forget() { Read(); All.Clear(); Version++; }
    /// <summary>Nur für Prüfläufe: liest die Datei neu, wie nach einem Neustart.</summary>
    internal static void Reread() => _from = "-";
}
