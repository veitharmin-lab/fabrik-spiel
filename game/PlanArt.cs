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
    World? _world;
    int _left, _topRow;

    public PlanArt(IEnumerable<BlueprintPart> parts)
    {
        // Rohre zuerst, dann Kabel, dann Bänder, dann Gebäude von hinten nach vorn
        _parts = parts.OrderBy(p => p.Kind == EntityKind.Pipe ? -1 : p.Kind == EntityKind.Cable ? 0 : p.Kind is EntityKind.Belt or EntityKind.Module or EntityKind.CrystalModule ? 1 : 2).ThenBy(p => p.Y + p.Size).ThenBy(p => p.X).ToArray();
        foreach (var p in _parts)
            if (p.Kind == EntityKind.Cable) _cables.Add((p.X, p.Y));
            else if (p.Kind == EntityKind.Pipe) _pipes[(p.X, p.Y)] = p;
            else for (int i = 0; i < p.Size * p.Size; i++) _top[(p.X + i % p.Size, p.Y + i / p.Size)] = p;
    }

    /// <param name="world">Mit Welt schließen Bänder und Kabel auch an das an, was dort schon steht.</param>
    /// <param name="tint">Farbe je Teil, null = nicht zeichnen</param>
    public void Draw(CanvasItem on, World? world, int left, int top, Func<BlueprintPart, Color?> tint)
    {
        (_world, _left, _topRow) = (world, left, top);
        foreach (var p in _parts)
        {
            if (tint(p) is not { } c) continue;
            var o = new Vector2((left + p.X) * W, (top + p.Y) * H);
            switch (p.Kind)
            {
                case EntityKind.Pipe: Atlas.Draw(on, (int)p.Dir == PipeRules.Bridge ? Atlas.Oil.Bridge : Atlas.Oil.Pipe[Joined(p)], o, c); break;
                case EntityKind.Tank: Atlas.Draw(on, Atlas.Oil.Tank, o, c); Atlas.Draw(on, Atlas.Oil.TankRoof[0], o, c); break;
                case var k when Atlas.Oil.Machines.TryGetValue(k, out var oil):
                    Atlas.Draw(on, oil.Body[(int)p.Dir], o, c);
                    if (oil.Run[(int)p.Dir] is [var still, ..]) Atlas.Draw(on, still, o, c);
                    break;
                case EntityKind.Cable: Cable(on, p, o, c); break;
                case EntityKind.Belt: Belt(on, p, o, c); break;
                case EntityKind.Pole: Atlas.Draw(on, Atlas.Pole, o + new Vector2(W, H) / 2, c); break;
                case EntityKind.Miner: Atlas.Draw(on, Atlas.MineOf(world?.OreUnder(left + p.X, top + p.Y).Item ?? ItemType.Coal)[(int)p.Dir][0], o, c); break;
                case EntityKind.Mill: Atlas.Draw(on, Atlas.Mill[(int)p.Dir][0], o, c); break;
                case EntityKind.Lab: Atlas.Draw(on, Atlas.Lab, o, c); break;
                case EntityKind.Plant: Atlas.Draw(on, Atlas.Plant[(int)p.Dir], o, c); break;
                case EntityKind.Plant2: Atlas.Draw(on, Atlas.Plant2[(int)p.Dir], o, c); break;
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
    public Rect2 Bounds()
    {
        const float roof = 40;
        Rect2? all = null;
        void Add(Rect2 r) => all = all?.Merge(r) ?? r;
        foreach (var p in _parts)
        {
            var o = new Vector2(p.X * W, p.Y * H);
            Add(new Rect2(o - new Vector2(0, roof), new Vector2(p.Size * W, p.Size * H + roof)));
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
        bool Turn(Dir side) => Top(p.X + side.Dx(), p.Y + side.Dy()) is { Kind: EntityKind.Belt };
        Dir? from = back || right == left ? null : right && Turn(p.Dir.Next()) ? p.Dir.Next() : left && Turn(p.Dir.Next().Opposite()) ? p.Dir.Next().Opposite() : null;
        if (from is { } side) Atlas.Draw(on, Atlas.Curve[(int)side][d][0], o, c);
        else
        {
            Atlas.Draw(on, Atlas.Belt[d][(left ? 1 : 0) + (right ? 2 : 0)][0], o, c);
            if (!back) Atlas.Draw(on, Atlas.BeltStart[d], o, c);
        }
        var next = Top(p.X + p.Dir.Dx(), p.Y + p.Dir.Dy());
        bool goesOn = next is { Kind: EntityKind.Belt } b && b.Dir != p.Dir.Opposite() || next is { } m && (m.Kind is EntityKind.Plant or EntityKind.Plant2 or EntityKind.Mill or EntityKind.Freight || WorksSpec.Of(m.Kind) != null) && m.Dir == p.Dir;
        if (!goesOn) Atlas.Draw(on, Atlas.BeltEnd[d], o, c);
    }

    bool Feeds(BlueprintPart p, Dir side) => Top(p.X + side.Dx(), p.Y + side.Dy()) is { } n && n.Dir == side.Opposite()
        && (n.Kind == EntityKind.Belt || World.HasChute(n.Kind) && World.OutputCell(n.X, n.Y, n.Size, n.Dir) == (p.X, p.Y));

    void Cable(CanvasItem on, BlueprintPart p, Vector2 o, Color c)
    {
        Atlas.Draw(on, Atlas.CableFoot, o, c);
        int links = 0;
        for (int i = 0; i < 4; i++)
        {
            var d = (Dir)i;
            int x = p.X + d.Dx(), y = p.Y + d.Dy();
            bool linked = _cables.Contains((x, y)) || _top.TryGetValue((x, y), out var n) && (n.Kind is EntityKind.Pole or EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.Battery or EntityKind.Inverter or EntityKind.SandStore || n.Kind is EntityKind.Plant or EntityKind.Plant2 or EntityKind.OilPlant or EntityKind.MotorHall && n.Dir == d.Opposite())
                || _world != null && _world.Links(_left + p.X, _topRow + p.Y, d);
            if (!linked) continue;
            links++;
            Atlas.Draw(on, Atlas.Cable[0][i][0], o, c);
        }
        if (links >= 3) Atlas.Draw(on, Atlas.CableJoint, o, c);
        if (links <= 1) Atlas.Draw(on, Atlas.CablePlug, o, c);
    }
}

/// <summary>Ein Bauplan als kleines Bild.</summary>
public partial class BlueprintPicture : Control
{
    readonly PlanArt _art;

    public BlueprintPicture(Blueprint plan)
    {
        _art = new PlanArt(plan.Parts);
        Material = Atlas.PixelMaterial();
        TextureFilter = TextureFilterEnum.Linear; // der Shader macht daraus scharfe Pixel
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var all = _art.Bounds();
        float scale = Math.Min(0.7f, Math.Min(Size.X / all.Size.X, Size.Y / all.Size.Y));
        DrawSetTransform((Size - all.Size * scale) / 2 - all.Position * scale, 0, new Vector2(scale, scale));
        _art.Draw(this, null, 0, 0, _ => Colors.White);
    }
}
