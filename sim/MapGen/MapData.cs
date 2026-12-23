namespace Fabrik.Sim;

public enum Terrain : byte { Meadow, Forest, Water, Rock, Road, Bridge, Coal }

public enum CoalSize : byte { Start, Medium, Large }

/// <param name="X">Mitte</param>
/// <param name="Radius">ungefährer Radius, der Rand ist unregelmäßig</param>
public readonly record struct CoalField(CoalSize Size, int X, int Y, int Radius);

/// <summary>Fertige Karte. Reine Daten, kennt weder Godot noch den Spielzustand.</summary>
public sealed class MapData(int width, int height, int seed, Biome biome, int citySize)
{
    public readonly int Width = width, Height = height, Seed = seed, CitySize = citySize;
    public readonly Terrain[] Cells = new Terrain[width * height];
    public readonly Biome Biome = biome;
    /// <summary>Linke obere Ecken der Stadtgrundstücke. Die erste Stadt ist die Startstadt.</summary>
    public readonly List<(int X, int Y)> Cities = new();
    public readonly List<CoalField> Coal = new();
    /// <summary>Ecke des freien Platzes (3 x 3 Felder), auf dem die Figur anfängt.</summary>
    public (int X, int Y) Start { get; internal set; }
    /// <summary>Wie oft neu gewürfelt wurde, bis alle Regeln erfüllt waren.</summary>
    public int Attempt { get; internal set; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public Terrain this[int x, int y]
    {
        get => Cells[y * Width + x];
        set => Cells[y * Width + x] = value;
    }

    public bool InCity(int x, int y)
    {
        foreach (var (cx, cy) in Cities)
            if (x >= cx && y >= cy && x < cx + CitySize && y < cy + CitySize) return true;
        return false;
    }

    // Was das Gelände erlaubt. Nur hier ändern, Generator und Prüfung richten sich danach.
    public static bool Walkable(Terrain t) => t is not (Terrain.Water or Terrain.Rock);
    /// <summary>Gebäude. Wald zählt als gesperrt, Fällen kann später dazukommen.</summary>
    public static bool Buildable(Terrain t) => t is Terrain.Meadow or Terrain.Coal or Terrain.Road;
    /// <summary>Kabel und Bänder dürfen zusätzlich über Brücken.</summary>
    public static bool Connectable(Terrain t) => Buildable(t) || t == Terrain.Bridge;

    /// <summary>Fingerabdruck. Gleicher Seed und gleiches Biom müssen immer denselben Wert ergeben.</summary>
    public ulong Fingerprint()
    {
        ulong h = 14695981039346656037;
        void Add(int v) { h = (h ^ (uint)v) * 1099511628211; }
        Add(Width); Add(Height); Add(Start.X); Add(Start.Y);
        foreach (var (x, y) in Cities) { Add(x); Add(y); }
        foreach (var t in Cells) Add((int)t);
        return h;
    }
}
