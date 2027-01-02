using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die obere Leiste: je Anzeige ein Zeichen und eine Zahl, mehr klappt beim Draufzeigen auf. Was sie zeigen kann, steht in Readouts.cs.
// Darunter steht nur, was gerade anliegt: ausfallende Verträge, Pause, was auf Geld wartet, der Weg hinaus.
public partial class Hud
{
    /// <summary>Eine Anzeige in der Leiste.</summary>
    sealed class Field
    {
        public required Readouts.Readout What;
        public required PanelContainer Box;
        public required Label Number;
        public Meter? Meter;
        public float Widest, Slack;
    }

    HFlowContainer _readouts = null!, _notices = null!;
    readonly List<Field> _fields = new();
    Button _openViews = null!;
    ReadoutCard _card = null!;
    ViewsPanel _views = null!;
    int _fieldsOf = -1; // Stand der Ansichten, aus dem die Leiste gebaut ist
    /// <summary>Ab dieser Breite ist oben rechts Platz für Wörter, sonst bleiben Zeichen und Taste.</summary>
    const float RoomForWords = 1500;
    const int FieldGap = 8;

    void BuildTop(Control root)
    {
        var info = Panel(root, Control.LayoutPreset.TopLeft);
        info.AddThemeConstantOverride("separation", 2);
        HFlowContainer Flow() { var f = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; f.AddThemeConstantOverride("h_separation", FieldGap); f.AddThemeConstantOverride("v_separation", 2); info.AddChild(f); return f; }
        _readouts = Flow();
        _notices = Flow();
        _infoPanel = (Control)info.GetParent().GetParent();
        _openViews = MakeButton(new Vector2(58, 44));
        _openViews.Icon = UiTheme.Picture("zeichen_ansicht");
        _openViews.Pressed += ToggleViews;
        _readouts.AddChild(_openViews);

        Readout(_notices, ToggleContracts, _alarm = new Label());
        _alarm.AddThemeColorOverride("font_color", Chart.Warning);
        Readout(_notices, null, _stats = new Label());
        BuildFinale(_notices);
    }

    /// <summary>Die Anzeigen der gewählten Ansicht, in ihrer Reihenfolge, ohne was es noch nicht gibt.</summary>
    void FillTop(World sim)
    {
        var wanted = Readouts.Chosen(Readouts.View).Select(id => Readouts.Of(id)!).Where(r => r.Exists(sim)).ToList();
        if (_fieldsOf == Layouts.Version && wanted.SequenceEqual(_fields.Select(f => f.What))) return;
        _fieldsOf = Layouts.Version;
        foreach (var old in _fields) { _readouts.RemoveChild(old.Box); old.Box.QueueFree(); }
        _fields.Clear();
        foreach (var what in wanted) _fields.Add(MakeField(what));
        _readouts.MoveChild(_openViews, -1);
        _openViews.Text = Readouts.ViewName(Readouts.View);
    }

    Field MakeField(Readouts.Readout what)
    {
        var number = new Label { ThemeTypeVariation = what.Id == "geld" ? UiTheme.Title : UiTheme.Name };
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new TextureRect { Texture = UiTheme.Picture(what.Sign), StretchMode = TextureRect.StretchModeEnum.KeepCentered, CustomMinimumSize = new Vector2(22, 0), MouseFilter = Control.MouseFilterEnum.Ignore });
        row.AddChild(number);
        row.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var box = Readout(_readouts, () => Follow(what.Id), row);
        box.SizeFlagsVertical = Control.SizeFlags.Fill;
        box.CustomMinimumSize = new Vector2(0, 44);
        var meter = what.Filled == null ? null : new Meter { Current = what.Current };
        row.GetParent().AddChild((Control?)meter ?? new Control { CustomMinimumSize = new Vector2(0, Meter.High), MouseFilter = Control.MouseFilterEnum.Ignore }); // alle Zahlen stehen auf einer Höhe
        return new Field { What = what, Box = box, Number = number, Meter = meter };
    }

    /// <summary>Klick auf eine Anzeige: dahin, wo man mehr darüber erfährt.</summary>
    void Follow(string id)
    {
        switch (id)
        {
            case "geld": OpenOverview(Overview.Page.Money); break;
            case "rohstoffe" or "rucksack": OpenOverview(Overview.Page.Resources); break;
            case "staedte": OpenOverview(Overview.Page.Cities); break;
            case "vertraege": ToggleContracts(); break;
            case "forschung": ToggleResearch(); break;
            default: OpenOverview(Overview.Page.Power); break;
        }
    }

    public void ToggleViews() => _views.Visible = !_views.Visible;
    /// <summary>Taste: die nächste der drei Ansichten.</summary>
    public void NextView() { if (_infoPanel.Visible) Readouts.View = (Readouts.View + 1) % Readouts.Views; }

    void UpdateTop(World sim, float delta)
    {
        bool words = _root.Size.X >= RoomForWords;
        ShortCorner(!words);
        FillTop(sim);
        Readouts.Measure(sim); // auch wenn gerade niemand hinsieht, sonst stimmt die Förderung nach dem Umschalten erst einmal nicht
        _moneyGlow = Mathf.Max(0, _moneyGlow - delta * 1.6f);
        foreach (var f in _fields)
        {
            string text = f.What.Number(sim);
            if (f.Number.Text != text) f.Number.Text = text;
            f.Number.AddThemeColorOverride("font_color", f.What.Id == "geld" ? UiTheme.Text.Lerp(MoneyBackColor, _moneyGlow) : UiTheme.Text);
            f.Meter?.Set(f.What.Filled!(sim), Main.Paused ? 0 : delta);
            // Wird die Zahl kurz schmaler, bleibt der Platz, sonst rücken die Nachbarn bei jeder neuen Ziffer hin und her
            float wide = f.Number.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, f.Number.GetThemeFontSize("font_size")).X;
            f.Slack = wide < f.Widest ? f.Slack + delta : 0;
            if (wide > f.Widest || f.Slack > 5) f.Number.CustomMinimumSize = new Vector2(f.Widest = Mathf.Ceil(wide), 0);
        }
        // So breit wie die Anzeigen, aber nie bis unter die Knöpfe oben rechts. Was nicht passt, rutscht in die nächste Reihe
        float right = Math.Max(_corner.GetCombinedMinimumSize().X, _upgradePanel.Visible ? _upgradePanel.Size.X : 0);
        // Der Rand des Kastens zählt für beide Reihen gleich. Nur an einer gemessen, zögen sich breite Meldungen jedes zweite Bild selbst zusammen
        float inside = new Control[] { _readouts, _notices }.Where(f => f.Visible).Select(f => f.GetCombinedMinimumSize().X).DefaultIfEmpty(0).Max();
        float room = _root.Size.X - right - 36 - (_infoPanel.GetCombinedMinimumSize().X - inside);
        foreach (var flow in new[] { _readouts, _notices })
        {
            var parts = flow.GetChildren().OfType<Control>().Where(c => c.Visible).Select(c => c.GetCombinedMinimumSize().X).ToList();
            flow.Visible = parts.Count > 0;
            float wide = Math.Min(room, parts.Sum() + FieldGap * Math.Max(0, parts.Count - 1));
            if (flow.CustomMinimumSize.X != wide) flow.CustomMinimumSize = new Vector2(wide, 0);
        }
        var least = _infoPanel.GetCombinedMinimumSize();
        if (_infoPanel.Size != least) _infoPanel.Size = least; // Reihen fallen auch wieder weg
    }

    /// <summary>Oben rechts nur noch Zeichen und Taste, wenn es eng wird.</summary>
    void ShortCorner(bool on)
    {
        if (_cornerShort == on) return;
        _cornerShort = on;
        foreach (var (b, sign, _, wide) in _cornerButtons) { b.CustomMinimumSize = new Vector2(on ? 64 : wide, 40); b.Icon = on || b == _openUpgrades ? UiTheme.Picture(sign) : null; }
        WriteKeys();
        FitCorner();
    }

    /// <summary>Der Kasten oben rechts wächst nach links, schrumpft aber nicht von selbst, wenn ein Knopf fehlt.</summary>
    void FitCorner()
    {
        if (!IsInstanceValid(_corner) || _corner.Size == _corner.GetCombinedMinimumSize()) return;
        _corner.Size = Vector2.Zero;
        _corner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 12);
    }
    bool? _cornerShort;
    (Button button, string sign, Act act, int wide)[] _cornerButtons = [];

    /// <summary>Was unter der Maus liegt, klappt unter der Leiste auf.</summary>
    void UpdateCard()
    {
        var sim = Main.Sim;
        var on = _infoPanel.IsVisibleInTree() && !WindowOpen && !_dragging ? _fields.Find(f => f.Box.GetGlobalRect().HasPoint(Mouse)) : null;
        _card.Show(on?.What.Name, on?.What.More(sim));
        if (on == null) return;
        _card.Size = _card.GetCombinedMinimumSize();
        float x = Math.Clamp(on.Box.GlobalPosition.X - 4, 0, Math.Max(0, _root.Size.X - _card.Size.X - 12));
        _card.Position = new Vector2(x, _infoPanel.GetRect().End.Y + 2).Round();
    }

    // ---- Nur für Prüfläufe ----

    internal Rect2 ReadoutRect(string id) => _fields.Find(f => f.What.Id == id)?.Box.GetGlobalRect() ?? default;
    internal string ReadoutText(string id) => _fields.Find(f => f.What.Id == id)?.Number.Text ?? "";
    internal IEnumerable<string> ReadoutIds => _fields.Select(f => f.What.Id);
    internal Rect2 CardRect => _card.Visible ? _card.GetGlobalRect() : default;
    internal string CardText => string.Join(", ", _card.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text));

    /// <summary>Schmaler Balken unter einer Zahl. Ist es Strom, wandert das Muster der Leitung, solange welcher fließt.</summary>
    sealed partial class Meter : Control
    {
        public const int High = 8;
        public bool Current;
        static readonly Texture2D Flowing = Cut();
        double _value = -1; float _at;

        public Meter() { CustomMinimumSize = new Vector2(0, High); MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; }
        /// <summary>Aus der Leitung nur die Mitte, drei Bildpixel hoch.</summary>
        static Texture2D Cut() { var img = UiTheme.Picture("leitung").GetImage(); return ImageTexture.CreateFromImage(img.GetRegion(new Rect2I(0, 4, 32, 4))); }

        public void Set(double value, float delta)
        {
            value = Math.Clamp(value, 0, 1);
            bool runs = Current && value > 0 && delta > 0;
            if (runs) _at = (_at + delta * 24) % 32;
            if (!runs && Math.Abs(value - _value) < 0.002) return;
            _value = value;
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawRect(new Rect2(0, 0, Size.X, 6), UiTheme.Sunk);
            DrawRect(new Rect2(0, 6, Size.X, 2), new Color("414c56"));
            float wide = Mathf.Round((Size.X - 2) * (float)_value / 2) * 2;
            if (wide <= 0) return;
            if (!Current) { DrawRect(new Rect2(0, 1, wide, 4), new Color("9aa9b2")); return; }
            float shift = Mathf.Floor(_at / 2) * 2; // in ganzen Bildpixeln, sonst flimmert es
            for (float x = shift - 32; x < wide; x += 32)
            {
                float from = Math.Max(0, x), to = Math.Min(wide, x + 32);
                if (to > from) DrawTextureRectRegion(Flowing, new Rect2(from, 1, to - from, 4), new Rect2(from - x, 0, to - from, 4));
            }
        }
    }
}

/// <summary>Was beim Draufzeigen unter einer Anzeige aufklappt: Name, darunter Wörter und Werte in höchstens drei Spalten.</summary>
public sealed partial class ReadoutCard : PanelContainer
{
    readonly Label _name = new() { ThemeTypeVariation = UiTheme.Name };
    readonly VBoxContainer _box = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly List<Control> _rows = new();
    string _shape = "";

    public ReadoutCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Surface, BorderColor = new("5d6a75"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2, ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 10 });
        _box.AddThemeConstantOverride("separation", 2);
        AddChild(_box);
        _box.AddChild(_name);
    }

    public void Show(string? name, IEnumerable<Readouts.Line>? lines)
    {
        Visible = name != null;
        if (name == null || lines == null) return;
        _name.Text = name;
        var all = lines.ToList();
        bool second = all.Any(l => l.Second != "");
        string shape = $"{second}{string.Concat(all.Select(l => (int)l.Kind))}";
        if (shape != _shape) Build(all, second);
        _shape = shape;
        int i = 0;
        foreach (var line in all)
        {
            Write((Label)_rows[i++], Up(line.Word), line.Kind == Readouts.Kind.Note ? line.Warn ? Chart.Warning : UiTheme.Muted : line.Kind == Readouts.Kind.Head ? UiTheme.Off : UiTheme.Muted);
            if (line.Kind == Readouts.Kind.Note) continue;
            Write((Label)_rows[i++], line.Value, line.Kind == Readouts.Kind.Head ? UiTheme.Off : line.Warn ? Chart.Warning : UiTheme.Text);
            if (second) Write((Label)_rows[i++], line.Second, line.Kind == Readouts.Kind.Head ? UiTheme.Off : UiTheme.Muted);
        }
    }

    static void Write(Label l, string text, Color color) { if (l.Text != text) l.Text = text; l.AddThemeColorOverride("font_color", color); }

    /// <summary>Sätze unterbrechen die Spalten, deshalb fängt danach ein neues Gitter an. Die Spalten bleiben gleich breit, weil jede Breite aus derselben Mindestbreite kommt.</summary>
    void Build(List<Readouts.Line> all, bool second)
    {
        foreach (var old in _box.GetChildren().Skip(1)) { _box.RemoveChild(old); old.QueueFree(); }
        _rows.Clear();
        GridContainer? grid = null;
        foreach (var line in all)
        {
            if (line.Kind == Readouts.Kind.Note) { var note = new Label(); _box.AddChild(note); _rows.Add(note); grid = null; continue; }
            if (grid == null) { grid = new GridContainer { Columns = second ? 3 : 2, MouseFilter = MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 24); grid.AddThemeConstantOverride("v_separation", 0); _box.AddChild(grid); }
            for (int c = 0; c < grid.Columns; c++)
            {
                var l = new Label { HorizontalAlignment = c == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, SizeFlagsHorizontal = c == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill };
                grid.AddChild(l); _rows.Add(l);
            }
        }
    }
}
