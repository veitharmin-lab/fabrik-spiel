using System;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Malt das Gelände der ganzen Region als ein Bild. Dieselben Farben, Ränder und Flecken wie gelaende.gdshader, nur ohne die feinen
/// Einzelheiten, die von so weit oben ohnehin verschwimmen. So passt es beim Rauszoomen genau über die Fabrikansicht.
/// </summary>
public sealed class RegionGround
{
    readonly World _w;
    readonly LandStyle _style;
    readonly int _width, _height;
    readonly float[] _water, _rock, _road, _forest, _ore; // 1 = gehört dazu
    readonly float[] _inRock, _inWater;
    readonly bool[] _byRock; // selbst oder ein Nachbarfeld, alle anderen Felder überspringen die teure Rechnung
    readonly ItemType[] _byOre; // ebenso, welcher Rohstoff dort liegt
    readonly byte[] _noise;
    const int NoiseSize = 512;

    readonly Vector3 _ground, _patches, _forestFloor, _earth, _way, _shore, _lake, _stone, _wall;
    readonly float _patchShare, _dunes, _shoreWidth, _moss;

    RegionGround(World w, LandStyle style)
    {
        (_w, _style, _width, _height) = (w, style, w.Width, w.Height);
        var cells = new Terrain[_width * _height];
        for (int i = 0; i < cells.Length; i++) cells[i] = w.TerrainAt(i % _width, i / _width);
        float[] Where(Func<Terrain, bool> fits) => Array.ConvertAll(cells, t => fits(t) ? 1f : 0);
        _water = Where(t => t is Terrain.Water or Terrain.Bridge);
        _rock = Where(t => t == Terrain.Rock);
        _road = Where(t => t is Terrain.Road or Terrain.Bridge);
        _forest = Where(t => t == Terrain.Forest);
        _ore = new float[cells.Length]; _byOre = new ItemType[cells.Length];
        for (int i = 0; i < cells.Length; i++) _ore[i] = w.OreAt(i % _width, i / _width) != ItemType.None ? 1 : 0;
        for (int i = 0; i < cells.Length; i++) if (_ore[i] > 0) Around(i, n => _byOre[n] = w.OreAt(i % _width, i / _width)); // zwischen zwei Feldern ist immer Platz
        _byRock = new bool[cells.Length];
        for (int i = 0; i < cells.Length; i++) if (_rock[i] > 0) Around(i, n => _byRock[n] = true);
        _inRock = style.Distance(cells, t => t != Terrain.Rock);
        _inWater = style.Distance(cells, t => t is not (Terrain.Water or Terrain.Bridge));
        var noise = Atlas.ReadImage("rauschen.png");
        noise.Convert(Image.Format.Rgba8);
        _noise = noise.GetData();
        (_ground, _patches, _forestFloor, _earth, _way) = (style.Paint("boden"), style.Paint("flecken"), style.Paint("waldboden"), style.Paint("erde"), style.Paint("weg"));
        (_shore, _lake, _stone, _wall) = (style.Paint("ufer"), style.Paint("wasser"), style.Paint("fels"), style.Paint("fels_wand"));
        (_patchShare, _dunes, _shoreWidth, _moss) = (style.Number("flecken_anteil"), style.Number("duenen"), style.Number("ufer_breite"), style.Number("fels_bewuchs"));
    }

    /// <summary>Dauert auf einer großen Karte etwa zwei Sekunden, gehört deshalb in den Hintergrund. Liest nur, was sich nie ändert.</summary>
    public static RegionCanvas Paint(World w, LandStyle style, RegionCanvas.Shrinker shrink)
    {
        var picture = new RegionCanvas(Mathf.CeilToInt(w.Width * WorldView.TileW / RegionCanvas.Dot), Mathf.CeilToInt(w.Height * WorldView.TileH / RegionCanvas.Dot));
        var land = new RegionGround(w, style);
        // Zwei Kerne bleiben frei, das Spiel läuft ja schon
        Parallel.For(0, picture.Height, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2) }, y =>
        {
            for (int x = 0; x < picture.Width; x++)
            {
                var c = land.At(x, y);
                int i = (y * picture.Width + x) * 4;
                (picture.Rgba[i], picture.Rgba[i + 1], picture.Rgba[i + 2], picture.Rgba[i + 3]) = (Byte(c.X), Byte(c.Y), Byte(c.Z), 255);
            }
        });
        land.Grow(picture, shrink);
        return picture;
    }

    void Around(int i, Action<int> set)
    {
        int x = i % _width, y = i / _width;
        for (int ny = Math.Max(0, y - 2); ny <= Math.Min(_height - 1, y + 2); ny++)
            for (int nx = Math.Max(0, x - 2); nx <= Math.Min(_width - 1, x + 2); nx++) set(ny * _width + nx);
    }

    static byte Byte(float v) => (byte)(Math.Clamp(Mathf.Floor(v * 40 + 0.5f) / 40, 0, 1) * 255 + 0.5f);

    void Grow(RegionCanvas picture, RegionCanvas.Shrinker shrink)
    {
        foreach (bool body in new[] { false, true })
            for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                {
                    if (_style.PlantedAt(x, y) is not (>= 0 and var tree)) continue;
                    if ((body ? _style.Trees[tree] : _style.TreeShadows[tree]) is { } s)
                        picture.Put(shrink.Of(s), LandStyle.FootOf(x, y) * new Vector2(WorldView.TileW, WorldView.TileH));
                }
    }

    // ---- Ein Bildpunkt, Reihenfolge wie im Shader ----

    Vector3 At(int px, int py)
    {
        float x = (px + 0.5f) * RegionCanvas.Dot / WorldView.TileW, y = (py + 0.5f) * RegionCanvas.Dot / WorldView.TileH;
        var (r, green) = Rough(x, y);
        float ragged = (r - 0.5f) * 0.46f + (green - 0.5f) * 0.18f;
        float m = Fbm(x * 1.3f + 7, y * 1.3f + 7);
        var g = _ground;
        if (_patchShare > 0 && Fbm(x * 0.21f + 31, y * 0.21f + 31) * 0.72f + m * 0.28f >= 1 - _patchShare) g = _patches;
        float f = Smooth(0.35f, 0.65f, Fbm(x * 0.33f, y * 0.33f));
        g *= new Vector3(0.94f, 0.97f, 0.96f).Lerp(new Vector3(1.05f, 1.035f, 1), f) * (m >= 0.55f ? 1.03f : 0.96f);
        if (_dunes > 0)
        {
            float zone = Smooth(0.38f, 0.60f, Fbm(x * 0.12f + 50, y * 0.12f + 50));
            float wave = Fract(x * 0.10f + y * 0.34f + Noise(x * 0.17f, y * 0.17f) * 2.6f + (m - 0.5f) * 0.10f);
            g *= 1 + _dunes * zone * (wave < 0.10f ? -0.12f : wave < 0.42f ? 0.085f * (1 - (wave - 0.10f) / 0.32f) : 0);
        }
        float wood = Cover(_forest, x, y) + ragged;
        if (wood > 0.5f) g = g.Lerp(_forestFloor, 0.88f);
        else if (wood > 0.40f) g *= 0.93f;
        if (Cover(_road, x, y) + ragged > 0.5f) g = _way * (0.95f + 0.10f * m);

        float near = Ore(x, y), edge = near + (m - 0.5f) * 0.5f;
        if (near >= 0.02f && edge >= 0.42f) g = OreColor(_byOre[CellOf(x, y)]) * (0.86f + 0.28f * m) * (_byOre[CellOf(x, y)] == ItemType.Oil && Noise(x * 0.55f, y * 1.1f) > 0.56f ? 0.38f : 1); // schwarze Lachen, wie von nahem
        else if (near >= 0.02f && edge >= 0.20f) g = _earth * (0.9f + 0.2f * m);

        float wetRaw = Cover(_water, x, y), wet = wetRaw + ragged;
        if (wet > 0.5f)
        {
            float deep = Math.Clamp(Cover(_inWater, x, y) * 0.30f + (r - 0.5f) * 0.35f, 0, 1);
            g = _lake * (deep < 0.30f ? 1.22f : deep < 0.62f ? 1.07f : 0.93f);
        }
        else if (wetRaw > 0.02f && wet > 0.5f - _shoreWidth) g = _shore * (0.96f + 0.08f * m);

        g = Rocks(x, y, r, green, g);
        return g * new Vector3(1.155f, 1.10f, 0.99f);
    }

    /// <summary>Felsstufe 0 bis 3.</summary>
    int Tier(float x, float y)
    {
        var (r, g) = Rough(x, y);
        if (Cover(_rock, x, y) + (r - 0.5f) * 0.46f + (g - 0.5f) * 0.18f < 0.5f) return 0;
        float t = Cover(_inRock, x, y) + (r - 0.5f) * 1.7f;
        return t > 4.6f ? 3 : t > 2.3f ? 2 : 1;
    }

    Vector3 Rocks(float x, float y, float r, float green, Vector3 g)
    {
        const float dx = RegionCanvas.Dot / WorldView.TileW, dy = RegionCanvas.Dot / WorldView.TileH;
        if (!_byRock[CellOf(x, y)]) return g; // weit weg vom Fels gibt es weder Stein noch Schatten
        int s = Tier(x, y);
        bool shade = Tier(x - dx, y + dy) > s || Tier(x - 2 * dx, y + dy) > s; // Licht kommt von links vorn
        var dark = new Vector3(0.70f, 0.73f, 0.82f);
        if (s == 0) return shade ? g * dark : g;
        Vector3 c;
        if (Tier(x, y + dy) < s) c = _wall * 0.86f;
        else if (Tier(x, y + 2 * dy) < s) c = _wall * 1.06f;
        else
        {
            c = _stone * (0.94f + 0.06f * s) * (0.94f + 0.12f * r);
            if (r + green * 0.35f > 1.30f - _moss) c = g * 0.97f;
            if (Tier(x, y - dy) < s || Tier(x - dx, y) < s) c = _stone * 1.12f;
        }
        return shade ? c * dark : c;
    }

    /// <summary>Boden und Brocken zusammen.</summary>
    static Vector3 OreColor(ItemType ore) => ore switch { ItemType.IronOre => new(0.355f, 0.285f, 0.25f), ItemType.CopperOre => new(0.29f, 0.345f, 0.315f), ItemType.Lithium => new(0.50f, 0.49f, 0.49f), ItemType.Quartz => new(0.57f, 0.545f, 0.485f), ItemType.Oil => new(0.265f, 0.225f, 0.18f), _ => new(0.235f, 0.24f, 0.25f) };

    float Ore(float x, float y)
    {
        if (_byOre[CellOf(x, y)] == ItemType.None) return 0;
        float near = 0;
        for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) near += Cover(_ore, x + i * 0.55f, y + j * 0.55f) * (i == 0 && j == 0 ? 0.28f : 0.09f);
        return near;
    }

    // ---- Abtasten ----

    int CellOf(float x, float y) => Math.Min((int)y, _height - 1) * _width + Math.Min((int)x, _width - 1);

    /// <summary>Weich zwischen den Feldmitten, wie die Grafikkarte es macht.</summary>
    float Cover(float[] map, float x, float y)
    {
        x -= 0.5f; y -= 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        int Cell(int cx, int cy) => Math.Clamp(cy, 0, _height - 1) * _width + Math.Clamp(cx, 0, _width - 1);
        return Mathf.Lerp(Mathf.Lerp(map[Cell(x0, y0)], map[Cell(x0 + 1, y0)], fx), Mathf.Lerp(map[Cell(x0, y0 + 1)], map[Cell(x0 + 1, y0 + 1)], fx), fy);
    }

    (float r, float g) Rough(float x, float y)
    {
        int bx = Mathf.FloorToInt(x * 32) & NoiseSize - 1, by = Mathf.FloorToInt(y * 25) & NoiseSize - 1, i = (by * NoiseSize + bx) * 4;
        return (_noise[i] / 255f, _noise[i + 1] / 255f);
    }

    static float Fract(float v) => v - MathF.Floor(v);
    static float Smooth(float a, float b, float v) { float t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    static float Hash(float x, float y)
    {
        float qx = Fract(x * 0.1031f), qy = Fract(y * 0.1031f), qz = qx;
        float d = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
        return Fract((qx + d + qy + d) * (qz + d));
    }

    static float Noise(float x, float y)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
    }

    static float Fbm(float x, float y)
    {
        float a = 0.5f, s = 0;
        for (int i = 0; i < 4; i++) // der fünfte Schritt des Shaders ist hier kleiner als ein Bildpunkt
        {
            s += a * Noise(x, y);
            (x, y) = (1.6f * x - 1.2f * y + 3.1f, 1.2f * x + 1.6f * y + 3.1f);
            a *= 0.5f;
        }
        return (s + a * 0.5f) / 0.97f;
    }
}
