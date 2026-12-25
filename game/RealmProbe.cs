using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Eigene kleine Szene zum Ansehen der Karten über der Region, ganz ohne Fabrik. Aufruf: godot res://game/realm_probe.tscn -- --malen=3,wiese,ordner</summary>
public partial class RealmProbe : Node
{
    readonly Dictionary<string, string> _args = new();

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var p = a.TrimStart('-').Split('=', 2); _args[p[0]] = p.Length > 1 ? p[1] : ""; }
        if (_args.TryGetValue("malen", out var what)) { Paint(what.Split(',')); GetTree().Quit(); }
    }

    static Climate HomeOf(string id) => Climates.Of(id);

    /// <summary>Malt Land und Kontinent als einzelne Bilder.</summary>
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
        if (a.Length > 3) globe.Info.SavePng($"{a[2]}/Planet-{a[1]}-{seed}-info.png");
    }
}
