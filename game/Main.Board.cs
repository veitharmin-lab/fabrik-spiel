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
        _board.Part<BoardLayers>().ToFactory = FlyHome;
        _board.Part<BoardMoney>().Open = page => _hud.OpenOverview(page);
        _board.Part<BoardDetails>().Travel = place => _hud.OpenRegions(place);
        _board.Part<BoardDetails>().Research = () => _hud.ToggleResearch(); // das Hud ist nach jeder Reise ein anderes
        // Liegt ein großes Fenster darüber, gehören ihm die Tasten
        BoardInput = ev => !_hud.WindowOpen && _board.Handle(ev);
    }
}
