using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Wechsel in eine andere Region: Dort gilt eine andere Welt, deshalb entsteht alles neu, was sie zeigt.
public partial class Main
{
    /// <summary>Ab jetzt spielt man in dieser Welt weiter.</summary>
    internal void Enter(World world)
    {
        foreach (var old in new Node?[] { _hud, _region, _view, _camera }) if (old != null) { RemoveChild(old); old.QueueFree(); }
        _region = null;
        (Tool, Held, _markFrom, _lastRemoved) = (Tool.None, null, null, null);
        _building = _removing = _mining = false;
        (_flyTo, _zoomAt, _zoomGoal, _look, _accumulator) = (null, null, HomeZoom, Vector2.Zero, 0);
        SetUp(world);
    }
}
