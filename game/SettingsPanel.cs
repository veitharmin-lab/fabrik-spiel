using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Menü über dem Spiel: Bild, Ton, Spielstand und Tasten. Solange es offen ist, steht das Spiel.</summary>
public partial class SettingsPanel : ColorRect
{
    public required Main Main;
    static readonly Color Double = new("ec9152"); // Glut, nur wenn eine Taste doppelt liegt
    readonly Dictionary<Act, Button> _keys = new();
    readonly List<Action> _refresh = new();
    Label _note = null!;
    Button _newGame = null!;
    ulong _newGameArmed;
    Act? _waiting; // für diese Aktion wird gerade eine Taste gesucht
    int _version = -1;

    public override void _Ready()
    {
        Color = new Color(0.05f, 0.06f, 0.08f, 0.6f);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop; // nichts dahinter anklicken
        Visible = false;

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 12);
        panel.AddChild(margin);
        var all = new VBoxContainer();
        all.AddThemeConstantOverride("separation", 14);
        margin.AddChild(all);

        var head = new HBoxContainer();
        head.AddChild(new Label { Text = T("Einstellungen"), ThemeTypeVariation = UiTheme.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = Hud.MakeButton(new Vector2(44, 40));
        close.Icon = UiTheme.Picture("zeichen_schliessen");
        close.IconAlignment = HorizontalAlignment.Center;
        close.Pressed += Close;
        head.AddChild(close);
        all.AddChild(head);

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 44);
        all.AddChild(columns);

        var left = Column(columns, T("Bild"));
        Choice(left, T("Anzeige"), new[] { T("Fenster"), T("Vollbild") }, () => Settings.Fullscreen ? 1 : 0, i => Settings.SetFullscreen(i == 1));
        Stepper(left, T("Auflösung"), () => Settings.FittingSizes().ConvertAll(s => T($"{s.X} x {s.Y}")), CurrentSize,
            i => Settings.SetWindowSize(Settings.FittingSizes()[i]), () => Settings.Fullscreen ? T("wie Bildschirm") : null);
        Choice(left, T("VSync"), new[] { T("an"), T("aus") }, () => Settings.VSync ? 0 : 1, i => Settings.SetVSync(i == 0));
        Stepper(left, T("Bilder pro Sekunde"), () => new List<int>(Settings.Rates).ConvertAll(r => r switch { 0 => T("wie Bildschirm"), < 0 => T("ohne Grenze"), _ => T($"höchstens {r}") }),
            () => Array.IndexOf(Settings.Rates, Settings.Rate), i => Settings.SetRate(Settings.Rates[i]), () => null);
        Choice(left, T("Größe der Oberfläche"), Array.ConvertAll(Settings.Scales, s => T($"{s} %")), () => Array.IndexOf(Settings.Scales, Settings.UiScale), i => Settings.SetUiScale(Settings.Scales[i]));

        left.AddChild(new Label { Text = T("Ton") });
        void Loud(string name, Func<int> now, Action<int> set) => Stepper(left, name, () => new List<int>(Settings.Volumes).ConvertAll(v => v == 0 ? T("aus") : T($"{v} %")), () => Array.IndexOf(Settings.Volumes, now()), i => set(Settings.Volumes[i]), () => null);
        Loud(T("Lautstärke"), () => Settings.Volume, Settings.SetVolume);
        Loud(T("Fabrik"), () => Settings.VolumeFactory, Settings.SetVolumeFactory);
        Loud(T("Natur und Stadt"), () => Settings.VolumeNature, Settings.SetVolumeNature);

        left.AddChild(new Label { Text = T("Spiel") });
        Choice(left, T("Sprache"), Array.ConvertAll(Languages.All, l => l.Name), () => (int)Settings.Language, i => { if (i != (int)Settings.Language) { Settings.SetLanguage((Fabrik.Sim.Language)i); Main.Retell(); } });
        var game = new HBoxContainer();
        left.AddChild(game);
        _newGame = Wide(T("Neues Spiel"), OnNewGame);
        game.AddChild(_newGame);
        game.AddChild(Wide(T("Spiel beenden"), () => Main.Close()));

        var right = Column(columns, T("Tasten (anklicken, dann neue Taste drücken)"));
        var grid = new HBoxContainer();
        grid.AddThemeConstantOverride("separation", 28);
        right.AddChild(grid);
        VBoxContainer? list = null;
        for (int i = 0; i < Settings.Defaults.Length; i++)
        {
            if (i % 14 == 0) { grid.AddChild(list = new VBoxContainer()); list.AddThemeConstantOverride("separation", 1); }
            var (act, name, _) = Settings.Defaults[i];
            var b = Hud.MakeButton(new Vector2(130, 32));
            b.ThemeTypeVariation = UiTheme.LowButton;
            b.Pressed += () => { _waiting = act; _version = -1; };
            _keys[act] = b;
            Row(list!, T(name), 160).AddChild(b);
        }
        var foot = new HBoxContainer();
        right.AddChild(foot);
        _note = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, 48) };
        foot.AddChild(_note);
        foot.AddChild(Wide(T("Grundbelegung"), () => { _waiting = null; Settings.ResetKeys(); }));
    }

    static VBoxContainer Column(Control parent, string title)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        box.AddChild(new Label { Text = title });
        parent.AddChild(box);
        return box;
    }

    static HBoxContainer Row(Control parent, string name, float width)
    {
        var row = new HBoxContainer();
        var label = new Label { Text = name, CustomMinimumSize = new Vector2(width, 0) };
        label.AddThemeColorOverride("font_color", UiTheme.Text);
        row.AddChild(label);
        parent.AddChild(row);
        return row;
    }

    static Button Wide(string text, Action pressed)
    {
        var b = Hud.MakeButton(new Vector2(170, 44));
        b.Text = text;
        b.Pressed += pressed;
        return b;
    }

    const float NameWidth = 180, Field = 290;

    /// <summary>Wenige Möglichkeiten nebeneinander, die gewählte ist hell umrandet.</summary>
    void Choice(Control parent, string name, string[] options, Func<int> now, Action<int> choose)
    {
        var row = Row(parent, name, NameWidth);
        for (int i = 0; i < options.Length; i++)
        {
            int mine = i;
            var b = Hud.MakeButton(new Vector2((Field - 4 * (options.Length - 1)) / options.Length, 44));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Text = options[i];
            b.Pressed += () => { choose(mine); _version = -1; };
            _refresh.Add(() => b.SetPressedNoSignal(now() == mine));
            row.AddChild(b);
        }
    }

    /// <summary>Viele Möglichkeiten: mit Minus und Plus durchgehen. fixedText sperrt die Zeile und sagt, was gilt.</summary>
    void Stepper(Control parent, string name, Func<List<string>> options, Func<int> now, Action<int> choose, Func<string?> fixedText)
    {
        var row = Row(parent, name, NameWidth);
        Button Step(string text, int by)
        {
            var b = Hud.MakeButton(new Vector2(44, 44));
            b.Text = text;
            b.Pressed += () => { choose(Math.Clamp(now() + by, 0, options().Count - 1)); _version = -1; };
            _refresh.Add(() => b.Disabled = fixedText() != null || now() + by < 0 || now() + by >= options().Count);
            return b;
        }
        var value = new Label { CustomMinimumSize = new Vector2(Field - 96, 0), HorizontalAlignment = HorizontalAlignment.Center };
        value.AddThemeColorOverride("font_color", UiTheme.Text);
        _refresh.Add(() => value.Text = fixedText() ?? options()[Math.Clamp(now(), 0, options().Count - 1)]);
        row.AddChild(Step("-", -1)); row.AddChild(value); row.AddChild(Step("+", 1));
    }

    /// <summary>Die größte Stufe, die nicht größer als das jetzige Fenster ist.</summary>
    static int CurrentSize()
    {
        var size = Settings.WindowSize ?? DisplayServer.WindowGetSize();
        return Math.Max(0, Settings.FittingSizes().FindLastIndex(s => s.X <= size.X && s.Y <= size.Y));
    }

    public void Open() { Visible = true; _newGameArmed = 0; _version = -1; }
    public void Close() { Visible = false; _waiting = null; }

    public override void _Input(InputEvent ev)
    {
        if (!Visible || _waiting is not { } act) return;
        if (ev is InputEventMouseButton { Pressed: true }) { _waiting = null; _version = -1; return; }
        if (ev is not InputEventKey { Pressed: true, Echo: false } key) return;
        GetViewport().SetInputAsHandled();
        _waiting = null; _version = -1;
        if (key.PhysicalKeycode is not (Key.Escape or Key.None)) Settings.Bind(act, key.PhysicalKeycode);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_newGameArmed != 0 && Time.GetTicksMsec() - _newGameArmed > 4000) _newGameArmed = 0;
        _newGame.Text = Testlab.Current != null ? T("Zum Testlabor") : _newGameArmed != 0 ? T("Wirklich? Nochmal") : T("Neues Spiel");
        if (_version == Settings.Version) return;
        _version = Settings.Version;
        foreach (var r in _refresh) r();
        var twice = new SortedDictionary<string, List<string>>();
        foreach (var (act, name, _) in Settings.Defaults)
        {
            var b = _keys[act];
            b.Text = _waiting == act ? "..." : Settings.Label(act);
            bool two = Settings.IsDouble(act);
            foreach (var state in new[] { "font_color", "font_hover_color" })
                if (two) b.AddThemeColorOverride(state, Double); else b.RemoveThemeColorOverride(state);
            if (two) { if (!twice.TryGetValue(Settings.Label(act), out var names)) twice[Settings.Label(act)] = names = new(); names.Add(T(name)); }
        }
        var lines = new List<string>();
        foreach (var (key, names) in twice) lines.Add(T($"{key} liegt doppelt: {string.Join(", ", names)}"));
        _note.Text = _waiting != null ? T("Neue Taste drücken, Esc bricht ab") : lines.Count > 0 ? string.Join("\n", lines) : T("Fest sind: Esc für dieses Menü, Rechtsklick zum Abreißen, Mausrad zum Zoomen, gedrückt zum Verschieben");
        if (_waiting == null && lines.Count > 0) _note.AddThemeColorOverride("font_color", Double); else _note.RemoveThemeColorOverride("font_color");
    }

    void OnNewGame()
    {
        if (_newGameArmed == 0) _newGameArmed = Time.GetTicksMsec();
        else { _newGameArmed = 0; Main.NewGame(); }
    }
}
