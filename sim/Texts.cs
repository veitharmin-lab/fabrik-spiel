global using static Fabrik.Sim.Texts;
using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Fabrik.Sim;

// Sprache des Spiels. Im Code stehen die deutschen Texte, T("kein Kabel") oder T($"es fehlen {x}"), die englischen in sim/texte/en/*.txt.
// Fehlt eine Übersetzung, erscheint der deutsche Text. Wie man Texte ergänzt, steht in docs/texte.md.
// Übersetzt wird immer erst beim Anzeigen: Kein übersetzter Text darf in den Spielstand oder in World.Checksum.

public enum Language : byte { German, English }

/// <summary>Nur die eine Funktion, damit sie überall als T(...) bereitsteht.</summary>
public static class Texts
{
    /// <summary>Der Text in der eingestellten Sprache.</summary>
    /// <param name="use">Unterscheidet gleich geschriebene Texte, die auf Englisch verschieden heißen: T("Spiegel") und T("Spiegel", "viele")</param>
    public static string T(string german, string? use = null) => Languages.Current == Language.German || german.Length == 0 ? german : Languages.Find(use == null ? german : $"{german} [{use}]") ?? german;

    /// <summary>Dasselbe mit Werten darin. Der Schlüssel ist der Text mit {0}, {1} und so weiter, samt Zahlenformat.</summary>
    public static string T(ref TextHandler german) => german.Finish();
}

/// <summary>Setzt $"..." zusammen: auf Deutsch geradewegs den Text, sonst Schlüssel und Werte.</summary>
[InterpolatedStringHandler]
public ref struct TextHandler
{
    DefaultInterpolatedStringHandler _text; // deutscher Text oder Schlüssel
    readonly object?[]? _values;
    int _count;

    public TextHandler(int literalLength, int formattedCount)
    {
        _values = Languages.Current == Language.German ? null : new object?[formattedCount];
        _text = _values == null ? new(literalLength, formattedCount) : new(literalLength + 4 * formattedCount, 0, CultureInfo.InvariantCulture);
    }

    public void AppendLiteral(string s) => _text.AppendLiteral(s);
    public void AppendFormatted<V>(V value) { if (_values == null) _text.AppendFormatted(value); else Hole(value, 0, null); }
    public void AppendFormatted<V>(V value, string? format) { if (_values == null) _text.AppendFormatted(value, format); else Hole(value, 0, format); }
    public void AppendFormatted<V>(V value, int alignment) { if (_values == null) _text.AppendFormatted(value, alignment); else Hole(value, alignment, null); }
    public void AppendFormatted<V>(V value, int alignment, string? format) { if (_values == null) _text.AppendFormatted(value, alignment, format); else Hole(value, alignment, format); }

    void Hole(object? value, int alignment, string? format)
    {
        _values![_count] = value;
        _text.AppendLiteral("{"); _text.AppendFormatted(_count++);
        if (alignment != 0) { _text.AppendLiteral(","); _text.AppendFormatted(alignment); }
        if (format != null) { _text.AppendLiteral(":"); _text.AppendLiteral(format); }
        _text.AppendLiteral("}");
    }

    internal string Finish()
    {
        string text = _text.ToStringAndClear();
        return _values == null ? text : string.Format(TextFormat.Now, Languages.Find(text) ?? text, _values);
    }
}

/// <summary>
/// Zahlen wie in der eingestellten Sprache, dazu Formate nur für Übersetzungen:
/// {0:low} beginnt klein, {0:cap} groß, {0:?town|towns} wählt nach der Zahl Einzahl oder Mehrzahl.
/// </summary>
sealed class TextFormat : IFormatProvider, ICustomFormatter
{
    public static readonly TextFormat Now = new();
    public object? GetFormat(Type? type) => type == typeof(ICustomFormatter) ? this : CultureInfo.CurrentCulture.GetFormat(type!);
    public string Format(string? format, object? value, IFormatProvider? provider)
    {
        string plain = value as string ?? "";
        if (format == "low") return plain.Length > 1 && char.IsUpper(plain[1]) ? plain : char.ToLower(plain.FirstOrDefault('\0')) is not '\0' and var c ? c + plain[1..] : ""; // „MW“ und „VIP“ bleiben groß
        if (format == "cap") return plain.Length > 0 ? char.ToUpper(plain[0]) + plain[1..] : "";
        if (format is ['?', .. var words])
        {
            bool one = value is string s ? s == "1" : Convert.ToDouble(value, CultureInfo.InvariantCulture) == 1;
            int cut = words.IndexOf('|');
            return one ? words[..cut] : words[(cut + 1)..];
        }
        return value is IFormattable f ? f.ToString(format, CultureInfo.CurrentCulture) : value?.ToString() ?? "";
    }
}

/// <summary>Welche Sprache gilt, und woher die Übersetzungen kommen.</summary>
public static class Languages
{
    public static Language Current { get; private set; } = Language.German;
    /// <summary>Kürzel wie im Startparameter --sprache=en und in der Einstellungsdatei.</summary>
    public static readonly (Language Language, string Id, string Name, string Culture)[] All = [(Language.German, "de", "Deutsch", "de-DE"), (Language.English, "en", "English", "en-US")];

    static Dictionary<string, string> _table = new();
    static readonly HashSet<string> _missing = new();
    /// <summary>Alles, wonach vergeblich gesucht wurde. Nur zum Prüfen.</summary>
    public static IReadOnlyCollection<string> Missing { get { lock (_missing) return _missing.ToArray(); } }

    /// <summary>Stellt Texte und Zahlen um: „1.840,5“ oder „1,840.5“.</summary>
    public static void Use(Language language)
    {
        var (_, id, _, culture) = All[(int)language];
        if (language != Language.German) _table = Read(id);
        Current = language;
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = new(culture);
    }

    public static Language? Parse(string? id) { foreach (var l in All) if (l.Id == id) return l.Language; return null; }

    internal static string? Find(string key)
    {
        if (_table.TryGetValue(key, out var text)) return text;
        if (key.Any(char.IsLetter)) lock (_missing) _missing.Add(key);
        return null;
    }

    /// <summary>
    /// Alle Dateien einer Sprache. Je Text zwei Zeilen, die deutsche und darunter die übersetzte mit „= “ davor. # am Anfang ist eine Bemerkung.
    /// „·“ am Anfang oder Ende steht für ein Leerzeichen, das man sonst nicht sähe, \n für einen Umbruch.
    /// </summary>
    public static Dictionary<string, string> Read(string id)
    {
        var table = new Dictionary<string, string>();
        var here = typeof(Languages).Assembly;
        foreach (string file in here.GetManifestResourceNames().Where(n => n.StartsWith($"texte/{id}/")).Order(StringComparer.Ordinal))
        {
            using var reader = new StreamReader(here.GetManifestResourceStream(file)!, Encoding.UTF8);
            string? key = null;
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                if (!line.StartsWith("= ")) key = Plain(line);
                else if (key != null) { table[key] = Plain(line[2..]); key = null; }
            }
        }
        return table;
    }

    static string Plain(string line)
    {
        line = line.Replace("\\n", "\n");
        if (line.StartsWith('·')) line = " " + line[1..];
        return line.EndsWith('·') ? line[..^1] + " " : line;
    }
}

/// <summary>Feste Liste deutscher Texte, beim Lesen übersetzt. Für Namen, die in einer Tabelle stehen: die Sprache kann sich ändern, die Tabelle entsteht nur einmal.</summary>
[CollectionBuilder(typeof(TextList), nameof(Of))]
public sealed class TextList : IReadOnlyList<string>
{
    readonly string[] _german;
    TextList(string[] german) => _german = german;
    public static TextList Of(ReadOnlySpan<string> german) => new(german.ToArray());
    public int Count => _german.Length;
    public string this[int i] => T(_german[i]);
    public IEnumerator<string> GetEnumerator() => _german.Select(g => T(g)).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
