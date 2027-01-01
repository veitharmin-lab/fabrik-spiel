using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

// Hält die Texte des Spiels zweisprachig. Anleitung in docs/texte.md.
//   setzen    legt T(...) um jeden Text im Code, für den es in sim/texte/en eine Übersetzung gibt
//   nehmen    nimmt sie wieder weg, um einen Zweig von davor einzumischen, siehe einmischen.sh
//   pruefen   nennt Texte ohne Übersetzung, Übersetzungen ohne Text und falsche Platzhalter
//   liste     alle Zeichenketten als Tabelle, zum Suchen
// Ob etwas ein Text für Spieler ist, entscheidet die Übersetzung. Kürzel, Bildnamen und Farben haben keine und bleiben, wie sie sind.

string mode = args.FirstOrDefault() ?? "pruefen", root = Up(Directory.GetCurrentDirectory()); // dazu "leise" oder "offen"
var english = Table.Read(Path.Combine(root, "sim/texte/en"));
int trouble = 0;
var used = new HashSet<string>();
var missing = new SortedDictionary<string, string>(StringComparer.Ordinal);
int set = 0, tables = 0;

foreach (string file in new[] { "game", "sim" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(root, d), "*.cs", SearchOption.AllDirectories)).Where(f => !Regex.IsMatch(f, "/(obj|bin)/")).Order(StringComparer.Ordinal))
{
    string name = Path.GetRelativePath(root, file), code = File.ReadAllText(file);
    if (Rules.Skip.IsMatch(name) && mode != "liste") continue;
    var tree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview));
    var changes = new List<TextChange>();
    foreach (var n in tree.GetRoot().DescendantNodes())
    {
        if (KeyOf(n) is not { } key) continue;
        string at = $"{name}:{tree.GetLineSpan(n.Span).StartLinePosition.Line + 1}", from = Consumer(n);
        if (mode == "liste") { if (key.Any(c => char.IsLetter(c) || c is '%' or '$')) Console.WriteLine($"{at}\t{from}\t{key.Replace("\n", "\\n")}"); continue; }
        if (Wrapped(n) is { } call)
        {
            if (mode == "nehmen" && call.ArgumentList.Arguments.Count == 1) { changes.Add(new(new(call.SpanStart, n.SpanStart - call.SpanStart), "")); changes.Add(new(new(n.Span.End, call.Span.End - n.Span.End), "")); set++; }
            if (call.ArgumentList.Arguments is [_, { Expression: LiteralExpressionSyntax use }]) key += $" [{use.Token.ValueText}]";
            used.Add(key);
            if (!english.ContainsKey(key) && key.Any(char.IsLetter)) missing.TryAdd(key, at);
            continue;
        }
        if (Rules.Never.IsMatch(from) || InAttributeOrConst(n)) continue;
        bool known = english.ContainsKey(key);
        if (known) used.Add(key);
        if (InTable(n)) { if (known) tables++; else if (Rules.LooksGerman(key)) missing.TryAdd(key, at); continue; } // wird beim Lesen übersetzt
        if (!known) { if (Rules.LooksGerman(key)) missing.TryAdd(key, at); continue; }
        if (mode == "setzen")
        {
            string t = n.Ancestors().Any(a => a is MethodDeclarationSyntax { TypeParameterList: { } p } && p.Parameters.Any(q => q.Identifier.Text == "T")) ? "Texts.T(" : "T(";
            changes.Add(new(new(n.SpanStart, 0), t)); changes.Add(new(new(n.Span.End, 0), ")"));
            set++;
        }
        else if (args.Contains("offen")) Console.WriteLine($"ohne Klammer  {at}  {key.Replace("\n", "\\n")}");
    }
    if (changes.Count > 0) File.WriteAllText(file, SourceText.From(code).WithChanges(changes.Select((c, i) => (c, i)).OrderBy(x => x.c.Span.Start).ThenBy(x => Order(changes, x.i)).Select(x => x.c)).ToString());
}
if (mode == "liste") return 0;
if (mode is "setzen" or "nehmen") Console.WriteLine($"{set} Texte {(mode == "setzen" ? "eingeklammert" : "ohne Klammer")}");
if (mode == "nehmen") return 0;

// Ortsnamen und Teile davon stehen im Code als Bausteine
foreach (string part in english.Keys.Where(k => k.StartsWith('-') || k.EndsWith('-'))) used.Add(part);
foreach (var (key, at) in missing) Tell($"ohne Übersetzung  {at}  {key.Replace("\n", "\\n")}");
foreach (string key in english.Keys.Where(k => !used.Contains(k)).Order(StringComparer.Ordinal)) Tell($"ohne Text im Code  {key.Replace("\n", "\\n")}");
foreach (var (key, text) in english)
{
    int[] Holes(string s) => Regex.Matches(s, @"\{(\d+)").Select(m => int.Parse(m.Groups[1].Value)).Distinct().Order().ToArray();
    var (a, b) = (Holes(key), Holes(text));
    if (b.Except(a).Any()) Tell($"Platzhalter zu viel  {key} = {text}");
    else if (a.Except(b).Any() && !args.Contains("leise")) Console.WriteLine($"(Platzhalter fehlt  {key} = {text})");
    if (key.Count(c => c == '\n') != text.Count(c => c == '\n')) Tell($"Umbruch fehlt  {key.Replace("\n", "\\n")}");
    if (Regex.IsMatch(text, "[äöüßÄÖÜ„]")) Tell($"noch deutsch  {text}");
}
Console.WriteLine($"{english.Count} Übersetzungen, {tables} davon in festen Tabellen, {trouble} offen");
return trouble == 0 ? 0 : 1;

void Tell(string line) { Console.WriteLine(line); trouble++; }

// Gleiche Stelle: Was weiter außen steht, öffnet zuerst und schließt zuletzt
static int Order(List<TextChange> all, int i) => all[i].NewText == ")" ? -1000000 + all.Count - i : i;

static string Up(string from) { for (var d = new DirectoryInfo(from); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "Fabrik.csproj"))) return d.FullName; return from; }

static string? KeyOf(SyntaxNode n)
{
    if (n is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression)) return l.Token.ValueText;
    if (n is not InterpolatedStringExpressionSyntax i) return null;
    var b = new StringBuilder(); int hole = 0;
    foreach (var c in i.Contents) if (c is InterpolatedStringTextSyntax t) b.Append(t.TextToken.ValueText); else if (c is InterpolationSyntax x) b.Append('{').Append(hole++).Append(x.AlignmentClause).Append(x.FormatClause).Append('}');
    return b.ToString();
}

static InvocationExpressionSyntax? Wrapped(SyntaxNode n) => n.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } list } a && list.Arguments[0] == a && call.Expression.ToString() is "T" or "Texts.T" ? (InvocationExpressionSyntax)n.Parent!.Parent!.Parent! : null;

static bool InAttributeOrConst(SyntaxNode n) => n.Ancestors().Any(a => a is AttributeSyntax or ParameterSyntax or ConstantPatternSyntax or CaseSwitchLabelSyntax || a is FieldDeclarationSyntax f && f.Modifiers.Any(SyntaxKind.ConstKeyword) || a is LocalDeclarationStatementSyntax d && d.IsConst)
    || n.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } list } && call.Expression.ToString() is "T" or "Texts.T"; // zweites Wort in T("Mast", "Fernleitung")

// Feste Tabellen entstehen nur einmal. Stünde dort T(...), bliebe die Sprache vom Start stehen
static bool InTable(SyntaxNode n)
{
    foreach (var a in n.Ancestors())
    {
        if (a is LambdaExpressionSyntax or AccessorDeclarationSyntax or ArrowExpressionClauseSyntax or MethodDeclarationSyntax) return false;
        if (a is FieldDeclarationSyntax f) return f.Modifiers.Any(SyntaxKind.StaticKeyword);
        if (a is PropertyDeclarationSyntax p) return p.Modifiers.Any(SyntaxKind.StaticKeyword);
    }
    return false;
}

/// Wer den Text bekommt: die nächste Methode, Zuweisung oder Tabelle darum herum
static string Consumer(SyntaxNode n)
{
    var self = n;
    for (var p = n.Parent; p != null; n = p, p = p.Parent)
        switch (p)
        {
            case ArgumentListSyntax or ArgumentSyntax or ParenthesizedExpressionSyntax or ConditionalExpressionSyntax or InitializerExpressionSyntax or CollectionExpressionSyntax or ExpressionElementSyntax or SwitchExpressionArmSyntax or SwitchExpressionSyntax or EqualsValueClauseSyntax or ArrowExpressionClauseSyntax or TupleExpressionSyntax or BracketedArgumentListSyntax: continue;
            case InvocationExpressionSyntax v: return "()" + Last(v.Expression);
            case ObjectCreationExpressionSyntax o: return "new " + o.Type;
            case ImplicitObjectCreationExpressionSyntax: return "new";
            case ElementAccessExpressionSyntax e: return "[]" + Last(e.Expression);
            case AssignmentExpressionSyntax a: return "=" + Last(a.Left);
            case BinaryExpressionSyntax b when b.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression: return "==";
            case BinaryExpressionSyntax: continue;
            case ThrowExpressionSyntax or ThrowStatementSyntax: return "throw";
            case ConstantPatternSyntax or CaseSwitchLabelSyntax: return "Muster";
            case VariableDeclaratorSyntax d: return "var " + d.Identifier;
            case InterpolationSyntax: return "{}";
            case ReturnStatementSyntax: return "return";
            case MethodDeclarationSyntax m: return "=>" + m.Identifier;
            case PropertyDeclarationSyntax m: return "=>" + m.Identifier;
            case LocalFunctionStatementSyntax m: return "=>" + m.Identifier;
            case LambdaExpressionSyntax: return "Lambda";
            default: return p.Kind().ToString();
        }
    return "?";
    static string Last(ExpressionSyntax e) => e switch { MemberAccessExpressionSyntax m => m.Name.Identifier.Text, MemberBindingExpressionSyntax m => m.Name.Identifier.Text, SimpleNameSyntax s => s.Identifier.Text, _ => e.ToString() };
}

static class Rules
{
    /// Prüfläufe suchen Knöpfe nach dem deutschen Text und laufen immer auf Deutsch, die anderen enthalten nur Bildnamen und Kürzel
    public static readonly Regex Skip = new(@"DevTools|Probe|RealmCheck|MapCheck|CityLayoutCheck|SaveCheck|History|Atlas|UiTheme|(?<!Rivals)Art\.cs|CityShapes|LandStyle|CityLook|RegionGround|Daylight|StartPicture|sim/Texts|sim/Save\.cs|SaveFile|Sounds\.cs|BoardGenerator");
    /// Hier ist es nie ein Text: Vergleiche, Knotennamen, Design, Dateien, Meldungen für Entwickler
    public static readonly Regex Never = new(@"^(==|=>OldName|\(\)Replace|Muster|throw|=Name|new (Color|\w*Exception|System\S*|FileStream)|\[\]\S*args|\(\)(Picture|AddWindow|FindChildren|FindChild|AddTheme\w+|SetShaderParameter|Load\w*|Print\w*|Push\w+|StartsWith|EndsWith|Contains|Get\w+|Has\w+|Set\w+|TryGet\w+|TweenProperty|Remove\w*Override|GlobalizePath|FileExists|Combine|ReadImage|WriteAllText|Named|Values|Mean|Most|Sum|TotalOf|Binned|PerMinute))$");
    static readonly Regex Id = new(@"^([a-z0-9]*(_[a-z{}0-9]*)+|[a-z]+\.[a-z{}0-9.]*|[0-9a-f]{6}|[a-zäöüß]+|(res|user)://.*|--\S+|[A-Z][a-z]*\.\S+|[kMGT]W|kg/s|de-DE|kraftwerk[23]|bauplan3|\?KGOE|\.o,f\^Md\*)$"); // Kürzel, Dateinamen, Einheiten
    public static bool LooksGerman(string s) => Regex.Replace(s, @"\{[^}]*\}", "") is var t && Regex.IsMatch(t, @"\p{L}{2}|[%$]") && !Id.IsMatch(s) || s.Contains(' ') && Regex.IsMatch(t, @"\p{L}{2}");
}

static class Table
{
    /// Dasselbe Format wie Languages.Read in sim/Texts.cs
    public static Dictionary<string, string> Read(string folder)
    {
        var table = new Dictionary<string, string>();
        if (!Directory.Exists(folder)) return table;
        foreach (string file in Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal))
        {
            string? key = null; int at = 0;
            foreach (string line in File.ReadLines(file))
            {
                at++;
                if (line.Length == 0 || line[0] == '#') continue;
                if (!line.StartsWith("= ")) { if (key != null) Console.WriteLine($"Zeile ohne Übersetzung: {Path.GetFileName(file)}:{at - 1}"); key = Plain(line); }
                else if (key != null) { if (!table.TryAdd(key, Plain(line[2..]))) Console.WriteLine($"doppelt: {Path.GetFileName(file)}:{at} {key}"); key = null; }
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
