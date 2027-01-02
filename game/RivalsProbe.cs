using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Kleine Szene, um das Vertragsfenster ohne Fabrik auszuprobieren und zu prüfen. Aufruf:
/// godot res://game/rivals_probe.tscn -- --stand=datei.json --folge=ordner,schritt;schritt;…
/// klick Text (drückt, was diesen Text zeigt, „Text#2“ das zweite davon) | bild name | rechne 60 (Sekunden) | geld 1000000 | groesse 1280 720 | tu PlacePrice 3 -1 0 (Befehl) | rad 3 x y
/// partner id, gehoert id, verhaeltnis id 60, kunden id 40 (setzt eine Firma, höchstens so viel Promille je Ort) | maus Text (zeigt darauf) | ist Text (muss zu sehen sein) | nicht Text (darf nicht) | sag (schreibt alles Sichtbare) | zu | auf
/// strom 5000 (MW aus der Heimat) | pruefung Coming (Stand der Prüfung) | punkt ja (gibt es Neues?) | fenster (baut das Fenster neu, wie nach einer Reise)
/// knapp id Evening (die Firma führt am ersten Ort, und dort fehlt etwas) | plant id 60 (die Firma will in so vielen Sekunden an einen Ort, an dem sie noch nicht ist)
/// Jeder Fehler beendet mit 1.
/// </summary>
public partial class RivalsProbe : Node
{
    World _world = null!;
    ContractsWindow _window = null!;
    Control _root = null!;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs().Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "");
        Languages.Use(Languages.Parse(args.GetValueOrDefault("sprache")) ?? Fabrik.Sim.Language.German);
        _world = SaveGame.Read(System.IO.File.ReadAllText(args["stand"]));
        for (int i = 0; i < 2 * World.TicksPerSecond; i++) _world.Step();
        var layer = new CanvasLayer(); AddChild(layer);
        layer.AddChild(new ColorRect { Color = new("55633f"), Size = new Vector2(8000, 8000) });
        layer.AddChild(_root = new Control { Theme = UiTheme.Shared });
        _root.AddChild(_window = new ContractsWindow { Game = () => _world, Closed = () => _window.Visible = false });
        _ = Guard(Run(args["folge"]));
    }

    public override void _Process(double delta) => _root.Size = GetViewport().GetVisibleRect().Size;

    async Task Guard(Task t)
    {
        try { await t; } catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); return; }
        DevTools.TellMissing();
        GetTree().Quit();
    }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    static string TextOf(Control c) => c switch { Button b => b.Text, Label l => l.Text, _ => "" };
    IEnumerable<Control> Texts => _window.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.IsVisibleInTree() && TextOf(c) != "");
    Control Find(string text)
    {
        var p = text.Split('#');
        p[0] = T(p[0]);
        var all = Texts.Where(c => TextOf(c) == p[0]).ToList();
        if (all.Count == 0) all = Texts.Where(c => TextOf(c).Contains(p[0])).ToList();
        int n = p.Length > 1 ? int.Parse(p[1]) - 1 : 0;
        return n < all.Count ? all[n] : throw new Exception($"„{text}“ ist nicht zu sehen");
    }
    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    async Task Run(string all)
    {
        int cut = all.IndexOf(','); string folder = all[..cut];
        await Frames(3);
        _window.Toggle();
        if (!_window.Visible) throw new Exception("Das Fenster geht nicht auf");
        await Frames(3);
        foreach (var step in all[(cut + 1)..].Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var p = step.Split(' ', StringSplitOptions.RemoveEmptyEntries); string rest = step[p[0].Length..].Trim();
            var m = _world.Realm.Rivals;
            Rival Firm() => m.All.First(r => r.Info.Id == p[1]);
            switch (p[0])
            {
                case "klick":
                {
                    var c = Find(rest);
                    if (c is Button { Disabled: true }) throw new Exception($"„{rest}“ ist aus");
                    for (Node? n = c; n != null; n = n.GetParent()) if (n is ScrollContainer list) { list.EnsureControlVisible(c); await Frames(2); } // wie ein Mensch: erst hinrollen
                    var at = c.GetGlobalRect().GetCenter();
                    Push(new InputEventMouseMotion { Position = at, GlobalPosition = at });
                    foreach (bool down in new[] { true, false }) { Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down }); await Frames(1); }
                    break;
                }
                case "rad": for (int i = 0; i < int.Parse(p[1]); i++) { var at = new Vector2(int.Parse(p[2]), int.Parse(p[3])); foreach (bool down in new[] { true, false }) Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.WheelDown, Pressed = down }); } break;
                case "maus": { var at = Find(rest).GetGlobalRect().GetCenter(); Push(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Frames(2); GD.Print($"Maus über {GetViewport().GuiGetHoveredControl()} {GetViewport().GuiGetHoveredControl()?.GetClass()}"); break; }
                case "bild": await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{folder}/{p[1]}.png"); GD.Print($"Bild {p[1]}"); break;
                case "rechne": for (int i = 0; i < int.Parse(p[1]) * World.TicksPerSecond; i++) _world.Step(); break;
                case "geld": _world.Money = long.Parse(p[1]); break;
                case "groesse": GetWindow().Size = new Vector2I(int.Parse(p[1]), int.Parse(p[2])); await Frames(5); break;
                case "tu": GD.Print($"{step}: {_world.Do(Enum.Parse<CommandType>(p[1]), p.Length > 2 ? int.Parse(p[2]) : 0, p.Length > 3 ? int.Parse(p[3]) : 0, c: p.Length > 4 ? int.Parse(p[4]) : 0)}"); break;
                case "partner": Firm().State = RivalState.Partner; break;
                case "gehoert": Firm().State = RivalState.Owned; break;
                case "verhaeltnis": Firm().Mood = int.Parse(p[2]) * 1000; break;
                case "kunden": foreach (var shares in Firm().Shares) for (int i = 0; i < (shares?.Length ?? 0); i++) shares![i] = Math.Min(shares[i], int.Parse(p[2]) * 1000); break;
                case "strom": _world.Realm.FactoryMw = int.Parse(p[1]); break;
                case "pruefung": (_world.Realm.Top!.Exam, _world.Realm.Top.ExamStart) = (Enum.Parse<ExamState>(p[1]), _world.Tick + 5 * 60 * World.TicksPerSecond); break;
                case "punkt": if (_window.AnyNews != (p[1] == "ja")) throw new Exception($"Punkt am Knopf: {_window.AnyNews}. {string.Join(" ", m.News.Select(m.TextOf))}"); break;
                case "fenster": _window.QueueFree(); _root.AddChild(_window = new ContractsWindow { Game = () => _world, Closed = () => _window.Visible = false }); await Frames(3); break;
                case "plant":
                {
                    var r = Firm(); var b = _world.Realm.Top!;
                    (r.Target, r.EnterAt) = (b.Places.First(q => !q.Own && r.ShareAt(b.Spec.Layer, q.Index) == 0).Index, _world.Tick + int.Parse(p[2]) * World.TicksPerSecond);
                    break;
                }
                case "knapp":
                {
                    var place = _world.Realm.Top!.Places.First(q => q.Connected && !q.Own);
                    foreach (var r in m.All) if (r.Shares[(int)_world.Realm.Top.Spec.Layer] is { } s) s[place.Index] = r == Firm() ? 900_000 : 0;
                    (place.Firm, place.Limit) = (false, Enum.Parse<PlaceLimit>(p[2]));
                    break;
                }
                case "ist": Find(rest); break;
                case "nicht": if (Texts.Any(c => TextOf(c).Contains(rest))) throw new Exception($"„{rest}“ ist zu sehen"); break;
                case "sag": GD.Print(string.Join(" | ", Texts.Select(TextOf))); break;
                case "zu": _window.Visible = false; break;
                case "auf": _window.Toggle(); break;
                default: throw new Exception($"Schritt „{step}“ kenne ich nicht");
            }
            await Frames(3);
            // Nichts darf aus dem Fenster ragen oder abgeschnitten sein
            foreach (var c in Texts) if (c is Label { ClipText: false, AutowrapMode: TextServer.AutowrapMode.Off } l && l.Size.X + 0.5f < l.GetMinimumSize().X) throw new Exception($"„{l.Text}“ passt nicht hinein");
        }
    }
}
