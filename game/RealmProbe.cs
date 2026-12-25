using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Eigene kleine Szene zum Ansehen der Karten über der Region, ganz ohne Fabrik. Aufruf: godot res://game/realm_probe.tscn -- und dann
/// --malen=3,wiese,ordner   malt die drei Karten als einzelne Bilder,
/// --stand=datei.json,wiese lädt einen Spielstand mit Ebenen, dazu
/// --schuss=ordner,name:ebene:nah:x:y:uhr;…  macht Bilder (Ebene 0 bis 2, x und y in Feldern, Uhr 0 bis 1, leer = wie es ist),
/// --film=ordner,sekunden   filmt den Weg von der Region bis zum Planeten und zurück.
/// Ohne Schuss und Film kann man sich mit Maus und Rad umsehen.
/// </summary>
public partial class RealmProbe : Node
{
    readonly Dictionary<string, string> _args = new();
    World? _world;
    RealmView? _view;
    double _rest;
    bool _manual;
    int? _dayShift;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var p = a.TrimStart('-').Split('=', 2); _args[p[0]] = p.Length > 1 ? p[1] : ""; }
        if (_args.TryGetValue("malen", out var what)) { Paint(what.Split(',')); GetTree().Quit(); return; }
        if (!_args.TryGetValue("stand", out var save)) return;
        var s = save.Split(',');
        _world = SaveGame.Read(System.IO.File.ReadAllText(s[0]));
        for (int i = 0; i < 2 * World.TicksPerSecond; i++) _world.Step(); // damit wieder Strom fließt
        var clock = Stopwatch.StartNew();
        var home = HomeOf(s[1]);
        BoardMap MapOf(Layer l) => _world.Realm[l]?.Map ?? Board.New(_world.Seed, l, home, 8000 * Layers.Of(l).Scale).Map;
        _view = new RealmView(_world.Seed, home, MapOf, l => _world.Realm[l]);
        GD.Print($"Ansicht gebaut in {clock.ElapsedMilliseconds} ms");
        AddChild(_view);
        if (_args.TryGetValue("schuss", out var shots)) { _manual = true; _ = Guard(Shoot(shots)); }
        else if (_args.TryGetValue("film", out var film)) { _manual = true; _ = Guard(Film(film.Split(','))); }
        else _view.Camera.Show(_view.Camera.Opened ?? Layer.Country);
    }

    async Task Guard(Task t)
    {
        try { await t; } catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); return; }
        GetTree().Quit();
    }

    static Climate HomeOf(string id) => id switch { "wueste" => Climate.Desert, "berge" => Climate.Mountains, _ => Climates.Of(id) };
    static double Number(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    int Day => _dayShift ?? _world!.DayTick;

    public override void _Process(double delta)
    {
        if (_view == null || _manual) return;
        for (_rest += delta * World.TicksPerSecond; _rest >= 1; _rest--) _world!.Step();
        _view.Step(delta, _world!.Tick, Day);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_view == null) return;
        if (e is InputEventMouseButton { Pressed: true } b && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) _view.Camera.ZoomBy(((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? 1.15 : 1 / 1.15, ((InputEventMouseButton)e).Position);
        if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m) _view.Camera.DragBy(m.Relative);
    }

    async Task Frame() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

    async Task Settle()
    {
        var t = Stopwatch.StartNew();
        while (!_view!.Settled) { _view.Step(0.02, _world!.Tick, Day); await Frame(); }
        GD.Print($"Alles gemalt nach {t.ElapsedMilliseconds} ms");
        _view.SkipLift();
    }

    async Task Shoot(string all)
    {
        int cut = all.IndexOf(','); string folder = all[..cut];
        await Settle();
        foreach (var shot in all[(cut + 1)..].Split(';'))
        {
            var p = shot.Split(':');
            var l = (Layer)int.Parse(p[1]); var cam = _view!.Camera; var map = cam.Map(l);
            bool at = p.Length > 4 && p[3] != "";
            double x = at ? Number(p[3]) : l == Layer.Planet ? map.Places[0].X + 0.5 : map.Width / 2.0, y = at ? Number(p[4]) : l == Layer.Planet ? map.Places[0].Y + 0.5 : map.Height / 2.0;
            _dayShift = p.Length > 5 && p[5] != "" ? (int)(Number(p[5]) * World.DayTicks) : null;
            cam.JumpTo(cam.Fit(l) / Number(p[2]), map.LonOf(x - 0.5), map.LatOf(y - 0.5));
            for (int i = 0; i < 8; i++) { _view.Step(0.05, _world!.Tick, Day); await Frame(); await ToSignal(GetTree().CreateTimer(0.03), SceneTreeTimer.SignalName.Timeout); }
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{p[0]}.png");
            GD.Print($"{p[0]}: aktiv {_view.Active}, {cam.Km:0.000} km je Bildpunkt, rund {cam.Round:0.00}, Dunst {string.Join(" ", Layers.All.Select(q => cam.Haze(q.Layer).ToString("0.00")))}");
        }
    }

    /// <summary>30 Bilder je Sekunde, einzeln gespeichert. Danach: ffmpeg -framerate 30 -i film-%04d.png …</summary>
    async Task Film(string[] a)
    {
        await Settle();
        var cam = _view!.Camera; int frames = (int)(Number(a[1]) * 30);
        cam.JumpTo(cam.RegionKm);
        for (int i = 0; i < frames; i++)
        {
            double t = (double)i / (frames - 1), go = t < 0.55 ? t / 0.5 : (1 - t) / 0.45;
            cam.JumpTo(cam.RegionKm * Math.Pow(cam.Fit(cam.Farthest) / cam.RegionKm, Math.Clamp(go, 0, 1)));
            for (int k = 0; k < 2 && i % 3 != 2; k++) _world!.Step();
            _view.Step(1 / 30.0, _world!.Tick, Day);
            await Frame();
            GetViewport().GetTexture().GetImage().SaveJpg($"{a[0]}/film-{i:0000}.jpg", 0.92f);
        }
    }

    /// <summary>Malt Land, Kontinent und Kugel als einzelne Bilder.</summary>
    static void Paint(string[] a)
    {
        int seed = int.Parse(a[0]); var home = HomeOf(a[1]);
        var shape = new PlanetShape(seed, home);
        var shrink = new RegionCanvas.Shrinker();
        foreach (var l in new[] { Layer.Country, Layer.Continent })
        {
            var map = Board.New(seed, l, home, 8000).Map;
            var t = Stopwatch.StartNew();
            var p = RealmPaint.Paint(shape, map, seed, shrink);
            GD.Print($"{l}: {t.ElapsedMilliseconds} ms, Mitte {map.Lon:0.0} {map.Lat:0.0}");
            p.Ground.SavePng($"{a[2]}/{l}-{a[1]}-{seed}.png");
            if (a.Length > 3) p.Info.SavePng($"{a[2]}/{l}-{a[1]}-{seed}-info.png");
        }
        var world = Board.New(seed, Layer.Planet, home, 800_000).Map;
        var clock = Stopwatch.StartNew();
        var globe = RealmGlobePaint.Paint(shape, world, seed);
        GD.Print($"Kugel: {clock.ElapsedMilliseconds} ms");
        var flat = globe.Ground; flat.Convert(Image.Format.Rgb8); flat.SavePng($"{a[2]}/Planet-{a[1]}-{seed}.png");
        globe.Caps.SavePng($"{a[2]}/Pole-{a[1]}-{seed}.png");
        if (a.Length > 3) globe.Info.SavePng($"{a[2]}/Planet-{a[1]}-{seed}-info.png");
    }
}
