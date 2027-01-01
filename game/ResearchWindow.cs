using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Forschungsfenster nach ui/forschung/bilder: links der Baum mit dem Kraftwerk in der Mitte, rechts die gewählte Stufe. Das Spiel läuft
/// dahinter weiter. Von jeder Richtung sieht man die nächste Stufe, die danach grau, die übernächste schwarz, weiter nichts.
/// Land, Kontinent und Planet haben eigene Bäume im selben Fenster, siehe ResearchWindow.Realm.cs.
/// </summary>
public partial class ResearchWindow : Control
{
    public required Main Main;
    public required Action Closed;
    World Sim => Main.Sim;

    static readonly Color Ground = new("20262c"), Line = new("39434c"), Reached = new("9aa6ad"), Hollow = new("14181d"), Off = new("949b9b");
    static readonly Vector2 Window = new(1520, 856), Field = new(1096, 780), Middle = new(548, 436); // nach oben vier Stufen, nach unten drei
    const float Node = 80, Core = 120;

    /// <summary>Farbe, Bild und Herkunft je Sorte. Die Gläser unterscheiden sich auch ohne Farbe.</summary>
    static readonly (Color color, string picture, string name, string from)[] Kinds =
    [
        (new("a55a4b"), "probe_rot", "Rote Proben", "Industriestädten"), (new("77935a"), "probe_gruen", "Grüne Proben", "Kurorten"),
        (new("6489a6"), "probe_blau", "Blaue Proben", "Rechenstädten"), (new("c9c3b0"), "probe_weiss", "Weiße Proben", "Klein- und Wohnstädten"),
    ];

    static string PictureOf(Tech t) => t switch
    {
        Tech.FastMills => "symbol_kohlemuehle", Tech.ThriftyMotors => "upgrade_minen", Tech.HotBoilers => "upgrade_kraftwerke", Tech.Steam => "symbol_kraftwerk2",
        Tech.FastRotors => "symbol_gehilfe", Tech.LongArms => "symbol_drohne", Tech.BigSwarm => "upgrade_gehilfe", Tech.Depot => "symbol_firma",
        Tech.Instruments => "symbol_labor", Tech.HighVoltage => "upgrade_kabel", Tech.WidePoles => "symbol_mast",
        Tech.Blasting => "symbol_mine", Tech.Oil => "forschung_oel", Tech.Gas => "symbol_einpresssonde",
        Tech.SmokeFilters => "symbol_kraftwerk", Tech.Wind => "forschung_windrad", Tech.Batteries => "symbol_batterie", Tech.ElectricFurnace => "symbol_elektroofen",
        Tech.Solar => "symbol_modul", Tech.SunTower => "symbol_sonnenturm", Tech.Crystals => "symbol_kristallmodul", Tech.Waterworks => "symbol_uferpumpe",
        _ => "forschung_kraftwerk",
    };

    /// <summary>Mitte eines Kästchens. Kohle füllt die Ecken im Uhrzeigersinn, die anderen Richtungen gehen gerade nach außen.</summary>
    static Vector2 PlaceOf(TechInfo t)
    {
        if (t.Branch == Branch.Coal) return Middle + t.Step switch { 0 => new Vector2(270, -196), 1 => new(270, 196), 2 => new(-270, 196), _ => new(-270, -196) };
        if (t.Branch == Branch.Water) return Middle + new Vector2(236 + 146 * t.Step, -340); // oben rechts, gegenüber der Sonne, weiter außen wegen der Namen der Gehilfen
        if (t.Branch == Branch.Sun) return Middle + new Vector2(-140 - 146 * t.Step, -340); // oben links am Himmel, über der Kohle
        float wide = 146 + 120 * t.Step, tall = 112 + 92 * t.Step; // vier Stufen passen gerade ins Feld
        return Middle + t.Branch switch { Branch.Bots => new Vector2(0, -tall), Branch.Dirty => new(0, tall), Branch.Tech => new(wide, 0), _ => new(-wide, 0) };
    }

    /// <summary>Liegt jedes Kästchen ganz im Feld, und keines auf einem anderen? Für die Prüfung.</summary>
    internal static bool AllFit
    {
        get
        {
            var size = new Vector2(Node, Node);
            var all = ResearchTree.All.Select(t => new Rect2(PlaceOf(t) - size / 2, size)).Append(new Rect2(Middle - new Vector2(Core, Core) / 2, new Vector2(Core, Core))).ToArray();
            return all.All(r => new Rect2(Vector2.Zero, Field).Encloses(r)) && !all.Where((a, i) => all.Take(i).Any(b => a.Intersects(b))).Any();
        }
    }

    Tech _picked;
    int _seen; // so viele Stufen konnte man beim letzten Blick bezahlen
    PanelContainer _panel = null!;
    Label _points = null!, _rate = null!;
    readonly Label[] _probes = new Label[Kinds.Length];
    Tree _tree = null!;
    readonly List<(TechInfo Info, TechNode Node)> _nodes = new();
    TextureRect _picture = null!;
    Label _name = null!, _effect = null!, _note = null!;
    Cost _pointCost = null!, _probeCost = null!;
    Button _do = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.35f) };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = Ground, BorderColor = new("5d6a75"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ExpandMarginLeft = 2, ExpandMarginRight = 2, ExpandMarginTop = 2, ExpandMarginBottom = 2,
        });
        AddChild(_panel);
        var all = Box<VBoxContainer>(0);
        _panel.AddChild(all);

        var edge = Pad(40, 0, 28, 0);
        edge.CustomMinimumSize = new Vector2(0, 72);
        all.AddChild(edge);
        var head = Box<HBoxContainer>(26);
        edge.AddChild(head);
        var title = Text(T("Forschung"), 34, UiTheme.Text);
        head.AddChild(title);
        head.AddChild(BuildLayers());
        for (int i = 0; i < Kinds.Length; i++) head.AddChild(With(Kinds[i].picture, _probes[i] = Text("", 24, UiTheme.Text)));
        var points = With("forschungspunkte", _points = Text("", 24, UiTheme.Text));
        points.AddChild(_rate = Text("", 18, UiTheme.Muted, false));
        head.AddChild(points);
        var x = Hud.MakeButton(new Vector2(44, 44));
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        x.Icon = UiTheme.Picture("zeichen_schliessen");
        x.IconAlignment = HorizontalAlignment.Center;
        x.Pressed += Closed;
        head.AddChild(x);
        all.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });

        var body = Box<HBoxContainer>(0);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        all.AddChild(body);
        body.AddChild(_tree = new Tree { CustomMinimumSize = Field, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore });
        foreach (var t in ResearchTree.All) _nodes.Add((t, new TechNode(_tree, PlaceOf(t), t.Name, PictureOf(t.Tech), Kinds[(int)t.Kind].color, t.Branch is Branch.Tech or Branch.Green or Branch.Sun or Branch.Water ? 0 : t.Branch == Branch.Coal && t.Step >= 2 ? -1 : 1, () => { _picked = t.Tech; Refresh(); })));
        var core = new Panel { Position = Middle - new Vector2(Core, Core) / 2, Size = new Vector2(Core, Core), MouseFilter = MouseFilterEnum.Ignore };
        core.AddThemeStyleboxOverride("panel", UiTheme.Key("knopf_gedrueckt"));
        _tree.AddChild(core);
        PictureIn(core, UiTheme.Picture("symbol_kraftwerk"), Core - 16);
        body.AddChild(BuildRealm());

        body.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(2, 0), MouseFilter = MouseFilterEnum.Ignore });
        var side = Pad(24, 34, 24, 34);
        side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(side);
        var right = Box<VBoxContainer>(10);
        side.AddChild(right);
        right.AddChild(_picture = new TextureRect { CustomMinimumSize = new Vector2(0, 126), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore });
        right.AddChild(_name = Text("", 30, UiTheme.Text));
        right.AddChild(_effect = Wrap(Text("", 20, UiTheme.Text, false)));
        right.AddChild(_pointCost = new Cost());
        right.AddChild(_probeCost = new Cost());
        right.AddChild(_note = Wrap(Text("", 20, UiTheme.Muted, false)));
        right.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });
        right.AddChild(_do = Hud.MakeButton(new Vector2(0, 64)));
        _do.Pressed += () => { if (_on is { } l) Sim.Do(CommandType.BoardResearch, (int)_step, 0, c: (int)l); else Sim.Do(CommandType.Research, (int)_picked); Refresh(); };
        Visible = false;
    }

    // ---- Bausteine ----

    static T Box<T>(int gap) where T : BoxContainer, new() { var b = new T { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static MarginContainer Pad(int left, int top, int right, int bottom)
    {
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var (side, v) in new[] { ("left", left), ("top", top), ("right", right), ("bottom", bottom) }) m.AddThemeConstantOverride("margin_" + side, v);
        return m;
    }
    static Label Text(string text, int size, Color color, bool strong = true)
    {
        var l = new Label { Text = text, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        l.AddThemeFontOverride("font", strong ? UiTheme.SemiBold : UiTheme.Medium);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
    static Label Wrap(Label l) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l; }
    static HBoxContainer With(string picture, Label label)
    {
        var row = Box<HBoxContainer>(9);
        row.AddChild(new TextureRect { Texture = UiTheme.Picture(picture), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(label);
        return row;
    }

    /// <summary>Bild mitten in ein Kästchen, höchstens so groß wie room, etwas über der unteren Kante.</summary>
    static TextureRect PictureIn(Control on, Texture2D picture, float room)
    {
        var size = picture.GetSize();
        size = (size * Math.Min(1, room / Math.Max(size.X, size.Y))).Round();
        var p = new TextureRect
        {
            Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
            Size = size, Position = ((on.Size - size) / 2).Round() - new Vector2(0, 3),
        };
        on.AddChild(p);
        return p;
    }

    /// <summary>Hintergrund des Baums mit den Linien.</summary>
    sealed partial class Tree : Control
    {
        readonly List<(Vector2 a, Vector2 b, bool done)> _lines = new();
        public void Set(List<(Vector2, Vector2, bool)> lines) { if (lines.SequenceEqual(_lines)) return; _lines.Clear(); _lines.AddRange(lines); QueueRedraw(); }
        public override void _Draw()
        {
            foreach (var (a, b, done) in _lines.OrderBy(l => l.done)) DrawLine(a, b, done ? Reached : Line, 6);
        }
    }

    /// <summary>Eine Stufe im Baum: Knopf mit Bild, Name daneben oder darunter, unten ein Streifen in der Farbe der Richtung, wenn sie erforscht ist.</summary>
    sealed class TechNode
    {
        public readonly Vector2 At;
        readonly Button _button;
        readonly TextureRect _image;
        readonly Label _name;
        readonly ColorRect _strip;
        readonly Texture2D _color, _gray, _black;
        TechState? _state;

        /// <param name="side">Der Name steht: 0 darunter, 1 rechts, -1 links</param>
        public TechNode(Control on, Vector2 at, string name, string picture, Color strip, int side, Action pick, float wide = 130)
        {
            At = at;
            _button = Hud.MakeButton(new Vector2(Node, Node));
            (_button.Position, _button.Size, _button.ToggleMode, _button.ThemeTypeVariation) = (At - new Vector2(Node, Node) / 2, new Vector2(Node, Node), true, UiTheme.ToolButton);
            _button.Pressed += pick;
            on.AddChild(_button);
            (_color, _gray, _black) = (UiTheme.Picture(picture), UiTheme.Gray(picture), UiTheme.Black(picture));
            _image = PictureIn(_button, _color, Node - 16);
            _strip = new ColorRect { Color = strip, Position = new Vector2(8, Node - 9), Size = new Vector2(Node - 16, 4), MouseFilter = MouseFilterEnum.Ignore };
            _button.AddChild(_strip);
            bool below = side == 0;
            _name = Text(below && wide <= 130 ? name.Replace(' ', '\n') : name, 18, UiTheme.Text); // nebeneinander ist nur Platz für ein Wort
            (_name.Size, _name.Position, _name.HorizontalAlignment) = below ? (new Vector2(wide, 26), At + new Vector2(-wide / 2, Node / 2 + 5), HorizontalAlignment.Center)
                : side < 0 ? (new Vector2(150, 48), At + new Vector2(-Node / 2 - 162, -24), HorizontalAlignment.Right) : (new Vector2(130, 48), At + new Vector2(Node / 2 + 12, -24), HorizontalAlignment.Left);
            if (_name.Position.X < 4) (_name.Position, _name.HorizontalAlignment) = (new Vector2(4, _name.Position.Y), HorizontalAlignment.Left); // am linken Rand wäre der Anfang abgeschnitten
            _name.VerticalAlignment = below ? VerticalAlignment.Top : VerticalAlignment.Center;
            _name.AddThemeConstantOverride("line_spacing", -2);
            _name.AddThemeColorOverride("font_outline_color", Ground); // eine Linie, die dem Namen zu nah kommt, hört davor auf
            _name.AddThemeConstantOverride("outline_size", 14);
            if (!below) Wrap(_name);
            _name.MouseFilter = MouseFilterEnum.Ignore;
            on.AddChild(_name);
        }

        public void Show(TechState state, bool picked)
        {
            _button.SetPressedNoSignal(picked);
            if (state == _state) return;
            _state = state;
            _button.Visible = state != TechState.Hidden;
            _button.Disabled = state == TechState.Dark; // davon verrät auch ein Klick nichts
            _button.AddThemeStyleboxOverride("normal", UiTheme.Key(state switch { TechState.Done => "knopf_gedrueckt", TechState.Open => "knopf", _ => "knopf_aus" }));
            _button.SelfModulate = state == TechState.Dark ? new Color(0.6f, 0.6f, 0.6f) : Colors.White;
            _image.Texture = state switch { TechState.Dark => _black, TechState.Next => _gray, _ => _color };
            _strip.Visible = state == TechState.Done;
            _name.Visible = state is TechState.Next or TechState.Open or TechState.Done;
            _name.AddThemeColorOverride("font_color", state == TechState.Next ? Off : UiTheme.Text);
        }
    }

    /// <summary>„520 von 1.500“ mit Balken.</summary>
    sealed partial class Cost : VBoxContainer
    {
        readonly TextureRect _icon = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore };
        readonly Label _what = Text("", 20, UiTheme.Muted, false), _value = Text("", 20, UiTheme.Text);
        readonly DetailPanel.Gauge _bar = new() { CustomMinimumSize = new Vector2(0, 22) };
        string _shown = "";

        public Cost()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", 4);
            AddChild(new Control { CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore });
            var row = Box<HBoxContainer>(9);
            _what.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(_icon); row.AddChild(_what); row.AddChild(_value);
            AddChild(row);
            AddChild(_bar);
        }

        public void Show(string picture, string what, long have, long need)
        {
            Visible = need > 0;
            if (_shown != picture) { _shown = picture; _icon.Texture = UiTheme.Picture(picture); }
            _what.Text = what;
            _value.Text = T($"{have:N0} von {need:N0}");
            _value.AddThemeColorOverride("font_color", have >= need ? UiTheme.Text : UiTheme.Muted);
            _bar.Set((double)have / Math.Max(1, need), -1);
        }
    }

    // ---- Bedienen ----

    public void Toggle()
    {
        if (Visible) { Visible = false; return; }
        if (!Sim.LabsFree && Sim.Realm.Top == null) return;
        Visible = true;
        PickLayer(Main.OnMap && Main.BoardUi?.Layer is { } l ? l : null);
        if (_on != null) return;
        // Zuerst, was man bezahlen kann, sonst bleibt stehen, was zuletzt offen war
        var free = ResearchTree.All.Where(t => Sim.CanResearch(t.Tech)).ToArray();
        if (free.Length > 0 && !Sim.CanResearch(_picked)) _picked = free[0].Tech;
        else if (Sim.StateOf(_picked) is TechState.Done or TechState.Hidden && ResearchTree.All.FirstOrDefault(t => t.Ready && Sim.StateOf(t.Tech) == TechState.Open) is { } next) _picked = next.Tech;
        Refresh();
    }

    int Payable => ResearchTree.All.Count(t => Sim.CanResearch(t.Tech)) + PayableAbove;
    /// <summary>Kann man mehr erforschen als beim letzten Blick ins Fenster?</summary>
    public bool News { get { int now = Payable; if (now < _seen) _seen = now; return now > _seen; } }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var room = GetParent<Control>().Size;
        Size = room;
        float fit = Math.Min(1, Math.Min((room.X - 32) / Window.X, (room.Y - 32) / Window.Y));
        (_panel.Size, _panel.Scale) = (Window, new Vector2(fit, fit));
        _panel.Position = ((room - Window * fit) / 2).Round();
        Refresh();
    }

    // ---- Inhalt ----

    void Refresh()
    {
        _seen = Payable;
        ShowLayers();
        if (_on is { } layer) { ShowRealm(layer); return; }
        _points.Text = $"{Sim.Points:N0}";
        double rate = Sim.PointsPerMinute;
        _rate.Text = rate >= 0.5 ? T($"+{rate:N0} pro Minute") : "";
        for (int i = 0; i < Kinds.Length; i++)
        {
            int have = Sim.ProbesOf((Probe)i);
            _probes[i].Text = $"{have:N0}";
            // Eine Sorte erscheint, wenn man sie hat oder eine sichtbare Richtung sie braucht
            _probes[i].GetParent<Control>().Visible = have > 0 || Enum.GetValues<Branch>().Any(b => ResearchTree.ProbeOf(b) == (Probe)i && Sim.IsVisible(b));
        }
        var lines = new List<(Vector2, Vector2, bool)>();
        foreach (var (info, n) in _nodes)
        {
            var state = Sim.StateOf(info.Tech);
            n.Show(state, info.Tech == _picked);
            if (state == TechState.Hidden) continue;
            var from = info is { Step: 0, Branch: Branch.Sun or Branch.Water } ? Middle + new Vector2(info.Branch == Branch.Sun ? -52 : 52, -52) : info.Step == 0 || info.Branch == Branch.Coal ? Middle : _nodes[(int)info.Tech - 1].Node.At;
            lines.Add((from, n.At, state == TechState.Done));
        }
        _tree.Set(lines);
        ShowPicked();
    }

    (Layer? On, int Step) _headOf = (null, -1);
    /// <summary>Manche Stufen heißen auf zwei Ebenen gleich, etwa Hochspannung. Deshalb zählt die Stufe selbst und nicht ihr Name.</summary>
    void Head(Layer? on, int step, string name, string effect, string picture)
    {
        if (_headOf == (on, step)) return;
        _headOf = (on, step);
        (_name.Text, _effect.Text) = (name, effect);
        var p = UiTheme.Picture(picture);
        _picture.Texture = p; _picture.CustomMinimumSize = new Vector2(0, Math.Min(126, p.GetHeight() * (p.GetHeight() < 45 ? 2 : 1.5f)));
    }

    void ShowPicked()
    {
        var t = ResearchTree.Of(_picked);
        var state = Sim.StateOf(_picked);
        var kind = Kinds[(int)t.Kind];
        Head(null, (int)_picked, t.Name, t.Effect, PictureOf(_picked));
        bool open = state == TechState.Open && t.Ready;
        _pointCost.Show("forschungspunkte", T("Forschungspunkte"), Sim.Points, state == TechState.Done ? 0 : t.Points);
        _probeCost.Show(kind.picture, T(kind.name), Sim.ProbesOf(t.Kind), state == TechState.Done ? 0 : t.Probes);
        _note.Text = state == TechState.Done ? "" : !t.Ready ? T("In der Region gibt es das noch nicht, es kommt in einer späteren Version.") + (t.Elsewhere != "" ? " " + t.Elsewhere : "")
            : state != TechState.Open ? T($"Vorher kommt {ResearchTree.All[(int)_picked - 1].Name}.")
            : t.Probes == 0 ? Sim.Labs.Count == 0 ? T("Forschungspunkte kommen aus Laboren. Du findest sie im Baukatalog.") : T("Die erste Stufe braucht keine Proben.")
            : T($"{T(kind.name)} kommen aus {T(kind.from)}, mit Vertrag doppelt so schnell.");
        _note.Visible = _note.Text != "";
        _do.Text = state == TechState.Done ? T("Erforscht") : T("Erforschen");
        _do.Disabled = !open || !Sim.CanResearch(_picked);
    }
}
