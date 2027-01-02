using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

/// <summary>Ein Diagramm, das man sich hinstellen kann.</summary>
/// <param name="Id">Steht in den Einstellungen, nie ändern</param>
/// <param name="Name">kurz, für den Knopf</param>
/// <param name="Title">steht über dem Diagramm</param>
/// <param name="Exists">Erst wenn es dazu etwas zu sehen gibt</param>
public sealed record ChartModule(string Id, string Name, string Title, Action<ChartCard> Fill, Func<bool>? Exists = null);

/// <summary>Eine Karte: Überschrift mit Knöpfen zum Verschieben und Ausblenden, das Diagramm, darunter ein Satz, was es aussagt.</summary>
public sealed partial class ChartCard : Control
{
    public readonly Chart Chart = new() { Compact = true, NamesAtEnd = false };
    public readonly PairChart Pairs = new() { Visible = false };
    readonly Label _title, _caption, _empty;
    internal readonly Button Left, Right, Away;
    const float HeadHeight = 32;
    float _foot = 48;
    /// <summary>So hoch muss der Platz unter dem Bild sein, damit der ganze Satz passt. Die Karten nebeneinander bekommen alle denselben, sonst stünden die Bilder verschieden hoch.</summary>
    internal float Foot { get => _foot; set { if (_foot == value) return; _foot = value; Place(); QueueRedraw(); } }
    internal float FootNeeded => Empty != null || Caption == "" ? 0 : 8 + UiTheme.Medium.GetMultilineStringSize(Caption, HorizontalAlignment.Left, Size.X - 4, 16).Y;

    public ChartCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_title = Words(18, UiTheme.Text, UiTheme.SemiBold)); _title.ClipText = true;
        AddChild(Chart); AddChild(Pairs);
        AddChild(_empty = Words(17, UiTheme.Muted, UiTheme.Medium)); _empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        (_empty.HorizontalAlignment, _empty.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        AddChild(_caption = Words(16, UiTheme.Text, UiTheme.Medium)); _caption.AutowrapMode = TextServer.AutowrapMode.WordSmart; _caption.AddThemeConstantOverride("line_spacing", 0);
        Button Small(string text, string tip)
        {
            var b = new Button { Text = text, Flat = true, FocusMode = FocusModeEnum.None, TooltipText = tip, Size = new Vector2(28, 28) };
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(state, new StyleBoxFlat { BgColor = state is "hover" or "pressed" ? new("3a434c") : new(0, 0, 0, 0) });
            b.AddThemeFontSizeOverride("font_size", 22);
            b.AddThemeColorOverride("font_color", UiTheme.Muted); b.AddThemeColorOverride("font_hover_color", UiTheme.Text); b.AddThemeColorOverride("font_disabled_color", new("4a555f"));
            AddChild(b);
            return b;
        }
        (Left, Right, Away) = (Small("‹", T("Nach links schieben")), Small("›", T("Nach rechts schieben")), Small("×", T("Ausblenden")));
        Resized += Place;
    }

    static Label Words(int size, Color c, Font font)
    {
        var l = new Label { MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c);
        return l;
    }

    void Place()
    {
        (_title.Position, _title.Size) = (new(2, 2), new(Math.Max(20, Size.X - 96), HeadHeight - 6));
        (Left.Position, Right.Position, Away.Position) = (new(Size.X - 88, 0), new(Size.X - 59, 0), new(Size.X - 30, 0));
        var at = new Rect2(0, HeadHeight, Size.X, Math.Max(40, Size.Y - HeadHeight - Foot));
        foreach (var c in new Control[] { Chart, Pairs }) (c.Position, c.Size) = (at.Position, at.Size);
        (_empty.Position, _empty.Size) = (at.Position + new Vector2(20, 10), at.Size - new Vector2(40, 20));
        (_caption.Position, _caption.Size) = (new(2, Size.Y - Foot + 4), new(Size.X - 4, Foot - 4));
    }

    public string Title { set => _title.Text = value; }
    /// <summary>Ein Satz, was das Diagramm aussagt.</summary>
    public string Caption { get => _caption.Text; set => _caption.Text = Units.Together(value); }
    /// <summary>Warum es hier nichts zu sehen gibt. Steht dann statt des Diagramms da, leere Achsen sähen nach null aus.</summary>
    public string? Empty { get; set; }

    internal void Fill(ChartModule m)
    {
        (Empty, Caption, Title, Pairs.Visible) = (null, "", m.Title, false);
        m.Fill(this);
        Chart.Visible = Empty == null && !Pairs.Visible; Pairs.Visible &= Empty == null;
        (_empty.Visible, _empty.Text) = (Empty != null, Units.Together(Empty ?? ""));
        if (Chart.Visible) Chart.Update();
        if (Pairs.Visible) Pairs.QueueRedraw();
        QueueRedraw();
    }

    public override void _Draw() => DrawRect(new Rect2(0, HeadHeight - 2, Size.X, Math.Max(40, Size.Y - HeadHeight - Foot) + 4), new Color("14181d"));
}

/// <summary>
/// Mehrere Diagramme nebeneinander, einzeln an und aus, Reihenfolge frei. Auswahl und Reihenfolge stehen in den Einstellungen und gelten für alle Spielstände.
/// </summary>
public sealed partial class ChartBoard : VBoxContainer
{
    readonly string _key;
    readonly ChartModule[] _all;
    string[] _standard;
    readonly Dictionary<string, Button> _chips = [];
    readonly Dictionary<string, ChartCard> _cards = [];
    readonly Control _area = new() { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    readonly ScrollContainer _scroll;
    readonly Label _none;
    /// <summary>Die Knopfreihe, hier kann noch etwas dazu.</summary>
    public readonly HBoxContainer Bar = new() { MouseFilter = MouseFilterEnum.Ignore };
    List<string> _chosen;
    const float Gap = 14, MinWidth = 330, MinHeight = 240;

    /// <param name="key">Name in den Einstellungen</param>
    /// <param name="standard">was dasteht, solange niemand etwas ändert</param>
    public ChartBoard(string key, IEnumerable<ChartModule> all, params string[] standard)
    {
        (_key, _all, _standard) = (key, all.ToArray(), standard);
        _chosen = [];
        AddThemeConstantOverride("separation", 10);
        SizeFlagsVertical = SizeFlags.ExpandFill; MouseFilter = MouseFilterEnum.Ignore;
        Bar.AddThemeConstantOverride("separation", 6);
        AddChild(Bar);
        foreach (var m in _all)
        {
            var b = Chip(m.Name);
            b.TooltipText = T("Diagramm ein- oder ausblenden");
            b.Pressed += () => Toggle(m.Id);
            _chips[m.Id] = b; Bar.AddChild(b);
        }
        Bar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        _scroll.AddChild(_area);
        _area.AddChild(_none = new Label { Position = new(4, 20), MouseFilter = MouseFilterEnum.Ignore });
        _none.AddThemeColorOverride("font_color", UiTheme.Muted);
        _scroll.Resized += () => { Place(); Fit(); };
        Recall();
    }

    public static Button Chip(string text)
    {
        var b = new Button { Text = text, ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        StyleBoxFlat Box(Color ground, Color edge) => new() { BgColor = ground, BorderColor = edge, BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 2, ContentMarginBottom = 2 };
        b.AddThemeStyleboxOverride("normal", Box(new("20262c"), new("3a434c"))); b.AddThemeStyleboxOverride("hover", Box(new("2e3740"), new("5d6a75")));
        b.AddThemeStyleboxOverride("pressed", Box(new("465866"), new("d5d3c8"))); b.AddThemeStyleboxOverride("hover_pressed", Box(new("4f6473"), new("f4f1e6")));
        b.AddThemeFontSizeOverride("font_size", 17);
        b.AddThemeColorOverride("font_color", UiTheme.Muted);
        foreach (var state in new[] { "hover", "pressed", "hover_pressed" }) b.AddThemeColorOverride($"font_{state}_color", UiTheme.Text);
        return b;
    }

    /// <summary>Was gerade dasteht, von links nach rechts.</summary>
    public IReadOnlyList<string> Chosen => _chosen;
    public int Shown => Seen.Count();
    IEnumerable<string> Seen => _chosen.Where(id => _all.First(m => m.Id == id) is { Exists: var ok } && (ok == null || ok()));

    /// <summary>Was dasteht, solange niemand etwas geändert hat.</summary>
    public string[] Standard { set { if (_standard.SequenceEqual(value)) return; _standard = value; Recall(); } }

    void Recall()
    {
        if (Settings.ChartsOf(_key) is not { } saved) { _chosen = [.. _standard]; return; }
        _chosen = saved.Split(',').Where(id => _all.Any(m => m.Id == id)).Distinct().ToList(); // was es nicht mehr gibt, fällt weg
    }

    void Change(Action what) { what(); Settings.SetCharts(_key, string.Join(",", _chosen)); Refresh(); }
    void Toggle(string id) => Change(() => { if (!_chosen.Remove(id)) _chosen.Add(id); });
    /// <summary>Tauscht mit dem Nachbarn, der wirklich zu sehen ist.</summary>
    void Move(string id, int by)
    {
        var shown = Seen.ToList(); int at = shown.IndexOf(id) + by;
        if (at < 0 || at >= shown.Count) return;
        Change(() => { int a = _chosen.IndexOf(id), b = _chosen.IndexOf(shown[at]); (_chosen[a], _chosen[b]) = (_chosen[b], _chosen[a]); });
    }

    /// <summary>Nach jeder Änderung der Daten aufrufen.</summary>
    public void Refresh()
    {
        var shown = Seen.ToList();
        foreach (var m in _all) { _chips[m.Id].Visible = m.Exists == null || m.Exists(); _chips[m.Id].SetPressedNoSignal(_chosen.Contains(m.Id)); }
        foreach (var (id, card) in _cards) card.Visible = shown.Contains(id);
        foreach (var id in shown)
        {
            if (_cards.ContainsKey(id)) continue;
            var card = _cards[id] = new ChartCard();
            card.Left.Pressed += () => Move(id, -1); card.Right.Pressed += () => Move(id, 1); card.Away.Pressed += () => Toggle(id);
            _area.AddChild(card);
        }
        for (int i = 0; i < shown.Count; i++) (_cards[shown[i]].Left.Disabled, _cards[shown[i]].Right.Disabled) = (i == 0, i == shown.Count - 1);
        Place();
        foreach (var id in shown) _cards[id].Fill(_all.First(m => m.Id == id));
        Fit();
        // Fehlt überall dasselbe, steht der Grund einmal da statt in jeder Karte
        bool nothing = shown.Count > 1 && shown.All(id => _cards[id].Empty is { } why && why == _cards[shown[0]].Empty);
        if (nothing) foreach (var id in shown) _cards[id].Visible = false;
        (_none.Visible, _none.Text) = (nothing || shown.Count == 0, nothing ? _cards[shown[0]].Empty : T("Wähle oben aus, welche Diagramme du sehen willst."));
    }

    /// <summary>Platz für den längsten Satz. Mindestens zwei Zeilen, damit nichts springt.</summary>
    void Fit()
    {
        var cards = Seen.Where(_cards.ContainsKey).Select(id => _cards[id]).ToList();
        float foot = Math.Max(48, cards.Select(c => c.FootNeeded).DefaultIfEmpty().Max());
        foreach (var c in cards) c.Foot = foot;
    }

    /// <summary>So viele nebeneinander, wie lesbar sind, und so hoch, wie Platz ist. Reicht er nicht, wird gerollt.</summary>
    void Place()
    {
        var cards = Seen.Where(_cards.ContainsKey).Select(id => _cards[id]).ToList();
        if (cards.Count == 0) { _area.CustomMinimumSize = Vector2.Zero; return; }
        var room = _scroll.Size;
        int fit = Math.Max(1, (int)((room.Y + Gap) / (MinHeight + Gap))), most = Math.Max(1, (int)((room.X + Gap) / (MinWidth + Gap)));
        int rows = cards.Count <= 2 ? 1 : Math.Min(fit, cards.Count), cols = Math.Clamp((cards.Count + rows - 1) / rows, 1, most);
        rows = (cards.Count + cols - 1) / cols;
        bool rolls = rows > fit || room.Y < MinHeight;
        float wide = room.X - (rolls ? 16 : 0), high = Mathf.Floor(Math.Max(MinHeight, (room.Y - (Math.Min(rows, fit) - 1) * Gap) / Math.Min(rows, fit)));
        for (int i = 0; i < cards.Count; i++)
        {
            int row = i / cols, inRow = Math.Min(cols, cards.Count - row * cols); // die letzte Reihe füllt sich auf
            float w = Mathf.Floor((wide - (inRow - 1) * Gap) / inRow);
            (cards[i].Position, cards[i].Size) = (new Vector2(i % cols * (w + Gap), row * (high + Gap)), new Vector2(w, high));
        }
        _area.CustomMinimumSize = new Vector2(0, rolls ? rows * (high + Gap) - Gap : 0);
    }
}
