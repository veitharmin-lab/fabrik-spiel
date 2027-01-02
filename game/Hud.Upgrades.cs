using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Upgrade-Fenster mit drei Reitern. Kraftwerke haben je Level und Stromart eine eigene Zeile, bei den Kabeln kommen später neuere Arten dazu.
public partial class Hud
{
    enum Page { Factory, Plants, Cables }
    Page _page;
    HBoxContainer _tabs = null!;
    readonly Button[] _tabButtons = new Button[3];
    readonly VBoxContainer[] _pages = new VBoxContainer[3];
    readonly ColorRect[] _pageNews = new ColorRect[3];
    readonly int[] _pageKnown = new int[3]; // so viele Angebote hat man je Reiter schon gesehen
    readonly UpgradeRow[] _upgrades = new UpgradeRow[World.UpgradeCount];
    UpgradeRow _helper = null!;
    Control _upgradePanel = null!;
    ColorRect _news = null!;
    Label _cableInfo = null!;
    bool _upgradesOpen;
    int _known = -1; // so viele Angebote waren beim letzten Blick ins Fenster zu sehen

    /// <summary>Bild, Name, „jetzt auf danach“, Stufen und rechts der Preis als Knopf.</summary>
    sealed partial class UpgradeRow : HBoxContainer
    {
        public readonly Button Buy;
        readonly Label _change;
        readonly Panel[] _steps;
        static readonly StyleBoxFlat Done = new() { BgColor = new("9aa9b2") }, Open = new() { BgColor = new("14181d") };

        public UpgradeRow(string icon, string name, int steps, Action buy, int width = 64)
        {
            AddThemeConstantOverride("separation", 12);
            AddChild(new TextureRect { Texture = UiTheme.Picture(icon), CustomMinimumSize = new Vector2(width, 72), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
            var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            middle.AddThemeConstantOverride("separation", 0);
            AddChild(middle);
            middle.AddChild(Title = new Label { Text = name, ThemeTypeVariation = UiTheme.Name });
            middle.AddChild(_change = new Label());
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 12) };
            row.AddThemeConstantOverride("separation", 4);
            middle.AddChild(row);
            _steps = new Panel[steps];
            for (int i = 0; i < steps; i++) row.AddChild(_steps[i] = new Panel { CustomMinimumSize = new Vector2(16, 8), SizeFlagsVertical = SizeFlags.ShrinkEnd });
            Buy = MakeButton(new Vector2(116, 58));
            Buy.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            Buy.Pressed += buy;
            AddChild(Buy);
        }
        public readonly Label Title;

        /// <param name="cost">negativ = fertig ausgebaut</param>
        public void Show(string change, int level, long cost, bool affordable)
        {
            _change.Text = change;
            Buy.Text = cost < 0 ? T("Maximum") : T($"{cost:N0} $");
            Buy.Disabled = cost < 0 || !affordable;
            for (int i = 0; i < _steps.Length; i++) _steps[i].AddThemeStyleboxOverride("panel", i < level ? Done : Open);
        }
    }

    void BuildUpgrades(Control root)
    {
        var ups = Panel(root, Control.LayoutPreset.TopRight);
        _upgradePanel = (Control)ups.GetParent().GetParent();
        _upgradePanel.CustomMinimumSize = new Vector2(528, 0);
        ups.AddThemeConstantOverride("separation", 10);
        ups.AddChild(Head(T("Upgrades"), ToggleUpgrades));
        _tabs = new HBoxContainer();
        ups.AddChild(_tabs);
        foreach (var page in new[] { Page.Factory, Page.Plants, Page.Cables })
        {
            var tab = MakeButton(new Vector2(0, 52));
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tab.ToggleMode = true;
            tab.ThemeTypeVariation = UiTheme.ToolButton;
            tab.Text = page switch { Page.Factory => T("Fabrik"), Page.Plants => T("Kraftwerke"), _ => T("Kabel") };
            tab.Pressed += () => _page = page;
            _tabButtons[(int)page] = tab;
            _tabs.AddChild(tab);
            _pageNews[(int)page] = Dot(tab);
            ups.AddChild(_pages[(int)page] = new VBoxContainer());
        }
        _pages[(int)Page.Cables].AddChild(_cableInfo = new Label());
        _pages[(int)Page.Plants].AddChild(new Label { Text = T("Jede Stufe gilt sofort für alle Kraftwerke dieser Art.") });
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            var (icon, name) = u switch
            {
                Upgrade.MinerSpeed => ("upgrade_minen", T("Schnellere Minen")),
                Upgrade.BeltSpeed => ("upgrade_baender", T("Schnellere Bänder")),
                Upgrade.Plant1 => ("symbol_kraftwerk", T("Kraftwerk 1")),
                Upgrade.Plant2 => ("symbol_kraftwerk2", T("Kraftwerk 2")),
                Upgrade.Plant3 => ("symbol_kraftwerk3", T("Kraftwerk 3")),
                Upgrade.Wind => ("symbol_windrad", T("Windräder")),
                Upgrade.Sun => ("symbol_modul", T("Solarstrom")),
                Upgrade.Oil => ("symbol_oelkraftwerk", T("Ölkraftwerke")),
                _ => ("upgrade_kabel", T("Mehr Strom")),
            };
            _upgrades[i] = new UpgradeRow(icon, name, UpgradeRules.IsPower(u) ? UpgradeRules.Stages : World.MaxUpgradeLevel, () => Main.Sim.Do(CommandType.BuyUpgrade, (int)u), UpgradeRules.IsPower(u) ? 88 : 64);
            _pages[(int)PageOf(u)].AddChild(_upgrades[i]);
        }
        _helper = new UpgradeRow("upgrade_gehilfe", "", CrewRules.Helpers.Length, () => Main.Sim.Do(CommandType.BuyHelper));
        _pages[(int)Page.Factory].AddChild(_helper);
    }

    static Page PageOf(Upgrade u) => u == Upgrade.CableCapacity ? Page.Cables : UpgradeRules.IsPower(u) ? Page.Plants : Page.Factory;

    /// <summary>Leistung jetzt und nach dem Kauf, bei Kohle auch das Wasser, das ein Kraftwerk dann braucht.</summary>
    static string PowerChange(World w, Upgrade u, int level, bool more)
    {
        string Step(Func<int, string> at) => more ? T($"{at(level)} auf {at(level + 1)}") : at(level);
        if (u is not (Upgrade.Plant1 or Upgrade.Plant2 or Upgrade.Plant3)) return Step(l => $"{World.PowerPercentAt(l)} %");
        int kw = PlantSpec.Of(u switch { Upgrade.Plant2 => EntityKind.Plant2, Upgrade.Plant3 => EntityKind.Plant3, _ => EntityKind.Plant }).BaseKw / 100;
        string power = Step(l => Units.Power(kw * World.PowerPercentAt(l)));
        if (!w.Wet) return power;
        string water = Step(l => Kilos(WaterRules.ThirstOf(kw * World.PowerPercentAt(l)) * World.TicksPerSecond));
        return power + "\n" + (WaterRules.ThirstOf(kw * World.PowerPercentAt(more ? level + 1 : level)) > WaterRules.PipeGrams ? T($"Wasser {water}, zwei Rohre") : T($"Wasser {water}"));
    }

    void UpdateUpgrades()
    {
        var sim = Main.Sim;
        // Geld wäre da, aber es muss noch für das erste Kraftwerk reichen
        string Why(long cost, string text) => cost >= 0 && cost <= sim.Money && !sim.CanAfford(cost) ? T("erst ein Kraftwerk bauen") : text;
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            _upgrades[i].Visible = sim.IsVisible(u);
            long cost = sim.CostOf(u);
            int level = sim.LevelOf(u);
            string At(int l) => u switch
            {
                Upgrade.MinerSpeed or Upgrade.BeltSpeed => T($"{100 + 25 * l} %"),
                _ => T($"{Units.Power(sim.CableMaxKwAt(l))}, {Units.LossPerKm(sim.CableLossPpmAt(l))} Verlust"),
            };
            _upgrades[i].Show(Why(cost, UpgradeRules.IsPower(u) ? PowerChange(sim, u, level, cost >= 0) : cost < 0 ? At(level) : u == Upgrade.CableCapacity ? T($"{Units.Power(sim.CableMaxKwAt(level))} auf {Units.Power(sim.CableMaxKwAt(level + 1))}, Verlust {Units.LossPerKm(sim.CableLossPpmAt(level))} auf {Units.LossPerKm(sim.CableLossPpmAt(level + 1))}") : T($"{At(level)} auf {At(level + 1)}")), UpgradeRules.IsPower(u) ? level + 1 : level, cost, sim.CanAfford(cost));
        }
        var next = sim.NextHelper;
        _helper.Visible = sim.HelperVisible;
        var now = next ?? CrewRules.Helpers[^1];
        _helper.Title.Text = now.Name;
        _helper.Show(Why(next?.Cost ?? -1, T($"{now.Count} Stück, Reichweite {Units.Length(now.Reach)}")), sim.HelperLevel, next?.Cost ?? -1, next != null && sim.CanAfford(next.Cost));

        int offers = Array.FindAll(_upgrades, x => x.Visible).Length + (sim.HelperVisible ? 1 + sim.HelperLevel : 0);
        bool first = _known < 0;
        if (first || _upgradesOpen) _known = offers;
        _upgradePanel.Visible = offers > 0 && _upgradesOpen;
        _openUpgrades.Visible = offers > 0; // der Knopf kommt erst, wenn es etwas zu kaufen gibt
        PlaceDot(_news, offers > _known);

        var shown = new int[_pages.Length]; if (sim.HelperVisible) shown[(int)Page.Factory]++;
        for (int i = 0; i < _upgrades.Length; i++) if (_upgrades[i].Visible) shown[(int)PageOf((Upgrade)i)]++;
        int pages = 0; for (int i = 0; i < shown.Length; i++) if (shown[i] > 0) pages++;
        _tabs.Visible = pages > 1;
        if (shown[(int)_page] == 0) _page = (Page)Math.Max(0, Array.FindIndex(shown, n => n > 0));
        for (int i = 0; i < _pages.Length; i++)
        {
            _tabButtons[i].Visible = shown[i] > 0; _pages[i].Visible = i == (int)_page; _tabButtons[i].SetPressedNoSignal(i == (int)_page);
            if (first || _upgradePanel.Visible && i == (int)_page) _pageKnown[i] = shown[i];
            PlaceDot(_pageNews[i], shown[i] > _pageKnown[i]);
        }
        _cableInfo.Text = T($"Standardkabel. Jede Stufe gilt sofort für alle verlegten Kabel ({Units.Length(sim.Cables.Count)}).");
    }

    /// <summary>Solange es noch nichts zu kaufen gibt, passiert nichts.</summary>
    public void ToggleUpgrades()
    {
        if (!_upgradePanel.Visible && !_openUpgrades.Visible) return;
        _upgradesOpen = !_upgradesOpen;
        if (_upgradesOpen) _catalogOpen = _overview.Visible = _contracts.Visible = _research.Visible = _regions.Visible = false;
    }
}
