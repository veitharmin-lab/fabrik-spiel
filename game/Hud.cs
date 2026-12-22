using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Geldanzeige, Bauleiste und Upgrades.</summary>
public partial class Hud : CanvasLayer
{
    public required Main Main;
    Label _money = null!, _stats = null!;
    readonly List<(Button button, Tool tool, string text)> _tools = new();
    Button _helper = null!;
    readonly Button[] _upgrades = new Button[World.UpgradeCount];

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var info = Panel(root, Control.LayoutPreset.TopLeft);
        _money = new Label();
        _money.AddThemeFontSizeOverride("font_size", 34);
        _money.AddThemeColorOverride("font_color", new Color(1, 0.88f, 0.4f));
        info.AddChild(_money);
        _stats = new Label();
        info.AddChild(_stats);

        var ups = Panel(root, Control.LayoutPreset.TopRight);
        ups.AddChild(new Label { Text = "Upgrades" });
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            var b = MakeButton(new Vector2(270, 58));
            b.Pressed += () => Main.Sim.TryBuy(u);
            _upgrades[i] = b;
            ups.AddChild(b);
        }
        _helper = MakeButton(new Vector2(270, 80));
        _helper.Pressed += () => Main.Sim.TryBuyHelper();
        ups.AddChild(_helper);

        Panel(root, Control.LayoutPreset.CenterLeft).AddChild(new MarketPanel { Main = Main });

        var bottom = Panel(root, Control.LayoutPreset.CenterBottom);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bottom.AddChild(row);
        foreach (var (tool, text) in new[] { (Tool.Belt, "[1] Förderband"), (Tool.Miner, "[2] Mine"), (Tool.Smelter, "[3] Schmelzofen"), (Tool.Demolish, "[X] Abriss") })
        {
            var b = MakeButton(new Vector2(170, 60));
            b.ToggleMode = true;
            b.Pressed += () => Main.Select(tool);
            _tools.Add((b, tool, text));
            row.AddChild(b);
        }
        bottom.AddChild(new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Text = "WASD laufen   |   Maus auf Erz gedrückt halten: abbauen   |   Q weglegen   |   R drehen   |   F Bots schicken   |   Rechtsklick abreißen   |   Mausrad Zoom   |   M Markt   |   Leertaste Pause",
        });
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
        if (preset == Control.LayoutPreset.CenterLeft) panel.GrowVertical = Control.GrowDirection.Both;
        if (preset == Control.LayoutPreset.CenterBottom) panel.GrowVertical = Control.GrowDirection.Begin;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        panel.AddChild(margin);
        var box = new VBoxContainer();
        margin.AddChild(box);
        return box;
    }

    internal static Button MakeButton(Vector2 size) => new() { CustomMinimumSize = size, FocusMode = Control.FocusModeEnum.None };

    public override void _Process(double delta)
    {
        var sim = Main.Sim;
        _money.Text = $"{sim.Money:N0} $";
        _stats.Text = $"{sim.IncomePerMinute:N0} $ pro Minute\nPlatten verkauft: {sim.PlatesSold:N0}{(sim.Orders.Count > 0 ? $"\nOffene Baupläne: {sim.Orders.Count:N0}" : "")}{(Main.Paused ? "\nPAUSE" : "")}";

        var next = sim.NextHelper;
        _helper.Text = next == null ? $"{CrewRules.Helpers[^1].Name}\nMaximum"
            : $"{next.Name}\n{next.Count} Stück, Baubereich {next.Reach:N0} Felder\n{next.Cost:N0} $";
        _helper.Disabled = next == null || next.Cost > sim.Money;

        foreach (var (b, tool, text) in _tools)
        {
            b.SetPressedNoSignal(Main.Tool == tool);
            b.Text = Main.KindOf(tool) is { } k ? $"{text}\n{sim.CostOf(k):N0} $" : text;
        }
        for (int i = 0; i < _upgrades.Length; i++)
        {
            var u = (Upgrade)i;
            _upgrades[i].Visible = u != Upgrade.MarketDemand || sim.Market.Open;
            long cost = sim.CostOf(u);
            string name = u switch
            {
                Upgrade.MinerSpeed => $"Schnellere Minen ({sim.MinerSpeedPercent} %)",
                Upgrade.BeltSpeed => $"Schnellere Bänder ({sim.BeltSpeed * 100 / 12} %)",
                Upgrade.SmelterSpeed => $"Schnellere Öfen ({sim.SmelterSpeedPercent} %)",
                Upgrade.MarketDemand => $"Werbung für den Markt ({sim.MarketDemandPercent} %)",
                _ => $"Wertvollere Platten ({sim.PlateValue} $)",
            };
            _upgrades[i].Text = $"{name}\n{(cost < 0 ? "Maximum" : $"Stufe {sim.LevelOf(u) + 1}: {cost:N0} $")}";
            _upgrades[i].Disabled = cost < 0 || cost > sim.Money;
        }
    }
}
