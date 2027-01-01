namespace Fabrik.Sim;

// Gelände einer Welt aus dem Kartengenerator. Was es erlaubt, steht nur in MapData.

public sealed partial class World
{
    readonly Terrain[]? _land; // ohne: überall Wiese, so rechnen die Tests und alte Spielstände
    public string BiomeId { get; } = Biomes.Meadow.Id;
    readonly CitySite[] _sites = []; // nur für den Spielstand, was eine Stadt belegt, steht im Grundriss

    /// <summary>Neue Welt auf einer fertigen Karte.</summary>
    public World(MapData map) : this(map.Width, map.Height, map.Seed, map, null) { }

    /// <summary>Eine neue Region mit 8 bis 12 Städten. Dieselben drei Angaben ergeben immer dieselbe Welt.</summary>
    public static World NewRegion(int seed, Biome? biome, Difficulty difficulty, bool wet = false)
    {
        var w = new World(MapGenerator.Generate(seed, biome, MapSettings.Region(seed, difficulty))) { Difficulty = difficulty, Wet = wet };
        if (wet) w.Bar[5] = EntityKind.WellPump; // gehört hier schon zum ersten Kraftwerk
        return w;
    }

    /// <summary>Wie die Region beim Start eingestellt war. Karten von vor Version 0.8 gelten als mittel.</summary>
    public Difficulty Difficulty { get; private init; } = Difficulty.Normal;

    static List<City> NewCities(MapData map)
    {
        var plans = CityPlans.Roll(map.Seed, map.Cities.Count);
        var layouts = CityLayouts.BuildAll(map, plans);
        CityLayouts.TidyRoads(map, layouts);
        return layouts.Select((l, i) => new City(l, plans[i])).ToList();
    }

    /// <summary>Städte derselben Art bekommen eine Nummer, sonst weiß man in Listen nicht, welche gemeint ist.</summary>
    static void NameCities(List<City> cities)
    {
        for (int i = 0; i < cities.Count; i++)
        {
            cities[i].Number = 1 + cities.Take(i).Count(c => c.Type == cities[i].Type);
        }
    }

    void Settle(City c)
    {
        var l = c.Layout;
        for (int y = l.Y; y < l.Y + l.Height; y++)
            for (int x = l.X; x < l.X + l.Width; x++)
                if (l.Occupies(x, y)) { _grid[y * Width + x] = c; _coal[y * Width + x] = false; _ore[y * Width + x] = ItemType.None; }
    }

    public Terrain TerrainAt(int x, int y) => !InBounds(x, y) ? Terrain.Rock : _land?[y * Width + x] ?? OreAt(x, y) switch { ItemType.Coal => Terrain.Coal, ItemType.IronOre => Terrain.Iron, ItemType.CopperOre => Terrain.Copper, ItemType.Lithium => Terrain.Lithium, ItemType.Quartz => Terrain.Quartz, ItemType.Oil => Terrain.Oil, _ => Terrain.Meadow };

    /// <summary>Lässt der Boden das hier zu? Was sonst dort steht, zählt nicht.</summary>
    public bool GroundFits(EntityKind k, int x, int y)
    {
        if (_land == null) return true;
        var t = _land[y * Width + x];
        if (k == EntityKind.ShorePump && t == Terrain.Water) return true;
        return k is EntityKind.Cable or EntityKind.Pipe || IsBelting(k) ? MapData.Connectable(t) : MapData.Buildable(t);
    }

    bool Walkable(int x, int y) => _land == null || !InBounds(x, y) || MapData.Walkable(_land[y * Width + x]);

    /// <summary>Gelände als kurzer Text: Anzahl und Buchstabe, etwa „12a3c“. Der Generator darf sich ändern, die Karte eines Spielstands nicht.</summary>
    static string Pack(Terrain[] land)
    {
        var text = new System.Text.StringBuilder();
        for (int i = 0, n; i < land.Length; i += n)
        {
            for (n = 1; i + n < land.Length && land[i + n] == land[i]; n++) { }
            if (n > 1) text.Append(n);
            text.Append((char)('a' + (int)land[i]));
        }
        return text.ToString();
    }

    static void Unpack(string text, Terrain[] land)
    {
        int at = 0, n = 0;
        foreach (char c in text)
        {
            if (c is >= '0' and <= '9') { n = n * 10 + c - '0'; continue; }
            if (c < 'a' || c > 'a' + (int)Terrain.Oil) throw new InvalidDataException($"Gelände „{c}“ ist unbekannt");
            Array.Fill(land, (Terrain)(c - 'a'), at, Math.Max(n, 1));
            at += Math.Max(n, 1); n = 0;
        }
        if (at != land.Length) throw new InvalidDataException("Gelände passt nicht zur Kartengröße");
    }

    internal SaveGame.LandData? SaveLand() => _land == null ? null
        : new(BiomeId, Pack(_land), StartX, StartY, _sites.Select(s => new[] { s.X, s.Y, s.Size }).ToArray(), MapGenerator.Version, CityPlans.Version, Difficulty, OreRules.Version);

    internal static World FromLand(int width, int height, int seed, SaveGame.LandData d, List<City>? cities)
    {
        var map = new MapData(width, height, seed, Biomes.Find(d.Biome) ?? Biomes.Meadow) { Start = (d.StartX, d.StartY) };
        Unpack(d.Cells, map.Cells);
        foreach (var s in d.Cities) map.Cities.Add(new CitySite(s[0], s[1], s[2]));
        return new World(width, height, seed, map, cities) { Difficulty = d.Difficulty };
    }
}
