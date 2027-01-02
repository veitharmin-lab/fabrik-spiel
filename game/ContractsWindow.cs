using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Vertragsfenster: oben alle Städte als Liste zum Vergleichen (DealList.cs), darunter der gewählte Vertrag als schmales Blatt Papier (DealSheet.cs) und die
/// Diagramme, was er bringt (DealCharts.cs). Farben und Papier nach ui/vertraege/vertraege.md. Das Spiel läuft dahinter weiter.
/// Je Stufe ein Reiter: die jetzige sichtbar, die nächste grau, die übernächste schwarz (so von Veith entschieden). Neben der Überschrift stehen später
/// „Ansehen“ und „Konkurrenten“, siehe RivalsParts.cs.
/// </summary>
public partial class ContractsWindow : Control
{
    public required Func<World> Game;
    public required Action Closed;
    /// <summary>Schlägt im Lexikon nach, was Verträge sind.</summary>
    public Action Read = () => { };
    /// <summary>Steht das Spiel gerade? Dann wirkt ein Umbau erst, wenn es weitergeht.</summary>
    public Func<bool> Paused = () => false;
    Button _book = null!;
    internal Rect2 BookRect => _book.GetGlobalRect();
    World Sim => Game();

    enum Tier { Cities, Region, Later }

    static readonly Color Ground = new("20262c"), Line = new("3a434c"), Hollow = new("14181d"), Copper = new("c87f4f"), Warning = Chart.Warning;
    // Papier gibt es nur für Verträge
    static readonly Color Paper = new("d9d5c8"), Ink = new("23282d"), SoftInk = new("565c5e"), WarnInk = new("9a4316"), PaperLine = new("b9b5a8");

    Tier _tier;
    Control _tiers = null!; // die Reihe darüber
    int _picked = -1; // Nummer der Stadt
    bool _sure;       // einmal auf Kündigen geklickt
    long _seen;       // Angebote beim letzten Blick ins Fenster

    PanelContainer _panel = null!;
    Label _money = null!, _free = null!, _cityName = null!, _cityWish = null!, _nothing = null!;
    readonly Button[] _tabs = new Button[3];
    readonly Control[] _pages = new Control[3];
    Control _single = null!, _list = null!;
    PowerBar _use = null!;
    CityPicture _picture = null!;
    DealRow[] _rows = [];
    VBoxContainer _rowBox = null!;
    Sheet _sheet = null!;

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
        var all = Column(0);
        _panel.AddChild(all);

        var head = Row(16, 40, 72);
        all.AddChild(head.outer);
        BuildMainTabs(head.inner);
        head.inner.AddChild(_money = Text("", 24, UiTheme.Text));
        head.inner.AddChild(_book = LexiconWindow.BookButton(Read));
        _book.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var x = Hud.MakeButton(new Vector2(44, 44));
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        x.Icon = UiTheme.Picture("zeichen_schliessen");
        x.IconAlignment = HorizontalAlignment.Center;
        x.Pressed += Closed;
        head.inner.AddChild(x);
        all.AddChild(Rule(Line));

        var deals = MainPages(all);
        var tabs = Row(8, 40, 76);
        deals.AddChild(tabs.outer);
        tabs.inner.AddChild(_tiers = Flat(8));
        foreach (var tier in Enum.GetValues<Tier>())
        {
            var b = _tabs[(int)tier] = Hud.MakeButton(new Vector2(168, 52));
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Text = tier switch { Tier.Cities => T("Städte"), Tier.Region => T("Regionen"), _ => "" };
            if (tier == Tier.Region) foreach (var state in new[] { "", "pressed_", "hover_", "hover_pressed_" }) b.AddThemeColorOverride($"font_{state}color", UiTheme.Muted);
            if (tier == Tier.Later) b.AddChild(new ColorRect { Color = Black, Position = new Vector2(38, 16), Size = new Vector2(92, 16), MouseFilter = MouseFilterEnum.Ignore });
            b.Pressed += () => { _tier = tier; Refresh(); };
            _tiers.AddChild(b);
        }
        tabs.inner.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        tabs.inner.AddChild(BuildFree());
        deals.AddChild(_pages[0] = BuildCities());
        deals.AddChild(_pages[1] = BuildAhead("w_region_grau", T("Ganze Regionen als Kunden, jede mit eigenen Wünschen. Den Preis bestimmst du dort selbst."), T("Kommt, wenn deine Region fertig ist und dein Strom hinaus ins Land geht.")));
        deals.AddChild(_pages[2] = BuildAhead("w_land_schwarz", null, null));
        Visible = false;
    }
    static readonly Color Black = new("0b0e11");

    // ---- Bausteine ----

    static VBoxContainer Column(int gap) { var b = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static (MarginContainer outer, HBoxContainer inner) Row(int gap, int side, float height)
    {
        var outer = Pad(side, 0, side, 0);
        outer.CustomMinimumSize = new Vector2(0, height);
        var inner = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inner.AddThemeConstantOverride("separation", gap);
        outer.AddChild(inner);
        return (outer, inner);
    }
    static MarginContainer Pad(int left, int top, int right, int bottom)
    {
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var (side, v) in new[] { ("left", left), ("top", top), ("right", right), ("bottom", bottom) }) m.AddThemeConstantOverride("margin_" + side, v);
        return m;
    }
    static ColorRect Rule(Color c) => new() { Color = c, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore };
    static Label Text(string text, int size, Color color, bool strong = true)
    {
        var l = new Label { Text = text, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        l.AddThemeFontOverride("font", strong ? UiTheme.SemiBold : UiTheme.Medium);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
    static T Wrap<T>(T l) where T : Label { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l; }

    /// <summary>Kästchen für das Vertrauen.</summary>
    sealed partial class TrustBar : Control
    {
        readonly Color _full, _empty;
        int _value;
        public TrustBar(Color full, Color empty) { (_full, _empty) = (full, empty); CustomMinimumSize = new Vector2(ContractRules.MaxTrust * 24 - 4, 12); SizeFlagsVertical = SizeFlags.ShrinkCenter; SizeFlagsHorizontal = SizeFlags.ShrinkEnd; MouseFilter = MouseFilterEnum.Ignore; }
        public int Value { set { if (_value != value) { _value = value; QueueRedraw(); } } }
        public override void _Draw() { for (int i = 0; i < ContractRules.MaxTrust; i++) DrawRect(i < _value ? new Rect2(i * 24, 0, 20, 12) : new Rect2(i * 24 + 1, 1, 18, 10), i < _value ? _full : _empty, i < _value, i < _value ? -1 : 2); }
    }

    /// <summary>Balken aus Abschnitten, mit einem Strich für das, was nötig ist.</summary>
    sealed partial class PowerBar : Control
    {
        (double part, Color color)[] _parts = [];
        double? _mark;
        /// <summary>Der leere Teil. Auf hellem Papier sähe ein dunkler voll aus.</summary>
        public Color Ground = Hollow;
        public PowerBar() { CustomMinimumSize = new Vector2(0, 24); MouseFilter = MouseFilterEnum.Ignore; }
        public void Set(double? mark, params (double, Color)[] parts) { (_parts, _mark) = (parts, mark); QueueRedraw(); }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Ground);
            float x = 4, room = Size.X - 8;
            foreach (var (part, color) in _parts)
            {
                float w = Mathf.Round((float)Math.Clamp(part, 0, 1) * room / 2) * 2;
                w = Math.Min(w, 4 + room - x);
                if (w >= 2) DrawRect(new Rect2(x, 4, w - (x + w < 4 + room ? 2 : 0), Size.Y - 8), color);
                x += w;
            }
            if (_mark is not { } mark) return;
            float at = 4 + Mathf.Round((float)Math.Clamp(mark, 0, 1) * (room - 4) / 2) * 2;
            DrawRect(new Rect2(at - 2, -4, 8, Size.Y + 8), Paper);
            DrawRect(new Rect2(at, -4, 4, Size.Y + 8), Ink);
        }
    }

    // ---- Seiten ----

    /// <summary>Eine Stufe, die noch nicht dran ist: Bild und höchstens ein Satz.</summary>
    static Control BuildAhead(string picture, string? text, string? when)
    {
        var page = Pad(40, 8, 40, 24);
        page.SizeFlagsVertical = SizeFlags.ExpandFill;
        var box = Column(24);
        page.AddChild(box);
        if (text != null) box.AddChild(Text(text, 24, UiTheme.Muted));
        if (when != null) box.AddChild(Text(when, 20, UiTheme.Muted, false));
        box.AddChild(new TextureRect
        {
            Texture = UiTheme.Picture(picture), TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
        });
        return page;
    }

    static readonly Color Own = new("6d7b86");
    readonly Label[] _freeParts = new Label[3];

    /// <summary>Wie viel Strom noch frei ist und wohin der andere geht, rechts neben den Reitern.</summary>
    Control BuildFree()
    {
        var box = Column(3);
        box.CustomMinimumSize = new Vector2(700, 0); box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var line = Flat();
        var name = Text(T("Freie Leistung"), 18, UiTheme.Muted, false);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(_free = Text("", 20, UiTheme.Text));
        box.AddChild(line);
        box.AddChild(_use = new PowerBar { CustomMinimumSize = new Vector2(0, 14) });
        var parts = Flat(16);
        box.AddChild(parts);
        foreach (var (i, color) in new[] { Overview.Deal, Overview.Ochre, Own }.Index())
        {
            var part = Flat(6);
            part.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
            part.AddChild(_freeParts[i] = Text("", 18, UiTheme.Muted, false));
            parts.AddChild(part);
        }
        return box;
    }

    Control BuildCities()
    {
        var page = Pad(40, 0, 40, 16);
        page.SizeFlagsVertical = SizeFlags.ExpandFill;
        var all = Column(0);
        page.AddChild(all);
        all.AddChild(DealRow.Head());
        all.AddChild(_list = _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        _scroll.AddChild(_rowBox = Column(0));
        _rowBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        all.AddChild(Gap(10));
        all.AddChild(_sheet = new Sheet(Sign, Cancel, () => Closed()));
        all.AddChild(_nothing = Wrap(Text("", 20, UiTheme.Muted, false)));
        all.AddChild(Gap(12));

        var below = Flat(20);
        below.SizeFlagsVertical = SizeFlags.ExpandFill;
        all.AddChild(below);
        // Vor dem ersten Vertrag: die Stadt, um die es geht, neben den Diagrammen
        var one = Column(4);
        one.CustomMinimumSize = new Vector2(330, 0);
        below.AddChild(_single = one);
        one.AddChild(_picture = new CityPicture { SizeFlagsVertical = SizeFlags.ExpandFill });
        one.AddChild(_cityName = Text("", 24, UiTheme.Text));
        one.AddChild(_cityWish = Wrap(Text("", 18, UiTheme.Muted, false)));

        _charts = new DealCharts(Game);
        below.AddChild(_board = new ChartBoard("vertraege", _charts.Modules(), DealCharts.Standard) { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        for (int i = 0; i < _ranges.Length; i++)
        {
            int mine = i;
            _ranges[i] = ChartBoard.Chip(T(DealCharts.Ranges[i].name));
            _ranges[i].Pressed += () => { _charts.Range = mine; _drawn = default; Refresh(); };
            _board.Bar.AddChild(_ranges[i]);
        }
        return page;
    }

    // ---- Bedienen ----

    public void Toggle()
    {
        if (Visible) { Visible = false; return; }
        if (!Available) return;
        Visible = true;
        _tier = Tier.Cities;
        _sure = false;
        _drawn = default;
        // Ein neues Angebot zuerst, das sich auch liefern lässt. Alle anderen sind in der Liste markiert, ohne Strom gäbe es zu ihnen nichts zu vergleichen
        int fresh = IndexWhere(c => c.Offer != null && c.Contract == null), ready = IndexWhere(c => c.Offer is { Fits: true } && c.Contract == null);
        if (fresh >= 0 && News) _picked = ready >= 0 ? ready : IndexWhere(c => c.Contract != null) is >= 0 and var runs ? runs : fresh;
        OpenMain(fresh >= 0 && News);
        Refresh();
    }

    public override void _ExitTree() { _calc.Drop(); _more.Drop(); }

    public void Pick(City c) { OpenMain(true); _picked = IndexWhere(o => o == c); _sure = false; Refresh(); }

    int IndexWhere(Func<City, bool> f) { for (int i = 0; i < Sim.Cities.Count; i++) if (f(Sim.Cities[i])) return i; return -1; }

    /// <summary>Gibt es ein Angebot, das man noch nicht gesehen hat?</summary>
    public bool News => Offers(Sim) is var o && o != 0 && o != _seen;
    static long Offers(World w) { long sum = 0; for (int i = 0; i < w.Cities.Count; i++) if (w.Cities[i].Offer is { } o) sum = sum * 1_000_003 + o.Kw + i; return sum; }

    void Sign() { _sure = false; Sim.Do(CommandType.SignContract, _picked); Refresh(); }
    void Cancel()
    {
        if (!_sure) { _sure = true; Refresh(); return; }
        _sure = false;
        Sim.Do(CommandType.CancelContract, _picked);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible) { _calc.Drop(); _more.Drop(); return; } // zu heißt: nichts rechnet mehr nebenher
        var room = GetParent<Control>().Size;
        Size = room;
        // Feste Aufteilung: Bei wenig Platz, etwa mit großer Oberfläche, schrumpft das ganze Fenster
        var size = new Vector2(1520, 856);
        float fit = Math.Min(1, Math.Min((room.X - 32) / size.X, (room.Y - 32) / size.Y));
        (_panel.Size, _panel.Scale) = (size, new Vector2(fit, fit));
        _panel.Position = ((room - size * fit) / 2).Round();
        Refresh();
    }

    // ---- Inhalt ----

    void Refresh()
    {
        _money.Text = T($"{Sim.Money:N0} $");
        if (!RefreshMain()) return;
        _seen = Offers(Sim);
        _tiers.Visible = !Sim.Realm.Boards.Any(); // im Land stehen die Preise an den Orten und bei den Konkurrenten
        if (!_tiers.Visible) _tier = Tier.Cities;
        _pages[0].AddThemeConstantOverride("margin_top", _tiers.Visible ? 0 : 24);
        for (int i = 0; i < _tabs.Length; i++) { _tabs[i].SetPressedNoSignal(i == (int)_tier); _pages[i].Visible = i == (int)_tier; }
        if (_tier != Tier.Cities) return;
        if (_picked < 0 || _picked >= Sim.Cities.Count) _picked = Math.Max(0, IndexWhere(c => c.Offer != null || c.Contract != null));
        bool first = Sim.ContractIncome == 0 && Sim.Cities.All(c => c.Contract == null) && Sim.Cities.Count(c => c.Offered) == 1;
        if (first) _picked = IndexWhere(c => c.Offered);
        var city = Sim.Cities[_picked];
        _single.Visible = first && _board.Shown <= 3; // wer mehr Diagramme will, braucht den Platz
        if (first)
        {
            _picture.Show(Sim, city);
            _cityName.Text = city.Name;
            _cityWish.Text = city.Type.Wish;
        }
        bool stale = Paused() && Sim.Unchecked; // läuft das Spiel, gilt ein Umbau schon mit dem nächsten Schritt
        ShowList(first, stale);
        _calc.Want(Sim, _picked, stale ? null : DealTwin.CaseOf(city));
        // Die Erweiterung erst danach, sonst rechneten vier Welten zugleich
        bool grows = !stale && DealTwin.CaseOf(city, more: true) is TwinCase.More && (_more.Result != null || _calc.Result != null && !_calc.Busy);
        _more.Want(Sim, _picked, grows ? TwinCase.More : null);
        _sheet.Visible = city.Contract != null || city.Offer != null;
        _nothing.Visible = !_sheet.Visible;
        _nothing.Text = Why(Sim, city);
        if (_sheet.Visible) _sheet.Show(Sim, city, first, _sure, _calc.Result, _more.Result, _calc.Busy, stale);
        ShowCharts(first, stale);
    }

    readonly DealCalc _calc = new(), _more = new();
    /// <summary>Für die Prüfläufe.</summary>
    internal TwinResult? Twin => _calc.Result;
    internal bool Calculating => _calc.Busy;
    internal int Changes => _calc.Version;
    /// <summary>Wo das Blatt steht und ob sein Text hineinpasst.</summary>
    internal (Rect2 At, bool Holds) Paged => (_sheet.GetGlobalRect(), _sheet.Holds);
    DealCharts _charts = null!;
    ChartBoard _board = null!;
    readonly Button[] _ranges = new Button[DealCharts.Ranges.Length];
    (World?, long second, int city, int version, bool signed, bool stale) _drawn;

    /// <summary>Einmal je Spielsekunde und wenn sich etwas geändert hat. Jedes Bild neu zu malen wäre verschwendet.</summary>
    void ShowCharts(bool first, bool stale)
    {
        var now = (Sim, Sim.History.Seconds, _picked, _calc.Version, Sim.Cities[_picked].Contract != null, stale);
        if (now == _drawn) return;
        _drawn = now;
        (_charts.City, _charts.Twin, _charts.Busy, _charts.Stale) = (_picked, _calc.Result, _calc.Busy, stale);
        for (int i = 0; i < _ranges.Length; i++) _ranges[i].SetPressedNoSignal(i == _charts.Range);
        _charts.Prepare();
        _board.Standard = first ? DealCharts.First : DealCharts.Standard;
        _board.Refresh();
    }

    static string Minutes(long ticks) => (long)Math.Ceiling(Math.Max(0, ticks) / (60.0 * World.TicksPerSecond)) is var m && m == 1 ? T("einer Minute") : T($"{m} Minuten");

    void ShowList(bool first, bool stale)
    {
        int can = Sim.PossibleKw, deals = Sim.Cities.Sum(c => c.Contract?.SuppliedKw ?? 0), sold = Sim.SuppliedKw - deals, own = Sim.PlantsKw - Sim.SuppliedKw; // alles andere: Fabrik, Labore, Speicher, Fernleitung und Verlust
        // Hängt die Stadt an anderen Kabeln, sagt die ganze freie Leistung nichts über sie. Und ist ein Kabel unterbrochen, sähe wenig mögliche Leistung nach stehenden Kraftwerken aus
        var here = Sim.Cities[_picked]; string free = Units.Filled(Sim.FreeKw, can, power: true);
        _free.Text = here.Contract is { Lacking: true } && here.Connected && can > 0 && !Sim.Near<Source>(here) ? T($"{free}, Kabel unterbrochen") : here.Connected && Sim.FreeKw - here.NetFreeKw >= PowerRules.HouseKw ? T($"{free}, davon hier {Units.Power(here.NetFreeKw)}") : free;
        double whole = Math.Max(1, can);
        _use.Set(null, (deals / whole, Overview.Deal), (sold / whole, Overview.Ochre), (own / whole, Own));
        (_freeParts[0].Text, _freeParts[1].Text, _freeParts[2].Text) = (T($"{Units.Power(deals)} für Verträge"), T($"{Units.Power(sold)} für Häuser"), T($"{Units.Power(own)} {Rest()}"));
        if (_rows.Length != Sim.Cities.Count)
        {
            foreach (var r in _rows) r.QueueFree();
            _rows = Sim.Cities.Select((c, i) => new DealRow(() => { _picked = i; _sure = false; Refresh(); })).ToArray();
            foreach (var r in _rows) _rowBox.AddChild(r);
            _order = [];
        }
        // Was läuft, steht oben, dann die Angebote, dann der Rest. Innerhalb bleibt die Reihenfolge der Städte
        var order = Enumerable.Range(0, _rows.Length).OrderBy(i => Sim.Cities[i].Contract != null ? 0 : Sim.Cities[i].Offer != null ? 1 : Sim.Cities[i].Offered ? 2 : 3).ToArray();
        if (!order.SequenceEqual(_order)) { _order = order; for (int i = 0; i < order.Length; i++) _rowBox.MoveChild(_rows[order[i]], i); }
        for (int i = 0; i < _rows.Length; i++) { _rows[i].Visible = !first || i == _picked; _rows[i].Show(Sim, Sim.Cities[i], i == _picked, stale); }
        int most = first ? 1 : Math.Clamp(Sim.Cities.Count(c => c.Offered) + 1, 2, 4); // eine mehr, damit man sieht, dass es weitergeht. Noch mehr nähme den Diagrammen den Platz, dann wird gerollt
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(most, _rows.Count(r => r.Visible)) * DealRow.Height);
    }
    /// <summary>Wohin der Strom geht, den keine Stadt bekommt. Was es nicht gibt, steht auch nicht da.</summary>
    string Rest() => string.Join(", ", new[] { T("Fabrik", "Aufzählung"), Sim.LabKw > 0 ? T("Labore", "Aufzählung") : "", Sim.ChargeKw > 0 ? T("Speicher", "Aufzählung") : "", Sim.ExportKw > 0 ? T("Fernleitung", "Aufzählung") : "", T("Kabelverlust", "Aufzählung") }.Where(t => t != ""));
    int[] _order = [];
    ScrollContainer _scroll = null!;
}
