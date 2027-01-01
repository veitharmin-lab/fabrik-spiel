using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Drei Hauptreiter im Vertragsfenster: Verträge, Ansehen (StandingPage.cs), Konkurrenten (RivalsPage.cs). Hier steht, was alle brauchen.
public partial class ContractsWindow
{
    enum Part { Deals, Standing, Rivals }

    Part _main;
    readonly Button[] _mains = new Button[3];
    readonly ColorRect[] _dots = new ColorRect[3];
    Control _deals = null!;
    StandingPage _standing = null!;
    RivalsPage _rivals = null!;
    static readonly Color Dim = new("949b9b"), Bar = new("9aa9b2");

    void BuildMainTabs(HBoxContainer head)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 44);
        head.AddChild(row);
        foreach (var main in Enum.GetValues<Part>())
        {
            var b = _mains[(int)main] = new Button { Text = main switch { Part.Deals => T("Verträge"), Part.Standing => T("Ansehen"), _ => T("Konkurrenten") }, ToggleMode = true, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.Fill };
            StyleBoxFlat Under(Color c) => new() { DrawCenter = false, BorderColor = c, BorderWidthBottom = 4 };
            foreach (var state in new[] { "normal", "hover", "disabled" }) b.AddThemeStyleboxOverride(state, Under(Colors.Transparent));
            foreach (var state in new[] { "pressed", "hover_pressed" }) b.AddThemeStyleboxOverride(state, Under(UiTheme.Text));
            b.AddThemeFontSizeOverride("font_size", 34);
            b.AddThemeColorOverride("font_color", Dim);
            foreach (var state in new[] { "hover", "pressed", "hover_pressed" }) b.AddThemeColorOverride($"font_{state}_color", UiTheme.Text);
            b.Pressed += () => { _main = main; Refresh(); };
            b.AddChild(_dots[(int)main] = Dot());
            row.AddChild(b);
        }
    }

    static ColorRect Dot() => new() { Color = UiTheme.Text, Size = new Vector2(8, 8), CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore, Visible = false };

    VBoxContainer MainPages(VBoxContainer all)
    {
        var deals = Column(0);
        deals.SizeFlagsVertical = SizeFlags.ExpandFill;
        all.AddChild(_deals = deals);
        all.AddChild(_standing = new StandingPage(() => Sim));
        all.AddChild(_rivals = new RivalsPage(() => Sim));
        return deals;
    }

    /// <summary>Beim Öffnen: ein neues Angebot zuerst, sonst der Reiter vom letzten Mal.</summary>
    void OpenMain(bool deals) { if (deals) _main = Part.Deals; }

    public void ShowRivals() { _main = Part.Rivals; Refresh(); }

    static bool HasStanding(World w) => w.Realm.Standing.Known;
    static bool HasRivals(World w) => w.Realm.Boards.Any(b => w.Realm.Rivals.On(b.Spec.Layer).Any());

    /// <summary>In einer neuen Region redet noch keine Stadt über Verträge, aber alle anderen kennen dich längst.</summary>
    public bool Available => Sim.ContractsKnown || HasStanding(Sim) || HasRivals(Sim);

    /// <summary>Wahr, wenn „Verträge“ offen ist.</summary>
    bool RefreshMain()
    {
        bool standing = HasStanding(Sim), rivals = HasRivals(Sim);
        if (_main == Part.Standing && !standing || _main == Part.Rivals && !rivals) _main = Part.Deals;
        if (_main == Part.Deals && !Sim.ContractsKnown) _main = standing ? Part.Standing : Part.Rivals;
        if (_main == Part.Standing) _groupsSeen = Sim.Tick;
        if (_main == Part.Rivals && _rivals.ShowsNews) _firmsSeen = Sim.Tick;
        (_mains[0].Visible, _mains[1].Visible, _mains[2].Visible) = (Sim.ContractsKnown, standing, rivals);
        var news = new[] { _main != Part.Deals && News, GroupNews, FirmNews };
        for (int i = 0; i < _mains.Length; i++)
        {
            _mains[i].SetPressedNoSignal(i == (int)_main);
            _dots[i].Visible = news[i];
            _dots[i].Position = new Vector2(_mains[i].Size.X + 6, 20);
        }
        (_deals.Visible, _standing.Visible, _rivals.Visible) = (_main == Part.Deals, _main == Part.Standing, _main == Part.Rivals);
        if (_main == Part.Standing) _standing.Refresh();
        if (_main == Part.Rivals) _rivals.Refresh(FirmNews);
        return _main == Part.Deals;
    }

    // ---- Neuigkeiten ----

    // Gilt für das ganze Spiel, nicht für dieses Fenster: Auf einer Reise in eine andere Region entsteht das Fenster neu, die Meldungen reisen mit
    static long _groupsSeen = -1, _firmsSeen = -1, _endedAt = -1;
    static Realm? _seenIn;

    /// <summary>Nur was den Spieler angeht. Was er selbst getan hat, weiß er schon.</summary>
    bool Fresh(bool groups, long seen) => Sim.Realm.Rivals.News.Any(n => n.Tick > seen && (n.Faction >= 0 ? groups : !groups && n.Kind is NewsKind.Arrived or NewsKind.Plans or NewsKind.YouLead or NewsKind.TheyLead or NewsKind.Fight || !groups && n.Kind == NewsKind.PartnerEnds && n.Tick != _endedAt));
    void NewWorld()
    {
        if (_seenIn == Sim.Realm) return;
        // Frisch geladen: Was im Spielstand steht, hat man schon gesehen
        (_seenIn, _groupsSeen, _firmsSeen, _endedAt) = (Sim.Realm, Sim.Tick, Sim.Tick, -1);
    }
    bool GroupNews { get { NewWorld(); return HasStanding(Sim) && Fresh(true, _groupsSeen); } }
    bool FirmNews { get { NewWorld(); return HasRivals(Sim) && Fresh(false, _firmsSeen); } }
    /// <summary>Gibt es irgendwo im Fenster etwas Neues? Für den Punkt am Knopf.</summary>
    public bool AnyNews { get { NewWorld(); return News || GroupNews || FirmNews; } }
    /// <summary>Eine Zeitung fragt nach: Hier kann man noch etwas tun.</summary>
    public bool Urgent => HasStanding(Sim) && Factions.All.Any(f => Sim.Realm.Standing.IsHot(f.Faction));

    // ---- Bausteine ----

    /// <summary>Links die Liste, rechts das Gewählte.</summary>
    static (VBoxContainer left, VBoxContainer right) Halves(Control page)
    {
        page.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.MouseFilter = MouseFilterEnum.Ignore;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);
        row.SetAnchorsPreset(LayoutPreset.FullRect);
        page.AddChild(row);
        var leftPad = Pad(24, 24, 24, 20);
        leftPad.CustomMinimumSize = new Vector2(558, 0);
        row.AddChild(leftPad);
        var left = Column(0);
        leftPad.AddChild(left);
        row.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(2, 0), MouseFilter = MouseFilterEnum.Ignore });
        var rightPad = Pad(46, 24, 50, 24);
        rightPad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(rightPad);
        var right = Column(0);
        rightPad.AddChild(right);
        return (left, right);
    }

    static HBoxContainer Flat(int gap = 0) { var b = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static Control Gap(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };
    static T Wide<T>(T c) where T : Control { c.SizeFlagsHorizontal = SizeFlags.ExpandFill; return c; }
    static T Clip<T>(T l) where T : Label { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; return l; }
    static ScrollContainer Scroll(Control inside)
    {
        var s = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        s.AddChild(Wide(inside));
        return s;
    }
    static void Tint(Label l, Color c) { if (l.GetThemeColor("font_color") != c) l.AddThemeColorOverride("font_color", c); }
    static void Say(Label l, string text) { if (l.Text != text) l.Text = text; }

    /// <summary>Bild in seiner Größe, unten mittig auf einer festen Fläche, nur ganzzahlig vergrößert.</summary>
    sealed partial class Art : Control
    {
        Texture2D? _picture;
        readonly bool _down;
        readonly int _most;
        public Art(float w, float h, bool down = false, int most = 9) { (_down, _most) = (down, most); CustomMinimumSize = new Vector2(w, h); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; }
        public Texture2D? Picture { set { if (_picture != value) { _picture = value; QueueRedraw(); } } }
        public override void _Draw()
        {
            if (_picture == null) return;
            var size = _picture.GetSize();
            float s = Math.Clamp(Mathf.Floor(Math.Min(Size.X / size.X, Size.Y / size.Y)), 1, _most);
            if (size.X > Size.X || size.Y > Size.Y) s = Math.Min(Size.X / size.X, Size.Y / size.Y);
            var at = ((Size - size * s) / 2).Round();
            if (_down) at.Y = Mathf.Round(Size.Y - size.Y * s);
            DrawTextureRect(_picture, new Rect2(at, size * s), false);
        }
    }

    /// <summary>Balken aus Stücken mit festen Grenzen (0 bis 1) und Strichen für Schwellen.</summary>
    sealed partial class MarkBar : Control
    {
        (double from, double to, Color color)[] _parts = [];
        double[] _marks = [];
        readonly int _over;
        public MarkBar(int height, int over = 4) { _over = over; CustomMinimumSize = new Vector2(0, height); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseFilter = MouseFilterEnum.Ignore; }
        public void Set(double[] marks, params (double, double, Color)[] parts)
        {
            if (_marks.AsSpan().SequenceEqual(marks) && _parts.AsSpan().SequenceEqual(parts)) return;
            (_marks, _parts) = (marks, parts);
            QueueRedraw();
        }
        /// <summary>Stücke hintereinander, jedes so breit wie sein Anteil.</summary>
        public void Stack(double[] marks, IEnumerable<(double part, Color color)> parts)
        {
            double at = 0; var all = new List<(double, double, Color)>();
            foreach (var (part, color) in parts) { if (part > 0) all.Add((at, at + part, color)); at += part; }
            Set(marks, all.ToArray());
        }
        float At(double v) => 4 + Mathf.Round((float)Math.Clamp(v, 0, 1) * (Size.X - 8) / 2) * 2;
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Hollow);
            float end = At(1);
            foreach (var (from, to, color) in _parts)
            {
                float a = At(from), b = At(to);
                if (b - a < 2) b = a + 2;
                DrawRect(new Rect2(a, 4, Math.Max(2, b - a - (b < end ? 2 : 0)), Size.Y - 8), color);
            }
            foreach (double mark in _marks)
            {
                float x = At(mark);
                DrawRect(new Rect2(x - 4, -_over, 8, Size.Y + 2 * _over), Ground);
                DrawRect(new Rect2(x - 2, -_over, 4, Size.Y + 2 * _over), UiTheme.Text);
            }
        }
    }

    /// <summary>Eine anklickbare Zeile in der linken Liste.</summary>
    abstract partial class PickRow : PanelContainer
    {
        static readonly StyleBoxFlat Plain = Box(Line, 0, new(0, 0, 0, 0)), Over = Box(Line, 0, new("28313a")), Chosen = Box(new("d5d3c8"), 2, new("2e3740"));
        static StyleBoxFlat Box(Color border, int side, Color ground) => new() { BgColor = ground, BorderColor = border, BorderWidthBottom = 2, BorderWidthTop = side, BorderWidthLeft = side, BorderWidthRight = side, ContentMarginLeft = 18, ContentMarginRight = 22, ContentMarginTop = 6, ContentMarginBottom = 6 };
        bool _over, _picked;
        public Action Click = () => { };

        protected PickRow(int height)
        {
            CustomMinimumSize = new Vector2(0, height);
            MouseEntered += () => { _over = true; Paint(); };
            MouseExited += () => { _over = false; Paint(); };
            GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Click(); };
            MouseFilter = MouseFilterEnum.Pass; // das Mausrad geht an die Liste
            Paint();
        }
        void Paint() => AddThemeStyleboxOverride("panel", _picked ? Chosen : _over ? Over : Plain);
        public bool Picked { get => _picked; set { if (_picked != value) { _picked = value; Paint(); } } }
    }

    /// <summary>Knöpfe nebeneinander, von denen immer einer gewählt ist.</summary>
    sealed partial class Choice : HBoxContainer
    {
        readonly Button[] _buttons;
        public Choice(IEnumerable<string> texts, Vector2 size, int gap, Action<int> click)
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            AddThemeConstantOverride("separation", gap);
            _buttons = texts.Select((t, i) =>
            {
                var b = Hud.MakeButton(size);
                (b.Text, b.ToggleMode, b.ThemeTypeVariation) = (t, true, UiTheme.ToolButton);
                if (size.X == 0) b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                b.Pressed += () => click(i);
                AddChild(b);
                return b;
            }).ToArray();
        }
        public Button this[int i] => _buttons[i];
        public bool Off { set { foreach (var b in _buttons) b.Disabled = value; } }
        public int Picked { set { for (int i = 0; i < _buttons.Length; i++) _buttons[i].SetPressedNoSignal(i == value); } }
    }
}
