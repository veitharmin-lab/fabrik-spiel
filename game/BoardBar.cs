using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Bauleiste unten. In Ruhe nur die Gruppen, darüber öffnet sich die Reihe mit den Werken. Mit einem Werk in der Hand bleibt nur seine Reihe stehen,
/// dann ist die Karte frei. Aufbau nach ui/ebenen, Punkt 2.
/// </summary>
public partial class BoardBar : BoardPart
{
    /// <summary>
    /// Woran es liegt, dass etwas noch gesperrt ist, in einem kurzen Satz. Hier hängt sich die Forschung der Ebenen ein.
    /// </summary>
    public static Func<Board, StationKind, string> LockedText = (b, k) => RealmTree.NeededFor(b.Spec.Layer, k) is { } tech ? T($"Erst erforschen: {RealmTree.Of(tech).Name}") : T("Noch nicht erforscht");

    static readonly Color TooExpensive = new("949b9b");
    static readonly (StationGroup group, string name, string picture)[] Groups =
    [
        (StationGroup.Fossil, "Fossil", "ebene_kohle"), (StationGroup.Green, "Grün", "ebene_wind"), (StationGroup.Tech, "Technik", "ebene_atom"),
        (StationGroup.Storage, "Speicher", "ebene_batterie"), (StationGroup.Net, "Netz", "zeichen_kabel"),
    ];

    /// <summary>Ein Platz in der offenen Reihe: ein Werk, oder Leitung und Rohr.</summary>
    /// <param name="Kind">bei Leitung und Rohr das Werk, ohne das man sie nicht braucht</param>
    readonly record struct Tool(StationKind Kind, LineKind? Line = null);
    sealed record Slot(Tool Tool, Button Button, TextureRect Picture, Label Price, Label Key) { public bool? Open; }

    readonly PanelContainer _panel = new();
    readonly HBoxContainer _row = new() { Alignment = BoxContainer.AlignmentMode.Center }, _groups = new() { Alignment = BoxContainer.AlignmentMode.Center };
    readonly BoardNote _note = new();
    readonly List<(StationGroup group, Button button, Label key)> _groupButtons = new();
    readonly List<Slot> _slots = new();
    readonly Dictionary<string, Texture2D> _pictures = new();
    Button _demolish = null!;
    Label _demolishKey = null!;
    StationGroup? _open;
    (Layer layer, StationGroup? group)? _built; // wofür die Reihe gerade gebaut ist
    int _keys = -1, _gap = 6;
    (Tool? tool, bool demolish) _noted; // wovon der Kurztext gerade spricht

    public override void _Ready()
    {
        AddChild(_panel);
        AddChild(_note);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(box);
        foreach (var row in new[] { _row, _groups }) { row.AddThemeConstantOverride("separation", 6); box.AddChild(row); }
        foreach (var (group, name, picture) in Groups)
        {
            var b = MakeButton(_groups, new Vector2(148, 62), out var key);
            b.Name = name;
            b.Pressed += () => Toggle(group);
            var icon = new TextureRect { Texture = Picture(picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(14, 5), Size = new Vector2(48, 48) };
            if (picture.StartsWith("ebene_")) { icon.Size = icon.Texture.GetSize() / 2; icon.StretchMode = TextureRect.StretchModeEnum.Scale; icon.Position = (new Vector2(38, 29) - icon.Size / 2).Round(); } // so groß wie auf der Karte
            b.AddChild(icon);
            b.MoveChild(icon, 0);
            var label = new Label { Text = T(name), ThemeTypeVariation = UiTheme.Name, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Position = new Vector2(62, 0), Size = new Vector2(82, 56) };
            label.AddThemeFontSizeOverride("font_size", 18);
            b.AddChild(label);
            _groupButtons.Add((group, b, key));
        }
        _groups.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        _demolish = MakeButton(_groups, new Vector2(64, 62), out _demolishKey);
        _demolish.Name = "Abreißen";
        _demolish.Pressed += () => Ui.TakeDemolish();
        var pick = new TextureRect { Texture = Picture("zeichen_abreissen"), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore };
        _demolish.AddChild(pick);
        _demolish.MoveChild(pick, 0);
        pick.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        pick.OffsetBottom = -4;
    }

    static Button MakeButton(Container on, Vector2 size, out Label key)
    {
        var b = Hud.MakeButton(size);
        b.ToggleMode = true;
        b.ThemeTypeVariation = UiTheme.ToolButton;
        on.AddChild(b);
        b.AddChild(key = new Label { ThemeTypeVariation = UiTheme.KeyCap, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(6, 4) });
        return b;
    }

    Texture2D Picture(string name, bool gray = false)
    {
        string key = gray ? name + "|" : name;
        if (!_pictures.TryGetValue(key, out var t)) _pictures[key] = t = gray ? UiTheme.Gray(name) : UiTheme.Picture(name);
        return t;
    }

    // ---- Was es auf dieser Ebene gibt ----

    static IEnumerable<Tool> ToolsOf(Layer layer, StationGroup group)
    {
        var all = Stations.All.Where(s => s.Group == group && s.Buildable && s.On.Contains(layer)).Select(s => new Tool(s.Kind));
        if (group != StationGroup.Net) return all;
        all = all.Prepend(new Tool(StationKind.Home, LineKind.Power));
        return StationKind.Gas.Spec().On.Contains(layer) ? all.Append(new Tool(StationKind.Gas, LineKind.Pipe)) : all;
    }
    bool IsOpen(Tool t) => t.Line == LineKind.Power || Board.IsUnlocked(t.Kind);
    static string PictureOf(Tool t) => t.Line switch { LineKind.Power => "zeichen_kabel", LineKind.Pipe => "zeichen_rohr", _ => $"ebene_{t.Kind.Spec().Id}" };

    // ---- Öffnen und nehmen ----

    /// <summary>Mit etwas aus der Reihe in der Hand gibt es nur noch die Reihe.</summary>
    bool OnlyRow => Ui.Tool is BoardTool.Station or BoardTool.Line;

    void Toggle(StationGroup g)
    {
        if (Ui.Tool == BoardTool.Demolish) Ui.PutAway();
        Ui.Select(null); // die Tafel rechts und die offene Reihe kämen sich in die Quere
        _open = _open == g ? null : g;
    }

    void Take(Tool t)
    {
        if (!IsOpen(t)) return;
        if (t.Line is { } line) Ui.Take(line); else Ui.Take(t.Kind);
    }

    static int NumberOf(Key key) => Settings.ActOf(key) is >= Act.Slot1 and <= Act.Slot8 and var act ? act - Act.Slot1 : -1;
    static string KeyName(int slot) => slot < 8 ? Settings.Label(Act.Slot1 + slot) : ""; // mehr als acht hat keine Reihe

    public override bool Key(Key key)
    {
        int n = NumberOf(key);
        if (n < 0) return false;
        if (_open != null) { if (n < _slots.Count) Take(_slots[n].Tool); return true; }
        var shown = _groupButtons.Where(g => g.button.Visible).ToList();
        if (n < shown.Count) Toggle(shown[n].group);
        return true;
    }

    /// <summary>Esc legt erst das Werk weg, dann geht die Reihe zu.</summary>
    public override bool Back()
    {
        if (Ui.Tool != BoardTool.None || _open == null) return false;
        _open = null;
        return true;
    }

    // ---- Jedes Bild ----

    public override IEnumerable<Rect2> Panels => _panel.Visible ? [_panel.GetRect()] : [];
    /// <summary>Für die Schilder: Unten liegt die Leiste immer, die offene Reihe nur kurz.</summary>
    internal void AddTo(List<Rect2> boxes, List<Rect2> over)
    {
        var all = _panel.GetRect(); const float rest = 96;
        if (!_row.Visible) { boxes.Add(all); return; }
        boxes.Add(new Rect2(all.Position.X, all.End.Y - rest, all.Size.X, rest)); over.Add(all);
    }

    public override void Refresh(double delta)
    {
        if (Ui.Layer is not { } layer) return;
        if (_built?.layer != layer) { _open = null; foreach (var g in _groupButtons) g.button.Visible = ToolsOf(layer, g.group).Any(); }
        if (Ui.Selected != null || Ui.Tool == BoardTool.Demolish) _open = null;
        if (Ui.Tool == BoardTool.Station) _open = Ui.Kind.Spec().Group; else if (Ui.Tool == BoardTool.Line) _open = StationGroup.Net;
        bool changed = _built != (layer, _open) || _keys != Settings.Version;
        if (changed) Build(layer);
        if (changed || Ui.Fresh) Prices();

        _groups.Visible = !OnlyRow;
        foreach (var (group, button, _) in _groupButtons) button.SetPressedNoSignal(group == _open);
        _demolish.SetPressedNoSignal(Ui.Tool == BoardTool.Demolish);
        foreach (var s in _slots) s.Button.SetPressedNoSignal(Ui.Tool == BoardTool.Station && s.Tool == new Tool(Ui.Kind) || Ui.Tool == BoardTool.Line && s.Tool.Line == Ui.LineKind);
        int gap = Size.X < 1100 ? 3 : 6;
        if (gap != _gap) _row.AddThemeConstantOverride("separation", _gap = gap); // acht Plätze passen sonst bei großer Schrift nicht neben die Ebenen
        _panel.Size = _panel.GetCombinedMinimumSize();
        // In der Mitte, bei großer Schrift aber nicht über den Knöpfen der Ebenen
        float x = (Size.X - _panel.Size.X) / 2, y = Size.Y - 12 - _panel.Size.Y;
        foreach (var r in Ui.Part<BoardLayers>().Panels) if (r.End.Y + 8 > y) x = Math.Max(x, Math.Min(r.End.X + 8, Size.X - 12 - _panel.Size.X));
        _panel.Position = new Vector2(x, y).Round();
        Note();
    }

    /// <summary>Baut die Reihe der offenen Gruppe und schreibt die Tasten neu.</summary>
    void Build(Layer layer)
    {
        (_built, _keys) = ((layer, _open), Settings.Version);
        foreach (var s in _slots) { _row.RemoveChild(s.Button); s.Button.QueueFree(); }
        _slots.Clear();
        _row.Visible = _open != null;
        if (_open is { } group)
            foreach (var tool in ToolsOf(layer, group))
            {
                var b = MakeButton(_row, new Vector2(112, 116), out var key);
                b.Name = NameOf(tool);
                b.Pressed += () => Take(tool);
                key.Text = KeyName(_slots.Count);
                key.Visible = key.Text != "";
                var picture = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(4, 4), Size = new Vector2(104, 82) };
                b.AddChild(picture);
                b.MoveChild(picture, 0);
                var price = new Label { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(0, 85), Size = new Vector2(112, 24) };
                b.AddChild(price);
                _slots.Add(new Slot(tool, b, picture, price, key));
            }
        int n = 0;
        foreach (var (_, button, key) in _groupButtons) { key.Visible = _open == null; if (button.Visible) key.Text = KeyName(n++); } // offen gelten die Tasten für die Werke
        _demolishKey.Text = Settings.Label(Act.Demolish);
    }

    void Prices()
    {
        foreach (var s in _slots)
        {
            bool open = IsOpen(s.Tool);
            if (s.Open != open) { s.Open = open; s.Button.Disabled = !open; s.Picture.Texture = Picture(PictureOf(s.Tool), !open); }
            long cost = s.Tool.Line is { } line ? PerKm(Board, line) : Board.CostOf(s.Tool.Kind);
            s.Price.Text = !open ? T("gesperrt") : s.Tool.Line != null ? T($"{cost:#,0} $ je km") : BoardText.Money(cost);
            s.Price.AddThemeColorOverride("font_color", open && cost <= Ui.Sim.Money ? UiTheme.Text : TooExpensive);
        }
    }

    /// <summary>Preis über Land, durchs Meer kostet es mehr.</summary>
    internal static long PerKm(Board b, LineKind line) => (long)(line == LineKind.Pipe ? LineRules.PipeCostPerCell : LineRules.CostPerCell) * b.LineCostPercent / 100 * b.Spec.Scale * b.CostPercent / 100 / b.Spec.KmPerCell;

    // ---- Kurztext ----

    void Note()
    {
        Tool? on = null; Button? at = null;
        foreach (var s in _slots) if (s.Button.IsHovered()) (on, at) = (s.Tool, s.Button);
        bool pick = at == null && _groups.Visible && _demolish.IsHovered();
        if (pick) at = _demolish;
        if (at == null) { _note.Visible = false; _noted = default; return; }
        if (_noted != (on, pick) || Ui.Fresh)
        {
            _noted = (on, pick);
            if (on is not { } tool) _note.Write(T("Abreißen"));
            else if (!IsOpen(tool)) _note.Write(NameOf(tool), "", LockedText(Board, tool.Kind));
            else _note.Write(NameOf(tool), DoesOf(tool), tool.Line switch { LineKind.Power => T("Verbindet Werke und Orte. Je länger, desto mehr geht verloren."), LineKind.Pipe => T("Bringt das Gas von der Bohrung zum Kraftwerk."), _ => TipOf(Board, tool.Kind) });
        }
        float x = _panel.Position.X + at.GlobalPosition.X / BoardUi.Unit - _panel.GlobalPosition.X / BoardUi.Unit + at.Size.X / 2 - _note.Size.X / 2;
        _note.Position = new Vector2(Mathf.Clamp(x, 12, Math.Max(12, Size.X - _note.Size.X - 12)), _panel.Position.Y - _note.Size.Y - 4).Round();
    }

    static string NameOf(Tool t) => t.Line switch { LineKind.Power => T("Leitung"), LineKind.Pipe => T("Gasrohr"), _ => t.Kind.Spec().Name };

    /// <summary>Auf dem Planeten gibt es keine Schornsteine mehr, neben denen Algen besser wachsen.</summary>
    static string TipOf(Board b, StationKind k) => k == StationKind.Algae && b.Spec.Layer == Layer.Planet ? T("Im Wasser an der Küste. Wächst langsam heran.") : k.Spec().Tip;

    string DoesOf(Tool t)
    {
        if (t.Line is { } line) return T($"{(line == LineKind.Power ? T($"bis {BoardText.Mw(BoardUi.MostOf(Board, 1))}, ") : "")}höchstens {LineRules.MaxCells * Board.Spec.KmPerCell:#,0} km weit");
        return PowerOf(Board, t.Kind);
    }

    /// <summary>Was ein Werk höchstens schafft, in wenigen Worten. Leer, wenn es keine Leistung hat.</summary>
    public static string PowerOf(Board b, StationKind k)
    {
        var s = k.Spec();
        string mw = BoardText.Mw(b.PeakMw(k));
        if (s.IsStore) return T($"{mw} für {s.StoreSeconds * b.StorePercent / 100 / 60.0:0.#} Minuten");
        return k switch
        {
            StationKind.GasWell => T($"Gas für {mw}"),
            StationKind.OilRig => T($"Öl für {mw}"),
            StationKind.Institute => T($"nimmt bis zu {mw}"),
            _ when s.Mw == 0 => "",
            _ => T($"bis {mw}{(s.Merit == Merit.Constant ? T(", Tag und Nacht") : "")}"),
        };
    }
}
