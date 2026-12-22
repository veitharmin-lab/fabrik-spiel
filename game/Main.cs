using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public enum Tool { None, Belt, Miner, Plant, Cable, Demolish }

/// <summary>Verbindet Simulation, Eingabe, Kamera und Anzeige.</summary>
public partial class Main : Node2D
{
    public World Sim { get; internal set; } = null!;
    public Tool Tool { get; private set; } = Tool.None;
    public Dir BuildDir { get; private set; } = Dir.East;
    public Vector2I Hover { get; private set; }
    public float Alpha { get; private set; }
    public bool Paused { get; private set; }

    /// <summary>Mausposition in der Welt, bewegt sich mit der Kamera mit.</summary>
    public Vector2 MouseWorld => GetCanvasTransform().AffineInverse() * _mouse;
    Vector2 _mouse;

    WorldView _view = null!;
    /// <summary>
    /// Was gerade unter dem Mauszeiger liegt. Kohle, die man abbauen könnte, geht vor, auch wenn ein
    /// hohes Gebäude davor sie halb verdeckt.
    /// </summary>
    public Entity? Pointed => Sim.CanMine(Hover.X, Hover.Y) && Sim.Player.CanReach(Hover.X, Hover.Y) && Sim.Player.Pocket < CrewRules.PocketSize
        ? null : _view.Pick(MouseWorld);
    public Vector2 MouseScreen => _mouse;
    Camera2D _camera = null!;
    double _accumulator;
    Vector2I _lastCell;
    bool _building, _removing, _mining;
    Vector2I? _lastRemoved;
    Vector2 _look; // Kamera gegenüber der Figur verschoben, beim Laufen geht sie zurück

    public override void _Ready()
    {
        System.Globalization.CultureInfo.CurrentCulture = new("de-DE"); // 1.840 $ und 7,5 MW
        // VSync greift nicht auf jedem System, ohne Grenze liefe die Grafikkarte dauerhaft auf Volllast
        float hz = DisplayServer.ScreenGetRefreshRate();
        Engine.MaxFps = hz > 0 ? Mathf.CeilToInt(hz) : 144;
        bool testing = OS.GetCmdlineUserArgs().Length > 0; // Prüfläufe fassen den Spielstand nie an
        var start = testing ? new SaveFile.Result(SaveFile.State.None) : SaveFile.Open();
        Sim = start.World ?? NewWorld();
        _saving = !testing && start.State is SaveFile.State.None or SaveFile.State.Loaded;
        _view = new WorldView { Main = this };
        AddChild(_view);
        _camera = new Camera2D { Position = _view.PositionOf(Sim.Player), Zoom = new Vector2(0.7f, 0.7f) };
        AddChild(_camera);
        _hud = new Hud { Main = this };
        AddChild(_hud);
        if (!testing && !_saving) ShowSaveProblem(start.State);
        if (testing) AddChild(new DevTools { Main = this });
    }

    static World NewWorld() => new(64, 40, 7);

    const double SaveEvery = 30; // Sekunden
    bool _saving;
    double _sinceSave;
    Hud _hud = null!;
    /// <summary>Solange ein Problem mit dem Spielstand offen ist, läuft nichts und es wird nichts gespeichert.</summary>
    bool _blocked;

    void ShowSaveProblem(SaveFile.State state)
    {
        _blocked = true;
        var ask = new ConfirmationDialog { Theme = UiTheme.Shared, Title = "Spielstand", CancelButtonText = "Beenden", Exclusive = true, DialogCloseOnEscape = false };
        (ask.DialogText, ask.OkButtonText) = state switch
        {
            SaveFile.State.OtherWindow => ("Das Spiel ist schon in einem anderen Fenster offen.\nZwei Fenster würden sich den Spielstand gegenseitig überschreiben.", "Nochmal versuchen"),
            SaveFile.State.Busy => ("Dein Spielstand ist da, lässt sich aber gerade nicht öffnen.\nVielleicht benutzt ihn ein anderes Programm. Es wurde nichts verändert.", "Nochmal versuchen"),
            _ => ("Dein Spielstand lässt sich nicht lesen. Er ist beschädigt oder stammt aus einer anderen Version.\nFängst du neu an, bleibt die alte Datei daneben liegen.", "Neues Spiel anfangen"),
        };
        ask.Confirmed += () =>
        {
            if (state == SaveFile.State.Unreadable) SaveFile.SetAside("defekt"); // geht das nicht, kommt die Frage noch einmal
            GetTree().ReloadCurrentScene();
        };
        ask.Canceled += () => GetTree().Quit();
        AddChild(ask);
        ask.PopupCentered();
    }

    public void Save(bool show = false)
    {
        if (!_saving) return;
        _sinceSave = 0;
        bool ok = SaveFile.Write(Sim);
        if (show || !ok) _view.Popup(ok ? "gespeichert" : "Speichern ging nicht", MouseWorld);
    }

    /// <summary>Von vorn anfangen. Der alte Spielstand bleibt als Datei daneben liegen.</summary>
    public void NewGame()
    {
        if (!_saving) return;
        Save();
        if (!SaveFile.SetAside("alt")) { _view.Popup("alter Spielstand ist gesperrt", MouseWorld); return; }
        _saving = false;
        GetTree().ReloadCurrentScene();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Save();
    }

    public override void _Process(double delta)
    {
        if ((_sinceSave += delta) >= SaveEvery) Save();
        var walk = Vector2.Zero;
        if (Input.IsPhysicalKeyPressed(Key.A)) walk.X--;
        if (Input.IsPhysicalKeyPressed(Key.D)) walk.X++;
        if (Input.IsPhysicalKeyPressed(Key.W)) walk.Y--;
        if (Input.IsPhysicalKeyPressed(Key.S)) walk.Y++;
        (Sim.Player.MoveX, Sim.Player.MoveY) = (walk.X, walk.Y);
        Sim.Player.MineTarget = _mining && Tool == Tool.None ? (Hover.X, Hover.Y) : null;

        const double step = 1.0 / World.TicksPerSecond;
        if (!Paused && !_blocked)
        {
            _accumulator = Math.Min(_accumulator + delta, 0.5); // nach Hängern nicht aufholen bis zum Stillstand
            while (_accumulator >= step) { Sim.Step(); _accumulator -= step; }
        }
        Alpha = (float)(_accumulator / step);

        if (walk != Vector2.Zero) _look *= Mathf.Exp(-6 * (float)delta);
        MoveCamera(Vector2.Zero);

        Hover = WorldView.ToCell(MouseWorld);
        if (!_hud.Covers(_mouse)) // hinter den Leisten sieht man nicht, was man baut
        {
            if (_building) DragBuild();
            if (_removing) RemoveAtMouse();
        }
        _view.QueueRedraw();
    }

    /// <summary>Blickt zur Stadt und beim nächsten Mal zurück zur Figur.</summary>
    public void ToggleCityView()
    {
        var city = WorldView.CellCenter(Sim.City.X + 3, Sim.City.Y + 3);
        bool atCity = _camera.Position.DistanceTo(city) < WorldView.TileW;
        _look = Vector2.Zero;
        MoveCamera(atCity ? Vector2.Zero : city - _view.PositionOf(Sim.Player));
    }

    void MoveCamera(Vector2 by)
    {
        var player = _view.PositionOf(Sim.Player);
        _camera.Position = (player + _look + by).Clamp(Vector2.Zero, new Vector2(Sim.Width * WorldView.TileW, Sim.Height * WorldView.TileH));
        _look = _camera.Position - player;
    }

    public void Select(Tool t) { Tool = Tool == t ? Tool.None : t; _building = false; }

    public static EntityKind? KindOf(Tool t) => t switch
    {
        Tool.Belt => EntityKind.Belt,
        Tool.Miner => EntityKind.Miner,
        Tool.Plant => EntityKind.Plant,
        Tool.Cable => EntityKind.Cable,
        _ => null,
    };

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse m) _mouse = m.Position;
        // Loslassen zählt überall, auch über den Leisten, sonst baut die Maus danach weiter
        if (ev is InputEventMouseButton { Pressed: false } up)
        {
            if (up.ButtonIndex == MouseButton.Left) { if (_building && !_hud.Covers(_mouse)) { Hover = WorldView.ToCell(MouseWorld); DragBuild(); } _building = _mining = false; if (Tool == Tool.Demolish) SetRemoving(false); }
            if (up.ButtonIndex == MouseButton.Right) SetRemoving(false);
        }
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (_blocked) return;
        switch (ev)
        {
            case InputEventMouseMotion mm when (mm.ButtonMask & MouseButtonMask.Middle) != 0:
                MoveCamera(-mm.Relative / _camera.Zoom.X);
                break;
            case InputEventMouseButton mb:
                OnMouseButton(mb);
                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                OnKey(key.PhysicalKeycode);
                break;
        }
    }

    void OnMouseButton(InputEventMouseButton mb)
    {
        Hover = WorldView.ToCell(MouseWorld);
        switch (mb.ButtonIndex)
        {
            case MouseButton.WheelUp when mb.Pressed: ZoomBy(1.1f); break;
            case MouseButton.WheelDown when mb.Pressed: ZoomBy(1 / 1.1f); break;
            case MouseButton.Right when mb.Pressed: // mit etwas in der Hand nur weglegen
                if (Tool != Tool.None) Select(Tool.None); else SetRemoving(true);
                break;
            case MouseButton.Left when mb.Pressed:
                if (Tool == Tool.Demolish) SetRemoving(true);
                else if (Tool == Tool.None)
                {
                    if (Pointed is { Kind: EntityKind.Plant or EntityKind.Hub } e) { Use(e); break; }
                    _mining = true;
                    if (!Sim.CanMine(Hover.X, Hover.Y)) break;
                    if (!Sim.Player.CanReach(Hover.X, Hover.Y)) _view.Popup("zu weit weg", MouseWorld);
                    else if (Sim.Player.Pocket == CrewRules.PocketSize) _view.Popup("Rucksack voll", MouseWorld);
                }
                else
                {
                    _lastCell = Hover;
                    _building = Tool is Tool.Belt or Tool.Cable;
                    Sim.TryPlan(KindOf(Tool)!.Value, Hover.X, Hover.Y, BuildDir);
                }
                break;
        }
    }

    /// <summary>Klick mit leerer Hand: Kohle aus dem Rucksack abgeben.</summary>
    void Use(Entity e)
    {
        if (!Sim.Player.CanReach(e.X, e.Y, e.Size)) { _view.Popup("zu weit weg", MouseWorld); return; }
        if (Sim.Player.Pocket == 0) { _view.Popup("Rucksack leer", MouseWorld); return; }
        if (e is Plant p) { int n = Sim.Shovel(p); _view.Popup(n > 0 ? $"{n} Kohle" : "Bunker voll", MouseWorld); }
        else if (Sim.SellPocket() is > 0 and var dollars) _view.Popup($"+{dollars} $", MouseWorld);
        else _view.Popup("zu wenig Kohle", MouseWorld);
    }

    void ZoomBy(float f)
    {
        float z = Mathf.Clamp(_camera.Zoom.X * f, 0.4f, 2.5f);
        _camera.Zoom = new Vector2(z, z); // zur Mitte, damit die Figur im Bild bleibt
    }

    void OnKey(Key k)
    {
        switch (k)
        {
            case Key.Key1: Select(Tool.Belt); break;
            case Key.Key2: Select(Tool.Miner); break;
            case Key.Key3: Select(Tool.Plant); break;
            case Key.Key4: Select(Tool.Cable); break;
            case Key.F5: Save(true); break;
            case Key.X: Select(Tool.Demolish); break;
            case Key.M: ToggleCityView(); break;
            case Key.F: SendHelpers(); break;
            case Key.R: BuildDir = BuildDir.Next(); break;
            case Key.Escape or Key.Q: Select(Tool.None); break;
            case Key.Space: Paused = !Paused; break;
        }
    }

    /// <summary>Band oder Kabel ziehen: Feld für Feld zum Mauszeiger, die Richtung folgt der Bewegung.</summary>
    void DragBuild()
    {
        while (_lastCell != Hover)
        {
            var d = Hover - _lastCell;
            Dir dir = Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X > 0 ? Dir.East : Dir.West) : (d.Y > 0 ? Dir.South : Dir.North);
            if (Tool == Tool.Cable)
            {
                _lastCell += new Vector2I(dir.Dx(), dir.Dy());
                Sim.TryPlan(EntityKind.Cable, _lastCell.X, _lastCell.Y, dir);
                continue;
            }
            BuildDir = dir;
            if (Sim.At(_lastCell.X, _lastCell.Y) is Belt || Sim.OrderAt(_lastCell.X, _lastCell.Y) != null) Sim.TryPlan(EntityKind.Belt, _lastCell.X, _lastCell.Y, dir);
            _lastCell += new Vector2I(dir.Dx(), dir.Dy());
            // Bestehende Bänder nur anschließen, nicht umdrehen
            if (Sim.At(_lastCell.X, _lastCell.Y) == null && Sim.OrderAt(_lastCell.X, _lastCell.Y) == null) Sim.TryPlan(EntityKind.Belt, _lastCell.X, _lastCell.Y, dir);
        }
    }

    void SendHelpers()
    {
        bool sent = Sim.SendHelpers(MouseWorld.X / WorldView.TileW, MouseWorld.Y / WorldView.TileH);
        _view.Popup(sent ? (Sim.Post == null ? "folgt mir" : "hierher") : Sim.HelperLevel == 0 ? "noch kein Gehilfe" : "außer Sicht", MouseWorld);
    }

    void SetRemoving(bool on)
    {
        _removing = on;
        _lastRemoved = null;
        // Ein Klick auf schon Vorgemerktes nimmt den Abriss zurück
        if (on && _view.Pick(MouseWorld) is { } e && Sim.OrderAt(e.X, e.Y) is { Type: OrderType.Remove })
        {
            Sim.CancelOrder(e.X, e.Y);
            _removing = false;
        }
    }

    /// <summary>Geplantes sofort streichen, Gebautes zum Abriss vormerken. Je Feld nur einmal, solange die Taste gedrückt ist.</summary>
    void RemoveAtMouse()
    {
        if (_lastRemoved == Hover) return;
        _lastRemoved = Hover;
        if (Sim.OrderAt(Hover.X, Hover.Y) is { Type: not OrderType.Remove }) Sim.CancelOrder(Hover.X, Hover.Y);
        else if (_view.Pick(MouseWorld) is { } e) Sim.TryPlanRemove(e.X, e.Y);
    }
}
