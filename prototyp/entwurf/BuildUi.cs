using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;
using Fabrik.Sim;
using Godot;
using Probe = Fabrik.Ebenen.Probe;

namespace Fabrik.Entwurf;

/// <summary>Bedienung: oben Geld, Uhr und Strombilanz, rechts die Tafel zum gewählten Objekt, links die Testschritte, unten die Ebenen und darüber, was man auf dieser Ebene bauen kann.</summary>
public partial class BuildUi : Control
{
    readonly Baustelle _p;
    readonly Label _money, _clock, _sum, _told, _toolHint;
    readonly HBoxContainer _crumbs, _toolRow;
    readonly PanelContainer _panel, _top, _steps, _levels, _path, _tools;
    readonly VBoxContainer _rows, _stepRows;
    readonly Button[] _speeds, _level;
    readonly List<Action> _live = new();
    readonly List<(Button Button, Tool Tool, Func<bool> Can)> _toolButtons = new();
    static readonly int[] Speeds = [0, 1, 5, 20];
    string _crumbKey = "", _panelKey = "", _toolKey = "";
    double _tellUntil;
    bool _folded;
    Label[] _stepTexts = [];

    internal BuildUi(Baustelle p)
    {
        _p = p; Theme = UiTheme.Shared; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsPreset(LayoutPreset.FullRect);

        _top = Panel(); AddChild(_top); _top.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide, LayoutPresetMode.Minsize, 10);
        var bar = new HBoxContainer(); bar.AddThemeConstantOverride("separation", 22); _top.AddChild(bar);
        bar.AddChild(_money = Text("", UiTheme.Name)); _money.CustomMinimumSize = new(90, 0); bar.AddChild(_clock = Text("", UiTheme.Name)); _clock.CustomMinimumSize = new(150, 0);
        bar.AddChild(_sum = Text("")); _sum.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var time = new HBoxContainer(); bar.AddChild(time);
        _speeds = Speeds.Select(s => { var b = Push(s == 0 ? T("Pause") : $"{s}×", () => _p.Speed = s); b.ThemeTypeVariation = UiTheme.ToolButton; b.ToggleMode = true; time.AddChild(b); return b; }).ToArray();
        bar.AddChild(Push(T("Speichern"), () => _p.Save())); bar.AddChild(Push(T("Laden", "Spielstand"), () => _p.Load()));
        bar.AddChild(Push(Languages.All.First(l => l.Language != Languages.Current).Name, () => { Languages.Use(Languages.Current == Fabrik.Sim.Language.German ? Fabrik.Sim.Language.English : Fabrik.Sim.Language.German); _p.GetWindow().Title = T("Kilowatt County: Versuch „Eine Welt 2“"); _p.NewUi(); }));

        _path = Panel(); AddChild(_path); _path.Position = new(10, 82); _path.AddChild(_crumbs = new HBoxContainer()); _crumbs.AddThemeConstantOverride("separation", 4);
        _panel = Panel(); AddChild(_panel); _panel.AddChild(_rows = new VBoxContainer { CustomMinimumSize = new(372, 0) }); _rows.AddThemeConstantOverride("separation", 8);
        _steps = Panel(); AddChild(_steps); _steps.AddChild(_stepRows = new VBoxContainer { CustomMinimumSize = new(300, 0) }); _stepRows.AddThemeConstantOverride("separation", 7);
        BuildSteps();

        _levels = Panel(); AddChild(_levels); var low = new HBoxContainer(); _levels.AddChild(low);
        _level = new[] { (Level.Country, T("Land"), "zeichen_land"), (Level.Region, T("Region"), "zeichen_region"), (Level.Factory, T("Fabrik"), "zeichen_fabrik") }.Select(l =>
        {
            var b = Push(l.Item2, () => _p.GoTo(l.Item1)); b.Icon = UiTheme.Picture(l.Item3); b.ThemeTypeVariation = UiTheme.ToolButton; b.ToggleMode = true; low.AddChild(b); return b;
        }).ToArray();

        _tools = Panel(); AddChild(_tools); var build = new VBoxContainer(); _tools.AddChild(build); build.AddChild(_toolHint = Text("")); _toolHint.HorizontalAlignment = HorizontalAlignment.Center;
        build.AddChild(_toolRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }); _toolRow.AddThemeConstantOverride("separation", 6);

        AddChild(_told = new Label { ThemeTypeVariation = UiTheme.Tip, Visible = false });
    }

    static PanelContainer Panel() => new() { MouseFilter = MouseFilterEnum.Stop };
    static Label Text(string text, string? kind = null, bool wrap = false)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center }; if (kind != null) l.ThemeTypeVariation = kind;
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new(300, 0); }
        return l;
    }
    static Button Push(string text, Action act) { var b = new Button { Text = text, FocusMode = FocusModeEnum.None }; b.Pressed += act; return b; }

    /// <summary>Was zwischen den Tafeln frei bleibt. Dorthin fliegt die Kamera, was man ansehen will, auch wenn die rechte Tafel gerade zu ist.</summary>
    internal Rect2 Free { get { var s = GetViewportRect().Size; float l = _folded ? 20 : 342, t = 146; return new(l, t, Math.Max(200, s.X - 414 - l), Math.Max(200, s.Y - 196 - t)); } }

    internal bool Covers(Vector2 at) => new Control[] { _top, _path, _panel, _steps, _levels, _tools }.Any(c => c.Visible && c.GetGlobalRect().HasPoint(at));
    internal void Tell(string text) { _told.Text = text; _tellUntil = Time.GetTicksMsec() / 1000.0 + 2.5; }
    internal void Rebuild() => (_crumbKey, _panelKey, _toolKey) = ("", "", "");

    void BuildSteps()
    {
        foreach (var c in _stepRows.GetChildren()) c.QueueFree();
        var head = new HBoxContainer(); _stepRows.AddChild(head);
        var title = Text(T("Test: Selbst bauen"), UiTheme.Name); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; head.AddChild(title);
        head.AddChild(Push(_folded ? "+" : "–", () => { _folded = !_folded; BuildSteps(); }));
        _stepTexts = [];
        if (_folded) return;
        _stepTexts = Steps.Texts().Select(t => { var l = Text(t, null, true); _stepRows.AddChild(l); return l; }).ToArray();
        _stepRows.AddChild(new HSeparator());
        var ask = Text(Steps.Question(), null, true); ask.AddThemeColorOverride("font_color", UiTheme.Text); _stepRows.AddChild(ask);
        _stepRows.AddChild(Push(T("Von vorn"), _p.Restart));
    }

    /// <summary>Jedes Bild: Zahlen auffrischen, und nur wenn etwas anderes gewählt oder gebaut ist, die Tafeln neu aufbauen.</summary>
    internal new void Show()
    {
        var w = _p.World;
        _money.Text = Names.Dollars(w.Money);
        int minutes = (int)((long)w.DayTick * 1440 / BuildWorld.DayTicks + 360) % 1440; // der Tag beginnt um sechs mit dem Sonnenaufgang
        _clock.Text = T($"Tag {w.Tick / BuildWorld.DayTicks + 1}, {minutes / 60}:{minutes % 60:00} Uhr");
        _sum.Text = w.Sun >= w.Need ? T($"Sonne {Names.Mw(w.Sun)}, Städte {Names.Mw(w.Need)}, in die Speicher {Names.Mw(w.Charged)}")
            : w.Short > 0 ? T($"Sonne {Names.Mw(w.Sun)}, Städte {Names.Mw(w.Need)}, aus den Speichern {Names.Mw(w.Discharged)}, es fehlen {Names.Mw(w.Short)}") : T($"Sonne {Names.Mw(w.Sun)}, Städte {Names.Mw(w.Need)}, aus den Speichern {Names.Mw(w.Discharged)}");
        _sum.AddThemeColorOverride("font_color", w.Short > 0 ? Baustelle.WarnText : UiTheme.Muted);
        for (int i = 0; i < _speeds.Length; i++) _speeds[i].SetPressedNoSignal(Speeds[i] == _p.Speed);
        for (int i = 0; i < _level.Length; i++) _level[i].SetPressedNoSignal(_p.Cam.Level == (i == 0 ? Level.Country : i == 1 ? Level.Region : Level.Factory));
        for (int i = 0; i < _stepTexts.Length; i++)
        {
            bool done = _p.Steps.Done[i]; string text = (done ? "✓ " : $"{i + 1}. ") + Steps.Texts().ElementAt(i); if (_stepTexts[i].Text == text) continue;
            _stepTexts[i].Text = text; _stepTexts[i].AddThemeColorOverride("font_color", done ? new Color(UiTheme.Muted, 0.65f) : UiTheme.Text);
        }
        Crumbs(); Detail(); Tools();
        foreach (var a in _live) a();

        var size = GetViewportRect().Size;
        foreach (var c in new Control[] { _panel, _steps, _path, _levels, _told, _tools }) c.ResetSize();
        _panel.Position = new(size.X - _panel.Size.X - 10, 82);
        _steps.Position = new(10, size.Y - _steps.Size.Y - 10);
        // Werkzeuge und Ebenen stehen nebeneinander, damit der untere Rand eines Hofs mit seinem Anschluss frei bleibt. Nur in schmalen Fenstern übereinander
        float left = _steps.Size.X + 20, room = size.X - 10 - left, both = _levels.Size.X + 8 + _tools.Size.X; bool beside = !_tools.Visible || both <= room;
        float x = left + Math.Max(0, (room - (beside && _tools.Visible ? both : _levels.Size.X)) / 2); _levels.Position = new(beside && _tools.Visible ? x + _tools.Size.X + 8 : x, size.Y - _levels.Size.Y - 10);
        _tools.Position = beside ? new(x, size.Y - _tools.Size.Y - 10) : new(left + Math.Max(0, (room - _tools.Size.X) / 2), _levels.Position.Y - _tools.Size.Y - 8);
        _told.Visible = Time.GetTicksMsec() / 1000.0 < _tellUntil; _told.Position = new((size.X - _told.Size.X) / 2, 92);
    }

    // ---- Werkzeuge ----

    /// <summary>Jede Ebene baut aus dem, was eine Ebene tiefer entstanden ist: unten Maschinen, in der Region die eigenen Höfe, im Land die eigenen Anlagen.</summary>
    void Tools()
    {
        var level = _p.Cam.Level; var w = _p.World;
        string key = level + "|" + (level == Level.Factory ? "" : level == Level.Region ? string.Join(';', w.YardDesigns().Select(d => d.Yard.Text)) : string.Join(';', w.Designs().Select(d => d.Id + d.Design.Text)));
        if (key != _toolKey)
        {
            _toolKey = key; _toolButtons.Clear(); foreach (var c in _toolRow.GetChildren()) { _toolRow.RemoveChild(c); c.QueueFree(); }
            switch (level)
            {
                case Level.Factory:
                    foreach (var m in MachineSpec.All) Add(new(Tool.Kind.Machine, m.Kind), Names.Of(m.Kind), Names.Dollars(m.Cost), (on, size) => Fit(on, size, m.Size, m.Size, m.Kind == Machine.Tank ? 0.95f : m.Kind == Machine.Boiler ? 0.75f : 0.45f, at => EstateView.Body(on, m.Kind, at, 0, 0, true, 0, Colors.White, Colors.White)), () => w.Money >= m.Cost);
                    Add(new(Tool.Kind.Pipe), T("Rohr"), T("frei", "kostet nichts"), DrawPipe);
                    Add(new(Tool.Kind.Clear), T("Abreißen"), T("voll zurück"), DrawClear);
                    break;
                case Level.Region:
                    foreach (var (plant, slot, yard) in w.YardDesigns().Take(6)) Add(new(Tool.Kind.Yard, default, plant.Id, slot), Names.Of(yard), Names.Dollars(yard.Cost), (on, size) => Fit(on, size, Yard.Width, Yard.Height, 0, at => { EstateView.Ground(on, at); EstateView.Plan(on, yard, at, Colors.White); }), () => _p.World.Money >= yard.Cost);
                    break;
                default:
                    Add(new(Tool.Kind.Found), T("Neues Gelände"), T("frei", "kostet nichts"), (on, size) => Fit(on, size, Site.Width, Site.Height, 0, at => EstateView.Plan(on, Site.Empty, at)));
                    foreach (var e in w.Designs().Take(5)) { var design = e.Design; Add(new(Tool.Kind.Copy, default, e.Id), Names.Of(e), Names.Dollars(design.Cost), (on, size) => { on.DrawSetTransform(size * new Vector2(0.5f, 0.66f), 0, Vector2.One * size.Y / (Probe.CellTiles * WorldView.TileH) * 0.72f); EstateView.DrawSign(on, EstateView.Look(design), Colors.White); on.DrawSetTransform(Vector2.Zero, 0, Vector2.One); }, () => _p.World.Money >= design.Cost); }
                    break;
            }
        }
        string hint = Hint(level, w); _toolHint.Visible = hint != ""; if (_toolHint.Text != hint) _toolHint.Text = hint;
        _tools.Visible = _toolButtons.Count > 0 || hint != "";
        foreach (var (b, t, can) in _toolButtons) { b.SetPressedNoSignal(_p.Tool == t); b.Disabled = !can() && _p.Tool != t; }

        void Add(Tool t, string name, string price, Action<CanvasItem, Vector2> draw, Func<bool>? can = null)
        {
            var b = new Button { FocusMode = FocusModeEnum.None, ThemeTypeVariation = UiTheme.ToolButton, ToggleMode = true, CustomMinimumSize = new(96, 112), TooltipText = t.What == Tool.Kind.Machine ? Names.Does(t.Machine) : "" };
            b.Pressed += () => _p.Hold(_p.Tool == t ? Tool.None : t);
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddChild(box); box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 6); box.OffsetBottom = -10; box.AddThemeConstantOverride("separation", 0);
            var art = new Control { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps, Material = Pictures.Material() }; box.AddChild(art); art.Draw += () => draw(art, art.Size);
            foreach (var (text, color) in new[] { (name, UiTheme.Text), (price, UiTheme.Muted) }) { var l = Text(text); l.HorizontalAlignment = HorizontalAlignment.Center; l.AddThemeColorOverride("font_color", color); l.AddThemeFontSizeOverride("font_size", 15); l.MouseFilter = MouseFilterEnum.Ignore; box.AddChild(l); b.CustomMinimumSize = new(Math.Max(b.CustomMinimumSize.X, UiTheme.Medium.GetStringSize(text, HorizontalAlignment.Left, -1, 15).X + 18), 112); }
            _toolRow.AddChild(b); _toolButtons.Add((b, t, can ?? (() => true)));
        }
    }

    /// <summary>Eine Zeile über den Knöpfen: was man mit dem Werkzeug in der Hand tut, oder warum es hier noch nichts zu setzen gibt.</summary>
    string Hint(Level level, BuildWorld w) => _p.Tool.What switch
    {
        Tool.Kind.Machine => T("Klicken setzt eine, Ziehen eine Reihe. Rechtsklick legt sie weg."), Tool.Kind.Pipe => T("Ziehen legt das Rohr, R dreht den Knick. Rechtsklick legt es weg."), Tool.Kind.Clear => T("Klicken oder einen Bereich aufziehen. Rechtsklick beendet."),
        Tool.Kind.Yard => T("Klick auf einen freien Hof."), Tool.Kind.Found or Tool.Kind.Copy => T("Klick auf freies Land."),
        _ => level switch { Level.Region when _toolButtons.Count == 0 => T("Höfe, die etwas leisten, kannst du hier noch einmal setzen."), Level.Country when _toolButtons.Count == 1 => T("Fertige Speicher kannst du hier noch einmal setzen."), _ => "" },
    };

    /// <summary>Zeichnet etwas, das w mal h Felder groß ist, mittig in den Knopf.</summary>
    /// <param name="up">wie viele Felder es nach hinten hochragt</param>
    static void Fit(CanvasItem on, Vector2 size, float w, float h, float up, Action<Vector2> draw)
    {
        var full = new Vector2(w * WorldView.TileW, (h + 2 * up) * WorldView.TileH); float s = Math.Min(size.X / full.X, size.Y / full.Y) * 0.96f;
        on.DrawSetTransform(size / 2 - full * s / 2, 0, Vector2.One * s); draw(new Vector2(0, up * 1.7f * WorldView.TileH)); on.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    static void DrawPipe(CanvasItem on, Vector2 size)
    {
        var m = size / 2; Color dark = new("2b2c2e"), steel = new("7f8584"), light = new("a9aea9"), ring = new("8a5136");
        on.DrawRect(new Rect2(m.X - 38, m.Y - 8, 76, 16), dark); on.DrawRect(new Rect2(m.X - 38, m.Y - 6, 76, 12), steel); on.DrawRect(new Rect2(m.X - 38, m.Y - 5, 76, 4), light);
        foreach (int x in new[] { -24, 0, 24 }) { on.DrawRect(new Rect2(m.X + x - 4, m.Y - 11, 8, 22), dark); on.DrawRect(new Rect2(m.X + x - 2, m.Y - 9, 4, 18), ring); }
    }
    static void DrawClear(CanvasItem on, Vector2 size)
    {
        var m = (size / 2).Round(); var c = new Color("c96a55"); foreach (int y in new[] { -1, 1 }) { on.DrawLine(m + new Vector2(-15, -15 * y), m + new Vector2(15, 15 * y), new Color("2b2c2e"), 10); } foreach (int y in new[] { -1, 1 }) on.DrawLine(m + new Vector2(-14, -14 * y), m + new Vector2(14, 14 * y), c, 6);
    }

    // ---- Weg ----

    void Crumbs()
    {
        var sel = _p.Sel; var shown = _p.Shown; string key = $"{sel}|{shown}|{_p.Cam.Level}|{_p.World.Find(sel.Id)?.Version}"; if (key == _crumbKey) return; _crumbKey = key;
        foreach (var c in _crumbs.GetChildren()) { _crumbs.RemoveChild(c); c.QueueFree(); }
        Crumb(T("Land"), true, shown.What == Pick.Kind.None, () => { _p.Cam.FlyTo(Probe.MapTiles.X / 2, Probe.MapTiles.Y / 2, 0); });
        if (sel.What == Pick.Kind.Town) Crumb(_p.TownOf(sel.Id).Site.Name, true, true, () => _p.GoTo(sel));
        if (sel.What == Pick.Kind.Solar) Crumb(T("Solarfeld"), true, true, () => _p.GoTo(sel));
        if (sel.What != Pick.Kind.Facility || _p.World.Find(sel.Id) is not { } e) return;
        for (int d = 0; d <= sel.Path.Depth; d++)
        {
            var part = sel with { Path = sel.Path.Up(d) };
            Crumb(Names.Of(e, part.Path), d <= shown.Path.Depth, d == shown.Path.Depth, () => _p.GoTo(part));
        }

        void Crumb(string text, bool near, bool here, Action go)
        {
            if (_crumbs.GetChildCount() > 0) _crumbs.AddChild(new Label { Text = "›" });
            var b = Push(text, go); b.Flat = true; foreach (var n in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(n, new StyleBoxEmpty { ContentMarginLeft = 6, ContentMarginRight = 6 });
            b.AddThemeColorOverride("font_color", here ? new Color("ffe9b0") : near ? UiTheme.Text : new Color(UiTheme.Muted, 0.55f)); _crumbs.AddChild(b);
        }
    }

    // ---- Tafel ----

    void Detail()
    {
        var p = _p.Shown; var w = _p.World; var e = p.What == Pick.Kind.Facility ? w.Find(p.Id) : null;
        string key = $"{p}|{e?.Version}|{(p.What == Pick.Kind.Facility && p.Path.Depth == 0 ? string.Join(',', w.Plants.Select(q => $"{q.Id}:{q.Version}")) : "")}"; _panel.Visible = p.What != Pick.Kind.None; if (key == _panelKey) return; _panelKey = key;
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        _live.Clear();
        if (p.What == Pick.Kind.Town) { Town(p.Id); return; }
        if (p.What == Pick.Kind.Solar) { Head(T("Solarfeld"), T("Liefert am Tag viel mehr, als die Städte brauchen. Nachts nichts.")); Row(T("Liefert"), () => T($"{w.Sun:#,0} von {BuildWorld.SolarMw:#,0} MW")); return; }
        if (e == null) return;
        if (p.Path.Depth == 0) Plant(e); else if (p.Path.Depth == 1) Lot(e, p.Path); else Engine(e, p.Path);
    }

    void Plant(Estate e)
    {
        var w = _p.World; int id = e.Id; Estate E() => _p.World.Find(id) ?? e; var own = e.Design.Own;
        Head(Names.Of(e), own.Complete ? "" : T("Ein Speicher braucht drei Dinge: laden, Wärme halten und wieder Strom abgeben."));
        if (!own.Complete) foreach (var (have, text) in new[] { (own.Charge > 0 || Parts(e).Any(y => y.Own.Charge > 0), T("Laden: Erhitzer und Pumpen")), (own.Room > 0, T("Wärme halten: Tanks")), (own.Discharge > 0 || Parts(e).Any(y => y.Own.Discharge > 0), T("Abgeben: Dampfkessel und Turbinen")) }) { var l = Text((have ? "✓ " : "○ ") + text, null, true); l.AddThemeColorOverride("font_color", have ? UiTheme.Muted : UiTheme.Text); _rows.AddChild(l); }
        else
        {
            if (Baustelle.Fault(e) is { } fault) Cause(e, fault);
            Row(T("Lädt gerade"), () => Math.Min(E().Taken, E().Ability.Charge) is > 0 and var mw ? T($"{mw:#,0} von {E().Ability.Charge:#,0} MW") : Why(E()), () => Share(Math.Min(E().Taken, E().Ability.Charge), own.Charge));
            Row(T("Gibt gerade ab"), () => T($"{Math.Min(E().Load, E().Ability.Discharge):#,0} von {E().Ability.Discharge:#,0} MW"), () => Share(Math.Min(E().Load, E().Ability.Discharge), own.Discharge));
            Row(T("Inhalt"), () => T($"{Names.Mwh(E().Stock)} von {Names.Mwh(E().Ability.Room)}"), () => Share(E().Stock, own.Room));
            if (Parts(e).Sum(y => y.Own.Charge) > own.Charge || Parts(e).Sum(y => y.Own.Discharge) > own.Discharge) Note(T($"Durch deine Tanks passen nur {own.Through:#,0} MW zugleich. Mehr Tanks, mehr Leistung."));
        }
        _rows.AddChild(new HSeparator());
        var list = new VBoxContainer(); list.AddThemeConstantOverride("separation", 3); _rows.AddChild(list);
        for (int i = 0; i < Site.Yards; i++) if (e.Site.YardAt(i) is { Machines: > 0 }) Part(list, e, PartPath.Whole.Child(i));
        if (e.Design.Machines == 0) list.AddChild(Text(T("Sechs freie Höfe an gemeinsamen Rohren."), null, true));
        if (own.Complete)
        {
            Act(T("Noch einmal setzen"), () => { if (_p.Cam.Level != Level.Country) _p.GoTo(Level.Country); _p.Hold(new(Tool.Kind.Copy, default, id)); }, () => _p.World.Money >= e.Design.Cost && _p.World.Plants.Count < BuildWorld.MostPlants);
            Act(E().IsOff(PartPath.Whole) ? T("Einschalten") : T("Ausschalten"), () => _p.World.Do(new(0, Entwurf.Act.Switch, id, PartPath.Whole, E().IsOff(PartPath.Whole))), same: true);
        }
        // Eine andere eigene Bauart hierher übernehmen: bezahlt wird nur der Unterschied
        if (Baustelle.Fault(e) == null) foreach (var other in w.Designs().Where(o => o.Design != e.Design && o.Id != id).Take(1)) { int cost = other.Design.Cost - e.Design.Cost, from = other.Id; Act(cost >= 0 ? T($"Umbauen wie Speicher {from} für {Names.Dollars(cost)}") : T($"Umbauen wie Speicher {from}, {Names.Dollars(-cost)} zurück"), () => _p.World.Do(new(0, Entwurf.Act.Refit, id, From: from)), () => _p.World.Money >= cost); }
        Act(e.Design.Cost > 0 ? T($"Abreißen, {Names.Dollars(e.Design.Cost)} zurück") : T("Gelände aufgeben"), () => _p.World.Do(new(0, Entwurf.Act.Demolish, id)));
    }
    static IEnumerable<Yard> Parts(Estate e) => Enumerable.Range(0, Site.Yards).Select(i => e.Site.YardAt(i)).OfType<Yard>();

    void Lot(Estate e, PartPath path)
    {
        int id = e.Id, slot = path.Slot(0); var yard = e.Site.YardAt(slot); Estate E() => _p.World.Find(id) ?? e;
        Head(Names.Of(e, path), yard == null || yard.Machines == 0 ? T("Platz für Maschinen. Mit Rohren verbindest du sie mit dem Anschluss unten am Rand.") : "");
        if (yard == null) { if (_p.Cam.Level == Level.Region) Act(T("Hier bauen"), () => _p.GoTo(new Pick(Pick.Kind.Facility, id, path)), rebuild: false); return; }
        bool off = e.IsOff(path); if (off) Note(T("Abgeschaltet."));
        foreach (string s in Limits(yard)) Note(s);
        var own = yard.Own;
        if (own.Charge > 0) Row(T("Lädt gerade"), () => T($"{Inner.Flow(E(), slot).Charge:#,0} von {E().AbilityOf(path).Charge:#,0} MW"), () => Share(Inner.Flow(E(), slot).Charge, own.Charge));
        if (own.Discharge > 0) Row(T("Gibt gerade ab"), () => T($"{Inner.Flow(E(), slot).Discharge:#,0} von {E().AbilityOf(path).Discharge:#,0} MW"), () => Share(Inner.Flow(E(), slot).Discharge, own.Discharge));
        if (own.Room > 0) { Row(T("Fasst"), () => Names.Mwh(E().AbilityOf(path).Room)); Row(T("Nimmt und gibt höchstens"), () => Names.Mw(E().AbilityOf(path).Through)); }
        foreach (var m in MachineSpec.All) if (yard.Count(m.Kind) is > 0 and var n) Row(Names.Many(m.Kind), () => n.ToString());
        Row(T("Gebaut für"), () => Names.Dollars(yard.Cost));
        if (_p.Cam.Level == Level.Region) Act(T("Hier weiterbauen"), () => _p.GoTo(new Pick(Pick.Kind.Facility, id, path)), rebuild: false);
        if (own != default)
        {
            Act(T("Noch einmal setzen"), () => { if (_p.Cam.Level != Level.Region) _p.GoTo(new Pick(Pick.Kind.Facility, id)); _p.Choose(new Pick(Pick.Kind.Facility, id, path)); _p.Hold(new(Tool.Kind.Yard, default, id, slot)); }, () => _p.World.Money >= yard.Cost);
            Act(off ? T("Einschalten") : T("Ausschalten"), () => _p.World.Do(new(0, Entwurf.Act.Switch, id, path, off)), same: true);
        }
        Act(yard.Cost > 0 ? T($"Hof räumen, {Names.Dollars(yard.Cost)} zurück") : T("Hof räumen"), () => _p.World.Do(new(0, Entwurf.Act.ClearYard, id, Yard: slot)));
    }

    /// <summary>Was diesen Hof bremst, in einfachen Sätzen. Leer, wenn alles zusammenpasst.</summary>
    internal static IEnumerable<string> Limits(Yard y)
    {
        int loose = Enumerable.Range(0, y.Places).Count(i => y[i] != null && !y.Joined(i));
        if (loose > 0) yield return loose == 1 ? T("Eine Maschine hat keine Verbindung zum Anschluss unten am Rand.") : T($"{loose} Maschinen haben keine Verbindung zum Anschluss unten am Rand.");
        foreach (var (a, b) in new[] { (Machine.Heater, Machine.Pump), (Machine.Boiler, Machine.Turbine) })
        {
            int x = y.Count(a, true), z = y.Count(b, true), mw = a == Machine.Heater ? MachineSpec.Of(a).Own.Charge : MachineSpec.Of(a).Own.Discharge; if (x == z) continue;
            var (more, less, n, k) = x > z ? (a, b, x, z) : (b, a, z, x);
            yield return k == 0 ? less switch { Machine.Pump => T("Es fehlen Pumpen."), Machine.Heater => T("Es fehlen Erhitzer."), Machine.Turbine => T("Es fehlen Turbinen."), _ => T("Es fehlen Dampfkessel.") }
                : T($"{Names.Many(more)} schaffen {n * mw:#,0} MW, {Names.Many(less)} nur {k * mw:#,0} MW.");
        }
    }

    void Engine(Estate e, PartPath path)
    {
        int id = e.Id, slot = path.Slot(0), at = path.Slot(1); if (e.Site.YardAt(slot) is not { } yard || yard[at] is not { } m) return;
        Estate E() => _p.World.Find(id) ?? e; var spec = MachineSpec.Of(m.Kind); int most = spec.Own.Charge + spec.Own.Discharge; bool off = e.IsOff(path);
        Head(Names.Of(e, path), Names.Does(m.Kind));
        if (off) Note(T("Abgeschaltet.")); else if (!yard.Joined(at)) Note(T("Keine Verbindung zum Anschluss unten am Rand."));
        if (m.Kind == Machine.Tank) { Row(T("Fasst"), () => Names.Mwh(spec.Own.Room)); Row(T("Nimmt und gibt höchstens"), () => Names.Mw(spec.Own.Through)); }
        else Row(T("Leistung", "Maschine"), () => T($"{Inner.Flow(E(), slot, at):#,0} von {most:#,0} MW"), () => Share(Inner.Flow(E(), slot, at), most));
        Act(off ? T("Einschalten") : T("Ausschalten"), () => _p.World.Do(new(0, Entwurf.Act.Switch, id, path, off)));
        Act(T($"Abreißen, {Names.Dollars(spec.Cost)} zurück"), () => { if (_p.World.Do(new(0, Entwurf.Act.Clear, id, Yard: slot, X: m.X, Y: m.Y, ToX: m.X + m.Size - 1, ToY: m.Y + m.Size - 1))) _p.Choose(new Pick(Pick.Kind.Facility, id, path.Up(1))); });
    }

    string Why(Estate e) => e.Ability.Charge == 0 ? T("kann nicht laden") : e.Stock >= e.Ability.Room - 2 ? T("ist voll") : _p.World.Sun <= _p.World.Need ? T("kein Strom übrig") : Names.Mw(0);

    void Town(int i)
    {
        var site = _p.TownOf(i).Site; bool ours = i is Probe.TownOfFirst or Probe.TownOfSecond; BuildWorld W() => _p.World;
        Head(site.Name, ours ? T("Hängt an deinem Netz.") : T("In diesem Versuch ohne Anschluss."));
        if (ours) Row(T("Beide Städte bekommen"), () => T($"{W().Need - W().Short:#,0} von {W().Need:#,0} MW"), () => Share(W().Need - W().Short, W().Need));
    }

    void Head(string title, string what) { _rows.AddChild(Text(title, UiTheme.Title)); if (what != "") _rows.AddChild(Text(what, null, true)); }

    void Row(string name, Func<string> value, Func<double>? share = null)
    {
        var line = new HBoxContainer(); _rows.AddChild(line); var l = Text(name); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; line.AddChild(l);
        var v = Text(""); v.AddThemeColorOverride("font_color", UiTheme.Text); line.AddChild(v); _live.Add(() => { string s = value(); if (v.Text != s) v.Text = s; });
        if (share == null) return;
        var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new(0, 10) }; _rows.AddChild(bar); _live.Add(() => bar.Value = share());
    }
    static double Share(long part, long all) => all <= 0 ? 0 : Math.Clamp((double)part / all, 0, 1);
    Label Note(string text) { var l = Text(text, null, true); l.AddThemeColorOverride("font_color", Baustelle.WarnText); _rows.AddChild(l); return l; }

    /// <param name="same">neben den vorigen Knopf in dieselbe Zeile</param>
    void Act(string text, Action act, Func<bool>? can = null, bool rebuild = true, bool same = false)
    {
        var b = Push(text, () => { act(); if (rebuild) _p.Ui.Rebuild(); }); b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (same) { var left = _rows.GetChild(-1); var line = new HBoxContainer(); _rows.RemoveChild(left); _rows.AddChild(line); line.AddChild(left); line.AddChild(b); } else _rows.AddChild(b);
        if (can != null) _live.Add(() => b.Disabled = !can());
    }

    /// <summary>Ein Hof als Zeile zum Anklicken, mit dem, was er gerade beiträgt.</summary>
    void Part(Container into, Estate e, PartPath path)
    {
        var yard = e.Site.YardAt(path.Slot(0))!; bool ill = !e.Runs(path) || yard.Own == default || Limits(yard).Any(); int id = e.Id;
        var a = e.AbilityOf(path); string can = !e.Runs(path) ? T("abgeschaltet") : a.Room > 0 && a.Charge + a.Discharge == 0 ? Names.Mwh(a.Room) : Names.Mw(Math.Max(a.Charge, a.Discharge));
        var b = Push("", () => _p.GoTo(new Pick(Pick.Kind.Facility, id, path))); b.CustomMinimumSize = new(0, 38); into.AddChild(b);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddChild(line); line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0); line.OffsetLeft = 14; line.OffsetRight = -14; line.OffsetBottom = -6;
        var l = Text(Names.Of(e, path)); l.AddThemeColorOverride("font_color", UiTheme.Text); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; line.AddChild(l);
        var v = Text(can); v.AddThemeColorOverride("font_color", ill ? Baustelle.WarnText : UiTheme.Muted); line.AddChild(v);
    }

    /// <summary>Warum er weniger kann, als er gebaut ist, und ein Knopf zur Ursache.</summary>
    void Cause(Estate e, string fault)
    {
        int id = e.Id; if (e.IsOff(PartPath.Whole)) { Note(T("Abgeschaltet.")); return; }
        var why = new[] { Side.Charge, Side.Discharge, Side.Room }.Select(e.Causes).FirstOrDefault(c => c.Count > 0); string lack = char.ToUpper(fault[0]) + fault[1..] + ".";
        if (why == null) { Note(lack); return; }
        var at = why[0]; Note(lack + " " + (why.Count > 1 ? T($"Grund: {Names.Of(e, at)} ist abgeschaltet, dazu {why.Count - 1} weitere.") : T($"Grund: {Names.Of(e, at)} ist abgeschaltet.")));
        _rows.AddChild(Push(T("Zur Ursache"), () => _p.GoTo(new Pick(Pick.Kind.Facility, id, at))));
    }
}
