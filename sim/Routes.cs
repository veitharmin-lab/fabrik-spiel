namespace Fabrik.Sim;

/// <summary>Ein Feld einer Strecke. Sides: die Seiten, zu denen sie hier weiterläuft, ein Bit je Richtung.</summary>
/// <param name="Way">bei Bändern die Laufrichtung, auf einer Brücke sagt sie, welche der beiden Bahnen gemeint ist</param>
public readonly record struct RoutePiece(Entity On, int Sides, Dir Way);

/// <summary>
/// Ein Stück Band, Kabel oder Rohr, das zusammengehört: über Kurven, Brücken und verdeckte Felder hinweg bis zum nächsten Abzweig, Splitter oder
/// Gebäude. Nur zum Anzeigen: Hier wird nur gelesen, und im Spiel selbst hängt nichts davon ab.
/// Band: Wo ein anderes Band von der Seite einmündet, läuft die Strecke weiter, das einmündende endet dort.
/// Kabel und Rohr: Ein Feld mit drei oder vier Seiten ist ein Abzweig und eine Strecke für sich.
/// </summary>
public sealed class Route
{
    public readonly EntityKind Kind;
    /// <summary>Alle Felder. Ein Abzweig am Ende steht nur mit der Seite darin, zu der diese Strecke führt.</summary>
    public readonly List<RoutePiece> Pieces = new();
    Route(EntityKind kind) => Kind = kind;

    /// <param name="over">bei Brücken die obere Bahn oder Lage</param>
    public static Route? At(World w, Entity? e, bool over) => e switch
    {
        Belt b => Belts(w, b, b.Dir),
        Crossing c => Belts(w, c, over ? Crossing.WaysOf(c.Dir).Over : Crossing.WaysOf(c.Dir).Under),
        Splitter s => new Route(EntityKind.Belt) { Pieces = { new(s, 15, s.Dir) } },
        Cable c => Lines(w, c),
        Pipe p => Pipes(w, p, over),
        _ => null,
    };

    // ---- Band ----

    static Route Belts(World w, Entity start, Dir way)
    {
        var r = new Route(EntityKind.Belt);
        var seen = new HashSet<(int, int, int)>();
        var before = new List<RoutePiece>();
        for ((Entity On, Dir Way)? at = (start, way); at is { } a && seen.Add((a.On.X, a.On.Y, (int)a.Way)); at = Next(w, a.On, a.Way)) r.Pieces.Add(new(a.On, 0, a.Way));
        for (var at = Before(w, start, way); at is { } a && seen.Add((a.On.X, a.On.Y, (int)a.Way)); at = Before(w, a.On, a.Way)) before.Add(new(a.On, 0, a.Way));
        before.Reverse();
        r.Pieces.InsertRange(0, before);
        return r;
    }

    /// <summary>Das Band dahinter, wenn es zur selben Strecke gehört.</summary>
    static (Entity On, Dir Way)? Next(World w, Entity e, Dir way) => w.At(e.X + way.Dx(), e.Y + way.Dy()) switch
    {
        Belt b when b.Dir != way.Opposite() && EntryOf(w, b) == way.Opposite() => (b, b.Dir),
        Crossing c when c.Lane(way) != null => (c, way),
        _ => null,
    };

    static (Entity On, Dir Way)? Before(World w, Entity e, Dir way)
    {
        var side = e is Belt b ? EntryOf(w, b) : way.Opposite();
        return w.At(e.X + side.Dx(), e.Y + side.Dy()) switch
        {
            Belt from when from.Dir == side.Opposite() => (from, from.Dir),
            Crossing c when c.Lane(side.Opposite()) != null => (c, side.Opposite()),
            _ => null,
        };
    }

    static Dir EntryOf(World w, Belt b) => EntrySide(w, b.X, b.Y, b.Dir);

    /// <summary>Seite, aus der das Band optisch kommt. Nur ein einzelner seitlicher Zulauf macht eine Kurve.</summary>
    public static Dir EntrySide(World w, int x, int y, Dir dir)
    {
        Dir a = dir.Next(), b = a.Opposite();
        bool Turns(Dir side) => w.Hands(x, y, side.Opposite()) && w.At(x + side.Dx(), y + side.Dy()) is { } e && World.IsBelting(e.Kind); // eine Rutsche liegt quer auf dem Band
        bool fa = Turns(a), fb = Turns(b);
        if (w.Hands(x, y, dir) || fa == fb) return dir.Opposite();
        return fa ? a : b;
    }

    /// <summary>Das Band auf diesem Feld, auf einer Brücke die gemeinte Bahn.</summary>
    internal static Belt? BeltOn(RoutePiece p) => p.On is Crossing c ? c.Lane(p.Way) : p.On as Belt;

    /// <summary>Wohin die Strecke ihre Ware gibt: ein Gebäude, ein Splitter oder ein Band, in das sie einmündet. Null, wenn dort nichts etwas annimmt.</summary>
    public Entity? EndOf(World w) => Pieces[^1] is var p && w.At(p.On.X + p.Way.Dx(), p.On.Y + p.Way.Dy()) is var e && World.Takes(e, p.Way) ? e : null;

    /// <summary>Dieselbe Strecke, egal von welchem Feld aus sie gefunden wurde.</summary>
    public bool Same(Route? other) => other != null && other.Kind == Kind && other.Pieces.Count == Pieces.Count && other.Pieces[0] is var a && Pieces[0] is var b && (a.On, a.Way) == (b.On, b.Way);

    // ---- Kabel und Rohr ----

    static int Count(int sides) => System.Numerics.BitOperations.PopCount((uint)sides & 15);
    static int Back(Dir d) => 1 << (int)d.Opposite();

    static Route Lines(World w, Cable start)
    {
        var r = new Route(EntityKind.Cable);
        int SidesOf(Cable c) { int s = 0; for (var d = Dir.East; d <= Dir.North; d++) if (w.Links(c.X, c.Y, d)) s |= 1 << (int)d; return s; }
        int all = SidesOf(start);
        r.Pieces.Add(new(start, all, Dir.East));
        if (Count(all) > 2) return r;
        var seen = new HashSet<Cable> { start };
        for (var first = Dir.East; first <= Dir.North; first++)
        {
            if ((all & 1 << (int)first) == 0) continue;
            var (at, d) = ((Entity)start, first);
            while (w.CableAt(at.X + d.Dx(), at.Y + d.Dy()) is { } c)
            {
                int sides = SidesOf(c);
                if (Count(sides) > 2) { r.Pieces.Add(new(c, Back(d), Dir.East)); break; }
                if (!seen.Add(c)) break;
                r.Pieces.Add(new(c, sides, Dir.East));
                if ((sides & ~Back(d)) is var on && on == 0) break;
                (at, d) = (c, (Dir)System.Numerics.BitOperations.TrailingZeroCount(on));
            }
        }
        return r;
    }

    /// <summary>Die Seiten der Lage, zu der diese Seite gehört: Auf einer Rohrbrücke laufen Ost-West und Nord-Süd getrennt.</summary>
    static int LaneOf(Pipe p, Dir side) => !p.IsBridge ? p.Joined : p.Joined & (side is Dir.East or Dir.West ? 5 : 10);

    static Route Pipes(World w, Pipe start, bool over)
    {
        var r = new Route(EntityKind.Pipe);
        var lane = over ? Dir.North : Dir.East;
        int all = LaneOf(start, lane);
        r.Pieces.Add(new(start, all, lane));
        if (Count(all) > 2) return r;
        var seen = new HashSet<(Pipe, bool)> { (start, start.IsBridge && over) };
        for (var first = Dir.East; first <= Dir.North; first++)
        {
            if ((all & 1 << (int)first) == 0) continue;
            var (at, d) = ((Entity)start, first);
            while (w.PipeAt(at.X + d.Dx(), at.Y + d.Dy()) is { } p)
            {
                int sides = LaneOf(p, d);
                if (Count(sides) > 2) { r.Pieces.Add(new(p, Back(d), d)); break; }
                if (!seen.Add((p, p.IsBridge && d is Dir.North or Dir.South))) break;
                r.Pieces.Add(new(p, sides, d));
                if ((sides & ~Back(d)) is var on && on == 0) break;
                (at, d) = (p, (Dir)System.Numerics.BitOperations.TrailingZeroCount(on));
            }
        }
        return r;
    }
}

/// <summary>
/// Was auf einer Bandstrecke fährt. Gemessen wird am letzten Feld, denn dort kommt alles vorbei, auch was unterwegs von der Seite dazukommt.
/// Look gehört hinter jeden Tick, dann weiß es, welche Ware dort zuletzt ankam. Am Anfang zählt, was schon auf der Strecke liegt.
/// </summary>
public sealed class RouteWatch
{
    /// <summary>So viele Ankünfte zählen höchstens, um eine gemischte Ladung auf ihre Waren zu verteilen, und so alt dürfen sie sein. Zwei bleiben immer.</summary>
    const int Mix = 64, Age = 30 * World.TicksPerSecond;
    readonly Queue<(ItemType Item, long Tick)> _came = new();
    /// <summary>Die letzten Ankünfte seit dem Hinsehen, für den Durchsatz. Bei schnellen Bändern springt der Wert sonst mit jedem Stück.</summary>
    const int Recent = 32, Window = 5 * World.TicksPerSecond;
    readonly Queue<long> _ticks = new();
    Route? _route; Belt? _end; long _seen;

    /// <summary>Das ist jetzt die Strecke. Endet sie, wo sie vorher endete, bleibt, was dort schon ankam.</summary>
    public void Follow(World w, Route route)
    {
        _route = route;
        var end = Route.BeltOn(route.Pieces[^1]);
        if (end == _end) return;
        (_end, _seen) = (end, end?.Meter.Last ?? -1);
        _came.Clear(); _ticks.Clear();
        var near = new List<ItemType>();
        for (int i = route.Pieces.Count - 1; i >= 0 && near.Count < Mix; i--)
            foreach (var it in Route.BeltOn(route.Pieces[i]) is { } b ? b.Items : default) if (near.Count < Mix) near.Add(it.Type);
        for (int i = near.Count - 1; i >= 0; i--) _came.Enqueue((near[i], w.Tick));
    }

    /// <summary>Nach jedem Tick.</summary>
    public void Look(World w)
    {
        if (_end == null) return;
        while (_came.Count > 2 && _came.Peek().Tick < w.Tick - Age) _came.Dequeue();
        while (_ticks.Count > 0 && _ticks.Peek() < w.Tick - Window) _ticks.Dequeue();
        if (_end.Meter.Last == _seen || _end.Count == 0) return;
        _seen = _end.Meter.Last;
        _came.Enqueue((_end.Items[^1].Type, w.Tick)); _ticks.Enqueue(_seen);
        if (_came.Count > Mix) _came.Dequeue();
        if (_ticks.Count > Recent) _ticks.Dequeue();
    }

    double RateOf(World w, Belt end) => w.RateOf(end) is > 0 and var now ? _ticks.Count < 12 ? now : Math.Min(w.BeltMaxRate, (_ticks.Count - 1.0) * World.TicksPerSecond / (_seen - _ticks.Peek())) : 0;

    public RouteLoad Read(World w)
    {
        var goods = new SortedDictionary<ItemType, (int Came, int Lies)>();
        foreach (var (t, _) in _came) goods[t] = (goods.GetValueOrDefault(t).Came + 1, 0);
        int queued = 0; bool packed = true, moves = false;
        for (int i = _route!.Pieces.Count - 1; i >= 0; i--)
        {
            if (Route.BeltOn(_route.Pieces[i]) is not { } b) continue;
            if (packed &= b.Count == Belt.Capacity) queued++;
            foreach (var it in b.Items) { var g = goods.GetValueOrDefault(it.Type); goods[it.Type] = (g.Came, g.Lies + 1); moves |= it.Moved != 0; }
        }
        double rate = _end == null ? 0 : RateOf(w, _end);
        bool full = rate >= w.BeltMaxRate * 0.95; // dicht an dicht und trotzdem in Fahrt
        int came = _came.Count;
        return new([.. goods.Where(g => g.Value.Lies > 0 || rate > 0).Select(g => new RouteGood(g.Key, came == 0 ? 0 : rate * g.Value.Came / came, g.Value.Lies))], rate, full ? 0 : queued, moves, full);
    }
}

/// <summary>Eine Ware auf einer Bandstrecke.</summary>
/// <param name="PerSecond">Stück, die je Sekunde am Ende ankommen. 0, solange alles steht oder die Ware noch unterwegs ist</param>
/// <param name="Lying">Stück, die gerade auf der Strecke liegen</param>
public readonly record struct RouteGood(ItemType Item, double PerSecond, int Lying);

/// <param name="Goods">was darauf liegt oder gerade durchkommt, immer in derselben Reihenfolge</param>
/// <param name="PerSecond">alles zusammen</param>
/// <param name="Queued">so viele Felder vor dem Ende stehen dicht an dicht an, weil es dort langsamer weitergeht, als das Band könnte</param>
/// <param name="Moves">irgendetwas darauf bewegt sich</param>
/// <param name="Full">mehr trägt das Band nicht</param>
public sealed record RouteLoad(RouteGood[] Goods, double PerSecond, int Queued, bool Moves, bool Full);
