using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;
using Fabrik.Sim;
using Godot;
using Probe = Fabrik.Ebenen.Probe;

namespace Fabrik.Entwurf;

/// <summary>Was unter der Maus entstehen würde: der Befehl, der beim Klicken käme, und ob er ginge.</summary>
public readonly record struct Ghost(Deed Deed, Hindrance Why);

/// <summary>
/// Eine selbst gebaute Anlage auf allen Ebenen. Solange sie nichts leistet, sieht man auf der Landkarte ihr Gelände, danach das Zeichen eines Speichers.
/// Gezeichnet wird, was wirklich gebaut ist, auf jeder Zoomstufe an derselben Stelle.
/// </summary>
public partial class EstateView : Node2D
{
    public Estate Estate { get; private set; }
    public readonly double X, Y;
    public Vector2 Corner => new((float)(X - Site.Width / 2.0), (float)(Y - Site.Height / 2.0));
    /// <summary>Wo die Leitungen des Landes ankommen und abgehen, in Feldern der Welt.</summary>
    public (double x, double y) PowerIn => (Corner.X + 5, Corner.Y + 14);
    public (double x, double y) PowerOut => (Corner.X + 122, Corner.Y + 14);
    public Ghost? Ghost;

    readonly Node2D _real;
    (long second, int version) _read = (-1, -1);
    double _scale;
    int _beat;
    Color _bright = Colors.White;

    public EstateView(Estate e)
    {
        Estate = e; (X, Y) = Probe.Middle((e.X, e.Y));
        TextureFilter = TextureFilterEnum.LinearWithMipmaps; Material = Pictures.Material();
        AddChild(_real = new Node2D { TextureFilter = TextureFilterEnum.LinearWithMipmaps, Material = Pictures.Material() });
        _real.Draw += () => { _on = _real; DrawInside(); };
    }
    /// <summary>Nach dem Laden ist es dieselbe Anlage mit derselben Nummer, aber ein neues Objekt.</summary>
    public void Use(Estate e) { Estate = e; _read = (-1, -1); }

    /// <summary>So groß ist sie auf der Karte zu sehen: wenig gebaut, kleines Zeichen.</summary>
    public static int Look(Element design) => design.Cost < 24_000 ? 1 : design.Cost < 38_000 ? 2 : 3;
    static (Picture body, Picture shadow) Sign(int level) { var look = RealmArt.Station(StationKind.HeatStore, level); return (Pictures.OfMap(look.Body[0], level switch { 1 => "speicher_1", 2 => "speicher_2", _ => "speicher" }), Pictures.OfMap(look.Shadow!.Value, level switch { 1 => "speichers_1", 2 => "speichers_2", _ => "speichers" })); }

    public void Show(LevelCamera cam, long tick, double time, Color sky)
    {
        _scale = cam.Scale; _bright = new Color(1 / Math.Max(0.2f, sky.R), 1 / Math.Max(0.2f, sky.G), 1 / Math.Max(0.2f, sky.B));
        Position = cam.ToScreen(X, Y); Scale = Vector2.One * (float)(cam.Scale / WorldView.TileW);
        Visible = new Rect2(Vector2.Zero, cam.Screen).Grow((float)(150 * cam.Scale) + 60).HasPoint(Position);
        if (!Visible) return;
        var now = (tick / BuildWorld.TicksPerSecond, Estate.Version); int beat = (int)(time * 12);
        float real = Estate.Design.Own.Complete ? Melt.Real(cam.Scale) : 1;
        _real.Visible = real > 0; _real.Modulate = new Color(1, 1, 1, real);
        if (_real.Visible && (now != _read || beat != _beat || Ghost != null)) { (_read, _beat) = (now, beat); _real.QueueRedraw(); }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = Estate.Design.Own.Complete ? Melt.Sign(_scale) : 0; if (a <= 0) return;
        float size = Melt.Size(_scale, 0.42f); DrawSetTransform(new Vector2(0, (1 - size) * 26 * WorldView.TileH), 0, Vector2.One * size); // das Zeichen sinkt auf die Stelle des echten Geländes
        DrawSign(this, Look(Estate.Design), new Color(1, 1, 1, a));
    }
    /// <summary>Das Zeichen der Landkarte um den Nullpunkt herum.</summary>
    public static void DrawSign(CanvasItem on, int level, Color tint)
    {
        var corner = -new Vector2(0.5f, 0.5f) * Probe.CellTiles * Probe.Tile; var (body, shadow) = Sign(level);
        shadow.Draw(on, corner, tint * new Color(1, 1, 1, 0.8f)); body.Draw(on, corner, tint);
    }

    // ---- Das Innere ----

    static readonly Color Dark = new("2b2c2e"), Steel = new("7f8584"), SteelLight = new("a9aea9"), Cold = new("6b6f6e"), HeatRing = new("8a5136"), HeatGlow = new("f09a45"), Copper = new("a5603a"), CopperLight = new("d99463"), Isolator = new("ddd8c8"), CopperGlow = new("ffdf9e");
    CanvasItem _on = null!;

    static Vector2 At(double x, double y) => new Vector2((float)x - Site.Width / 2f, (float)y - Site.Height / 2f) * Probe.Tile;
    const double Main = 27.5, Bus = -1.2, Left = 8.6, Right = 118.4, Link = 45; // Sammelrohr unter und Schiene über jeder Reihe, ab der Ecke eines Hofs; dazu die Verbindungen der beiden Reihen

    void DrawInside()
    {
        var site = Estate.Site; var flows = Enumerable.Range(0, Site.Yards).Select(i => Inner.Flow(Estate, i)).ToArray();
        int charge = Math.Min(Estate.Taken, Estate.Ability.Charge), give = Math.Min(Estate.Load, Estate.Ability.Discharge); bool hot = charge + give > 0;
        for (int i = 0; i < Site.Yards; i++) Slab(i);

        // Strom: die Schiene kommt links an, läuft über jeder Reihe entlang und geht rechts wieder hinaus
        var (_, top) = Site.Corner(0); var (_, low) = Site.Corner(3);
        bool power = charge + give > 0;
        Pipe(true, 6, 17.5, Left, 17.5, charge > 0); Pipe(true, Left, top + Bus, Left, low + Bus, charge > 0);
        foreach (int y in new[] { top, low }) Pipe(true, Left, y + Bus, Right, y + Bus, power);
        Pipe(true, Right, top + Bus, Right, low + Bus, give > 0); Pipe(true, Right, 17.5, 121, 17.5, give > 0);
        // Hitze: ein Sammelrohr unter jeder Reihe, beide verbunden
        foreach (int y in new[] { top, low }) Pipe(false, 26.5, y + Main, 100.5, y + Main, hot);
        Pipe(false, Link, top + Main, Link, low + Main, hot);

        for (int i = 0; i < Site.Yards; i++) if (site.YardAt(i) is { } yard) Lines(i, yard, flows[i]); else Port(i, false, true);

        var all = Enumerable.Range(0, Site.Yards).Where(i => site.YardAt(i) != null).SelectMany(i => Enumerable.Range(0, site.YardAt(i)!.Places).Where(k => site.YardAt(i)![k] != null).Select(k => (yard: i, slot: k, m: site.YardAt(i)![k]!.Value)))
            .OrderBy(t => Site.Corner(t.yard).Y + t.m.Y + t.m.Size).ToList();
        var shade = new Color(1, 1, 1, 0.8f);
        Pictures.Named("umspannwerk_E_schatten").Draw(_on, At(2, 15), shade); Pictures.Named("umspannwerk_W_schatten").Draw(_on, At(120, 15), shade);
        foreach (var t in all) Shadow(t.m, Site.Corner(t.yard));
        Pictures.Named("umspannwerk_E").Draw(_on, At(2, 15)); Pictures.Named("umspannwerk_W").Draw(_on, At(120, 15));
        foreach (var (y, k, m) in all)
        {
            var c = Site.Corner(y); int flow = Inner.Flow(Estate, y, k); var path = PartPath.Whole.Child(y).Child(k);
            Body(_on, m.Kind, At(c.X + m.X, c.Y + m.Y), flow, Inner.Fill(Estate), Estate.Runs(path), _beat, _bright, site.YardAt(y)!.Joined(k) ? Colors.White : new Color(0.72f, 0.73f, 0.76f)); // ohne Verbindung stumpf
            Lamp(m, c, Estate.IsOff(path), Estate.Runs(path) && site.YardAt(y)!.Joined(k), flow != 0);
        }
        if (Ghost is { } g) DrawGhost(g);
    }

    /// <summary>Rohre eines Hofs: gerade Stücke, Stutzen zu den Maschinen, der Anschluss am Rand. Und von jeder elektrischen Maschine ein Kabel hinauf zur Schiene.</summary>
    void Lines(int slot, Yard yard, (int Charge, int Discharge) flow)
    {
        var (cx, cy) = Site.Corner(slot); int net = Math.Min(Estate.Taken, Estate.Ability.Charge) - Math.Min(Estate.Load, Estate.Ability.Discharge);
        bool tanks = yard.Count(Machine.Tank, true) > 0 && Estate.Runs(PartPath.Whole.Child(slot));
        bool on = flow.Charge + flow.Discharge > 0 || tanks && net != 0;
        // Zum Anschluss hin fließt, was die Erhitzer liefern und was die Tanks hergeben, sonst vom Anschluss weg
        bool toPort = flow.Charge > 0 && !(tanks && yard.Count(Machine.Heater, true) == 0) || flow.Charge + flow.Discharge == 0 && net < 0;

        for (int i = 0; i < yard.Places; i++) if (yard[i] is { Kind: Machine.Heater or Machine.Turbine } m) Pipe(true, cx + m.X + 1.5, cy + Bus, cx + m.X + 1.5, cy + m.Y + 1, Inner.Flow(Estate, slot, i) != 0, thin: true);
        for (int y = 0; y < Yard.Height; y++) for (int x = 0; x < Yard.Width; x++)
        {
            if (!yard.PipeAt(x, y)) continue;
            bool wet = yard.WetAt(x, y);
            if (!yard.PipeAt(x - 1, y))
            {
                int to = x; while (yard.PipeAt(to + 1, y)) to++;
                const int p = Yard.PortX;
                if (x < p && to > p) { Run(x, y, p, y, wet, toPort); Run(p, y, to, y, wet, !toPort); } else if (to > x) Run(x, y, to, y, wet, toPort == to <= p);
            }
            if (!yard.PipeAt(x, y - 1)) { int to = y; while (yard.PipeAt(x, to + 1)) to++; if (to > y) Run(x, y, x, to, wet, toPort); }
            if (!Yard.Around.Any(d => yard.PipeAt(x + d.X, y + d.Y))) Pipe(false, cx + x + 0.2, cy + y + 0.5, cx + x + 0.8, cy + y + 0.5, on && wet, !wet);
        }
        for (int i = 0; i < yard.Places; i++) if (yard[i] is { } m)
        {
            int s = m.Size; bool joined = yard.Joined(i);
            Stub(Enumerable.Range(0, s).Select(k => (m.X + k, m.Y + s)), 0, -1); Stub(Enumerable.Range(0, s).Select(k => (m.X + k, m.Y - 1)), 0, 1);
            Stub(Enumerable.Range(0, s).Select(k => (m.X + s, m.Y + k)), -1, 0); Stub(Enumerable.Range(0, s).Select(k => (m.X - 1, m.Y + k)), 1, 0);
            // Wand an Wand: ein Flansch in der Fuge
            for (int k = i + 1; k < yard.Places; k++) if (yard[k] is { } o)
            {
                int l = Math.Max(m.X, o.X), r = Math.Min(m.X + s, o.X + o.Size), u = Math.Max(m.Y, o.Y), d = Math.Min(m.Y + s, o.Y + o.Size);
                if (r == l && d > u) Pipe(false, cx + l - 0.7, cy + (u + d) / 2.0, cx + l + 0.7, cy + (u + d) / 2.0, on && joined, !joined); else if (d == u && r > l) Pipe(false, cx + (l + r) / 2.0, cy + u - 0.7, cx + (l + r) / 2.0, cy + u + 0.7, on && joined, !joined);
            }
            void Stub(IEnumerable<(int x, int y)> cells, int dx, int dy)
            {
                var near = cells.Where(c => yard.PipeAt(c.x, c.y)).OrderBy(c => Math.Abs(c.x + 0.5 - m.X - s / 2.0) + Math.Abs(c.y + 0.5 - m.Y - s / 2.0)).Take(1).ToList(); if (near.Count == 0) return;
                var (x, y) = near[0]; Pipe(false, cx + x + 0.5, cy + y + 0.5, cx + x + 0.5 + dx * 1.2, cy + y + 0.5 + dy * 1.2, on && joined, !joined);
            }
        }
        Port(slot, on, toPort);

        void Run(int x1, int y1, int x2, int y2, bool wet, bool ahead)
        {
            double a = cx + x1 + 0.5, b = cy + y1 + 0.5, c = cx + x2 + 0.5, d = cy + y2 + 0.5;
            if (ahead) Pipe(false, a, b, c, d, on && wet, !wet); else Pipe(false, c, d, a, b, on && wet, !wet);
        }
    }

    /// <summary>Der Anschluss: ein Flansch am unteren Rand, von dem das Rohr zum Sammelrohr geht. Daran sieht man, wohin die eigenen Rohre müssen.</summary>
    void Port(int slot, bool on, bool toMain)
    {
        var (cx, cy) = Site.Corner(slot); double x = cx + Yard.PortX + 0.5, y = cy + Yard.PortY + 0.5;
        if (toMain) Pipe(false, x, y, x, cy + Main, on); else Pipe(false, x, cy + Main, x, y, on);
        var at = At(x, y); var half = new Vector2(24, 17);
        _on.DrawRect(new Rect2(at - half - Vector2.One * 2, half * 2 + Vector2.One * 4), Dark); _on.DrawRect(new Rect2(at - half, half * 2), Steel); _on.DrawRect(new Rect2(at - half, new Vector2(half.X * 2, 4)), SteelLight);
        _on.DrawRect(new Rect2(at - new Vector2(13, 10), new Vector2(26, 20)), Dark); _on.DrawRect(new Rect2(at - new Vector2(11, 8), new Vector2(22, 16)), on ? HeatGlow * _bright : new Color("4a4542"));
        foreach (var k in new[] { new Vector2(-19, -12), new(19, -12), new(-19, 12), new(19, 12) }) _on.DrawRect(new Rect2(at + k - Vector2.One * 2, Vector2.One * 4), new Color("d5d2c4"));
    }

    // ---- Maschinen ----

    /// <summary>Eine Maschine, so wie sie gerade arbeitet. Auch für Vorschau und Knöpfe.</summary>
    public static void Body(CanvasItem on, Machine kind, Vector2 at, int flow, int fill, bool runs, int beat, Color bright, Color tint)
    {
        int turn = 1 + beat / 2 % 4, warm = flow <= 0 ? 0 : flow < 150 ? 1 : 2;
        switch (kind)
        {
            case Machine.Tank:
                Pictures.Named("sandspeicher").Draw(on, at, tint);
                int step = !runs || fill < 20 ? 0 : Math.Min(6, 1 + fill * 6 / 1000);
                if (step > 0) Pictures.Named($"sandspeicher_stand_{step}").Draw(on, at, bright * tint); // glühender Sand leuchtet auch nachts
                Pictures.Named($"sandspeicher_dampf_{(flow < 0 ? beat / 2 % 4 : 0)}").Draw(on, at, tint);
                break;
            case Machine.Heater: Pictures.Named($"erhitzer_{warm}").Draw(on, at, tint); break;
            case Machine.Boiler: Pictures.Named($"dampfkessel_{warm}").Draw(on, at, tint); break;
            case Machine.Pump: Pictures.Named($"pumpe_{(flow > 0 ? turn : 0)}").Draw(on, at, tint); break;
            case Machine.Turbine: Pictures.Named($"turbine_{(flow > 0 ? turn : 0)}").Draw(on, at, tint); break;
        }
    }

    /// <summary>Kleine Lampe am Sockel: grün läuft, blass bereit, rot abgeschaltet, dunkel ohne Verbindung zum Anschluss.</summary>
    void Lamp(Placed m, (int X, int Y) c, bool off, bool ready, bool busy)
    {
        var color = off ? new Color("ff5a36") : !ready ? new Color("4b4d4c") : busy ? new Color("8fd05f") : new Color("c9ccb8");
        var spot = At(c.X + m.X, c.Y + m.Y) + new Vector2(8, m.Size * WorldView.TileH - 14);
        _on.DrawRect(new Rect2(spot - Vector2.One * 2, new Vector2(12, 12)), Dark); _on.DrawRect(new Rect2(spot, new Vector2(8, 8)), off || busy ? color * _bright : color);
        if (off) _on.DrawRect(new Rect2(spot - Vector2.One * 6, new Vector2(20, 20)), new Color(1, 0.35f, 0.2f, 0.22f) * _bright);
    }

    void Shadow(Placed m, (int X, int Y) c)
    {
        var at = At(c.X + m.X, c.Y + m.Y);
        if (m.Kind == Machine.Tank) { Pictures.Named("sandspeicher_schatten").Draw(_on, at, new Color(1, 1, 1, 0.8f)); return; }
        var size = new Vector2(m.Size, m.Size) * Probe.Tile; _on.DrawRect(new Rect2(at + new Vector2(size.X * 0.5f, 18), new Vector2(size.X * 0.5f + 22, size.Y - 20)), new Color(0.06f, 0.07f, 0.10f, 0.30f));
    }

    void Slab(int i)
    {
        var (x, y) = Site.Corner(i); SlabAt(_on, At(x, y));
    }
    static void SlabAt(CanvasItem on, Vector2 at)
    {
        var size = new Vector2(Yard.Width, Yard.Height) * Probe.Tile;
        on.DrawRect(new Rect2(at + new Vector2(0, 6), size), new Color("57544a")); on.DrawRect(new Rect2(at, size), new Color("9b9684"));
        on.DrawRect(new Rect2(at, new Vector2(size.X, 4)), new Color("b5b09d")); on.DrawRect(new Rect2(at, new Vector2(4, size.Y)), new Color("aba693"));
        var gap = new Color(0.33f, 0.32f, 0.28f, 0.35f); // Fugen zwischen den Betonplatten
        for (int i = 4; i < Yard.Width; i += 4) on.DrawRect(new Rect2(at + new Vector2(i * WorldView.TileW, 4), new Vector2(2, size.Y - 4)), gap);
        for (int i = 4; i < Yard.Height; i += 4) on.DrawRect(new Rect2(at + new Vector2(4, i * WorldView.TileH), new Vector2(size.X - 4, 2)), gap);
    }

    /// <summary>
    /// Ein gerades Stück Rohr oder Schiene. Wohin es fließt, sieht man nur an den Ringen, über die ein Schimmer läuft. Ohne Verbindung zum Anschluss ist es stumpf.
    /// </summary>
    void Pipe(bool copper, double x1, double y1, double x2, double y2, bool flows, bool dead = false, bool thin = false)
    {
        Vector2 a = At(x1, y1).Snapped(Vector2.One * 2), b = At(x2, y2).Snapped(Vector2.One * 2);
        bool flat = Math.Abs(a.Y - b.Y) < 1; float length = flat ? Math.Abs(b.X - a.X) : Math.Abs(b.Y - a.Y); if (length < 2) return;
        var from = new Vector2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)); bool back = flat ? b.X < a.X : b.Y < a.Y;
        var (half, body, light, ring, glow) = copper ? (thin ? 3f : 5f, Copper, CopperLight, Isolator, CopperGlow) : (12f, dead ? Cold : Steel, dead ? Steel : SteelLight, dead ? new Color("5d534d") : HeatRing, HeatGlow);
        Rect2 Part(float along, float across, float l, float w) => flat ? new(from + new Vector2(along, across), new Vector2(l, w)) : new(from + new Vector2(across, along), new Vector2(w, l));
        var under = Part(0, -half, length, 2 * half); _on.DrawRect(new Rect2(under.Position + (thin ? new Vector2(3, 5) : new Vector2(6, 12)), under.Size), new Color(0.06f, 0.07f, 0.10f, 0.28f));
        _on.DrawRect(Part(-half, -half, length + 2 * half, 2 * half), Dark);
        _on.DrawRect(Part(-half + 2, -half + 2, length + 2 * half - 4, 2 * half - 4), body);
        if (!thin) _on.DrawRect(Part(-half + 2, -half + 4, length + 2 * half - 4, Math.Max(2, half * 0.4f)), light);
        float every = copper ? 48 : 56; int n = (int)(length / every); if (n == 0) return; float gap = length / n;
        for (int i = 0; i < n; i++)
        {
            float mid = Mathf.Round((i + 0.5f) * gap / 2) * 2; int order = back ? n - 1 - i : i;
            float wave = flows ? Math.Max(0, 1 - Math.Abs(Mathf.PosMod(order - _beat * 0.25f + 1.5f, 5) - 1.5f) / 1.5f) : 0;
            var c = flows ? ring.Lerp(glow, 0.25f + 0.75f * wave) : ring;
            float w = copper ? 6 : 8, over = copper ? 2 : 3;
            _on.DrawRect(Part(mid - w / 2 - 2, -half - over - 1, w + 4, 2 * half + 2 * over + 2), Dark);
            _on.DrawRect(Part(mid - w / 2, -half - over + 1, w, 2 * half + 2 * over - 2), wave > 0.2f && !copper ? c * new Color(1, 1, 1).Lerp(_bright, wave) : c);
        }
    }

    // ---- Vorschau ----

    void DrawGhost(Ghost g)
    {
        var d = g.Deed; var (cx, cy) = Site.Corner(d.Yard); bool good = g.Why == Hindrance.None; var tint = good ? new Color(1, 1, 1, 0.62f) : new Color(1, 0.45f, 0.38f, 0.55f);
        Rect2 Box(double x, double y, double w, double h) => new(At(cx + x, cy + y), new Vector2((float)w, (float)h) * Probe.Tile);
        var line = good ? new Color(0.97f, 0.95f, 0.88f, 0.9f) : new Color(1, 0.42f, 0.32f, 0.95f);
        switch (d.Type)
        {
            case Act.Build:
                int s = MachineSpec.Of(d.Kind).Size; Body(_on, d.Kind, At(cx + d.X, cy + d.Y), 0, 0, true, 0, Colors.White, tint); _on.DrawRect(Box(d.X, d.Y, s, s), line, false, 3);
                break;
            case Act.Pipe:
                var (bx, by) = d.On ? (d.ToX, d.Y) : (d.X, d.ToY);
                foreach (var (grow, color) in new[] { (5f, Dark), (3f, line), (0f, good ? SteelLight : Steel) }) foreach (var (x1, y1, x2, y2) in new[] { (d.X, d.Y, bx, by), (bx, by, d.ToX, d.ToY) })
                    _on.DrawRect(new Rect2(At(cx + Math.Min(x1, x2) + 0.5, cy + Math.Min(y1, y2) + 0.5), new Vector2(Math.Abs(x2 - x1), Math.Abs(y2 - y1)) * Probe.Tile).Grow(9 + grow), color);
                break;
            case Act.Clear:
                int l = Math.Min(d.X, d.ToX), t = Math.Min(d.Y, d.ToY); var box = Box(l, t, Math.Abs(d.ToX - d.X) + 1, Math.Abs(d.ToY - d.Y) + 1);
                _on.DrawRect(box, new Color(1, 0.4f, 0.3f, good ? 0.30f : 0.10f)); _on.DrawRect(box, new Color(1, 0.42f, 0.32f, good ? 0.95f : 0.45f), false, 3);
                break;
            case Act.CopyYard:
                if (Copy is { } yard) Plan(_on, yard, At(cx, cy), tint);
                _on.DrawRect(Box(0, 0, Yard.Width, Yard.Height), line, false, 6);
                break;
        }
    }
    /// <summary>Der Hof, den die Vorschau gerade zeigt.</summary>
    public Yard? Copy;

    /// <summary>Ein Hof als kleines Bild, ohne Ablauf: für die Vorschau und für die Knöpfe unten.</summary>
    public static void Plan(CanvasItem on, Yard yard, Vector2 at, Color tint)
    {
        Rect2 Cell(float x, float y, float w, float h) => new(at + new Vector2(x, y) * Probe.Tile, new Vector2(w, h) * Probe.Tile);
        for (int y = 0; y < Yard.Height; y++) for (int x = 0; x < Yard.Width; x++) if (yard.PipeAt(x, y)) on.DrawRect(Cell(x, y + 0.2f, 1, 0.6f), Steel * tint);
        foreach (var m in Enumerable.Range(0, yard.Places).Select(i => yard[i]).OfType<Placed>().OrderBy(m => m.Y + m.Size)) Body(on, m.Kind, at + new Vector2(m.X, m.Y) * Probe.Tile, 0, 0, true, 0, Colors.White, tint);
    }
    public static void Plan(CanvasItem on, Site site, Vector2 at)
    {
        for (int i = 0; i < Site.Yards; i++) { var (x, y) = Site.Corner(i); SlabAt(on, at + new Vector2(x, y) * Probe.Tile); if (site.YardAt(i) is { } yard) Plan(on, yard, at + new Vector2(x, y) * Probe.Tile, Colors.White); }
    }
    public static void Ground(CanvasItem on, Vector2 at) => SlabAt(on, at);
}
