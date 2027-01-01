using System.Collections.Generic;

namespace Fabrik.Entwurf;

/// <summary>Ein Wärmespeicher, wie ihn ein Mensch bauen könnte, als Liste von Befehlen. Nur für Prüfungen und Bilder, im Versuch selbst gibt es nichts Fertiges.</summary>
public static class Sample
{
    /// <summary>Ladestation: Reihen aus Erhitzer und Pumpe, rechts ein gemeinsames Rohr hinunter zum Anschluss.</summary>
    public static IEnumerable<Deed> Charger(int plant, int yard, int rows = 4) => Rows(plant, yard, rows, Machine.Heater, 4, Machine.Pump, 10, 16);
    /// <summary>Wärmeübergabe: links kommt die Hitze, erst Dampfkessel, dann Turbine.</summary>
    public static IEnumerable<Deed> Exchanger(int plant, int yard, int rows = 4) => Rows(plant, yard, rows, Machine.Boiler, 20, Machine.Turbine, 26, 16);

    static IEnumerable<Deed> Rows(int plant, int yard, int rows, Machine first, int x1, Machine second, int x2, int spine)
    {
        for (int i = 0; i < rows; i++)
        {
            int y = 2 + i * 5;
            yield return new(0, Act.Build, plant, Yard: yard, X: x1, Y: y, Kind: first);
            yield return new(0, Act.Build, plant, Yard: yard, X: x2, Y: y + (second == Machine.Pump ? 1 : 0), Kind: second);
            yield return new(0, Act.Pipe, plant, Yard: yard, X: spine, Y: y + 1, ToX: x1 < spine ? x1 + 3 : x2 - 1, ToY: y + 1, On: true);
        }
        yield return new(0, Act.Pipe, plant, Yard: yard, X: spine, Y: 3, ToX: spine, ToY: Yard.PortY);
    }

    /// <summary>Speicherfeld: Reihen zu vier Tanks über je einem Rohr.</summary>
    public static IEnumerable<Deed> Field(int plant, int yard, int tanks = 12)
    {
        int[] at = [4, 10, 19, 25];
        for (int i = 0; i < tanks; i++) yield return new(0, Act.Build, plant, Yard: yard, X: at[i % 4], Y: 2 + i / 4 * 7, Kind: Machine.Tank);
        for (int i = 0; i < (tanks + 3) / 4; i++) yield return new(0, Act.Pipe, plant, Yard: yard, X: 5, Y: 5 + i * 7, ToX: 26, ToY: 5 + i * 7, On: true);
        yield return new(0, Act.Pipe, plant, Yard: yard, X: 16, Y: 5, ToX: 16, ToY: Yard.PortY);
    }

    /// <summary>Alles zusammen, genau so stark und so teuer wie der Wärmespeicher im Spiel.</summary>
    public static IEnumerable<Deed> Store(int plant) { foreach (var o in Charger(plant, 0)) yield return o; foreach (var o in Field(plant, 1)) yield return o; foreach (var o in Exchanger(plant, 2)) yield return o; }
}
