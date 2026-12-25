using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Was man in der Hand hat: Karte einfärben, Vorschau, Text an der Maus, bauen und Leitungen ziehen.</summary>
public partial class BoardHand : BoardPart
{
    public override void Refresh(double delta) { }
    public bool Drawing => false; public bool Begin(int cell) => false; public bool End(int cell) => false; public void Use(int cell, Vector2 at) { }
}
