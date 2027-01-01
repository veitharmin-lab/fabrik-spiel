using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Bilder und Anschlusspunkte von Umspannwerk und Gittermast. Namen und Regeln stehen in pixel/pixelstil.md.</summary>
public static class LineArt
{
    public const int Wires = 6;
    /// <summary>Ein Mast in acht Drehungen. Bild i trägt seine Arme im Winkel i · 22,5° zur Ost-Achse.</summary>
    public const int Turns = 8;

    static readonly string[] Side = { "E", "S", "W", "N" };
    static Sprite[] PerSide(string end) { var a = new Sprite[4]; for (var d = Dir.East; d <= Dir.North; d++) a[(int)d] = Atlas.Named($"umspannwerk_{LandStyle.Letter(d)}{end}"); return a; }
    static Sprite[] PerTurn(string end) { var a = new Sprite[Turns]; for (int i = 0; i < Turns; i++) a[i] = Atlas.Named($"fernmast_{i}{end}"); return a; }

    public static readonly Sprite[] Station = PerSide(""), StationShadow = PerSide("_schatten"), Tower = PerTurn(""), TowerShadow = PerTurn("_schatten");
    /// <summary>Kurze Leitung vom Isolator zum Kabel: [Seite][Feld von links oder oben].</summary>
    public static readonly Sprite[][] Lead = MakeLeads();
    static Sprite[][] MakeLeads()
    {
        var all = new Sprite[4][];
        for (var d = Dir.East; d <= Dir.North; d++) { var a = all[(int)d] = new Sprite[5]; for (int i = 0; i < 5; i++) a[i] = Atlas.Named($"umspannwerk_anschluss_{LandStyle.Letter(d)}_{i}"); }
        return all;
    }

    /// <summary>Wo die sechs Seile hängen, quer zur Leitung der Reihe nach, ab der linken oberen Ecke der Grundfläche. Beim Mast ist der siebte Punkt die Spitze mit dem Erdseil.</summary>
    public static readonly Vector2[][] StationTips = new Vector2[4][], TowerTips = new Vector2[Turns][];

    static LineArt()
    {
        using var file = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/fernleitung.json"));
        static Vector2[] Points(JsonElement list) { var a = new Vector2[list.GetArrayLength()]; for (int i = 0; i < a.Length; i++) a[i] = new(list[i][0].GetSingle(), list[i][1].GetSingle()); return a; }
        for (var d = Dir.East; d <= Dir.North; d++) StationTips[(int)d] = Points(file.RootElement.GetProperty("umspannwerk").GetProperty(LandStyle.Letter(d)));
        for (int i = 0; i < Turns; i++) TowerTips[i] = Points(file.RootElement.GetProperty("fernmast")[i]);
    }

    public static Vector2 ArmOf(int turn) => Vector2.FromAngle(turn * Mathf.Pi / Turns);
    /// <summary>Das Bild, dessen Arme quer zu dieser Richtung stehen.</summary>
    public static int TurnFor(Vector2 along) => along == Vector2.Zero ? 0 : Mathf.PosMod(Mathf.RoundToInt(along.Orthogonal().Angle() * Turns / Mathf.Pi), Turns);
}

// Umspannwerk, Gittermasten und die Seile dazwischen. Jeder Mast steht quer zu seiner Leitung, am Knick genau dazwischen. Am Portal sieht man, wo es hinausgeht.
// Kupfern heißt unter Strom, grau heißt, es kommt nichts an.
public partial class WorldView
{
    const float LongSag = 0.05f, MostSag = 90;
    /// <summary>So weit hinter dem Kartenrand stünde der nächste Mast. Bis dahin verlieren sich die Seile im Dunst.</summary>
    const float Beyond = 34;

    /// <summary>Welcher Mast als nächster kommt.</summary>
    readonly Dictionary<Entity, GridTower> _lineNext = new();
    /// <summary>Die Leitung samt allem Geplanten, für dieses Bild.</summary>
    World.LinePlan _linePlan = new(null, []);

    /// <summary>Ein Ende eines Leitungsstücks: Ecke, Spitzen und in welche Richtung der Arm zeigt.</summary>
    readonly record struct LineEnd(Vector2 At, Vector2[] Tips, Vector2 Arm);

    static Vector2 MidOf(Entity e) => new(e.X + e.Size / 2f, e.Y + e.Size / 2f);
    static Vector2 Way(Dir d) => new(d.Dx(), d.Dy());

    /// <summary>Drehung eines Masts zwischen dem Stück davor und dem danach. Fehlt eines, zählt nur das andere.</summary>
    static int TurnOf(Vector2 at, Entity? from, Vector2? to) => LineArt.TurnFor((from == null ? Vector2.Zero : MidOf(from).DirectionTo(at)) + (to is { } t ? at.DirectionTo(t) : Vector2.Zero));

    /// <summary>Dasselbe ohne die Fabrikansicht, etwa von weit oben.</summary>
    internal static int TurnOf(World w, GridTower t) => TurnOf(MidOf(t), t.From, w.ExitTower == t ? MidOf(t) + Way(w.ExitSide) : w.Towers.FirstOrDefault(n => n.From == t) is { } next ? MidOf(next) : null);
    internal int TurnOf(GridTower t) => TurnOf(MidOf(t), t.From, Sim.ExitTower == t ? MidOf(t) + Way(Sim.ExitSide) : _lineNext.TryGetValue(t, out var next) ? MidOf(next) : null);

    static LineEnd EndAt(int x, int y, int turn) => new(Corner(x, y), LineArt.TowerTips[turn], LineArt.ArmOf(turn));
    static LineEnd EndAt(GridStation s) => new(Corner(s.X, s.Y), LineArt.StationTips[(int)s.Dir], s.Dir is Dir.East or Dir.West ? Vector2.Down : Vector2.Right);
    LineEnd EndOf(Entity e) => e is GridStation s ? EndAt(s) : EndAt(e.X, e.Y, TurnOf((GridTower)e));

    /// <summary>Merkt sich vor dem Zeichnen, wie die Masten aufeinander folgen. An einer Gabelung zählt der Weg hinaus.</summary>
    internal void FollowLine()
    {
        _linePlan = Sim.PlanLine();
        _lineNext.Clear();
        foreach (var t in Sim.Towers) if (t.From != null) _lineNext.TryAdd(t.From, t);
        foreach (var t in Sim.LineWay()) _lineNext[t.From!] = t;
    }

    /// <summary>Masten sind hoch und ragen von unten ins Bild, auch wenn ihr Fuß noch draußen steht.</summary>
    void StandTowers(int x0, int y0, int x1, int y1)
    {
        FollowLine();
        foreach (var t in Sim.Towers)
        {
            int foot = t.Y + t.Size - 1;
            bool near = t.X >= x0 - 4 && t.X <= x1 && foot >= y0 && foot <= y1 + 4, seen = t.X >= x0 && foot <= y1;
            if (near && !seen) _standing.Add(new(foot + 1, t, -1, default));
        }
    }

    void DrawStation(Vector2 o, Dir dir, GridStation? s)
    {
        Pic(LineArt.Station[(int)dir], o);
        if (s == null) return;
        for (var side = Dir.East; side <= Dir.North; side++)
            if (s.TakesOn(side))
                for (int i = 0; i < s.Size; i++)
                    if (Edge(s.X, s.Y, s.Size, side, i) is var (x, y) && Sim.Wired(x, y, side)) { Pic(LineArt.Lead[(int)side][i], o); DrawDrop(x, y, side); }
    }

    void DrawTower(int x, int y, GridTower? t) => Pic(LineArt.Tower[t != null ? TurnOf(t) : TurnAt(_linePlan, x, y)], Corner(x, y));
    /// <summary>So stünde ein Mast hier.</summary>
    int TurnAt(World.LinePlan plan, int x, int y) => TurnOf(new Vector2(x + 1, y + 1), plan.From(x, y), Sim.EdgeAt(x, y) is { } side ? new Vector2(x + 1, y + 1) + Way(side) : null);

    void DrawLineShadow(Entity e) => Pic(e is GridTower t ? LineArt.TowerShadow[TurnOf(t)] : LineArt.StationShadow[(int)e.Dir], Corner(e.X, e.Y));

    /// <summary>Ein Mast ist unten breit und oben schmal.</summary>
    static bool TowerCovers(GridTower t, Vector2 p)
    {
        var o = Corner(t.X, t.Y); float down = (p.Y - o.Y + 170) / 270;
        return down is >= 0 and <= 1 && Math.Abs(p.X - o.X - TileW) < 10 + 44 * down;
    }
    static Rect2 TowerBox(int x, int y) => new(x * TileW + 10, y * TileH - 172, 108, 272);

    // ---- Seile ----

    void DrawLongLine()
    {
        if (Sim.Towers.Count == 0) return;
        bool live = Sim.ExportKw > 0;
        foreach (var t in Sim.Towers) if (t.From != null) DrawSpan(EndOf(t.From), EndOf(t), MidOf(t.From).DirectionTo(MidOf(t)), live && OnWay(t));
        if (Sim.ExitTower is { } last) DrawWayOut(EndOf(last), Way(Sim.ExitSide), live);
    }

    /// <summary>Ein toter Seitenarm führt keinen Strom.</summary>
    bool OnWay(GridTower t)
    {
        for (var o = Sim.ExitTower; o != null; o = o.From as GridTower) if (o == t) return true;
        return false;
    }

    void DrawSpan(LineEnd a, LineEnd b, Vector2 along, bool live, float alpha = 1, bool fade = false)
    {
        var view = (GetCanvasTransform().AffineInverse() * GetViewportRect()).Grow(MostSag);
        if (!view.Intersects(new Rect2(a.At, Vector2.Zero).Expand(b.At).GrowIndividual(40, 180, 340, 160))) return;
        // Beide Enden von links nach rechts gezählt, sonst kreuzten sich die Seile
        var right = along.Orthogonal();
        bool turnA = a.Arm.Dot(right) < 0, turnB = b.Arm.Dot(right) < 0;
        if (a.Tips.Length > LineArt.Wires && b.Tips.Length > LineArt.Wires) LongWire(a.At + a.Tips[^1], b.At + b.Tips[^1], false, 0.7f * alpha, fade);
        for (int i = 0; i < LineArt.Wires; i++) LongWire(a.At + a.Tips[turnA ? LineArt.Wires - 1 - i : i], b.At + b.Tips[turnB ? LineArt.Wires - 1 - i : i], live, alpha, fade);
    }

    /// <summary>Vom letzten Mast über den Kartenrand.</summary>
    void DrawWayOut(LineEnd last, Vector2 way, bool live, float alpha = 1) =>
        DrawSpan(last, EndAt(0, 0, LineArt.TurnFor(way)) with { At = last.At + way * Beyond * new Vector2(TileW, TileH) }, way, live, alpha, true);

    void LongWire(Vector2 a, Vector2 b, bool live, float alpha, bool fade)
    {
        const int parts = 24;
        var line = new Vector2[parts + 1];
        float sag = Mathf.Min(MostSag, a.DistanceTo(b) * LongSag);
        for (int i = 0; i <= parts; i++)
        {
            float t = (float)i / parts;
            line[i] = a.Lerp(b, t) + new Vector2(0, sag * 4 * t * (1 - t));
        }
        var color = new Color(live ? WireLive : WireDead, alpha);
        if (!fade)
        {
            DrawPolyline(line, new Color(WireShade, WireShade.A * alpha * 0.6f), 4);
            DrawPolyline(line, color, 2);
            return;
        }
        var colors = new Color[line.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color(color, alpha * Mathf.Clamp(1.1f - 1.25f * i / parts, 0, 1));
        DrawPolylineColors(line, colors, 2);
    }

    // ---- Beim Bauen ----

    /// <summary>Ein Stück der Leitung, wie es nach dem Bauen aussähe.</summary>
    LineEnd PlannedEnd(Entity e) => e is GridStation s ? EndAt(s) : Sim.At(e.X, e.Y) is GridTower built ? EndOf(built) : EndAt(e.X, e.Y, PlannedTurn((GridTower)e));
    int PlannedTurn(GridTower t)
    {
        GridTower? next = null;
        foreach (var o in _linePlan.Towers) if (o.From == t) { next = o; break; }
        return TurnOf(MidOf(t), t.From, next != null ? MidOf(next) : Sim.EdgeAt(t.X, t.Y) is { } side ? MidOf(t) + Way(side) : null);
    }

    /// <summary>Geplantes Umspannwerk und geplante Masten, schon so gedreht, wie sie stehen werden.</summary>
    void DrawPlannedLine()
    {
        if (Sim.Station == null && _linePlan.Station is { } station) Pic(LineArt.Station[(int)station.Dir], Corner(station.X, station.Y), Ghost);
        if (_linePlan.Towers.Count == Sim.Towers.Count && Sim.Station != null) return;
        foreach (var t in _linePlan.Towers)
        {
            bool stands = Sim.At(t.X, t.Y) is GridTower;
            if (!stands) Pic(LineArt.Tower[PlannedTurn(t)], Corner(t.X, t.Y), Ghost);
            if (t.From is { } from && !(stands && Sim.At(from.X, from.Y) is GridTower or GridStation)) DrawSpan(PlannedEnd(from), PlannedEnd(t), MidOf(from).DirectionTo(MidOf(t)), false, 0.35f);
        }
    }

    /// <summary>Mit einem Mast in der Hand hängt die Leitung schon daran, und am Rand der Karte geht sie gleich hinaus. Wie weit es bis zum nächsten sein darf, zeigt der Kreis.</summary>
    void DrawLinePlan(EntityKind kind, int x, int y)
    {
        if (kind != EntityKind.GridTower) return;
        var at = new Vector2(x + 1, y + 1);
        var from = _linePlan.From(x, y);
        Entity? near = from ?? _linePlan.Station;
        if (from == null) foreach (var t in _linePlan.Towers) if (t.From != null && MidOf(t).DistanceTo(at) < MidOf(near!).DistanceTo(at)) near = t;
        if (near != null)
        {
            var ring = new Vector2[97];
            for (int i = 0; i < ring.Length; i++) ring[i] = (MidOf(near) + Vector2.FromAngle(i * Mathf.Tau / 96) * ExportRules.Span) * new Vector2(TileW, TileH);
            DrawPolyline(ring, new Color(ReachColor, from == null ? 0.6f : 0.3f), 3);
        }
        if (from == null || !Sim.FitsPlan(kind, x, y)) return;
        var end = EndAt(x, y, TurnAt(_linePlan, x, y));
        DrawSpan(PlannedEnd(from), end, MidOf(from).DirectionTo(at), true, 0.7f);
        if (Sim.EdgeAt(x, y) is { } way) DrawWayOut(end, Way(way), true, 0.7f);
    }

    /// <summary>Was an dieser Stelle aus der Leitung würde, für den Hinweis an der Maus.</summary>
    internal string LineTip(EntityKind kind, int x, int y)
    {
        if (kind == EntityKind.GridStation) return T("Kabel an drei Seiten, Fernleitung an der vierten");
        var plan = _linePlan;
        if (plan.Station == null) return T("zuerst das Umspannwerk");
        if (plan.From(x, y) == null) return T($"zu weit weg, höchstens {Units.Length(ExportRules.Span)} bis zum nächsten");
        return Sim.EdgeAt(x, y) != null ? T("von hier geht sie hinaus") : T($"noch {Units.Length(Math.Ceiling(Sim.MapEdge(x, y).far / 2.0) - ExportRules.EdgeReach)} bis zum Rand");
    }
}
