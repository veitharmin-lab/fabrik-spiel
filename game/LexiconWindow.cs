using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Das Lexikon: links alle Artikel, rechts der gewählte mit Bild, Text, Werten und verwandten Artikeln. Die Artikel stehen in Lexicon.cs.
/// Wer über einen Verweis weiterliest, kommt mit dem Pfeil zurück. Schließen führt dorthin, woher man kam, darum kümmert sich Hud.Lexicon.cs.
/// </summary>
public sealed partial class LexiconWindow : PanelContainer
{
    public required Func<World> Game;
    public required Action Closed;

    const float ListWidth = 280, TextWidth = 780;
    readonly VBoxContainer _list = new(), _page = new();
    readonly ScrollContainer _listScroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, _pageScroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    readonly Dictionary<string, Button> _entries = new();
    readonly Stack<string> _before = new();
    readonly Dictionary<string, Texture2D> _pictures = new();
    Button _back = null!;
    string _listed = "", _written = "";
    string? _open;

    /// <summary>Welcher Artikel gerade offen ist. Nur für Prüfläufe.</summary>
    internal string? Current => Visible ? _open : null;
    internal Rect2 BackRect => Visible && _back.Visible ? _back.GetGlobalRect() : default;
    internal bool PageFits => _page.GetCombinedMinimumSize().X <= _pageScroll.Size.X + 1 && GetParent<Control>().GetGlobalRect().Encloses(GetGlobalRect());

    public override void _Ready()
    {
        Visible = false;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 6);
        AddChild(margin);
        var all = new VBoxContainer();
        all.AddThemeConstantOverride("separation", 12);
        margin.AddChild(all);
        var head = Hud.Head(T("Lexikon"), Closed);
        all.AddChild(head);
        _back = Hud.MakeButton(new Vector2(44, 40));
        (_back.Icon, _back.IconAlignment) = (UiTheme.Picture("zeichen_zurueck"), HorizontalAlignment.Center);
        _back.Pressed += () => { if (_before.TryPop(out var id)) Turn(id); };
        head.AddChild(_back);
        head.MoveChild(_back, 1);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        all.AddChild(body);
        _listScroll.CustomMinimumSize = new Vector2(ListWidth, 0);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _list.AddThemeConstantOverride("separation", 2);
        _listScroll.AddChild(_list);
        body.AddChild(_listScroll);
        // Der Text liegt auf dunklerem Grund, so liest er sich wie eine Seite
        var paper = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        paper.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Sunk, ContentMarginLeft = 24, ContentMarginRight = 14, ContentMarginTop = 18, ContentMarginBottom = 18 });
        body.AddChild(paper);
        _page.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _page.AddThemeConstantOverride("separation", 14);
        _pageScroll.AddChild(_page);
        paper.AddChild(_pageScroll);
    }

    /// <summary>Schlägt einen Artikel auf. Gibt es ihn noch nicht zu lesen, steht der erste da.</summary>
    public void Read(Lexicon.Link link)
    {
        if (!Visible) _before.Clear();
        else if (_open != null && _open != link.Id) _before.Push(_open);
        Visible = true;
        Turn(link.Id);
    }

    void Turn(string id)
    {
        _open = id; _written = "";
        _pageScroll.ScrollVertical = 0;
        Refresh();
        Callable.From(() => { if (_open != null && _entries.TryGetValue(_open, out var b)) _listScroll.EnsureControlVisible(b); }).CallDeferred();
    }

    public override void _Process(double delta) { if (Visible) Refresh(); }

    void Refresh()
    {
        var w = Game();
        var room = GetParent<Control>().Size;
        Size = new Vector2(Math.Min(room.X - 24, ListWidth + TextWidth + 90), Math.Min(room.Y - 24, 820)).Round();
        Position = ((room - Size) / 2).Round();
        var open = Lexicon.All.Where(a => a.Visible(w)).ToList();
        string now = string.Join('|', open.Select(a => a.Id));
        if (now != _listed) { _listed = now; List(open); }
        var article = open.Find(a => a.Id == _open) ?? open[0];
        _open = article.Id;
        foreach (var (id, b) in _entries) b.SetPressedNoSignal(id == _open);
        _back.Visible = _before.Count > 0;
        // Die Werte ändern sich mit Upgrades, während man liest
        var facts = Lexicon.Facts(w, article);
        var text = article.Text(w).Where(t => t != null).Select(t => t!).ToList();
        string shape = $"{_open}|{string.Join('|', text)}|{string.Join('|', facts)}|{now.Length}";
        if (shape != _written) { _written = shape; Write(w, article, text, facts); }
    }

    Texture2D PictureOf(Lexicon.Article a, bool small)
    {
        string key = $"{a.Id}{small}";
        if (!_pictures.TryGetValue(key, out var t)) _pictures[key] = t = a.Building is { } k ? UiTheme.Picture(Catalog.Of(k).Icon) : small ? SmallSign(a.Sign) : UiTheme.Picture(a.Sign);
        return t;
    }

    /// <summary>Jedes Zeichen auf derselben Fläche. Die großen (Abreißen, Kabel, Rohr) stehen dort in einfacher statt doppelter Größe, sonst wären sie abgeschnitten.</summary>
    static Texture2D SmallSign(string name)
    {
        const int wide = 28, high = 24;
        var sign = UiTheme.Picture(name).GetImage(); sign = sign.GetRegion(sign.GetUsedRect());
        if (sign.GetWidth() > wide || sign.GetHeight() > high) sign.Resize(sign.GetWidth() / 2, sign.GetHeight() / 2, Image.Interpolation.Nearest);
        var area = Image.CreateEmpty(wide, high, false, Image.Format.Rgba8);
        area.BlitRect(sign, new Rect2I(Vector2I.Zero, sign.GetSize()), (new Vector2I(wide, high) - sign.GetSize()) / 2);
        return ImageTexture.CreateFromImage(area);
    }

    void List(List<Lexicon.Article> open)
    {
        foreach (var old in _list.GetChildren()) { _list.RemoveChild(old); old.QueueFree(); }
        _entries.Clear();
        string group = "";
        foreach (var a in open)
        {
            if (a.Group() != group)
            {
                var title = new Label { Text = group = a.Group(), ThemeTypeVariation = UiTheme.Need };
                if (_entries.Count > 0) { title.CustomMinimumSize = new Vector2(0, 34); title.VerticalAlignment = VerticalAlignment.Bottom; }
                _list.AddChild(title);
            }
            var b = Entry(a);
            _entries[a.Id] = b;
            _list.AddChild(b);
        }
    }

    Button Entry(Lexicon.Article a)
    {
        var b = Hud.MakeButton(new Vector2(0, 38));
        (b.ToggleMode, b.ThemeTypeVariation, b.Alignment, b.Text, b.Icon, b.ClipText) = (true, UiTheme.ToolButton, HorizontalAlignment.Left, a.Title(), PictureOf(a, true), true);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.AddThemeConstantOverride("icon_max_width", 28);
        b.Pressed += () => Read(a.Id);
        return b;
    }

    void Write(World w, Lexicon.Article a, List<string> text, List<(string word, string value)> facts)
    {
        foreach (var old in _page.GetChildren()) { _page.RemoveChild(old); old.QueueFree(); }
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 18);
        if (a.Building != null) top.AddChild(new TextureRect { Texture = PictureOf(a, false), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        top.AddChild(new Label { Text = a.Title(), ThemeTypeVariation = UiTheme.Title, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _page.AddChild(top);
        foreach (string part in text)
        {
            var p = new Label { Text = part, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            p.AddThemeColorOverride("font_color", UiTheme.Text);
            p.AddThemeFontSizeOverride("font_size", 21);
            p.AddThemeConstantOverride("line_spacing", 5);
            _page.AddChild(p);
        }
        if (facts.Count > 0)
        {
            _page.AddChild(new HSeparator());
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 28);
            grid.AddThemeConstantOverride("v_separation", 2);
            foreach (var (word, value) in facts)
            {
                grid.AddChild(new Label { Text = Up(word) });
                var v = new Label { Text = value, ThemeTypeVariation = UiTheme.Name };
                grid.AddChild(v);
            }
            _page.AddChild(grid);
        }
        var see = a.See.Select(l => Lexicon.Open(w, l)).OfType<Lexicon.Article>().Where(o => o.Id != a.Id).DistinctBy(o => o.Id).ToList();
        if (see.Count == 0) return;
        _page.AddChild(new HSeparator());
        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 8);
        foreach (var o in see) { var b = Entry(o); (b.ToggleMode, b.ThemeTypeVariation, b.ClipText, b.SizeFlagsHorizontal) = (false, "", false, SizeFlags.ShrinkBegin); flow.AddChild(b); }
        _page.AddChild(flow);
    }

    /// <summary>Ein kleiner Knopf mit Buch, überall gleich.</summary>
    public static Button BookButton(Action pressed)
    {
        var b = Hud.MakeButton(new Vector2(44, 40));
        (b.Icon, b.IconAlignment) = (UiTheme.Picture("zeichen_lexikon"), HorizontalAlignment.Center);
        b.Pressed += pressed;
        return b;
    }
}
