using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Draufzeigen: die Strecke unter der Maus finden und für den Umriss zeichnen. Wie weit eine Strecke reicht, steht in sim/Routes.cs.
public partial class WorldView
{
    /// <summary>Unter der Maus, und das angeklickte Band, solange seine Übersicht offen ist.</summary>
    RouteOutline _outline = null!, _chosen = null!;
    internal Route? Outlined => _outline.Shown;
    internal Route? Chosen => _chosen.Shown;
    /// <summary>Solange der Umriss gezeichnet wird, malen alle Bausteine auf seinen Knoten.</summary>
    CanvasItem? _on;

    void ShowRoute()
    {
        var open = Main.IsFar || Main.OnlyRegion || Main.Traveling ? null : Main.DetailRoute;
        _chosen.Show(open, _daylight.Bright);
        bool free = Main.Tool == Tool.None && !Main.IsFar && !Main.OnlyRegion && !Main.Traveling && !Main.HudCovers(Main.MouseScreen);
        var e = free ? Main.Pointed : null;
        var route = Route.At(Sim, e, PointsOver(e));
        _outline.Show(route != null && route.Same(open) ? null : route, _daylight.Bright);
    }

    /// <summary>Zeigt die Maus auf einer Brücke auf das, was oben liegt?</summary>
    internal bool PointsOver(Entity? e) => e switch
    {
        Crossing => Main.MouseWorld.Y < (e.Y + 1) * TileH - 20, // darunter sieht man die Öffnung, aus der das untere Band kommt
        Pipe { IsBridge: true } => Math.Abs(Main.MouseWorld.X - CellCenter(e.X, e.Y).X) < 9,
        _ => false,
    };

    /// <summary>Das Kabel über einem Band, wenn die Maus wirklich auf ihm steht. Daneben ist das Band gemeint.</summary>
    Cable? CableAbove(Entity on, Vector2 p)
    {
        if (Sim.CableAt(on.X, on.Y) is not { } c) return null;
        const float reach = 8;
        var at = p - CellCenter(c.X, c.Y) + new Vector2(0, CableHeight + (on is Crossing ? DeckLift : 0));
        bool To(Dir d) => Sim.Links(c.X, c.Y, d);
        bool lies = Math.Abs(at.Y) < reach && (at.X > -reach || To(Dir.West)) && (at.X < reach || To(Dir.East))
            || Math.Abs(at.X) < reach && (at.Y > -reach || To(Dir.North)) && (at.Y < reach || To(Dir.South));
        return lies ? c : null;
    }

    /// <summary>Roter Kasten beim Abreißen. Über einem Band umschließt er nur das Kabel, damit man sieht, was von beiden verschwindet.</summary>
    Rect2 MarkOf(EntityKind k, int x, int y)
    {
        if (k != EntityKind.Cable || Sim.At(x, y) is not { } on) return BoxOf(k, x, y);
        var half = new Vector2(22, 17);
        return new Rect2(CellCenter(x, y) - new Vector2(0, CableHeight + (on is Crossing ? DeckLift : 0)) - half, 2 * half);
    }

    void PaintRoute(CanvasItem on, Route route)
    {
        var (x0, y0, x1, y1) = InView();
        _on = on; float alpha = _alpha; _alpha = 1;
        foreach (var p in route.Pieces)
        {
            var (e, o) = (p.On, Corner(p.On.X, p.On.Y));
            if (e.X < x0 || e.X > x1 || e.Y < y0 || e.Y > y1) continue;
            switch (e)
            {
                case Belt b: DrawBelt(b.X, b.Y, b.Dir, b); break;
                case Splitter s: DrawSplitter(o, s.X, s.Y, s.Dir, s); break;
                case Crossing c when p.Way == Crossing.WaysOf(c.Dir).Under: DrawUnder(c.X, c.Y, c.Dir, c); break;
                case Crossing c: DrawLane(o, c.X, c.Y, p.Way, BeltLook.Deck(p.Way, EndsOf(c.X, c.Y))[0]); break;
                case Cable c: PaintCable(c, p.Sides); break;
                // Gerade Rohre ohne ihre Schellen, sonst wird der Strich unruhig
                case Pipe when (p.Sides & 15) == 5: Atlas.Fill(on, new Rect2(o + new Vector2(0, 12), new Vector2(TileW, 14)), Colors.White); break;
                case Pipe when (p.Sides & 15) == 10: Atlas.Fill(on, new Rect2(o + new Vector2(24, -8), new Vector2(16, TileH + 2)), Colors.White); break;
                case Pipe: Pic(Atlas.Oil.PipeOf(Fluid.None).Pipe[p.Sides & 15], o); break;
            }
        }
        _on = null; _alpha = alpha;
    }

    /// <summary>Nur die Leitung, ohne Bock und Bügel.</summary>
    void PaintCable(Cable c, int sides)
    {
        bool high = Sim.At(c.X, c.Y) is Crossing;
        _lift = high ? DeckLift : 0;
        foreach (var side in BackToFront)
        {
            if ((sides & 1 << (int)side) == 0) continue;
            DrawArm(c.X, c.Y, c, side);
            if (high && side != Dir.North && Sim.At(c.X + side.Dx(), c.Y + side.Dy()) is not Crossing) DrawRiser(_on!, c.X, c.Y, side, side == Dir.South ? 6 : -7, side == Dir.South ? 15 : 3, Looks.Cable(Sim), false, Colors.White);
        }
        int links = LinksAt(c.X, c.Y);
        if (links >= 3) Pic(CableLook.Joint, CableCorner(c.X, c.Y)); else if (links <= 1) Pic(CableLook.Plug, CableCorner(c.X, c.Y));
        _lift = 0;
    }
}
