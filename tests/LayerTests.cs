using System.Collections.Concurrent;
using Fabrik.Sim;

/// <summary>
/// Land, Kontinent und Planet von außen, nur mit den Befehlen, die auch die Oberfläche schickt.
/// "ebenenwerke [KARTEN]": jede Kraftwerksart auf jeder Ebene bauen, laufen lassen, ausbauen, speichern, laden und abreißen.
/// "ebenendurch [KARTEN]": Ein normaler Spieler kommt in jedem Klima und auf jeder Schwierigkeit vom Ende der Region bis zum versorgten Planeten.
/// </summary>
static class LayerTests
{
    static bool Do(World w, Layer l, CommandType t, int a = 0, int b = 0, int c = 0) => w.Do(t, a, b, c: (int)l + c) > 0;
    static void Go(World w, int seconds, Action? each = null) { for (int i = 0; i < seconds; i++) { for (int t = 0; t < World.TicksPerSecond; t++) w.Step(); each?.Invoke(); } }

    /// <summary>Alle drei Ebenen offen, alles erforscht, Geld genug, keine Konkurrenten.</summary>
    static World Rich(int seed, Biome biome, Layer top)
    {
        var w = World.NewRegion(seed, biome, Difficulty.Normal);
        w.Money += Gift; w.Realm.RegionDone = true; w.Realm.FactoryMw = 500;
        for (var l = Layer.Country; l <= top; l++)
        {
            if (w.Do(CommandType.RealmOpen, (int)l) == 0) throw new InvalidOperationException($"{l} geht nicht auf");
            if (l < top) { foreach (var p in w.Realm[l]!.Places) p.Size = Place.Full; w.Realm[l]!.Exam = ExamState.Passed; }
        }
        foreach (var t in RealmTree.All) w.Realm.Research.Learn(t.Tech);
        Go(w, 1);
        foreach (var r in w.Realm.Rivals.All) { foreach (var s in r.Shares) if (s != null) Array.Clear(s); (r.NextMove, r.Target) = (long.MaxValue / 4, -1); }
        return w;
    }

    const long Gift = 1_000_000_000_000;
    static IEnumerable<int> Cells(Board b, StationKind k) => Enumerable.Range(0, b.Map.Count).Where(c => b.Why(k, c) == BuildLimit.None);

    public static void Stands(int maps, Action<string, bool, string> check)
    {
        var bad = new ConcurrentBag<string>(); var ran = new ConcurrentDictionary<(Layer, StationKind), long>(); int cases = 0;
        var jobs = (from seed in Enumerable.Range(1, maps) from l in Layers.All from k in Stations.All where k.Buildable && k.On.Contains(l.Layer) select (seed, l.Layer, k.Kind)).ToList();
        var stands = new ConcurrentDictionary<(int, Layer), Lazy<string>>();
        Parallel.ForEach(jobs, job =>
        {
            var (seed, l, k) = job; string name = $"{l} {k.Spec().Name}, Karte {seed}";
            var w = SaveGame.Read(stands.GetOrAdd((seed, l), _ => new(() => SaveGame.Write(Rich(seed, Biomes.All[seed % Biomes.All.Count], l)))).Value);
            try { if (Stand(w, l, k, seed) is { } odd) bad.Add($"{name}: {odd}"); ran.AddOrUpdate((l, k), Made, (_, n) => n + Made); Interlocked.Increment(ref cases); }
            catch (Exception e) { bad.Add($"{name}: {e.GetType().Name} {e.Message}"); }
        });
        check("Jedes Werk auf jeder Ebene: bauen, laufen, ausbauen, laden, abreißen", bad.IsEmpty, bad.IsEmpty ? $"{cases} Fälle auf {maps} Karten" : $"{bad.Count} von {jobs.Count}: " + string.Join("; ", bad.Order().Take(8)));
        var still = ran.Where(x => x.Value == 0 && x.Key.Item2.Spec().MakesPower && !x.Key.Item2.Spec().IsStore && x.Key.Item2 != StationKind.Fusion).Select(x => $"{x.Key.Item1} {x.Key.Item2.Spec().Name}").Order().ToList();
        // Die Fusion braucht zum Zünden ein ganzes Netz, das prüft „ebenen“
        check("Jedes Kraftwerk liefert auf jeder Ebene wirklich Strom", still.Count == 0, still.Count == 0 ? $"{ran.Count} Arten je Ebene" : string.Join(", ", still));
    }
    [ThreadStatic] static long Made;

    static string? Stand(World w, Layer l, StationKind k, int seed)
    {
        var b = w.Realm[l]!; var r = new Random(seed * 100 + (int)k); Made = 0;
        if (k == StationKind.Hydrogen) foreach (var f in b.Map.Fields) if (f.Kind == Deposit.Gas) f.Left = 0;
        // Ein Ort mit Strombedarf und Leitung nach Hause, damit jemand den Strom nimmt
        foreach (var p in b.Places.Where(p => !p.Own)) { p.Size = Place.Full; }
        var all = Cells(b, k).ToList();
        if (all.Count == 0) return null; // ob es fehlt, prüft „ebenen“
        // Drei Plätze ansehen und den mit dem besten Wetter nehmen, möglichst nahe an einem Ort
        var near = all.Where(c => b.Quote(k, c).To >= 0).ToList(); if (near.Count == 0) near = all;
        if (k == StationKind.Gas && Cells(b, StationKind.GasWell).ToList() is { Count: > 0 } wells) near = near.OrderBy(c => wells.Min(o => b.Map.Distance(o, c))).Take(12).ToList(); // ein Rohr reicht nicht überallhin
        int cell = near.OrderBy(_ => r.Next()).Take(12).MaxBy(c => b.MeanPercent(k, c));
        int stations = b.Stations.Count, lines = b.Lines.Count; long money = w.Money, price = b.Quote(k, cell).Cost;
        if (!Do(w, l, CommandType.BoardBuild, cell, (int)k)) return "lässt sich nicht bauen, obwohl der Platz gut ist";
        if (money - w.Money != price) return $"angezeigt {price} $, bezahlt {money - w.Money} $";
        if (b.StationAt(cell) is not { } s || s.Kind != k || b.Stations.Count != stations + 1) return "steht nach dem Bauen nicht da";
        if (Do(w, l, CommandType.BoardBuild, cell, (int)k)) return "geht zweimal auf dasselbe Feld";
        var extra = new List<int>();
        bool Also(StationKind other, int pipe) // was es noch braucht
        {
            foreach (int c in Cells(b, other).OrderBy(c => b.Map.Distance(c, cell)).Take(1).ToList())
            { if (!Do(w, l, CommandType.BoardBuild, c, (int)other)) return false; extra.Add(c); return pipe == 0 || b.CanJoin(LineKind.Pipe, cell, c) && Do(w, l, CommandType.BoardJoin, cell, c, 8); }
            return false;
        }
        if (k == StationKind.Gas) Also(StationKind.GasWell, 8);
        if (k == StationKind.Oil) Also(StationKind.OilRig, 0);
        if (k == StationKind.Receiver && Also(StationKind.SpacePort, 0)) { if (!Do(w, l, CommandType.BoardAct, extra[^1], (int)Realm.Act.Launch)) return "der Satellit startet nicht"; }
        // Der nächste Ort bekommt ein Kabel, sonst nimmt den Strom keiner
        foreach (var p in b.Places.Where(p => !p.Own).OrderBy(p => b.Map.Distance(p.Cell, cell))) if (b.CanJoin(LineKind.Power, cell, p.Cell)) { Do(w, l, CommandType.BoardJoin, cell, p.Cell); break; }
        if (k == StationKind.Fusion) Do(w, l, CommandType.BoardAct, cell, (int)Realm.Act.Ignite);
        long made = 0; string? odd = null;
        Go(w, 1200, () => { made += b.MwOf[(int)k]; if (b.SuppliedMw < 0 || b.SuppliedMw > b.DemandMw) odd ??= $"{b.SuppliedMw} von {b.DemandMw} MW"; }); Made = made;
        if (odd != null) return odd;
        for (int before = b.PeakMw(s); s.Level < b.LevelCap(k); before = b.PeakMw(s))
        {
            long had = w.Money, cost = b.CostOf(k, s.Level + 1); int level = s.Level;
            if (!Do(w, l, CommandType.BoardUpgrade, cell)) return $"Stufe {level + 1} geht nicht";
            if (had - w.Money != cost || s.Level != level + 1) return $"Stufe {level + 1}: {had - w.Money} statt {cost} $";
            if (k.Spec().MakesPower && b.PeakMw(s) <= before) return $"Stufe {level + 1} bringt nichts";
        }
        if (Do(w, l, CommandType.BoardUpgrade, cell)) return "geht über die letzte Stufe hinaus";
        Go(w, 30);
        var again = SaveGame.Read(SaveGame.Write(w));
        if (again.Checksum() != w.Checksum()) return "nach dem Laden anders";
        Go(w, 30); Go(again, 30);
        if (again.Checksum() != w.Checksum()) return "läuft nach dem Laden anders weiter";
        foreach (int c in extra.Prepend(cell)) if (!Do(w, l, CommandType.BoardRemove, c)) return "lässt sich nicht abreißen";
        if (b.StationAt(cell) != null || b.Stations.Count != stations || b.Lines.Count != lines) return $"nach dem Abriss {b.Stations.Count - stations} Werke und {b.Lines.Count - lines} Leitungen zu viel";
        if (Do(w, l, CommandType.BoardRemove, cell)) return "lässt sich zweimal abreißen";
        Go(w, 5);
        return ThoroughTests.Broken(w, false, Gift);
    }

    public static void Through(int maps, Action<string, bool, string> check)
    {
        var games = Enumerable.Range(0, maps).Select(i => (Seed: i + 1, Biome: Biomes.All[i % Biomes.All.Count], Hard: (Difficulty)(i / Biomes.All.Count % 3))).ToList();
        var results = new (bool Ok, string Text)[games.Count];
        Parallel.For(0, games.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var g = games[i]; var w = StartTests.Ready(g.Seed, g.Biome, g.Hard); var said = new List<string>(); bool ok = true;
            foreach (var l in Layers.All)
            {
                if (!w.Realm.Open(l.Layer)) { ok = false; said.Add($"{l.Name} geht nicht auf"); break; }
                var r = StartTests.Play(w, l.Layer, true, StartTests.PerMinute, g.Seed, 14);
                said.Add($"{l.Name} {r.Seconds / 60} min"); ok &= r.Passed;
                if (!r.Passed) { var b = w.Realm[l.Layer]!; said.Add($"hängt: {b.Exam}, " + string.Join(" ", b.Places.Skip(1).Where(p => !p.Built).Select(p => $"{p.Name} {p.Limit}{(p.Held ? " gehalten" : "")}"))); break; }
                if (ThoroughTests.Broken(w, false, w.Money) is { } odd && !odd.StartsWith("Gebäude")) { ok = false; said.Add(odd); break; } // das Geld der Fabrik ist hier geschenkt
                w = SaveGame.Read(SaveGame.Write(w));
            }
            results[i] = (ok, string.Join(", ", said));
        });
        for (int i = 0; i < games.Count; i++) check($"Karte {games[i].Seed}, {games[i].Biome.Id}, {games[i].Hard}: von der fertigen Region bis zum versorgten Planeten", results[i].Ok, results[i].Text);
    }
}
