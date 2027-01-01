using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>
/// Rüstet die Vorlagen des Testlabors auf die Wasserregeln um: Jedes Kohlekraftwerk bekommt so viele Grundwasserpumpen, wie es bei voller Leistung braucht, mit Rohr und Strom.
/// Übernommen wird nur, was dazugehört. Zeit, Geld, Verträge, Lager und Figur bleiben, wie sie waren, und in den Rohren steht schon Wasser. Aufruf: tests labor umruesten VON NACH
/// </summary>
static class LabRefit
{
    public static bool Run(string from, string to)
    {
        Directory.CreateDirectory(to);
        var notes = Directory.GetFiles(from, "*.json").Order().AsParallel().AsOrdered().Select(f => { try { return One(f, Path.Combine(to, Path.GetFileName(f))); } catch (Exception e) { return $"FEHLER {Path.GetFileName(f)}: {e}"; } }).ToList();
        foreach (string n in notes) Console.WriteLine(n);
        return !notes.Exists(n => n.StartsWith("FEHLER"));
    }

    static string One(string from, string to)
    {
        string name = Path.GetFileNameWithoutExtension(from), before = SaveGame.Write(SaveGame.Read(File.ReadAllText(from)));
        var json = JsonNode.Parse(before)!;
        json["Wet"] = true;
        foreach (var p in json["Plants"]!.AsArray()) { p!["Dry"] = false; p["WaterKw"] = 0; }
        // Jedes Kraftwerk ist jetzt auch eine eigene, leere Leitung. Ihre Nummer kommt vor denen der Ölleute, das zeigt der Versuch
        World w; var nets = json["Energies"]?["Oil"]?["Nets"]?.AsArray(); int more = nets == null ? 0 : json["Plants"]!.AsArray().Count, place = 0;
        string held = nets?.ToJsonString() ?? "";
        while (true)
        {
            if (nets != null) { var list = JsonNode.Parse(held)!.AsArray(); for (int i = 0; i < more; i++) list.Insert(place, new JsonArray(0, 0)); json["Energies"]!["Oil"]!["Nets"] = list; }
            try { w = SaveGame.Read(json.ToJsonString()); break; } catch (InvalidDataException) when (nets != null && place < 50) { place++; }
        }
        int poles = w.Poles.Count; string off = "";
        foreach (var p in w.Plants.ToList()) if (!Irrigate(w, p)) off += $" Kraftwerk {p.X},{p.Y}";
        foreach (var u in w.WaterPumps) if (u.Feeder == null) off += $" Pumpe {u.X},{u.Y} ohne Strom";
        var (built, pipes) = (w.WaterPumps.Count, w.Pipes.Count);
        string dry = SaveGame.Write(w);
        for (int i = 0; i < 90 * World.TicksPerSecond; i++) w.Step(); // bis Wasser überall angekommen ist

        var (stand, later) = (JsonNode.Parse(dry)!, JsonNode.Parse(SaveGame.Write(w))!);
        json["Poles"] = stand["Poles"]!.DeepClone();
        json["Energies"] ??= stand["Energies"]?.DeepClone();
        if (built > 0) json["Energies"]!["Oil"] = later["Energies"]!["Oil"]!.DeepClone();
        foreach (var (p, q) in json["Plants"]!.AsArray().Zip(later["Plants"]!.AsArray())) foreach (string k in new[] { "WaterKw", "Thirst", "Lately", "Before" }) if (q![k] is { } v) p![k] = v.DeepClone(); else p!.AsObject().Remove(k);
        string after = SaveGame.Write(SaveGame.Read(json.ToJsonString()));
        File.WriteAllText(to, after);

        // Nachsehen: fünf Minuten mit und ohne Wasser nebeneinander
        var (old, wet) = (SaveGame.Read(before), SaveGame.Read(after)); var lacks = new Dictionary<WaterLack, int>();
        long sold = old.EnergySold; string minute = "";
        for (int i = 1; i <= 300 * World.TicksPerSecond; i++)
        {
            old.Step(); wet.Step();
            if (i % World.TicksPerSecond == 0) foreach (var p in wet.Plants) if (wet.WaterLackOf(p) is not WaterLack.None and var lack) lacks[lack] = lacks.GetValueOrDefault(lack) + 1;
            if (i == 60 * World.TicksPerSecond) minute = $"nach 1 min {old.Money} / {wet.Money} $, ";
        }
        return $"{(off == "" ? "OK    " : "FEHLER")} {name}: {wet.Plants.Count} Kraftwerke, {built} Pumpen, {pipes} Rohre, {w.Poles.Count - poles} Masten, {minute}nach 5 min {old.Money} / {wet.Money} $, Strom {old.EnergySold - sold} / {wet.EnergySold - sold}{(lacks.Count == 0 ? "" : ", Mangel " + string.Join(" ", lacks.Select(l => $"{l.Key} {l.Value} s")))}{off}";
    }

    /// <summary>Zum Nachsehen: Kraftwerke, Pumpen und woran es fehlt.</summary>
    public static void Show(string file)
    {
        var w = SaveGame.Read(File.ReadAllText(file)); for (int i = 0; i < 60 * World.TicksPerSecond; i++) w.Step();
        foreach (var p in w.Plants)
        {
            var pumps = w.WaterPumps.Where(u => u.Ports[0].Net == p.Ports[0].Net).ToList();
            Console.WriteLine($"{p.Kind} {p.X},{p.Y} {p.Dir} höchstens {w.MaxKwOf(p.Kind)} kW, will {w.ThirstOf(p.Kind)}, trinkt {w.ThirstPerSecond(p):0}, liefert {p.LoadKw}, Kohle {p.Coal}, {w.WaterLackOf(p)}, Pumpen: {string.Join(" ", pumps.Select(u => $"{u.X},{u.Y}:{u.Power}%{(u.Feeder == null ? "!" : u.Feeder.Live ? "" : "tot")}"))}");
        }
    }

    static bool Irrigate(World w, Plant p)
    {
        for (int i = 0; i < 40; i++)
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
            for (int n = 0; n < 8 && w.At(s.x, s.y)!.Feeder == null; n++)
            {
                // Der nächste Mast zur Pumpe, der selbst Strom hat: von einem Kraftwerk im Umkreis oder von einem anderen Mast
                (int x, int y)? best = null; double score = double.MaxValue; const int Far = 40;
                var (near, poles) = (w.Plants.Where(q => Math.Abs(q.X - s.x) + Math.Abs(q.Y - s.y) < Far + 20).ToList(), w.Poles.Where(q => q.Live && Math.Abs(q.X - s.x) + Math.Abs(q.Y - s.y) < Far + 20).ToList());
                for (int y = s.y - Far; y <= s.y + Far; y++) for (int x = s.x - Far; x <= s.x + Far; x++)
                    if (w.InBounds(x, y) && Math.Max(Pole.DistanceTo(x, y, s.x, s.y, 2), 3) is var far && far < score && w.Fits(EntityKind.Pole, x, y) && w.PipeAt(x, y) == null
                        && (poles.Exists(q => Math.Sqrt((q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y)) <= PoleRules.Link) || near.Exists(q => Pole.DistanceTo(x, y, q.X, q.Y, q.Size) <= PoleRules.Reach))) { best = (x, y); score = far; }
                if (best is not { } m || !Put(w, EntityKind.Pole, m.x, m.y, Dir.East)) break;
                w.Step();
            }
        }
        return false;

        // Pumpe, deren Anschluss genau auf diesem Feld sitzt und zu dieser Seite zeigt
        (int x, int y, Dir d)? Spot(int px, int py, List<(int x, int y)> keep, Dir side)
        {
            for (var d = Dir.East; d <= Dir.North; d++)
                for (int dy = -1; dy <= 0; dy++) for (int dx = -1; dx <= 0; dx++)
                    if (w.Fits(EntityKind.WellPump, px + dx, py + dy) && !keep.Exists(c => c.x - px - dx is 0 or 1 && c.y - py - dy is 0 or 1) && Array.Exists(OilRules.PortsAt(EntityKind.WellPump, px + dx, py + dy, d), o => o.X == px && o.Y == py && o.Side == side)) return (px + dx, py + dy, d);
            return null;
        }
    }

    /// <summary>Baut sofort, wo es steht, als wäre die Figur da und das Geld egal.</summary>
    static bool Put(World w, EntityKind k, int x, int y, Dir d, int how = 0)
    {
        w.Money = 1_000_000_000_000; (w.Player.X, w.Player.Y) = (x, y);
        return w.TryPlan(k, x, y, d, how) && (k == EntityKind.Pipe ? w.PipeAt(x, y) != null : w.At(x, y)?.Kind == k);
    }
}
