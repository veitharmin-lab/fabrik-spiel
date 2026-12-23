namespace Fabrik.Sim;

/// <summary>
/// Baut aus Seed und Biom eine Karte. Reihenfolge: erste Stadt, Fluss, weitere Städte, Seen, Kohle, Felsen, Straßen, Wald, Schneisen,
/// am Ende die Garantien. Die Karte entsteht in einem Durchgang und ist durch ihre Bauweise spielbar: Findet der Zufall keinen Platz,
/// nimmt eine feste Suche den ersten passenden, und was danach noch fehlt, bessert der Generator an Ort und Stelle aus.
/// MapCheck kontrolliert das nur in der Entwicklung, im Spiel läuft keine Prüfung.
/// </summary>
public sealed class MapGenerator
{
    /// <summary>Erhöhen, sobald derselbe Seed eine andere Karte ergibt. Gehört in den Spielstand.</summary>
    public const int Version = 4;

    readonly MapSettings _s;
    readonly MapData _m;
    readonly Rng _rng;
    readonly Noise _shape, _detail, _forest;
    readonly Biome _b;
    readonly int[] _hills;
    readonly int W, H;

    /// <param name="biome">Ohne Angabe teilt der Seed eins zu.</param>
    public static MapData Generate(int seed, Biome? biome = null, MapSettings? settings = null)
    {
        settings ??= new MapSettings();
        biome ??= Biomes.Random(seed);
        var g = new MapGenerator(seed, biome, settings);
        g.Build();
        return g._m;
    }

    /// <summary>Macht aus einem Wort eine Seed-Zahl. Eine eingegebene Zahl bleibt, wie sie ist.</summary>
    public static int SeedFromText(string text)
    {
        text = text.Trim();
        if (int.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out int n)) return n;
        uint h = 2166136261;
        foreach (char c in text.ToUpperInvariant()) h = (h ^ c) * 16777619;
        return (int)(h & 0x7FFFFFFF);
    }

    MapGenerator(int seed, Biome biome, MapSettings s)
    {
        _s = s; _b = biome; W = s.Width; H = s.Height;
        _rng = new Rng(Rng.Mix(Rng.Mix((uint)seed)));
        _shape = new Noise(_rng.Next()); _detail = new Noise(_rng.Next()); _forest = new Noise(_rng.Next());
        _hills = new int[W * H];
        _m = new MapData(W, H, seed, biome);
    }

    void Build()
    {
        PlaceFirstCity();
        if (_rng.Unit() < _b.RiverChance) CarveRiver();
        PlaceMoreCities();
        for (int i = PerArea(_rng.Int(_b.Lakes)); i > 0; i--) PlaceLake();
        FloodStrips();
        PlaceCoal();
        if (_b.Mountains > 0) RaiseMountains();
        PlaceRidges();
        Smooth();
        BuildRoads();
        CutDetours();
        FillUpCoal();
        GrowForest();
        ClearCableRoutes();
        foreach (var c in _m.Cities) MakeRoom(c);
        ShortenCables();
        ClosePockets();
    }

    /// <summary>Anzahlen im Biom gelten für 256 x 256 Felder, größere Karten bekommen entsprechend mehr.</summary>
    int PerArea(int count) => (int)Math.Round(count * (W * H) / 65536.0);

    // ---- Stadt ----

    /// <summary>Abstand zum Rand der nächsten Stadt.</summary>
    double CityDistance(double x, double y)
    {
        double best = double.MaxValue;
        foreach (var c in _m.Cities) best = Math.Min(best, c.DistanceTo(x, y));
        return best;
    }

    void PlaceFirstCity()
    {
        int size = _s.CitySize(0), half = size / 2;
        _m.Cities.Add(new CitySite(W / 2 - half + _rng.Int(-W / 12, W / 12), H / 2 - half + _rng.Int(-H / 12, H / 12), size));
    }

    /// <summary>
    /// Jede weitere Stadt liegt trocken, mit Abstand zu allen anderen und weiter weg von der ersten als die davor.
    /// Die zweite und dritte bleiben in der Nähe, die übrigen verteilen sich über die Karte und bekommen ihre Nummer nach Entfernung.
    /// </summary>
    void PlaceMoreCities()
    {
        // Gerechnet wird mit dem größten Grundstück, dann passt an jeden Platz jede Stadt
        int half = Enumerable.Range(0, _s.Cities).Max(_s.CitySize) / 2, edge = _s.CityClearing + 6 + half;
        var home = _m.Cities[0];
        var spots = new List<(int X, int Y, double Away)>();
        for (int i = 1; i < _s.Cities; i++)
        {
            bool near = i <= _s.NearCities.Count;
            double max = near ? _s.NearCities[i - 1] : W + H, min = near ? spots.LastOrDefault().Away + 3 : spots.Take(_s.NearCities.Count).LastOrDefault().Away + 3;
            int reach = (int)Math.Min(max, W + H) + 2 * half + home.Size;
            bool found = false;
            for (int tries = 0; tries < 600 && !found; tries++)
            {
                int x = _rng.Int(Math.Max(edge, home.X - reach), Math.Min(W - 1 - edge, home.X + reach)), y = _rng.Int(Math.Max(edge, home.Y - reach), Math.Min(H - 1 - edge, home.Y + reach));
                double away = home.DistanceTo(x, y) - half;
                // Drei Felder Unterschied, damit die Reihenfolge auch mit verschieden großen Grundstücken eindeutig bleibt
                found = away >= Math.Max(min, _s.CitySpacing) && away <= max && spots.All(s => Math.Abs(s.Away - away) >= 3 && Apart(s.X, s.Y, x, y, half)) && Dry(x, y, half + _s.CityClearing + 2);
                if (found) spots.Add((x, y, away));
            }
            if (!found) { PackCities(); return; }
        }
        foreach (var (x, y, _) in spots.OrderBy(s => s.Away))
        {
            int size = _s.CitySize(_m.Cities.Count);
            _m.Cities.Add(new CitySite(x - size / 2, y - size / 2, size));
        }
    }

    /// <summary>Abstand von Rand zu Rand, wie bei CitySite.DistanceTo.</summary>
    bool Apart(int x0, int y0, int x1, int y1, int half) => new CitySite(x0 - half, y0 - half, 2 * half + 1).DistanceTo(x1, y1) - half >= _s.CitySpacing;

    /// <summary>
    /// Falls der Zufall keinen Platz fand: alle weiteren Städte neu setzen, jede auf den nächsten freien Platz. So passen sie
    /// am dichtesten und liegen von selbst der Reihe nach weiter weg. Steht dort Wasser, wird es zugeschüttet.
    /// </summary>
    void PackCities()
    {
        _m.Cities.RemoveRange(1, _m.Cities.Count - 1);
        double last = 0;
        for (int i = 1; i < _s.Cities; i++)
        {
            int size = _s.CitySize(i), edge = _s.CityClearing + 6, half = size / 2;
            CitySite? best = null; double bestAway = double.MaxValue;
            for (int y = edge; y <= H - edge - size; y += 2)
                for (int x = edge; x <= W - edge - size; x += 2)
                {
                    double away = _m.Cities[0].DistanceTo(x + half, y + half) - half;
                    if (away > last && away < bestAway && CityDistance(x + half, y + half) - half >= _s.CitySpacing) { best = new CitySite(x, y, size); bestAway = away; }
                }
            var site = best ?? throw new ArgumentException($"{_s.Cities} Städte passen nicht auf {W} x {H} Felder"); // falsche Einstellung, hängt nicht am Seed
            _m.Cities.Add(site); last = bestAway;
            Drain(site.X + half, site.Y + half, half + _s.CityClearing + 2);
        }
    }

    void Drain(int x, int y, int r)
    {
        for (int cy = y - r; cy <= y + r; cy++) for (int cx = x - r; cx <= x + r; cx++)
            if (_m.InBounds(cx, cy) && _m[cx, cy] == Terrain.Water) _m[cx, cy] = Terrain.Meadow;
    }

    // ---- Wasser ----

    void CarveRiver()
    {
        var (dx, dy) = _rng.Direction();
        double near = _rng.Int(_b.RiverDistance) + _m.Cities[0].Size / 2.0 + _b.RiverHalfWidth.Max;
        double px = _m.Cities[0].X + _m.Cities[0].Size / 2.0 - dy * near, py = _m.Cities[0].Y + _m.Cities[0].Size / 2.0 + dx * near;
        double phase = _rng.Range(0, 1000), length = W + H;

        double Bend(double t) => (_shape.Fbm(t, phase, 46, 2) - 0.5) * 78 + (_shape.Fbm(t, phase + 50, 15, 2) - 0.5) * 13;
        double atCity = Bend(0);
        for (double t = -length; t <= length; t += 0.4)
        {
            // An der Stadt fast gerade, weiter draußen in weiten Bögen
            double free = Math.Min(1, Math.Abs(t) / 45), off = (Bend(t) - atCity) * (0.25 + 0.75 * free);
            double x = px + dx * t - dy * off, y = py + dy * t + dx * off;
            double r = _b.RiverHalfWidth.Min + (_b.RiverHalfWidth.Max - _b.RiverHalfWidth.Min) * _detail.Fbm(t, phase, 24, 2);
            Stamp(x, y, r);
        }
    }

    void Stamp(double x, double y, double r)
    {
        for (int cy = (int)Math.Floor(y - r); cy <= y + r; cy++)
            for (int cx = (int)Math.Floor(x - r); cx <= x + r; cx++)
                if (_m.InBounds(cx, cy) && (cx - x) * (cx - x) + (cy - y) * (cy - y) <= r * r) SetWater(cx, cy);
    }

    void SetWater(int x, int y)
    {
        if (CityDistance(x, y) > _s.CityClearing) _m[x, y] = Terrain.Water;
    }

    void PlaceLake()
    {
        for (int tries = 0; tries < 60; tries++)
        {
            int r = _rng.Int(_b.LakeRadius), x = _rng.Int(0, W - 1), y = _rng.Int(0, H - 1);
            if (CityDistance(x, y) < r * 1.4 + _s.CityClearing + 8) continue;
            foreach (var (cx, cy) in Blob(x, y, r)) SetWater(cx, cy);
            return;
        }
    }

    /// <summary>Schmale Streifen zwischen einem See und dem Kartenrand gehören zum See. Sonst führte eine lange Brücke ins Nichts.</summary>
    void FloodStrips()
    {
        var land = Areas(Terrain.Water, out var sizes);
        for (int i = 0; i < land.Length; i++) if (land[i] >= 0 && sizes[land[i]] < 400) _m.Cells[i] = Terrain.Water;
    }

    /// <summary>Unregelmäßiger runder Fleck.</summary>
    IEnumerable<(int X, int Y)> Blob(int x, int y, double r)
    {
        foreach (var (cx, cy, d) in Around(x, y, r)) if (d < 1) yield return (cx, cy);
    }

    /// <summary>Felder um eine Mitte mit ihrem verzerrten Abstand, 1 ist der Rand des Flecks.</summary>
    IEnumerable<(int X, int Y, double D)> Around(int x, int y, double r)
    {
        int reach = (int)(r * 1.5) + 1;
        for (int cy = Math.Max(0, y - reach); cy <= Math.Min(H - 1, y + reach); cy++)
            for (int cx = Math.Max(0, x - reach); cx <= Math.Min(W - 1, x + reach); cx++)
            {
                double d = Math.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y)) / r;
                yield return (cx, cy, d + (_detail.Fbm(cx, cy, r * 0.9 + 2, 3) - 0.5) * 1.3);
            }
    }

    // ---- Kohle ----

    void PlaceCoal()
    {
        for (int city = 0; city < _m.Cities.Count; city++) PlaceStartCoal(city);
        for (int city = 0; city < _m.Cities.Count; city++)
            for (int i = 0; i < _b.MediumCount(city); i++) PlaceField(CoalSize.Medium, _b.MediumCoal, city);
        for (int i = PerArea(_b.LargeCoal.Count); i > 0; i--) PlaceField(CoalSize.Large, _b.LargeCoal, 0);
    }

    /// <summary>Kleines Feld neben der Stadt, ohne Wasser dazwischen. Neben dem der ersten Stadt beginnt die Figur.</summary>
    void PlaceStartCoal(int city)
    {
        for (int tries = 0; tries < 200; tries++)
        {
            var (dx, dy) = _rng.Direction();
            int r = _rng.Int(_b.StartCoal.Radius), away = _rng.Int(_b.StartCoal.Distance);
            if (StartCoalAt(city, dx, dy, r, away, _rng.Unit() < 0.5, drain: false)) return;
        }
        // Der Reihe nach: erst auf trockenem Boden, dann wird Wasser zugeschüttet. Zur Kartenmitte hin ist immer Platz.
        var c = _m.Cities[city];
        double mx = W / 2.0 - c.X, my = H / 2.0 - c.Y, l = Math.Max(1, Math.Sqrt(mx * mx + my * my));
        (double X, double Y)[] around = [(1, 0), (0, 1), (-1, 0), (0, -1), (0.6, 0.8), (-0.6, 0.8), (-0.6, -0.8), (0.6, -0.8), (mx / l, my / l)];
        foreach (bool drain in new[] { false, true })
            foreach (var (dx, dy) in around)
                foreach (bool left in new[] { false, true })
                    if (StartCoalAt(city, dx, dy, (int)_b.StartCoal.Radius.Min, (int)_b.StartCoal.Distance.Min, left, drain)) return;
        throw new ArgumentException($"Startkohle passt nicht zu den Einstellungen von {_b.Name}");
    }

    bool StartCoalAt(int city, double dx, double dy, int r, int distance, bool left, bool drain)
    {
        var c = _m.Cities[city];
        double mx = c.X + c.Size / 2, my = c.Y + c.Size / 2, away = distance + r + c.Size / 2.0;
        int x = (int)Math.Round(mx + dx * away), y = (int)Math.Round(my + dy * away);
        // Startplatz auf der Seite zur Stadt, aber nicht genau in der Kabelstrecke
        double back = r * 1.5 + 3, side = left ? 3 : -3;
        int sx = (int)Math.Round(x - dx * back - dy * side) - 1, sy = (int)Math.Round(y - dy * back + dx * side) - 1;
        if (!FarFromCoal(x, y, r, CoalSpacing) || x < r + 4 || y < r + 4 || x >= W - r - 4 || y >= H - r - 4) return false;
        // Das erste Kabel muss bezahlbar bleiben, zwei Felder Reserve für ausgefranste Ränder
        if (city == 0 && Blob(x, y, r).Where(p => CityDistance(p.X, p.Y) > _s.CityClearing).Select(p => CableSteps(c, p.X, p.Y)).DefaultIfEmpty(999).Min() > _s.MaxStartCable - 2) return false;
        if (drain)
        {
            Drain(x, y, r + 4); Drain(sx + 1, sy + 1, 4);
            for (int i = 0; i <= 60; i++) Drain((int)(mx + (x - mx) * i / 60), (int)(my + (y - my) * i / 60), 2);
        }
        else if (!Dry(x, y, r + 3) || !DryLine(mx, my, x, y) || city == 0 && !Dry(sx + 1, sy + 1, 3)) return false;

        AddCoal(CoalSize.Start, x, y, r);
        if (city != 0) return true;
        _m.Start = (sx, sy);
        for (int cy = sy; cy < sy + 3; cy++) for (int cx = sx; cx < sx + 3; cx++) _m[cx, cy] = Terrain.Meadow;
        return true;
    }

    /// <summary>Felder eines Kabels bis zum nächsten Anschluss, wenn nichts im Weg steht.</summary>
    static int CableSteps(CitySite c, int x, int y) => c.Sockets().Min(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y)) + 1;

    void PlaceField(CoalSize size, CoalRule rule, int city)
    {
        int r = _rng.Int(rule.Radius);
        var home = _m.Cities[city];
        // Nur dort würfeln, wo das Feld nach seiner Regel überhaupt liegen darf
        int edge = r + 4, reach = (int)Math.Min(rule.Distance.Max, W + H) + r + home.Size;
        int x0 = Math.Max(edge, home.X - reach), x1 = Math.Min(W - 1 - edge, home.X + home.Size + reach);
        int y0 = Math.Max(edge, home.Y - reach), y1 = Math.Min(H - 1 - edge, home.Y + home.Size + reach);
        for (int tries = 0; tries < 600; tries++)
            if (At(_rng.Int(x0, x1), _rng.Int(y0, y1), r, CoalSpacing, dry: true)) return;

        // Kein Platz gefunden: alle Stellen absuchen, dabei erst kleiner werden, dann enger zusammenrücken, zuletzt Wasser zuschütten
        int small = (int)rule.Radius.Min;
        foreach (var (spacing, dry) in new[] { (CoalSpacing, true), (CoalSpacing / 2, true), (2, true), (2, false), (-small, false) })
            for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2)
                if (At(x, y, small, spacing, dry)) return;
        throw new ArgumentException($"Kohlefelder passen nicht zu den Einstellungen von {_b.Name}");

        bool At(int x, int y, int r, int spacing, bool dry)
        {
            double first = home.DistanceTo(x, y) - r, any = CityDistance(x, y) - r;
            if (!rule.Distance.Has(first) || any < 20 || dry && !Dry(x, y, r * 0.8) || !FarFromCoal(x, y, r, spacing)) return false;
            if (!dry) Drain(x, y, r + 1);
            AddCoal(size, x, y, r);
            return true;
        }
    }

    void AddCoal(CoalSize size, int x, int y, int r)
    {
        _m.Coal.Add(new CoalField(size, x, y, r));
        foreach (var (cx, cy) in Blob(x, y, r))
            if (_m[cx, cy] == Terrain.Meadow && CityDistance(cx, cy) > _s.CityClearing) _m[cx, cy] = Terrain.Coal;
    }

    const int CoalSpacing = 16; // freier Abstand zwischen zwei Kohlefeldern

    bool FarFromCoal(int x, int y, int r, int spacing)
    {
        foreach (var f in _m.Coal)
        {
            double need = r + f.Radius + spacing;
            if ((f.X - x) * (f.X - x) + (f.Y - y) * (f.Y - y) < need * need) return false;
        }
        return true;
    }

    bool Dry(int x, int y, double r)
    {
        for (int cy = (int)(y - r); cy <= y + r; cy++)
            for (int cx = (int)(x - r); cx <= x + r; cx++)
                if (!_m.InBounds(cx, cy) || _m[cx, cy] == Terrain.Water) return false;
        return true;
    }

    bool DryLine(double x0, double y0, double x1, double y1)
    {
        for (int i = 0; i <= 60; i++)
            if (!Dry((int)(x0 + (x1 - x0) * i / 60), (int)(y0 + (y1 - y0) * i / 60), 1)) return false;
        return true;
    }

    // ---- Felsen ----

    /// <summary>
    /// Höhenzüge mit Tälern dazwischen. Die Schwelle ist so gewählt, dass der gewünschte Anteil der Karte Fels wird.
    /// Um Stadt, Startplatz, Wasser und Kohle bleibt Platz.
    /// </summary>
    void RaiseMountains()
    {
        var water = FromWater();
        var height = new double[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double ridge = 1 - Math.Abs(2 * _shape.Fbm(x + 500, y, _b.ValleySize, 3) - 1);
                double near = Math.Clamp((CityDistance(x, y) - _s.CityClearing) / 30, 0, 1);
                bool keep = _m[x, y] != Terrain.Meadow || water[y * W + x] < 3 || CityDistance(x, y) <= _s.CityClearing + 5 || NearStart(x, y);
                height[y * W + x] = keep ? -1 : ridge + 0.45 * _detail.Fbm(x, y, 16, 3) - (1 - near) * 0.12;
            }
        Fill(height, _b.Mountains, Terrain.Rock);
    }

    /// <summary>Belegt die höchsten Werte, bis der Anteil an der ganzen Karte erreicht ist. Negative Felder bleiben frei.</summary>
    void Fill(double[] score, double share, Terrain kind)
    {
        var sorted = (double[])score.Clone(); Array.Sort(sorted);
        double limit = Math.Max(0, sorted[(int)((sorted.Length - 1) * (1 - share))]);
        for (int i = 0; i < score.Length; i++) if (score[i] > limit) _m.Cells[i] = kind;
    }

    /// <summary>Abstand zum nächsten Wasser, 99 ohne Wasser auf der Karte.</summary>
    double[] FromWater()
    {
        var d = new double[W * H]; Array.Fill(d, 99);
        var source = new int[W * H];
        var queue = new Queue<int>();
        for (int i = 0; i < d.Length; i++) if (_m.Cells[i] is Terrain.Water or Terrain.Bridge) { d[i] = 0; source[i] = i; queue.Enqueue(i); }
        while (queue.TryDequeue(out int i))
            foreach (var (ox, oy) in Steps)
            {
                int x = i % W + ox, y = i / W + oy, s = source[i], dx = x - s % W, dy = y - s / W;
                if (!_m.InBounds(x, y) || Math.Sqrt(dx * dx + dy * dy) is var far && far >= d[y * W + x]) continue;
                d[y * W + x] = far; source[y * W + x] = s; queue.Enqueue(y * W + x);
            }
        return d;
    }

    void PlaceRidges()
    {
        if (_b.Ridges.Max == 0) return;
        // Jedes zweite große Kohlefeld lehnt an einem Felsrücken, daran erkennt man es von Weitem
        int large = 0;
        foreach (var f in _m.Coal)
        {
            if (f.Size != CoalSize.Large || large++ % 2 != 0) continue;
            var (dx, dy) = _rng.Direction();
            double away = f.Radius * 1.25 + 5;
            Ridge(f.X + dx * away, f.Y + dy * away, -dy, dx);
        }
        for (int i = PerArea(_rng.Int(_b.Ridges)); i > 0; i--)
        {
            var (dx, dy) = _rng.Direction();
            Ridge(_rng.Int(0, W - 1), _rng.Int(0, H - 1), dx, dy);
        }
    }

    void Ridge(double x, double y, double dx, double dy)
    {
        int parts = _rng.Int(2, 5);
        x -= dx * parts * 2.5; y -= dy * parts * 2.5;
        for (int i = 0; i < parts; i++)
        {
            foreach (var (cx, cy) in Blob((int)Math.Round(x), (int)Math.Round(y), _rng.Range(3, 6.5)))
                if (_m[cx, cy] == Terrain.Meadow && CityDistance(cx, cy) > _s.CityClearing + 9 && !NearStart(cx, cy)) _m[cx, cy] = Terrain.Rock;
            double bend = _rng.Range(-0.5, 0.5);
            (dx, dy) = (dx - dy * bend, dy + dx * bend);
            double l = Math.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l;
            x += dx * 6; y += dy * 6;
        }
    }

    /// <summary>Der Weg von der Startkohle zur Stadt bleibt frei von Felsen und Wald.</summary>
    bool NearStart(int x, int y)
    {
        var f = _m.Coal[0];
        double r = f.Radius + 8, sx = _m.Start.X + 1 - x, sy = _m.Start.Y + 1 - y;
        return (f.X - x) * (f.X - x) + (f.Y - y) * (f.Y - y) < r * r || sx * sx + sy * sy < 64;
    }

    /// <summary>Nimmt einzelne Zacken weg und füllt einzelne Löcher, bei Wasser, Fels und Kohle.</summary>
    void Smooth()
    {
        foreach (var kind in new[] { Terrain.Water, Terrain.Rock, Terrain.Coal })
            for (int round = 0; round < 2; round++)
            {
                var old = (Terrain[])_m.Cells.Clone();
                for (int y = 1; y < H - 1; y++)
                    for (int x = 1; x < W - 1; x++)
                    {
                        int n = 0;
                        for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                            if ((ox | oy) != 0 && old[(y + oy) * W + x + ox] == kind) n++;
                        if (old[y * W + x] == kind) { if (n <= 2) _m[x, y] = Terrain.Meadow; }
                        else if (n >= 6 && old[y * W + x] == Terrain.Meadow && CityDistance(x, y) > _s.CityClearing) _m[x, y] = kind;
                    }
            }
    }

    // ---- Straßen und Brücken ----

    static readonly (int X, int Y)[] Steps = { (1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1) };

    void BuildRoads()
    {
        // Die Landstraße kommt von einem Kartenrand und führt durch die Stadt zu einem anderen, möglichst ans andere Ufer.
        // Ein schmaler Streifen hinter einem See am Rand zählt nicht als anderes Ufer
        var area = Areas(Terrain.Water, out var parts);
        int home = area[(_m.Cities[0].Y - 1) * W + _m.Cities[0].X];
        var (ax, ay) = EdgePoint(area, i => i == home, null);
        var (bx, by) = EdgePoint(area, i => i != home && i >= 0 && parts[i] > W * H / 30, (ax, ay));
        Road(ax, ay, InFirstCity); Road(bx, by, InFirstCity);
        for (int c = 1; c < _m.Cities.Count; c++)
        {
            var site = _m.Cities[c];
            Road(site.X + site.Size / 2, site.Y + site.Size, (gx, gy) => _m[gx, gy] == Terrain.Road);
        }

        // Abgeschnittene Gebiete bekommen einen Weg, über Wasser als Brücke, durch Fels als Pass
        for (int extra = 0; extra < 100; extra++)
        {
            var walk = Areas(null, out var sizes);
            int main = walk[_m.Start.Y * W + _m.Start.X], cut = -1;
            for (int i = 0; i < sizes.Count; i++) if (i != main && sizes[i] >= 40 && (cut < 0 || sizes[i] > sizes[cut])) cut = i;
            if (cut < 0) return;
            // Von der Mitte des Gebiets aus, damit der Weg nicht am Ufer klebt
            long sx = 0, sy = 0; int best = -1; long bestD = long.MaxValue;
            for (int i = 0; i < walk.Length; i++) if (walk[i] == cut) { sx += i % W; sy += i / W; }
            sx /= sizes[cut]; sy /= sizes[cut];
            for (int i = 0; i < walk.Length; i++)
                if (walk[i] == cut && (i % W - sx) * (i % W - sx) + (i / W - sy) * (i / W - sy) is var d && d < bestD) { bestD = d; best = i; }
            if (!Road(best % W, best / W, (gx, gy) => walk[gy * W + gx] == main && _m[gx, gy] == Terrain.Road || InFirstCity(gx, gy))) return;
        }
    }

    /// <summary>Wo ein Kabel zu einem Kohlefeld oder zu einer anderen Stadt zu weit außen herum müsste, entsteht ein kurzer Pass oder eine Brücke.</summary>
    void CutDetours()
    {
        double limit = _b.MaxDetour * 0.85; // Reserve, der Wald kommt erst danach
        CableRoutes(_m.Cities, out var cost);
        foreach (var f in _m.Coal)
        {
            var city = _m.Cities.MinBy(c => c.DistanceTo(f.X, f.Y));
            if (_m[f.X, f.Y] == Terrain.Coal && TooFar(cost, f.X, f.Y, city)) Road(f.X, f.Y, city.Contains, direct: true);
        }
        if (_m.Cities.Count == 1) return;
        CableRoutes([_m.Cities[0]], out cost);
        foreach (var c in _m.Cities.Skip(1))
            if (TooFar(cost, c.X + c.Size / 2, c.Y + c.Size, _m.Cities[0])) Road(c.X + c.Size / 2, c.Y + c.Size, InFirstCity, direct: true);

        bool TooFar(int[] costs, int x, int y, CitySite to) =>
            costs[y * W + x] == int.MaxValue || costs[y * W + x] / 10 > limit * to.StepsTo(x, y);
    }

    bool InFirstCity(int x, int y) => _m.Cities[0].Contains(x, y);

    /// <summary>Nummeriert zusammenhängende Gebiete. Ohne Angabe trennt alles, wo man nicht laufen kann.</summary>
    int[] Areas(Terrain? wall, out List<int> sizes)
    {
        var area = new int[W * H]; Array.Fill(area, -1);
        sizes = new List<int>();
        var stack = new Stack<int>();
        bool Open(int i) => area[i] < 0 && (wall is { } w ? _m.Cells[i] != w : MapData.Walkable(_m.Cells[i]));
        for (int s = 0; s < area.Length; s++)
        {
            if (!Open(s)) continue;
            int id = sizes.Count, n = 0;
            area[s] = id; stack.Push(s);
            while (stack.TryPop(out int i))
            {
                n++;
                int x = i % W, y = i / W;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + Steps[d].X, ny = y + Steps[d].Y;
                    if (_m.InBounds(nx, ny) && Open(ny * W + nx)) { area[ny * W + nx] = id; stack.Push(ny * W + nx); }
                }
            }
            sizes.Add(n);
        }
        return area;
    }

    /// <summary>Freier Punkt am Kartenrand, wenn möglich im gewünschten Gebiet und weit weg vom ersten.</summary>
    (int X, int Y) EdgePoint(int[] area, Func<int, bool> wanted, (int X, int Y)? other)
    {
        (int, int) best = (1, 1); double score = double.MinValue;
        for (int tries = 0; tries < 80; tries++)
        {
            int side = _rng.Int(0, 3), x = side == 0 ? 1 : side == 1 ? W - 3 : _rng.Int(8, W - 9), y = side == 2 ? 1 : side == 3 ? H - 3 : _rng.Int(8, H - 9);
            if (_m[x, y] != Terrain.Meadow) continue;
            double s = _rng.Range(0, 60) + (wanted(area[y * W + x]) ? 1000 : 0);
            if (!Dry(Math.Clamp(x, 9, W - 10), Math.Clamp(y, 9, H - 10), 8)) s -= 2000; // nicht auf den Streifen zwischen See und Kartenrand
            if (other is var (ox, oy)) s += Math.Sqrt((x - ox) * (x - ox) + (y - oy) * (y - oy));
            if (s > score) { score = s; best = (x, y); }
        }
        return best;
    }

    /// <summary>
    /// Sucht den bequemsten Weg und legt ihn an. Über Wasser geht es nur schnurgerade und teuer,
    /// so entstehen kurze Brücken an schmalen Stellen.
    /// </summary>
    bool Road(int fromX, int fromY, Func<int, int, bool> goal, bool direct = false)
    {
        int n = W * H;
        int[] cost = _roadCost ??= new int[n * 8], came = _roadCame ??= new int[n * 8]; // groß, deshalb nur einmal anlegen
        Array.Fill(cost, int.MaxValue);
        var open = new CostQueue();
        void Push(int state, int c, int from)
        {
            if (c >= cost[state]) return;
            cost[state] = c; came[state] = from;
            open.Add(state, c);
        }
        for (int d = 0; d < 8; d++) Push((fromY * W + fromX) * 8 + d, 0, -1);

        int end = -1;
        while (open.TryTake(out int state, out int c))
        {
            if (c > cost[state]) continue;
            int x = state / 8 % W, y = state / 8 / W, dir = state % 8;
            if (goal(x, y)) { end = state; break; }
            bool wet = _m[x, y] == Terrain.Water;
            for (int d = 0; d < 8; d++)
            {
                int turn = Math.Abs(Angle(d) - Angle(dir)); if (turn > 4) turn = 8 - turn;
                if (turn > 1 || wet && turn != 0) continue;
                int nx = x + Steps[d].X, ny = y + Steps[d].Y;
                if (nx < 1 || ny < 1 || nx >= W - 2 || ny >= H - 2) continue;
                bool nextWet = _m[nx, ny] == Terrain.Water;
                if (nextWet && (d >= 4 || turn != 0)) continue;
                int step = StepCost(nx, ny, direct);
                if (step < 0) continue;
                Push((ny * W + nx) * 8 + d, c + (d >= 4 ? step * 14 : step * 10) + turn * 45, state);
            }
        }
        if (end < 0) return false;

        var path = new List<(int X, int Y, bool Wet)>();
        for (int s = end; s >= 0; s = came[s]) path.Add((s / 8 % W, s / 8 / W, _m[s / 8 % W, s / 8 / W] == Terrain.Water));
        // Erst alle Brücken, dann die Straße, damit die Auffahrten sauber anschließen
        for (int i = 0; i < path.Count; i++)
        {
            var (x, y, wet) = path[i];
            if (!wet) continue;
            bool across = i > 0 && path[i - 1].Y == y; // Brücke verläuft waagerecht
            for (int o = -1; o <= 1; o++)
                for (int a = -2; a <= 2; a++)
                {
                    int bx = across ? x + a : x + o, by = across ? y + o : y + a;
                    if (!_m.InBounds(bx, by)) continue;
                    if (_m[bx, by] == Terrain.Water) _m[bx, by] = Terrain.Bridge;
                    else if (_m[bx, by] is Terrain.Rock) _m[bx, by] = Terrain.Meadow;
                }
        }
        foreach (var (x, y, wet) in path)
            for (int oy = 0; oy < 2 && !wet; oy++)
                for (int ox = 0; ox < 2; ox++)
                    if (_m[x + ox, y + oy] is Terrain.Meadow or Terrain.Rock or Terrain.Coal && !_m.InCity(x + ox, y + oy)) _m[x + ox, y + oy] = Terrain.Road;
        return true;
    }

    int[]? _roadCost, _roadCame;

    static int Angle(int d) => d < 4 ? d * 2 : (d - 4) * 2 + 1;

    int StepCost(int x, int y, bool direct) => _m[x, y] switch
    {
        Terrain.Road or Terrain.Bridge => 4,
        Terrain.Water => direct ? 50 : 90,
        Terrain.Rock => direct ? 18 : 70,
        Terrain.Coal => 40,
        _ => 6 + Hills(x, y),
    };

    /// <summary>Gedachte Hügel, damit die Straße Bögen macht statt gerade Striche.</summary>
    int Hills(int x, int y)
    {
        ref int known = ref _hills[y * W + x]; // wird bei der Wegsuche sehr oft gebraucht
        if (known != 0) return known - 1;
        double h = _detail.Fbm(x, y, 20, 2);
        known = (int)(h * h * 70) + 1;
        return known - 1;
    }

    // ---- Wald ----

    void GrowForest()
    {
        var water = FromWater();
        var score = new double[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double near = Math.Clamp((CityDistance(x, y) - _s.CityClearing) / 45, 0, 1);
                double v = 1 + _forest.Fbm(x, y, _b.ForestAtWater > 0.5 ? 14 : 38, 4) - (1 - near) * 0.22 - _b.ForestAtWater * Math.Min(water[y * W + x], 12) * 0.05;
                bool keep = _m[x, y] != Terrain.Meadow || CityDistance(x, y) <= _s.CityClearing + 4 || NearStart(x, y) || Beside(x, y);
                score[y * W + x] = keep ? -1 : v;
            }
        Fill(score, _b.Forest, Terrain.Forest);
    }

    /// <summary>
    /// Sucht die günstigste Kabelstrecke von jedem Kohlefeld zur nächsten Stadt und von jeder Stadt zur ersten.
    /// Wo nötig, schlägt sie eine Schneise in den Wald.
    /// </summary>
    void ClearCableRoutes()
    {
        var toCity = CableRoutes(_m.Cities, out var cost);
        foreach (var f in _m.Coal)
        {
            int at = -1;
            for (int y = Math.Max(0, f.Y - f.Radius); y <= Math.Min(H - 1, f.Y + f.Radius); y++)
                for (int x = Math.Max(0, f.X - f.Radius); x <= Math.Min(W - 1, f.X + f.Radius); x++)
                    if (_m[x, y] == Terrain.Coal && cost[y * W + x] < int.MaxValue && (at < 0 || cost[y * W + x] < cost[at])) at = y * W + x;
            Cut(toCity, at);
        }
        if (_m.Cities.Count == 1) return;
        var toFirst = CableRoutes([_m.Cities[0]], out cost);
        for (int c = 1; c < _m.Cities.Count; c++)
        {
            var (x, y) = _m.Cities[c].Sockets().MinBy(p => cost[p.Y * W + p.X]);
            if (cost[y * W + x] < int.MaxValue) Cut(toFirst, y * W + x);
        }
    }

    void Cut(int[] came, int at)
    {
        for (; at >= 0; at = came[at])
            for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                if (_m.InBounds(at % W + ox, at / W + oy) && _m[at % W + ox, at / W + oy] == Terrain.Forest) _m[at % W + ox, at / W + oy] = Terrain.Meadow;
    }

    /// <summary>Zu jedem Feld das nächste in Richtung der billigsten Stadt, -1 am Ziel.</summary>
    /// <param name="dig">Darf durch alles hindurch. Teurer als freier Boden, aber so wenig, dass die Strecke fast gerade bleibt.</param>
    int[] CableRoutes(IEnumerable<CitySite> goals, out int[] costs, bool dig = false)
    {
        var cost = new int[W * H]; Array.Fill(cost, int.MaxValue);
        var came = new int[W * H];
        var open = new CostQueue();
        void Push(int i, int c, int from)
        {
            if (c >= cost[i]) return;
            cost[i] = c; came[i] = from; open.Add(i, c);
        }
        foreach (var goal in goals) foreach (var (x, y) in goal.Sockets()) Push(y * W + x, 0, -1);
        while (open.TryTake(out int i, out int c))
        {
            if (c > cost[i]) continue;
            for (int k = 0; k < 4; k++)
            {
                int x = i % W + Steps[k].X, y = i / W + Steps[k].Y;
                if (!_m.InBounds(x, y) || _m.InCity(x, y)) continue;
                var t = _m[x, y];
                if (dig) Push(y * W + x, c + (t == Terrain.Water ? 15 : MapData.Connectable(t) ? 10 : 12), i);
                else if (t == Terrain.Forest) Push(y * W + x, c + 25 + (int)(_shape.Fbm(x, y, 12, 2) * 12), i);
                else if (MapData.Connectable(t)) Push(y * W + x, c + 10, i);
            }
        }
        costs = cost;
        return came;
    }

    // ---- Garantien ----
    // Meist ist hier nichts mehr zu tun. Jede Regel gilt danach sicher, ohne dass jemand die fertige Karte prüfen muss.

    /// <summary>Jedes Feld hat seine Mindestgröße, und jede Stadt hat genug Kohle für eine eigene Fabrik in der Gegend.</summary>
    void FillUpCoal()
    {
        foreach (var f in _m.Coal) Grow(f, 5 + f.Size switch { CoalSize.Start => MapCheck.MinStartCoal, CoalSize.Medium => MapCheck.MinMediumCoal, _ => MapCheck.MinLargeCoal });
        foreach (var c in _m.Cities)
        {
            // Das Startfeld gehört immer zur eigenen Stadt, eins zum Wachsen gibt es also sicher
            var own = _m.Coal.Where(f => _m.Cities.MinBy(t => t.DistanceTo(f.X, f.Y)) == c).OrderByDescending(f => f.Radius).ToList();
            foreach (var f in own)
                for (int round = 0; round < 12 && own.Sum(o => MapCheck.Mines(_m, MapCheck.FieldCells(_m, o))) is var mines && mines < MapCheck.MinMinesPerCity + 1; round++)
                    Grow(f, MapCheck.FieldCells(_m, f).Count + (MapCheck.MinMinesPerCity + 1 - mines) * 5);
        }
    }

    /// <summary>Ein Feld, das am Ufer, an Felsen oder unter der Straße zu klein geraten ist, wächst von der Mitte aus.</summary>
    void Grow(CoalField f, int want)
    {
        var near = Around(f.X, f.Y, f.Radius).ToList();
        int have = near.Count(c => _m[c.X, c.Y] == Terrain.Coal);
        if (have >= want) return;
        foreach (var kinds in new Terrain[][] { [Terrain.Meadow, Terrain.Rock], [Terrain.Water] })
            foreach (var (x, y, _) in near.Where(c => kinds.Contains(_m[c.X, c.Y]) && CityDistance(c.X, c.Y) > _s.CityClearing && !OnStart(c.X, c.Y)).OrderBy(c => c.D).Take(want - have).ToList())
            {
                _m[x, y] = Terrain.Coal; have++;
            }
    }

    bool OnStart(int x, int y) => x >= _m.Start.X && x < _m.Start.X + 3 && y >= _m.Start.Y && y < _m.Start.Y + 3;

    /// <summary>Ist um eine Stadt zu wenig Bauplatz, weichen Wald und Fels, die nächsten zuerst.</summary>
    void MakeRoom(CitySite c)
    {
        const int Reach = 20; // so weit schaut auch MapCheck
        int all = 0, free = 0;
        var blocked = new List<(int X, int Y)>();
        for (int y = c.Y - Reach; y < c.Y + c.Size + Reach; y++) for (int x = c.X - Reach; x < c.X + c.Size + Reach; x++)
        {
            if (!_m.InBounds(x, y) || c.Contains(x, y)) continue;
            all++;
            if (MapData.Buildable(_m[x, y])) free++; else if (_m[x, y] is Terrain.Forest or Terrain.Rock) blocked.Add((x, y));
        }
        int missing = (int)Math.Ceiling(all * (_b.MinOpenNearCity + 0.01)) - free;
        if (missing > 0) foreach (var (x, y) in blocked.OrderBy(p => c.DistanceTo(p.X, p.Y)).Take(missing)) _m[x, y] = Terrain.Meadow;
    }

    /// <summary>
    /// Kein Kabel macht einen zu großen Umweg, weder von der Kohle zur nächsten Stadt noch von Stadt zu Stadt.
    /// Wo doch, entsteht ein fast gerader Durchgang durch Fels und Wald und über das Wasser.
    /// </summary>
    void ShortenCables()
    {
        double limit = _b.MaxDetour * 0.97;
        int[]? toCity = null, toFirst = null;
        var wire = Wire(_m.Cities);
        foreach (var f in _m.Coal)
        {
            var coal = Around(f.X, f.Y, f.Radius).Where(c => _m[c.X, c.Y] == Terrain.Coal).Select(c => (c.X, c.Y)).ToList();
            var from = coal.MinBy(c => _m.Cities.Min(t => t.StepsTo(c.X, c.Y)));
            int straight = _m.Cities.Min(t => t.StepsTo(from.X, from.Y));
            if (coal.Min(c => wire[c.Y * W + c.X]) <= limit * straight) continue;
            Dig(toCity ??= CableRoutes(_m.Cities, out _, dig: true), from.Y * W + from.X);
            wire = Wire(_m.Cities);
        }
        if (_m.Cities.Count == 1) return;
        wire = Wire([_m.Cities[0]]);
        foreach (var c in _m.Cities.Skip(1))
        {
            if (c.Sockets().Min(p => wire[p.Y * W + p.X] / (double)_m.Cities[0].StepsTo(p.X, p.Y)) <= limit) continue;
            var (x, y) = c.Sockets().MinBy(p => _m.Cities[0].StepsTo(p.X, p.Y));
            Dig(toFirst ??= CableRoutes([_m.Cities[0]], out _, dig: true), y * W + x);
            wire = Wire([_m.Cities[0]]);
        }
    }

    /// <summary>Kabellänge von jedem Feld bis zum nächsten Anschluss, so wie der Spieler es legen kann. Sehr groß, wo keins hinkommt.</summary>
    int[] Wire(IEnumerable<CitySite> goals)
    {
        var length = new int[W * H]; Array.Fill(length, int.MaxValue / 2);
        var queue = new Queue<int>();
        void Visit(int x, int y, int l)
        {
            if (!_m.InBounds(x, y) || length[y * W + x] <= l || !MapData.Connectable(_m[x, y]) || _m.InCity(x, y)) return;
            length[y * W + x] = l; queue.Enqueue(y * W + x);
        }
        foreach (var goal in goals) foreach (var (x, y) in goal.Sockets()) Visit(x, y, 1);
        while (queue.TryDequeue(out int i))
            for (int k = 0; k < 4; k++) Visit(i % W + Steps[k].X, i / W + Steps[k].Y, length[i] + 1);
        return length;
    }

    /// <summary>Macht eine Strecke drei Felder breit frei: Wald und Fels werden Wiese, Wasser bekommt eine Brücke.</summary>
    void Dig(int[] came, int at)
    {
        for (; at >= 0; at = came[at])
            for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
            {
                int x = at % W + ox, y = at / W + oy;
                if (!_m.InBounds(x, y)) continue;
                if (_m[x, y] is Terrain.Forest or Terrain.Rock) _m[x, y] = Terrain.Meadow;
                else if (_m[x, y] == Terrain.Water) _m[x, y] = Terrain.Bridge;
            }
    }

    /// <summary>Winzige eingeschlossene Flecken, die niemand erreicht, werden Fels. Alles, was wie Land aussieht, ist damit begehbar.</summary>
    void ClosePockets()
    {
        var area = Areas(null, out _);
        int main = area[_m.Start.Y * W + _m.Start.X];
        for (int i = 0; i < area.Length; i++)
            if (area[i] >= 0 && area[i] != main && _m.Cells[i] is Terrain.Meadow or Terrain.Forest) _m.Cells[i] = Terrain.Rock;
    }

    /// <summary>Neben Straßen, Brücken und Kohle bleibt ein Streifen frei.</summary>
    bool Beside(int x, int y)
    {
        for (int oy = -2; oy <= 2; oy++)
            for (int ox = -2; ox <= 2; ox++)
                if (_m.InBounds(x + ox, y + oy) && _m[x + ox, y + oy] is Terrain.Road or Terrain.Bridge or Terrain.Coal) return true;
        return false;
    }

    /// <summary>
    /// Warteschlange für die Wegsuche: gibt immer das Billigste zuerst heraus, bei gleichen Kosten das zuletzt Eingetragene.
    /// Viel schneller als PriorityQueue, weil die Kosten kleine ganze Zahlen sind und nie sinken. Ein Schritt darf höchstens Size - 1 kosten.
    /// </summary>
    sealed class CostQueue
    {
        const int Size = 2048;
        readonly Stack<int>[] _slots = Enumerable.Range(0, Size).Select(_ => new Stack<int>()).ToArray();
        int _cost, _count;

        public void Add(int item, int cost)
        {
            if (cost - _cost >= Size) throw new ArgumentOutOfRangeException(nameof(cost));
            _slots[cost % Size].Push(item); _count++;
        }

        public bool TryTake(out int item, out int cost)
        {
            item = cost = 0;
            if (_count == 0) return false;
            while (!_slots[_cost % Size].TryPop(out item)) _cost++;
            _count--; cost = _cost;
            return true;
        }
    }
}
