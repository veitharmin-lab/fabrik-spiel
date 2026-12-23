namespace Fabrik.Sim;

/// <summary>Prüft einen Grundriss auf der Karte. Schaut nur auf das Ergebnis.</summary>
public static class CityLayoutCheck
{
    public static List<string> Problems(MapData map, int city, CityLayout l, IReadOnlyList<CityLayout> others)
    {
        var bad = new List<string>();
        void Need(bool ok, string text) { if (!ok) bad.Add(text); }
        int n = map.Width * map.Height;
        bool Taken(int x, int y) => l.Occupies(x, y) || others.Any(o => o.Occupies(x, y));

        // Untergrund und Überschneidungen
        var covered = new HashSet<(int, int)>();
        bool ground = true, apart = true, overlap = false;
        foreach (var b in l.Lots) for (int y = b.Y; y < b.Y + b.H; y++) for (int x = b.X; x < b.X + b.W; x++) overlap |= !covered.Add((x, y)) || l.Ground[y * l.Width + x] != CityGround.None;
        foreach (var s in l.Sockets) overlap |= !covered.Add((s.X, s.Y)) || l.Ground[s.Y * l.Width + s.X] != CityGround.None;
        for (int y = l.Y; y < l.Y + l.Height; y++) for (int x = l.X; x < l.X + l.Width; x++)
        {
            if (!l.Occupies(x, y)) continue;
            ground &= map.InBounds(x, y) && (map[x, y] == Terrain.Meadow || map[x, y] == Terrain.Road && !l.Blocks(x, y));
            apart &= !others.Any(o => o.Occupies(x, y)) && !(x >= map.Start.X && x < map.Start.X + 3 && y >= map.Start.Y && y < map.Start.Y + 3);
        }
        Need(ground, "Stadt steht auf Wasser, Fels, Wald oder Kohle"); Need(apart, "Stadt überdeckt Startplatz oder Nachbarstadt"); Need(!overlap, "Gebäude überschneiden sich");
        bool streets = l.Lots.All(b => Around(b).Any(p => l.GroundAt(l.X + p.X, l.Y + p.Y) is CityGround.Street or CityGround.Yard or CityGround.Garden));
        Need(streets, "Haus ohne Straße");

        // Kabel: Von jedem Anschluss kommt man zu jedem Kohlefeld und zu den anderen Städten
        var fronts = l.Sockets.Select(s => (X: l.X + s.X + (s.Dir == Dir.East ? 1 : s.Dir == Dir.West ? -1 : 0), Y: l.Y + s.Y + (s.Dir == Dir.South ? 1 : s.Dir == Dir.North ? -1 : 0))).ToList();
        Need(fronts.Count >= 12, "zu wenige Anschlüsse");
        if (fronts.Count == 0) return bad;
        var wire = Flood(map, fronts[0], (x, y) => MapData.Connectable(map[x, y]) && !Taken(x, y));
        Need(fronts.All(f => map.InBounds(f.X, f.Y) && wire[f.Y * map.Width + f.X] >= 0), "Anschluss zugebaut");
        Need(map.Coal.All(f => Near(map, f).Any(i => wire[i] >= 0)), "Kohlefeld nicht mehr anschließbar");
        Need(map.Cities.Where((_, i) => i != city).All(c => c.Sockets().Any(p => wire[p.Y * map.Width + p.X] >= 0) || others.Any(o => c.Contains(o.X + o.Width / 2, o.Y + o.Height / 2))), "andere Stadt nicht mehr anschließbar");

        // Zu Fuß: Niemand wird eingesperrt, alle Straßen sind erreichbar
        var walk = Flood(map, (map.Start.X + 1, map.Start.Y + 1), (x, y) => MapData.Walkable(map[x, y]) && !l.Blocks(x, y) && !others.Any(o => o.Blocks(x, y)));
        int land = 0, reached = 0; bool allStreets = true;
        for (int i = 0; i < n; i++)
        {
            int x = i % map.Width, y = i / map.Width;
            if (l.GroundAt(x, y) == CityGround.Street) allStreets &= walk[i] >= 0;
            if (!MapData.Walkable(map.Cells[i]) || l.Blocks(x, y)) continue;
            land++; if (walk[i] >= 0) reached++;
        }
        Need(allStreets, "Straße nicht erreichbar"); Need(reached >= land * 0.98, "Stadt versperrt den Weg");
        if (city == 0)
        {
            var near = Flood(map, fronts, (x, y) => MapData.Connectable(map[x, y]) && !Taken(x, y));
            Need(Near(map, map.Coal.First(c => c.Size == CoalSize.Start)).Where(i => near[i] >= 0).Select(i => near[i]).DefaultIfEmpty(999).Min() <= new MapSettings().MaxStartCable, "erstes Kabel zu teuer");
        }
        return bad;
    }

    static IEnumerable<(int X, int Y)> Around(CityLot b)
    {
        for (int x = b.X; x < b.X + b.W; x++) { yield return (x, b.Y - 1); yield return (x, b.Y + b.H); }
        for (int y = b.Y; y < b.Y + b.H; y++) { yield return (b.X - 1, y); yield return (b.X + b.W, y); }
    }

    static IEnumerable<int> Near(MapData m, CoalField f)
    {
        for (int y = Math.Max(0, f.Y - f.Radius); y <= Math.Min(m.Height - 1, f.Y + f.Radius); y++)
            for (int x = Math.Max(0, f.X - f.Radius); x <= Math.Min(m.Width - 1, f.X + f.Radius); x++)
                if (m[x, y] == Terrain.Coal) yield return y * m.Width + x;
    }

    static int[] Flood(MapData m, (int X, int Y) from, Func<int, int, bool> open) => Flood(m, [from], open);
    static int[] Flood(MapData m, IEnumerable<(int X, int Y)> from, Func<int, int, bool> open)
    {
        var dist = new int[m.Width * m.Height]; Array.Fill(dist, -1);
        var queue = new Queue<int>();
        void Visit(int x, int y, int d)
        {
            if (!m.InBounds(x, y) || dist[y * m.Width + x] >= 0 || !open(x, y)) return;
            dist[y * m.Width + x] = d; queue.Enqueue(y * m.Width + x);
        }
        foreach (var (x, y) in from) Visit(x, y, 1);
        while (queue.TryDequeue(out int i))
        {
            int x = i % m.Width, y = i / m.Width, d = dist[i] + 1;
            Visit(x + 1, y, d); Visit(x - 1, y, d); Visit(x, y + 1, d); Visit(x, y - 1, d);
        }
        return dist;
    }
}
