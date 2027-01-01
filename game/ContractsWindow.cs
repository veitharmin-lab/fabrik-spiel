using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Vertragsfenster nach ui/vertraege/vertraege.md: links die Städte, rechts der Vertrag als Blatt Papier. Das Spiel läuft dahinter weiter.
/// Je Stufe ein Reiter: die jetzige sichtbar, die nächste grau, die übernächste schwarz (so von Veith entschieden). Neben der Überschrift stehen später
/// „Ansehen“ und „Konkurrenten“, siehe RivalsParts.cs.
/// </summary>
public partial class ContractsWindow : Control
{
    public required Func<World> Game;
    public required Action Closed;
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
    Label _money = null!, _free = null!, _freeInfo = null!, _cityName = null!, _cityWish = null!, _nothing = null!;
    readonly Button[] _tabs = new Button[3];
    readonly Control[] _pages = new Control[3];
    Control _single = null!, _list = null!;
    PowerBar _use = null!;
    CityPicture _picture = null!;
    CityRow[] _rows = [];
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
        var x = Hud.MakeButton(new Vector2(44, 44));
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        x.Icon = UiTheme.Picture("zeichen_schliessen");
        x.IconAlignment = HorizontalAlignment.Center;
        x.Pressed += Closed;
        head.inner.AddChild(x);
        all.AddChild(Rule(Line));

        var deals = MainPages(all);
        var tabs = Row(8, 40, 76);
        deals.AddChild(_tiers = tabs.outer);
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
            tabs.inner.AddChild(b);
        }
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
        public override void _Draw() { for (int i = 0; i < ContractRules.MaxTrust; i++) DrawRect(new Rect2(i * 24, 0, 20, 12), i < _value ? _full : _empty); }
    }

    /// <summary>Balken aus Abschnitten, mit einem Strich für das, was nötig ist.</summary>
    sealed partial class PowerBar : Control
    {
        (double part, Color color)[] _parts = [];
        double? _mark;
        public PowerBar() { CustomMinimumSize = new Vector2(0, 24); MouseFilter = MouseFilterEnum.Ignore; }
        public void Set(double? mark, params (double, Color)[] parts) { (_parts, _mark) = (parts, mark); QueueRedraw(); }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Hollow);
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

    Control BuildCities()
    {
        var page = Pad(24, 0, 40, 20);
        page.SizeFlagsVertical = SizeFlags.ExpandFill;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 32);
        page.AddChild(row);
        var left = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(left);

        // Vor dem ersten Vertrag: nur die eine Stadt
        var single = Pad(16, 0, 16, 8);
        left.AddChild(_single = single);
        single.SetAnchorsPreset(LayoutPreset.FullRect);
        var one = Column(8);
        single.AddChild(one);
        one.AddChild(_picture = new CityPicture { SizeFlagsVertical = SizeFlags.ExpandFill });
        one.AddChild(Rule(Line));
        one.AddChild(_cityName = Text("", 34, UiTheme.Text));
        one.AddChild(_cityWish = Text("", 20, UiTheme.Muted, false));

        // Danach alle Städte
        var list = Column(10);
        left.AddChild(_list = list);
        list.SetAnchorsPreset(LayoutPreset.FullRect);
        var use = Pad(16, 4, 16, 6);
        list.AddChild(use);
        var useBox = Column(6);
        use.AddChild(useBox);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        var name = Text(T("Freie Leistung"), 20, UiTheme.Muted, false);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(name);
        line.AddChild(_free = Text("", 22, UiTheme.Text));
        useBox.AddChild(line);
        useBox.AddChild(_use = new PowerBar());
        useBox.AddChild(_freeInfo = Text("", 18, UiTheme.Muted, false));
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        list.AddChild(scroll);
        scroll.AddChild(_rowBox = Column(0));
        _rowBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        row.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(2, 0), MouseFilter = MouseFilterEnum.Ignore });
        var right = new CenterContainer { CustomMinimumSize = new Vector2(700, 0), MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(right);
        right.AddChild(_sheet = new Sheet(Sign, Cancel, () => Closed()));
        right.AddChild(_nothing = Wrap(Text("", 22, UiTheme.Muted, false)));
        _nothing.CustomMinimumSize = new Vector2(480, 0);
        _nothing.HorizontalAlignment = HorizontalAlignment.Center;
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
        // Ein neues Angebot zuerst, sonst was zuletzt offen war
        int fresh = IndexWhere(c => c.Offer != null && c.Contract == null);
        if (fresh >= 0 && News) _picked = fresh;
        OpenMain(fresh >= 0 && News);
        Refresh();
    }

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
        if (!Visible) return;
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
        _single.Visible = first;
        _list.Visible = !first;
        var city = Sim.Cities[_picked];
        if (first)
        {
            _picture.Show(Sim, city);
            _cityName.Text = city.Name;
            _cityWish.Text = city.Type.Wish;
        }
        else ShowList();
        _sheet.Visible = city.Contract != null || city.Offer != null;
        _nothing.Visible = !_sheet.Visible;
        _nothing.Text = !Sim.Welcome(city) ? T($"{Factions.Of(Factions.Of(city.Type)).Said} {(Factions.Of(Factions.Of(city.Type)).One ? T("will") : T("wollen"))} hier keinen Vertrag mit dir. Woran es liegt, steht unter „Ansehen“.")
            : !city.Offered ? T("Mit dieser Stadt hast du noch keinen Vertrag. Sie meldet sich, wenn andere Städte dir vertrauen.")
            : T($"Du hast hier gekündigt. In {Minutes(city.NoOfferUntil - Sim.Tick)} macht sie dir ein neues Angebot.");
        if (_sheet.Visible) _sheet.Show(Sim, city, first, _sure);
    }

    static string Minutes(long ticks) => (long)Math.Ceiling(Math.Max(0, ticks) / (60.0 * World.TicksPerSecond)) is var m && m == 1 ? T("einer Minute") : T($"{m} Minuten");

    void ShowList()
    {
        int can = Sim.PossibleKw, deals = Sim.Cities.Sum(c => c.Contract?.SuppliedKw ?? 0), sold = Sim.SuppliedKw - deals, own = Sim.FactoryKw + Sim.LossKw;
        _free.Text = Units.Filled(Sim.FreeKw, can, power: true);
        double whole = Math.Max(1, can);
        _use.Set(null, (deals / whole, Copper), (sold / whole, Copper.Darkened(0.35f)), (own / whole, new Color("6d7b86")));
        _freeInfo.Text = T($"{Units.Power(deals)} für Verträge, {Units.Power(sold)} normaler Verkauf, {Units.Power(own)} Fabrik und Kabelverlust");
        if (_rows.Length != Sim.Cities.Count)
        {
            foreach (var r in _rows) r.QueueFree();
            _rows = Sim.Cities.Select((c, i) => new CityRow(() => { _picked = i; _sure = false; Refresh(); })).ToArray();
            foreach (var r in _rows) _rowBox.AddChild(r);
        }
        for (int i = 0; i < _rows.Length; i++) _rows[i].Show(Sim, Sim.Cities[i], i == _picked);
    }

    /// <summary>Warum kommt der Strom für einen Vertrag nicht an?</summary>
    public static string WhyShort(World w, City c) => !c.Connected ? T("Kein Kabel zur Stadt") : w.HasSun(c) && w.SunArc == 0 ? T("Zu wenig Strom in der Nacht") : w.Near<Turbine>(c) && WindRules.IsCalm(w.WindPercent) ? T("Zu wenig Strom in der Flaute") : c.NetFreeKw >= PowerRules.HouseKw ? T("Zu wenig Kabel") : T("Zu wenig Strom");

    sealed partial class CityRow : PanelContainer
    {
        static readonly StyleBoxFlat Plain = Box(Line, 0, new(0, 0, 0, 0)), Over = Box(Line, 0, new("28313a")), Chosen = Box(new("d5d3c8"), 2, new("2e3740"));
        static StyleBoxFlat Box(Color border, int side, Color ground) => new() { BgColor = ground, BorderColor = border, BorderWidthBottom = 2, BorderWidthTop = side, BorderWidthLeft = side, BorderWidthRight = side, ContentMarginLeft = 16, ContentMarginRight = 20, ContentMarginTop = 8, ContentMarginBottom = 8 };
        readonly CityPicture _icon = new() { Landmark = true, CustomMinimumSize = new Vector2(84, 76) };
        readonly Label _name = Text("", 22, UiTheme.Text), _info = Text("", 18, UiTheme.Muted, false), _kw = Text("", 22, UiTheme.Text);
        readonly TrustBar _trust = new(new("9aa9b2"), Hollow);
        readonly ColorRect _dot = new() { Color = UiTheme.Text, CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        bool _over, _picked;

        public CityRow(Action click)
        {
            MouseEntered += () => { _over = true; Paint(); };
            MouseExited += () => { _over = false; Paint(); };
            GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) click(); };
            MouseFilter = MouseFilterEnum.Pass; // das Mausrad geht an die Liste
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 20);
            AddChild(row);
            row.AddChild(_icon);
            var middle = Column(2);
            middle.SizeFlagsHorizontal = SizeFlags.ExpandFill; middle.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(middle);
            var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            top.AddThemeConstantOverride("separation", 12);
            top.AddChild(_name); top.AddChild(_dot);
            middle.AddChild(top);
            middle.AddChild(_info);
            var right = Column(8);
            right.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(right);
            _kw.HorizontalAlignment = HorizontalAlignment.Right;
            right.AddChild(_kw);
            right.AddChild(_trust);
            Paint();
        }

        void Paint() => AddThemeStyleboxOverride("panel", _picked ? Chosen : _over ? Over : Plain);

        public void Show(World w, City c, bool picked)
        {
            if (_picked != picked) { _picked = picked; Paint(); }
            _icon.Show(w, c);
            _name.Text = c.Name;
            bool failing = c.Contract is { Failing: true };
            _info.Text = failing ? WhyShort(w, c) : c.Contract != null ? c.Offer != null ? T("Vertrag läuft, bietet mehr an") : T("Vertrag läuft") : c.Offer != null ? T("Neues Angebot") : !c.Connected ? T("Noch ohne Kabel") : !w.Welcome(c) ? T("Will keinen Vertrag") : T("Normaler Verkauf");
            _info.AddThemeColorOverride("font_color", failing ? Warning : UiTheme.Muted);
            _kw.Text = c.Contract is { } v ? Units.Power(v.SuppliedKw, v.Kw) : c.Offer is { } o ? Units.Power(o.Kw) : Units.Power(c.SuppliedKw);
            _kw.AddThemeColorOverride("font_color", failing ? Warning : UiTheme.Text);
            _dot.Visible = c.Offer != null;
            _trust.Visible = c.Offered;
            _trust.Value = c.Trust;
        }
    }

    /// <summary>Der Vertrag als Blatt Papier. Reihenfolge immer gleich: Du lieferst, Du bekommst, Bonus, Bei Ausfall, darunter die Leistung oder das Vertrauen.</summary>
    internal sealed partial class Sheet : PanelContainer
    {
        readonly Label _title = Text("", 32, Ink), _sub = Text("", 20, SoftInk, false);
        readonly (Label value, Label info)[] _lines = new (Label, Label)[4];
        readonly Label _barName = Text("", 20, SoftInk, false), _barValue = Text("", 20, Ink), _note, _verdict;
        readonly PowerBar _bar = new();
        readonly HBoxContainer _trustRow;
        readonly TrustBar _trust = new(Ink, PaperLine);
        readonly Button _left, _right;
        Action _leftClick = () => { }, _rightClick = () => { };
        readonly Action _sign, _cancel, _later;

        public Sheet(Action sign, Action cancel, Action later)
        {
            (_sign, _cancel, _later) = (sign, cancel, later);
            CustomMinimumSize = new Vector2(640, 0);
            AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = Paper, BorderColor = new("a5a194"), BorderWidthBottom = 4, ContentMarginLeft = 40, ContentMarginRight = 40, ContentMarginTop = 18, ContentMarginBottom = 22,
                ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 1, ShadowOffset = new Vector2(8, 8),
            });
            var box = Column(6);
            AddChild(box);
            var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddChild(head);
            var names = Column(0);
            names.SizeFlagsHorizontal = SizeFlags.ExpandFill; names.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            names.AddChild(_title); names.AddChild(_sub);
            head.AddChild(names);
            head.AddChild(new TextureRect { Texture = UiTheme.Picture("symbol_kraftwerk"), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
            box.AddChild(Rule(Ink));
            string[] what = [T("Du lieferst"), T("Du bekommst"), T("Bonus"), T("Bei Ausfall")];
            for (int i = 0; i < what.Length; i++)
            {
                var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                var name = Text(what[i], 20, SoftInk, false);
                name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                row.AddChild(name);
                var right = Column(-2);
                var (value, info) = _lines[i] = (Text("", 24, Ink), Text("", 18, SoftInk, false));
                value.HorizontalAlignment = info.HorizontalAlignment = HorizontalAlignment.Right;
                right.AddChild(value); right.AddChild(info);
                row.AddChild(right);
                box.AddChild(row);
                box.AddChild(Rule(PaperLine));
            }
            _trustRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            var trust = Text(T("Vertrauen"), 20, SoftInk, false);
            trust.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _trustRow.AddChild(trust); _trustRow.AddChild(_trust);
            box.AddChild(_trustRow);
            var bar = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            _barName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.AddChild(_barName); bar.AddChild(_barValue);
            box.AddChild(bar);
            box.AddChild(_bar);
            box.AddChild(_note = Wrap(Text("", 18, SoftInk, false)));
            box.AddChild(_verdict = Wrap(Text("", 22, Ink)));
            var buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            buttons.AddThemeConstantOverride("separation", 14);
            box.AddChild(buttons);
            Button Make() { var b = Hud.MakeButton(new Vector2(0, 60)); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; b.ClipText = true; buttons.AddChild(b); return b; }
            (_left, _right) = (Make(), Make());
            _left.Pressed += () => _leftClick();
            _right.Pressed += () => _rightClick();
        }

        public void Show(World w, City c, bool first, bool sure)
        {
            _title.Text = T($"Vertrag: {c.Name}");
            _trust.Value = c.Trust;
            if (c.Contract is { } v) ShowRunning(w, c, v, sure); else if (c.Offer is { } o) ShowOffer(w, c, o, first);
        }

        void Terms(string kw, string kwInfo, int price, string priceInfo, long bonus, long fine)
        {
            (_lines[0].value.Text, _lines[0].info.Text) = (kw, kwInfo);
            (_lines[1].value.Text, _lines[1].info.Text) = (T($"{price:N0} $ je MWh"), priceInfo);
            (_lines[2].value.Text, _lines[2].info.Text) = (T($"{bonus:N0} $"), T("für jeden Tag ohne Ausfall (20 Minuten)"));
            (_lines[3].value.Text, _lines[3].info.Text) = (T($"{fine:N0} $ Strafe"), T("je angefangene Minute, und das Vertrauen sinkt"));
        }

        void ShowOffer(World w, City c, Offer o, bool first)
        {
            _sub.Text = first ? T("Dein erster Vertrag") : T("Neues Angebot");
            _sub.AddThemeColorOverride("font_color", SoftInk); // dasselbe Feld zeigt sonst auch Ausfälle, in Warnfarbe
            Terms(Units.Power(o.Kw), T("Tag und Nacht, zusätzlich zum normalen Verkauf"), o.Price,
                T($"{World.IncomeAt(o.Kw, o.Price):N0} $ pro Minute, {o.Price * 100 / c.Plan.DollarsPerMwh - 100} % über dem normalen Preis"), o.Bonus, o.Fine);
            _trustRow.Visible = !first;
            _barName.Text = T("Für diesen Vertrag frei");
            int free = c.Connected ? o.FreeKw : c.NetFreeKw, lasts = Lasts(c, o); // dunkler, was es nur gibt, bis die Bunker leer sind
            _barValue.Text = Units.Power(free);
            _barValue.Visible = true;
            double most = Math.Max(free, o.NeedKw) * 1.15;
            _bar.Set(o.NeedKw / most, (lasts / most, Copper), ((free - lasts) / most, Copper.Darkened(0.35f)));
            _note.Text = (o.NeedKw > o.Kw ? T($"Nötig sind {Units.Power(o.NeedKw)}, davon gehen {Units.Power(o.NeedKw - o.Kw)} im Kabel verloren.") : T($"Nötig sind {Units.Power(o.NeedKw)}.")) + T(" Der Vertrag geht immer vor.")
                + Evening(w, c, o);
            _note.Visible = true;
            _verdict.Text = Verdict(w, c, o);
            _verdict.AddThemeColorOverride("font_color", o.Fits ? Ink : WarnInk);
            _verdict.Visible = true;
            Buttons(T("Unterschreiben"), o.Fits, _sign, T("Später"), true, _later);
        }

        /// <summary>So viel ist frei und bleibt es auch, solange die Minen dafür Kohle bringen.</summary>
        static int Lasts(City c, Offer o) => c.Connected ? Math.Clamp(o.LastsKw, 0, o.FreeKw) : c.NetFreeKw;

        /// <summary>Abends steigt der Bedarf der Häuser. Das sagt der Vertrag vorher.</summary>
        static string Evening(World w, City city, Offer o)
        {
            int more = w.Cities.Sum(c => c.Connected && w.SameNet(c, city) ? Math.Max(0, c.EveningKw - c.DemandKw) : 0);
            int left = Lasts(city, o) - o.NeedKw;
            return more > 0 && left >= 0 && left < more ? T($" Abends brauchen die Häuser {Units.Power(more)} mehr als jetzt, dann wird es knapp.") : "";
        }

        /// <summary>Es zählt nur das Netz dieser Stadt. Fehlt es auf Dauer und in der Flaute, steht der größere Mangel da.</summary>
        internal static string Verdict(World w, City c, Offer o)
        {
            if (o.Fits) return T($"Reicht, {Units.Power(Math.Max(0, Lasts(c, o) - o.NeedKw))} bleiben übrig");
            if (!c.Connected) return T("Zu dieser Stadt führt noch kein Kabel");
            bool sun = w.HasSun(c); // dort zählt der ganze Tag, nicht Flaute und Schnitt
            if (sun && w.NightShortKw(c, o) is > 0 and var night) return T($"Nachts fehlen {Units.Power(night)}, dafür braucht es mehr Speicher, Module oder Kohle");
            int calm = sun ? 0 : o.CalmShortKw, always = sun ? 0 : Math.Max(0, o.NeedKw - o.LastsKw), now = o.NeedKw - o.FreeKw;
            if (o.DrainKw > 0 && o.DrainKw >= always) return T($"Der Vertrag ist um {Units.Power(o.DrainKw)} zu groß, die Speicher würden danach nie wieder voll");
            bool wind = w.Near<Turbine>(c), still = c.OnWind && !wind && now > 0; // ohne Windrad gibt es keine Flaute, es fehlt einfach Strom
            bool more = !c.OnWind && always > 0 && o.FreeKw - o.LastsKw >= PowerRules.HouseKw; // auch die Kohle fehlt, nicht nur Leistung
            return calm > 0 && calm >= always && !still ? !wind && w.Near<Inverter>(c) ? T($"Nachts fehlen {Units.Power(calm)}, dafür braucht es mehr Speicher, Module oder Kohle") // die Sonne hängt nur an denselben Masten
                    : T($"Bei Flaute fehlen {Units.Power(calm)}, dafür braucht es Kohle oder volle Batterien")
                : more && now <= 0 ? T($"Auf Dauer fehlen {Units.Power(always)}, die Minen bringen zu wenig Kohle")
                : more ? T($"Auf Dauer fehlen {Units.Power(always)}, dafür braucht es mehr Kraftwerke und mehr Kohle")
                : !sun && (!c.OnWind || still) && now > 0 ? T($"{T("Es fehlen")} {Units.Power(now)}", "Mangel")
                : always > 0 ? T($"{T("Auf Dauer fehlen")} {Units.Power(always)}", "Mangel")
                : sun && !o.Calm ? !wind ? T("Die Speicher sind noch zu leer für diese Nacht") : w.StoresTooSmall(c, o) ? T("Für eine Nacht ohne Wind sind die Speicher zu klein") : T("Für eine Nacht ohne Wind sind die Speicher noch zu leer") : o.FreeKw < o.NeedKw ? sun ? T("Gerade ist dafür zu wenig Strom übrig") : T("Gerade weht dafür zu wenig Wind") : T("Hier kommt davon zu wenig an, es fehlen Kabel");
        }

        void ShowRunning(World w, City c, Contract v, bool sure)
        {
            long days = (w.Tick - v.SignedAt) / World.DayTicks;
            _sub.Text = v.Lacking ? T($"{WhyShort(w, c)}, der Vertrag fällt gerade aus") : days == 0 ? T("Läuft seit heute") : T($"Läuft seit {days} {(days == 1 ? T("Tag") : T("Tagen"))}");
            _sub.AddThemeColorOverride("font_color", v.Lacking ? WarnInk : SoftInk);
            Terms(Units.Filled(v.SuppliedKw, v.Kw, power: true), T("Tag und Nacht, zusätzlich zum normalen Verkauf"), v.Price, T($"{World.IncomeAt(v.SuppliedKw, v.Price):N0} $ pro Minute"), v.NextBonus, v.Fine);
            _trustRow.Visible = true;
            bool most = c.Trust == ContractRules.MaxTrust;
            int need = ContractRules.DaysFor(c.Trust);
            double done = c.TrustDays + (double)(v.CleanTicks % World.DayTicks) / World.DayTicks;
            _barName.Text = most ? T("Heute ohne Ausfall") : need == 1 ? T("Ein Tag ohne Ausfall") : T($"{need} Tage ohne Ausfall");
            double part = most ? done - c.TrustDays : done / need;
            _barValue.Text = T($"{Math.Floor(part * 100):0} %");
            _bar.Set(null, (part, new Color("9aa9b2")));
            var o = c.Offer;
            _note.Text = sure ? T("Kündigst du, sinkt das Vertrauen um eine Stufe, und einen Tag lang gibt es hier kein neues Angebot.") + (v is { ShortTicks: > 0, Failing: false } ? T(" Weil gerade Strom fehlt, kostet es auch die Strafe.") : "")
                : o is { } more ? T($"Angebot: {Units.Power(more.Kw)} statt {Units.Power(v.Kw)} für {more.Price:N0} $ je MWh. Dafür sind {Units.Power(more.NeedKw)} mehr nötig, frei sind {Units.Power(more.FreeKw)}.")
                : most ? T("Mehr Vertrauen geht nicht.") : T("Danach steigt das Vertrauen, und die Stadt bietet dir einen größeren Vertrag an.");
            _verdict.Visible = o is { Fits: false } && !sure;
            if (o is { } q) { _verdict.Text = Verdict(w, c, q); _verdict.AddThemeColorOverride("font_color", WarnInk); }
            Buttons(sure ? T("Wirklich kündigen") : T("Kündigen"), true, _cancel, o is { } e ? T($"Auf {Units.Power(e.Kw)} erweitern") : null, o is { Fits: true }, _sign);
        }

        void Buttons(string left, bool leftOn, Action leftClick, string? right, bool rightOn, Action rightClick)
        {
            (_left.Text, _left.Disabled, _leftClick) = (left, !leftOn, leftClick);
            (_right.Text, _right.Disabled, _rightClick, _right.Visible) = (right ?? "", !rightOn, rightClick, right != null);
        }
    }
}
