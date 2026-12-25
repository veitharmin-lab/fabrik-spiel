using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Upgrade-Fenster mit zwei Reitern. Kabel haben einen eigenen, dort kommen später neuere Kabelarten dazu.
public partial class Hud
{
    enum Page { Factory, Cables }
    Page _page;
    HBoxContainer _tabs = null!;
    readonly Button[] _tabButtons = new Button[2];
    readonly VBoxContainer[] _pages = new VBoxContainer[2];
    readonly UpgradeRow[] _upgrades = new UpgradeRow[World.UpgradeCount];
    UpgradeRow _helper = null!;
    Control _upgradePanel = null!;
    ColorRect _news = null!, _cableNews = null!;
    Label _cableInfo = null!;
    bool _upgradesOpen, _cablesSeen;
    int _known = -1; // so viele Angebote waren beim letzten Blick ins Fenster zu sehen

    /// <summary>Bild, Name, „jetzt auf danach“, Stufen und rechts der Preis als Knopf.</summary>
    sealed partial class UpgradeRow : HBoxContainer
    {
        public readonly Button Buy;
        readonly Label _change;
        readonly Panel[] _steps;
        static readonly StyleBoxFlat Done = new() { BgColor = new("9aa9b2") }, Open = new() { BgColor = new("14181d") };

        public UpgradeRow(string icon, string name, int steps, Action buy)
        {
            AddThemeConstantOverride("separation", 12);
            AddChild(new TextureRect { Texture = UiTheme.Picture(icon), CustomMinimumSize = new Vector2(64, 72), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
            var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            middle.AddThemeConstantOverride("separation", 0);
            AddChild(middle);
            middle.AddChild(Title = new Label { Text = name, ThemeTypeVariation = UiTheme.Name });
            middle.AddChild(_change = new Label());
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            middle.AddChild(row);
            _steps = new Panel[steps];
            for (int i = 0; i < steps; i++) row.AddChild(_steps[i] = new Panel { CustomMinimumSize = new Vector2(16, 8) });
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
        foreach (var page in new[] { Page.Factory, Page.Cables })
        {
            var tab = MakeButton(new Vector2(0, 52));
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tab.ToggleMode = true;
            tab.ThemeTypeVariation = UiTheme.ToolButton;
            tab.Text = page == Page.Factory ? T("Fabrik") : T("Kabel");
            tab.Pressed += () => _page = page;
            _tabButtons[(int)page] = tab;
            _tabs.AddChild(tab);
            ups.AddChild(_pages[(int)page] = new VBoxContainer());
        }
        _cableNews = Dot(_tabButtons[(int)Page.Cables]);
        _pages[(int)Page.Cables].AddChild(_cableInfo = new Label());
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            var (icon, name) = u switch
            {
                Upgrade.MinerSpeed => ("upgrade_minen", T("Schnellere Minen")),
                Upgrade.BeltSpeed => ("upgrade_baender", T("Schnellere Bänder")),
                Upgrade.PlantPower => ("upgrade_kraftwerke", T("Stärkere Kraftwerke")),
                _ => ("upgrade_kabel", T("Mehr Strom")),
            };
            _upgrades[i] = new UpgradeRow(icon, name, World.MaxUpgradeLevel, () => Main.Sim.Do(CommandType.BuyUpgrade, (int)u));
            _pages[(int)(u == Upgrade.CableCapacity ? Page.Cables : Page.Factory)].AddChild(_upgrades[i]);
        }
        _helper = new UpgradeRow("upgrade_gehilfe", "", CrewRules.Helpers.Length, () => Main.Sim.Do(CommandType.BuyHelper));
        _pages[(int)Page.Factory].AddChild(_helper);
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
                Upgrade.PlantPower => T($"{100 + 25 * l} %"),
                _ => T($"{Units.Power(sim.CableMaxKwAt(l))}, {Units.LossPerKm(sim.CableLossPpmAt(l))} Verlust"),
            };
            _upgrades[i].Show(Why(cost, cost < 0 ? At(level) : u == Upgrade.CableCapacity ? T($"{Units.Power(sim.CableMaxKwAt(level))} auf {Units.Power(sim.CableMaxKwAt(level + 1))}, Verlust {Units.LossPerKm(sim.CableLossPpmAt(level))} auf {Units.LossPerKm(sim.CableLossPpmAt(level + 1))}") : T($"{At(level)} auf {At(level + 1)}")), level, cost, sim.CanAfford(cost));
        }
        var next = sim.NextHelper;
        _helper.Visible = sim.HelperVisible;
        var now = next ?? CrewRules.Helpers[^1];
        _helper.Title.Text = now.Name;
        _helper.Show(Why(next?.Cost ?? -1, T($"{now.Count} Stück, Reichweite {Units.Length(now.Reach)}")), sim.HelperLevel, next?.Cost ?? -1, next != null && sim.CanAfford(next.Cost));

        int offers = Array.FindAll(_upgrades, x => x.Visible).Length + (sim.HelperVisible ? 1 + sim.HelperLevel : 0);
        if (_known < 0 || _upgradesOpen) _known = offers;
        _upgradePanel.Visible = offers > 0 && _upgradesOpen;
        _openUpgrades.Visible = offers > 0; // der Knopf kommt erst, wenn es etwas zu kaufen gibt
        PlaceDot(_news, offers > _known);

        bool cables = sim.IsVisible(Upgrade.CableCapacity);
        _tabs.Visible = cables;
        if (!cables) _page = Page.Factory;
        for (int i = 0; i < _pages.Length; i++) { _pages[i].Visible = i == (int)_page; _tabButtons[i].SetPressedNoSignal(i == (int)_page); }
        _cablesSeen |= _upgradePanel.Visible && _page == Page.Cables || sim.LevelOf(Upgrade.CableCapacity) > 0;
        PlaceDot(_cableNews, !_cablesSeen);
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
