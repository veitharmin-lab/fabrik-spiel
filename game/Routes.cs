using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Ein Feld einer Strecke. Sides: die Seiten, zu denen sie hier weiterläuft, ein Bit je Richtung.</summary>
/// <param name="Way">bei Bändern die Laufrichtung, auf einer Brücke sagt sie, welche der beiden Bahnen gemeint ist</param>
public readonly record struct RoutePiece(Entity On, int Sides, Dir Way);

/// <summary>
/// Ein Stück Band, Kabel oder Rohr, das zusammengehört: über Kurven, Brücken und verdeckte Felder hinweg bis zum nächsten Abzweig, Splitter oder
/// Gebäude. Nur zum Anzeigen, die Simulation kennt keine Strecken.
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
