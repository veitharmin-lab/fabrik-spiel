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
        root.AddChild(_contracts = new ContractsWindow { Main = Main, Closed = () => _contracts.Visible = false });
        root.AddChild(_research = new ResearchWindow { Main = Main, Closed = () => _research.Visible = false });
        root.AddChild(_overview = new Overview { Main = Main, Closed = () => _overview.Visible = false });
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

    public void OpenOverview(Overview.Page page) { _upgradesOpen = _catalogOpen = _contracts.Visible = _research.Visible = false; _overview.Toggle(page); }

    /// <summary>Solange es noch kein Angebot gab, passiert nichts.</summary>
    public void ToggleContracts() { _contracts.Toggle(); if (_contracts.Visible) _upgradesOpen = _catalogOpen = _overview.Visible = _research.Visible = false; }

    /// <summary>Solange man kein Labor bauen kann, passiert nichts.</summary>
    public void ToggleResearch() { _research.Toggle(); if (_research.Visible) _upgradesOpen = _catalogOpen = _overview.Visible = _contracts.Visible = false; }

    /// <summary>Alle Texte, in denen Tasten vorkommen.</summary>
    void WriteKeys()
    {
        static string K(Act a) => Settings.Label(a);
        var walk = new[] { K(Act.Up), K(Act.Left), K(Act.Down), K(Act.Right) };
        string keys = string.Join(Array.TrueForAll(walk, k => k.Length == 1) ? "" : ", ", walk);
        if (Array.TrueForAll(walk, k => k.StartsWith("Pfeil"))) keys = "Pfeiltasten";
        _hints.Text = $"{keys} laufen  |  {K(Act.PutAway)} weglegen  |  {K(Act.Rotate)} drehen  |  {K(Act.Helpers)} Bots schicken  |  Rechtsklick abreißen  |  Mausrad Zoom  |  {K(Act.Catalog)} Bauen  |  {K(Act.City)} Stadt  |  {K(Act.Pause)} Pause  |  Esc Menü";
        _openUpgrades.Text = $"[{K(Act.Upgrades)}] Upgrades";
        _openContracts.Text = $"[{K(Act.Contracts)}] Verträge";
        _openResearch.Text = $"[{K(Act.Research)}] Forschung";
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
        if (Detail != null) { ShowDetail(null); return true; }
        bool was = _upgradePanel.Visible || _catalogOpen; _upgradesOpen = _catalogOpen = false; return was;
    }

    /// <summary>Die Oberfläche hat eigene Einheiten, je nach eingestellter Größe.</summary>
    Vector2 Mouse => Main.MouseScreen / Scale;

    internal Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;

    internal Rect2 SlotRect(int slot) => _slots[slot].GetGlobalRect();
    internal bool BarFits => _toolBar.GetGlobalRect() is var r && r.Position.X >= 0 && r.End.X <= _root.Size.X;

    /// <summary>Alles, was gerade über der Welt liegt, in Einheiten der Oberfläche.</summary>
    internal IEnumerable<Rect2> Panels => _root.GetChildren().OfType<PanelContainer>().Where(p => p.Visible && p != _tip).Select(p => p.GetGlobalRect());

    /// <summary>Liegt an dieser Stelle eine Leiste über der Welt?</summary>
    public bool Covers(Vector2 at)
    {
        if (_menu.Visible || _contracts.Visible || _research.Visible) return true;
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

    public override void _Process(double delta)
    {
        var sim = Main.Sim;
        Scale = Vector2.One * (Settings.UiScale / 100f);
        _root.Size = GetViewport().GetVisibleRect().Size / Scale;
        if (_texts != Settings.Version) { _texts = Settings.Version; WriteKeys(); }
        _money.Text = $"{sim.Money:N0} $";
        _moneyGlow = Mathf.Max(0, _moneyGlow - (float)delta * 1.6f);
        _money.AddThemeColorOverride("font_color", UiTheme.Text.Lerp(MoneyBackColor, _moneyGlow));
        int removals = 0;
        foreach (var o in sim.Orders) if (o.Type == OrderType.Remove) removals++;
        // Wohin der Strom geht: Kraftwerke = eigene Fabrik + Stadt
        _income.Text = $"{sim.IncomePerMinute:N0} $ pro Minute";
        _pocket.Text = $"Rucksack: {Units.Filled(sim.Player.Pocket, CrewRules.PocketSize)} Kohle";
        Lines(_power,
            sim.PlantsKw > 0 && sim.FactoryKw > 0 ? $"Kraftwerke liefern {Units.Power(sim.PlantsKw)}" : null,
            sim.FactoryNeedKw > 0 ? $"Eigene Fabrik: {Units.Power(sim.FactoryKw, sim.FactoryNeedKw)}" : null,
            sim.LabKw > 0 ? $"Labore: {Units.Power(sim.LabKw)}" : null,
            sim.LossKw * 20 >= sim.PlantsKw && sim.LossKw > 0 ? $"Verlust in Kabeln: {Units.Power(sim.LossKw)}" : null, // erst ab 5 %, vorher ist er unwichtig
            sim.EnergySold > 0 && sim.SpareKw >= PowerRules.HouseKw ? $"Noch frei: {Units.Power(sim.SpareKw)}" : null,
            World.IncomeAt(sim.SurplusKw, PowerRules.SurplusPrice) is >= 5 and var rest ? $"Übriger Strom: +{rest:N0} $ pro Minute" : null);
        int done = sim.Cities.Count(c => c.Complete);
        Lines(_cities,
            sim.EnergySold > 0 ? $"{(sim.Cities.Count(c => c.Connected) > 1 ? "Städte" : "Stadt")}: {Units.Power(sim.SuppliedKw, sim.DemandKw)}" : null,
            done == 0 ? null : done == 1 ? "Eine Stadt ist fertig gebaut und hell" : $"{done} Städte sind fertig gebaut und hell");
        // Nur wenn wirklich etwas ausfällt
        Lines(_alarm, sim.Cities.Where(c => c.Contract is { Lacking: true }).Select(c => $"Vertrag {c.Name}: es fehlen {Units.Power(c.Contract!.Kw - c.Contract.SuppliedKw)}").ToArray());
        _openContracts.Visible = sim.ContractsKnown;
        PlaceDot(_contractNews, _contracts.News);
        _openResearch.Visible = sim.LabsFree;
        PlaceDot(_researchNews, _research.News);
        int plans = sim.Orders.Count - removals;
        Lines(_stats, plans > 0 ? $"Noch zu bauen: {plans:N0}{(sim.OutOfMoney ? ", wartet auf Geld" : "")}" : null, removals > 0 ? $"Vorgemerkter Abriss: {removals:N0}" : null, Main.Paused ? "PAUSE" : null);
        if (_infoPanel.Size.Y > _infoPanel.GetCombinedMinimumSize().Y) _infoPanel.Size = new Vector2(_infoPanel.Size.X, 0); // Zeilen fallen auch wieder weg
        _toolBar.Visible = !Main.IsFar; // gebaut wird nur nah dran
        int slot = Main.IsFar || _dragging || Covered(Mouse) ? -1 : SlotAt(Mouse);
        var shown = slot >= 0 && !_overview.Visible && !_contracts.Visible && !_research.Visible && sim.Bar[slot] != World.Empty ? sim.Bar[slot] : (EntityKind?)null; // Maus auf der Bauleiste
        _tip.Show(MenuOpen ? default : shown is { } k ? Plain(SlotTip(k)) : Covers(Main.MouseScreen) ? default : Main.Tool == Tool.None || Main.IsFar ? TipFor(Main.Pointed) : Plain(PreviewTip()));
        static TipCard.Content Plain(string text) => text.Split('\n', 2) is [var first, var rest] ? new(first, rest) : new(text); // erste Zeile hell, der Rest gedämpft
        _tip.Size = _tip.GetCombinedMinimumSize();
        var at = Mouse + new Vector2(20, 16);
        var room = _root.Size - _tip.Size;
        if (shown != null) at = new Vector2(_slots[slot].GlobalPosition.X, _toolBar.GlobalPosition.Y - _tip.Size.Y - 8);
        else if (!Main.IsFar && Main.KindOf(Main.Tool) != null) at.Y = Mouse.Y - _tip.Size.Y - 60; // über der Bauvorschau
        else if (Main.Tool == Tool.None && Main.Pointed is Miner or Mill or Plant && Main.Pointed!.Dir != Dir.North) at.Y = Mouse.Y - _tip.Size.Y - 14; // der Pfeil am Ausgang bleibt frei
        if (at.X > room.X) at.X = Mouse.X - 12 - _tip.Size.X; // am rechten Rand links neben die Maus
        _tip.Position = at.Clamp(Vector2.Zero, room.Max(Vector2.Zero));

        UpdateUpgrades();
        UpdateDetail();
        UpdateBar();
        // Was halb hinter der Übersicht läge, verschwindet so lange ganz
        foreach (var c in new[] { _infoPanel, _corner, _toolBar }) c.Modulate = _contracts.Visible || _research.Visible || _overview.Visible && _overview.GetRect().Intersects(c.GetRect()) || c == _toolBar && _detail.Visible && _detail.GetRect().Intersects(c.GetRect()) ? Colors.Transparent : Colors.White;
    }

    static readonly Color MoneyBackColor = new("9fd08c");
    float _moneyGlow;
    /// <summary>Die Geldanzeige leuchtet kurz auf, wenn ein Abriss Geld zurückbringt.</summary>
    public void MoneyBack() => _moneyGlow = 1;

    /// <summary>Verdeckt der Katalog die Leiste? Bei großer Oberfläche reicht er bis zu ihr hinunter.</summary>
    bool Covered(Vector2 at) => _catalogOpen && _catalog.GetGlobalRect().HasPoint(at);

    /// <summary>Name, Preis und Werte zu einem Platz der Leiste.</summary>
    string SlotTip(EntityKind k)
    {
        string text = $"{Catalog.Of(k).Name}, {Main.Sim.CostOf(k):N0} $";
        foreach (var (word, value) in Catalog.Facts(Main.Sim, k)) text += $"\n{word} {value}";
        return text;
    }

    /// <summary>Beim Platzieren: was das Gebäude hier schaffen würde.</summary>
    string PreviewTip()
    {
        var (sim, at) = (Main.Sim, Main.Hover);
        if (Covers(Main.MouseScreen)) return "";
        if (Main.Tool == Tool.Demolish)
        {
            if (sim.OrderAt(at.X, at.Y) is { Site: > 0 }) return "ganzen Bauplan zurücknehmen";
            if (sim.OrderAt(at.X, at.Y) is { } o) return o.Type == OrderType.Build ? $"+{sim.RefundOf(o.Kind):N0} $" : "";
            if (Main.DemolishTarget is not { } e || !World.CanRemove(e)) return "";
            int coal = World.CoalIn(e);
            return $"+{sim.RefundOf(e.Kind):N0} $" + (coal > 0 ? $"\n{Units.Mass(coal)} Kohle gehen verloren" : "");
        }
        if (Main.KindOf(Main.Tool) is not { } kind || !sim.FitsPlan(kind, at.X, at.Y)) return "";
        string pole = kind is (EntityKind.Miner or EntityKind.Mill or EntityKind.Lab) && sim.PoleFor(at.X, at.Y, World.SizeOf(kind)) == null ? "\nkein Strommast in der Nähe" : "";
        return kind switch
        {
            EntityKind.Miner => $"{Units.Rate(sim.MinerRate(sim.CoalUnder(at.X, at.Y)))} Kohle{pole}",
            EntityKind.Mill => $"bis {Units.Rate(sim.MillRate)} Kohlenstaub{pole}",
            EntityKind.Plant or EntityKind.Plant2 => $"bis {Units.Rate(sim.MaxRateOf(kind, ItemType.Coal))} Kohle",
            EntityKind.Belt => $"bis {Units.Rate(sim.BeltMaxRate)}",
            EntityKind.Lab => $"bis {Catalog.Points(sim, 100)} Punkte pro Minute{pole}",
            EntityKind.Pole => PolePreview(at),
            _ => "",
        };
    }

    string PolePreview(Vector2I at)
    {
        int mines = 0, mills = 0, labs = 0, plants = 0;
        foreach (var e in Main.Sim.InPoleReach(at.X, at.Y)) if (e is Miner) mines++; else if (e is Mill) mills++; else if (e is Lab) labs++; else plants++;
        return $"{mines} {(mines == 1 ? "Mine" : "Minen")}, {(mills > 0 ? $"{mills} {(mills == 1 ? "Mühle" : "Mühlen")}, " : "")}{(labs > 0 ? $"{labs} {(labs == 1 ? "Labor" : "Labore")}, " : "")}{plants} {(plants == 1 ? "Kraftwerk" : "Kraftwerke")} im Umkreis";
    }
}
