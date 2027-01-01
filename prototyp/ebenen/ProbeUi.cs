using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>Bedienung des Versuchs: oben Geld, Uhr und Strombilanz, darunter der Weg zum gewählten Objekt, rechts dessen Tafel, links die Testschritte, unten die Ebenen.</summary>
public partial class ProbeUi : Control
{
    readonly Ebenenprobe _p;
    readonly Label _money, _clock, _sum, _told;
    readonly HBoxContainer _crumbs;
    readonly PanelContainer _panel, _top, _steps, _levels, _path;
    readonly VBoxContainer _rows, _stepRows;
    readonly Button[] _speeds, _level;
    readonly List<Action> _live = new();
    static readonly int[] Speeds = [0, 1, 5, 20];
    string _crumbKey = "", _panelKey = "";
    double _tellUntil;
    bool _folded;
    Label[] _stepTexts = [];

    internal ProbeUi(Ebenenprobe p)
    {
        _p = p; Theme = UiTheme.Shared; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsPreset(LayoutPreset.FullRect);

        _top = Panel(); AddChild(_top); _top.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide, LayoutPresetMode.Minsize, 10);
        var bar = new HBoxContainer(); bar.AddThemeConstantOverride("separation", 22); _top.AddChild(bar);
        bar.AddChild(_money = Text("", UiTheme.Name)); bar.AddChild(_clock = Text("", UiTheme.Name)); _clock.CustomMinimumSize = new(150, 0);
        bar.AddChild(_sum = Text("")); _sum.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var time = new HBoxContainer(); bar.AddChild(time);
        _speeds = Speeds.Select(s => { var b = Push(s == 0 ? T("Pause") : $"{s}×", () => _p.Speed = s); b.ThemeTypeVariation = UiTheme.ToolButton; b.ToggleMode = true; time.AddChild(b); return b; }).ToArray();
        bar.AddChild(Push(T("Speichern"), () => _p.Save())); bar.AddChild(Push(T("Laden", "Spielstand"), () => _p.Load()));
        bar.AddChild(Push(Languages.Current == Sim.Language.German ? "English" : "Deutsch", () => { Languages.Use(Languages.Current == Sim.Language.German ? Sim.Language.English : Sim.Language.German); _p.GetWindow().Title = T("Kilowatt County: Versuch „Eine Welt“"); _p.NewUi(); }));

        _path = Panel(); AddChild(_path); _path.Position = new(10, 82); _path.AddChild(_crumbs = new HBoxContainer()); _crumbs.AddThemeConstantOverride("separation", 4);

        _panel = Panel(); AddChild(_panel); _panel.AddChild(_rows = new VBoxContainer { CustomMinimumSize = new(372, 0) }); _rows.AddThemeConstantOverride("separation", 8);

        _steps = Panel(); AddChild(_steps); _steps.AddChild(_stepRows = new VBoxContainer { CustomMinimumSize = new(330, 0) }); _stepRows.AddThemeConstantOverride("separation", 7);
        BuildSteps();

        _levels = Panel(); AddChild(_levels); var low = new HBoxContainer(); _levels.AddChild(low);
        _level = new[] { (Level.Country, T("Land"), "zeichen_land"), (Level.Region, T("Region"), "zeichen_region"), (Level.Factory, T("Fabrik"), "zeichen_fabrik") }.Select(l =>
        {
            var b = Push(l.Item2, () => _p.GoTo(l.Item1)); b.Icon = UiTheme.Picture(l.Item3); b.ThemeTypeVariation = UiTheme.ToolButton; b.ToggleMode = true; low.AddChild(b); return b;
        }).ToArray();

        AddChild(_told = new Label { ThemeTypeVariation = UiTheme.Tip, Visible = false });
    }

    static PanelContainer Panel() => new() { MouseFilter = MouseFilterEnum.Stop };
    static Label Text(string text, string? kind = null, bool wrap = false)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center }; if (kind != null) l.ThemeTypeVariation = kind;
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new(320, 0); }
        return l;
    }
    static Button Push(string text, Action act) { var b = new Button { Text = text, FocusMode = FocusModeEnum.None }; b.Pressed += act; return b; }

    internal bool Covers(Vector2 at) => new Control[] { _top, _path, _panel, _steps, _levels }.Any(c => c.Visible && c.GetGlobalRect().HasPoint(at));
    internal void Tell(string text) { _told.Text = text; _tellUntil = Time.GetTicksMsec() / 1000.0 + 2.5; }
    internal void Rebuild() => (_crumbKey, _panelKey) = ("", "");

    void BuildSteps()
    {
        foreach (var c in _stepRows.GetChildren()) c.QueueFree();
        var head = new HBoxContainer(); _stepRows.AddChild(head);
        var title = Text(T("Test: Eine Welt"), UiTheme.Name); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; head.AddChild(title);
        head.AddChild(Push(_folded ? "+" : "–", () => { _folded = !_folded; BuildSteps(); }));
        _stepTexts = [];
        if (_folded) return;
        _stepTexts = Steps.Texts().Select(t => { var l = Text(t, null, true); _stepRows.AddChild(l); return l; }).ToArray();
        _stepRows.AddChild(new HSeparator());
        var ask = Text(Steps.Question(), null, true); ask.AddThemeColorOverride("font_color", UiTheme.Text); _stepRows.AddChild(ask);
        _stepRows.AddChild(Push(T("Von vorn"), _p.Restart));
    }

    /// <summary>Jedes Bild: Zahlen auffrischen, und nur wenn etwas anderes gewählt ist, die Tafel neu aufbauen.</summary>
    internal new void Show()
    {
        var w = _p.World; var c = w.Countries[0];
        _money.Text = Names.Dollars(w.Money);
        int minutes = (int)((long)w.DayTick * 1440 / LevelWorld.DayTicks + 360) % 1440; // der Tag beginnt um sechs mit dem Sonnenaufgang
        _clock.Text = T($"Tag {w.Tick / LevelWorld.DayTicks + 1}, {minutes / 60}:{minutes % 60:00} Uhr");
        _sum.Text = c.Sun >= c.Need ? T($"Sonne {Names.Mw(c.Sun)}, Städte {Names.Mw(c.Need)}, übrig {Names.Mw(c.Sun - c.Direct)}, davon in die Speicher {Names.Mw(c.Charged)}")
            : T($"Sonne {Names.Mw(c.Sun)}, Städte {Names.Mw(c.Need)}, aus den Speichern {Names.Mw(c.Discharged)}, es fehlen {Names.Mw(c.Short)}");
        for (int i = 0; i < _speeds.Length; i++) _speeds[i].SetPressedNoSignal(Speeds[i] == _p.Speed);
        for (int i = 0; i < _level.Length; i++) _level[i].SetPressedNoSignal(_p.Cam.Level == (i == 0 ? Level.Country : i == 1 ? Level.Region : Level.Factory));
        for (int i = 0; i < _stepTexts.Length; i++)
        {
            bool done = _p.Steps.Done[i]; string text = (done ? "✓ " : $"{i + 1}. ") + Steps.Texts().ElementAt(i); if (_stepTexts[i].Text == text) continue;
            _stepTexts[i].Text = text; _stepTexts[i].AddThemeColorOverride("font_color", done ? new Color(UiTheme.Muted, 0.65f) : UiTheme.Text);
        }
        Crumbs(); Detail();
        foreach (var a in _live) a();

        var size = GetViewportRect().Size;
        _panel.ResetSize(); _steps.ResetSize(); _path.ResetSize(); _levels.ResetSize(); _told.ResetSize();
        _panel.Position = new(size.X - _panel.Size.X - 10, 82);
        _levels.Position = new((size.X - _levels.Size.X) / 2, size.Y - _levels.Size.Y - 10);
        _steps.Position = new(10, size.Y - _steps.Size.Y - 10);
        _told.Visible = Time.GetTicksMsec() / 1000.0 < _tellUntil; _told.Position = new((size.X - _told.Size.X) / 2, 92);
    }

    // ---- Weg ----

    void Crumbs()
    {
        var sel = _p.Sel; var shown = _p.Shown; string key = $"{sel}|{shown}|{_p.Cam.Level}"; if (key == _crumbKey) return; _crumbKey = key;
        foreach (var c in _crumbs.GetChildren()) { _crumbs.RemoveChild(c); c.QueueFree(); }
        Crumb(T("Land"), true, shown.What == Pick.Kind.None, () => { _p.Cam.FlyTo(Probe.MapTiles.X / 2, Probe.MapTiles.Y / 2, 0); });
        if (sel.What == Pick.Kind.Town) Crumb(_p.TownOf(sel.Id).Site.Name, true, true, () => _p.GoTo(sel));
        if (sel.What == Pick.Kind.Solar) Crumb(T("Solarfeld"), true, true, () => _p.GoTo(sel));
        if (sel.What != Pick.Kind.Facility || _p.World.Find(sel.Id) is not { } f) return;
        for (int d = 0; d <= sel.Path.Depth; d++)
        {
            if (d == 2 && sel.Path.Depth > 2) continue; // der Strang steckt schon in der Nummer der Maschine
            var part = sel with { Path = sel.Path.Up(d) };
            Crumb(f.StateOf(part.Path) == PartState.Missing ? T("Freier Platz") : Names.Of(f, part.Path), d <= shown.Path.Depth, d == shown.Path.Depth, () => { var keep = _p.Sel; _p.GoTo(part); if (part.Path.Contains(keep.Path)) _p.Choose(part); });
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
        var p = _p.Shown; var f = p.What == Pick.Kind.Facility ? _p.World.Find(p.Id) : null;
        string key = $"{p}|{f?.Version}"; _panel.Visible = p.What != Pick.Kind.None; if (key == _panelKey) return; _panelKey = key;
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        _live.Clear();
        var country = _p.World.Countries[0];
        if (p.What == Pick.Kind.Town) { Town(p.Id); return; }
        if (p.What == Pick.Kind.Solar) { Head(T("Solarfeld"), T("Füllt an einem sonnigen Tag beide Speicher.")); Row(T("Liefert"), () => T($"{country.Sun:#,0} von {country.SolarMw:#,0} MW")); return; }
        if (f == null) return;
        var plan = f.PlanAt(p.Path); var state = f.StateOf(p.Path); var full = plan.Own; var now = f.AbilityOf(p.Path);
        if (state == PartState.Missing)
        {
            Head(T("Freier Platz"), plan.Id == PlanBook.ChargeLine ? T("Mit einem weiteren Strang lädt der Speicher schneller als bei der Lieferung.") : T("Mit einem weiteren Strang gibt der Speicher mehr Strom ab als bei der Lieferung."));
            Act(T($"Strang anbauen für {Names.Dollars(plan.Cost)}"), () => _p.World.Do(Ebenen.Act.Build, f.Id, p.Path), () => _p.World.Money >= plan.Cost);
            return;
        }
        Head(Names.Of(f, p.Path), Names.Does(plan));
        bool whole = p.Path.Depth == 0;
        // Was fehlt, steht ganz oben, samt Weg zur Ursache
        foreach (var side in whole ? new[] { Side.Charge, Side.Discharge, Side.Room } : plan.Stores ? [Side.Room] : plan.Charges ? [Side.Charge] : [Side.Discharge]) Cause(f, p.Path, side);

        PartView? View() => _p.StoreOf(f.Id)?.Parts.Where(v => v.Path == p.Path).Cast<PartView?>().FirstOrDefault();
        if (whole)
        {
            Row(T("Lädt gerade"), () => Math.Min(f.Taken, f.Ability.Charge) is > 0 and var mw ? T($"{mw:#,0} von {f.Ability.Charge:#,0} MW") : Why(f, country), () => Share(Math.Min(f.Taken, f.Ability.Charge), f.Plan.Own.Charge));
            Row(T("Gibt gerade ab"), () => T($"{Math.Min(f.Load, f.Ability.Discharge):#,0} von {f.Ability.Discharge:#,0} MW"), () => Share(Math.Min(f.Load, f.Ability.Discharge), f.Plan.Own.Discharge));
            Row(T("Inhalt"), () => T($"{Names.Mwh(f.Stock)} von {Names.Mwh(f.Ability.Room)}"), () => Share(f.Stock, f.Plan.Own.Room));
            Row(T("Übriger Strom im Land"), () => Names.Mw(country.Sun - country.Direct));
            _rows.AddChild(new HSeparator());
            for (int i = 0; i < plan.Children.Length; i++) Part(f, p.Path.Child(i));
            _rows.AddChild(new HSeparator());
            Row(T("Alle Teile zusammen gekostet"), () => Names.Dollars(f.Worth()));
        }
        else if (plan.Rule == Rule.Sum)
        {
            if (plan.Stores) Row(T("Inhalt"), () => T($"{Names.Mwh(f.Stock)} von {Names.Mwh(f.Ability.Room)}"), () => Share(f.Stock, f.Plan.Own.Room));
            else Row(plan.Charges ? T("Lädt gerade") : T("Gibt gerade ab"), () => T($"{View()?.Flow ?? 0:#,0} von {(plan.Charges ? now.Charge : now.Discharge):#,0} MW"), () => Share(View()?.Flow ?? 0, plan.Charges ? full.Charge : full.Discharge));
            int running = 0, built = 0; for (int i = 0; i < plan.Children.Length; i++) { var s = f.StateOf(p.Path.Child(i)); if (s == PartState.Missing) continue; built++; if (f.AbilityOf(p.Path.Child(i)) is var a && (a.Charge > 0 || a.Discharge > 0)) running++; }
            Row(plan.Stores ? T("Tanks") : T("Stränge"), () => T($"{running} von {built} laufen"));
            if (!plan.Stores) for (int i = 0; i < plan.Children.Length; i++) Part(f, p.Path.Child(i));
            Row(T("Alle Teile zusammen gekostet"), () => Names.Dollars(f.Worth() - Without(f, p.Path)));
        }
        else
        {
            if (plan.Stores) Row(T("Fasst"), () => Names.Mwh(plan.Own.Room));
            else Row(T("Leistung", "Maschine"), () => T($"{View()?.Flow ?? 0:#,0} von {Math.Max(full.Charge, full.Discharge):#,0} MW"), () => Share(View()?.Flow ?? 0, Math.Max(full.Charge, full.Discharge)));
            if (state == PartState.Running && f.Effective(p.Path) == PartState.Running && Partner(f, p.Path) is { } other) Note(T($"Steht, weil {Names.Of(f, other)} im selben Strang abgeschaltet ist."));
            Row(T("Preis"), () => Names.Dollars(plan.Cost));
        }

        // Alles lässt sich auf jeder Ebene schalten: eine Pumpe, ein Strang, die ganze Anlage
        Act(state == PartState.Off ? T("Einschalten") : T("Ausschalten"), () => _p.World.Do(Ebenen.Act.Switch, f.Id, p.Path, state == PartState.Off));
        if (p.Path.Depth >= 2 && Extra(f, p.Path) is { } line) Act(T($"Strang wieder abreißen, {Names.Dollars(f.PlanAt(line).Cost * LevelWorld.RefundPercent / 100)} zurück"), () => { if (_p.World.Do(Ebenen.Act.Remove, f.Id, line)) _p.Choose(p with { Path = line }); });
    }

    static long Without(Facility f, PartPath path) { long sum = 0; var plan = f.PlanAt(path.Parent); for (int i = 0; i < plan.Children.Length; i++) { var c = path.Parent.Child(i); if (c != path && f.StateOf(c) != PartState.Missing) sum += WorthOf(f, c); } return sum; }
    static long WorthOf(Facility f, PartPath path) { var plan = f.PlanAt(path); if (plan.Rule == Rule.Machine) return plan.Cost; long sum = 0; for (int i = 0; i < plan.Children.Length; i++) if (f.StateOf(path.Child(i)) != PartState.Missing) sum += WorthOf(f, path.Child(i)); return sum; }
    /// <summary>Ein nachträglich angebauter Strang, zu dem dieses Teil gehört.</summary>
    static PartPath? Extra(Facility f, PartPath path) => path.Up(2) is var line && !f.PlanAt(line.Parent).BuiltAtStart(line.Slot(1)) ? line : null;
    static PartPath? Partner(Facility f, PartPath path)
    {
        if (path.Depth < 3) return null;
        var line = path.Parent; for (int i = 0; i < f.PlanAt(line).Children.Length; i++) if (line.Child(i) is var c && c != path && f.StateOf(c) != PartState.Running) return c;
        return null;
    }

    static string Why(Facility f, Country c) => f.Ability.Charge == 0 ? T("kann nicht laden") : f.Stock >= f.Ability.Room - 2 ? T("ist voll") : c.Sun <= c.Need ? T("kein Strom übrig") : Names.Mw(0);

    void Town(int i)
    {
        var c = _p.World.Countries[0]; var site = _p.TownOf(i).Site; bool ours = i is Probe.TownOfFirst or Probe.TownOfSecond;
        Head(site.Name, ours ? T("Hängt am Netz dieses Landes.") : T("In diesem Versuch noch ohne Anschluss."));
        if (ours) Row(T("Beide Städte bekommen"), () => T($"{c.Need - c.Short:#,0} von {c.Need:#,0} MW"), () => Share(c.Need - c.Short, c.Need));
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
    Label Note(string text) { var l = Text(text, null, true); l.AddThemeColorOverride("font_color", Ebenenprobe.Warn); _rows.AddChild(l); return l; }

    void Act(string text, Action act, Func<bool>? can = null)
    {
        var b = Push(text, () => { act(); _p.Ui.Rebuild(); }); _rows.AddChild(b); if (can != null) _live.Add(() => b.Disabled = !can());
    }

    /// <summary>Ein Teil als Zeile zum Anklicken, mit dem, was es gerade kann.</summary>
    void Part(Facility f, PartPath path)
    {
        var plan = f.PlanAt(path); var state = f.StateOf(path); var hurt = Ebenenprobe.Hurt(f, path); var now = f.AbilityOf(path);
        if (hurt == null && plan.Rule == Rule.Chain && state == PartState.Running && now.Charge + now.Discharge == 0) hurt = T("steht");
        string can = state == PartState.Missing ? T("frei") : hurt ?? (plan.Stores ? Names.Mwh(now.Room) : Names.Mw(Math.Max(now.Charge, now.Discharge)));
        var b = Push("", () => _p.GoTo(new Pick(Pick.Kind.Facility, f.Id, state == PartState.Running && plan.Rule == Rule.Chain && hurt != null ? Deepest(f, path) : path))); b.CustomMinimumSize = new(0, 44); _rows.AddChild(b);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddChild(line); line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0); line.OffsetLeft = 14; line.OffsetRight = -14; line.OffsetBottom = -6;
        var l = Text(Names.Of(f, path)); l.AddThemeColorOverride("font_color", UiTheme.Text); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; line.AddChild(l);
        var v = Text(can); v.AddThemeColorOverride("font_color", hurt != null ? Ebenenprobe.Warn : UiTheme.Muted); line.AddChild(v);
    }
    static PartPath Deepest(Facility f, PartPath path) { var plan = f.PlanAt(path); for (int i = 0; i < plan.Children.Length; i++) if (f.StateOf(path.Child(i)) != PartState.Running) return path.Child(i); return path; }

    /// <summary>„Lädt höchstens 750 von 1.000 MW, weil Pumpe 3 abgeschaltet ist.“ und ein Knopf dorthin.</summary>
    void Cause(Facility f, PartPath from, Side side)
    {
        long now = Facility.Of(f.AbilityOf(from), side), full = Facility.Of(f.PlanAt(from).Own, side); if (now >= full) return;
        var why = f.Cause(side); int more = f.Changes.Count(c => c.Value == PartState.Off && from.Contains(c.Key) && Touches(f.PlanAt(c.Key), side)) - 1;
        string lack = side switch { Side.Charge => T($"Lädt höchstens {now:#,0} statt {full:#,0} MW."), Side.Discharge => T($"Gibt höchstens {now:#,0} statt {full:#,0} MW ab."), _ => T($"Fasst nur {Names.Mwh(now)} statt {Names.Mwh(full)}.") };
        if (f.StateOf(from) == PartState.Off) { Note(T("Abgeschaltet.")); return; }
        if (why is not { } at || !from.Contains(at) || at == from) { Note(lack); return; }
        Note(lack + " " + (more > 0 ? T($"Grund: {Names.Of(f, at)} ({Names.Of(f, at.Up(1))}) ist abgeschaltet, dazu {more} weitere.") : at.Depth > 1 ? T($"Grund: {Names.Of(f, at)} ({Names.Of(f, at.Up(1))}) ist abgeschaltet.") : T($"Grund: {Names.Of(f, at)} ist abgeschaltet.")));
        _rows.AddChild(Push(T("Zur Ursache"), () => _p.GoTo(new Pick(Pick.Kind.Facility, f.Id, at))));
    }
    static bool Touches(Plan p, Side side) => side switch { Side.Charge => p.Charges, Side.Discharge => p.Discharges, _ => p.Stores };
}
