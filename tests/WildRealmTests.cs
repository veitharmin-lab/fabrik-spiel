using System.Collections.Concurrent;
using System.Diagnostics;
using Fabrik.Sim;

/// <summary>
/// Teil "wildebenen" [Spiele] [erster Seed] [Ordner mit Spielständen]: Spieler ohne Plan auf allen Ebenen, in allen Schwierigkeiten und auf Spielständen
/// aus alten Versionen. Nach jeder Sekunde muss auf jedem Brett die Strombilanz aufgehen, Anschauen darf nichts ändern, ein abgelehnter Befehl auch nicht,
/// und ein geladenes Spiel läuft genauso weiter.
/// </summary>
static class WildRealmTests
{
    static readonly string[] Old = ["0.8", "0.9", "0.10", "0.11"];
    static readonly string[] Styles = ["preis", "alles", "bund", "kauf", "teuer", "nichts"];
    static readonly int[] Odd = [0, 1, -1, 2, 3, 7, 8, 15, 16, 31, 255, 256, 1000, 65_536, int.MaxValue, int.MinValue, int.MaxValue - 1];

    sealed class Tally { public long Commands, Odd, Refused, Looks, Loads, Trips, Buys, Partners, Exams, Passed, Fights, Satellites, Fusions, Researched, Seconds; public readonly int[] Top = new int[4]; public readonly ConcurrentDictionary<string, int> Kinds = new(); }

    public static void Run(int count, int first, string? folder, Action<string, bool, string> check)
    {
        var clock = Stopwatch.StartNew(); var tally = new Tally(); var errors = new ConcurrentBag<(int Seed, string Text)>();
        string[] files = folder == null ? [] : [.. Directory.GetFiles(folder, "*.json").Order(StringComparer.Ordinal)];
        Parallel.For(first, first + count, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Environment.GetEnvironmentVariable("KERNE") ?? "4") }, seed =>
        {
            string where = $"Spiel {seed}";
            try { if (Play(seed, files, tally, ref where) is { } bad) errors.Add((seed, $"{where}: {bad}")); }
            catch (Exception e) { errors.Add((seed, $"{where}: {e.GetType().Name} {e.Message} {string.Join(" < ", (e.StackTrace ?? "").Split('\n').Take(4).Select(s => s.Trim()))}")); }
        });
        foreach (var (_, text) in errors.OrderBy(e => e.Seed).Take(25)) Console.WriteLine("       " + text);
        Console.WriteLine($"       {tally.Seconds} Sekunden Spiel, {tally.Commands} Befehle, {tally.Odd} unsinnige, {tally.Refused} abgelehnte nachgeprüft, {tally.Looks} mal alles angeschaut, {tally.Loads} mal geladen, {tally.Trips} Reisen, {tally.Exams} Prüfungen, {tally.Passed} bestanden, "
            + $"{tally.Buys} Firmen gekauft, {tally.Partners} Bündnisse, {tally.Fights} Sekunden Preiskampf, {tally.Satellites} Satelliten, {tally.Fusions} Sekunden Fusion, {tally.Researched} erforscht, höchste Ebene {string.Join("/", tally.Top)}, {clock.Elapsed.TotalSeconds:0} s");
        Console.WriteLine($"       Werke: {string.Join(", ", tally.Kinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}");
        check($"Wilde Spieler auf allen Ebenen ({count} Spiele)", errors.IsEmpty, $"{errors.Count} mit Fehlern");
        if (count >= 24) check("Dabei kam auch alles vor", tally is { Trips: > 0, Exams: > 0, Buys: > 0, Loads: > 0, Refused: > 0 } && tally.Top[3] > 0, "");
    }

    static World Start(int seed, string[] files, Random r, out string name)
    {
        World w;
        if (files.Length > 0) { string file = files[seed % files.Length]; name = Path.GetFileName(file); w = SaveGame.Read(File.ReadAllText(file)); }
        else if (seed % 2 == 0) { string v = Old[seed / 2 % Old.Length]; name = "aus " + v; w = SaveGame.Read(ExportTests.OldSave(v)); }
        else { var d = (Difficulty)(seed / 2 % 3); name = $"{d}"; w = World.NewRegion(seed, Biomes.All[seed / 6 % Biomes.All.Count], d); }
        if (!w.Realm.RegionDone && w.Regions.Active == 0)
        {
            foreach (var c in w.Cities) if (r.Next(3) > 0) c.SetSteps(c.MaxSteps);
            w.FinaleDone = true; w.Regions.Finish();
        }
        return w;
    }

    static string? Play(int seed, string[] files, Tally tally, ref string where)
    {
        var r = new Random(seed); var w = Start(seed, files, r, out string name);
        where = $"Spiel {seed} ({name})";
        string style = Styles[seed % Styles.Length];
        w.Money += (long)r.Next(1, 100) * 1_000_000;
        w.Do(CommandType.RealmOpen, 0);
        World? seen = null; Board? top = null; RealmBot bot = null!; RivalTests.Trader trader = null!;
        int seconds = 900 + r.Next(900);
        for (int second = 0; second < seconds; second++)
        {
            where = $"Spiel {seed} ({name}), Tick {w.Tick}, Region {w.Regions.Active}";
            for (int t = 0; t < World.TicksPerSecond; t++)
            {
                if (r.Next(3) == 0)
                {
                    var l = (Layer)r.Next(3);
                    if (r.Next(3) == 0) Market(w, r); else if (r.Next(8) == 0) Study(w, r, l); else RealmLogicTests.Act(w, r, l);
                    Interlocked.Increment(ref tally.Commands);
                }
                if (r.Next(25) == 0 && Nonsense(w, r, tally) is { } odd) return odd;
                if (r.Next(12) == 0) ReplayTests.Act(w, r);
                w.Step();
                if (w.Tick % World.TicksPerSecond == 0 && Broken(w) is { } bad) return bad;
            }
            Interlocked.Increment(ref tally.Seconds);
            if (second % 150 == 149) { if (Reload(w) is { } apart) return apart; Interlocked.Increment(ref tally.Loads); if (r.Next(3) == 0) { var again = SaveGame.Read(SaveGame.Write(w)); w = again; } } // manchmal mit dem geladenen weiter
            if (w.Realm.Top is { } now)
            {
                if (seen != w || top != now) (seen, top, bot, trader) = (w, now, new(w, now.Spec.Layer), new(w, style));
                if (second % 4 == 0) bot.Act();
                if (second % 30 == 7) trader.Act();
                Progress(w, r, now, tally);
            }
            if (r.Next(200) == 0) w.Money += (long)r.Next(1, 1000) * 1_000_000 * w.Realm.Boards.Count();
            if (r.Next(400) == 0) w.Money = r.Next(1, 6) * 100; // plötzlich fast pleite, aber für ein Kraftwerk reicht es noch
            if (r.Next(40) == 0) { if (Looking(w, r) is { } touched) return touched; Interlocked.Increment(ref tally.Looks); }
            if (r.Next(250) == 0)
            {
                var goals = w.Realm.MapOf(Layer.Country).Places.Select((_, i) => i).Where(w.Regions.CanTravel).ToList();
                if (goals.Count == 0) continue;
                long money = w.Money, balance = w.Realm.Balance; int to = goals[r.Next(goals.Count)]; var from = w;
                if (w.Do(CommandType.Travel, to) == 0) return $"Reise nach {to} geht nicht, obwohl CanTravel ja sagt";
                w = w.Successor!; Interlocked.Increment(ref tally.Trips);
                if (w.Plants.Count == 0 && money < 1_000 && w.Money > money && w.Money <= 1_000) money = w.Money; // wer pleite ankommt, bekommt den Rest für ein Kraftwerk, siehe HelpIfStuck
                if (w.Money != money || w.Realm.Balance != balance || w.Regions.Active != to) return $"Nach der Reise {w.Money} statt {money} $, {w.Realm.Balance} statt {balance}, Region {w.Regions.Active} statt {to}";
                if (from.Difficulty != w.Difficulty) return $"Nach der Reise {w.Difficulty} statt {from.Difficulty}";
            }
        }
        Interlocked.Increment(ref tally.Top[w.Realm.Boards.Count()]);
        Interlocked.Add(ref tally.Buys, w.Realm.Rivals.All.Count(x => x.State == RivalState.Owned)); Interlocked.Add(ref tally.Partners, w.Realm.Rivals.All.Count(x => x.State == RivalState.Partner));
        Interlocked.Add(ref tally.Researched, RealmTree.All.Count(x => w.Realm.Research.Knows(x.Tech))); Interlocked.Add(ref tally.Satellites, w.Realm.Boards.Sum(b => b.Satellites));
        foreach (var b in w.Realm.Boards) { if (b.Exam == ExamState.Passed) Interlocked.Increment(ref tally.Passed); foreach (var s in b.Stations) tally.Kinds.AddOrUpdate(s.Kind.ToString(), 1, (_, n) => n + 1); }
        return null;
    }

    /// <summary>Hilft nach, damit es auch die oberen Ebenen und Prüfungen gibt.</summary>
    static void Progress(World w, Random r, Board top, Tally tally)
    {
        if (w.Realm.Rivals.All.Any(x => x.Fights != 0)) Interlocked.Increment(ref tally.Fights);
        if (top.Stations.Any(s => s.Lit)) Interlocked.Increment(ref tally.Fusions);
        if (r.Next(60) == 0) foreach (var p in top.Places) if (!p.Own && r.Next(3) == 0) p.Size = Math.Min(Place.Full, p.Size + r.Next(Place.Full / 2));
        if (r.Next(150) == 0 && top.Exam is ExamState.Locked or ExamState.Failed && w.Realm.Rivals.StartExam(top)) Interlocked.Increment(ref tally.Exams);
        if (r.Next(300) == 0 && top.Exam is ExamState.Locked or ExamState.Ready) { foreach (var p in top.Places) if (!p.Own) p.Size = Place.Full; (top.Exam, top.MarketReady) = (ExamState.Ready, true); if (top.StartExam()) Interlocked.Increment(ref tally.Exams); }
        if (r.Next(40) == 0 && top.Exam is ExamState.Coming or ExamState.Running) top.ExamStart -= 20 * r.Next(300, 900);
        if (r.Next(300) == 0 && top.Spec.Layer < Layer.Planet && top.Exam is not (ExamState.Coming or ExamState.Running)) { top.Exam = ExamState.Passed; w.Do(CommandType.RealmOpen, (int)top.Spec.Layer + 1); }
        // Späte Technik: sonst kommen Fusion und Satelliten in so kurzer Zeit nie vor
        if (r.Next(400) == 0) foreach (var t in RealmTree.In(top.Spec.Layer)) if (!w.Realm.Research.Knows(t.Tech) && r.Next(4) > 0 && RealmTree.In(t.Layer, t.Branch).Take(t.Step).All(q => w.Realm.Research.Knows(q.Tech))) w.Realm.Research.Learn(t.Tech);
        if (r.Next(20) == 0)
        {
            var kind = r.Next(4) switch { 0 => StationKind.Fusion, 1 => StationKind.SpacePort, 2 => StationKind.Receiver, _ => StationKind.HeatStore };
            var spots = Enumerable.Range(0, top.Map.Count).Where(c => top.Why(kind, c) == BuildLimit.None).ToList();
            if (spots.Count > 0) w.Do(CommandType.BoardBuild, spots[r.Next(spots.Count)], (int)kind, c: (int)top.Spec.Layer);
            foreach (var s in top.Stations) if (s.Kind == StationKind.Fusion && !s.Lit && r.Next(3) == 0) s.Heat = 58; // fast gezündet
            if (top.LaunchDone > 0) top.LaunchDone = Math.Min(top.LaunchDone, w.Tick + 40);
            if (top.CanLaunch) w.Do(CommandType.BoardAct, top.Stations.First(s => s.Kind == StationKind.SpacePort).Cell, (int)Realm.Act.Launch, c: (int)top.Spec.Layer);
        }
        if (r.Next(200) == 0) foreach (var f in top.Map.Fields) if (r.Next(4) == 0) f.Left = r.Next(3) == 0 ? 0 : f.Left / 50;
    }

    static void Market(World w, Random r)
    {
        int l = r.Next(3);
        switch (r.Next(6))
        {
            case 0: case 1: if (w.Realm[(Layer)l] is { } b) w.Do(CommandType.PlacePrice, r.Next(b.Places.Count), r.Next(-1, 2), c: l); break;
            case 2: w.Do(CommandType.Campaign, r.Next(Standing.Count), r.Next(4)); break;
            case 3: if (r.Next(6) == 0) w.Do(CommandType.BuyRival, r.Next(w.Realm.Rivals.All.Count)); break;
            case 4: w.Do(CommandType.Partner, r.Next(w.Realm.Rivals.All.Count), r.Next(4) == 0 ? 0 : 1); break;
            default: if (r.Next(20) == 0) w.Do(CommandType.Trade, r.Next(2)); break;
        }
    }

    static void Study(World w, Random r, Layer l)
    {
        if (r.Next(3) == 0) w.Do(CommandType.BoardResearch, r.Next(3), 1, c: (int)l); else w.Do(CommandType.BoardResearch, r.Next(RealmTree.All.Length), 0, c: (int)l);
        if (r.Next(100) == 0) { var t = RealmTree.All[r.Next(RealmTree.All.Length)]; if (w.Realm[t.Layer] != null && w.Realm.Research.WhyNot(t.Tech) is ResearchLimit.Points or ResearchLimit.Probes) w.Realm.Research.Learn(t.Tech); }
    }

    static readonly CommandType[] Types = [.. Enum.GetValues<CommandType>().Where(t => t != CommandType.Travel)];
    /// <summary>Ein Befehl mit sinnlosen Zahlen. Lehnt das Spiel ihn ab, muss alles beim Alten sein.</summary>
    static string? Nonsense(World w, Random r, Tally tally)
    {
        int Any() => r.Next(3) == 0 ? r.Next(-5, 2_000) : Odd[r.Next(Odd.Length)];
        var type = r.Next(4) == 0 ? Types[r.Next(Types.Length)] : Types.Where(t => t >= CommandType.RealmOpen).ElementAt(r.Next(Types.Count(t => t >= CommandType.RealmOpen)));
        var c = new Command(w.Tick, 0, type, Any(), Any(), (EntityKind)r.Next(256), (Dir)r.Next(6), Any());
        bool test = type >= CommandType.RealmOpen && r.Next(4) == 0; ulong before = test ? w.Checksum() : 0;
        Interlocked.Increment(ref tally.Odd);
        int done = w.Do(c);
        if (!test || done != 0) return null;
        Interlocked.Increment(ref tally.Refused);
        return w.Checksum() == before ? null : $"Abgelehnt und trotzdem etwas geändert: {c}";
    }

    /// <summary>Alles, was Karten und Fenster fragen. Es darf nie abstürzen und nichts verändern.</summary>
    static string? Looking(World w, Random r)
    {
        ulong before = w.Checksum(); var x = w.Realm; long sum = 0; var m = x.Rivals; var fame = x.Standing;
        foreach (var b in x.Boards)
        {
            var l = b.Spec.Layer;
            sum += b.Outlook(40).Length + b.Outlook(40, true).Length + b.MeanPrice + b.CrowdPercent + b.SkyMw + b.OilRoom + b.LaunchCost + m.YourPercent(b) + m.AlliedPercent(b) + b.Places.Count(p => b.OtherNetHelps(p) || m.Grows(b, p)) + (b.ExamKnown ? 1 : 0);
            for (int i = 0; i < 60; i++)
            {
                int cell = r.Next(b.Map.Count); var k = (StationKind)r.Next(Stations.All.Count); var why = b.Why(k, cell);
                sum += b.MeanPercent(k, cell) + b.Quote(k, cell).Cost + b.NearestNode(cell, i % 2 == 0);
                var bill = x.PriceAfterParts(b, k, cell);
                if (bill.Cash < 0 || bill.Cash > bill.Cost || why == BuildLimit.None && bill.Cost <= 0) return $"{l}: {k} auf Feld {cell} kostet {bill.Cash} von {bill.Cost}";
            }
            foreach (var s in b.Stations) { sum += b.MeanMw(s) + b.FirmMw(s) + b.WeatherAt(s, w.Tick + 5_000, (w.DayTick + 5_000) % World.DayTicks); if (x.RefundAfterParts(b, s).Cash < 0) return $"{l}: {s.Kind} gibt {x.RefundAfterParts(b, s).Cash} zurück"; }
            foreach (var p in b.Places)
            {
                sum += b.LinesTo(p) + b.CopyCost(p) + b.DemandAt(p, 9_000) + m.YourBid(b, p).Sum + m.YourShareAt(b, p) + m.HabitAt(l, p.Index) + (m.LeaderAt(b, p)?.Index ?? -1) + (m.SellerAt(b, p)?.Index ?? -1);
                foreach (var f in m.On(l)) sum += m.BidOf(f, b, p).Sum;
            }
            foreach (Probe p in Enum.GetValues<Probe>()) sum += x.Research.ProbesOf(l, p) + x.Research.ProbeRoom(l, p);
            if (x.Research.Points(l) < 0) return $"{l}: {x.Research.Points(l)} Punkte";
        }
        foreach (var f in m.All) { sum += m.RevenueOf(f) + (int)m.WhyNotBuy(f) + (int)m.WhyNotPartner(f) + (int)m.WhyNotEnd(f); if (m.PriceOf(f) < 0) return $"{f.Info.Name} kostet {m.PriceOf(f)}"; }
        foreach (var n in m.News) if (string.IsNullOrWhiteSpace(m.TextOf(n))) return $"Meldung {n.Kind} ohne Text";
        foreach (var f in fame.Present) { sum += fame.Natural(f.Faction) + fame.Why(f.Faction).Sum(q => q.Points) + fame.SizeOf(f.Faction); for (int i = 0; i < 4; i++) if (fame.CostOf(f.Faction, i) < 0) return $"Kampagne kostet {fame.CostOf(f.Faction, i)}"; }
        foreach (var t in RealmTree.All) sum += (int)x.Research.StateOf(t.Tech) + (int)x.Research.WhyNot(t.Tech) + x.Research.Cost(t.Tech).Points;
        foreach (Layer l in Enum.GetValues<Layer>()) if (x[l] != null || r.Next(10) == 0) sum += x.MapOf(l).Places.Count;
        for (int i = -1; i <= x.MapOf(Layer.Country).Places.Count; i++) sum += w.Regions.PlanOf(i)?.GoalMw ?? 0;
        if (w.Regions.Idle.Count > 0) sum += w.Regions.Look(w.Regions.Idle[r.Next(w.Regions.Idle.Count)].Place)!.Cities.Count;
        sum += w.Regions.IncomeIfLeft + w.IncomePerMinute;
        return w.Checksum() == before ? null : "Anschauen hat etwas verändert";
    }

    static string? Reload(World w)
    {
        string text = SaveGame.Write(w); var a = SaveGame.Read(text);
        if (SaveGame.Write(a) != text) return "Der Spielstand ändert sich beim Laden: " + Apart(SaveGame.Write(a), text);
        var b = SaveGame.Read(text);
        for (int i = 0; i < 500; i++) { a.Step(); b.Step(); }
        if (a.Checksum() != b.Checksum()) return "Zweimal geladen, zwei Verläufe";
        // Auch das laufende Spiel selbst muss so weitergehen wie sein geladenes Gegenstück
        var now = SaveGame.Read(text); (now.Player.MoveX, now.Player.MoveY, now.Player.MineTarget, now.Player.MineProgress) = (w.Player.MoveX, w.Player.MoveY, w.Player.MineTarget, w.Player.MineProgress);
        for (int i = 0; i < 400; i++) { w.Step(); now.Step(); }
        return w.Checksum() == now.Checksum() ? null : "Geladen läuft es anders weiter: " + Apart(SaveGame.Write(now), SaveGame.Write(w));
    }
    static string Apart(string a, string b) { int i = 0; while (i < Math.Min(a.Length, b.Length) && a[i] == b[i]) i++; return $"bei {i}: {a[Math.Max(0, i - 90)..Math.Min(a.Length, i + 40)]} | {b[Math.Max(0, i - 10)..Math.Min(b.Length, i + 40)]}"; }

    /// <summary>Was auf jedem Brett nach jeder Sekunde stimmen muss.</summary>
    static string? Broken(World w)
    {
        if (w.Money < 0) return $"Geld {w.Money}";
        if (w.Realm.Owed < 0) return $"Schulden {w.Realm.Owed}";
        var m = w.Realm.Rivals;
        foreach (var b in w.Realm.Boards)
        {
            string at = b.Spec.Name; var l = b.Spec.Layer; if (b.Now != w.Tick) continue; // eben erst aufgegangen
            long made = b.MwOf.Sum(x => (long)x), used = b.LostMw + b.ExportMw;
            foreach (var p in b.Places)
            {
                used += p.SuppliedMw - p.BoughtMw;
                if (p.SuppliedMw < 0 || p.SuppliedMw > p.DemandMw || p.BoughtMw < 0 || p.BoughtMw > p.SuppliedMw || p.CleanMw < 0 || p.CleanMw > p.SuppliedMw) return $"{at}, {p.Name}: {p.SuppliedMw} von {p.DemandMw} MW, sauber {p.CleanMw}, zugekauft {p.BoughtMw}";
                if (p.Size is < 0 or > Place.Full || p.RivalPermille is < 0 or > 1000 || p.CleanMean is < 0 or > 10_000) return $"{at}, {p.Name}: Größe {p.Size}, Konkurrenz {p.RivalPermille}, sauber {p.CleanMean}";
                if (p.TakenMw < 0 || p.TakenMw > Math.Max(0, p.OfferMw) || p.OfferMw < 0) return $"{at}, {p.Name}: gibt {p.TakenMw} von {p.OfferMw} MW";
                if (p.Own && p.DemandMw != 0) return $"{at}, {p.Name}: eigener Ort mit Bedarf {p.DemandMw}";
                long shares = 0; foreach (var f in m.All) if (f.Shares[(int)l] is { } s) { if (s[p.Index] < 0) return $"{at}, {p.Name}: {f.Info.Name} mit {s[p.Index]}"; shares += s[p.Index]; }
                if (shares > RivalRules.All) return $"{at}, {p.Name}: Firmen haben zusammen {shares}";
            }
            foreach (var s in b.Stations)
            {
                used += s.Taken; // Solarfelder nebeneinander und ein guter Blitz geben auch mehr als die Nennleistung
                if (s.Load < 0 || s.Load > s.Can || s.Can < 0 || s.Can > b.PeakMw(s) * 3L / 2 || s.Taken < 0 || s.Stock < 0) return $"{at}: {s.Kind} Stufe {s.Level} gibt {s.Load} von {s.Can} von {b.PeakMw(s)}, nimmt {s.Taken}, hat {s.Stock}";
                if (s.Spec.IsStore && s.Stock > b.StoreRoom(s) || s.Kind == StationKind.Algae && s.Stock > 1_000_000) return $"{at}: {s.Kind} mit {s.Stock} von {b.StoreRoom(s)}";
                if (s.Level < 1 || s.Level > s.Spec.Levels) return $"{at}: {s.Kind} mit Stufe {s.Level}";
            }
            if (made != used) return $"{at}: erzeugt {made} MW, verbraucht {used} (Verlust {b.LostMw}, nach oben {b.ExportMw})";
            foreach (var q in b.Lines) if (Math.Abs((long)q.Flow) > q.Limit && q.Edge >= 0) return $"{at}: Leitung trägt {q.Flow} von {q.Limit}";
            foreach (var f in b.Map.Fields) if (f.Left < 0 || f.Left > f.Max) return $"{at}: Vorkommen {f.Kind} mit {f.Left} von {f.Max}";
            if (b.OilStock < 0 || b.OilStock > b.OilRoom || b.Satellites < 0) return $"{at}: Öl {b.OilStock} von {b.OilRoom}, {b.Satellites} Satelliten";
        }
        foreach (var f in m.All) if (f.Relation is < -100 or > 100 || f.Purse < 0) return $"{f.Info.Name}: Verhältnis {f.Relation}, Kasse {f.Purse}";
        foreach (var f in w.Realm.Standing.Present) if (w.Realm.Standing.OpinionOf(f.Faction) is < -100 or > 100) return $"{f.Faction}: Meinung {w.Realm.Standing.OpinionOf(f.Faction)}";
        return null;
    }
}
