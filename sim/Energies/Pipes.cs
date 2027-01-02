namespace Fabrik.Sim;

// Rohre: eine eigene Ebene unter Bändern und Kabeln. Zwei Rohre verbinden sich nur, wo man das eine in das andere hineinzieht, zieht man
// quer darüber, wird es eine Brücke. Anschlüsse von Gebäuden und Tanks greifen von selbst in das Rohr davor. Alles, was so zusammenhängt, ist
// ein Netz mit genau einem Stoff. Was zwei Stoffe zusammenbrächte, lässt sich gar nicht erst bauen.

public enum Fluid : byte { None, Crude, Heavy, Diesel, Gas, Water, Pure }

public static class PipeRules
{
    /// <summary>So viel Gramm passen in ein Rohr, in einen Anschluss und in einen Tank.</summary>
    public const int Room = 20_000, TankRoom = 4_000_000;
    public const double TankPrice = 3_000, TankGrowth = 1.1; public const int TankCalm = 10;
    /// <summary>Alle vier Seiten offen und das Zeichen für eine Brücke: Ost und West laufen unten durch, Nord und Süd im Bogen darüber.</summary>
    public const int Bridge = 31;
    /// <summary>Alle vier Seiten eines Rohrs, ein Bit je Richtung.</summary>
    public const int Any = 15;
    /// <summary>Menge von Stoffen, ein Bit je Stoff.</summary>
    public const int AnyFluid = 63;
    /// <summary>In Tanks gehört kein Wasser: Im Netz hülfe es keinem Kraftwerk, weil Wasser danach geht, was die Pumpen gerade fördern.</summary>
    public const int TankFluids = AnyFluid & ~WaterRules.Any;
    public static int Bit(Fluid f) => f == Fluid.None ? 0 : 1 << (int)f - 1;
    /// <summary>Der einzige Stoff der Menge. None, wenn es mehrere sind.</summary>
    public static Fluid Only(int set) => (set & set - 1) == 0 ? First(set) : Fluid.None;
    internal static Fluid First(int set) { for (int f = 1; f <= (int)Fluid.Pure; f++) if ((set & 1 << f - 1) != 0) return (Fluid)f; return Fluid.None; }

    /// <summary>Was beim Ziehen mit einem Feld geschieht, steht in Command.C: einzeln gesetzt, vom Nachbarn hineingezogen, oder quer darüber hinweg.</summary>
    public const int Single = 0, Drawn = 1, Crossed = 2;
}

/// <summary>Ein Stück, in dem etwas steht: Rohr, eine Lage einer Brücke, Tank oder Anschluss eines Gebäudes.</summary>
/// <param name="sides">ein Bit je Richtung, in der es weitergehen kann</param>
public class PipeNode(int x, int y, int size, int sides, int room)
{
    public readonly int X = x, Y = y, Size = size, Sides = sides, Room = room;
    public PipeNet Net { get; internal set; } = null!;
    internal Fluid Held; internal long Share; // nur während eines Umbaus: was aus dem alten Netz hierher gehört
    internal bool Seen;
    internal int Nr; // Platz im Netz, nur für die Wasserwege
}

/// <summary>Anschluss eines Gebäudes auf einem seiner Randfelder.</summary>
/// <param name="accepts">Stoffe, die hindurchdürfen</param>
public sealed class Port(int x, int y, Dir side, bool gives, int accepts) : PipeNode(x, y, 1, 1 << (int)side, PipeRules.Room)
{
    public readonly Dir Side = side;
    public readonly bool Gives = gives;
    public readonly int Accepts = accepts;
    /// <summary>Im Inneren geht es dort weiter: Grundwasserpumpen lassen sich hintereinander stellen.</summary>
    public Port? Twin { get; internal set; }
    /// <summary>Verbindet zwei Anschlüsse im Inneren.</summary>
    internal static Port[] Join(Port[] two) { (two[0].Twin, two[1].Twin) = (two[1], two[0]); return two; }
    /// <summary>Hier hängt noch etwas anderes daran, bei zwei verbundenen Anschlüssen an einem davon.</summary>
    public bool Used => Net.Nodes.Count > (Twin == null ? 1 : 2);
}

/// <summary>Anschluss, wie er an einem nach Osten gedrehten Gebäude sitzt, x und y ab der linken oberen Ecke.</summary>
public readonly record struct PortSpec(int X, int Y, Dir Side, bool Gives, int Accepts)
{
    internal static Port[] Build(PortSpec[] specs, int x, int y, int size, Dir dir) => Array.ConvertAll(specs, s =>
    {
        var (px, py, side) = (s.X, s.Y, s.Side);
        for (int i = 0; i < (int)dir; i++) (px, py, side) = (size - 1 - py, px, side.Next());
        return new Port(x + px, y + py, side, s.Gives, s.Accepts);
    });
}

/// <summary>Hat Anschlüsse für Rohre.</summary>
public interface IPiped { Port[] Ports { get; } }

/// <summary>Alles, was über Rohre zusammenhängt. Darin steht genau ein Stoff, überall gleich hoch.</summary>
public sealed class PipeNet
{
    internal readonly List<PipeNode> Nodes = new();
    public Fluid Fluid { get; internal set; }
    public long Grams { get; internal set; }
    public long Room { get; internal set; }
    public int Tanks { get; internal set; }
    /// <summary>Was die Anschlüsse zulassen.</summary>
    internal int Mask = PipeRules.AnyFluid;
    /// <summary>Dazu zählt, was in den Tanks steht. Ein Rest nur in Rohren wird beim Verbinden einfach ausgespült.</summary>
    public int Accepts => Tanks > 0 && Grams > 0 ? Mask & PipeRules.Bit(Fluid) : Mask;
    public double Level => (double)Grams / Room;
    public long Free => Room - Grams;
    /// <summary>Wer daraus verbrennt, und wer daraus etwas anderes macht.</summary>
    internal readonly List<Burner> Burners = new();
    internal readonly List<Refiner> Refiners = new();
    /// <summary>Für die Dauerrechnung in PlanOil, in Gramm je hundert Ticks.</summary>
    internal long Want, Comes, Makes, Column;

    /// <summary>Gibt zurück, wie viel hineinpasste.</summary>
    internal long Put(Fluid f, long grams)
    {
        grams = Math.Min(grams, Free);
        if (grams > 0) { Fluid = f; Grams += grams; }
        return grams;
    }
    internal void Take(long grams) { Grams -= grams; if (Grams == 0) Fluid = PipeRules.Only(Mask); }
}

/// <summary>In Dir stehen die Seiten, an denen es sich verbinden will, ein Bit je Richtung. Verbunden ist es erst, wenn der Nachbar es auch will.</summary>
public sealed class Pipe : Entity
{
    public Pipe(int x, int y, Dir links) : base(EntityKind.Pipe, x, y, links) => Split();
    public int Links => (int)Dir;
    public bool IsBridge => Links == PipeRules.Bridge;
    /// <summary>Bei einer Brücke die untere Lage von Ost nach West.</summary>
    public PipeNode Main { get; private set; } = null!;
    public PipeNode? Over { get; private set; }
    /// <summary>Wo es wirklich weitergeht, auch in Anschlüsse und Tanks. Danach richtet sich das Bild.</summary>
    public int Joined { get; internal set; }
    public PipeNode On(Dir side) => Over != null && side is Dir.South or Dir.North ? Over ?? Main : Main;

    void Split()
    {
        Main = new PipeNode(X, Y, 1, IsBridge ? 5 : 15, PipeRules.Room);
        Over = IsBridge ? new PipeNode(X, Y, 1, 10, PipeRules.Room) : null;
    }
    internal void Set(int links)
    {
        bool was = IsBridge;
        Dir = (Dir)links;
        if (was != IsBridge) Split();
    }
    /// <summary>Dieselben Seiten nach so vielen Vierteldrehungen im Uhrzeigersinn.</summary>
    internal static int Turn(int links, int times) => links & 16 | (links << times | (links & 15) >> 4 - times) & 15;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Runder Tank mit schwimmendem Dach. Rundherum Anschlüsse, er macht die Leitung nur größer.</summary>
public sealed class OilTank : Entity
{
    public OilTank(int x, int y) : base(EntityKind.Tank, x, y, Dir.East) => Node = new PipeNode(x, y, World.SizeOf(EntityKind.Tank), 15, PipeRules.TankRoom);
    public readonly PipeNode Node;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

public sealed partial class World
{
    readonly List<Pipe> _pipes = new();
    readonly List<OilTank> _tanks = new();
    readonly List<PipeNet> _pipeNets = new();
    public IReadOnlyList<Pipe> Pipes => _pipes;
    public IReadOnlyList<OilTank> Tanks => _tanks;
    public IReadOnlyList<PipeNet> PipeNets => _pipeNets;
    /// <summary>Beim Laden wird erst zum Schluss gerechnet.</summary>
    bool _pipesHeld;
    /// <summary>Gramm, die mit abgerissenen Rohren und Tanks oder beim Ausspülen verloren gingen. Nur für Prüfungen.</summary>
    internal long Spilled;

    /// <summary>Hat es etwas mit Rohren zu tun?</summary>
    public static bool IsPiped(EntityKind k) => k is EntityKind.Pipe or EntityKind.Tank || OilRules.PortsOf(k).Length > 0;

    /// <summary>Alle Stücke der Reihe nach. Nach dem Laden stehen sie in derselben Reihenfolge, deshalb bekommen die Netze dieselben Nummern.</summary>
    IEnumerable<PipeNode> PipeNodes()
    {
        foreach (var p in _pipes) { yield return p.Main; if (p.Over != null) yield return p.Over; }
        foreach (var t in _tanks) yield return t.Node;
        foreach (var m in Piped()) foreach (var p in m.Ports) yield return p;
    }
    IEnumerable<IPiped> Piped() => _pumps.Concat<IPiped>(_burners).Concat(_refiners).Concat(_injectors).Concat(_waterPumps).Concat(_boosters).Concat(_plants);

    /// <summary>Was auf dieser Seite an ein Stück anschließt.</summary>
    /// <param name="x">Feld des Stücks an dieser Seite</param>
    /// <param name="links">Seiten, an denen sich das eigene Rohr verbinden will. Anschlüsse und Tanks greifen immer</param>
    PipeNode? Across(int x, int y, Dir side, int links = PipeRules.Any, bool pipe = false)
    {
        int nx = x + side.Dx(), ny = y + side.Dy(); var back = side.Opposite();
        if (PipeAt(nx, ny) is { } p) return pipe && ((links & 1 << (int)side) == 0 || (p.Links & 1 << (int)back) == 0) ? null : p.On(back);
        switch (At(nx, ny))
        {
            case OilTank t: return t.Node;
            case IPiped m: foreach (var port in m.Ports) if (port.X == nx && port.Y == ny && port.Side == back) return port; break;
        }
        return null;
    }

    /// <summary>Alle Nachbarn eines Stücks, auch eines, das noch gar nicht steht.</summary>
    IEnumerable<PipeNode> Beside(PipeNode n, int links, bool pipe)
    {
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            if ((n.Sides & 1 << (int)d) == 0) continue;
            for (int i = 0; i < n.Size; i++)
            {
                int x = d is Dir.East or Dir.West ? n.X + (d == Dir.East ? n.Size - 1 : 0) : n.X + i;
                int y = d is Dir.East or Dir.West ? n.Y + i : n.Y + (d == Dir.South ? n.Size - 1 : 0);
                if (Across(x, y, d, links, pipe) is { } other) yield return other;
            }
        }
    }
    IEnumerable<PipeNode> Beside(PipeNode n) => n is Port { Twin: { } twin } ? Beside(n, PipeRules.Any, false).Append(twin) : PipeAt(n.X, n.Y) is { } p ? Beside(n, p.Links, true) : Beside(n, PipeRules.Any, false);

    /// <summary>
    /// Sofort nach jedem Umbau: Was gehört zusammen? Jedes Stück behält seinen Anteil, zwei Reste fließen zusammen, und was mit den neuen Anschlüssen
    /// nicht zusammenpasst, wird ausgespült. Was in einem Tank steht, bleibt. Dass sich zwei volle Tanks mischen, verhindert schon Clash.
    /// </summary>
    void RebuildPipes()
    {
        if (_pipesHeld) return;
        _pipeBuilds++; long before = 0, after = 0;
        foreach (var net in _pipeNets)
        {
            long upTo = 0, room = 0; before += net.Grams;
            foreach (var n in net.Nodes) { room += n.Room; long here = (long)((Int128)net.Grams * room / net.Room); (n.Held, n.Share) = (net.Fluid, here - upTo); upTo = here; }
        }
        var all = PipeNodes().ToList();
        foreach (var n in all) n.Seen = false;
        _pipeNets.Clear();
        Span<long> sums = stackalloc long[(int)Fluid.Pure + 1], kept = stackalloc long[(int)Fluid.Pure + 1];
        foreach (var start in all)
        {
            if (start.Seen) continue;
            var net = new PipeNet(); start.Seen = true; net.Nodes.Add(start);
            sums.Clear(); kept.Clear();
            for (int i = 0; i < net.Nodes.Count; i++)
            {
                var n = net.Nodes[i];
                foreach (var o in Beside(n)) if (!o.Seen) { o.Seen = true; net.Nodes.Add(o); }
                n.Net = net; net.Room += n.Room; net.Mask &= Takes(n); if (n.Room == PipeRules.TankRoom) net.Tanks++;
                sums[(int)n.Held] += n.Share; if (n.Room == PipeRules.TankRoom) kept[(int)n.Held] += n.Share;
                (n.Held, n.Share) = (Fluid.None, 0);
            }
            for (int f = 1; f < sums.Length; f++)
                if ((net.Mask & PipeRules.Bit((Fluid)f)) != 0 && (kept[f], sums[f]).CompareTo((kept[(int)net.Fluid], net.Grams)) > 0) (net.Fluid, net.Grams) = ((Fluid)f, sums[f]);
            if (net.Grams == 0) net.Fluid = PipeRules.Only(net.Mask);
            _pipeNets.Add(net);
        }
        SameWater();
        foreach (var net in _pipeNets) after += net.Grams;
        Spilled += before - after;
        foreach (var p in _pipes)
        {
            p.Joined = 0;
            for (var d = Dir.East; d <= Dir.North; d++) if (Across(p.X, p.Y, d, p.Links, true) != null) p.Joined |= 1 << (int)d;
        }
        foreach (var b in _burners) b.Ports[0].Net.Burners.Add(b);
        foreach (var r in _refiners) r.Ports[0].Net.Refiners.Add(r);
        foreach (var net in _pipeNets) TrimOffers(net);
        _dirty = _waterDirty = true;
    }

    /// <summary>Eine Druckstation reicht weiter, was hineingeht: Vor und hinter ihr darf nur dasselbe Wasser stehen.</summary>
    void SameWater()
    {
        for (bool again = true; again;)
        {
            again = false;
            foreach (var b in _boosters)
            {
                if (b.Cleans || (b.In.Net.Mask & b.Out.Net.Mask) is not (> 0 and var both)) continue;
                foreach (var net in new[] { b.In.Net, b.Out.Net })
                {
                    if (net.Mask == both) continue;
                    net.Mask = both; again = true;
                    if (net.Grams == 0 || (both & PipeRules.Bit(net.Fluid)) == 0) (net.Fluid, net.Grams) = (PipeRules.Only(both), 0);
                }
            }
        }
    }

    // ---- Was darf zusammen? ----

    /// <summary>Stoffe, die durch dieses Stück dürfen.</summary>
    static int Takes(PipeNode n) => n is Port p ? p.Accepts : n.Room == PipeRules.TankRoom ? PipeRules.TankFluids : PipeRules.AnyFluid;

    /// <summary>Welche zwei Stoffe kämen zusammen, wenn man das hier hinstellt? Null, wenn alles passt.</summary>
    /// <param name="dir">bei Rohren die Seiten</param>
    public (Fluid A, Fluid B)? Clash(EntityKind k, int x, int y, Dir dir)
    {
        if (k == EntityKind.Pipe) { var p = new Pipe(x, y, dir); return Clash(p.Over == null ? [(p.Main, p.Links)] : [(p.Main, p.Links), (p.Over, p.Links)]); }
        if (k == EntityKind.Tank) return Clash([(new OilTank(x, y).Node, -1)]);
        if (PlantSpec.Is(k) && !Wet) return null;
        var specs = OilRules.PortsOf(k);
        return specs.Length == 0 ? null : Clash(Array.ConvertAll(PortSpec.Build(specs, x, y, SizeOf(k), dir), p => ((PipeNode)p, -1)), k is EntityKind.WellPump or EntityKind.Booster || PlantSpec.Is(k) ? 2 : 0);
    }

    /// <param name="nodes">neue Stücke mit den Seiten ihres Rohrs, -1 = Anschluss oder Tank</param>
    /// <param name="joined">so viele davon, von vorn gezählt, hängen auch untereinander zusammen oder reichen wie eine Druckstation denselben Stoff weiter</param>
    (Fluid, Fluid)? Clash((PipeNode Node, int Links)[] nodes, int joined = 0)
    {
        var groups = new List<(int Set, List<PipeNet> Nets, bool Joined)>();
        for (int k = 0; k < nodes.Length; k++)
        {
            var (node, links) = nodes[k]; bool with = k < joined;
            int set = Takes(node); var nets = new List<PipeNet>();
            foreach (var o in Beside(node, Math.Max(links, 0), links >= 0))
            {
                if (nets.Contains(o.Net)) continue;
                nets.Add(o.Net);
                if ((set & o.Net.Accepts) == 0) return (PipeRules.First(set), PipeRules.First(o.Net.Accepts));
                set &= o.Net.Accepts;
            }
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                if (!(with && groups[i].Joined) && !groups[i].Nets.Exists(nets.Contains)) continue;
                if ((set & groups[i].Set) == 0) return (PipeRules.First(set), PipeRules.First(groups[i].Set));
                set &= groups[i].Set; nets.AddRange(groups[i].Nets); with |= groups[i].Joined; groups.RemoveAt(i);
            }
            groups.Add((set, nets, with));
        }
        return null;
    }

    // ---- Ziehen ----

    /// <summary>Seiten des Rohrs hier, gebaut oder geplant. -1, wenn keins da ist.</summary>
    int PipeLinks(int x, int y) => OrderOn(EntityKind.Pipe, x, y) is { Type: OrderType.Build } o ? (int)o.Dir : PipeAt(x, y) is { } p && OrderOn(EntityKind.Pipe, x, y) == null ? p.Links : -1;

    /// <summary>Seiten, auf denen hier wirklich etwas weitergeht oder nach dem Bauen weiterginge.</summary>
    public int PipeJoins(int x, int y)
    {
        int links = PipeLinks(x, y), sum = 0;
        if (links < 0) return 0;
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            int nx = x + d.Dx(), ny = y + d.Dy(), bit = 1 << (int)d, there = PipeLinks(nx, ny);
            if (there >= 0 ? (links & bit) != 0 && (there & 1 << (int)d.Opposite()) != 0 : PipeAt(nx, ny) == null && (OrderOn(EntityKind.Tank, nx, ny) == null ? Across(x, y, d) : new PipeWalk(this).Across(x, y, d)) != null) sum |= bit;
        }
        return sum;
    }

    /// <summary>Liegt hier ein Rohr genau quer, sodass man in dieser Richtung darüber hinwegkommt?</summary>
    public bool CanCross(int x, int y, Dir dir) => PipeLinks(x, y) is >= 0 and var links && (links == PipeRules.Bridge || (PipeJoins(x, y) & (dir is Dir.East or Dir.West ? 5 : 10)) == 0);

    /// <summary>Was entstünde beim Ziehen auf dieses Feld?</summary>
    /// <returns>Seiten hier und beim Nachbarn, aus dem gezogen wird (-1 = keiner), oder was sich mischen würde</returns>
    (int Here, int Before, (Fluid A, Fluid B)? Clash) DrawPipe(int x, int y, Dir dir, int how)
    {
        int old = PipeLinks(x, y), px = x - dir.Dx(), py = y - dir.Dy(), from = how == PipeRules.Single ? -1 : PipeLinks(px, py);
        if (from < 0)
        {
            if (old >= 0) return (old, -1, null);
            int open = 0; // wer hierher zeigt, war hier schon einmal verbunden
            for (var d = Dir.East; d <= Dir.North; d++) if (PipeLinks(x + d.Dx(), y + d.Dy()) is >= 0 and var there && (there & 1 << (int)d.Opposite()) != 0) open |= 1 << (int)d;
            if (open == PipeRules.Any || PlanClash(EntityKind.Pipe, x, y, (Dir)open) != null) open = 0;
            return (open, -1, PlanClash(EntityKind.Pipe, x, y, (Dir)open));
        }
        int here = how == PipeRules.Crossed && CanCross(x, y, dir) ? PipeRules.Bridge : Math.Max(old, 0) | 1 << (int)dir.Opposite(), before = from | 1 << (int)dir;
        if (here == old && before == from) return (here, before, null);
        Pipe a = new(x, y, (Dir)here), b = new(px, py, (Dir)before);
        bool lies = PipeAt(x, y) != null && OrderOn(EntityKind.Pipe, x, y) == null, near = PipeAt(px, py) != null && OrderOn(EntityKind.Pipe, px, py) == null, work = PipesInWork;
        (Fluid, Fluid)? clash = null;
        if (!work || lies || old < 0 && InReach(x, y, 1)) // das geschieht sofort, neben allem, was jetzt dasteht
        {
            // Eine neue Brücke öffnet auch die Lage quer dazu nach beiden Seiten
            var nodes = new List<(PipeNode, int)> { (a.On(dir), here) }; if (near || !work) nodes.Add((b.On(dir), before)); int joined = nodes.Count; if (a.Over != null) nodes.Add((a.On(dir.Next()), here));
            clash = Clash([.. nodes], joined);
            if (clash != null && lies && a.Over != null) clash = Both(new PipeWalk(this, null, false, false)); // wird aus dem Rohr dort erst eine Brücke, sieht Clash daneben noch das alte
        }
        return (here, before, clash ?? (work ? Both(new PipeWalk(this)) : null));

        (Fluid, Fluid)? Both(PipeWalk walk) { walk.Hold(a); walk.Hold(b); return walk.Clash(a.On(dir)) ?? (a.Over == null ? null : walk.Clash(a.On(dir.Next()))); }
    }

    /// <summary>Was sich mischen würde, wenn man ein Rohr auf dieses Feld zieht. Null, wenn es geht.</summary>
    public (Fluid A, Fluid B)? PipeClash(int x, int y, Dir dir, int how) => DrawPipe(x, y, dir, how).Clash;
    /// <summary>Seiten, die ein Rohr hier bekäme, für die Vorschau.</summary>
    public int PipeShape(int x, int y, Dir dir, int how) => DrawPipe(x, y, dir, how).Here;

    /// <summary>Ginge es von hier auf dieser Seite weiter, in ein Rohr, das es auch will, in einen Anschluss oder einen Tank?</summary>
    public bool PipeMeets(int x, int y, Dir side, int links) => Across(x, y, side, links, true) != null;
    /// <summary>Hängt an diesem Randfeld eines Tanks etwas? Dem ist es gleich, wohin das Rohr davor will.</summary>
    public bool TankMeets(int x, int y, Dir side) => Across(x, y, side) != null;

    /// <summary>
    /// Läuft hier ein Rohr quer durch? Dann ist beim Ziehen noch offen, ob man hinüber oder hinein will. An einem Ende will man hinein, außer dort
    /// ist ein anderer Stoff darin.
    /// </summary>
    public bool LiesAcross(int x, int y, Dir dir)
    {
        if (!CanCross(x, y, dir)) return false;
        int through = dir is Dir.East or Dir.West ? 10 : 5;
        return PipeLinks(x, y) == PipeRules.Bridge || (PipeJoins(x, y) & through) == through || PipeJoins(x, y) != 0 && PipeClash(x, y, dir, PipeRules.Drawn) != null;
    }

    bool TryPlanPipe(int x, int y, Dir dir, int how)
    {
        if (how is < PipeRules.Single or > PipeRules.Crossed || !CanPlan(EntityKind.Pipe, x, y)) return false;
        var (here, before, clash) = DrawPipe(x, y, dir, how);
        if (clash != null) return false;
        if (before >= 0) SetPipe(x - dir.Dx(), y - dir.Dy(), before);
        if (PipeLinks(x, y) >= 0) { SetPipe(x, y, here); return true; }
        if (InReach(x, y, 1) && Spoils(EntityKind.Pipe, x, y, (Dir)here) == Fluid.None) return TryPlace(EntityKind.Pipe, x, y, (Dir)here);
        Money -= CostOf(EntityKind.Pipe);
        _planned[(int)EntityKind.Pipe]++;
        AddOrder(new Order(OrderType.Build, EntityKind.Pipe, x, y, (Dir)here));
        return true;
    }

    /// <summary>Verbinden kostet nichts und geht überall in Sicht sofort.</summary>
    void SetPipe(int x, int y, int links)
    {
        if (links == PipeLinks(x, y)) return;
        if (OrderOn(EntityKind.Pipe, x, y) is { } o) { o.Dir = (Dir)links; OrderVersion++; return; }
        PipeAt(x, y)!.Set(links);
        RebuildPipes();
    }
}
