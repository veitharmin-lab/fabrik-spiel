using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Zeichnet Figur, Gehilfen und Bauaufträge. Was jemand tut, sieht man am Werkzeug und an der Haltung.
public partial class WorldView
{
    float _facing = 1, _walk;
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
        if (p.X != p.PrevX) _facing = Math.Sign(p.X - p.PrevX);
        float look = Main.MouseWorld.X - PositionOf(p).X;
        if ((p.Mining || Main.KindOf(Main.Tool) != null) && Math.Abs(look) > 4) _facing = Math.Sign(look);
        if (p.CoalByHand > _coalByHand && p.MineTarget is var (x, y)) Popup("+1", CellCenter(x, y));
        _coalByHand = p.CoalByHand;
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
            if (!drawn && s.Front > at.Y / TileH) { DrawPlayer(at, 1); drawn = true; }
            Rect2 cover;
            if (s.Building is { } e)
            {
                DrawBuilding(e.Kind, e.X, e.Y, e.Dir, e, 1);
                cover = new Rect2(e.X * TileW, e.Y * TileH - HeightOf(e.Kind), e.Size * TileW, e.Size * TileH + HeightOf(e.Kind));
            }
            else
            {
                var tree = Atlas.Tree[s.Tree];
                Pic(tree, s.At);
                cover = new Rect2(s.At + tree.Offset, tree.Source.Size * Atlas.Scale);
            }
            hidden |= drawn && cover.HasPoint(at - new Vector2(0, 20));
        }
        if (!drawn) DrawPlayer(at, 1);
        else if (hidden) DrawPlayer(at, 0.35f); // hinter Gebäuden durchscheinen lassen
    }

    // ---- Aufträge ----

    /// <summary>Baupläne als blasse Vorschau.</summary>
    void DrawOrders()
    {
        foreach (var o in Sim.Orders)
            if (o.Type == OrderType.Build)
            {
                DrawBuilding(o.Kind, o.X, o.Y, o.Dir, null, 0.35f);
                DrawRect(new Rect2(o.X * TileW + 2, o.Y * TileH + 2, o.Size * TileW - 4, o.Size * TileH - 4), new Color(0.55f, 0.8f, 1, 0.45f), false, 2);
            }
    }

    void DrawOrderMarks()
    {
        foreach (var o in Sim.Orders)
            if (o.Type == OrderType.Remove)
            {
                float h = HeightOf(o.Kind);
                var r = new Rect2(o.X * TileW, o.Y * TileH - h, o.Size * TileW, o.Size * TileH + h);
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
        Color clear = new(0.03f, 0.04f, 0.06f, 0), dark = new(clear, 0.6f);
        for (int i = 0; i < 48; i++)
        {
            Vector2 a = OnRing(at, i, CrewRules.Sight - 0.5), b = OnRing(at, i + 1, CrewRules.Sight - 0.5);
            Vector2 c = OnRing(at, i, CrewRules.Sight + 2), d = OnRing(at, i + 1, CrewRules.Sight + 2);
            DrawPolygon(new[] { a, b, d, c }, new[] { clear, clear, dark, dark });
            DrawPolygon(new[] { c, d, OnRing(at, i + 1, 150), OnRing(at, i, 150) }, new[] { dark, dark, dark, dark });
        }
    }

    // ---- Figur ----

    /// <summary>Mensch im Arbeitsanzug. Im Rucksack sieht man die Kohle, und wer bauen will, hält das Bauteil in der Hand.</summary>
    void DrawPlayer(Vector2 at, float alpha)
    {
        var p = Sim.Player;
        int fill = p.Pocket == 0 ? 0 : p.Pocket < CrewRules.PocketSize * 3 / 4 ? 1 : 2;
        var figure = Atlas.Player[fill][_facing > 0 ? 0 : 1];
        var (pic, shadow) = p.Mining ? (figure.Mine[(int)(_time * 10) % 4], figure.MineShadow)
            : _walk > 0 ? (figure.Walk[(int)(_walk * 1.1f) % 6], figure.WalkShadow)
            : (figure.Stand[0], figure.StandShadow);
        float old = _alpha; _alpha = alpha;
        if (alpha >= 1) Pic(shadow, at);
        Pic(pic, at);
        if (!p.Mining && alpha >= 1 && Main.KindOf(Main.Tool) is { } kind) DrawCargo(kind, at + new Vector2(_facing * 16, -22));
        _alpha = old;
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
