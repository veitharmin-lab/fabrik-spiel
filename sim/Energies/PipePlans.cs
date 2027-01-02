namespace Fabrik.Sim;

// Was hängt zusammen, sobald alles Geplante steht? Clash in Pipes.cs kennt nur Gebautes. Wer schneller zieht, als gebaut wird, bekäme sonst eine
// Leitung, deren letztes Stück niemand bauen kann, weil sich genau dort zwei Stoffe mischen.

public sealed partial class World
{
    /// <summary>Was sich mischen würde, wenn man das hier hinstellt, auch später mit dem, was erst geplant ist. Null, wenn alles passt.</summary>
    /// <param name="dir">bei Rohren die Seiten</param>
    public (Fluid A, Fluid B)? PlanClash(EntityKind k, int x, int y, Dir dir)
    {
        if (!IsPiped(k)) return null;
        bool soon = OrderOn(k, x, y) == null && InReach(x, y, SizeOf(k)); // dann steht es sofort, neben allem, was erst noch abgerissen wird
        return (soon || !PipesInWork ? Clash(k, x, y, dir) : null) ?? LaterClash(k, x, y, dir);
    }
    (Fluid A, Fluid B)? LaterClash(EntityKind k, int x, int y, Dir dir)
    {
        if (!PipesInWork) return Clash(k, x, y, dir);
        var walk = new PipeWalk(this); foreach (var n in walk.Hold(k, x, y, dir)) if (walk.Clash(n) is { } later) return later;
        return null;
    }
    /// <summary>Ist irgendwo etwas mit Anschlüssen geplant oder zum Abriss vorgemerkt?</summary>
    bool PipesInWork => _orders.Exists(o => o.Type != OrderType.Rotate && IsPiped(o.Kind));

    /// <summary>
    /// Der Stoff, der mit diesem Teil gerade in einen Tank liefe, obwohl er nicht in die fertige Leitung gehört: Die Pumpe ist noch nicht abgerissen, oder in den
    /// Rohren steht ein Rest. Aus dem Tank bekäme ihn niemand mehr heraus, und das letzte Rohr bliebe liegen. Solange wartet das Teil, denn aus bloßen Rohren spült
    /// die neue Leitung den Rest hinaus. None, wenn nichts im Weg ist.
    /// </summary>
    public Fluid Spoils(Order o) => o.Type == OrderType.Build ? Spoils(o.Kind, o.X, o.Y, o.Dir, o) : Fluid.None;
    Fluid Spoils(EntityKind k, int x, int y, Dir dir, Order? o = null)
    {
        if (k is not (EntityKind.Pipe or EntityKind.Tank) || !PipesInWork) return Fluid.None;
        PipeNode[] nodes = k == EntityKind.Tank ? [new OilTank(x, y).Node] : new Pipe(x, y, dir) is var p && p.Over != null ? [p.Main, p.Over] : [p.Main];
        for (int i = 0; i < nodes.Length; i++)
        {
            var nets = Beside(nodes[i], k == EntityKind.Pipe ? (int)dir : PipeRules.Any, k == EntityKind.Pipe).Select(n => n.Net).Distinct().ToList(); int set = Takes(nodes[i]);
            if (k == EntityKind.Pipe && !nets.Exists(n => n.Tanks > 0)) continue;
            foreach (var n in nets) set &= n.Accepts;
            if (set == 0 || !nets.Exists(n => n.Mask != PipeRules.AnyFluid || n.Grams > 0)) continue; // mischt sich ohnehin, oder es läuft noch gar nichts
            int fits = Finished(k, x, y, dir, i, o); if (fits == 0) continue;
            if ((set & fits) == 0) return PipeRules.First(set);
            if (nets.Find(n => n.Grams > 0 && (set & PipeRules.Bit(n.Fluid) & ~fits) != 0) is { } rest) return rest.Fluid;
        }
        return Fluid.None;
    }

    /// <summary>Stoffe, die in der fertigen Leitung durch dieses Teil dürfen. Gemerkt, solange sich nichts ändert, weil jeder Gehilfe in jedem Tick danach fragt.</summary>
    int Finished(EntityKind k, int x, int y, Dir dir, int node, Order? o)
    {
        int tanks = 0; foreach (var net in _pipeNets) tanks = HashCode.Combine(tanks, net.Tanks > 0 && net.Grams > 0 ? net.Fluid : Fluid.None);
        if (_finishedFor != (OrderVersion, _pipeBuilds, tanks)) { _finished.Clear(); _finishedFor = (OrderVersion, _pipeBuilds, tanks); }
        if (o != null && _finished.TryGetValue((o, node), out int known)) return known;
        var walk = new PipeWalk(this); int fits = walk.Allows(walk.Hold(k, x, y, dir)[node]); if (o != null) _finished[(o, node)] = fits;
        return fits;
    }
    readonly Dictionary<(Order, int), int> _finished = new();
    (int, int, int) _finishedFor;
    int _pipeBuilds; // wie oft RebuildPipes schon lief

    /// <summary>Was ist hinter dieser Seite eines Feldes, gebaut oder geplant: Welche Stoffe passen dort hinein, und hängt ein Tank daran? Null, wenn dort nichts anschließt.</summary>
    /// <param name="asks">der Auftrag, der selbst danach fragt. Er zählt nicht mit</param>
    /// <param name="now">nur, was jetzt dasteht, auch Vorgemerktes</param>
    /// <param name="links">Seiten des Rohrs, das danach fragt. Bei Tanks und Gebäuden -1</param>
    public (int Accepts, bool Tank)? Behind(int x, int y, Dir side, Order? asks = null, bool now = false, int links = -1)
    {
        var walk = new PipeWalk(this, asks, !now, !now); if (walk.Across(x, y, side, links) is not { } first) return null;
        int accepts = PipeRules.AnyFluid; bool tank = false;
        foreach (var n in walk.From(first)) { accepts &= PipeWalk.Holds(n); tank |= n.Room == PipeRules.TankRoom; }
        return (accepts, tank);
    }

    /// <summary>Das Gebäude und sein Anschluss auf dieser Seite eines Feldes, gebaut oder geplant.</summary>
    public (EntityKind Kind, Port Port)? PortAcross(int x, int y, Dir side, bool now = false) => new PipeWalk(this, null, !now, !now).PortOn(x, y, side);

    /// <summary>Geht von Stück zu Stück durch Gebautes und Geplantes. Was zum Abriss vorgemerkt ist, zählt schon nicht mehr.</summary>
    /// <param name="without">dieser Auftrag zählt nicht mit</param>
    /// <param name="plans">auch durch Geplantes</param>
    /// <param name="marks">ohne Vorgemerktes</param>
    sealed class PipeWalk(World w, Order? without = null, bool plans = true, bool marks = true)
    {
        readonly Dictionary<Order, bool> _stuck = new();
        /// <summary>Kann das schon neben dem nicht stehen, was fertig dasteht und bleibt? Dann wartet es womöglich für immer und soll nicht die ganze Leitung sperren.</summary>
        bool Stuck(Order o)
        {
            if (_stuck.TryGetValue(o, out bool known)) return known;
            bool stuck = false;
            if (w.Mixes(o)) { var walk = new PipeWalk(w, null, false); foreach (var n in walk.Hold(o.Kind, o.X, o.Y, o.Dir)) stuck |= walk.Clash(n) != null; }
            return _stuck[o] = stuck;
        }
        bool Counts(Order o) => o != without && (o.Type == OrderType.Build ? plans : marks);
        readonly Dictionary<(int, int), Pipe> _pipes = new(); // in der Hand und geplant
        readonly Dictionary<(int, int), (EntityKind Kind, PipeNode[] Nodes)> _others = new();

        /// <summary>Das hier steht in Gedanken auch schon da.</summary>
        public Pipe Hold(Pipe p) => _pipes[(p.X, p.Y)] = p;
        public PipeNode[] Hold(EntityKind k, int x, int y, Dir dir)
        {
            if (k == EntityKind.Pipe) { var p = Hold(new Pipe(x, y, dir)); return p.Over == null ? [p.Main] : [p.Main, p.Over]; }
            PipeNode[] nodes = k == EntityKind.Tank ? [new OilTank(x, y).Node] : PlantSpec.Is(k) && !w.Wet ? [] : OilRules.PortsAt(k, x, y, dir); int size = SizeOf(k);
            for (int i = 0; i < size * size; i++) _others[(x + i % size, y + i / size)] = (k, nodes);
            return nodes;
        }
        /// <summary>Doch nicht.</summary>
        public void Drop(EntityKind k, int x, int y)
        {
            if (k == EntityKind.Pipe) _pipes.Remove((x, y));
            else for (int i = 0, size = SizeOf(k); i < size * size; i++) _others.Remove((x + i % size, y + i / size));
        }

        Pipe? PipeOn(int x, int y)
        {
            if (_pipes.TryGetValue((x, y), out var p)) return p;
            return w.OrderOn(EntityKind.Pipe, x, y) is { } o && Counts(o) ? o.Type == OrderType.Build && !Stuck(o) ? Hold(new Pipe(x, y, o.Dir)) : null : w.PipeAt(x, y);
        }
        (EntityKind Kind, PipeNode[] Nodes)? OtherOn(int x, int y)
        {
            if (_others.TryGetValue((x, y), out var held)) return held;
            if (w.OrderOn(EntityKind.Tank, x, y) is { Type: not OrderType.Rotate } o && Counts(o)) return o.Type == OrderType.Build && IsPiped(o.Kind) && !Stuck(o) ? (o.Kind, Hold(o.Kind, o.X, o.Y, o.Dir)) : null;
            return w.At(x, y) switch { OilTank t => (t.Kind, [t.Node]), IPiped m and Entity e => (e.Kind, m.Ports), _ => null };
        }

        /// <summary>Was auf dieser Seite an einen Anschluss oder Tank anschließt, oder an ein Rohr mit diesen Seiten.</summary>
        public PipeNode? Across(int x, int y, Dir side, int links = -1)
        {
            int nx = x + side.Dx(), ny = y + side.Dy(); var back = side.Opposite();
            if (PipeOn(nx, ny) is { } p) return links >= 0 && ((links & 1 << (int)side) == 0 || (p.Links & 1 << (int)back) == 0) ? null : p.On(back);
            if (OtherOn(nx, ny) is { } other) foreach (var n in other.Nodes) if (n is not Port q || q.X == nx && q.Y == ny && q.Side == back) return n;
            return null;
        }

        public (EntityKind, Port)? PortOn(int x, int y, Dir side) => PipeOn(x + side.Dx(), y + side.Dy()) == null && Across(x, y, side) is Port p ? (OtherOn(p.X, p.Y)!.Value.Kind, p) : null;

        /// <summary>Alles, was daran hängt, es selbst zuerst.</summary>
        public IEnumerable<PipeNode> From(PipeNode start)
        {
            var seen = new HashSet<PipeNode> { start }; var queue = new Queue<PipeNode>(seen);
            while (queue.TryDequeue(out var n))
            {
                yield return n;
                bool pipe = n is not Port && n.Room != PipeRules.TankRoom; int links = pipe ? PipeOn(n.X, n.Y)!.Links : -1;
                for (var d = Dir.East; d <= Dir.North; d++)
                    for (int i = 0; i < n.Size && (n.Sides & 1 << (int)d) != 0; i++)
                    {
                        var (x, y) = d is Dir.East or Dir.West ? (n.X + (d == Dir.East ? n.Size - 1 : 0), n.Y + i) : (n.X + i, n.Y + (d == Dir.South ? n.Size - 1 : 0));
                        if (Across(x, y, d, links) is { } next && seen.Add(next)) queue.Enqueue(next);
                    }
                // Im Inneren geht es weiter, oder es kommt wie bei einer Druckstation vorn dasselbe heraus
                if (n is Port && OtherOn(n.X, n.Y) is { } own && (own.Kind is EntityKind.WellPump or EntityKind.Booster || PlantSpec.Is(own.Kind))) foreach (var twin in own.Nodes) if (seen.Add(twin)) queue.Enqueue(twin);
            }
        }

        public (Fluid A, Fluid B)? Clash(PipeNode start)
        {
            int set = PipeRules.AnyFluid;
            foreach (var n in From(start)) { if (Holds(n) is var takes && (set & takes) == 0) return (PipeRules.First(set), PipeRules.First(takes)); set &= takes; }
            return null;
        }
        /// <summary>Stoffe, die überall hineinpassen, wohin es von hier geht.</summary>
        public int Allows(PipeNode start) { int set = PipeRules.AnyFluid; foreach (var n in From(start)) set &= Holds(n); return set; }
        /// <summary>Stoffe, die dort hineinpassen. In einem Tank, der nicht leer ist, nur der eine.</summary>
        public static int Holds(PipeNode n) => n is { Room: PipeRules.TankRoom, Net: { Grams: > 0 } net } ? Takes(n) & PipeRules.Bit(net.Fluid) : Takes(n);
    }
}
