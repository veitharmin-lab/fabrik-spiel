using System.Collections.Generic;
using Godot;

namespace Fabrik;

// Hängt die Bedienung der Landkarten (BoardUi) ins Spiel: über den Karten und der Fabrik, unter den Knöpfen und Fenstern vom Hud.
public partial class Main
{
    BoardUi? _board;
    internal BoardUi? BoardUi => _board;
    CanvasLayer? _boardLayer;
    /// <summary>Ein Fenster, das fast das ganze Bild füllt, verdeckt die Leisten der Karte nur halb. Sie verschwinden so lange, wie in der Fabrik.</summary>
    internal bool BoardShown { set { if (_boardLayer != null) _boardLayer.Visible = value; } }

    /// <summary>Alle Kästen, die gerade zu sehen sind, in der Fabrik wie über den Landkarten.</summary>
    internal IEnumerable<Rect2> PanelsHere => OnMap && _board != null ? _board.Panels : HudPanels;
    /// <summary>Wo der Zettel des Testlabors liegt.</summary>
    internal Rect2 NoteRect;

    /// <summary>Nach BeginRealm. Bleibt beim Reisen dieselbe, die Welt fragt sie jedes Mal neu ab.</summary>
    void BeginBoard()
    {
        if (_realm == null) return;
        _board?.PutAway();
        _board?.Select(null);
        if (_board != null) return;
        AddChild(_boardLayer = new CanvasLayer { Layer = 1 });
        _boardLayer.AddChild(_board = new BoardUi { World = () => Sim, Map = _realm, Others = () => _hud.OverMap, Note = () => NoteRect });
        _board.Part<BoardLayers>().ToFactory = FlyHome;
        _board.Part<BoardLayers>().ToRegion = () =>
        {
            FlyTo(() => _region!.MapSize / 2);
            _zoomGoal = FarthestZoom;
        };
        _board.Part<BoardMoney>().Open = page => _hud.OpenOverview(page);
        _board.Part<BoardForecast>().Rivals = () => _hud.OpenRivals();
        _board.Part<BoardDetails>().Travel = place => _hud.OpenRegions(place);
        _board.Part<BoardDetails>().Research = () => _hud.ToggleResearch(); // das Hud ist nach jeder Reise ein anderes
        _board.Part<BoardOpening>().Tell = text => _hud.Say(text, true);
        // Liegt ein großes Fenster darüber, gehören ihm die Tasten
        BoardInput = ev => !_hud.WindowOpen && _board.Handle(ev) || ev is InputEventKey { Pressed: true } key && OnlyFactory(key.PhysicalKeycode);
    }

    /// <summary>Nach dem Wechsel der Sprache: BeginBoard baut sie gleich neu auf.</summary>
    void DropBoard()
    {
        if (_boardLayer == null) return;
        RemoveChild(_boardLayer); _boardLayer.QueueFree();
        (_boardLayer, _board) = (null, null);
    }

    /// <summary>Solange eine Ebene aufgeht, gehört ihr jede Eingabe, auch auf dem Weg aus der Fabrik hinaus. Sonst führte Esc gleich wieder zurück.</summary>
    bool OnOpening(InputEvent ev) => !InRealm && _board?.Part<BoardOpening>() is { Busy: true } or { Settling: true } && BoardInput!(ev);

    /// <summary>Tasten, die nur in der Fabrik etwas tun. Über den Karten bringen sie niemanden dorthin zurück, auch nicht, wenn gerade ein Fenster offen ist.</summary>
    static bool OnlyFactory(Key k) => Settings.ActOf(k) is >= Act.Slot1 and <= Act.Slot8 or Act.Demolish or Act.Catalog or Act.Rotate or Act.PutAway or Act.Helpers or Act.Upgrades or Act.Blueprint or Act.NextView or Act.NextBar;
}
