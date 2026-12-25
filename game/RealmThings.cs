using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Was auf einer Karte über der Region steht: Orte, Werke, Gruben, Leitungen und Rauch. Auf Land und Kontinent zählt alles in Bildpunkten der Karte
/// und der Knoten wird mit ihr verschoben, auf der Kugel steht jedes Ding aufrecht an seiner Stelle auf dem Schirm.
/// </summary>
public partial class RealmThings : Node2D
{
    static readonly Color Dead = new("565c5f"), Idle = new("a07a60"), Flowing = new("d08a58"), Full = new("dc6a48"), Bright = new("e3ded1");
    static readonly Color Shade = new(0.08f, 0.09f, 0.10f, 0.42f), Steam = new("d9dcdb"), Smoke = new("5a5654"), PipeBody = new("83796b"), PipeEdge = new("4a443d");
    const float W = RealmArt.CellW, H = RealmArt.CellH;
    const ulong Every = 100; // Millisekunden zwischen zwei Bildern der Bewegung

    readonly RealmView _view;
    readonly Layer _layer;
    readonly Shine _shine;
    readonly bool _globe;
    Board? _board;
    ulong _drawnAt;
    float _zoom = 1; // Bildschirmpunkte je Bildpunkt

    /// <summary>Hell umrandet, weil gerade gemeint oder angeklickt: ein Werk (Feld) oder eine Leitung.</summary>
    public int MarkedCell = -1;
    public Line? MarkedLine;
    /// <summary>Das Werk, das man gerade in der Hand hat. fits = false zeigt es grau.</summary>
    public (StationKind kind, int cell, bool fits)? Ghost;
    /// <summary>Leitung, die gleich entstehen würde, als Strich mit Lücken.</summary>
    public (LineKind kind, int a, int b, bool fits)? GhostLine;

    public RealmThings(RealmView view, Layer layer)
    {
        (_view, _layer, _globe) = (view, layer, layer == Layer.Planet);
        Material = Atlas.PixelMaterial();
        TextureFilter = TextureFilterEnum.Linear;
        AddChild(_shine = new Shine { Things = this });
    }

    BoardMap Map => _view.Camera.Map(_layer);

    /// <summary>Nach jeder Kamerabewegung.</summary>
    public void Refresh(Board? board, float zoom, bool moved)
    {
        (_board, _zoom) = (board, zoom);
        ulong now = Time.GetTicksMsec();
        if (now - _drawnAt < Every && !(moved && _globe) && Ghost == null && GhostLine == null) return;
        _drawnAt = now;
        QueueRedraw(); _shine.QueueRedraw();
    }

    // ---- Wo etwas hinkommt ----

    /// <summary>Feldpunkt in Zeichenkoordinaten, dazu wie groß und wie schmal dort alles ist. false = auf der Rückseite der Kugel.</summary>
    bool Place(double cx, double cy, out Vector2 at, out Vector2 size)
    {
        if (!_globe) { (at, size) = (new Vector2((float)cx * W, (float)cy * H), Vector2.One); return true; }
        (at, float front) = _view.Camera.ScreenOf(Layer.Planet, cx, cy);
        float cos = (float)PlanetShape.SinCos(Math.Clamp(Map.LatOf(cy - 0.5), -89, 89)).Cos;
        // Zu den Polen rücken die Felder zusammen, am Rand der Kugel sieht man alles schräg
        float s = _zoom * Mathf.Lerp(0.62f, 1, Mathf.Sqrt(cos));
        size = new Vector2(s * Math.Clamp(front / 0.45f, 0, 1), s * Math.Clamp(front / 0.25f, 0, 1));
        return front > 0.12f;
    }

    (Color color, float glow) Light(double cx, double cy)
    {
        float t = _view.MiddayOf(_layer);
        if (!_globe) return RealmSky.At(t + (float)((cx / Map.Width - 0.5) * Map.Spec.ZoneTicks / World.DayTicks));
        return RealmSky.OnGlobe(t + (float)(cx / Map.Width - 0.5), (float)Map.LatOf(cy - 0.5), _view.Season, _view.Camera.Round, (float)_view.Camera.Map(Layer.Continent).Lat);
    }

    const float GlobeHome = 0.78f; // auf der Kugel ist die eigene Fabrik etwas kleiner, damit sie auf ihre Insel passt
    readonly Dictionary<int, Vector2> _ashore = new();

    /// <summary>Mitte eines Orts in Feldern. Auf der Kugel rückt die eigene Fabrik von der Küste weg: Sie ist drei Felder breit, trocken ist aber nur ihr mittleres sicher.</summary>
    Vector2 SpotOf(int cell, bool own)
    {
        var at = new Vector2(Map.X(cell) + 0.5f, Map.Y(cell) + 0.5f);
        if (!_globe || !own) return at;
        if (!_ashore.TryGetValue(cell, out var by))
        {
            int land = 0;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (Map.Cell(Map.X(cell) + x, Map.Y(cell) + y) is >= 0 and var c && !Map.IsWater(c)) { by += new Vector2(x, y); land++; }
            _ashore[cell] = by = land == 0 ? Vector2.Zero : (by / land * 1.2f).LimitLength(0.5f);
        }
        return at + by;
    }
    static bool IsOwn(Place? p) => p != null && (p.IsHome || p.Own);

    // ---- Zeichnen ----

    readonly record struct Item(float Foot, Action Draw);
    readonly List<Item> _items = new();

    void Pic(in Sprite s, Vector2 at, Vector2 size, Vector2 anchor, Color tint, bool mirror = false)
    {
        var offset = s.Offset - anchor;
        if (mirror) offset.X = -offset.X - s.Source.Size.X;
        var r = new Rect2(at + offset * size, s.Source.Size * size);
        if (mirror) DrawTextureRectRegion(RealmArt.Texture, new Rect2(r.Position, new Vector2(-r.Size.X, r.Size.Y)), s.Source, tint);
        else DrawTextureRectRegion(RealmArt.Texture, r, s.Source, tint);
    }

    static readonly Vector2 OneCell = new(W / 2, H / 2), Block = new(W * 1.5f, H * 1.5f);

    public override void _Draw()
    {
        if (_board is not { } b) return;
        _items.Clear();
        double time = Time.GetTicksMsec() / 1000.0;
        (_passed, _lastDraw) = (Math.Min(time - _lastDraw, 0.5), time);
        foreach (var l in b.Lines) if (l.Kind == LineKind.Pipe) Pipe(l);
        foreach (var f in Map.Fields) if (f.Kind == Deposit.Coal && f.Left < f.Max) Pit(b, f);
        foreach (var p in b.Places) Town(p, time);
        foreach (var s in b.Stations) Works(b, s, time);
        foreach (var l in b.Lines) if (l.Kind == LineKind.Power) Wire(b, l);
        if (Ghost is { } g) Held(g.kind, g.cell, g.fits);
        if (GhostLine is { } gl) Dashed(gl.kind, gl.a, gl.b, gl.fits);
        if (_globe) Sky(b, time);
        foreach (var i in _items.OrderBy(i => i.Foot)) i.Draw();
    }

    float FootOf(Vector2 at, float below) => at.Y + below;

    /// <summary>Die Grube, in der gerade gebaggert wird. Was schon leer ist, läuft voll und wird im Boden als See gemalt (realm_karte.gdshader).</summary>
    void Pit(Board b, Field f)
    {
        if (f.Dug >= f.Cells.Length) return;
        int c = f.Cells[f.Dug];
        double part = f.Cells.Length - f.Dug - f.Left * (double)f.Cells.Length / f.Max; // so weit ist dieses Feld ausgebaggert
        if (part < 0.12 || b.StationAt(c) != null || !Place(Map.X(c) + 0.5, Map.Y(c) + 0.5, out var at, out var size)) return;
        var look = RealmArt.Pit[part < 0.6 ? 0 : 1];
        if (look.Shadow is { } s) Pic(s, at, size, OneCell, Colors.White);
        Pic(look.Body[0], at, size, OneCell, Light(Map.X(c) + 0.5, Map.Y(c) + 0.5).color);
    }

    void Town(Place p, double time)
    {
        bool own = IsOwn(p);
        var spot = SpotOf(p.Cell, own);
        double cx = spot.X, cy = spot.Y;
        if (!Place(cx, cy, out var at, out var size)) return;
        if (own && _globe) size *= GlobeHome;
        var (color, glow) = Light(cx, cy);
        var look = own ? RealmArt.Home : RealmArt.Place(p.Site.Climate, p.Level);
        float share = own ? 1 : p.DemandMw == 0 ? 0 : Math.Min(1, (float)p.SuppliedMw / p.DemandMw);
        if (look.Shadow is { } s) Pic(s, at, size, Block, Colors.White);
        var tint = share > 0 ? color : color * new Color(0.88f, 0.88f, 0.90f);
        _items.Add(new Item(FootOf(at, H * size.Y), () =>
        {
            Pic(look.Body[0], at, size, Block, tint);
            if (look.Light is { } l && glow > 0.02f && share > 0) Pic(l, at, size, Block, new Color(1, 1, 1, glow * Mathf.Sqrt(share)));
            Puffs(look, at, size, Block, color, cx, cy, time, 1);
        }));
        if (p.Copy == 0 || !Place(cx - 1, cy + 1, out var beside, out var small)) return;
        var copy = RealmArt.Station(StationKind.Copy, p.Copy);
        if (copy.Shadow is { } cs) Pic(cs, beside, small, OneCell, Colors.White);
        _items.Add(new Item(FootOf(beside, H * small.Y / 2 + 1), () =>
        {
            Pic(copy.Body[0], beside, small, OneCell, color);
            if (p.CopyLoad > 0) { if (copy.Light is { } l && glow > 0.02f) Pic(l, beside, small, OneCell, new Color(1, 1, 1, glow)); Puffs(copy, beside, small, OneCell, color, cx, cy, time, 1); }
        }));
    }

    /// <summary>Staudämme passen zum Fluss: von oben nach unten, von links nach rechts oder gespiegelt.</summary>
    (RealmArt.Look look, bool mirror) DamOf(int cell, int level)
    {
        int to = Map.RiverTo[cell], from = Map.Around(cell).Where(c => Map.RiverTo[c] == cell).OrderByDescending(c => Map.River[c]).FirstOrDefault(-1);
        int ax = Map.X(from >= 0 ? from : cell), ay = Map.Y(from >= 0 ? from : cell), bx = Map.X(to >= 0 ? to : cell), by = Map.Y(to >= 0 ? to : cell);
        int dx = bx - ax, dy = by - ay;
        return dy > 0 && dy >= Math.Abs(dx) || dx == 0 ? (RealmArt.Station(StationKind.Hydro, level), false) : (RealmArt.SideDam(level), dx < 0);
    }

    readonly Dictionary<int, double> _turned = new(); // so viele Bilder hat sich jedes Werk schon weitergedreht, nach Feld
    double _passed, _lastDraw;                        // Sekunden seit dem letzten Zeichnen
    static readonly HashSet<StationKind> Turning = [StationKind.Wind, StationKind.Kite];

    void Works(Board b, Station s, double time)
    {
        int c = s.Cell;
        double cx = Map.X(c) + 0.5, cy = Map.Y(c) + 0.5;
        if (!Place(cx, cy, out var at, out var size)) return;
        var (color, glow) = Light(cx, cy);
        var (look, mirror) = s.Kind == StationKind.Hydro ? DamOf(c, s.Level) : (RealmArt.Station(s.Kind, s.Level), false);
        bool busy = s.Load != 0 || s.Kind is StationKind.Hub or StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort || s.Heat >= 0;
        int frame = 0;
        if (look.Body.Length > 1)
        {
            float wind = Turning.Contains(s.Kind) ? Math.Clamp(s.Can / Math.Max(1f, b.PeakMw(s)), 0, 1) : 0.5f;
            // Aufsummiert, sonst spränge das Rad bei jeder Änderung des Winds in eine andere Stellung
            double turned = _turned.GetValueOrDefault(c) + _passed * (wind < 0.02f ? 0 : 2 + 7 * wind);
            _turned[c] = turned;
            frame = (int)(turned + c * 1.7) % look.Body.Length;
        }
        if (look.Shadow is { } sh) Pic(sh, at, size, OneCell, Colors.White, mirror);
        _items.Add(new Item(FootOf(at, H / 2 * size.Y), () =>
        {
            if (MarkedCell == c) foreach (var o in Edges) Pic(look.Body[frame], at + o * size, size, OneCell, new Color(3, 3, 3), mirror);
            Pic(look.Body[frame], at, size, OneCell, color, mirror);
            if (look.Light is { } l && glow > 0.02f && busy) Pic(l, at, size, OneCell, new Color(1, 1, 1, glow), mirror);
            if (s.Kind == StationKind.SpacePort && b.LaunchDone > 0) Rocket(b, at, size, color);
            if (busy && s.Load != 0) Puffs(look, at, size, OneCell, color, cx, cy, time, 0.6f + 0.4f * Math.Min(1, s.Load / Math.Max(1f, b.PeakMw(s))));
        }));
    }

    static readonly Vector2[] Edges = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];

    /// <summary>Steht auf der Startplatte, bis es losgeht. In den letzten Sekunden hebt sie ab.</summary>
    void Rocket(Board b, Vector2 at, Vector2 size, Color color)
    {
        float left = (b.LaunchDone - _view.Clock.tick) / (float)World.TicksPerSecond;
        if (left > 6) { Pic(RealmArt.RocketWaiting, at, size, OneCell, color); return; }
        float up = 6 - Math.Max(0, left);
        Pic(RealmArt.Rocket[(int)(up * 10) % RealmArt.Rocket.Length], at - new Vector2(0, up * up * 9 * size.Y), size, OneCell, new Color(1, 1, 1, Math.Clamp(left / 1.5f, 0, 1)));
    }

    /// <summary>Kleine Wölkchen aus ganzen Pixeln, die mit dem Wind davonziehen und dabei dünner werden.</summary>
    void Puffs(RealmArt.Look look, Vector2 at, Vector2 size, Vector2 anchor, Color light, double cx, double cy, double time, float strength)
    {
        if (_zoom < 0.55f || look.Smoke.Length == 0) return;
        float wind = 0.35f + _view.WeatherOf(_layer).Wind((int)cx, (int)cy, _view.Clock.tick) / 1000f;
        int n = 0;
        foreach (var (from, steam) in look.Smoke)
        {
            var color = (steam ? Steam : Smoke) * light;
            const int count = 11;
            for (int i = 0; i < count; i++)
            {
                double age = (time * 0.22 + (double)i / count + n * 0.37 + cx * 0.13) % 1;
                float a = (float)age, side = MathF.Floor(0.9f + a * 3.6f); // halbe Breite in Bildpunkten
                var p = from + new Vector2(a * a * 16 * wind + a * 4 + MathF.Sin(a * 9 + i * 2.1f) * 0.8f, -a * (steam ? 12 : 20)) - anchor;
                p = new Vector2(MathF.Round(p.X), MathF.Round(p.Y));
                var c = new Color(color, (steam ? 0.62f : 0.80f) * strength * MathF.Pow(1 - a, 0.8f) * Math.Min(1, a * 14));
                // Rundlich: ein breiter und ein hoher Balken übereinander
                void Bar(float w, float h) => DrawRect(new Rect2(at + (p - new Vector2(w, h)) * size, new Vector2(w * 2 + 1, h * 2 + 1) * size), c);
                Bar(side, Math.Max(0, side - 1));
                if (side > 0) Bar(side - 1, side);
            }
            n++;
        }
    }

    // ---- Leitungen ----

    static Color LoadColor(Board b, Line l)
    {
        if (l.OutUntil > b.Now || l.Flow == 0) return Dead;
        float share = Math.Abs(l.Flow) / Math.Max(1f, l.Limit);
        return share > 0.97f ? Full : share < 0.25f ? Idle.Lerp(Flowing, share * 4) : Flowing;
    }

    /// <summary>Halbe Breite eines Orts in Feldern: Dort enden die Masten, drinnen übernimmt das Ortsnetz.</summary>
    static float Reach(Board b, int cell) => b.PlaceAt(cell) is not { } p ? 0.30f : p.IsHome || p.Own ? 1.35f : 0.62f + 0.14f * ((p.Level + 1) / 2);

    (Vector2 a, Vector2 b) Ends(int a, int b)
    {
        Vector2 from = SpotOf(a, _globe && IsOwn(_board?.PlaceAt(a))), to = SpotOf(b, _globe && IsOwn(_board?.PlaceAt(b)));
        if (Map.Spec.Wraps && Math.Abs(to.X - from.X) > Map.Width / 2f) to.X -= Math.Sign(to.X - from.X) * Map.Width;
        return (from, to);
    }

    void Wire(Board b, Line l)
    {
        var (from, to) = Ends(l.A, l.B);
        var color = LoadColor(b, l);
        bool marked = MarkedLine == l;
        if (_globe) { Arc(from, to, marked ? Bright : color, l.Level, 0); return; }
        float length = (to - from).Length(), t0 = Math.Min(0.45f, Reach(b, l.A) / length), t1 = 1 - Math.Min(0.45f, Reach(b, l.B) / length);
        int spans = Math.Max(1, Mathf.RoundToInt((t1 - t0) * length / 0.95f));
        Vector2 At(int i) { var p = from.Lerp(to, Mathf.Lerp(t0, t1, (float)i / spans)); return new Vector2(MathF.Round(p.X * W), MathF.Round(p.Y * H)); }
        bool Wet(int i) { var p = from.Lerp(to, Mathf.Lerp(t0, t1, (float)i / spans)); return Map.Cell((int)p.X, (int)p.Y) is >= 0 and var c && Map.IsWater(c); }
        bool station = b.PlaceAt(l.A) == null, stationEnd = b.PlaceAt(l.B) == null;
        if (spans == 1 && station && stationEnd)
        {
            // Nachbarn sind im Boden verbunden, ein freies Seil ohne Masten sähe aus wie eine Markierung
            Vector2 p = from * new Vector2(W, H), q = to * new Vector2(W, H);
            var ground = PipeEdge.Lerp(color, 0.18f) * Light(from.X, from.Y).color;
            if (marked) _items.Add(new Item(1e10f, () => DrawLine(p, q, Bright, Math.Max(1.5f, 2 / _zoom)))); else DrawLine(p, q, ground, 2.5f);
            return;
        }
        for (int i = 0; i <= spans; i++)
        {
            bool bare = i == 0 && station || i == spans && stationEnd; // am Werk geht es ohne Mast hinein
            if (bare || Wet(i)) continue;
            var foot = At(i);
            var (light, _) = Light(foot.X / W, foot.Y / H);
            Pic(RealmArt.Mast.Shadow!.Value, foot, Vector2.One, MastFoot, Colors.White);
            _items.Add(new Item(foot.Y, () => Pic(RealmArt.Mast.Body[0], foot, Vector2.One, MastFoot, marked ? new Color(1.7f, 1.7f, 1.7f) * light : light)));
        }
        for (int i = 0; i < spans; i++)
        {
            Vector2 p = At(i), q = At(i + 1);
            bool sunk = Wet(i) || Wet(i + 1);
            var (light, _) = Light(p.X / W, p.Y / H);
            // Nachts muss man die Farbe der Leitung noch erkennen
            var c = marked ? Bright : color * light.Lerp(Colors.White, 0.55f);
            if (sunk) { Sunk(p, q, c, l.Level); continue; }
            bool lowA = i == 0 && station, lowB = i + 1 == spans && stationEnd;
            _items.Add(new Item(Math.Max(p.Y, q.Y) + 0.1f, () => Span(p, q, lowA ? 6 : 13, lowB ? 6 : 13, c, l.Level, lowA || lowB)));
        }
    }

    static readonly Vector2 MastFoot = new(16, 15);

    /// <summary>Zwei Seile von Mast zu Mast, die etwas durchhängen. Stärkere Leitungen haben dickere Seile und ein drittes.</summary>
    void Span(Vector2 p, Vector2 q, float highA, float highB, Color c, int level, bool narrow)
    {
        float width = Math.Max(level == 1 ? 1.0f : 1.5f, (level == 1 ? 1.5f : 2.0f) / _zoom), sag = Math.Min(3, (q - p).Length() * 0.08f);
        var points = new Vector2[5];
        for (int k = 0; k < (level == 3 ? 3 : 2); k++)
        {
            float side = k == 2 ? 0 : (k == 0 ? -5 : 5), lift = k == 2 ? 2.5f : 0;
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f, wide = narrow ? Mathf.Lerp(highA < 10 ? 0.4f : 1, highB < 10 ? 0.4f : 1, t) : 1;
                points[i] = p.Lerp(q, t) + new Vector2(side * wide, -Mathf.Lerp(highA, highB, t) - lift + sag * 4 * t * (1 - t));
            }
            DrawPolyline(points, c, width);
        }
    }

    /// <summary>Seekabel: ein dunkler Strich unter Wasser, den man nur in Stücken sieht.</summary>
    void Sunk(Vector2 p, Vector2 q, Color c, int level)
    {
        float length = (q - p).Length(), width = Math.Max(1 + level * 0.4f, 1.6f / _zoom);
        DrawLine(p + Vector2.Down, q + Vector2.Down, new Color(0.10f, 0.14f, 0.17f, 0.35f), width * 1.8f);
        for (float at = 0; at < length; at += 6) DrawLine(p.MoveToward(q, at), p.MoveToward(q, Math.Min(length, at + 4)), new Color(c, 0.72f), width);
    }

    void Pipe(Line l)
    {
        var (from, to) = Ends(l.A, l.B);
        if (_globe) { Arc(from, to, PipeBody, 1, 0); return; }
        Vector2 p = from * new Vector2(W, H), q = to * new Vector2(W, H);
        var (light, _) = Light(from.X, from.Y);
        float width = Math.Max(3, 2.4f / _zoom);
        DrawLine(p + new Vector2(1.5f, 1.5f), q + new Vector2(1.5f, 1.5f), Shade, width);
        DrawLine(p, q, (MarkedLine == l ? Bright : PipeEdge) * light, width);
        DrawLine(p, q, PipeBody * light, width * 0.55f);
        float length = (q - p).Length();
        for (float at = 10; at < length; at += 10) DrawCircle(p.MoveToward(q, at), width * 0.62f, PipeEdge * light); // Schellen
    }

    /// <summary>Auf der Kugel liegt eine Leitung als Bogen knapp über dem Boden.</summary>
    void Arc(Vector2 from, Vector2 to, Color color, int level, float gap)
    {
        int n = Math.Max(4, (int)((to - from).Length() * 3));
        var line = new List<Vector2>();
        void End()
        {
            if (line.Count > 1)
            {
                var a = line.ToArray();
                if (gap == 0) DrawPolyline(a.Select(p => p + new Vector2(1, 2)).ToArray(), Shade, 2.2f + level * 0.6f, true);
                DrawPolyline(a, color, 1.2f + level * 0.6f, true);
            }
            line.Clear();
        }
        var middle = _view.Camera.Middle;
        for (int i = 0; i <= n; i++)
        {
            var p = from.Lerp(to, (float)i / n);
            var (at, front) = _view.Camera.ScreenOf(Layer.Planet, p.X, p.Y);
            if (front <= 0.03f || gap > 0 && i % 3 == 2) { End(); continue; }
            line.Add(middle + (at - middle) * (1 + 0.012f * _view.Camera.Round));
        }
        End();
    }

    // ---- In der Hand ----

    void Held(StationKind kind, int c, bool fits)
    {
        if (!Place(Map.X(c) + 0.5, Map.Y(c) + 0.5, out var at, out var size)) return;
        var (look, mirror) = kind == StationKind.Hydro && Map.River[c] > 0 ? DamOf(c, 1) : (RealmArt.Station(kind, 1), false);
        _items.Add(new Item(float.MaxValue, () =>
        {
            if (look.Shadow is { } s) Pic(s, at, size, OneCell, new Color(1, 1, 1, 0.8f), mirror);
            Pic(look.Body[0], at, size, OneCell, fits ? Colors.White : new Color(0.62f, 0.64f, 0.66f, 0.72f), mirror);
        }));
    }

    void Dashed(LineKind kind, int a, int b, bool fits)
    {
        var (from, to) = Ends(a, b);
        var color = !fits ? new Color(0.62f, 0.64f, 0.66f) : kind == LineKind.Pipe ? new Color("c2b7a5") : Flowing;
        if (_globe) { _items.Add(new Item(float.MaxValue, () => Arc(from, to, color, 2, 1))); return; }
        Vector2 p = from * new Vector2(W, H), q = to * new Vector2(W, H);
        _items.Add(new Item(1e30f, () => DrawDashedLine(p, q, color, Math.Max(2, 2.5f / _zoom), 7)));
    }

    /// <summary>Leitung unter einem Punkt des Schirms, die nächste zuerst.</summary>
    public Line? LineAt(Vector2 screen, float within = 9)
    {
        if (_board is not { } b) return null;
        Line? best = null;
        foreach (var l in b.Lines)
        {
            var (from, to) = Ends(l.A, l.B);
            int n = Math.Max(4, (int)((to - from).Length() * 3));
            Vector2? last = null;
            for (int i = 0; i <= n; i++)
            {
                var p = from.Lerp(to, (float)i / n);
                var (at, front) = _view.Camera.ScreenOf(_layer, p.X, p.Y);
                if (front <= 0.05f) { last = null; continue; }
                if (l.Kind == LineKind.Power && !_globe) at.Y -= 11 * _zoom; // die Seile hängen über dem Boden
                if (last is { } o)
                {
                    float d = Geometry2D.GetClosestPointToSegment(screen, o, at).DistanceTo(screen);
                    if (d < within) (best, within) = (l, d);
                }
                last = at;
            }
        }
        return best;
    }

    // ---- Um die Kugel ----

    /// <summary>Satelliten auf einer schrägen Bahn. Hinter der Kugel sieht man sie nicht.</summary>
    void Sky(Board b, double time)
    {
        var cam = _view.Camera;
        float radius = (float)(PlanetShape.Radius / cam.Km), round = cam.Round;
        if (round < 0.9f) return;
        for (int i = 0; i < Math.Min(b.Satellites, 24); i++)
        {
            double turn = time * 0.05 + i * Math.Tau / Math.Min(24, b.Satellites), tilt = 0.35 + i % 3 * 0.22;
            var p = new Vector3((float)Math.Cos(turn), (float)(Math.Sin(turn) * Math.Sin(tilt)), (float)(Math.Sin(turn) * Math.Cos(tilt))) * 1.16f;
            if (p.Z < 0 && new Vector2(p.X, p.Y).Length() < 1) continue;
            var at = cam.Middle + new Vector2(p.X, p.Y) * radius;
            _items.Add(new Item(1e20f, () => Pic(RealmArt.Satellite, at, Vector2.One * Math.Max(1, _zoom * 0.7f), new Vector2(16, 3), p.Z < 0 ? new Color(0.6f, 0.62f, 0.68f) : Colors.White)));
        }
    }

    /// <summary>Weicher Lichtschein über versorgten Orten bei Nacht, damit man sie auch von weit oben sieht.</summary>
    partial class Shine : Node2D
    {
        public required RealmThings Things;
        static readonly GradientTexture2D Blob = new()
        {
            Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0)], Offsets = [0, 0.45f, 1] },
            Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(0.5f, 0.5f), FillTo = new(1, 0.5f), Width = 128, Height = 128,
        };
        public override void _Ready() => Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        public override void _Draw()
        {
            if (Things._board is not { } b) return;
            foreach (var p in b.Places)
            {
                bool own = IsOwn(p);
                float share = own ? 1 : p.DemandMw == 0 ? 0 : Math.Min(1, (float)p.SuppliedMw / p.DemandMw);
                var spot = Things.SpotOf(p.Cell, own);
                double cx = spot.X, cy = spot.Y;
                float glow = Things.Light(cx, cy).glow * share;
                if (glow < 0.02f || !Things.Place(cx, cy, out var at, out var size)) continue;
                var half = new Vector2(W, H) * size * (own ? 2.0f : 1.1f + 0.09f * p.Level);
                DrawTextureRect(Blob, new Rect2(at - half, half * 2), false, new Color(0.94f, 0.72f, 0.41f, 0.17f * glow));
            }
        }
    }
}
