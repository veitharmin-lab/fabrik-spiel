using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Forschungsfenster: links der Baum mit dem Kraftwerk in der Mitte, rechts die gewählte Stufe (ResearchWindow.Sheet.cs). Das Spiel läuft
/// dahinter weiter. Von jeder Richtung sieht man die nächste Stufe, die danach grau, die übernächste schwarz, weiter nichts.
/// Kästchen und Wege zeichnet ResearchWindow.Tree.cs. Land, Kontinent und Planet haben eigene Bäume im selben Fenster, siehe ResearchWindow.Realm.cs.
/// </summary>
public partial class ResearchWindow : Control
{
    public required Main Main;
    public required Action Closed;
    World Sim => Main.Sim;

    static readonly Color Ground = new("20262c"), Line = new("39434c"), Reached = new("9aa6ad"), Hollow = new("14181d"), Off = new("949b9b");
    static readonly Vector2 Window = new(1520, 856), Field = new(1096, 780), Middle = new(548, 380);
    const float Node = 80, Core = 104;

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
        Tech.SmokeFilters => "forschung_rauchfilter", Tech.Wind => "forschung_windrad", Tech.Batteries => "symbol_batterie", Tech.ElectricFurnace => "symbol_elektroofen",
        Tech.Solar => "symbol_modul", Tech.SunTower => "symbol_sonnenturm", Tech.Crystals => "symbol_kristallmodul",
        Tech.Waterworks => "symbol_uferpumpe", Tech.Purification => "symbol_wasseraufbereitung", Tech.Cameras => "forschung_kameras",
        _ => "forschung_kraftwerk",
    };

    /// <summary>
    /// Wo ein Zweig steht: 1 rechts oder -1 links vom Kraftwerk, in welcher Höhe, und in welcher Spalte er beginnt. Jeder läuft gerade nach außen.
    /// Die Sonne beginnt über dem Rauchfilter, denn von ihm hängt sie ab. Ein neuer Zweig, der hier fehlt, bekommt den freien Platz unten links.
    /// </summary>
    static (int Side, int Row, int From) RowOf(Branch b) => b switch
    {
        Branch.Sight => (1, -270, 0), Branch.Tech => (1, -90, 0), Branch.Coal => (1, 90, 0), Branch.Dirty => (1, 270, 0),
        Branch.Bots => (-1, -270, 0), Branch.Sun => (-1, -90, 1), Branch.Green => (-1, 90, 0), _ => (-1, 270, 0),
    };
    const float FirstColumn = 136, Column = 118, TrunkAt = 80; // ab der Mitte
    /// <summary>Was nur geplant ist, steht nicht im Baum und nimmt auch keinen Platz weg.</summary>
    static IEnumerable<TechInfo> Shown => ResearchTree.All.Where(t => !t.Planned);

    static Vector2 PlaceOf(TechInfo t)
    {
        var (side, row, from) = RowOf(t.Branch);
        return Middle + new Vector2(side * (FirstColumn + Column * (from + Shown.Count(o => o.Branch == t.Branch && o.Step < t.Step))), row);
    }
    /// <summary>Der Weg zu ihr: vom Kästchen davor oder aus der Mitte, erst zur Seite, dann auf ihre Höhe.</summary>
    static Vector2[] WayOf(TechInfo t)
    {
        var at = PlaceOf(t);
        if (ResearchLinks.Before(t.Tech) is { } b) { var from = PlaceOf(ResearchTree.Of(b)); return from.Y == at.Y ? [from, at] : [from, new(from.X, at.Y), at]; }
        float trunk = Middle.X + RowOf(t.Branch).Side * TrunkAt;
        return [Middle, new(trunk, Middle.Y), new(trunk, at.Y), at];
    }

    /// <summary>Liegt jedes Kästchen samt Namen ganz im Feld, und keines auf einem anderen? Für die Prüfung.</summary>
    internal static bool AllFit
    {
        get
        {
            var all = Shown.Select(t => new Rect2(PlaceOf(t) - new Vector2(Node, Node) / 2, new Vector2(Node, Node + 50))).Append(new Rect2(Middle - new Vector2(Core, Core) / 2, new Vector2(Core, Core))).ToArray();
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
    readonly List<(Branch Branch, Label Title)> _titles = new();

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
        body.AddChild(_tree = new Tree());
        foreach (var b in Shown.Select(t => t.Branch).Distinct())
        {
            // Der Name des Zweigs steht klein über seinem ersten Kästchen, auf der Seite der Mitte
            var (side, _, _) = RowOf(b); var first = PlaceOf(Shown.First(t => t.Branch == b));
            bool crossed = Shown.Any(t => t.Branch != b && ResearchLinks.Before(t.Tech) is { } o && ResearchTree.Of(o).Branch == b); // hier geht ein Weg nach oben ab
            var l = Text(Rows[(int)b], 18, UiTheme.Muted, false);
            float inner = first.X - side * Node / 2 + (crossed ? side * (Node / 2 + 12) : 0);
            (l.Size, l.Position, l.HorizontalAlignment, l.MouseFilter) = (new Vector2(150, 24), new Vector2(side > 0 ? inner : inner - 150, first.Y - Node / 2 - 27), side > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, MouseFilterEnum.Ignore);
            _tree.AddChild(l);
            _titles.Add((b, l));
        }
        foreach (var t in Shown) _nodes.Add((t, _tree.Add((int)t.Tech, ResearchLinks.Before(t.Tech) is { } o ? (int)o : -1, WayOf(t), t.Name, PictureOf(t.Tech), Kinds[(int)t.Kind].color, () => { _picked = t.Tech; Refresh(); }, Column + 6)));
        var core = new Panel { Position = Middle - new Vector2(Core, Core) / 2, Size = new Vector2(Core, Core), MouseFilter = MouseFilterEnum.Ignore };
        core.AddThemeStyleboxOverride("panel", UiTheme.Key("knopf_gedrueckt"));
        _tree.AddChild(core);
        PictureIn(core, UiTheme.Picture("symbol_kraftwerk"), Core - 16);
        _tree.Done();
        body.AddChild(BuildRealm());

        body.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(2, 0), MouseFilter = MouseFilterEnum.Ignore });
        body.AddChild(BuildSheet());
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
    /// <summary>Diese Namen sind für ihre Spalte zu lang. Sie brechen nur an dieser Stelle um, mit Trennstrich.</summary>
    static string Soft(string name) => name.Replace("Wasseraufbereitung", "Wasser\u00ADaufbereitung");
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

    // ---- Für die Prüfung ----

    internal void Pick(Layer? on, int step) { PickLayer(on); if (on == null) _picked = (Tech)step; else _step = (RealmTech)step; Refresh(); }
    /// <summary>Wäre der Inhalt zu groß, zöge er das Fenster auseinander.</summary>
    internal bool Fits => _panel.Size.X <= Window.X + 1 && _panel.Size.Y <= Window.Y + 3 && !_value.Cast<Label>().Any(l => l.Visible && l.GetLineCount() > 2) && _chips.All(c => c.Fits);
    internal (Vector2 Size, int Lines) Extent => (_panel.Size, _value.Cast<Label>().Where(l => l.Visible).Select(l => l.GetLineCount()).DefaultIfEmpty().Max());
    internal int EffectLines => _effect.GetLineCount();
    /// <summary>Steht da eine Zahl, die sich ändert, oder ein neues Gebäude?</summary>
    internal bool Says => _page is { } p && p.Values.Length + p.Pieces.Length > 0;

    // ---- Inhalt ----

    void Refresh()
    {
        _seen = Payable;
        ShowLayers();
        if (_on is { } layer) { ShowRealm(layer); return; }
        _points.Text = $"{Sim.Points:N0}";
        double rate = Sim.StudyPerMinute;
        _rate.Text = rate >= 0.5 ? T($"+{rate:N0} pro Minute") : "";
        for (int i = 0; i < Kinds.Length; i++)
        {
            int have = Sim.ProbesOf((Probe)i);
            _probes[i].Text = $"{have:N0}";
            // Eine Sorte erscheint, wenn man sie hat oder eine sichtbare Richtung sie braucht
            _probes[i].GetParent<Control>().Visible = have > 0 || Enum.GetValues<Branch>().Any(b => ResearchTree.ProbeOf(b) == (Probe)i && Sim.IsVisible(b));
        }
        foreach (var (branch, title) in _titles) title.Visible = Sim.IsVisible(branch);
        foreach (var (info, n) in _nodes) n.Show(Sim.StateOf(info.Tech), info.Tech == _picked, info.Ready ? Paid(Sim.Points, info.Points, Sim.ProbesOf(info.Kind), info.Probes) : 0, Sim.Knows(info.Tech) ? T("Erforscht") : !info.Ready ? info.Elsewhere : PriceOf(info.Points, info.Kind, info.Probes));
        _tree.Show((int)_picked, Sim.LabKw > 0);
        ShowPicked();
    }

    static double Paid(long points, long need, int probes, int needProbes) => Math.Min(1, Math.Min((double)points / Math.Max(1, need), needProbes == 0 ? 1 : (double)probes / needProbes));
    /// <summary>„1.500 Punkte, 30 rote Proben“</summary>
    static string PriceOf(long points, Probe kind, int probes) => probes == 0 ? T($"{points:N0} Punkte") : T($"{points:N0} Punkte, {probes:N0} {Lower(T(Kinds[(int)kind].name))}");
    static string Lower(string word) => char.ToLower(word[0]) + word[1..];

    void ShowPicked()
    {
        var t = ResearchTree.Of(_picked);
        var state = Sim.StateOf(_picked);
        var kind = Kinds[(int)t.Kind];
        ShowPage(null, (int)_picked, state, () => PageOf(t.Tech));
        _book.Visible = state != TechState.Dark && Lexicon.Open(Sim, Lexicon.About(_picked)) != null;
        bool priced = state != TechState.Done && t.Ready;
        _costs.Visible = priced;
        _pointCost.Show("forschungspunkte", T("Forschungspunkte"), Sim.Points, priced ? t.Points : 0);
        _probeCost.Show(kind.picture, T(kind.name), Sim.ProbesOf(t.Kind), priced ? t.Probes : 0);
        bool none = Sim.Points < t.Points && Sim.StudyPerMinute == 0; // Punkte fehlen, und es kommen auch aus anderen Regionen keine
        _note.Text = state == TechState.Done ? "" : !t.Ready ? t.Elsewhere : state != TechState.Open ? ""
            : none && Sim.Labs.Count == 0 ? T("Forschungspunkte kommen aus Laboren. Du findest sie im Baukatalog.")
            : Join(none && Sim.LabKw == 0 ? T("Deine Labore stehen gerade still.") : Wait(Sim.MinutesUntil(t.Tech)),
                Sim.ProbesOf(t.Kind) < t.Probes ? T($"{T(kind.name)} kommen aus {T(kind.from)}, mit Vertrag doppelt so schnell.")
                : t.Branch == Branch.Bots && Sim.HelperLevel == 0 ? T("Wirkt, sobald du Gehilfen hast.") : "");
        _note.Visible = _note.Text != "";
        _do.Text = state == TechState.Done ? T("Erforscht") : T("Erforschen");
        _do.Disabled = !Sim.CanResearch(_picked);
    }
    static string Join(string a, string b) => $"{a} {b}".Trim();
}
