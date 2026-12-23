namespace Fabrik.Sim;

public enum CityGround : byte { None, Street, Square, Yard, Garden }

/// <summary>Bauplatz. Alle Koordinaten eines Grundrisses zählen ab CityLayout.X und Y.</summary>
/// <param name="Kind">Bauart, zum Beispiel "haus" oder "werkhalle"</param>
/// <param name="Variant">0 bis 11, nur fürs Aussehen</param>
public readonly record struct CityLot(int X, int Y, int W, int H, string Kind, int Variant);
/// <summary>Umspannhaus am Stadtrand. Das Kabel liegt auf dem Nachbarfeld in Richtung Dir.</summary>
public readonly record struct CitySocket(int X, int Y, Dir Dir);
public readonly record struct CityDecor(int X, int Y, string Kind);

/// <summary>Fertiger Grundriss einer Stadt. Nur Daten, wie die Stadt wächst, entscheidet die Simulation.</summary>
public sealed class CityLayout(string type, int x, int y, int width, int height)
{
    public readonly string Type = type;
    public readonly int X = x, Y = y, Width = width, Height = height;
    public readonly CityGround[] Ground = new CityGround[width * height];
    /// <summary>In Wachstumsreihenfolge, von der Mitte nach außen.</summary>
    public readonly List<CityLot> Lots = new();
    public readonly List<CitySocket> Sockets = new();
    public readonly List<CityDecor> Decor = new();
    /// <summary>Alles, was die Stadt belegt: Gebäude, Anschlüsse und Boden. Dort darf der Spieler nicht bauen.</summary>
    readonly bool[] _used = new bool[width * height], _solid = new bool[width * height];

    public CityGround GroundAt(int x, int y) => Inside(x, y) ? Ground[(y - Y) * Width + x - X] : CityGround.None;
    /// <summary>Mit Kartenkoordinaten.</summary>
    public bool Occupies(int x, int y) => Inside(x, y) && _used[(y - Y) * Width + x - X];
    /// <summary>Gebäude und Umspannhäuser. Straßen, Plätze, Höfe und Gärten sind begehbar.</summary>
    public bool Blocks(int x, int y) => Inside(x, y) && _solid[(y - Y) * Width + x - X];
    bool Inside(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
    public int BuiltCells => Lots.Sum(l => l.W * l.H);

    internal void Finish()
    {
        foreach (var l in Lots) for (int y = l.Y; y < l.Y + l.H; y++) for (int x = l.X; x < l.X + l.W; x++) _solid[y * Width + x] = true;
        foreach (var s in Sockets) _solid[s.Y * Width + s.X] = true;
        for (int i = 0; i < _used.Length; i++) _used[i] = _solid[i] || Ground[i] != CityGround.None;
    }
}

/// <summary>
/// Baut Grundrisse. Jeder Stadttyp hat eine feste Grundidee, Seed und Gelände machen jede Stadt etwas anders.
/// Es entstehen mehrere Entwürfe, der passendste gewinnt. Das Gelände selbst wird nie verändert.
/// </summary>
public static class CityLayouts
{
    /// <summary>Erhöhen, sobald derselbe Seed einen anderen Grundriss ergibt.</summary>
    public const int Version = 2;
    const int Drafts = 28;

    /// <summary>Welche Form zu welchem Typ gehört. Ein neuer Typ kann eine vorhandene Form mitbenutzen.</summary>
    static readonly Dictionary<string, (Action<CityDraft> Shape, int AreaPercent)> Shapes = new()
    {
        ["kleinstadt"] = (SmallTown.Draw, 100),
        ["wohnstadt"] = (ResidentialTown.Draw, 100),
        ["industriestadt"] = (IndustrialTown.Draw, 120),
        ["kurort"] = (SpaTown.Draw, 75),
        ["rechenstadt"] = (ComputeTown.Draw, 120),
    };

    public static List<CityLayout> BuildAll(MapData map, IReadOnlyList<CityPlan> plans)
    {
        var all = new List<CityLayout>();
        for (int i = 0; i < map.Cities.Count; i++) all.Add(Build(map, i, plans[i].Type.Id, all));
        return all;
    }

    /// <summary>
    /// Kurze Reste von Kartenwegen, die nur noch an die Stadt stoßen und nirgends hinführen, werden Wiese. Einmal nach BuildAll aufrufen.
    /// Beides ist gleich bebaubar und begehbar, an der Spielbarkeit ändert sich also nichts.
    /// </summary>
    public static void TidyRoads(MapData map, IReadOnlyList<CityLayout> cities)
    {
        const int Longest = 60; // Felder, der Weg ist zwei Felder breit
        bool Road(int x, int y) => map.InBounds(x, y) && map[x, y] == Terrain.Road && !cities.Any(c => c.Occupies(x, y));
        var seen = new HashSet<(int, int)>();
        foreach (var c in cities)
            for (int y = c.Y - 1; y <= c.Y + c.Height; y++) for (int x = c.X - 1; x <= c.X + c.Width; x++)
            {
                if (!Road(x, y) || !seen.Add((x, y))) continue;
                var part = new List<(int X, int Y)> { (x, y) }; bool leads = false;
                for (int i = 0; i < part.Count; i++)
                    for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                    {
                        var n = (X: part[i].X + ox, Y: part[i].Y + oy);
                        leads |= n.X < 2 || n.Y < 2 || n.X >= map.Width - 2 || n.Y >= map.Height - 2 || map[n.X, n.Y] == Terrain.Bridge;
                        if (Road(n.X, n.Y) && seen.Add(n)) part.Add(n);
                    }
                if (!leads && part.Count <= Longest) foreach (var (px, py) in part) map[px, py] = Terrain.Meadow;
            }
    }

    public static CityLayout Build(MapData map, int city, string type, IReadOnlyList<CityLayout> others)
    {
        var (shape, percent) = Shapes[type];
        var site = map.Cities[city];
        int target = (site.Size - 2) * (site.Size - 2) * percent / 100, groups = city < 2 ? 4 : 6;
        ulong root = Rng.Mix(Rng.Mix((uint)map.Seed ^ 0x475255ul << 32) + (ulong)city);
        var nature = CityDraft.NatureAround(map, site);
        int style = (int)(Rng.Mix(root ^ 77) % 6);
        // Erst nah an der Mitte des Grundstücks, in engem Gelände dann auch weiter weg
        // und zuletzt mit weniger Gebäuden, damit die Form ihres Typs erhalten bleibt
        for (int round = 0; round < 5; round++)
        {
            int size = round < 3 ? target : target * (round == 3 ? 75 : 55) / 100, shift = 4 + Math.Min(round, 2) * 7;
            var drafts = new List<CityDraft>();
            for (int i = 0; i < Drafts; i++)
            {
                var d = new CityDraft(map, site, others, nature, new Rng(Rng.Mix(root + (ulong)(round * 1000 + i))), size, style, shift);
                shape(d);
                if (d.Complete()) drafts.Add(d);
            }
            // Die schönsten zuerst prüfen: Jeder Anschluss muss ins Kabelnetz führen, und niemand darf eingesperrt werden
            foreach (var d in drafts.OrderByDescending(d => d.Score))
                if (d.PlaceAllSockets(groups) && d.ToLayout(type) is var layout && CityLayoutCheck.Problems(map, city, layout, others).Count == 0) return layout;
        }
        return Plain(site, type, root);
    }

    /// <summary>
    /// Notlösung, damit immer eine Stadt entsteht: schlichte Häuserreihen genau auf dem Grundstück. Das ist immer Wiese,
    /// und rundherum lässt der Generator einen Streifen frei, deshalb passt sie auf jeder Karte.
    /// </summary>
    public static CityLayout Plain(CitySite site, string type, ulong root)
    {
        int size = site.Size, mid = size / 2;
        var l = new CityLayout(type, site.X, site.Y, size, size);
        var rng = new Rng(root);
        string kind = type switch { "kurort" => "villa", "rechenstadt" => "buero", _ => "haus" };
        for (int i = mid - 1; i <= mid + 1; i++)
        {
            l.Sockets.Add(new(i, 0, Dir.North)); l.Sockets.Add(new(i, size - 1, Dir.South));
            l.Sockets.Add(new(0, i, Dir.West)); l.Sockets.Add(new(size - 1, i, Dir.East));
        }
        // Eine Straße durch die Mitte bis neben die Anschlüsse, davon gehen Gassen ab
        bool Street(int x, int y) => y == mid + 2 || y % 3 == (mid + 2) % 3 && y > 0 && y < size - 1 && (y < mid - 1 || y > mid + 1) || x == mid + 2;
        var lots = new List<(int X, int Y)>();
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            if (l.Sockets.Any(s => s.X == x && s.Y == y)) continue;
            bool under = y == 1 && Math.Abs(x - mid) <= 1; // ein Haus dort würde die Anschlüsse im Norden verdecken
            if (under) l.Ground[y * size + x] = CityGround.Garden;
            else if (Street(x, y)) l.Ground[y * size + x] = CityGround.Street; else lots.Add((x, y));
        }
        foreach (var (x, y) in lots.OrderBy(p => (p.X - mid) * (p.X - mid) + (p.Y - mid) * (p.Y - mid)))
            if (Street(x + 1, y) || Street(x - 1, y) || y + 1 < size && Street(x, y + 1) || y > 0 && Street(x, y - 1)) l.Lots.Add(new(x, y, 1, 1, kind, rng.Int(0, 11)));
            else l.Ground[y * size + x] = CityGround.Garden;
        l.Finish();
        return l;
    }
}
