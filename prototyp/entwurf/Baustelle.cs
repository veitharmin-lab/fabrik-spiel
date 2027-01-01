using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Ebenen;
using Fabrik.Sim;
using Godot;
using Probe = Fabrik.Ebenen.Probe;

namespace Fabrik.Entwurf;

/// <summary>Was man in der Hand hat. Jede Ebene hat ihre eigenen Dinge: unten Maschinen, darüber die eigenen Höfe, auf der Landkarte die eigenen Anlagen.</summary>
public readonly record struct Tool(Tool.Kind What, Machine Machine = default, int From = 0, int FromYard = 0)
{
    public enum Kind : byte { None, Machine, Pipe, Clear, Yard, Found, Copy }
    public static readonly Tool None = default;
    public Level Level => What switch { Kind.Found or Kind.Copy => Level.Country, Kind.Yard => Level.Region, _ => Level.Factory };
}

/// <summary>
/// Versuch „Eine Welt 2“: selbst bauen von unten nach oben. Was in der Fabrik steht, wird in der Region ein Element, was in der Region steht, eines der Landkarte. Eigene Szene, eigene Spielstände.
/// Aufruf: godot res://prototyp/entwurf/entwurf.tscn -- [--sprache=en] [--pruefen] [--bilder=ordner]
/// Kamera, Landschaft und Boden kommen aus dem ersten Versuch. Die Ansicht ändert die Welt nur über <see cref="BuildWorld.Do"/>.
/// </summary>
public partial class Baustelle : Node
{
    internal BuildWorld World = null!;
    internal readonly LevelCamera Cam = new();
    internal Pick Sel = Pick.None;
    Pick _hover = Pick.None;
    internal Tool Tool;
    internal int Speed = 1;
    internal readonly Steps Steps = new();
    readonly Dictionary<string, string> _args = new();
    readonly List<EstateView> _views = new();
    readonly List<TownView> _towns = new();
    readonly Dictionary<(int id, bool gives), WireView> _wires = new();
    readonly Dictionary<Climate, Task<World>> _samples = new();
    SolarView _solar = null!;
    CanvasLayer _back = null!, _front = null!;
    Node2D _wireRoot = null!, _estateRoot = null!;
    WireView _cityWire = null!;
    ShaderMaterial _soil = null!;
    CanvasModulate _light = null!;
    Overlay _over = null!;
    MapGhost _mapGhost = null!;
    internal BuildUi Ui = null!;
    RegionCanvas.Shrinker _shrink = null!;
    internal BoardMap Map = null!;
    double _rest, _time;
    internal bool Manual;
    Vector2 _mouse = new(800, 450);
    Vector2? _down, _right;
    bool _dragged;
    (int id, int yard, int x, int y, double px, double py)? _start; // hier hat der Zug mit dem Werkzeug begonnen
    bool? _flat;

    internal static string SavePath => "user://entwurf.json";

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var p = a.TrimStart('-').Split('=', 2); _args[p[0]] = p.Length > 1 ? p[1] : ""; }
        Languages.Use(Languages.Parse(_args.GetValueOrDefault("sprache")) ?? (OS.GetLocaleLanguage() == "de" || _args.ContainsKey("pruefen") ? Fabrik.Sim.Language.German : Fabrik.Sim.Language.English));
        GetWindow().Title = T("Kilowatt County: Versuch „Eine Welt 2“");
        Map = Board.New(Probe.Seed, Layer.Country, Probe.Home, 8000).Map;
        _shrink = new RegionCanvas.Shrinker();
        var painted = RealmPaint.Paint(new PlanetShape(Probe.Seed, Probe.Home), Map, Probe.Seed, _shrink);
        painted.Ground.GenerateMipmaps(); painted.Info.GenerateMipmaps();

        _back = new CanvasLayer { Layer = 0 }; AddChild(_back);
        _back.AddChild(_light = new CanvasModulate());
        _soil = new ShaderMaterial { Shader = GD.Load<Shader>("res://prototyp/ebenen/boden.gdshader") };
        _soil.SetShaderParameter("boden", ImageTexture.CreateFromImage(painted.Ground)); _soil.SetShaderParameter("angaben", ImageTexture.CreateFromImage(painted.Info));
        var ground = new ColorRect { Material = _soil, MouseFilter = Control.MouseFilterEnum.Ignore }; _back.AddChild(ground); ground.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        for (int i = 0; i < Map.Places.Count; i++) { var site = Map.Places[i]; _towns.Add(new TownView(site, () => Sample(site.Climate), i + 1)); }
        _solar = new SolarView(Probe.Solar.X, Probe.Solar.Y);
        _back.AddChild(_wireRoot = new Node2D()); _back.AddChild(_solar); foreach (var t in _towns.OrderBy(t => t.Y)) _back.AddChild(t); _back.AddChild(_estateRoot = new Node2D());
        _wireRoot.AddChild(_cityWire = new WireView((_solar.X, _solar.Y), (_towns[Probe.TownOfSecond].X + 60, _towns[Probe.TownOfSecond].Y + 60)));
        _wireRoot.AddChild(_cityWire2 = new WireView((_solar.X, _solar.Y), (_towns[Probe.TownOfFirst].X, _towns[Probe.TownOfFirst].Y + 70)));

        var mid = new CanvasLayer { Layer = 1 }; AddChild(mid);
        mid.AddChild(_mapGhost = new MapGhost(this)); mid.AddChild(_over = new Overlay { MouseFilter = Control.MouseFilterEnum.Ignore }); _over.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _front = new CanvasLayer { Layer = 5 }; AddChild(_front);
        World = Fresh(); NewUi();

        Cam.Screen = GetViewport().GetVisibleRect().Size;
        Home();
        _ = Sample(Climate.Meadow); // die nächsten Städte schon einmal rechnen
        Frame(0);
        if (_args.ContainsKey("pruefen") || _args.ContainsKey("bilder")) { Manual = true; _ = new BuildProbe(this, _args).Run(); }
    }
    WireView _cityWire2 = null!;

    /// <summary>Eine Musterregion je Landschaft, aus ihr kommen echte Stadtviertel. Rechnet im Hintergrund.</summary>
    World? Sample(Climate climate)
    {
        var biome = Climates.BiomeOf(climate); var key = Climates.Of(biome.Id);
        if (!_samples.TryGetValue(key, out var t)) _samples[key] = t = Task.Run(() => Sim.World.NewRegion(7, biome, Difficulty.Normal));
        return t.IsCompletedSuccessfully ? t.Result : null;
    }
    internal bool TownsReady => _samples.Values.All(t => t.IsCompleted);
    internal void NewUi() { Ui?.QueueFree(); _front.AddChild(Ui = new BuildUi(this)); }

    /// <summary>Gebaut wird auf Land, nicht auf Orten und nicht auf dem Solarfeld.</summary>
    bool Solid(int x, int y) => x >= 1 && y >= 1 && x < Map.Width - 1 && y < Map.Height - 1 && Map.Ground[y * Map.Width + x] is not (Fabrik.Sim.Ground.Sea or Fabrik.Sim.Ground.Lake) && Map.River[y * Map.Width + x] == 0 && (x, y) != Probe.Solar && Map.Places.All(p => Math.Abs(p.X - x) > 1 || Math.Abs(p.Y - y) > 1);

    BuildWorld Fresh() { var w = new BuildWorld { Ground = Solid }; w.Do(new(0, Act.Found, X: Probe.First.X, Y: Probe.First.Y)); w.Run(BuildWorld.TicksPerSecond); return w; }

    // ---- Ablauf ----

    public override void _Process(double delta) { if (Manual) return; Advance(delta); Frame(delta); }

    /// <summary>Lässt Zeit vergehen. Die Geschwindigkeit hängt nur an den Knöpfen oben, nie daran, was man ansieht.</summary>
    internal void Advance(double delta) { for (_rest = Math.Min(_rest + delta * BuildWorld.TicksPerSecond * Speed, 10 + 2 * Speed * BuildWorld.TicksPerSecond / 10.0); _rest >= 1; _rest--) World.Step(); }

    internal void Frame(double delta)
    {
        _time += delta;
        Cam.Screen = GetViewport().GetVisibleRect().Size; Cam.Step(delta);
        if (Tool.What != Tool.Kind.None && Tool.Level != Cam.Level && !Cam.Flying) Hold(Tool.None); // jede Ebene hat ihre eigenen Werkzeuge
        var (sky, glow) = RealmSky.At((float)World.DayTick / BuildWorld.DayTicks);
        _light.Color = sky;
        Match();
        _soil.SetShaderParameter("mitte", new Vector2((float)Cam.X, (float)Cam.Y)); _soil.SetShaderParameter("s", (float)Cam.Scale); _soil.SetShaderParameter("schirm", Cam.Screen);
        var yards = _views.Select(s => new Vector4((float)s.X, (float)s.Y, Site.Width / 2f + 1.5f, Site.Height / 2f + 1.5f)).Append(new Vector4((float)_solar.X, (float)_solar.Y, SolarView.Half.X, SolarView.Half.Y)).ToArray();
        var places = _towns.Select(t => new Vector4((float)t.X, (float)t.Y, TownView.Radius * 1.25f, 0)).ToArray();
        _soil.SetShaderParameter("hof", yards); _soil.SetShaderParameter("hoefe", yards.Length); _soil.SetShaderParameter("ort", places); _soil.SetShaderParameter("orte", places.Length);

        _cityWire.Load = _cityWire2.Load = (float)World.Direct / Math.Max(1, World.Need); _cityWire.Show(Cam); _cityWire2.Show(Cam);
        foreach (var (key, w) in _wires) { var e = World.Find(key.id)!; w.Load = Math.Clamp((key.gives ? e.Load : e.Taken) / 1000f, 0, 1); w.Show(Cam); }
        _solar.Show(Cam);
        for (int i = 0; i < _towns.Count; i++) _towns[i].Show(Cam, _shrink, glow, i is Probe.TownOfFirst or Probe.TownOfSecond && World.Short < World.Need / 2);
        if (!Manual && _down == null) _hover = Ui.Covers(_mouse) || Tool.What != Tool.Kind.None ? Pick.None : At(_mouse);
        var ghost = Ui.Covers(_mouse) && _start == null ? null : Aim();
        foreach (var v in _views)
        {
            v.Ghost = ghost is { } g && g.Deed.Plant == v.Estate.Id ? g : null; v.Copy = Tool.What == Tool.Kind.Yard ? World.Find(Tool.From)?.Site.YardAt(Tool.FromYard) : null;
            v.Show(Cam, World.Tick, _time, sky);
        }
        _mapGhost.Ghost = ghost is { Deed.Type: Act.Found or Act.Copy } ? ghost : null; _mapGhost.QueueRedraw();
        Label(ghost); _over.QueueRedraw();
        Steps.Look(this);
        Ui.Show();
    }

    /// <summary>Zu jeder Anlage der Welt gehört genau eine Ansicht, und Leitungen hat sie, sobald sie etwas leistet.</summary>
    void Match()
    {
        foreach (var v in _views.ToList()) if (World.Find(v.Estate.Id) is { } e && (e.X, e.Y) == (v.Estate.X, v.Estate.Y)) { if (e != v.Estate) v.Use(e); } else { _views.Remove(v); v.QueueFree(); }
        foreach (var e in World.Plants) if (View(e.Id) == null) { var v = new EstateView(e); _views.Add(v); _estateRoot.AddChild(v); }
        foreach (var v in _views)
        {
            bool live = v.Estate.Design.Own.Complete;
            Wire((v.Estate.Id, false), live, () => new WireView((_solar.X, _solar.Y), v.PowerIn));
            Wire((v.Estate.Id, true), live, () => { var t = new[] { Probe.TownOfFirst, Probe.TownOfSecond }.Select(i => _towns[i]).MinBy(t => Math.Pow(t.X - v.X, 2) + Math.Pow(t.Y - v.Y, 2))!; return new WireView(v.PowerOut, (t.X, t.Y + 70)); });
        }
        foreach (var k in _wires.Keys.Where(k => View(k.id) == null).ToList()) { _wires[k].QueueFree(); _wires.Remove(k); }
        if (Sel.What == Pick.Kind.Facility && (World.Find(Sel.Id) is not { } s || !Exists(s, Sel.Path))) Sel = World.Find(Sel.Id) != null ? Sel with { Path = Sel.Path.Up(Math.Min(1, Sel.Path.Depth)) } : Pick.None;

        void Wire((int, bool) key, bool live, Func<WireView> make)
        {
            if (live && !_wires.ContainsKey(key)) { _wires[key] = make(); _wireRoot.AddChild(_wires[key]); } else if (!live && _wires.Remove(key, out var old)) old.QueueFree();
        }
    }
    /// <summary>Ein freier Hof lässt sich auch wählen.</summary>
    static bool Exists(Estate e, PartPath p) => p.Depth < 2 ? p.Depth == 0 || p.Slot(0) < Site.Yards : e.At(p) != null;
    internal EstateView? View(int id) => _views.FirstOrDefault(s => s.Estate.Id == id);
    internal TownView TownOf(int i) => _towns[i];

    // ---- Wählen ----

    internal int Depth => Cam.Level switch { Level.Country => 0, Level.Region => 1, _ => 2 };
    /// <summary>Das gewählte Objekt so, wie man es auf dieser Ebene sieht. Die tiefere Wahl bleibt gemerkt.</summary>
    internal Pick Shown => Sel.What == Pick.Kind.Facility && Sel.Path.Depth > Depth ? Sel with { Path = Sel.Path.Up(Depth) } : Sel;

    internal Pick At(Vector2 at)
    {
        foreach (var v in _views)
        {
            var whole = new Pick(Pick.Kind.Facility, v.Estate.Id);
            if (Cam.Level == Level.Country) { if (Area(whole).Grow(4).HasPoint(at)) return whole; continue; }
            if (Cell(at) is { } c && c.id == v.Estate.Id)
            {
                var yard = PartPath.Whole.Child(c.yard); var y = v.Estate.Site.YardAt(c.yard); int m = y?.MachineAt(c.x, c.y) ?? -1;
                if (m < 0 && y != null) m = y.MachineAt(c.x, c.y + 1); // Maschinen ragen nach hinten hoch
                return whole with { Path = Cam.Level == Level.Factory && m >= 0 ? yard.Child(m) : yard };
            }
            if (Area(whole).HasPoint(at)) return whole;
        }
        for (int i = 0; i < _towns.Count; i++) if (Area(new Pick(Pick.Kind.Town, i)).HasPoint(at)) return new(Pick.Kind.Town, i);
        return Area(new Pick(Pick.Kind.Solar, 0)).HasPoint(at) ? new(Pick.Kind.Solar, 0) : Pick.None;
    }

    /// <summary>Welches Feld welches Hofs liegt hier? Dazu die genaue Stelle im Hof.</summary>
    (int id, int yard, int x, int y, double px, double py)? Cell(Vector2 at)
    {
        var (x, y) = Cam.ToWorld(at);
        foreach (var v in _views) for (int i = 0; i < Site.Yards; i++)
        {
            var (cx, cy) = Site.Corner(i); double px = x - v.Corner.X - cx, py = y - v.Corner.Y - cy;
            if (px >= 0 && py >= 0 && px < Yard.Width && py < Yard.Height) return (v.Estate.Id, i, (int)px, (int)py, px, py);
        }
        return null;
    }

    /// <summary>Mitte und halbe Größe in Feldern der Welt.</summary>
    internal (double x, double y, double w, double h) Place(Pick p)
    {
        float sign = Math.Max(0, Melt.Size(Cam.Scale, 0.42f));
        switch (p.What)
        {
            case Pick.Kind.Facility when View(p.Id) is { } s:
                if (p.Path.Depth == 0) return Cam.Scale < 1.2 && s.Estate.Design.Own.Complete ? (s.X, s.Y, Math.Max(Site.Width / 2.0, 122 * sign), Math.Max(Site.Height / 2.0, 150 * sign)) : (s.X, s.Y, Site.Width / 2.0, Site.Height / 2.0);
                var (cx, cy) = Site.Corner(p.Path.Slot(0)); double x = s.Corner.X + cx, y = s.Corner.Y + cy;
                if (p.Path.Depth > 1 && s.Estate.Site.YardAt(p.Path.Slot(0))?[p.Path.Slot(1)] is { } m) return (x + m.X + m.Size / 2.0, y + m.Y + m.Size / 2.0, m.Size / 2.0, m.Size / 2.0);
                return (x + Yard.Width / 2.0, y + Yard.Height / 2.0, Yard.Width / 2.0, Yard.Height / 2.0);
            case Pick.Kind.Town: double r = Math.Max(TownView.Radius, 290 * sign); return (_towns[p.Id].X, _towns[p.Id].Y, r, r);
            case Pick.Kind.Solar: return (_solar.X, _solar.Y, Math.Max(SolarView.Half.X, 110 * sign), Math.Max(SolarView.Half.Y, 110 * sign));
        }
        return (Cam.X, Cam.Y, 0, 0);
    }
    Rect2 Area(Pick p)
    {
        var (x, y, w, h) = Place(p); double up = p.What == Pick.Kind.Facility && p.Path.Depth >= 2 ? 1.3 : 0;
        Vector2 a = Cam.ToScreen(x - w, y - h - up), b = Cam.ToScreen(x + w, y + h); return new Rect2(a, b - a);
    }

    internal void Choose(Pick p) => Sel = p;

    /// <summary>Fliegt zum gewählten Objekt auf der gewünschten Ebene. Ohne Wahl bleibt die Mitte, wo sie ist.</summary>
    internal void GoTo(Level level)
    {
        var p = Sel; if (p.What == Pick.Kind.Facility) p = p with { Path = p.Path.Up(Math.Min(p.Path.Depth, level == Level.Factory ? 1 : 0)) };
        // In die Fabrik geht es auf einen Hof. Ist keiner gewählt, auf den, an dem man gerade baut, sonst auf den ersten
        if (level == Level.Factory && p.What == Pick.Kind.Facility && p.Path.Depth == 0) p = p with { Path = PartPath.Whole.Child(Nearest(p.Id)) };
        var (x, y, _, _) = Place(p);
        Fly(x, y, level switch { Level.Country => 0.42, Level.Region => p.What == Pick.Kind.Town ? 4 : NearRegion, _ => p.What == Pick.Kind.Facility ? NearYard : 34 }, p.What != Pick.Kind.None);
    }
    int Nearest(int id) { var s = View(id)!; return Enumerable.Range(0, Site.Yards).MinBy(i => { var (cx, cy) = Site.Corner(i); return Math.Abs(s.Corner.X + cx + Yard.Width / 2.0 - Cam.X) + Math.Abs(s.Corner.Y + cy + Yard.Height / 2.0 - Cam.Y); }); }
    /// <summary>So nah, dass ein ganzer Hof zwischen die Tafeln passt, und so, dass ein ganzes Gelände hineinpasst.</summary>
    internal double NearYard => Math.Clamp(0.98 * Math.Min(Ui.Free.Size.X / Yard.Width, Ui.Free.Size.Y * LevelCamera.Slant / Yard.Height), LevelCamera.FactoryFrom + 0.5, 34);
    internal double NearRegion => Math.Clamp(Math.Min(Ui.Free.Size.X / Site.Width, Ui.Free.Size.Y * LevelCamera.Slant / Site.Height), 2.4, 10);

    internal void GoTo(Pick p)
    {
        Sel = p; var (x, y, _, _) = Place(p);
        Fly(x, y, p.What != Pick.Kind.Facility ? 4 : p.Path.Depth switch { 0 => NearRegion, 1 => NearYard, _ => 46 });
    }
    /// <summary>Bringt diese Stelle in die Mitte dessen, was zwischen den Tafeln frei ist.</summary>
    void Fly(double x, double y, double scale, bool free = true) { var (u, v) = free ? Beside(x, y, scale) : (x, y); Cam.FlyTo(u, v, scale); }
    (double x, double y) Beside(double x, double y, double scale) { var off = Ui.Free.GetCenter() - Cam.Screen / 2; return (x - off.X / scale, y - off.Y * LevelCamera.Slant / scale); }
    internal void Home() { var (x, y) = Probe.Middle(Probe.First); var (u, v) = Beside(x, y, 0.36); Cam.JumpTo(u, v, 0.36); }

    // ---- Bauen ----

    internal void Hold(Tool t) { Tool = t; _start = null; _flat = null; }

    /// <summary>Welcher Befehl käme beim Klicken, und ginge er?</summary>
    Ghost? Aim()
    {
        Deed? d = null;
        switch (Tool.What)
        {
            case Tool.Kind.None: return null;
            case Tool.Kind.Found or Tool.Kind.Copy:
                var (x, y) = Cam.ToWorld(_mouse); d = new(World.Tick, Tool.What == Tool.Kind.Copy ? Act.Copy : Act.Found, X: (int)Math.Floor(x / Probe.CellTiles), Y: (int)Math.Floor(y / Probe.CellTiles), From: Tool.From); break;
            case Tool.Kind.Yard: if (Cell(_mouse) is { } lot) d = new(World.Tick, Act.CopyYard, lot.id, Yard: lot.yard, From: Tool.From, FromYard: Tool.FromYard); break;
            case Tool.Kind.Machine:
                if (Cell(_mouse) is not { } c || _start is { } s0 && (s0.id, s0.yard) != (c.id, c.yard)) break;
                int size = MachineSpec.Of(Tool.Machine).Size; int mx = (int)Math.Round(c.px - size / 2.0), my = (int)Math.Round(c.py - size / 2.0);
                if (_start is { } f) { mx = f.x + (int)Math.Round((mx - f.x) / (double)size) * size; my = f.y + (int)Math.Round((my - f.y) / (double)size) * size; } // beim Ziehen Wand an Wand
                d = new(World.Tick, Act.Build, c.id, Yard: c.yard, X: Math.Clamp(mx, 0, Yard.Width - size), Y: Math.Clamp(my, 0, Yard.Height - size), Kind: Tool.Machine); break;
            case Tool.Kind.Pipe or Tool.Kind.Clear:
                var to = Cell(_mouse); var from = _start ?? to; if (from is not { } a) break;
                var b = to is { } t && (t.id, t.yard) == (a.id, a.yard) ? t : Near(a); if (_flat == null && (a.x, a.y) != (b.x, b.y)) _flat = Math.Abs(b.x - a.x) >= Math.Abs(b.y - a.y); else if ((a.x, a.y) == (b.x, b.y)) _flat = null;
                d = new(World.Tick, Tool.What == Tool.Kind.Pipe ? Act.Pipe : Act.Clear, a.id, On: _flat ?? true, Yard: a.yard, X: a.x, Y: a.y, ToX: b.x, ToY: b.y); break;
        }
        return d is { } deed ? new(deed, World.Check(deed)) : null;

        // Außerhalb des Hofs endet der Zug an seinem Rand
        (int id, int yard, int x, int y, double px, double py) Near((int id, int yard, int x, int y, double px, double py) a)
        {
            var (wx, wy) = Cam.ToWorld(_mouse); var v = View(a.id)!; var (cx, cy) = Site.Corner(a.yard);
            return a with { x = Math.Clamp((int)Math.Floor(wx - v.Corner.X - cx), 0, Yard.Width - 1), y = Math.Clamp((int)Math.Floor(wy - v.Corner.Y - cy), 0, Yard.Height - 1) };
        }
    }

    void Press()
    {
        if (Aim() is not { } g) return;
        var c = Cell(_mouse);
        switch (Tool.What)
        {
            case Tool.Kind.Machine: Act1(g); _start = (g.Deed.Plant, g.Deed.Yard, g.Deed.X, g.Deed.Y, 0, 0); break;
            case Tool.Kind.Pipe or Tool.Kind.Clear: _start = c; break;
            default:
                if (!Act1(g)) return;
                if (Tool.What == Tool.Kind.Yard) Sel = new(Pick.Kind.Facility, g.Deed.Plant, PartPath.Whole.Child(g.Deed.Yard)); else Sel = new(Pick.Kind.Facility, World.Plants[^1].Id);
                if (Tool.What == Tool.Kind.Found || World.Check(g.Deed with { X = 1, Y = 1 }) == Hindrance.Money) Hold(Tool.None); // ein leeres Gelände setzt man einmal, eigene Anlagen, solange das Geld reicht
                break;
        }
    }
    void Release() { if (_start != null && Tool.What is Tool.Kind.Pipe or Tool.Kind.Clear && Aim() is { } g) Act1(g); _start = null; _flat = null; }

    bool Act1(Ghost g)
    {
        if (World.Do(g.Deed)) return true;
        if (Reason(g) is { } why) Ui.Tell(why);
        return false;
    }
    /// <summary>Warum es nicht geht, in ein paar Worten. Null, wenn es keiner Erklärung bedarf.</summary>
    internal static string? Reason(Ghost g) => g.Why switch
    {
        Hindrance.Money => T("Dafür reicht das Geld nicht"), Hindrance.TooMany => T("Mehr Anlagen gibt es in diesem Versuch nicht"), Hindrance.Outside => g.Deed.Type is Act.Found or Act.Copy ? T("Hier ist kein Bauland") : null,
        Hindrance.Taken => g.Deed.Type switch { Act.Pipe => null, Act.CopyYard => T("Dieser Hof ist schon bebaut"), Act.Found or Act.Copy => T("Hier steht schon etwas"), _ => T("Hier ist kein Platz") }, _ => null,
    };

    // ---- Eingaben ----

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } w: Wheel(w.Position, w.ButtonIndex == MouseButton.WheelUp); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b:
                _mouse = b.Position;
                if (b.Pressed) { _down = b.Position; _dragged = false; if (Tool.What != Tool.Kind.None) Press(); }
                else if (_down != null) { _down = null; if (Tool.What != Tool.Kind.None || _start != null) Release(); else if (!_dragged) Sel = At(b.Position); }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } b:
                if (b.Pressed) { _right = b.Position; _dragged = false; } else if (_right != null) { _right = null; if (!_dragged) { if (Tool.What != Tool.Kind.None) Hold(Tool.None); else Sel = Pick.None; } }
                break;
            case InputEventMouseMotion m:
                _mouse = m.Position;
                if (_down != null && Tool.What != Tool.Kind.None) { if (Tool.What == Tool.Kind.Machine && _start != null && Aim() is { Why: Hindrance.None } g) World.Do(g.Deed); break; }
                if ((_right ?? _down) is { } d && (_dragged || d.DistanceTo(m.Position) > 6)) { if (!_dragged) { _dragged = true; Cam.Drag(m.Position - d); } else Cam.Drag(m.Relative); }
                break;
            case InputEventKey { Pressed: true, Echo: false } k: Key(k.Keycode); break;
            case InputEventPanGesture g: Wheel(g.Position, g.Delta.Y < 0); break;
        }
    }
    public override void _Input(InputEvent e) { if (e is InputEventMouseMotion m) _mouse = m.Position; }

    /// <summary>Hinein geht es zu dem, worauf die Maus zeigt, sonst zum gewählten Objekt. Gibt es beides nicht, zur Stelle unter der Maus.</summary>
    void Wheel(Vector2 at, bool closer)
    {
        (double, double)? hold = null;
        if (closer && Cam.Scale < NearYard)
        {
            var under = At(at); var chosen = Shown;
            bool same = under.What == chosen.What && under.Id == chosen.Id && (under.What != Pick.Kind.Facility || under.Path.Contains(chosen.Path));
            var aim = under.What == Pick.Kind.None || same ? chosen : under;
            if (aim.What != Pick.Kind.None && new Rect2(Vector2.Zero, Cam.Screen).Grow(-20).Intersects(Area(aim).Grow(4)))
            {
                hold = Place(aim) is var (x, y, _, _) ? (x, y) : null;
                if (Sel.What == Pick.Kind.None) Sel = aim;
            }
        }
        Cam.Zoom(closer ? 1.18 : 1 / 1.18, at, hold);
    }

    void Key(Key k)
    {
        switch (k)
        {
            case Godot.Key.Key1: GoTo(Level.Country); break;
            case Godot.Key.Key2: GoTo(Level.Region); break;
            case Godot.Key.Key3: GoTo(Level.Factory); break;
            case Godot.Key.Space: Speed = Speed == 0 ? 1 : 0; break;
            case Godot.Key.R: if (_flat is { } f) _flat = !f; break;
            case Godot.Key.F5: Save(); break;
            case Godot.Key.F9: Load(); break;
            case Godot.Key.Escape: if (Tool.What != Tool.Kind.None) Hold(Tool.None); else Sel = Pick.None; break;
        }
    }

    // ---- Spielstand ----

    internal string Written() => BuildSave.Write(World, new Gaze(Sel.What == Pick.Kind.Facility ? Sel.Id : 0, Sel.Path.ToString(), Cam.X, Cam.Y, Cam.Scale));

    internal bool Save()
    {
        string next = SavePath + "_neu"; // erst daneben schreiben, dann tauschen, damit ein Abbruch nie den letzten Stand zerstört
        using (var f = FileAccess.Open(next, FileAccess.ModeFlags.Write)) { if (f == null) { Ui.Tell(T("Speichern ging nicht")); return false; } f.StoreString(Written()); }
        var err = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(next), ProjectSettings.GlobalizePath(SavePath));
        Ui.Tell(err == Error.Ok ? T("Gespeichert") : T("Speichern ging nicht"));
        return err == Error.Ok;
    }

    internal bool Load()
    {
        if (!FileAccess.FileExists(SavePath)) { Ui.Tell(T("Noch nichts gespeichert")); return false; }
        try { Take(BuildSave.Read(FileAccess.GetFileAsString(SavePath))); } catch (System.IO.InvalidDataException e) { GD.Print(e.Message); Ui.Tell(T("Der Spielstand lässt sich nicht lesen")); return false; }
        Ui.Tell(T("Geladen"));
        return true;
    }

    internal void Take((BuildWorld World, Gaze? Gaze) read)
    {
        World = read.World; World.Ground = Solid; _rest = 0; Hold(Tool.None);
        if (read.Gaze is { } g)
        {
            Cam.JumpTo(g.X, g.Y, g.Zoom);
            Sel = World.Find(g.Facility) is { } f && PartPath.Parse(g.Path) is var path && Exists(f, path) ? new(Pick.Kind.Facility, f.Id, path) : Pick.None;
        }
        Ui.Rebuild();
    }
    internal void Restart() { Take((Fresh(), null)); Steps.Reset(); Sel = Pick.None; Home(); }

    // ---- Beschriftung ----

    internal static readonly Color Warn = Chart.Warning, WarnText = new("ffb37c");

    void Label(Ghost? ghost)
    {
        var all = _over.Labels; all.Clear(); var calm = UiTheme.Text; double s = Cam.Scale;
        _over.Chosen = Tool.What == Tool.Kind.None && Shown is var sel && sel.What != Pick.Kind.None ? Area(sel).Grow(3) : null; _over.Hovered = _hover.What != Pick.Kind.None ? Area(_hover).Grow(3) : null;
        foreach (var v in _views)
        {
            if (!v.Visible) continue; var e = v.Estate;
            if (s < 3)
            {
                var r = Area(new Pick(Pick.Kind.Facility, e.Id));
                all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 20), Names.Of(e), Fault(e), calm, WarnText));
            }
            else if (s < LevelCamera.FactoryFrom) for (int i = 0; i < Site.Yards; i++) if (e.Site.YardAt(i) is { Machines: > 0 } y)
            {
                var path = PartPath.Whole.Child(i); var r = Area(new Pick(Pick.Kind.Facility, e.Id, path)); bool off = !e.Runs(path);
                all.Add(new(new Vector2(r.GetCenter().X, s < 4.5 ? r.End.Y - 8 : r.End.Y - 27), Names.Of(e, path), s < 4.5 ? null : off ? T("abgeschaltet") : Names.Worth(y), calm, off || y.Own == default ? WarnText : UiTheme.Muted, 16));
            }
        }
        if (s < LevelCamera.FactoryFrom)
            for (int i = 0; i < _towns.Count; i++) if (_towns[i].Visible) { var r = Area(new Pick(Pick.Kind.Town, i)); all.Add(new(new Vector2(r.GetCenter().X, Math.Min(r.End.Y + 16, Math.Max(r.End.Y - r.Size.Y * 0.12f, r.Position.Y + 20))), _towns[i].Site.Name, null, new Color(calm, 0.85f), calm, 16)); }
        if (s < 3.6 && _solar.Visible) { var r = Area(new Pick(Pick.Kind.Solar, 0)); all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 16), T("Solarfeld"), null, new Color(calm, 0.85f), calm, 16)); }
        if (Cam.Level == Level.Factory && Tool.What == Tool.Kind.None) foreach (var p in new[] { Sel, _hover }.Distinct()) if (p.What == Pick.Kind.Facility && p.Path.Depth == 2 && World.Find(p.Id) is { } e && e.At(p.Path) != null)
        {
            var r = Area(p); bool joined = e.Site.YardAt(p.Path.Slot(0))!.Joined(p.Path.Slot(1)); all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 22), Names.Of(e, p.Path), e.IsOff(p.Path) ? T("abgeschaltet") : joined ? null : T("nicht angeschlossen"), calm, WarnText));
        }
        if (ghost is { } g && g.Why != Hindrance.None && Reason(g) is { } why) all.Add(new(_mouse + new Vector2(0, 46), why, null, WarnText, WarnText, 16));
    }

    /// <summary>Was die Anlage gegenüber ihrem Bau gerade drückt, in einem Satz, oder null.</summary>
    internal static string? Fault(Estate e)
    {
        if (e.IsOff(PartPath.Whole)) return T("abgeschaltet"); var (now, own) = (e.Ability, e.Design.Own);
        if (now.Charge < own.Charge) return T($"lädt höchstens {now.Charge:#,0} von {own.Charge:#,0} MW");
        if (now.Discharge < own.Discharge) return T($"liefert höchstens {now.Discharge:#,0} von {own.Discharge:#,0} MW");
        return now.Room < own.Room ? T($"fasst nur {Names.Mwh(now.Room)} von {Names.Mwh(own.Room)}") : null;
    }

    /// <summary>Was auf der Landkarte gleich stünde: das Feld und darin das Zeichen der eigenen Anlage.</summary>
    sealed partial class MapGhost : Node2D
    {
        readonly Baustelle _p;
        public Ghost? Ghost;
        public MapGhost(Baustelle p) { _p = p; TextureFilter = TextureFilterEnum.LinearWithMipmaps; }
        public override void _Draw()
        {
            if (Ghost is not { } g) return;
            const int c = Probe.CellTiles; var d = g.Deed; bool good = g.Why == Hindrance.None; var line = good ? new Color(0.97f, 0.95f, 0.88f, 0.9f) : new Color(1, 0.42f, 0.32f, 0.95f);
            Vector2 a = _p.Cam.ToScreen(d.X * c, d.Y * c), b = _p.Cam.ToScreen((d.X + 1) * c, (d.Y + 1) * c); DrawRect(new Rect2(a, b - a), new Color(line, 0.14f)); DrawRect(new Rect2(a, b - a), line, false, 2);
            if (d.Type == Act.Copy && _p.World.Find(d.From) is { } e) { DrawSetTransform((a + b) / 2, 0, Vector2.One * (float)(_p.Cam.Scale / WorldView.TileW)); EstateView.DrawSign(this, EstateView.Look(e.Design), good ? new Color(1, 1, 1, 0.75f) : new Color(1, 0.5f, 0.45f, 0.6f)); }
        }
    }
}
