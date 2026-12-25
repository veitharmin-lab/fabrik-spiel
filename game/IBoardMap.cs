using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Was die Bedienung (game/Board*.cs) vom gezeichneten Kartenbild (game/Realm*.cs) braucht. Alle Punkte sind Bildschirmpunkte des Fensters.
/// So kennen sich beide Seiten nur über diese Datei.
/// </summary>
public interface IBoardMap
{
    /// <summary>Die Ebene, die man gerade vor sich hat, null = Fabrik oder Region.</summary>
    Layer? Active { get; }
    /// <summary>Feld unter diesem Punkt, -1 = keins (daneben, Nebel, Rückseite der Kugel).</summary>
    int CellAt(Vector2 point);
    /// <summary>Mitte des Felds.</summary>
    Vector2 PointOf(int cell);
    /// <summary>Liegt das Feld gerade vorn und im Bild?</summary>
    bool InView(int cell);
    /// <summary>Wie weit das Feld zum Betrachter zeigt: 1 = genau nach vorn, unter 0 = Rückseite der Kugel. Auf flachen Karten immer 1.</summary>
    float FrontOf(int cell);
    /// <summary>Breite eines Felds in Bildschirmpunkten, an der Stelle in der Mitte.</summary>
    float CellSize { get; }

    /// <summary>Färbt die Karte für das Werk in der Hand ein: je Feld -1 = geht nicht, 0 bis 3 = geht, vom schlechtesten zum besten Platz. null = normal.</summary>
    void Tint(sbyte[]? steps);
    /// <summary>Werk unter der Maus mit der Leitung, die gleich mitgebaut würde. lineTo -1 = keine. ok falsch = grau. cell -1 = nichts zeigen.</summary>
    void PreviewStation(StationKind kind, int cell, int lineTo, bool ok);
    /// <summary>Leitung oder Rohr, das gerade gezogen wird. from -1 = nichts zeigen.</summary>
    void PreviewLine(LineKind kind, int from, int to, bool ok);
    /// <summary>Hebt etwas Angeklicktes hervor, -1 = nichts.</summary>
    void Select(int cell);
    /// <summary>Leitung oder Rohr unter diesem Punkt, die nächste zuerst.</summary>
    Line? LineAt(Vector2 point);
    /// <summary>Hebt eine angeklickte Leitung hervor, null = keine.</summary>
    void Select(Line? line);

    /// <summary>Fliegt zu einer Ebene, null = zurück in die Fabrik.</summary>
    void FlyTo(Layer? layer);
    /// <summary>Nicht auf den Nebel über einer neuen Ebene warten: Man darf gleich anfangen, der Rest zieht schneller weg.</summary>
    void Hurry();
    /// <summary>Schiebt den Blick, bis dieses Feld an diesem Punkt des Fensters liegt. Ohne Punkt in die Mitte.</summary>
    void LookAt(int cell, Vector2? point = null);
    /// <summary>So viele Bildschirmpunkte verdecken die Leisten an jedem Rand. So weit lässt sich die Karte dort hereinschieben, und kein Feld bleibt darunter hängen.</summary>
    void Cover(float left, float top, float right, float bottom);
}
