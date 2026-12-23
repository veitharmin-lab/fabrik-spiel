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
    public const int Version = 1;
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

    public static CityLayout Build(MapData map, int city, string type, IReadOnlyList<CityLayout> others)
    {
        var (shape, percent) = Shapes[type];
        var site = map.Cities[city];
        int target = (site.Size - 2) * (site.Size - 2) * percent / 100, groups = city < 2 ? 4 : 6;
        ulong root = Rng.Mix(Rng.Mix((uint)map.Seed ^ 0x475255ul << 32) + (ulong)city);
        var nature = CityDraft.NatureAround(map, site);
        int style = (int)(Rng.Mix(root ^ 77) % 6), complete = 0;
        // Erst nah an der Mitte des Grundstücks, in engem Gelände dann auch weiter weg
        for (int round = 0; round < 3; round++)
        {
            var drafts = new List<CityDraft>();
            for (int i = 0; i < Drafts; i++)
            {
                var d = new CityDraft(map, site, others, nature, new Rng(Rng.Mix(root + (ulong)(round * 1000 + i))), target, style, 4 + round * 7);
                shape(d);
                if (d.Complete()) drafts.Add(d);
            }
            complete += drafts.Count;
            // Die schönsten zuerst prüfen: Jeder Anschluss muss ins Kabelnetz führen, und niemand darf eingesperrt werden
            foreach (var d in drafts.OrderByDescending(d => d.Score))
                if (d.PlaceAllSockets(groups) && d.ToLayout(type) is var layout && CityLayoutCheck.Problems(map, city, layout, others).Count == 0) return layout;
        }
        throw new InvalidOperationException($"Seed {map.Seed}, {map.Biome.Name}, Stadt {city + 1}: kein Grundriss für {type}, {complete} Entwürfe waren vollständig");
    }
}
