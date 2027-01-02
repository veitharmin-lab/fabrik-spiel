using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Rechte Seite: was die gewählte Stufe bewirkt, in Zahlen heute und danach, was sie braucht und öffnet, und getrennt davon ganz unten, was sie kostet.
public partial class ResearchWindow
{
    /// <summary>Eine Stufe, auf die man rechts klicken kann.</summary>
    readonly record struct Step(string Name, string Picture, TechState State, Action Pick);
    readonly record struct Value(string Word, string Old, string New);
    readonly record struct Piece(string Picture, string Name);
    /// <summary>Alles außer den Kosten. Gilt für alle Ebenen gleich.</summary>
    sealed record Page(string Row, string Name, string Effect, string Picture, TechState State, Value[] Values, Piece[] Pieces, Step[] Before, Step[] After);

    TextureRect _picture = null!;
    Label _row = null!, _name = null!, _effect = null!, _note = null!, _old = null!, _new = null!, _costs = null!;
    GridContainer _values = null!, _pieces = null!;
    Control _newPieces = null!;
    readonly Label[,] _value = new Label[4, 3];
    readonly (Control Row, TextureRect Picture, Label Name)[] _piece = new (Control, TextureRect, Label)[6];
    readonly Chip[] _chips = new Chip[4];
    Cost _pointCost = null!, _probeCost = null!;
    Button _do = null!, _book = null!;
    /// <summary>Nur für Prüfläufe: wo der Buchknopf liegt, leer, wenn er fehlt.</summary>
    internal Rect2 BookRect => _book.IsVisibleInTree() ? _book.GetGlobalRect() : default;

    Control BuildSheet()
    {
        var side = Pad(24, 24, 24, 24);
        side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var all = Box<VBoxContainer>(12);
        side.AddChild(all);

        var head = Box<HBoxContainer>(14);
        all.AddChild(head);
        var frame = new Panel { CustomMinimumSize = new Vector2(92, 92), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", UiTheme.Key("knopf_gedrueckt"));
        frame.AddChild(_picture = new TextureRect { Position = new Vector2(8, 5), Size = new Vector2(76, 76), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore });
        head.AddChild(frame);
        var names = Box<VBoxContainer>(0);
        (names.SizeFlagsHorizontal, names.Alignment) = (SizeFlags.ExpandFill, BoxContainer.AlignmentMode.Center);
        names.AddChild(_row = Text("", 18, UiTheme.Muted, false));
        names.AddChild(_name = Wrap(new Label { ThemeTypeVariation = UiTheme.Title, MouseFilter = MouseFilterEnum.Ignore }));
        _name.AddThemeConstantOverride("line_spacing", -4);
        head.AddChild(names);
        head.AddChild(_book = LexiconWindow.BookButton(() => Main.Hud.ReadAbout(Lexicon.About(_picked))));
        _book.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        all.AddChild(_effect = Wrap(new Label { ThemeTypeVariation = UiTheme.Effect, MouseFilter = MouseFilterEnum.Ignore }));

        all.AddChild(_values = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore });
        _values.AddThemeConstantOverride("h_separation", 14);
        _values.AddThemeConstantOverride("v_separation", 2);
        _values.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _values.AddChild(_old = Text("", 18, UiTheme.Muted, false)); _values.AddChild(_new = Text("", 18, UiTheme.Muted, false));
        _old.HorizontalAlignment = _new.HorizontalAlignment = HorizontalAlignment.Right;
        for (int r = 0; r < _value.GetLength(0); r++)
            for (int c = 0; c < 3; c++)
            {
                var l = _value[r, c] = Text("", 20, c == 2 ? UiTheme.Text : UiTheme.Muted, c == 2);
                if (c == 0) { Wrap(l); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.AddThemeFontSizeOverride("font_size", 18); l.AddThemeConstantOverride("line_spacing", -2); } else l.HorizontalAlignment = HorizontalAlignment.Right;
                _values.AddChild(l);
            }

        var pieces = Box<VBoxContainer>(4);
        all.AddChild(_newPieces = pieces);
        pieces.AddChild(Text(T("Neu zu bauen"), 18, UiTheme.Muted, false));
        pieces.AddChild(_pieces = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore });
        _pieces.AddThemeConstantOverride("h_separation", 8);
        for (int i = 0; i < _piece.Length; i++)
        {
            var row = Box<HBoxContainer>(8);
            row.CustomMinimumSize = new Vector2(181, 0);
            var (picture, name) = (Small(), Text("", 18, UiTheme.Text, false));
            Wrap(name).SizeFlagsHorizontal = SizeFlags.ExpandFill; name.AddThemeConstantOverride("line_spacing", -5);
            row.AddChild(picture); row.AddChild(name); _pieces.AddChild(row);
            _piece[i] = (row, picture, name);
        }

        var links = Box<VBoxContainer>(4);
        all.AddChild(links);
        for (int i = 0; i < _chips.Length; i++) links.AddChild(_chips[i] = new Chip());

        all.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }); // die Kosten stehen immer unten, getrennt von der Wirkung
        all.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        var costs = Box<VBoxContainer>(6);
        all.AddChild(costs);
        costs.AddChild(_costs = Text(T("Kosten"), 18, UiTheme.Muted, false));
        costs.AddChild(_pointCost = new Cost());
        costs.AddChild(_probeCost = new Cost());
        costs.AddChild(_note = Wrap(Text("", 18, UiTheme.Muted, false)));
        all.AddChild(_do = Hud.MakeButton(new Vector2(0, 60)));
        _do.Pressed += () => { if (_on is { } l) Sim.Do(CommandType.BoardResearch, (int)_step, 0, c: (int)l); else Sim.Do(CommandType.Research, (int)_picked); Refresh(); };
        return side;
    }

    static TextureRect Small() => new() { CustomMinimumSize = new Vector2(32, 32), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>„Voraussetzung“ oder „Öffnet danach“ und die Stufe dazu als Knopf.</summary>
    sealed partial class Chip : HBoxContainer
    {
        readonly Label _word = Text("", 18, UiTheme.Muted, false), _name = Text("", 18, UiTheme.Text);
        readonly TextureRect _picture = Small();
        readonly TextureRect _sign = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        readonly Button _button = Hud.MakeButton(new Vector2(0, 42));
        Step _shown;
        string _look = "";

        public Chip()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", 10);
            _word.CustomMinimumSize = new Vector2(124, 0);
            _button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _button.Pressed += () => _shown.Pick();
            var row = Box<HBoxContainer>(8);
            row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0);
            (row.OffsetLeft, row.OffsetRight, row.OffsetBottom) = (10, -12, -3);
            _name.SizeFlagsHorizontal = SizeFlags.ExpandFill; _name.AutowrapMode = TextServer.AutowrapMode.WordSmart; _name.AddThemeConstantOverride("line_spacing", -5);
            foreach (var c in new Control[] { _picture, _name, _sign }) row.AddChild(c);
            _button.AddChild(row);
            AddChild(_word); AddChild(_button);
        }

        internal bool Fits => !Visible || _name.GetLineCount() * 20 <= _button.Size.Y - 8;

        /// <param name="need">Steht davor: dann zeigt ein Zeichen, ob sie schon erfüllt ist</param>
        public void Show(string word, Step? step, bool need = false)
        {
            Visible = step != null;
            if (step is not { } s) return;
            _shown = s; _word.Text = word;
            string look = $"{s.Picture} {s.State} {s.Name} {need}";
            if (look == _look) return;
            _look = look;
            _picture.Texture = s.State switch { TechState.Dark => UiTheme.Black(s.Picture), TechState.Next => UiTheme.Gray(s.Picture), _ => UiTheme.Picture(s.Picture) };
            _name.Text = s.State == TechState.Dark ? T("Noch unbekannt") : Soft(s.Name);
            _name.AddThemeColorOverride("font_color", s.State is TechState.Dark or TechState.Next ? UiTheme.Muted : UiTheme.Text);
            _sign.Visible = need || s.State == TechState.Done;
            _sign.Texture = UiTheme.Picture(s.State == TechState.Done ? "zeichen_haken" : "zeichen_schloss");
            _button.CustomMinimumSize = new Vector2(0, UiTheme.SemiBold.GetStringSize(_name.Text, fontSize: 18).X > (_sign.Visible ? 146 : 172) ? 54 : 42); // ein langer Name bekommt eine zweite Zeile
            _button.Disabled = s.State == TechState.Dark;
        }
    }

    /// <summary>„520 von 1.500“ mit Balken.</summary>
    sealed partial class Cost : VBoxContainer
    {
        readonly TextureRect _icon = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore };
        readonly Label _what = Text("", 18, UiTheme.Text, false), _value = Text("", 20, UiTheme.Text);
        readonly DetailPanel.Gauge _bar = new() { CustomMinimumSize = new Vector2(0, 18) };
        string _shown = "";

        public Cost()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", 2);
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

    // ---- Zeigen ----

    void Show(Page p)
    {
        bool done = p.State == TechState.Done;
        _row.Text = p.Row; _name.Text = Soft(p.Name); _effect.Text = p.Effect;
        _picture.Texture = UiTheme.Picture(p.Picture);
        _values.Visible = p.Values.Length > 0;
        (_old.Text, _new.Text) = done ? (T("Vorher"), T("Heute")) : (T("Heute"), T("Danach"));
        for (int r = 0; r < _value.GetLength(0); r++)
            for (int c = 0; c < 3; c++)
            {
                var l = _value[r, c]; l.Visible = r < p.Values.Length;
                if (l.Visible) l.Text = c == 0 ? p.Values[r].Word : c == 1 ? p.Values[r].Old : p.Values[r].New;
            }
        _newPieces.Visible = p.Pieces.Length > 0;
        for (int i = 0; i < _piece.Length; i++)
        {
            _piece[i].Row.Visible = i < p.Pieces.Length;
            if (i < p.Pieces.Length) (_piece[i].Picture.Texture, _piece[i].Name.Text) = (UiTheme.Picture(p.Pieces[i].Picture), Soft(p.Pieces[i].Name));
        }
        for (int i = 0; i < _chips.Length; i++)
            if (i < p.Before.Length) _chips[i].Show(i == 0 ? T("Voraussetzung") : "", p.Before[i], true);
            else if (i - p.Before.Length < p.After.Length) _chips[i].Show(i == p.Before.Length ? T("Öffnet danach") : "", p.After[i - p.Before.Length]);
            else _chips[i].Show("", null);
    }

    Page? _page;
    (Layer? On, int Step) _pageOf = (null, -1);
    ulong _pageAt;
    /// <summary>Die Werte ändern sich nur selten, etwa nach einem Upgrade. Zweimal pro Sekunde nachsehen reicht.</summary>
    void ShowPage(Layer? on, int step, TechState state, Func<Page> read)
    {
        ulong now = Time.GetTicksMsec();
        if (_page != null && _pageOf == (on, step) && _page.State == state && now - _pageAt < 500) return;
        (_pageOf, _pageAt) = ((on, step), now);
        Show(_page = read());
    }

    /// <summary>„Bei diesem Tempo in etwa 12 min.“, leer, wenn nichts mehr fehlt oder nichts dazukommt.</summary>
    static string Wait(double minutes) => minutes == 0 || double.IsInfinity(minutes) ? "" : minutes < 1 ? T("Bei diesem Tempo in weniger als einer Minute.")
        : minutes < 90 ? T($"Bei diesem Tempo in etwa {Math.Ceiling(minutes):0} min.") : T($"Bei diesem Tempo in etwa {minutes / 60:0.#} h.");

    // ---- Region ----

    static readonly TextList Rows = ["Kohle", "Gehilfen", "Technik", "Bergbau", "Grün", "Sonne", "Wasser", "Sicht"];

    /// <summary>Was sich in Zahlen ändert. Gefragt wird dieselbe Stelle, nach der sich das Spiel richtet, siehe World.With.</summary>
    static (string Word, Func<World, string> Read)[] ValuesOf(Tech t) => t switch
    {
        Tech.FastMills => [(T("Eine Kohlemühle mahlt"), w => Units.Rate(w.MillRate))],
        Tech.ThriftyMotors => [(T("Eine Mine braucht"), w => Units.Power(w.MinerKw)), (T("Eine Kohlemühle braucht"), w => Units.Power(w.MillKw))],
        Tech.HotBoilers => [(T("Ein Kraftwerk verbrennt bis"), w => Units.Rate(w.MaxRateOf(EntityKind.Plant, ItemType.Coal)))],
        Tech.FastRotors => [(T("Gehilfen fliegen"), w => T($"{w.HelperSpeed * Units.MetersPerCell:0.#} m/s"))],
        Tech.LongArms => [(T("Gehilfen bauen bis"), w => Units.Length(w.HelperReach))],
        Tech.BigSwarm => [(T("Gehilfen"), w => $"{w.HelperCount}")],
        Tech.Instruments => [(T("Punkte je Labor und Minute"), w => $"{w.LabPoints:0.#}")],
        Tech.HighVoltage => [(T("Kabel verlieren"), w => Units.LossPerKm(w.CableLossPpm))],
        Tech.WidePoles => [(T("Ein Mast versorgt bis"), w => Units.Length(w.PoleReach)), (T("Masten verbinden sich bis"), w => Units.Length(w.PoleLink))],
        Tech.Blasting => [(T("Eine Mine fördert"), w => Units.Rate(w.MinerRate(4))), (T("Eine Mine braucht"), w => Units.Power(w.MinerKw))],
        Tech.SmokeFilters => [(T("Abstand zu Kurorten"), w => Units.Length(w.CleanAirCells))],
        Tech.Crystals => [(T("Ein Modul bringt mittags"), w => Units.Power(w.ModuleKwOf(w.Knows(Tech.Crystals) ? EntityKind.CrystalModule : EntityKind.Module)))],
        Tech.Cameras => [(T("Sicht um Masten"), w => w.HasCameras ? Units.Length(SightRules.Around) : T("keine")), (T("Sicht neben Kabeln"), w => w.HasCameras ? Units.Length(SightRules.AlongCable) : T("keine"))],
        _ => [],
    };

    Page PageOf(Tech tech)
    {
        var t = ResearchTree.Of(tech); var w = Sim;
        Step Link(Tech o) => new(ResearchTree.Of(o).Name, PictureOf(o), w.StateOf(o), () => { _picked = o; Refresh(); });
        return new(Rows[(int)t.Branch], t.Name, t.Effect, PictureOf(tech), w.StateOf(tech),
            [.. ValuesOf(tech).Select(v => new Value(v.Word, w.With(tech, false, v.Read), w.With(tech, true, v.Read))).Where(v => v.Old != v.New)],
            [.. w.NewWith(tech).Select(k => new Piece(Catalog.Of(k).Icon, Catalog.Of(k).Name))],
            ResearchLinks.Before(tech) is { } b ? [Link(b)] : [],
            [.. ResearchLinks.After(tech).Where(o => w.StateOf(o) != TechState.Hidden).Select(Link)]);
    }

    // ---- Land, Kontinent, Planet ----

    static readonly TextList Groups = ["Kohle, Öl und Gas", "Grüne Werke", "Technik", "Speicher", "Netz"];

    static IEnumerable<(string Word, Func<Board, string> Read)> BoardValues()
    {
        static string Percent(int p) => T($"{p} %");
        foreach (var g in Enum.GetValues<StationGroup>()) yield return (T($"{Groups[(int)g]}: Leistung"), b => Percent(100 + b.PowerBonus[(int)g]));
        foreach (var g in Enum.GetValues<StationGroup>()) yield return (T($"{Groups[(int)g]}: höchste Stufe"), b => $"{b.LevelCap(g)}");
        yield return (T("Leitungen: höchste Stufe"), b => $"{b.LineCap}");
        yield return (T("Leitungen: Verlust"), b => Percent(b.LossPercent));
        yield return (T("Leitungen: Leistung"), b => Percent(b.LinePercent));
        yield return (T("Leitungen: Preis"), b => Percent(b.LineCostPercent));
        yield return (T("Über Wasser: Preis"), b => Percent(b.SeaPercent));
        yield return (T("Bauen: Preis"), b => Percent(b.CostPercent));
        yield return (T("Speicher fassen"), b => Percent(b.StorePercent));
        yield return (T("Orte wachsen"), b => Percent(b.GrowthPercent));
        yield return (T("Punkte aus Instituten"), b => Percent(b.StudyPercent));
        yield return (T("Proben aus Orten"), b => Percent(b.ProbePercent));
        yield return (T("Baupläne: Stufen"), b => $"{b.CopyLevels}");
        foreach (var k in Enum.GetValues<StationKind>()) yield return (T($"{k.Spec().Name}: zusätzlich"), b => T($"+{b.KindBonus[(int)k]} %"));
        yield return (T("Algen neben Schornsteinen"), b => Percent(100 + b.AlgaeExtra));
        yield return (T("Kohle, Öl und Gas: zählt als sauber"), b => Percent(b.FossilClean));
        yield return (T("Vorkommen halten"), b => Percent(10_000 / b.FieldUse));
        yield return (T("Atomkraft ruht nach dem Abschalten"), b => Percent(b.NuclearRest * 100 / Board.FullRest));
        yield return (T("Zünden dauert"), b => Percent(100 / b.IgniteSpeed));
        yield return (T("Zünden braucht von der Leistung"), b => Percent(b.IgnitePercent));
        yield return (T("Satelliten im Sonnensturm"), b => Percent(100 - b.StormSky));
        yield return (T("Lange Leitungen im Sonnensturm"), b => Percent(100 - b.StormLines));
    }

    Page PageOf(Layer l, RealmTech tech)
    {
        var t = RealmTree.Of(tech); var research = Sim.Realm.Research; var board = Sim.Realm[l]!;
        var row = RealmTree.In(l, t.Branch);
        Step Link(RealmTechInfo o) => new(o.Name, PictureOf(o), Seen(research.StateOf(o.Tech)), () => { _step = o.Tech; Refresh(); });
        string[] Read(bool known) => research.With(board, tech, known, b => BoardValues().Select(v => v.Read(b)).ToArray());
        var (old, now) = (Read(false), Read(true));
        return new(t.Branch.Name(), t.Name, t.Text, PictureOf(t), Seen(research.StateOf(tech)),
            [.. BoardValues().Select((v, i) => new Value(v.Word, old[i], now[i])).Where(v => v.Old != v.New).Take(_value.GetLength(0))],
            [.. t.Frees.Where(k => k.Spec().Buildable).Select(k => new Piece($"ebene_{k.Spec().Id}", k.Spec().Name))],
            t.Step > 0 ? [Link(row[t.Step - 1])] : [],
            t.Step + 1 < row.Count ? [Link(row[t.Step + 1])] : []);
    }
}
