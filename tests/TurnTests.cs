using System.Collections.Concurrent;
using Fabrik.Sim;

/// <summary>
/// Gedrehte Baupläne: Gebäude, die ohne Band ineinander liefern, davor Brücken, Splitter und Bänder. Nichts darf sich überdecken oder eine
/// Ausnahme werfen, und es darf nichts abreißen, wofür Platz ist. An einer Brücke rückt alles zusammen zur Seite. Vor einem Band oder einem
/// freien Splitter bleibt ein Gebäude stehen und bekommt selbst ein Band, was direkt hineinliefert, rückt dahinter nach.
/// </summary>
static class TurnTests
{
    public static void Run(Action<string, bool, string> check) { TestParts.Run(check, Commands, Chains, Crowded, Behind, Shared, Before, Goods, Burners, Lanes); TestParts.Run(check, Large); } // misst Rechenzeit, deshalb allein

    // ---- Werkzeug ----

    static readonly EntityKind[] Mids = [EntityKind.Mill, EntityKind.Furnace, EntityKind.GlassFurnace, EntityKind.RotorWorks, EntityKind.CrystalPuller, EntityKind.GeneratorWorks, EntityKind.SiliconFurnace, EntityKind.CellWorks, EntityKind.ElectricFurnace];
    static readonly Dir[] Turns = [Dir.South, Dir.West, Dir.North];

    /// <summary>Mitten in der Wiese, alles erforscht.</summary>
    static World Empty()
    {
        var w = new World(120, 80, 1) { Money = 10_000_000, BlueprintsFree = true, SecondStageSeen = true, CoalMined = 1000 };
        foreach (var t in ResearchTree.All) w.Learn(t.Tech);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) w.CountBuilt(EntityKind.Turbine);
        (w.Player.X, w.Player.Y) = (45, 40);
        return w;
    }

    static bool Covers(BlueprintPart p, int x, int y) => World.LayerOf(p.Kind) == 0 && x >= p.X && x < p.X + p.Size && y >= p.Y && y < p.Y + p.Size;
    static bool Touch(BlueprintPart a, BlueprintPart b) => World.LayerOf(a.Kind) == World.LayerOf(b.Kind) && a.X < b.X + b.Size && b.X < a.X + a.Size && a.Y < b.Y + b.Size && b.Y < a.Y + a.Size;
    static BlueprintPart? At(IEnumerable<BlueprintPart> parts, int x, int y) { foreach (var p in parts) if (Covers(p, x, y)) return p; return null; }
    static (int x, int y) Out(BlueprintPart p) => World.OutputCell(p.X, p.Y, p.Size, p.Dir);
    static bool Put(List<BlueprintPart> all, EntityKind k, int x, int y, Dir d) { var p = new BlueprintPart(k, x, y, World.Turns(k) ? d : Dir.East); if (all.Exists(q => Touch(p, q))) return false; all.Add(p); return true; }
    /// <summary>Setzt ein Gebäude so, dass seine Rutsche auf dieses Feld zeigt.</summary>
    static bool PutBehind(List<BlueprintPart> all, EntityKind k, (int x, int y) goal, Dir d) { var (ox, oy) = World.OutputCell(0, 0, World.SizeOf(k), d); return Put(all, k, goal.x - ox, goal.y - oy, d); }
    /// <summary>Das wievielte Feld an der Rückseite, durch das etwas hineinkommt.</summary>
    static (int x, int y) Back(BlueprintPart p, int i) => p.Dir switch { Dir.East => (p.X, p.Y + i), Dir.West => (p.X + p.Size - 1, p.Y + i), Dir.South => (p.X + i, p.Y), _ => (p.X + i, p.Y + p.Size - 1) };

    /// <summary>Wie World.Takes, nur für einen Bauplan.</summary>
    static bool Takes(BlueprintPart p, Dir way) => p.Kind switch
    {
        EntityKind.Belt => p.Dir != way.Opposite(),
        EntityKind.Crossing => Crossing.WaysOf(p.Dir) is var (over, under) && (over == way || under == way),
        EntityKind.Splitter or EntityKind.Plant or EntityKind.Plant2 or EntityKind.Mill => p.Dir == way,
        _ => WorksSpec.Of(p.Kind) != null && p.Dir == way,
    };

    /// <summary>Wohin die Ware aus dieser Rutsche am Ende kommt, über Bänder, Splitter und die richtige Bahn jeder Brücke.</summary>
    static IEnumerable<EntityKind> Ends(BlueprintPart[] parts, BlueprintPart from)
    {
        var seen = new HashSet<(int, int, Dir)>(); var open = new Stack<(int x, int y, Dir way)>(); var (sx, sy) = Out(from); open.Push((sx, sy, from.Dir));
        while (open.TryPop(out var at))
        {
            if (!seen.Add(at) || At(parts, at.x, at.y) is not { } p || !Takes(p, at.way)) continue;
            void Go(Dir d) => open.Push((at.x + d.Dx(), at.y + d.Dy(), d));
            if (p.Kind == EntityKind.Belt) Go(p.Dir);
            else if (p.Kind == EntityKind.Crossing) Go(at.way);
            else if (p.Kind == EntityKind.Splitter) { Go(p.Dir); Go(p.Dir.Next()); Go(p.Dir.Next().Opposite()); }
            else yield return p.Kind;
        }
    }
    /// <summary>Wer liefert wohin. Jede Art außer der Mine kommt in einem Plan nur einmal vor, so sagt die Art, welches Gebäude es ist.</summary>
    static string Routes(BlueprintPart[] parts) => string.Join(", ", parts.Where(p => World.HasChute(p.Kind)).Select(p => $"{p.Kind} nach {string.Join("+", Ends(parts, p).Distinct().Order())}").Order());

    static string? Flaw(Blueprint plan, Blueprint now)
    {
        for (int i = 0; i < now.Parts.Length; i++) for (int k = 0; k < i; k++) if (Touch(now.Parts[i], now.Parts[k])) return $"{now.Parts[i].Kind} liegt auf {now.Parts[k].Kind}";
        static string Count(Blueprint b) => string.Join(" ", b.Parts.Where(p => p.Kind != EntityKind.Belt).GroupBy(p => p.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"));
        return Count(plan) != Count(now) ? $"aus {Count(plan)} wird {Count(now)}" : now.Count(EntityKind.Belt) < plan.Count(EntityKind.Belt) ? "ein Band fehlt" : null;
    }
    static string Show(Blueprint b) => string.Join(" ", b.Parts.Select(p => $"{p.Kind}@{p.X},{p.Y},{p.Dir}"));

    /// <summary>Hinter dieses Gebäude ohne Band noch mehr, ein paar Reihen tief.</summary>
    static void Feed(List<BlueprintPart> all, BlueprintPart to, Random r, int deep)
    {
        int first = r.Next(to.Size);
        for (int i = 0; i < to.Size; i++)
        {
            if (i > 0 && r.Next(3) == 0) continue;
            var k = deep > 0 && r.Next(2) == 0 ? Mids[r.Next(Mids.Length)] : EntityKind.Miner; if (all.Exists(p => p.Kind == k)) k = EntityKind.Miner;
            if (PutBehind(all, k, Back(to, (first + i) % to.Size), to.Dir) && k != EntityKind.Miner && r.Next(4) > 0) Feed(all, all[^1], r, deep - 1);
        }
    }
    static void Line(List<BlueprintPart> all, int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) if (!Put(all, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d)) return; }

    /// <summary>Eine Kette aus Gebäuden direkt vor einer Brücke, geradeaus ein Kraftwerk, quer ein anderes. Nichts steht im Weg.</summary>
    static Blueprint Free(Random r)
    {
        var all = new List<BlueprintPart>(); var d = (Dir)r.Next(4); var across = r.Next(2) == 0 ? d.Next() : d.Next().Opposite();
        Put(all, Mids[r.Next(Mids.Length)], 0, 0, d); var (x, y) = Out(all[0]); var (over, under) = d.Dy() == 0 ? (d, across) : (across, d);
        Put(all, EntityKind.Crossing, x, y, Crossing.DirOf(over, under)); Line(all, x + d.Dx(), y + d.Dy(), d, 6); Line(all, x - 2 * across.Dx(), y - 2 * across.Dy(), across, 2); Line(all, x + across.Dx(), y + across.Dy(), across, 2);
        End(EntityKind.Plant, d, 7, across); End(EntityKind.Plant2, across, 3, d);
        Feed(all, all[0], r, 3);
        return new Blueprint(all);
        // Am Ende einer Bahn, nur nach dieser Seite hin breit
        void End(EntityKind k, Dir way, int far, Dir side)
        {
            int n = World.SizeOf(k) - 1, ax = x + far * way.Dx(), ay = y + far * way.Dy(), bx = ax + n * (way.Dx() + side.Dx()), by = ay + n * (way.Dy() + side.Dy());
            if (!Put(all, k, Math.Min(ax, bx), Math.Min(ay, by), way)) throw new Exception($"{k} passt nicht");
        }
    }

    /// <summary>Dasselbe durcheinander: Bänder auch hinter den Gebäuden, Splitter und Bänder statt der Brücke, irgendetwas im Weg oder gleich ein ganzer Haufen.</summary>
    static Blueprint Messy(Random r, bool chain = true, bool junctions = true)
    {
        var all = new List<BlueprintPart>(); var d = (Dir)r.Next(4); EntityKind Belting() => !junctions ? EntityKind.Belt : r.Next(3) switch { 0 => EntityKind.Belt, 1 => EntityKind.Splitter, _ => EntityKind.Crossing };
        if (r.Next(5) == 0)
        {
            int side = r.Next(5, 13);
            for (int i = r.Next(3, 40); i > 0; i--) Put(all, r.Next(7) switch { 0 or 1 or 2 => Belting(), 3 => EntityKind.Pole, 4 => EntityKind.Plant, _ => all.Exists(p => p.Kind == Mids[i % 9]) ? EntityKind.Miner : Mids[i % 9] }, r.Next(side), r.Next(side), (Dir)r.Next(4));
            return new Blueprint(all);
        }
        Put(all, Mids[r.Next(Mids.Length)], 0, 0, d); var (x, y) = Out(all[0]); var across = r.Next(2) == 0 ? d.Next() : d.Next().Opposite();
        var kind = Belting(); Put(all, kind, x, y, kind == EntityKind.Crossing ? d.Dy() == 0 ? Crossing.DirOf(d, across) : Crossing.DirOf(across, d) : r.Next(3) > 0 ? d : across);
        Line(all, x + d.Dx(), y + d.Dy(), d, r.Next(4)); Line(all, x + across.Dx(), y + across.Dy(), across, r.Next(3)); int before = r.Next(3); Line(all, x - before * across.Dx(), y - before * across.Dy(), across, before);
        if (chain) Feed(all, all[0], r, 3);
        for (int i = r.Next(3); i > 0; i--) { var to = all[r.Next(all.Count)]; if (!World.HasChute(to.Kind)) continue; var (bx, by) = Back(to, r.Next(to.Size)); int n = r.Next(1, 4); Line(all, bx - n * to.Dir.Dx(), by - n * to.Dir.Dy(), to.Dir, n); }
        for (int i = r.Next(3) == 0 ? r.Next(1, 7) : 0; i > 0; i--) Put(all, r.Next(5) switch { 0 => EntityKind.Pole, 1 => EntityKind.Plant, 2 => EntityKind.Miner, _ => Belting() }, r.Next(-9, 10), r.Next(-9, 10), (Dir)r.Next(4));
        return new Blueprint(all);
    }

    /// <summary>Gebäude an beiden Bahnen derselben Brücke, auch mit Zubringern, oft gleich daneben noch eine solche Brücke, manchmal ein Mast im Weg.</summary>
    static Blueprint Both(Random r)
    {
        var all = new List<BlueprintPart>(); var d = (Dir)r.Next(4); int n = r.Next(1, 5);
        for (int i = 0, x = 0, y = 0; i < n; i++)
        {
            var across = r.Next(2) == 0 ? d.Next() : d.Next().Opposite(); if (!Put(all, EntityKind.Crossing, x, y, d.Dy() == 0 ? Crossing.DirOf(d, across) : Crossing.DirOf(across, d))) break;
            foreach (var way in new[] { d, across }) if (PutBehind(all, r.Next(4) == 0 ? EntityKind.Miner : Mids[r.Next(Mids.Length)], (x, y), way) && all[^1].Kind != EntityKind.Miner) Feed(all, all[^1], r, r.Next(3));
            int far = r.Next(1, 7); Line(all, x + across.Dx(), y + across.Dy(), across, r.Next(3)); Line(all, x + d.Dx(), y + d.Dy(), d, far - 1); (x, y) = (x + far * d.Dx(), y + far * d.Dy());
            if (r.Next(3) == 0) d = across; // die nächste Brücke liegt um die Ecke
        }
        for (int i = r.Next(2) == 0 ? r.Next(1, 5) : 0; i > 0; i--) { var b = all[r.Next(all.Count)]; Put(all, EntityKind.Pole, b.X + r.Next(-1, b.Size + 1), b.Y + r.Next(-1, b.Size + 1), Dir.East); }
        return new Blueprint(all);
    }

    // ---- Was geprüft wird ----

    /// <summary>Der gemeldete Fall über dieselben Handlungen wie im Spiel: Mine, Mühle oder Ofen direkt in Mühle, Ofen oder Kraftwerk, davor ein Band, ein Splitter oder eine Brücke.</summary>
    static void Commands(Checker Check)
    {
        int laid = 0; var bad = new List<string>();
        foreach (var front in new[] { EntityKind.Belt, EntityKind.Splitter, EntityKind.Crossing }) foreach (var feeder in new[] { EntityKind.Miner, EntityKind.Mill, EntityKind.Furnace }) foreach (var mid in new[] { EntityKind.Mill, EntityKind.Furnace, EntityKind.Plant }) for (var d = Dir.East; d <= Dir.North; d++)
            for (int i = 0; i < World.SizeOf(mid); i++)
            {
                var all = new List<BlueprintPart>(); Put(all, mid, 40, 40, d); var (x, y) = Out(all[0]); Put(all, front, x, y, d); PutBehind(all, feeder, Back(all[0], i), d);
                Line(all, x + d.Dx(), y + d.Dy(), d, 2); var side = d.Next(); Line(all, x + side.Dx(), y + side.Dy(), side, 2); Line(all, x - 2 * side.Dx(), y - 2 * side.Dy(), side, front == EntityKind.Crossing ? 2 : 1);
                var w = Empty(); foreach (var p in all) { if (p.Kind == EntityKind.Miner) w.PutCoal(p.X, p.Y, 2); if (!w.TryPlace(p.Kind, p.X, p.Y, p.Dir)) throw new Exception($"{p.Kind} passt nicht auf {p.X}, {p.Y}"); }
                w.Step(); int n = w.Do(CommandType.SaveBlueprint, 25 * w.Width + 25, 60 * w.Width + 60); var plan = w.Blueprints[n - 1]; (w.Player.X, w.Player.Y) = (75, 40);
                foreach (var turn in Turns)
                {
                    string at = $"{feeder} in {mid} vor {front}, nach {d}, Feld {i}, gedreht nach {turn}";
                    try
                    {
                        foreach (var p in plan.Turned(turn).Parts) if (p.Kind == EntityKind.Miner) w.PutCoal(70 + p.X, 35 + p.Y, 2);
                        int added = w.Do(CommandType.PlaceBlueprint, 70, 35, dir: turn, c: n - 1); laid++;
                        if (added != plan.Turned(turn).Parts.Length) bad.Add($"{at}: {added} von {plan.Turned(turn).Parts.Length} Teilen");
                        else if (Routes(plan.Turned(turn).Parts) is var got && got != Routes(plan.Parts)) bad.Add($"{at}: {got}");
                        foreach (var o in w.Orders.ToArray()) w.CancelOrder(o.X, o.Y);
                    }
                    catch (KeyNotFoundException e) { bad.Add($"{at}: {e.Message}"); }
                }
            }
        Check("Ein Zubringer direkt vor einem Gebäude: Jede Drehung lässt sich hinlegen, und er trifft immer noch", bad.Count == 0 && laid == 864, $"{laid} hingelegt, {bad.Count} Fehler. {string.Join(" | ", bad.Take(3))}");
    }

    /// <summary>Wo nichts im Weg steht, geht jede Kette vor einer Brücke auf. Viermal gedreht liegt alles wieder wie am Anfang.</summary>
    static void Chains(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int plans = 0, longest = 0, back = 0;
        Parallel.For(1, 4001, seed =>
        {
            var plan = Free(new Random(seed)); int chain = plan.Parts.Count(p => World.HasChute(p.Kind)); if (chain < 2) return;
            Interlocked.Increment(ref plans); lock (bad) longest = Math.Max(longest, chain); string want = Routes(plan.Parts);
            try
            {
                foreach (var turn in Turns)
                {
                    var now = plan.Turned(turn); string got = Routes(now.Parts);
                    if (Flaw(plan, now) is { } flaw) bad.Add($"{seed} nach {turn}: {flaw}");
                    else if (got != want || now.Parts.Length != plan.Parts.Length) bad.Add($"{seed} nach {turn}: {want} wird {got}, {Show(plan)}");
                }
                var round = plan.Turned(Dir.South).Turned(Dir.South).Turned(Dir.South).Turned(Dir.South); if (round.Parts.SequenceEqual(plan.Parts)) Interlocked.Increment(ref back); else bad.Add($"{seed}: viermal gedreht anders, {Show(plan)}");
            }
            catch (KeyNotFoundException e) { bad.Add($"{seed}: {e.Message}"); }
        });
        Check("Ketten aus Gebäuden vor einer Brücke liefern gedreht dorthin, wohin sie vorher lieferten", bad.IsEmpty && plans > 3000 && longest >= 8 && back == plans, $"{plans} Ketten, die längste mit {longest} Gebäuden, {bad.Count} Fehler. {string.Join(" | ", bad.Order().Take(3))}");
    }

    /// <summary>Durcheinander: Nie eine Ausnahme, nie überdeckt sich etwas, und reißt vor einer Brücke doch etwas ab, dann gibt es wirklich keinen Platz.</summary>
    static void Crowded(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int turned = 0, chains = 0, tight = 0;
        Parallel.For(1, 12001, seed =>
        {
            var plan = Messy(new Random(seed));
            foreach (var turn in Turns)
            {
                Blueprint now; try { now = plan.Turned(turn); } catch (Exception e) { bad.Add($"{seed} nach {turn}: {e.GetType().Name}, {Show(plan)}"); continue; }
                Interlocked.Increment(ref turned);
                if (Flaw(plan, now) is { } flaw) bad.Add($"{seed} nach {turn}: {flaw}, {Show(plan)}");
                foreach (var chain in ChainsOf(plan, turn))
                {
                    Interlocked.Increment(ref chains); if (Holds(plan, now, chain)) continue;
                    if (HasRoom(plan, turn, chain)) bad.Add($"{seed} nach {turn}: reißt ab, obwohl Platz wäre, {Show(plan)}"); else Interlocked.Increment(ref tight);
                }
            }
        });
        // Beschädigt, aber nicht verboten: Teile übereinander
        int over = 0; for (int seed = 1; seed <= 2000; seed++)
        {
            var r = new Random(seed); int side = r.Next(3, 9); var plan = new Blueprint(Enumerable.Range(0, r.Next(2, 25)).Select(_ => new BlueprintPart((EntityKind)r.Next(1, 43) is var k && k == EntityKind.City ? EntityKind.Mill : k, r.Next(side), r.Next(side), (Dir)r.Next(4))));
            foreach (var turn in Turns) try { plan.Turned(turn); over++; } catch (Exception e) { bad.Add($"übereinander {seed} nach {turn}: {e.GetType().Name}"); }
        }
        Check("Auch im Durcheinander reißt beim Drehen nichts ab, wofür noch Platz ist", bad.IsEmpty && turned == 36_000 && over == 6000 && chains > 5000, $"{turned} gedreht, {chains} Ketten, davon {tight} ohne Platz, {bad.Count} Fehler. {string.Join(" | ", bad.Order().Take(3))}");
    }

    /// <summary>
    /// Bleibt das vorderste Gebäude vor einem Band oder Splitter stehen, rückt dahinter alles nach, wofür Platz ist. Wo nach dem Drehen von selbst
    /// noch jeder Zubringer trifft, bleibt jedes Gebäude stehen, dafür steht die Prüfsumme in Before.
    /// </summary>
    static void Behind(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int rows = 0, missed = 0, tight = 0;
        Parallel.For(1, 12001, seed =>
        {
            var plan = Messy(new Random(seed), true, seed % 3 == 0); var parts = plan.Parts;
            foreach (var turn in Turns)
            {
                var now = plan.Turned(turn); var spun = Spun(plan, turn); if (Flaw(plan, now) is { } flaw) bad.Add($"{seed} nach {turn}: {flaw}, {Show(plan)}");
                for (int f = 0; f < parts.Length; f++)
                {
                    if (World.IsBelting(parts[f].Kind) || To(parts, f) is >= 0 and var front && parts[front].Kind != EntityKind.Belt && Takes(parts[front], parts[f].Dir)) continue;
                    var row = Row(parts, f)[1..]; if (row.Length == 0) continue;
                    Interlocked.Increment(ref rows); if (row.Any(i => !Hits(parts, spun, i))) Interlocked.Increment(ref missed); if (Holds(plan, now, row)) continue;
                    if (HasRoom(plan, turn, row)) bad.Add($"{seed} nach {turn}: hinter {parts[f].Kind} reißt etwas ab, obwohl Platz wäre, {Show(plan)}"); else Interlocked.Increment(ref tight);
                }
            }
        });
        Check("Hinter einem Gebäude, das beim Drehen stehen bleibt, rückt alles nach, wofür Platz ist", bad.IsEmpty && missed > 8000 && tight * 3 < missed, $"{rows} Reihen, {missed} träfen ohne Nachrücken nicht mehr, davon {tight} ohne Platz, {bad.Count} Fehler. {string.Join(" | ", bad.OrderBy(b => b.Length).Take(3))}");
    }
    /// <summary>Trifft diese Rutsche nach dem Drehen noch dasselbe wie vorher?</summary>
    static bool Hits(BlueprintPart[] parts, BlueprintPart[] now, int i) { var (x, y) = Out(now[i]); return Covers(now[To(parts, i)], x, y); }

    /// <summary>Alle Ketten ab dieser Länge, deren vorderstes Gebäude nach dem Drehen nicht mit einem Band auskommt: an einer Brücke immer, an einem Splitter, wenn neben ihm etwas liegt.</summary>
    static IEnumerable<int[]> ChainsOf(Blueprint plan, Dir turn, int least = 2)
    {
        var parts = plan.Parts; var spun = Spun(plan, turn);
        for (int h = 0; h < parts.Length; h++)
        {
            int front = To(parts, h); if (front < 0 || !World.IsJunction(parts[front].Kind) || !Takes(parts[front], parts[h].Dir)) continue;
            var (x, y) = Out(spun[h]); if (parts[front].Kind == EntityKind.Splitter && (At(spun, x, y) is null || Covers(spun[front], x, y))) continue;
            if (Row(parts, h) is var chain && chain.Length >= least) yield return chain;
        }
    }
    /// <summary>Dieses Gebäude und alles dahinter, was ohne Band ineinander liefert.</summary>
    static int[] Row(BlueprintPart[] parts, int first)
    {
        var chain = new List<int> { first };
        for (int n = 0; n < chain.Count; n++) for (int k = 0; k < parts.Length; k++) if (To(parts, k) == chain[n] && Takes(parts[chain[n]], parts[k].Dir)) chain.Add(k);
        return [.. chain];
    }
    static int To(BlueprintPart[] parts, int i) { if (!World.HasChute(parts[i].Kind)) return -1; var (x, y) = Out(parts[i]); return Array.FindIndex(parts, p => Covers(p, x, y)); }
    /// <summary>Nur gedreht, ohne dass etwas nachrückt.</summary>
    static BlueprintPart[] Spun(Blueprint plan, Dir turn) => Array.ConvertAll(plan.Parts, p =>
    {
        var (x, y) = (p.X, p.Y); for (int i = 0, h = plan.Height, w = plan.Width; i < (int)turn; i++, (w, h) = (h, w)) (x, y) = (h - y - p.Size, x);
        return new BlueprintPart(p.Kind, x, y, World.Turns(p.Kind) ? (Dir)(((int)p.Dir + (int)turn) & 3) : Dir.East);
    });
    /// <summary>Trifft jede Rutsche der Kette noch dieselbe Art, und die vorderste ihre Brücke oder ihren Splitter?</summary>
    static bool Holds(Blueprint plan, Blueprint now, int[] chain)
    {
        static IEnumerable<string> Links(BlueprintPart[] parts, IEnumerable<int> which) => which.Where(i => To(parts, i) is >= 0 and var t && Takes(parts[t], parts[i].Dir)).Select(i => $"{parts[i].Kind} in {parts[To(parts, i)].Kind}");
        var have = Links(now.Parts, Enumerable.Range(0, now.Parts.Length)).ToList(); return Links(plan.Parts, chain).All(have.Remove);
    }
    /// <summary>Probiert für alle diese Gebäude zusammen jede Lage quer zu ihrer Richtung durch, alles andere bleibt liegen. Was vorn steht, kommt in der Liste zuerst.</summary>
    static bool HasRoom(Blueprint plan, Dir turn, int[] chain)
    {
        var spun = Spun(plan, turn); var now = (BlueprintPart[])spun.Clone(); int tries = 1_000_000;
        return Try(0);
        bool Try(int n)
        {
            if (n == chain.Length) return true;
            int i = chain[n], front = To(plan.Parts, i); var side = spun[i].Dir;
            for (int by = -14; by <= 14; by++)
            {
                var p = now[i] = side.Dy() == 0 ? spun[i] with { Y = spun[i].Y + by } : spun[i] with { X = spun[i].X + by }; var (x, y) = Out(p); if (!Covers(now[front], x, y)) continue;
                if (--tries < 0) throw new Exception("zu viele Lagen");
                bool Led(BlueprintPart b, BlueprintPart to) => Covers(to, b.X + side.Dx(), b.Y + side.Dy());
                if (!now.Where((q, k) => k != i && Array.IndexOf(chain, k) <= n && Touch(p, q)).Any() && !spun.Any(b => World.IsBelting(b.Kind) && Led(b, spun[i]) && !Led(b, p)) && Try(n + 1)) return true;
            }
            return false;
        }
    }

    /// <summary>Mehrere Gebäude an derselben Brücke oder dicht daneben stehen sich beim Nachrücken im Weg. Keines bleibt zurück, das zusammen mit den nachgerückten Platz hätte.</summary>
    static void Shared(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int turned = 0, chains = 0, tight = 0;
        Parallel.For(1, 5001, seed =>
        {
            var plan = Both(new Random(seed));
            foreach (var turn in Turns)
            {
                Blueprint now; try { now = plan.Turned(turn); } catch (Exception e) { bad.Add($"{seed} nach {turn}: {e.GetType().Name}, {Show(plan)}"); continue; }
                Interlocked.Increment(ref turned); if (Flaw(plan, now) is { } flaw) bad.Add($"{seed} nach {turn}: {flaw}, {Show(plan)}");
                var spun = Spun(plan, turn); var all = ChainsOf(plan, turn, 1).ToList(); var have = Links(now.Parts, now.Parts, Enumerable.Range(0, now.Parts.Length)).ToList();
                var torn = all.Where(c => !Links(plan.Parts, spun, c).ToList().TrueForAll(have.Remove)).ToList();
                // Wer nach dem Drehen von selbst trifft, bleibt stehen
                var moved = all.Except(torn).Where(c => To(spun, c[0]) != To(plan.Parts, c[0])).SelectMany(c => c).ToArray();
                Interlocked.Add(ref chains, all.Count); Interlocked.Add(ref tight, torn.Count);
                foreach (var c in torn) if (HasRoom(plan, turn, [.. c, .. moved])) bad.Add($"{seed} nach {turn}: {plan.Parts[c[0]].Kind} reißt ab, obwohl Platz wäre, {Show(plan)}");
            }
        });
        Check("Zwei Gebäude an beiden Bahnen einer Brücke machen einander beim Drehen Platz", bad.IsEmpty && turned == 15_000 && chains > 40_000, $"{turned} gedreht, {chains} Ketten, davon {tight} ohne Platz, {bad.Count} Fehler. {string.Join(" | ", bad.OrderBy(b => b.Length).Take(3))}");

        // Wer liefert ohne Band wohin. Nur quer zur eigenen Richtung rückt etwas, und die Brücken liegen fest, so sagt die Lage, welches Gebäude es ist
        static IEnumerable<string> Links(BlueprintPart[] plan, BlueprintPart[] at, IEnumerable<int> which)
        {
            var (zx, zy) = at.Where(p => p.Kind == EntityKind.Crossing).Select(p => (p.Y, p.X)).Min() is var (top, left) ? (left, top) : default;
            string Spot(BlueprintPart p, Dir way) => p.Kind == EntityKind.Crossing ? $"Brücke {p.X - zx}/{p.Y - zy}" : $"{p.Kind} {(way.Dy() == 0 ? p.X - zx : p.Y - zy)}";
            foreach (int i in which) if (To(plan, i) is >= 0 and var t && Takes(plan[t], plan[i].Dir)) yield return $"{Spot(at[i], at[i].Dir)} nach {at[i].Dir} in {Spot(at[t], at[i].Dir)}";
        }
    }

    /// <summary>
    /// Ohne Splitter und Brücken, und mit ihnen ohne Zubringer, dreht sich alles Teil für Teil wie in 0.12. Die Prüfsummen stammen von dort,
    /// wer hier etwas ändert, ändert Baupläne, mit denen Leute schon bauen. Nur wo in 0.12 ein Zubringer abriss, liegt es jetzt anders.
    /// </summary>
    static void Before(Checker Check)
    {
        foreach (var (what, chain, junctions, want) in new[] { ("Ohne Splitter und Brücken, wo kein Zubringer abriss,", true, false, 4121444687686871013UL), ("Mit Splittern und Brücken, aber ohne Zubringer", false, true, 6984323561212049714UL) })
        {
            ulong sum = 14695981039346656037; int parts = 0, torn = 0;
            for (int seed = 1; seed <= 6000; seed++)
            {
                var plan = Messy(new Random(seed), chain, junctions); if (!chain && plan.Parts.Any(p => World.HasChute(p.Kind) && At(plan.Parts, Out(p).x, Out(p).y) is { } to && !World.IsBelting(to.Kind))) continue;
                foreach (var turn in Turns)
                {
                    // Ohne Splitter und Brücken blieb in 0.12 jedes Gebäude stehen, also riss ab, was dann nicht mehr trifft
                    var spun = Spun(plan, turn); if (Enumerable.Range(0, spun.Length).Any(i => To(plan.Parts, i) is >= 0 and var to && !World.IsBelting(plan.Parts[to].Kind) && Takes(plan.Parts[to], plan.Parts[i].Dir) && !Hits(plan.Parts, spun, i))) { torn++; continue; }
                    foreach (var p in plan.Turned(turn).Parts) { parts++; foreach (int v in new[] { (int)p.Kind, p.X, p.Y, (int)p.Dir }) sum = (sum ^ (uint)v) * 1099511628211; }
                }
            }
            Check($"{what} dreht sich alles wie in 0.12", sum == want, $"{parts} Teile, Prüfsumme {sum}, {torn} Drehungen mit Abriss ausgelassen");
        }
    }

    /// <summary>
    /// Der größte Bauplan mit Ketten über die ganze Breite. Nur das hinterste Gebäude hat keinen Platz, da gäbe es Millionen Lagen zum Probieren.
    /// Dazu einer, der voller Brücken steckt, an denen sich alle gegenseitig im Weg stehen.
    /// </summary>
    static void Large(Checker Check)
    {
        var all = new List<BlueprintPart>();
        for (int y = 0; y < BlueprintRules.MaxSide; y++) if (y % 8 == 3) { for (int x = 0; x < 62; x += 2) Put(all, EntityKind.Mill, x, y, Dir.East); Put(all, EntityKind.Crossing, 62, y + 1, Dir.East); Line(all, 63, y + 1, Dir.East, 1); }
        for (int y = 0; y < BlueprintRules.MaxSide; y++) Put(all, EntityKind.Pole, 0, y, Dir.East);
        Time("Ein großer Bauplan mit langen Ketten dreht sich", new Blueprint(all)); all.Clear(); var r = new Random(1);
        for (int i = 0; i < 1500; i++)
        {
            var (x, y, d) = (r.Next(BlueprintRules.MaxSide), r.Next(BlueprintRules.MaxSide), (Dir)r.Next(4)); if (!Put(all, EntityKind.Crossing, x, y, d.Dy() == 0 ? Crossing.DirOf(d, d.Next()) : Crossing.DirOf(d.Next(), d))) continue;
            foreach (var way in new[] { d, d.Next() }) { int from = all.Count; if (PutBehind(all, Mids[r.Next(3)], (x, y), way)) Feed(all, all[from], r, 3); for (int k = all.Count - 1; k >= from; k--) if (all[k].X < 0 || all[k].Y < 0 || Math.Max(all[k].X, all[k].Y) + all[k].Size > BlueprintRules.MaxSide) all.RemoveAt(k); }
        }
        Time("Ein großer Bauplan voller Brücken, an denen sich alles im Weg steht, dreht sich", new Blueprint(all));

        void Time(string what, Blueprint plan)
        {
            var self = System.Diagnostics.Process.GetCurrentProcess(); var before = self.TotalProcessorTime; bool ok = Turns.All(d => Flaw(plan, plan.Turned(d)) == null); self.Refresh(); double ms = (self.TotalProcessorTime - before).TotalMilliseconds / 3;
            Check($"{what} schnell genug (Budget 1 s Rechenzeit)", ok && ms < 1000, $"{plan.Width} mal {plan.Height}, {plan.Parts.Length} Teile, {plan.Count(EntityKind.Crossing)} Brücken, {ms:F0} ms je Drehung");
        }
    }

    static Dir Spin(Dir d, Dir turn) => (Dir)(((int)d + (int)turn) & 3);
    static Belt End(World w, Crossing? c, Dir way, int far) => c != null && w.At(c.X + far * way.Dx(), c.Y + far * way.Dy()) is Belt b ? b : throw new Exception($"kein Band {far} Felder nach {way}");

    /// <summary>Baut das in einer echten Welt, merkt es sich, legt es gedreht daneben und lässt die Gehilfen bauen. Zurück kommt auch die Brücke der Kopie, wenn es eine gibt. Nur in der Kopie wird gefördert.</summary>
    /// <param name="ore">was eine Mine fördert, die in der Vorlage dorthin zeigt</param>
    static (World W, Blueprint Plan, Crossing? C) Copy(List<BlueprintPart> all, Dir turn, Func<Dir, ItemType> ore)
    {
        var w = Empty(); Ground(all, 0, 0, Dir.East); foreach (var p in all) if (!w.TryPlace(p.Kind, p.X, p.Y, p.Dir)) throw new Exception($"{p.Kind} passt nicht auf {p.X}, {p.Y}");
        w.Step(); int n = w.Do(CommandType.SaveBlueprint, 25 * w.Width + 25, 60 * w.Width + 60); var plan = w.Blueprints[n - 1].Turned(turn);
        w.HireForTest(4); (w.Player.X, w.Player.Y) = (80, 40); Ground(plan.Parts, 72, 34, turn); w.Do(CommandType.PlaceBlueprint, 72, 34, dir: turn, c: n - 1);
        for (int t = 0; t < 4000 && w.Orders.Count > 0; t++) w.Step();
        // Strom überall: Masten, wo noch Platz ist, und zwei Kraftwerke, die nie leer werden
        w.TryPlace(EntityKind.Plant2, 98, 30, Dir.East); w.TryPlace(EntityKind.Plant2, 98, 46, Dir.East); for (int py = 28; py < 60; py += 3) for (int px = 66; px < 98; px += 3) w.TryPlace(EntityKind.Pole, px, py, Dir.East);
        if (w.Orders.Count > 0) throw new Exception($"{w.Orders.Count} Aufträge offen");
        foreach (var m in w.Miners) m.OwnPower = m.X >= 65;
        return (w, plan, w.Crossings.FirstOrDefault(q => q.X >= 65));
        void Ground(IEnumerable<BlueprintPart> parts, int left, int top, Dir by) { foreach (var p in parts) if (p.Kind == EntityKind.Miner) { var o = ore((Dir)(((int)p.Dir - (int)by) & 3)); if (o == ItemType.Coal) w.PutCoal(left + p.X, top + p.Y, 2); else w.PutOre(o, left + p.X, top + p.Y, 2); } }
    }

    /// <summary>In einer echten Welt gemerkt, gedreht hingelegt, von Gehilfen gebaut: Vorn kommt dieselbe Ware an wie vorher, auch an der Seite des Splitters, und auf der anderen Bahn der Brücke nichts.</summary>
    static void Goods(Checker Check)
    {
        var jobs = new List<(EntityKind[] Line, ItemType[] Ores, ItemType Made, int[] At, Dir D, Dir Turn)>();
        for (var d = Dir.East; d <= Dir.North; d++) for (var t = Dir.East; t <= Dir.North; t++)
        {
            for (int i = 0; i < 2; i++) jobs.Add(([EntityKind.Mill], [ItemType.Coal], ItemType.Dust, [i], d, t));
            for (int i = 0; i < 3; i++) jobs.Add(([EntityKind.GlassFurnace], [ItemType.Quartz], ItemType.Glass, [i], d, t));
            jobs.Add(([EntityKind.Furnace], [ItemType.IronOre, ItemType.Coal], ItemType.Steel, [0, 2], d, t));
            jobs.Add(([EntityKind.RotorWorks, EntityKind.ElectricFurnace], [ItemType.IronOre], ItemType.Blade, [((int)d + (int)t) % 3, (int)t % 3], d, t));
        }
        foreach (var (what, front) in new[] { ("Vor der Brücke", EntityKind.Crossing), ("Vor einem Band", EntityKind.Belt), ("Vor einem Splitter", EntityKind.Splitter) })
        {
            var bad = new ConcurrentBag<string>(); int runs = 0; Parallel.ForEach(jobs, job => { Run(job, front, bad); Interlocked.Increment(ref runs); });
            Check($"Gemerkt, gedreht, von Gehilfen gebaut: {what} kommt dieselbe Ware an", bad.IsEmpty && runs == jobs.Count, $"{runs} Welten, {bad.Count} Fehler. {string.Join(" | ", bad.Order().Take(3))}");
        }

        static void Run((EntityKind[] Line, ItemType[] Ores, ItemType Made, int[] At, Dir D, Dir Turn) job, EntityKind front, ConcurrentBag<string> bad)
        {
            var (line, ores, made, at, d, turn) = job; string what = $"{string.Join(" hinter ", line)}, Felder {string.Join("/", at)}, nach {d}, gedreht nach {turn}";
            try
            {
                var all = new List<BlueprintPart>(); Put(all, line[0], 40, 40, d); var (x, y) = Out(all[0]); var side = d.Next(); bool bridge = front == EntityKind.Crossing;
                Put(all, front, x, y, bridge ? Dir.East : d); Line(all, x + d.Dx(), y + d.Dy(), d, 3); if (bridge) Line(all, x - 2 * side.Dx(), y - 2 * side.Dy(), side, 2); if (front != EntityKind.Belt) Line(all, x + side.Dx(), y + side.Dy(), side, 2);
                if (line.Length > 1) PutBehind(all, line[1], Back(all[0], at[0]), d);
                var last = all[line.Length > 1 ? ^1 : 0]; for (int i = 0; i < ores.Length; i++) if (!PutBehind(all, EntityKind.Miner, Back(last, at[line.Length > 1 ? 1 : i]), d)) throw new Exception("Mine passt nicht");
                int k = 0; var (w, plan, _) = Copy(all, turn, _ => ores[k++ % ores.Length]);
                Belt straight = Last(Spin(d, turn)); var aside = front == EntityKind.Belt ? null : Last(Spin(side, turn)); int good = 0, more = front == EntityKind.Splitter ? 0 : 3, wrong = 0;
                for (int t = 0; t < 4000 && Math.Min(good, more) < 3; t++)
                {
                    foreach (var p in w.Plants) p.Coal = 20; w.Step();
                    if (straight.Count > 0) { if (straight.Items[0].Type == made) good++; else wrong++; straight.Count = 0; }
                    if (aside is { Count: > 0 }) { if (!bridge && aside.Items[0].Type == made) more++; else wrong++; aside.Count = 0; }
                }
                if (good < 3 || more < 3 || wrong > 0) bad.Add($"{what}: {good} richtig, {wrong} falsch, {string.Join(" ", w.Factories.Where(f => f.X >= 65).Select(f => $"{f.Kind} {f.Power} %"))}, {Show(plan)}");
                // Das letzte Band dieser Richtung in der Kopie
                Belt Last(Dir way) => w.Belts.Where(b => b.X >= 65 && b.Dir == way).MaxBy(b => b.X * way.Dx() + b.Y * way.Dy()) ?? throw new Exception($"kein Band nach {way}");
            }
            catch (KeyNotFoundException e) { bad.Add($"{what}: {e.Message}"); }
        }
    }

    /// <summary>Eine Mine direkt am Kraftwerk, auch zwei nebeneinander: Gemerkt, gedreht und von Gehilfen gebaut bekommt es weiter von jeder Kohle.</summary>
    static void Burners(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int runs = 0; var jobs = new List<(EntityKind Plant, int[] At, Dir D, Dir Turn)>();
        for (var d = Dir.East; d <= Dir.North; d++) foreach (var turn in Turns) foreach (var (plant, at) in new (EntityKind, int[])[] { (EntityKind.Plant, [0]), (EntityKind.Plant, [1]), (EntityKind.Plant, [2]), (EntityKind.Plant, [0, 2]), (EntityKind.Plant2, [0]), (EntityKind.Plant2, [3]), (EntityKind.Plant2, [1, 3]) }) jobs.Add((plant, at, d, turn));
        Parallel.ForEach(jobs, job =>
        {
            var (plant, at, d, turn) = job; var all = new List<BlueprintPart>(); Put(all, plant, 40, 40, d); foreach (int i in at) if (!PutBehind(all, EntityKind.Miner, Back(all[0], i), d)) throw new Exception("Mine passt nicht");
            var (w, plan, _) = Copy(all, turn, _ => ItemType.Coal); var mines = w.Miners.Where(m => m.X >= 65).ToArray(); var burner = w.Plants.First(p => p.X is >= 65 and < 98);
            int came = 0; for (int t = 0; t < 600; t++) { foreach (var p in w.Plants) p.Coal = 20; burner.Coal = 0; w.Step(); came += burner.Coal; }
            int stuck = mines.Count(m => m.Output > 0); // wer nichts loswird, bleibt darauf sitzen
            Interlocked.Increment(ref runs); if (mines.Length != at.Length || came < 3 * at.Length || stuck > 0) bad.Add($"{plant}, Felder {string.Join("/", at)}, nach {d}, gedreht nach {turn}: {came} Kohle, {stuck} von {mines.Length} Minen werden nichts los, {Show(plan)}");
        });
        Check("Gemerkt, gedreht, von Gehilfen gebaut: Minen direkt am Kraftwerk liefern weiter hinein", bad.IsEmpty && runs == 84, $"{runs} Welten, {bad.Count} Fehler. {string.Join(" | ", bad.Order().Take(3))}");
    }

    /// <summary>An jeder Bahn einer Brücke eine Mine, auch mit Mühle oder Ofen davor: Wo nach dem Drehen für beide Platz ist, kommt jede Ware am Ende ihrer Bahn an und nur dort.</summary>
    static void Lanes(Checker Check)
    {
        var bad = new ConcurrentBag<string>(); int runs = 0, tight = 0; var jobs = new List<(bool Mill, bool Furnace, Dir D, Dir Side, Dir Turn)>();
        for (var d = Dir.East; d <= Dir.North; d++) foreach (var side in new[] { d.Next(), d.Next().Opposite() }) foreach (var turn in Turns) for (int i = 0; i < 4; i++) jobs.Add((i % 2 == 1, i > 1, d, side, turn));
        Parallel.ForEach(jobs, job =>
        {
            var (mill, furnace, d, side, turn) = job; string what = $"{(mill ? "Mühle" : "Kohle")} nach {d}, {(furnace ? "Ofen" : "Quarz")} nach {side}, gedreht nach {turn}";
            try
            {
                var all = new List<BlueprintPart>(); Put(all, EntityKind.Crossing, 42, 42, d.Dy() == 0 ? Crossing.DirOf(d, side) : Crossing.DirOf(side, d));
                foreach (var (way, first) in new[] { (d, mill ? EntityKind.Mill : EntityKind.Miner), (side, furnace ? EntityKind.GlassFurnace : EntityKind.Miner) })
                {
                    if (!PutBehind(all, first, (42, 42), way)) return; // die passen schon ungedreht nicht nebeneinander
                    if (first != EntityKind.Miner) { var to = all[^1]; if (!Enumerable.Range(0, to.Size).Any(i => PutBehind(all, EntityKind.Miner, Back(to, i), way))) return; }
                    Line(all, 42 + way.Dx(), 42 + way.Dy(), way, 3);
                }
                var plan = new Blueprint(all); if (!HasRoom(plan, turn, [.. ChainsOf(plan, turn, 1).SelectMany(c => c)])) { Interlocked.Increment(ref tight); return; }
                var (w, now, bridge) = Copy(all, turn, way => way == d ? ItemType.Coal : ItemType.Quartz); var ends = new[] { End(w, bridge, Spin(d, turn), 3), End(w, bridge, Spin(side, turn), 3) };
                var want = new[] { mill ? ItemType.Dust : ItemType.Coal, furnace ? ItemType.Glass : ItemType.Quartz }; var good = new int[2]; int wrong = 0;
                for (int t = 0; t < 4000 && good.Min() < 3; t++)
                {
                    foreach (var q in w.Plants) q.Coal = 20; w.Step();
                    for (int i = 0; i < 2; i++) if (ends[i].Count > 0) { if (ends[i].Items[0].Type == want[i]) good[i]++; else wrong++; ends[i].Count = 0; }
                }
                Interlocked.Increment(ref runs); if (good.Min() < 3 || wrong > 0) bad.Add($"{what}: {good[0]} und {good[1]} richtig, {wrong} falsch, {Show(now)}");
            }
            catch (KeyNotFoundException e) { bad.Add($"{what}: {e.Message}"); }
        });
        Check("Gemerkt, gedreht, von Gehilfen gebaut: Beide Bahnen einer Brücke führen die Ware, die sie vorher führten", bad.IsEmpty && runs > 40, $"{runs} Welten, {tight} ohne Platz, {bad.Count} Fehler. {string.Join(" | ", bad.Order().Take(3))}");
    }
}
