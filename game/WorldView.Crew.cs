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
        foreach (var e in _buildings)
        {
            if (!drawn && e.Y + e.Size > at.Y / TileH) { DrawPlayer(at, 1); drawn = true; }
            DrawBuilding(e.Kind, e.X, e.Y, e.Dir, e, 1);
            hidden |= drawn && new Rect2(e.X * TileW, e.Y * TileH - HeightOf(e.Kind), e.Size * TileW, e.Size * TileH + HeightOf(e.Kind)).HasPoint(at - new Vector2(0, 20));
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

    /// <summary>Mensch im Arbeitsanzug: Helmlampe, Materialrucksack, Spitzhacke zum Abbauen, und wer bauen will, hält das Bauteil in der Hand.</summary>
    void DrawPlayer(Vector2 at, float alpha)
    {
        var p = Sim.Player;
        float f = _facing, swing = Mathf.Sin(_walk), bob = Mathf.Abs(Mathf.Cos(_walk)) * (_walk > 0 ? 3 : 0);
        Color C(float r, float g, float b) => new(r, g, b, alpha);
        if (alpha >= 1) Ellipse(at + new Vector2(5, 1), 19, 8, ShadowColor);

        // Beine
        DrawRect(new Rect2(at.X - 9 + swing * 4, at.Y - 13, 7, 13), C(0.22f, 0.25f, 0.32f));
        DrawRect(new Rect2(at.X + 2 - swing * 4, at.Y - 13, 7, 13), C(0.27f, 0.30f, 0.38f));
        var body = at - new Vector2(0, 12 + bob);
        // Rucksack, der Kohlehaufen wächst mit dem Inhalt
        Box(body + new Vector2(f > 0 ? -20 : 8, -24), new Vector2(12, 7), 0, 15, C(0.42f, 0.33f, 0.22f));
        if (p.Pocket > 0) Ellipse(new Vector2(body.X + (f > 0 ? -14 : 14), body.Y - 38), 7, 3 + 5f * p.Pocket / CrewRules.PocketSize, new Color(OreDark, alpha)); // Kohle schaut heraus
        // Körper und Kopf
        Box(body + new Vector2(-11, -7), new Vector2(22, 7), 0, 18, C(0.93f, 0.50f, 0.16f));
        DrawRect(new Rect2(body.X - 11, body.Y - 9, 22, 3), C(0.95f, 0.90f, 0.55f)); // Warnstreifen
        var head = body - new Vector2(0, 31);
        Ellipse(head + new Vector2(f * 2, 3), 9, 8, C(0.90f, 0.70f, 0.55f));
        Ellipse(head - new Vector2(0, 3), 12, 8, C(0.97f, 0.80f, 0.22f));
        DrawRect(new Rect2(head.X + (f > 0 ? 0 : -15), head.Y - 1, 15, 3), C(0.80f, 0.62f, 0.14f)); // Schirm zeigt die Blickrichtung
        Ellipse(head + new Vector2(f * 9, -5), 3, 3, C(1, 1, 0.85f));

        var hand = body + new Vector2(f * 11, -13);
        if (p.Mining)
        {
            float a = -0.5f + 1.3f * Mathf.Abs(Mathf.Sin(_time * 8));
            var dir = new Vector2(f * Mathf.Cos(a), Mathf.Sin(a));
            var tip = hand + dir * 25;
            var side = new Vector2(-dir.Y, dir.X);
            DrawLine(hand - dir * 5, tip, C(0.55f, 0.38f, 0.20f), 4);
            DrawPolyline(new[] { tip + side * 13 - dir * 6, tip + side * 5, tip - side * 5, tip - side * 13 - dir * 6 }, C(0.78f, 0.82f, 0.87f), 5);
        }
        DrawLine(body + new Vector2(f * 3, -19), hand, C(0.80f, 0.40f, 0.10f), 7);
        Ellipse(hand, 4, 4, C(0.25f, 0.22f, 0.20f));
        if (!p.Mining && alpha >= 1 && Main.KindOf(Main.Tool) is { } kind) DrawCargo(kind, hand + new Vector2(f * 6, 1));
    }

    // ---- Gehilfen ----

    /// <summary>
    /// Kleine Flugdrohne mit Greifarmen. Sie trägt das Bauteil zu dem Bauplan, an dem es gebraucht wird. Höhere Stufen haben mehr Rotoren und einen kräftigeren Rumpf.
    /// </summary>
    void DrawHelpers()
    {
        int level = Sim.HelperLevel;
        for (int i = 0; i < Sim.Helpers.Count; i++)
        {
            var h = Sim.Helpers[i];
            var ground = PositionOf(h);
            var c = ground - new Vector2(0, 52 + 3 * Mathf.Sin(_time * 3 + i * 1.7f));
            float size = level >= 3 ? 1.1f : 1.3f + 0.15f * (level - 1);
            Ellipse(ground + new Vector2(8, 4), 13 * size, 6 * size, ShadowColor);

            var o = h.Target;
            float open = o == null ? 5 : 9; // Greifer schließen sich ohne Ladung
            foreach (int s in new[] { -1, 1 })
                DrawPolyline(new[] { c + new Vector2(s * 7, 4) * size, c + new Vector2(s * open, 13) * size, c + new Vector2(s * (open - 4), 19) * size }, new Color(0.32f, 0.34f, 0.38f), 3);
            if (o is { Type: OrderType.Build }) DrawCargo(o.Kind, c + new Vector2(0, 17 * size));

            var hull = level switch { 1 => new Color(0.62f, 0.72f, 0.42f), 2 => new Color(0.35f, 0.66f, 0.62f), _ => new Color(0.90f, 0.62f, 0.24f) };
            Box(c - new Vector2(11, 5) * size, new Vector2(22, 11) * size, 0, 9 * size, hull);
            Ellipse(c + new Vector2(0, 1), 5 * size, 4 * size, new Color(0.12f, 0.16f, 0.20f)); // Auge
            Ellipse(c + new Vector2(1, 0), 2, 2, o == null ? new Color(0.5f, 0.75f, 0.9f) : new Color(1, 0.85f, 0.4f));

            int rotors = level == 1 ? 1 : level == 2 ? 2 : 4;
            for (int r = 0; r < rotors; r++)
            {
                var off = rotors switch { 1 => Vector2.Zero, 2 => new Vector2(r * 26 - 13, 0), _ => new Vector2(r % 2 * 28 - 14, r / 2 * 12 - 6) } * size;
                var top = c + off - new Vector2(0, 16 * size);
                DrawLine(top + new Vector2(0, 8), top, new Color(0.3f, 0.3f, 0.33f), 3);
                float w = Mathf.Abs(Mathf.Cos(_time * 30 + r)) * 0.4f + 0.6f;
                Ellipse(top, 14 * size * w, 4 * size, new Color(0.85f, 0.9f, 0.95f, 0.45f));
            }
        }
    }

    void DrawCargo(EntityKind kind, Vector2 c)
    {
        switch (kind)
        {
            case EntityKind.Belt:
                Box(c - new Vector2(8, 3), new Vector2(16, 8), 0, 4, new Color(0.24f, 0.24f, 0.27f));
                DrawRect(new Rect2(c.X - 8, c.Y - 7, 16, 2), new Color(0.52f, 0.50f, 0.42f));
                break;
            case EntityKind.Cable:
                Ellipse(c, 9, 7, new Color(0.16f, 0.16f, 0.17f)); Ellipse(c, 4, 3, new Color(0.62f, 0.47f, 0.25f)); // Kabelrolle
                break;
            case EntityKind.Miner: Box(c - new Vector2(7, 3), new Vector2(14, 8), 0, 8, new Color(0.85f, 0.62f, 0.20f)); break;
            default: Box(c - new Vector2(7, 3), new Vector2(14, 8), 0, 8, new Color(0.50f, 0.43f, 0.42f)); break;
        }
    }
}
