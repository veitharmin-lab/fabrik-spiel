using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Was man auf der Landkarte in der Hand hat.</summary>
public enum BoardTool : byte { None, Station, Line, Demolish }

/// <summary>
/// Bedienung von Land, Kontinent und Planet. Hier steht nur, was alle Teile gemeinsam wissen müssen: welche Ebene, was in der Hand ist, was angeklickt ist
/// und wohin Eingaben gehen. Leisten, Schilder und Fenster sind eigene Teile (BoardPart), die sich nur über diese Klasse kennen.
/// Entwurf: ui/ebenen/ebenen.md im Projektordner.
/// </summary>
public partial class BoardUi : Control
{
    /// <summary>Die Welt kann beim Reisen wechseln, deshalb jedes Mal fragen.</summary>
    public required Func<World> World;
    public required IBoardMap Map;
    /// <summary>Kästen, die nicht hierher gehören, aber Platz wegnehmen, etwa die Knöpfe oben rechts. In Einheiten der Oberfläche.</summary>
    public Func<IEnumerable<Rect2>> Others = () => [];

    public World Sim => World();
    public Realm Realm => Sim.Realm;
    /// <summary>Diese Ebene hat man vor sich, null = keine, dann ist hier alles unsichtbar.</summary>
    public Layer? Layer { get; private set; }
    /// <summary>Nur gültig, solange Layer nicht null ist.</summary>
    public Board Board { get; private set; } = null!;
    /// <summary>Wahr in dem einen Bild, in dem eine neue Sekunde gerechnet, umgebaut oder die Ebene gewechselt wurde. Teures nur dann neu rechnen.</summary>
    public bool Fresh { get; private set; }

    public BoardTool Tool { get; private set; }
    /// <summary>Werk in der Hand, nur bei Tool == Station.</summary>
    public StationKind Kind { get; private set; }
    /// <summary>Strom oder Rohr, nur bei Tool == Line.</summary>
    public LineKind LineKind { get; private set; }
    /// <summary>Angeklickt: Place, Station, Line oder null.</summary>
    public object? Selected { get; private set; }

    /// <summary>Maus in Punkten des Fensters, wie IBoardMap sie will.</summary>
    public Vector2 Mouse { get; private set; }
    /// <summary>Feld unter der Maus, -1 = keins, auch wenn eine Leiste darüber liegt.</summary>
    public int Hover { get; private set; } = -1;
    /// <summary>Größe der Oberfläche. Alle Teile rechnen in ihren Einheiten, Map in Punkten des Fensters: mal Unit.</summary>
    public static float Unit => Settings.UiScale / 100f;

    readonly List<BoardPart> _parts = new();
    long _second = -1; int _changes = -1;
    Vector2? _pressed; // hier ging die linke Taste herunter

    public BoardUi()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = UiTheme.Shared;
    }

    public override void _Ready()
    {
        // Reihenfolge = von hinten nach vorn
        foreach (var p in new BoardPart[] { new BoardPlates(), new BoardHand(), new BoardMoney(), new BoardForecast(), new BoardLayers(), new BoardBar(), new BoardDetails(), new BoardOpening() })
        {
            p.Ui = this; _parts.Add(p); AddChild(p);
        }
    }

    public T Part<T>() where T : BoardPart => _parts.OfType<T>().First();

    public override void _Process(double delta)
    {
        Scale = Vector2.One * Unit;
        Size = GetViewport().GetVisibleRect().Size / Unit;
        var was = Layer;
        Layer = Map.Active is { } l && Realm[l] is { } b ? l : null;
        if (Layer is { } now) Board = Realm[now]!;
        if (Layer != was) { PutAway(); Select(null); }
        Visible = Layer != null || Part<BoardOpening>().Busy;
        if (Layer == null) { if (Visible) Part<BoardOpening>().Refresh(delta); return; }
        long second = Sim.Tick / Fabrik.Sim.World.TicksPerSecond;
        Fresh = Layer != was || second != _second || Board.Changes != _changes;
        (_second, _changes) = (second, Board.Changes);
        if (Selected is Station s && Board.StationAt(s.Cell) != s) Select(Board.StationAt(s.Cell)); // umgebaut oder abgerissen
        if (Selected is Line line && !Board.Lines.Contains(line)) Select(null);
        Hover = Covers(Mouse) ? -1 : Map.CellAt(Mouse);
        foreach (var p in _parts) if (p.Visible || p.RefreshesHidden) p.Refresh(delta);
    }

    // ---- In der Hand und angeklickt ----

    /// <summary>In die Hand nehmen, dasselbe noch einmal legt es weg.</summary>
    public void Take(StationKind k) { if (Tool == BoardTool.Station && Kind == k) { PutAway(); return; } PutAway(); (Tool, Kind) = (BoardTool.Station, k); Select(null); }
    public void Take(LineKind k) { if (Tool == BoardTool.Line && LineKind == k) { PutAway(); return; } PutAway(); (Tool, LineKind) = (BoardTool.Line, k); Select(null); }
    public void TakeDemolish() { if (Tool == BoardTool.Demolish) { PutAway(); return; } PutAway(); Tool = BoardTool.Demolish; Select(null); }
    public void PutAway()
    {
        Tool = BoardTool.None;
        foreach (var p in _parts) p.PutAway();
    }

    public void Select(object? what)
    {
        Selected = what;
        if (what is Line l) Map.Select(l);
        else Map.Select(what switch { Place p => p.Cell, Station s => s.Cell, _ => -1 });
    }

    /// <summary>Befehl an diese Ebene. Falsch, wenn es nicht ging.</summary>
    public bool Send(CommandType type, int a, int b = 0, LineKind line = LineKind.Power) => Layer is { } l && Sim.Do(type, a, b, c: (int)l | (int)line << 3) > 0;

    // ---- Eingaben ----

    /// <summary>Über einem Knopf kommt die Bewegung nicht bei Handle an, die Maus ist trotzdem dort.</summary>
    public override void _Input(InputEvent ev) { if (ev is InputEventMouse m) Mouse = m.Position; }

    /// <summary>Alles, was gerade über der Karte liegt, in Einheiten der Oberfläche.</summary>
    public IEnumerable<Rect2> Panels => _parts.Where(p => p.Visible).SelectMany(p => p.Panels).Concat(Others());
    /// <summary>Liegt an diesem Punkt des Fensters ein Kasten über der Karte? Schilder zählen nicht, die haben eigene Klicks.</summary>
    public bool Covers(Vector2 at) => Layer != null && Panels.Any(r => r.HasPoint(at / Unit));

    /// <summary>
    /// Eingaben, die kein Knopf genommen hat. Wahr = verbraucht, dann darf die Karte nichts mehr damit tun. Ziehen und Mausrad gehen immer an die Karte,
    /// außer man zieht gerade eine Leitung.
    /// </summary>
    public bool Handle(InputEvent ev)
    {
        if (Part<BoardOpening>() is { Busy: true } opening) { if (ev is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }) opening.Skip(); return true; }
        if (Layer == null) return false;
        if (ev is InputEventMouse m) Mouse = m.Position;
        switch (ev)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                if (Covers(mb.Position)) { _pressed = null; return true; }
                if (mb.Pressed)
                {
                    _pressed = mb.Position;
                    return Tool == BoardTool.Line && Part<BoardHand>().Begin(Map.CellAt(mb.Position));
                }
                bool drew = Tool == BoardTool.Line && Part<BoardHand>().End(Map.CellAt(mb.Position));
                bool click = _pressed is { } from && from.DistanceTo(mb.Position) < 6;
                _pressed = null;
                if (drew || !click) return drew;
                Click(mb.Position, mb.DoubleClick);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                if (Tool != BoardTool.None) PutAway(); else Select(null);
                return true;
            case InputEventMouseMotion when Tool == BoardTool.Line && Part<BoardHand>().Drawing: return true;
            case InputEventKey { Pressed: true, Echo: false } key: return Key(key.PhysicalKeycode);
        }
        return false;
    }

    void Click(Vector2 at, bool twice)
    {
        int cell = Map.CellAt(at);
        if (Tool != BoardTool.None) { Part<BoardHand>().Use(cell, at); return; }
        object? hit = (object?)Part<BoardPlates>().At(at / Unit) ?? Board.StationAt(cell) ?? (object?)Board.PlaceAt(cell) ?? Map.LineAt(at);
        if (twice && hit is Place p) { Map.LookAt(p.Cell); return; }
        Select(hit == Selected ? null : hit);
    }

    bool Key(Key key)
    {
        if (key == Godot.Key.Escape) return Back();
        foreach (var p in _parts) if (p.Visible && p.Key(key)) return true;
        if (Settings.ActOf(key) == Act.PutAway && Tool != BoardTool.None) { PutAway(); return true; }
        if (Settings.ActOf(key) == Act.Demolish) { TakeDemolish(); return true; }
        return false;
    }

    /// <summary>Esc: schließt das Oberste. Falsch, wenn hier nichts mehr offen ist.</summary>
    public bool Back()
    {
        for (int i = _parts.Count - 1; i >= 0; i--) if (_parts[i].Visible && _parts[i].Back()) return true;
        if (Selected != null) { Select(null); return true; }
        if (Tool != BoardTool.None) { PutAway(); return true; }
        return false;
    }
}

/// <summary>Ein Stück der Bedienung. Liegt über dem ganzen Bild, lässt die Maus durch und legt seine Kästen als Kinder an.</summary>
public abstract partial class BoardPart : Control
{
    public BoardUi Ui = null!;
    protected Board Board => Ui.Board;
    protected BoardPart()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>In jedem Bild, solange eine Ebene offen ist. Teures nur, wenn Ui.Fresh.</summary>
    public abstract void Refresh(double delta);
    /// <summary>Auch gerufen, wenn es gerade unsichtbar ist, falls es selbst entscheidet, wann es sich zeigt.</summary>
    public virtual bool RefreshesHidden => true;
    /// <summary>Kästen über der Karte, in Einheiten der Oberfläche.</summary>
    public virtual IEnumerable<Rect2> Panels => GetChildren().OfType<PanelContainer>().Where(p => p.Visible).Select(p => p.GetRect());
    /// <summary>Das Werkzeug wurde weggelegt.</summary>
    public virtual void PutAway() { }
    /// <summary>Taste gedrückt. Wahr = verbraucht.</summary>
    public virtual bool Key(Key key) => false;
    /// <summary>Esc. Wahr, wenn etwas zuging.</summary>
    public virtual bool Back() => false;
}
