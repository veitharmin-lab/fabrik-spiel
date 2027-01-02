using Fabrik.Sim;

/// <summary>Versorgt Kraftwerke der Laborvorlagen mit Wasser: Grundwasserpumpen, Rohre und Masten, ohne Rücksicht auf Geld und Wege.</summary>
static class Irrigation
{
    /// <summary>Stellt so viele Grundwasserpumpen mit Rohr und Mast auf, wie die Leitung dieses Kraftwerks bei voller Leistung braucht.</summary>
    public static bool Irrigate(World w, Plant p)
    {
        var bad = new HashSet<(int, int)>(); // dort käme kein Strom hin
        for (int i = 0; i < 60; i++)
        {
            var net = p.Ports[0].Net;
            if (w.WaterPumps.Where(u => u.Ports[0].Net == net).Sum(u => u.Most) >= w.Plants.Where(q => q.NeedsWater && q.Ports[0].Net == net).Sum(q => w.ThirstOf(q.Kind))) return true;
            // Von den freien Anschlüssen und den Rohren dieser Leitung aus das nächste Feld suchen, an das eine Pumpe passt
            var ends = w.Plants.Where(q => q.NeedsWater && q.Ports[0].Net == net).SelectMany(q => q.Ports).Concat(w.WaterPumps.Where(u => u.Ports[0].Net == net).SelectMany(u => u.Ports))
                .Select(o => (x: o.X + o.Side.Dx(), y: o.Y + o.Side.Dy(), o.Side)).Where(o => w.InBounds(o.x, o.y) && w.At(o.x, o.y) == null && w.PipeAt(o.x, o.y) == null).ToList();
            (int x, int y, Dir d)? at = null; var way = new List<(int x, int y)>();
            foreach (var o in ends) if ((at = Spot(o.x, o.y, [], o.Side.Opposite())) != null) break;
            if (at == null)
            {
                var before = new Dictionary<(int, int), (int, int)?>(); var queue = new Queue<(int x, int y)>();
                foreach (var q in w.Pipes.Where(q => q.Main.Net == net)) if (before.TryAdd((q.X, q.Y), null)) queue.Enqueue((q.X, q.Y));
                foreach (var o in ends) if (w.Fits(EntityKind.Pipe, o.x, o.y) && before.TryAdd((o.x, o.y), null)) queue.Enqueue((o.x, o.y));
                while (at == null && before.Count < 6000 && queue.TryDequeue(out var c))
                {
                    way.Clear(); for ((int, int)? k = c; k != null; k = before[k.Value]) way.Add(k.Value);
                    for (var d = Dir.East; d <= Dir.North && at == null; d++) at = Spot(c.x + d.Dx(), c.y + d.Dy(), way, d.Opposite());
                    for (var d = Dir.East; d <= Dir.North; d++) { var n = (x: c.x + d.Dx(), y: c.y + d.Dy()); if (w.InBounds(n.x, n.y) && w.Fits(EntityKind.Pipe, n.x, n.y) && w.PipeAt(n.x, n.y) == null && before.TryAdd(n, c)) queue.Enqueue(n); }
                }
                if (at == null) return false;
                way.Reverse();
                for (int k = 0; k < way.Count; k++)
                {
                    var (x, y) = way[k]; if (w.PipeAt(x, y) != null) continue;
                    var d = k == 0 ? Dir.East : way[k].x > way[k - 1].x ? Dir.East : way[k].x < way[k - 1].x ? Dir.West : way[k].y > way[k - 1].y ? Dir.South : Dir.North;
                    if (!Put(w, EntityKind.Pipe, x, y, d, k == 0 ? PipeRules.Single : PipeRules.Drawn)) return false;
                }
            }
            var s = at!.Value;
            if (!Put(w, EntityKind.WellPump, s.x, s.y, s.d)) return false;
            w.Step(); // erst danach steht fest, wer an welchem Mast hängt
            if (w.At(s.x, s.y)!.Feeder == null && !Power(w, s.x, s.y)) { w.Do(CommandType.Remove, s.x, s.y); w.Step(); if (w.At(s.x, s.y) != null) return false; bad.Add((s.x, s.y)); }
        }
        return false;

        // Pumpe, deren Anschluss genau auf diesem Feld sitzt und zu dieser Seite zeigt
        (int x, int y, Dir d)? Spot(int px, int py, List<(int x, int y)> keep, Dir side)
        {
            for (var d = Dir.East; d <= Dir.North; d++)
                for (int dy = -1; dy <= 0; dy++) for (int dx = -1; dx <= 0; dx++)
                    if (!bad.Contains((px + dx, py + dy)) && w.Fits(EntityKind.WellPump, px + dx, py + dy) && !keep.Exists(c => c.x - px - dx is 0 or 1 && c.y - py - dy is 0 or 1) && Array.Exists(OilRules.PortsAt(EntityKind.WellPump, px + dx, py + dy, d), o => o.X == px && o.Y == py && o.Side == side)) return (px + dx, py + dy, d);
            return null;
        }
    }

    /// <summary>So wenige Masten wie möglich, vom nächsten Kraftwerk oder einem Mast mit Strom bis zur Pumpe.</summary>
    static bool Power(World w, int px, int py)
    {
        const int Far = 45; var links = (from dy in Enumerable.Range(-9, 19) from dx in Enumerable.Range(-9, 19) where dx * dx + dy * dy is > 0 and <= 81 orderby -(dx * dx + dy * dy) select (dx, dy)).ToArray();
        bool Open((int x, int y) c) => Math.Abs(c.x - px) <= Far && Math.Abs(c.y - py) <= Far && w.InBounds(c.x, c.y) && w.PipeAt(c.x, c.y) == null && w.Fits(EntityKind.Pole, c.x, c.y);
        bool There((int x, int y) c) => Pole.DistanceTo(c.x, c.y, px, py, 2) <= PoleRules.Reach;
        var before = new Dictionary<(int x, int y), (int x, int y)?>(); var queue = new Queue<(int x, int y)>();
        void First((int x, int y) c) { if (Open(c) && before.TryAdd(c, null)) queue.Enqueue(c); }
        foreach (var q in w.Plants) for (int y = q.Y - 4; y < q.Y + q.Size + 4; y++) for (int x = q.X - 4; x < q.X + q.Size + 4; x++) if (Pole.DistanceTo(x, y, q.X, q.Y, q.Size) <= PoleRules.Reach) First((x, y));
        foreach (var q in w.Poles.Where(q => q.Live)) foreach (var (dx, dy) in links) First((q.X + dx, q.Y + dy));
        (int x, int y)? end = before.Keys.Where(There).Select(c => ((int x, int y)?)c).FirstOrDefault();
        while (end == null && queue.TryDequeue(out var c))
            foreach (var (dx, dy) in links) { var n = (x: c.x + dx, y: c.y + dy); if (before.ContainsKey(n) || !Open(n)) continue; before[n] = c; queue.Enqueue(n); if (There(n)) { end = n; break; } }
        if (end == null) return false;
        var way = new List<(int x, int y)>(); for (var k = end; k != null; k = before[k.Value]) way.Add(k.Value);
        way.Reverse();
        foreach (var (x, y) in way) { if (!Put(w, EntityKind.Pole, x, y, Dir.East)) return false; w.Step(); }
        return w.At(px, py)!.Feeder != null;
    }

    /// <summary>Baut sofort, wo es steht, als wäre die Figur da und das Geld egal.</summary>
    static bool Put(World w, EntityKind k, int x, int y, Dir d, int how = 0)
    {
        w.Money = 1_000_000_000_000; (w.Player.X, w.Player.Y) = (x, y);
        return w.TryPlan(k, x, y, d, how) && (k == EntityKind.Pipe ? w.PipeAt(x, y) != null : w.At(x, y)?.Kind == k);
    }
}
