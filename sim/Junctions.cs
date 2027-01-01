namespace Fabrik.Sim;

// Splitter und Bandbrücke. Beide liegen auf einem Feld im Band und brauchen wie das Band keinen Strom.
// Der Splitter nimmt hinten an und verteilt der Reihe nach auf bis zu drei Ausgänge. Auf der Bandbrücke kreuzen sich
// zwei Bänder, ohne sich zu berühren: quer obenüber, längs unten hindurch.

public static class JunctionRules
{
    public const int SplitterPrice = 20, CrossingPrice = 10;
}

/// <summary>Worauf Ware von selbst weiterläuft: ein Band, eine der beiden Bahnen einer Brücke oder ein Splitter.</summary>
public abstract class Conveyor(EntityKind kind, int x, int y, Dir dir) : Entity(kind, x, y, dir)
{
    internal bool Visited;
    internal int Number; // in der Reihenfolge der Bänder, nur für World.FindCoalWays
    internal abstract void Step(World w, int speed);
    /// <summary>So viele Ausgänge hat es, und was am i-ten liegt.</summary>
    internal virtual int Ends => 1;
    internal virtual Entity? After(int i) => Target;

    /// <summary>So weit darf das vorderste Teil laufen, ohne dem letzten auf dem nächsten Feld zu nahe zu kommen.</summary>
    protected int LimitBefore(Entity? next, Dir way) => next switch
    {
        Belt b when b != this && b.Count > 0 && b.Dir != way.Opposite() => Math.Min(Belt.Length - 1, b.Slots[b.Count - 1].Pos + Belt.Length - Belt.Spacing),
        Splitter { In.Count: > 0 } s when s != this => Math.Min(Belt.Length - 1, s.In.Slots[s.In.Count - 1].Pos + Belt.Length - Belt.Spacing),
        _ => Belt.Length - 1,
    };

    protected static void Advance(World w, ref BeltItem it, int next, int limit)
    {
        int p = Math.Max(it.Pos, Math.Min(next, limit));
        it.Moved = p - it.Pos;
        it.Pos = p;
        it.Tick = w.Tick;
    }
}

/// <summary>Ein halbes Band im Splitter: vom Eingang bis zur Mitte oder von dort zu einem Ausgang.</summary>
public sealed class SplitterLane
{
    public const int Capacity = 2;
    internal readonly BeltItem[] Slots = new BeltItem[Capacity]; // [0] ist das vorderste Teil
    public int Count { get; internal set; }
    public ReadOnlySpan<BeltItem> Items => Slots.AsSpan(0, Count);
    /// <summary>Wohin es am Ende geht, leer bei einem geschlossenen Ausgang.</summary>
    internal Entity? Target;
    internal RateMeter Meter;

    internal void Put(BeltItem item) => Slots[Count++] = item;
    internal void Take(int i) { Count--; Array.Copy(Slots, i + 1, Slots, i, Count - i); }
    /// <summary>Bis hierhin ist hinter dem letzten Teil Platz.</summary>
    internal int Tail => Count == 0 ? int.MaxValue : Slots[Count - 1].Pos - Belt.Spacing;
}

/// <summary>
/// Hinten kommt Ware an, in der Mitte dreht ein Teller jedes Teil zum nächsten Ausgang: geradeaus, rechts, links. Ist einer voll oder
/// führt dort nichts weg, bekommen die anderen seinen Anteil. So geht nie etwas vom Tempo des Bandes verloren.
/// </summary>
public sealed class Splitter(int x, int y, Dir dir) : Conveyor(EntityKind.Splitter, x, y, dir)
{
    public const int Ways = 3, Middle = Belt.Length / 2;
    public readonly SplitterLane In = new();
    readonly SplitterLane[] _out = [new(), new(), new()];
    /// <summary>Dieser Ausgang ist als Nächster dran, für jede Ware einzeln. Sonst bekäme aus einem Band mit abwechselnd zwei Waren jeder Ausgang immer nur eine davon.</summary>
    internal readonly int[] Turns = new int[PartRules.ItemTypes];

    /// <summary>0 geradeaus, 1 rechts, 2 links.</summary>
    public SplitterLane Out(int i) => _out[i];
    public Dir WayOf(int i) => i switch { 0 => Dir, 1 => Dir.Next(), _ => Dir.Next().Opposite() };
    /// <summary>Welcher Ausgang in diese Richtung zeigt, nach hinten keiner.</summary>
    public int IndexOf(Dir way) { for (int i = 0; i < Ways; i++) if (WayOf(i) == way) return i; return -1; }
    /// <summary>Führt dort etwas weg?</summary>
    public bool IsOpen(int i) => _out[i].Target != null;
    public int Count => In.Count + _out[0].Count + _out[1].Count + _out[2].Count;
    internal override int Ends => Ways;
    internal override Entity? After(int i) => _out[i].Target;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from != Dir.Opposite() || In.Count == SplitterLane.Capacity || In.Tail < pos) return false;
        In.Put(new BeltItem { Type = type, From = from, Pos = pos, Moved = moved, Tick = w.Tick });
        In.Meter.Mark(w.Tick);
        return true;
    }

    internal override void Step(World w, int speed)
    {
        for (int i = 0; i < Ways; i++) if (_out[i].Count > 0) { if (IsOpen(i)) Leave(w, _out[i], WayOf(i), speed); else GoBack(w, _out[i], speed); }
        int n = 0;
        if (In.Count > 0 && In.Slots[0].Tick != w.Tick)
        {
            ref var front = ref In.Slots[0];
            int next = front.Pos + speed;
            if (next >= Middle && Share(w, front, next)) In.Take(0);
            else { Advance(w, ref front, next, Math.Min(Middle - 1, MostRoom())); n = 1; }
        }
        Follow(w, In, n, speed, Middle - 1);
    }

    void Leave(World w, SplitterLane lane, Dir way, int speed)
    {
        int n = 0;
        if (lane.Slots[0].Tick != w.Tick)
        {
            ref var front = ref lane.Slots[0];
            int next = front.Pos + speed;
            if (next >= Belt.Length && lane.Target!.TryInsert(w, front.Type, way.Opposite(), next - Belt.Length, speed)) lane.Take(0);
            else { Advance(w, ref front, next, LimitBefore(lane.Target, way)); n = 1; }
        }
        Follow(w, lane, n, speed, Belt.Length - 1);
    }

    static void Follow(World w, SplitterLane lane, int from, int speed, int end)
    {
        for (int n = from; n < lane.Count; n++)
        {
            ref var it = ref lane.Slots[n];
            if (it.Tick != w.Tick) Advance(w, ref it, it.Pos + speed, n == 0 ? end : lane.Slots[n - 1].Pos - Belt.Spacing);
        }
    }

    /// <summary>Gibt ein Teil an den nächsten offenen Ausgang, der Platz hat.</summary>
    bool Share(World w, BeltItem it, int next)
    {
        for (int k = 0; k < Ways; k++)
        {
            int i = (Turns[(int)it.Type] + k) % Ways, pos = Math.Min(next, _out[i].Tail);
            if (!IsOpen(i) || pos < Middle || _out[i].Count == SplitterLane.Capacity) continue;
            it.Moved = pos - it.Pos; it.Pos = pos; it.Tick = w.Tick;
            _out[i].Put(it); _out[i].Meter.Mark(w.Tick);
            Turns[(int)it.Type] = (i + 1) % Ways;
            return true;
        }
        return false;
    }

    int MostRoom()
    {
        int most = int.MinValue;
        for (int i = 0; i < Ways; i++) if (IsOpen(i)) most = Math.Max(most, _out[i].Tail);
        return most == int.MinValue ? int.MaxValue : most;
    }

    /// <summary>Hinter diesem Ausgang führt nichts mehr weg: Was dort noch liegt, läuft zur Mitte zurück und nimmt einen anderen.</summary>
    void GoBack(World w, SplitterLane lane, int speed)
    {
        if (!IsOpen(0) && !IsOpen(1) && !IsOpen(2)) return; // nirgends, dann bleibt es liegen
        for (int n = lane.Count - 1, end = Middle; n >= 0; n--, end += Belt.Spacing)
        {
            ref var it = ref lane.Slots[n];
            if (it.Tick == w.Tick) continue;
            int pos = Math.Min(it.Pos, Math.Max(end, it.Pos - speed));
            it.Moved = pos - it.Pos; it.Pos = pos; it.Tick = w.Tick;
        }
        var last = lane.Slots[lane.Count - 1];
        if (last.Pos == Middle && last.Moved == 0 && Share(w, last, Middle)) lane.Count--;
    }

    /// <summary>Übernimmt die Ware vom Band, das vorher hier lag.</summary>
    internal void TakeOver(Belt old)
    {
        bool turned = old.Dir == Dir.Opposite();
        foreach (var item in Belt.Along(old, turned))
        {
            var lane = item.Pos < Middle ? In : _out[IndexOf(turned ? Dir : old.Dir)];
            if (lane.Count < SplitterLane.Capacity) lane.Put(item with { From = Dir.Opposite() });
        }
        In.Meter = old.Meter;
    }

    internal void SetDir(Dir dir)
    {
        Dir = dir;
        foreach (var lane in _out.Append(In)) for (int i = 0; i < lane.Count; i++) lane.Slots[i].From = dir.Opposite();
    }
}

/// <summary>
/// Zwei Bahnen auf einem Feld, jede ein eigenes Band. Dir sagt beide Richtungen auf einmal, siehe WaysOf. Wohin sie laufen, richtet sich
/// nach den Bändern davor und dahinter, siehe World.AlignCrossings.
/// </summary>
public sealed class Crossing : Entity
{
    /// <summary>Quer obenüber und längs unten hindurch.</summary>
    public readonly Belt Over, Under;

    public Crossing(int x, int y, Dir dir) : base(EntityKind.Crossing, x, y, dir)
    {
        var (over, under) = WaysOf(dir);
        (Over, Under) = (new Belt(x, y, over), new Belt(x, y, under));
    }

    /// <summary>So gewählt, dass eine Vierteldrehung der Richtung auch beide Bahnen um ein Viertel dreht.</summary>
    public static (Dir Over, Dir Under) WaysOf(Dir d) => (d is Dir.East or Dir.North ? Dir.East : Dir.West, d is Dir.East or Dir.South ? Dir.South : Dir.North);
    public static Dir DirOf(Dir over, Dir under) => over == Dir.East ? under == Dir.South ? Dir.East : Dir.North : under == Dir.South ? Dir.South : Dir.West;
    /// <summary>Dieselbe Brücke, aber eine der Bahnen läuft in diese Richtung.</summary>
    public static Dir With(Dir d, Dir way) { var (over, under) = WaysOf(d); return way.Dy() == 0 ? DirOf(way, under) : DirOf(over, way); }

    /// <summary>Die Bahn, auf der etwas in dieser Richtung weiterkommt.</summary>
    public Belt? Lane(Dir way) => Over.Dir == way ? Over : Under.Dir == way ? Under : null;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => Lane(from.Opposite()) is { } lane && lane.TryInsert(w, type, from, pos, moved);

    internal void SetDir(Dir dir)
    {
        Dir = dir;
        var (over, under) = WaysOf(dir);
        Over.Reverse(over); Under.Reverse(under);
    }

    /// <summary>Übernimmt die Ware vom Band, das vorher hier lag.</summary>
    internal void TakeOver(Belt old)
    {
        var lane = old.Dir.Dy() == 0 ? Over : Under;
        foreach (var item in Belt.Along(old, lane.Dir != old.Dir)) lane.Slots[lane.Count++] = item with { From = lane.Dir.Opposite() };
        lane.Meter = old.Meter;
    }
}

public sealed partial class World
{
    readonly List<Splitter> _splitters = new();
    readonly List<Crossing> _crossings = new();
    public IReadOnlyList<Splitter> Splitters => _splitters;
    public IReadOnlyList<Crossing> Crossings => _crossings;

    public static bool IsJunction(EntityKind k) => k is EntityKind.Splitter or EntityKind.Crossing;
    /// <summary>Band, Splitter oder Bandbrücke. Nochmal darüber gebaut, dreht es sich nur.</summary>
    public static bool IsBelting(EntityKind k) => k == EntityKind.Belt || IsJunction(k);

    /// <summary>Alles auf Bändern, Splittern und Brücken.</summary>
    public static IReadOnlyList<BeltItem> ItemsOn(Entity? e) => e switch
    {
        Belt b => b.Items.ToArray(),
        Splitter s => [.. s.In.Items, .. s.Out(0).Items, .. s.Out(1).Items, .. s.Out(2).Items],
        Crossing c => [.. c.Over.Items, .. c.Under.Items],
        _ => [],
    };

    public double RateOf(SplitterLane lane) => Math.Min(BeltMaxRate, lane.Meter.PerSecond(Tick) ?? 0);

    // ---- Wer gibt wem etwas? ----

    /// <summary>Was ein Gebäude oder Band vor sich hat. Auf einer Brücke ist es gleich die passende Bahn.</summary>
    Entity? Ahead(int x, int y, Dir way) => At(x, y) switch
    {
        Crossing c => c.Lane(way),
        Splitter s => s.Dir == way ? s : null,
        var e => e,
    };

    /// <summary>Kommt etwas, das in dieser Richtung läuft, hier hinein? Ob gerade Platz ist, spielt keine Rolle.</summary>
    public static bool Takes(Entity? e, Dir way) => e switch
    {
        Belt b => b.Dir != way.Opposite(),
        Crossing c => c.Lane(way) != null,
        Splitter or Plant or Mill or Works or FreightYard => e.Dir == way,
        City c => c.WantsCoal,
        _ => false,
    };

    /// <summary>Gibt der Nachbar auf dieses Feld etwas aus, das dabei in Richtung way läuft?</summary>
    /// <param name="sides">auch über den Seitenausgang eines Splitters, der sich danach richtet, was hier liegt</param>
    public bool Hands(int x, int y, Dir way, bool sides = true) => At(x - way.Dx(), y - way.Dy()) switch
    {
        Belt b => b.Dir == way,
        Splitter s => s.Dir == way || sides && s.Dir != way.Opposite() && LeadsAside(s, way),
        Crossing c => c.Lane(way) != null && Fed(c, way),
        { } e => HasChute(e.Kind) && e.Dir == way && OutputCell(e.X, e.Y, e.Size, e.Dir) == (x, y),
        _ => false,
    };

    /// <summary>Kommt auf der Bahn, die in Richtung way läuft, etwas an? Mehrere Brücken hintereinander zählen als eine.</summary>
    bool Fed(Crossing c, Dir way)
    {
        while (At(c.X - way.Dx(), c.Y - way.Dy()) is Crossing before) c = before;
        return Hands(c.X, c.Y, way, sides: false) || At(c.X - way.Dx(), c.Y - way.Dy()) is Splitter s && s.Dir != way.Opposite();
    }

    /// <summary>
    /// Zur Seite gibt ein Splitter nur etwas ab, wenn es dort wirklich wegführt. Ein Band, das nur vorbeiläuft, bekommt nichts,
    /// eins, das hier erst anfängt, schon.
    /// </summary>
    bool LeadsAside(Splitter s, Dir way)
    {
        var e = At(s.X + way.Dx(), s.Y + way.Dy());
        if (e is not Belt b || b.Dir == way) return Takes(e, way);
        return b.Dir != way.Opposite() && !Hands(b.X, b.Y, b.Dir, sides: false) && !Hands(b.X, b.Y, way.Opposite(), sides: false);
    }

    /// <summary>Hat der i-te Ausgang eines Splitters etwas, das er füllen kann?</summary>
    public bool LeadsOut(Splitter s, int i) { var way = s.WayOf(i); return i == 0 ? Takes(At(s.X + way.Dx(), s.Y + way.Dy()), way) : LeadsAside(s, way); }

    // ---- Beim Bauen: was liegt oder ist geplant ----

    (EntityKind Kind, Dir Dir, int X, int Y)? Lying(int x, int y) =>
        OrderOn(EntityKind.Belt, x, y) is { Type: not OrderType.Remove } o ? (o.Kind, o.Dir, o.X, o.Y) : At(x, y) is { } e ? (e.Kind, e.Dir, e.X, e.Y) : null;

    /// <summary>Wie Hands, zählt aber auch Geplantes.</summary>
    bool WillHand(int x, int y, Dir way) => Lying(x - way.Dx(), y - way.Dy()) switch
    {
        (EntityKind.Belt, var d, _, _) => d == way,
        (EntityKind.Splitter, var d, _, _) => d != way.Opposite(),
        (EntityKind.Crossing, _, _, _) => WillHand(x - way.Dx(), y - way.Dy(), way), // eine Bahn, auf der nichts läuft, richtet sich noch
        var (k, d, ex, ey) => HasChute(k) && d == way && OutputCell(ex, ey, SizeOf(k), d) == (x, y),
        _ => false,
    };

    /// <summary>Wie Takes, zählt aber auch Geplantes.</summary>
    bool WillTake(int x, int y, Dir way) => Lying(x, y) switch
    {
        (EntityKind.Belt, var d, _, _) => d != way.Opposite(),
        (EntityKind.Crossing, _, _, _) => !WillHand(x, y, way.Opposite()),
        (EntityKind.Splitter or EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.Mill or EntityKind.Freight, var d, _, _) => d == way,
        (EntityKind.City, _, _, _) => Takes(At(x, y), way),
        var (k, d, _, _) => WorksSpec.Of(k) != null && d == way,
        _ => false,
    };

    /// <summary>
    /// Jemand zieht ein Band in Richtung way auf dieses Feld. Liegt dort quer ein Band, das durchläuft, wird beim Weiterziehen eine Brücke
    /// daraus, und so herum liegt sie. Null, wenn das Band hier anfängt, endet, abbiegt oder von vorn schon etwas hineinläuft.
    /// </summary>
    public Dir? BridgeFor(int x, int y, Dir way)
    {
        if (Lying(x, y) is not (EntityKind.Belt, var lies, _, _) || lies.Dy() == 0 == (way.Dy() == 0) || !FitsPlan(EntityKind.Crossing, x, y)) return null;
        if (!WillHand(x, y, lies) || !WillTake(x + lies.Dx(), y + lies.Dy(), lies) || WillHand(x, y, way.Opposite())) return null;
        return way.Dy() == 0 ? Crossing.DirOf(way, lies) : Crossing.DirOf(lies, way);
    }

    /// <summary>Kann ein Band, das in Richtung way auf dieses Feld kommt, hier weiterlaufen? Ist es leer, wenn dort eins hinpasst.</summary>
    public bool GoesOn(int x, int y, Dir way) => Lying(x, y) == null ? FitsPlan(EntityKind.Belt, x, y) : WillTake(x, y, way);

    /// <summary>So herum passt ein Splitter oder eine Brücke hier zu dem, was schon da ist. Null, wenn nichts etwas vorgibt.</summary>
    public Dir? FittingDir(EntityKind k, int x, int y)
    {
        if (Lying(x, y) is { } lies && lies.Kind == k) return lies.Dir;
        Dir? In(Dir a, Dir b) // welche der beiden Richtungen läuft hier
        {
            if (Lying(x, y) is (EntityKind.Belt, var d, _, _) && (d == a || d == b)) return d;
            bool one = WillHand(x, y, a), two = WillHand(x, y, b);
            return one != two ? one ? a : b : null;
        }
        if (k == EntityKind.Splitter && Lying(x, y) is (EntityKind.Belt, var on, _, _))
        {
            Dir right = on.Next(), left = right.Opposite(); // auf einer Kurve kommt es von der Seite, und ein Splitter nimmt nur hinten an
            return WillHand(x, y, on) || WillHand(x, y, right) == WillHand(x, y, left) ? on : WillHand(x, y, right) ? right : left;
        }
        Dir? across = In(Dir.East, Dir.West), along = In(Dir.South, Dir.North);
        if (k == EntityKind.Splitter) return across == null ? along : along == null ? across : null;
        if (across == null && along == null) return null;
        return Crossing.DirOf(across ?? Dir.East, along ?? Dir.South);
    }

    // ---- Verbindungen neu bestimmen, siehe Rebuild ----

    void AimSplitters()
    {
        foreach (var s in _splitters)
            for (int i = 0; i < Splitter.Ways; i++)
            {
                var way = s.WayOf(i);
                s.Out(i).Target = LeadsOut(s, i) ? Ahead(s.X + way.Dx(), s.Y + way.Dy(), way) : null;
            }
    }

    /// <summary>
    /// Jede Bahn einer Brücke läuft so, wie die Bänder an ihren Enden es vorgeben. Mehrere Brücken hintereinander zählen als eine.
    /// Was etwas hineingibt, zählt mehr als das, was etwas abnimmt. Gibt nichts den Ausschlag, bleibt es, wie es ist.
    /// </summary>
    void AlignCrossings()
    {
        foreach (var first in _crossings)
            for (var on = Dir.East; on <= Dir.South; on++)
            {
                if (At(first.X - on.Dx(), first.Y - on.Dy()) is Crossing) continue; // gehört zu einer Reihe, die weiter vorn anfängt
                var last = first;
                while (At(last.X + on.Dx(), last.Y + on.Dy()) is Crossing next) last = next;
                var back = on.Opposite();
                Entity? before = At(first.X - on.Dx(), first.Y - on.Dy()), behind = At(last.X + on.Dx(), last.Y + on.Dy());
                bool feedsOn = Hands(first.X, first.Y, on, sides: false), feedsBack = Hands(last.X, last.Y, back, sides: false);
                bool aside = before is Splitter s && s.Dir != back, asideBack = behind is Splitter t && t.Dir != on; // auch zur Seite, falls die Brücke dort wegführt
                bool? way = Either(feedsOn, feedsBack) ?? (feedsOn ? null : Either(LeadsOn(behind, on), LeadsOn(before, back)) ?? Either(aside, asideBack) ?? Either(Takes(behind, on), Takes(before, back)));
                for (var c = first; ; c = (Crossing)At(c.X + on.Dx(), c.Y + on.Dy())!)
                {
                    if (way is { } forward && c.Lane(forward ? on : back) == null) c.SetDir(Crossing.With(c.Dir, forward ? on : back));
                    if (c == last) break;
                }
            }
        static bool? Either(bool a, bool b) => a == b ? null : a;
        static bool LeadsOn(Entity? e, Dir way) => e is Belt ? e.Dir == way : Takes(e, way);
    }

    /// <summary>Bänder so ordnen, dass immer erst weiterläuft, was weiter vorn liegt.</summary>
    void OrderBelts()
    {
        _order.Clear();
        var chain = new Stack<(Conveyor At, int End)>();
        foreach (var start in _belts.Concat<Conveyor>(_splitters).Concat(_crossings.SelectMany(c => new[] { c.Over, c.Under })))
        {
            Visit(start);
            while (chain.TryPop(out var now))
                if (now.End == now.At.Ends) _order.Add(now.At);
                else { chain.Push((now.At, now.End + 1)); Visit(now.At.After(now.End) as Conveyor); }
        }
        void Visit(Conveyor? c) { if (c is { Visited: false }) { c.Visited = true; chain.Push((c, 0)); } }
    }

    // ---- Spielstand ----

    /// <summary>Splitter und Bandbrücken mit allem, was darauf liegt. Fehlt, solange es keine gibt.</summary>
    internal sealed record JunctionData(SplitterData[] Splitters, CrossingData[] Crossings);
    /// <param name="Rates">Eingang, dann die drei Ausgänge</param>
    /// <param name="Turns">je Ware der nächste Ausgang, ohne die Nullen am Ende</param>
    internal sealed record SplitterData(int X, int Y, Dir Dir, int[] Turns, SaveGame.ItemData[] In, SaveGame.ItemData[][] Out, long[]?[] Rates);
    /// <param name="Rates">oben, unten</param>
    internal sealed record CrossingData(int X, int Y, Dir Dir, SaveGame.ItemData[] Over, SaveGame.ItemData[] Under, long[]?[] Rates);

    JunctionData? SaveJunctions()
    {
        if (_splitters.Count + _crossings.Count == 0) return null;
        return new(_splitters.Select(s => new SplitterData(s.X, s.Y, s.Dir, s.Turns[..(Array.FindLastIndex(s.Turns, t => t != 0) + 1)], Pack(s.In.Items), [Pack(s.Out(0).Items), Pack(s.Out(1).Items), Pack(s.Out(2).Items)],
                [s.In.Meter.Save(), s.Out(0).Meter.Save(), s.Out(1).Meter.Save(), s.Out(2).Meter.Save()])).ToArray(),
            _crossings.Select(c => new CrossingData(c.X, c.Y, c.Dir, Pack(c.Over.Items), Pack(c.Under.Items), [c.Over.Meter.Save(), c.Under.Meter.Save()])).ToArray());
        static SaveGame.ItemData[] Pack(ReadOnlySpan<BeltItem> items) => items.ToArray().Select(i => new SaveGame.ItemData(i.Type, i.From, i.Pos, i.Moved)).ToArray();
    }

    void LoadJunctions(JunctionData? d)
    {
        BeltItem Item(SaveGame.ItemData i) => new() { Type = i.Type, From = i.From, Pos = i.Pos, Moved = i.Moved, Tick = Tick };
        foreach (var q in d?.Splitters ?? [])
        {
            var s = new Splitter(q.X, q.Y, q.Dir);
            q.Turns.CopyTo(s.Turns, 0);
            for (int i = -1; i < Splitter.Ways; i++)
            {
                var lane = i < 0 ? s.In : s.Out(i);
                foreach (var item in i < 0 ? q.In : q.Out[i]) lane.Put(Item(item));
                lane.Meter.Load(q.Rates[i + 1]);
            }
            Add(s);
        }
        foreach (var q in d?.Crossings ?? [])
        {
            var c = new Crossing(q.X, q.Y, q.Dir);
            foreach (var (lane, items, rate) in new[] { (c.Over, q.Over, q.Rates[0]), (c.Under, q.Under, q.Rates[1]) })
            {
                foreach (var item in items) lane.Slots[lane.Count++] = Item(item);
                lane.Meter.Load(rate);
            }
            Add(c);
        }
    }
}
