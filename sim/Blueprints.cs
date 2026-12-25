namespace Fabrik.Sim;

// Baupläne: ein Stück Fabrik, das man sich merkt und woanders wieder hinlegt. Die Gehilfen bauen es dort auf.
// Hingelegte Teile kosten erst Geld, wenn sie wirklich gebaut werden, deshalb darf ein Bauplan teurer sein als das Konto.

public static class BlueprintRules
{
    public const int FromCity = 3;   // ab so vielen Städten am Netz gibt es Baupläne
    public const int MaxSide = 64;   // Kantenlänge in Feldern, später je Stufe (Stadt, Region, Land) mehr
    public const int MaxCount = 60;
}

/// <summary>Ein Teil darin, X und Y ab der linken oberen Ecke. Bei Rohren stehen in Dir die Seiten.</summary>
public readonly record struct BlueprintPart(EntityKind Kind, int X, int Y, Dir Dir)
{
    public int Size => World.SizeOf(Kind);
}

/// <summary>Was aus einem Teil an seiner Stelle würde.</summary>
public enum PartFit : byte { Free, There, Blocked }

public sealed class Blueprint
{
    public readonly BlueprintPart[] Parts;
    public readonly int Width, Height;
    readonly Blueprint?[] _turned = new Blueprint?[4];

    /// <param name="parts">an beliebiger Stelle, der Bauplan beginnt immer bei 0</param>
    public Blueprint(IEnumerable<BlueprintPart> parts)
    {
        var all = parts.ToList();
        int x = all.Min(p => p.X), y = all.Min(p => p.Y);
        Parts = all.Select(p => p with { X = p.X - x, Y = p.Y - y }).OrderBy(p => p.Y).ThenBy(p => p.X).ThenBy(p => p.Kind).ToArray();
        Width = Parts.Max(p => p.X + p.Size); Height = Parts.Max(p => p.Y + p.Size);
    }

    public int Count(EntityKind k) => Parts.Count(p => p.Kind == k);

    /// <summary>So oft im Uhrzeigersinn gedreht, wie die Richtung von Osten weg ist.</summary>
    public Blueprint Turned(Dir dir) => dir == Dir.East ? this : _turned[(int)dir] ??= Turn((int)dir);

    /// <summary>
    /// Die Rutsche von Mine, Mühle und Fabriken sitzt nicht in der Mitte und nicht in jeder Richtung an derselben Ecke. Endet sie nach dem
    /// Drehen neben ihrem Band, bei kleinen Gebäuden ein Feld, bei großen zwei, kommen dort Bänder dazu, damit nichts abreißt. Ist dafür kein
    /// Platz, weil sie direkt an einem Splitter oder einer Brücke sitzt, rückt das Gebäude zur Seite, wenn es dort hinpasst.
    /// </summary>
    Blueprint Turn(int times)
    {
        (int x, int y) Move(int x, int y, int size)
        {
            for (int i = 0, h = Height, w = Width; i < times; i++, (w, h) = (h, w)) (x, y) = (h - y - size, x);
            return (x, y);
        }
        Dir Around(Dir d) => (Dir)(((int)d + times) & 3);

        var before = Cells(Parts);
        var turned = Parts.Select(p => { var (x, y) = Move(p.X, p.Y, p.Size); return new BlueprintPart(p.Kind, x, y, p.Kind == EntityKind.Pipe ? (Dir)Pipe.Turn((int)p.Dir, times) : World.Turns(p.Kind) ? Around(p.Dir) : Dir.East); }).ToList();
        var after = Cells(turned);
        for (int i = 0; i < Parts.Length; i++)
        {
            var (old, now) = (Parts[i], turned[i]);
            if (!World.HasChute(old.Kind)) continue;
            var goal = World.OutputCell(old.X, old.Y, old.Size, old.Dir);
            if (!before.ContainsKey(goal)) continue;
            var wanted = Move(goal.x, goal.y, 1);
            var end = World.OutputCell(now.X, now.Y, now.Size, now.Dir);
            if (end != wanted && Tight(wanted, end) && Shift(i, wanted.x - end.x, wanted.y - end.y)) continue;
            var way = wanted.x > end.x ? Dir.East : wanted.x < end.x ? Dir.West : wanted.y > end.y ? Dir.South : Dir.North;
            for (; end != wanted && !after.ContainsKey(end); end = (end.x + way.Dx(), end.y + way.Dy())) turned.Add(after[end] = new BlueprintPart(EntityKind.Belt, end.x, end.y, way));
            // Ein Splitter nimmt nur hinten an. Auf dieser Seite war nichts, sonst käme das Band hier nicht heran, also verliert er keinen Ausgang
            if (end == wanted && after[end] is { Kind: EntityKind.Splitter } s && wanted != World.OutputCell(now.X, now.Y, now.Size, now.Dir)) turned[turned.IndexOf(s)] = after[end] = s with { Dir = way };
        }
        return new Blueprint(turned);

        // Auf einem gewöhnlichen Band kommt die Ware überall an, da bleibt das Gebäude stehen
        bool Tight((int, int) wanted, (int, int) end) =>
            after[wanted].Kind == EntityKind.Crossing || after.TryGetValue(end, out var there) && (World.IsJunction(there.Kind) || after[wanted].Kind == EntityKind.Splitter);

        // Geht nur, wenn das Gebäude dort nichts berührt und jedes Band, das hineinführt, immer noch hineinführt
        bool Shift(int i, int dx, int dy)
        {
            var now = turned[i]; var moved = now with { X = now.X + dx, Y = now.Y + dy };
            if (turned.Any(p => p != now && p.X < moved.X + moved.Size && moved.X < p.X + p.Size && p.Y < moved.Y + moved.Size && moved.Y < p.Y + p.Size)) return false;
            if (turned.Any(p => World.IsBelting(p.Kind) && Leads(p, now) && !Leads(p, moved))) return false;
            foreach (var cell in after.Where(c => c.Value == now).Select(c => c.Key).ToArray()) after.Remove(cell);
            for (int k = 0; k < now.Size * now.Size; k++) after[(moved.X + k % now.Size, moved.Y + k / now.Size)] = moved;
            turned[i] = moved;
            return true;
        }
        static bool Leads(BlueprintPart p, BlueprintPart to) => p.X + to.Dir.Dx() is var x && p.Y + to.Dir.Dy() is var y && x >= to.X && x < to.X + to.Size && y >= to.Y && y < to.Y + to.Size;

        // Kabel und Rohre liegen darunter und halten niemanden auf
        static Dictionary<(int, int), BlueprintPart> Cells(IEnumerable<BlueprintPart> parts)
        {
            var at = new Dictionary<(int, int), BlueprintPart>();
            foreach (var p in parts)
                if (World.LayerOf(p.Kind) == 0)
                    for (int i = 0; i < p.Size * p.Size; i++) at[(p.X + i % p.Size, p.Y + i / p.Size)] = p;
            return at;
        }
    }

    internal int[][] Save() => Parts.Select(p => new[] { (int)p.Kind, p.X, p.Y, (int)p.Dir }).ToArray();
    internal static Blueprint Load(int[][] parts) => new(parts.Select(p => new BlueprintPart((EntityKind)p[0], p[1], p[2], (Dir)p[3])));
}

public sealed partial class World
{
    readonly List<Blueprint> _blueprints = new();
    int _placed; // laufende Nummer der hingelegten Baupläne
    public IReadOnlyList<Blueprint> Blueprints => _blueprints;
    /// <summary>Einmal freigeschaltet bleibt es dabei, auch wenn eine Stadt später kein Kabel mehr hat.</summary>
    public bool BlueprintsFree { get; internal set; }

    void NoteBlueprints() => BlueprintsFree |= _cities.Count(c => c.Connected) >= BlueprintRules.FromCity;

    /// <summary>Alles in diesem Rechteck, auch wenn es nur hineinragt, und schon Geplantes. Null, wenn dort nichts ist oder es zu groß wird.</summary>
    public Blueprint? Capture(int x0, int y0, int x1, int y1)
    {
        var parts = new HashSet<BlueprintPart>();
        for (int y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
            {
                if (At(x, y) is { Kind: not EntityKind.City } e && !IsExport(e.Kind) && !(e is SunModule or Belt && OrderOn(e.Kind, x, y) is { Type: OrderType.Build })) parts.Add(new(e.Kind, e.X, e.Y, e.Dir));
                if (CableAt(x, y) != null) parts.Add(new(EntityKind.Cable, x, y, Dir.East));
                if (PipeAt(x, y) is { } pipe && OrderOn(EntityKind.Pipe, x, y) == null) parts.Add(new(EntityKind.Pipe, x, y, pipe.Dir));
                foreach (var o in new[] { OrderOn(EntityKind.Belt, x, y), OrderOn(EntityKind.Cable, x, y), OrderOn(EntityKind.Pipe, x, y) })
                    if (o is { Type: OrderType.Build } && !IsExport(o.Kind)) parts.Add(new(o.Kind, o.X, o.Y, Turns(o.Kind) || o.Kind == EntityKind.Pipe ? o.Dir : Dir.East));
            }
        if (parts.Count == 0) return null;
        var plan = new Blueprint(parts);
        return Math.Max(plan.Width, plan.Height) > BlueprintRules.MaxSide ? null : plan;
    }

    /// <summary>Merkt sich den Bereich. Ergebnis ist die Nummer ab 1, bei einem gleichen Bauplan dessen Nummer.</summary>
    int SaveBlueprint(int from, int to)
    {
        if (!BlueprintsFree || Capture(from % Width, from / Width, to % Width, to / Width) is not { } plan) return 0;
        int same = _blueprints.FindIndex(b => b.Parts.AsSpan().SequenceEqual(plan.Parts));
        if (same >= 0) return same + 1;
        if (_blueprints.Count >= BlueprintRules.MaxCount) return 0;
        _blueprints.Add(plan);
        return _blueprints.Count;
    }

    bool DeleteBlueprint(int number)
    {
        if (number < 0 || number >= _blueprints.Count) return false;
        _blueprints.RemoveAt(number);
        return true;
    }

    /// <summary>Steht es dort schon, ist Platz, oder ist etwas im Weg? Einer Mine kann auch die Kohle fehlen, und ein Rohr kann den falschen Stoff führen.</summary>
    public PartFit FitOf(in BlueprintPart p, int left, int top)
    {
        int x = left + p.X, y = top + p.Y;
        if (p.Kind == EntityKind.Pipe && PipeLinks(x, y) is >= 0 and var links) return Holds(links, (int)p.Dir) ? PartFit.There : PartFit.Blocked;
        bool turns = Turns(p.Kind);
        Entity? e = EntityOn(p.Kind, x, y);
        if (e != null && e.Kind == p.Kind && e.X == x && e.Y == y && (!turns || e.Dir == p.Dir) && OrderOn(p.Kind, x, y) == null) return PartFit.There;
        if (p.Kind == EntityKind.Module && e is SunModule { Kind: EntityKind.CrystalModule } && e.X == x && e.Y == y) return PartFit.There; // liegt schon in besser da
        if (e is Crossing over && OrderOn(p.Kind, x, y) == null && (p.Kind == EntityKind.Crossing || p.Kind == EntityKind.Belt && over.Lane(p.Dir) != null)) return PartFit.There; // darüber oder darunter läuft es schon
        if (OrderOn(p.Kind, x, y) is { Type: OrderType.Build } o && o.Kind == p.Kind && o.X == x && o.Y == y && (!turns || o.Dir == p.Dir)) return PartFit.There;
        if (p.Kind == EntityKind.Belt && OrderOn(p.Kind, x, y) is { Kind: EntityKind.Crossing, Type: OrderType.Build } planned && Crossing.WaysOf(planned.Dir) is var (above, below) && (above == p.Dir || below == p.Dir)) return PartFit.There;
        if (IsJunction(p.Kind) && OrderOn(p.Kind, x, y) is { Kind: EntityKind.Belt, Type: not OrderType.Remove }) return PartFit.Free; // wie auf einem liegenden Band
        return NoOrders(p.Kind, x, y) && Fits(p.Kind, x, y) && !(IsPiped(p.Kind) && Clash(p.Kind, x, y, p.Dir) != null) ? PartFit.Free : PartFit.Blocked;
        // Eine Brücke verbindet nur, was gerade hindurchläuft
        static bool Holds(int there, int wanted) => (there & wanted) == wanted && (there != PipeRules.Bridge || wanted == PipeRules.Bridge || (wanted & 5) == 0 || (wanted & 10) == 0);
    }

    /// <summary>Was die noch fehlenden Teile an dieser Stelle zusammen kosten.</summary>
    public long CostOf(Blueprint plan, int left, int top)
    {
        Span<int> n = stackalloc int[_planned.Length];
        foreach (var p in plan.Parts) if (FitOf(p, left, top) == PartFit.Free) n[(int)p.Kind]++;
        long sum = 0;
        for (int k = 0; k < n.Length; k++)
        {
            if (n[k] == 0) continue;
            var kind = (EntityKind)k;
            if (IsFlat(kind)) sum += n[k] * CostOf(kind);
            else for (int i = 0, owned = Owned(kind); i < n[k]; i++) sum += PriceOf(kind, owned + i);
        }
        return sum;
    }

    /// <summary>Was alle Teile zusammen kosten würden, egal wo.</summary>
    public long CostOf(Blueprint plan)
    {
        long sum = 0;
        foreach (var kinds in plan.Parts.GroupBy(p => p.Kind))
            if (IsFlat(kinds.Key)) sum += kinds.Count() * CostOf(kinds.Key);
            else for (int i = 0, owned = Owned(kinds.Key); i < kinds.Count(); i++) sum += PriceOf(kinds.Key, owned + i);
        return sum;
    }

    /// <summary>Alles, was noch zu bauen ist, ist zu teuer oder wartet auf ein fertiges Stück.</summary>
    public bool OutOfMoney => _orders.Count > 0 && _orders.TrueForAll(o => !Payable(o)) && _orders.Exists(TooDear);

    /// <summary>Legt den Bauplan hin. Was nicht passt, bleibt weg, der Rest wird gebaut. Ergebnis: Zahl der neuen Teile.</summary>
    int PlaceBlueprint(int number, int left, int top, Dir dir)
    {
        if (!BlueprintsFree || number < 0 || number >= _blueprints.Count || dir is < Dir.East or > Dir.North) return 0;
        var plan = _blueprints[number].Turned(dir);
        if (!InSight(left + plan.Width / 2.0, top + plan.Height / 2.0)) return 0;
        int added = 0;
        foreach (var p in plan.Parts)
        {
            if (FitOf(p, left, top) != PartFit.Free) continue;
            if (added++ == 0) _placed++;
            if (IsJunction(p.Kind) && OrderOn(p.Kind, left + p.X, top + p.Y) is { } belt) Drop(belt);
            AddOrder(new Order(OrderType.Build, p.Kind, left + p.X, top + p.Y, p.Dir) { Site = _placed, Unpaid = true });
        }
        return added;
    }

    /// <summary>Alles Ungebaute, das mit diesem Teil zusammen hingelegt wurde, wieder wegnehmen.</summary>
    void CancelSite(int site)
    {
        foreach (var o in _orders.ToArray()) if (o.Site == site) Drop(o);
    }
}
