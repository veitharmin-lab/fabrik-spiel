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
        public int Side = -1, Turn;        // Turn: so weit ist es am Rand der Kugel zur Seite gerückt
        public Look Look;
        public Vector2 Offset, Foot;       // Offset: Mitte des Schilds von der Mitte des Orts aus
        public Rect2 Rect;
        public bool Shown, Behind;
        public float Ink = 1;
    }

    Plate[] _plates = [];
    Board? _board;
    int _changes;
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
        { FullyLit: false } => (p.Limit == PlaceLimit.FullLine ? IsCut(p) ? "Leitung ausgefallen" : "Leitung ist zu voll" : $"es fehlen {BoardText.Mw(p.DemandMw - p.SuppliedMw)}", true),
        { BoughtMw: > 0 } => ("andere helfen aus", false),
        _ => p.Limit switch
        {
            PlaceLimit.Evening => ("abends zu wenig Strom", false),
            PlaceLimit.FullLine => ("Leitung ist zu voll", false),
            PlaceLimit.Average => ("im Schnitt zu wenig Strom", false),
            PlaceLimit.Dirty => ("will saubereren Strom", false),
            PlaceLimit.SecondLine => ("braucht eine zweite Leitung", false),
            _ => null,
        },
    };
    /// <summary>Ist gerade eine Leitung an diesem Ort ausgefallen?</summary>
    internal bool IsCut(Place p) => Board.Lines.Any(l => l.OutUntil > Board.Now && (l.A == p.Cell || l.B == p.Cell));

    string SecondLine(Place p) => Board.Spec.Layer == Layer.Country && Ui.Sim.Regions.Active is > 0 and var at && at == p.Index ? "hier bist du gerade" : p.IsHome ? BoardText.Home(Board.Spec.Layer) : p.Own ? "selbst gebaut" : $"Level {p.Level} von {Place.MaxLevel}";

    Vector2 SizeOf(Place p, Look look)
    {
        float Wide(string text, Font font, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        float w = Wide(p.Name, UiTheme.SemiBold, NameSize), h = NameLine;
        if (look == Look.Full) { w = Math.Max(w, Wide(SecondLine(p), UiTheme.Medium, TextSize)); h += TextLine + (p.Connected && !p.Own ? BarLine : 0); }
        if (look != Look.Name && HintOf(p) is { } hint) { w = Math.Max(w, Wide(hint.text, UiTheme.SemiBold, TextSize)); h += TextLine; }
        return new Vector2(Mathf.Ceil(w) + 2 * Pad, h + 11);
    }

    // ---- Platz suchen ----

    readonly List<Rect2> _towns = new(), _boxes = new(), _works = new();
    Rect2 _screen;

    public override void Refresh(double delta)
    {
        if (_board != Board)
        {
            _board = Board; _changes = Board.Changes; _fade = 0; _selected = null;
            _plates = Board.Places.Select(p => new Plate(p)).ToArray();
        }
        _fade = Math.Min(1, _fade + (float)delta * 5);
        Modulate = new Color(1, 1, 1, _fade);
        _screen = new Rect2(Vector2.Zero, Size).Grow(-4);
        _boxes.Clear(); _boxes.AddRange(Ui.Panels.Select(r => r.Grow(4)));
        _towns.Clear(); _towns.AddRange(_plates.Select(p => TownRect(p.Place)));
        bool built = _changes != Board.Changes, free = Ui.Tool == BoardTool.None;
        _changes = Board.Changes;
        _works.Clear();
        if (built || _plates.Any(p => p.Side < 0)) foreach (var s in Board.Stations) if (Ui.Map.InView(s.Cell)) _works.Add(Around(Ui.Map.PointOf(s.Cell) / BoardUi.Unit, 0.5f, 1));
        for (int i = 0; i < _plates.Length; i++) Set(_plates[i], i, free, (float)delta);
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

    static Vector2 Beside(Rect2 town, Vector2 size, int side) => Sides[side] * (town.Size / 2 + size / 2 + new Vector2(Gap, Gap));

    void Set(Plate p, int index, bool free, float delta)
    {
        var town = _towns[index]; var middle = town.GetCenter();
        float front = Ui.Map.FrontOf(p.Place.Cell);
        bool was = p.Shown;
        p.Shown = false;
        if (front < Edge) { if (p.Place.Connected && !p.Place.FullyLit) SetAtEdge(p, index); p.Behind = true; return; }
        if (!_screen.Intersects(town) || _boxes.Any(b => b.HasPoint(middle))) return;
        if (p.Behind) p.Ink = 0;
        p.Behind = false;
        p.Ink = Math.Clamp(p.Ink + (front < Edge + 0.05f ? -8 : 8) * delta, 0, 1);
        if (p.Ink == 0) return;
        if (free) Choose(p, index, town);
        else if (p.Side < 0) p.Side = 0;
        var size = SizeOf(p.Place, free ? p.Look : Look.Name);
        if (free && p.Look == Look.Name && Cost(new Rect2(middle + Beside(town, size, p.Side) - size / 2, size), index) > size.X * size.Y / 3) return; // selbst der Name passt nicht mehr
        var goal = Beside(town, size, p.Side);
        // Auf eine andere Seite gleitet es, sonst bleibt es am Ort
        p.Offset = was && p.Offset.DistanceTo(goal) > 0.5f ? p.Offset.Lerp(goal, 1 - Mathf.Exp(-delta * 16)) : goal;
        p.Rect = new Rect2((middle + p.Offset - size / 2).Round(), size);
        p.Foot = middle + Sides[p.Side] * town.Size / 2;
        p.Shown = true;
    }

    /// <summary>Seite und Größe. Beides bleibt, solange es geht, damit beim Zoomen und Drehen nichts springt.</summary>
    void Choose(Plate p, int index, Rect2 town)
    {
        var middle = town.GetCenter();
        Rect2 On(int side, Look look) { var size = SizeOf(p.Place, look); return new Rect2(middle + Beside(town, size, side) - size / 2, size); }
        (int side, float cost) Best(Look look, float room)
        {
            int best = 0; float least = float.MaxValue;
            for (int side = 0; side < Sides.Length; side++)
            {
                var r = On(side, look);
                float cost = Cost(r.Grow(room), index) * 20 + _works.Sum(w => w.Intersection(r).Area) + (side == p.Side ? 0 : r.Area * 0.03f * (side + 1));
                if (cost < least) (least, best) = (cost, side);
            }
            return (best, Cost(On(best, look).Grow(room), index));
        }
        bool Fits(float cost, Look look) => cost < 0.02f * On(0, look).Area;

        if (p.Side >= 0)
        {
            // Wieder größer erst, wenn rundum etwas Luft ist
            for (var look = Look.Full; look < p.Look; look++) if (Best(look, 10) is var (s, c) && c <= 0) { (p.Look, p.Side) = (look, s); return; }
            if (Fits(Cost(On(p.Side, p.Look), index), p.Look)) return;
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
    float Cost(Rect2 r, int index)
    {
        float cost = r.Area - r.Intersection(_screen).Area;
        for (int i = 0; i < _plates.Length; i++) if (i != index && _plates[i].Shown && (i < index || _plates[i].Behind)) cost += 3 * _plates[i].Rect.Grow(4).Intersection(r).Area;
        foreach (var b in _boxes) cost += 3 * b.Intersection(r).Area;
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
        var size = SizeOf(p.Place, Look.Short);
        (Rect2 rect, Vector2 foot) On(int turn)
        {
            var d = way.Rotated(turn * 0.12f);
            float half = Math.Abs(d.X) * size.X / 2 + Math.Abs(d.Y) * size.Y / 2, far = radius + Gap + half;
            // Nah herangezoomt liegt der Rand der Kugel neben dem Schirm, dann eben am Rand des Schirms
            var room = _screen.Grow(-4);
            if (d.X != 0) far = Math.Min(far, Math.Abs((d.X > 0 ? room.End.X - size.X / 2 : room.Position.X + size.X / 2) - middle.X) / Math.Abs(d.X));
            if (d.Y != 0) far = Math.Min(far, Math.Abs((d.Y > 0 ? room.End.Y - size.Y / 2 : room.Position.Y + size.Y / 2) - middle.Y) / Math.Abs(d.Y));
            return (new Rect2((middle + d * far - size / 2).Round(), size), middle + d * radius);
        }
        if (!p.Behind || Cost(On(p.Turn).rect, index) > 0) p.Turn = Enumerable.Range(0, 27).Select(i => (i + 1) / 2 * (i % 2 == 0 ? 1 : -1)).OrderBy(t => Cost(On(t).rect, index)).First();
        (p.Rect, p.Foot) = On(p.Turn);
        (p.Shown, p.Ink, p.Look) = (true, 1, Look.Short);
    }

    /// <summary>Angeklickt, aber auf der Rückseite: hindrehen. Auch wenn der Klick die Auswahl gerade aufheben wollte.</summary>
    void TurnToSelected()
    {
        var was = _selected; _selected = Ui.Selected;
        if (was == _selected) return;
        if (_selected == null && was is Place old && _plates[old.Index] is { Behind: true, Shown: true } && At(Ui.Mouse / BoardUi.Unit) == old) Ui.Select(_selected = old);
        if (_selected is Place p && _plates[p.Index].Behind) Ui.Map.LookAt(p.Cell);
    }

    // ---- Zeichnen ----

    public override void _Draw()
    {
        foreach (var p in _plates) if (p.Shown && p.Place != _pointed) Draw(p);
        foreach (var p in _plates) if (p.Shown && p.Place == _pointed) Draw(p);
    }

    void Draw(Plate plate)
    {
        var (p, rect) = (plate.Place, plate.Rect);
        var look = plate.Behind ? Look.Short : Ui.Tool != BoardTool.None ? Look.Name : plate.Look;
        bool bright = p == _pointed || p == Ui.Selected, off = !p.Connected && !p.Own && !bright;
        float ink = (off ? 0.72f : 1) * plate.Ink;
        var line = bright ? UiTheme.Text : Border;
        DrawLine(plate.Foot, plate.Foot.Clamp(rect.Position, rect.End), new Color(line, ink), 2);
        DrawRect(rect, new Color(UiTheme.Surface, (off ? 0.66f : 0.94f) * plate.Ink));
        DrawRect(rect.Grow(-1), new Color(line, ink * (off ? 0.7f : 1)), false, 2);
        float x = rect.Position.X + Pad, y = rect.Position.Y + 5;
        void Write(string text, Font font, int size, Color color, float height)
        {
            DrawString(font, new Vector2(x, y + height - 6), text, HorizontalAlignment.Left, -1, size, new Color(color, ink));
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
        if (look != Look.Name && HintOf(p) is { } hint) Write(hint.text, UiTheme.SemiBold, TextSize, hint.warn ? Chart.Warning : UiTheme.Text, TextLine);
    }
}
