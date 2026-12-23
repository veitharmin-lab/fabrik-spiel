namespace Fabrik.Sim;

/// <summary>
/// Was für jede Karte gilt, egal in welchem Biom. Längen in Feldern.
/// Zum Vergleich: Die Figur läuft 5 Felder pro Sekunde, auf den Bildschirm passen etwa 36 x 25 Felder.
/// </summary>
public sealed record MapSettings
{
    public int Width { get; init; } = 384;
    public int Height { get; init; } = 384;

    /// <summary>Städte auf der Karte. Die erste ist die Startstadt, weitere liegen der Reihe nach immer weiter weg.
    /// Was eine Stadt braucht, steht getrennt davon in CityPlans.</summary>
    public int Cities { get; init; } = 4;
    /// <summary>Kantenlänge des Grundstücks je Stadt. Für weitere Städte gilt der letzte Wert.</summary>
    public IReadOnlyList<int> CitySizes { get; init; } = [7, 9, 11, 13];
    public int CitySize(int city) => CitySizes[Math.Min(city, CitySizes.Count - 1)];
    /// <summary>Freier Abstand zwischen zwei Stadträndern.</summary>
    public int CitySpacing { get; init; } = 80;
    /// <summary>So weit um die Stadt herum bleibt alles frei.</summary>
    public int CityClearing { get; init; } = 7;
    /// <summary>So lang darf das erste Kabel höchstens werden. Mit 120 $ Startgeld reicht es dann für Mine, Kraftwerk und Kabel.</summary>
    public int MaxStartCable { get; init; } = 27;
}
