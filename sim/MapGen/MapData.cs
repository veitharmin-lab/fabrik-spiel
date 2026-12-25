namespace Fabrik.Sim;

public enum Terrain : byte { Meadow, Forest, Water, Rock, Road, Bridge, Coal, Iron, Copper, Lithium, Quartz = 10, Oil = 11 } // Reihenfolge steht in Spielständen, Neues nur anhängen

public enum CoalSize : byte { Start, Medium, Large }

/// <param name="X">Mitte</param>
/// <param name="Radius">ungefährer Radius, der Rand ist unregelmäßig</param>
public readonly record struct CoalField(CoalSize Size, int X, int Y, int Radius);

/// <summary>Grundstück einer Stadt, X und Y sind die linke obere Ecke.</summary>
public readonly record struct CitySite(int X, int Y, int Size)
{
    public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Size && y < Y + Size;
    /// <summary>Abstand zum Rand des Grundstücks, 0 = darauf.</summary>
    public double DistanceTo(double x, double y)
    {
        double dx = Math.Max(Math.Max(X - x, x - X - Size + 1), 0), dy = Math.Max(Math.Max(Y - y, y - Y - Size + 1), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }
    /// <summary>Länge des kürzesten Kabels ohne Hindernisse, es läuft nur waagerecht und senkrecht.</summary>
    public int StepsTo(int x, int y) => Math.Max(Math.Max(X - x, x - X - Size + 1), 0) + Math.Max(Math.Max(Y - y, y - Y - Size + 1), 0);
    /// <summary>Felder vor den drei mittleren Anschlüssen jeder Seite.</summary>
    public IEnumerable<(int X, int Y)> Sockets()
    {
        for (int i = Size / 2 - 1; i <= Size / 2 + 1; i++)
        {
            yield return (X + i, Y - 1); yield return (X + i, Y + Size);
            yield return (X - 1, Y + i); yield return (X + Size, Y + i);
        }
    }
}

/// <summary>Fertige Karte. Reine Daten, kennt weder Godot noch den Spielzustand.</summary>
public sealed class MapData(int width, int height, int seed, Biome biome)
{
    public readonly int Width = width, Height = height, Seed = seed;
    public readonly Terrain[] Cells = new Terrain[width * height];
    /// <summary>Biom der Startstadt. Was an einer bestimmten Stelle gilt, sagt BiomeAt.</summary>
    public readonly Biome Biome = biome;
    /// <summary>Biome, die auf dieser Karte vorkommen. Eintrag 0 ist immer Biome.</summary>
    public readonly List<Biome> Palette = [biome];
    /// <summary>Je Feld die Nummer in Palette. Der Generator lässt bisher überall 0, gemischt wird noch nicht.</summary>
    public readonly byte[] BiomeCells = new byte[width * height];
    /// <summary>Die erste Stadt ist die Startstadt, danach nach Entfernung von ihr.</summary>
    public readonly List<CitySite> Cities = new();
    public readonly List<CoalField> Coal = new();
    /// <summary>Ecke des freien Platzes (3 x 3 Felder), auf dem die Figur anfängt.</summary>
    public (int X, int Y) Start { get; internal set; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public Terrain this[int x, int y]
    {
        get => Cells[y * Width + x];
        set => Cells[y * Width + x] = value;
    }

    public Biome BiomeAt(int x, int y) => Palette[BiomeCells[y * Width + x]];

    public bool InCity(int x, int y)
    {
        foreach (var c in Cities) if (c.Contains(x, y)) return true;
        return false;
    }

    // Was das Gelände erlaubt. Nur hier ändern, Generator und Prüfung richten sich danach.
    public static bool Walkable(Terrain t) => t is not (Terrain.Water or Terrain.Rock);
    /// <summary>Gebäude. Wald zählt als gesperrt, Fällen kann später dazukommen.</summary>
    public static bool Buildable(Terrain t) => t is Terrain.Meadow or Terrain.Coal or Terrain.Road or Terrain.Iron or Terrain.Copper or Terrain.Lithium or Terrain.Quartz or Terrain.Oil;
    /// <summary>Kabel und Bänder dürfen zusätzlich über Brücken.</summary>
    public static bool Connectable(Terrain t) => Buildable(t) || t == Terrain.Bridge;

    /// <summary>Fingerabdruck. Gleicher Seed und gleiches Biom müssen immer denselben Wert ergeben.</summary>
    public ulong Fingerprint()
    {
        ulong h = 14695981039346656037;
        void Add(int v) { h = (h ^ (uint)v) * 1099511628211; }
        Add(Width); Add(Height); Add(Start.X); Add(Start.Y);
        foreach (var c in Cities) { Add(c.X); Add(c.Y); Add(c.Size); }
        foreach (var t in Cells) Add((int)t);
        if (Palette.Count > 1) foreach (byte b in BiomeCells) Add(b); // Karten mit einem Biom behalten ihren alten Wert
        return h;
    }
}
