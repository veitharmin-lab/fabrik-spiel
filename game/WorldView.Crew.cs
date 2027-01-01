using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Zeichnet Figur, Gehilfen und Bauaufträge. Was jemand tut, sieht man am Werkzeug und an der Haltung.
public partial class WorldView
{
    /// <summary>Blickrichtung der Figur: 0 = Osten, dann im Uhrzeigersinn in Achteln.</summary>
    internal int Facing { get; private set; } = 0;
    float _walk;
    long _coalByHand;

    /// <summary>Fußpunkt in Weltkoordinaten, weich zwischen zwei Ticks.</summary>
    public Vector2 PositionOf(Worker w) => new(
        (float)(w.PrevX + (w.X - w.PrevX) * Main.Alpha) * TileW,
        (float)(w.PrevY + (w.Y - w.PrevY) * Main.Alpha) * TileH);

    static Vector2 CenterOf(Order o) => new((o.X + o.Size / 2f) * TileW, (o.Y + o.Size / 2f) * TileH);

    void ProcessCrew(float delta)
    {
        var p = Sim.Player;
        bool walking = p.X != p.PrevX || p.Y != p.PrevY;
        _walk = walking && !Main.Paused ? _walk + delta * 11 : 0;
        // Beim Hacken zur Kohle, beim Laufen nach vorn, mit einem Bauteil in der Hand zur Baustelle, sonst wie zuletzt
        if (p.Mining && p.MineTarget is var (mx, my)) Face(mx + 0.5 - p.X, my + 0.5 - p.Y);
        else if (walking) Face(p.X - p.PrevX, p.Y - p.PrevY);
        else if (Main.KindOf(Main.Tool) != null) Face(Main.MouseWorld.X / TileW - p.X, Main.MouseWorld.Y / TileH - p.Y);
        if (p.CoalByHand > _coalByHand && p.MineTarget is var (x, y)) Popup($"+{Units.Mass(1)}", CellCenter(x, y));
        _coalByHand = p.CoalByHand;
    }

    void Face(double x, double y)
    {
        if (x * x + y * y > 1e-6) Facing = ((int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) + 8) % 8;
    }

    /// <summary>Gebäude von hinten nach vorn, die Figur steht dazwischen.</summary>
    void DrawBuildingsAndPlayer()
    {
        var p = Sim.Player;
        bool drawn = false, hidden = false;
        var at = PositionOf(p);
        _standing.Sort((a, b) => a.Front != b.Front ? a.Front.CompareTo(b.Front) : (a.Building?.X ?? a.At.X / TileW).CompareTo(b.Building?.X ?? b.At.X / TileW));
        foreach (var s in _standing)
        {
            // Rotoren ragen über die Nachbarn, deshalb kommen sie erst nach allem, was in derselben Reihe steht
            if (_rotors.Count > 0 && s.Front > _rotorRow) DrawRotors();
            if (!drawn && s.Front > at.Y / TileH) { DrawRotors(); DrawPlayer(at, 1); drawn = true; }
            if (s.Building is Turbine t) { _rotors.Add(t); _rotorRow = s.Front; }
            Rect2 cover;
            if (s.Building is { } e)
            {
                DrawBuilding(e.Kind, e.X, e.Y, e.Dir, e, 1);
                DrawArmsBefore(e.X, e.Y + e.Size, e.Size);
                cover = CoverOf(e);
            }
            else if (s.Part is { } part)
            {
                DrawPart(part);
                var body = part.Body[StageOf(part)];
                cover = new Rect2(s.At + body.Offset, body.Source.Size * Atlas.Scale);
            }
            else
            {
                var tree = _style.Trees[s.Tree];
                Pic(tree, s.At);
                cover = new Rect2(s.At + tree.Offset, tree.Source.Size * Atlas.Scale);
            }
            hidden |= drawn && cover.HasPoint(at - new Vector2(0, 20));
        }
        DrawRotors();
        if (ShowFigures) DrawAllFigures();
        if (!drawn) DrawPlayer(at, 1);
        else if (hidden) DrawPlayer(at, 0.35f); // hinter Gebäuden durchscheinen lassen
    }

    readonly List<Turbine> _rotors = new();
    float _rotorRow;
    void DrawRotors()
    {
        foreach (var t in _rotors) DrawRotor(t.Kind, Corner(t.X, t.Y), t);
        _rotors.Clear();
    }

    // ---- Aufträge ----

    void DrawOrderMarks()
    {
        foreach (var o in Sim.Orders)
            if (o.Type == OrderType.Remove)
            {
                var r = MarkOf(o.Kind, o.X, o.Y);
                DrawRect(r, new Color(1, 0.25f, 0.15f, 0.22f));
                DrawRect(r.Grow(-2), new Color(1, 0.35f, 0.25f, 0.7f), false, 2);
            }
    }

    static Vector2 OnRing(Vector2 at, int i, double radius)
    {
        float a = i * Mathf.Tau / 48;
        return at + new Vector2(Mathf.Cos(a) * TileW, Mathf.Sin(a) * TileH) * (float)radius;
    }

    void Ring(Vector2 at, double radius)
    {
        var ring = new Vector2[49];
        for (int i = 0; i < ring.Length; i++) ring[i] = OnRing(at, i, radius);
        DrawPolyline(ring, new Color(1, 1, 1, 0.16f), 3);
    }

    /// <summary>Baubereiche der Figur und, wenn Bots mitbauen können, auch ihre.</summary>
    void DrawReach(bool helpers)
    {
        Ring(PositionOf(Sim.Player), CrewRules.PlayerReach);
        if (helpers) foreach (var h in Sim.Helpers) Ring(PositionOf(h), Sim.HelperReach);
    }

    /// <summary>Außerhalb der Sicht wird die Welt mit weichem Rand dunkel.</summary>
    void DrawSight()
    {
        var at = PositionOf(Sim.Player);
        Color clear = new(0.03f, 0.04f, 0.06f, 0), dark = new(clear, 0.6f * _daylight.Color.G); // nachts ist es ohnehin dunkel
        if (Sim.HasCameras) { DrawSightWithCameras(dark); return; }
        int far = 2 * Math.Max(Sim.Width, Sim.Height); // bis über jeden Rand der Karte hinaus
        for (int i = 0; i < 48; i++)
        {
            Vector2 a = OnRing(at, i, CrewRules.Sight - 0.5), b = OnRing(at, i + 1, CrewRules.Sight - 0.5);
            Vector2 c = OnRing(at, i, CrewRules.Sight + 2), d = OnRing(at, i + 1, CrewRules.Sight + 2);
            DrawPolygon(new[] { a, b, d, c }, new[] { clear, clear, dark, dark });
            DrawPolygon(new[] { c, d, OnRing(at, i + 1, far), OnRing(at, i, far) }, new[] { dark, dark, dark, dark });
        }
    }

    // ---- Figur ----

    /// <summary>Mensch im Arbeitsanzug. Im Rucksack sieht man die Kohle, und wer bauen will, hält das Bauteil in der Hand.</summary>
    void DrawPlayer(Vector2 at, float alpha)
    {
        var p = Sim.Player;
        int fill = p.Pocket == 0 ? 0 : p.Pocket < CrewRules.PocketSize * 3 / 4 ? 1 : 2;
        EntityKind? cargo = !p.Mining && alpha >= 1 ? Main.KindOf(Main.Tool) : null;
        DrawFigure(at, fill, Facing, p.Mining, _walk, cargo, alpha);
    }

    /// <summary>Wo das Bauteil vor der Figur hängt, je Blickrichtung.</summary>
    static readonly Vector2[] Hands = { new(16, -22), new(12, -18), new(0, -16), new(-12, -18), new(-16, -22), new(-12, -26), new(0, -28), new(12, -26) };

    void DrawFigure(Vector2 at, int fill, int facing, bool mining, float walk, EntityKind? cargo, float alpha)
    {
        var figure = Atlas.Player[fill][facing];
        var (pic, shadow) = mining ? (figure.Mine[(int)(_time * 10) % 4], figure.MineShadow)
            : walk > 0 ? (figure.Walk[(int)(walk * 1.1f) % 6], figure.WalkShadow)
            : (figure.Stand[0], figure.StandShadow);
        float old = _alpha; _alpha = alpha;
        if (alpha >= 1) Pic(shadow, at);
        bool away = facing >= 5; // von hinten gesehen verdeckt die Figur, was sie trägt
        if (away && cargo is { } behind) DrawCargo(behind, at + Hands[facing]);
        Pic(pic, at);
        if (!away && cargo is { } front) DrawCargo(front, at + Hands[facing]);
        _alpha = old;
    }

    /// <summary>Für Bilder zum Prüfen: alle Richtungen stehend, laufend, hackend und mit jedem Bauteil.</summary>
    internal bool ShowFigures;
    void DrawAllFigures()
    {
        var at = PositionOf(Sim.Player) + new Vector2(-280, -190);
        for (int d = 0; d < 8; d++)
            for (int row = 0; row < 6; row++)
                DrawFigure(at + new Vector2(d * 80, row * 80), row % 3, d, row == 2, row == 1 ? 1 + d : 0, row < 3 ? null : new[] { EntityKind.Belt, EntityKind.Plant, EntityKind.Miner }[row - 3], 1);
    }

    // ---- Gehilfen ----

    /// <summary>Kleine Flugdrohne. Sie trägt das Bauteil zu dem Bauplan, an dem es gebraucht wird. Höhere Stufen haben mehr Rotoren.</summary>
    void DrawHelpers()
    {
        var pics = Atlas.Helper[Math.Clamp(Sim.HelperLevel, 1, Atlas.Helper.Length) - 1];
        for (int i = 0; i < Sim.Helpers.Count; i++)
        {
            var h = Sim.Helpers[i];
            var ground = PositionOf(h);
            var c = ground - new Vector2(0, 22 + 3 * Mathf.Sin(_time * 3 + i * 1.7f));
            Pic(Atlas.HelperShadow, ground);
            if (h.Target is { Type: OrderType.Build } o) DrawCargo(o.Kind, c + new Vector2(0, 6));
            Pic(pics[(int)(_time * 24 + i) % 4], c);
        }
    }

    void DrawCargo(EntityKind kind, Vector2 c) => Pic(Atlas.Cargo(kind), c - CellHalf);
}
