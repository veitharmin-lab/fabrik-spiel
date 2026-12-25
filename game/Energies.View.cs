using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Solar auf der Karte. Module sind Boden: Sie liegen über den Kabeln und unter allem anderen. Spiegel drehen sich mit der Sonne,
// der Kopf des Turms glüht so hell, wie Licht auf ihn fällt, und der Sand im Speicher zeigt, wie viel darin ist.
public partial class WorldView
{
    /// <summary>Uhrzeit als Anteil am Tag, 0 = Sonnenaufgang.</summary>
    float DayTime => TimeOfDay ?? (Sim.DayTick + Main.Alpha) / World.DayTicks;
    const float Dusk = (float)SunRules.Sunset / World.DayTicks;
    /// <summary>Höhe der Sonne von 0 bis 1.</summary>
    float SunHigh => TimeOfDay is { } t ? SunRules.ArcAt((int)(t * World.DayTicks)) / (float)SunRules.Full : Math.Max(0, Sim.SunArc) / (float)SunRules.Full;

    // ---- Module ----

    void DrawModules(int x0, int y0, int x1, int y1)
    {
        if (Sim.Modules.Count == 0) return;
        _modules.Clear();
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Sim.At(x, y) is SunModule m && m.X == x && m.Y == y) _modules.Add(m);
        foreach (var m in _modules) Pic(Atlas.Sun.ModuleShadow, Corner(m.X, m.Y));
        // Ein ruhiger Reflex wandert einmal am Tag über die Fläche
        int shine = DayTime < Dusk ? (int)(DayTime / Dusk * 8) : -1;
        foreach (var m in _modules)
        {
            var o = Corner(m.X, m.Y);
            var art = Atlas.Sun.ModuleOf(m.Kind);
            Pic(art.Body[ModuleLook(m.X, m.Y)], o);
            for (int d = 0; d < 4; d++) Pic(Railed(m.X, m.Y, (Dir)d) ? art.Rail[d] : art.Edge[d], o);
            if (m.Sooty) Pic(art.Soot, o);
            else if (shine >= 0 && Shapes.Hash(m.X, m.Y) % 3 == 0) Pic(art.Shine[Math.Min(shine, 7)], o);
        }
    }
    readonly List<SunModule> _modules = new();

    /// <summary>Vorschau: mit Schienen zu dem, was schon liegt.</summary>
    void DrawModulePlan(EntityKind kind, Vector2 o, int x, int y)
    {
        var art = Atlas.Sun.ModuleOf(kind);
        Pic(art.Body[ModuleLook(x, y)], o);
        for (int d = 0; d < 4; d++) Pic(Railed(x, y, (Dir)d) ? art.Rail[d] : art.Edge[d], o);
    }

    static int ModuleLook(int x, int y) { (x, y) = (x / 3, y / 3); return (x * 7 + y * 5 + x * y) % 3; }

    /// <summary>Liegt auf dieser Seite ein Modul oder Wechselrichter genau gegenüber? Dann führt eine Schiene hinüber.</summary>
    bool Railed(int x, int y, Dir d) => Sim.At(x + 1 + 3 * d.Dx(), y + 1 + 3 * d.Dy()) is SunModule or Inverter && Sim.At(x + 1 + 3 * d.Dx(), y + 1 + 3 * d.Dy()) is { } e && e.X == x + 3 * d.Dx() && e.Y == y + 3 * d.Dy();

    /// <summary>Was Wechselrichter und Sandspeicher zusätzlich zeigen.</summary>
    void DrawSunHub(Vector2 o, Source s)
    {
        if (s is Inverter i)
        {
            for (int d = 0; d < 4; d++)
                if (Railed(i.X, i.Y, (Dir)d) && Sim.At(i.X + 1 + 3 * ((Dir)d).Dx(), i.Y + 1 + 3 * ((Dir)d).Dy()) is SunModule) Pic(Atlas.Sun.InverterRail[d], o);
            if (i.LoadKw > 0) Pic(Atlas.Sun.InverterLoad[Math.Clamp((int)Math.Ceiling(4.0 * i.LoadKw / Math.Max(1, i.MaxKw)) - 1, 0, 3)], o);
        }
        else if (s is SandStore store) Pic(Atlas.Sun.Wheel[store.LoadKw > 0 ? (int)(_time / 0.08f) % 4 : 0], o);
    }

    // ---- Spiegel ----

    /// <summary>Stellung des Spiegels: halb zur Sonne, halb zum Turm. Null, wenn er nichts zu tun hat und nach unten klappt.</summary>
    (int turn, int tilt)? AimOf(int x, int y, SunTower? tower)
    {
        // Jeder dreht sich zu einem etwas anderen Zeitpunkt, so wandert es ruhig durch das Feld
        float t = (DayTime + (Shapes.Hash(x, y) % 1000 / 1000f - 0.5f) * 0.012f) / Dusk;
        if (tower == null || t is <= 0 or >= 1) return null;
        float a = Mathf.Pi * t, high = Mathf.DegToRad(55) * Mathf.Sin(a);
        var sun = new Vector3(Mathf.Cos(a) * Mathf.Cos(high), Mathf.Sin(high), Mathf.Sin(a) * Mathf.Cos(high));
        var up = new Vector3(tower.X + 2 - x - 1, 4.8f, tower.Y + 2 - y - 1).Normalized();
        var face = (up + sun).Normalized();
        return (Mathf.RoundToInt(Mathf.Atan2(face.Z, face.X) / (Mathf.Pi / 8)) & 15, face.Y < 0.636f ? 0 : 1);
    }

    void DrawMirror(Vector2 o, int x, int y, SunTower? tower) => Pic(AimOf(x, y, tower) is var (h, n) ? Atlas.Sun.Mirror[h][n] : Atlas.Sun.MirrorDown, o);
    void DrawMirrorShadow(Vector2 o, Mirror m) => Pic(AimOf(m.X, m.Y, m.Tower) is var (h, n) ? Atlas.Sun.MirrorShadow[h][n] : Atlas.Sun.MirrorDownShadow, o);

    // ---- Sonnenturm ----

    /// <summary>So viel Hitze zur Mittagszeit lässt den Kopf ganz hell glühen, in kW Strom.</summary>
    const float BrightKw = 24_000;

    void DrawSunTower(Vector2 o, SunTower? t)
    {
        Pic(Atlas.Sun.Tower, o);
        float light = t == null ? 0 : t.NoonKw * SunHigh / BrightKw;
        int head = light < 0.01f ? 0 : Math.Clamp(Mathf.CeilToInt(light * 5), 1, 5);
        Pic(Atlas.Sun.Head[head], o, head > 0 ? _daylight.Bright : Colors.White);
        if (t == null) { Pic(Atlas.Sun.Lift[0], o); return; }
        bool heats = t.HeatKw > 0 && !Main.Stopped;
        if (t.HeatKw > 0) Pic(Atlas.Sun.Sand[(int)(_time / 0.07f) % 4], o, _daylight.Bright);
        Pic(Atlas.Sun.Lift[heats ? (int)(_time / 0.15f) % 4 : 0], o);
        if (t.HeatKw > 0)
            foreach (var s in t.Stores)
                for (var d = Dir.East; d <= Dir.North; d++)
                    if (Docks(t, s, d)) Pic(Atlas.Sun.Spout[(int)d], o, _daylight.Bright);
        if (OnPole(t)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.SunTower, t.Dir));
    }

    /// <summary>Steht der Speicher auf dieser Seite vor der Rutsche?</summary>
    static bool Docks(SunTower t, SandStore s, Dir d) => d switch
    {
        Dir.East => s.X == t.X + 4 && s.Y - t.Y is 0 or 1, Dir.West => s.X == t.X - 3 && s.Y - t.Y is 0 or 1,
        Dir.South => s.Y == t.Y + 4 && s.X - t.X is 0 or 1, _ => s.Y == t.Y - 3 && s.X - t.X is 0 or 1,
    };

    // ---- Beim Bauen ----

    /// <summary>Beim Platzieren von Turm oder Spiegeln: So weit reicht das Licht.</summary>
    void DrawSunPlan(EntityKind kind, int x, int y)
    {
        void Reach(float cx, float cy, bool strong)
        {
            var ring = new Vector2[49];
            for (int i = 0; i < ring.Length; i++) ring[i] = OnRing(new Vector2(cx * TileW, cy * TileH), i, SunRules.TowerReach);
            DrawPolyline(ring, new Color(0.95f, 0.86f, 0.62f, strong ? 0.55f : 0.25f), 3);
        }
        if (kind == EntityKind.SunTower) Reach(x + 2, y + 2, true);
        var mine = kind == EntityKind.Mirror ? Sim.TowerFor(x, y) : null;
        foreach (var t in Sim.SunTowers) Reach(t.X + 2, t.Y + 2, t == mine || kind == EntityKind.Mirror && mine == null);
        if (mine == null) return;
        // Wohin er sein Licht wirft
        var tip = new Vector2((mine.X + 2) * TileW, (mine.Y + 2) * TileH - 210);
        DrawLine(new Vector2((x + 1) * TileW, (y + 1) * TileH - 20), tip, new Color(1, 0.93f, 0.72f, 0.35f), 3);
    }

    /// <summary>Fläche, die gerade gezogen wird: jedes Stück, das dort entstünde.</summary>
    void DrawArea(EntityKind kind)
    {
        var (from, to) = Main.AreaCorners;
        int size = World.SizeOf(kind);
        if (kind == EntityKind.Mirror) DrawSunPlan(kind, to.X, to.Y);
        int left = Math.Min(from.X, to.X), top = Math.Min(from.Y, to.Y), right = Math.Max(from.X, to.X) + (kind == EntityKind.Mirror ? 2 : 1), bottom = Math.Max(from.Y, to.Y) + (kind == EntityKind.Mirror ? 2 : 1);
        foreach (var (x, y) in Main.AreaSpots)
        {
            DrawBuilding(kind, x, y, Dir.East, null, 0.65f);
            (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + size), Math.Max(bottom, y + size));
        }
        var r = new Rect2(left * TileW, top * TileH, (right - left) * TileW, (bottom - top) * TileH);
        DrawRect(r, new Color(0.75f, 0.85f, 0.95f, 0.07f));
        DrawRect(r, new Color(0.75f, 0.85f, 0.95f, 0.9f), false, 3);
    }
}
