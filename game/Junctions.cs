using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Splitter und Bandbrücke zeichnen. Regeln in sim/Junctions.cs, Bilder und Reihenfolge in docs/baender.md.

public static partial class Atlas
{
    public static class Junction
    {
        /// <summary>[Richtung][offene Ausgänge: 1 geradeaus, 2 rechts, 4 links]. Hinten die dunkle Öffnung mit Backen, offene Seiten hell, geschlossene mit Klappe.</summary>
        public static readonly Sprite[][] Splitter = PerDir(d => Many(8, i => All[$"splitter_{d}_{i}"]));
        /// <summary>Der Drehteller in der Mitte, acht Bilder für eine Vierteldrehung.</summary>
        public static readonly Sprite[] Plate = Frames("splitter_teller", 8);

        static readonly string[] Ends = ["frei", "l", "r", "lr"];
        static readonly Sprite[][][] Decks = Many(2, d => Many(4, i => Frames($"bandbruecke_{(d == 0 ? "E" : "W")}_{Ends[i]}", 8)));
        /// <summary>Die obere Bahn, acht Bilder.</summary>
        /// <param name="ends">wo es auf gleicher Höhe weitergeht: 1 im Westen, 2 im Osten</param>
        public static Sprite[] Deck(Dir over, int ends) => Decks[over == Dir.East ? 0 : 1][ends];
        /// <summary>Schatten auf dem Band, das unten hindurchläuft.</summary>
        public static readonly Sprite[] Shade = Many(4, i => All[$"bandbruecke_innen_{Ends[i]}"]);

        /// <summary>So hoch liegt die obere Bahn über einem gewöhnlichen Band. x zählt ab der Westkante in Feldern, wie im Bild.</summary>
        public static float Rise(float x, int ends)
        {
            const float top = 18, ramp = 0.34f;
            return top * Math.Min((ends & 1) != 0 ? 1 : Mathf.SmoothStep(0, 1, x / ramp), (ends & 2) != 0 ? 1 : Mathf.SmoothStep(0, 1, (1 - x) / ramp));
        }
    }
}

public partial class WorldView
{
    int BeltFrame => (int)(_beltWay * 32) % 8;

    // ---- Ware ----

    readonly record struct Cargo(ItemType Type, Vector2 At);
    readonly List<Cargo> _cargo = new();

    void DrawCargo(List<Cargo> all) { foreach (var c in all) DrawItem(c.Type, c.At); }

    /// <summary>Alles, was gerade auf einem Band oder Splitter liegt, weich zwischen zwei Ticks. Bei einer Brücke nur die untere Bahn.</summary>
    List<Cargo> CargoOn(Entity? e)
    {
        _cargo.Clear();
        switch (e)
        {
            case Belt b: AddLane(b, null); break;
            case Crossing c: AddLane(c.Under, null); break;
            case Splitter s:
                for (int i = -1; i < Splitter.Ways; i++)
                    foreach (var it in (i < 0 ? s.In : s.Out(i)).Items)
                    {
                        float t = WayAt(it), past = i >= 0 && t > 0.5f && ReachesInto(s.X, s.Y, s.WayOf(i)) ? Reach * (2 * t - 1) * (2 * t - 1) : 0;
                        var way = i < 0 || t < 0.5f ? s.Dir : s.WayOf(i); // vor der Mitte kommt es immer von hinten
                        _cargo.Add(new(it.Type, ToWorld(s.X, s.Y, new Vector2(way.Dx(), way.Dy()) * (t - 0.5f + past))));
                    }
                break;
        }
        return _cargo;
    }

    /// <param name="ends">bei der oberen Bahn einer Brücke, siehe EndsOf</param>
    void AddLane(Belt b, int? ends)
    {
        float reach = ReachesInto(b.X, b.Y, b.Dir) ? Reach : 0;
        foreach (var it in b.Items)
        {
            var at = ItemPosition(b, it, Main.Alpha, reach);
            if (ends is { } e) at.Y -= Atlas.Junction.Rise(at.X / TileW - b.X, e);
            _cargo.Add(new(it.Type, at));
        }
    }

    float WayAt(in BeltItem it) => (it.Pos - it.Moved * (1 - Main.Alpha)) / Belt.Length;

    /// <summary>Ware läuft bis in den Trichter eines Gebäudes, bevor sie verschwindet.</summary>
    const float Reach = 0.3f;
    bool ReachesInto(int x, int y, Dir way) => Sim.At(x + way.Dx(), y + way.Dy()) is var e and not (Belt or Splitter or Crossing) && World.Takes(e, way);

    // ---- Splitter ----

    void DrawSplitter(Vector2 o, int x, int y, Dir dir, Splitter? s)
    {
        s ??= new Splitter(x, y, dir); // Vorschau: So sähe es hier aus
        int open = 0;
        for (int i = 0; i < Splitter.Ways; i++) if (Sim.LeadsOut(s, i)) open |= 1 << i;
        Pic(Atlas.Junction.Splitter[(int)dir][open], o);
        Pic(Atlas.Junction.Plate[PlateFrame(s)], o);
    }

    /// <summary>Jedes Teil dreht den Teller um ein Viertel, während es zur Mitte läuft. Kommt nichts, steht er.</summary>
    int PlateFrame(Splitter s)
    {
        if (s.In.Count == 0) return 0;
        float left = Splitter.Middle / (float)Belt.Length - WayAt(s.In.Items[0]), step = Belt.Spacing / (float)Belt.Length;
        return Math.Clamp((int)((1 - left / step) * 8), 0, 7);
    }

    // ---- Bandbrücke ----

    /// <summary>Auf welchen Seiten das Deck auf gleicher Höhe weitergeht, weil daneben noch eine Brücke steht: 1 im Westen, 2 im Osten.</summary>
    int EndsOf(int x, int y) => (Sim.At(x - 1, y) is Crossing ? 1 : 0) + (Sim.At(x + 1, y) is Crossing ? 2 : 0);

    /// <summary>Eine Bahn einer Brücke, vorn und hinten abgeschlossen, wo nichts anschließt.</summary>
    void DrawLane(Vector2 o, int x, int y, Dir way, in Sprite lane)
    {
        Pic(lane, o);
        if (!Sim.Hands(x, y, way) && !(Sim.At(x - way.Dx(), y - way.Dy()) is Crossing before && World.Takes(before, way))) Pic(Atlas.BeltStart[(int)way], o);
        if (!World.Takes(Sim.At(x + way.Dx(), y + way.Dy()), way)) Pic(Atlas.BeltEnd[(int)way], o);
    }

    /// <summary>Die Bahn am Boden, zusammen mit den gewöhnlichen Bändern.</summary>
    void DrawUnder(int x, int y, Dir dir) { var way = Crossing.WaysOf(dir).Under; DrawLane(Corner(x, y), x, y, way, Atlas.Belt[(int)way][0][BeltFrame]); }

    /// <summary>Das Deck mit seiner Ware. Kommt erst nach den Gebäuden dahinter, denn es ragt über das Feld hinaus.</summary>
    void DrawDeck(Vector2 o, int x, int y, Dir dir, Crossing? c)
    {
        var way = Crossing.WaysOf(dir).Over;
        int ends = EndsOf(x, y);
        Pic(Atlas.Junction.Shade[ends], o);
        DrawLane(o, x, y, way, Atlas.Junction.Deck(way, ends)[BeltFrame]);
        if (c == null) return;
        // Was gerade auf die Rampe läuft oder sie verlässt, liegt halb auf dem Deck und stünde sonst halb darunter
        foreach (int side in new[] { -1, 1 })
        {
            var next = Sim.At(x + side, y);
            var near = CargoOn(next is Crossing ? null : next);
            if (next is Crossing n) AddLane(n.Over, EndsOf(n.X, n.Y));
            float edge = (side < 0 ? x : x + 1) * TileW;
            foreach (var item in near) if (Math.Abs(item.At.X - edge) < 14) DrawItem(item.Type, item.At);
        }
        _cargo.Clear();
        AddLane(c.Over, ends);
        DrawCargo(_cargo);
        // Beim Verlegen und Abreißen scheint durch, was darunter liegt
        if (Main.Tool is Tool.Cable or Tool.Demolish && Sim.CableAt(x, y) is { } cable) DrawCable(x, y, cable, 0.55f);
        if (Main.Tool is Tool.Pipe or Tool.Demolish && Sim.PipeAt(x, y) is { } pipe) { _alpha = 0.55f; DrawPipe(pipe); _alpha = 1; }
    }
}
