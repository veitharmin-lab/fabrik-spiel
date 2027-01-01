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
    Label _money = null!, _income = null!, _pocket = null!, _power = null!, _cities = null!, _stats = null!, _hints = null!;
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

        var info = Panel(root, Control.LayoutPreset.TopLeft);
        info.AddThemeConstantOverride("separation", 0);
        _money = new Label { ThemeTypeVariation = UiTheme.Money };
        Readout(info, () => OpenOverview(Overview.Page.Money), _money, _income = new Label());
        Readout(info, () => OpenOverview(Overview.Page.Resources), _pocket = new Label());
        Readout(info, () => OpenOverview(Overview.Page.Power), _power = new Label());
        Readout(info, () => OpenOverview(Overview.Page.Cities), _cities = new Label());
        Readout(info, ToggleContracts, _alarm = new Label());
        _alarm.AddThemeColorOverride("font_color", Chart.Warning);
        BuildFinale(info);
        Readout(info, null, _stats = new Label());
        _infoPanel = (Control)info.GetParent().GetParent();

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
        var menu = MakeButton(new Vector2(52, 40));
        menu.Icon = UiTheme.Picture("zeichen_einstellungen");
        menu.IconAlignment = HorizontalAlignment.Center;
        menu.Pressed += OpenMenu;
        cornerRow.AddChild(menu);
        _corner = (Control)corner.GetParent().GetParent();
        _news = Dot(open); // kleiner Punkt: neues Angebot

        BuildUpgrades(root);
        BuildCatalog(root);
        BuildBar(root);
        root.AddChild(_contracts = new ContractsWindow { Game = () => Main.Sim, Closed = () => _contracts.Visible = false });
        root.AddChild(_research = new ResearchWindow { Main = Main, Closed = () => _research.Visible = false });
        root.AddChild(_overview = new Overview { Main = Main, Closed = () => _overview.Visible = false });
        root.AddChild(_regions = new RegionsWindow { Main = Main, Closed = () => _regions.Visible = false });
        root.AddChild(_detail = new DetailPanel { Closed = () => ShowDetail(null), Visible = false });
        root.AddChild(_tip = new TipCard());
        _menu = new SettingsPanel { Main = Main };
        root.AddChild(_menu); // zuletzt, liegt über allem
    }

    /// <summary>Ein Stück der Anzeige oben links. Führt ein Klick irgendwohin, wird es unter der Maus heller.</summary>
    void Readout(Control parent, Action? click, params Label[] labels)
    {
        var field = new PanelContainer();
        void Light(bool on) => field.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = on ? new("3b4853") : new(0, 0, 0, 0), ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 1, ContentMarginBottom = 2 });
        Light(false);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        field.AddChild(box);
        foreach (var l in labels) box.AddChild(l);
        parent.AddChild(field);
        if (click == null) return;
        field.MouseEntered += () => Light(true);
        field.MouseExited += () => Light(false);
        field.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) click(); };
    }

    /// <summary>Schreibt, was es gerade gibt, untereinander. Ohne Zeilen verschwindet das Stück.</summary>
    static void Lines(Label label, params string?[] lines)
    {
        label.Text = string.Join('\n', lines.Where(l => l != null));
        label.GetParent().GetParent<Control>().Visible = label.Text != "";
    }

    public void OpenOverview(Overview.Page page) { _upgradesOpen = _catalogOpen = _contracts.Visible = _research.Visible = _regions.Visible = false; _overview.Toggle(page); }

    /// <summary>Solange es noch kein Angebot gab, passiert nichts.</summary>
    public void ToggleContracts() { _contracts.Toggle(); if (_contracts.Visible) _upgradesOpen = _catalogOpen = _overview.Visible = _research.Visible = _regions.Visible = false; }

    /// <summary>Gleich bei den Konkurrenten, egal was zuletzt offen war.</summary>
    public void OpenRivals() { if (!_contracts.Visible) ToggleContracts(); _contracts.ShowRivals(); }

    /// <summary>Solange man kein Labor bauen kann, passiert nichts.</summary>
    public void ToggleResearch() { _research.Toggle(); if (_research.Visible) _upgradesOpen = _catalogOpen = _overview.Visible = _contracts.Visible = _regions.Visible = false; }

    /// <summary>Alle Texte, in denen Tasten vorkommen.</summary>
    void WriteKeys()
    {
        static string K(Act a) => Settings.Label(a);
        var walk = new[] { K(Act.Up), K(Act.Left), K(Act.Down), K(Act.Right) };
        string keys = string.Join(Array.TrueForAll(walk, k => k.Length == 1) ? "" : ", ", walk);
        if (new[] { Act.Up, Act.Left, Act.Down, Act.Right }.All(a => Settings.KeyOf(a) is Key.Up or Key.Left or Key.Down or Key.Right)) keys = T("Pfeiltasten");
        _hints.Text = T($"{keys} laufen  |  Linksklick Kohle schaufeln  |  Rechtsklick abreißen  |  {K(Act.Rotate)} drehen  |  {K(Act.PutAway)} weglegen  |  Mausrad Zoom  |  {K(Act.Catalog)} Bauen  |  {K(Act.Pause)} Pause  |  Esc Menü");
        _openUpgrades.Text = T($"[{K(Act.Upgrades)}] Upgrades");
        _openContracts.Text = T($"[{K(Act.Contracts)}] Verträge");
        _openResearch.Text = T($"[{K(Act.Research)}] Forschung");
        foreach (var (label, act) in _keyLabels) label.Text = K(act);
    }

    public bool MenuOpen => _menu.Visible;
    public void OpenMenu() => _menu.Open();
    /// <summary>Schließt, was offen ist, das Menü zuerst. Wahr, wenn etwas offen war.</summary>
    public bool CloseWindow()
    {
        if (_menu.Visible) { _menu.Close(); return true; }
        if (_contracts.Visible) { _contracts.Visible = false; return true; }
        if (_research.Visible) { _research.Visible = false; return true; }
        if (_overview.Visible) { _overview.Visible = false; return true; }
        if (_regions.Visible) { _regions.Visible = false; return true; }
        if (Detail != null) { ShowDetail(null); return true; }
        bool was = _upgradePanel.Visible || _catalogOpen; _upgradesOpen = _catalogOpen = false; return was;
    }

    /// <summary>Die Oberfläche hat eigene Einheiten, je nach eingestellter Größe.</summary>
    Vector2 Mouse => Main.MouseScreen / Scale;

    internal Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;
    internal string TipText => string.Join(", ", _tip.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text)); // nur für Prüfläufe

    internal Rect2 SlotRect(int slot) => _slots[slot].GetGlobalRect();
    internal bool BarFits => _toolBar.GetGlobalRect() is var r && r.Position.X >= 0 && r.End.X <= _root.Size.X;

    /// <summary>Alles, was gerade über der Welt liegt, in Einheiten der Oberfläche.</summary>
    internal IEnumerable<Rect2> Panels => _root.GetChildren().OfType<PanelContainer>().Where(p => p.Visible && p != _tip).Select(p => p.GetGlobalRect());

    /// <summary>Liegt an dieser Stelle eine Leiste über der Welt?</summary>
    public bool Covers(Vector2 at)
    {
        if (_menu.Visible || _contracts.Visible || _research.Visible || _regions.Visible) return true;
        at /= Scale;
        foreach (var c in _root.GetChildren())
            if (c is PanelContainer { Visible: true } p and not TipCard && p.GetGlobalRect().HasPoint(at)) return true;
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

    /// <summary>Was die Kraftwerke noch übrig haben. Steht eine Stadt deshalb still, sagt die Zeile, woran es liegt: an zu wenig Strom oder an zu schwachen Kabeln.</summary>
    static string? Spare(World sim)
    {
        int open = 0, stuck = 0, waiting = 0; // unfertige Städte am Netz, davon hinter vollen Kabeln, davon ohne freien Strom
        foreach (var c in sim.Cities)
            if (c is { Connected: true, Complete: false }) { open++; if (WorldView.StuckOnCables(c)) stuck++; else if (c.Limit == CityLimit.NoSpare) waiting++; }
        return sim.FreeKw < PowerRules.HouseKw ? waiting > 0 ? T("Nichts mehr frei, zum Wachsen fehlt Strom") : null
            : open > 0 && stuck == open ? T($"Noch frei: {Units.Power(sim.FreeKw)}, passt nicht durch die Kabel") : T($"Noch frei: {Units.Power(sim.FreeKw)}");
    }

    public override void _Process(double delta)
    {
        var sim = Main.Sim;
        Scale = Vector2.One * (Settings.UiScale / 100f);
        _root.Size = GetViewport().GetVisibleRect().Size / Scale;
        if (_texts != Settings.Version) { _texts = Settings.Version; WriteKeys(); }
        _money.Text = T($"{sim.Money:N0} $");
        _moneyGlow = Mathf.Max(0, _moneyGlow - (float)delta * 1.6f);
        _money.AddThemeColorOverride("font_color", UiTheme.Text.Lerp(MoneyBackColor, _moneyGlow));
        int removals = 0;
        foreach (var o in sim.Orders) if (o.Type == OrderType.Remove) removals++;
        // Wohin der Strom geht: Kraftwerke = eigene Fabrik + Stadt
        _income.Text = T($"{sim.IncomePerMinute:N0} $ pro Minute");
        _pocket.Text = T($"Rucksack: {Units.Filled(sim.Player.Pocket, CrewRules.PocketSize)} Kohle");
        bool others = sim.Plants.Count + sim.Turbines.Count + sim.Inverters.Count + sim.Stores.Count > 0; // ist Öl die einzige Quelle, steht die Summe schon bei ihm
        Lines(_power,
            sim.PlantsKw > 0 && sim.FactoryKw > 0 && (others || sim.Burners.Count == 0) ? T($"{(sim.Turbines.Count + sim.Inverters.Count + sim.SandStores.Count + sim.Burners.Count > 0 ? T("Alle Quellen") : T("Kraftwerke"))} liefern {Units.Power(sim.PlantsKw)}") : null,
            sim.Turbines.Count > 0 ? WindRules.IsCalm(sim.WindPercent) ? T($"Flaute, Windräder: {Units.Power(sim.WindKw)}") : T($"Windräder: {Units.Power(sim.WindKw)} bei {sim.WindPercent} % Wind") : null,
            sim.Inverters.Count > 0 ? sim.SunArc == 0 ? T("Solarmodule: Nacht") : T($"Solarmodule: {Units.Power(sim.SunKw)} bei {SunNow(sim)} % Sonne") : null,
            sim.Burners.Count > 0 ? $"{(sim.Burners.All(b => b.Kind == EntityKind.OilPlant) ? T("Ölkraftwerke") : T("Öl und Diesel"))}: {Units.Power(sim.OilKw + sim.DieselKw)}" : null,
            sim.Stores.Count > 0 ? $"{(sim.SandStores.Count == 0 ? T("Batterien") : sim.Batteries.Count == 0 ? T("Sandspeicher", "viele") : T("Speicher"))}: {AllStored(sim.Stores)}" : null,
            sim.FactoryNeedKw > 0 ? T($"Eigene Fabrik: {Units.Power(sim.FactoryKw, sim.FactoryNeedKw)}") : null,
            sim.LabKw > 0 ? T($"Labore: {Units.Power(sim.LabKw)}") : null,
            sim.LossKw * 20 >= sim.PlantsKw && sim.LossKw > 0 ? T($"Verlust in Kabeln: {Units.Power(sim.LossKw)}") : null, // erst ab 5 %, vorher ist er unwichtig
            sim.EnergySold > 0 ? Spare(sim) : null,
            World.IncomeAt(sim.SurplusKw, PowerRules.SurplusPrice) is >= 5 and var rest ? T($"Übriger Strom: +{rest:N0} $ pro Minute") : null);
        int done = sim.Cities.Count(c => c.Complete);
        Lines(_cities,
            sim.EnergySold > 0 ? $"{(sim.Cities.Count(c => c.Connected) > 1 ? T("Städte") : T("Stadt"))}: {Units.Power(sim.SuppliedKw, sim.DemandKw)}" : null,
            done == 0 ? null : done == 1 ? T("Eine Stadt ist fertig gebaut und hell") : T($"{done} Städte sind fertig gebaut und hell"));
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
        Lines(_stats, plans > 0 ? T($"Noch zu bauen: {plans:N0}{(sim.OutOfMoney ? T(", wartet auf Geld") : Waits(sim) is { } big ? T($", wartet auf {Catalog.Piece(big, 2)}") : "")}") : null, removals > 0 ? T($"Vorgemerkter Abriss: {removals:N0}") : null, Main.Paused ? T("PAUSE") : null);
        if (HideForMap()) return;
        // Spät im Spiel reichte die Liste bei großer Schrift bis unter die Bauleiste. Dann rücken die Zeilen zusammen
        int gaps = new[] { _power, _cities, _alarm, _stats }.Sum(l => l.Text.Count(c => c == '\n'));
        float whole = _infoPanel.GetCombinedMinimumSize().Y + (_infoPanel.Theme != null ? gaps * Saved : 0);
        _infoPanel.Theme = _infoPanel.Position.Y + whole > _toolBar.Position.Y - 8 ? Dense : null;
        if (_infoPanel.Size.Y > _infoPanel.GetCombinedMinimumSize().Y) _infoPanel.Size = new Vector2(_infoPanel.Size.X, 0); // Zeilen fallen auch wieder weg
        int slot = Main.IsFar || _dragging || Covered(Mouse) ? -1 : SlotAt(Mouse);
        var shown = slot >= 0 && !_overview.Visible && !_contracts.Visible && !_research.Visible && !_regions.Visible && sim.Bar[slot] != World.Empty ? sim.Bar[slot] : (EntityKind?)null; // Maus auf der Bauleiste
        _tip.Show(MenuOpen || _overview.Visible || _contracts.Visible || _research.Visible || _regions.Visible ? default : shown is { } k ? Plain(SlotTip(k)) : Covers(Main.MouseScreen) ? default : Main.Tool == Tool.None || Main.IsFar ? Main.Pointed == null && !Main.IsFar ? GroundTip() : TipFor(Main.Pointed) : Plain(PreviewTip()));
        static TipCard.Content Plain(string text) => text.Split('\n', 2) is [var first, var rest] ? new(first, rest) : new(text); // erste Zeile hell, der Rest gedämpft
        _tip.Size = _tip.GetCombinedMinimumSize();
        var at = Mouse + new Vector2(20, 16);
        var room = _root.Size - _tip.Size;
        if (shown != null) at = new Vector2(_slots[slot].GlobalPosition.X, _toolBar.GlobalPosition.Y - _tip.Size.Y - 8);
        else if (!Main.IsFar && Main.KindOf(Main.Tool) != null) at.Y = Mouse.Y - _tip.Size.Y - 60; // über der Bauvorschau
        else if (Main.Tool == Tool.None && Main.Pointed is Miner or Mill or Plant or Works { Spec.HasChute: true } or IPiped && Main.Pointed!.Dir != Dir.North) at.Y = Mouse.Y - _tip.Size.Y - 14; // der Pfeil am Ausgang bleibt frei
        if (at.X > room.X) at.X = Mouse.X - 12 - _tip.Size.X; // am rechten Rand links neben die Maus
        _tip.Position = at.Clamp(Vector2.Zero, room.Max(Vector2.Zero));

        UpdateUpgrades();
        UpdateDetail();
        UpdateBar();
        // Was halb hinter einem Fenster läge, verschwindet so lange ganz und nimmt dann auch keinen Klick mehr
        bool full = _contracts.Visible || _research.Visible || _regions.Visible;
        bool Free(Control c) => !full && !Behind(_overview, c);
        _infoPanel.Visible = Free(_infoPanel);
        _corner.Visible = Free(_corner) && !_upgradePanel.Visible && !Behind(_catalog, _corner);
        _toolBar.Visible = Free(_toolBar) && !Main.IsFar && !Behind(_detail, _toolBar); // gebaut wird nur nah dran
        _infoPanel.Modulate = new Color(1, 1, 1, FactoryShare);
    }

    const int Saved = 5; // so viel wird jede Zeile niedriger
    static readonly Theme Dense = DenseLines();
    static Theme DenseLines() { var t = new Theme(); t.SetConstant("line_spacing", "Label", ThemeDB.GetDefaultTheme().GetConstant("line_spacing", "Label") - Saved); return t; }

    static bool Behind(Control window, Control c) => window.Visible && window.GetRect().Intersects(c.GetRect());

    /// <summary>Erz im Boden, solange nichts darauf steht. Kohle kennt jeder.</summary>
    TipCard.Content GroundTip()
    {
        var ore = Main.Sim.OreAt(Main.Hover.X, Main.Hover.Y);
        return ore is ItemType.None or ItemType.Coal || Main.Sim.At(Main.Hover.X, Main.Hover.Y) != null ? default : new(Catalog.Of(ore).Name, ore == ItemType.Oil && Main.Sim.Knows(Tech.Oil) ? OilHere(Main.Hover) : Main.Sim.Digs(ore) ? "" : T("noch nicht zu gebrauchen"));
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

    /// <summary>Name, Preis und Werte zu einem Platz der Leiste.</summary>
    internal string SlotTip(EntityKind k)
    {
        string text = $"{Catalog.Of(k).Name}, {PriceOf(k)}";
        foreach (var (word, value) in Catalog.Facts(Main.Sim, k)) text += $"\n{Up(word)} {value}";
        return text;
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
            if (sim.OrderAt(at.X, at.Y) is { Site: > 0 } part) return sim.Orders.Any(q => q != part && q.Site == part.Site) ? T("ganzen Bauplan zurücknehmen") : T("Planung zurücknehmen");
            if (sim.OrderAt(at.X, at.Y) is { } o) return o.Type == OrderType.Build ? T($"+{sim.RefundOf(o.Kind):N0} $") : "";
            if (Main.DemolishTarget is not { } e || !World.CanRemove(e)) return "";
            if (World.NeedsPiece(e.Kind)) return T($"{Catalog.Piece(e.Kind)} zurück ins Lager");
            int coal = World.CoalIn(e);
            return T($"+{sim.RefundOf(e.Kind):N0} $") + (coal > 0 ? T($"\n{Units.Mass(coal)} Kohle gehen verloren") : "") + (sim.Wet && e is Plant { NeedsWater: false } ? T("\nneu gebaut braucht es Wasser") : "");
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
            EntityKind.WellPump or EntityKind.ShorePump or EntityKind.Booster => WaterPreview(kind, at),
            EntityKind.Mill => T($"bis {Units.Rate(sim.MillRate)} Kohlenstaub{pole}"),
            EntityKind.Freight => T($"nimmt Teile von hinten{pole}"),
            EntityKind.Plant or EntityKind.Plant2 => T($"bis {Units.Rate(sim.MaxRateOf(kind, ItemType.Coal))} Kohle") + (sim.Wet ? "\n" + T($"und {Catalog.Thirst(kind)}") : ""),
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

    string PolePreview(Vector2I at)
    {
        var all = Main.Sim.InPoleReach(at.X, at.Y).ToList();
        var words = new List<string>();
        void Add(Func<Entity, bool> which, string one, string many, bool always = false) { int n = all.Count(which); if (n > 0 || always) words.Add($"{n} {Low(n == 1 ? one : many)}"); }
        Add(e => e is Miner, T("Mine"), T("Minen"), true); Add(e => e is Mill, T("Mühle"), T("Mühlen")); Add(e => e is Works, T("Fabrik"), T("Fabriken")); Add(e => e is Lab, T("Labor"), T("Labore")); Add(e => e is FreightYard, T("Bahnhof"), T("Bahnhöfe"));
        Add(e => e is Turbine, T("Windrad"), T("Windräder")); Add(e => e is Battery, T("Batterie"), T("Batterien")); Add(e => e is Inverter, T("Wechselrichter"), T("Wechselrichter", "viele")); Add(e => e is SandStore, T("Sandspeicher"), T("Sandspeicher", "viele")); Add(e => e is SunTower, T("Sonnenturm"), T("Sonnentürme")); Add(e => e is Pump, T("Tiefpumpe"), T("Tiefpumpen")); Add(e => e is Refiner or Injector, T("Ölanlage"), T("Ölanlagen")); Add(e => e is WaterPump, T("Wasserpumpe"), T("Wasserpumpen")); Add(e => e is Booster, T("Druckstation"), T("Druckstationen")); Add(e => e is Plant or Burner, T("Kraftwerk"), T("Kraftwerke"), true);
        return T($"{string.Join(", ", words)} im Umkreis");
    }
}
