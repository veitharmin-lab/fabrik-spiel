using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>
/// Versuch „eine Welt“: zwei Wärmespeicher in einem Land, stufenlos vom Land bis zur einzelnen Pumpe. Eigene Szene, eigene Spielstände, das Spiel merkt davon nichts.
/// Aufruf: godot res://prototyp/ebenen/ebenen.tscn -- [--sprache=en] [--pruefen] [--bilder=ordner]
/// Die Ansicht ändert die Welt nur über <see cref="LevelWorld.Do(LevelOrder)"/>. Was man ansieht, weiß die Welt nicht.
/// </summary>
public partial class Ebenenprobe : Node
{
    internal LevelWorld World = null!;
    internal readonly LevelCamera Cam = new();
    internal Pick Sel = Pick.None;
    Pick _hover = Pick.None;
    internal int Speed = 1;
    internal readonly Steps Steps = new();
    readonly Dictionary<string, string> _args = new();
    readonly List<FacilityView> _stores = new();
    readonly List<TownView> _towns = new();
    readonly List<WireView> _wires = new();
    readonly Dictionary<Climate, Task<World>> _samples = new();
    SolarView _solar = null!;
    ColorRect _ground = null!;
    ShaderMaterial _soil = null!;
    CanvasModulate _light = null!;
    Overlay _over = null!;
    internal LevelUi Ui = null!;
    RegionCanvas.Shrinker _shrink = null!;
    internal BoardMap Map = null!;
    CanvasLayer _front = null!;
    double _rest, _time;
    internal bool Manual;
    Vector2 _mouse = new(800, 450);
    Vector2? _down;
    bool _dragged;

    internal IReadOnlyList<FacilityView> Stores => _stores;
    internal static string SavePath => "user://ebenenprobe.json";

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var p = a.TrimStart('-').Split('=', 2); _args[p[0]] = p.Length > 1 ? p[1] : ""; }
        Languages.Use(Languages.Parse(_args.GetValueOrDefault("sprache")) ?? (OS.GetLocaleLanguage() == "de" || _args.ContainsKey("pruefen") ? Fabrik.Sim.Language.German : Fabrik.Sim.Language.English));
        GetWindow().Title = T("Kilowatt County: Versuch „Eine Welt“");
        Map = Board.New(Probe.Seed, Layer.Country, Probe.Home, 8000).Map;
        _shrink = new RegionCanvas.Shrinker();
        var painted = RealmPaint.Paint(new PlanetShape(Probe.Seed, Probe.Home), Map, Probe.Seed, _shrink);
        painted.Ground.GenerateMipmaps(); painted.Info.GenerateMipmaps();

        var back = new CanvasLayer { Layer = 0 }; AddChild(back);
        back.AddChild(_light = new CanvasModulate());
        _soil = new ShaderMaterial { Shader = GD.Load<Shader>("res://prototyp/ebenen/boden.gdshader") };
        _soil.SetShaderParameter("boden", ImageTexture.CreateFromImage(painted.Ground)); _soil.SetShaderParameter("angaben", ImageTexture.CreateFromImage(painted.Info));
        back.AddChild(_ground = new ColorRect { Material = _soil, MouseFilter = Control.MouseFilterEnum.Ignore });
        _ground.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        World = Fresh();
        foreach (var f in World.Facilities) _stores.Add(new FacilityView(f));
        for (int i = 0; i < Map.Places.Count; i++) { var site = Map.Places[i]; _towns.Add(new TownView(site, () => Sample(site.Climate), i + 1)); }
        _solar = new SolarView(Probe.Solar.X, Probe.Solar.Y);
        var sun = (_solar.X, _solar.Y);
        foreach (var s in _stores) _wires.Add(new WireView(sun, s.PowerIn));
        _wires.Add(new WireView(_stores[0].PowerOut, (_towns[Probe.TownOfFirst].X, _towns[Probe.TownOfFirst].Y + 70))); _wires.Add(new WireView(_stores[1].PowerOut, (_towns[Probe.TownOfSecond].X + 60, _towns[Probe.TownOfSecond].Y + 60)));
        foreach (var w in _wires) back.AddChild(w);
        back.AddChild(_solar); foreach (var t in _towns.OrderBy(t => t.Y)) back.AddChild(t); foreach (var s in _stores) back.AddChild(s);

        var mid = new CanvasLayer { Layer = 1 }; AddChild(mid);
        mid.AddChild(_over = new Overlay { MouseFilter = Control.MouseFilterEnum.Ignore }); _over.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _front = new CanvasLayer { Layer = 5 }; AddChild(_front);
        NewUi();

        Cam.Screen = GetViewport().GetVisibleRect().Size;
        Cam.JumpTo(Probe.MapTiles.X / 2, Probe.MapTiles.Y / 2, 0);
        _ = Sample(Climate.Meadow); // die nächsten Städte schon einmal rechnen
        Frame(0);
        if (_args.ContainsKey("pruefen") || _args.ContainsKey("bilder")) { Manual = true; _ = new ProbeScript(this, _args).Run(); }
    }

    /// <summary>Eine Musterregion je Landschaft, aus ihr kommen echte Stadtviertel. Rechnet im Hintergrund.</summary>
    World? Sample(Climate climate)
    {
        var biome = Climates.BiomeOf(climate); var key = Climates.Of(biome.Id);
        if (!_samples.TryGetValue(key, out var t)) _samples[key] = t = Task.Run(() => Sim.World.NewRegion(7, biome, Difficulty.Normal));
        return t.IsCompletedSuccessfully ? t.Result : null;
    }
    internal bool TownsReady => _samples.Values.All(t => t.IsCompleted);

    internal void NewUi() { Ui?.QueueFree(); _front.AddChild(Ui = new LevelUi(this)); }

    // ---- Ablauf ----

    public override void _Process(double delta)
    {
        if (Manual) return;
        Advance(delta); Frame(delta);
    }

    /// <summary>Lässt Zeit vergehen. Die Geschwindigkeit hängt nur an den Knöpfen oben, nie daran, was man ansieht.</summary>
    internal void Advance(double delta)
    {
        for (_rest = Math.Min(_rest + delta * LevelWorld.TicksPerSecond * Speed, 10 + 2 * Speed * LevelWorld.TicksPerSecond / 10.0); _rest >= 1; _rest--) World.Step();
    }

    internal void Frame(double delta)
    {
        _time += delta;
        Cam.Screen = GetViewport().GetVisibleRect().Size; Cam.Step(delta);
        var (sky, glow) = RealmSky.At((float)World.DayTick / LevelWorld.DayTicks);
        _light.Color = sky;
        _soil.SetShaderParameter("mitte", new Vector2((float)Cam.X, (float)Cam.Y)); _soil.SetShaderParameter("s", (float)Cam.Scale); _soil.SetShaderParameter("schirm", Cam.Screen);
        var yards = _stores.Select(s => new Vector4((float)s.X, (float)s.Y, s.Facility.Plan.Width / 2f + 1.5f, s.Facility.Plan.Height / 2f + 1.5f)).Append(new Vector4((float)_solar.X, (float)_solar.Y, SolarView.Half.X, SolarView.Half.Y)).ToArray();
        var places = _towns.Select(t => new Vector4((float)t.X, (float)t.Y, TownView.Radius * 1.25f, 0)).ToArray();
        _soil.SetShaderParameter("hof", yards); _soil.SetShaderParameter("hoefe", yards.Length); _soil.SetShaderParameter("ort", places); _soil.SetShaderParameter("orte", places.Length);

        var c = World.Countries[0];
        _wires[0].Load = Part(_stores[0].Facility.Taken, 1000); _wires[1].Load = Part(_stores[1].Facility.Taken, 1000); _wires[2].Load = Part(_stores[0].Facility.Load, 1000); _wires[3].Load = Part(_stores[1].Facility.Load, 1000);
        foreach (var w in _wires) w.Show(Cam);
        _solar.Show(Cam);
        for (int i = 0; i < _towns.Count; i++) _towns[i].Show(Cam, _shrink, glow, i is Probe.TownOfFirst or Probe.TownOfSecond && c.Short < c.Need / 2);
        foreach (var s in _stores) s.Show(Cam, World.Tick, _time, sky);
        if (!Manual && _down == null) _hover = Ui.Covers(_mouse) ? Pick.None : At(_mouse);
        Label(); _over.QueueRedraw();
        Steps.Look(this);
        Ui.Show();
    }
    static float Part(int of, int all) => Math.Clamp((float)of / all, 0, 1);

    // ---- Wählen ----

    internal FacilityView? StoreOf(int id) => _stores.FirstOrDefault(s => s.Facility.Id == id);
    internal TownView TownOf(int i) => _towns[i];

    /// <summary>So tief sieht man auf dieser Ebene hinein: im Land die Anlage, in der Region ihre Bereiche, in der Fabrik jede Maschine.</summary>
    internal int Depth => Cam.Level switch { Level.Country => 0, Level.Region => 1, _ => PartPath.Deepest };
    /// <summary>Das gewählte Objekt so, wie man es auf dieser Ebene sieht. Die tiefere Wahl bleibt gemerkt, beim Hineinzoomen ist man wieder dort.</summary>
    internal Pick Shown => Sel.What == Pick.Kind.Facility && Sel.Path.Depth > Depth ? Sel with { Path = Sel.Path.Up(Depth) } : Sel;

    /// <summary>Was liegt hier auf dem Schirm?</summary>
    internal Pick At(Vector2 at)
    {
        var (x, y) = Cam.ToWorld(at);
        foreach (var s in _stores)
        {
            if (Cam.Level == Level.Country) { if (Area(new Pick(Pick.Kind.Facility, s.Facility.Id)).Grow(4).HasPoint(at)) return new(Pick.Kind.Facility, s.Facility.Id); continue; }
            double px = x - s.Corner.X, py = y - s.Corner.Y; var plan = s.Facility.Plan;
            if (px < -3 || py < -3 || px > plan.Width + 3 || py > plan.Height + 3) continue;
            var best = PartPath.Whole;
            foreach (var p in s.Parts)
            {
                if (p.Path.Depth == 0 || p.Path.Depth > Depth) continue;
                double top = p.Plan.Rule == Rule.Machine ? 1.2 : 0; // Maschinen ragen nach hinten hoch
                if (px >= p.X && px <= p.X + p.Plan.Width && py >= p.Y - top && py <= p.Y + p.Plan.Height && p.Path.Depth >= best.Depth) best = p.Path;
            }
            // Ein Strang ist nur zum Anbauen ein eigenes Ziel. Steht er, wählt man seine Maschinen oder den ganzen Bereich
            if (best.Depth >= 2 && Missing(s.Facility, best) is { } line) best = line; else if (s.Facility.PlanAt(best).Id is PlanBook.ChargeLine or PlanBook.SteamLine) best = best.Parent;
            return new(Pick.Kind.Facility, s.Facility.Id, best);
        }
        for (int i = 0; i < _towns.Count; i++) if (Area(new Pick(Pick.Kind.Town, i)).HasPoint(at)) return new(Pick.Kind.Town, i);
        if (Area(new Pick(Pick.Kind.Solar, 0)).HasPoint(at)) return new(Pick.Kind.Solar, 0);
        return Pick.None;
    }
    static PartPath? Missing(Facility f, PartPath path) { for (int d = 1; d <= path.Depth; d++) if (f.StateOf(path.Up(d)) == PartState.Missing) return path.Up(d); return null; }

    /// <summary>Mitte und halbe Größe in Feldern der Welt.</summary>
    internal (double x, double y, double w, double h) Place(Pick p)
    {
        float sign = Math.Max(0, Melt.Size(Cam.Scale, 0.42f));
        switch (p.What)
        {
            case Pick.Kind.Facility when StoreOf(p.Id) is { } s:
                double x = s.Corner.X, y = s.Corner.Y; var plan = s.Facility.Plan;
                for (int d = 0; d < p.Path.Depth; d++) { var (ax, ay) = plan.At[p.Path.Slot(d)]; x += ax; y += ay; plan = plan.Children[p.Path.Slot(d)]; }
                if (p.Path.Depth == 0 && Cam.Scale < 1.2) return (s.X, s.Y, Math.Max(plan.Width / 2.0, 122 * sign), Math.Max(plan.Height / 2.0, 150 * sign));
                return (x + plan.Width / 2.0, y + plan.Height / 2.0, plan.Width / 2.0, plan.Height / 2.0);
            case Pick.Kind.Town: double r = Math.Max(TownView.Radius, 290 * sign); return (_towns[p.Id].X, _towns[p.Id].Y, r, r);
            case Pick.Kind.Solar: return (_solar.X, _solar.Y, Math.Max(SolarView.Half.X, 110 * sign), Math.Max(SolarView.Half.Y, 110 * sign));
        }
        return (Cam.X, Cam.Y, 0, 0);
    }
    Rect2 Area(Pick p)
    {
        var (x, y, w, h) = Place(p); double up = p.What == Pick.Kind.Facility && p.Path.Depth >= 3 ? 1.3 : 0;
        Vector2 a = Cam.ToScreen(x - w, y - h - up), b = Cam.ToScreen(x + w, y + h); return new Rect2(a, b - a);
    }

    internal void Choose(Pick p) => Sel = p;

    /// <summary>Fliegt zum gewählten Objekt auf der gewünschten Ebene. Ohne Wahl bleibt die Mitte, wo sie ist.</summary>
    internal void GoTo(Level level)
    {
        int depth = level switch { Level.Country => 0, Level.Region => 0, _ => PartPath.Deepest };
        var p = Sel.What == Pick.Kind.Facility ? Sel with { Path = Sel.Path.Up(Math.Min(Sel.Path.Depth, depth)) } : Sel;
        var (x, y, _, _) = Place(p);
        Cam.FlyTo(x, y, level switch { Level.Country => 0.42, Level.Region => p.What == Pick.Kind.Town ? 4 : 8, _ => p.What == Pick.Kind.Facility && p.Path.Depth >= 2 ? 52 : 34 });
    }
    /// <summary>Fliegt zu einem Teil und wählt es, so nah, dass man es gut sieht.</summary>
    internal void GoTo(Pick p)
    {
        Sel = p; var (x, y, _, _) = Place(p);
        Cam.FlyTo(x, y, p.What != Pick.Kind.Facility ? 4 : p.Path.Depth switch { 0 => 8, 1 => 34, _ => 52 });
    }

    // ---- Eingaben ----

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } w: Wheel(w.Position, w.ButtonIndex == MouseButton.WheelUp); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b:
                if (b.Pressed) { _down = b.Position; _dragged = false; }
                else if (_down != null) { _down = null; if (!_dragged) Sel = At(b.Position); }
                break;
            case InputEventMouseMotion m:
                _mouse = m.Position;
                if (_down is { } d && (_dragged || d.DistanceTo(m.Position) > 6)) { if (!_dragged) { _dragged = true; Cam.Drag(m.Position - d); } else Cam.Drag(m.Relative); }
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
        if (closer)
        {
            var under = At(at); var chosen = Sel;
            // Liegt die Maus auf dem gewählten Objekt, zählt das gemerkte Teil darin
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
            case Godot.Key.F5: Save(); break;
            case Godot.Key.F9: Load(); break;
            case Godot.Key.Escape: Sel = Pick.None; break;
        }
    }

    // ---- Spielstand ----

    internal string Written() => LevelSave.Write(World, new Gaze(Sel.What == Pick.Kind.Facility ? Sel.Id : 0, Sel.Path.ToString(), Cam.X, Cam.Y, Cam.Scale));

    internal bool Save()
    {
        // Erst daneben schreiben, dann tauschen, damit ein Abbruch nie den letzten Stand zerstört
        string next = SavePath + "_neu";
        using (var f = FileAccess.Open(next, FileAccess.ModeFlags.Write)) { if (f == null) { Ui.Tell(T("Speichern ging nicht")); return false; } f.StoreString(Written()); }
        var err = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(next), ProjectSettings.GlobalizePath(SavePath));
        Steps.Saved = err == Error.Ok ? LevelSave.Checksum(World) : 0;
        Ui.Tell(err == Error.Ok ? T("Gespeichert") : T("Speichern ging nicht"));
        return err == Error.Ok;
    }

    internal bool Load()
    {
        if (!FileAccess.FileExists(SavePath)) { Ui.Tell(T("Noch nichts gespeichert")); return false; }
        try { Take(LevelSave.Read(FileAccess.GetFileAsString(SavePath))); }
        catch (System.IO.InvalidDataException e) { Ui.Tell(e.Message); return false; }
        Steps.Loaded = true; Ui.Tell(T("Geladen"));
        return true;
    }

    internal void Take((LevelWorld World, Gaze? Gaze) read)
    {
        World = read.World; _rest = 0;
        foreach (var s in _stores) if (World.Find(s.Facility.Id) is { } f) s.Use(f);
        if (read.Gaze is { } g)
        {
            Cam.JumpTo(g.X, g.Y, g.Zoom);
            Sel = World.Find(g.Facility) is { } f && PartPath.Parse(g.Path) is var path && f.Has(path) ? new(Pick.Kind.Facility, f.Id, path) : Pick.None;
        }
        Ui.Rebuild();
    }

    /// <summary>Der Anfang, eine Sekunde weiter, sonst stehen oben zuerst lauter Nullen.</summary>
    static LevelWorld Fresh() { var w = Templates.TwoStores(Probe.First, Probe.Second); w.Run(LevelWorld.TicksPerSecond); return w; }
    internal void Restart()
    {
        Take((Fresh(), null)); Steps.Reset(); Sel = Pick.None; Cam.JumpTo(Probe.MapTiles.X / 2, Probe.MapTiles.Y / 2, 0);
    }

    // ---- Beschriftung ----

    internal static readonly Color Warn = Chart.Warning, WarnText = new("ffb37c"); // auf der Landkarte heller, damit man es auf jedem Boden liest

    void Label()
    {
        var all = _over.Labels; all.Clear(); var calm = UiTheme.Text; double s = Cam.Scale;
        _over.Chosen = Shown is var sel && sel.What != Pick.Kind.None ? Area(sel).Grow(3) : null; _over.Hovered = _hover.What != Pick.Kind.None ? Area(_hover).Grow(3) : null;
        foreach (var v in _stores)
        {
            var f = v.Facility; if (!v.Visible) continue;
            if (s < 3.6)
            {
                var r = Area(new Pick(Pick.Kind.Facility, f.Id)); string? sub = Fault(f) is { } bad ? bad : null;
                all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 20), Names.Of(f, PartPath.Whole), sub, calm, WarnText));
            }
            else if (s < LevelCamera.FactoryFrom)
                foreach (var p in v.Parts.Where(p => p.Path.Depth == 1))
                {
                    var r = Area(new Pick(Pick.Kind.Facility, f.Id, p.Path)); bool hurt = Hurt(f, p.Path) is not null;
                    all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 22), Names.Of(f, p.Path), s < 5 ? null : hurt ? Hurt(f, p.Path) : Now(f, p), calm, hurt ? WarnText : UiTheme.Muted));
                }
        }
        if (s < LevelCamera.FactoryFrom)
            for (int i = 0; i < _towns.Count; i++) if (_towns[i].Visible) { var r = Area(new Pick(Pick.Kind.Town, i)); all.Add(new(new Vector2(r.GetCenter().X, Math.Min(r.End.Y + 16, Math.Max(r.End.Y - r.Size.Y * 0.12f, r.Position.Y + 20))), _towns[i].Site.Name, null, new Color(calm, 0.85f), calm, 16)); }
        if (s < 3.6 && _solar.Visible) { var r = Area(new Pick(Pick.Kind.Solar, 0)); all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 16), T("Solarfeld"), null, new Color(calm, 0.85f), calm, 16)); }
        // In der Fabrik steht der Name nur an dem, was man wählt oder anzeigt
        if (Cam.Level == Level.Factory) foreach (var p in new[] { Shown, _hover }.Distinct()) if (p.What == Pick.Kind.Facility && p.Path.Depth >= 2 && StoreOf(p.Id) is { } v)
        {
            var r = Area(p); var state = v.Facility.StateOf(p.Path); all.Add(new(new Vector2(r.GetCenter().X, r.End.Y + 22), state == PartState.Missing ? T("Freier Platz") : Names.Of(v.Facility, p.Path), state == PartState.Off ? T("abgeschaltet") : null, calm, WarnText));
        }
    }

    static string Now(Facility f, PartView p) => p.Plan.Id == PlanBook.Field ? T($"{Percent(f)} % voll") : p.Flow == 0 ? T("bereit") : Names.Mw(p.Flow);
    internal static int Percent(Facility f) => f.Ability.Room == 0 ? 0 : (int)Math.Min(100, f.Stock * 100 / f.Ability.Room);

    /// <summary>Was die Anlage gerade drückt, in einem Satz, oder null.</summary>
    internal static string? Fault(Facility f)
    {
        if (f.StateOf(PartPath.Whole) == PartState.Off) return T("abgeschaltet");
        if (f.Ability.Charge < f.Plan.Own.Charge) return T($"lädt höchstens {f.Ability.Charge:#,0} von {f.Plan.Own.Charge:#,0} MW");
        if (f.Ability.Discharge < f.Plan.Own.Discharge) return T($"liefert höchstens {f.Ability.Discharge:#,0} von {f.Plan.Own.Discharge:#,0} MW");
        if (f.Ability.Room < f.Plan.Own.Room) return T($"fasst nur {Names.Mwh(f.Ability.Room)} von {Names.Mwh(f.Plan.Own.Room)}");
        return null;
    }
    /// <summary>Dasselbe für ein Teil.</summary>
    internal static string? Hurt(Facility f, PartPath path)
    {
        if (f.Effective(path) == PartState.Off) return T("abgeschaltet");
        var (now, plan) = (f.AbilityOf(path), f.PlanAt(path));
        if (f.StateOf(path) == PartState.Missing) return null;
        if (now.Charge < plan.Own.Charge && plan.Charges && !plan.Stores) return T($"{now.Charge:#,0} von {plan.Own.Charge:#,0} MW");
        if (now.Discharge < plan.Own.Discharge && plan.Discharges && !plan.Stores) return T($"{now.Discharge:#,0} von {plan.Own.Discharge:#,0} MW");
        if (now.Room < plan.Own.Room) return T($"{Names.Mwh(now.Room)} von {Names.Mwh(plan.Own.Room)}");
        return null;
    }
}
