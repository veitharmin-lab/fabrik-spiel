namespace Fabrik.Sim;

/// <summary>Macht aus der Welt die Karte einer Ebene. Dieselbe Welt ergibt immer dieselbe Karte.</summary>
internal sealed class BoardGenerator
{
    public const int Version = 1;
    readonly PlanetShape _planet;
    readonly LayerSpec _spec;
    readonly BoardMap _map;
    readonly Rng _rng;
    readonly double[] _high; // Höhe für Flüsse, unter 0 ist Meer
    readonly Climate _home;
    readonly int _seed;

    BoardGenerator(PlanetShape planet, LayerSpec spec, int seed, Climate home)
    {
        (_planet, _spec, _home, _seed) = (planet, spec, home, seed);
        _map = new BoardMap(spec);
        _rng = new Rng(Rng.Mix((uint)seed ^ (ulong)(spec.Layer + 1) << 40 ^ 0x424F415244UL));
        _high = new double[_map.Count];
    }

    public static BoardMap Generate(int seed, Layer layer, Climate home, int homeMw)
    {
        var spec = Layers.Of(layer);
        var planet = new PlanetShape(seed, home);
        var g = new BoardGenerator(planet, spec, seed, home);
        g.Locate();
        g.Shape();
        if (layer == Layer.Planet) g.MatchHome();
        g.Rivers();
        g.Settle(homeMw);
        g.Borders();
        g.Riches();
        return g._map;
    }

    // ---- Ausschnitt ----

    void Locate()
    {
        var home = _planet.Masses[0];
        if (_spec.Layer == Layer.Planet) { _map.Lon = 0; return; }
        if (_spec.Layer == Layer.Continent) { (_map.Lon, _map.Lat) = (home.Lon, home.Lat); return; }
        // Das Land liegt an einer Küste seines Kontinents: viel Land, aber auch Meer
        double best = double.MinValue;
        double cos = PlanetShape.SinCos(home.Lat).Cos;
        for (int i = 0; i < 260; i++)
        {
            var (dx, dy) = _rng.Direction();
            double far = home.RadiusKm * _rng.Range(0.35, 1.0);
            if (Math.Abs(dy) * far > 1_050 || Math.Abs(dx) * far > 1_850) continue; // muss ganz auf der Karte des Kontinents liegen
            _map.Lat = home.Lat + dy * far / PlanetShape.KmPerDegree; _map.Lon = home.Lon + dx * far / (PlanetShape.KmPerDegree * cos);
            int land = 0, all = 0, edge = 0;
            for (int y = 1; y < _map.Height; y += 3)
                for (int x = 1; x < _map.Width; x += 3)
                {
                    bool dry = _planet.Height(Spot(x, y), 90) > 0;
                    all++; if (dry) land++;
                    if (dry && (x is < 6 or > 37 || y is < 4 or > 23)) edge++;
                }
            double share = (double)land / all, score = -Math.Abs(share - 0.74) * 10 - Math.Max(0, 0.45 - (double)edge / all) + _rng.Unit() * 0.2;
            if (score > best) (best, _bestLon, _bestLat) = (score, _map.Lon, _map.Lat);
        }
        (_map.Lon, _map.Lat) = (_bestLon, _bestLat);
    }
    double _bestLon, _bestLat;

    PlanetShape.Spot Spot(double x, double y) => PlanetShape.On(_map.LonOf(x), _map.LatOf(y));

    // ---- Gelände ----

    void Shape()
    {
        double km = _spec.KmPerCell, fine = km * 1.6;
        int n = _map.Count;
        var ridge = new double[n]; var wet = new double[n]; var land = new List<int>();
        for (int c = 0; c < n; c++)
        {
            var p = Spot(_map.X(c), _map.Y(c));
            _high[c] = _planet.Height(p, fine);
            ridge[c] = _planet.Ridge(p, km * 20, fine) + 0.10 * Math.Min(_high[c], 0.5);
            wet[c] = _planet.Wet(p, km * 24, km * 3);
            if (_high[c] > 0) land.Add(c);
        }
        TidyCoast(land);
        double Share(double[] v, double share) { var s = land.Select(c => v[c]).OrderBy(x => x).ToArray(); return s[Math.Clamp((int)(share * s.Length), 0, s.Length - 1)]; }
        double mountain = Share(ridge, 0.90), hills = Share(ridge, 0.74);
        if (_spec.Layer == Layer.Planet) // Wüsten liegen beiderseits des Äquators, nach oben und unten wird es feuchter
            for (int c = 0; c < n; c++) { double lat = Math.Abs(_map.LatOf(_map.Y(c))); wet[c] += lat is > 14 and < 34 ? -0.22 : lat < 10 ? 0.18 : 0; }
        double dry = Share(wet, 0.24), moist = Share(wet, 0.70);
        for (int c = 0; c < n; c++)
        {
            if (_high[c] <= 0) { _map.Ground[c] = Ground.Sea; continue; }
            double lat = Math.Abs(_map.LatOf(_map.Y(c)));
            _map.Ground[c] = _spec.Layer != Layer.Country && lat > 66 + (wet[c] - 0.5) * 12 ? Ground.Ice
                : ridge[c] >= mountain ? Ground.Mountain : ridge[c] >= hills ? Ground.Hills
                : wet[c] <= dry ? Ground.Desert : wet[c] >= moist ? Ground.Forest : Ground.Plain;
            _high[c] += Math.Max(0, ridge[c] - Share2(hills)) * 2.2;
        }
        double Share2(double v) => v * 0.8;
        // Binnenseen: Meer, das keinen Weg zum Rand hat
        var open = Flood(Enumerable.Range(0, n).Where(c => _map.Ground[c] == Ground.Sea && (_spec.Wraps || _map.X(c) == 0 || _map.Y(c) == 0 || _map.X(c) == _map.Width - 1 || _map.Y(c) == _map.Height - 1)), c => _map.Ground[c] == Ground.Sea);
        for (int c = 0; c < n; c++) if (_map.Ground[c] == Ground.Sea && !open.Contains(c)) _map.Ground[c] = Ground.Lake;
        double top = land.Max(c => _high[c]);
        for (int c = 0; c < n; c++) _map.Relief[c] = _high[c] <= 0 ? (byte)0 : (byte)Math.Clamp(20 + 235 * _high[c] / top, 0, 255);
    }

    /// <summary>
    /// Den Heimatkontinent kennt man schon von seiner eigenen Karte. Auf der Kugel liegt dasselbe Land, nur gröber: Wo die Karte ein Feld mindestens
    /// zur Hälfte bedeckt, entscheidet erst die Mehrheit über Land oder Wasser und dann das häufigste Gelände.
    /// </summary>
    void MatchHome()
    {
        var home = new BoardGenerator(_planet, Layers.Continent, _seed, _home);
        home.Locate(); home.Shape();
        var m = home._map;
        var found = new int[_map.Count, Enum.GetValues<Ground>().Length]; var high = new int[_map.Count];
        for (int c = 0; c < m.Count; c++) { int at = CellOf(m.LonOf(m.X(c)), m.LatOf(m.Y(c))); found[at, (int)m.Ground[c]]++; high[at] += m.Relief[c]; }
        double full = (double)_spec.KmPerCell * _spec.KmPerCell / (m.Spec.KmPerCell * m.Spec.KmPerCell);
        for (int c = 0; c < _map.Count; c++)
        {
            int Of(Ground g) => found[c, (int)g];
            int all = Enum.GetValues<Ground>().Sum(Of), wet = Of(Ground.Sea) + Of(Ground.Lake);
            if (all < full * PlanetShape.SinCos(_map.LatOf(_map.Y(c))).Cos / 2) continue;
            _map.Ground[c] = wet * 2 >= all ? Of(Ground.Lake) > Of(Ground.Sea) ? Ground.Lake : Ground.Sea
                : Enum.GetValues<Ground>().Where(g => g is not (Ground.Sea or Ground.Lake)).MaxBy(Of);
            _map.Relief[c] = _map.IsWater(c) ? (byte)0 : (byte)Math.Max(20, high[c] / all);
        }
    }

    int CellOf(double lon, double lat)
    {
        double x = (lon - _map.Lon + 180) * _map.Width / 360 - 0.5, y = (90 - lat) * _map.Height / 180 - 0.5;
        return _map.Cell((int)Math.Floor(x + 0.5), Math.Clamp((int)Math.Floor(y + 0.5), 0, _map.Height - 1));
    }

    /// <summary>Einzelne Inselchen und Löcher verschwinden, sonst wirkt die Küste wie Rauschen.</summary>
    void TidyCoast(List<int> land)
    {
        for (int round = 0; round < 2; round++)
            for (int c = 0; c < _map.Count; c++)
            {
                int around = 0, all = 0;
                foreach (int o in _map.Around(c)) { all++; if (_high[o] > 0) around++; }
                if (_high[c] > 0 && around <= 2) _high[c] = -0.01;
                else if (_high[c] <= 0 && around >= all - 1) _high[c] = 0.01;
            }
        land.Clear();
        for (int c = 0; c < _map.Count; c++) if (_high[c] > 0) land.Add(c);
    }

    HashSet<int> Flood(IEnumerable<int> from, Func<int, bool> open)
    {
        var seen = new HashSet<int>(from);
        var queue = new Queue<int>(seen);
        while (queue.Count > 0) foreach (int o in _map.Around(queue.Dequeue())) if (open(o) && seen.Add(o)) queue.Enqueue(o);
        return seen;
    }

    // ---- Flüsse ----

    void Rivers()
    {
        if (_spec.Layer == Layer.Planet) return; // zu fein für die Weltkugel
        int n = _map.Count;
        // Vom Meer aus aufwärts: Jedes Feld fließt dorthin, von wo es zuerst erreicht wurde. So endet kein Fluss in einer Senke
        var queue = new PriorityQueue<int, double>();
        var to = new int[n]; var order = new List<int>(); var seen = new bool[n];
        Array.Fill(to, -1);
        for (int c = 0; c < n; c++)
            if (_map.IsWater(c)) { seen[c] = true; if (_map.Ground[c] == Ground.Sea || _map.Around(c).Any(o => !_map.IsWater(o))) queue.Enqueue(c, _map.Ground[c] == Ground.Sea ? 0 : 0.05); }
        for (int c = 0; c < n; c++) // am Kartenrand darf es auch hinausgehen, aber nur, wo kein Meer erreichbar ist
            if (!seen[c] && (_map.X(c) == 0 || _map.Y(c) == 0 || _map.X(c) == _map.Width - 1 || _map.Y(c) == _map.Height - 1)) queue.Enqueue(c, _high[c] + 0.25);
        while (queue.TryDequeue(out int c, out double level))
        {
            if (!seen[c]) { seen[c] = true; order.Add(c); }
            foreach (int o in _map.Around(c))
            {
                if (seen[o] || to[o] >= 0) continue;
                to[o] = c;
                queue.Enqueue(o, Math.Max(level, _high[o]) + 1e-4 * (_map.X(o) != _map.X(c) && _map.Y(o) != _map.Y(c) ? 1.4 : 1) + _rng.Unit() * 2e-3);
            }
        }
        var rain = new int[n];
        for (int i = order.Count - 1; i >= 0; i--)
        {
            int c = order[i];
            rain[c] += _map.Ground[c] switch { Ground.Desert => 2, Ground.Mountain => 9, Ground.Hills => 7, Ground.Forest => 6, _ => 5 };
            if (to[c] >= 0) rain[to[c]] += rain[c];
        }
        int least = _spec.Layer == Layer.Country ? 120 : 150;
        for (int c = 0; c < n; c++)
        {
            if (_map.IsWater(c) || rain[c] < least) continue;
            _map.River[c] = (byte)Math.Clamp(rain[c] / least, 1, 9); _map.RiverTo[c] = (short)to[c];
        }
        var good = new double[n];
        for (int c = 0; c < n; c++)
        {
            if (_map.River[c] == 0) continue;
            double drop = 0; int at = c;
            for (int i = 0; i < 3 && to[at] >= 0; i++) at = to[at];
            drop = Math.Max(0, _high[c] - Math.Max(0, _high[at]));
            good[c] = Math.Sqrt(rain[c]) * drop;
        }
        double most = good.Max();
        if (most > 0) for (int c = 0; c < n; c++) if (good[c] > 0) _map.Dam[c] = (byte)(100 * Math.Min(1, good[c] / most * 1.25));
    }

    // ---- Orte ----

    static readonly int[] GoalStep = [100, 80, 100, 120, 90, 130, 110, 140, 150];

    void Settle(int homeMw)
    {
        int count = _spec.Places, n = _map.Count;
        int gap = _spec.Layer == Layer.Planet ? 0 : 9;
        bool Fits(int c)
        {
            int x = _map.X(c), y = _map.Y(c);
            if (x < 2 || y < 2 || x > _map.Width - 3 || y > _map.Height - 3) return false;
            return _map.Ground[c] is Ground.Plain or Ground.Forest or Ground.Desert or Ground.Hills or Ground.Ice && _map.River[c] == 0
                && _map.Around(c).All(o => _map.Ground[o] != Ground.Sea && _map.Ground[o] != Ground.Lake && _map.River[o] == 0 && _map.Ground[o] != Ground.Mountain);
        }
        var spots = new List<int>();
        if (_spec.Layer == Layer.Planet)
        {
            foreach (var m in _planet.Masses) spots.Add(Nearest(CellOf(m.Lon, m.Lat), Array.Empty<int>(), 0, m.At.Y));
            // Selten besteht ein Kontinent nur aus Bergen. Dann liegen rund um seinen Ort Hügel, sonst ließe sich dort nichts bauen
            foreach (int s in spots) if (_map.Ground[s] == Ground.Mountain) foreach (int o in _map.Around(s, 2).Append(s)) if (_map.Ground[o] == Ground.Mountain) _map.Ground[o] = Ground.Hills;
        }
        else
        {
            var fit = Enumerable.Range(0, n).Where(Fits).ToList();
            var want = fit.Where(c => ClimateAt(c) == _home).ToList();
            if (want.Count == 0) want = fit;
            if (_spec.Layer == Layer.Continent)
            {
                // Die Heimat ist das Land, das man schon kennt. Beim Rauszoomen schrumpft seine Karte genau dorthin
                var land = new BoardGenerator(_planet, Layers.Country, _seed, _home);
                land.Locate();
                double hx = _map.Width / 2.0 + (land._map.Lon - _map.Lon) * PlanetShape.KmPerDegree * PlanetShape.SinCos(_map.Lat).Cos / _spec.KmPerCell - 0.5;
                double hy = _map.Height / 2.0 - (land._map.Lat - _map.Lat) * PlanetShape.KmPerDegree / _spec.KmPerCell - 0.5;
                spots.Add(fit.OrderBy(c => (_map.X(c) - hx) * (_map.X(c) - hx) + (_map.Y(c) - hy) * (_map.Y(c) - hy)).First());
            }
            // Die Heimat nicht ganz am Rand, dann ist nach allen Seiten etwas zu tun
            else spots.Add(want.OrderBy(c => Math.Abs(_map.X(c) - _map.Width / 2) + Math.Abs(_map.Y(c) - _map.Height / 2) + _rng.Unit() * 6).First());
            for (; spots.Count < count; )
            {
                var best = fit.Where(c => spots.All(s => _map.Distance(c, s) >= gap * 100)).ToList();
                if (best.Count == 0) { if (--gap < 4) break; continue; }
                // Weit weg von allen anderen, aber mit etwas Zufall
                spots.Add(best.OrderByDescending(c => Math.Min(spots.Min(s => _map.Distance(c, s)), 1400) + _rng.Unit() * 500).First());
            }
            // Vom Nächsten zum Fernsten, so wächst man nach außen
            int home = spots[0];
            spots = spots.OrderBy(s => _map.Distance(home, s)).ToList();
        }
        var types = Shuffled(PlaceTypes.All.Concat(PlaceTypes.All).ToList());
        types.Insert(0, PlaceTypes.Homes);
        types.RemoveRange(spots.Count, types.Count - spots.Count);
        // Auf dem Planeten bleiben zwei der acht übrig. Sind sie gleich, bekommt der letzte Ort, dessen Art es zweimal gibt, die fehlende: Sonst kämen ihre Proben nie, und ein Zweig der Forschung bliebe zu
        foreach (var t in PlaceTypes.All) if (types.IndexOf(t, 1) < 0) types[types.FindLastIndex(x => types.Skip(1).Count(o => o == x) > 1)] = t;
        var climates = spots.Select(ClimateAt).ToList();
        if (_spec.Layer != Layer.Planet) climates[0] = _home;
        var names = new HashSet<string>();
        for (int i = 0; i < spots.Count; i++)
        {
            var type = types[i];
            int goal = i == 0 ? homeMw : (int)((long)_spec.Scale * 11_500 * GoalStep[i] / 100 * _rng.Int(92, 108) / 100);
            if (_spec.Layer == Layer.Planet) goal = i == 0 ? homeMw : (int)((long)goal * (climates[i] == Climate.Cold ? 30 : 130) / 100);
            goal = goal / (_spec.Scale * 100) * (_spec.Scale * 100);
            var law = i == 0 || _spec.Layer == Layer.Planet ? Law.None : type == PlaceTypes.Holiday ? Law.NoCoal
                : _spec.Layer == Layer.Continent && i % 3 == 0 ? (_rng.Unit() < 0.6 ? Law.NoNuclear : Law.NoFossil) : Law.None;
            int price = CityPlans.BaseDollarsPerMwh * type.PricePercent * _rng.Int(95, 105) / 10_000 / 5 * 5;
            string name;
            do name = PlaceNames.Of(_spec.Layer, climates[i], _rng); while (!names.Add(name));
            _map.Places.Add(new PlaceSite(_map.X(spots[i]), _map.Y(spots[i]), name, type, climates[i], goal * _spec.StartOf(i) / 100, goal, price, law));
        }
        int Nearest(int from, int[] not, int apart, double _)
        {
            for (int r = 0; r < 8; r++)
            {
                var ring = r == 0 ? new[] { from } : _map.Around(from, r).ToArray();
                foreach (int c in ring) if (!_map.IsWater(c) && _map.Ground[c] != Ground.Mountain && _map.Y(c) is >= 1 and var y && y < _map.Height - 1) return c;
            }
            return from;
        }
    }

    List<T> Shuffled<T>(List<T> all)
    {
        for (int i = all.Count - 1; i > 0; i--) { int j = _rng.Int(0, i); (all[i], all[j]) = (all[j], all[i]); }
        return all;
    }

    Climate ClimateAt(int c)
    {
        int all = 0; var n = new int[8];
        foreach (int o in _map.Around(c, _spec.Layer == Layer.Planet ? 1 : 3)) { n[(int)_map.Ground[o]]++; all++; }
        int Percent(params Ground[] g) => g.Sum(x => n[(int)x]) * 100 / Math.Max(all, 1);
        return Percent(Ground.Ice) >= 40 ? Climate.Cold
            : Percent(Ground.Desert) >= 40 ? Climate.Desert
            : Percent(Ground.Hills, Ground.Mountain) >= 38 ? Climate.Mountains
            : Percent(Ground.Sea) >= 22 ? Climate.Coast : Climate.Meadow;
    }

    /// <summary>Jedes Feld gehört zu dem Ort, von dem aus man es am leichtesten erreicht. Berge und Flüsse werden so von selbst zu Grenzen.</summary>
    void Borders()
    {
        var cost = new int[_map.Count];
        Array.Fill(cost, int.MaxValue);
        var queue = new PriorityQueue<(int cell, byte owner), int>();
        for (int i = 0; i < _map.Places.Count; i++) { int c = _map.Cell(_map.Places[i].X, _map.Places[i].Y); cost[c] = 0; _map.Owner[c] = (byte)i; queue.Enqueue((c, (byte)i), 0); }
        while (queue.TryDequeue(out var at, out int d))
        {
            if (d > cost[at.cell] || _map.Owner[at.cell] != at.owner) continue;
            foreach (int o in _map.Around(at.cell))
            {
                bool wet = _map.Ground[o] == Ground.Sea;
                int step = _map.Distance(at.cell, o) * (_map.Ground[o] == Ground.Mountain ? 3 : _map.Ground[o] == Ground.Hills ? 2 : 1) + (_map.River[o] > 0 ? 220 : 0) + (int)(Rng.Mix((ulong)o * 31 + 7) % 60);
                if (wet) step = 350;
                if (wet && _map.Ground[at.cell] == Ground.Sea && d > 0 && Shore(o) > 3) continue; // nur vor der Küste
                if (d + step >= cost[o]) continue;
                cost[o] = d + step; _map.Owner[o] = at.owner;
                queue.Enqueue((o, at.owner), d + step);
            }
        }
        int Shore(int c) { for (int r = 1; r <= 4; r++) if (_map.Around(c, r).Any(o => _map.Ground[o] != Ground.Sea)) return r; return 9; }
    }

    // ---- Vorkommen ----

    public const int CoalPerCell = 1_800_000, GasPerCell = 3_000_000, OilPerCell = 3_000_000, HeatPerCell = 180_000;

    void Riches()
    {
        if (_spec.Layer == Layer.Planet) return;
        var home = _map.Cell(_map.Places[0].X, _map.Places[0].Y);
        // Das erste Revier liegt nah an der Heimat, damit man sofort anfangen kann
        Put(Deposit.Coal, 1, (9, 12), CoalPerCell, c => _map.Ground[c] is Ground.Plain or Ground.Hills or Ground.Desert or Ground.Forest, (c) => _map.Distance(c, home) is >= 350 and <= 800);
        Put(Deposit.Coal, 3, (8, 13), CoalPerCell, c => _map.Ground[c] is Ground.Plain or Ground.Hills or Ground.Desert or Ground.Forest, c => _map.Distance(c, home) > 900);
        Put(Deposit.Gas, 3, (4, 7), GasPerCell, c => _map.Ground[c] is Ground.Plain or Ground.Desert or Ground.Forest or Ground.Sea or Ground.Ice, NearLand);
        Put(Deposit.Heat, 3, (3, 6), HeatPerCell, c => _map.Ground[c] is Ground.Hills or Ground.Mountain, _ => true);
        if (_spec.Layer == Layer.Continent) Put(Deposit.Oil, 4, (3, 6), OilPerCell, c => _map.Ground[c] is Ground.Sea or Ground.Desert, NearLand);
        bool NearLand(int c) => _map.Owner[c] != 255;
    }

    void Put(Deposit kind, int count, (int Min, int Max) size, long perCell, Func<int, bool> ground, Func<int, bool> center)
    {
        bool Free(int c) => ground(c) && _map.FieldAt[c] == 0 && _map.River[c] == 0 && _map.Owner[c] != 255 && _map.Places.All(p => Math.Abs(p.X - _map.X(c)) > 2 || Math.Abs(p.Y - _map.Y(c)) > 2) && !Mixed(c);
        // Zwischen Öl und Gas bleiben zwei Zellen frei, sonst laufen sie auf der gemalten Karte ineinander. Öl kommt zuletzt, alles andere liegt deshalb wie immer
        bool Mixed(int c) => kind == Deposit.Oil && _map.Around(c, 2).Any(o => _map.FieldOn(o)?.Kind == Deposit.Gas);
        for (int i = 0; i < count; i++)
        {
            var all = Enumerable.Range(0, _map.Count).Where(c => Free(c) && center(c) && _map.Fields.All(f => _map.Distance(f.Cells[0], c) > (f.Kind == kind ? 900 : 450))).ToList();
            if (all.Count == 0) all = Enumerable.Range(0, _map.Count).Where(c => Free(c) && _map.Fields.All(f => _map.Distance(f.Cells[0], c) > 350)).ToList();
            if (all.Count == 0) return;
            var cells = new List<int>();
            for (int go = 0; go < 25 && cells.Count < size.Min; go++) // manche Stellen sind zu eng, dann woanders
            {
                int want = _rng.Int(size.Min, size.Max);
                var some = new List<int> { all[_rng.Int(0, all.Count - 1)] };
                for (int tries = 0; some.Count < want && tries < 200; tries++)
                {
                    int from = some[_rng.Int(0, some.Count - 1)];
                    var next = _map.Around(from).Where(o => Free(o) && !some.Contains(o) && (_map.X(o) == _map.X(from) || _map.Y(o) == _map.Y(from))).ToList();
                    if (next.Count > 0) some.Add(next[_rng.Int(0, next.Count - 1)]);
                }
                if (some.Count > cells.Count) cells = some;
            }
            _map.AddField(new Field(kind, cells.ToArray(), perCell * cells.Count * _spec.Scale));
        }
    }
}

/// <summary>Namen für Regionen, Länder und Kontinente. Alles erfunden.</summary>
internal static class PlaceNames
{
    static readonly Dictionary<Climate, (string[] Front, string[] Back)> Regions = new()
    {
        [Climate.Meadow] = (["Auen", "Linden", "Klee", "Birken", "Mühlen", "Heu", "Wiesen", "Korn"], ["tal", "feld", "au", "gau", "rain", "brück"]),
        [Climate.Forest] = (["Eichen", "Tannen", "Hirsch", "Moos", "Farn"], ["wald", "hain", "grund", "loh"]),
        [Climate.Desert] = (["Sand", "Dünen", "Sonnen", "Salz", "Kupfer", "Staub"], ["mark", "ebene", "weite", "land", "becken"]),
        [Climate.Mountains] = (["Falken", "Grau", "Silber", "Adler", "Stein", "Hoch", "Eisen"], ["horn", "fels", "grat", "berg", "joch", "tann"]),
        [Climate.Coast] = (["Möwen", "Nord", "West", "Hafen", "Anker", "Watt", "Nebel"], ["küste", "strand", "bucht", "deich", "sund", "haven"]),
        [Climate.Cold] = (["Frost", "Schnee", "Eis"], ["mark", "land", "heim"]),
    };
    static readonly string[] CountryFront = ["Alt", "Bor", "Cald", "Dor", "El", "Fen", "Gal", "Hal", "Ister", "Kal", "Lor", "Mar", "Nor", "Oss", "Rav", "Sel", "Tor", "Val", "Wes", "Zar"];
    static readonly string[] CountryBack = ["ania", "avien", "land", "mark", "onien", "ien", "ova", "atien", "esien"];
    static readonly string[] ContinentFront = ["Arc", "Bel", "Cor", "Eos", "Hel", "Lum", "Mer", "Nov", "Sol", "Tal", "Ur", "Vel"];
    static readonly string[] ContinentBack = ["ora", "adien", "antis", "aria", "ion", "entia", "umbra", "edia"];

    public static string Of(Layer layer, Climate climate, Rng rng)
    {
        string Pick(string[] from) => from[rng.Int(0, from.Length - 1)];
        return layer switch
        {
            Layer.Country => Pick(Regions[climate].Front) + Pick(Regions[climate].Back),
            Layer.Continent => Pick(CountryFront) + Pick(CountryBack),
            _ => Pick(ContinentFront) + Pick(ContinentBack),
        };
    }

    /// <summary>„Lindental“ heißt auf Englisch „Lindendale“: Beide Teile stehen einzeln in sim/texte/en/ortsnamen.txt, fehlt einer, bleibt er.</summary>
    public static string Shown(string name)
    {
        if (Languages.Current == Language.German) return name;
        foreach (var (front, back) in Regions.Values.Append((CountryFront, CountryBack)).Append((ContinentFront, ContinentBack)))
            foreach (string f in front)
                if (name.StartsWith(f, StringComparison.Ordinal) && Array.IndexOf(back, name[f.Length..]) >= 0) return (Languages.Look(f + "-") ?? f) + (Languages.Look("-" + name[f.Length..]) ?? name[f.Length..]);
        return name;
    }
}
