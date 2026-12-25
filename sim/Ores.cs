namespace Fabrik.Sim;

// Eisen, Kupfer, Lithium, Quarzsand und Öl im Boden. Sie kommen in einem eigenen Schritt auf die fertige Karte, mit eigenem Zufall:
// So bleibt jede Karte sonst Feld für Feld, wie sie war, und auch ältere Spielstände bekommen Erz.

/// <param name="Item">was die Mine daraus holt</param>
/// <param name="Radius">ungefährer Radius der Felder, von und bis</param>
/// <param name="Since">seit dieser Fassung von OreRules</param>
/// <param name="Desert">so viel größer ist der Radius in der Wüste</param>
/// <param name="FromCity">erst bei dieser Stadt</param>
public sealed record OreInfo(ItemType Item, Terrain Ground, int MinRadius, int MaxRadius, int Since = 1, int Desert = 0, int FromCity = 2)
{
    /// <summary>So viel größer wird es bei Städten weiter draußen.</summary>
    internal int Grown(int city) => Item == ItemType.Oil ? Math.Min(3, (city - 1) * 3 / 4) : 0;
}

public static class OreRules
{
    /// <summary>Erhöhen, sobald ältere Spielstände noch etwas dazubekommen sollen. Steht im Spielstand.</summary>
    public const int Version = 3;
    public static readonly OreInfo[] All = [new(ItemType.IronOre, Terrain.Iron, 6, 8), new(ItemType.CopperOre, Terrain.Copper, 4, 6), new(ItemType.Lithium, Terrain.Lithium, 4, 5),
        new(ItemType.Quartz, Terrain.Quartz, 5, 7, Since: 2, Desert: 2),
        new(ItemType.Oil, Terrain.Oil, 5, 5, Since: 3, Desert: 1, FromCity: 3)];
    /// <summary>So weit vom Stadtrand liegt ein Feld mindestens und möglichst höchstens.</summary>
    public const int Near = 24, Far = 75, Farthest = 150;
    /// <summary>Frei zwischen zwei Feldern, auch zur Kohle.</summary>
    public const int Gap = 5;
    public const int MinCells = 45;

    public static ItemType ItemIn(Terrain t) => t switch { Terrain.Coal => ItemType.Coal, Terrain.Iron => ItemType.IronOre, Terrain.Copper => ItemType.CopperOre, Terrain.Lithium => ItemType.Lithium, Terrain.Quartz => ItemType.Quartz, Terrain.Oil => ItemType.Oil, _ => ItemType.None };
}

public sealed partial class World
{
    readonly ItemType[] _ore; // ohne Kohle, die steht in _coal

    /// <summary>Was hier im Boden liegt.</summary>
    public ItemType OreAt(int x, int y) => !InBounds(x, y) ? ItemType.None : _coal[y * Width + x] ? ItemType.Coal : _ore[y * Width + x];
    /// <summary>Kann eine Mine das schon fördern? Kohle immer, alles andere erst, wenn man es braucht.</summary>
    public bool Digs(ItemType t) => t switch { ItemType.Coal => true, ItemType.IronOre => Knows(Tech.Wind), ItemType.CopperOre => Knows(Tech.Wind) || Knows(Tech.Solar), ItemType.Quartz => Knows(Tech.Solar), ItemType.Lithium => Knows(Tech.Batteries), _ => false };

    /// <summary>Was eine Mine an dieser Stelle fördern würde und auf wie vielen Feldern: das, wovon am meisten da ist.</summary>
    public (ItemType Item, int Cells) OreUnder(int x, int y)
    {
        Span<int> found = stackalloc int[PartRules.ItemTypes];
        found.Clear();
        for (int i = 0; i < 4; i++) if (OreAt(x + i % 2, y + i / 2) is not ItemType.None and var t && Digs(t)) found[(int)t]++;
        int best = 0;
        for (int i = 1; i < found.Length; i++) if (found[i] > found[best]) best = i;
        return ((ItemType)best, found[best]);
    }

    /// <summary>Für Prüfungen.</summary>
    internal void PutOre(ItemType t, int x, int y, int size) { for (int i = 0; i < size * size; i++) { int at = (y + i / size) * Width + x + i % size; _coal[at] = false; _ore[at] = t; if (_land != null) _land[at] = OreRules.All.First(o => o.Item == t).Ground; } _oilFields = null; }

    /// <summary>
    /// Je Stadt ab der zweiten ein Feld von jedem Erz, nah beieinander und möglichst bei Kohle, damit daraus eine Fabrik werden kann.
    /// Nur auf freier Wiese, nie unter etwas Gebautem. Was später dazukam, wird in einem eigenen Durchgang mit eigenem Zufall gelegt,
    /// so bleibt alles Ältere Feld für Feld, wo es war, auch auf neuen Karten.
    /// </summary>
    /// <param name="have">bis zu dieser Fassung liegt schon alles</param>
    void PlaceOres(int have)
    {
        for (int since = have + 1; since <= OreRules.Version; since++) PlaceOresOf(Math.Max(since, 1));
    }

    void PlaceOresOf(int since)
    {
        if (_land == null) return;
        int n = Width * Height;
        var free = new bool[n];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                free[y * Width + x] = _land[y * Width + x] == Terrain.Meadow && Top(x, y) == null && OrderAt(x, y) == null && !_sites.Any(s => s.Contains(x, y))
                    && !(x >= StartX - 1 && x < StartX + 4 && y >= StartY - 1 && y < StartY + 4);
        // Summen von oben links, damit die freien Felder in jedem Rechteck sofort feststehen
        var sums = new int[(Width + 1) * (Height + 1)];
        for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++)
            sums[(y + 1) * (Width + 1) + x + 1] = sums[y * (Width + 1) + x + 1] + sums[(y + 1) * (Width + 1) + x] - sums[y * (Width + 1) + x] + (free[y * Width + x] ? 1 : 0);
        double FreeShare(int x, int y, int r)
        {
            int x0 = x - r, y0 = y - r, x1 = x + r + 1, y1 = y + r + 1;
            if (x0 < 3 || y0 < 3 || x1 > Width - 3 || y1 > Height - 3) return 0;
            return (double)(sums[y1 * (Width + 1) + x1] - sums[y0 * (Width + 1) + x1] - sums[y1 * (Width + 1) + x0] + sums[y0 * (Width + 1) + x0]) / ((x1 - x0) * (y1 - y0));
        }
        var toCoal = StepsFrom(Enumerable.Range(0, n).Where(i => _coal[i]), i => true);
        // Was später dazukam, wird mit Kupfer zusammen verarbeitet und sucht dessen Nähe
        var toNext = since == 1 ? toCoal : StepsFrom(Enumerable.Range(0, n).Where(i => _ore[i] == ItemType.CopperOre), i => true);
        var toOre = since == 1 ? toCoal : StepsFrom(Enumerable.Range(0, n).Where(i => _coal[i] || _ore[i] != ItemType.None), i => true);
        var placed = new List<(int X, int Y, int R)>();

        for (int c = 1; c < _cities.Count; c++)
        {
            var city = _cities[c];
            var rng = new Rng(Rng.Mix(Rng.Mix((uint)Seed ^ 0x4F52450000000000UL) + (ulong)c + 1000UL * (ulong)(since - 1)));
            var edge = new Noise(rng.Next());
            // So weit muss ein Band oder Kabel wirklich laufen, Seen und Felsen zählen mit
            var toCity = StepsFrom(from s in city.Layout.Sockets let x = city.X + s.X + s.Dir.Dx() let y = city.Y + s.Y + s.Dir.Dy() where InBounds(x, y) select y * Width + x, i => MapData.Connectable(_land[i]) && _grid[i] is not Fabrik.Sim.City);
            (int X, int Y)? home = null; // das Eisen dieser Stadt, alles andere sucht seine Nähe
            foreach (var ore in OreRules.All)
            {
                if (ore.Since != since || c + 1 < ore.FromCity) continue;
                int r = rng.Int(ore.MinRadius, ore.MaxRadius) + (BiomeId == Biomes.Desert.Id ? ore.Desert : 0) + ore.Grown(c);
                (double Cost, int X, int Y) best = (double.MaxValue, 0, 0);
                void Try(int x, int y, double share)
                {
                    if (x < r + 4 || y < r + 4 || x >= Width - r - 4 || y >= Height - r - 4) return;
                    int at = y * Width + x, far = toCity[at];
                    if (far == int.MaxValue || toOre[at] < r + OreRules.Gap || FreeShare(x, y, r) < share) return;
                    foreach (var k in _cities) if (DistanceTo(k, x, y) < OreRules.Near + r) return;
                    foreach (var p in placed) if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < (p.R + r + OreRules.Gap) * (p.R + r + OreRules.Gap)) return;
                    double cost = Math.Max(0, far - OreRules.Far) * 2 + (ore.Item == ItemType.Oil ? 0 : home is var (hx, hy) ? Math.Abs(hx - x) + Math.Abs(hy - y) : toNext[at]) + (1 - FreeShare(x, y, r)) * 40;
                    if (cost < best.Cost) best = (cost, x, y);
                }
                foreach (var (share, reach) in new[] { (0.9, OreRules.Far), (0.75, OreRules.Far), (0.6, OreRules.Farthest), (0.35, OreRules.Farthest) })
                {
                    for (int tries = 0; tries < 400; tries++) Try(rng.Int(city.X - reach, city.X + city.Layout.Width + reach), rng.Int(city.Y - reach, city.Y + city.Layout.Height + reach), share);
                    if (best.Cost < double.MaxValue) break;
                }
                if (best.Cost == double.MaxValue) // sehr enge Karte: alles absuchen
                    for (int y = 0; y < Height; y += 3) for (int x = 0; x < Width; x += 3) Try(x, y, 0.2);
                if (best.Cost == double.MaxValue) continue;
                placed.Add((best.X, best.Y, r));
                home ??= (best.X, best.Y);
                Spread(ore, best.X, best.Y, r, edge);
            }
        }
        _oilFields = null;

        // Unregelmäßiger runder Fleck, die nächsten Felder zuerst. Ist drumherum wenig frei, wächst er weiter nach außen
        void Spread(OreInfo ore, int x, int y, int r, Noise edge)
        {
            var around = new List<(double D, int At)>();
            for (int cy = Math.Max(0, y - 2 * r); cy <= Math.Min(Height - 1, y + 2 * r); cy++)
                for (int cx = Math.Max(0, x - 2 * r); cx <= Math.Min(Width - 1, x + 2 * r); cx++)
                    if (free[cy * Width + cx]) around.Add((Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y)) / r + (edge.Fbm(cx, cy, r * 0.9 + 2, 3) - 0.5) * 1.1, cy * Width + cx));
            around.Sort();
            int count = 0;
            foreach (var (d, at) in around)
            {
                if (d >= 1 && count >= OreRules.MinCells) break;
                _land[at] = ore.Ground; _ore[at] = ore.Item; free[at] = false; count++;
            }
        }
    }

    static double DistanceTo(City c, int x, int y)
    {
        double dx = Math.Max(Math.Max(c.X - x, x - c.X - c.Layout.Width + 1), 0), dy = Math.Max(Math.Max(c.Y - y, y - c.Y - c.Layout.Height + 1), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Schritte von jedem Feld zum nächsten Startfeld, waagerecht und senkrecht. int.MaxValue, wo man nicht hinkommt.</summary>
    int[] StepsFrom(IEnumerable<int> start, Func<int, bool> open)
    {
        var steps = new int[Width * Height]; Array.Fill(steps, int.MaxValue);
        var queue = new Queue<int>();
        foreach (int i in start) if (open(i) && steps[i] != 0) { steps[i] = 0; queue.Enqueue(i); }
        while (queue.TryDequeue(out int i))
        {
            int x = i % Width, y = i / Width, next = steps[i] + 1;
            void Visit(int at) { if (steps[at] == int.MaxValue && open(at)) { steps[at] = next; queue.Enqueue(at); } }
            if (x > 0) Visit(i - 1); if (x < Width - 1) Visit(i + 1); if (y > 0) Visit(i - Width); if (y < Height - 1) Visit(i + Width);
        }
        return steps;
    }
}
