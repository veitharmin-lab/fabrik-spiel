using Fabrik.Sim;

/// <summary>
/// Spielt eine ganze Region so, wie ein Mensch sie spielt: Er fängt mit 120 $ und leeren Händen an, hackt die erste Kohle selbst, läuft zu jeder Baustelle,
/// schaufelt jeden neuen Ofen an und wartet, wenn das Geld fehlt. Alles geht durch World.Do, nichts wird geschenkt oder gesetzt.
/// Gebaut wird schlicht: eine Reihe Minen, ein Band, ein Kraftwerk, ein eigenes Kabel zur Stadt. Wind, Sonne und Öl haben eigene Tests.
/// </summary>
sealed class RegionPlayer
{
    readonly World _w; readonly MapData _map;
    readonly Terrain[] _land;
    /// <summary>Jede Sekunde, für Prüfungen und Zeitgrenzen.</summary>
    public Action? EachSecond;
    public Action<string>? Log;
    /// <summary>Jede Anlage mit ihrer Stadt, -1 für das Umspannwerk.</summary>
    public readonly List<(Site.Line Line, int City)> Lines = new();
    public readonly Dictionary<string, long> Firsts = new(); // wann etwas zum ersten Mal gelang, in Ticks
    public int Failures, Orders, Shovels;
    /// <summary>Mahlt Kohle zu Staub, sobald es Mühlen gibt, und baut Kraftwerk 3, sobald es erforscht ist. Ohne beides verbrennt er nur Kohle.</summary>
    public bool Grinds, Third;

    public RegionPlayer(World w, MapData map) { (_w, _map, _land) = (w, map, map.Cells); _extra = new int[w.Cities.Count]; _feeds = new int[w.Cities.Count]; _coalAgain = new long[w.Cities.Count]; }

    public sealed class Stuck(string what) : Exception(what);

    /// <summary>Rechenzeit des Spiels allein und der langsamste einzelne Schritt.</summary>
    public TimeSpan Spent, Slowest;
    void Tick() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); _w.Step(); var took = System.Diagnostics.Stopwatch.GetElapsedTime(t); Spent += took; if (took > Slowest) Slowest = took; if (_w.Tick % World.TicksPerSecond == 0) EachSecond?.Invoke(); }
    void Wait(int seconds) { for (int i = 0; i < seconds * World.TicksPerSecond; i++) Tick(); }
    void First(string what) { if (Firsts.TryAdd(what, _w.Tick)) Log?.Invoke($"zum ersten Mal: {what}"); }

    // ---- Laufen ----

    bool Open(int x, int y) => _w.InBounds(x, y) && MapData.Walkable(_land[y * _w.Width + x])
        && (_w.At(x, y) is not { } e || e.Kind is EntityKind.Belt or EntityKind.Splitter or EntityKind.Crossing or EntityKind.Pole || e is City c && !c.Layout.Blocks(x, y));
    static double Far(double px, double py, int x, int y, int size) => Worker.Distance(px, py, x, y, size);

    /// <summary>Läuft auf dem kürzesten Weg, bis das Feld in Reichweite ist.</summary>
    bool Go(int x, int y, int size, double reach = 3.4)
    {
        var p = _w.Player;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (Far(p.X, p.Y, x, y, size) <= reach) { _w.Do(CommandType.Walk); return true; }
            var way = Way((int)p.X, (int)p.Y, (cx, cy) => Far(cx + 0.5, cy + 0.5, x, y, size) <= reach - 0.3);
            if (way == null) { _w.Do(CommandType.Walk); return false; }
            foreach (var (cx, cy) in way)
            {
                if (!Open(cx, cy)) break;
                int patience = 40;
                while ((Math.Abs(p.X - cx - 0.5) > 0.13 || Math.Abs(p.Y - cy - 0.5) > 0.13) && patience-- > 0)
                {
                    double dx = cx + 0.5 - p.X, dy = cy + 0.5 - p.Y;
                    int mx = Math.Abs(dx) > 0.13 ? Math.Sign(dx) : 0, my = Math.Abs(dy) > 0.13 ? Math.Sign(dy) : 0;
                    if (p.MoveX != mx || p.MoveY != my) _w.Do(CommandType.Walk, mx, my);
                    Tick();
                }
                if (patience <= 0) break; // hängt fest, neuer Weg
            }
        }
        _w.Do(CommandType.Walk);
        return Far(p.X, p.Y, x, y, size) <= reach;
    }

    List<(int x, int y)>? Way(int sx, int sy, Func<int, int, bool> there)
    {
        int width = _w.Width; var before = new Dictionary<int, int> { [sy * width + sx] = -1 }; var queue = new Queue<int>([sy * width + sx]);
        while (queue.TryDequeue(out int at))
        {
            int x = at % width, y = at / width;
            if (there(x, y)) { var way = new List<(int, int)>(); for (int k = at; k >= 0; k = before[k]) way.Add((k % width, k / width)); way.Reverse(); return way; }
            for (int i = 0; i < 8; i++)
            {
                int dx = i < 4 ? ((Dir)i).Dx() : i is 4 or 5 ? 1 : -1, dy = i < 4 ? ((Dir)i).Dy() : i is 4 or 6 ? 1 : -1;
                if (!Open(x + dx, y + dy) || i >= 4 && (!Open(x + dx, y) || !Open(x, y + dy))) continue;
                if (before.TryAdd((y + dy) * width + x + dx, at)) queue.Enqueue((y + dy) * width + x + dx);
            }
        }
        return null;
    }

    /// <summary>So viele Felder erreicht die Figur von hier aus.</summary>
    int Reachable(bool bare)
    {
        int n = 0; var seen = new HashSet<(int, int)>(); var queue = new Queue<(int x, int y)>([((int)_w.Player.X, (int)_w.Player.Y)]);
        while (queue.TryDequeue(out var c)) for (int d = 0; d < 4; d++) { int x = c.x + ((Dir)d).Dx(), y = c.y + ((Dir)d).Dy(); if ((bare ? _w.InBounds(x, y) && MapData.Walkable(_land[y * _w.Width + x]) : Open(x, y)) && seen.Add((x, y))) { n++; queue.Enqueue((x, y)); } }
        return n;
    }

    /// <summary>Würde diese Anlage einen Teil der Karte absperren, etwa einen Pass im Gebirge?</summary>
    bool Walls(Site.Line l)
    {
        var solid = Site.Parts(l).Where(q => World.SizeOf(q.kind) > 1).SelectMany(q => Enumerable.Range(0, World.SizeOf(q.kind) * World.SizeOf(q.kind)).Select(i => (q.y + i / World.SizeOf(q.kind)) * _w.Width + q.x + i % World.SizeOf(q.kind))).ToHashSet();
        int Flood(HashSet<int>? shut)
        {
            var seen = new bool[_w.Width * _w.Height]; var queue = new Queue<int>([(int)_w.Player.Y * _w.Width + (int)_w.Player.X]); int n = 0;
            while (queue.TryDequeue(out int at)) for (int d = 0; d < 4; d++) { int x = at % _w.Width + ((Dir)d).Dx(), y = at / _w.Width + ((Dir)d).Dy(), k = y * _w.Width + x; if (!Open(x, y) || seen[k] || shut?.Contains(k) == true) continue; seen[k] = true; n++; queue.Enqueue(k); }
            return n;
        }
        return Flood(solid) < Flood(null) - solid.Count - 60;
    }

    // ---- Bauen ----

    bool Pay(long cost, int minutes = 60)
    {
        for (int i = 0; _w.Money < cost && i < minutes * 60; i++) { Wait(1); if (i % 30 == 29) Shop(); }
        return _w.Money >= cost;
    }

    bool Put(EntityKind k, int x, int y, Dir dir)
    {
        if (!Pay(_w.CostOf(k)) || !Go(x, y, World.SizeOf(k))) return Fail($"{k} bei {x},{y}: {(_w.Money < _w.CostOf(k) ? "kein Geld" : $"kein Weg von {_w.Player.X:0.0},{_w.Player.Y:0.0}, zu Fuß erreichbar sind {Reachable(false)} Felder, ohne die eigenen Gebäude {Reachable(true)}")}");
        Orders++;
        if (_w.Do(CommandType.Plan, x, y, k, dir) == 0) return Fail($"{k} bei {x},{y} geht nicht, dort {_w.Top(x, y)?.Kind}, Gelände {_land[y * _w.Width + x]}, passt {_w.Fits(k, x, y)}, plan {_w.FitsPlan(k, x, y)}, Figur {_w.Player.X:0.0},{_w.Player.Y:0.0}");
        for (int i = 0; i < 100 && _w.EntityOn(k, x, y)?.Kind != k; i++) Tick(); // liegt es nur als Auftrag da, reicht die Figur gleich hin
        return _w.EntityOn(k, x, y)?.Kind == k || Fail($"{k} bei {x},{y} wird nicht fertig");
    }
    bool Fail(string what) { Failures++; Log?.Invoke("ging nicht: " + what); return false; }

    /// <summary>Hackt Kohle von Hand und schaufelt sie in den Ofen.</summary>
    bool Fuel(Plant p)
    {
        for (int round = 0; round < 3 && p.Coal < 12; round++)
        {
            if (_w.Player.Pocket < 14 && !Dig(p.X, p.Y, 14)) return Fail("keine Kohle zum Hacken");
            if (!Go(p.X, p.Y, p.Size)) return Fail("kein Weg zum Ofen");
            if (_w.Do(CommandType.Shovel, p.X, p.Y) > 0) { Shovels++; First("von Hand geschaufelt"); }
        }
        return p.Coal > 0 || p.Fire > 0;
    }

    public bool Dig(int nearX, int nearY, int pieces)
    {
        var spots = new List<(double far, int x, int y)>();
        for (int y = Math.Max(0, nearY - 60); y < Math.Min(_w.Height, nearY + 60); y++) for (int x = Math.Max(0, nearX - 60); x < Math.Min(_w.Width, nearX + 60); x++) if (_w.CanMine(x, y)) spots.Add((Math.Abs(x - nearX) + Math.Abs(y - nearY), x, y));
        foreach (var (_, x, y) in spots.Order().Take(200).Where((_, i) => i % 20 == 0))
        {
            if (!Go(x, y, 1)) continue;
            _w.Do(CommandType.Mine, x, y);
            for (int i = 0; i < pieces * CrewRules.MineTicks * 2 && _w.Player.Pocket < pieces; i++) Tick();
            _w.Do(CommandType.StopMining);
            if (_w.Player.CoalByHand > 0) First("Kohle von Hand gehackt");
            if (_w.Player.Pocket >= pieces) return true;
        }
        return false;
    }

    // ---- Anlagen ----

    bool Smokes(Site.Line l)
    {
        int size = World.SizeOf(l.Plant), end = l.X + l.Length * (l.East ? 1 : -1);
        var p = new Plant(l.East ? end : end - size + 1, l.Y - 1, l.East ? Dir.East : Dir.West, l.Plant);
        return _w.Cities.Any(c => c.IsNear(p));
    }

    /// <summary>Die besten Plätze für eine Anlage, je Kohlefeld einer, der nächste zuerst.</summary>
    IEnumerable<Site.Line> Places(EntityKind plant, int mines, double nearX, double nearY, double reach, int minCells, bool smoke = true, bool dust = false)
    {
        foreach (var f in _map.Coal.Where(c => Math.Abs(c.X - nearX) + Math.Abs(c.Y - nearY) < reach).OrderBy(c => Math.Abs(c.X - nearX) + Math.Abs(c.Y - nearY)))
        {
            Site.Line? best = null; double score = double.MaxValue; int r = f.Radius * 2;
            for (int y = f.Y - r; y <= f.Y + r; y++)
                for (int x = f.X - r; x <= f.X + r; x++)
                    foreach (bool east in new[] { true, false })
                    {
                        if (dust ? !_w.HasCoal(x, y - 3) && !_w.HasCoal(x, y + 3) : !_w.HasCoal(x, y - 1) && !_w.HasCoal(x, y + 1)) continue;
                        var l = new Site.Line(plant, x, y, east, mines, 0, dust); int cells = 0; bool fits = true;
                        foreach (var (kind, px, py, _) in Site.Parts(l))
                        {
                            if (!_w.Fits(kind, px, py)) { fits = false; break; }
                            if (kind == EntityKind.Miner) cells += _w.CoalUnder(px, py);
                        }
                        if (!fits || cells < minCells || smoke && Smokes(l)) continue;
                        double s = Math.Abs(x + (east ? l.Length : -l.Length) - nearX) + Math.Abs(y - nearY) - cells * 2;
                        if (s < score) (score, best) = (s, l with { CoalCells = cells });
                    }
            if (best != null) yield return best;
        }
    }

    // Kein Feld neben einem fremden Kabel oder Kraftwerk, sonst wächst alles zu einer Leitung zusammen
    bool Lonely(int x, int y, Entity? own) => _w.Fits(EntityKind.Cable, x, y) && (_w.At(x, y) is null or Belt)
        && !Enumerable.Range(0, 4).Any(d => _w.CableAt(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) != null || _w.At(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) is Plant q && !(own != null && q.X == own.X && q.Y == own.Y) && q.Dir == ((Dir)d).Opposite());

    int[] _before = [];
    List<(int x, int y)>? Search(IEnumerable<(int x, int y)> from, Func<int, int, bool> open, Func<int, int, bool> there, int limit = 200_000)
    {
        int width = _w.Width, seen = 0; var queue = new Queue<int>();
        if (_before.Length != width * _w.Height) _before = new int[width * _w.Height];
        Array.Fill(_before, -3); // -3 unbekannt, -2 gesperrt, -1 Anfang
        void Visit(int x, int y, int at) { if (!_w.InBounds(x, y) || _before[y * width + x] != -3) return; if (!open(x, y)) { _before[y * width + x] = -2; return; } _before[y * width + x] = at; queue.Enqueue(y * width + x); seen++; }
        foreach (var (x, y) in from) Visit(x, y, -1);
        while (queue.TryDequeue(out int at) && seen < limit)
        {
            int x = at % width, y = at / width;
            if (there(x, y)) { var way = new List<(int, int)>(); for (int k = at; k >= 0; k = _before[k]) way.Add((k % width, k / width)); way.Reverse(); return way; }
            for (var d = Dir.East; d <= Dir.North; d++) Visit(x + d.Dx(), y + d.Dy(), at);
        }
        return null;
    }

    (EntityKind kind, int x, int y, Dir dir)? _later;
    int FreeSockets(City c) => c.Layout.Sockets.Count(q => Lonely(c.X + q.X + q.Dir.Dx(), c.Y + q.Y + q.Dir.Dy(), null));
    /// <summary>Zusammenhängende Kabel mit ihrer Stadt und allen Anlagen, die daran hängen. Trägt das Kabel mehr als eine, schließt sich die nächste an.</summary>
    sealed class Trunk { public int City; public readonly List<Site.Line> Lines = new(); }
    readonly Dictionary<(int, int), Trunk> _trunks = new();
    /// <summary>Die Leitung, an die ein Kabel auf diesem Feld stieße. Null, wenn daneben nichts liegt oder zweierlei.</summary>
    Trunk? Beside(int x, int y)
    {
        Trunk? one = null;
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            int nx = x + d.Dx(), ny = y + d.Dy();
            if (_w.At(nx, ny) is Plant q && q.Dir == d.Opposite()) return null;
            if (_w.CableAt(nx, ny) == null) continue;
            if (!_trunks.TryGetValue((nx, ny), out var t) || one != null && one != t) return null;
            one = t;
        }
        return one;
    }
    bool Joins(int x, int y, int city, int kw) => _w.Fits(EntityKind.Cable, x, y) && (_w.At(x, y) is null or Belt) && Beside(x, y) is { } t && t.City == city && t.Lines.Sum(l => NetKw(l)) + kw <= _w.CableMaxKw;
    static Plant Oven(Site.Line l) { int size = World.SizeOf(l.Plant), end = l.X + l.Length * (l.East ? 1 : -1); return new Plant(l.East ? end : end - size + 1, l.Y - 1, l.East ? Dir.East : Dir.West, l.Plant); }

    /// <summary>Kabelweg vom Kraftwerk zu einer Stadt oder zum Umspannwerk.</summary>
    List<(int x, int y)>? Cable(Plant p, int city, int kw, HashSet<(int, int)>? taken = null)
    {
        bool Joins(int x, int y) => this.Joins(x, y, city, kw);
        int side = p.Dir == Dir.East ? p.X + p.Size : p.X - 1;
        bool There(int x, int y)
        {
            if (Joins(x, y)) return true;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                var e = _w.At(x + d.Dx(), y + d.Dy());
                if (city >= 0 ? e == _w.Cities[city] && _w.Cities[city].IsSocket(x + d.Dx(), y + d.Dy(), d.Opposite()) : e is GridStation g && g.TakesOn(d.Opposite())) return true;
            }
            return false;
        }
        return Search(Enumerable.Range(0, p.Size).Select(i => (side, p.Y + i)), (x, y) => taken?.Contains((x, y)) != true && (Lonely(x, y, p) || Joins(x, y)), There);
    }

    /// <summary>Von jedem Feld der nächste Schritt zur Stadt oder zum Umspannwerk. Fremde Leitungen darf der Weg kreuzen, folgt ihnen aber möglichst nicht. -1 am Ziel, -2 ohne Weg.</summary>
    int[] Field(int city, int strictKw = -1)
    {
        int width = _w.Width; var next = new int[width * _w.Height]; Array.Fill(next, -2); var queue = new PriorityQueue<(int At, int To, int Far), int>();
        Func<int, int, int> Cost = (x, y) => !_w.InBounds(x, y) || _w.At(x, y) is not (null or Belt) ? -1 : _w.CableAt(x, y) != null ? 12 : !_w.Fits(EntityKind.Cable, x, y) ? -1 : Lonely(x, y, null) ? 1 : 8;
        var goals = city >= 0 ? _w.Cities[city].Layout.Sockets.Select(q => (X: _w.Cities[city].X + q.X + q.Dir.Dx(), Y: _w.Cities[city].Y + q.Y + q.Dir.Dy()))
            : Enumerable.Range(0, 20).Select(i => (Side: (Dir)(i / 5), At: i % 5)).Where(q => _w.Station!.TakesOn(q.Side)).Select(q => (X: q.Side == Dir.East ? _w.Station!.X + 5 : q.Side == Dir.West ? _w.Station!.X - 1 : _w.Station!.X + q.At, Y: q.Side == Dir.South ? _w.Station!.Y + 5 : q.Side == Dir.North ? _w.Station!.Y - 1 : _w.Station!.Y + q.At));
        foreach (var (x, y) in goals) if (Cost(x, y) is > 0 and var c && _w.CableAt(x, y) == null && (strictKw < 0 || Lonely(x, y, null))) queue.Enqueue((y * width + x, -1, c), c);
        if (strictKw >= 0) // nur eigene Wege, dazu das Ende an einer Leitung dieser Stadt, die noch Platz hat
        {
            Cost = (x, y) => Lonely(x, y, null) ? 1 : -1;
            foreach (var (x, y) in _trunks.Where(t => t.Value.City == city).SelectMany(t => Enumerable.Range(0, 4).Select(d => (t.Key.Item1 + ((Dir)d).Dx(), t.Key.Item2 + ((Dir)d).Dy()))).Distinct().ToList()) if (_w.InBounds(x, y) && Joins(x, y, city, strictKw)) queue.Enqueue((y * width + x, -1, 1), 1);
        }
        while (queue.TryDequeue(out var now, out _))
        {
            if (next[now.At] != -2) continue;
            next[now.At] = now.To; int x = now.At % width, y = now.At / width;
            for (var d = Dir.East; d <= Dir.North; d++) { int nx = x + d.Dx(), ny = y + d.Dy(); if (_w.InBounds(nx, ny) && next[ny * width + nx] == -2 && Cost(nx, ny) is > 0 and var c) queue.Enqueue((ny * width + nx, now.At, now.Far + c), now.Far + c); }
        }
        return next;
    }
    List<(int x, int y)>? Across(Site.Line l, int[] next)
    {
        var p = Oven(l); int width = _w.Width, side = p.Dir == Dir.East ? p.X + p.Size : p.X - 1; List<(int, int)>? best = null;
        var taken = Site.Parts(l).Where(q => q.kind != EntityKind.Belt).SelectMany(q => Enumerable.Range(0, World.SizeOf(q.kind) * World.SizeOf(q.kind)).Select(i => (q.x + i % World.SizeOf(q.kind), q.y + i / World.SizeOf(q.kind)))).ToHashSet();
        for (int i = 0; i < p.Size; i++)
        {
            int at = (p.Y + i) * width + side; if (!_w.InBounds(side, p.Y + i) || next[at] == -2) continue;
            var way = new List<(int, int)>(); for (; at >= 0; at = next[at]) way.Add((at % width, at / width));
            if (!way.Exists(taken.Contains) && (best == null || way.Count < best.Count)) best = way;
        }
        return best;
    }

    long CostOf(Site.Line l, int cable)
    {
        long sum = cable * _w.CostOf(EntityKind.Cable) + _w.CostOf(l.Plant) + (l.Plant == EntityKind.Plant3 ? _w.CostOf(EntityKind.Purifier) : 0); int mines = _w.Miners.Count, mills = _w.Mills.Count;
        foreach (var (k, _, _, _) in Site.Parts(l)) sum += k == EntityKind.Miner ? World.PriceOf(k, mines++) : k == EntityKind.Mill ? World.PriceOf(k, mills++) : k == l.Plant ? 0 : _w.CostOf(k);
        return sum;
    }

    /// <summary>Baut eine Reihe Minen samt Kraftwerk und Kabel. City -1 ist das Umspannwerk.</summary>
    bool Extend(int city, EntityKind plant, int mines, long budget = long.MaxValue, bool poor = false, bool dust = false)
    {
        double x = city >= 0 ? Site.Middle(_w.Cities[city], true) : _w.Station!.X, y = city >= 0 ? Site.Middle(_w.Cities[city], false) : _w.Station!.Y;
        (Site.Line Line, List<(int x, int y)> Way)? best = null; int tried = 0; int[]? own = null;
        foreach (var l in Places(plant, mines, x, y, 1000, mines * 3, dust: dust))
        {
            if (++tried > 80 || best != null && tried > 5) break;
            if (Across(l, own ??= Field(city, NetKw(l))) is not { } way || CostOf(l, way.Count) - (poor ? 11 : 0) > budget) continue;
            if ((best == null || way.Count < best.Value.Way.Count) && !Walls(l) && Watery(l, way)) best = (l, way);
        }
        // Ist alles von den eigenen Kabeln umstellt, geht es quer durch sie hindurch. Dann hängen beide Netze zusammen
        int[]? field = null;
        if (best == null) foreach (var l in Places(plant, mines, x, y, 1000, mines * 3, dust: dust).Take(25)) if (Across(l, field ??= Field(city)) is { } way && CostOf(l, way.Count) <= budget && !Walls(l) && Watery(l, way)) { best = (l, way); break; }
        // Und wenn nirgends Pumpen direkt daneben passen, kommt das Wasser eben über ein Rohr
        if (best == null && _w.Wet) foreach (var l in Places(plant, mines, x, y, 1000, mines * 3, dust: dust).Take(25)) if (Across(l, field ??= Field(city)) is { } way && CostOf(l, way.Count) <= budget && !Walls(l)) { best = (l, way); break; }
        if (best is not { } b) return Fail($"kein Platz für {plant} mit {mines} Minen zu {(city < 0 ? "Umspannwerk" : _w.Cities[city].Name)}, {tried} Plätze versucht, {(city < 0 ? 0 : FreeSockets(_w.Cities[city]))} freie Anschlüsse");
        if (!Pay(CostOf(b.Line, b.Way.Count) - (poor ? 11 : 0))) return Fail("zu wenig Geld");
        var parts = Site.Parts(b.Line).ToList();
        if (poor) { _later = parts.FindLast(q => q.kind == EntityKind.Miner); parts.Remove(_later.Value); }
        foreach (var (kind, px, py, dir) in parts) if (!Put(kind, px, py, dir)) return false;
        var p = (Plant)_w.At(Oven(b.Line).X, Oven(b.Line).Y)!;
        Lines.Add((b.Line, city));
        if (!Irrigate(p)) return false;
        if (!Fuel(p)) return false;
        var cable = Cable(p, city, NetKw(b.Line)) ?? Across(b.Line, Field(city)) ?? b.Way;
        var trunk = Beside(cable[^1].x, cable[^1].y) ?? new Trunk { City = city };
        foreach (var (cx, cy) in cable) { if (_w.CableAt(cx, cy) != null) { First("Kabelnetze gekreuzt"); continue; } if (!Put(EntityKind.Cable, cx, cy, Dir.East)) return false; _trunks[(cx, cy)] = trunk; }
        trunk.Lines.Add(b.Line);
        First(plant switch { EntityKind.Plant => "Kraftwerk 1 am Netz", EntityKind.Plant2 => "Kraftwerk 2 am Netz", _ => "Kraftwerk 3 am Netz" });
        return true;
    }

    /// <summary>Ist am Wasseranschluss dieser geplanten Reihe Platz für alle Grundwasserpumpen, eine hinter der anderen?</summary>
    bool Watery(Site.Line l, List<(int x, int y)> way)
    {
        if (!_w.Wet) return true;
        var p = Oven(l);
        return Array.Exists(OilRules.PortsAt(l.Plant, p.X, p.Y, p.Dir), port => Watery(l, way, port));
    }
    bool Watery(Site.Line l, List<(int x, int y)> way, Port port)
    {
        (int x, int y) at = (port.X + port.Side.Dx(), port.Y + port.Side.Dy()); var side = port.Side.Opposite();
        var taken = Site.Parts(l).SelectMany(q => Enumerable.Range(0, World.SizeOf(q.kind) * World.SizeOf(q.kind)).Select(i => (q.x + i % World.SizeOf(q.kind), q.y + i / World.SizeOf(q.kind)))).Concat(way).ToHashSet();
        for (int i = l.Plant == EntityKind.Plant3 ? -1 : 0; i < WellsFor(l.Plant); i++) // vor Kraftwerk 3 zuerst die Aufbereitung
        {
            bool found = false; var kind = i < 0 ? EntityKind.Purifier : EntityKind.WellPump; int size = World.SizeOf(kind);
            for (var d = Dir.East; d <= Dir.North && !found; d++) for (int k = 0; k < size * size && !found; k++)
            {
                int x = at.x - k % size, y = at.y - k / size; var ports = OilRules.PortsAt(kind, x, y, d); int mine = Array.FindIndex(ports, o => o.X == at.x && o.Y == at.y && o.Side == side && (i >= 0 || o.Gives));
                if (mine < 0 || !_w.Fits(kind, x, y) || Enumerable.Range(0, size * size).Any(j => taken.Contains((x + j % size, y + j / size)))) continue;
                for (int j = 0; j < size * size; j++) taken.Add((x + j % size, y + j / size));
                var on = ports[1 - mine]; at = (on.X + on.Side.Dx(), on.Y + on.Side.Dy()); side = on.Side.Opposite(); found = true;
            }
            if (!found) return false;
        }
        return true;
    }
    int WellsFor(EntityKind plant) => (Math.Min(WaterRules.PipeGrams, _w.ThirstOf(plant)) + WaterRules.WellGrams - 1) / WaterRules.WellGrams;

    /// <summary>Stellt Grundwasserpumpen an den Anschluss, bis es für volle Leistung reicht: eine hinter die andere, und wo das nicht geht, am Rohr.</summary>
    bool Irrigate(Plant p)
    {
        if (!p.NeedsWater) return true;
        var cleaner = p.Kind == EntityKind.Plant3 ? _w.Boosters.FirstOrDefault(b => b.Cleans && b.Out.Net == p.Ports[0].Net) : null;
        if (p.Kind == EntityKind.Plant3 && cleaner == null) // steht nicht direkt daneben, sonst käme es hier nicht hin
        {
            foreach (var o in p.Ports) if (Spot(o.X + o.Side.Dx(), o.Y + o.Side.Dy(), [], o.Side.Opposite(), EntityKind.Purifier) is { } c)
            {
                if (!Put(EntityKind.Purifier, c.x, c.y, c.d)) return false;
                Tick(); cleaner = (Booster)_w.At(c.x, c.y)!; Wire(cleaner); First("Wasseraufbereitung steht"); break;
            }
            if (cleaner == null) return Fail($"kein Platz für die Aufbereitung am Kraftwerk bei {p.X},{p.Y}");
        }
        Port[] ends = cleaner != null ? [cleaner.In] : p.Ports; var first = ends[0];
        for (int i = 0; i < 20; i++)
        {
            int have = _w.WaterPumps.Count(u => u.Ports[0].Net == first.Net), need = WellsFor(p.Kind);
            if (have >= need) return true;
            var open = ends.Concat(_w.WaterPumps.Where(u => u.Ports[0].Net == first.Net).SelectMany(u => u.Ports)).Where(o => _w.At(o.X + o.Side.Dx(), o.Y + o.Side.Dy()) == null && _w.PipeAt(o.X + o.Side.Dx(), o.Y + o.Side.Dy()) == null).Select(o => (x: o.X + o.Side.Dx(), y: o.Y + o.Side.Dy(), o.Side)).ToList();
            (int x, int y, Dir d)? at = null; var way = new List<(int x, int y)>();
            foreach (var o in open) if ((at = Spot(o.x, o.y, [], o.Side.Opposite())) != null) break;
            if (at == null) // kein Platz direkt davor, also ein Stück Rohr
            {
                var before = new Dictionary<(int, int), (int, int)?>(); var queue = new Queue<(int x, int y)>(); bool pipes = _w.Pipes.Any(q => q.Main.Net == first.Net);
                foreach (var c in pipes ? _w.Pipes.Where(q => q.Main.Net == first.Net).Select(q => (q.X, q.Y)) : open.Select(o => (o.x, o.y))) if (pipes || _w.Fits(EntityKind.Pipe, c.Item1, c.Item2)) { before[c] = null; queue.Enqueue(c); }
                while (at == null && before.Count < 3000 && queue.TryDequeue(out var c))
                {
                    way.Clear(); for ((int, int)? k = c; k != null; k = before[k.Value]) way.Add(k.Value);
                    for (var d = Dir.East; d <= Dir.North && at == null; d++) at = Spot(c.x + d.Dx(), c.y + d.Dy(), way, d.Opposite());
                    for (var d = Dir.East; d <= Dir.North; d++) { var n = (x: c.x + d.Dx(), y: c.y + d.Dy()); if (_w.InBounds(n.x, n.y) && _w.Fits(EntityKind.Pipe, n.x, n.y) && _w.PipeAt(n.x, n.y) == null && before.TryAdd(n, c)) queue.Enqueue(n); }
                }
                way.Reverse();
                for (int k = 0; at != null && k < way.Count; k++)
                {
                    var (x, y) = way[k]; if (_w.PipeAt(x, y) != null) continue;
                    if (!Pay(_w.CostOf(EntityKind.Pipe)) || !Go(x, y, 1)) return Fail($"Rohr bei {x},{y}");
                    var d = k == 0 ? Dir.East : way[k].x > way[k - 1].x ? Dir.East : way[k].x < way[k - 1].x ? Dir.West : way[k].y > way[k - 1].y ? Dir.South : Dir.North;
                    if (_w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, k == 0 ? PipeRules.Single : PipeRules.Drawn) == 0) return Fail($"Rohr bei {x},{y} geht nicht");
                    Tick(); First("Wasserrohr gelegt");
                }
            }
            if (at == null && open.Count == 0 && _w.Pipes.All(q => q.Main.Net != first.Net)) // die Reihe steht irgendwo an: weg damit, und gleich ein Rohr
            {
                foreach (var u in _w.WaterPumps.Where(u => u.Ports[0].Net == first.Net).ToList()) { if (!Go(u.X, u.Y, 2) || _w.Do(CommandType.Remove, u.X, u.Y) == 0) return Fail($"Pumpe bei {u.X},{u.Y} lässt sich nicht abreißen"); Tick(); }
                var o = first; int x = o.X + o.Side.Dx(), y = o.Y + o.Side.Dy();
                if (!Go(x, y, 1) || _w.Do(CommandType.Plan, x, y, EntityKind.Pipe, Dir.East, PipeRules.Single) == 0) return Fail($"kein Rohr am Anschluss bei {x},{y}");
                Tick(); First("Pumpen auf ein Rohr umgestellt"); continue;
            }
            if (at is not { } s) return Fail($"kein Platz für eine Grundwasserpumpe am Kraftwerk bei {p.X},{p.Y}");
            if (!Put(EntityKind.WellPump, s.x, s.y, s.d)) return false;
            First("Grundwasserpumpe steht"); Tick();
            Wire((WaterPump)_w.At(s.x, s.y)!);
        }
        return Fail($"das Kraftwerk bei {p.X},{p.Y} bekommt nicht genug Pumpen");

        // Pumpe, deren Anschluss genau auf diesem Feld sitzt und zu dieser Seite zeigt
        (int x, int y, Dir d)? Spot(int px, int py, List<(int x, int y)> keep, Dir side, EntityKind kind = EntityKind.WellPump)
        {
            int size = World.SizeOf(kind);
            for (var d = Dir.East; d <= Dir.North; d++)
                for (int dy = 1 - size; dy <= 0; dy++) for (int dx = 1 - size; dx <= 0; dx++)
                    if (_w.Fits(kind, px + dx, py + dy) && !keep.Exists(c => c.x - px - dx is var ox && c.y - py - dy is var oy && ox >= 0 && ox < size && oy >= 0 && oy < size) && Array.Exists(OilRules.PortsAt(kind, px + dx, py + dy, d), o => (kind != EntityKind.Purifier || o.Gives) && o.X == px && o.Y == py && o.Side == side)) return (px + dx, py + dy, d);
            return null;
        }
    }

    /// <summary>Stellt Masten, bis die Anlage Strom hat. Reicht es nicht hin, läuft sie mit einem Viertel.</summary>
    void Wire(Entity e)
    {
        for (int poles = 0; poles < 4 && e.Feeder == null; poles++)
        {
            (int x, int y)? best = null; double score = double.MaxValue;
            foreach (var q in _w.Poles.Where(q => Math.Abs(q.X - e.X) + Math.Abs(q.Y - e.Y) < 40))
                for (int dy = -8; dy <= 8; dy++) for (int dx = -8; dx <= 8; dx++)
                    if (dx * dx + dy * dy <= 64 && _w.Fits(EntityKind.Pole, q.X + dx, q.Y + dy) && Pole.DistanceTo(q.X + dx, q.Y + dy, e.X, e.Y, e.Size) is var far && Math.Max(far, 3) < score) { best = (q.X + dx, q.Y + dy); score = Math.Max(far, 3); }
            if (best is not { } m || !Put(EntityKind.Pole, m.x, m.y, Dir.East)) break;
            Tick();
        }
    }

    readonly int[] _extra, _feeds; readonly long[] _coalAgain;
    /// <summary>Kohle per Band für die Industriestadt. Die Minen bekommen Strom über ein Kabel vom nächsten Netz.</summary>
    bool FeedCoal(int city)
    {
        var c = _w.Cities[city]; int tried = 0, noWay = 0;
        foreach (var l in new[] { 6, 4 }.SelectMany(mines => Places(EntityKind.Mill, mines, Site.Middle(c, true), Site.Middle(c, false), 400, mines * 3, false).Take(25))) // die Mühle steht nur als Platzhalter am Ende
        {
            tried++;
            int step = l.East ? 1 : -1, end = l.X + l.Length * step;
            var parts = Site.Parts(l).Where(q => q.kind != EntityKind.Mill).ToList();
            var taken = parts.SelectMany(q => Enumerable.Range(0, World.SizeOf(q.kind) * World.SizeOf(q.kind)).Select(i => (q.x + i % World.SizeOf(q.kind), q.y + i / World.SizeOf(q.kind)))).ToHashSet();
            bool Free(int x, int y) => !taken.Contains((x, y)) && _w.At(x, y) == null && _w.Fits(EntityKind.Belt, x, y) && !Enumerable.Range(0, 4).Any(d => _w.At(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) is Belt or Plant);
            bool There(int x, int y) => Enumerable.Range(0, 4).Any(d => _w.At(x + ((Dir)d).Dx(), y + ((Dir)d).Dy()) == c);
            var way = Search([(end, l.Y)], Free, There);
            if (way == null) { noWay++; continue; }
            var wire = Search(_w.Cables.SelectMany(k => Enumerable.Range(0, 4).Select(d => (k.X + ((Dir)d).Dx(), k.Y + ((Dir)d).Dy()))), (x, y) => _w.Fits(EntityKind.Cable, x, y) && (_w.At(x, y) is null or Belt) && !taken.Contains((x, y)), (x, y) => parts.Exists(q => q.kind == EntityKind.Pole && Math.Abs(q.x - x) + Math.Abs(q.y - y) == 1));
            if (wire == null) continue;
            if (!Pay(way.Count + wire.Count * 2 + 6 * World.PriceOf(EntityKind.Miner, _w.Miners.Count + 5) + 50)) return Fail("zu wenig Geld für Kohle");
            foreach (var q in parts) if (!Put(q.kind, q.x, q.y, q.dir)) return false;
            for (int i = 0; i < way.Count; i++)
            {
                var (x, y) = way[i]; Dir dir = default;
                for (var d = Dir.East; d <= Dir.North; d++) if (i + 1 < way.Count ? way[i + 1] == (x + d.Dx(), y + d.Dy()) : _w.At(x + d.Dx(), y + d.Dy()) == c) { dir = d; break; }
                if (!Put(EntityKind.Belt, x, y, dir)) return false;
            }
            foreach (var (x, y) in wire) if (!Put(EntityKind.Cable, x, y, Dir.East)) return false;
            First("Kohleband zur Industriestadt");
            return true;
        }
        return Fail($"kein Kohleweg zu {c.Name}, {tried} Plätze versucht, {noWay} Mal kein Weg fürs Band");
    }

    // ---- Entscheiden ----

    /// <summary>Upgrades, Gehilfen, Forschung und Verträge, sobald sie im Verhältnis zu den Einnahmen billig sind.</summary>
    void Shop()
    {
        long rate = Math.Max(20, _w.IncomePerMinute);
        for (int i = 0; i < 4; i++)
        {
            var u = Enum.GetValues<Upgrade>().Where(u => _w.CostOf(u) > 0 && _w.IsVisible(u) && Worth(u)).OrderBy(u => _w.LevelOf(u) * World.MaxUpgradeLevel / UpgradeRules.MostOf(u) - (u == Upgrade.CableCapacity ? 2 : 0)).ThenBy(u => _w.CostOf(u)).FirstOrDefault((Upgrade)255);
            if ((int)u >= World.UpgradeCount || _w.Money < _w.CostOf(u) || _w.CostOf(u) > rate * 8 || _w.Plants.Count < 2) break;
            if (_w.Do(CommandType.BuyUpgrade, (int)u) == 0) break;
            First("Upgrade gekauft");
        }
        if (_w.NextHelper is { } h && h.Cost < rate * 5 && _w.Money > h.Cost * 2 && _w.Do(CommandType.BuyHelper) > 0) First("Gehilfe gekauft");
        foreach (var t in ResearchTree.All) if (_w.CanResearch(t.Tech) && _w.Do(CommandType.Research, (int)t.Tech) > 0) { First("etwas erforscht"); Log?.Invoke("erforscht: " + t.Name); }
        for (int i = 0; i < _w.Cities.Count; i++)
            if (_w.Cities[i] is { Built: true, Offer: { Fits: true } o } c && c.SpareKw > o.NeedKw * 5 / 4 && _w.Do(CommandType.SignContract, i) > 0) { First("Vertrag unterschrieben"); Log?.Invoke($"Vertrag mit {c.Name}: {o.Kw / 1000} MW"); }
    }

    /// <summary>Ein Kraftwerk-Level baut er nur aus, solange es einen guten Teil seines Stroms macht.</summary>
    bool Worth(Upgrade u)
    {
        if (u is not (Upgrade.Plant1 or Upgrade.Plant2 or Upgrade.Plant3)) return true;
        if (u == Upgrade.Plant3) return _w.Plants.Any(p => p.Kind == EntityKind.Plant3); // davon kommen noch mehr
        return _w.Plants.Where(p => UpgradeRules.Of(p.Kind) == u).Sum(p => (long)_w.MaxKwOf(p.Kind)) * 4 >= _w.Plants.Sum(p => (long)_w.MaxKwOf(p.Kind));
    }

    /// <summary>Was eine Anlage auf Dauer ans Netz bringt, mit dem Tempo von jetzt.</summary>
    int NetKw(Site.Line l, int? most = null)
    {
        double coal = Math.Min(l.Mines * Math.Min(l.CoalCells / 4.0 / l.Mines * _w.MinerRate(4), l.Dust ? _w.MillRate : 1e9), _w.BeltMaxRate); // Stück je Sekunde
        var spec = PlantSpec.Of(l.Plant); int full = most ?? (l.Plant == EntityKind.Plant3 ? Math.Min(_w.MaxKwOf(l.Plant), WaterRules.PurifierGrams * WaterRules.PerGram) : _w.MaxKwOf(l.Plant));
        double made = Math.Min(coal * PowerRules.CoalEnergy / World.TicksPerSecond * (l.Dust ? spec.DustPercent : spec.CoalPercent) / 100, full);
        return (int)Math.Min(made - l.Mines * (_w.MinerKw + (l.Dust ? _w.MillKw : 0)) - (l.Plant == EntityKind.Plant3 ? WaterRules.PurifierKw : 0), _w.CableMaxKw);
    }
    int Have(int city) => Lines.Where(l => l.City == city).Sum(l => NetKw(l.Line));
    int Want(int city) { var c = _w.Cities[city]; return (int)(c.PeakKw * (108L + c.Type.ReservePercent + _extra[city]) / 100); }

    void Lab()
    {
        if (!_w.LabsFree || _w.Labs.Count >= 3 || _w.CostOf(EntityKind.Lab) > _w.IncomePerMinute * 2 || _w.Money < _w.CostOf(EntityKind.Lab) * 2) return;
        foreach (var p in _w.Poles.Reverse().Take(60))
            for (int dy = -6; dy <= 4; dy++)
                for (int dx = -6; dx <= 4; dx++)
                    if (_w.Fits(EntityKind.Lab, p.X + dx, p.Y + dy) && Pole.DistanceTo(p.X, p.Y, p.X + dx, p.Y + dy, 3) <= PoleRules.Reach && Way((int)_w.Player.X, (int)_w.Player.Y, (x, y) => Far(x + 0.5, y + 0.5, p.X + dx, p.Y + dy, 3) < 3) != null)
                    { if (Put(EntityKind.Lab, p.X + dx, p.Y + dy, Dir.East)) First("Labor gebaut"); return; }
    }

    /// <summary>Der echte Anfang mit 120 $: von Hand Kohle hacken, eine Mine, ein Kraftwerk mit Pumpe, ein Kabel zur ersten Stadt. Die zweite Mine kommt vom ersten verdienten Geld.</summary>
    public void Begin(bool secondMine = true)
    {
        if (!Dig(_w.StartX, _w.StartY, 14)) throw new Stuck("Am Start gibt es keine Kohle zum Hacken");
        if (!Extend(0, EntityKind.Plant, 2, _w.Money, true)) throw new Stuck("Die erste Anlage geht mit dem Startgeld nicht");
        if (secondMine && _later is { } mine) Put(mine.kind, mine.x, mine.y, mine.dir);
    }

    /// <summary>Vom ersten Handgriff bis alle Städte fertig gebaut und hell sind.</summary>
    public void BuildCities()
    {
        Begin();
        while (!_w.Cities.All(c => c.Complete))
        {
            Shop(); Lab(); foreach (var p in _w.Plants.ToList()) Irrigate(p);
            for (int i = 0; i < _w.Cities.Count; i++)
                if (_w.Cities[i] is { WantsCoal: true, Connected: true, Built: false } c && _feeds[i] < 6 && _w.Tick >= _coalAgain[i] && (_feeds[i] == 0 || c.Limit == CityLimit.NoCoal))
                { if (FeedCoal(i)) _feeds[i]++; _coalAgain[i] = _w.Tick + 15 * 60 * World.TicksPerSecond; }
            // Der Reihe nach, was noch zu wenig hat. Danach, was trotzdem dunkel ist oder nicht weiterwächst
            var lack = Enumerable.Range(0, _w.Cities.Count).Where(i => Have(i) < Want(i)).ToList();
            if (lack.Count == 0) { int more = _w.Cities.ToList().FindIndex(c => c.Limit is CityLimit.NoPower or CityLimit.NoSpare or CityLimit.NoReserve); if (more >= 0) { _extra[more] += 10; lack.Add(more); } }
            bool big = _w.StateOf(EntityKind.Plant2) == BuildState.Free && _w.IncomePerMinute > 200;
            if (!lack.Any(i => big ? Room(i) : Extend(i, EntityKind.Plant, 4))) Wait(20);
            // Drei Stunden ohne ein neues Haus in irgendeiner Stadt heißt: Hier geht es nicht weiter
            int size = _w.Cities.Sum(c => c.Steps);
            if (size != _size) (_size, _grown) = (size, _w.Tick);
            else if (_w.Tick - _grown > 3 * 72000) throw new Stuck("Seit drei Stunden wächst keine Stadt mehr: " + string.Join(", ", _w.Cities.Where(c => !c.Built).Select(c => $"{c.Name} {c.Limit}")));
        }
    }
    int _size; long _grown;

    /// <summary>Erst die große Anlage, und wo die nicht mehr hinpasst, eine kleinere.</summary>
    bool Room(int city)
    {
        foreach (int mines in new[] { 8, 6, 4 }) { if (_full.TryGetValue((city, mines), out long until) && _w.Tick < until) continue; foreach (var (plant, dust) in Cheapest(mines)) if (Extend(city, plant, mines, dust: dust)) return true; _full[(city, mines)] = _w.Tick + 20 * 60 * World.TicksPerSecond; }
        return false;
    }
    readonly Dictionary<(int, int), long> _full = new();

    /// <summary>Mit was für einer Anlage ein Kilowatt gerade am wenigsten kostet, die billigste zuerst. Kraftwerk 3 rechnet er so, wie es ausgebaut dasteht, samt einem Zehntel vom Rest des Ausbaus.</summary>
    List<(EntityKind Plant, bool Dust)> Cheapest(int mines)
    {
        var all = new List<(EntityKind Plant, bool Dust)> { (EntityKind.Plant2, false) };
        if (Grinds || Third) all.Add((EntityKind.Plant2, true));
        if (Third && _w.StateOf(EntityKind.Plant3) == BuildState.Free) { all.Add((EntityKind.Plant3, false)); all.Add((EntityKind.Plant3, true)); }
        if (all.Count == 1) return all;
        static double Sum(EntityKind k, int have, int n) => Enumerable.Range(have, n).Sum(i => (double)World.PriceOf(k, i));
        double PerKw((EntityKind Plant, bool Dust) o)
        {
            bool third = o.Plant == EntityKind.Plant3; int stage = _w.LevelOf(UpgradeRules.Of(o.Plant)), most = third ? WaterRules.PurifierGrams * WaterRules.PerGram : _w.MaxKwOf(o.Plant);
            double net = NetKw(new(o.Plant, 0, 0, true, mines, mines * 4, o.Dust), most), water = Math.Min(net, most) / WaterRules.PerGram / WaterRules.WellGrams;
            double cost = World.PriceOf(o.Plant, _w.Plants.Count(p => p.Kind == o.Plant)) + Sum(EntityKind.Miner, _w.Miners.Count, mines) + (o.Dust ? Sum(EntityKind.Mill, _w.Mills.Count, mines) : 0) + Sum(EntityKind.WellPump, _w.WaterPumps.Count, (int)water + 1);
            if (third) { cost += World.PriceOf(EntityKind.Purifier, _w.Boosters.Count(b => b.Cleans)); for (int i = stage; i < UpgradeRules.Stages - 1; i++) cost += 2_000 * Math.Pow(2.5, i) / 10; }
            return cost / Math.Max(1, net);
        }
        return [.. all.OrderBy(PerKw)];
    }
    int _misses;

    /// <summary>Umspannwerk, Fernleitung und ein Tag samt Nacht ohne Ausfall.</summary>
    public void Leave()
    {
        // Nahe am Rand, wo viel Kohle liegt
        var spots = new List<(double Score, int X, int Y, Dir Dir, int Tx, int Ty)>();
        for (int y = 10; y < _w.Height - 15; y += 6)
            for (int x = 10; x < _w.Width - 15; x += 6)
            {
                var (dir, far) = _w.MapEdge(x + 1, y + 1);
                if (far > 2 * 55 || far < 2 * 22 || !_w.Fits(EntityKind.GridStation, x, y)) continue;
                int along = far / 2 - 12, tx = x + 1 + dir.Dx() * along, ty = y + 1 + dir.Dy() * along;
                if (along < 6 || along > 36 || !_w.Fits(EntityKind.GridTower, tx, ty) || _w.EdgeAt(tx, ty) != dir) continue;
                double coal = _map.Coal.Sum(f => Math.Abs(f.X - x) + Math.Abs(f.Y - y) is var d && d < 150 ? f.Radius * f.Radius * (1 - d / 200.0) : 0);
                spots.Add((coal, x, y, dir, tx, ty));
            }
        if (spots.Count == 0) throw new Stuck("Kein Platz für ein Umspannwerk am Kartenrand");
        bool stands = false;
        foreach (var s in spots.OrderByDescending(s => s.Score).Take(5))
            if (Put(EntityKind.GridStation, s.X, s.Y, s.Dir)) { if (!Put(EntityKind.GridTower, s.Tx, s.Ty, Dir.East)) throw new Stuck("Der Fernmast geht nicht"); stands = true; break; }
        Wait(1);
        if (!stands || !_w.LineComplete) throw new Stuck("Die Fernleitung reicht nicht hinaus");
        First("Fernleitung reicht hinaus");
        for (int i = 0; !_w.FinaleDone; i++)
        {
            Shop(); foreach (var p in _w.Plants.ToList()) Irrigate(p);
            int dark = _w.Cities.ToList().FindIndex(c => !c.FullyLit);
            if (dark >= 0 && _w.Finale == FinaleStage.Power && i % 6 == 5) Room(dark);
            else if (Have(-1) < _w.FinaleKw * 5 / 4 && !Room(-1) && ++_misses > 40) throw new Stuck("Das Umspannwerk bekommt nicht genug Strom");
            else if (i % 60 == 59 && _w.Finale == FinaleStage.Power && !_w.ExportFull) Room(-1);
            Wait(10);
        }
        First("Region abgeschlossen");
    }

    public string Summary() => $"{_w.Tick / 1200 / 60.0:0.0} h, {_w.Plants.Count} Kraftwerke, {_w.Miners.Count} Minen, {_w.Cables.Count} Kabel, {_w.Belts.Count} Bänder, {_w.Labs.Count} Labore, {_w.Cities.Count(c => c.Built)} von {_w.Cities.Count} Städten fertig, Geld {_w.Money:N0}, {_w.IncomePerMinute:N0} $/min, {Failures} Fehlversuche, Rechenzeit {Spent.TotalSeconds:0} s, langsamster Schritt {Slowest.TotalMilliseconds:0} ms";
}
