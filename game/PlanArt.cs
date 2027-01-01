using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Zeichnet Geplantes: Bänder mit Kurven und Kabel mit ihren Armen, als stünde alles schon da. Für Vorschau, Bauaufträge und die Bilder im Katalog.</summary>
public sealed class PlanArt
{
    const float W = WorldView.TileW, H = WorldView.TileH;
    readonly BlueprintPart[] _parts;
    readonly Dictionary<(int, int), BlueprintPart> _top = new();
    readonly HashSet<(int, int)> _cables = new();
    readonly Dictionary<(int, int), BlueprintPart> _pipes = new();
    // Nur während des Zeichnens gesetzt
    World? _world, _look;
    int _left, _topRow;

    public PlanArt(IEnumerable<BlueprintPart> parts)
    {
        // Rohre zuerst, dann Bänder, darüber Kabel, dann Gebäude von hinten nach vorn. Unter Solarmodulen und Spiegeln laufen Kabel unten durch, über das Deck einer Brücke oben hinweg
        parts = parts.ToList();
        var on = new Dictionary<(int, int), EntityKind>();
        foreach (var p in parts) if (p.Kind is EntityKind.Module or EntityKind.CrystalModule or EntityKind.Mirror or EntityKind.Crossing) for (int i = 0; i < p.Size * p.Size; i++) on[(p.X + i % p.Size, p.Y + i / p.Size)] = p.Kind;
        int Layer(BlueprintPart p) => p.Kind switch
        {
            EntityKind.Pipe => -1,
            EntityKind.Cable => !on.TryGetValue((p.X, p.Y), out var k) ? 2 : k == EntityKind.Crossing ? 3 : 0,
            EntityKind.Belt or EntityKind.Splitter or EntityKind.Module or EntityKind.CrystalModule => 1,
            _ => 3,
        };
        _parts = parts.OrderBy(Layer).ThenBy(p => p.Y + p.Size).ThenBy(p => p.X).ThenBy(p => p.Kind == EntityKind.Cable).ToArray();
        foreach (var p in _parts)
            if (p.Kind == EntityKind.Cable) _cables.Add((p.X, p.Y));
            else if (p.Kind == EntityKind.Pipe) _pipes[(p.X, p.Y)] = p;
            else for (int i = 0; i < p.Size * p.Size; i++) _top[(p.X + i % p.Size, p.Y + i / p.Size)] = p;
        FindWater();
    }

    /// <summary>Rohrstücke, in denen Wasser sein wird, welches, und ob es der obere Strang einer Brücke ist.</summary>
    readonly Dictionary<(int X, int Y, bool Over), Fluid> _water = new();
    Fluid WaterIn(BlueprintPart p, bool over) => _water.GetValueOrDefault((p.X, p.Y, over));
    void FindWater()
    {
        var queue = new Queue<(int X, int Y, bool Over)>(); Fluid fluid = Fluid.Pure;
        void Enter(int x, int y, Dir to, bool port) // von einem Nachbarn in dieser Richtung hinein; an einen Anschluss schließt jedes Rohr an
        {
            if (!_pipes.TryGetValue((x, y), out var p)) return;
            bool bridge = (int)p.Dir == PipeRules.Bridge;
            if (!bridge && !port && ((int)p.Dir & 1 << (int)to.Opposite()) == 0) return;
            var at = (x, y, bridge && to is Dir.South or Dir.North); if (_water.TryAdd(at, fluid)) queue.Enqueue(at);
        }
        // Zuerst das aufbereitete, das verrät sein Anschluss. Druckstationen und die Flansche der ersten beiden Kraftwerke nehmen beides und reichen es weiter
        foreach (var now in new[] { Fluid.Pure, Fluid.Water })
        {
            fluid = now;
            var both = new List<Port[]>();
            foreach (var p in _parts)
            {
                var ports = OilRules.PortsAt(p.Kind, p.X, p.Y, p.Dir);
                if (ports.Length == 2 && ports[0].Accepts == WaterRules.Any) both.Add(ports);
                foreach (var q in ports) if (q.Accepts == PipeRules.Bit(now) || now == Fluid.Water && q.Accepts == WaterRules.Any) Enter(q.X + q.Side.Dx(), q.Y + q.Side.Dy(), q.Side, true);
            }
            do
                while (queue.TryDequeue(out var c))
                    for (var d = Dir.East; d <= Dir.North; d++)
                    {
                        int links = (int)_pipes[(c.X, c.Y)].Dir;
                        if (links == PipeRules.Bridge ? d is Dir.South or Dir.North == c.Over : (links & 1 << (int)d) != 0) Enter(c.X + d.Dx(), c.Y + d.Dy(), d, false);
                    }
            while (both.Exists(two => Passes(two[0], two[1]) | Passes(two[1], two[0])));
        }
        Fluid At(Port q) => _water.GetValueOrDefault((q.X + q.Side.Dx(), q.Y + q.Side.Dy(), _pipes.TryGetValue((q.X + q.Side.Dx(), q.Y + q.Side.Dy()), out var p) && (int)p.Dir == PipeRules.Bridge && q.Side is Dir.South or Dir.North));
        bool Passes(Port from, Port to) { if (At(from) != fluid || At(to) != Fluid.None) return false; Enter(to.X + to.Side.Dx(), to.Y + to.Side.Dy(), to.Side, true); return queue.Count > 0; }
    }

    /// <param name="world">Mit Welt schließen Bänder und Kabel auch an das an, was dort schon steht.</param>
    /// <param name="tint">Farbe je Teil, null = nicht zeichnen</param>
    /// <param name="look">So weit ausgebaut sieht alles aus wie in dieser Welt, sonst wie in world.</param>
    public void Draw(CanvasItem on, World? world, int left, int top, Func<BlueprintPart, Color?> tint, World? look = null)
    {
        (_world, _look, _left, _topRow) = (world, look ?? world, left, top);
        foreach (var p in _parts)
        {
            if (tint(p) is not { } c) continue;
            var o = new Vector2((left + p.X) * W, (top + p.Y) * H);
            switch (p.Kind)
            {
                case EntityKind.Pipe: Atlas.Draw(on, (int)p.Dir == PipeRules.Bridge ? Atlas.Oil.Bridge(WaterIn(p, false), WaterIn(p, true)) : Atlas.Oil.PipeOf(WaterIn(p, false)).Pipe[Joined(p)], o, c); break;
                case EntityKind.Tank: Atlas.Draw(on, Atlas.Oil.Tank, o, c); Atlas.Draw(on, Atlas.Oil.TankRoof[0], o, c); break;
                case var k when Atlas.Oil.Machines.TryGetValue(k, out var oil):
                    Atlas.Draw(on, oil.Body[(int)p.Dir], o, c);
                    if (oil.Run[(int)p.Dir] is [var still, ..]) Atlas.Draw(on, still, o, c);
                    if (k == EntityKind.Booster) Atlas.Draw(on, Atlas.Oil.Needle[(int)p.Dir][0], o, c);
                    break;
                case EntityKind.Cable: Cable(on, p, o, c); break;
                case EntityKind.Belt: Belt(on, p, o, c); break;
                case EntityKind.Splitter: Splitter(on, p, o, c); break;
                case EntityKind.Crossing: Bridge(on, p, o, c); break;
                case EntityKind.Pole: Atlas.Draw(on, Atlas.Pole, o + new Vector2(W, H) / 2, c); break;
                case EntityKind.Miner:
                    var ore = world?.OreUnder(left + p.X, top + p.Y).Item ?? ItemType.Coal;
                    foreach (var s in new[] { Atlas.Mine.Body[Looks.Mine(_look)][(int)p.Dir], Atlas.Mine.Heap(ore)[(int)p.Dir], Atlas.Mine.Wheel[Looks.Mine(_look)][(int)p.Dir][0] }) Atlas.Draw(on, s, o, c);
                    break;
                case EntityKind.Mill: Atlas.Draw(on, Atlas.Mill[(int)p.Dir][0], o, c); break;
                case EntityKind.Lab: Atlas.Draw(on, Atlas.Lab, o, c); break;
                case EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3:
                    Inlets(true);
                    Atlas.Draw(on, p.Kind == EntityKind.Plant ? Atlas.Plant.Body[Looks.Plant(_look)][(int)p.Dir] : Atlas.DustPlant.Of(p.Kind).Body[Looks.Plant(_look, p.Kind)][(int)p.Dir], o, c);
                    Inlets(false);
                    void Inlets(bool behind)
                    {
                        if (_look?.Wet == true) foreach (var q in OilRules.PortsAt(p.Kind, 0, 0, p.Dir)) if (q.Side == Dir.North == behind) Atlas.Draw(on, Atlas.Oil.InletOf(p.Kind)[(int)q.Side], o + new Vector2(q.X * W, q.Y * H), c);
                    }
                    break;
                case EntityKind.Module or EntityKind.CrystalModule: Module(on, p, o, c); break;
                case EntityKind.Mirror: Atlas.Draw(on, Atlas.Sun.Mirror[4][1], o, c); break;
                case EntityKind.SunTower: foreach (var s in new[] { Atlas.Sun.Tower, Atlas.Sun.Head[0], Atlas.Sun.Lift[0] }) Atlas.Draw(on, s, o, c); break;
                case EntityKind.Freight:
                    var yard = FreightArt.Of[(int)p.Dir];
                    Atlas.Draw(on, yard.Body, o, c); Atlas.Draw(on, yard.Train, o + yard.Stop, c); Atlas.Draw(on, yard.Portal, o, c); Atlas.Draw(on, yard.Crane, o, c);
                    break;
                case var k when Atlas.Works.TryGetValue(k, out var works):
                    Atlas.Draw(on, works.Body[(int)p.Dir], o, c);
                    foreach (var layer in new[] { works.Run, k == EntityKind.ModuleWorks ? works.Arm : works.Making, works.Crane }) if (layer[(int)p.Dir] is [var first, ..]) Atlas.Draw(on, first, o, c);
                    break;
                case var k when Atlas.Hubs.TryGetValue(k, out var hub):
                    Atlas.Draw(on, hub.Body, o, c);
                    if (hub.Rotor.Length > 0) Atlas.Draw(on, hub.Rotor[0], o, c);
                    break;
            }
        }
    }

    /// <summary>So viel Platz braucht das ganze Bild. Dächer ragen etwas über die oberste Reihe, Windräder weit.</summary>
    /// <param name="look">wie bei Draw</param>
    public Rect2 Bounds(World? look)
    {
        const float roof = 40;
        Rect2? all = null;
        void Add(Rect2 r) => all = all?.Merge(r) ?? r;
        foreach (var p in _parts)
        {
            var o = new Vector2(p.X * W, p.Y * H);
            Add(new Rect2(o - new Vector2(0, roof), new Vector2(p.Size * W, p.Size * H + roof)));
            void Whole(in Sprite s) => Add(new Rect2(o + s.Offset, s.Source.Size * Atlas.Scale));
            if (p.Kind == EntityKind.Miner) Whole(Atlas.Mine.Wheel[Looks.Mine(look)][(int)p.Dir][0]);
            if (p.Kind == EntityKind.Plant) Whole(Atlas.Plant.Body[Looks.Plant(look)][(int)p.Dir]);
            if (p.Kind is EntityKind.Plant2 or EntityKind.Plant3) Whole(Atlas.DustPlant.Of(p.Kind).Body[Looks.Plant(look, p.Kind)][(int)p.Dir]);
            if (p.Kind == EntityKind.SunTower) Add(new Rect2(o + Atlas.Sun.Tower.Offset, Atlas.Sun.Tower.Source.Size * Atlas.Scale));
            if (Atlas.Oil.Machines.TryGetValue(p.Kind, out var oil)) Add(new Rect2(o + oil.Body[(int)p.Dir].Offset, oil.Body[(int)p.Dir].Source.Size * Atlas.Scale));
            if (!Atlas.Hubs.TryGetValue(p.Kind, out var hub)) continue;
            Add(new Rect2(o + hub.Body.Offset, hub.Body.Source.Size * Atlas.Scale));
            if (hub.Rotor.Length > 0) Add(new Rect2(o + hub.Rotor[0].Offset, hub.Rotor[0].Source.Size * Atlas.Scale));
        }
        return all ?? default;
    }

    void Module(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        var art = Atlas.Sun.ModuleOf(p.Kind);
        Atlas.Draw(on, art.Body[Math.Abs(p.X / 3 * 2 + p.Y / 3) % 3], o, c);
        for (int i = 0; i < 4; i++)
        {
            var d = (Dir)i;
            bool rail = Top(p.X + 1 + 3 * d.Dx(), p.Y + 1 + 3 * d.Dy()) is { Kind: EntityKind.Module or EntityKind.CrystalModule or EntityKind.Inverter } n && n.X == p.X + 3 * d.Dx() && n.Y == p.Y + 3 * d.Dy();
            Atlas.Draw(on, rail ? art.Rail[i] : art.Edge[i], o, c);
        }
    }

    /// <summary>Seiten, auf denen ein Rohr wirklich weitergeht: in ein Rohr, das es auch will, in einen Tank oder einen Anschluss.</summary>
    int Joined(BlueprintPart p)
    {
        int links = (int)p.Dir, sum = 0;
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            int x = p.X + d.Dx(), y = p.Y + d.Dy(), bit = 1 << (int)d;
            bool there = _pipes.TryGetValue((x, y), out var other) ? (links & bit) != 0 && ((int)other.Dir & 1 << (int)d.Opposite()) != 0
                : _top.TryGetValue((x, y), out var e) ? e.Kind == EntityKind.Tank || Array.Exists(OilRules.PortsAt(e.Kind, e.X, e.Y, e.Dir), q => q.X == x && q.Y == y && q.Side == d.Opposite())
                : _world?.PipeMeets(_left + p.X, _topRow + p.Y, d, links) == true;
            if (there) sum |= bit;
        }
        return sum;
    }

    BlueprintPart? Top(int x, int y) => _top.TryGetValue((x, y), out var p) ? p
        : _world?.At(_left + x, _topRow + y) is { Kind: not EntityKind.City } e ? new BlueprintPart(e.Kind, e.X - _left, e.Y - _topRow, e.Dir) : null;

    void Belt(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        int d = (int)p.Dir;
        bool back = Feeds(p, p.Dir.Opposite()), right = Feeds(p, p.Dir.Next()), left = Feeds(p, p.Dir.Next().Opposite());
        bool Turn(Dir side) => Top(p.X + side.Dx(), p.Y + side.Dy()) is { } n && World.IsBelting(n.Kind);
        Dir? from = back || right == left ? null : right && Turn(p.Dir.Next()) ? p.Dir.Next() : left && Turn(p.Dir.Next().Opposite()) ? p.Dir.Next().Opposite() : null;
        if (from is { } side) Atlas.Draw(on, BeltLook.Curve[(int)side][d][0], o, c);
        else
        {
            Atlas.Draw(on, BeltLook.Straight[d][(left ? 1 : 0) + (right ? 2 : 0)][0], o, c);
            if (!back) Atlas.Draw(on, Atlas.BeltArt.Start[d], o, c);
        }
        if (!Takes(p.X, p.Y, p.Dir)) Atlas.Draw(on, Atlas.BeltArt.End[d], o, c);
    }

    Atlas.BeltArt BeltLook => Atlas.BeltArt.Of[Looks.Belt(_look)];

    bool Feeds(BlueprintPart p, Dir side) => Hands(p.X, p.Y, side.Opposite());

    // Wie World.Hands und World.Takes, nur für das Geplante

    /// <summary>Gibt der Nachbar auf dieses Feld etwas aus, das in dieser Richtung läuft?</summary>
    bool Hands(int x, int y, Dir way, bool sides = true) => Top(x - way.Dx(), y - way.Dy()) is { } n && n.Kind switch
    {
        EntityKind.Belt => n.Dir == way,
        EntityKind.Splitter => n.Dir == way || sides && n.Dir != way.Opposite() && LeadsAside(n, way),
        EntityKind.Crossing => Fabrik.Sim.Crossing.WaysOf(n.Dir) is var (over, under) && (over == way || under == way),
        _ => World.HasChute(n.Kind) && n.Dir == way && World.OutputCell(n.X, n.Y, n.Size, n.Dir) == (x, y),
    };

    /// <summary>Kommt etwas, das dieses Feld in dieser Richtung verlässt, beim Nachbarn hinein?</summary>
    bool Takes(int x, int y, Dir way) => Top(x + way.Dx(), y + way.Dy()) is { } n && n.Kind switch
    {
        EntityKind.Belt => n.Dir != way.Opposite(),
        EntityKind.Crossing => Fabrik.Sim.Crossing.WaysOf(n.Dir) is var (over, under) && (over == way || under == way),
        EntityKind.Splitter or EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.Mill or EntityKind.Freight => n.Dir == way,
        _ => WorksSpec.Of(n.Kind) != null && n.Dir == way,
    };

    bool LeadsAside(BlueprintPart s, Dir way)
    {
        if (Top(s.X + way.Dx(), s.Y + way.Dy()) is not { Kind: EntityKind.Belt } b || b.Dir == way) return Takes(s.X, s.Y, way);
        return b.Dir != way.Opposite() && !Hands(b.X, b.Y, b.Dir, false) && !Hands(b.X, b.Y, way.Opposite(), false);
    }

    void Splitter(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        Dir right = p.Dir.Next(), left = right.Opposite();
        int open = (Takes(p.X, p.Y, p.Dir) ? 1 : 0) + (LeadsAside(p, right) ? 2 : 0) + (LeadsAside(p, left) ? 4 : 0);
        Atlas.Draw(on, BeltLook.Splitter[(int)p.Dir][open], o, c);
        Atlas.Draw(on, Atlas.Junction.Plate[0], o, c);
    }

    void Bridge(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        var (over, under) = Fabrik.Sim.Crossing.WaysOf(p.Dir);
        int ends = (Top(p.X - 1, p.Y) is { Kind: EntityKind.Crossing } ? 1 : 0) + (Top(p.X + 1, p.Y) is { Kind: EntityKind.Crossing } ? 2 : 0);
        Lane(under, BeltLook.Straight[(int)under][0][0]);
        Atlas.Draw(on, Atlas.Junction.Shade[ends], o, c);
        Lane(over, BeltLook.Deck(over, ends)[0]);
        void Lane(Dir way, in Sprite lane)
        {
            Atlas.Draw(on, lane, o, c);
            if (!Hands(p.X, p.Y, way)) Atlas.Draw(on, Atlas.BeltArt.Start[(int)way], o, c);
            if (!Takes(p.X, p.Y, way)) Atlas.Draw(on, Atlas.BeltArt.End[(int)way], o, c);
        }
    }

    void Cable(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        var art = Atlas.CableArt.Of[Looks.Cable(_look)];
        var below = Top(p.X, p.Y)?.Kind;
        bool bridge = below == EntityKind.Crossing;
        if (bridge) o.Y -= WorldView.DeckLift;
        else Atlas.Draw(on, below is { } kind && World.IsBelting(kind) ? art.Portal[(int)Top(p.X, p.Y)!.Value.Dir % 2] : art.Foot, o, c);
        int links = 0;
        for (int i = 0; i < 4; i++)
        {
            var d = (Dir)i;
            int x = p.X + d.Dx(), y = p.Y + d.Dy();
            bool linked = _cables.Contains((x, y)) || _top.TryGetValue((x, y), out var n) && (n.Kind is EntityKind.Pole or EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.Battery or EntityKind.Inverter or EntityKind.SandStore || n.Kind is EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.OilPlant or EntityKind.MotorHall && n.Dir == d.Opposite())
                || _world != null && _world.Links(_left + p.X, _topRow + p.Y, d);
            if (!linked) continue;
            links++;
            Atlas.Draw(on, art.Arm[0][i][0], o, c);
            if (bridge && d != Dir.North && Top(x, y)?.Kind != EntityKind.Crossing) WorldView.DrawRiser(on, _left + p.X, _topRow + p.Y, d, d == Dir.South ? 6 : -7, d == Dir.South ? 15 : 3, Looks.Cable(_look), true, c);
        }
        if (links >= 3) Atlas.Draw(on, art.Joint, o, c);
        if (links <= 1) Atlas.Draw(on, art.Plug, o, c);
    }
}

/// <summary>Ein Bauplan als kleines Bild.</summary>
public partial class BlueprintPicture : Control
{
    readonly PlanArt _art;
    readonly Func<World> _look;

    /// <param name="look">Die Bilder zeigen den Ausbau dieser Welt.</param>
    public BlueprintPicture(Blueprint plan, Func<World> look)
    {
        (_art, _look) = (new PlanArt(plan.Parts), look);
        Material = Atlas.PixelMaterial();
        TextureFilter = TextureFilterEnum.Linear; // der Shader macht daraus scharfe Pixel
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var all = _art.Bounds(_look());
        float scale = Math.Min(0.7f, Math.Min(Size.X / all.Size.X, Size.Y / all.Size.Y));
        DrawSetTransform((Size - all.Size * scale) / 2 - all.Position * scale, 0, new Vector2(scale, scale));
        _art.Draw(this, null, 0, 0, _ => Colors.White, _look());
    }
}
