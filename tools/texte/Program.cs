using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var root = args[0];
foreach (var file in new[] { "game", "sim" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(root, d), "*.cs", SearchOption.AllDirectories)).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")).Order(StringComparer.Ordinal))
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview));
    foreach (var n in tree.GetRoot().DescendantNodes())
    {
        string key;
        if (n is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.StringLiteralExpression)) key = l.Token.ValueText;
        else if (n is InterpolatedStringExpressionSyntax i)
        {
            var b = new StringBuilder(); int h = 0;
            foreach (var c in i.Contents) if (c is InterpolatedStringTextSyntax t) b.Append(t.TextToken.ValueText); else if (c is InterpolationSyntax x) b.Append('{').Append(h++).Append(x.AlignmentClause).Append(x.FormatClause).Append('}');
            key = b.ToString();
        }
        else continue;
        if (!key.Any(char.IsLetter)) { if (n is not InterpolatedStringExpressionSyntax) continue; }
        var line = tree.GetLineSpan(n.Span).StartLinePosition.Line + 1;
        var member = n.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        string where = member switch { FieldDeclarationSyntax f => (f.Modifiers.Any(SyntaxKind.ConstKeyword) ? "const " : f.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : "field ") + f.Declaration.Variables[0].Identifier, MethodDeclarationSyntax m => m.Identifier.Text, PropertyDeclarationSyntax p => (p.Initializer != null && p.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : "") + p.Identifier.Text, null => "?", _ => member.Kind().ToString() };
        Console.WriteLine(string.Join('\t', Path.GetRelativePath(root, file), line, where, n.Parent!.Kind(), n.Parent.Parent?.Kind(), key.Replace("\n", "\\n")));
    }
}
