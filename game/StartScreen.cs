using System;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Neues Spiel: Landschaft wählen, dann entsteht die Karte. Kommt nur, wenn es keinen Spielstand gibt.</summary>
public partial class StartScreen : CanvasLayer
{
    public required Action<World> Chosen;
    VBoxContainer _choice = null!;
    Label _wait = null!;
    LineEdit _word = null!;
    Difficulty _difficulty = Difficulty.Normal;

    public override void _Ready()
    {
        var back = new ColorRect { Color = new Color("1a1f1c"), Theme = UiTheme.Shared };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(back);
        var center = new CenterContainer();
        back.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 12);
        panel.AddChild(margin);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(730, 0) };
        box.AddThemeConstantOverride("separation", 12);
        margin.AddChild(box);
        box.AddChild(new Label { Text = "Neues Spiel", ThemeTypeVariation = UiTheme.Title });
        box.AddChild(_wait = new Label { Text = "Die Karte entsteht, das dauert ein paar Sekunden.", CustomMinimumSize = new Vector2(0, 120), VerticalAlignment = VerticalAlignment.Center, Visible = false });
        box.AddChild(_choice = new VBoxContainer());
        _choice.AddThemeConstantOverride("separation", 10);
        foreach (var b in Biomes.All) Choice(b.Name, b.Description, b);
        Choice("Zufällig", "Die Karte entscheidet.", null);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        row.AddChild(new Label { Text = "Kartenwort", CustomMinimumSize = new Vector2(124, 0) });
        _word = new LineEdit { PlaceholderText = "leer = jedes Mal eine andere", MaxLength = 40, CustomMinimumSize = new Vector2(330, 44) };
        row.AddChild(_word);
        _choice.AddChild(row);
        var level = new HBoxContainer();
        level.AddThemeConstantOverride("separation", 8);
        level.AddChild(new Label { Text = "Schwierigkeit", CustomMinimumSize = new Vector2(130, 0) });
        var group = new ButtonGroup();
        foreach (var (difficulty, name) in new[] { (Difficulty.Easy, "Leicht"), (Difficulty.Normal, "Mittel"), (Difficulty.Hard, "Schwer") })
        {
            var b = Hud.MakeButton(new Vector2(140, 44));
            b.ThemeTypeVariation = UiTheme.ToolButton;
            (b.Text, b.ToggleMode, b.ButtonGroup, b.ButtonPressed) = (name, true, group, difficulty == _difficulty);
            b.Pressed += () => _difficulty = difficulty;
            level.AddChild(b);
        }
        level.AddChild(new Label { Text = "Schwerer heißt meist mehr Städte." });
        _choice.AddChild(level);
        _choice.AddChild(new Label { Text = "Eine Karte hat 8 bis 12 Städte. Gleiches Wort, gleiche Landschaft und gleiche Schwierigkeit\nergeben immer dieselbe Karte, auch bei deinen Freunden." });
    }

    void Choice(string name, string text, Biome? biome)
    {
        var b = Hud.MakeButton(new Vector2(0, 74));
        b.Pressed += () => Make(biome);
        var lines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(16, 8) };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(new Label { Text = name, ThemeTypeVariation = UiTheme.Name, MouseFilter = Control.MouseFilterEnum.Ignore });
        lines.AddChild(new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore });
        b.AddChild(lines);
        _choice.AddChild(b);
    }

    async void Make(Biome? biome)
    {
        int seed = _word.Text.Trim() == "" ? Random.Shared.Next(1, int.MaxValue) : MapGenerator.SeedFromText(_word.Text);
        _choice.Visible = false; _wait.Visible = true;
        World world;
        try { world = await Task.Run(() => World.NewRegion(seed, biome, _difficulty)); } // nebenher, damit das Fenster nicht einfriert
        catch (Exception e)
        {
            GD.PrintErr(e.ToString());
            _choice.Visible = true; _wait.Text = "Diese Karte ist nicht gelungen. Versuch ein anderes Wort oder eine andere Landschaft.";
            return;
        }
        QueueFree();
        Chosen(world);
    }
}
