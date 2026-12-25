using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Schilder an den Orten: Name, Level, ein Balken aus Kupfer und höchstens ein Hinweis. Orange steht nur dort, wo gerade Strom fehlt.
/// Aufbau wie an den Städten (RegionPlates). Wird es eng, schrumpft ein Schild, statt ein anderes zu verdecken.
/// </summary>
public partial class BoardPlates : BoardPart
{
    static readonly Color Border = new("5d6a75"), Copper = new("c47c50"), Groove = new("14181d");
    const int NameSize = 18, TextSize = 16;
    const float Pad = 9, NameLine = 23, TextLine = 20, BarLine = 9, Gap = 8;
    /// <summary>So weit muss ein Ort auf der Kugel nach vorn zeigen, sonst klebt sein Schild am Rand.</summary>
    const float Edge = 0.28f;

    /// <summary>Alles, Name mit Hinweis oder nur der Name.</summary>
    enum Look { Full, Short, Name }

    sealed class Plate(Place place)
    {
        public readonly Place Place = place;
        public int Side = -1; public (int turn, int pull) Turn; // so weit ist es am Rand der Kugel zur Seite und nach innen gerückt
        public Look Look;
        public Vector2 Offset, Foot;       // Offset: Mitte des Schilds von der Mitte des Orts aus
        public Rect2 Rect;
        public bool Shown, Behind, Cut;    // Cut: eine offene Tafel oder Reihe schneidet es an
        public float Ink = 1;
        public (string text, bool warn)? Hint;      // nur einmal je Sekunde neu, ebenso die Größe in jeder Ausführung
        public readonly Vector2[] Sizes = new Vector2[3];
    }

    Plate[] _plates = [];
    Board? _board;
    int _changes; bool _built; // _built: seit die Hand zuletzt leer war, ist etwas gebaut worden
    float _fade;
    object? _selected;
    Place? _pointed;
    static readonly Vector2[] Sides = [new(0, -1), new(0, 1), new(1, 0), new(-1, 0), new(1, -1), new(-1, -1), new(1, 1), new(-1, 1)];

    /// <summary>Ort, dessen Schild an diesem Punkt liegt, in Einheiten der Oberfläche.</summary>
    public Place? At(Vector2 at) => _plates.FirstOrDefault(p => p.Shown && p.Rect.Grow(2).HasPoint(at))?.Place;

    /// <summary>Der eine Hinweis auf dem Schild. Fehlt gerade wirklich Strom, ist er orange.</summary>
    (string text, bool warn)? HintOf(Place p) => p switch
    {
        { Own: true } or { Connected: false } => null,
        { FullyLit: false } => (IsJammed(p) ? IsCut(p) ? "Leitung ausgefallen" : "Leitung ist zu voll" : $"es fehlen {BoardText.Mw(p.DemandMw - p.SuppliedMw)}", true),
        { BoughtMw: > 0 } => ("andere helfen aus", false),
        _ => p.Limit switch
        {
            PlaceLimit.Evening => ("abends zu wenig Strom", false),
            PlaceLimit.FullLine => ("Leitung ist zu voll", false),
            PlaceLimit.Average => ("im Schnitt zu wenig Strom", false),
            PlaceLimit.Dirty => ("will saubereren Strom", false),
            PlaceLimit.SecondLine => (HasDeadLine(p) ? "zweite Leitung führt ins Leere" : FarLines(p) == 0 ? "braucht zwei Fernleitungen" : "braucht eine zweite Leitung", false),
            _ => null,
        },
    };
    /// <summary>Ist gerade eine Leitung an diesem Ort ausgefallen?</summary>
    internal bool IsCut(Place p) => Board.Lines.Any(l => l.OutUntil > Board.Now && (l.A == p.Cell || l.B == p.Cell));

    /// <summary>Kommt der Strom wegen einer vollen Leitung nicht an? Bei fertigen Orten sagt der Rechenkern es nicht mehr, dort zählt, was gerade hineinfließt.</summary>
    internal bool IsJammed(Place p) => p.Limit == PlaceLimit.FullLine || p.Built && Board.Lines.Any(l => (l.B == p.Cell ? l.Flow : l.A == p.Cell ? -l.Flow : 0) > 0 && BoardUi.IsFull(l));

    /// <summary>Genug Leitungen kommen an, aber eine hängt an keinem Kraftwerk.</summary>
    internal bool HasDeadLine(Place p) => FarLines(p) >= p.Type.Lines;
    internal int FarLines(Place p) => Board.Lines.Count(l => l.Kind == LineKind.Power && l.Length > Board.TownReach && (l.A == p.Cell || l.B == p.Cell));

    string SecondLine(Place p) => Board.Spec.Layer == Layer.Country && Ui.Sim.Regions.Active is > 0 and var at && at == p.Index ? "hier bist du gerade" : p.IsHome ? BoardText.Home(Board.Spec.Layer) : p.Own ? "selbst gebaut" : $"Level {p.Level} von {Place.MaxLevel}";

    void Measure(Plate plate)
    {
        plate.Hint = HintOf(plate.Place);
        for (var look = Look.Full; look <= Look.Name; look++) plate.Sizes[(int)look] = SizeOf(plate, look);
    }

    Vector2 SizeOf(Plate plate, Look look)
    {
        var p = plate.Place;
        float Wide(string text, Font font, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        float w = Wide(p.Name, UiTheme.SemiBold, NameSize), h = NameLine;
        if (look == Look.Full) { w = Math.Max(w, Wide(SecondLine(p), UiTheme.Medium, TextSize)); h += TextLine + (p.Connected && !p.Own ? BarLine : 0); }
        if (look != Look.Name && plate.Hint is { } hint) { w = Math.Max(w, Wide(hint.text, UiTheme.SemiBold, TextSize)); h += TextLine; }
        return new Vector2(Mathf.Ceil(w) + 2 * Pad, h + 11);
    }

    /// <summary>Wo die Schilder gerade neben ihren Orten stehen, für Prüfungen.</summary>
    internal IReadOnlyDictionary<Place, (Vector2 Offset, Rect2 Rect)> Standing => _plates.Where(p => p.Shown && !p.Behind).ToDictionary(p => p.Place, p => (p.Offset, p.Rect));

    // ---- Platz suchen ----

    readonly List<Rect2> _towns = new(), _boxes = new(), _over = new(), _works = new(); // _over: was nur kurz offen ist, etwa die Tafel rechts
    Rect2 _screen;

    public override void Refresh(double delta)
    {
        if (_board != Board)
        {
            _board = Board; _changes = Board.Changes; _fade = 0; _selected = null;
            _plates = Board.Places.Select(p => new Plate(p)).ToArray();
            foreach (var p in _plates) Measure(p);
        }
        else if (Ui.Fresh) foreach (var p in _plates) Measure(p);
        _fade = Math.Min(1, _fade + (float)delta * 5);
        Modulate = new Color(1, 1, 1, _fade * Ui.Part<BoardOpening>().Bars); // sonst stünde ein Schild mitten in der Schrift
        _screen = new Rect2(Vector2.Zero, Size).Grow(-4);
        _boxes.Clear(); _over.Clear();
        Ui.Part<BoardDetails>().AddTo(_over); Ui.Part<BoardBar>().AddTo(_boxes, _over); Ui.Part<BoardForecast>().AddTo(_boxes, _over);
        foreach (var part in new BoardPart[] { Ui.Part<BoardMoney>(), Ui.Part<BoardLayers>() }) _boxes.AddRange(part.Panels);
        if (Ui.Part<BoardLayers>().NameRect is { } name) _boxes.Add(name);
        _boxes.AddRange(Ui.Others());
        for (int i = 0; i < _boxes.Count; i++) _boxes[i] = _boxes[i].Grow(4);
        _towns.Clear(); _towns.AddRange(_plates.Select(p => TownRect(p.Place)));
        bool free = Ui.Tool == BoardTool.None;
        _built |= _changes != Board.Changes;
        _changes = Board.Changes;
        _works.Clear();
        if (_built && free || _plates.Any(p => p.Side < 0)) foreach (var s in Board.Stations) if (Ui.Map.InView(s.Cell)) _works.Add(Around(Ui.Map.PointOf(s.Cell) / BoardUi.Unit, 0.5f, 1));
        for (int i = 0; i < _plates.Length; i++) Set(_plates[i], i, free, (float)delta);
        if (free) _built = false;
        TurnToSelected();
        _pointed = free && !Ui.Covers(Ui.Mouse) ? At(Ui.Mouse / BoardUi.Unit) ?? Board.PlaceAt(Ui.Hover) : null;
        QueueRedraw();
    }

    static readonly float Flat = 25f / 32; // Felder sind breiter als hoch
    Rect2 Around(Vector2 middle, float cells, float front)
    {
        float half = cells * Ui.Map.CellSize / BoardUi.Unit;
        var size = new Vector2(half * Math.Clamp(front / 0.45f, 0, 1), half * Flat);
        return new Rect2(middle - size, size * 2);
    }
    Rect2 TownRect(Place p) => Around(Ui.Map.PointOf(p.Cell) / BoardUi.Unit, p.Own ? 1.35f : 0.62f + 0.14f * ((p.Level + 1) / 2), Ui.Map.FrontOf(p.Cell));

    /// <summary>Ein Ort mit seinem Schild, in Einheiten der Oberfläche.</summary>
    public Rect2 RectOf(Place p) { var town = TownRect(p); return p.Index < _plates.Length && _plates[p.Index] is { Shown: true, Behind: false } plate && plate.Place == p ? town.Merge(plate.Rect) : town; }

    /// <summary>Für die Prüfung: Schilder, von denen Kästen ein gutes Stück abschneiden.</summary>
    internal IEnumerable<string> Clipped => _plates.Where(p => p.Shown && p.Ink == 1 && p.Place != Ui.Selected && _boxes.Concat(_over).Any(b => b.Grow(-4).Intersection(p.Rect).Area > p.Rect.Area * 0.2f)).Select(p => p.Place.Name);

    static Vector2 Beside(Rect2 town, Vector2 size, int side) => Sides[side] * (town.Size / 2 + size / 2 + new Vector2(Gap, Gap));

    void Set(Plate p, int index, bool free, float delta)
    {
        var town = _towns[index]; var middle = town.GetCenter();
        float front = Ui.Map.FrontOf(p.Place.Cell);
        bool was = p.Shown;
        p.Shown = false;
        if (front < Edge) { if (p.Place.Connected && !p.Place.FullyLit) SetAtEdge(p, index); p.Behind = true; return; }
        if (!_screen.Intersects(town)) { p.Ink = 0; return; }
        if (p.Behind) p.Ink = 0;
        p.Behind = false;
        // Am Rand der Kugel, und wo eine Leiste auf dem Ort oder halb auf dem Schild liegt, blendet es weich aus
        bool hidden = front < Edge + 0.05f || _boxes.Any(b => b.HasPoint(middle)) || p.Cut;
        p.Ink = p.Side < 0 && !hidden ? 1 : Mathf.MoveToward(p.Ink, hidden ? 0 : 1, 7 * delta);
        if (p.Ink == 0 && !p.Cut) return;
        if (p.Side < 0 || free && (!hidden || p.Cut)) Choose(p, index, town);
        var size = p.Sizes[(int)(free ? p.Look : Look.Name)];
        if (free && p.Look == Look.Name && Cost(new Rect2(middle + Beside(town, size, p.Side) - size / 2, size), index, false) > size.X * size.Y / 3) return; // selbst der Name passt nicht mehr
        var goal = Beside(town, size, p.Side);
        goal += Aside(new Rect2(middle + goal - size / 2, size), middle, p.Side, index);
        p.Cut = p.Place != Ui.Selected && _over.Any(o => o.Intersection(new Rect2(middle + goal - size / 2, size)).Area > size.X * 3);
        // Auf eine andere Seite gleitet es, sonst bleibt es am Ort
        p.Offset = was && p.Offset.DistanceTo(goal) > 0.5f ? p.Offset.Lerp(goal, 1 - Mathf.Exp(-delta * 7)) : goal;
        p.Rect = new Rect2((middle + p.Offset - size / 2).Round(), size);
        p.Foot = middle + p.Offset.Clamp(town.Size / -2, town.Size / 2);
        p.Shown = p.Ink > 0;
    }

    /// <summary>Ragt eine Tafel nur ein Stück über das Schild, rutscht es am Ort entlang zur Seite, bis es wieder ganz zu lesen ist.</summary>
    Vector2 Aside(Rect2 r, Vector2 town, int side, int index)
    {
        foreach (var o in _over)
        {
            if (!o.Intersects(r) || o.HasPoint(town)) continue;
            bool flat = Sides[side].Y != 0; // über oder unter dem Ort geht es nach links und rechts, daneben hoch und runter
            float back = flat ? o.Position.X - r.End.X : o.Position.Y - r.End.Y, on = flat ? o.End.X - r.Position.X : o.End.Y - r.Position.Y, by = -back < on ? back - 5 : on + 5;
            if (Math.Abs(by) > (flat ? r.Size.X : r.Size.Y) * 0.7f) continue;
            var step = flat ? new Vector2(by, 0) : new Vector2(0, by);
            if (Cost(new Rect2(r.Position + step, r.Size), index, true) < 0.02f * r.Area) return step;
        }
        return Vector2.Zero;
    }

    /// <summary>
    /// Seite und Größe. Beides bleibt, solange es geht, damit beim Zoomen und Drehen nichts springt. Geht eine Tafel oder Reihe auf, bleiben die Schilder
    /// auch stehen, die Tafel liegt dann eben darüber. Erst wenn kaum noch etwas zu lesen wäre, rückt eines auf die andere Seite.
    /// </summary>
    void Choose(Plate p, int index, Rect2 town)
    {
        var middle = town.GetCenter();
        Rect2 On(int side, Look look) { var size = p.Sizes[(int)look]; return new Rect2(middle + Beside(town, size, side) - size / 2, size); }
        (int side, float cost) Best(Look look, float room)
        {
            int best = 0; float least = float.MaxValue;
            for (int side = 0; side < Sides.Length; side++)
            {
                var r = On(side, look);
                float cost = Cost(r.Grow(room), index, true) * 20 + _works.Sum(w => w.Intersection(r).Area) + (side == p.Side ? 0 : r.Area * 0.03f * (side + 1));
                if (cost < least) (least, best) = (cost, side);
            }
            return (best, Cost(On(best, look).Grow(room), index, true));
        }
        bool Fits(float cost, Look look) => cost < 0.02f * On(0, look).Area;
        float Hides(Rect2 r) => _works.Sum(w => w.Intersection(r).Area);

        if (p.Side >= 0)
        {
            var now = On(p.Side, p.Look);
            bool stays = Fits(Cost(now, index, false), p.Look);
            float under = _over.Count == 0 ? 0 : _over.Max(o => o.Intersection(now).Area) / now.Area;
            if (stays && under > 0 && (under < 0.6f || _over.Any(o => o.HasPoint(middle)))) return;
            // Wieder größer erst, wenn rundum etwas Luft ist
            for (var look = Look.Full; look < p.Look; look++) if (Best(look, 10) is var (s, c) && c <= 0) { (p.Look, p.Side) = (look, s); return; }
            if (stays && under > 0 && Best(p.Look, 0) is var (free, cost) && Fits(cost, p.Look)) p.Side = free;
            // Was man gerade gebaut hat, soll man auch sehen und anklicken können
            else if (stays && _built && Hides(now) is > 0 and var hides && hides > 0.3f * _works.Max(w => w.Area) && Best(p.Look, 0) is var (clear, much) && Fits(much, p.Look) && Hides(On(clear, p.Look)) < hides / 2) p.Side = clear;
            if (stays) return;
        }
        for (var look = p.Look; ; look++)
        {
            var (side, cost) = Best(look, 0);
            if (!Fits(cost, look) && look != Look.Name) continue;
            (p.Look, p.Side) = (look, side);
            return;
        }
    }

    /// <summary>Wie viel von diesem Kasten nicht frei ist: neben dem Schirm, unter Leisten, auf anderen Schildern oder Orten.</summary>
    /// <param name="over">auch zählen, was nur kurz offen ist</param>
    float Cost(Rect2 r, int index, bool over)
    {
        float cost = r.Area - r.Intersection(_screen).Area;
        for (int i = 0; i < _plates.Length; i++) if (i != index && _plates[i].Shown && (i < index || _plates[i].Behind)) cost += 3 * _plates[i].Rect.Grow(4).Intersection(r).Area;
        foreach (var b in _boxes) cost += 3 * b.Intersection(r).Area;
        if (over) foreach (var b in _over) cost += 3 * b.Intersection(r).Area;
        for (int i = 0; i < _towns.Count; i++) if (i != index && !_plates[i].Behind) cost += _towns[i].Intersection(r).Area;
        return cost;
    }

    // ---- Rückseite der Kugel ----

    /// <summary>Hinten fehlt Strom: Das Schild steht am Rand der Kugel auf der Seite, auf der es näher ist.</summary>
    void SetAtEdge(Plate p, int index)
    {
        var map = Board.Map; int cell = p.Place.Cell;
        // Ein Punkt und der genau gegenüber liegen auf dem Schirm gleich weit von der Mitte der Kugel
        Vector2 at = Ui.Map.PointOf(cell) / BoardUi.Unit, across = Ui.Map.PointOf(map.Cell(map.X(cell) + map.Width / 2, map.Height - 1 - map.Y(cell))) / BoardUi.Unit;
        var middle = (at + across) / 2;
        float radius = Ui.Map.CellSize / BoardUi.Unit * map.Width / Mathf.Tau;
        var way = at.DistanceTo(middle) < 1 ? Vector2.Right : (at - middle).Normalized();
        var size = p.Sizes[(int)Look.Short];
        (Rect2 rect, Vector2 foot) On((int turn, int pull) spot)
        {
            var d = way.Rotated(spot.turn * 0.12f);
            float half = Math.Abs(d.X) * size.X / 2 + Math.Abs(d.Y) * size.Y / 2, far = radius + Gap + half - spot.pull * 40;
            // Nah herangezoomt liegt der Rand der Kugel neben dem Schirm, dann eben am Rand des Schirms
            var room = _screen.Grow(-4);
            if (d.X != 0) far = Math.Min(far, Math.Abs((d.X > 0 ? room.End.X - size.X / 2 : room.Position.X + size.X / 2) - middle.X) / Math.Abs(d.X));
            if (d.Y != 0) far = Math.Min(far, Math.Abs((d.Y > 0 ? room.End.Y - size.Y / 2 : room.Position.Y + size.Y / 2) - middle.Y) / Math.Abs(d.Y));
            return (new Rect2((middle + d * far - size / 2).Round(), size), middle + d * radius);
        }
        if (!p.Behind || p.Turn.pull > 0 || Cost(On(p.Turn).rect, index, true) > 0) p.Turn = Enumerable.Range(0, 27 * 4).Select(i => (turn: (i % 27 + 1) / 2 * (i % 27 % 2 == 0 ? 1 : -1), pull: i / 27)).MinBy(t => Cost(On(t).rect, index, true)); // rundum voll: ein Stück auf die Kugel herein
        (p.Rect, p.Foot) = On(p.Turn);
        (p.Shown, p.Ink, p.Look) = (true, 1, Look.Short);
    }

    /// <summary>Angeklickt, aber auf der Rückseite: hindrehen. Auch wenn der Klick die Auswahl gerade aufheben wollte.</summary>
    void TurnToSelected()
    {
        var was = _selected; _selected = Ui.Selected;
        if (was == _selected) return;
        if (_selected == null && was is Place old && _plates[old.Index] is { Behind: true, Shown: true } && At(Ui.Mouse / BoardUi.Unit) == old) Ui.Select(_selected = old);
        if (_selected is Place p && _plates[p.Index].Behind) Ui.Map.LookAt(p.Cell, Ui.Free.GetCenter() * BoardUi.Unit);
    }

    // ---- Zeichnen ----

    public override void _Draw()
    {
        foreach (var p in _plates) if (p.Shown && p.Place != _pointed) Draw(p);
        foreach (var p in _plates) if (p.Shown && p.Place == _pointed) Draw(p);
    }

    new void Draw(Plate plate)
    {
        var (p, rect) = (plate.Place, plate.Rect);
        var look = plate.Behind ? Look.Short : Ui.Tool != BoardTool.None ? Look.Name : plate.Look;
        bool bright = p == _pointed || p == Ui.Selected, off = !p.Connected && !p.Own && !bright;
        float ink = (off ? 0.85f : 1) * plate.Ink;
        var line = bright ? UiTheme.Text : Border;
        DrawLine(plate.Foot, plate.Foot.Clamp(rect.Position, rect.End), new Color(line, ink), 2);
        DrawRect(rect, new Color(UiTheme.Surface, (off ? 0.8f : 0.94f) * plate.Ink));
        DrawRect(rect.Grow(-1), new Color(line, ink * (off ? 0.7f : 1)), false, 2);
        float x = rect.Position.X + Pad, y = rect.Position.Y + 5;
        void Write(string text, Font font, int size, Color color, float height)
        {
            DrawString(font, new Vector2(x, y + height - 6), Up(text), HorizontalAlignment.Left, -1, size, new Color(color, ink));
            y += height;
        }
        Write(p.Name, UiTheme.SemiBold, NameSize, UiTheme.Text, NameLine);
        if (look == Look.Full)
        {
            Write(SecondLine(p), UiTheme.Medium, TextSize, UiTheme.Muted, TextLine);
            if (p.Connected && !p.Own)
            {
                var bar = new Rect2(x, y + 1, rect.Size.X - 2 * Pad, 6);
                DrawRect(bar, new Color(Groove, ink));
                float share = p.DemandMw == 0 ? 1 : Math.Clamp((float)p.SuppliedMw / p.DemandMw, 0, 1);
                DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * share, bar.Size.Y)), new Color(Copper, ink));
                y += BarLine;
            }
        }
        if (look != Look.Name && plate.Hint is { } hint) Write(hint.text, UiTheme.SemiBold, TextSize, hint.warn ? Chart.Warning : UiTheme.Text, TextLine);
    }
}
