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
    readonly List<(Button button, Tool tool, string text)> _tools = new();
    Button _helper = null!;
    Control _upgradePanel = null!, _upgradeOpener = null!, _root = null!;
    Control _toolBar = null!;
    ColorRect _news = null!;
    bool _upgradesOpen;
    int _known = -1; // so viele Angebote waren beim letzten Blick ins Fenster zu sehen
    Label _tip = null!;
    Button _newGame = null!;
    ulong _newGameArmed;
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
        open.Text = "[U] Upgrades";
        open.Icon = UiTheme.Picture("zeichen_upgrades");
        open.Pressed += ToggleUpgrades;
        var corner = Panel(root, Control.LayoutPreset.TopRight);
        corner.AddChild(open);
        _upgradeOpener = (Control)corner.GetParent().GetParent();
        _news = new ColorRect { Color = UiTheme.Text, Size = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore }; // kleiner Punkt: neues Angebot
        open.AddChild(_news);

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
            ups.AddChild(b);
        }
        _helper = UpgradeButton("upgrade_gehilfe");
        _helper.Pressed += () => Main.Sim.TryBuyHelper();
        ups.AddChild(_helper);

        _newGame = MakeButton(new Vector2(170, 34));
        _newGame.Pressed += OnNewGame;
        Panel(root, Control.LayoutPreset.BottomLeft).AddChild(_newGame);
        _tip = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, ThemeTypeVariation = UiTheme.Tip };
        root.AddChild(_tip);

        var bottom = Panel(root, Control.LayoutPreset.CenterBottom);
        _toolBar = (Control)bottom.GetParent().GetParent();
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bottom.AddChild(row);
        foreach (var (tool, text, icon) in new[]
        {
            (Tool.Belt, "[1] Förderband", "symbol_band"), (Tool.Miner, "[2] Mine", "symbol_mine"), (Tool.Plant, "[3] Kraftwerk", "symbol_kraftwerk"),
            (Tool.Cable, "[4] Kabel", "symbol_kabel"), (Tool.Demolish, "[X] Abriss", "zeichen_abreissen"),
        })
        {
            var b = MakeButton(new Vector2(200, 100));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Icon = UiTheme.Picture(icon, 34, 42); // gleiche Fläche, damit die Schrift überall gleich beginnt
            b.Alignment = HorizontalAlignment.Left;
            b.Pressed += () => Main.Select(tool);
            _tools.Add((b, tool, text));
            row.AddChild(b);
        }
        bottom.AddChild(new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Text = "WASD laufen  |  Q weglegen  |  R drehen  |  F Bots schicken  |  Rechtsklick abreißen  |  Mausrad Zoom  |  M Stadt  |  Leertaste Pause",
        });
    }

    internal Rect2 TipRect => _tip.Visible ? _tip.GetGlobalRect() : default;

    /// <summary>Liegt an dieser Stelle eine Leiste über der Welt?</summary>
    public bool Covers(Vector2 at)
    {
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
        _money.Text = $"{sim.Money:N0} $";
        _moneyGlow = Mathf.Max(0, _moneyGlow - (float)delta * 1.6f);
        _money.AddThemeColorOverride("font_color", UiTheme.Text.Lerp(MoneyBackColor, _moneyGlow));
        int removals = 0;
        foreach (var o in sim.Orders) if (o.Type == OrderType.Remove) removals++;
        _stats.Text = $"{sim.IncomePerMinute:N0} $ pro Minute\nRucksack: {sim.Player.Pocket} / {CrewRules.PocketSize} Kohle"
            + (sim.EnergySold > 0 ? $"\nStadt: {Mw(sim.City.SuppliedKw)} von {Mw(sim.City.DemandKw)} MW" : "")
            + (sim.City.Complete ? "\nDie ganze Stadt ist gebaut und hell" : "")
            + (sim.Orders.Count - removals is > 0 and var plans ? $"\nOffene Baupläne: {plans:N0}" : "")
            + (removals > 0 ? $"\nVorgemerkter Abriss: {removals:N0}" : "") + (Main.Paused ? "\nPAUSE" : "");
        var shown = _tools.Find(t => t.button.GetGlobalRect().HasPoint(Main.MouseScreen)); // Maus auf der Bauleiste
        _tip.Text = shown.button != null ? Facts(shown.tool) : Main.Tool == Tool.None ? TipFor(Main.Pointed) : PreviewTip();
        _tip.Visible = _tip.Text != "";
        _tip.Size = _tip.GetCombinedMinimumSize();
        var at = Main.MouseScreen + new Vector2(20, 16);
        var room = _root.Size - _tip.Size;
        if (shown.button != null) at = new Vector2(shown.button.GlobalPosition.X, _toolBar.GlobalPosition.Y - _tip.Size.Y - 8);
        else if (Main.KindOf(Main.Tool) != null) at.Y = Main.MouseScreen.Y - _tip.Size.Y - 60; // über der Bauvorschau
        if (at.X > room.X) at.X = Main.MouseScreen.X - 12 - _tip.Size.X; // am rechten Rand links neben die Maus
        _tip.Position = at.Clamp(Vector2.Zero, room.Max(Vector2.Zero));
        if (_newGameArmed != 0 && Time.GetTicksMsec() - _newGameArmed > 4000) _newGameArmed = 0;
        _newGame.Text = _newGameArmed != 0 ? "Wirklich? Nochmal" : "Neues Spiel";

        var next = sim.NextHelper;
        _helper.Text = next == null ? $"{CrewRules.Helpers[^1].Name}\nMaximum"
            : $"{next.Name}\n{next.Count} Stück, Baubereich {next.Reach:N0} Felder\n{next.Cost:N0} ${Why(next.Cost)}";
        // Geld wäre da, aber es muss noch für das erste Kraftwerk reichen
        string Why(long cost) => cost <= sim.Money && !sim.CanAfford(cost) ? "\nerst ein Kraftwerk bauen" : "";
        _helper.Visible = sim.HelperVisible;
        _helper.Disabled = next == null || !sim.CanAfford(next.Cost);

        foreach (var (b, tool, text) in _tools)
        {
            b.SetPressedNoSignal(Main.Tool == tool);
            b.Text = Main.KindOf(tool) is { } k ? $"{text}\n{sim.CostOf(k):N0} $" : text;
        }
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            _upgrades[i].Visible = sim.IsVisible(u);
            long cost = sim.CostOf(u);
            string name = u switch
            {
                Upgrade.MinerSpeed => $"Schnellere Minen ({sim.MinerSpeedPercent} %)",
                Upgrade.BeltSpeed => $"Schnellere Bänder ({sim.BeltSpeed * 100 / 12} %)",
                Upgrade.PlantPower => $"Stärkere Kraftwerke ({Mw(sim.PlantMaxKw)} MW)",
                _ => $"Dickere Kabel ({Mw(sim.CableMaxKw)} MW)",
            };
            _upgrades[i].Text = $"{name}\n{(cost < 0 ? "Maximum" : $"Stufe {sim.LevelOf(u) + 1}: {cost:N0} ${Why(cost)}")}";
            _upgrades[i].Disabled = !sim.CanAfford(cost);
        }
        int offers = Array.FindAll(_upgrades, x => x.Visible).Length + (sim.HelperVisible ? 1 + sim.HelperLevel : 0);
        if (_known < 0 || _upgradesOpen) _known = offers;
        _upgradePanel.Visible = offers > 0 && _upgradesOpen;
        _upgradeOpener.Visible = offers > 0 && !_upgradesOpen; // der Knopf kommt erst, wenn es etwas zu kaufen gibt
        _news.Visible = offers > _known;
        _news.Position = new Vector2(_news.GetParent<Control>().Size.X - 14, 6);
    }

    static readonly Color MoneyBackColor = new("9fd08c");
    float _moneyGlow;
    /// <summary>Die Geldanzeige leuchtet kurz auf, wenn ein Abriss Geld zurückbringt.</summary>
    public void MoneyBack() => _moneyGlow = 1;

    /// <summary>Solange es noch nichts zu kaufen gibt, passiert nichts.</summary>
    public void ToggleUpgrades() { if (_upgradePanel.Visible || _upgradeOpener.Visible) _upgradesOpen = !_upgradesOpen; }
    /// <summary>Wahr, wenn das Fenster offen war.</summary>
    public bool CloseUpgrades() { bool was = _upgradePanel.Visible; _upgradesOpen = false; return was; }

    void OnNewGame()
    {
        if (_newGameArmed == 0) _newGameArmed = Time.GetTicksMsec();
        else { _newGameArmed = 0; Main.NewGame(); }
    }

    static string Mw(int kw) => (kw / 1000.0).ToString("0.#");

    static string Reason(PlantLimit limit) => limit switch
    {
        PlantLimit.NoCable => ", kein Kabel",
        PlantLimit.NoCity => ", Kabel führt nicht zur Stadt",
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
        Tool.Miner => $"Fördert {Main.Sim.MinerRate(4):0.##} Kohle/s auf 4 Kohlefeldern\nJedes fehlende Feld kostet ein Viertel",
        Tool.Plant => $"Liefert bis {Mw(Main.Sim.PlantMaxKw)} MW\nVerbrennt dabei {Main.Sim.PlantMaxRate:0.##} Kohle/s\nBunker fasst {Plant.CoalCapacity} Kohle",
        Tool.Cable => $"Trägt bis {Mw(Main.Sim.CableMaxKw)} MW",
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
            EntityKind.Miner => $"{sim.MinerRate(sim.CoalUnder(at.X, at.Y)):0.##} Kohle/s",
            EntityKind.Plant => $"bis {sim.PlantMaxRate:0.##} Kohle/s",
            EntityKind.Belt => $"bis {sim.BeltMaxRate:0.##} Kohle/s",
            _ => "",
        };
    }

    /// <summary>Kurze Zahlen zu dem, worauf man zeigt.</summary>
    string TipFor(Entity? e) => e switch
    {
        Belt b => Rate(Main.Sim.RateOf(b), Main.Sim.BeltMaxRate),
        Miner m => Rate(Main.Sim.RateOf(m), Main.Sim.MinerRate(m.CoalCells)),
        Plant p => $"{Mw(p.LoadKw)} von {Mw(Main.Sim.PlantMaxKw)} MW{Reason(p.LimitNow)}\n{Rate(Main.Sim.RateOf(p), Main.Sim.PlantMaxRate)}\nKohle {p.Coal} / {Plant.CoalCapacity}",
        Cable c => $"{Mw(c.LoadKw)} von {Mw(Main.Sim.CableMaxKw)} MW",
        City t => $"{Mw(t.SuppliedKw)} von {Mw(t.DemandKw)} MW\n" + (t.Complete ? "fertig gebaut"
            : t.FullyLit ? $"baut an {t.ActiveSites} {(t.ActiveSites == 1 ? "Haus" : "Häusern")}, {(t.ReserveKw >= City.UsefulReserveKw ? "viel" : t.ReserveKw >= PowerRules.ReservePerSite ? "etwas" : "kaum")} Strom in Reserve\nwächst bis {Mw(City.GoalKw)} MW" : "braucht mehr Strom, der Bau ruht"),
        _ => "",
    };
}
