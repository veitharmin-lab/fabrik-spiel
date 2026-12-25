using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Kleine Szene, um die Bedienung der Ebenen ohne Fabrik auszuprobieren und zu prüfen. Aufruf:
/// godot res://game/board_probe.tscn -- --stand=datei.json [--folge=ordner,schritt;schritt;…]
/// Ohne Folge spielt man selbst. Schritte einer Folge, Werte mit Leerzeichen getrennt:
/// ebene 0..2 (hinspringen) | nah 2 x y (zweifach, Mitte auf Feld x y) | maus x y | feld x y (Maus auf Feld) | ort 3 (Maus auf Ort) | werk Coal 0 (Maus auf Werk) | zeig Coal (Tafel dazu, auch wenn es verdeckt liegt), zeig Line 3, zeig Ort 2, zeig Leer (leeres Kohlewerk), zeig Plan (Ort, der einen Bauplan nehmen kann) | klick | rechts | druck | los | rad 1 (oder -1)
/// taste X (Name aus Godots Key) | bild name | warte 0.5 (Sekunden, Spiel läuft) | rechne 60 (Sekunden, nur rechnen) | uhr 0.8 (Tageszeit, nur Anzeige)
/// wissen (alles erforschen) | leere Coal (alle Kohlefelder sind leer) | baue Institute 2 (an den besten Stellen, kostet Geld) | rohr (von einer Bohrung zum nächsten Gaskraftwerk) | geld 1000000 | tu BoardBuild a b c (Befehl) | groesse 1280 720 | klickknopf Text (drückt den ersten sichtbaren Knopf mit diesem Text) | sag (schreibt, was sichtbar ist)
/// ui 125 (Größe der Oberfläche) | laufe 3 (Sekunden in groben Schritten) | mess 200 (Rechenzeit der Bedienung je Bild, ohne Grafik) | passt (prüft, ob etwas aus dem Fenster ragt oder Text abgeschnitten ist)
/// pruefung Running 300 12 (stellt die Prüfung der offenen Ebene ein: Zustand, Beginn in Sekunden ab jetzt, so lange war es schon dunkel)
/// kunden (auf der offenen Ebene gehören alle Kunden dir)
/// Jeder Fehler beendet mit 1.
/// </summary>
public partial class BoardProbe : Node
{
    readonly Dictionary<string, string> _args = new();
    World _world = null!;
    RealmView _view = null!;
    BoardUi _ui = null!;
    double _rest;
    bool _manual;
    int? _clock;
    Vector2 _mouse = new(800, 450);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var p = a.TrimStart('-').Split('=', 2); _args[p[0]] = p.Length > 1 ? p[1] : ""; }
        Languages.Use(Languages.Parse(_args.GetValueOrDefault("sprache")) ?? Fabrik.Sim.Language.German);
        _world = SaveGame.Read(System.IO.File.ReadAllText(_args["stand"]));
        for (int i = 0; i < 2 * World.TicksPerSecond; i++) _world.Step(); // damit wieder Strom fließt
        var home = Climates.Of(_world.Regions.HomeBiomeId);
        var back = new CanvasLayer { Layer = 0 }; AddChild(back);
        back.AddChild(_view = new RealmView(_world.Regions.HomeSeed, home, l => _world.Realm.MapOf(l), l => _world.Realm[l]));
        var front = new CanvasLayer { Layer = 5 }; AddChild(front);
        front.AddChild(_ui = new BoardUi { World = () => _world, Map = _view });
        _view.Camera.Show(_view.Camera.Opened ?? Layer.Country);
        if (_args.TryGetValue("folge", out var steps)) { _manual = true; _ = Guard(Run(steps)); }
    }

    int Day => _clock ?? _world.DayTick;

    public override void _Process(double delta)
    {
        if (_manual) return;
        for (_rest = Math.Min(_rest + delta * World.TicksPerSecond, 10); _rest >= 1; _rest--) _world.Step();
        _view.Step(delta, _world.Tick, Day);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_ui.Handle(e)) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } b) _view.Camera.ZoomBy(b.ButtonIndex == MouseButton.WheelUp ? 1.15 : 1 / 1.15, b.Position);
        if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m) _view.Camera.DragBy(m.Relative);
    }

    // ---- Folge ----

    async Task Guard(Task t)
    {
        try { await t; } catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); return; }
        DevTools.TellMissing();
        GetTree().Quit();
    }

    async Task Frame(double delta = 1 / 60.0)
    {
        _view.Step(delta, _world.Tick, Day);
        if (DisplayServer.GetName() == "headless") await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // ohne Bild wird nie gezeichnet
        else await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }

    async Task Run(string all)
    {
        int cut = all.IndexOf(','); string folder = all[..cut];
        while (!_view.Settled) await Frame(0.02);
        _view.SkipLift();
        await Frames(3);
        foreach (var step in all[(cut + 1)..].Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var p = step.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double N(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
            var at = _mouse;
            switch (p[0])
            {
                case "ebene": { var l = (Layer)(int)N(1); Jump(l, 1, null); await Frames(30); break; }
                case "nah": Jump(_ui.Layer ?? throw new Exception("Keine Ebene offen"), N(1), p.Length > 3 ? ((int)N(2), (int)N(3)) : null); await Frames(12); break;
                case "maus": Move(new Vector2((float)N(1), (float)N(2))); break;
                case "feld": Move(_view.PointOf(_ui.Board.Map.Cell((int)N(1), (int)N(2)))); break;
                case "ort": Move(_view.PointOf(_ui.Board.Places[(int)N(1)].Cell)); break;
                case "werk": Move(_view.PointOf(_ui.Board.Stations.Where(o => o.Kind == Enum.Parse<StationKind>(p[1])).ElementAt(p.Length > 2 ? (int)N(2) : 0).Cell)); break;
                case "zeig": _ui.Select(p[1] == "Line" ? _ui.Board.Lines[(int)N(2)] : p[1] == "Ort" ? _ui.Board.Places[(int)N(2)] : p[1] == "Plan" ? _ui.Board.Places.FirstOrDefault(_ui.Board.CanCopy) : p[1] == "Leer" ? _ui.Board.Stations.FirstOrDefault(_ui.Board.CanConvert) : _ui.Board.Stations.FirstOrDefault(o => o.Kind == Enum.Parse<StationKind>(p[1]))); await Frames(2); break;
                case "klick": Button(MouseButton.Left, true); await Frames(2); Button(MouseButton.Left, false); break;
                case "rechts": Button(MouseButton.Right, true); await Frames(2); Button(MouseButton.Right, false); break;
                case "druck": Button(MouseButton.Left, true); break;
                case "los": Button(MouseButton.Left, false); break;
                case "rad": Button(N(1) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true); break;
                case "taste": { var k = Enum.Parse<Key>(p[1]); foreach (bool down in new[] { true, false }) Push(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = down }); break; }
                case "bild": await Frames(3); GetViewport().GetTexture().GetImage().SavePng($"{folder}/{p[1]}.png"); GD.Print($"Bild {p[1]}"); break;
                case "warte": for (double t = 0; t < N(1); t += 1 / 60.0) { for (_rest += World.TicksPerSecond / 60.0; _rest >= 1; _rest--) _world.Step(); await Frame(); } break;
                case "rechne": for (int i = 0; i < N(1) * World.TicksPerSecond; i++) _world.Step(); break;
                case "wissen":
                    _world.Realm.Research.Give(_ui.Board.Spec.Layer, 1_000_000, 100_000);
                    foreach (var tech in RealmTree.In(_ui.Board.Spec.Layer).OrderBy(o => o.Step)) _world.Do(CommandType.BoardResearch, (int)tech.Tech, c: (int)_ui.Board.Spec.Layer);
                    GD.Print($"Unbekannt bleibt: {string.Join(", ", RealmTree.In(_ui.Board.Spec.Layer).Where(o => !_world.Realm.Research.Knows(o.Tech)).Select(o => o.Name))}");
                    break;
                case "baue":
                {
                    var b = _ui.Board; var k = Enum.Parse<StationKind>(p[1]);
                    for (int i = 0; i < (p.Length > 2 ? N(2) : 1); i++)
                    {
                        var cells = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(k, c) == BuildLimit.None).ToList();
                        if (cells.Count == 0) { GD.Print($"{k} passt nirgends hin"); break; }
                        int cell = k is StationKind.Gas or StationKind.GasWell ? cells.MinBy(c => b.Stations.Where(o => o.Kind is StationKind.Gas or StationKind.GasWell && o.Kind != k).Select(o => b.Map.Distance(o.Cell, c)).Append(9_999).Min()) : cells.MaxBy(c => b.MeanPercent(k, c) - (b.Quote(k, c).To < 0 ? 1_000 : 0));
                        GD.Print($"{k} auf {b.Map.X(cell)} {b.Map.Y(cell)}: {_world.Do(CommandType.BoardBuild, cell, (int)k, c: (int)b.Spec.Layer)}");
                    }
                    break;
                }
                case "rohr":
                {
                    var b = _ui.Board;
                    var (w, g) = b.Stations.Where(o => o.Kind == StationKind.GasWell).SelectMany(w => b.Stations.Where(o => o.Kind == StationKind.Gas).Select(g => (w.Cell, g.Cell))).Where(o => b.CanJoin(LineKind.Pipe, o.Item1, o.Item2)).MinBy(o => b.Map.Distance(o.Item1, o.Item2));
                    GD.Print($"Rohr: {_ui.Send(CommandType.BoardJoin, w, g, LineKind.Pipe)}");
                    break;
                }
                case "leere": foreach (var f in _ui.Board.Map.Fields.Where(f => f.Kind == Enum.Parse<Deposit>(p[1]))) f.Left = 0; break;
                case "uhr": _clock = (int)(N(1) * World.DayTicks); break;
                case "geld": _world.Money = (long)N(1); break;
                case "tu": { long got = _world.Do(Enum.Parse<CommandType>(p[1]), p.Length > 2 ? (int)N(2) : 0, p.Length > 3 ? (int)N(3) : 0, c: p.Length > 4 ? (int)N(4) : 0); GD.Print($"{step}: {got}"); break; }
                case "kunden": foreach (var r in _world.Realm.Rivals.All) if (r.Shares[(int)_ui.Board.Spec.Layer] is { } shares) Array.Clear(shares); break;
                case "pruefung": { var b = _ui.Board; (b.Exam, b.ExamStart, b.ExamDark) = (Enum.Parse<ExamState>(p[1]), b.Now + (p.Length > 2 ? (long)N(2) * World.TicksPerSecond : 0), p.Length > 3 ? (int)N(3) : 0); break; }
                case "einzeln": // Orte, die nur noch an einer Fernleitung hängen, stehen danach in der Belastungsprobe im Dunkeln
                {
                    var b = _ui.Board;
                    foreach (var pl in b.Places.Where(o => !o.Own))
                    {
                        var far = b.Lines.Where(l => l.Kind == LineKind.Power && l.Far && (l.A == pl.Cell || l.B == pl.Cell)).OrderByDescending(l => Math.Abs(l.Flow)).ToList();
                        GD.Print($"  {pl.Name}: {far.Count} Fernleitungen am Ort");
                        if (p.Length > 1 && pl.Index == (int)N(1)) foreach (var l in far.Skip(1)) _ui.Send(CommandType.BoardCut, l.A, l.B, l.Kind);
                    }
                    break;
                }
                case "laufe": for (double t = 0; t < N(1); t += 0.1) { for (int i = 0; i < World.TicksPerSecond / 10; i++) _world.Step(); await Frame(0.1); } break;
                case "ui": Settings.SetUiScale((int)N(1)); await Frames(5); break;
                case "mess": Measure((int)N(1), step); break;
                case "netz":
                {
                    var b = _ui.Board; var day = new ForecastDay(b, false);
                    foreach (var pl in b.Places) GD.Print($"  {pl.Name}: Level {pl.Level}, will {pl.DemandMw}, bekommt {pl.SuppliedMw}, {pl.Limit}, eigen {pl.Own}");
                    foreach (var g in b.Stations.GroupBy(o => o.Kind)) GD.Print($"  {g.Count()} {g.Key}: liefert {g.Sum(o => o.Load)}, könnte {g.Sum(o => o.Can)}, höchstens {g.Sum(b.PeakMw)}, im Schnitt {g.Sum(b.MeanMw)}, nimmt {g.Sum(o => o.Taken)}, Vorrat {g.Sum(o => o.Stock)}, ohne Leitung {g.Count(o => b.Lines.All(l => l.A != o.Cell && l.B != o.Cell))}");
                    foreach (var f in b.Stations.Where(o => o.Kind == StationKind.Fusion && !o.Lit)) GD.Print($"  Fusion {f.Cell}: braucht {b.IgnitionMw(f)}, bekommt {f.Taken}, übrig {_ui.Part<BoardDetails>().SpareFor(f)}, Hitze {f.Heat}");
                    GD.Print($"  Leitungen {b.Lines.Count}, voll {b.Lines.Count(BoardUi.IsFull)}, Vorschau jetzt {day.At[0]}, {day.Sentence}");
                    break;
                }
                case "passt": foreach (var bad in Misfits(_ui)) GD.Print($"PASST NICHT: {bad}"); break;
                case "groesse": GetWindow().Size = new Vector2I((int)N(1), (int)N(2)); await Frames(5); break;
                case "klickknopf":
                {
                    string german = step[(p[0].Length + 1)..], text = T(german);
                    var b = _ui.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && (b.Text.Contains(text) || b.Name == text || b.Name == german)) ?? throw new Exception($"Kein Knopf „{text}“");
                    if (b.Disabled) throw new Exception($"Knopf „{text}“ ist aus");
                    Move(b.GetGlobalRect().GetCenter()); await Frames(2); Button(MouseButton.Left, true); await Frames(2); Button(MouseButton.Left, false);
                    break;
                }
                case "sag": GD.Print($"Ebene {_ui.Layer}, Hand {_ui.Tool} {_ui.Kind}, gewählt {_ui.Selected}, Feld {_ui.Hover}, Geld {_world.Money}; " + string.Join(" | ", _ui.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "").Select(l => l.Text.Replace('\n', '/')))); break;
                default: throw new Exception($"Schritt „{step}“ kenne ich nicht");
            }
            await Frames(3);
        }
    }

    /// <summary>Wie lange _Process der Bedienung dauert, im Mittel und schlimmstenfalls, und welcher Teil davon am meisten braucht.</summary>
    void Measure(int frames, string step)
    {
        var all = new List<double>(); var parts = new Dictionary<string, double>();
        BoardUi.Spent = (name, ms) => parts[name] = parts.GetValueOrDefault(name) + ms;
        for (int i = 0; i < frames; i++)
        {
            if (i % 3 == 0) _world.Step(); // 60 Bilder und 20 Schritte in der Sekunde
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            _ui._Process(1 / 60.0);
            all.Add(System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        }
        BoardUi.Spent = null;
        double Least(Action what) => Enumerable.Range(0, 12).Min(_ => { long from = System.Diagnostics.Stopwatch.GetTimestamp(); what(); return System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds; }); // andere Programme stören, das Kürzeste ist am ehrlichsten
        ForecastDay day = null!; var small = new ForecastGraph(false); var big = new ForecastGraph(true);
        GD.Print($"Vorschau rechnen {Least(() => day = new ForecastDay(_ui.Board, false)):0.00} ms, klein malen {Least(() => small.Show(day, 560, 84)):0.00}, groß malen {Least(() => big.Show(day, 1060, 300)):0.00}, Tafel und Rest mit neuer Sekunde {Least(() => { _world.Step(); for (int i = 0; i < 19; i++) _world.Step(); }):0.00} (20 Schritte der Welt)");
        small.Free(); big.Free();
        var sorted = all.Order().ToList();
        GD.Print($"{step}: im Schnitt {all.Average():0.00} ms, Mitte {sorted[frames / 2]:0.00}, 95 % unter {sorted[frames * 95 / 100]:0.00}, höchstens {sorted[^1]:0.00}; je Bild: " + string.Join(", ", parts.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value / frames:0.00}")));
    }

    /// <summary>Sichtbares, das nicht ganz ins Fenster passt, Text, der breiter ist als sein Platz, und Kästen, die aufeinander liegen.</summary>
    internal static IEnumerable<string> Misfits(BoardUi ui)
    {
        var all = new Rect2(Vector2.Zero, ui.Size).Grow(1);
        foreach (var part in ui.GetChildren().OfType<BoardPart>())
            foreach (var r in part.Panels) if (!all.Encloses(r)) yield return $"{part.GetType().Name} ragt hinaus: {r} in {ui.Size}";
        var boxes = ui.Panels.ToList();
        for (int i = 0; i < boxes.Count; i++) for (int j = 0; j < i; j++) if (boxes[i].Grow(-3).Intersects(boxes[j].Grow(-3))) yield return $"Kästen aufeinander: {boxes[i]} und {boxes[j]}";
        foreach (var l in ui.FindChildren("*", nameof(Label), true, false).OfType<Label>())
        {
            if (!l.IsVisibleInTree() || l.Text == "" || l.AutowrapMode != TextServer.AutowrapMode.Off) continue;
            float wide = l.Text.Split('\n').Max(t => l.GetThemeFont("font").GetStringSize(t, HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X);
            if (l.ClipText && wide > l.Size.X + 1) yield return $"Text gekürzt: {l.Text}";
            for (var p = l.GetParent(); p is Control c && p != ui; p = p.GetParent())
                if (c is Godot.Button or PanelContainer) { var at = (l.GlobalPosition - c.GlobalPosition) / BoardUi.Unit; float x = l.HorizontalAlignment switch { HorizontalAlignment.Right => at.X + l.Size.X - wide, HorizontalAlignment.Center => at.X + (l.Size.X - wide) / 2, _ => at.X }; if (x < 1 || x + wide > c.Size.X - 1) yield return $"Text ragt aus seinem Kasten: {l.Text} ({x:0} bis {x + wide:0} von {c.Size.X:0})"; break; }
        }
    }

    void Jump(Layer l, double near, (int x, int y)? on)
    {
        var cam = _view.Camera; var map = cam.Map(l);
        double x = on?.x + 0.5 ?? (l == Layer.Planet ? map.Places[0].X + 0.5 : map.Width / 2.0), y = on?.y + 0.5 ?? (l == Layer.Planet ? map.Places[0].Y + 0.5 : map.Height / 2.0);
        cam.JumpTo(cam.Fit(l) / near, map.LonOf(x - 0.5), map.LatOf(y - 0.5));
    }

    void Push(InputEvent e) => GetViewport().PushInput(e, true);
    MouseButtonMask _held;
    void Move(Vector2 to) { Push(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = to - _mouse, ButtonMask = _held }); _mouse = to; }
    void Button(MouseButton b, bool down)
    {
        if (b == MouseButton.Left) _held = down ? MouseButtonMask.Left : 0;
        Push(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = _mouse, GlobalPosition = _mouse, ButtonMask = _held });
    }
}
