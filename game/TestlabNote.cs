using System;
using System.Linq;
using Fabrik.Sim;
using Fabrik.Testlabor;
using Godot;

namespace Fabrik;

/// <summary>Der Zettel am Rand, solange eine Partie aus dem Testlabor läuft: Testfrage, Spielzeit und der Weg zurück. Ein Klick klappt ihn zu.</summary>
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
    bool? _map;
    double _better;
    bool _tucked; // zugeklappt, weil die Übersicht vor dem Abreißen daneben steht
    readonly Fabrik.Sim.Language _language = Languages.Current;

    /// <summary>Hier hält die Partie von selbst an, damit zwei Läufe gleich lang sind.</summary>
    public static long StopAt(LabGame g) => g.Result == null && Testlab.Catalog?.Find(g.Template)?.Halt is { } s ? g.StartTick + (long)s * World.TicksPerSecond : long.MaxValue;

    public override void _Ready()
    {
        Layer = 1; // unter der Anzeige: Klappt dort beim Draufzeigen eine Tafel auf, liegt sie darüber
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
        name.Pressed += () => (_more.Visible, _tucked) = (!_more.Visible, false);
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
            + (r.Contracts > 0 ? "\n" + T($"Aus Verträgen {r.Contracts:N0} $") : "") + (r.Fines > 0 ? "\n" + T($"Strafen {r.Fines:N0} $") : "") + (r.Points > 0 ? "\n" + T($"{r.Points:N0} Forschungspunkte") : "");
    }

    public override void _Process(double delta)
    {
        if (_language != Languages.Current) { SetProcess(false); Main.AddChild(new TestlabNote { Main = Main }); QueueFree(); return; }
        Scale = Vector2.One * (Settings.UiScale / 100f);
        _root.Size = GetViewport().GetVisibleRect().Size / Scale;
        Visible = !Main.Traveling && !Main.Hud.MenuOpen && Place(delta);
        Main.NoteRect = Visible ? _panel.GetRect() : default;
        if (Testlab.Current is not { } game) return;
        int second = (int)((Main.Sim.Tick - game.StartTick) / World.TicksPerSecond);
        if (second != _second) { _second = second; _time.Text = Main.StopAt == long.MaxValue ? T($"{second / 60}:{second % 60:00}") : T($"{second / 60}:{second % 60:00} von {_entry!.Halt!.Value / 60}:{_entry.Halt.Value % 60:00}"); }
        if (Main.Sim.Tick < Main.StopAt || _on.Visible) return;
        var w = Main.Sim;
        Testlab.Current = game = game with { Result = new(second, w.Money, w.ContractIncome - game.StartContracts, w.Fines - game.StartFines, w.Labs.Count > 0 ? w.Points : 0) };
        LabCatalog.Note(game); Main.Save();
        Show(game.Result!); _on.Visible = _more.Visible = true;
    }

    /// <summary>
    /// Ein freier Platz neben allen Leisten und Fenstern, in der Fabrik möglichst links unter der Kasse, über der Landkarte möglichst rechts unter den Knöpfen.
    /// Ist der alte noch frei, bleibt er erst einmal dort, damit er nicht springt. Ist keiner frei oder deckt ein Fenster alles zu, verschwindet er so lange.
    /// </summary>
    bool Place(double delta)
    {
        if (Main.Hud.FullOpen) return false;
        bool map = Main.OnMap; const float edge = 12, air = 10;
        var size = _panel.GetCombinedMinimumSize(); _panel.Size = size; // schrumpft mit, wenn er zugeklappt wird
        var clearing = Main.Hud.ClearingRect; var boxes = Main.PanelsHere.Where(r => r != clearing).ToList();
        bool Free(Vector2 at) => at.X >= edge && at.Y >= edge && at.X + size.X <= _root.Size.X - edge + 1 && at.Y + size.Y <= _root.Size.Y - edge + 1 && !boxes.Any(r => r.Intersects(new Rect2(at, size)));
        var spots = from x in boxes.Select(r => r.End.X + air).Concat([edge, _root.Size.X - edge - size.X])
                    from y in boxes.Select(r => r.End.Y + air).Append(edge)
                    where Free(new(x, y)) orderby (map ? _root.Size.X - x : x) + 2 * y select (Vector2?)new Vector2(x, y).Round();
        if (spots.FirstOrDefault() is not { } best) return false;
        _better = _panel.Position == best ? 0 : _better + delta;
        if (_map != map || _better > 1.5 || !Free(_panel.Position)) (_panel.Position, _map, _better) = (best, map, 0);
        // Die Übersicht vor dem Abreißen ist gerade wichtiger: Der Zettel klappt zu, und reicht das nicht, verschwindet er so lange
        if (!clearing.HasArea()) { if (_tucked) (_more.Visible, _tucked) = (true, false); return true; }
        if (!clearing.Intersects(_panel.GetRect())) return true;
        if (_more.Visible) { (_more.Visible, _tucked) = (false, true); _panel.Size = _panel.GetCombinedMinimumSize(); }
        return !clearing.Intersects(_panel.GetRect());
    }
}
