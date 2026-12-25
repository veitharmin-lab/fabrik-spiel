using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kamera über der Region: Weiter draußen übernimmt RealmView mit Land, Kontinent und Planet. Beide Kameras zeigen die Region am Übergang
// genau gleich, deshalb merkt man den Wechsel nicht. Hier steht nur, wer gerade fährt.
public partial class Main
{
    RealmView? _realm;
    /// <summary>Die Karten über der Region. null = zu klein dafür, etwa in Prüfläufen.</summary>
    internal RealmView? Realm => _realm;
    /// <summary>Gerade fährt die Kamera der Karten, nicht die der Fabrik.</summary>
    internal bool InRealm { get; private set; }
    /// <summary>Man hat eine offene Landkarte vor sich. Bauen und Laufen in der Fabrik geht dann nicht.</summary>
    internal bool OnMap => InRealm && _realm!.Camera.OverMaps;
    /// <summary>0 = Karte oder Fabrik, 1 = die ganze Weltkugel. Dort oben ist es fast still.</summary>
    internal float Roundness => InRealm ? _realm!.Camera.Round : 0;
    /// <summary>Die Bedienung der Karten bekommt jede Eingabe zuerst. Wahr = verbraucht.</summary>
    internal Func<InputEvent, bool>? BoardInput;

    const float TripSpeed = 4.2f; // so oft das e-fache je Sekunde auf Fahrten zwischen Fabrik und Karten
    bool _trip;
    Layer? _outTo; // dorthin geht die Fahrt, sobald die Karten übernehmen

    bool RealmReady => _realm != null && _region is { Ready: true } && _realm.IsPainted(Layer.Country);
    /// <summary>Tiefer als bis zur ganzen Region geht das Ziel nur, wenn es dort weitergeht.</summary>
    float LowestZoom => FarthestZoom * (RealmReady ? 0.4f : 1);

    /// <summary>Nach dem Laden und nach jeder Reise. Die Karten bleiben beim Reisen dieselben, nur die eigene Region liegt danach woanders.</summary>
    void BeginRealm()
    {
        var regions = Sim.Regions;
        (InRealm, _trip, _outTo) = (false, false, null);
        if (_realm == null)
        {
            AddChild(_below = new CanvasLayer { Layer = -1 }); // hinter der Fabrik und der Region
            _below.AddChild(_realm = new RealmView(regions.HomeSeed, Climates.Of(regions.HomeBiomeId), l => Sim.Realm.MapOf(l), l => Sim.Realm[l]) { Pilot = FlyTo });
        }
        _below.Visible = false;
        var cam = _realm.Camera;
        cam.Region = regions.Active;
        _realm.LetGo();
        if (cam.Screen.X > 0) cam.Follow(cam.RegionKm, cam.Screen / 2); // wer von der Karte aus losgereist ist, steht jetzt wieder unten
    }
    CanvasLayer _below = null!;

    /// <summary>Fährt zu einer offenen Ebene, null = zurück zur Figur in die Fabrik.</summary>
    internal void FlyTo(Layer? layer)
    {
        if (layer is not { } l) { FlyHome(); return; }
        if (!RealmReady) return;
        _realm!.UpdateOpened();
        if (!(_realm.Camera.Opened >= l)) return;
        (_flyTo, _building, _mining) = (null, false, false);
        _realm.LetGo();
        if (InRealm) { _realm.Camera.Show(l); return; }
        (_outTo, _zoomAt, _trip, _zoomGoal) = (l, null, true, LowestZoom);
    }

    /// <summary>Region und Karten, solange noch die Kamera der Fabrik fährt.</summary>
    void ShowBelow(float zoom)
    {
        float farthest = FarthestZoom, share = RealmReady ? 1 - Mathf.SmoothStep(1.02f, 1.5f, zoom / farthest) : 0;
        _region!.Show(zoom, 1 - share);
        _below.Visible = share > 0;
        if (!_region.Ready) return;
        if (share <= 0) { _realm!.Prepare(); return; }
        _realm!.Camera.Resize(ScreenSize);
        var cam = _realm.Camera;
        cam.Follow(cam.RegionKm * farthest / zoom, ToScreen * (_region.MapSize / 2));
        _realm.Step(0, Sim.Tick, Sim.DayTick);
        if (zoom >= farthest * 0.999f) return;
        InRealm = true;
        cam.Enter(cam.RegionKm * farthest / zoom, cam.RegionKm * farthest / _zoomGoal);
        if (_outTo is { } l) cam.Show(l);
        _outTo = null;
    }

    void StepRealm(float delta)
    {
        var cam = _realm!.Camera;
        if (_flyTo != null && cam.GoalKm >= cam.RegionKm) cam.FlyHome(); // etwas in der Fabrik ist das Ziel
        _realm.Step(delta, Sim.Tick, Sim.DayTick);
        float farthest = FarthestZoom, zoom = (float)(farthest * cam.RegionKm / cam.Km);
        _camera.Zoom = new Vector2(zoom, zoom);
        if (cam.Km <= cam.RegionKm)
        {
            // Drin: Ab hier fährt wieder die Kamera der Fabrik, im selben Tempo
            InRealm = false; _trip = true;
            if (_flyTo == null) _zoomGoal = Mathf.Max(farthest, (float)(farthest * cam.RegionKm / cam.GoalKm)); // ohne Ziel denselben Weg zurück, den man gekommen ist
            MoveCamera(Vector2.Zero);
            ShowBelow(zoom);
            return;
        }
        _camera.Position = _region!.MapSize / 2 - (cam.RegionRect.GetCenter() - ScreenSize / 2) / zoom;
        _region.Show(zoom, 0, _realm.RegionShare);
    }

    /// <summary>Zwischen Region und Land geben sich die Anzeigen der Fabrik und der Karte weich die Hand, im Takt der Bilder darunter.</summary>
    void FadeDesks()
    {
        float haze = InRealm && _realm!.Camera.Opened != null ? _realm.Camera.Haze(Layer.Country) : 1;
        _hud.FactoryShare = Mathf.SmoothStep(0.5f, 0.95f, haze);
        if (_board != null) _board.Modulate = new Color(1, 1, 1, !InRealm || _board.Part<BoardOpening>().Busy ? 1 : Mathf.SmoothStep(0.5f, 0.1f, haze)); // der Vorspann einer neuen Ebene blendet selbst
    }

    /// <summary>Eingaben über den Karten. Falsch = Main macht weiter wie sonst.</summary>
    bool OnRealmInput(InputEvent ev)
    {
        if (BoardInput?.Invoke(ev) == true) return true;
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown })
        {
            if (_hud.Covers(_mouse) || _board?.Covers(_mouse) == true) return true; // wie in der Fabrik: Leisten und Tafeln halten das Mausrad auf
            _flyTo = null;
        }
        if (_realm!.Handle(ev)) { if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Middle }) _flyTo = null; return true; }
        return ev is InputEventMouseMotion || ev is InputEventMouse && OnMap; // was über den Karten geschieht, geht die Fabrik nichts an
    }
}
