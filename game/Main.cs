using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public enum Tool { None, Belt, Miner, Plant, Cable, Pole, Mill, Plant2, Lab, Furnace, Hall, Turbine, GeneratorWorks, RotorWorks, Turbine2, ElectricFurnace, CellWorks, BatteryWorks, Battery, GridStation, GridTower, Freight,
    GlassFurnace, ModuleWorks, Module, Inverter, SandStore, MirrorWorks, Mirror, SunTower, SiliconFurnace, CrystalPuller, CrystalModule,
    Pipe, Pump, Tank, OilPlant, Column, MotorHall, Coker, Injector, WellPump, ShorePump, Booster, Purifier, Plant3, Splitter, Crossing, Demolish, Mark, Blueprint }

/// <summary>Verbindet Simulation, Eingabe, Kamera und Anzeige.</summary>
public partial class Main : Node2D
{
    public World Sim { get; internal set; } = null!;
    public Tool Tool { get; private set; } = Tool.None;
    public Dir BuildDir { get; private set; } = Dir.East;
    public Vector2I Hover { get; private set; }
    public float Alpha { get; private set; }
    public bool Paused { get; private set; }
    /// <summary>Die Welt steht: Pause, Menü oder eine wichtige Frage.</summary>
    public bool Stopped => Halted || _blocked || Traveling || _hud.MenuOpen;
    /// <summary>Sie steht, bis jemand weiterspielen will: Pause, oder eine Partie im Testlabor hat ihre Zeit erreicht.</summary>
    public bool Halted => Paused || Sim.Tick >= StopAt;

    /// <summary>Mausposition in der Welt, bewegt sich mit der Kamera mit.</summary>
    public Vector2 MouseWorld => GetCanvasTransform().AffineInverse() * _mouse;
    Vector2 _mouse;

    WorldView _view = null!;
    /// <summary>
    /// Was gerade unter dem Mauszeiger liegt. Kohle, die man abbauen könnte, geht vor, auch wenn ein
    /// hohes Gebäude davor sie halb verdeckt.
    /// </summary>
    public Entity? Pointed => IsFar ? _region!.PlatesShown > 0.5f ? _region.CityAt(_mouse, MouseWorld) : null : Sim.CanMine(Hover.X, Hover.Y) && Sim.Player.CanReach(Hover.X, Hover.Y) && Sim.Player.Pocket < CrewRules.PocketSize
        ? null : _view.Pick(MouseWorld) ?? CityAround(Hover);

    /// <summary>Auch zwischen den Häusern zeigt man auf die Stadt.</summary>
    Entity? CityAround(Vector2I c)
    {
        foreach (var city in Sim.Cities)
            if (c.X >= city.X && c.Y >= city.Y && c.X < city.X + city.Layout.Width && c.Y < city.Y + city.Layout.Height) return city;
        return null;
    }
    public Vector2 MouseScreen => _mouse;
    Camera2D _camera = null!;
    double _accumulator;
    Vector2I _lastCell;
    bool _building, _removing, _mining;
    Vector2I? _lastRemoved;
    Vector2 _look; // Kamera gegenüber der Figur verschoben, beim Laufen geht sie zurück

    public override void _Ready()
    {
        Leave = () => GetTree().Quit();
        Restart = () => GetTree().ReloadCurrentScene();
        GetTree().AutoAcceptQuit = false; // erst speichern, dann schließen
        KeepReadable();
        Languages.Use(Fabrik.Sim.Language.German); // auch die Zahlen: 1.840 $ und 7,5 MW
        bool lab = Testlab.Asked; // das Testlabor speichert wie ein gewöhnliches Spiel, nur in eigene Ordner
        bool testing = Testing = OS.GetCmdlineUserArgs().Length > 0 && !lab; // Prüfläufe fassen Spielstand und Einstellungen nie an
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--sprache=") && Languages.Parse(a["--sprache=".Length..]) is { } wanted) Settings.SetLanguage(wanted); // sonst auf Deutsch
        if (testing) GetWindow().Title = T("Kilowatt County, Prüfmodus: Es wird nicht gespeichert");
        else if (!lab) { string mine = ProjectSettings.GlobalizePath("user://einstellungen.cfg"); Settings.TakeOver(mine); Settings.Load(mine); }
        else if (!Testlab.Prepare(this)) { SetProcess(false); SetProcessInput(false); SetProcessUnhandledInput(false); return; }
        Settings.ApplyAll();
        AddChild(Sound = new Soundscape { Main = this }); // klingt schon auf dem Startbildschirm
        if (lab && Testlab.Current == null) { GetWindow().Title = ProjectSettings.GetSetting("application/config/name").AsString(); SetProcess(false); SetProcessInput(false); SetProcessUnhandledInput(false); AddChild(new TestlabScreen { Again = Restart, Play = Restart }); return; }
        var start = testing ? Wanted() : SaveFile.Open();
        if (start.State == SaveFile.State.None && (!testing || Array.Exists(OS.GetCmdlineUserArgs(), a => a.StartsWith("--start"))))
        {
            SetProcess(false); SetProcessInput(false); SetProcessUnhandledInput(false); // noch gibt es keine Welt
            Welcome(start, testing);
            if (testing) AddChild(new DevTools { Main = this });
            return;
        }
        Begin(start.World ?? NewWorld(), start, testing);
        if (testing && !_blocked) AddChild(new DevTools { Main = this });
    }

    void Welcome(SaveFile.Result start, bool testing)
    {
        var before = testing ? [] : SaveFile.LastGames();
        AddChild(new StartScreen { Chosen = w => Begin(w, start, testing), Again = () => Welcome(start, testing), Before = before, Outdated = !testing && before.Length == 0 && SaveFile.Outdated });
    }

    /// <summary>Nach dem Wechsel der Sprache: Alles, was Texte zeigt, entsteht neu, die Welt bleibt dieselbe.</summary>
    internal void Retell() => Callable.From(() => { DropBoard(); Enter(Sim); _hud.OpenMenu(); }).CallDeferred();

    void Begin(World world, SaveFile.Result start, bool testing)
    {
        SetProcess(true); SetProcessInput(true); SetProcessUnhandledInput(true);
        _saving = !testing && start.State is SaveFile.State.None or SaveFile.State.Loaded;
        SetUp(world);
        if (start.State is not (SaveFile.State.None or SaveFile.State.Loaded)) ShowSaveProblem(start.State, mine: !testing);
        if (Testlab.Current is { } game) { StopAt = TestlabNote.StopAt(game); GetWindow().Title = T($"Kilowatt County, Testlabor: {Testlab.NameOf(game)}"); AddChild(new TestlabNote { Main = this }); }
    }
    /// <summary>Bis zu diesem Tick rechnet das Spiel, dann steht es. Nur das Testlabor setzt ihn.</summary>
    internal long StopAt = long.MaxValue;

    /// <summary>Alles, was eine Welt zeigt. Beim Start und nach jeder Reise.</summary>
    void SetUp(World world)
    {
        Sim = world;
        _view = new WorldView { Main = this };
        AddChild(_view);
        if (RegionView.Fits(world)) { AddChild(_region = new RegionView(this, _view)); BeginRealm(); BeginBoard(); }
        _camera = new Camera2D { Position = _view.PositionOf(Sim.Player), Zoom = new Vector2(HomeZoom, HomeZoom) };
        AddChild(_camera);
        _hud = new Hud { Main = this, Layer = 2 }; // über der Bedienung der Landkarten
        AddChild(_hud);
    }
    internal Soundscape Sound { get; private set; } = null!;
    /// <summary>Läuft gerade ein Prüflauf? Dann bleiben Einstellungen und Spielstand unberührt.</summary>
    internal bool Testing { get; private set; }

    /// <summary>Der Stand hinter --laden=. Fehlt er oder ist er unlesbar, kommt dieselbe Frage wie bei einem gewöhnlichen Spielstand, und kein Prüflauf beginnt.</summary>
    static SaveFile.Result Wanted()
    {
        if (Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("--laden=")) is not { } load) return new(SaveFile.State.None);
        string path = load["--laden=".Length..]; var found = SaveFile.Read(path);
        if (found.State == SaveFile.State.None) GD.PrintErr($"Hinter --laden= gibt es keine Datei: {path}");
        return found.State == SaveFile.State.Loaded ? found : new(SaveFile.State.Unreadable);
    }

    /// <summary>Prüfläufe spielen auf der kleinen Wiese, mit --karte=3,bergland auf einer echten Karte (--karte=3,bergland,normal,trocken ohne Wasser), mit --laden=datei.json in einem Spielstand.</summary>
    static World NewWorld()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--solar=") || a == "--playtest=solar") return DevTools.SunWorld(a);
            else if (a.StartsWith("--baender=") || a.StartsWith("--playtest=baender")) return DevTools.BeltWorld();
            else if (a == "--werk" || a.StartsWith("--playtest=werk") || a.StartsWith("--playtest=kontur")) return DevTools.WorkWorld();
            else if (a.StartsWith("--oel=") || a == "--playtest=oel") return DevTools.OilWorld(a.Contains("--oel=") ? a["--oel=".Length..] : "");
            else if (a.StartsWith("--wasser=") || a == "--playtest=wasser") return DevTools.WaterWorld();
            else if (a.StartsWith("--karte=")) { var p = a["--karte=".Length..].Split(','); return World.NewRegion(int.Parse(p[0]), p.Length > 1 ? Biomes.Find(p[1]) : null, p.Length > 2 ? Enum.Parse<Difficulty>(p[2], true) : Difficulty.Normal, wet: !p.Contains("trocken")); }
        return new(64, 40, 7);
    }

    const double SaveEvery = 30; // Sekunden
    bool _saving;
    internal bool Saving { set => _saving = value; } // nur für Prüfläufe
    internal Action Leave = null!, Restart = null!; // Prüfläufe setzen eigene ein
    double _sinceSave;
    Hud _hud = null!;
    /// <summary>Solange ein Problem mit dem Spielstand offen ist, läuft nichts und es wird nichts gespeichert.</summary>
    bool _blocked;

    /// <summary>Das Rechnen blieb schon einmal stehen. Beim zweiten Mal liegt es am Stand selbst, dann hilft nur ein älterer.</summary>
    internal static bool BrokeBefore;

    /// <param name="mine">Nein: Der Stand kam mit --laden=. Dann bleibt alles, was dem Spieler gehört, unberührt</param>
    internal ConfirmationDialog ShowSaveProblem(SaveFile.State state, bool mine = true)
    {
        _blocked = true;
        bool broken = state == SaveFile.State.Broken, again = broken && BrokeBefore, lab = mine && state == SaveFile.State.Unreadable && Testlab.Current != null; // ein neues Spiel gehört nicht in die Partie einer Vorlage
        BrokeBefore |= broken;
        var ask = new ConfirmationDialog { Theme = UiTheme.Shared, Title = T("Spielstand"), CancelButtonText = T("Beenden"), Exclusive = true, DialogCloseOnEscape = false };
        var copy = !mine ? null : state == SaveFile.State.Unreadable ? SaveFile.Backup() : again ? SaveFile.Backup(Sim.Tick - 5 * 60 * World.TicksPerSecond) : null;
        (ask.DialogText, ask.OkButtonText) = state switch
        {
            SaveFile.State.OtherWindow => (T("Das Spiel ist schon in einem anderen Fenster offen.\nZwei Fenster würden sich den Spielstand gegenseitig überschreiben."), T("Nochmal versuchen")),
            SaveFile.State.Busy => (T("Dein Spielstand ist da, lässt sich aber gerade nicht öffnen.\nVielleicht benutzt ihn ein anderes Programm. Es wurde nichts verändert."), T("Nochmal versuchen")),
            SaveFile.State.Broken when copy is { When: var when } => (T($"Im Spiel ist wieder ein Fehler passiert, so kann es nicht weiterrechnen.\nEs gibt eine Sicherung vom {Units.Day(when)}. Der letzte Spielstand bleibt daneben liegen."), T("Sicherung laden")),
            SaveFile.State.Broken when again => (T("Im Spiel ist wieder ein Fehler passiert, so kann es nicht weiterrechnen.\nEine ältere Sicherung gibt es nicht. Fängst du neu an, bleibt der letzte Spielstand daneben liegen."), T("Spielstand neu laden")),
            SaveFile.State.Broken => (T("Im Spiel ist ein Fehler passiert, so kann es nicht weiterrechnen.\nWeiter geht es von da, wo zuletzt gespeichert wurde."), T("Spielstand neu laden")),
            _ when lab && copy == null => (T("Diese Partie lässt sich nicht lesen. Sie ist beschädigt oder stammt aus einer anderen Version.\nDie Datei bleibt liegen. Im Testlabor kannst du die Ausgangslage neu beginnen."), T("Zum Testlabor")),
            _ when copy is { When: var when } => (T($"Dein Spielstand lässt sich nicht lesen. Er ist beschädigt oder stammt aus einer anderen Version.\nEs gibt eine Sicherung vom {Units.Day(when)}. Die kaputte Datei bleibt daneben liegen."), T("Sicherung laden")),
            _ => (T("Dein Spielstand lässt sich nicht lesen. Er ist beschädigt oder stammt aus einer anderen Version.\nFängst du neu an, bleibt die alte Datei daneben liegen."), T("Neues Spiel anfangen")),
        };
        void Again(string? path, bool fresh)
        {
            if (!mine) { _blocked = false; ask.QueueFree(); return; } // weiter auf der kleinen Wiese
            // Geht das nicht, kommt die Frage noch einmal
            if (path == null && lab) Testlab.Close(); else if (path != null) SaveFile.UseBackup(path); else if (fresh && SaveFile.SetAside("defekt")) BrokeBefore = false;
            Restart();
        }
        ask.Confirmed += () => Again(copy?.Path, state == SaveFile.State.Unreadable);
        if (copy != null || again)
        {
            bool fresh = !broken || copy == null; // gibt es eine Sicherung, reicht als zweiter Weg der letzte Stand
            ask.AddButton(lab ? T("Zum Testlabor") : fresh ? T("Neues Spiel anfangen") : T("Spielstand neu laden"), true, "ohne");
            ask.CustomAction += _ => Again(null, fresh);
        }
        ask.Canceled += () => GetTree().Quit();
        AddChild(ask);
        ask.PopupCentered();
        return ask;
    }

    /// <summary>Die Oberfläche schrumpft mit dem Fenster. Kleiner als so wäre die Schrift nicht mehr zu lesen.</summary>
    void KeepReadable()
    {
        var room = DisplayServer.ScreenGetUsableRect().Size - new Vector2I(16, 48); // Platz für Rand und Titelzeile
        if (room.X > 0 && room.Y > 0) GetWindow().MinSize = new Vector2I(1280, 720).Min(room);
    }

    ConfirmationDialog? _closing;
    internal ConfirmationDialog? Closing => _closing;
    internal bool HudCovers(Vector2 at) => _hud.Covers(at);
    internal System.Collections.Generic.IEnumerable<Rect2> HudPanels => _hud.Panels;
    internal Entity? Detail => _hud.Detail;
    internal Route? DetailRoute => _hud.DetailRoute;
    internal void WatchRoute() => _hud.AfterTick(); // nur für Prüfläufe, sonst nach jedem Tick
    internal Rect2 TipRect => _hud.TipRect;
    internal string TipText => _hud.TipText;
    internal void OpenOverview(Overview.Page page) => _hud.OpenOverview(page);
    internal void ToggleContracts() => _hud.ToggleContracts();
    internal void ToggleResearch() => _hud.ToggleResearch();
    internal void ToggleCatalog() => _hud.ToggleCatalog();
    internal Rect2 SlotRect(int slot) => _hud.SlotRect(slot);
    internal bool BarFits => _hud.BarFits;
    internal void LookBy(Vector2 by) => MoveCamera(by);

    /// <summary>Fenster schließen: Lässt sich nicht speichern, wird gefragt, statt den Fortschritt still zu verlieren.</summary>
    internal void Close()
    {
        if (!_saving || SaveFile.Write(Sim)) { Leave(); return; }
        if (_closing == null) ShowCloseProblem();
    }

    internal ConfirmationDialog ShowCloseProblem()
    {
        _blocked = true;
        var ask = _closing = new ConfirmationDialog
        {
            Theme = UiTheme.Shared, Title = T("Speichern ging nicht"), OkButtonText = T("Nochmal versuchen"), CancelButtonText = T("Weiterspielen"), Exclusive = true,
            DialogText = T("Dein Fortschritt seit dem letzten Speichern ist noch nicht gesichert.\nVielleicht ist kein Platz mehr frei, oder ein anderes Programm benutzt gerade den Spielstand."),
        };
        ask.AddButton(T("Ohne Speichern beenden"), true, "beenden");
        void Done() { _closing = null; _blocked = false; ask.QueueFree(); }
        ask.Confirmed += () => { Done(); Close(); };
        ask.Canceled += Done;
        ask.CustomAction += _ => Leave();
        AddChild(ask);
        ask.PopupCentered();
        return ask;
    }

    public bool Save(bool show = false)
    {
        if (!_saving) return false;
        _sinceSave = 0;
        bool ok = SaveFile.Write(Sim);
        if (!ok) _hud.Say(T("Speichern ging nicht"), true); // muss man merken, auch wenn man gerade woanders hinschaut
        else if (show) Tell(T("gespeichert"));
        return ok;
    }

    /// <summary>In der Fabrik steht es an der Maus, auf den Karten oben in der Mitte.</summary>
    void Tell(string text) { if (IsFar) _hud.Say(text); else _view.Popup(text, MouseWorld); }

    /// <summary>Von vorn anfangen. Der alte Spielstand bleibt als Datei daneben liegen.</summary>
    public void NewGame()
    {
        if (!_saving) return;
        if (!Save()) return; // steht schon da
        if (Testlab.Current != null) { Testlab.Close(); _saving = false; Restart(); return; } // die Partie bleibt liegen, es geht zurück zur Auswahl
        if (!SaveFile.SetAside("alt")) { _hud.Say(T("alter Spielstand ist gesperrt"), true); return; }
        _saving = BrokeBefore = false; // im neuen Spiel zählt ein Stillstand wieder als der erste
        Restart();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Close();
    }

    public override void _Process(double delta)
    {
        if ((_sinceSave += delta) >= SaveEvery) Save();
        var walk = Vector2.Zero;
        if (!_hud.MenuOpen)
        {
            if (Settings.Held(Act.Left)) walk.X--;
            if (Settings.Held(Act.Right)) walk.X++;
            if (Settings.Held(Act.Up)) walk.Y--;
            if (Settings.Held(Act.Down)) walk.Y++;
            if (OnMap) { _realm!.Push(walk, delta); walk = Vector2.Zero; } // über der Landkarte schieben dieselben Tasten die Karte
        }
        // Nur Änderungen sind Befehle, sonst käme in jedem Bild einer
        if (((double)walk.X, (double)walk.Y) != (Sim.Player.MoveX, Sim.Player.MoveY)) Sim.Do(CommandType.Walk, (int)walk.X, (int)walk.Y);
        (int, int)? dig = _mining && !IsFar && Tool == Tool.None ? (Hover.X, Hover.Y) : null;
        if (dig != Sim.Player.MineTarget) Sim.Do(dig == null ? CommandType.StopMining : CommandType.Mine, Hover.X, Hover.Y);

        const double step = 1.0 / World.TicksPerSecond;
        if (!Stopped)
        {
            _accumulator = Math.Min(_accumulator + delta, 0.5); // nach Hängern nicht aufholen bis zum Stillstand
            try { while (_accumulator >= step && Sim.Tick < StopAt) { Sim.Step(); _hud.AfterTick(); _accumulator -= step; } }
            catch (Exception e) { GD.PushError($"Rechnen: {e}"); _saving = false; ShowSaveProblem(SaveFile.State.Broken); } // halb Gerechnetes darf den guten Spielstand nicht ersetzen
        }
        Alpha = (float)(_accumulator / step);

        StepCamera((float)delta, walk != Vector2.Zero);
        _hud.OnMap = OnMap;
        FadeDesks();

        Hover = WorldView.ToCell(MouseWorld);
        FitDir();
        if (!IsFar && !_hud.Covers(_mouse)) // hinter den Leisten sieht man nicht, was man baut
        {
            if (_building) DragBuild();
            if (_removing) RemoveAtMouse();
        }
        StepClearing();
        _view.QueueRedraw();
    }

    /// <summary>Blickt zur ersten Stadt, beim nächsten Mal zur nächsten und zuletzt zurück zur Figur.</summary>
    public void ToggleCityView()
    {
        int next = 0;
        for (int i = 0; i < Sim.Cities.Count; i++) if (_camera.Position.DistanceTo(CenterOf(Sim.Cities[i])) < WorldView.TileW) next = i + 1;
        if (IsFar) { var goal = CenterOf(Sim.Cities[next % Sim.Cities.Count]); FlyTo(() => goal); return; }
        _look = Vector2.Zero;
        _flyTo = null;
        MoveCamera(next == Sim.Cities.Count ? Vector2.Zero : CenterOf(Sim.Cities[next]) - _view.PositionOf(Sim.Player));
    }

    static Vector2 CenterOf(City c) => new((c.X + c.Layout.Width / 2f) * WorldView.TileW, (c.Y + c.Layout.Height / 2f) * WorldView.TileH);

    public void Select(Tool t)
    {
        Tool = Tool == t ? Tool.None : t; _building = false; _markFrom = _areaFrom = null; if (Tool != Tool.Blueprint) Held = null;
        if (IsFar && Tool != Tool.None) FlyToWork(); // gebaut wird nah dran
    }

    /// <summary>Jedes Gebäude hat ein Werkzeug mit demselben Namen.</summary>
    static readonly EntityKind?[] Kinds = Array.ConvertAll(Enum.GetValues<Tool>(), t => Enum.TryParse<EntityKind>(t.ToString(), out var k) ? k : (EntityKind?)null);
    public static EntityKind? KindOf(Tool t) => Kinds[(int)t];
    static Tool ToolOf(EntityKind k) => (Tool)Math.Max(0, Array.IndexOf(Kinds, k));

    /// <summary>Gebäude in die Hand nehmen, das schon gewählte wieder weglegen.</summary>
    public void SelectSlot(int slot) { if (Sim.Bar[slot] is var k && k != World.Empty && Sim.StateOf(k) == BuildState.Free) Select(ToolOf(Sim.Bar[slot])); }
    /// <summary>In die Hand nehmen, auch wenn es dort schon ist.</summary>
    public void Take(EntityKind k) { Tool = Tool.None; Select(ToolOf(k)); }

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse m) _mouse = m.Position;
        // Loslassen zählt überall, auch über den Leisten, sonst baut die Maus danach weiter
        if (ev is InputEventMouseButton { Pressed: false } up)
        {
            if (up.ButtonIndex == MouseButton.Left) { if (_building && !_hud.Covers(_mouse)) { Hover = WorldView.ToCell(MouseWorld); DragBuild(); } if (_building && Tool == Tool.Pipe && _across is { } into) LayPipe(_lastCell, into, PipeRules.Drawn); _building = _mining = false; if (Tool == Tool.Demolish) FinishClearing(); if (_areaFrom != null) FinishArea(); if (Tool == Tool.Mark) { Hover = WorldView.ToCell(MouseWorld); FinishMarking(); } }
            if (up.ButtonIndex == MouseButton.Right) SetRemoving(false);
        }
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (_blocked || Traveling || InRealm && OnRealmInput(ev) || OnOpening(ev)) return;
        switch (ev)
        {
            case InputEventMouseMotion mm when (mm.ButtonMask & MouseButtonMask.Middle) != 0:
                MoveCamera(-mm.Relative / _camera.Zoom.X);
                break;
            case InputEventMouseButton mb:
                OnMouseButton(mb);
                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                if (key.PhysicalKeycode == Key.Escape) Back();
                else if (!_hud.MenuOpen && Settings.ActOf(key.PhysicalKeycode) is { } act) Do(act);
                break;
        }
    }

    void OnMouseButton(InputEventMouseButton mb)
    {
        if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && _hud.Covers(_mouse)) return; // Fenster und Leisten halten das Mausrad auf
        if (IsFar) { OnFarButton(mb); return; }
        Hover = WorldView.ToCell(MouseWorld);
        FitDir();
        switch (mb.ButtonIndex)
        {
            case MouseButton.WheelUp when mb.Pressed: ZoomBy(1.1f); break;
            case MouseButton.WheelDown when mb.Pressed: ZoomBy(1 / 1.1f); break;
            case MouseButton.Right when mb.Pressed: // mit etwas in der Hand nur weglegen
                if (DropClearing()) break;
                if (Tool != Tool.None) Select(Tool.None); else SetRemoving(true);
                break;
            case MouseButton.Left when mb.Pressed:
                if (Tool == Tool.Demolish) BeginClearing();
                else if (Tool == Tool.Mark) _markFrom = Hover;
                else if (Tool == Tool.Blueprint) PlaceHeld();
                else if (KindOf(Tool) is { } many && World.IsArea(many)) _areaFrom = Spot;
                else if (Tool == Tool.None)
                {
                    if (Pointed is { } on and not (Belt or Crossing))
                    {
                        // Kohle im Rucksack kommt ins Kraftwerk, sonst zeigt der Klick die Werte
                        if (on is Plant p && Sim.Player.Pocket > 0 && Sim.Player.CanReach(p.X, p.Y, p.Size) && p.Coal < p.Spec.Capacity) Use(p);
                        else _hud.ShowDetail(on == _hud.Detail ? null : on);
                        break;
                    }
                    if (Pointed is Belt or Crossing) { _hud.ShowRoute(Pointed, _view.PointsOver(Pointed)); break; }
                    _hud.ShowDetail(null);
                    _mining = true;
                    if (!Sim.CanMine(Hover.X, Hover.Y)) break;
                    bool near = Sim.Player.CanReach(Hover.X, Hover.Y);
                    if (near && Sim.Player.Pocket < CrewRules.PocketSize) break;
                    _view.Popup(near ? T("Rucksack voll") : T("zu weit weg"), MouseWorld);
                    Sounds.Play(this, "geht_nicht");
                }
                else
                {
                    _lastCell = Hover;
                    _building = Tool is Tool.Belt or Tool.Cable or Tool.Pipe;
                    _across = null; _loose = false; _laid.Clear();
                    bool planned = Sim.Do(CommandType.Plan, Spot.X, Spot.Y, KindOf(Tool)!.Value, BuildDir) != 0;
                    if (!planned && !(_building && Sim.At(Spot.X, Spot.Y) != null)) Sounds.Play(this, "geht_nicht"); // Kabel und Bänder darf man an einem Gebäude losziehen
                }
                break;
        }
    }

    /// <summary>Klick mit leerer Hand aufs Kraftwerk: Kohle aus dem Rucksack hineinschaufeln.</summary>
    void Use(Plant p)
    {
        _view.Popup(T($"{Units.Mass(Sim.Do(CommandType.Shovel, p.X, p.Y))} Kohle"), MouseWorld);
        Sounds.PlayAt(this, "schaufeln", _view.PositionOf(Sim.Player));
    }

    /// <summary>Esc: erst das offene Fenster, dann aus der Region zurück zur Figur, dann das Werkzeug, dann das Menü.</summary>
    void Back()
    {
        if ((!ClearingAsks || _hud.ClearingShown) && DropClearing() || _hud.CloseWindow()) return;
        if (IsFar) { FlyHome(); return; }
        if (Tool != Tool.None) Select(Tool.None);
        else _hud.OpenMenu();
    }

    internal void Do(Act a)
    {
        switch (a)
        {
            case >= Act.Slot1 and <= Act.Slot8: SelectSlot(a - Act.Slot1); break;
            case Act.Catalog: _hud.ToggleCatalog(); break;
            case Act.Demolish: Select(Tool.Demolish); break;
            case Act.Blueprint: StartMarking(); break;
            case Act.Save: Save(true); break;
            case Act.City: ToggleCityView(); break;
            case Act.Helpers: SendHelpers(); break;
            case Act.Rotate: BuildDir = BuildDir.Next(); break;
            case Act.Upgrades: _hud.ToggleUpgrades(); break;
            case Act.Contracts: _hud.ToggleContracts(); break;
            case Act.Research: _hud.ToggleResearch(); break;
            case Act.PutAway: Select(Tool.None); break;
            case Act.NextView: _hud.NextView(); break;
            case Act.NextBar: _hud.NextSet(); break;
            case Act.Lexicon: _hud.ToggleLexicon(); break;
            case Act.Pause: Paused = !Paused; break;
        }
    }

    /// <summary>Liegt das Feld hinter einer Leiste? Was man dort baut, sähe man nicht.</summary>
    bool BehindBar(Vector2I cell) => cell != Hover && _hud.Covers(GetCanvasTransform() * WorldView.CellCenter(cell.X, cell.Y));

    /// <summary>
    /// Band oder Kabel ziehen: Feld für Feld zum Mauszeiger, die Richtung folgt der Bewegung.
    /// Hinter den Leisten entsteht dabei nichts.
    /// </summary>
    void DragBuild()
    {
        if (Tool == Tool.Pipe) { DragPipe(); return; }
        while (_building && _lastCell != Hover)
        {
            var d = Hover - _lastCell;
            Dir dir = Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X > 0 ? Dir.East : Dir.West) : (d.Y > 0 ? Dir.South : Dir.North);
            if (Tool == Tool.Cable)
            {
                _lastCell += new Vector2I(dir.Dx(), dir.Dy());
                if (!BehindBar(_lastCell)) Sim.Do(CommandType.Plan, _lastCell.X, _lastCell.Y, EntityKind.Cable, dir);
                continue;
            }
            if (_laid.TryPeek(out var laid) && _lastCell == laid.At + new Vector2I(laid.Way.Dx(), laid.Way.Dy()) && dir == laid.Way.Opposite() && TakeBack(laid))
            {
                _laid.Pop(); (_lastCell, _across) = (laid.At, laid.Way); // wieder auf dem Band, und noch ist nichts entschieden
                continue;
            }
            if (_across is { } way)
            {
                _across = null;
                if (d.X * way.Dx() + d.Y * way.Dy() > 0) dir = way; // das Ziel liegt dahinter, auch schräg: erst einmal hinüber
                if (dir == way.Opposite()) { _lastCell += new Vector2I(dir.Dx(), dir.Dy()); continue; } // zurückgezogen heißt: doch nicht
                if (dir == way && !GoesOn(_lastCell, way)) { _lastCell += new Vector2I(way.Dx(), way.Dy()); continue; } // dahinter ist Schluss, dann mündet es ein
                if (dir == way) { if (!LayBridge(_lastCell, way)) return; BuildDir = way; _lastCell += new Vector2I(way.Dx(), way.Dy()); LayBelt(_lastCell, way); continue; }
            }
            BuildDir = dir;
            if (!BehindBar(_lastCell) && (Sim.At(_lastCell.X, _lastCell.Y) is Belt || Sim.OrderOn(EntityKind.Belt, _lastCell.X, _lastCell.Y) != null)) Sim.Do(CommandType.Plan, _lastCell.X, _lastCell.Y, EntityKind.Belt, dir);
            _lastCell += new Vector2I(dir.Dx(), dir.Dy());
            LayBelt(_lastCell, dir);
        }
    }

    /// <summary>Ein Band beim Ziehen. Bestehende nur anschließen, nicht umdrehen: Läuft hier eins quer hindurch, entscheidet der nächste Schritt.</summary>
    void LayBelt(Vector2I at, Dir dir)
    {
        if (BehindBar(at)) return;
        if (Sim.BridgeFor(at.X, at.Y, dir) != null) _across = dir;
        else if (Sim.At(at.X, at.Y) == null && Sim.OrderOn(EntityKind.Belt, at.X, at.Y) == null) Sim.Do(CommandType.Plan, at.X, at.Y, EntityKind.Belt, dir);
    }

    /// <summary>Quer über ein Band hinweggezogen: Aus dem Feld wird eine Brücke.</summary>
    /// <returns>Falsch, wenn das Geld nicht reicht. Dann hört das Band davor auf, statt das andere zu durchtrennen</returns>
    bool LayBridge(Vector2I at, Dir way)
    {
        if (Sim.BridgeFor(at.X, at.Y, way) is not { } lies) return true;
        long missing = Sim.MissingFor(EntityKind.Crossing, at.X, at.Y);
        if (missing > 0) { _view.Popup(T($"Brücke, es fehlen {missing:N0} $"), WorldView.CellCenter(at.X, at.Y)); _building = false; return false; }
        var behind = at + new Vector2I(way.Dx(), way.Dy()); var (over, under) = Crossing.WaysOf(lies);
        _laid.Push(new(at, way, way.Dy() == 0 ? under : over, Sim.At(behind.X, behind.Y) == null && Sim.OrderOn(EntityKind.Belt, behind.X, behind.Y) == null));
        Sim.Do(CommandType.Plan, at.X, at.Y, EntityKind.Crossing, lies);
        return true;
    }

    /// <summary>Eine Brücke aus diesem Zug. Fresh: Das Feld dahinter war leer, dort liegt also nur das eben gezogene Band.</summary>
    readonly record struct Laid(Vector2I At, Dir Way, Dir Lies, bool Fresh);
    readonly Stack<Laid> _laid = new();

    /// <summary>Ein Feld zu weit gezogen und wieder zurück: Aus der Brücke wird wieder das Band, das vorher dort lag.</summary>
    bool TakeBack(Laid b)
    {
        bool planned = Sim.OrderOn(EntityKind.Crossing, b.At.X, b.At.Y) is { Kind: EntityKind.Crossing };
        if (!planned && !(Sim.At(b.At.X, b.At.Y) is Crossing && Sim.Player.CanReach(b.At.X, b.At.Y))) return false;
        if (b.Fresh) Away(b.At + new Vector2I(b.Way.Dx(), b.Way.Dy()), EntityKind.Belt);
        Away(b.At, EntityKind.Crossing);
        if (Sim.At(b.At.X, b.At.Y) == null) Sim.Do(CommandType.Plan, b.At.X, b.At.Y, EntityKind.Belt, b.Lies);
        return true;

        void Away(Vector2I at, EntityKind k)
        {
            if (Sim.OrderOn(k, at.X, at.Y) is { } o && o.Kind == k) Sim.Do(CommandType.Cancel, at.X, at.Y);
            else if (Sim.At(at.X, at.Y)?.Kind == k) Sim.Do(CommandType.Remove, at.X, at.Y);
        }
    }

    /// <summary>Kommt ein Band in dieser Richtung hinter dem Feld weiter? Sonst führte die Brücke gegen eine Wand.</summary>
    bool GoesOn(Vector2I at, Dir way) => Sim.GoesOn(at.X + way.Dx(), at.Y + way.Dy(), way);
    /// <summary>Man zieht gerade quer auf ein Band, und weiterziehen gäbe eine Brücke.</summary>
    internal bool Bridging => Across is { } way && GoesOn(Hover, way);

    (Vector2I, EntityKind)? _fitted;
    /// <summary>Ein Splitter oder eine Brücke in der Hand dreht sich auf jedem Feld so, wie die Bänder dort laufen. Mit R dreht man sie danach anders.</summary>
    void FitDir()
    {
        if (KindOf(Tool) is not { } k || !World.IsJunction(k)) { _fitted = null; return; }
        if (_fitted == (Spot, k)) return;
        _fitted = (Spot, k);
        if (Sim.FittingDir(k, Spot.X, Spot.Y) is { } dir) BuildDir = dir;
    }

    /// <summary>In dieser Richtung auf ein querliegendes Rohr oder Band gezogen. Erst der nächste Schritt entscheidet: geradeaus wird es eine Brücke, sonst verbindet es sich.</summary>
    Dir? _across;
    /// <summary>Man zieht gerade quer auf ein liegendes Rohr oder Band und hat noch nicht gesagt, ob es hinein oder darüber geht.</summary>
    internal Dir? Across => _building ? _across : null;
    internal bool Laying => _building; // nur für Prüfläufe
    /// <summary>Die Maus war gerade hinter einer Leiste oder außer Sicht, dort ist nichts entstanden. Danach fängt die Leitung neu an, statt sich an etwas zu hängen, das man nicht sah.</summary>
    bool _loose;

    /// <summary>Rohr ziehen: Es verbindet sich nur, wo man hineinzieht. Kämen zwei Stoffe zusammen, hört es davor auf.</summary>
    void DragPipe()
    {
        while (_building && _lastCell != Hover)
        {
            var d = Hover - _lastCell;
            Dir dir = Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X > 0 ? Dir.East : Dir.West) : (d.Y > 0 ? Dir.South : Dir.North);
            if (_across is { } way)
            {
                _across = null;
                if (d.X * way.Dx() + d.Y * way.Dy() > 0) dir = way; // das Ziel liegt dahinter, auch schräg: erst einmal hinüber
                if (dir == way.Opposite()) { _lastCell += new Vector2I(dir.Dx(), dir.Dy()); continue; } // zurückgezogen heißt: doch nicht
                if (!LayPipe(_lastCell, way, dir == way ? PipeRules.Crossed : PipeRules.Drawn)) return;
            }
            _lastCell += new Vector2I(dir.Dx(), dir.Dy());
            if (Sim.LiesAcross(_lastCell.X, _lastCell.Y, dir)) { _across = dir; continue; }
            if (!LayPipe(_lastCell, dir, PipeRules.Drawn)) return;
        }
    }

    /// <returns>Falsch, wenn es hier nicht weitergeht: etwas steht im Weg, oder zwei Stoffe würden sich mischen</returns>
    bool LayPipe(Vector2I at, Dir dir, int how)
    {
        if (BehindBar(at) || !Sim.InSight(at.X + 0.5, at.Y + 0.5)) { _loose = true; return true; }
        if (_loose)
        {
            if (Sim.PipeAt(at.X, at.Y) != null || Sim.OrderOn(EntityKind.Pipe, at.X, at.Y) != null) return true;
            (_loose, how) = (false, PipeRules.Single);
        }
        if (!Sim.FitsPlan(EntityKind.Pipe, at.X, at.Y)) // hier endet die Leitung, sonst bliebe hinter dem Hindernis eine Lücke, die man nicht sieht
        {
            if (_view.Blocks(at.X, at.Y) is { } what) _view.Popup(T($"{what} im Weg"), WorldView.CellCenter(at.X, at.Y));
            _building = false;
            return false;
        }
        if (Sim.PipeClash(at.X, at.Y, dir, how) is { } clash)
        {
            _view.Popup(_view.ClashText(at.X, at.Y, clash, from: dir.Opposite()), WorldView.CellCenter(at.X, at.Y));
            _building = false;
            return false;
        }
        Sim.Do(CommandType.Plan, at.X, at.Y, EntityKind.Pipe, dir, how);
        return true;
    }

    void SendHelpers()
    {
        if (IsFar) return;
        bool sent = Sim.Do(CommandType.SendHelpers, (int)(MouseWorld.X / WorldView.TileW * Command.Fine), (int)(MouseWorld.Y / WorldView.TileH * Command.Fine)) != 0;
        _view.Popup(sent ? (Sim.Post == null ? T("folgt mir") : T("hierher")) : Sim.HelperLevel == 0 ? T("noch kein Gehilfe") : T("außer Sicht"), MouseWorld);
    }

    internal WorldView View => _view;
    internal void MoneyBack() => _hud.MoneyBack();
}
