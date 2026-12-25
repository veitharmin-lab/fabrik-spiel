using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Wie das Gelände einer Welt aussieht. Farben und Bildlisten kommen aus pixel/biome.json, ein neues Biom braucht dort nur einen Eintrag.
/// Einmal beim Laden berechnet: welcher Baum wo steht und wie Brücken laufen.
/// </summary>
public sealed class LandStyle
{
    readonly World _w;
    readonly JsonElement _pictures;
    readonly JsonElement _colors;
    public readonly Sprite[] Trees, Plants, Stones, Reeds;
    public readonly Sprite?[] TreeShadows, StoneShadows;
    readonly float _plantShare, _stoneShare, _reedShare;
    readonly sbyte[] _tree;   // Nummer in Trees, -1 = keiner
    readonly bool[] _single;  // steht allein auf der Wiese und weicht Gebäuden
    readonly HashSet<(int, int)> _bridgeNs = new(); // Brückenfelder, die nach oben und unten laufen

    public LandStyle(World w)
    {
        _w = w;
        var all = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/biome.json")).RootElement;
        if (!all.TryGetProperty(w.BiomeId, out var mine)) mine = all.GetProperty(Biomes.Meadow.Id);
        _colors = mine.GetProperty("farben"); _pictures = mine.GetProperty("bilder");
        string[] forest = Names("wald"), edge = Names("waldrand"), single = Names("einzeln"), stones = Names("steine");
        string[] trees = [.. forest, .. edge, .. single];
        Trees = trees.Select(Atlas.Named).ToArray(); TreeShadows = trees.Select(n => Atlas.Find(n + "_schatten")).ToArray();
        Stones = stones.Select(Atlas.Named).ToArray(); StoneShadows = stones.Select(n => Atlas.Find(n + "_schatten")).ToArray();
        Plants = Names("bewuchs").Select(Atlas.Named).ToArray(); Reeds = Names("wasserrand").Select(Atlas.Named).ToArray();
        (_plantShare, _stoneShare, _reedShare) = (Share("bewuchs"), Share("steine"), Share("wasserrand"));
        float singles = Share("einzeln");

        _tree = new sbyte[w.Width * w.Height]; _single = new bool[_tree.Length];
        for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int i = y * w.Width + x;
                _tree[i] = -1;
                var t = w.TerrainAt(x, y);
                if (t is not (Terrain.Meadow or Terrain.Forest)) continue;
                uint r = Hash(x, y); float a = r % 1000 / 1000f; int e = (int)(r >> 10);
                if (a < _reedShare && Near(x, y, Terrain.Water)) continue; // dort wächst Schilf
                if (t == Terrain.Forest)
                {
                    if (a >= 0.86f) continue;
                    bool low = Open(x, y - 1) || Open(x, y - 2); // dahinter könnte etwas stehen
                    _tree[i] = (sbyte)(low ? forest.Length + e % edge.Length : e % forest.Length);
                }
                else if (a > 1 - singles) { _tree[i] = (sbyte)(forest.Length + edge.Length + e % single.Length); _single[i] = true; }
            }
        FindBridges();
    }

    string[] Names(string list) => _pictures.GetProperty(list).EnumerateArray().Select(n => n.GetString()!).ToArray();
    float Share(string list) => _pictures.GetProperty(list + "_anteil").GetSingle();
    bool Open(int x, int y) => _w.TerrainAt(x, y) is Terrain.Meadow or Terrain.Road or Terrain.Bridge or Terrain.Coal or Terrain.Iron or Terrain.Copper or Terrain.Lithium or Terrain.Quartz or Terrain.Oil;
    public bool Near(int x, int y, Terrain t) => _w.InBounds(x - 1, y) && _w.TerrainAt(x - 1, y) == t || _w.InBounds(x + 1, y) && _w.TerrainAt(x + 1, y) == t
        || _w.InBounds(x, y - 1) && _w.TerrainAt(x, y - 1) == t || _w.InBounds(x, y + 1) && _w.TerrainAt(x, y + 1) == t;

    /// <summary>Wie Shapes.Hash, einmal mehr gemischt, sonst sieht man bei Bäumen Reihen.</summary>
    public static uint Hash(int x, int y)
    {
        uint h = unchecked(Shapes.Hash(x, y) * 0x2c1b3c6d);
        return h ^ h >> 12;
    }

    /// <summary>Baum auf diesem Feld oder -1. Einzelne weichen, sobald auf ihrem Feld oder dahinter gebaut ist, damit sie nie einen Anschluss verdecken.</summary>
    public int TreeAt(int x, int y)
    {
        int i = y * _w.Width + x, tree = _tree[i];
        if (tree < 0) return -1;
        if (!_single[i]) return tree;
        for (int cy = y - 2; cy <= y; cy++)
            for (int cx = x - 1; cx <= x + 1; cx++)
                if (_w.InBounds(cx, cy) && (!WorldView.IsFree(_w, cx, cy) || _w.OreAt(cx, cy) != ItemType.None)) return -1;
        return tree;
    }

    /// <summary>Baum, der hier ohne alles Gebaute stünde, oder -1.</summary>
    internal int PlantedAt(int x, int y) => _tree[y * _w.Width + x];

    /// <summary>Fußpunkt in Feldern. Jede zweite Zeile ist versetzt, sonst stünde der Wald in Spalten.</summary>
    public static Vector2 FootOf(int x, int y)
    {
        uint r = Hash(x, y);
        return new Vector2(x + 0.18f + (r >> 14) % 16 / 40f + (y % 2 == 0 ? 0 : 0.25f), y + 0.42f + (r >> 18) % 16 / 32f);
    }

    // ---- Boden ----

    public ShaderMaterial Material()
    {
        int w = _w.Width, h = _w.Height;
        byte[] land = new byte[w * h * 4], depth = new byte[w * h * 3], ores = new byte[w * h * 4], more = new byte[w * h * 4];
        var cells = new Terrain[w * h];
        for (int i = 0; i < cells.Length; i++) cells[i] = _w.TerrainAt(i % w, i / w);
        float[] inRock = Distance(cells, t => t != Terrain.Rock), inWater = Distance(cells, t => t is not (Terrain.Water or Terrain.Bridge)), toRock = Distance(cells, t => t == Terrain.Rock);
        for (int i = 0; i < cells.Length; i++)
        {
            var t = cells[i];
            if (t is Terrain.Water or Terrain.Bridge) land[i * 4] = 255;
            if (t == Terrain.Rock) land[i * 4 + 1] = 255;
            if (t is Terrain.Road or Terrain.Bridge) land[i * 4 + 2] = 255;
            if (t == Terrain.Forest) land[i * 4 + 3] = 255;
            if (_w.OreAt(i % w, i / w) switch { ItemType.Coal => 0, ItemType.IronOre => 1, ItemType.CopperOre => 2, ItemType.Lithium => 3, _ => -1 } is >= 0 and var ore) ores[i * 4 + ore] = 255;
            if (_w.OreAt(i % w, i / w) switch { ItemType.Quartz => 0, ItemType.Oil => 1, _ => -1 } is >= 0 and var other) more[i * 4 + other] = 255;
            (depth[i * 3], depth[i * 3 + 1], depth[i * 3 + 2]) = (Eighth(inRock[i]), Eighth(inWater[i]), Eighth(toRock[i]));
        }
        foreach (var c in _w.Cities) // der Weg läuft unter dem ersten Stück Stadtstraße weiter
            for (int y = c.Y; y < c.Y + c.Layout.Height; y++)
                for (int x = c.X; x < c.X + c.Layout.Width; x++) if (CityGrounds.MeetsRoad(_w, c, x, y)) land[(y * w + x) * 4 + 2] = 255;

        var mat = new ShaderMaterial { Shader = Atlas.GroundShader() };
        void Map(string name, Image.Format format, byte[] data) => mat.SetShaderParameter(name, ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, format, data)));
        Map("gelaende", Image.Format.Rgba8, land); Map("tiefe", Image.Format.Rgb8, depth); Map("erze", Image.Format.Rgba8, ores); Map("erze2", Image.Format.Rgba8, more);
        mat.SetShaderParameter("rauschen", Atlas.Noise());
        mat.SetShaderParameter("karte", new Vector2(w, h));
        foreach (var c in _colors.EnumerateObject())
            mat.SetShaderParameter(c.Name, c.Value.ValueKind == JsonValueKind.Array ? new Vector3(c.Value[0].GetSingle(), c.Value[1].GetSingle(), c.Value[2].GetSingle()) : c.Value.GetSingle());
        return mat;
    }

    /// <summary>Farbe oder Zahl aus biome.json, für die Regionsansicht.</summary>
    internal Vector3 Paint(string name) { var c = _colors.GetProperty(name); return new(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()); }
    internal float Number(string name) => _colors.GetProperty(name).GetSingle();

    static byte Eighth(float cells) => (byte)(Math.Min(cells / 8, 1) * 255);

    /// <summary>Abstand zum nächsten passenden Feld, schräge Schritte zählen 1,414.</summary>
    internal float[] Distance(Terrain[] cells, Func<Terrain, bool> zero)
    {
        int w = _w.Width, h = _w.Height;
        var d = new float[cells.Length];
        for (int i = 0; i < d.Length; i++) d[i] = zero(cells[i]) ? 0 : 99;
        foreach (int e in new[] { -1, 1 }) // einmal von oben, einmal von unten
            for (int n = 0; n < d.Length; n++)
            {
                int i = e < 0 ? n : d.Length - 1 - n, x = i % w, y = i / w;
                float v = d[i];
                if (x + e >= 0 && x + e < w) v = Math.Min(v, d[i + e] + 1);
                if (y + e >= 0 && y + e < h)
                {
                    int row = i + e * w;
                    v = Math.Min(v, d[row] + 1);
                    if (x > 0) v = Math.Min(v, d[row - 1] + 1.414f);
                    if (x < w - 1) v = Math.Min(v, d[row + 1] + 1.414f);
                }
                d[i] = v;
            }
        return d;
    }

    // ---- Brücken ----

    static readonly Dir[] Sides = { Dir.East, Dir.South, Dir.West, Dir.North };
    public static string Letter(Dir d) => d switch { Dir.East => "E", Dir.South => "S", Dir.West => "W", _ => "N" };

    /// <summary>Zusammenhängende Brückenfelder laufen in die Richtung, in der mehr Weg anschließt.</summary>
    void FindBridges()
    {
        var seen = new HashSet<(int, int)>();
        for (int y = 0; y < _w.Height; y++)
            for (int x = 0; x < _w.Width; x++)
            {
                if (_w.TerrainAt(x, y) != Terrain.Bridge || !seen.Add((x, y))) continue;
                var part = new List<(int x, int y)> { (x, y) };
                int across = 0, along = 0;
                for (int i = 0; i < part.Count; i++)
                    foreach (var d in Sides)
                    {
                        int nx = part[i].x + d.Dx(), ny = part[i].y + d.Dy();
                        var t = _w.TerrainAt(nx, ny);
                        if (t == Terrain.Bridge && seen.Add((nx, ny))) part.Add((nx, ny));
                        if (t == Terrain.Road) { if (d.Dx() != 0) across++; else along++; }
                    }
                if (along > across) foreach (var c in part) _bridgeNs.Add(c);
            }
    }

    static void At(CanvasItem on, string name, Vector2 o) { if (Atlas.Find(name) is { } s) Atlas.Draw(on, s, o, Colors.White); }

    public void DrawBridge(CanvasItem on, int x, int y, Vector2 o)
    {
        bool ns = _bridgeNs.Contains((x, y));
        string way = ns ? "NS" : "EW";
        At(on, $"bruecke_{way}_{Hash(x, y) % 3}", o);
        foreach (var d in Sides)
        {
            var next = _w.TerrainAt(x + d.Dx(), y + d.Dy());
            if (next == Terrain.Bridge) continue;
            if ((d.Dy() != 0) == ns) { if (next != Terrain.Water) At(on, $"bruecke_ende_{Letter(d)}", o); }
            else if (next == Terrain.Water) { At(on, $"bruecke_{way}_rand_{Letter(d)}_schatten", o); At(on, $"bruecke_{way}_rand_{Letter(d)}", o); }
        }
    }

    /// <summary>Gras, Steine und Schilf, flach auf dem Boden.</summary>
    public void DrawGrowth(CanvasItem on, int x, int y, Vector2 o)
    {
        var t = _w.TerrainAt(x, y);
        if (t is not (Terrain.Meadow or Terrain.Forest)) return;
        uint r = Hash(x, y); float a = r % 1000 / 1000f; int e = (int)(r >> 10);
        if (a < _reedShare && Near(x, y, Terrain.Water)) { Atlas.Draw(on, Reeds[e % Reeds.Length], o, Colors.White); return; }
        if (t == Terrain.Forest) return;
        if (a < _plantShare) Atlas.Draw(on, Plants[e % Plants.Length], o, Colors.White);
        else if (a < _plantShare + _stoneShare * (Near(x, y, Terrain.Rock) ? 6 : 1))
        {
            int i = e % Stones.Length;
            if (StoneShadows[i] is { } shadow) Atlas.Draw(on, shadow, o, Colors.White);
            Atlas.Draw(on, Stones[i], o, Colors.White);
        }
    }
}
