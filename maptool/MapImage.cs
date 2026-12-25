using System.Buffers.Binary;
using System.IO.Compression;
using Fabrik.Sim;

/// <summary>Übersichtsbild einer Karte in den Farben des Spiels, ohne Zusatzpakete. Ein Feld ist 5 x 4 Bildpunkte.</summary>
static class MapImage
{
    const int PX = 5, PY = 4;
    /// <summary>Farben je Biom. Unbekannte Biome bekommen die der Wiese.</summary>
    sealed record Look(int Ground, int ForestFloor, int Bank, int Road, int RockTop, int RockWall, int[] Trees, double LooseTrees);
    static readonly Dictionary<string, Look> Looks = new()
    {
        ["wiese"] = new(0x76825f, 0x55664f, 0x9b9272, 0xa1947a, 0x94958f, 0x5f6163, [0x3c564c, 0x466048, 0x4f6749, 0x3a5049], 0.018),
        ["wueste"] = new(0xb5a27c, 0x8d8a62, 0x8a8a62, 0x8f8069, 0xa9886a, 0x74563f, [0x5d7049, 0x667650, 0x6d7a50, 0x566a49], 0.002),
        ["bergland"] = new(0x707a63, 0x4c5c4d, 0x8d8a78, 0x9b917e, 0x8b8f93, 0x51565c, [0x34494a, 0x3b5148, 0x39504f, 0x304546], 0.012),
    };
    static uint Hash(int x, int y, int k) { uint h = (uint)(x * 374761393 + y * 668265263 + k * 1274126177); h = (h ^ h >> 13) * 1274126177; return h ^ h >> 16; }
    static double H01(int x, int y, int k) => Hash(x, y, k) / 4294967296.0;
    static double Smooth(double x, double y, int k)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); double u = x - ix, v = y - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return (H01(ix, iy, k) * (1 - u) + H01(ix + 1, iy, k) * u) * (1 - v) + (H01(ix, iy + 1, k) * (1 - u) + H01(ix + 1, iy + 1, k) * u) * v;
    }

    /// <param name="layouts">Grundrisse der Städte. Ohne Angabe einfache Rechtecke, leere Liste: keine Städte</param>
    public static void Save(MapData m, string file, IReadOnlyList<CityLayout>? layouts = null)
    {
        var look = Looks.GetValueOrDefault(m.Biome.Id) ?? Looks["wiese"];
        int w = m.Width * PX, h = m.Height * PY;
        var img = new double[w * h * 3];
        void Set(int x, int y, int rgb, double f = 1)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = (y * w + x) * 3; img[i] = (rgb >> 16) * f; img[i + 1] = (rgb >> 8 & 255) * f; img[i + 2] = (rgb & 255) * f;
        }
        void Shade(int x, int y, double f)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = (y * w + x) * 3; img[i] *= f; img[i + 1] *= f; img[i + 2] *= f * 1.0 + (1 - f) * 0.12;
        }
        var kind = new Terrain[w * h];
        var bank = Distance(m, t => t is not (Terrain.Water or Terrain.Bridge));
        double Rough(int x, int y, int k) => Smooth(x / 7.0, y / 6.0, k) - 0.5 + (Smooth(x / 3.0, y / 3.0, k + 9) - 0.5) * 0.5;

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Feldgrenzen leicht verwackeln, damit keine Treppen zu sehen sind
                int cx = Math.Clamp((int)((x + 0.5) / PX + Rough(x, y, 1) * 1.1), 0, m.Width - 1), cy = Math.Clamp((int)((y + 0.5) / PY + Rough(x, y, 2) * 1.1), 0, m.Height - 1);
                var t = m[cx, cy];
                if (t is Terrain.Bridge || m[x / PX, y / PY] == Terrain.Bridge) t = m[x / PX, y / PY] == Terrain.Bridge ? Terrain.Bridge : Terrain.Water;
                kind[y * w + x] = t;
                double big = Smooth(x / 70.0, y / 60.0, 3), mid = Smooth(x / 14.0, y / 11.0, 4), fine = H01(x / 2, y / 2, 5);
                double g = 0.93 + 0.1 * Math.Round(big * 3) / 3 + 0.05 * Math.Round(mid * 2) / 2 + 0.03 * fine;
                switch (t)
                {
                    case Terrain.Water:
                        double deep = Math.Min(bank[cy * m.Width + cx], 4) / 4.0;
                        Set(x, y, 0x5c7884, 1.05 - deep * 0.22 + (fine > 0.9 && mid > 0.5 ? 0.07 : 0)); break;
                    case Terrain.Coal: Set(x, y, H01(x / 2, y / 2, 6) > 0.72 ? 0x23262e : 0x45474a, 0.95 + 0.15 * mid); break;
                    case Terrain.Road: Set(x, y, look.Road, 0.95 + 0.08 * fine); break;
                    case Terrain.Bridge: Set(x, y, 0x9a7f5c, (m[x / PX, y / PY] == Terrain.Bridge && (x + y) % 3 == 0) ? 0.82 : 1.02); break;
                    case Terrain.Forest: Set(x, y, look.ForestFloor, g * 0.95); break;
                    default:
                        if (m.Biome.Id == "wueste") // flache Dünen, Licht von links
                        {
                            double wave = (x * 0.35 + y + Smooth(x / 60.0, y / 40.0, 14) * 90) / 21; wave -= Math.Floor(wave);
                            g += (wave < 0.12 ? -0.07 : wave < 0.3 ? 0.04 : 0) * Math.Clamp(big * 2 - 0.5, 0, 1);
                        }
                        Set(x, y, look.Ground, g); break;
                }
            }

        // Säume: heller Uferstreifen am Wasser, Erde um die Kohle
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                var t = kind[y * w + x];
                if (t is not (Terrain.Meadow or Terrain.Forest)) continue;
                bool water = false, coal = false;
                for (int oy = -2; oy <= 2; oy++) for (int ox = -2; ox <= 2; ox++)
                {
                    int nx = x + ox, ny = y + oy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    water |= kind[ny * w + nx] == Terrain.Water; coal |= kind[ny * w + nx] == Terrain.Coal;
                }
                if (water) Set(x, y, look.Bank); else if (coal) Set(x, y, 0x84755c);
            }

        // Felsen: Oberseite angehoben, vorn eine dunkle Wand
        const int rise = 7;
        bool Rock(int x, int y) => x >= 0 && y >= 0 && x < w && y < h + rise && kind[Math.Min(y, h - 1) * w + x] == Terrain.Rock;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (!Rock(x, y) && (Rock(x - 4, y - 1) || Rock(x - 8, y - 3))) Shade(x, y, 0.74);
        for (int y = 0; y < h + rise; y++) for (int x = 0; x < w; x++)
        {
            if (Rock(x, y)) Set(x, y, look.RockWall, 0.72 + 0.16 * H01(x / 2, 0, 7));
            if (!Rock(x, y)) continue;
            int ty = y - rise;
            bool rim = !Rock(x - 1, y) || !Rock(x, y - 1);
            Set(x, ty, look.RockTop, (rim ? 1.14 : 0.92 + 0.12 * Smooth(x / 6.0, y / 4.0, 8)) - (H01(x / 3, y / 2, 9) > 0.86 ? 0.13 : 0));
        }

        // Breite Felsen bekommen in der Mitte eine zweite, höhere Stufe
        var inside = Distance(m, t => t != Terrain.Rock);
        bool High(int x, int y) => x >= 0 && y >= 0 && x < w && y < h + rise &&
            inside[Math.Clamp((int)(Math.Min(y, h - 1) / (double)PY + Rough(x, y, 2) * 2), 0, m.Height - 1) * m.Width + Math.Clamp((int)(x / (double)PX + Rough(x, y, 1) * 2), 0, m.Width - 1)] is >= 4 and < 99;
        for (int y = 0; y < h + rise; y++) for (int x = 0; x < w; x++)
        {
            if (!High(x, y)) continue;
            Set(x, y - rise, look.RockWall, 0.95 + 0.16 * H01(x / 2, 1, 7));
            bool rim = !High(x - 1, y) || !High(x, y - 1);
            Set(x, y - rise * 2, look.RockTop, (rim ? 1.24 : 1.04 + 0.12 * Smooth(x / 6.0, y / 4.0, 8)) - (H01(x / 3, y / 2, 9) > 0.86 ? 0.1 : 0));
        }

        // Städte, dann Bäume von hinten nach vorn
        foreach (var l in layouts ?? [])
        {
            for (int y = 0; y < l.Height * PY; y++) for (int x = 0; x < l.Width * PX; x++)
                switch (l.Ground[y / PY * l.Width + x / PX])
                {
                    case CityGround.Street: Set(l.X * PX + x, l.Y * PY + y, 0x8d8a84); break;
                    case CityGround.Square: Set(l.X * PX + x, l.Y * PY + y, 0xb0a894); break;
                    case CityGround.Yard: Set(l.X * PX + x, l.Y * PY + y, 0x85888a); break;
                    case CityGround.Garden: Set(l.X * PX + x, l.Y * PY + y, 0x6f8a55); break;
                }
            foreach (var b in l.Lots.OrderBy(b => b.Y))
            {
                int roof = b.Kind switch
                {
                    "werkhalle" => 0x6f7a80, "ofen" => 0x84574f, "tank" => 0xa9aaa4, "rechenhalle" => 0xc3c7c6, "kuehlung" => 0x6c8794, "buero" => 0x51606b,
                    "villa" or "hotel" => 0xb08a5c, "kurhaus" or "rathaus" => 0x5c7a68, _ => (b.Variant % 3) switch { 0 => 0x8a5550, 1 => 0x5a636b, _ => 0x7a5a50 },
                };
                int bx = (l.X + b.X) * PX, by = (l.Y + b.Y) * PY;
                for (int y = 0; y < b.H * PY; y++) for (int x = 0; x < b.W * PX; x++)
                    if (x < b.W * PX - (b.W == 1 ? 1 : 0)) Set(bx + x, by + y, y < b.H * PY - 1 ? roof : 0x3d3a3c, y == 0 ? 1.18 : 1);
            }
            foreach (var s in l.Sockets) for (int y = 0; y < PY; y++) for (int x = 0; x < PX; x++) Set((l.X + s.X) * PX + x, (l.Y + s.Y) * PY + y, x is 2 && y < 2 ? 0xd9d6cc : 0x587080);
        }
        foreach (var (cx, cy, size) in layouts == null ? m.Cities : [])
        {
            int x0 = cx * PX, y0 = cy * PY, cw = size * PX, ch = size * PY, lots = size - 2;
            for (int y = 0; y < ch; y++) for (int x = 0; x < cw + 5; x++) if (x < cw) Set(x0 + x, y0 + y, 0x8f928f); else Shade(x0 + x, y0 + y + 2, 0.75);
            int[] roofs = { 0x8a5550, 0x515a62, 0x765250, 0x655a55 };
            for (int b = 0; b < lots * lots; b++)
            {
                int hx = x0 + 2 + b % lots * (cw - 3) / lots, hy = y0 + 1 + b / lots * (ch - 2) / lots;
                for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++) Set(hx + x, hy + y, y < 3 ? roofs[Hash(b, cx, 3) % 4] : 0x3d3a3c, y == 0 ? 1.2 : 1);
                if (Hash(b, cy, 4) % 2 == 0) Set(hx + 1 + (int)(Hash(b, 1, 1) % 3), hy + 3, 0xf0c878);
            }
        }
        for (int cy = 0; cy < m.Height; cy++) for (int cx = 0; cx < m.Width; cx++)
        {
            var t = m[cx, cy];
            double chance = t == Terrain.Forest ? 0.72 : t == Terrain.Meadow && !(layouts == null ? m.InCity(cx, cy) : layouts.Any(l => l.Occupies(cx, cy))) && !(cx >= m.Start.X - 1 && cx < m.Start.X + 4 && cy >= m.Start.Y - 1 && cy < m.Start.Y + 4) ? look.LooseTrees : 0;
            if (H01(cx, cy, 10) >= chance) continue;
            int x = cx * PX + 1 + (int)(H01(cx, cy, 11) * 4), y = cy * PY + 1 + (int)(H01(cx, cy, 12) * 3), tone = (int)(Hash(cx, cy, 13) % 4);
            int col = look.Trees[tone];
            if (m.Biome.Id == "wueste") tone |= 1; // keine Nadelbäume
            for (int s = 1; s < 6; s++) Shade(x + s, y, 0.78);
            for (int oy = -6; oy <= 0; oy++)
            {
                int half = tone % 2 == 0 ? (oy + 7) / 2 : oy is -6 or 0 ? 1 : 3; // Nadelbaum spitz, Laubbaum rund
                if (tone % 2 != 0 && oy == -6) continue;
                for (int ox = -half; ox <= half; ox++) Set(x + ox, y + oy, col, (ox < 0 ? 1.16 : 0.92) * (oy == 0 ? 0.72 : 1));
            }
        }
        Write(file, w, h, img);
    }

    static int[] Distance(MapData m, Func<Terrain, bool> source)
    {
        var d = new int[m.Cells.Length]; Array.Fill(d, 99); var q = new Queue<int>();
        for (int i = 0; i < d.Length; i++) if (source(m.Cells[i])) { d[i] = 0; q.Enqueue(i); }
        while (q.TryDequeue(out int i))
            foreach (var (ox, oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int x = i % m.Width + ox, y = i / m.Width + oy;
                if (m.InBounds(x, y) && d[y * m.Width + x] > d[i] + 1) { d[y * m.Width + x] = d[i] + 1; q.Enqueue(y * m.Width + x); }
            }
        return d;
    }

    static void Write(string file, int w, int h, double[] img)
    {
        var raw = new byte[(w * 3 + 1) * h];
        for (int y = 0; y < h; y++) for (int i = 0; i < w * 3; i++) raw[y * (w * 3 + 1) + 1 + i] = (byte)Math.Clamp(img[y * w * 3 + i], 0, 255);
        using var data = new MemoryStream();
        using (var z = new ZLibStream(data, CompressionLevel.Optimal, true)) z.Write(raw);
        using var f = File.Create(file);
        f.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var head = new byte[13]; BinaryPrimitives.WriteInt32BigEndian(head, w); BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), h); head[8] = 8; head[9] = 2;
        Chunk("IHDR", head); Chunk("IDAT", data.ToArray()); Chunk("IEND", []);
        void Chunk(string name, byte[] body)
        {
            var all = new byte[body.Length + 12]; BinaryPrimitives.WriteInt32BigEndian(all, body.Length);
            for (int i = 0; i < 4; i++) all[4 + i] = (byte)name[i];
            body.CopyTo(all, 8);
            uint c = uint.MaxValue;
            foreach (byte b in all.AsSpan(4, body.Length + 4)) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; }
            BinaryPrimitives.WriteUInt32BigEndian(all.AsSpan(body.Length + 8), ~c); f.Write(all);
        }
    }
}
