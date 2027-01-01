using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Splitter und Bandbrücke zeichnen. Regeln in sim/Junctions.cs, Bilder und Reihenfolge in docs/baender.md.

public static partial class Atlas
{
    public static class Junction
    {
        /// <summary>Der Drehteller in der Mitte, acht Bilder für eine Vierteldrehung.</summary>
        public static readonly Sprite[] Plate = Frames("splitter_teller", 8);

        internal static readonly string[] Ends = ["frei", "l", "r", "lr"];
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
    /// <summary>Alle Bänder haben den Typ, auf den sie ausgebaut sind.</summary>
    Atlas.BeltArt BeltLook => Atlas.BeltArt.Of[Looks.Belt(Sim)];
    int BeltFrame => (int)(_beltWay * 32) % 8;

    // ---- Stau ----

    /// <summary>Bänder, deren Rippen nicht mit den anderen laufen, und wie weit sie sind (0 bis 1, ein Rippenabstand).</summary>
    readonly Dictionary<Belt, float> _ownPace = new();
    float _beltStep; // seit dem letzten Bild, in Rippenabständen

    /// <summary>Voll, und nichts rückt nach: Dann steht das Band.</summary>
    static bool Jammed(Belt b)
    {
        if (b.Count < Belt.Capacity) return false;
        foreach (var it in b.Items) if (it.Moved != 0) return false;
        return true;
    }

    /// <summary>
    /// Bild der Rippen. Ein gestautes Band läuft bis zum nächsten Rippenabstand aus und steht dann, so passen die Rippen aller
    /// stehenden Bänder zusammen. Löst sich der Stau, läuft es etwas schneller, bis es wieder im Takt der anderen ist.
    /// </summary>
    internal int FrameOf(Belt? b)
    {
        float all = _beltWay * 4 % 1;
        if (b == null) return (int)(all * 8) % 8;
        bool jam = Jammed(b);
        if (!_ownPace.TryGetValue(b, out float own)) { if (!jam) return (int)(all * 8) % 8; own = all; }
        if (jam) own = own == 0 || own + _beltStep >= 1 ? 0 : own + _beltStep;
        else
        {
            float behind = (all - own - _beltStep + 2) % 1;
            if (behind <= _beltStep * 0.5f + 0.001f) { _ownPace.Remove(b); return (int)(all * 8) % 8; }
            own = (own + _beltStep * 1.5f) % 1;
        }
        _ownPace[b] = own;
        return (int)(own * 8) % 8;
    }

    /// <summary>Abgerissene Bänder vergessen. Aufgerufen wird es nur ab und zu.</summary>
    void ForgetBelts()
    {
        if (_ownPace.Count == 0) return;
        foreach (var b in _ownPace.Keys.Where(b => !Sim.InBounds(b.X, b.Y) || !(Sim.At(b.X, b.Y) is var e && (e == b || e is Crossing c && (c.Over == b || c.Under == b)))).ToList()) _ownPace.Remove(b);
    }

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
        Pic(BeltLook.Splitter[(int)dir][open], o);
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
        if (!Sim.Hands(x, y, way) && !(Sim.At(x - way.Dx(), y - way.Dy()) is Crossing before && World.Takes(before, way))) Pic(Atlas.BeltArt.Start[(int)way], o);
        if (!World.Takes(Sim.At(x + way.Dx(), y + way.Dy()), way)) Pic(Atlas.BeltArt.End[(int)way], o);
    }

    /// <summary>Die Bahn am Boden, zusammen mit den gewöhnlichen Bändern.</summary>
    void DrawUnder(int x, int y, Dir dir, Crossing? c) { var way = Crossing.WaysOf(dir).Under; DrawLane(Corner(x, y), x, y, way, BeltLook.Straight[(int)way][0][FrameOf(c?.Under)]); }

    /// <summary>Das Deck mit seiner Ware und darüber das Kabel. Kommt erst nach den Gebäuden dahinter, denn es ragt über das Feld hinaus.</summary>
    void DrawDeck(Vector2 o, int x, int y, Dir dir, Crossing? c)
    {
        var way = Crossing.WaysOf(dir).Over;
        int ends = EndsOf(x, y);
        Pic(Atlas.Junction.Shade[ends], o);
        DrawLane(o, x, y, way, BeltLook.Deck(way, ends)[FrameOf(c?.Over)]);
        if (c == null) { DrawCableOver(x, y, EntityKind.Crossing, dir); return; }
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
        DrawCableOver(x, y, EntityKind.Crossing, dir);
        // Beim Verlegen und Abreißen scheint durch, was darunter liegt
        if (Main.Tool is Tool.Pipe or Tool.Demolish && Sim.PipeAt(x, y) is { } pipe) { _alpha = 0.55f; DrawPipe(pipe); _alpha = 1; }
    }
}
