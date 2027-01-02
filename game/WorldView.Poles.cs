using System;
using System.Collections.Generic;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Strommasten und ihre dünnen Leitungen. Wer versorgt ist, hat eine Leitung vom Mast und einen Isolator auf dem Dach.
// Kupfern heißt unter Strom, grau heißt verbunden, aber es kommt nichts an. Den Umkreis sieht man nur beim Bauen.
public partial class WorldView
{
    static readonly Color WireLive, WireDead, WireShade, ReachColor;

    static readonly Vector2[] PoleTips;
    static readonly Vector2 RoofTip, LabRoof;
    static readonly Dictionary<EntityKind, Vector2[]> Roofs = new();
    /// <summary>Fuß des Isolators auf dem Dach.</summary>
    static Vector2 Roof(EntityKind kind, Dir dir) => kind == EntityKind.Lab ? LabRoof : Roofs.TryGetValue(kind, out var roof) ? roof[(int)dir] : default;
    /// <summary>Isolatoren an Windrad und Batterie, überall gleich.</summary>
    static readonly Dictionary<EntityKind, Vector2[]> HubTips = new();
    /// <summary>[Richtung] Spitzen der Isolatoren an allem, was nur vorn Strom hinausgibt, auch zum Mast.</summary>
    static readonly Dictionary<EntityKind, Vector2[][]> FrontTips = new();
    /// <summary>Öffnungen von Schornstein, Auspuff und Fackel.</summary>
    static readonly Dictionary<(EntityKind, Dir), Vector2[]> Mouths = new();

    static WorldView()
    {
        // Anschlusspunkte gehören zu den Bildern und kommen deshalb aus deren Ordner
        using var points = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/leitungen.json"));
        static Vector2 Point(JsonElement e) => new Vector2(e[0].GetSingle(), e[1].GetSingle()) * Atlas.Scale;
        static Vector2[] Points(JsonElement list) { var all = new List<Vector2>(); foreach (var e in list.EnumerateArray()) all.Add(Point(e)); return all.ToArray(); }
        PoleTips = Points(points.RootElement.GetProperty("mast_spitzen"));
        RoofTip = Point(points.RootElement.GetProperty("isolator_spitze"));
        var roof = points.RootElement.GetProperty("dach");
        LabRoof = Point(roof.GetProperty("labor"));
        (EntityKind, string)[] fronts = [(EntityKind.Plant, "kraftwerk"), (EntityKind.Plant2, "kraftwerk2"), (EntityKind.Plant3, "kraftwerk3"), (EntityKind.OilPlant, "oelkraftwerk"), (EntityKind.MotorHall, "motorenhalle")];
        (EntityKind, string)[] mouths = [(EntityKind.OilPlant, "oelkraftwerk_rauch"), (EntityKind.MotorHall, "motorenhalle_rauch"), (EntityKind.Column, "kolonne_fackel")];
        foreach (var (kind, _) in fronts) FrontTips[kind] = new Vector2[4][];
        foreach (var (side, dir) in new[] { ("E", Dir.East), ("S", Dir.South), ("W", Dir.West), ("N", Dir.North) })
        {
            foreach (var (kind, name) in Atlas.Names)
                if (roof.TryGetProperty($"{name}_{side}", out var at)) { if (!Roofs.TryGetValue(kind, out var all)) Roofs[kind] = all = new Vector2[4]; all[(int)dir] = Point(at); }
            foreach (var (kind, name) in fronts) FrontTips[kind][(int)dir] = Points(points.RootElement.GetProperty(name + "_isolatoren").GetProperty(side));
            foreach (var (kind, name) in mouths) { var at = points.RootElement.GetProperty(name).GetProperty(side); Mouths[(kind, dir)] = at[0].ValueKind == JsonValueKind.Array ? Points(at) : [Point(at)]; }
        }
        foreach (var (kind, name) in Atlas.Names) if (!FrontTips.ContainsKey(kind) && points.RootElement.TryGetProperty(name + "_isolatoren", out var list)) HubTips[kind] = Points(list);
        var colors = points.RootElement.GetProperty("farben");
        Color Paint(string name) => new(colors.GetProperty(name).GetString()!);
        (WireLive, WireDead, WireShade, ReachColor) = (Paint("strom"), Paint("tot"), Paint("schatten"), Paint("umkreis"));
    }

    static Vector2 Corner(int x, int y) => new(x * TileW, y * TileH);
    static Vector2 PoleFoot(int x, int y) => CellCenter(x, y);

    /// <summary>Kabel, die an diesem Mast enden: der Arm vom Feldrand bis zum Stutzen am Fuß.</summary>
    void DrawPoleArms(int x, int y)
    {
        var o = Corner(x, y);
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            if (Sim.CableAt(x + d.Dx(), y + d.Dy()) is not { } c) continue;
            int flow = -c.FlowTo(d.Opposite()), s = StrengthOf(c, flow);
            Pic(CableLook.ArmShadow[s][(int)d], o);
            Pic(CableLook.Arm[s][(int)d][s <= Idle ? 0 : flow > 0 ? _cableFrame : 8 + _cableFrame], o);
        }
    }

    /// <summary>Ende einer Leitung am Gebäude, möglichst nah am Mast.</summary>
    static Vector2 WireEnd(EntityKind kind, int x, int y, Dir dir, Vector2 pole)
    {
        var o = Corner(x, y);
        var tips = FrontTips.TryGetValue(kind, out var front) ? front[(int)dir] : HubTips.GetValueOrDefault(kind);
        if (tips == null) return o + Roof(kind, dir) + RoofTip;
        var best = o + tips[0];
        foreach (var tip in tips)
            if (pole.DistanceSquaredTo(o + tip) < pole.DistanceSquaredTo(best)) best = o + tip;
        return best;
    }

    /// <summary>Isolator am Querbalken auf der Seite, zu der die Leitung geht.</summary>
    static Vector2 PoleTip(Vector2 foot, Vector2 to) => foot + PoleTips[to.X < foot.X ? 0 : 1];

    /// <summary>Dünne Leitung, die leicht durchhängt.</summary>
    void DrawWire(Vector2 a, Vector2 b, bool live, float alpha = 1)
    {
        const int parts = 14;
        var line = new Vector2[parts + 1];
        float sag = Mathf.Min(26, a.DistanceTo(b) * 0.09f);
        for (int i = 0; i <= parts; i++)
        {
            float t = (float)i / parts;
            line[i] = a.Lerp(b, t) + new Vector2(0, sag * 4 * t * (1 - t));
        }
        DrawPolyline(line, new Color(WireShade, WireShade.A * alpha), 4);
        DrawPolyline(line, new Color(live ? WireLive : WireDead, alpha), 2);
    }

    void DrawWireBetween(Vector2 footA, Vector2 footB, bool live, float alpha = 1) => DrawWire(PoleTip(footA, footB), PoleTip(footB, footA), live, alpha);

    /// <summary>Braucht oder liefert das Gebäude Strom über einen Mast?</summary>
    bool OnPole(Entity e) => e.Feeder != null && (e is Source or Lab || Sim.NeedKw(e) > 0);

    void DrawPoleWires()
    {
        foreach (var (a, b) in Sim.PoleWires) DrawWireBetween(PoleFoot(a.X, a.Y), PoleFoot(b.X, b.Y), a.Live);
        foreach (var m in Sim.Miners) DrawFeed(m);
        foreach (var m in Sim.Mills) DrawFeed(m);
        foreach (var m in Sim.Factories) DrawFeed(m);
        foreach (var f in Sim.FreightYards) DrawFeed(f);
        foreach (var l in Sim.Labs) DrawFeed(l);
        foreach (var p in Sim.Plants) DrawFeed(p);
        foreach (var t in Sim.Turbines) DrawFeed(t);
        foreach (var b in Sim.Stores) DrawFeed(b);
        foreach (var i in Sim.Inverters) DrawFeed(i);
        foreach (var t in Sim.SunTowers) DrawFeed(t);
        foreach (var p in Sim.Pumps) DrawFeed(p);
        foreach (var b in Sim.Burners) DrawFeed(b);
        foreach (var r in Sim.Refiners) DrawFeed(r);
        foreach (var i in Sim.Injectors) DrawFeed(i);
        foreach (var p in Sim.WaterPumps) DrawFeed(p);
        foreach (var b in Sim.Boosters) DrawFeed(b);

        void DrawFeed(Entity e)
        {
            if (!OnPole(e)) return;
            var foot = PoleFoot(e.Feeder!.X, e.Feeder.Y);
            var end = WireEnd(e.Kind, e.X, e.Y, e.Dir, foot);
            DrawWire(PoleTip(foot, end), end, e.Feeder.Live);
        }
    }

    // ---- Beim Bauen ----

    /// <summary>
    /// Mit einem Mast oder etwas, das an Masten hängt, in der Hand sieht man, wie weit die Masten reichen und was sich
    /// an dieser Stelle verbinden würde.
    /// </summary>
    void DrawPolePlan(EntityKind kind, int x, int y, Dir dir)
    {
        if (kind is EntityKind.Cable or EntityKind.Pipe or EntityKind.Tank or EntityKind.GridStation or EntityKind.GridTower || World.IsBelting(kind) || World.IsArea(kind)) return;
        foreach (var p in Sim.Poles) PoleRing(p.X, p.Y, 0.05f, 0.22f);
        foreach (var o in Sim.Orders) if (o is { Type: OrderType.Build, Kind: EntityKind.Pole }) PoleRing(o.X, o.Y, 0.05f, 0.22f);
        if (!Sim.FitsPlan(kind, x, y)) return;
        if (kind == EntityKind.Pole)
        {
            PoleRing(x, y, 0.10f, 0.6f);
            var foot = PoleFoot(x, y);
            var joined = new HashSet<PoleNet?>(); // je Netz nur die kürzeste Leitung, so wie es danach auch aussieht
            foreach (var p in Sim.PolesNear(x, y)) if (joined.Add(p.Net)) DrawWireBetween(foot, PoleFoot(p.X, p.Y), p.Live, 0.7f);
            foreach (var e in Sim.InPoleReach(x, y))
            {
                DrawRect(new Rect2(e.X * TileW + 2, e.Y * TileH + 2, e.Size * TileW - 4, e.Size * TileH - 4), new Color(ReachColor, 0.8f), false, 3);
                var end = WireEnd(e.Kind, e.X, e.Y, e.Dir, foot);
                if (e.Feeder == null) DrawWire(PoleTip(foot, end), end, true, 0.7f);
            }
        }
        else if (Sim.PoleFor(x, y, World.SizeOf(kind)) is { } pole)
        {
            var foot = PoleFoot(pole.X, pole.Y);
            var end = WireEnd(kind, x, y, dir, foot);
            DrawWire(PoleTip(foot, end), end, pole.Live, 0.8f);
        }
    }

    void PoleRing(int x, int y, float fill, float line)
    {
        var ring = new Vector2[49];
        for (int i = 0; i < ring.Length; i++) ring[i] = OnRing(CellCenter(x, y), i, (float)Sim.PoleReach);
        DrawColoredPolygon(ring[..48], new Color(ReachColor, fill));
        DrawPolyline(ring, new Color(ReachColor, line), 3);
    }
}
