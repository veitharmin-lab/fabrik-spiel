using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>Wie ein Zeichen der Landkarte in das echte Ding übergeht: Es schrumpft beim Näherkommen auf dessen Größe und löst sich dabei auf.</summary>
static class Melt
{
    public static float Smooth(double a, double b, double v) { double t = Math.Clamp((v - a) / (b - a), 0, 1); return (float)(t * t * (3 - 2 * t)); }
    static double Log(double v) => Math.Log2(Math.Max(1e-6, v));
    /// <summary>1 = nur das Zeichen, 0 = nur noch das Echte.</summary>
    public static float Sign(double scale) => 1 - Smooth(Log(0.75), Log(2.1), Log(scale));
    public static float Real(double scale) => Smooth(Log(0.55), Log(1.35), Log(scale));
    /// <summary>Größe des Zeichens, 1 = wie auf der Landkarte, am Ende so groß wie das Echte.</summary>
    public static float Size(double scale, float real) => Mathf.Lerp(1, real, Smooth(Log(0.22), Log(1.1), Log(scale)));
}

/// <summary>Ein Ort: auf der Landkarte sein Zeichen, näher heran ein Haufen echter Stadtviertel aus dem Spiel.</summary>
public partial class TownView : Node2D
{
    readonly Picture _sign, _signShadow, _signLight;
    readonly List<(Node2D node, CityTile tile, CityPart[] parts, City city)> _quarters = new();
    readonly Node2D _real = new() { Visible = false }, _near = new() { Visible = false };
    readonly Func<World?> _source; // echte Häuser gibt es erst, wenn die Musterregion fertig gerechnet ist, bis dahin bleibt das Zeichen
    World _world = null!;
    readonly int _seed;
    bool _built;
    public readonly PlaceSite Site;
    public readonly double X, Y;
    public const float Radius = 105;
    float _light;
    bool _lit = true;
    double _scale;

    public TownView(PlaceSite site, Func<World?> source, int seed)
    {
        (Site, _source, _seed) = (site, source, seed);
        (X, Y) = ((site.X + 0.5) * Probe.CellTiles, (site.Y + 0.5) * Probe.CellTiles);
        var look = RealmArt.Place(site.Climate, 7);
        string key = $"ort_{site.Climate}";
        (_sign, _signShadow, _signLight) = (Pictures.OfMap(look.Body[0], key), Pictures.OfMap(look.Shadow!.Value, key + "s"), Pictures.OfMap(look.Light!.Value, key + "l"));
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Material = Pictures.Material();
        AddChild(_real); AddChild(_near);
    }

    /// <summary>Viertel aussuchen und so dicht wie möglich um die Mitte legen. Dieselbe Nummer gibt immer dieselbe Stadt.</summary>
    void Build(World from, RegionCanvas.Shrinker shrink)
    {
        (_built, _world) = (true, from);
        var r = new Random(_seed);
        foreach (var c in _world.Cities) c.SetSteps(c.MaxSteps);
        var cities = Enumerable.Range(0, 3).SelectMany(_ => _world.Cities.OrderBy(_ => r.Next())).ToList();
        const int N = (int)Radius + 40; var taken = new bool[2 * N, 2 * N]; // Felder, auf denen schon etwas steht, mit einem Feld Abstand
        foreach (var c in cities)
        {
            var l = c.Layout; (int x, int y, float d) best = (0, 0, float.MaxValue);
            for (int k = 0; k < 260; k++)
            {
                double a = r.NextDouble() * Math.Tau, far = Math.Sqrt(r.NextDouble()) * Radius; int x = (int)(Math.Cos(a) * far) - l.Width / 2, y = (int)(Math.Sin(a) * far) - l.Height / 2;
                var mid = new Vector2(x + l.Width / 2f, y + l.Height / 2f); float d = mid.Length() + 0.3f * Math.Max(l.Width, l.Height);
                if (d < best.d && d < Radius * 1.1f && Fits(x, y)) best = (x, y, d);
            }
            if (best.d == float.MaxValue) continue;
            for (int y = 0; y < l.Height; y++) for (int x = 0; x < l.Width; x++) if (l.Occupies(l.X + x, l.Y + y)) for (int v = -1; v <= 1; v++) for (int u = -1; u <= 1; u++) taken[N + best.x + x + u, N + best.y + y + v] = true;
            var parts = CityPart.Of(_world, c).ToArray();
            var node = new Node2D { Position = new Vector2(best.x - l.X, best.y - l.Y) * Probe.Tile };
            var tile = new CityTile(_world, parts, shrink); node.AddChild(tile);
            tile.Refresh();
            _quarters.Add((node, tile, parts, c));

            bool Fits(int ox, int oy)
            {
                if (ox < -N + 2 || oy < -N + 2 || ox + l.Width > N - 2 || oy + l.Height > N - 2) return false;
                for (int y = 0; y < l.Height; y++) for (int x = 0; x < l.Width; x++) if (taken[N + ox + x, N + oy + y] && l.Occupies(l.X + x, l.Y + y)) return false;
                return true;
            }
        }
        foreach (var q in _quarters.OrderBy(q => q.node.Position.Y)) _real.AddChild(q.node);
        foreach (var (node, _, parts, city) in _quarters.OrderBy(q => q.node.Position.Y)) _near.AddChild(new Houses(_world, city, parts, () => _light, () => _lit) { Position = node.Position });
    }

    public void Show(LevelCamera cam, RegionCanvas.Shrinker shrink, float night, bool lit)
    {
        _scale = cam.Scale;
        Position = cam.ToScreen(X, Y); Scale = Vector2.One * (float)(cam.Scale / WorldView.TileW);
        float reach = Radius * 1.6f * (float)cam.Scale + 400;
        Visible = new Rect2(Vector2.Zero, cam.Screen).Grow(reach).HasPoint(Position);
        if (!Visible) return;
        float real = Melt.Real(cam.Scale);
        if (real > 0 && !_built && _source() is { } from) Build(from, shrink);
        float near = Melt.Smooth(7, 11, cam.Scale);
        _real.Visible = real > 0 && near < 1; _real.Modulate = new Color(1, 1, 1, real);
        _near.Visible = near > 0; _near.Modulate = new Color(1, 1, 1, near);
        if (_real.Visible) foreach (var q in _quarters) q.tile.Light(Colors.White, Colors.Transparent, Math.Max(0.2f, Scale.X));
        bool changed = _lit != lit || Math.Abs(_light - night) > 0.02f;
        (_light, _lit) = (night, lit);
        if (_near.Visible && changed) foreach (var h in _near.GetChildren()) ((Node2D)h).QueueRedraw();
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = _built ? Melt.Sign(_scale) : 1; if (a <= 0) return;
        float size = Melt.Size(_scale, 0.42f);
        var corner = -new Vector2(1.5f, 1.5f) * Probe.CellTiles * Probe.Tile; // Bild zählt ab der Ecke eines Blocks von 3 x 3 Kartenfeldern
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * size);
        _signShadow.Draw(this, corner, new Color(1, 1, 1, a * 0.8f)); _sign.Draw(this, corner, new Color(1, 1, 1, a));
        if (_light > 0.02f && _lit) _signLight.Draw(this, corner, new Color(1.5f, 1.5f, 1.5f, a * _light));
    }

    /// <summary>Ein Viertel von Nahem, Haus für Haus.</summary>
    sealed partial class Houses : Node2D
    {
        readonly World _w; readonly City _c; readonly CityPart[] _parts; readonly Func<float> _light; readonly Func<bool> _lit;
        public Houses(World w, City c, CityPart[] parts, Func<float> light, Func<bool> lit)
        {
            (_w, _c, _light, _lit) = (w, c, light, lit); _parts = parts.OrderBy(p => p.Front).ToArray();
            Material = Atlas.PixelMaterial(); TextureFilter = TextureFilterEnum.Linear;
        }
        public override void _Draw()
        {
            var l = _c.Layout;
            for (int y = l.Y; y < l.Y + l.Height; y++) for (int x = l.X; x < l.X + l.Width; x++)
                if (l.Occupies(x, y)) foreach (var s in CityGrounds.Pictures(_w, _c, x, y)) Atlas.Draw(this, s, new Vector2(x, y) * Probe.Tile, Colors.White);
            int Stage(CityPart p) => p.Lot < 0 ? 0 : _c.Floors(p.Lot);
            foreach (var p in _parts) if (p.Shadow[Stage(p)] is { } s) Atlas.Draw(this, s, p.Origin, Colors.White);
            foreach (var p in _parts)
            {
                int stage = Stage(p); Atlas.Draw(this, p.Body[stage], p.Origin, Colors.White);
                if (p.Light.Length == 0 || _light() < 0.03f || !_lit() || stage == 0 && p.Lot >= 0) continue;
                var glow = new Color(1.6f, 1.6f, 1.6f, _light());
                if (p.Lot < 0 || p.OneLight) Atlas.Draw(this, p.Light[p.Lot < 0 ? 0 : stage - 1], p.Origin, glow); else for (int i = 0; i < stage; i++) Atlas.Draw(this, p.Light[i], p.Origin, glow);
            }
        }
    }
}

/// <summary>Das Solarfeld, das beide Speicher füllt. Es hat in diesem Versuch kein Innenleben, nur ein Aussehen auf jeder Ebene.</summary>
public partial class SolarView : Node2D
{
    public readonly double X, Y;
    readonly Picture _sign, _shadow, _module;
    double _scale;
    const int Wide = 30, High = 18; // Module zu 3 x 3 Feldern
    public static readonly Vector2 Half = new(Wide * 1.5f + 4, High * 1.5f + 4);

    public SolarView(int cellX, int cellY)
    {
        (X, Y) = ((cellX + 0.5) * Probe.CellTiles, (cellY + 0.5) * Probe.CellTiles);
        var look = RealmArt.Station(StationKind.Solar, 3);
        (_sign, _shadow, _module) = (Pictures.OfMap(look.Body[0], "solar"), Pictures.OfMap(look.Shadow!.Value, "solars"), Pictures.Named("modul_0"));
        TextureFilter = TextureFilterEnum.LinearWithMipmaps; Material = Pictures.Material();
    }

    public void Show(LevelCamera cam)
    {
        _scale = cam.Scale; Position = cam.ToScreen(X, Y); Scale = Vector2.One * (float)(cam.Scale / WorldView.TileW);
        Visible = new Rect2(Vector2.Zero, cam.Screen).Grow(Half.X * (float)cam.Scale + 200).HasPoint(Position);
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        float real = Melt.Real(_scale), sign = Melt.Sign(_scale);
        if (real > 0)
        {
            var shade = new Color(0.10f, 0.11f, 0.14f, 0.45f * real); var tint = new Color(1, 1, 1, real);
            for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++)
            {
                var at = new Vector2(x * 3 - Wide * 1.5f, y * 3 - High * 1.5f) * Probe.Tile;
                DrawRect(new Rect2(at + new Vector2(14, 70), new Vector2(176, 84)), shade); _module.Draw(this, at, tint);
            }
        }
        if (sign <= 0) return;
        DrawSetTransform(Vector2.Zero, 0, Vector2.One * Melt.Size(_scale, 0.42f));
        var corner = -new Vector2(0.5f, 0.5f) * Probe.CellTiles * Probe.Tile;
        _shadow.Draw(this, corner, new Color(1, 1, 1, sign * 0.8f)); _sign.Draw(this, corner, new Color(1, 1, 1, sign));
    }
}

/// <summary>Hochspannungsleitung zwischen zwei Anlagen, von weit weg ein Strich mit Masten, nah die echten Masten mit Seilen.</summary>
public partial class WireView : Node2D
{
    readonly (double x, double y) _a, _b;
    readonly Picture _mast, _shadow, _far, _farShadow;
    LevelCamera _cam = null!;
    public float Load;
    const double Step = 34;

    public WireView((double x, double y) a, (double x, double y) b)
    {
        (_a, _b) = (a, b);
        double angle = Math.Atan2((b.y - a.y) / LevelCamera.Slant, b.x - a.x);
        int turn = ((int)Math.Round(angle / (Math.PI / 8)) % 8 + 8) % 8;
        (_mast, _shadow) = (Pictures.Named($"fernmast_{turn}"), Pictures.Named($"fernmast_{turn}_schatten"));
        (_far, _farShadow) = (Pictures.OfMap(RealmArt.Mast.Body[0], "mast"), Pictures.OfMap(RealmArt.Mast.Shadow!.Value, "masts"));
        TextureFilter = TextureFilterEnum.LinearWithMipmaps; Material = Pictures.Material();
    }

    public void Show(LevelCamera cam) { _cam = cam; QueueRedraw(); }

    public override void _Draw()
    {
        if (_cam == null) return;
        var cam = _cam; double dx = _b.x - _a.x, dy = _b.y - _a.y, length = Math.Sqrt(dx * dx + dy * dy);
        float unit = (float)(cam.Scale / WorldView.TileW), real = Melt.Smooth(1.2, 2.6, cam.Scale);
        var color = new Color("2d2a2c").Lerp(new Color("a65933"), 0.35f + 0.5f * Load);
        if (real < 1)
        {
            Vector2 p = cam.ToScreen(_a.x, _a.y), q = cam.ToScreen(_b.x, _b.y);
            var lift = new Vector2(0, -3);
            DrawLine(p + lift + new Vector2(1, 2), q + lift + new Vector2(1, 2), new Color(0.05f, 0.06f, 0.09f, 0.35f * (1 - real)), 2);
            DrawLine(p + lift, q + lift, new Color(color, 1 - real), (float)Math.Clamp(1.3 + cam.Scale * 0.8, 1.5, 2.6));
            double every = Probe.CellTiles * 1.1; int n = Math.Max(1, (int)Math.Round(length / every)); float size = Melt.Size(cam.Scale, 0.3f);
            for (int i = 1; i < n; i++)
            {
                DrawSetTransform(cam.ToScreen(_a.x + dx * i / n, _a.y + dy * i / n), 0, Vector2.One * unit * size);
                var at = new Vector2(-0.5f, -0.5f) * Probe.CellTiles * Probe.Tile; _farShadow.Draw(this, at, new Color(1, 1, 1, 0.7f * (1 - real))); _far.Draw(this, at, new Color(1, 1, 1, 1 - real));
            }
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
        if (real <= 0) return;
        int masts = Math.Max(1, (int)Math.Round(length / Step));
        // Nur den Teil zeichnen, den man sieht
        var (left, top) = cam.ToWorld(new Vector2(-200, -200)); var (right, bottom) = cam.ToWorld(cam.Screen + new Vector2(200, 400));
        bool Seen(double x, double y) => x > left - Step && x < right + Step && y > top - Step * 2 && y < bottom + Step * 2;
        var tint = new Color(1, 1, 1, real); var across = new Vector2((float)-dy, (float)(dx / LevelCamera.Slant)).Normalized();
        for (int i = 0; i <= masts; i++)
        {
            double x = _a.x + dx * i / masts, y = _a.y + dy * i / masts; if (!Seen(x, y)) continue;
            DrawSetTransform(cam.ToScreen(x, y), 0, Vector2.One * unit);
            _shadow.Draw(this, -Probe.Tile, new Color(1, 1, 1, 0.8f * real)); _mast.Draw(this, -Probe.Tile, tint);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        for (int i = 0; i < masts; i++)
        {
            double x = _a.x + dx * i / masts, y = _a.y + dy * i / masts, ex = _a.x + dx * (i + 1) / masts, ey = _a.y + dy * (i + 1) / masts; if (!Seen(x, y) && !Seen(ex, ey)) continue;
            foreach (float side in new[] { -1f, 0.15f, 1f })
            {
                var up = new Vector2(0, -118) * unit + across * side * 58 * unit; Vector2 p = cam.ToScreen(x, y) + up, q = cam.ToScreen(ex, ey) + up;
                var line = new Vector2[9]; for (int k = 0; k < 9; k++) { float t = k / 8f; line[k] = p.Lerp(q, t) + new Vector2(0, 4 * t * (1 - t) * 90 * unit); }
                DrawPolyline(line, new Color(color, real), Math.Max(1, 5 * unit));
            }
        }
    }
}
