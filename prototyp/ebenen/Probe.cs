using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>Maße und Orte des Versuchs.</summary>
public static class Probe
{
    /// <summary>Ein Feld der Landkarte ist 10 km breit, hier sind das 200 Felder der Fabrik. Im Spiel wären es 2.000, dann läge zwischen zwei Anlagen nur leeres Land.</summary>
    public const int CellTiles = 200;
    public const int Seed = 1;
    public const Climate Home = Climate.Meadow;
    public static readonly Vector2 MapTiles = new(44 * CellTiles, 28 * CellTiles);
    public static readonly Vector2 Tile = new(WorldView.TileW, WorldView.TileH);

    // Karte 1: Speicher 1 liegt zwischen Lindenfeld, Fluss und Küste, Speicher 2 weit weg im Westen
    public static readonly (int X, int Y) First = (22, 22), Second = (12, 15), Solar = (17, 12);
    /// <summary>Diese Orte hängen am Netz und brauchen zusammen den Strom des Landes.</summary>
    public const int TownOfFirst = 0, TownOfSecond = 4;

    /// <summary>Mitte eines Kartenfelds in Feldern der Fabrik.</summary>
    public static (double X, double Y) Middle((int X, int Y) cell) => ((cell.X + 0.5) * CellTiles, (cell.Y + 0.5) * CellTiles);
}
