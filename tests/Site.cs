using Fabrik.Sim;

/// <summary>Baut für die Tests echte Fabriken auf echte Karten: Minen beiderseits eines Bandes, Masten, Kraftwerk am Ende, Kabel bis zur Stadt.</summary>
sealed class Site
{
    public readonly World World;
    readonly MapData _map;

    public Site(int seed, Biome biome, Difficulty difficulty = Difficulty.Normal)
    {
        _map = MapGenerator.Generate(seed, biome, MapSettings.Region(seed, difficulty));
        World = new World(_map);
        World.Bar[5] = EntityKind.WellPump; // wie in jeder neuen Region
    }

    /// <summary>Auf einer bestehenden Welt, etwa aus einem Spielstand. Kann Windräder und Batterien aufstellen, aber keine Kohlefelder suchen.</summary>
    public Site(World world) { World = world; _map = null!; }
    /// <summary>Welt, die es schon gibt, mit ihrer Karte.</summary>
    public Site(World world, MapData map) { World = world; _map = map; }

    const int FirstCoal = 12;

    /// <param name="Dust">hinter jeder Mine eine Mühle, auf dem Band läuft Kohlenstaub</param>
    /// <param name="Gap">so viele Felder läuft das Band hinter der letzten Mine noch bis zum Kraftwerk</param>
    public sealed record Line(EntityKind Plant, int X, int Y, bool East, int Mines, int CoalCells, bool Dust = false, int Gap = 0)
    {
        public int Length => Mines / 2 * 5 / 2 + 1 + Gap; // zwei Minenpaare, dann eine Spalte für den Mast
    }

    /// <summary>Alle Teile der Anlage in der Reihenfolge, in der sie gebaut werden.</summary>
    public static IEnumerable<(EntityKind kind, int x, int y, Dir dir)> Parts(Line l)
    {
        int size = World.SizeOf(l.Plant), step = l.East ? 1 : -1;
        var along = l.East ? Dir.East : Dir.West;
        for (int i = 0; i < l.Length; i++) yield return (EntityKind.Belt, l.X + i * step, l.Y, along);
        int end = l.X + l.Length * step;
        yield return (l.Plant, l.East ? end : end - size + 1, l.Y - 1, along);
        for (int pair = 0; pair * 2 < l.Mines; pair++)
        {
            // Die Rutsche einer Mine nach Süden oder Norden liegt an ihrer linken Spalte
            int from = l.X + (pair + pair / 2) * step + pair * step, x = l.East ? from : from - 1;
            int off = l.Dust ? 2 : 0; bool two = pair * 2 + 1 < l.Mines;
            yield return (EntityKind.Miner, x, l.Y - 2 - off, Dir.South);
            if (two) yield return (EntityKind.Miner, x, l.Y + 1 + off, Dir.North);
            if (!l.Dust) continue;
            yield return (EntityKind.Mill, x, l.Y - 2, Dir.South);
            if (two) yield return (EntityKind.Mill, x, l.Y + 1, Dir.North);
        }
        for (int i = 4; i <= l.Length; i += 5) yield return (EntityKind.Pole, l.X + i * step, l.Y - 1, Dir.East);
        if (l.Dust) for (int i = 4; i < l.Length; i += 5) yield return (EntityKind.Pole, l.X + i * step, l.Y + 1, Dir.East); // die Minen unten stehen sonst zu weit weg
        if (l.Length < 5) yield return (EntityKind.Pole, l.X + (l.Length - 1) * step, l.Y - 3, Dir.East);
    }

    /// <summary>Beste Stelle in der Nähe eines Punkts, null wenn nirgends Platz ist.</summary>
    public Line? Find(EntityKind plant, int mines, double nearX, double nearY, double maxDistance, int minCells, bool dust = false)
    {
        Line? best = null; double score = double.MaxValue;
        foreach (var f in _map.Coal.Where(c => Math.Abs(c.X - nearX) + Math.Abs(c.Y - nearY) < maxDistance))
        {
            double far = Math.Abs(f.X - nearX) + Math.Abs(f.Y - nearY);
            if (far >= score) continue;
            int r = f.Radius * 2;
            for (int y = f.Y - r; y <= f.Y + r; y++)
                for (int x = f.X - r; x <= f.X + r; x++)
                    foreach (bool east in new[] { true, false })
                    {
                        if (dust ? !World.HasCoal(x, y - 3) && !World.HasCoal(x, y + 3) : !World.HasCoal(x, y - 1) && !World.HasCoal(x, y + 1)) continue;
                        var l = new Line(plant, x, y, east, mines, 0, dust);
                        int cells = 0; bool fits = true;
                        foreach (var (kind, px, py, _) in Parts(l))
                        {
                            if (!World.Fits(kind, px, py)) { fits = false; break; }
                            if (kind == EntityKind.Miner) cells += World.CoalUnder(px, py);
                        }
                        if (!fits || cells < minCells) continue;
                        double s = far - cells * 0.5;
                        if (s < score) (score, best) = (s, l with { CoalCells = cells });
                    }
        }
        return best;
    }

    /// <summary>Baut die Anlage. Ohne Kabel, das legt Connect.</summary>
    public Plant? Build(Line l)
    {
        foreach (var (kind, x, y, dir) in Parts(l)) if (!World.TryPlace(kind, x, y, dir)) return null;
        World.CoalMined += FirstCoal;
        World.Plants[^1].Coal = FirstCoal; // von Hand geschaufelt, sonst springt die Anlage nie an
        return World.Plants[^1];
    }

    /// <summary>Kürzester Weg für ein Kabel vom Kraftwerk zu einem freien Anschluss der Stadt. Gibt die Zahl der Felder zurück, -1 ohne Weg.</summary>
    public int Connect(Plant p, City city, bool build = true)
    {
        var w = World;
        int side = p.Dir == Dir.East ? p.X + p.Size : p.X - 1;
        var before = new Dictionary<int, int>();
        var queue = new Queue<int>();
        for (int i = 0; i < p.Size; i++) if (Free(side, p.Y + i)) { before[(p.Y + i) * w.Width + side] = -1; queue.Enqueue((p.Y + i) * w.Width + side); }
        // Kein Feld neben einem fremden Kabel oder Kraftwerk, sonst wächst alles zu einer Leitung zusammen
        bool Free(int x, int y) => w.Fits(EntityKind.Cable, x, y) && w.At(x, y) == null
            && !Enumerable.Range(0, 4).Any(d => w.CableAt(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) != null || w.At(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) is Plant q && q != p && q.Dir == ((Dir)d).Opposite());
        while (queue.Count > 0)
        {
            int at = queue.Dequeue(), x = at % w.Width, y = at / w.Width;
            for (var d = Dir.East; d <= Dir.North; d++)
                if (w.At(x + d.Dx(), y + d.Dy()) == city && city.IsSocket(x + d.Dx(), y + d.Dy(), d.Opposite()))
                {
                    int n = 0;
                    for (int k = at; k >= 0; k = before[k]) { n++; if (build) w.TryPlace(EntityKind.Cable, k % w.Width, k / w.Width, Dir.East); }
                    return n;
                }
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int nx = x + d.Dx(), ny = y + d.Dy(), next = ny * w.Width + nx;
                if (w.InBounds(nx, ny) && !before.ContainsKey(next) && Free(nx, ny)) { before[next] = at; queue.Enqueue(next); }
            }
        }
        return -1;
    }

    /// <summary>Kürzester Weg für ein Kabel von irgendeiner bestehenden Leitung zur Stadt, so wie man eine zweite Stadt anhängt. -1 ohne Weg.</summary>
    public int Branch(City city)
    {
        var w = World;
        var before = new Dictionary<int, int>(); var queue = new Queue<int>();
        void Visit(int x, int y, int from) { int k = y * w.Width + x; if (w.InBounds(x, y) && w.Fits(EntityKind.Cable, x, y) && before.TryAdd(k, from)) queue.Enqueue(k); }
        foreach (var c in w.Cables) for (var d = Dir.East; d <= Dir.North; d++) Visit(c.X + d.Dx(), c.Y + d.Dy(), -1);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue(), x = at % w.Width, y = at / w.Width;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int nx = x + d.Dx(), ny = y + d.Dy();
                if (w.At(nx, ny) != city || !city.IsSocket(nx, ny, d.Opposite())) { Visit(nx, ny, at); continue; }
                int n = 0;
                for (int k = at; k >= 0; k = before[k]) { n++; w.TryPlace(EntityKind.Cable, k % w.Width, k / w.Width, Dir.East); }
                return n;
            }
        }
        return -1;
    }

    /// <summary>Stellt ein Windrad oder eine Batterie möglichst nah an diesen Punkt und verbindet es mit dem nächsten Kabel, Windrad oder Speicher. Null ohne Platz oder Weg.</summary>
    public Source? Raise(EntityKind kind, double nearX, double nearY, int reach = 90, int minYield = 0)
    {
        var w = World; int size = World.SizeOf(kind);
        for (int far = 14; far < reach; far += 3)
            for (int k = 0; k < 24; k++)
            {
                int x = (int)(nearX + far * Math.Cos(k * Math.PI / 12)), y = (int)(nearY + far * Math.Sin(k * Math.PI / 12));
                if (!w.InBounds(x, y) || !w.InBounds(x + size, y + size) || !w.Fits(kind, x, y) || kind != EntityKind.Battery && w.YieldAt(kind, x, y) < minYield) continue;
                w.GivePieces(kind, 1);
                if (!w.TryPlace(kind, x, y, Dir.East)) return null;
                var h = (Source)w.At(x, y)!;
                if (Attach(h) >= 0) return h;
                w.Remove(x, y); w.GivePieces(kind, -1);
            }
        return null;
    }

    internal int Attach(Source h)
    {
        var w = World; var before = new Dictionary<int, int>(); var queue = new Queue<int>();
        void Visit(int x, int y, int from) { int k = y * w.Width + x; if (w.InBounds(x, y) && w.At(x, y) == null && w.Fits(EntityKind.Cable, x, y) && before.TryAdd(k, from)) queue.Enqueue(k); }
        for (int i = 0; i < h.Size; i++) { Visit(h.X + h.Size, h.Y + i, -1); Visit(h.X - 1, h.Y + i, -1); Visit(h.X + i, h.Y + h.Size, -1); Visit(h.X + i, h.Y - 1, -1); }
        while (queue.Count > 0 && before.Count < 6000)
        {
            int at = queue.Dequeue(), x = at % w.Width, y = at / w.Width;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int nx = x + d.Dx(), ny = y + d.Dy();
                if (w.CableAt(nx, ny) == null && !(w.At(nx, ny) is Source { IsHub: true } q && q != h)) { Visit(nx, ny, at); continue; }
                int n = 0;
                for (int k = at; k >= 0; k = before[k]) { n++; w.TryPlace(EntityKind.Cable, k % w.Width, k / w.Width, Dir.East); }
                return n;
            }
        }
        return -1;
    }

    public static double Middle(City c, bool x) => x ? c.X + c.Layout.Width / 2.0 : c.Y + c.Layout.Height / 2.0;
}
