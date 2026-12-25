using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kamera: fließend von der Fabrik bis zur ganzen Region und zurück. In der Fernsicht wird nur geschaut, nicht gebaut.
public partial class Main
{
    /// <summary>Grenzen der Fabrikansicht. Hinter FarZoom beginnt die Regionsansicht.</summary>
    const float FarZoom = 0.4f, NearZoom = 2.5f, HomeZoom = 0.7f;

    RegionView? _region;
    internal RegionView? Region => _region;
    /// <summary>Man sieht vor allem die Region. Bauen, Abbauen und Schicken geht dann nicht.</summary>
    public bool IsFar => _region is { Share: > 0.5f };
    /// <summary>Die Fabrik ist ganz verdeckt und muss nicht gezeichnet werden.</summary>
    public bool OnlyRegion => _region is { Share: >= 1 };

    internal float CameraZoom => _camera.Zoom.X;
    Vector2 ScreenSize => GetViewport().GetVisibleRect().Size;
    float FarthestZoom => _region is { Ready: true } r ? Mathf.Min(FarZoom, r.FarthestZoom(ScreenSize)) : FarZoom;
    /// <summary>Ganz draußen, für Prüfläufe.</summary>
    internal bool AtFarthest => Mathf.IsEqualApprox(CameraZoom, FarthestZoom);

    /// <summary>Von der Welt auf den Schirm, schon mit der Kamera dieses Bildes. Godot selbst zieht erst etwas später nach.</summary>
    internal Transform2D ToScreen => new(0, _camera.Zoom, 0, ScreenSize / 2 - _camera.Position * _camera.Zoom);

    /// <summary>Ohne Fahrt auf eine Zoomstufe, für Bilder und Prüfläufe. 0 = ganz hinaus.</summary>
    internal void JumpTo(float zoom)
    {
        (_flyTo, _zoomAt, _outTo, InRealm) = (null, null, null, false);
        _zoomGoal = Mathf.Clamp(zoom, FarthestZoom, NearZoom);
        _camera.Zoom = new Vector2(_zoomGoal, _zoomGoal);
    }

    float _zoomGoal = HomeZoom;
    (Vector2 mouse, Vector2 world)? _zoomAt; // beim Hineinzoomen bleibt dieser Ort der Welt unter der Maus
    Vector2 _outAt = new(-1e6f, 0); // Maus beim Rauszoomen. Hat sie sich nicht bewegt, geht es denselben Weg zurück
    Func<Vector2>? _flyTo;

    void ZoomBy(float f)
    {
        if ((_flyTo != null || _outTo != null) && f > 1 == _zoomGoal < CameraZoom) _zoomGoal = CameraZoom; // gegen die Fahrt gedreht: von hier aus zurück
        (_flyTo, _outTo) = (null, null);
        bool far = f < 1 ? _zoomGoal <= FarZoom * 1.01f : _zoomGoal < FarZoom * 0.99f;
        if (far) f *= f; // der Weg hinaus ist lang
        _zoomGoal = Mathf.Clamp(_zoomGoal * f, LowestZoom, NearZoom);
        if (f < 1) _outAt = _mouse;
        if (f < 1 || !far || _mouse.DistanceTo(_outAt) <= 12) _zoomAt = null; // in der Fabrik zur Mitte, damit die Figur im Bild bleibt
        else if (_zoomAt is not { } at || at.mouse.DistanceTo(_mouse) > 2) _zoomAt = (_mouse, ToScreen.AffineInverse() * _mouse);
    }

    /// <summary>Hinfliegen und dabei nah herangehen.</summary>
    internal void FlyTo(Func<Vector2> at)
    {
        (_flyTo, _zoomGoal, _zoomAt, _outTo) = (at, HomeZoom, null, null);
        _realm?.LetGo();
    }

    internal void FlyHome() => FlyTo(() => _view.PositionOf(Sim.Player));

    void StepCamera(float delta, bool walking)
    {
        if (walking && _flyTo != null) _flyTo = () => _view.PositionOf(Sim.Player);
        if (InRealm) { StepRealm(delta); return; }
        _zoomGoal = Mathf.Max(_zoomGoal, LowestZoom); // Fenster kann sich geändert haben
        float old = CameraZoom, zoom = Mathf.Abs(_zoomGoal / old - 1) < 0.002f ? _zoomGoal : old * Mathf.Pow(_zoomGoal / old, 1 - Mathf.Exp(-13 * delta));
        if (_trip) zoom = Mathf.Clamp(zoom, old * Mathf.Exp(-TripSpeed * delta), old * Mathf.Exp(TripSpeed * delta)); // von den Karten her und dorthin ohne Ruck
        if (zoom == _zoomGoal) _trip = false;
        _camera.Zoom = new Vector2(zoom, zoom);
        if (walking) { _look *= Mathf.Exp(-6 * delta); _zoomAt = null; }
        if (_flyTo is { } goal)
        {
            var at = goal();
            var off = (at - _camera.Position) * old * Mathf.Exp(-9 * delta); // Abstand auf dem Schirm schrumpft, während es näher kommt
            bool there = zoom == _zoomGoal && off.Length() < 1;
            _look = at - (there ? Vector2.Zero : off / zoom) - _view.PositionOf(Sim.Player);
            if (there) _flyTo = null;
        }
        else if (_zoomAt is { } hold && zoom != old) _look = hold.world - (hold.mouse - ScreenSize / 2) / zoom - _view.PositionOf(Sim.Player);
        MoveCamera(Vector2.Zero);
        if (_region == null) return;
        bool was = IsFar;
        ShowBelow(zoom);
        if (IsFar && !was) { _building = _mining = false; _markFrom = null; if (_removing) SetRemoving(false); }
    }

    void MoveCamera(Vector2 by)
    {
        var player = _view.PositionOf(Sim.Player);
        var size = new Vector2(Sim.Width * WorldView.TileW, Sim.Height * WorldView.TileH);
        // Weit draußen rückt die Karte in die Mitte, statt dass man am Rand in den Nebel schaut
        var edge = _region == null ? Vector2.Zero : (ScreenSize / 2 / CameraZoom - size * 0.1f).Clamp(Vector2.Zero, size / 2);
        if (by != Vector2.Zero) (_flyTo, _zoomAt) = (null, null);
        var before = _camera.Position;
        var from = by != Vector2.Zero && edge != Vector2.Zero ? before : player + _look; // von dort weiterziehen, wo man wirklich ist
        _camera.Position = (from + by).Clamp(edge, size - edge);
        // Solange die Karte nur zum Anschauen in die Mitte rückt, merkt sich die Kamera, wo sie eigentlich steht: Hineinzoomen führt dorthin zurück
        if (edge == Vector2.Zero || by != Vector2.Zero && _camera.Position != before) _look = _camera.Position - player;
    }

    /// <summary>Maus in der Fernsicht: Rad zoomt, Klick auf eine Stadt zeigt ihre Werte, Doppelklick fliegt hin.</summary>
    void OnFarButton(InputEventMouseButton mb)
    {
        if (!mb.Pressed) return;
        switch (mb.ButtonIndex)
        {
            case MouseButton.WheelUp: ZoomBy(1.1f); break;
            case MouseButton.WheelDown: ZoomBy(1 / 1.1f); break;
            case MouseButton.Left when Pointed is City c:
                if (mb.DoubleClick) { _hud.ShowDetail(null); FlyTo(() => CenterOf(c)); }
                else _hud.ShowDetail(c == _hud.Detail ? null : c);
                break;
            case MouseButton.Left: _hud.ShowDetail(null); break;
        }
    }
}
