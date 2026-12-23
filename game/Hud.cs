using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Geldanzeige, Bauleiste, Upgrades und Zahlen am Mauszeiger.</summary>
public partial class Hud : CanvasLayer
{
    public required Main Main;
    Label _money = null!, _stats = null!;
    readonly List<(Button button, Tool tool, Act act, string text)> _tools = new();
    Button _helper = null!;
    Control _upgradePanel = null!, _corner = null!, _root = null!;
    Control _toolBar = null!;
    ColorRect _news = null!;
    bool _upgradesOpen;
    int _known = -1; // so viele Angebote waren beim letzten Blick ins Fenster zu sehen
    Label _tip = null!, _hints = null!;
    SettingsPanel _menu = null!;
    int _texts = -1; // Stand der Tastenbelegung in den Texten
    Button _openUpgrades = null!;
    // Reiter im Upgrade-Fenster. Kabel haben einen eigenen, dort kommen später neuere Kabelarten dazu.
    enum Page { Factory, Cables }
    Page _page;
    HBoxContainer _tabs = null!;
    readonly Button[] _tabButtons = new Button[2];
    readonly VBoxContainer[] _pages = new VBoxContainer[2];
    ColorRect _cableNews = null!;
    bool _cablesSeen;
    Label _cableInfo = null!;
    readonly Button[] _upgrades = new Button[World.UpgradeCount];

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Shared };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _root = root;

        var info = Panel(root, Control.LayoutPreset.TopLeft);
        _money = new Label { ThemeTypeVariation = UiTheme.Money };
        info.AddChild(_money);
        _stats = new Label();
        info.AddChild(_stats);

        var open = MakeButton(new Vector2(190, 40));
        open.Icon = UiTheme.Picture("zeichen_upgrades");
        open.Pressed += ToggleUpgrades;
        var corner = Panel(root, Control.LayoutPreset.TopRight);
        var cornerRow = new HBoxContainer();
        corner.AddChild(cornerRow);
        cornerRow.AddChild(open);
        _openUpgrades = open;
        var menu = MakeButton(new Vector2(52, 40));
        menu.Icon = UiTheme.Picture("zeichen_einstellungen");
        menu.IconAlignment = HorizontalAlignment.Center;
        menu.Pressed += OpenMenu;
        cornerRow.AddChild(menu);
        _corner = (Control)corner.GetParent().GetParent();
        // kleiner Punkt: neues Angebot
        static ColorRect Dot(Control on) { var d = new ColorRect { Color = UiTheme.Text, Size = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore }; on.AddChild(d); return d; }
        _news = Dot(open);

        var ups = Panel(root, Control.LayoutPreset.TopRight);
        _upgradePanel = (Control)ups.GetParent().GetParent();
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = "Upgrades", ThemeTypeVariation = UiTheme.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var close = MakeButton(new Vector2(44, 40));
        close.Icon = UiTheme.Picture("zeichen_schliessen");
        close.IconAlignment = HorizontalAlignment.Center;
        close.Pressed += ToggleUpgrades;
        head.AddChild(close);
        ups.AddChild(head);
        _tabs = new HBoxContainer();
        ups.AddChild(_tabs);
        foreach (var page in new[] { Page.Factory, Page.Cables })
        {
            var tab = MakeButton(new Vector2(0, 40));
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tab.ToggleMode = true;
            tab.ThemeTypeVariation = UiTheme.ToolButton;
            tab.Text = page == Page.Factory ? "Fabrik" : "Kabel";
            tab.Pressed += () => _page = page;
            _tabButtons[(int)page] = tab;
            _tabs.AddChild(tab);
            ups.AddChild(_pages[(int)page] = new VBoxContainer());
        }
        _cableNews = Dot(_tabButtons[(int)Page.Cables]);
        _cableInfo = new Label();
        _pages[(int)Page.Cables].AddChild(_cableInfo);
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            var b = UpgradeButton(u switch
            {
                Upgrade.MinerSpeed => "upgrade_minen",
                Upgrade.BeltSpeed => "upgrade_baender",
                Upgrade.PlantPower => "upgrade_kraftwerke",
                _ => "upgrade_kabel",
            });
            b.Pressed += () => Main.Sim.TryBuy(u);
            _upgrades[i] = b;
            _pages[(int)(u == Upgrade.CableCapacity ? Page.Cables : Page.Factory)].AddChild(b);
        }
        _helper = UpgradeButton("upgrade_gehilfe");
        _helper.Pressed += () => Main.Sim.TryBuyHelper();
        _pages[(int)Page.Factory].AddChild(_helper);

        _tip = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, ThemeTypeVariation = UiTheme.Tip };
        root.AddChild(_tip);

        var bottom = Panel(root, Control.LayoutPreset.CenterBottom);
        _toolBar = (Control)bottom.GetParent().GetParent();
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bottom.AddChild(row);
        foreach (var (tool, act, text, icon) in new[]
        {
            (Tool.Belt, Act.Belt, "Förderband", "symbol_band"), (Tool.Miner, Act.Miner, "Mine", "symbol_mine"), (Tool.Plant, Act.Plant, "Kraftwerk", "symbol_kraftwerk"),
            (Tool.Cable, Act.Cable, "Kabel", "symbol_kabel"), (Tool.Pole, Act.Pole, "Strommast", "symbol_mast"), (Tool.Demolish, Act.Demolish, "Abriss", "zeichen_abreissen"),
        })
        {
            var b = MakeButton(new Vector2(165, 100));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Icon = UiTheme.Picture(icon, 34, 42); // gleiche Fläche, damit die Schrift überall gleich beginnt
            b.Alignment = HorizontalAlignment.Left;
            b.Pressed += () => Main.Select(tool);
            _tools.Add((b, tool, act, text));
            row.AddChild(b);
        }
        _hints = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        bottom.AddChild(_hints);
        _menu = new SettingsPanel { Main = Main };
        root.AddChild(_menu); // zuletzt, liegt über allem
    }

    /// <summary>Alle Texte, in denen Tasten vorkommen.</summary>
    void WriteKeys()
    {
        static string K(Act a) => Settings.Label(a);
        var walk = new[] { K(Act.Up), K(Act.Left), K(Act.Down), K(Act.Right) };
        string keys = string.Join(Array.TrueForAll(walk, k => k.Length == 1) ? "" : ", ", walk);
        if (Array.TrueForAll(walk, k => k.StartsWith("Pfeil"))) keys = "Pfeiltasten";
        _hints.Text = $"{keys} laufen  |  {K(Act.PutAway)} weglegen  |  {K(Act.Rotate)} drehen  |  {K(Act.Helpers)} Bots schicken  |  Rechtsklick abreißen  |  Mausrad Zoom  |  {K(Act.City)} Stadt  |  {K(Act.Pause)} Pause  |  Esc Menü";
        _openUpgrades.Text = $"[{K(Act.Upgrades)}] Upgrades";
    }

    public bool MenuOpen => _menu.Visible;
    public void OpenMenu() => _menu.Open();
    /// <summary>Schließt, was offen ist, das Menü zuerst. Wahr, wenn etwas offen war.</summary>
    public bool CloseWindow()
    {
        if (_menu.Visible) { _menu.Close(); return true; }
        bool was = _upgradePanel.Visible; _upgradesOpen = false; return was;
    }

    /// <summary>Die Oberfläche hat eigene Einheiten, je nach eingestellter Größe.</summary>
    Vector2 Mouse => Main.MouseScreen / Scale;

    internal Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;

    internal bool BarFits => _toolBar.GetGlobalRect() is var r && r.Position.X >= 0 && r.End.X <= _root.Size.X;

    /// <summary>Liegt an dieser Stelle eine Leiste über der Welt?</summary>
    public bool Covers(Vector2 at)
    {
        if (_menu.Visible) return true;
        at /= Scale;
        foreach (var c in _root.GetChildren())
            if (c is PanelContainer { Visible: true } p && p.GetGlobalRect().HasPoint(at)) return true;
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

    static Button UpgradeButton(string icon)
    {
        var b = MakeButton(new Vector2(270, 68));
        b.Icon = UiTheme.Picture(icon);
        b.Alignment = HorizontalAlignment.Left;
        return b;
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
        _stats.Text = $"{sim.IncomePerMinute:N0} $ pro Minute\nRucksack: {sim.Player.Pocket} / {CrewRules.PocketSize} Kohle"
            // Wohin der Strom geht: Kraftwerke = eigene Fabrik + Stadt
            + (sim.PlantsKw > 0 && sim.FactoryKw > 0 ? $"\nKraftwerke liefern {Mw(sim.PlantsKw)} MW" : "")
            + (sim.FactoryNeedKw > 0 ? $"\nEigene Fabrik: {Part(sim.FactoryKw, sim.FactoryNeedKw)} MW" : "")
            + (sim.EnergySold > 0 ? $"\nStadt: {Part(sim.City.SuppliedKw, sim.City.DemandKw)} MW" : "")
            + (sim.EnergySold > 0 && sim.SpareKw >= PowerRules.HouseKw ? $"\nNoch frei: {Mw(sim.SpareKw)} MW" : "")
            + (sim.City.Complete ? "\nDie ganze Stadt ist gebaut und hell" : "")
            + (sim.Orders.Count - removals is > 0 and var plans ? $"\nOffene Baupläne: {plans:N0}" : "")
            + (removals > 0 ? $"\nVorgemerkter Abriss: {removals:N0}" : "") + (Main.Paused ? "\nPAUSE" : "");
        var shown = _tools.Find(t => t.button.GetGlobalRect().HasPoint(Mouse)); // Maus auf der Bauleiste
        _tip.Text = shown.button != null ? Facts(shown.tool) : Main.Tool == Tool.None ? TipFor(Main.Pointed) : PreviewTip();
        _tip.Visible = _tip.Text != "" && !MenuOpen;
        _tip.Size = _tip.GetCombinedMinimumSize();
        var at = Mouse + new Vector2(20, 16);
        var room = _root.Size - _tip.Size;
        if (shown.button != null) at = new Vector2(shown.button.GlobalPosition.X, _toolBar.GlobalPosition.Y - _tip.Size.Y - 8);
        else if (Main.KindOf(Main.Tool) != null) at.Y = Mouse.Y - _tip.Size.Y - 60; // über der Bauvorschau
        if (at.X > room.X) at.X = Mouse.X - 12 - _tip.Size.X; // am rechten Rand links neben die Maus
        _tip.Position = at.Clamp(Vector2.Zero, room.Max(Vector2.Zero));

        var next = sim.NextHelper;
        _helper.Text = next == null ? $"{CrewRules.Helpers[^1].Name}\nMaximum"
            : $"{next.Name}\n{next.Count} Stück, Baubereich {next.Reach:N0} Felder\n{next.Cost:N0} ${Why(next.Cost)}";
        // Geld wäre da, aber es muss noch für das erste Kraftwerk reichen
        string Why(long cost) => cost <= sim.Money && !sim.CanAfford(cost) ? "\nerst ein Kraftwerk bauen" : "";
        _helper.Visible = sim.HelperVisible;
        _helper.Disabled = next == null || !sim.CanAfford(next.Cost);

        foreach (var (b, tool, act, name) in _tools)
        {
            string text = $"[{Settings.Label(act)}] {name}";
            b.SetPressedNoSignal(Main.Tool == tool);
            b.Text = Main.KindOf(tool) is { } k ? $"{text}\n{sim.CostOf(k):N0} $" : text;
        }
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            _upgrades[i].Visible = sim.IsVisible(u);
            long cost = sim.CostOf(u);
            string title = u switch
            {
                Upgrade.MinerSpeed => $"Schnellere Minen ({sim.MinerSpeedPercent} %)",
                Upgrade.BeltSpeed => $"Schnellere Bänder ({sim.BeltSpeed * 100 / 12} %)",
                Upgrade.PlantPower => $"Stärkere Kraftwerke ({Mw(sim.PlantMaxKw)} MW)",
                _ => "Bessere Standardkabel",
            };
            _upgrades[i].Text = $"{title}\n{(cost < 0 ? "Maximum" : $"Stufe {sim.LevelOf(u) + 1}: {cost:N0} ${Why(cost)}")}";
            _upgrades[i].Disabled = !sim.CanAfford(cost);
        }
        int offers = Array.FindAll(_upgrades, x => x.Visible).Length + (sim.HelperVisible ? 1 + sim.HelperLevel : 0);
        if (_known < 0 || _upgradesOpen) _known = offers;
        _upgradePanel.Visible = offers > 0 && _upgradesOpen;
        _corner.Visible = !_upgradePanel.Visible;
        _openUpgrades.Visible = offers > 0; // der Knopf kommt erst, wenn es etwas zu kaufen gibt
        bool cables = sim.IsVisible(Upgrade.CableCapacity);
        _tabs.Visible = cables;
        if (!cables) _page = Page.Factory;
        for (int i = 0; i < _pages.Length; i++) { _pages[i].Visible = i == (int)_page; _tabButtons[i].SetPressedNoSignal(i == (int)_page); }
        _cablesSeen |= _upgradePanel.Visible && _page == Page.Cables || sim.LevelOf(Upgrade.CableCapacity) > 0;
        _cableNews.Visible = !_cablesSeen;
        _cableNews.Position = new Vector2(_tabButtons[(int)Page.Cables].Size.X - 14, 6);
        int better = sim.CableMaxKwAt(sim.LevelOf(Upgrade.CableCapacity) + 1);
        _cableInfo.Text = $"Standardkabel tragen {Mw(sim.CableMaxKw)} MW" + (sim.CostOf(Upgrade.CableCapacity) < 0 ? "" : $",\nnach der nächsten Stufe {Mw(better)} MW")
            + $"\nGilt sofort für alle Kabel ({sim.Cables.Count:N0} Felder)";
        _news.Visible = offers > _known;
        _news.Position = new Vector2(_news.GetParent<Control>().Size.X - 14, 6);
    }

    static readonly Color MoneyBackColor = new("9fd08c");
    float _moneyGlow;
    /// <summary>Die Geldanzeige leuchtet kurz auf, wenn ein Abriss Geld zurückbringt.</summary>
    public void MoneyBack() => _moneyGlow = 1;

    /// <summary>Solange es noch nichts zu kaufen gibt, passiert nichts.</summary>
    public void ToggleUpgrades() { if (_upgradePanel.Visible || _openUpgrades.Visible) _upgradesOpen = !_upgradesOpen; }

    static string Mw(int kw) => (kw / 1000.0).ToString("0.#");
    /// <summary>„0,9“, oder „0,6 von 0,9“, wenn etwas fehlt.</summary>
    static string Part(int now, int need) => Mw(now) == Mw(need) ? Mw(need) : $"{Mw(now)} von {Mw(need)}";

    static string Reason(PlantLimit limit) => limit switch
    {
        PlantLimit.NoCable => ", kein Kabel",
        PlantLimit.NoCity => ", nicht mit der Stadt verbunden",
        PlantLimit.NoCoal => ", keine Kohle",
        PlantLimit.LittleCoal => ", zu wenig Kohle",
        PlantLimit.Starting => ", fährt hoch",
        PlantLimit.Remainder => ", Rest reicht für kein Stockwerk",
        PlantLimit.CableFull => ", Kabel ist voll",
        PlantLimit.CityFull => ", Stadt braucht nicht mehr",
        _ => "",
    };

    /// <summary>„0,5 Kohle/s“, oder „0,3 von 0,5 Kohle/s“, wenn mehr möglich wäre.</summary>
    static string Rate(double now, double max)
    {
        string a = now.ToString("0.##"), b = max.ToString("0.##");
        return a == b ? $"{a} Kohle/s" : $"{a} von {b} Kohle/s";
    }

    /// <summary>Werte eines Gebäudes vor dem Bauen, mit allen Upgrades. Die Verhältnisse rechnet man selbst aus.</summary>
    string Facts(Tool tool) => tool switch
    {
        Tool.Belt => $"Trägt bis {Main.Sim.BeltMaxRate:0.##} Kohle/s",
        Tool.Miner => $"Fördert {Main.Sim.MinerRate(4):0.##} Kohle/s auf 4 Kohlefeldern\nJedes fehlende Feld kostet ein Viertel\nBraucht {Mw(Main.Sim.MinerKw)} MW von einem Strommast",
        Tool.Plant => $"Liefert bis {Mw(Main.Sim.PlantMaxKw)} MW\nVerbrennt dabei {Main.Sim.PlantMaxRate:0.##} Kohle/s\nBunker fasst {Plant.CoalCapacity} Kohle",
        Tool.Cable => $"Trägt bis {Mw(Main.Sim.CableMaxKw)} MW",
        Tool.Pole => $"Versorgt alles im Umkreis von {PoleRules.Reach:0} Feldern\nVerbindet sich mit Masten bis {PoleRules.Link:0} Felder weit\nStrom kommt aus einem Kraftwerk im Umkreis oder aus einem Kabel",
        _ => "",
    };

    /// <summary>Beim Platzieren: was das Gebäude hier schaffen würde.</summary>
    string PreviewTip()
    {
        var (sim, at) = (Main.Sim, Main.Hover);
        if (Covers(Main.MouseScreen)) return "";
        if (Main.Tool == Tool.Demolish)
        {
            if (sim.OrderAt(at.X, at.Y) is { } o) return o.Type == OrderType.Build ? $"+{sim.RefundOf(o.Kind):N0} $" : "";
            if (Main.DemolishTarget is not { } e || !World.CanRemove(e)) return "";
            int coal = World.CoalIn(e);
            return $"+{sim.RefundOf(e.Kind):N0} $" + (coal > 0 ? $"\n{coal} Kohle {(coal == 1 ? "geht" : "gehen")} verloren" : "");
        }
        if (Main.KindOf(Main.Tool) is not { } kind || !sim.FitsPlan(kind, at.X, at.Y)) return "";
        return kind switch
        {
            EntityKind.Miner => $"{sim.MinerRate(sim.CoalUnder(at.X, at.Y)):0.##} Kohle/s" + (sim.PoleFor(at.X, at.Y, 2) == null ? "\nkein Strommast in der Nähe" : ""),
            EntityKind.Pole => PolePreview(at),
            EntityKind.Plant => $"bis {sim.PlantMaxRate:0.##} Kohle/s",
            EntityKind.Belt => $"bis {sim.BeltMaxRate:0.##} Kohle/s",
            _ => "",
        };
    }

    string PolePreview(Vector2I at)
    {
        int mines = 0, plants = 0;
        foreach (var e in Main.Sim.InPoleReach(at.X, at.Y)) if (e is Miner) mines++; else plants++;
        return $"{mines} {(mines == 1 ? "Mine" : "Minen")}, {plants} {(plants == 1 ? "Kraftwerk" : "Kraftwerke")} im Umkreis";
    }

    /// <summary>Kurze Zahlen zu dem, worauf man zeigt.</summary>
    string TipFor(Entity? e) => e switch
    {
        Belt b => Rate(Main.Sim.RateOf(b), Main.Sim.BeltMaxRate),
        Miner m => Rate(Main.Sim.RateOf(m), Main.Sim.MinerRate(m.CoalCells)) + (Main.Sim.NeedKw(m) is > 0 and var need
            ? $"\n{Part(need * m.Power / 100, need)} MW{(m.Feeder == null ? ", kein Strommast in der Nähe" : m.Power == 0 ? ", kein Strom" : m.Power < 100 ? ", zu wenig Strom" : "")}" : ""),
        Pole p => p.NetNeedKw == 0 ? p.Live ? "unter Strom, versorgt nichts" : "kein Strom"
            : $"Versorgt mit den anderen Masten {Part(p.NetSuppliedKw, p.NetNeedKw)} MW{(p.Live ? "" : ", kein Strom")}",
        Plant p => $"{Mw(p.LoadKw)} von {Mw(Main.Sim.PlantMaxKw)} MW{Reason(p.LimitNow)}{(p.FactoryKw > 0 ? $"\ndavon {Mw(p.FactoryKw)} MW für die eigene Fabrik" : "")}\n{Rate(Main.Sim.RateOf(p), Main.Sim.PlantMaxRate)}\nKohle {p.Coal} / {Plant.CoalCapacity}",
        Cable c => $"{Mw(c.LoadKw)} von {Mw(Main.Sim.CableMaxKw)} MW",
        City t => $"{Mw(t.SuppliedKw)} von {Mw(t.DemandKw)} MW\n" + (t.Complete ? "fertig gebaut"
            : t.FullyLit ? $"baut an {t.ActiveSites} {(t.ActiveSites == 1 ? "Haus" : "Häusern")}, {(t.ReserveKw >= City.UsefulReserveKw ? "viel" : t.ReserveKw >= PowerRules.ReservePerSite ? "etwas" : "kaum")} Strom in Reserve\nwächst bis {Mw(City.GoalKw)} MW" : "braucht mehr Strom, der Bau ruht"),
        _ => "",
    };
}
