using Godot;

namespace Fabrik;

// Hängt die Bedienung der Landkarten (BoardUi) ins Spiel: über den Karten und der Fabrik, unter den Knöpfen und Fenstern vom Hud.
public partial class Main
{
    BoardUi? _board;
    internal BoardUi? BoardUi => _board;

    /// <summary>Nach BeginRealm. Bleibt beim Reisen dieselbe, die Welt fragt sie jedes Mal neu ab.</summary>
    void BeginBoard()
    {
        if (_realm == null) return;
        _board?.PutAway();
        _board?.Select(null);
        if (_board != null) return;
        var layer = new CanvasLayer { Layer = 1 };
        AddChild(layer);
        layer.AddChild(_board = new BoardUi { World = () => Sim, Map = _realm, Others = () => _hud.OverMap });
        // Liegt ein großes Fenster darüber, gehören ihm die Tasten
        BoardInput = ev => !_hud.WindowOpen && _board.Handle(ev);
    }
}
