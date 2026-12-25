using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;
using Lie = Fabrik.Sim.Ground;

namespace Fabrik;

/// <summary>
/// Malt die Oberfläche der Weltkugel als aufgeklapptes Bild, 56 Bildpunkte je Feld. Alles Rauschen liegt auf der Kugel selbst,
/// deshalb gibt es weder eine Naht noch gestauchte Muster an den Polen. Farben wie auf den Karten darunter.
/// </summary>
public sealed class RealmGlobePaint
{
    public const int Cell = 56;
    /// <param name="Ground">Farbe, Alpha 0 = Wasser</param>
    /// <param name="Info">Halb so groß. Rot: Abstand zur Küste (über 0,5 ist Land), Blau: Nummer des Kontinents, Alpha: Lichter der Städte bei Nacht</param>
    /// <param name="Caps">Die beiden Pole von oben, Norden links. Im aufgeklappten Bild wären sie zu Strahlen verzerrt</param>
    public sealed record Picture(Image Ground, Image Info, Image Caps);

    /// <summary>So viele Grad reicht eine Polkappe vom Pol herunter. Steht auch in realm_kugel.gdshader.</summary>
    const float CapDegrees = 36;
    const int CapSize = 640;
    /// <summary>Langsames Rauschen wird nur auf jedem vierten Bildpunkt gerechnet und dazwischen verbunden.</summary>
    const int Coarse = 4;

    readonly PlanetShape _shape;
    readonly BoardMap _map;
    readonly int _w, _h;
    readonly ulong _seed;
    readonly float[] _high, _up, _deep;
    readonly int _gw, _gh;
    readonly float[] _gHigh, _gWarpU, _gWarpV, _gSea, _gPatch;
    readonly Lie[] _lie;
    static readonly ParallelOptions Cores = new() { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 1) };

    RealmGlobePaint(PlanetShape shape, BoardMap map, int seed)
    {
        (_shape, _map, _seed) = (shape, map, (uint)seed * 0x9E3779B9UL + 77);
        (_w, _h) = (map.Width * Cell, map.Height * Cell);
        (_high, _up, _deep) = (new float[_w * _h], new float[_w * _h], new float[_w * _h]);
        _lie = RealmPaint.Dry(map);
        (_gw, _gh) = (_w / Coarse, _h / Coarse + 1);
        float[] Grid() => new float[_gw * _gh];
        (_gHigh, _gWarpU, _gWarpV, _gSea, _gPatch) = (Grid(), Grid(), Grid(), Grid(), Grid());
    }

    /// <summary>Wert zwischen den groben Punkten.</summary>
    float Between(float[] grid, int px, int py)
    {
        int x0 = px / Coarse, y0 = py / Coarse, x1 = (x0 + 1) % _gw, y1 = Math.Min(y0 + 1, _gh - 1);
        float fx = (px % Coarse + 0.5f) / Coarse, fy = (py % Coarse + 0.5f) / Coarse;
        return Mathf.Lerp(Mathf.Lerp(grid[y0 * _gw + x0], grid[y0 * _gw + x1], fx), Mathf.Lerp(grid[y1 * _gw + x0], grid[y1 * _gw + x1], fx), fy);
    }

    /// <summary>Zu den Polen hin liegen die Bildpunkte einer Zeile immer dichter, dort reicht jeder zweite, vierte oder achte.</summary>
    int Stride(int y) { float s = Side(y); return s > 0.55f ? 1 : s > 0.28f ? 2 : s > 0.14f ? 4 : 8; }

    public static Picture Paint(PlanetShape shape, BoardMap map, int seed)
    {
        var p = new RealmGlobePaint(shape, map, seed);
        p.Shape();
        return p.Render();
    }

    int Near(int x, int y) => Math.Clamp(y, 0, _map.Height - 1) * _map.Width + ((x % _map.Width) + _map.Width) % _map.Width;
    static float Smooth(float a, float b, float v) => RealmPaint.Smooth(a, b, v);

    /// <summary>Punkt auf der Kugel, gemessen in Feldern am Äquator.</summary>
    Vector3 Spot(float u, float v)
    {
        var s = PlanetShape.On(_map.LonOf(u - 0.5), _map.LatOf(v - 0.5));
        return new Vector3((float)s.X, (float)s.Y, (float)s.Z) * (_map.Width / Mathf.Tau);
    }

    double HighAt(Vector3 q, double fine)
    {
        var w = q + new Vector3(Fbm(q * 2.3f, 1, 2) - 0.5f, Fbm(q * 2.3f, 2, 2) - 0.5f, Fbm(q * 2.3f, 3, 2) - 0.5f) * 0.45f;
        float n = w.Length();
        return _shape.Height(new PlanetShape.Spot(w.X / n, w.Y / n, w.Z / n), fine);
    }

    float Share(Func<Lie, bool> fits, float u, float v)
    {
        float x = u - 0.5f, y = v - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float A(int i, int j) => fits(_lie[Near(x0 + i, y0 + j)]) ? 1 : 0;
        return Mathf.Lerp(Mathf.Lerp(A(0, 0), A(1, 0), fx), Mathf.Lerp(A(0, 1), A(1, 1), fx), fy);
    }

    (float u, float v) Warp(float u, float v, int px, int py)
    {
        float dx = u - MathF.Floor(u) - 0.5f, dy = v - MathF.Floor(v) - 0.5f, k = 0.35f + 2.0f * Smooth(0.05f, 0.45f, MathF.Sqrt(dx * dx + dy * dy));
        float flat = Math.Max(0.25f, MathF.Cos((v / _map.Height - 0.5f) * MathF.PI));
        return (u + (Between(_gWarpU, px, py) - 0.5f) * k / flat, v + (Between(_gWarpV, px, py) - 0.5f) * k);
    }

    void Shape()
    {
        double fine = _map.Spec.KmPerCell / 8.0;
        const float least = 0.02f;
        var bend = new float[_map.Count];
        Parallel.For(0, _gh, Cores, gy =>
        {
            int step = Stride(Math.Min(gy * Coarse, _h - 1));
            for (int gx = 0; gx < _gw; gx++)
            {
                int i = gy * _gw + gx;
                if (gx % step != 0) continue;
                var q = Spot((float)gx * Coarse / Cell, (float)gy * Coarse / Cell);
                _gHigh[i] = (float)HighAt(q, fine);
                (_gWarpU[i], _gWarpV[i]) = (Fbm(q * 1.6f, 11, 3), Fbm(q * 1.6f, 12, 3));
                (_gSea[i], _gPatch[i]) = (Fbm(q * 2.2f, 81, 3), Fbm(q * 0.9f, 52, 3));
            }
            // Ausgelassene Punkte liegen auf der Geraden dazwischen
            if (step > 1) foreach (var grid in new[] { _gHigh, _gWarpU, _gWarpV, _gSea, _gPatch })
                for (int gx = 0, row = gy * _gw; gx < _gw; gx++)
                    if (gx % step is > 0 and var part) grid[row + gx] = Mathf.Lerp(grid[row + gx - part], grid[row + (gx - part + step) % _gw], (float)part / step);
        });
        // In der Mitte jedes Felds soll das Bild zeigen, was das Spiel sagt: Land oder Wasser
        for (int c = 0; c < bend.Length; c++)
        {
            float h = Between(_gHigh, _map.X(c) * Cell + Cell / 2, _map.Y(c) * Cell + Cell / 2), side = _map.IsWater(c) ? -1 : 1;
            bend[c] = h * side >= least ? 0 : side * least * 1.6f - h;
        }
        Parallel.For(0, _h, Cores, py =>
        {
            float v = (py + 0.5f) / Cell;
            int cy = (int)v, stride = Stride(py);
            for (int px = 0; px < _w; px++)
            {
                if (px % stride != 0) { int j = py * _w + px; _high[j] = _high[j - px % stride]; _up[j] = _up[j - px % stride]; continue; }
                float u = (px + 0.5f) / Cell;
                int cx = (int)u, i = py * _w + px;
                float h = Between(_gHigh, px, py), pull = 0, all = 0, dx = u - cx - 0.5f, dy = v - cy - 0.5f;
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        float ex = dx - k, ey = dy - j, near = Smooth(1.1f, 0.15f, MathF.Sqrt(ex * ex + ey * ey));
                        pull += bend[Near(cx + k, cy + j)] * near; all += near;
                    }
                _high[i] = h += pull / Math.Max(1, all);
                if (h <= 0) continue;
                var (wu, wv) = Warp(u, v, px, py);
                float peak = Share(g => g == Lie.Mountain, wu, wv), hill = Share(g => g is Lie.Hills or Lie.Mountain, wu, wv), up = 0;
                if (hill <= 0.05f) continue;
                var q = Spot(u, v);
                up += Smooth(0.15f, 0.8f, hill) * 9 * Fbm(q * 5.5f, 21, 3);
                if (peak > 0.05f) { float r = Ridge(q * 2.6f, 31); up += Smooth(0.10f, 0.85f, peak) * (4 + 26 * r * r); }
                _up[i] = up * Smooth(0, 0.03f, h);
            }
        });
        Spread();
    }

    /// <summary>Abstand zur Küste in Bildpunkten, im Wasser negativ, höchstens 40. Zu den Polen hin werden die Schritte nach links und rechts kürzer.</summary>
    void Spread()
    {
        const float far = 40;
        Array.Fill(_deep, far);
        void Look(int i, int o, float step) { float d = _high[i] > 0 != _high[o] > 0 ? 0.5f * step : _deep[o] + step; if (d < _deep[i]) _deep[i] = d; }
        for (int round = 0; round < 2; round++) // zweimal, damit es über die Naht hinweg stimmt
        {
            for (int y = 0; y < _h; y++)
            {
                float side = Side(y);
                for (int x = 0; x < _w; x++) { int i = y * _w + x; Look(i, y * _w + (x + _w - 1) % _w, side); if (y > 0) Look(i, i - _w, 1); }
                for (int x = _w - 1; x >= 0; x--) Look(y * _w + x, y * _w + (x + 1) % _w, side);
            }
            for (int y = _h - 2; y >= 0; y--)
            {
                float side = Side(y);
                for (int x = 0; x < _w; x++) { int i = y * _w + x; Look(i, i + _w, 1); Look(i, y * _w + (x + _w - 1) % _w, side); }
                for (int x = _w - 1; x >= 0; x--) Look(y * _w + x, y * _w + (x + 1) % _w, side);
            }
        }
        for (int i = 0; i < _deep.Length; i++) if (_high[i] <= 0) _deep[i] = -_deep[i];
    }
    float Side(int y) => Math.Max(0.02f, MathF.Cos(((y + 0.5f) / _h - 0.5f) * MathF.PI));

    static readonly Vector3 Meadow = new(0.400f, 0.451f, 0.361f), Dryish = new(0.470f, 0.462f, 0.345f), Sand = new(0.590f, 0.520f, 0.390f), Gravel = new(0.545f, 0.470f, 0.350f), Upland = new(0.425f, 0.430f, 0.350f),
        Wood = new(0.235f, 0.300f, 0.222f), WoodLight = new(0.310f, 0.375f, 0.265f), Snow = new(0.665f, 0.705f, 0.750f), Stone = new(0.455f, 0.470f, 0.485f), Wall = new(0.285f, 0.305f, 0.340f), RedStone = new(0.560f, 0.435f, 0.330f), RedWall = new(0.390f, 0.275f, 0.215f),
        Water = new(0.222f, 0.325f, 0.382f), Shore = new(0.500f, 0.465f, 0.365f), Grade = new(1.155f, 1.10f, 0.99f);

    Picture Render()
    {
        var rgba = new byte[_w * _h * 4];
        int iw = _w / 2, ih = _h / 2;
        var info = new byte[iw * ih * 4];
        Parallel.For(0, _h, Cores, y =>
        {
            int stride = Stride(y);
            for (int x = 0; x < _w; x++)
            {
                int i = y * _w + x, o = i * 4;
                if (x % stride != 0) rgba.AsSpan((i - x % stride) * 4, 4).CopyTo(rgba.AsSpan(o, 4));
                if (x % stride != 0 && ((x & 1) != 0 || (y & 1) != 0)) continue;
                float u = (x + 0.5f) / Cell, v = (y + 0.5f) / Cell;
                var q = Spot(u, v);
                bool land = _high[i] > 0;
                if (x % stride == 0)
                {
                    var c = (land ? Land(x, y, i, u, v, q) : Sea(x, y, i, v, q)) * Grade;
                    rgba[o] = Byte(c.X); rgba[o + 1] = Byte(c.Y); rgba[o + 2] = Byte(c.Z); rgba[o + 3] = land ? (byte)255 : (byte)0;
                }
                if ((x & 1) != 0 || (y & 1) != 0) continue;
                int n = (y / 2 * iw + x / 2) * 4;
                info[n] = (byte)Math.Clamp(128 + _deep[i] * 3.1f, 0, 255);
                byte owner = 255;
                float near = 0;
                if (land) (owner, near) = Town(u, v);
                info[n + 2] = owner;
                // Lichter: dicht um den Hauptort, ein paar an den Küsten, sonst einzelne Orte
                float light = 0;
                if (land)
                {
                    float crowd = Fbm(q * 7, 95, 3) * 0.9f + near * 0.40f + Smooth(14, 2, _deep[i]) * 0.06f - (_up[i] > 9 ? 0.2f : 0), spot = Hash(x / 2, y / 2, 0, 96);
                    light = Math.Max(0, crowd - 0.68f) * 2.6f * (spot > 0.80f ? 1 : spot > 0.52f ? 0.30f : 0);
                }
                info[n + 3] = (byte)Math.Clamp(light * 255, 0, 255);
            }
        });
        var ground = Image.CreateFromData(_w, _h, false, Image.Format.Rgba8, rgba);
        ground.GenerateMipmaps();
        return new(ground, Image.CreateFromData(iw, ih, false, Image.Format.Rgba8, info), Caps(rgba));
    }

    /// <summary>Beide Pole senkrecht von oben, Mitte ist der Pol, die Länge des Kartenrands zeigt nach oben.</summary>
    Image Caps(byte[] from)
    {
        var to = new byte[CapSize * 2 * CapSize * 4];
        Parallel.For(0, CapSize, Cores, y =>
        {
            for (int x = 0; x < CapSize * 2; x++)
            {
                bool south = x >= CapSize;
                float dx = (x % CapSize + 0.5f) / CapSize * 2 - 1, dy = (y + 0.5f) / CapSize * 2 - 1;
                float down = MathF.Min(MathF.Sqrt(dx * dx + dy * dy) * CapDegrees, 89), around = MathF.Atan2(dx, dy) / MathF.Tau + 0.5f;
                int px = Math.Clamp((int)(around * _w), 0, _w - 1), py = Math.Clamp((int)(down / 180 * _h), 0, _h - 1);
                from.AsSpan(((south ? _h - 1 - py : py) * _w + px) * 4, 4).CopyTo(to.AsSpan((y * CapSize * 2 + x) * 4, 4));
            }
        });
        var img = Image.CreateFromData(CapSize * 2, CapSize, false, Image.Format.Rgba8, to);
        img.GenerateMipmaps();
        return img;
    }

    /// <summary>Kontinent an dieser Stelle und wie nah sein Hauptort ist, 1 = mittendrin.</summary>
    (byte, float) Town(float u, float v)
    {
        byte owner = _map.Owner[Near((int)u, (int)v)];
        if (owner == 255) owner = _map.Around(Near((int)u, (int)v)).Select(c => _map.Owner[c]).FirstOrDefault(b => b != 255, (byte)255);
        if (owner == 255) return (255, 0);
        var p = _map.Places[owner];
        float dx = u - p.X - 0.5f, dy = v - p.Y - 0.5f;
        if (dx > _map.Width / 2f) dx -= _map.Width; else if (dx < -_map.Width / 2f) dx += _map.Width;
        dx *= Side((int)(v * Cell));
        return (owner, Smooth(4.5f, 0.2f, MathF.Sqrt(dx * dx + dy * dy)));
    }

    static byte Byte(float v) => (byte)(Math.Clamp(MathF.Floor(v * 40 + 0.5f) / 40, 0, 1) * 255 + 0.5f);
    float Up(int x, int y) => _up[Math.Clamp(y, 0, _h - 1) * _w + (x + _w) % _w];

    Vector3 Land(int x, int y, int i, float u, float v, Vector3 q)
    {
        var (wu, wv) = Warp(u, v, x, y);
        float grain = Noise(q * 26, 51), m = Fbm(q * 4.2f, 53, 3), patch = Between(_gPatch, x, y), jag = (grain - 0.5f) * 0.18f + (m - 0.5f) * 0.20f;
        float hill = Share(l => l is Lie.Hills or Lie.Mountain, wu, wv), sand = Share(l => l == Lie.Desert, wu, wv), wood = Share(l => l == Lie.Forest, wu, wv), ice = Share(l => l == Lie.Ice, wu, wv), peak = Share(l => l == Lie.Mountain, wu, wv);
        var g = Meadow.Lerp(Dryish, Smooth(0.42f, 0.66f, patch) * 0.75f) * (m > 0.55f ? 1.04f : 0.965f);
        if (hill + jag > 0.42f) g = g.Lerp(Upland, 0.75f) * (0.96f + 0.08f * m);
        if (sand + jag > 0.5f)
        {
            g = Fbm(q * 2.1f, 54, 3) > 0.55f ? Gravel : Sand;
            float wave = RealmPaint.Fract(q.Y * 2.6f + q.X * 0.8f + Noise(q * 1.5f, 55) * 2.6f + (m - 0.5f) * 0.12f);
            g *= wave < 0.14f ? 0.90f : wave < 0.45f ? 1.05f : 1;
        }
        else if (sand + jag > 0.38f) g = g.Lerp(Gravel, 0.55f);
        if (wood + jag > 0.5f) { float leaf = Noise(q * 13, 57); g = leaf > 0.62f ? WoodLight : leaf < 0.30f ? Wood * 0.84f : Wood * 1.06f; }
        else if (wood + jag > 0.40f) g *= 0.93f;
        if (ice + jag > 0.5f) g = Snow * (0.93f + 0.13f * m) * (grain > 0.80f ? 0.95f : 1);
        else if (ice + jag > 0.36f) g = g.Lerp(Snow, 0.45f);
        // Relief mit Licht von links vorn
        float up = _up[i], gx = (Up(x + 1, y) - Up(x - 1, y)) / 2 / Math.Max(0.25f, Side(y)), gy = (Up(x, y + 1) - Up(x, y - 1)) / 2;
        float light = (0.60f * gx - 0.46f * gy + 0.72f) / MathF.Sqrt(1 + gx * gx + gy * gy), level = MathF.Floor((light + (((x ^ y) & 1) - 0.5f) * 0.08f) * 7) / 7;
        if (peak > 0.42f && up > 6)
        {
            bool red = sand > 0.25f;
            float lat = Math.Abs((float)_map.LatOf(v - 0.5)), line = lat > 50 ? 13 : lat > 28 ? 17 : 22;
            g = !red && up > line + (m - 0.5f) * 10 && level > 0.35f ? Snow * (0.60f + 0.48f * level) : (red ? RedWall : Wall).Lerp((red ? RedStone : Stone) * 1.12f, Math.Clamp(level * 1.15f, 0, 1));
        }
        else if (up > 1.5f) g *= Math.Clamp(0.42f + level * 0.82f, 0.64f, 1.15f);
        if (ice + jag > 0.36f) { if (_deep[i] < 1.4f) g = Snow * 0.80f; }
        else if (_deep[i] < 1.4f) g = Shore * 0.80f;
        else if (_deep[i] < 3 + grain * 1.5f && up < 5) g = g.Lerp(Shore, 0.7f);
        return g * (0.975f + 0.05f * grain);
    }

    Vector3 Sea(int x, int y, int i, float v, Vector3 q)
    {
        float off = -_deep[i], m = Between(_gSea, x, y), grain = Noise(q * 26, 82), deep = off / 26 + (m - 0.5f) * 1.1f + (grain - 0.5f) * 0.12f;
        var c = Water * (deep < 0.20f ? 1.30f : deep < 0.50f ? 1.15f : deep < 0.95f ? 1.02f : 0.93f);
        float lat = Math.Abs((float)_map.LatOf(v - 0.5));
        if (lat + (m - 0.5f) * 16 > 68) // Packeis
        {
            float floe = Fbm(q * 9, 83, 3), thick = Smooth(66, 80, lat);
            if (floe > 0.66f - 0.34f * thick) return Snow * (floe > 0.72f - 0.34f * thick ? 0.98f : 0.86f);
        }
        return off < 1.1f ? Water * 1.60f : c;
    }

    // ---- Rauschen im Raum ----

    float Hash(int x, int y, int z, int part) => RealmPaint.HashOf(_seed + (ulong)(uint)z * 0xD6E8FEB86659FD93, x, y, part);

    float Noise(Vector3 p, int part)
    {
        int ix = Mathf.FloorToInt(p.X), iy = Mathf.FloorToInt(p.Y), iz = Mathf.FloorToInt(p.Z);
        float fx = p.X - ix, fy = p.Y - iy, fz = p.Z - iz;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float Plane(int z) => Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, z, part), Hash(ix + 1, iy, z, part), fx), Mathf.Lerp(Hash(ix, iy + 1, z, part), Hash(ix + 1, iy + 1, z, part), fx), fy);
        return Mathf.Lerp(Plane(iz), Plane(iz + 1), fz);
    }

    float Fbm(Vector3 p, int part, int octaves)
    {
        float a = 0.5f, s = 0, all = 0;
        for (int i = 0; i < octaves; i++) { s += a * Noise(p, part); all += a; p = new Vector3(1.6f * p.X - 1.2f * p.Y, 1.2f * p.X + 1.6f * p.Y, 2 * p.Z) + Vector3.One * 3.1f; a *= 0.5f; }
        return s / all;
    }

    float Ridge(Vector3 p, int part)
    {
        float a = 0.55f, s = 0, all = 0, keep = 1;
        for (int i = 0; i < 4; i++)
        {
            float r = 1 - Math.Abs(Noise(p, part + i) * 2 - 1);
            r *= r; s += a * r * keep; all += a; keep = Math.Clamp(r * 1.6f, 0, 1);
            p = new Vector3(1.6f * p.X - 1.2f * p.Y, 1.2f * p.X + 1.6f * p.Y, 2 * p.Z) + Vector3.One * 7.3f; a *= 0.5f;
        }
        return Math.Clamp(s / all * 1.25f, 0, 1);
    }
}
