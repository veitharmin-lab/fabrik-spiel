using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Öl auf der Karte. Rohre liegen ganz unten, im Schauglas sieht man, was darin steht. Eine Pumpe nickt so schnell, wie das Feld drückt, das Dach
// eines Tanks schwimmt auf dem Inhalt, und auf der Kolonne brennt eine Flamme, solange das Gas nirgends hin kann.
public partial class WorldView
{
    /// <summary>Wie weit eine Anlage in ihrer Bewegung ist. Steht sie, bleibt alles, wo es war.</summary>
    sealed class Motion { public float Fast, Slow; }
    readonly ConditionalWeakTable<Entity, Motion> _motions = new();
    /// <summary>Sekunden seit dem letzten Bild, in der Pause null.</summary>
    float _moved;

    /// <param name="fast">Umläufe je Sekunde</param>
    Motion Move(Entity e, float fast, float slow = 0)
    {
        var m = _motions.GetValue(e, e => new() { Fast = Shapes.Hash(e.X, e.Y) % 97 / 97f }); // jede fängt woanders an, sonst liefen alle im Gleichtakt
        (m.Fast, m.Slow) = ((m.Fast + _moved * fast) % 1, (m.Slow + _moved * slow) % 1);
        return m;
    }

    /// <summary>Welches von drei Flackerbildern, an jeder Anlage ein anderes.</summary>
    int Flicker(Entity e) => (int)(_time / 0.12f + Shapes.Hash(e.X, e.Y) % 3) % 3;

    // ---- Rohre ----

    readonly List<Pipe> _pipesInView = new();

    void DrawPipes(int x0, int y0, int x1, int y1)
    {
        _pipesInView.Clear();
        FindFlowing();
        if (Sim.Pipes.Count == 0) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Sim.PipeAt(x, y) is { } p) _pipesInView.Add(p);
        foreach (var p in _pipesInView) Pic(p.IsBridge ? Atlas.Oil.BridgeShadow : Straight(p) is >= 0 and var way && Rests(p) ? Atlas.Oil.SaddleShadow[way] : Atlas.Oil.PipeShadow[p.Joined], Corner(p.X, p.Y));
        foreach (var p in _pipesInView) DrawPipe(p);
    }

    /// <summary>Leitungen, in die gerade etwas hineinfließt. Nimmt am anderen Ende jemand alles sofort ab, steht nichts darin, und im Glas sieht man es trotzdem.</summary>
    readonly HashSet<PipeNet> _flowing = new();
    void FindFlowing()
    {
        _flowing.Clear();
        foreach (var p in Sim.Pumps) if (p.GramsPerSecond > 0) _flowing.Add(p.Ports[0].Net);
        FindWaterFlowing();
        foreach (var r in Sim.Refiners)
            for (int i = 0; i < r.Spec.Out.Length; i++) if (Hud.MadeBy(r, i) > 0) _flowing.Add(r.Ports[i + 1].Net);
    }

    /// <summary>Was im Schauglas steht. Gas füllt es immer ganz, und was fließt, ist mehr als ein dünner Strich.</summary>
    Sprite? InGlass(PipeNet net, int way)
    {
        bool flows = _flowing.Contains(net);
        if (net.Fluid == Fluid.None || net.Grams == 0 && !flows) return null;
        var steps = Atlas.Oil.Inside[way][(int)net.Fluid];
        return net.Fluid == Fluid.Gas ? steps[^1] : steps[Math.Clamp((int)Math.Ceiling(net.Level * steps.Length), flows ? 2 : 1, steps.Length) - 1];
    }

    /// <summary>0 = gerade von Ost nach West, 1 = gerade von Nord nach Süd, sonst -1.</summary>
    static int Straight(Pipe p) => p.Joined switch { 5 => 0, 10 => 1, _ => -1 };
    static bool Rests(Pipe p) => (p.X + p.Y) % 4 == 1;
    static bool Glazed(Pipe p) => (p.X + p.Y) % 8 == 3;
    /// <summary>Wasserrohre sind blau.</summary>

    void DrawPipe(Pipe p)
    {
        var o = Corner(p.X, p.Y);
        if (p.IsBridge) { Pic(Atlas.Oil.Bridge(p.Main.Net.Fluid, p.Over!.Net.Fluid), o); return; }
        var look = Atlas.Oil.PipeOf(p.Main.Net.Fluid);
        int way = Straight(p);
        if (way < 0 || !Glazed(p)) { Pic(way >= 0 && Rests(p) ? look.Saddle[way] : look.Pipe[p.Joined], o); return; }
        Pic(look.Pipe[p.Joined], o);
        Pic(Atlas.Oil.Glass[way], o);
        if (InGlass(p.Main.Net, way) is { } inside) Pic(inside, o);
    }

    /// <summary>Bild zum Füllstand. Schon ein Rest zeigt das erste.</summary>
    static Sprite Step(Sprite[] steps, double level) => steps[Math.Clamp((int)Math.Ceiling(level * steps.Length), 1, steps.Length) - 1];

    /// <summary>Rohr in der Hand: So verbände es sich hier.</summary>
    void DrawPipePlan(Vector2 o, int x, int y, Dir dir)
    {
        if (HasPipe(x, y)) // hier fängt man an zu ziehen, oder man zieht gerade quer hinein und sieht, wie es verbunden aussähe
        {
            if (Main.Across is { } into && Sim.PipeAt(x, y) is { } lies && Sim.PipeClash(x, y, into, PipeRules.Drawn) == null) Pic(Atlas.Oil.PipeOf(lies.Main.Net.Fluid).Pipe[lies.Joined | 1 << (int)into.Opposite()], o);
            return;
        }
        int links = Sim.PipeShape(x, y, dir, PipeRules.Single), joined = 0;
        for (var d = Dir.East; d <= Dir.North; d++) if (Sim.PipeMeets(x, y, d, links)) joined |= 1 << (int)d;
        Pic(Atlas.Oil.PipeOf(WaterNext(x, y, joined)).Pipe[joined], o);
    }

    /// <summary>Liegt hier schon ein Rohr, oder ist eines geplant?</summary>
    bool HasPipe(int x, int y) => Sim.PipeAt(x, y) != null || Sim.OrderOn(EntityKind.Pipe, x, y) != null;

    /// <summary>Flansche nach vorn: Liegt dort ein Rohr an, sieht man keinen Deckel mehr.</summary>
    void DrawJoints(Port[] ports) { foreach (var p in ports) if (p.Side == Dir.South && Sim.Hangs(p)) Pic(Atlas.Oil.PipeOf(p.Net.Fluid).FrontJoint, Corner(p.X, p.Y)); }

    // ---- Tank ----

    void DrawTank(Vector2 o, OilTank? t)
    {
        Pic(Atlas.Oil.Tank, o);
        double level = t != null && Hud.Fills(t.Node.Net) ? t.Node.Net.Level : 0;
        Pic(Atlas.Oil.TankRoof[level == 0 ? 0 : Math.Clamp((int)Math.Ceiling(level * 5), 1, 5)], o);
        if (level > 0) Pic(Step(Atlas.Oil.TankGlass[(int)t!.Node.Net.Fluid], level), o);
        if (t != null) for (int i = 0; i < t.Size; i++) if (Sim.TankMeets(t.X + i, t.Y + t.Size - 1, Dir.South)) Pic(Atlas.Oil.PipeOf(t.Node.Net.Fluid).FrontJoint, Corner(t.X + i, t.Y + t.Size - 1));
    }

    // ---- Tiefpumpe, Einpresssonde ----

    void DrawPump(Vector2 o, Dir dir, Pump? p)
    {
        var art = Atlas.Oil.Machines[EntityKind.Pump]; int d = (int)dir;
        Pic(art.Body[d], o);
        float share = p == null || p.Grams == 0 && p.GramsPerSecond == 0 ? 0 : Mathf.Clamp((float)(p.GramsPerSecond / p.MostPerSecond), 0.15f, 1); // wenig Druck, müdes Nicken
        Pic(art.Run[d][p == null ? 0 : (int)(Move(p, share == 0 ? 0 : 0.12f + 0.5f * share).Fast * 8)], o);
        if (p == null) return;
        if (OnPole(p)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Pump, dir));
        DrawJoints(p.Ports);
    }

    static readonly int[] Stamp = [0, 1, 2, 2, 3];

    void DrawInjector(Vector2 o, Dir dir, Injector? i)
    {
        var art = Atlas.Oil.Machines[EntityKind.Injector]; int d = (int)dir;
        Pic(art.Body[d], o);
        if (i == null) return;
        Pic(art.Run[d][Stamp[(int)(Move(i, i.GramsPerSecond > 0 ? 1.3f : 0).Fast * Stamp.Length)]], o);
        if (OnPole(i)) Pic(Atlas.RoofInsulator, o + Roof(EntityKind.Injector, dir));
        DrawJoints(i.Ports);
    }

    // ---- Ölkraftwerk und Dieselgeneratorfarm: ein Flansch statt eines Trogs, vorn ein einzelner Isolator ----

    void DrawBurner(EntityKind kind, Vector2 o, Dir dir, Burner? b)
    {
        var art = Atlas.Oil.Machines[kind]; int d = (int)dir;
        Pic(art.Body[d], o);
        if (b == null) return;
        float load = b.MaxKw == 0 ? 0 : (float)b.LoadKw / b.MaxKw;
        if (kind == EntityKind.OilPlant)
        {
            if (b.AvailableKw > 0) Pic(art.Glow[d][Flicker(b)], o, _daylight.Bright);
            if (b.Net.Fluid is Fluid.Crude or Fluid.Heavy && (b.Net.Grams > 0 || _flowing.Contains(b.Net))) Pic(Step(art.Level[d], b.Net.Level), o);
            if (load > 0) DrawSmoke(o + Mouths[(kind, dir)][0], load);
        }
        else
        {
            // Unter Last schnell, im Leerlauf tuckert sie nur
            Pic(art.Run[d][(int)(Move(b, load > 0 ? 2.2f + 1.4f * load : b.AvailableKw > 0 ? 0.7f : 0).Fast * art.Run[d].Length)], o);
            if (load > 0) Pic(art.Lamps![d], o, new Color(_daylight.Bright, Mathf.Clamp(0.6f + (_daylight.Bright.R - 1) * 0.6f, 0.6f, 1)));
            if (load > 0) for (int i = 0; i < 2; i++) DrawPuffs(o + Mouths[(kind, dir)][i], load, i * 0.5f);
        }
        DrawJoints(b.Ports);
        for (int i = 0; i < b.Size; i++)
        {
            var (cx, cy) = Edge(b.X, b.Y, b.Size, dir, i);
            if (!Sim.Wired(cx, cy, dir)) continue;
            if (i == b.Size / 2) Pic(CableLook.Lead[d], new Vector2(cx * TileW, cy * TileH));
            else if (kind == EntityKind.OilPlant || dir != Dir.North) { DrawSideLead(o, dir, i); if (dir is Dir.North or Dir.South) DrawDrop(cx, cy, dir); } // hinter dem Dach der Halle sähe man es nicht
        }
    }

    static readonly Color[] Copper = [new("39261a"), new("8c5a3a"), new("5f3d28"), new("20140f")];

    /// <summary>Es gibt nur einen Isolator, in der Mitte. Liegt das Kabel ein Feld daneben, führt eine Schiene am Rand der Platte dorthin.</summary>
    void DrawSideLead(Vector2 o, Dir dir, int i)
    {
        void Rail(float x, float y, float w, float h, bool lying)
        {
            for (int k = 0; k < 4; k++) DrawRect(lying ? new Rect2(o + new Vector2(x, y + 2 * k), w, 2) : new Rect2(o + new Vector2(x + 2 * k, y), 2, h), Copper[k]);
        }
        if (dir is Dir.South or Dir.North)
        {
            float from = i * TileW + 28, mid = 96, y = dir == Dir.South ? 140 : 2;
            Rail(Math.Min(from, mid), y, Math.Abs(from - mid) + (from > mid ? 8 : 0), 8, true);
            if (dir == Dir.North) Rail(from, -4, 8, 6, false); else Rail(from, 146, 8, 4, false);
        }
        else
        {
            float at = i * TileH + 18, mid = 66, x = dir == Dir.East ? 182 : 2;
            Rail(x, Math.Min(at, mid), 8, Math.Abs(at - mid) + (at > mid ? 8 : 0), false);
        }
    }

    /// <summary>Kurze Stöße aus einem Auspuff.</summary>
    void DrawPuffs(Vector2 mouth, float load, float phase)
    {
        for (int i = 0; i < 3; i++)
        {
            float t = (_time * 0.9f + i / 3f + phase / 3) % 1;
            Pic(Atlas.Smoke[(int)(t * 4)], mouth + new Vector2(t * 14, -2 - t * 34), new Color(1, 1, 1, (1 - t) * (0.45f + 0.4f * load)));
        }
    }

    // ---- Kolonne und Koker ----

    void DrawRefiner(EntityKind kind, Vector2 o, Dir dir, Refiner? r)
    {
        var art = Atlas.Oil.Machines[kind]; int d = (int)dir;
        Pic(art.Body[d], o);
        if (r == null) return;
        bool runs = r.GramsPerSecond > 0;
        if (kind == EntityKind.Coker)
        {
            // In der einen Trommel wächst der Koks, die andere wird gerade leer gebohrt
            var way = Move(r, runs ? 2.5f : 0, runs ? 0.06f : 0);
            if ((int)(way.Slow * 4) is > 0 and var full) Pic(art.Level[d][full - 1], o);
            Pic(art.Run[d][(int)(way.Fast * art.Run[d].Length)], o);
        }
        if (runs) Pic(art.Glow[d][Flicker(r)], o, _daylight.Bright);
        if (r.FlarePerSecond > 0) Pic(art.Flame[d][(int)(_time / 0.15f + Shapes.Hash(r.X, r.Y) % 4) % 4], o, _daylight.Bright);
        if (OnPole(r)) Pic(Atlas.RoofInsulator, o + Roof(kind, dir));
        if (r.Spec.Coke > 0) DrawChute(o, dir, ItemType.Coke, r.Coke, (float)r.CokePart, r.Size);
        DrawJoints(r.Ports);
    }

    /// <summary>Kolonnen, Koker und ausgebaute Kraftwerke ragen weit nach oben ins Bild, auch wenn der Fuß noch darunter steht.</summary>
    void StandTall(int x0, int y0, int x1, int y1)
    {
        foreach (var r in Sim.Refiners.Concat<Entity>(Sim.Plants))
        {
            int foot = r.Y + r.Size - 1;
            if (foot > y1 && foot <= y1 + 4 && r.X >= x0 - 4 && r.X <= x1) _standing.Add(new(foot + 1, r, -1, default));
        }
    }

    /// <summary>Der schlanke Turm einer Kolonne.</summary>
    static Rect2 TowerOf(Refiner r) => new(Corner(r.X, r.Y) + new Vector2(Mouths[(r.Kind, r.Dir)][0].X - 28, -130), new Vector2(56, 200));

    // ---- Anschlüsse beim Platzieren und Draufzeigen ----

    /// <summary>Was wo hinausgeht, bei mehreren Rohren mit dem Namen. Den Eingang nennt es nur beim Bauen.</summary>
    /// <param name="open">nur was noch nirgends hinführt</param>
    /// <param name="each">jeder Anschluss braucht seine eigene Leitung, auch wenn am anderen schon eine hängt</param>
    void DrawPorts(EntityKind kind, int x, int y, Dir dir, bool inputs, Port[]? open = null, bool each = false)
    {
        if (open == null && PlantSpec.Is(kind) && !(inputs ? Sim.Wet : Sim.At(x, y) is Plant { NeedsWater: true })) return;
        var ports = open ?? OilRules.PortsAt(kind, x, y, dir);
        foreach (var p in ports)
        {
            if (open != null && (each ? Sim.Hangs(p) : p.Used) || !p.Gives && !inputs) continue;
            var at = CellCenter(p.X + p.Side.Dx(), p.Y + p.Side.Dy());
            if (p.Gives) DrawArrow(at, p.Side);
            if (ports.Length > 1 || !p.Gives) DrawNote(Catalog.Of(p), at, p.Side, p.Gives ? 0.42f : -0.42f);
        }
        if (open == null && kind == EntityKind.Coker) { var (ox, oy) = World.OutputCell(x, y, World.SizeOf(kind), dir); DrawNote(T("Koks"), CellCenter(ox, oy), dir, 0.42f); }
    }

    /// <summary>So viel tiefer steht ein Satz unter dem Gebäude in der Hand, damit er nicht über dem Schild eines Anschlusses liegt.</summary>
    float UnderPorts(EntityKind kind) => !World.IsPiped(kind) || PlantSpec.Is(kind) && !Sim.Wet ? 0
        : OilRules.PortsAt(kind, 0, 0, Main.BuildDir).Where(p => p.Side == Dir.South).Select(p => p.Gives ? 74f : 30f).DefaultIfEmpty(0).Max();

    /// <summary>So weit ragen die Schilder nach oben über das Gebäude in der Hand hinaus. Darüber bleibt Platz für den Hinweis an der Maus.</summary>
    internal float OverPorts(EntityKind kind) => !World.IsPiped(kind) || PlantSpec.Is(kind) && !Sim.Wet ? 0
        : OilRules.PortsAt(kind, 0, 0, Main.BuildDir).Where(p => p.Side == Dir.North).Select(p => p.Gives ? 80f : 36f).DefaultIfEmpty(0).Max();

    /// <summary>Kleines Schild neben einem Anschluss, vom Gebäude weg geschrieben.</summary>
    void DrawNote(string text, Vector2 at, Dir side, float away)
    {
        const int size = 20; float wide = UiTheme.SemiBold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + 12;
        at += new Vector2(side.Dx() * TileW, side.Dy() * TileH) * away;
        var box = new Rect2(side switch { Dir.East => at.X, Dir.West => at.X - wide, _ => at.X - wide / 2 }, side switch { Dir.South => at.Y, Dir.North => at.Y - 26, _ => at.Y - 13 }, wide, 26);
        DrawRect(box, new Color(UiTheme.Surface, 0.85f));
        _texts.Add(text, box.Position + new Vector2(6, 20), size, UiTheme.Text);
    }

    /// <summary>Mit einem Rohr in der Hand: alle Flansche in der Nähe, an denen noch nichts hängt.</summary>
    void DrawOpenPorts()
    {
        var c = Main.Spot;
        void Show(Entity e, Port[] ports, bool each = false) { if (Math.Abs(e.X - c.X) < 16 && Math.Abs(e.Y - c.Y) < 12) DrawPorts(e.Kind, e.X, e.Y, e.Dir, true, ports, each); }
        foreach (var p in Sim.Pumps) Show(p, p.Ports);
        foreach (var b in Sim.Burners) Show(b, b.Ports);
        foreach (var r in Sim.Refiners) Show(r, r.Ports);
        foreach (var i in Sim.Injectors) Show(i, i.Ports);
        foreach (var p in Sim.WaterPumps) Show(p, p.Ports);
        foreach (var b in Sim.Boosters) Show(b, b.Ports);
        foreach (var p in Sim.Plants) Show(p, p.Ports, Sim.ThirstOf(p.Kind) > WaterRules.PipeGrams); // erst wenn eine Leitung nicht mehr reicht, gehört auch an den zweiten Anschluss eine
    }

    /// <summary>Was einem Rohr hier im Weg steht. Null, wenn es einfach daran endet, wie an einem Tank.</summary>
    internal string? Blocks(int x, int y) => Sim.At(x, y) is { } e ? e is City ? T("Stadt") : e is OilTank || e is IPiped m && Array.Exists(m.Ports, p => p.X == x && p.Y == y) ? null : Catalog.Of(e.Kind).Name : Sim.OrderAt(x, y) is { Type: OrderType.Build } o ? Catalog.Of(o.Kind).Name
        : Sim.GroundFits(EntityKind.Pipe, x, y) ? null : Sim.TerrainAt(x, y) switch { Terrain.Water => T("Wasser"), Terrain.Forest => T("Wald"), _ => T("Fels") };

    /// <summary>„Diesel und Schweröl mischen sich nicht“, oder wer etwas nicht nimmt.</summary>
    /// <param name="planned">was hier schon geplant ist. Ohne das geht es um das Teil in der Hand</param>
    /// <param name="from">die Seite, von der ein Rohr gerade hierher gezogen wird</param>
    internal string ClashText(int x, int y, (Fluid A, Fluid B) c, Order? planned = null, Dir? from = null)
    {
        var what = planned?.Kind ?? Main.KindOf(Main.Tool); var dir = planned?.Dir ?? Main.BuildDir;
        // Ein Rohr stößt ringsum an, ein Gebäude in der Hand nur mit seinen Anschlüssen.
        var hand = what is { } k and not EntityKind.Pipe and not EntityKind.Tank && World.IsPiped(k) ? k : EntityKind.Pipe;
        var mine = hand == EntityKind.Pipe ? [] : OilRules.PortsAt(hand, x, y, dir);
        var ends = mine.Length > 0 ? mine.Select(p => (p.X, p.Y, p.Side)).ToArray() : [.. Enumerable.Range(0, 4).Select(d => (x, y, (Dir)d))];
        bool Is(Fluid f) => c.A == f || c.B == f;
        // Was gleich gebaut wird oder schon wartet, stößt sich an dem, was jetzt dasteht. Alles andere erst an dem, was daraus werden soll
        if ((planned != null || Sim.InReach(x, y, World.SizeOf(what ?? EntityKind.Pipe)) ? Reason(true) : null) is { } at) return at;
        if (Reason(false) is { } later) return later;
        return T($"{TextFormat.Cap(Catalog.Of(c.A).Name)} und {Catalog.Of(c.B).Name} mischen sich nicht");

        string? Reason(bool now)
        {
            // An ein Rohr gehört nur, was auch zu ihm hin offen ist, oder die Leitung, aus der es gerade kommt
            var sides = ends.Select(e => (Behind: Sim.Behind(e.Item1, e.Item2, e.Item3, planned, now, what != EntityKind.Pipe ? -1 : planned != null ? (int)dir : e.Item3 == from ? -1 : PipeRules.Any), Port: Sim.PortAcross(e.Item1, e.Item2, e.Item3, now))).ToArray();
            if (mine.Length == 0) // ein Gebäude neben dem Rohr, und von der anderen Seite kommt sicher etwas, das es nicht nimmt
                for (int i = 0; i < sides.Length; i++)
                    if (sides[i].Port is ({ } kind, { Gives: false } port))
                        for (int o = 0; o < sides.Length; o++)
                            if (o != i && sides[o].Behind is var (comes, _) && PipeRules.Only(comes) is not Fluid.None and var f && (port.Accepts & comes) == 0) return Refuses(kind, port, f);
            if ((Is(Fluid.Water) || Is(Fluid.Pure)) && (what == EntityKind.Tank || Array.Exists(sides, s => s.Behind is { Tank: true }))) return T($"{Catalog.Of(EntityKind.Tank).Name} nimmt {Catalog.Of(Fluid.Water).None}");
            if (hand == EntityKind.Purifier && Sim.PlanClash(hand, x, y, dir.Opposite()) == null) return T($"{Catalog.Of(hand).Name} steht falsch herum");
            for (int i = 0; i < mine.Length; i++) // zuerst, was das Gebäude in der Hand nicht nimmt, aus einem Rohr oder gleich aus dem Gebäude daneben
                if (!mine[i].Gives && sides[i].Behind is var (comes, _) && comes != 0 && (mine[i].Accepts & comes) == 0) return Refuses(hand, mine[i], PipeRules.First(comes));
            foreach (var (_, next) in sides)
                if (next is ({ } kind, { Gives: false } port))
                    foreach (var f in new[] { c.A, c.B }) if ((port.Accepts & PipeRules.Bit(f)) == 0) return Refuses(kind, port, f);
            return null;
        }
        static string Refuses(EntityKind kind, Port port, Fluid f) => f == Fluid.Water && port.Accepts == WaterRules.PureBit ? T($"{Catalog.Of(kind).Name} braucht aufbereitetes Wasser") : T($"{Catalog.Of(kind).Name} nimmt {Catalog.Of(f).None}");
    }
}
