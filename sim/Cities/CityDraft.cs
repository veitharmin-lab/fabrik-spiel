namespace Fabrik.Sim;

/// <summary>Zeichenblatt für einen Grundriss, mit den Werkzeugen, die alle Stadtformen brauchen. Rechnet in Kartenkoordinaten.</summary>
internal sealed class CityDraft
{
    const int Half = 46, Side = Half * 2 + 1;
    static readonly (int X, int Y)[] Next = { (1, 0), (0, 1), (-1, 0), (0, -1) }; // wie Dir: E, S, W, N

    public readonly Rng Rng;
    public readonly int Target;
    /// <summary>Eigenheit dieser Stadt, 0 bis 5, in allen Entwürfen gleich. Sonst gewänne immer dieselbe Ausrichtung.</summary>
    public readonly int Style;
    /// <summary>Der Entwurf weicht vom Style ab, zum Beispiel weil das Gelände es so will.</summary>
    public bool OffStyle;
    /// <summary>Meist die Ausrichtung nach Style, manchmal die andere, falls nur sie ins Gelände passt.</summary>
    public int Axis() { OffStyle = Rng.Int(0, 3) == 0; return (Style + (OffStyle ? 1 : 0)) % 2; }
    /// <summary>Mitte der Stadt, leicht gegen die Mitte des Grundstücks verschoben.</summary>
    public readonly int CX, CY;
    readonly MapData _map;
    readonly CitySite _site;
    readonly IReadOnlyList<CityLayout> _others;
    readonly double[] _nature;
    readonly int _x0, _y0;
    readonly CityGround[] _ground = new CityGround[Side * Side];
    readonly bool[] _solid = new bool[Side * Side];
    readonly List<CityLot> _lots = new();
    readonly List<CitySocket> _sockets = new();
    readonly List<CityDecor> _decor = new();
    readonly List<(int X, int Y)> _streets = new();
    int _area;

    public CityDraft(MapData map, CitySite site, IReadOnlyList<CityLayout> others, double[] nature, Rng rng, int target, int style, int shift)
    {
        _map = map; _site = site; _others = others; _nature = nature; Rng = rng; Target = target; Style = style;
        _x0 = site.X + site.Size / 2 - Half; _y0 = site.Y + site.Size / 2 - Half;
        CX = site.X + site.Size / 2 + rng.Int(-shift, shift); CY = site.Y + site.Size / 2 + rng.Int(-shift, shift);
    }

    /// <summary>Abstand zum nächsten Wasser oder Wald für jedes Feld des Zeichenblatts, höchstens 60.</summary>
    public static double[] NatureAround(MapData map, CitySite site)
    {
        int x0 = site.X + site.Size / 2 - Half, y0 = site.Y + site.Size / 2 - Half;
        var d = new double[Side * Side]; Array.Fill(d, 60);
        for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
            if (map.InBounds(x0 + x, y0 + y) && map[x0 + x, y0 + y] is Terrain.Water or Terrain.Forest) d[y * Side + x] = 0;
        // Zwei Durchgänge genügen für eine gute Näherung
        for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) { Lower(x, y, -1, 0, 1); Lower(x, y, 0, -1, 1); Lower(x, y, -1, -1, 1.4); Lower(x, y, 1, -1, 1.4); }
        for (int y = Side - 1; y >= 0; y--) for (int x = Side - 1; x >= 0; x--) { Lower(x, y, 1, 0, 1); Lower(x, y, 0, 1, 1); Lower(x, y, 1, 1, 1.4); Lower(x, y, -1, 1, 1.4); }
        return d;
        void Lower(int x, int y, int ox, int oy, double step)
        {
            int nx = x + ox, ny = y + oy;
            if (nx >= 0 && ny >= 0 && nx < Side && ny < Side) d[y * Side + x] = Math.Min(d[y * Side + x], d[ny * Side + nx] + step);
        }
    }

    bool On(int x, int y) => x > _x0 && y > _y0 && x < _x0 + Side - 1 && y < _y0 + Side - 1;
    int At(int x, int y) => (y - _y0) * Side + x - _x0;
    public double Nature(int x, int y) => On(x, y) ? _nature[At(x, y)] : 60;
    public CityGround Ground(int x, int y) => On(x, y) ? _ground[At(x, y)] : CityGround.None;
    public bool Full => _area >= Target;
    public int LotCount => _lots.Count;

    /// <summary>Gelände, auf das die Stadt darf. Wald, Wasser, Fels und Kohle lässt sie stehen.</summary>
    bool Land(int x, int y, bool road = false)
    {
        if (!On(x, y) || x < 3 || y < 3 || x >= _map.Width - 3 || y >= _map.Height - 3) return false;
        if (_map[x, y] != Terrain.Meadow && !(road && _map[x, y] == Terrain.Road)) return false;
        if (x >= _map.Start.X - 1 && x < _map.Start.X + 4 && y >= _map.Start.Y - 1 && y < _map.Start.Y + 4) return false;
        foreach (var o in _others) if (o.Occupies(x, y)) return false;
        return true;
    }
    public bool Empty(int x, int y) => Land(x, y) && !_solid[At(x, y)] && _ground[At(x, y)] == CityGround.None;

    // ---- Zeichnen ----

    public bool Street(int x, int y)
    {
        if (!Land(x, y, road: true) || _solid[At(x, y)]) return false;
        ref var g = ref _ground[At(x, y)];
        if (g == CityGround.Street) return true;
        if (g == CityGround.Square) return false;
        g = CityGround.Street; _streets.Add((x, y));
        return true;
    }
    public bool IsStreet(int x, int y) => Ground(x, y) == CityGround.Street;

    public void Paint(int x, int y, CityGround g) { if (Empty(x, y)) _ground[At(x, y)] = g; }
    public void Decorate(int x, int y, string kind) { if (On(x, y) && !_solid[At(x, y)] && Ground(x, y) != CityGround.None) _decor.Add(new CityDecor(x, y, kind)); }

    /// <summary>Hohe Gebäude verdecken das Feld dahinter, dort darf nur Boden sein.</summary>
    static bool Tall(string kind) => kind is "wohnturm" or "ofen";

    public bool Lot(int x, int y, int w, int h, string kind)
    {
        for (int cy = y; cy < y + h; cy++) for (int cx = x; cx < x + w; cx++) if (!Empty(cx, cy)) return false;
        // Nicht direkt vor ein Haus bauen, wenn das neue es verdecken würde
        if (Tall(kind)) for (int cx = x; cx < x + w; cx++) if (!On(cx, y - 1) || _solid[At(cx, y - 1)] || !Land(cx, y - 1, road: true)) return false;
        for (int cy = y; cy < y + h; cy++) for (int cx = x; cx < x + w; cx++) _solid[At(cx, cy)] = true;
        if (Tall(kind)) for (int cx = x; cx < x + w; cx++) Paint(cx, y - 1, kind == "ofen" ? CityGround.Yard : CityGround.Garden);
        _lots.Add(new CityLot(x, y, w, h, kind, Rng.Int(0, 11)));
        _area += w * h;
        return true;
    }

    /// <summary>Straßenstück von einem Punkt aus. Weicht Hindernissen bis zu zwei Felder seitlich aus, sonst endet es dort.</summary>
    /// <param name="jog">Wahrscheinlichkeit je Feld für einen kleinen Versatz</param>
    public List<(int X, int Y)> Lane(int x, int y, int dir, int length, double jog = 0)
    {
        var cells = new List<(int X, int Y)>();
        int sideways = (dir + 1) % 4, since = 0;
        for (int i = 0; i < length; i++)
        {
            int nx = x + Next[dir].X, ny = y + Next[dir].Y;
            if (++since > 4 && Rng.Unit() < jog && Shift(Rng.Int(0, 1) * 2 - 1, 1)) continue;
            if (Street(nx, ny)) { cells.Add((nx, ny)); (x, y) = (nx, ny); continue; }
            int turn = Rng.Int(0, 1) * 2 - 1;
            if (!(Shift(turn, 1) || Shift(-turn, 1) || Shift(turn, 2) || Shift(-turn, 2))) break;
        }
        return cells;

        bool Shift(int sign, int steps)
        {
            int ox = Next[sideways].X * sign, oy = Next[sideways].Y * sign;
            for (int s = 1; s <= steps; s++) if (!Land(x + ox * s, y + oy * s, true) || _solid[At(x + ox * s, y + oy * s)]) return false;
            if (!Land(x + ox * steps + Next[dir].X, y + oy * steps + Next[dir].Y, true)) return false;
            for (int s = 1; s <= steps; s++) { x += ox; y += oy; Street(x, y); cells.Add((x, y)); }
            since = 0;
            return true;
        }
    }

    /// <summary>Straßenfelder von der Mitte aus, nach Weg auf der Straße geordnet.</summary>
    public List<(int X, int Y)> StreetsOutward()
    {
        var order = new List<(int X, int Y)>();
        if (_streets.Count == 0) return order;
        var seen = new HashSet<(int, int)>(); var queue = new Queue<(int X, int Y)>();
        var start = _streets.MinBy(s => (s.X - CX) * (s.X - CX) + (s.Y - CY) * (s.Y - CY));
        queue.Enqueue(start); seen.Add(start);
        while (queue.TryDequeue(out var c))
        {
            order.Add(c);
            foreach (var (ox, oy) in Next)
                if (IsStreet(c.X + ox, c.Y + oy) && seen.Add((c.X + ox, c.Y + oy))) queue.Enqueue((c.X + ox, c.Y + oy));
        }
        return order;
    }

    /// <summary>Setzt ein Gebäude so neben ein Straßenfeld, dass es die Straße berührt.</summary>
    public bool LotBeside((int X, int Y) street, int side, int w, int h, string kind)
    {
        int slide = Rng.Int(0, 1);
        for (int k = 0; k < 2; k++)
        {
            int back = (slide + k) % 2;
            var (x, y) = side switch
            {
                0 => (street.X + 1, street.Y - back * (h - 1)),
                1 => (street.X - back * (w - 1), street.Y + 1),
                2 => (street.X - w, street.Y - back * (h - 1)),
                _ => (street.X - back * (w - 1), street.Y - h),
            };
            if (Lot(x, y, w, h, kind)) return true;
        }
        return false;
    }

    /// <summary>Steht auf diesem Feld oder direkt daneben schon ein Gebäude?</summary>
    public bool SolidNear(int x, int y)
    {
        for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++) if (On(x + ox, y + oy) && _solid[At(x + ox, y + oy)]) return true;
        return false;
    }

    /// <summary>Straßenfelder im Umkreis von zwei Feldern.</summary>
    public int StreetsAround(int x, int y)
    {
        int n = 0;
        for (int oy = -2; oy <= 2; oy++) for (int ox = -2; ox <= 2; ox++) if (IsStreet(x + ox, y + oy)) n++;
        return n;
    }

    // ---- Fertigstellen ----

    /// <summary>Verbindet die Landstraßen mit den Straßen der Stadt.</summary>
    public void JoinRoads()
    {
        var ends = new List<List<(int X, int Y)>>(); var seen = new HashSet<(int, int)>();
        int reach = 3;
        bool Road(int x, int y) => _map.InBounds(x, y) && On(x, y) && _map[x, y] == Terrain.Road && _site.DistanceTo(x, y) <= reach;
        for (int y = _site.Y - reach; y < _site.Y + _site.Size + reach; y++)
            for (int x = _site.X - reach; x < _site.X + _site.Size + reach; x++)
            {
                if (!Road(x, y) || !seen.Add((x, y))) continue;
                var group = new List<(int X, int Y)> { (x, y) };
                for (int i = 0; i < group.Count; i++)
                    for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                        if (Road(group[i].X + ox, group[i].Y + oy) && seen.Add((group[i].X + ox, group[i].Y + oy))) group.Add((group[i].X + ox, group[i].Y + oy));
                ends.Add(group);
            }
        foreach (var group in ends)
        {
            var touching = _streets.Where(s => group.Any(c => Math.Abs(c.X - s.X) + Math.Abs(c.Y - s.Y) <= 1)).ToList();
            if (touching.Count > 0) { _joints.Add(touching.MinBy(s => Math.Abs(s.X - CX) + Math.Abs(s.Y - CY))); continue; }
            var goal = group.ToHashSet();
            var came = new Dictionary<(int X, int Y), (int X, int Y)>(); var queue = new Queue<(int X, int Y)>();
            foreach (var s in _streets) { came[s] = s; queue.Enqueue(s); }
            while (queue.TryDequeue(out var c))
            {
                if (goal.Contains(c))
                {
                    _joints.Add(came[c]);
                    for (var at = came[c]; came[at] != at; at = came[at]) Street(at.X, at.Y);
                    break;
                }
                foreach (var (ox, oy) in Next)
                {
                    var n = (X: c.X + ox, Y: c.Y + oy);
                    if (Land(n.X, n.Y, true) && !_solid[At(n.X, n.Y)] && Ground(n.X, n.Y) != CityGround.Square && came.TryAdd(n, c)) queue.Enqueue(n);
                }
            }
        }
    }

    /// <summary>Hier geht es auf die Landstraße, diese Felder bleiben.</summary>
    readonly HashSet<(int, int)> _joints = new();

    /// <summary>Kürzt Sackgassen, an deren Ende nichts steht.</summary>
    public void Prune()
    {
        for (bool again = true; again;)
        {
            again = false;
            for (int i = _streets.Count - 1; i >= 0; i--)
            {
                var (x, y) = _streets[i];
                int links = 0; bool needed = _joints.Contains((x, y));
                foreach (var (ox, oy) in Next)
                {
                    int nx = x + ox, ny = y + oy;
                    if (IsStreet(nx, ny)) links++;
                    needed |= Ground(nx, ny) == CityGround.Square || On(nx, ny) && _solid[At(nx, ny)];
                }
                // Auch die Ecke eines leeren 2 x 2-Flecks kann weg
                bool corner = links == 2 && new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }.Any(o => IsStreet(x + o.Item1, y) && IsStreet(x, y + o.Item2) && IsStreet(x + o.Item1, y + o.Item2));
                if (needed || links > 1 && !corner || _streets.Count < 2) continue;
                _ground[At(x, y)] = CityGround.None; _streets.RemoveAt(i); again = true;
            }
        }
    }

    public double Score { get; private set; }

    /// <summary>Räumt auf und bewertet. Falsch, wenn die Stadt nicht voll geworden ist.</summary>
    public bool Complete()
    {
        if (!Full) return false;
        Prune();
        if (StreetsOutward().Count != _streets.Count) return false; // zerfällt in zwei Teile
        double spread = _lots.Average(l => Math.Sqrt((l.X - CX) * (l.X - CX) + (l.Y - CY) * (l.Y - CY)));
        double shift = Math.Abs(CX - _site.X - _site.Size / 2) + Math.Abs(CY - _site.Y - _site.Size / 2);
        Score = (OffStyle ? -5 : 0) - spread * 0.6 - shift * 0.15 - _streets.Count / (double)_lots.Count * 1.5 - NatureWish * _lots.Average(l => Math.Min(20, Nature(l.X, l.Y)));
        return true;
    }
    public bool PlaceAllSockets(int groups)
    {
        for (int i = 0; i < groups; i++) if (!PlaceSockets(i)) return false;
        return true;
    }

    /// <summary>Wie gern die Stadt nah an Wasser oder Wald liegt.</summary>
    public double NatureWish;

    /// <summary>Drei Umspannhäuser nebeneinander am äußeren Rand, die erste Runde in jede Himmelsrichtung eine Gruppe.</summary>
    bool PlaceSockets(int index)
    {
        int dir = index < 4 ? index : new[] { 0, 2, 1, 3 }[index - 4], ax = Next[dir].X, ay = Next[dir].Y, bx = Math.Abs(ay), by = Math.Abs(ax);
        double best = double.MinValue; int gx = 0, gy = 0;
        for (int y = _y0 + 4; y < _y0 + Side - 4; y++)
            for (int x = _x0 + 4; x < _x0 + Side - 4; x++)
            {
                if (!_solid[At(x - ax, y - ay)] && _ground[At(x - ax, y - ay)] == CityGround.None || !Empty(x, y)) continue;
                bool ok = true; int street = 0, touch = 0;
                for (int k = -1; k <= 1 && ok; k++)
                {
                    int cx = x + bx * k, cy = y + by * k, ix = cx - ax, iy = cy - ay;
                    ok = Empty(cx, cy) && !_reserved.Contains((cx, cy)) && !_lots.Any(l => Tall(l.Kind) && cy == l.Y - 1 && cx >= l.X && cx < l.X + l.W);
                    for (int f = 1; f <= 3 && ok; f++) ok = Empty(cx + ax * f, cy + ay * f);
                    if (!ok) break;
                    if (IsStreet(ix, iy)) street++; else if (_solid[At(ix, iy)] || Ground(ix, iy) != CityGround.None) touch++;
                }
                if (!ok || street + touch < 2) continue;
                double out_ = (x - CX) * ax + (y - CY) * ay, across = Math.Abs((x - CX) * bx + (y - CY) * by);
                double s = out_ - across * 0.6 + street;
                if (ay == 0 && On(x, y + 2) && _solid[At(x, y + 2)]) s -= 8; // ein Haus direkt davor würde das unterste verdecken
                foreach (var o in _sockets) if (o.Dir == (Dir)dir && Math.Abs(o.X - x) + Math.Abs(o.Y - y) < 7) s -= 100; // zweite Gruppe woanders
                if (s > best) { best = s; gx = x; gy = y; }
            }
        if (best < -20) return false;
        // Im Norden stünden Häuser davor und würden die Umspannhäuser verdecken, deshalb ein Streifen Boden dazwischen
        if ((Dir)dir == Dir.North && Enumerable.Range(-1, 3).Any(k => _solid[At(gx + k, gy + 1)]))
        {
            for (int k = -1; k <= 1; k++) Paint(gx + k, gy, _ground.Contains(CityGround.Garden) ? CityGround.Garden : CityGround.Yard);
            gy--;
        }
        for (int k = -1; k <= 1; k++)
        {
            int x = gx + bx * k, y = gy + by * k;
            _solid[At(x, y)] = true;
            _sockets.Add(new CitySocket(x, y, (Dir)dir));
            // Das Feld davor bleibt frei, auch für die nächste Gruppe
            for (int f = 1; f <= 2; f++) _reserved.Add((x + ax * f, y + ay * f));
        }
        return !_sockets.Any(s => _reserved.Contains((s.X, s.Y)));
    }
    readonly HashSet<(int, int)> _reserved = new();

    public CityLayout ToLayout(string type)
    {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        for (int y = _y0; y < _y0 + Side; y++) for (int x = _x0; x < _x0 + Side; x++)
            if (_solid[At(x, y)] || _ground[At(x, y)] != CityGround.None) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        var l = new CityLayout(type, x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) l.Ground[(y - y0) * l.Width + x - x0] = _ground[At(x, y)];
        foreach (var b in _lots) l.Lots.Add(b with { X = b.X - x0, Y = b.Y - y0 });
        foreach (var s in _sockets) l.Sockets.Add(s with { X = s.X - x0, Y = s.Y - y0 });
        foreach (var d in _decor.Where(d => !_solid[At(d.X, d.Y)] && Ground(d.X, d.Y) != CityGround.None).DistinctBy(d => (d.X, d.Y))) l.Decor.Add(d with { X = d.X - x0, Y = d.Y - y0 });
        l.Finish();
        return l;
    }
}
