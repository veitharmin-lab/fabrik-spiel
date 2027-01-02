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
    /// <summary>Der Zettel des Testlabors. Nur die Schilder weichen ihm aus, allen Tafeln weicht er selbst aus.</summary>
    public Func<Rect2> Note = () => default;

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
    Vector2? _pressed; // hier ging die linke Taste herunter, null, sobald daraus kein Klick mehr wird
    bool _twice;       // es war der zweite Druck eines Doppelklicks
    object? _hit, _uncovered;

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
        if (Layer != was) { PutAway(); Select(null); _hit = null; }
        Visible = Layer != null || Part<BoardOpening>().Busy;
        if (Layer == null) { if (Visible) Part<BoardOpening>().Refresh(delta); return; }
        long second = Sim.Tick / Fabrik.Sim.World.TicksPerSecond;
        Fresh = Layer != was || second != _second || Board.Changes != _changes;
        (_second, _changes) = (second, Board.Changes);
        if (Selected is Station s && Board.StationAt(s.Cell) != s) Select(Board.StationAt(s.Cell)); // umgebaut oder abgerissen
        if (Selected is Line line && !Board.Lines.Contains(line)) Select(null);
        Hover = Covers(Mouse) ? -1 : Map.CellAt(Mouse);
        foreach (var p in _parts)
        {
            if (!p.Visible && !p.RefreshesHidden) continue;
            long from = Spent == null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
            p.Refresh(delta);
            Spent?.Invoke(p.GetType().Name, System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        }
        KeepInSight();
    }

    /// <summary>Wie lange ein Teil gebraucht hat, nur zum Messen.</summary>
    internal static Action<string, double>? Spent;

    // ---- Was die Leisten verdecken ----

    /// <summary>Rechteck, das keine Leiste verdeckt, in Einheiten der Oberfläche. Jede Leiste gehört zu dem Rand, an dem sie am wenigsten wegnimmt.</summary>
    public new Rect2 Free { get; private set; }

    /// <summary>
    /// Die Karte darf so weit über ihren Rand, wie dort Leisten liegen. Und was gerade angeklickt wurde, rückt unter der Tafel hervor. Das nur einmal,
    /// danach gehört die Karte wieder dem Spieler, auch wenn die Tafel zugeht.
    /// </summary>
    void KeepInSight()
    {
        float left = 0, top = 0, right = 0, bottom = 0;
        foreach (var r in Panels)
        {
            float w = r.End.X / Size.X, n = r.End.Y / Size.Y, e = 1 - r.Position.X / Size.X, s = 1 - r.Position.Y / Size.Y, least = Math.Min(Math.Min(w, e), Math.Min(n, s));
            if (least > 0.6f) continue; // ein großes Fenster, dahinter muss nichts frei sein
            if (least == w) left = Math.Max(left, r.End.X); else if (least == e) right = Math.Max(right, Size.X - r.Position.X);
            else if (least == n) top = Math.Max(top, r.End.Y); else bottom = Math.Max(bottom, Size.Y - r.Position.Y);
        }
        Map.Cover(left * Unit, top * Unit, right * Unit, bottom * Unit);
        Free = new Rect2(left, top, Math.Max(60, Size.X - left - right), Math.Max(60, Size.Y - top - bottom));
        if (Selected == _uncovered) return;
        _uncovered = Selected;
        if (Selected is not { } what) return;
        var (cell, rect) = SpotOf(what);
        const float air = 14;
        if (Map.FrontOf(cell) > 0.3f && new Rect2(Vector2.Zero, Size).Encloses(rect) && !Panels.Any(r => r.Grow(air / 2).Intersects(rect))) return;
        var free = Free.Grow(-air);
        var goal = rect.Position.Clamp(free.Position, (free.End - rect.Size).Max(free.Position));
        Map.LookAt(cell, Map.FrontOf(cell) > 0.3f ? Map.PointOf(cell) + (goal - rect.Position) * Unit : Free.GetCenter() * Unit);
    }

    /// <summary>Wo das Angeklickte liegt, mit seinem Schild, und ein Feld davon.</summary>
    (int cell, Rect2 rect) SpotOf(object what)
    {
        Rect2 Around(int cell, float cells) { var half = Vector2.One * (cells * Map.CellSize / Unit); return new Rect2(Map.PointOf(cell) / Unit - half, half * 2); }
        switch (what)
        {
            case Place p: return (p.Cell, Part<BoardPlates>().RectOf(p));
            case Station s: return (s.Cell, Around(s.Cell, 1));
            case Line l:
                var whole = Around(l.A, 0.7f).Merge(Around(l.B, 0.7f));
                return (l.A, whole.Size.X <= Free.Size.X - 40 && whole.Size.Y <= Free.Size.Y - 40 ? whole : new Rect2(Mouse / Unit, Vector2.Zero).Grow(40)); // passt sie nicht ganz hin, zählt die Stelle, an der man sie angeklickt hat
            default: return (-1, default);
        }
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

    /// <summary>Mehr passt nicht durch diese Leitung.</summary>
    internal static bool IsFull(Line l) => l.Kind == LineKind.Power && l.Limit > 0 && Math.Abs(l.Flow) >= l.Limit * 0.97;

    /// <summary>So viel trägt eine Leitung dieser Stufe, mit allem, was erforscht ist.</summary>
    internal static int MostOf(Board b, int level) => (int)((long)LineRules.MwOf(level, b.Spec) * b.LinePercent / 100);

    /// <summary>Befehl an diese Ebene. Falsch, wenn es nicht ging.</summary>
    public bool Send(CommandType type, int a, int b = 0, LineKind line = LineKind.Power)
    {
        bool done = Layer is { } l && Sim.Do(type, a, b, c: (int)l | (int)line << 3) > 0;
        Sounds.Play(this, !done ? "geht_nicht" : type switch { CommandType.BoardJoin => "legen", CommandType.BoardRemove or CommandType.BoardCut => "abreissen", CommandType.BoardExam or CommandType.BoardBuild => "bauen", _ => "klick" });
        return done;
    }

    // ---- Eingaben ----

    /// <summary>Über einem Knopf kommt die Bewegung nicht bei Handle an, die Maus ist trotzdem dort.</summary>
    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse m) Mouse = m.Position;
        // Weggezogen, eine andere Taste dazu oder über einem Knopf gedrückt: Das Loslassen ist dann kein Klick mehr, auch nicht zurück am selben Punkt
        if (ev is InputEventMouseButton { Pressed: true } || _pressed is { } from && from.DistanceTo(Mouse) >= 6) _pressed = null;
    }

    /// <summary>Alles, was gerade über der Karte liegt, in Einheiten der Oberfläche.</summary>
    public IEnumerable<Rect2> Panels => _parts.Where(p => p.Visible).SelectMany(p => p.Panels).Concat(Others());
    /// <summary>Liegt an diesem Punkt des Fensters ein Kasten über der Karte? Schilder zählen nicht, die haben eigene Klicks.</summary>
    public bool Covers(Vector2 at) => Layer != null && Panels.Any(r => r.HasPoint(at / Unit));

    /// <summary>
    /// Eingaben, die kein Knopf genommen hat. Wahr = verbraucht, dann darf die Karte nichts mehr damit tun. Ziehen und Mausrad gehen immer an die Karte,
    /// außer man zieht gerade eine Leitung oder die Maus steht mit dem Rad über einem Kasten.
    /// </summary>
    public bool Handle(InputEvent ev)
    {
        var opening = Part<BoardOpening>();
        if (opening.Busy) { if (ev is InputEventKey { Pressed: true } || ev is InputEventMouseButton { Pressed: true } mb0 && opening.Skips(mb0)) opening.Skip(); return true; }
        if (opening.Settling)
        {
            if (ev is InputEventKey { Pressed: true, PhysicalKeycode: Godot.Key.Escape }) return true;
            if (ev is InputEventMouseButton { Pressed: true }) opening.LetGo();
        }
        if (Layer == null) return false;
        if (ev is InputEventMouse m) Mouse = m.Position;
        switch (ev)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                if (Covers(mb.Position)) { _pressed = null; return true; }
                if (mb.Pressed)
                {
                    (_pressed, _twice) = (mb.Position, mb.DoubleClick); // beim Loslassen weiß Godot nichts mehr vom Doppelklick
                    return Tool == BoardTool.Line && Part<BoardHand>().Begin(Map.CellAt(mb.Position));
                }
                bool drew = Tool == BoardTool.Line && Part<BoardHand>().End(Map.CellAt(mb.Position));
                bool click = _pressed is { } from && from.DistanceTo(mb.Position) < 6;
                _pressed = null;
                if (drew || !click) return drew;
                Click(mb.Position, _twice);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                if (Tool == BoardTool.Line && Part<BoardHand>().Back()) return true; // erst die angefangene Leitung, dann das Werkzeug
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
        if (twice)
        {
            // Der erste Klick hat schon alles getan. Zweimal auf einen Ort fährt hin, zweimal auf etwas anderes ist wie einmal
            if (_hit is Place p) { Select(p); _uncovered = p; Map.LookAt(p.Cell, Free.GetCenter() * Unit); }
            return;
        }
        _hit = (object?)Part<BoardPlates>().At(at / Unit) ?? Board.StationAt(cell) ?? (object?)Board.PlaceAt(cell) ?? Map.LineAt(at);
        Select(_hit == Selected ? null : _hit);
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
