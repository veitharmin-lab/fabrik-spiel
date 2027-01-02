using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Geldanzeige, Bauleiste, Upgrades und Zahlen am Mauszeiger.</summary>
public partial class Hud : CanvasLayer
{
    public required Main Main;
    Label _stats = null!, _hints = null!;
    Control _root = null!, _infoPanel = null!, _corner = null!, _toolBar = null!;
    Button _openUpgrades = null!;
    SettingsPanel _menu = null!;
    Overview _overview = null!;
    ContractsWindow _contracts = null!;
    Button _openContracts = null!, _openResearch = null!;
    ResearchWindow _research = null!;
    ColorRect _researchNews = null!;
    ColorRect _contractNews = null!;
    Label _alarm = null!;
    int _texts = -1; // Stand der Tastenbelegung in den Texten

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Shared };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _root = root;

        BuildTop(root);

        var open = MakeButton(new Vector2(190, 40));
        open.Icon = UiTheme.Picture("zeichen_upgrades");
        open.Pressed += ToggleUpgrades;
        var corner = Panel(root, Control.LayoutPreset.TopRight);
        var cornerRow = new HBoxContainer();
        corner.AddChild(cornerRow);
        _openContracts = MakeButton(new Vector2(150, 40));
        _openContracts.Pressed += ToggleContracts;
        cornerRow.AddChild(_openContracts);
        _contractNews = Dot(_openContracts);
        _openResearch = MakeButton(new Vector2(150, 40));
        _openResearch.Pressed += ToggleResearch;
        cornerRow.AddChild(_openResearch);
        _researchNews = Dot(_openResearch);
        cornerRow.AddChild(open);
        _openUpgrades = open;
        var book = LexiconWindow.BookButton(ToggleLexicon);
        cornerRow.AddChild(book);
        var menu = MakeButton(new Vector2(52, 40));
        menu.Icon = UiTheme.Picture("zeichen_einstellungen");
        menu.IconAlignment = HorizontalAlignment.Center;
        menu.Pressed += OpenMenu;
        cornerRow.AddChild(menu);
        _corner = (Control)corner.GetParent().GetParent();
        _news = Dot(open); // kleiner Punkt: neues Angebot
        _cornerButtons = [(_openContracts, "zeichen_vertrag", Act.Contracts, 150), (_openResearch, "zeichen_forschung", Act.Research, 150), (open, "zeichen_upgrades", Act.Upgrades, 190)];

        BuildUpgrades(root);
        BuildCatalog(root);
        BuildBar(root);
        root.AddChild(_contracts = new ContractsWindow { Game = () => Main.Sim, Closed = () => _contracts.Visible = false, Read = () => ReadAbout("vertraege"), Paused = () => Main.Halted });
        root.AddChild(_research = new ResearchWindow { Main = Main, Closed = () => _research.Visible = false });
        root.AddChild(_overview = new Overview { Main = Main, Closed = () => _overview.Visible = false });
        root.AddChild(_regions = new RegionsWindow { Main = Main, Closed = () => _regions.Visible = false });
        root.AddChild(_lexicon = new LexiconWindow { Game = () => Main.Sim, Closed = CloseLexicon });
        root.AddChild(_detail = new DetailPanel { Closed = () => ShowDetail(null), Read = ReadAbout, Visible = false });
        root.AddChild(_views = new ViewsPanel { Game = () => Main.Sim, Closed = () => _views.Visible = false });
        root.AddChild(_card = new ReadoutCard());
        root.AddChild(_tip = new TipCard());
        _menu = new SettingsPanel { Main = Main };
        root.AddChild(_menu); // zuletzt, liegt über allem
        BuildWindows();
    }

    /// <summary>Ein Stück der Anzeige oben. Führt ein Klick irgendwohin, wird es unter der Maus heller.</summary>
    static PanelContainer Readout(Control parent, Action? click, params Control[] parts)
    {
        var field = new PanelContainer();
        void Light(bool on) => field.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = on ? new("3b4853") : new(0, 0, 0, 0), ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 1, ContentMarginBottom = 2 });
        Light(false);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        field.AddChild(box);
        foreach (var p in parts) box.AddChild(p);
        parent.AddChild(field);
        if (click == null) return field;
        field.MouseEntered += () => Light(true);
        field.MouseExited += () => Light(false);
        field.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) click(); };
        return field;
    }

    /// <summary>Schreibt, was es gerade gibt, untereinander. Ohne Zeilen verschwindet das Stück.</summary>
    static void Lines(Label label, params string?[] lines)
    {
        label.Text = string.Join('\n', lines.Where(l => l != null));
        label.GetParent().GetParent<Control>().Visible = label.Text != "";
    }

    public void OpenOverview(Overview.Page page) => _overview.Toggle(page);

    /// <summary>Solange es noch kein Angebot gab, passiert nichts.</summary>
    public void ToggleContracts() => _contracts.Toggle();

    /// <summary>Gleich bei den Konkurrenten, egal was zuletzt offen war.</summary>
    public void OpenRivals() { if (!_contracts.Visible) ToggleContracts(); _contracts.ShowRivals(); }

    /// <summary>Solange man kein Labor bauen kann, passiert nichts.</summary>
    public void ToggleResearch() => _research.Toggle();

    /// <summary>Alle Texte, in denen Tasten vorkommen.</summary>
    void WriteKeys()
    {
        static string K(Act a) => Settings.Label(a);
        var walk = new[] { K(Act.Up), K(Act.Left), K(Act.Down), K(Act.Right) };
        string keys = string.Join(Array.TrueForAll(walk, k => k.Length == 1) ? "" : ", ", walk);
        if (new[] { Act.Up, Act.Left, Act.Down, Act.Right }.All(a => Settings.KeyOf(a) is Key.Up or Key.Left or Key.Down or Key.Right)) keys = T("Pfeiltasten");
        _hints.Text = T($"{keys} laufen  |  Linksklick Kohle schaufeln  |  Rechtsklick abreißen  |  {K(Act.Rotate)} drehen  |  {K(Act.PutAway)} weglegen  |  Mausrad Zoom  |  {K(Act.Catalog)} Bauen  |  {K(Act.Pause)} Pause  |  Esc Menü");
        bool brief = _cornerShort == true;
        _openUpgrades.Text = brief ? K(Act.Upgrades) : T($"[{K(Act.Upgrades)}] Upgrades");
        _openContracts.Text = brief ? K(Act.Contracts) : T($"[{K(Act.Contracts)}] Verträge");
        _openResearch.Text = brief ? K(Act.Research) : T($"[{K(Act.Research)}] Forschung");
        foreach (var (label, act) in _keyLabels) label.Text = K(act);
    }

    /// <summary>Die Oberfläche hat eigene Einheiten, je nach eingestellter Größe.</summary>
    Vector2 Mouse => Main.MouseScreen / Scale;

    internal Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;
    internal string TipText => string.Join(", ", _tip.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text)); // nur für Prüfläufe

    internal Rect2 SlotRect(int slot) => _slots[slot].GetGlobalRect();
    internal bool BarFits => _toolBar.GetGlobalRect() is var r && r.Position.X >= 0 && r.End.X <= _root.Size.X;

    /// <summary>Alles, was gerade über der Welt liegt, in Einheiten der Oberfläche.</summary>
    internal IEnumerable<Rect2> Panels => _root.GetChildren().OfType<PanelContainer>().Where(p => p.Visible && p != _tip && p != _card).Select(p => p.GetGlobalRect());

    /// <summary>Liegt an dieser Stelle eine Leiste über der Welt?</summary>
    public bool Covers(Vector2 at)
    {
        if (_menu.Visible || AnyOpen(Room.Full)) return true;
        at /= Scale;
        foreach (var c in _root.GetChildren())
            if (c is PanelContainer { Visible: true } p and not (TipCard or ReadoutCard) && p.GetGlobalRect().HasPoint(at)) return true;
        return false;
    }

    static VBoxContainer Panel(Control root, Control.LayoutPreset preset)
    {
        var panel = new PanelContainer();
        root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize, 12);
        panel.GrowHorizontal = preset switch
        {
            Control.LayoutPreset.TopRight => Control.GrowDirection.Begin,
            Control.LayoutPreset.CenterBottom => Control.GrowDirection.Both,
            _ => Control.GrowDirection.End,
        };
        if (preset is Control.LayoutPreset.CenterBottom or Control.LayoutPreset.BottomLeft) panel.GrowVertical = Control.GrowDirection.Begin;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 2);
        panel.AddChild(margin);
        var box = new VBoxContainer();
        margin.AddChild(box);
        return box;
    }

    /// <summary>Titelzeile eines Fensters mit Knopf zum Schließen.</summary>
    internal static HBoxContainer Head(string title, Action close)
    {
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = title, ThemeTypeVariation = UiTheme.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var b = MakeButton(new Vector2(44, 40));
        b.Icon = UiTheme.Picture("zeichen_schliessen");
        b.IconAlignment = HorizontalAlignment.Center;
        b.Pressed += close;
        head.AddChild(b);
        return head;
    }

    internal static Button MakeButton(Vector2 size) => new() { CustomMinimumSize = size, FocusMode = Control.FocusModeEnum.None };

    public override void _Process(double delta)
    {
        var sim = Main.Sim;
        KeepOne();
        Scale = Vector2.One * (Settings.UiScale / 100f);
        _root.Size = GetViewport().GetVisibleRect().Size / Scale;
        if (_texts != Settings.Version) { _texts = Settings.Version; WriteKeys(); }
        int removals = 0;
        foreach (var o in sim.Orders) if (o.Type == OrderType.Remove) removals++;
        // Nur wenn wirklich etwas ausfällt
        var lacking = sim.Cities.Where(c => c.Contract is { Lacking: true }).ToList();
        int more = lacking.Count > 3 ? lacking.Count - 2 : 0; // fällt alles auf einmal aus, wäre die Liste länger als das Bild
        Lines(_alarm, [.. lacking.Take(lacking.Count - more).Select(c => T($"Vertrag {c.Name}: es fehlen {Units.Power(c.Contract!.Kw - c.Contract.SuppliedKw)}")), more > 0 ? T($"und bei {more} weiteren Verträgen") : null]);
        _openContracts.Visible = _contracts.Available;
        PlaceDot(_contractNews, _contracts.AnyNews);
        _contractNews.Color = _contracts.Urgent ? Chart.Warning : UiTheme.Text;
        _openResearch.Visible = sim.LabsFree;
        PlaceDot(_researchNews, _research.News);
        UpdateFinale((float)delta);
        int plans = sim.Orders.Count - removals;
        Lines(_stats, plans > 0 ? T($"Noch zu bauen: {plans:N0}{(sim.OutOfMoney ? T(", wartet auf Geld") : Waits(sim) is { } big ? T($", wartet auf {Catalog.Piece(big, 2)}") : sim.Orders.All(o => o.Type == OrderType.Remove || sim.Mixes(o)) ? T(", wartet, weil sich sonst zwei Stoffe mischen") : "")}") : null, removals > 0 ? T($"Vorgemerkter Abriss: {removals:N0}") : null, Main.Paused ? T("PAUSE") : null);
        _stats.AddThemeColorOverride("font_color", Main.Paused ? UiTheme.Bright : UiTheme.Muted);
        UpdateTop(sim, (float)delta);
        UpdateClearing();
        if (HideForMap()) return;
        int slot = Main.IsFar || _dragging || Covered(Mouse) ? -1 : SlotAt(Mouse);
        var shown = slot >= 0 && !BigOpen && sim.Bar[slot] != World.Empty ? sim.Bar[slot] : (EntityKind?)null; // Maus auf der Bauleiste
        int set = Main.IsFar || _dragging || Covered(Mouse) ? -1 : SetAt(Mouse);
        _tip.Show(WindowOpen ? default : shown is { } k ? Plain(SlotTip(k)) : set >= 0 ? Plain(SetTip(set)) : Covers(Main.MouseScreen) ? default : Main.Tool == Tool.None || Main.IsFar ? Main.Pointed == null ? GroundTip() : TipFor(Main.Pointed) : Plain(Main.View.RemoteTip((PreviewTip() + Main.View.AirTip).TrimStart('\n'))));
        static TipCard.Content Plain(string text) => text.Split('\n', 2) is [var first, var rest] ? new(first, rest) : new(text); // erste Zeile hell, der Rest gedämpft
        _tip.Size = _tip.GetCombinedMinimumSize();
        var at = Mouse + new Vector2(20, 16);
        var room = _root.Size - _tip.Size;
        if (shown != null) at = new Vector2(_slots[slot].GlobalPosition.X, _toolBar.GlobalPosition.Y - _tip.Size.Y - 8);
        else if (!Main.IsFar && Main.KindOf(Main.Tool) is { } held) // über der Bauvorschau und über den Schildern an ihren Anschlüssen
            at.Y = Math.Min(Mouse.Y - 60, Main.View.OverPorts(held) is > 0 and var over ? (Main.ToScreen * new Vector2(0, Main.Spot.Y * WorldView.TileH - over)).Y / Scale.Y : Mouse.Y) - _tip.Size.Y;
        else if (Main.Tool == Tool.None && Main.Pointed is Miner or Mill or Plant or Works { Spec.HasChute: true } or IPiped && Main.Pointed!.Dir != Dir.North) at.Y = Mouse.Y - _tip.Size.Y - 14; // der Pfeil am Ausgang bleibt frei
        if (at.X > room.X) at.X = Mouse.X - 12 - _tip.Size.X; // am rechten Rand links neben die Maus
        _tip.Position = at.Clamp(Vector2.Zero, room.Max(Vector2.Zero));

        UpdateUpgrades();
        UpdateDetail();
        UpdateBar();
        _detail.Visible &= !BigOpen;
        _infoPanel.Visible = Clear(_infoPanel);
        FitCorner();
        _corner.Visible = Clear(_corner) && !_upgradePanel.Visible && !Behind(_catalog, _corner);
        _toolBar.Visible = Clear(_toolBar) && !Main.IsFar && !Behind(_detail, _toolBar); // gebaut wird nur nah dran
        _infoPanel.Modulate = new Color(1, 1, 1, FactoryShare);
        _views.Position = new Vector2(12, _infoPanel.GetRect().End.Y + 8).Round();
        if (_views.Visible) _views.Refresh(_toolBar.Position.Y - _views.Position.Y - 8);
        UpdateCard();
    }

    static bool Behind(Control window, Control c) => window.Visible && window.GetRect().Intersects(c.GetRect());

    /// <summary>
    /// Was im Boden liegt, solange nichts darauf steht: nur der Name. Was man damit anfangen kann, sagen Mine und Pumpe in der Hand. Wartet hier etwas Geplantes, weil sich zwei Stoffe
    /// mischen würden, steht das da: Von selbst wird es nie gebaut.
    /// </summary>
    TipCard.Content GroundTip()
    {
        if (OnMap || Main.Traveling) return default;
        if (Main.Sim.OrderAt(Main.Hover.X, Main.Hover.Y) is { } o && Main.Sim.Mixes(o)) return new(Main.View.ClashText(o.X, o.Y, Main.Sim.Clash(o.Kind, o.X, o.Y, o.Dir)!.Value, o));
        if (Main.Sim.OrderAt(Main.Hover.X, Main.Hover.Y) is { } waits && Main.Sim.Spoils(waits) is not Fluid.None and var rest) return new(T($"Hier ist noch {Catalog.Of(rest).Name} in der Leitung"));
        var ore = Main.Sim.OreAt(Main.Hover.X, Main.Hover.Y);
        return ore == ItemType.None || Main.Sim.At(Main.Hover.X, Main.Hover.Y) != null ? default : new(Catalog.Of(ore).Name);
    }

    /// <summary>Sind Windräder oder Batterien geplant, aber keine mehr fertig?</summary>
    static EntityKind? Waits(World w)
    {
        foreach (var o in w.Orders) if (o.Type == OrderType.Build && World.NeedsPiece(o.Kind) && w.PiecesOf(o.Kind) == 0) return o.Kind;
        return null;
    }

    static readonly Color MoneyBackColor = new("9fd08c");
    float _moneyGlow;
    /// <summary>Die Geldanzeige leuchtet kurz auf, wenn ein Abriss Geld zurückbringt.</summary>
    public void MoneyBack() => _moneyGlow = 1;

    /// <summary>Verdeckt der Katalog die Leiste? Bei großer Oberfläche reicht er bis zu ihr hinunter.</summary>
    bool Covered(Vector2 at) => _catalogOpen && _catalog.GetGlobalRect().HasPoint(at);

    /// <summary>Beim Zeigen auf einen Platz der Leiste: Name, Preis und das Wichtigste, was es bringt. Alle Werte stehen im Katalog, alles andere im Lexikon.</summary>
    internal string SlotTip(EntityKind k)
    {
        if (Main.Sim.StateOf(k) != BuildState.Free) return $"{Catalog.Of(k).Name}\n{MissingText(Main.Sim, k)}"; // nach einer Reise
        string text = $"{Catalog.Of(k).Name}, {PriceOf(k)}";
        return Catalog.Facts(Main.Sim, k) is [var (word, value), ..] ? text + $"\n{Up(word)} {value}" : text;
    }

    /// <summary>Windräder und Batterien kosten kein Geld, sondern ein fertiges Stück.</summary>
    string PriceOf(EntityKind k) => World.NeedsPiece(k) ? Main.Sim.PiecesOf(k) is > 0 and var n ? T($"{n:N0} fertig") : T($"{Catalog.Words(k).none} fertig") : T($"{Main.Sim.CostOf(k):N0} $");

    /// <summary>Beim Platzieren: was das Gebäude hier schaffen würde.</summary>
    string PreviewTip()
    {
        var (sim, at) = (Main.Sim, Main.Tool == Tool.Demolish ? Main.Hover : Main.Spot);
        if (Covers(Main.MouseScreen)) return "";
        if (Main.Dragging && Main.KindOf(Main.Tool) is { } many) return AreaPreview(many);
        if (Main.Tool == Tool.Demolish)
        {
            if (Main.Clearing is { } area) return ClearingTip(area);
            if (Main.CancelTarget is { } o) return CancelTip(sim, o);
            if (Main.DemolishTarget is not { } e || !World.CanRemove(e)) return "";
            if (World.NeedsPiece(e.Kind)) return T($"{Catalog.Piece(e.Kind)} zurück ins Lager");
            int coal = World.CoalIn(e);
            return T($"+{sim.RefundOf(e.Kind):N0} $") + (coal > 0 ? T($"\n{Units.Mass(coal)} Kohle gehen verloren") : "");
        }
        if (Main.KindOf(Main.Tool) is not { } kind) return "";
        if (!sim.FitsPlan(kind, at.X, at.Y)) return WhyNot(kind, at);
        string pole = (kind is EntityKind.Miner or EntityKind.Mill or EntityKind.Lab or EntityKind.Freight or EntityKind.SunTower or EntityKind.Pump or EntityKind.Column or EntityKind.Coker or EntityKind.Injector || WorksSpec.Of(kind) != null) && sim.PoleFor(at.X, at.Y, World.SizeOf(kind)) == null ? T("\nkein Strommast in der Nähe") : "";
        if (WorksSpec.Of(kind) != null) return T($"bis {Catalog.Facts(sim, kind)[0].value}{pole}");
        return kind switch
        {
            EntityKind.Miner => $"{Catalog.Flow(sim.OreUnder(at.X, at.Y).Item, sim.MinerRate(sim.OreUnder(at.X, at.Y).Cells))}{pole}",
            EntityKind.Turbine or EntityKind.Turbine2 => TurbinePreview(kind, at),
            EntityKind.Battery => sim.PiecesOf(kind) == 0 ? T("noch keine fertig, nur geplant") : T($"noch {sim.PiecesOf(kind)} fertig"),
            EntityKind.Module or EntityKind.CrystalModule or EntityKind.Inverter or EntityKind.SandStore or EntityKind.Mirror or EntityKind.SunTower => SunPreview(kind, at) + pole,
            EntityKind.Pipe or EntityKind.Tank or EntityKind.Pump or EntityKind.OilPlant or EntityKind.MotorHall or EntityKind.Column or EntityKind.Coker or EntityKind.Injector => OilPreview(kind, at) + pole,
            EntityKind.WellPump or EntityKind.ShorePump or EntityKind.Booster or EntityKind.Purifier => WaterPreview(kind, at),
            EntityKind.Mill => T($"bis {Units.Rate(sim.MillRate)} Kohlenstaub{pole}"),
            EntityKind.Freight => T($"nimmt Teile von hinten{pole}"),
            EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 => T($"bis {Units.Rate(sim.MaxRateOf(kind, ItemType.Coal))} Kohle") + (PlantSpec.Of(kind).DustPercent > 0 ? " " + T($"oder {Units.Rate(sim.MaxRateOf(kind, ItemType.Dust))} Kohlenstaub") : "") + (sim.Wet ? "\n" + T($"und {Catalog.Thirst(sim, kind)}") : ""),
            EntityKind.Belt when Main.Across != null && !Main.Bridging => T("mündet ein"),
            EntityKind.Belt when Main.Across != null => T($"Loslassen: mündet ein\nWeiterziehen: Brücke, {sim.CostOf(EntityKind.Crossing)} $"),
            EntityKind.Belt => T($"bis {Units.Rate(sim.BeltMaxRate)}"),
            EntityKind.Splitter => SplitterPreview(at),
            EntityKind.Crossing => T("zwei Bänder kreuzen sich"),
            EntityKind.Lab => T($"bis {Catalog.Points(sim, 100)} Punkte pro Minute{pole}"),
            EntityKind.Pole => PolePreview(at),
            EntityKind.GridStation or EntityKind.GridTower => Main.View.LineTip(kind, at.X, at.Y),
            _ => "",
        };
    }

    string SplitterPreview(Vector2I at)
    {
        var s = new Splitter(at.X, at.Y, Main.BuildDir);
        int n = 0;
        for (int i = 0; i < Splitter.Ways; i++) if (Main.Sim.LeadsOut(s, i)) n++;
        return n > 1 ? T($"verteilt auf {n} Bänder") : T("verteilt auf bis zu 3 Bänder");
    }

    /// <summary>Wie viel es hier im Schnitt bringt, und ob ein Nachbar Wind wegnimmt.</summary>
    string TurbinePreview(EntityKind kind, Vector2I at)
    {
        var sim = Main.Sim;
        var (yield, steals) = sim.WindPreview(kind, at.X, at.Y); int left = sim.PiecesOf(kind);
        return T($"im Schnitt {Units.Power((double)sim.TurbineKwOf(kind) * yield / 100 * WindRules.MeanPercent / 100)}, {(left == 0 ? T("aber keins fertig") : T($"noch {left} fertig"))}") + (yield < 100 ? T($"\nzu nah am nächsten, nur {yield} % vom Wind") : steals ? T("\nnimmt dem großen daneben Wind weg") : "");
    }

    /// <summary>Welche das sind, zeigen die Rahmen in der Welt.</summary>
    string PolePreview(Vector2I at) => Main.Sim.InPoleReach(at.X, at.Y).Count() is > 0 and var n ? T($"{n} Gebäude im Umkreis") : T("nichts im Umkreis");
}
