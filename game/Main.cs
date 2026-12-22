using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public enum Tool { None, Belt, Miner, Smelter, Demolish }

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
    Camera2D _camera = null!;
    double _accumulator;
    Vector2I _lastCell;
    bool _building, _removing, _mining;
    Vector2I? _lastRemoved;
    Vector2 _look; // Kamera gegenüber der Figur verschoben, beim Laufen geht sie zurück

    public override void _Ready()
    {
        // VSync greift nicht auf jedem System, ohne Grenze liefe die Grafikkarte dauerhaft auf Volllast
        float hz = DisplayServer.ScreenGetRefreshRate();
        Engine.MaxFps = hz > 0 ? Mathf.CeilToInt(hz) : 144;
        Sim = new World(64, 40, 7);
        _view = new WorldView { Main = this };
        AddChild(_view);
        _camera = new Camera2D { Position = WorldView.CellCenter(Sim.Width / 2 - 3, Sim.Height / 2) };
        AddChild(_camera);
        AddChild(new Hud { Main = this });
        if (OS.GetCmdlineUserArgs().Length > 0) AddChild(new DevTools { Main = this });
    }

    public override void _Process(double delta)
    {
        var walk = Vector2.Zero;
        if (Input.IsPhysicalKeyPressed(Key.A)) walk.X--;
        if (Input.IsPhysicalKeyPressed(Key.D)) walk.X++;
        if (Input.IsPhysicalKeyPressed(Key.W)) walk.Y--;
        if (Input.IsPhysicalKeyPressed(Key.S)) walk.Y++;
        (Sim.Player.MoveX, Sim.Player.MoveY) = (walk.X, walk.Y);
        Sim.Player.MineTarget = _mining && Tool == Tool.None ? (Hover.X, Hover.Y) : null;

        const double step = 1.0 / World.TicksPerSecond;
        if (!Paused)
        {
            _accumulator = Math.Min(_accumulator + delta, 0.5); // nach Hängern nicht aufholen bis zum Stillstand
            while (_accumulator >= step) { Sim.Step(); _accumulator -= step; }
        }
        Alpha = (float)(_accumulator / step);

        if (walk != Vector2.Zero) _look *= Mathf.Exp(-6 * (float)delta);
        MoveCamera(Vector2.Zero);

        Hover = WorldView.ToCell(MouseWorld);
        if (_building) DragBuild();
        if (_removing) RemoveAtMouse();
        _view.QueueRedraw();
    }

    /// <summary>Blickt zum Markt und beim nächsten Mal zurück zur Figur.</summary>
    public void ToggleMarketView()
    {
        var market = WorldView.CellCenter(Sim.Market.X + 1, Sim.Market.Y + 1);
        bool atMarket = _camera.Position.DistanceTo(market) < WorldView.TileW;
        _look = Vector2.Zero;
        MoveCamera(atMarket ? Vector2.Zero : market - _view.PositionOf(Sim.Player));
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
        Tool.Smelter => EntityKind.Smelter,
        _ => null,
    };

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse m) _mouse = m.Position;
    }

    public override void _UnhandledInput(InputEvent ev)
    {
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
            case MouseButton.Right: SetRemoving(mb.Pressed); break;
            case MouseButton.Left when !mb.Pressed: _building = _mining = false; if (Tool == Tool.Demolish) SetRemoving(false); break;
            case MouseButton.Left:
                if (Tool == Tool.Demolish) SetRemoving(true);
                else if (Tool == Tool.None)
                {
                    _mining = true;
                    if (Sim.HasOre(Hover.X, Hover.Y) && !Sim.Player.CanReach(Hover.X, Hover.Y)) _view.Popup("zu weit weg", MouseWorld);
                }
                else
                {
                    _lastCell = Hover;
                    _building = Tool == Tool.Belt;
                    Sim.TryPlan(KindOf(Tool)!.Value, Hover.X, Hover.Y, BuildDir);
                }
                break;
        }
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
            case Key.Key3: Select(Tool.Smelter); break;
            case Key.X: Select(Tool.Demolish); break;
            case Key.M: ToggleMarketView(); break;
            case Key.F: SendHelpers(); break;
            case Key.R: BuildDir = BuildDir.Next(); break;
            case Key.Escape or Key.Q: Select(Tool.None); break;
            case Key.Space: Paused = !Paused; break;
        }
    }

    /// <summary>Band ziehen: Feld für Feld zum Mauszeiger, die Richtung folgt der Bewegung.</summary>
    void DragBuild()
    {
        while (_lastCell != Hover)
        {
            var d = Hover - _lastCell;
            Dir dir = Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X > 0 ? Dir.East : Dir.West) : (d.Y > 0 ? Dir.South : Dir.North);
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
