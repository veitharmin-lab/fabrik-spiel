namespace Fabrik.Sim;

/// <summary>
/// Prüft eine fertige Karte auf Spielbarkeit, nur für die Entwicklung (maptool). Schaut nur auf das Ergebnis und verlässt sich nicht auf den Generator.
/// </summary>
public static class MapCheck
{
    public const int MinStartCoal = 35, MinStartMines = 4, MinMediumCoal = 45, MinLargeCoal = 160, MinMinesPerCity = 30;

    public sealed record Stats(double Water, double Rock, double Forest, double Open, double FreeNearCity, double Reachable,
        int StartCoal, int StartMines, int StartCable, int LargeCoal, int LongestBridge, double WorstDetour,
        int Mines, int Cities, double SecondCity, double ThirdCity, double FarthestCity, double CityDetour);

    public static List<string> Problems(MapData m, MapSettings s) => Problems(m, s, out _);

    public static List<string> Problems(MapData m, MapSettings s, out Stats stats)
    {
        var bad = new List<string>();
        void Need(bool ok, string text) { if (!ok) bad.Add(text); }
        var b = m.Biome;
        int n = m.Width * m.Height;
        double Share(Terrain t) => m.Cells.Count(c => c == t) / (double)n;

        // Stadt: Grundstück und Ring darum frei, damit Kabel von jeder Seite herankommen
        Need(m.Cities.Count == s.Cities, "Städte fehlen");
        foreach (var c in m.Cities)
            for (int y = c.Y - s.CityClearing + 1; y < c.Y + c.Size + s.CityClearing - 1; y++)
                for (int x = c.X - s.CityClearing + 1; x < c.X + c.Size + s.CityClearing - 1; x++)
                    if (!m.InBounds(x, y) || !MapData.Buildable(m[x, y]) || m.InCity(x, y) && m[x, y] != Terrain.Meadow)
                    { bad.Add("Stadt nicht frei"); goto cityDone; }
        cityDone:

        double freeNear = 1; // schlechteste Stadt zählt
        foreach (var c in m.Cities)
        {
            int free = 0, around = 0;
            for (int y = c.Y - 20; y < c.Y + c.Size + 20; y++)
                for (int x = c.X - 20; x < c.X + c.Size + 20; x++)
                    if (m.InBounds(x, y) && !m.InCity(x, y)) { around++; if (MapData.Buildable(m[x, y])) free++; }
            freeNear = Math.Min(freeNear, free / (double)around);
        }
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
        var wire = Distances(m, m.Cities.SelectMany(c => c.Sockets()), MapData.Connectable, throughCity: false);
        int startCoal = 0, startMines = 0, startCable = 0, largeCoal = 0, large = 0, medium = 0; double worst = 0;
        var slots = new int[m.Cities.Count]; // Minenplätze je nächster Stadt
        int allMines = 0;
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
            int nearest = Enumerable.Range(0, m.Cities.Count).MinBy(i => m.Cities[i].DistanceTo(f.X, f.Y));
            double straight = cells.Min(c => m.Cities[f.Size == CoalSize.Large ? 0 : nearest].DistanceTo(c % m.Width, c / m.Width));
            int mines = Mines(m, cells); allMines += mines; slots[nearest] += mines;
            // Kabel laufen nur waagerecht und senkrecht, deshalb mit dieser Entfernung vergleichen
            int direct = cells.Min(c => m.Cities.Min(t => t.StepsTo(c % m.Width, c / m.Width)));
            worst = Math.Max(worst, cable / (double)Math.Max(direct, 1));

            if (f.Size == CoalSize.Large)
            {
                largeCoal += cells.Count;
                Need(straight >= b.LargeCoal.Distance.Min * 0.8, "großes Kohlefeld zu nah");
            }
            else if (f.Size == CoalSize.Start && startCoal == 0)
            {
                startCoal = cells.Count; startMines = mines; startCable = cable;
                Need(startMines >= MinStartMines, "zu wenig Platz für Minen auf der Startkohle");
                Need(straight >= b.StartCoal.Distance.Min * 0.6, "Startkohle zu nah");
                Need(cable <= s.MaxStartCable, "erstes Kabel zu teuer");
                Need(cells.Min(c => walk[c] < 0 ? 999 : walk[c]) <= 14, "Startkohle zu weit vom Startplatz");
            }
        }
        Need(large == (int)Math.Round(b.LargeCoal.Count * n / 65536.0) && medium == Enumerable.Range(0, m.Cities.Count).Sum(b.MediumCount), "Kohlefelder fehlen");
        Need(worst <= b.MaxDetour, "zu großer Umweg zu einem Kohlefeld");

        // Für jede Stadt genug Kohle in der Gegend, damit sich auch eine neue Fabrik vor Ort lohnt
        for (int i = 0; i < slots.Length; i++) Need(slots[i] >= MinMinesPerCity, "zu wenig Kohle bei einer Stadt");

        // Städte: genug Abstand, der Reihe nach weiter weg und per Kabel mit der ersten verbindbar
        double secondCity = 0, thirdCity = 0, farthestCity = 0, cityDetour = 0;
        var fromFirst = Distances(m, m.Cities[0].Sockets(), MapData.Connectable, throughCity: false);
        for (int i = 1; i < m.Cities.Count; i++)
        {
            var c = m.Cities[i];
            double away = m.Cities[0].DistanceTo(c.X + c.Size / 2, c.Y + c.Size / 2) - c.Size / 2;
            if (i == 1) secondCity = away; else if (i == 2) thirdCity = away;
            Need(away >= farthestCity, "Städte in falscher Reihenfolge");
            farthestCity = away;
            for (int k = 0; k < i; k++) Need(m.Cities[k].DistanceTo(c.X + c.Size / 2, c.Y + c.Size / 2) - c.Size / 2 >= s.CitySpacing - 1, "Städte zu nah beieinander");
            var ends = c.Sockets().Where(p => fromFirst[p.Y * m.Width + p.X] >= 0).ToList();
            if (ends.Count == 0) { bad.Add("Stadt nicht mit der ersten verbindbar"); continue; }
            Need(c.Sockets().Any(p => walk[p.Y * m.Width + p.X] >= 0), "Stadt zu Fuß nicht erreichbar");
            cityDetour = Math.Max(cityDetour, ends.Min(p => fromFirst[p.Y * m.Width + p.X] / (double)m.Cities[0].StepsTo(p.X, p.Y)));
        }
        Need(cityDetour <= b.MaxDetour, "zu großer Umweg zwischen zwei Städten");

        int bridge = LongestBridge(m);
        Need(bridge <= 16, "Brücke zu lang");
        double water = Share(Terrain.Water), rock = Share(Terrain.Rock), forest = Share(Terrain.Forest);
        Need(b.WaterShare.Has(water), "Wasseranteil unpassend");
        Need(b.RockShare.Has(rock), "Felsanteil unpassend");
        Need(b.ForestShare.Has(forest), "Waldanteil unpassend");

        double openLand = m.Cells.Count(MapData.Buildable) / (double)n;
        Need(b.OpenShare.Has(openLand), "Bauplatz auf der Karte unpassend");

        stats = new Stats(water, rock, forest, openLand, freeNear, reachable, startCoal, startMines, startCable, largeCoal, bridge, worst, allMines, m.Cities.Count, secondCity, thirdCity, farthestCity, cityDetour);
        return bad;
    }

    /// <summary>Alle Kohle eines Vorkommens (eine Straße darf es teilen). Was näher an einem Nachbarn liegt, gehört zu ihm.</summary>
    internal static List<int> FieldCells(MapData m, CoalField f)
    {
        var cells = new List<int>(); int r = f.Radius * 3 / 2 + 2;
        for (int y = Math.Max(0, f.Y - r); y <= Math.Min(m.Height - 1, f.Y + r); y++)
            for (int x = Math.Max(0, f.X - r); x <= Math.Min(m.Width - 1, f.X + r); x++)
                if (m[x, y] == Terrain.Coal && m.Coal.All(o => To(f, x, y) <= To(o, x, y))) cells.Add(y * m.Width + x);
        return cells;
        static double To(CoalField f, int x, int y) => Math.Sqrt((f.X - x) * (f.X - x) + (f.Y - y) * (f.Y - y)) - f.Radius;
    }

    /// <summary>So viele Minen (2 x 2) passen nebeneinander ganz auf die Kohle, vorsichtig gezählt.</summary>
    internal static int Mines(MapData m, List<int> cells)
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
