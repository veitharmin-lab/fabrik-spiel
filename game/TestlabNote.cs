using System;
using Fabrik.Sim;
using Fabrik.Testlabor;
using Godot;

namespace Fabrik;

/// <summary>Der Zettel oben in der Mitte, solange eine Partie aus dem Testlabor läuft: Testfrage, Spielzeit und der Weg zurück. Ein Klick klappt ihn zu.</summary>
public sealed partial class TestlabNote : CanvasLayer
{
    public required Main Main;
    const float Wide = 440;
    Control _root = null!;
    PanelContainer _panel = null!;
    Control _more = null!;
    Label _time = null!, _result = null!;
    Button _on = null!;
    LabEntry? _entry;
    int _second = -1;
    readonly Fabrik.Sim.Language _language = Languages.Current;

    /// <summary>Hier hält die Partie von selbst an, damit zwei Läufe gleich lang sind.</summary>
    public static long StopAt(LabGame g) => g.Result == null && Testlab.Catalog?.Find(g.Template)?.Halt is { } s ? g.StartTick + (long)s * World.TicksPerSecond : long.MaxValue;

    public override void _Ready()
    {
        Layer = 3; // über Anzeige und Landkarten, unter dem Vorhang der Reise
        var game = Testlab.Current!;
        _entry = Testlab.Catalog?.Find(game.Template);
        _root = new Control { Theme = UiTheme.Shared, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_root);
        _root.AddChild(_panel = new PanelContainer());
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(box);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 12);
        box.AddChild(head);
        var name = new Button { Flat = true, FocusMode = Control.FocusModeEnum.None, Text = Testlab.NameOf(game), TooltipText = "", Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (string state in (string[])["normal", "hover", "pressed", "hover_pressed"]) name.AddThemeStyleboxOverride(state, new StyleBoxEmpty()); // bündig mit der Frage darunter
        name.Pressed += () => _more.Visible = !_more.Visible;
        head.AddChild(name);
        head.AddChild(_time = new Label { VerticalAlignment = VerticalAlignment.Center });

        _more = new VBoxContainer();
        box.AddChild(_more);
        if (_entry != null) _more.AddChild(new Label { Text = _entry.Frage.ToString(), AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Wide, 0) });
        _more.AddChild(_result = new Label { ThemeTypeVariation = UiTheme.Name, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Wide, 0), Visible = false });
        var row = new HBoxContainer();
        _more.AddChild(row);
        Button Key(string text, Action pressed) { var b = Hud.MakeButton(new Vector2(140, 40)); b.Text = text; b.Pressed += pressed; row.AddChild(b); return b; }
        _on = Key(T("Weiterspielen"), () => { Main.StopAt = long.MaxValue; _on.Visible = false; });
        _on.Visible = false;
        Key(T("Von vorn"), () => { Main.Save(); Testlab.Open(Testlab.Begin(_entry!)); Main.Restart(); }).Visible = _entry != null;
        Key(T("Zum Testlabor"), Main.NewGame);
        if (game.Result is { } r) Show(r);
    }

    void Show(LabResult r)
    {
        _result.Visible = true;
        _result.Text = T($"Nach {r.Seconds} Sekunden: {r.Money:N0} $ auf dem Konto")
            + (r.Contracts > 0 ? "\n" + T($"Aus Verträgen {r.Contracts:N0} $") : "") + (r.Fines > 0 ? "\n" + T($"Strafen {r.Fines:N0} $") : "");
    }

    public override void _Process(double delta)
    {
        if (_language != Languages.Current) { SetProcess(false); Main.AddChild(new TestlabNote { Main = Main }); QueueFree(); return; }
        Scale = Vector2.One * (Settings.UiScale / 100f);
        _root.Size = GetViewport().GetVisibleRect().Size / Scale;
        Visible = !Main.Traveling && !Main.Hud.MenuOpen && !Main.Hud.ClearingRect.Intersects(_panel.GetRect()); // die Übersicht vor dem Abreißen ist gerade wichtiger
        Place();
        if (Testlab.Current is not { } game) return;
        int second = (int)((Main.Sim.Tick - game.StartTick) / World.TicksPerSecond);
        if (second != _second) { _second = second; _time.Text = Main.StopAt == long.MaxValue ? T($"{second / 60}:{second % 60:00}") : T($"{second / 60}:{second % 60:00} von {_entry!.Halt!.Value / 60}:{_entry.Halt.Value % 60:00}"); }
        if (Main.Sim.Tick < Main.StopAt || _on.Visible) return;
        var w = Main.Sim;
        Testlab.Current = game = game with { Result = new(second, w.Money, w.ContractIncome - game.StartContracts, w.Fines - game.StartFines) };
        LabCatalog.Note(game); Main.Save();
        Show(game.Result!); _on.Visible = _more.Visible = true;
    }

    /// <summary>Oben zwischen Kasse und Knöpfen. Reicht der Platz dort nicht, zum Beispiel bei großer Oberfläche, rechts unter den Knöpfen.</summary>
    void Place()
    {
        float left = 0, size = _panel.Size.X; var corner = Main.Hud.CornerRect;
        foreach (var r in Main.HudPanels) if (r.Position.Y < 60 && r.Position.X < 60) left = Mathf.Max(left, r.End.X);
        _panel.Size = Vector2.Zero; // schrumpft mit, wenn er zugeklappt wird
        float room = (Main.Hud.CornerShown ? corner.Position.X : _root.Size.X) - left;
        _panel.Position = room >= size + 24 ? new(left + (room - size) / 2, 12) : new(_root.Size.X - size - 12, corner.End.Y + 10);
    }
}
