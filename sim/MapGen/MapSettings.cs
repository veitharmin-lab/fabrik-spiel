namespace Fabrik.Sim;

/// <summary>Beeinflusst bisher nur die Zahl der Städte einer Region.</summary>
public enum Difficulty : byte { Easy, Normal, Hard }

/// <summary>
/// Was für jede Karte gilt, egal in welchem Biom. Längen in Feldern.
/// Zum Vergleich: Die Figur läuft 5 Felder pro Sekunde, auf den Bildschirm passen etwa 36 x 25 Felder.
/// </summary>
public sealed record MapSettings
{
    public const int MinRegionCities = 8, MaxRegionCities = 12;

    /// <summary>
    /// Eine ganze Region: Der Seed lost 8 bis 12 Städte aus, die Schwierigkeit verschiebt die Chancen. Die Karte wächst mit der Zahl der Städte.
    /// Seed, Schwierigkeit und Biom ergeben zusammen immer dieselbe Karte.
    /// </summary>
    public static MapSettings Region(int seed, Difficulty difficulty = Difficulty.Normal)
    {
        // Chancen in Prozent für 8, 9, 10, 11 und 12 Städte
        int[] chances = difficulty switch { Difficulty.Easy => [40, 28, 18, 10, 4], Difficulty.Hard => [4, 10, 18, 28, 40], _ => [20, 20, 20, 20, 20] };
        int roll = (int)(Rng.Mix(Rng.Mix((uint)seed) ^ 0x524547494F4E) % 100), more = 0;
        while (roll >= chances[more]) roll -= chances[more++];
        return WithCities(MinRegionCities + more);
    }

    /// <summary>Region mit genau so vielen Städten.</summary>
    public static MapSettings WithCities(int cities)
    {
        int side = 496 + (cities - MinRegionCities) * 28; // etwa 31000 Felder je Stadt
        return new MapSettings { Cities = cities, Width = side, Height = side };
    }

    public int Width { get; init; } = 384;
    public int Height { get; init; } = 384;

    /// <summary>Städte auf der Karte. Die erste ist die Startstadt, weitere liegen der Reihe nach immer weiter weg.
    /// Was eine Stadt braucht, steht getrennt davon in CityPlans.</summary>
    public int Cities { get; init; } = 4;
    /// <summary>Kantenlänge des Grundstücks je Stadt. Für weitere Städte gilt der letzte Wert.</summary>
    public IReadOnlyList<int> CitySizes { get; init; } = [7, 9, 11, 13, 13, 13, 13, 15];
    public int CitySize(int city) => CitySizes[Math.Min(city, CitySizes.Count - 1)];
    /// <summary>Freier Abstand zwischen zwei Stadträndern.</summary>
    public int CitySpacing { get; init; } = 80;
    /// <summary>So weit sind Stadt 2 und 3 höchstens von der ersten entfernt, denn dort lernt man das Spiel noch. Alle weiteren liegen weiter draußen.</summary>
    public IReadOnlyList<int> NearCities { get; init; } = [105, 135];
    /// <summary>So weit um die Stadt herum bleibt alles frei.</summary>
    public int CityClearing { get; init; } = 7;
    /// <summary>So lang darf das erste Kabel höchstens werden. Mit 120 $ Startgeld reicht es dann für Mine, Kraftwerk und Kabel.</summary>
    public int MaxStartCable { get; init; } = 27;
}
