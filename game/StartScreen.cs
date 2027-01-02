using System;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Neues Spiel: Landschaft wählen, dann entsteht die Karte. Kommt nur, wenn es keinen Spielstand gibt.</summary>
public partial class StartScreen : CanvasLayer
{
    public required Action<World> Chosen;
    /// <summary>Die Spiele, die man mit „Neues Spiel“ zuletzt weggelegt hat. Wer sich nur verklickt hat, kommt so zurück, auch nach einem kurzen Zwischenspiel.</summary>
    public SaveFile.Found[] Before = [];
    /// <summary>Ein Stand in einem früheren Format liegt da. Nur beim ersten Spiel in dieser Version, danach weiß man es.</summary>
    public bool Outdated;
    /// <summary>Zeigt diesen Bildschirm noch einmal neu, nach dem Wechsel der Sprache.</summary>
    public required Action Again;
    const float Wide = 558;
    static string Waiting => T("Die Karte entsteht, das dauert ein paar Sekunden.");
    StartPicture _picture = null!;
    VBoxContainer _choice = null!;
    Label _wait = null!;
    Button _language = null!;
    LineEdit _word = null!;
    Difficulty _difficulty = Difficulty.Normal;

    public override void _Ready()
    {
        AddChild(_picture = new StartPicture());
        var room = new Control { Theme = UiTheme.Shared, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(room);
        room.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // links und senkrecht mittig, rechts bleibt das Bild frei
        var panel = new PanelContainer { AnchorTop = 0.5f, AnchorBottom = 0.5f, OffsetLeft = 56, GrowVertical = Control.GrowDirection.Both };
        room.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 6);
        panel.AddChild(margin);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(Wide, 0) };
        box.AddThemeConstantOverride("separation", 10);
        margin.AddChild(box);
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = T("Neues Spiel"), ThemeTypeVariation = UiTheme.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var other = Languages.All[Languages.Current == Fabrik.Sim.Language.German ? 1 : 0];
        var speak = Hud.MakeButton(new Vector2(110, 40));
        speak.Text = other.Name;
        speak.Pressed += () => { Settings.SetLanguage(other.Language); QueueFree(); Again(); };
        head.AddChild(_language = speak);
        box.AddChild(head);
        box.AddChild(_wait = new Label { Text = Waiting, CustomMinimumSize = new Vector2(0, 120), VerticalAlignment = VerticalAlignment.Center, Visible = false });
        box.AddChild(_choice = new VBoxContainer());
        _choice.AddThemeConstantOverride("separation", 8);
        foreach (var b in Biomes.All) Choice(b.Name, b.Description, b);
        Choice(T("Zufällig"), T("Die Karte entscheidet."), null);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = T("Name der Karte"), CustomMinimumSize = new Vector2(142, 0) });
        _word = new LineEdit { PlaceholderText = T("leer lassen = neue, zufällige Karte"), MaxLength = 40, CustomMinimumSize = new Vector2(0, 42), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(_word);
        _choice.AddChild(row);
        _choice.AddChild(Lines(T("Mit einem Namen, zum Beispiel „Kohletal“, kannst du dieselbe Karte später noch einmal spielen oder Freunden weitergeben. Dazu müssen auch Landschaft und Schwierigkeit gleich sein."), Wide));
        var level = new HBoxContainer();
        level.AddThemeConstantOverride("separation", 8);
        level.AddChild(new Label { Text = T("Schwierigkeit"), CustomMinimumSize = new Vector2(142, 0) });
        var group = new ButtonGroup();
        foreach (var (difficulty, name) in new[] { (Difficulty.Easy, T("Leicht")), (Difficulty.Normal, T("Mittel")), (Difficulty.Hard, T("Schwer")) })
        {
            var b = Hud.MakeButton(new Vector2(130, 44));
            b.ThemeTypeVariation = UiTheme.ToolButton;
            (b.Text, b.ToggleMode, b.ButtonGroup, b.ButtonPressed) = (name, true, group, difficulty == _difficulty);
            b.Pressed += () => _difficulty = difficulty;
            level.AddChild(b);
        }
        _choice.AddChild(level);
        _choice.AddChild(new Label { Text = T("Eine Karte hat 8 bis 12 Städte, je schwerer, desto mehr. Später wird auch das Geld knapper.") });
        if (Outdated) _choice.AddChild(Lines(T("Dein Spielstand aus einer früheren Version liegt noch im Ordner. Diese Version kann ihn nicht öffnen."), 560));
        foreach (var old in Before)
        {
            var back = Hud.MakeButton(new Vector2(0, 44));
            back.Text = T($"Zurück zum alten Spiel vom {Units.Day(old.When)}, Spieltag {old.Tick / World.DayTicks + 1:N0}");
            back.Pressed += () => { if (!SaveFile.BringBack(old.Path)) return; Main.BrokeBefore = false; GetTree().ReloadCurrentScene(); };
            _choice.AddChild(back);
        }
    }

    static Label Lines(string text, float width) => new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width, 0), MouseFilter = Control.MouseFilterEnum.Ignore };

    void Choice(string name, string text, Biome? biome)
    {
        var b = Hud.MakeButton(new Vector2(0, 90));
        b.Pressed += () => Make(biome);
        if (biome != null) b.MouseEntered += () => _picture.Show(biome);
        b.AddChild(new TextureRect { Texture = StartPicture.Card(biome), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Position = new Vector2(6, 6), MouseFilter = Control.MouseFilterEnum.Ignore });
        var lines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(152, 6) };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(new Label { Text = name, ThemeTypeVariation = UiTheme.Name, MouseFilter = Control.MouseFilterEnum.Ignore });
        var about = Lines(text, 396);
        about.AddThemeConstantOverride("line_spacing", 0);
        lines.AddChild(about);
        b.AddChild(lines);
        _choice.AddChild(b);
    }

    async void Make(Biome? biome)
    {
        if (biome != null) _picture.Show(biome);
        int seed = _word.Text.Trim() == "" ? Random.Shared.Next(1, int.MaxValue) : MapGenerator.SeedFromText(_word.Text);
        (_choice.Visible, _language.Visible, _wait.Visible, _wait.Text) = (false, false, true, Waiting);
        World world;
        try { world = await Task.Run(() => World.NewRegion(seed, biome, _difficulty, wet: true)); } // nebenher, damit das Fenster nicht einfriert
        catch (Exception e)
        {
            GD.PrintErr(e.ToString());
            _choice.Visible = _language.Visible = true; _wait.Text = T("Diese Karte ist nicht gelungen. Versuch einen anderen Namen oder eine andere Landschaft.");
            return;
        }
        QueueFree();
        Chosen(world);
    }
}
