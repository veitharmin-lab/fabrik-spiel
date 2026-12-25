using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;
using Lie = Fabrik.Sim.Ground;

namespace Fabrik;

/// <summary>
/// Malt die Karte von Land oder Kontinent als Pixelbild, auf dem Prozessor und ohne Szene, darf also im Hintergrund laufen.
/// Ein Feld ist 32 x 25 Bildpunkte groß wie in der Fabrik. Maßgeblich sind die Felder des Bretts: In der Mitte jedes Felds sieht man immer
/// genau das Gelände, mit dem das Spiel rechnet. Dazwischen kommt die feine Küste aus derselben Welt wie auf der Kugel.
/// </summary>
public sealed class RealmPaint
{
    public const int CellW = 32, CellH = 25;
    /// <summary>Höchster Berg in Bildpunkten. So viel Platz braucht das Bild vor der Karte, damit vorn nichts fehlt.</summary>
    const int Tallest = 40;

    /// <param name="Info">Rot: Abstand zur Grenze, Grün: Abstand zur Küste (über 0,5 ist Land), Blau: Nummer des Orts, Alpha: Wasser</param>
    public sealed record Picture(Image Ground, Image Info);

    readonly PlanetShape _shape;
    readonly BoardMap _map;
    readonly int _w, _h, _rows; // _rows mit dem Streifen vor der Karte
    readonly ulong _seed;
    readonly float[] _high, _up, _river, _deep;
    readonly byte[] _owner, _border;
    readonly Lie[] _lie; // Gelände je Feld, unter Wasser das der nächsten Küste
    readonly float[] _sandy;
    readonly bool[] _lake, _rich; // _rich: hier oder nebenan liegt ein Vorkommen
    readonly bool _cold;

    RealmPaint(PlanetShape shape, BoardMap map, int seed)
    {
        (_shape, _map, _seed) = (shape, map, (uint)seed * 0x9E3779B9UL + (ulong)map.Spec.Layer);
        (_w, _h) = (map.Width * CellW, map.Height * CellH);
        _rows = _h + Tallest;
        int n = _w * _rows;
        (_high, _up, _river, _deep) = (new float[n], new float[n], new float[n], new float[n]);
        (_owner, _border) = (new byte[n], new byte[n]);
        _lie = Dry(map);
        _lake = Lakes(map);
        var sand = Enumerable.Range(0, map.Count).Select(c => SandAround(map, _lie, c)).ToArray();
        // Tief im Gebirge zählt, was weiter außen liegt, sonst wäre nur sein Fuß rot
        _sandy = Enumerable.Range(0, map.Count).Select(c => _lie[c] == Lie.Mountain ? Math.Max(sand[c], map.Around(c).Average(o => sand[o])) : sand[c]).ToArray();
        _rich = Enumerable.Range(0, map.Count).Select(c => map.FieldAt[c] != 0 || map.Around(c).Any(o => map.FieldAt[o] != 0)).ToArray();
        _cold = Math.Abs(map.Lat) > 45;
    }

    public static Picture Paint(PlanetShape shape, BoardMap map, int seed, RegionCanvas.Shrinker shrink)
    {
        var p = new RealmPaint(shape, map, seed);
        p.Coast();
        p.Rivers();
        p.Raise();
        p.Owners();
        var (ground, info) = p.Render();
        p.Plant(ground, shrink);
        return new(ground.ToImage(), Image.CreateFromData(p._w, p._h, false, Image.Format.Rgba8, info));
    }

    static readonly ParallelOptions Cores = new() { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 1) };

    // ---- Felder ----

    /// <summary>Damit die Küste nicht zu Wiese verblasst, bekommen Wasserfelder das Gelände daneben.</summary>
    internal static Lie[] Dry(BoardMap map)
    {
        var lie = (Lie[])map.Ground.Clone();
        for (int round = 0; round < 3; round++)
        {
            var next = (Lie[])lie.Clone();
            for (int c = 0; c < lie.Length; c++)
            {
                if (lie[c] is not (Lie.Sea or Lie.Lake)) continue;
                var near = map.Around(c).Select(o => lie[o]).Where(g => g is not (Lie.Sea or Lie.Lake or Lie.Mountain)).GroupBy(g => g).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault();
                if (near != null) next[c] = near.Key;
            }
            lie = next;
        }
        // Weit draußen im Meer ist es gleich. Nur um die Pole der Kugel liegt Eis, denn genau dort kann die feine Küste noch Land haben
        for (int c = 0; c < lie.Length; c++) if (lie[c] is Lie.Sea or Lie.Lake) lie[c] = map.Spec.Layer == Layer.Planet && Math.Abs(map.LatOf(map.Y(c))) > 66 ? Lie.Ice : Lie.Plain;
        return lie;
    }

    static bool[] Lakes(BoardMap map)
    {
        var lake = new bool[map.Count];
        for (int c = 0; c < map.Count; c++) lake[c] = map.Ground[c] == Lie.Lake || !map.IsWater(c) && map.Around(c).Any(o => map.Ground[o] == Lie.Lake) && !map.Around(c).Any(o => map.Ground[o] == Lie.Sea);
        return lake;
    }

    int Near(int x, int y) => Math.Clamp(y, 0, _map.Height - 1) * _map.Width + Math.Clamp(x, 0, _map.Width - 1);

    // ---- Küste ----

    void Coast()
    {
        double fine = _map.Spec.KmPerCell / 9.0;
        // Wo die feine Form dem Brett widerspricht, wird sie dorthin gebogen: In der Mitte jedes Felds ist es trocken oder nass, wie das Spiel es sagt
        var bend = new float[_map.Count];
        const float least = 0.012f;
        Parallel.For(0, bend.Length, Cores, c =>
        {
            float h = HighAt(_map.X(c) + 0.5f, _map.Y(c) + 0.5f, fine), side = _map.IsWater(c) ? -1 : 1;
            bend[c] = h * side >= least ? 0 : side * least * 1.6f - h;
        });
        Parallel.For(0, _rows, Cores, py =>
        {
            float v = (py + 0.5f) / CellH;
            int cy = (int)v;
            for (int px = 0; px < _w; px++)
            {
                float u = (px + 0.5f) / CellW, h = HighAt(u, v, fine), pull = 0, all = 0;
                int cx = (int)u;
                float dx = u - cx - 0.5f, dy = v - cy - 0.5f;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float ex = dx - i, ey = dy - j, k = Smooth(1.1f, 0.15f, MathF.Sqrt(ex * ex + ey * ey));
                        pull += bend[Near(cx + i, cy + j)] * k; all += k;
                    }
                _high[py * _w + px] = h + pull / Math.Max(1, all);
            }
        });
        // Abstand zur Küste in Bildpunkten, im Wasser negativ
        Spread(_deep, i => _high[i] > 0, 40);
    }

    /// <summary>Höhe über dem Meer. Etwas verbogen, sonst wäre die Küste aus der Nähe glatt wie mit dem Lineal gezogen.</summary>
    float HighAt(float u, float v, double fine)
    {
        float x = u + (Fbm(u * 0.8f, v * 0.8f, 1) - 0.5f) * 1.5f + (Fbm(u * 2.9f, v * 2.9f, 2) - 0.5f) * 0.55f, y = v + (Fbm(u * 0.8f, v * 0.8f, 3) - 0.5f) * 1.5f + (Fbm(u * 2.9f, v * 2.9f, 4) - 0.5f) * 0.55f;
        return (float)_shape.Height(PlanetShape.On(_map.LonOf(x - 0.5), _map.LatOf(y - 0.5)), fine);
    }

    /// <summary>Abstand zur nächsten Stelle, an der sich inside ändert: innen über 0, außen unter 0, höchstens far.</summary>
    void Spread(float[] into, Func<int, bool> inside, float far)
    {
        int n = _w * _rows;
        var one = new bool[n];
        for (int i = 0; i < n; i++) { one[i] = inside(i); into[i] = far; }
        void Look(int i, int o, float step) { float d = one[i] != one[o] ? 0.5f * step : into[o] + step; if (d < into[i]) into[i] = d; }
        for (int y = 0; y < _rows; y++)
            for (int x = 0; x < _w; x++)
            {
                int i = y * _w + x;
                if (x > 0) Look(i, i - 1, 1);
                if (y > 0) { Look(i, i - _w, 1); if (x > 0) Look(i, i - _w - 1, 1.414f); if (x < _w - 1) Look(i, i - _w + 1, 1.414f); }
            }
        for (int y = _rows - 1; y >= 0; y--)
            for (int x = _w - 1; x >= 0; x--)
            {
                int i = y * _w + x;
                if (x < _w - 1) Look(i, i + 1, 1);
                if (y < _rows - 1) { Look(i, i + _w, 1); if (x > 0) Look(i, i + _w - 1, 1.414f); if (x < _w - 1) Look(i, i + _w + 1, 1.414f); }
            }
        for (int i = 0; i < n; i++) if (!one[i]) into[i] = -into[i];
    }

    // ---- Flüsse ----

    static Vector2 Middle(BoardMap m, int c) => new((m.X(c) + 0.5f) * CellW, (m.Y(c) + 0.5f) * CellH);

    /// <summary>Weiche Bögen von Feldmitte zu Feldmitte. In _river steht danach der Abstand zum Ufer, unter 0 ist Wasser.</summary>
    void Rivers()
    {
        Array.Fill(_river, 99);
        for (int c = 0; c < _map.Count; c++)
        {
            if (_map.River[c] == 0) continue;
            var at = Middle(_map, c);
            int to = _map.RiverTo[c];
            Vector2 end = to >= 0 ? Middle(_map, to) : at + new Vector2(_map.X(c) == 0 ? -1 : _map.X(c) == _map.Width - 1 ? 1 : 0, _map.Y(c) == 0 ? -1 : _map.Y(c) == _map.Height - 1 ? 1 : 0) * CellW * 2;
            bool mouth = to >= 0 && _map.IsWater(to);
            if (!mouth) end = to >= 0 ? (at + end) / 2 : end;
            float wide = Wide(_map.River[c]);
            var from = _map.Around(c).Where(o => _map.River[o] > 0 && _map.RiverTo[o] == c).ToList();
            bool dam = _map.Dam[c] >= 20; // wo ein Staudamm stehen darf, läuft der Fluss genau durch die Feldmitte, dann passt er an die Mauer
            if (from.Count == 0) Bow(at, (at + end) / 2, end, 0.4f, wide, dam ? at : null);
            foreach (int o in from)
            {
                var start = (Middle(_map, o) + at) / 2;
                Bow(start, dam ? 2 * at - (start + end) / 2 : at, end, Wide(_map.River[o]), wide, dam ? at : null);
            }
        }
        static float Wide(int flow) => 0.8f + 0.40f * Math.Min(flow, 9);
    }

    /// <param name="calm">Hier gibt es keine Schlingen</param>
    void Bow(Vector2 a, Vector2 b, Vector2 c, float wideA, float wideB, Vector2? calm)
    {
        const int steps = 48;
        for (int s = 0; s <= steps; s++)
        {
            float t = (float)s / steps;
            var p = a.Lerp(b, t).Lerp(b.Lerp(c, t), t);
            // Kleine Schlingen, an derselben Stelle immer gleich, damit Bögen aneinander passen
            var turn = new Vector2(Noise(p.X / 24, p.Y / 19, 5) - 0.5f, Noise(p.X / 24, p.Y / 19, 6) - 0.5f) * new Vector2(24, 18);
            float bends = calm is { } still ? Smooth(3, 12, p.DistanceTo(still)) : 1;
            p += bends * (turn + new Vector2(Noise(p.X / 8, p.Y / 7, 7) - 0.5f, Noise(p.X / 8, p.Y / 7, 8) - 0.5f) * new Vector2(7, 6));
            float r = Mathf.Lerp(wideA, wideB, t);
            const int reach = 14;
            for (int y = Math.Max(0, (int)p.Y - reach); y <= Math.Min(_rows - 1, (int)p.Y + reach); y++)
                for (int x = Math.Max(0, (int)p.X - reach); x <= Math.Min(_w - 1, (int)p.X + reach); x++)
                {
                    float dx = x + 0.5f - p.X, dy = (y + 0.5f - p.Y) * 1.2f, d = MathF.Sqrt(dx * dx + dy * dy) - r;
                    ref float old = ref _river[y * _w + x];
                    if (d < old) old = d;
                }
        }
    }

    // ---- Höhe ----

    /// <summary>Anteil eines Geländes an dieser Stelle, weich zwischen den Feldmitten und am Rand ausgefranst.</summary>
    float Share(Func<Lie, bool> fits, float u, float v)
    {
        float x = u - 0.5f, y = v - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float A(int i, int j) => fits(_lie[Near(x0 + i, y0 + j)]) ? 1 : 0;
        return Mathf.Lerp(Mathf.Lerp(A(0, 0), A(1, 0), fx), Mathf.Lerp(A(0, 1), A(1, 1), fx), fy);
    }

    /// <summary>Verbiegt die Feldgrenzen, in der Mitte des Felds bleibt alles an seinem Platz.</summary>
    (float u, float v) Warp(float u, float v)
    {
        float dx = u - MathF.Floor(u) - 0.5f, dy = v - MathF.Floor(v) - 0.5f, k = 0.35f + 1.75f * Smooth(0.05f, 0.45f, MathF.Sqrt(dx * dx + dy * dy));
        return (u + ((Fbm(u * 1.4f, v * 1.4f, 11) - 0.5f) + (Noise(u * 3.3f, v * 3.3f, 13) - 0.5f) * 0.42f) * k, v + ((Fbm(u * 1.4f, v * 1.4f, 12) - 0.5f) + (Noise(u * 3.3f, v * 3.3f, 14) - 0.5f) * 0.42f) * k);
    }

    void Raise() => Parallel.For(0, _rows, Cores, py =>
    {
        float v0 = (py + 0.5f) / CellH;
        for (int px = 0; px < _w; px++)
        {
            int i = py * _w + px;
            if (_high[i] <= 0) continue;
            var (u, v) = Warp((px + 0.5f) / CellW, v0);
            float peak = Share(g => g == Lie.Mountain, u, v), hill = Share(g => g is Lie.Hills or Lie.Mountain, u, v);
            float up = Math.Min(3, _deep[i] * 0.3f);
            float x = px, y = py * 1.28f; // die Karte ist nach hinten gestaucht
            if (hill > 0.05f) up += Smooth(0.15f, 0.8f, hill) * (2 + 11 * Smooth(0.25f, 0.75f, Fbm(x / 21, y / 21, 21)));
            if (peak > 0.05f)
            {
                float ridge = Ridge(x / 46, y / 46, 31);
                up += Smooth(0.10f, 0.85f, peak) * (5 + 27 * ridge * ridge + 5 * Fbm(x / 9, y / 9, 36));
            }
            up *= Smooth(-2, 11, _river[i]) * Smooth(0, 9, _deep[i]);
            foreach (var p in _map.Places) // um den Ort herum ist es flach
            {
                float ex = ((px + 0.5f) / CellW - p.X - 0.5f) / 2.1f, ey = (v0 - p.Y - 0.5f) / 2.1f, e = ex * ex + ey * ey;
                if (e < 1) up *= Smooth(0.45f, 1, e);
            }
            _up[i] = Math.Min(up, Tallest - 1);
        }
    });

    // ---- Wem gehört was ----

    void Owners()
    {
        Parallel.For(0, _rows, Cores, py =>
        {
            for (int px = 0; px < _w; px++)
            {
                float u0 = (px + 0.5f) / CellW, v0 = (py + 0.5f) / CellH;
                float u = u0 + (Fbm(u0 * 1.9f, v0 * 1.9f, 41) - 0.5f) * 1.1f - 0.5f, v = v0 + (Fbm(u0 * 1.9f, v0 * 1.9f, 42) - 0.5f) * 1.1f - 0.5f;
                int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
                float fx = u - x0, fy = v - y0, best = -1;
                byte owner = 255;
                Span<(byte who, float how)> four = [(_map.Owner[Near(x0, y0)], (1 - fx) * (1 - fy)), (_map.Owner[Near(x0 + 1, y0)], fx * (1 - fy)), (_map.Owner[Near(x0, y0 + 1)], (1 - fx) * fy), (_map.Owner[Near(x0 + 1, y0 + 1)], fx * fy)];
                foreach (var a in four)
                {
                    if (a.who == 255) continue; // Land gehört immer jemandem
                    float sum = 0;
                    foreach (var b in four) if (a.who == b.who) sum += b.how;
                    if (sum > best) (best, owner) = (sum, a.who);
                }
                _owner[py * _w + px] = owner;
            }
        });
        // Abstand zur Grenze zweier Orte, nur auf dem Land
        var far = new float[_w * _rows];
        Array.Fill(far, 16);
        for (int y = 0; y < _rows; y++)
            for (int x = 0; x < _w; x++)
            {
                int i = y * _w + x;
                if (_high[i] <= 0 || _owner[i] == 255) continue;
                if (x > 0 && _high[i - 1] > 0 && _owner[i - 1] != _owner[i] && _owner[i - 1] != 255) far[i] = far[i - 1] = 0;
                if (y > 0 && _high[i - _w] > 0 && _owner[i - _w] != _owner[i] && _owner[i - _w] != 255) far[i] = far[i - _w] = 0;
            }
        for (int y = 0; y < _rows; y++) for (int x = 0; x < _w; x++) { int i = y * _w + x; if (x > 0) far[i] = Math.Min(far[i], far[i - 1] + 1); if (y > 0) far[i] = Math.Min(far[i], far[i - _w] + 1); }
        for (int y = _rows - 1; y >= 0; y--) for (int x = _w - 1; x >= 0; x--) { int i = y * _w + x; if (x < _w - 1) far[i] = Math.Min(far[i], far[i + 1] + 1); if (y < _rows - 1) far[i] = Math.Min(far[i], far[i + _w] + 1); }
        for (int i = 0; i < far.Length; i++) _border[i] = (byte)Math.Min(255, far[i] * 16);
    }

    // ---- Farben, passend zu biome.json ----

    static readonly Vector3 Meadow = new(0.400f, 0.451f, 0.361f), Dryish = new(0.455f, 0.455f, 0.345f), Sand = new(0.590f, 0.520f, 0.390f), Gravel = new(0.545f, 0.470f, 0.350f), Upland = new(0.425f, 0.430f, 0.350f),
        WoodFloor = new(0.270f, 0.320f, 0.262f), Snow = new(0.660f, 0.700f, 0.745f), Stone = new(0.455f, 0.470f, 0.485f), Wall = new(0.285f, 0.305f, 0.340f), RedStone = new(0.560f, 0.435f, 0.330f), RedWall = new(0.390f, 0.275f, 0.215f),
        Water = new(0.232f, 0.335f, 0.388f), Shore = new(0.500f, 0.465f, 0.365f), Coal = new(0.255f, 0.260f, 0.272f), Earth = new(0.460f, 0.420f, 0.350f), Grade = new(1.155f, 1.10f, 0.99f);

    /// <summary>Boden vor Licht und Schatten.</summary>
    Vector3 Floor(int px, int py, int i)
    {
        float x = px, y = py * 1.28f;
        float u0 = (px + 0.5f) / CellW, v0 = (py + 0.5f) / CellH;
        var (u, v) = Warp(u0, v0);
        float grain = Noise(x / 1.7f, y / 1.7f, 51), patch = Fbm(x / 60, y / 60, 52), m = Fbm(x / 17, y / 17, 53), jag = (grain - 0.5f) * 0.16f + (m - 0.5f) * 0.18f;
        var g = Meadow.Lerp(Dryish, Smooth(0.42f, 0.66f, patch) * 0.7f) * (m > 0.55f ? 1.035f : 0.97f);
        float hill = Share(l => l is Lie.Hills or Lie.Mountain, u, v), sand = Share(l => l == Lie.Desert, u, v), wood = Share(l => l == Lie.Forest, u, v), ice = Share(l => l == Lie.Ice, u, v);
        if (hill + jag > 0.42f) g = g.Lerp(Upland, 0.75f) * (0.96f + 0.08f * m);
        if (sand + jag > 0.5f)
        {
            g = Fbm(x / 34, y / 34, 54) > 0.56f ? Gravel : Sand;
            float wave = Fract(x * 0.021f + y * 0.075f + Noise(x / 38, y / 38, 55) * 2.6f + (m - 0.5f) * 0.12f), zone = Smooth(0.36f, 0.60f, Fbm(x / 70, y / 70, 56));
            g *= 1 + zone * (wave < 0.12f ? -0.13f : wave < 0.45f ? 0.09f * (1 - (wave - 0.12f) / 0.33f) : 0);
        }
        else if (sand + jag > 0.40f) g = g.Lerp(Gravel, 0.55f);
        if (wood > 0.3f) wood -= Smooth(1.9f, 1.2f, NearPlace(u0, v0) + (m - 0.5f) * 0.9f); // rund um den Ort ist gerodet
        if (wood + jag > 0.5f) g = g.Lerp(WoodFloor, 0.88f);
        else if (wood + jag > 0.40f) g *= 0.93f;
        if (ice + jag > 0.5f) g = Snow * (0.95f + 0.09f * m) * (grain > 0.86f ? 0.95f : 1);
        else if (ice + jag > 0.36f) g = g.Lerp(Snow, 0.45f);
        g = Farms(x, y, u0, v0, i, g, Math.Max(Math.Max(sand, wood), Math.Max(ice, hill)) + jag);
        return Riches(px, py, u0, v0, m, grain, g) * (0.975f + 0.05f * grain);
    }

    /// <summary>Rund um die Orte liegen Äcker in gedämpften Tönen, auf dem Kontinent nur als Hauch.</summary>
    Vector3 Farms(float x, float y, float u, float v, int i, Vector3 g, float wild)
    {
        if (wild > 0.35f || _river[i] < 3 || _deep[i] < 5) return g;
        float near = NearPlace(u, v);
        bool country = _map.Spec.Layer == Layer.Country;
        float reach = country ? 3.6f : 2.6f;
        if (near + (Fbm(x / 30, y / 30, 61) - 0.5f) * 2.4f > reach) return g;
        float size = country ? 11 : 6;
        // Jede Gegend pflügt in eine andere Richtung
        float turn = MathF.Floor(Noise(x / 90, y / 90, 62) * 6) * 0.5f, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
        float a = (x * cos + y * sin) / size, b = (y * cos - x * sin) / (size * 0.62f);
        float col = MathF.Floor(a + Hash(0, (int)MathF.Floor(b), 63) * 3), pick = Hash((int)col, (int)MathF.Floor(b), 64);
        if (pick < 0.34f) return g;
        var tone = pick < 0.52f ? new Vector3(0.505f, 0.480f, 0.330f) : pick < 0.70f ? new Vector3(0.370f, 0.430f, 0.310f) : pick < 0.86f ? new Vector3(0.440f, 0.470f, 0.330f) : new Vector3(0.450f, 0.400f, 0.320f);
        bool edge = Fract(b) < 0.16f || Fract(a + Hash(0, (int)MathF.Floor(b), 63) * 3) < 0.10f;
        return g.Lerp(tone * (edge ? 0.88f : 1), country ? 0.80f : 0.55f);
    }

    /// <summary>Abstand zum nächsten Ort in Feldern.</summary>
    float NearPlace(float u, float v)
    {
        float near = 99;
        foreach (var p in _map.Places) { float dx = u - p.X - 0.5f, dy = v - p.Y - 0.5f; near = Math.Min(near, dx * dx + dy * dy); }
        return MathF.Sqrt(near);
    }

    float FieldShare(Deposit kind, float u, float v)
    {
        float x = u - 0.5f, y = v - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float A(int i, int j) => _map.FieldOn(Near(x0 + i, y0 + j))?.Kind == kind ? 1 : 0;
        return Mathf.Lerp(Mathf.Lerp(A(0, 0), A(1, 0), fx), Mathf.Lerp(A(0, 1), A(1, 1), fx), fy);
    }

    /// <summary>Was im Boden steckt, erkennt man am Boden: Kohle schwarz und körnig, Gas an blassen Kratern, Öl an dunklen Lachen, Erdwärme an heißen Quellen.</summary>
    Vector3 Riches(int px, int py, float u, float v, float m, float grain, Vector3 g)
    {
        if (!_rich[Near((int)u, (int)v)]) return g;
        (u, v) = Warp(u, v);
        float x = px, y = py * 1.28f, jag = (m - 0.5f) * 0.45f + (grain - 0.5f) * 0.14f;
        float coal = FieldShare(Deposit.Coal, u, v) + jag;
        if (coal > 0.50f)
        {
            var (d, id) = Dots(x / 6.5f, y / 6.5f, 71);
            g = Coal * (0.90f + 0.22f * m);
            if (d < 0.30f && id > 0.25f) g = Coal * (0.62f + 0.25f * id);
            else if (d < 0.42f && id > 0.25f) g = Coal * 1.32f;
            return g;
        }
        if (coal > 0.34f) return Earth * (0.88f + 0.2f * m);
        float gas = FieldShare(Deposit.Gas, u, v) + jag;
        if (gas > 0.48f)
        {
            var (d, id) = Dots(x / 13, y / 13, 72);
            g = g.Lerp(new Vector3(0.520f, 0.515f, 0.430f), 0.55f);
            float r = 0.17f + 0.16f * id;
            return d < r * 0.55f ? g * 0.58f : d < r ? g * 1.22f : d < r + 0.10f ? g * 0.90f : g;
        }
        float oil = FieldShare(Deposit.Oil, u, v) + jag;
        if (oil > 0.46f)
        {
            float pool = Fbm(x / 9, y / 9, 73);
            return pool > 0.56f ? new Vector3(0.130f, 0.125f, 0.135f) * (pool > 0.60f && grain > 0.7f ? 1.7f : 1) : pool > 0.51f ? g * 0.62f : g * 0.90f;
        }
        float heat = FieldShare(Deposit.Heat, u, v) + jag;
        if (heat > 0.44f)
        {
            var (d, id) = Dots(x / 15, y / 15, 74);
            float r = 0.16f + 0.18f * id;
            g = g.Lerp(new Vector3(0.560f, 0.500f, 0.420f), 0.6f);
            return d < r * 0.62f ? new Vector3(0.300f, 0.480f, 0.490f) : d < r * 0.82f ? new Vector3(0.480f, 0.560f, 0.440f) : d < r ? new Vector3(0.600f, 0.440f, 0.260f) : d < r + 0.12f ? g * 1.10f : g;
        }
        return g;
    }

    /// <summary>Wasser je Tiefe, mit Brandung an der Küste. Was am Meeresgrund liegt, schimmert durch.</summary>
    Vector3 Sea(int px, int py, int i)
    {
        float x = px, y = py * 1.28f, u = (px + 0.5f) / CellW, v = (py + 0.5f) / CellH;
        float off = -_deep[i], m = Fbm(x / 26, y / 26, 81), grain = Noise(x / 1.7f, y / 1.7f, 82);
        float deep = off / 30 + (m - 0.5f) * 0.9f + (grain - 0.5f) * 0.10f;
        bool lake = _lake[Near((int)u, (int)v)];
        var c = Water * (deep < 0.22f ? 1.26f : deep < 0.52f ? 1.13f : deep < 0.95f ? 1.02f : 0.94f);
        if (lake) c = c.Lerp(new Vector3(0.245f, 0.355f, 0.365f), 0.6f);
        if (Share(l => l == Lie.Ice, u, v) > 0.4f && !lake) // Eisschollen
        {
            var (d, id) = Dots(x / 11, y / 11, 83);
            if (d < 0.20f + 0.26f * id && off < 26) c = Snow * (d < 0.12f + 0.2f * id ? 1 : 0.86f);
        }
        if (_rich[Near((int)u, (int)v)])
        {
            float jag = (m - 0.5f) * 0.6f;
            (u, v) = Warp(u, v);
            if (FieldShare(Deposit.Gas, u, v) + jag > 0.46f)
            {
                var (d, id) = Dots(x / 8, y / 8, 84); // Blasen steigen auf
                c = c.Lerp(new Vector3(0.330f, 0.440f, 0.460f), 0.45f);
                float r = 0.12f + 0.22f * id;
                if (Math.Abs(d - r) < 0.055f) c *= 1.34f;
            }
            else if (FieldShare(Deposit.Oil, u, v) + jag > 0.46f)
            {
                float film = Fract(Fbm(x / 22, y / 14, 85) * 5);
                c = c.Lerp(new Vector3(0.140f, 0.150f, 0.170f), 0.62f);
                if (film < 0.16f) c = c.Lerp(new Vector3(0.420f, 0.350f, 0.400f), 0.5f); else if (film is > 0.45f and < 0.56f) c = c.Lerp(new Vector3(0.300f, 0.420f, 0.400f), 0.5f);
            }
        }
        if (off < 1.2f) c = Water * 1.62f;
        else if (off is > 3.4f and < 4.6f && Noise(x / 7, y / 7, 86) > 0.42f) c *= 1.13f; // zweite Welle
        return c;
    }

    // ---- Bild ----

    static readonly float[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
    static float Dither(int x, int y) => (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16 - 0.5f;

    /// <summary>Geht jede Spalte von vorn nach hinten durch. Was höher liegt, verdeckt, was dahinter ist, so sieht man wie in der Fabrik Ober- und Vorderseite.</summary>
    (RegionCanvas, byte[]) Render()
    {
        var picture = new RegionCanvas(_w, _h);
        var info = new byte[_w * _h * 4];
        Parallel.For(0, _w, Cores, x =>
        {
            int low = _h; // bis hierher ist die Spalte schon gemalt
            for (int y = _rows - 1; y >= 0 && low > 0; y--)
            {
                int i = y * _w + x;
                int top = y - Mathf.RoundToInt(_up[i]);
                if (top >= low) continue;
                bool step = low - top > 4 && low < _h; // Kante eines Bergs vor dem, was dahinter liegt
                var c = Shaded(x, y, i);
                for (int s = low - 1; s >= Math.Max(top, 0); s--)
                {
                    int o = (s * _w + x) * 4;
                    var p = step && s == low - 1 ? c * 0.80f : c;
                    picture.Rgba[o] = Byte(p.X); picture.Rgba[o + 1] = Byte(p.Y); picture.Rgba[o + 2] = Byte(p.Z); picture.Rgba[o + 3] = 255;
                    info[o] = _border[i]; info[o + 1] = (byte)Math.Clamp(128 + _deep[i] * 3.1f, 0, 255); info[o + 2] = _owner[i]; info[o + 3] = (byte)(_high[i] <= 0 || _river[i] < 0 ? 255 : 0);
                }
                low = Math.Max(top, 0);
            }
        });
        return (picture, info);
    }

    static byte Byte(float v) => (byte)(Math.Clamp(MathF.Floor(v * 40 + 0.5f) / 40, 0, 1) * 255 + 0.5f);

    float Up(int x, int y) => _up[Math.Clamp(y, 0, _rows - 1) * _w + Math.Clamp(x, 0, _w - 1)];

    Vector3 Shaded(int x, int y, int i)
    {
        if (_high[i] <= 0) return Shade(x, y, 0) ? Sea(x, y, i) * new Vector3(0.74f, 0.77f, 0.84f) * Grade : Sea(x, y, i) * Grade;
        if (_river[i] < 0) return Water * (_river[i] > -0.9f ? 1.30f : 1.10f) * Grade;
        float up = _up[i], grain = Noise(x / 1.7f, y * 0.75f, 91);
        Vector3 c;
        float peak = 0, wu = 0, wv = 0;
        if (up > 6) { (wu, wv) = Warp((x + 0.5f) / CellW, (y + 0.5f) / CellH); peak = Share(g => g == Lie.Mountain, wu, wv); }
        // Licht von links vorn
        float gx = (Up(x + 1, y) - Up(x - 1, y)) / 2, gy = (Up(x, y + 1) - Up(x, y - 1)) / 2 * 0.78f;
        float light = (0.62f * gx - 0.42f * gy + 0.72f) / MathF.Sqrt(1 + gx * gx + gy * gy); // gx > 0: steigt nach rechts, schaut also zum Licht
        if (peak > 0.42f && up > 7 + grain * 3)
        {
            float rough = Fbm(x / 17f, y * 1.28f / 17, 53);
            bool red = Sandy(wu, wv) + (rough - 0.5f) * 0.30f > 0.33f;
            var (stone, wall) = red ? (RedStone, RedWall) : (Stone, Wall);
            float line = (_cold ? 24 : 32) + (Fbm(x / 8f, y / 8f, 92) - 0.5f) * 13;
            float level = Math.Clamp(light, 0, 1.1f) + Dither(x, y) * 0.10f;
            float q = MathF.Floor(level * 6) / 6;
            c = !red && up > line && q > 0.32f ? Snow * (0.58f + 0.46f * q) : wall.Lerp(stone * 1.12f, Math.Clamp(q * 1.12f, 0, 1));
            if (grain < 0.16f) c *= 0.90f;
            // Heiße Quellen gibt es auch mitten im Fels
            if (_rich[Near(x / CellW, y / CellH)] && FieldShare(Deposit.Heat, wu, wv) > 0)
            {
                float fine = Noise(x / 1.7f, y * 1.28f / 1.7f, 51);
                var spring = Riches(x, y, (x + 0.5f) / CellW, (y + 0.5f) / CellH, rough, fine, c);
                bool steep = gx * gx + gy * gy > 0.8f; // an der Wand steht kein Wasser, dort ist nur der Stein verfärbt
                if (spring != c) c = (steep ? c.Lerp(new Vector3(0.560f, 0.470f, 0.370f), 0.45f) : spring) * Math.Clamp(0.40f + q * 0.84f, 0.62f, 1.16f);
            }
        }
        else
        {
            c = Floor(x, y, i);
            float q = MathF.Floor((light + Dither(x, y) * 0.07f) * 9) / 9;
            c *= up > 3 ? Math.Clamp(0.40f + q * 0.84f, 0.62f, 1.16f) : 1;
        }
        // Ufer: Vorn sieht man die Kante, sonst einen hellen Saum
        bool frontWater = y + 1 < _rows && (_high[i + _w] <= 0 || _river[i + _w] < 0);
        if (frontWater) c = Shore * 0.62f;
        else if (y + 2 < _rows && (_high[i + 2 * _w] <= 0 || _river[i + 2 * _w] < 0)) c = Shore * 0.82f;
        else if (_deep[i] < 3.2f + grain * 2 && up < 5) c = c.Lerp(Shore, 0.8f);
        else if (_river[i] < 1.1f) c = c.Lerp(Shore, 0.45f) * 0.96f;
        if (Shade(x, y, up)) c *= new Vector3(0.68f, 0.71f, 0.80f);
        return c * Grade;
    }

    /// <summary>Wie sehr die Gegend Wüste ist, 0 bis 1. Dort ist der Fels rot.</summary>
    float Sandy(float u, float v)
    {
        float x = u - 0.5f, y = v - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        return Mathf.Lerp(Mathf.Lerp(_sandy[Near(x0, y0)], _sandy[Near(x0 + 1, y0)], fx), Mathf.Lerp(_sandy[Near(x0, y0 + 1)], _sandy[Near(x0 + 1, y0 + 1)], fx), fy);
    }
    static float SandAround(BoardMap map, Lie[] lie, int c)
    {
        if (lie[c] == Lie.Desert) return 1;
        int sand = 0, all = 0;
        foreach (int o in map.Around(c)) { if (lie[o] == Lie.Mountain) continue; all++; if (lie[o] == Lie.Desert) sand++; }
        return all == 0 ? 0 : (float)sand / all;
    }

    /// <summary>Wirft weiter links vorn etwas seinen Schatten hierher?</summary>
    bool Shade(int x, int y, float up)
    {
        for (int k = 2; k <= 26; k += 2) if (Up(x - k, y + (int)(k * 0.45f)) > up + 1.5f + k * 0.92f) return true;
        return false;
    }

    // ---- Wald ----

    void Plant(RegionCanvas picture, RegionCanvas.Shrinker shrink)
    {
        RegionCanvas.Small[] Trees(string name) => Enumerable.Range(0, 3).Select(i => shrink.Of(Atlas.Named($"{name}_{i}"))).ToArray();
        RegionCanvas.Small[] Shadows(string name) => Enumerable.Range(0, 3).Select(i => shrink.Of(Atlas.Named($"{name}_{i}_schatten"))).ToArray();
        var (broad, fir, dry) = (Trees("waldrand_wiese"), Trees("waldrand_bergland"), Trees("waldrand_wueste"));
        var (broadShade, firShade, dryShade) = (Shadows("waldrand_wiese"), Shadows("waldrand_bergland"), Shadows("waldrand_wueste"));
        const int stepX = 5, stepY = 4;
        var all = new List<(int x, int y, RegionCanvas.Small tree, RegionCanvas.Small shade, float tint)>();
        for (int row = 0; row * stepY < _h; row++)
            for (int col = 0; col * stepX < _w; col++)
            {
                int x = col * stepX + (int)(Hash(col, row, 101) * stepX) + (row & 1) * 2, y = row * stepY + (int)(Hash(col, row, 102) * stepY);
                if (x >= _w || y >= _h) continue;
                int i = y * _w + x;
                if (_high[i] <= 0 || _river[i] < 3 || _deep[i] < 4 || _up[i] > 15) continue;
                var (u, v) = Warp((x + 0.5f) / CellW, (y + 0.5f) / CellH);
                float wood = Share(g => g == Lie.Forest, u, v) + (Fbm(x / 17f, y * 1.28f / 17, 53) - 0.5f) * 0.3f, pick = Hash(col, row, 103);
                bool deep = wood > 0.52f;
                if (!deep)
                {
                    // Einzelne Bäume und kleine Haine, damit die Wiese lebt
                    var lie = _lie[Near((int)u, (int)v)];
                    float grove = Fbm(x / 24f, y / 19f, 104);
                    if (lie is Lie.Desert or Lie.Ice ? pick > 0.012f : pick > (grove > 0.62f ? 0.30f : 0.022f)) continue;
                }
                if (_map.FieldAt[Near(x / CellW, y / CellH)] != 0) continue;
                if (NearPlace((x + 0.5f) / CellW, (y + 0.5f) / CellH) + (Fbm(x / 14f, y / 11f, 107) - 0.5f) * 0.9f < 1.52f) continue;
                bool north = _cold || _up[i] > 5 || Share(g => g is Lie.Hills or Lie.Mountain or Lie.Ice, u, v) > 0.3f, arid = Share(g => g == Lie.Desert, u, v) > 0.5f;
                int k = (int)(Hash(col, row, 105) * 2.999f);
                var (t, s) = arid ? (dry[k], dryShade[k]) : north ? (fir[k], firShade[k]) : (broad[k], broadShade[k]);
                all.Add((x, y - (int)_up[i], t, s, 0.92f + 0.20f * Hash(col, row, 106)));
            }
        foreach (var t in all) picture.Put(t.shade, new Vector2(t.x, t.y) * RegionCanvas.Dot);
        foreach (var t in all.OrderBy(t => t.y)) picture.Put(t.tree, new Vector2(t.x, t.y) * RegionCanvas.Dot, new Color(t.tint, t.tint, t.tint * 0.97f));
    }

    // ---- Rauschen, je Karte ein anderes ----

    internal static float Smooth(float a, float b, float v) { float t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    internal static float Fract(float v) => v - MathF.Floor(v);

    float Hash(int x, int y, int part) => HashOf(_seed, x, y, part);
    internal static float HashOf(ulong seed, int x, int y, int part)
    {
        ulong h = seed + (ulong)(uint)x * 0x9E3779B97F4A7C15 + (ulong)(uint)y * 0xC2B2AE3D27D4EB4F + (ulong)(uint)part * 0x165667B19E3779F9;
        h = (h ^ h >> 32) * 0xD6E8FEB86659FD93; h = (h ^ h >> 32) * 0xD6E8FEB86659FD93;
        return (h >> 40) * (1f / (1 << 24));
    }

    float Noise(float x, float y, int part)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, part), Hash(ix + 1, iy, part), fx), Mathf.Lerp(Hash(ix, iy + 1, part), Hash(ix + 1, iy + 1, part), fx), fy);
    }

    float Fbm(float x, float y, int part)
    {
        float a = 0.5f, s = 0;
        for (int i = 0; i < 4; i++) { s += a * Noise(x, y, part); (x, y) = (1.6f * x - 1.2f * y + 3.1f, 1.2f * x + 1.6f * y + 3.1f); a *= 0.5f; }
        return s / 0.9375f;
    }

    /// <summary>Hohe Werte bilden Grate.</summary>
    float Ridge(float x, float y, int part)
    {
        float a = 0.55f, s = 0, all = 0, keep = 1;
        for (int i = 0; i < 4; i++)
        {
            float r = 1 - Math.Abs(Noise(x, y, part + i) * 2 - 1);
            r *= r;
            s += a * r * keep; all += a; keep = Math.Clamp(r * 1.6f, 0, 1);
            (x, y) = (1.6f * x - 1.2f * y + 7.3f, 1.2f * x + 1.6f * y + 1.9f); a *= 0.5f;
        }
        return Math.Clamp(s / all * 1.25f, 0, 1);
    }

    /// <summary>Verstreute Punkte: Abstand zum nächsten und eine Zahl, die ihm gehört.</summary>
    (float d, float id) Dots(float x, float y, int part)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float best = 9, id = 0;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float dx = ix + i + 0.2f + 0.6f * Hash(ix + i, iy + j, part) - x, dy = iy + j + 0.2f + 0.6f * Hash(ix + i, iy + j, part + 500) - y, d = dx * dx + dy * dy;
                if (d < best) (best, id) = (d, Hash(ix + i, iy + j, part + 900));
            }
        return (MathF.Sqrt(best), id);
    }
}
