using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Module und Spiegel als Fläche ziehen. Ein einzelner Klick legt eines hin wie jedes andere Gebäude auch.
public partial class Main
{
    /// <summary>Wohin das, was man in der Hand hält, gehen würde. Fast immer genau unter die Maus, manches rastet beim Nachbarn ein.</summary>
    internal Vector2I Spot
    {
        get
        {
            if (KindOf(Tool) is not { } kind) return Hover;
            var (x, y) = Sim.SnapSpot(kind, Hover.X, Hover.Y);
            return new(x, y);
        }
    }

    Vector2I? _areaFrom;
    /// <summary>Wird gerade eine Fläche gezogen? Ein Klick, bei dem die Maus auf dem Feld bleibt, ist keine.</summary>
    internal bool Dragging => _areaFrom is { } from && (Math.Abs(Hover.X - from.X) > 1 || Math.Abs(Hover.Y - from.Y) > 1) && KindOf(Tool) is { } k && World.IsArea(k);
    internal (Vector2I from, Vector2I to) AreaCorners => (_areaFrom ?? Hover, Hover);

    readonly List<(int x, int y)> _spots = new();
    (EntityKind kind, Vector2I from, Vector2I to, int orders, long tick, World? world) _spotsFor;
    /// <summary>Alle Stellen der gezogenen Fläche, vom Turm nach außen oder ab der ersten Ecke. Neu gerechnet nur, wenn sich etwas geändert haben kann.</summary>
    internal IReadOnlyList<(int x, int y)> AreaSpots
    {
        get
        {
            var (from, to) = AreaCorners;
            if (KindOf(Tool) is not { } kind) return [];
            var now = (kind, from, to, Sim.OrderVersion, Sim.Tick / 10, Sim);
            if (_spotsFor == now) return _spots;
            _spotsFor = now;
            _spots.Clear(); _spots.AddRange(Sim.AreaSpots(kind, from.X, from.Y, to.X, to.Y));
            return _spots;
        }
    }

    void FinishArea()
    {
        if (!_hud.Covers(_mouse)) Hover = WorldView.ToCell(MouseWorld);
        if (KindOf(Tool) is { } kind && _areaFrom is { } from)
        {
            if (!Dragging) { if (Sim.Do(CommandType.Plan, from.X, from.Y, kind) == 0) Sounds.Play(this, "geht_nicht"); }
            else if (Sim.Do(CommandType.PlanArea, from.X, from.Y, kind, c: Math.Clamp(Hover.Y, 0, Sim.Height - 1) * Sim.Width + Math.Clamp(Hover.X, 0, Sim.Width - 1)) == 0 && AreaSpots.Count > 0) _view.Popup(T("zu weit weg"), MouseWorld);
        }
        _areaFrom = null;
    }
}
