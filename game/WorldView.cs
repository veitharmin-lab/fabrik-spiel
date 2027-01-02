using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Zeichnet die Welt im Pixel-Stil, Blick von schräg oben. Das Raster bleibt 2D, aber Felder sind
/// gestaucht, Gebäude haben Höhe und Schatten und verdecken, was hinter ihnen liegt.
/// </summary>
public partial class WorldView : Node2D
{
    public const float TileW = 64, TileH = 50; // gestaucht = gekippte Kamera
    const float BeltHeight = 9; // so hoch liegt die Kohle über dem Boden

    public required Main Main;
    World Sim => Main.Sim;
    float _time, _beltWay;
    double _beltTime;
    readonly List<Standing> _standing = new();
    readonly Label2D _texts = new();

    /// <summary>Alles, was hoch steht und die Figur verdecken kann. Front ist die vordere Kante in Feldern.</summary>
    readonly record struct Standing(float Front, Entity? Building, int Tree, Vector2 At, CityPart? Part = null);
    readonly List<(string text, Vector2 pos, float born)> _popups = new();

    public static Vector2I ToCell(Vector2 p) => new(Mathf.FloorToInt(p.X / TileW), Mathf.FloorToInt(p.Y / TileH));
    public static Vector2 CellCenter(float x, float y) => new((x + 0.5f) * TileW, (y + 0.5f) * TileH);
    public void Popup(string text, Vector2 pos) { _popups.Add((Up(text), pos, _time)); LastPopup = text; }
    internal string LastPopup { get; private set; } = ""; // nur für Prüfläufe

    float LifeOf(string popup) => popup == _levelText ? 4 : popup == _refundText ? 1.4f : 0.8f; // Beträge liest man etwas länger

    long _refund; int _coalLost; float _refundAt = -1; string _refundText = "", _levelText = "";
    /// <summary>„+50 $“ am Abriss. Beim Ziehen über viele Teile zählt ein einziger Text hoch.</summary>
    void ShowRefund(Refund r)
    {
        if (r.Money == 0 && r.CoalLost == 0) return; // Windräder und Batterien gehen zurück ins Lager
        if (_time - _refundAt > 0.5f) (_refund, _coalLost) = (0, 0);
        else _popups.RemoveAll(p => p.text == _refundText && p.born == _refundAt);
        _refund += r.Money; _coalLost += r.CoalLost; _refundAt = _time;
        _refundText = T($"+{_refund:N0} $") + (_coalLost > 0 ? T($", {Units.Mass(_coalLost)} Kohle weg") : "");
        Popup(_refundText, new Vector2(r.X * TileW, r.Y * TileH) + new Vector2(TileW, TileH) * r.Size / 2f);
    }

    static float HeightOf(EntityKind k) => k switch { EntityKind.Miner or EntityKind.Mill => 14, EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.Lab => 40, EntityKind.Cable => 0, EntityKind.Pole => 61, EntityKind.Turbine or EntityKind.Turbine2 => 10, EntityKind.Battery => 24, EntityKind.Belt or EntityKind.Splitter => BeltHeight, EntityKind.Crossing => 26,
        EntityKind.Module or EntityKind.CrystalModule => 0, EntityKind.Inverter => 12, EntityKind.Mirror => 24, EntityKind.SandStore => 72, EntityKind.SunTower => 60,
        EntityKind.Pipe => 0, EntityKind.Pump => 24, EntityKind.Tank or EntityKind.Injector => 14, EntityKind.MotorHall => 62, EntityKind.Coker => 90, EntityKind.WellPump or EntityKind.Booster => 24, EntityKind.ShorePump => 8, _ => 40 };
    /// <summary>Fläche auf dem Schirm mit Dach. Ein Mast ist schmal und verdeckt kaum, was hinter ihm liegt.</summary>
    static Rect2 BoxOf(EntityKind k, int x, int y)
    {
        if (k == EntityKind.GridTower) return TowerBox(x, y);
        float h = HeightOf(k), side = k == EntityKind.Pole ? 14 : 0;
        int size = World.SizeOf(k);
        return new Rect2(x * TileW + side, y * TileH - h, size * TileW - 2 * side, size * TileH + h);
    }

    /// <summary>Alles, was ein Gebäude verdeckt. Bei Mine und Kraftwerk ragt das mit dem Ausbau immer höher hinauf.</summary>
    Rect2 CoverOf(Entity e)
    {
        var o = Corner(e.X, e.Y); var box = BoxOf(e.Kind, e.X, e.Y);
        Rect2 Of(in Sprite s) => new(o + s.Offset, s.Source.Size * Atlas.Scale);
        return e.Kind switch
        {
            EntityKind.Miner => box.Merge(Of(Atlas.Mine.Wheel[Looks.Mine(Sim)][(int)e.Dir][0])),
            EntityKind.Plant => box.Merge(Of(Atlas.Plant.Body[Looks.Plant(Sim)][(int)e.Dir])),
            EntityKind.Plant2 or EntityKind.Plant3 => box.Merge(Of(Atlas.DustPlant.Of(e.Kind).Body[Looks.Plant(Sim, e.Kind)][(int)e.Dir])),
            _ => box,
        };
    }

    static Rect2 TowerOf(SunTower t) => new(t.X * TileW + 88, t.Y * TileH - 190, 76, 260);
    /// <summary>Schlanker Turm eines Windrads, ab der linken oberen Ecke der Grundfläche.</summary>
    static Rect2 TowerOf(Turbine t) => t.Size == 3 ? new(t.X * TileW + 84, t.Y * TileH - 230, 24, 300) : new(t.X * TileW + 45, t.Y * TileH - 125, 20, 180);

    /// <summary>Gebäude unter dem Mauszeiger, auch wenn man auf Dach oder Vorderseite zeigt.</summary>
    public Entity? Pick(Vector2 p)
    {
        var c = ToCell(p);
        for (int dy = 6; dy >= 0; dy--)
            if (Sim.At(c.X, c.Y + dy) is Turbine t && TowerOf(t).HasPoint(p)) return t;
            else if (Sim.At(c.X, c.Y + dy) is SunTower s && TowerOf(s).HasPoint(p)) return s;
            else if (Sim.At(c.X, c.Y + dy) is Refiner { Kind: EntityKind.Column } r && TowerOf(r).HasPoint(p)) return r;
            else if (Sim.At(c.X, c.Y + dy) is GridTower g && TowerCovers(g, p)) return g;
        for (int dy = 2; dy >= 0; dy--)
            if (Sim.At(c.X, c.Y + dy) is { } e and not (Belt or Splitter or City or GridTower)) // eine Stadt zählt nur auf ihren eigenen Feldern
                if (e is Crossing ? dy == 0 || p.Y > e.Y * TileH - 12 : BoxOf(e.Kind, e.X, e.Y).HasPoint(p)) // das Deck ragt hoch, aber die Mitte des Feldes dahinter gehört dem Band dort
                    return e is Crossing ? CableAbove(e, p) ?? e : e;
        if (Sim.Top(c.X, c.Y) is { } there) return there is Belt or Splitter ? CableAbove(there, p) ?? there : there;
        // Ist das Feld leer, zählen auch das Schaufelrad und die Kühltürme, die hineinragen
        for (int dy = 1; dy <= 3; dy++)
            if (Sim.At(c.X, c.Y + dy) is { } e and (Miner or Plant) && CoverOf(e).Grow(-6).HasPoint(p)) return e;
        return null;
    }

    public override void _Ready()
    {
        Material = Atlas.PixelMaterial();
        TextureFilter = TextureFilterEnum.Linear; // der Shader macht daraus scharfe Pixel
        _style = new LandStyle(Sim);
        _cityParts = Sim.Cities.Select(c => CityPart.Of(Sim, c).ToArray()).ToArray();
        AddChild(_land);
        _land.AddChild(new Ground(Sim, _style));
        _chunks = new GroundChunk?[(Sim.Width + GroundChunk.Size - 1) / GroundChunk.Size, (Sim.Height + GroundChunk.Size - 1) / GroundChunk.Size];
        AddChild(_texts);
        AddChild(_daylight);
        AddChild(_chosen = new RouteOutline(PaintRoute));
        AddChild(_outline = new RouteOutline(PaintRoute));
        StepBright(0); // gezeichnet wird schon vor dem ersten _Process
        BeginAir();
    }

    readonly Daylight _daylight = new();
    internal Daylight Daylight => _daylight;
    internal LandStyle Style => _style;
    readonly Node2D _land = new(); // alles am Boden
    /// <summary>Feste Uhrzeit für Bilder.</summary>
    internal float? TimeOfDay;
    LandStyle _style = null!;
    GroundChunk?[,] _chunks = null!;

    /// <summary>Ausschnitt der Welt auf dem Schirm in Feldern, mit Rand für alles, was hineinragt.</summary>
    (int x0, int y0, int x1, int y1) InView()
    {
        var view = GetCanvasTransform().AffineInverse() * GetViewportRect();
        var a = ToCell(view.Position) - new Vector2I(3, 3);
        var b = ToCell(view.End) + new Vector2I(3, 3);
        return (Math.Max(a.X, 0), Math.Max(a.Y, 0), Math.Min(b.X, Sim.Width - 1), Math.Min(b.Y, Sim.Height - 1));
    }

    /// <summary>Bodenstücke entstehen erst, wenn man sie sieht. Auf einer großen Karte wären es sonst Tausende.</summary>
    void ShowGround()
    {
        var (x0, y0, x1, y1) = InView();
        for (int y = y0 / GroundChunk.Size; y <= y1 / GroundChunk.Size; y++)
            for (int x = x0 / GroundChunk.Size; x <= x1 / GroundChunk.Size; x++)
            {
                if (_chunks[x, y] == null)
                    _land.AddChild(_chunks[x, y] = new GroundChunk { Sim = Sim, Style = _style, CellX = x * GroundChunk.Size, CellY = y * GroundChunk.Size, ZIndex = -1, Material = Material });
                _chunks[x, y]!.Refresh();
            }
    }

    public override void _Process(double delta)
    {
        _land.Visible = !Main.OnlyRegion;
        if (_land.Visible) ShowGround();
        _daylight.Show(TimeOfDay ?? (Sim.DayTick + Main.Alpha) / World.DayTicks);
        _texts.Modulate = _daylight.Bright;
        if ((int)(_time / 10) != (int)((_time + (float)delta) / 10)) ForgetBelts();
        _time += (float)delta;
        _moved = Main.Stopped ? 0 : (float)delta;
        // Strecke aufsummieren statt aus dem Tick berechnen, sonst springen die Rillen beim Tempo-Upgrade
        double now = Sim.Tick + Main.Alpha;
        double way = Math.Max(0, now - _beltTime) * Sim.BeltSpeed / Belt.Length;
        _beltWay = (float)((_beltWay + way) % 1);
        _beltStep = (float)Math.Min(1, way * 4);
        _beltTime = now;
        StepCables();
        ShowRoute();
        ShowAir();
        StepRotors((float)delta);
        StepFreight((float)delta);
        ProcessCrew((float)delta);
        StepBright((float)delta);
        var back = Sim.TakeRefunds();
        foreach (var r in back) { ShowRefund(r); if (r.Money > 0) Main.MoneyBack(); }
        foreach (var r in back.OrderByDescending(r => r.Size).Take(4)) Sounds.PlayAt(this, r.Size > 1 ? "abreissen" : "legen", new Vector2(r.X * TileW, r.Y * TileH), 0, r.Size > 1 ? 1 : 0.8f); // ein ganzer Bereich soll nicht krachen wie hundert Häuser
        foreach (var (c, bonus) in Sim.TakeLevelUps()) { Popup(_levelText = c.GotProbes > 0 ? T($"Level {c.Level}, +{bonus:N0} $ und {c.GotProbes} Proben") : T($"Level {c.Level}, +{bonus:N0} $"), new Vector2((c.Layout.X + c.Layout.Width / 2f) * TileW, (c.Layout.Y + c.Layout.Height / 2f) * TileH)); Main.MoneyBack(); }
        _popups.RemoveAll(p => _time - p.born > LifeOf(p.text));
    }

    public override void _Draw()
    {
        Cranes = 0;
        var (x0, y0, x1, y1) = InView();

        _texts.Clear();
        _standing.Clear();
        if (Main.OnlyRegion) return;
        DrawPipes(x0, y0, x1, y1); // ganz unten
        DrawCables(x0, y0, x1, y1, under: true);
        DrawModules(x0, y0, x1, y1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                switch (Sim.At(x, y))
                {
                    case Belt belt: DrawBelt(belt.X, belt.Y, belt.Dir, belt); break;
                    case Splitter s: DrawSplitter(Corner(x, y), x, y, s.Dir, s); break;
                    case Crossing c: DrawUnder(x, y, c.Dir, c); _standing.Add(new(y + 0.03f, c, -1, default)); break; // das Deck nach dem Gebäude dahinter, auch nach dem Sonnenturm, aber vor der Figur, die darauf steht
                    case null when _style.TreeAt(x, y) is >= 0 and var tree: { var foot = LandStyle.FootOf(x, y); _standing.Add(new(foot.Y, null, tree, foot * new Vector2(TileW, TileH))); break; }
                    case Pole pole: _standing.Add(new(y + 0.5f, pole, -1, default)); break; // die Figur kann daran vorbei
                    // Das Feld unten links zählt, so entsteht die Reihenfolge von hinten nach vorn.
                    case City or SunModule: break; // steht als viele einzelne Teile da, oder ist Boden
                    case Mirror m: if (x == m.X && y == m.Y + 1) _standing.Add(new(y + 0.6f, m, -1, default)); break; // die Figur geht davor vorbei
                    case SunTower t: if (x == t.X && y == t.Y + t.Size - 1) _standing.Add(new(y + 1.02f, t, -1, default)); break; // nach dem Speicher daneben, die Rutsche liegt darüber
                    case { } e when x == e.X && y == e.Y + e.Size - 1: _standing.Add(new(y + 1, e, -1, default)); break;
                }
        foreach (var t in Sim.Turbines) // Turm und Schatten ragen weit ins Bild, auch wenn der Fuß noch draußen steht
        {
            int foot = t.Y + t.Size - 1;
            bool near = t.X >= x0 - 9 && t.X <= x1 && foot >= y0 && foot <= y1 + 7, seen = t.X >= x0 && foot <= y1;
            if (near && !seen) _standing.Add(new(foot + 1, t, -1, default));
        }
        foreach (var t in Sim.SunTowers)
        {
            int foot = t.Y + t.Size - 1;
            if (t.X >= x0 - 9 && t.X <= x1 && foot >= y0 && foot <= y1 + 7 && !(t.X >= x0 && foot <= y1)) _standing.Add(new(foot + 1.02f, t, -1, default));
        }
        StandTall(x0, y0, x1, y1);
        StandTowers(x0, y0, x1, y1);
        StandCities(x0, y0, x1, y1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Sim.At(x, y) is { } e && World.IsBelting(e.Kind)) DrawCargo(CargoOn(e));
        DrawCables(x0, y0, x1, y1, under: false); // über Bändern und Ware

        if (Main.Tool is Tool.Cable or Tool.Demolish) // beim Verlegen scheinen Kabel durch Solarmodule und Spiegel
            foreach (var cable in Sim.Cables)
                if (Sim.At(cable.X, cable.Y) is SunModule or Mirror) DrawCable(cable.X, cable.Y, cable, 0.55f);

        if (Main.Tool is Tool.Pipe or Tool.Demolish)
        {
            _alpha = 0.55f;
            foreach (var p in _pipesInView) if (Sim.At(p.X, p.Y) is not (null or Crossing) || Sim.CableAt(p.X, p.Y) != null) DrawPipe(p);
            _alpha = 1;
        }

        DrawOrders();
        DrawPlannedLine();
        foreach (var s in _standing) DrawShadow(s);
        if (_daylight.Pool.A > 0) foreach (var s in _standing) if (s.Part is { } part) DrawPartPool(part);
        DrawBuildingsAndPlayer();
        DrawPoleWires();
        DrawLongLine();
        DrawOrderMarks();
        DrawHelpers();
        DrawSight();

        DrawChosen();
        DrawCursor();
        foreach (var (text, pos, born) in _popups)
        {
            float t = (_time - born) / LifeOf(text);
            _texts.Add(text, pos - new Vector2(8, 10 + 30 * t), 26, new Color(UiTheme.Text, 1 - t));
        }
    }

    /// <summary>Bild aus dem Atlas, origin ist die linke obere Ecke von Feld oder Gebäude.</summary>
    void Pic(in Sprite s, Vector2 origin, Color tint) => Atlas.Draw(_on ?? this, s, origin, Fade(tint));
    void Pic(in Sprite s, Vector2 origin) => Pic(s, origin, Colors.White);

    void DrawShadow(in Standing s)
    {
        if (s.Part is { } part) { DrawPartShadow(part); return; }
        if (s.Building is not { } e) { if (_style.TreeShadows[s.Tree] is { } shadow) Pic(shadow, s.At); return; }
        var o = new Vector2(e.X * TileW, e.Y * TileH);
        switch (e.Kind)
        {
            case EntityKind.Miner: Pic(Atlas.Mine.Shadow[Looks.Mine(Sim)][(int)e.Dir], o); break;
            case var k when Atlas.Works.TryGetValue(k, out var works): Pic(works.Shadow[(int)e.Dir], o); break;
            case var k when Atlas.Hubs.TryGetValue(k, out var hub):
                Pic(hub.Shadow, o);
                if (hub.RotorShadow.Length > 0) Pic(hub.RotorShadow[RotorFrame(e as Turbine) % hub.RotorShadow.Length], o);
                break;
            case EntityKind.Mill: Pic(Atlas.MillShadow[(int)e.Dir], o); break;
            case EntityKind.Plant: Pic(Atlas.Plant.Shadow[Looks.Plant(Sim)][(int)e.Dir], o); break;
            case EntityKind.Plant2 or EntityKind.Plant3: Pic(Atlas.DustPlant.Of(e.Kind).Shadow[Looks.Plant(Sim, e.Kind)][(int)e.Dir], o); break;
            case EntityKind.Lab: Pic(Atlas.LabShadow, o); break;
            case var k when Atlas.Oil.Machines.TryGetValue(k, out var oil): Pic(oil.Shadow[(int)e.Dir], o); break;
            case EntityKind.Tank: Pic(Atlas.Oil.TankShadow, o); break;
            case EntityKind.Mirror: DrawMirrorShadow(o, (Mirror)e); break;
            case EntityKind.SunTower: Pic(Atlas.Sun.TowerShadow, o); break;
            case EntityKind.Freight: Pic(FreightArt.Of[(int)e.Dir].Shadow, o); break;
            case EntityKind.Pole: Pic(Atlas.PoleShadow, PoleFoot(e.X, e.Y)); break;
            case EntityKind.GridStation or EntityKind.GridTower: DrawLineShadow(e); break;
        }
    }

    public static bool IsFree(World w, int x, int y) => w.At(x, y) == null && w.CableAt(x, y) == null && w.PipeAt(x, y) == null;

    // ---- Band ----

    void DrawBelt(int x, int y, Dir dir, Belt? belt = null)
    {
        var o = Corner(x, y);
        var art = BeltLook;
        int frame = FrameOf(belt);
        var from = EntrySide(x, y, dir);
        if (from != dir.Opposite()) Pic(art.Curve[(int)from][(int)dir][frame], o);
        else
        {
            // Wo von der Seite etwas zuläuft, fehlt das Geländer
            int open = (FeedsFrom(x, y, dir.Next().Opposite()) ? 1 : 0) + (FeedsFrom(x, y, dir.Next()) ? 2 : 0);
            Pic(art.Straight[(int)dir][open][frame], o);
            if (!FeedsFrom(x, y, dir.Opposite())) Pic(Atlas.BeltArt.Start[(int)dir], o);
        }
        if (!World.Takes(Sim.At(x + dir.Dx(), y + dir.Dy()), dir)) Pic(Atlas.BeltArt.End[(int)dir], o); // freies Ende: Umlenkrolle
    }

    /// <summary>
    /// Weg über ein Feld in Feldbreiten ab der Mitte: gerade durch, in Kurven als Viertelkreis.
    /// t = 0 ist die Eintrittskante, t = 1 die Austrittskante und zugleich t = 0 des nächsten Feldes.
    /// </summary>
    public static Vector2 PathPoint(Dir from, Dir to, float t)
    {
        var d = new Vector2(to.Dx(), to.Dy());
        if (from == to.Opposite()) return d * (t - 0.5f);
        var f = new Vector2(from.Dx(), from.Dy());
        if (t < 0) return f * (0.5f - t); // noch auf dem Feld davor
        if (t > 1) return d * (t - 0.5f); // schon auf dem Feld dahinter
        float a = t * Mathf.Pi / 2;
        return (f + d - d * Mathf.Cos(a) - f * Mathf.Sin(a)) * 0.5f;
    }

    static Vector2 ToWorld(int x, int y, Vector2 offset) => CellCenter(x + offset.X, y + offset.Y) - new Vector2(0, BeltHeight);

    Dir EntrySide(int x, int y, Dir dir) => Route.EntrySide(Sim, x, y, dir);

    /// <summary>
    /// Position weich zwischen zwei Ticks. reach verlängert den Weg gleitend über die Austrittskante
    /// hinaus, damit Ware erst im Tor eines Gebäudes verschwindet.
    /// </summary>
    public static Vector2 ItemPosition(Belt belt, in BeltItem it, float alpha, float reach = 0)
    {
        float t = (it.Pos - it.Moved * (1 - alpha)) / Belt.Length;
        if (t > 0) t += reach * t * t;
        return ToWorld(belt.X, belt.Y, PathPoint(it.From, belt.Dir, t));
    }

    bool FeedsFrom(int x, int y, Dir side) => Sim.Hands(x, y, side.Opposite());

    /// <summary>alpha unter 1 zeichnet durchscheinend, etwa für die Bauvorschau.</summary>
    void DrawBuilding(EntityKind kind, int x, int y, Dir dir, Entity? m, float alpha)
    {
        _alpha = alpha;
        DrawShape(kind, x, y, dir, m);
        _alpha = 1;
    }

    // Alles zeichnet über diese Aufrufe, damit die Durchsichtigkeit überall gilt.
    float _alpha = 1;
    Color Fade(Color c) => new(c, c.A * _alpha);
    new void DrawRect(Rect2 r, Color c, bool filled = true, float width = -1) => base.DrawRect(r, Fade(c), filled, width);

    void DrawShape(EntityKind kind, int x, int y, Dir dir, Entity? m)
    {
        var o = new Vector2(x * TileW, y * TileH);
        switch (kind)
        {
            case EntityKind.Belt: DrawBelt(x, y, dir); break;
            case EntityKind.Splitter: DrawSplitter(o, x, y, dir, m as Splitter); break;
            case EntityKind.Crossing: if (m == null) DrawUnder(x, y, dir, null); DrawDeck(o, x, y, dir, m as Crossing); break;
            case EntityKind.Miner: DrawMiner(o, dir, m as Miner); break;
            case EntityKind.Mill: DrawMill(o, dir, m as Mill); break;
            case EntityKind.Plant: DrawPlant(o, dir, m as Plant); break;
            case EntityKind.Plant2 or EntityKind.Plant3: DrawDustPlant(kind, o, dir, m as Plant); break;
            case EntityKind.Lab: DrawLab(o, m as Lab); break;
            case EntityKind.Freight: DrawFreight(o, dir, m as FreightYard); break;
            case EntityKind.Cable: DrawCable(x, y, null, _alpha); break;
            case EntityKind.Pole: Pic(Atlas.Pole, PoleFoot(x, y)); if (m is Pole pole) DrawCamera(pole); break;
            case EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.Battery or EntityKind.Inverter or EntityKind.SandStore: DrawHub(kind, o, m as Source); break;
            case EntityKind.GridStation: DrawStation(o, dir, m as GridStation); break;
            case EntityKind.GridTower: DrawTower(x, y, m as GridTower); break;
            case EntityKind.Module or EntityKind.CrystalModule: DrawModulePlan(kind, o, x, y); break;
            case EntityKind.Mirror: DrawMirror(o, x, y, m is Mirror r ? r.Tower : Sim.TowerFor(x, y)); break;
            case EntityKind.SunTower: DrawSunTower(o, m as SunTower); break;
            case EntityKind.Pipe: DrawPipePlan(o, x, y, dir); break;
            case EntityKind.Tank: DrawTank(o, m as OilTank); break;
            case EntityKind.Pump: DrawPump(o, dir, m as Pump); break;
            case EntityKind.Injector: DrawInjector(o, dir, m as Injector); break;
            case EntityKind.WellPump or EntityKind.ShorePump: DrawWaterPump(kind, o, dir, m as WaterPump); break;
            case EntityKind.Booster or EntityKind.Purifier: DrawBooster(kind, o, dir, m as Booster); break;
            case EntityKind.OilPlant or EntityKind.MotorHall: DrawBurner(kind, o, dir, m as Burner); break;
            case EntityKind.Column or EntityKind.Coker: DrawRefiner(kind, o, dir, m as Refiner); break;
            default: DrawWorks(kind, o, dir, m as Works); break;
        }
    }

    /// <summary>Vier Ecken um das, dessen Werte offen sind.</summary>
    void DrawChosen()
    {
        if (Main.Detail is not { } e || e is Belt or Crossing) return; // ein Bandabschnitt ist umrandet, siehe ShowRoute
        var r = (e is City c ? new Rect2(c.Layout.X * TileW, c.Layout.Y * TileH, c.Layout.Width * TileW, c.Layout.Height * TileH) : BoxOf(e.Kind, e.X, e.Y)).Grow(8);
        float arm = Mathf.Min(22, r.Size.X / 4);
        foreach (var (corner, x, y) in new[] { (r.Position, 1, 1), (new Vector2(r.End.X, r.Position.Y), -1, 1), (r.End, -1, -1), (new Vector2(r.Position.X, r.End.Y), 1, -1) })
            DrawPolyline([corner + new Vector2(arm * x, 0), corner, corner + new Vector2(0, arm * y)], UiTheme.Text, 4);
    }

    /// <summary>
    /// Kleiner Pfeil vor dem Ausgang. Nur beim Platzieren und beim Draufzeigen, so wollte es Veith. Sonst zeigt den Ausgang
    /// allein die Form des Gebäudes.
    /// </summary>
    void DrawExit(EntityKind kind, int x, int y, Dir dir, bool plan = false)
    {
        int size = World.SizeOf(kind);
        DrawPorts(kind, x, y, dir, plan);
        if (World.IsJunction(kind))
        {
            void Out(Dir way) => DrawArrow(CellCenter(x + way.Dx(), y + way.Dy()), way);
            if (kind == EntityKind.Crossing) { var (over, under) = Crossing.WaysOf(dir); Out(over); Out(under); return; }
            var s = Sim.At(x, y) as Splitter is { } there && !plan ? there : new Splitter(x, y, dir);
            for (int i = 0; i < Splitter.Ways; i++) if (plan || Sim.LeadsOut(s, i)) Out(s.WayOf(i));
            return;
        }
        Vector2 at;
        if (World.HasChute(kind)) { var (ox, oy) = World.OutputCell(x, y, size, dir); at = CellCenter(ox, oy); }
        else if (PlantSpec.Is(kind) || kind is EntityKind.GridStation or EntityKind.OilPlant or EntityKind.MotorHall) at = new((x + size / 2f + dir.Dx() * (size + 1) / 2f) * TileW, (y + size / 2f + dir.Dy() * (size + 1) / 2f) * TileH); // Strom, an der ganzen Seite
        else return;
        DrawArrow(at, dir);
    }

    void DrawArrow(Vector2 at, Dir dir)
    {
        Vector2 along = new(dir.Dx() * TileW, dir.Dy() * TileH), across = new(-dir.Dy() * TileW, dir.Dx() * TileH);
        Vector2 P(float a, float b) => at + along * a + across * b;
        var arrow = new[] { P(-0.32f, -0.09f), P(0.02f, -0.09f), P(0.02f, -0.27f), P(0.36f, 0), P(0.02f, 0.27f), P(0.02f, 0.09f), P(-0.32f, 0.09f) };
        DrawColoredPolygon(arrow, new Color(UiTheme.Text, 0.92f));
        DrawPolyline([.. arrow, arrow[0]], new Color(UiTheme.Surface, 0.9f), 3);
    }

    void DrawCursor()
    {
        var c = Main.Spot;
        if (!Sim.InBounds(c.X, c.Y)) return;
        if (Main.Dragging && Main.KindOf(Main.Tool) is { } many) { DrawReach(true); DrawArea(many); }
        else if (Main.KindOf(Main.Tool) is { } kind)
        {
            int size = World.SizeOf(kind);
            if (kind == EntityKind.Pipe) DrawOpenPorts();
            bool fits = Sim.FitsPlan(kind, c.X, c.Y), start = kind == EntityKind.Pipe && fits && HasPipe(c.X, c.Y); // von einem liegenden Rohr aus zieht man weiter
            var clash = !fits || start ? null : kind == EntityKind.Pipe ? Sim.PipeClash(c.X, c.Y, Main.BuildDir, PipeRules.Single) : Sim.PlanClash(kind, c.X, c.Y, Main.BuildDir);
            long missing = Sim.MissingFor(kind, c.X, c.Y);
            DrawReach(true);
            DrawPolePlan(kind, c.X, c.Y, Main.BuildDir);
            if (kind is EntityKind.Turbine or EntityKind.Turbine2) DrawWindPlan(kind, c.X, c.Y);
            if (kind is EntityKind.Mirror or EntityKind.SunTower) DrawSunPlan(kind, c.X, c.Y);
            DrawBuilding(kind, c.X, c.Y, Main.BuildDir, null, 0.6f);
            if (kind is EntityKind.Belt or EntityKind.Splitter) DrawCableOver(c.X, c.Y, kind, Main.BuildDir); // liegt auch nachher obenauf
            DrawLinePlan(kind, c.X, c.Y);
            DrawExit(kind, c.X, c.Y, Main.BuildDir, true);
            var r = new Rect2(c.X * TileW, c.Y * TileH, size * TileW, size * TileH);
            var col = clash != null ? new Color(1, 0.25f, 0.2f) : start || fits && missing > 0 ? new Color(0.80f, 0.78f, 0.72f) : fits ? (Sim.InReach(c.X, c.Y, size) ? new Color(0.3f, 1, 0.4f) : new Color(0.45f, 0.75f, 1)) : new Color(1, 0.25f, 0.2f);
            DrawRect(r, new Color(col, 0.18f));
            DrawRect(r, col, false, 3);
            var under = new Vector2(r.Position.X, r.End.Y + 28 + UnderPorts(kind));
            if (clash is { } mixed) _texts.Add(ClashText(c.X, c.Y, mixed), under, 26, UiTheme.Text);
            else if (fits && missing > 0) // Platz passt, nur das Geld fehlt
                _texts.Add(T($"es fehlen {missing:N0} $"), under, 26, UiTheme.Text);
        }
        else if (Main.Tool == Tool.Blueprint) DrawHeldBlueprint();
        else if (Main.Tool == Tool.Mark) DrawMarking();
        else if (Main.Tool == Tool.Demolish) DrawDemolish();
        else
        {
            if (Main.Pointed is { } e && !Main.HudCovers(Main.MouseScreen)) DrawExit(e.Kind, e.X, e.Y, e.Dir);
            bool ore = Sim.CanMine(c.X, c.Y), near = Sim.Player.CanReach(c.X, c.Y);
            if (ore && !near) DrawReach(false);
            if (_outline.Shown == null || ore) DrawRect(new Rect2(c.X * TileW, c.Y * TileH, TileW, TileH), new Color(1, 1, 1, ore && near ? 0.6f : 0.15f), false, 2);
        }
    }
}

/// <summary>Schrift über der Welt, ohne den Pixel-Shader, damit sie glatt bleibt.</summary>
public partial class Label2D : Node2D
{
    readonly List<(string text, Vector2 at, int size, Color color)> _lines = new();
    public void Clear() { if (_lines.Count > 0) QueueRedraw(); _lines.Clear(); }
    public void Add(string text, Vector2 at, int size, Color color) { _lines.Add((text, at, size, color)); QueueRedraw(); }

    public override void _Draw()
    {
        foreach (var (text, at, size, color) in _lines) DrawString(UiTheme.SemiBold, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
