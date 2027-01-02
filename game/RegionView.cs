using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Die ganze Region von oben. Beim Rauszoomen blendet sie sich genau deckungsgleich über die Fabrik: das Gelände als ein Bild,
/// darauf Städte, Kraftwerke und Leitungen, am Rand der Nebel mit den Umrissen der Nachbarregionen.
/// </summary>
public partial class RegionView : Node2D
{
    public required Main Main;
    public required WorldView World;

    /// <summary>Hier beginnt die Regionsansicht durchzuscheinen, und ab hier sieht man nur noch sie. Zoomstufen der Kamera.</summary>
    public const float FadeFrom = 0.36f, FadeTo = 0.24f;
    /// <summary>Auf so kleinen Karten (alte Spielstände, Prüfläufe) gibt es keine Region zu sehen.</summary>
    const int SmallestMap = 200;
    const float FogMaps = 7; // so viele Karten breit ist der Nebel

    readonly Node2D _cities = new();
    readonly List<CityTile> _tiles = new();
    readonly RegionNetwork _network;
    internal readonly RegionCranes Cranes;
    readonly RegionFigure _figure;
    readonly CanvasLayer _layer = new();
    public RegionPlates Plates { get; private set; } = null!;
    RegionCanvas.Shrinker _shrink = null!;
    Task<(RegionCanvas.Shrinker shrink, Image ground)>? _painting;
    readonly World _sim;
    ColorRect _fog = null!;

    /// <summary>Das Bild der Region ist fertig, man darf hinauszoomen.</summary>
    public new bool Ready { get; private set; }
    /// <summary>0 = nur die Fabrik, 1 = nur die Region.</summary>
    public float Share { get; private set; }

    /// <summary>So deutlich sind die Schilder der Städte. Nur dann kann man auf sie zeigen.</summary>
    public float PlatesShown { get; private set; }

    public static bool Fits(World w) => w.Width >= SmallestMap && w.Cities.Count > 1;

    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
    public RegionView(Main main, WorldView world)
    {
        (Main, World, _sim) = (main, world, main.Sim);
        _network = new RegionNetwork { Shrink = () => _shrink, Sim = _sim };
        Cranes = new RegionCranes { Shrink = () => _shrink, Sim = _sim, World = World };
        _figure = new RegionFigure { Region = this };
        Visible = false;
    }

    static Shader Load(string name) => GD.Load<Shader>($"res://game/pixel/{name}.gdshader");
    internal static ShaderMaterial PictureMaterial() => new() { Shader = Load("region") };

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        var style = World.Style;
        var sim = _sim;
        // Der Atlas entsteht beim ersten Zugriff und gehört in den Hauptthread, das ist hier längst geschehen
        _painting = Background.Run(() =>
        {
            var shrink = new RegionCanvas.Shrinker();
            return (shrink, RegionGround.Paint(sim, style, shrink).ToImage());
        });
        // Schilder liegen über der Welt, aber unter allen Leisten und Fenstern
        AddChild(_layer);
        _layer.AddChild(Plates = new RegionPlates { Region = this, Main = Main });
    }

    public Vector2 MapSize => new(_sim.Width * WorldView.TileW, _sim.Height * WorldView.TileH);

    /// <summary>So weit darf man hinaus: Die ganze Region ist im Bild und rundherum etwas Nebel.</summary>
    public float FarthestZoom(Vector2 screen) => Mathf.Min(screen.X / MapSize.X, screen.Y / MapSize.Y) * 0.82f;

    void Finish()
    {
        var (shrink, ground) = _painting!.Result;
        _painting = null;
        _shrink = shrink;
        var fog = new ShaderMaterial { Shader = Load("nebel") };
        fog.SetShaderParameter("weite", FogMaps);
        fog.SetShaderParameter("saat", (float)((uint)_sim.Seed % 911));
        AddChild(_fog = new ColorRect { Material = fog, Size = MapSize * FogMaps, Position = MapSize * (1 - FogMaps) / 2, MouseFilter = Control.MouseFilterEnum.Ignore });
        var picture = PictureMaterial();
        picture.SetShaderParameter("rand", 64f);
        picture.SetShaderParameter("rauschen", Atlas.Noise());
        AddChild(new Sprite2D { Texture = ImageTexture.CreateFromImage(ground), Centered = false, Scale = Vector2.One * RegionCanvas.Dot, Material = picture });
        AddChild(_network);
        AddChild(_cities);
        foreach (var parts in World.CityParts)
        {
            var tile = new CityTile(_sim, parts, _shrink);
            _tiles.Add(tile);
            _cities.AddChild(tile);
        }
        AddChild(Cranes);
        AddChild(_figure);
        Ready = true;
    }

    /// <summary>Wer aufhört, bevor das Bild fertig ist, hat Knoten, die noch nirgends hängen. Godot räumt nur auf, was im Baum ist.</summary>
    public override void _ExitTree() { Background.Drop(_painting, p => p.Item2.Dispose()); if (!Ready && !_figure.IsQueuedForDeletion()) { _network.QueueFree(); _cities.QueueFree(); Cranes.QueueFree(); _figure.QueueFree(); } }

    internal RegionCanvas.Shrinker Shrink => _shrink;

    public override void _Process(double delta)
    {
        if (_painting is { IsCompleted: true })
        {
            if (_painting.IsFaulted) { GD.PrintErr($"Regionsbild: {_painting.Exception}"); _painting = null; } // dann bleibt es bei der Fabrikansicht
            else Finish();
        }
    }

    /// <summary>Von Main nach jeder Kamerabewegung, damit Überblendung und Kamera im selben Bild zusammenpassen.</summary>
    /// <param name="fog">0 = statt des eigenen Nebels liegt schon die Landkarte darunter</param>
    /// <param name="visible">So weit weicht die Region der Landkarte, 1 = ganz da</param>
    public void Show(float zoom, float fog = 1, float visible = 1)
    {
        Share = !Ready ? 0 : Mathf.SmoothStep(0, 1, Mathf.Clamp(Mathf.Log(FadeFrom / zoom) / Mathf.Log(FadeFrom / FadeTo), 0, 1));
        float farthest = FarthestZoom(GetViewportRect().Size), whole = Mathf.SmoothStep(0.5f, 0.85f, zoom / farthest); // Schilder gibt es nur, solange die Region den Schirm füllt
        Visible = Share * visible > 0.004f;
        PlatesShown = Mathf.Clamp(Share * 2 - 1, 0, 1) * visible * whole;
        _layer.Visible = PlatesShown > 0;
        if (!Visible) return;
        Modulate = new Color(1, 1, 1, Share * visible);
        _fog.Visible = fog > 0; _fog.Modulate = new Color(1, 1, 1, fog);
        // Höchstens eine Stadt je Bild neu malen, das merkt man nicht
        foreach (var t in _tiles) if (t.Refresh()) break;
        foreach (var t in _tiles) t.Light(World.Daylight, Mathf.Max(zoom, farthest)); // noch weiter draußen schrumpft alles gemeinsam
        _network.Refresh(Mathf.Max(zoom, farthest * 0.7f));
        Cranes.Refresh(Mathf.Max(zoom, farthest));
        _figure.Scale = Vector2.One / Mathf.Max(zoom, farthest) * RegionFigure.Size; _figure.Modulate = new Color(1, 1, 1, whole);
        _figure.Position = World.PositionOf(_sim.Player);
        _figure.QueueRedraw();
        Plates.Modulate = new Color(1, 1, 1, PlatesShown);
    }

    /// <summary>Alle Stadtbilder sind auf dem neuesten Stand.</summary>
    internal bool Settled => _tiles.TrueForAll(t => t.UpToDate);

    /// <summary>Stadt unter dem Mauszeiger, auch über ihr Schild. Etwas Rand zählt mit, sie sind von hier oben klein.</summary>
    public City? CityAt(Vector2 screen, Vector2 world)
    {
        if (Plates.At(screen) is { } named) return named;
        float edge = 14 / Main.CameraZoom;
        return _sim.Cities.FirstOrDefault(c => RectOf(c).Grow(edge).HasPoint(world));
    }

    public static Rect2 RectOf(City c) => new(c.X * WorldView.TileW, c.Y * WorldView.TileH, c.Layout.Width * WorldView.TileW, c.Layout.Height * WorldView.TileH);
}

/// <summary>Eine Stadt als kleines Bild. Es wird nur neu gemalt, wenn sie gewachsen ist oder andere Fenster leuchten.</summary>
public partial class CityTile : Node2D
{
    const int Side = 3, Above = 7; // Felder Rand für Dächer und Schatten
    readonly World _sim;
    readonly City _city;
    readonly CityPart[] _parts;
    readonly RegionCanvas.Shrinker _shrink;
    readonly RegionCanvas _paving, _body, _lamps;
    readonly Sprite2D _bodyPic, _lampPic;
    readonly Vector2 _corner;
    int _state = -1;
    readonly TextureRect _glow, _clearing;
    readonly Vector2 _town;

    public CityTile(World sim, CityPart[] parts, RegionCanvas.Shrinker shrink)
    {
        (_sim, _city, _shrink) = (sim, parts[0].City, shrink);
        _parts = parts.OrderBy(p => p.Front).ToArray();
        var l = _city.Layout;
        _corner = new Vector2((l.X - Side) * WorldView.TileW, (l.Y - Above) * WorldView.TileH);
        int w = Mathf.CeilToInt((l.Width + 2 * Side) * WorldView.TileW / RegionCanvas.Dot), h = Mathf.CeilToInt((l.Height + Above + Side) * WorldView.TileH / RegionCanvas.Dot);
        (_paving, _body, _lamps) = (new(w, h), new(w, h), new(w, h));
        for (int y = l.Y; y < l.Y + l.Height; y++)
            for (int x = l.X; x < l.X + l.Width; x++)
                if (l.Occupies(x, y))
                    foreach (var s in CityGrounds.Pictures(sim, _city, x, y)) _paving.Put(shrink.Of(s), new Vector2(x * WorldView.TileW, y * WorldView.TileH) - _corner);
        // Weicher Schein über der versorgten Stadt, nur im Dunkeln
        var soft = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0)], Offsets = [0, 0.45f, 1] };
        _town = new Vector2(l.Width * WorldView.TileW, l.Height * WorldView.TileH);
        TextureRect Blob() => new()
        {
            Texture = new GradientTexture2D { Gradient = soft, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(0.5f, 0.5f), FillTo = new(1, 0.5f), Width = 128, Height = 128 },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(_clearing = Blob()); AddChild(_glow = Blob());
        Sprite2D Pic() => new() { Centered = false, Position = _corner, Scale = Vector2.One * RegionCanvas.Dot, Material = RegionView.PictureMaterial() };
        AddChild(_bodyPic = Pic()); AddChild(_lampPic = Pic());
    }

    int State()
    {
        var h = new HashCode();
        for (int i = 0; i < _city.LotCount; i++) { h.Add(_city.Floors(i)); h.Add(_city.LitFloors(i)); }
        h.Add(_city.SuppliedKw > 0);
        return h.ToHashCode() & int.MaxValue;
    }

    internal bool UpToDate => _state == State();

    /// <summary>Wahr, wenn neu gemalt wurde.</summary>
    public bool Refresh()
    {
        int now = State();
        if (now == _state) return false;
        _state = now;
        _paving.Rgba.CopyTo(_body.Rgba, 0);
        _lamps.Clear();
        var unlit = CityLook.Of(_sim.BiomeId).Unlit;
        int Stage(CityPart p) => p.Lot < 0 ? 0 : _city.Floors(p.Lot);
        foreach (var p in _parts) if (p.Shadow[Stage(p)] is { } s) _body.Put(_shrink.Of(s), p.Origin - _corner);
        foreach (var p in _parts)
        {
            int stage = Stage(p), lit = p.Lot >= 0 ? _city.LitFloors(p.Lot) : 0;
            var o = p.Origin - _corner;
            _body.Put(_shrink.Of(p.Body[stage]), o, p.Lot >= 0 && stage > 0 && lit == 0 ? unlit : null);
            if (p.Lot < 0) { if (p.Light.Length > 0 && _city.SuppliedKw > 0) _lamps.Put(_shrink.Of(p.Light[0]), o); }
            else if (p.OneLight) { if (lit > 0) _lamps.Put(_shrink.Of(WorldView.LowerFloors(p.Light[stage - 1], stage - lit)), o); }
            else for (int i = 0; i < lit; i++) _lamps.Put(_shrink.Of(p.Light[i]), o);
        }
        Set(_bodyPic, _body); Set(_lampPic, _lamps);
        return true;
    }

    static void Set(Sprite2D pic, RegionCanvas c)
    {
        if (pic.Texture is ImageTexture t) t.Update(c.ToImage()); else pic.Texture = ImageTexture.CreateFromImage(c.ToImage());
    }

    static readonly Color Clearing = new("cfc3a0");

    /// <summary>Von ganz weit oben hebt sich die Stadt durch einen hellen Hof vom Gelände ab, nachts durch ihren Lichtschein.</summary>
    public void Light(Daylight day, float zoom) => Light(day.Bright, day.Pool, zoom);
    internal void Light(Color bright, Color pool, float zoom)
    {
        void Around(TextureRect r, float times, float pixels)
        {
            r.Size = (_town * times).Max(Vector2.One * pixels / zoom);
            r.Position = RegionView.RectOf(_city).GetCenter() - r.Size / 2;
        }
        Around(_clearing, 1.7f, 44); Around(_glow, 2.1f, 64);
        _clearing.Modulate = new Color(Clearing, 0.62f * Mathf.Clamp((0.13f - zoom) / 0.09f, 0, 1));
        _lampPic.Modulate = bright;
        float share = _city.DemandKw == 0 ? 0 : Math.Min(1, (float)_city.SuppliedKw / _city.DemandKw);
        _glow.Visible = pool.A > 0.01f && share > 0;
        _glow.Modulate = new Color(pool, Math.Min(1, pool.A * (zoom < 0.08f ? 2.4f : 1.5f)) * share);
    }
}

/// <summary>Kraftwerke, Minen, Bänder und Leitungen. Leitungen behalten auf dem Schirm eine Mindestbreite, sonst sähe man sie nicht mehr.</summary>
public partial class RegionNetwork : Node2D
{
    public required Func<RegionCanvas.Shrinker> Shrink;
    public required World Sim;
    static readonly Color Dead = new("565c5f"), Live = new("d08a58"), BeltColor = new("3c4146"), PipeColor = new("5b6269"), WaterColor = new("3a86c4"), PureColor = new("9ed6de"), Shade = new(0.08f, 0.09f, 0.1f, 0.4f);
    /// <summary>Kupfer, Gold und Rot wie in der Fabrik (Looks.Cable): unter Spannung, mit Strom, an der Grenze.</summary>
    static readonly Color[][] Cables = [[new("a07a60"), new("d08a58"), new("f0743a")], [new("a39560"), new("d9b548"), new("ffe257")], [new("96666a"), new("c2565c"), new("f2604c")]];
    readonly Dictionary<Sprite, ImageTexture> _pictures = new();
    ulong _drawnAt;
    float _drawnZoom, _zoom;
    const ulong Every = 400; // Millisekunden

    public override void _Ready() => Material = RegionView.PictureMaterial();

    public void Refresh(float zoom)
    {
        _zoom = zoom;
        ulong now = Time.GetTicksMsec();
        if (_drawnAt != 0 && now - _drawnAt < Every && Math.Abs(zoom / _drawnZoom - 1) < 0.03f) return;
        (_drawnAt, _drawnZoom) = (now, zoom);
        QueueRedraw();
    }

    float Wide(float units, float pixels) => Math.Max(units, pixels / _zoom);

    void Lines(List<Vector2> points, Color color, float width) { if (points.Count > 0) DrawMultiline(points.ToArray(), color, width); }

    void Pic(in Sprite s, int x, int y)
    {
        if (!_pictures.TryGetValue(s, out var t)) _pictures[s] = t = Shrink().Texture(s);
        DrawTextureRect(t, new Rect2(new Vector2(x * WorldView.TileW, y * WorldView.TileH) + s.Offset, t.GetSize() * RegionCanvas.Dot), false);
    }

    readonly Dictionary<(int Stage, int Dir, ItemType Ore), (ImageTexture Picture, Vector2 Offset)> _mines = new();

    /// <summary>Jede Mine ist ein Bild statt drei, sonst kostet eine Karte mit Hunderten Minen dreimal so viel.</summary>
    void DrawMine(Miner m)
    {
        var key = (Looks.Mine(Sim), (int)m.Dir, m.Ore);
        if (!_mines.TryGetValue(key, out var t)) _mines[key] = t = Shrink().Texture(Atlas.Mine.Body[key.Item1][key.Item2], Atlas.Mine.Heap(m.Ore)[key.Item2], Atlas.Mine.Wheel[key.Item1][key.Item2][0]);
        DrawTextureRect(t.Picture, new Rect2(new Vector2(m.X * WorldView.TileW, m.Y * WorldView.TileH) + t.Offset, t.Picture.GetSize() * RegionCanvas.Dot), false);
    }

    public override void _Draw()
    {
        // Der Boden der Karte zeigt noch die Bäume, die für die Module gefällt wurden. Zwischen den Reihen liegt deshalb Schotter
        foreach (var m in Sim.Modules) DrawRect(new Rect2(m.X * WorldView.TileW, m.Y * WorldView.TileH, m.Size * WorldView.TileW, m.Size * WorldView.TileH), new Color(0.33f, 0.35f, 0.30f));
        foreach (var m in Sim.Modules) Pic(Atlas.Sun.ModuleOf(m.Kind).Body[0], m.X, m.Y); // liegen am Boden, unter allen Leitungen
        List<Vector2> pipes = [], water = [], pure = [];
        foreach (var p in Sim.Pipes)
            for (var d = Dir.East; d <= Dir.North; d++)
                if ((p.Joined & 1 << (int)d) != 0) { var at = WorldView.CellCenter(p.X, p.Y); var into = p.On(d).Net.Fluid switch { Fluid.Water => water, Fluid.Pure => pure, _ => pipes }; into.Add(at); into.Add(at + new Vector2(d.Dx() * WorldView.TileW, d.Dy() * WorldView.TileH) / 2); }
        foreach (var (into, color) in new[] { (pipes, PipeColor), (water, WaterColor), (pure, PureColor) }) { Lines(into, new Color(Shade, 0.8f), Wide(20, 2.6f)); Lines(into, color, Wide(11, 1.3f)); } // heller Kern mit dunklem Rand, damit man sie nicht für Bänder hält
        var belts = new List<Vector2>();
        void Way(int x, int y, Dir dir, float from, float to)
        {
            var (at, along) = (WorldView.CellCenter(x, y), new Vector2(dir.Dx() * WorldView.TileW, dir.Dy() * WorldView.TileH));
            belts.Add(at + along * from); belts.Add(at + along * to);
        }
        foreach (var b in Sim.Belts) Way(b.X, b.Y, b.Dir, -0.5f, 0.5f);
        foreach (var c in Sim.Crossings) { Way(c.X, c.Y, c.Over.Dir, -0.5f, 0.5f); Way(c.X, c.Y, c.Under.Dir, -0.5f, 0.5f); }
        foreach (var s in Sim.Splitters)
        {
            Way(s.X, s.Y, s.Dir, -0.5f, 0);
            for (int i = 0; i < Splitter.Ways; i++) if (s.IsOpen(i)) Way(s.X, s.Y, s.WayOf(i), 0, 0.5f);
        }
        Lines(belts, BeltColor, Wide(30, 1.2f));

        List<Vector2> dead = [], idle = [], flowing = [], full = [], all = [];
        foreach (var c in Sim.Cables)
        {
            var into = c.State switch { CableState.Dead => dead, CableState.Idle => idle, CableState.Strained => full, _ => flowing };
            var at = WorldView.CellCenter(c.X, c.Y) - new Vector2(0, WorldView.CableHeight);
            bool any = false;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                if (!Sim.Links(c.X, c.Y, d)) continue;
                any = true;
                var end = at + new Vector2(d.Dx() * WorldView.TileW, d.Dy() * WorldView.TileH) / 2;
                into.Add(at); into.Add(end); all.Add(at); all.Add(end);
            }
            if (!any) { var w = new Vector2(WorldView.TileW / 4, 0); into.Add(at - w); into.Add(at + w); }
        }
        float width = Wide(13, 2);
        int type = Looks.Cable(Sim);
        Lines(all, Shade, width * 1.8f);
        Lines(dead, Dead, width); Lines(idle, Cables[type][0], width); Lines(flowing, Cables[type][1], width); Lines(full, Cables[type][2], width);

        // Von hinten nach vorn
        var buildings = Sim.Miners.Concat<Entity>(Sim.Mills).Concat(Sim.Factories).Concat(Sim.FreightYards).Concat(Sim.Labs).Concat(Sim.Plants).Concat(Sim.Turbines).Concat(Sim.Stores).Concat(Sim.Inverters).Concat(Sim.SunTowers).Concat(Sim.Mirrors).Concat(Sim.Pumps).Concat(Sim.Tanks).Concat(Sim.Burners).Concat(Sim.Refiners).Concat(Sim.Injectors).Concat(Sim.WaterPumps).Concat(Sim.Boosters).Concat(LineParts()).OrderBy(e => e.Y + e.Size).ToList();
        List<Vector2> live = [], cut = [];
        foreach (var (a, b) in Sim.PoleWires) Wire(a, b, a.Live);
        foreach (var e in buildings) if (e.Feeder is { } pole) Wire(pole, e, pole.Live);
        void Wire(Entity a, Entity b, bool on) { var l = on ? live : cut; l.Add(Middle(a)); l.Add(Middle(b)); }
        Lines(cut, Dead, Wide(4, 1)); Lines(live, Live, Wide(4, 1));

        DrawLongLine();

        foreach (var e in buildings) // Schatten zuerst
            Pic(e.Kind switch
            {
                EntityKind.GridStation => LineArt.StationShadow[(int)e.Dir], EntityKind.GridTower => LineArt.TowerShadow[WorldView.TurnOf(Sim, (GridTower)e)],
                EntityKind.Miner => Atlas.Mine.Shadow[Looks.Mine(Sim)][(int)e.Dir], EntityKind.Mill => Atlas.MillShadow[(int)e.Dir], EntityKind.Plant => Atlas.Plant.Shadow[Looks.Plant(Sim)][(int)e.Dir], EntityKind.Plant2 or EntityKind.Plant3 => Atlas.DustPlant.Of(e.Kind).Shadow[Looks.Plant(Sim, e.Kind)][(int)e.Dir],
                var k when Atlas.Works.TryGetValue(k, out var works) => works.Shadow[(int)e.Dir], var k when Atlas.Hubs.TryGetValue(k, out var hub) => hub.Shadow, EntityKind.SunTower => Atlas.Sun.TowerShadow, EntityKind.Mirror => Atlas.Sun.MirrorShadow[4][1], EntityKind.Freight => FreightArt.Of[(int)e.Dir].Shadow, EntityKind.Tank => Atlas.Oil.TankShadow, var k when Atlas.Oil.Machines.TryGetValue(k, out var oil) => oil.Shadow[(int)e.Dir], _ => Atlas.LabShadow,
            }, e.X, e.Y);
        foreach (var e in buildings)
        {
            int d = (int)e.Dir;
            switch (e)
            {
                case GridStation: Pic(LineArt.Station[d], e.X, e.Y); break;
                case GridTower t: Pic(LineArt.Tower[WorldView.TurnOf(Sim, t)], e.X, e.Y); break;
                case Miner m: DrawMine(m); break;
                case Mill: Pic(Atlas.Mill[d][0], e.X, e.Y); break;
                case Lab l: Pic(Atlas.Lab, e.X, e.Y); if (l.Power > 0) Pic(Atlas.LabLight, e.X, e.Y); break;
                case Plant { Kind: EntityKind.Plant2 or EntityKind.Plant3 } p: var two = Atlas.DustPlant.Of(p.Kind); int grown = Looks.Plant(Sim, p.Kind); Pic(two.Body[grown][d], e.X, e.Y); if (p.LoadKw > 0) Pic((p.Fuel == ItemType.Dust ? two.Burner : two.Glow)[grown][d][1], e.X, e.Y); break;
                case Plant p: Pic(Atlas.Plant.Body[Looks.Plant(Sim)][d], e.X, e.Y); if (p.LoadKw > 0) Pic(Atlas.Plant.Load[Looks.Plant(Sim)][d][2], e.X, e.Y); break;
                case Works w when Atlas.Works.TryGetValue(w.Kind, out var art): Pic(art.Body[d], e.X, e.Y); if (art.Crane[d] is [var crane, ..]) Pic(crane, e.X, e.Y); break;
                case Mirror: Pic(Atlas.Sun.Mirror[4][1], e.X, e.Y); break;
                case SunTower t: Pic(Atlas.Sun.Tower, e.X, e.Y); Pic(Atlas.Sun.Head[t.HeatKw > 0 ? 4 : 0], e.X, e.Y); break;
                case FreightYard: var yard = FreightArt.Of[d]; Pic(yard.Body, e.X, e.Y); Pic(yard.Portal, e.X, e.Y); Pic(yard.Crane, e.X, e.Y); break;
                case OilTank: Pic(Atlas.Oil.Tank, e.X, e.Y); Pic(Atlas.Oil.TankRoof[5], e.X, e.Y); break;
                case var m when Atlas.Oil.Machines.TryGetValue(m.Kind, out var oil):
                    Pic(oil.Body[d], e.X, e.Y);
                    if (m is Pump or WaterPump or Booster) Pic(oil.Run[d][Shapes.Hash(e.X, e.Y) % oil.Run[d].Length], e.X, e.Y);
                    if (m is Booster { Cleans: false }) Pic(Atlas.Oil.Needle[d][2], e.X, e.Y);
                    if (m is Burner { LoadKw: > 0, Kind: EntityKind.OilPlant } or Refiner { GramsPerSecond: > 0 }) Pic(oil.Glow[d][1], e.X, e.Y);
                    if (m is Refiner { FlarePerSecond: > 0 }) Pic(oil.Flame[d][1], e.X, e.Y);
                    break;
                case Source s when Atlas.Hubs.TryGetValue(s.Kind, out var hub): Pic(hub.Body, e.X, e.Y); if (hub.Rotor.Length > 0) Pic(hub.Rotor[Shapes.Hash(e.X, e.Y) % 12], e.X, e.Y); break;
            }
        }
    }

    static Vector2 Middle(Entity e) => new((e.X + e.Size / 2f) * WorldView.TileW, (e.Y + e.Size / 2f) * WorldView.TileH);
}

/// <summary>Die eigene Figur. Sie bleibt auf dem Schirm immer gleich groß, damit man sich wiederfindet.</summary>
public partial class RegionFigure : Node2D
{
    public const float Size = 0.62f;
    public required RegionView Region;

    public override void _Ready() { Material = Atlas.PixelMaterial(); TextureFilter = TextureFilterEnum.Linear; }

    public override void _Draw()
    {
        var figure = Atlas.Player[0][Region.World.Facing];
        Atlas.Draw(this, figure.StandShadow, Vector2.Zero, Colors.White);
        Atlas.Draw(this, figure.Stand[0], Vector2.Zero, Region.World.Daylight.Bright);
    }
}
