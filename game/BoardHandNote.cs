using System.Linq;
using Godot;

namespace Fabrik;

/// <summary>
/// Kleiner Kasten für die Bauleiste und für das Werk in der Hand: höchstens drei Zeilen. Die erste ist groß, die zweite hell, die dritte gedämpft.
/// Er fängt keine Klicks ab und zählt nicht als Kasten über der Karte.
/// </summary>
public partial class BoardNote : PanelContainer
{
    readonly Label _first = new() { ThemeTypeVariation = UiTheme.Name }, _second = new(), _third = new();

    public BoardNote()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Surface, BorderColor = new("5d6a75"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2, ContentMarginLeft = 13, ContentMarginRight = 13, ContentMarginTop = 6, ContentMarginBottom = 9 });
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 0);
        AddChild(box);
        _second.AddThemeColorOverride("font_color", UiTheme.Text);
        foreach (var l in new[] { _first, _second, _third }) box.AddChild(l);
    }

    /// <summary>Was gerade dasteht, für die Prüfung.</summary>
    internal string Words => string.Join("\n", new[] { _first, _second, _third }.Where(l => l.Visible).Select(l => l.Text));

    /// <param name="strong">dritte Zeile hell, weil es gerade an ihr liegt</param>
    public void Write(string first, string second = "", string third = "", bool strong = false)
    {
        Visible = true;
        foreach (var (l, text) in new[] { (_first, first), (_second, second), (_third, third) }) { l.Text = Up(text); l.Visible = text != ""; }
        _third.AddThemeColorOverride("font_color", strong ? UiTheme.Text : UiTheme.Muted);
        Size = GetCombinedMinimumSize();
    }
}
