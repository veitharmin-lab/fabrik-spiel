using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Übergang, wenn eine neue Ebene aufgeht.</summary>
public partial class BoardOpening : BoardPart
{
    public override void Refresh(double delta) { }
    public bool Busy => false; public void Skip() { }
}
