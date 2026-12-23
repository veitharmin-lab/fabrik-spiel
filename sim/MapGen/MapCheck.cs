namespace Fabrik.Sim;

/// <summary>
/// Prüft eine fertige Karte auf Spielbarkeit. Schaut nur auf das Ergebnis und verlässt sich nicht auf den Generator.
/// </summary>
public static class MapCheck
{
    public const int MinStartCoal = 35, MinStartMines = 4, MinMediumCoal = 45, MinLargeCoal = 160;

    public sealed record Stats(double Water, double Rock, double Forest, double Open, double FreeNearCity, double Reachable,
        int StartCoal, int StartMines, int StartCable, int LargeCoal, int LongestBridge, double WorstDetour);

    public static List<string> Problems(MapData m, MapSettings s) => Problems(m, s, out _);

    public static List<string> Problems(MapData m, MapSettings s, out Stats stats)
    {
        var bad = new List<string>();
        void Need(bool ok, string text) { if (!ok) bad.Add(text); }
        var b = m.Biome;
        int n = m.Width * m.Height, city = m.CitySize;
        double Share(Terrain t) => m.Cells.Count(c => c == t) / (double)n;

        // Stadt: Grundstück und Ring darum frei, damit Kabel von jeder Seite herankommen
        foreach (var (cx, cy) in m.Cities)
            for (int y = cy - s.CityClearing + 1; y < cy + city + s.CityClearing - 1; y++)
                for (int x = cx - s.CityClearing + 1; x < cx + city + s.CityClearing - 1; x++)
                    if (!m.InBounds(x, y) || !MapData.Buildable(m[x, y]) || m.InCity(x, y) && m[x, y] != Terrain.Meadow)
                    { bad.Add("Stadt nicht frei"); goto cityDone; }
        cityDone:

        var (hx, hy) = m.Cities[0];
        int free = 0, around = 0;
        for (int y = hy - 20; y < hy + city + 20; y++)
            for (int x = hx - 20; x < hx + city + 20; x++)
                if (m.InBounds(x, y) && !m.InCity(x, y)) { around++; if (MapData.Buildable(m[x, y])) free++; }
        double freeNear = free / (double)around;
        Need(freeNear >= b.MinOpenNearCity, "zu wenig Bauplatz um die Stadt");

        // Start: freier Platz, von dort kommt man überall hin
        var (sx, sy) = m.Start;
        for (int y = sy; y < sy + 3; y++) for (int x = sx; x < sx + 3; x++)
            if (!m.InBounds(x, y) || !MapData.Buildable(m[x, y]) || m[x, y] == Terrain.Coal || m.InCity(x, y)) { bad.Add("Startplatz nicht frei"); goto startDone; }
        startDone:
        var walk = Distances(m, new[] { (sx + 1, sy + 1) }, MapData.Walkable, throughCity: false);
        int land = 0, reached = 0;
        for (int i = 0; i < n; i++)
            if (MapData.Walkable(m.Cells[i]) && !m.InCity(i % m.Width, i / m.Width)) { land++; if (walk[i] >= 0) reached++; }
        double reachable = reached / (double)land;
        Need(reachable >= 0.98, "Teile der Karte sind zu Fuß nicht erreichbar");

        // Kohle: Größe, Abstand und eine Strecke für Kabel oder Bänder bis zur Stadt
        var wire = Distances(m, CityRim(m, 0), MapData.Connectable, throughCity: false);
        int startCoal = 0, startMines = 0, startCable = 0, largeCoal = 0, large = 0, medium = 0; double worst = 0;
        foreach (var f in m.Coal)
        {
            var cells = FieldCells(m, f);
            string name = f.Size switch { CoalSize.Start => "Startkohle", CoalSize.Medium => "mittleres Kohlefeld", _ => "großes Kohlefeld" };
            int min = f.Size switch { CoalSize.Start => MinStartCoal, CoalSize.Medium => MinMediumCoal, _ => MinLargeCoal };
            if (f.Size == CoalSize.Large) large++; else if (f.Size == CoalSize.Medium) medium++;
            Need(cells.Count >= min, name + " zu klein");
            if (cells.Count == 0) continue;
            Need(cells.Any(c => walk[c] >= 0), name + " nicht erreichbar");
            var joined = cells.Where(c => wire[c] >= 0).ToList();
            if (joined.Count == 0) { bad.Add(name + " nicht anschließbar"); continue; }
            int cable = joined.Min(c => wire[c]);
            double straight = cells.Min(c => Gap(m, 0, c % m.Width, c / m.Width));
            // Kabel laufen nur waagerecht und senkrecht, deshalb mit dieser Entfernung vergleichen
            int direct = cells.Min(c => Manhattan(m, 0, c % m.Width, c / m.Width));
            worst = Math.Max(worst, cable / (double)Math.Max(direct, 1));

            if (f.Size == CoalSize.Large)
            {
                largeCoal += cells.Count;
                Need(straight >= b.LargeCoal.Distance.Min * 0.8, "großes Kohlefeld zu nah");
            }
            else if (f.Size == CoalSize.Start && startCoal == 0)
            {
                startCoal = cells.Count; startMines = Mines(m, cells); startCable = cable;
                Need(startMines >= MinStartMines, "zu wenig Platz für Minen auf der Startkohle");
                Need(straight >= b.StartCoal.Distance.Min * 0.6, "Startkohle zu nah");
                Need(cable <= s.MaxStartCable, "erstes Kabel zu teuer");
                Need(cells.Min(c => walk[c] < 0 ? 999 : walk[c]) <= 14, "Startkohle zu weit vom Startplatz");
            }
        }
        Need(large == b.LargeCoal.Count && medium == b.MediumCoal.Count, "Kohlefelder fehlen");
        Need(worst <= b.MaxDetour, "zu großer Umweg zu einem Kohlefeld");

        int bridge = LongestBridge(m);
        Need(bridge <= 16, "Brücke zu lang");
        double water = Share(Terrain.Water), rock = Share(Terrain.Rock), forest = Share(Terrain.Forest);
        Need(b.WaterShare.Has(water), "Wasseranteil unpassend");
        Need(b.RockShare.Has(rock), "Felsanteil unpassend");
        Need(b.ForestShare.Has(forest), "Waldanteil unpassend");

        double openLand = m.Cells.Count(MapData.Buildable) / (double)n;
        Need(b.OpenShare.Has(openLand), "Bauplatz auf der Karte unpassend");

        stats = new Stats(water, rock, forest, openLand, freeNear, reachable, startCoal, startMines, startCable, largeCoal, bridge, worst);
        return bad;
    }

    static double Gap(MapData m, int city, int x, int y)
    {
        var (cx, cy) = m.Cities[city];
        double dx = Math.Max(Math.Max(cx - x, x - cx - m.CitySize + 1), 0), dy = Math.Max(Math.Max(cy - y, y - cy - m.CitySize + 1), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    static int Manhattan(MapData m, int city, int x, int y)
    {
        var (cx, cy) = m.Cities[city];
        return Math.Max(Math.Max(cx - x, x - cx - m.CitySize + 1), 0) + Math.Max(Math.Max(cy - y, y - cy - m.CitySize + 1), 0);
    }

    static List<(int, int)> CityRim(MapData m, int city)
    {
        var (cx, cy) = m.Cities[city]; int c = m.CitySize; var rim = new List<(int, int)>();
        for (int i = 2; i < c - 2; i++) { rim.Add((cx + i, cy - 1)); rim.Add((cx + i, cy + c)); rim.Add((cx - 1, cy + i)); rim.Add((cx + c, cy + i)); }
        return rim;
    }

    /// <summary>Alle Kohlefelder, die mit der Mitte des Vorkommens zusammenhängen (eine Straße darf es teilen).</summary>
    static List<int> FieldCells(MapData m, CoalField f)
    {
        var cells = new List<int>(); int r = f.Radius * 3 / 2 + 2;
        for (int y = Math.Max(0, f.Y - r); y <= Math.Min(m.Height - 1, f.Y + r); y++)
            for (int x = Math.Max(0, f.X - r); x <= Math.Min(m.Width - 1, f.X + r); x++)
                if (m[x, y] == Terrain.Coal) cells.Add(y * m.Width + x);
        return cells;
    }

    /// <summary>So viele Minen (2 x 2) passen nebeneinander ganz auf die Kohle, vorsichtig gezählt.</summary>
    static int Mines(MapData m, List<int> cells)
    {
        var left = cells.ToHashSet(); int count = 0;
        foreach (int c in cells)
        {
            int[] four = { c, c + 1, c + m.Width, c + m.Width + 1 };
            if (!four.All(left.Contains)) continue;
            foreach (int i in four) left.Remove(i);
            count++;
        }
        return count;
    }

    static int LongestBridge(MapData m)
    {
        // Länge ist die längste gerade Strecke in Richtung der längeren Seite, bei drei Feldern Breite reicht das
        int best = 0;
        for (int y = 0; y < m.Height; y++)
            for (int x = 0, run = 0; x < m.Width; x++) best = Math.Max(best, run = m[x, y] == Terrain.Bridge ? run + 1 : 0);
        for (int x = 0; x < m.Width; x++)
            for (int y = 0, run = 0; y < m.Height; y++) best = Math.Max(best, run = m[x, y] == Terrain.Bridge ? run + 1 : 0);
        return best;
    }

    static int[] Distances(MapData m, IEnumerable<(int X, int Y)> from, Func<Terrain, bool> open, bool throughCity)
    {
        var dist = new int[m.Width * m.Height]; Array.Fill(dist, -1);
        var queue = new Queue<(int X, int Y)>();
        void Visit(int x, int y, int d)
        {
            if (!m.InBounds(x, y) || dist[y * m.Width + x] >= 0 || !open(m[x, y]) || !throughCity && m.InCity(x, y)) return;
            dist[y * m.Width + x] = d; queue.Enqueue((x, y));
        }
        foreach (var (x, y) in from) Visit(x, y, 1);
        while (queue.TryDequeue(out var c))
        {
            int d = dist[c.Y * m.Width + c.X] + 1;
            Visit(c.X + 1, c.Y, d); Visit(c.X - 1, c.Y, d); Visit(c.X, c.Y + 1, d); Visit(c.X, c.Y - 1, d);
        }
        return dist;
    }
}
