namespace Fabrik.Sim;

/// <summary>
/// Was für jede Karte gilt, egal in welchem Biom. Längen in Feldern.
/// Zum Vergleich: Die Figur läuft 5 Felder pro Sekunde, auf den Bildschirm passen etwa 36 x 25 Felder.
/// </summary>
public sealed record MapSettings
{
    public int Width { get; init; } = 256;
    public int Height { get; init; } = 256;

    /// <summary>Städte auf der Karte. Die erste ist die Startstadt, weitere liegen weit weg an derselben Straße.</summary>
    public int Cities { get; init; } = 1;
    public int CitySize { get; init; } = 7;
    public int CitySpacing { get; init; } = 80;
    /// <summary>So weit um die Stadt herum bleibt alles frei.</summary>
    public int CityClearing { get; init; } = 7;
    /// <summary>So lang darf das erste Kabel höchstens werden. Mit 120 $ Startgeld reicht es dann für Mine, Kraftwerk und Kabel.</summary>
    public int MaxStartCable { get; init; } = 27;
}
