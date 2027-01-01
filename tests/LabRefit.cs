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
        if (File.Exists(Path.Combine(from, "start.json"))) // zwei Lagen nur zum Wasser: ein Kraftwerk, das trocken dasteht, und vier an einem Ufer
        {
            Thirsty(Path.Combine(from, "start.json"), Path.Combine(to, "trocken.json"));
            Thirsty(Path.Combine(from, "wachstum.json"), Path.Combine(to, "ufer.json"), "wasserbau", 250_000);
        }
        foreach (string n in notes) Console.WriteLine(n);
        return !notes.Exists(n => n.StartsWith("FEHLER"));
    }

    static void Thirsty(string from, string to, string? knows = null, long? money = null)
    {
        var json = JsonNode.Parse(SaveGame.Write(SaveGame.Read(File.ReadAllText(from))))!;
        json["Wet"] = true;
        foreach (var p in json["Plants"]!.AsArray()) foreach (var (k, v) in new (string, JsonNode)[] { ("Dry", false), ("WaterKw", 0), ("Fire", 0), ("Steam", 0), ("Cold", 0) }) p![k] = v;
        if (knows != null) { var known = json["Research"]!["Known"]!.AsArray(); known.Add(knows); }
        if (money is { } m) json["Money"] = m;
        OnBar(json);
        File.WriteAllText(to, SaveGame.Write(SaveGame.Read(json.ToJsonString())));
    }

    /// <summary>Liegt auch in jedem neuen Spiel dort.</summary>
    static void OnBar(JsonNode json)
    {
        if (json["Bar"] is not JsonArray bar || bar.Any(b => (int)b! == (int)EntityKind.WellPump)) return;
        for (int i = 5; i < bar.Count; i++) if ((int)bar[i]! == (int)EntityKind.City) { bar[i] = (int)EntityKind.WellPump; return; }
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
        // Wer beim ersten Versuch keinen Platz mehr fand, kommt beim nächsten zuerst dran
        var first = new List<(int, int)>(); int gone = 0;
        for (int go = 0; go < 12; go++)
        {
            off = "";
            foreach (var p in w.Plants.OrderBy(p => first.IndexOf((p.X, p.Y)) is >= 0 and var n ? n : 999).ToList()) if (!Irrigate(w, p)) { off += $" Kraftwerk {p.X},{p.Y} {p.Dir}\n{Around(w, p)}"; first.Remove((p.X, p.Y)); first.Insert(0, (p.X, p.Y)); }
            if (off == "" || go == 11) break;
            // In den großen Ländern ist die Stadt um drei Kraftwerke herumgewachsen, die nur noch ihren Bunker leeren. Dort passt keine Pumpe mehr, also kommen sie weg
            if (go == 6) foreach (var q in json["Plants"]!.AsArray().Where(q => first.Take(off.Split("Kraftwerk").Length - 1).Contains(((int)q!["X"]!, (int)q["Y"]!))).ToList()) { json["Plants"]!.AsArray().Remove(q); gone++; }
            w = SaveGame.Read(json.ToJsonString());
        }
        foreach (var u in w.WaterPumps) if (u.Feeder == null) off += $" Pumpe {u.X},{u.Y} ohne Strom";
        var (built, pipes) = (w.WaterPumps.Count, w.Pipes.Count);
        string dry = SaveGame.Write(w);
        for (int i = 0; i < 90 * World.TicksPerSecond; i++) w.Step(); // bis Wasser überall angekommen ist

        var (stand, later) = (JsonNode.Parse(dry)!, JsonNode.Parse(SaveGame.Write(w))!);
        json["Poles"] = stand["Poles"]!.DeepClone();
        json["Energies"] ??= stand["Energies"]?.DeepClone();
        if (built > 0) json["Energies"]!["Oil"] = later["Energies"]!["Oil"]!.DeepClone();
        foreach (var (p, q) in json["Plants"]!.AsArray().Zip(later["Plants"]!.AsArray())) foreach (string k in new[] { "WaterKw", "Thirst", "Lately", "Before" }) if (q![k] is { } v) p![k] = v.DeepClone(); else p!.AsObject().Remove(k);
        OnBar(json);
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
        return $"{(off == "" ? "OK    " : "FEHLER")} {name}: {wet.Plants.Count} Kraftwerke, {built} Pumpen, {pipes} Rohre, {w.Poles.Count - poles} Masten{(gone > 0 ? $", {gone} zugebaute weg" : "")}, {minute}nach 5 min {old.Money} / {wet.Money} $, Strom {old.EnergySold - sold} / {wet.EnergySold - sold}{(lacks.Count == 0 ? "" : ", Mangel " + string.Join(" ", lacks.Select(l => $"{l.Key} {l.Value} s")))}{off}";
    }

    static string Around(World w, Plant p) => string.Join("\n", Enumerable.Range(p.Y - 7, 17).Select(y => "      " + string.Concat(Enumerable.Range(p.X - 12, 30).Select(x => !w.InBounds(x, y) ? ' ' : w.PipeAt(x, y) != null ? 'r' : w.At(x, y) is { } e ? e.Kind.ToString()[0] : w.Fits(EntityKind.Pipe, x, y) ? '.' : w.TerrainAt(x, y) == Terrain.Water ? '~' : '#'))));

    /// <summary>Zum Nachsehen: Kraftwerke, Pumpen und woran es fehlt.</summary>
    public static void Show(string file)
    {
        var w = SaveGame.Read(File.ReadAllText(file)); for (int i = 0; i < 60 * World.TicksPerSecond; i++) w.Step();
        Console.WriteLine($"nach einer Minute {w.Money} $, bisher {JsonNode.Parse(SaveGame.Write(w))!["SurplusRevenue"]} $ mit übrigem Strom");
        foreach (var p in w.Plants)
        {
            var pumps = w.WaterPumps.Where(u => u.Ports[0].Net == p.Ports[0].Net).ToList();
            int shore = (from y in Enumerable.Range(p.Y - 60, 120) from x in Enumerable.Range(p.X - 60, 120) where w.InBounds(x, y) && w.InBounds(x + 1, y + 1) && w.WaterUnder(x, y) is > 0 and < 4 && w.At(x, y) == null select Math.Abs(x - p.X) + Math.Abs(y - p.Y)).DefaultIfEmpty(-1).Min();
            Console.WriteLine($"Ufer {shore} {p.Kind} {p.X},{p.Y} {p.Dir} höchstens {w.MaxKwOf(p.Kind)} kW, will {w.ThirstOf(p.Kind)}, trinkt {w.ThirstPerSecond(p):0}, liefert {p.LoadKw}, Kohle {p.Coal}, {w.WaterLackOf(p)}, Pumpen: {string.Join(" ", pumps.Select(u => $"{u.X},{u.Y}:{u.Power}%{(u.Feeder == null ? "!" : u.Feeder.Live ? "" : "tot")}"))}");
        }
    }

    /// <summary>Stellt so viele Grundwasserpumpen mit Rohr und Mast auf, wie die Leitung dieses Kraftwerks bei voller Leistung braucht.</summary>
    internal static bool Irrigate(World w, Plant p)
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
