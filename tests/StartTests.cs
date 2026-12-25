using System.Diagnostics;
using Fabrik.Sim;

/// <summary>
/// Misst, wie sich eine Ebene für jemanden anfühlt, der gerade erst seine Region geschafft hat. Aufruf: "einstieg gut|neu SEEDS [EBENEN] [KLIMA] [SCHWIERIGKEIT] [log]",
/// Seeds wie 1-8 oder 3,5. Klima wiese, wueste, berge oder reihum. "einstiegwerke [SEEDS]" vergleicht die Stromarten.
/// </summary>
static class StartTests
{
    /// <summary>So kommt ein normaler Spieler aus seiner Region: das meiste Geld verbaut.</summary>
    public const long Money = 150_000, PerMinute = 12_500;
    public const int Mw = 150;

    public static World Ready(int seed, Biome biome, Difficulty difficulty, long money = Money, int mw = Mw)
    {
        var w = World.NewRegion(seed, biome, difficulty);
        foreach (var t in ResearchTree.All) if (t.Ready) w.Learn(t.Tech); // nach 9 bis 13 Stunden ist in der Fabrik alles erforscht
        w.Money = money; w.Realm.RegionDone = true; w.Realm.FactoryMw = mw;
        return w;
    }

    public sealed class Record
    {
        public int Seed; public string Where = ""; public Layer Layer; public bool Passed;
        public int Seconds, FirstPlant = -1, FirstLit = -1, More = -1, Double = -1, SecondLit = -1, Dark, Idle, IdleFrom, Tries, Shops, Poor, PoorFrom;
        public long MoneyStart, MoneyEnd, Income, IncomeStart;
        public readonly List<(int Second, string What)> News = new();
        public readonly List<(int Second, string What)> Learned = new();
        public readonly double[] Mix = new double[Enum.GetValues<StationKind>().Length];
        public string Mw = "";
        /// <summary>Längste Zeit ohne Aufstieg, neuen Ort oder Forschung.</summary>
        public (int From, int Length) Gap(IEnumerable<int> at, int from = 0)
        {
            int last = from; (int From, int Length) best = (0, 0);
            foreach (int s in at.Where(s => s >= from).Append(Seconds)) { if (s - last > best.Length) best = (last, s - last); last = s; }
            return best;
        }
    }

    /// <summary>Spielt eine Ebene zu Ende. factory ist, was die Region je Minute einbringt.</summary>
    public static Record Play(World w, Layer layer, bool good, long factory, int nature = 0, int hours = 9, Action<string>? log = null)
    {
        var b = w.Realm[layer]!;
        var r = new Record { Seed = w.Seed, Layer = layer, MoneyStart = w.Money, IncomeStart = factory + w.Realm.Boards.Where(o => o != b).Sum(o => o.IncomePerMinute) };
        var bot = good ? new RealmBot(w, layer) : null; var trader = good ? new RivalTests.Trader(w, "preis") : null; var fresh = good ? null : new Newcomer(w, layer, nature);
        if (bot != null) bot.Log = t => { log?.Invoke($"{r.Seconds / 60,4}:{r.Seconds % 60:00}  {t}"); };
        var lit = new int[b.Places.Count]; var level = b.Places.Select(p => p.Level).ToArray(); var knew = RealmTree.In(layer).Where(t => w.Realm.Research.Knows(t.Tech)).Select(t => t.Tech).ToHashSet();
        long pocket = 0, cheapest = b.CostOf(StationKind.Solar); double income = 0; int changed = 0, seen = 0, poor = 0; long earned = b.Earned;
        for (; r.Seconds < hours * 3600 && b.Exam != ExamState.Passed; r.Seconds++)
        {
            for (int i = 0; i < World.TicksPerSecond; i++) w.Step();
            pocket += factory; w.Money += pocket / 60; pocket %= 60;
            int now = r.Seconds, count = b.Stations.Count * 1000 + b.Lines.Count + b.Stations.Sum(s => s.Level) * 7 + b.Lines.Sum(l => l.Level) * 3 + b.Places.Sum(p => p.Copy) * 11 + RealmTree.All.Count(t => w.Realm.Research.Knows(t.Tech)) * 13;
            if (good)
            {
                if (now % 5 == 0 && (!b.AllBuilt || b.MarketReady || b.Exam is ExamState.Coming or ExamState.Running || b.Places.Any(p => p.Connected && !p.Own && !Rivals.CanServe(p)))) for (int i = 0; i < 4 && bot!.Act(); i++) { }
                if (now % 30 == 7) trader!.Act();
            }
            else
            {
                fresh!.Act();
                for (; seen < fresh.Log.Count; seen++) log?.Invoke($"{now / 60,4}:{now % 60:00}  {fresh.Log[seen].What}, Geld {w.Money:N0}");
            }
            int after = b.Stations.Count * 1000 + b.Lines.Count + b.Stations.Sum(s => s.Level) * 7 + b.Lines.Sum(l => l.Level) * 3 + b.Places.Sum(p => p.Copy) * 11 + RealmTree.All.Count(t => w.Realm.Research.Knows(t.Tech)) * 13;
            if (after != count) { r.Shops++; if (now - changed > r.Idle && !b.AllBuilt) (r.Idle, r.IdleFrom) = (now - changed, changed); changed = now; }
            if (r.FirstPlant < 0 && b.Stations.Any(s => s.Spec.MakesPower)) r.FirstPlant = now;
            foreach (var p in b.Places)
            {
                if (p.Own) continue;
                // Versorgt heißt: zwei Minuten am Stück hell, mit dem Strom des Spielers
                lit[p.Index] = p.Connected && p.FullyLit && p.BoughtMw == 0 && p.DemandMw > 0 ? lit[p.Index] < 0 ? lit[p.Index] : lit[p.Index] + 1 : lit[p.Index] < 0 ? lit[p.Index] : 0;
                if (lit[p.Index] == 120) { lit[p.Index] = -1; r.News.Add((now, "hell " + p.Name)); if (r.FirstLit < 0) r.FirstLit = now; else if (r.SecondLit < 0) r.SecondLit = now; }
                if (p.Level > level[p.Index]) { level[p.Index] = p.Level; if (p.Connected && p.RivalPermille < 500) r.News.Add((now, $"{p.Name} {p.Level}")); }
            }
            foreach (var t in RealmTree.In(layer)) if (!knew.Contains(t.Tech) && w.Realm.Research.Knows(t.Tech)) { knew.Add(t.Tech); r.News.Add((now, t.Name)); r.Learned.Add((now, t.Name)); }
            income += ((b.Earned - earned) * 60 - income) / 120; earned = b.Earned; // geglättet über zwei Minuten
            if (r.More < 0 && income >= r.IncomeStart / 4) r.More = now;
            if (r.Double < 0 && income >= r.IncomeStart) r.Double = now;
            poor = w.Money < cheapest && !b.AllBuilt ? poor + 1 : 0;
            if (poor > r.Poor) (r.Poor, r.PoorFrom) = (poor, now - poor);
            for (int i = 0; i < r.Mix.Length; i++) r.Mix[i] = r.Mix[i] * 0.9985 + b.MwOf[i];
            if (log != null && now % 600 == 0) log($"{now / 60,4} min: Geld {w.Money:N0}, {b.IncomePerMinute:N0} $/min, {b.SuppliedMw:N0} von {b.DemandMw:N0} MW; " + string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Name[..Math.Min(5, p.Name.Length)]} {p.Level}{(p.Limit is PlaceLimit.None or PlaceLimit.Done ? "" : p.Limit)}")));
        }
        (r.Passed, r.MoneyEnd, r.Income, r.Dark, r.Tries) = (b.Exam == ExamState.Passed, w.Money, b.IncomePerMinute, b.ShortSeconds is var d ? (int)d : 0, bot?.Tries ?? fresh!.Tries);
        r.Mw = string.Join(", ", (bot?.Built ?? fresh!.Built).OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key.Spec().Name}"));
        return r;
    }

    static string At(int seconds) => seconds < 0 ? "nie" : $"{seconds / 60}";
    static IEnumerable<int> Seeds(string text) => text.Split(',').SelectMany(t => t.Split('-') is [var a, var z] ? Enumerable.Range(int.Parse(a), int.Parse(z) - int.Parse(a) + 1) : [int.Parse(t)]);

    public static void Run(string[] args)
    {
        bool good = args.ElementAtOrDefault(1) != "neu", log = args.Contains("log");
        int layers = int.TryParse(args.ElementAtOrDefault(3), out int n) ? n : 1;
        string climate = args.ElementAtOrDefault(4) ?? "wiese"; string hard = args.ElementAtOrDefault(5) ?? "Normal";
        int[] from = Environment.GetEnvironmentVariable("ANFANG") is { } own ? own.Split(',').Select(int.Parse).ToArray() : [(int)Money, (int)PerMinute, Mw];
        foreach (int seed in Seeds(args.ElementAtOrDefault(2) ?? "1-4"))
        {
            var biome = climate == "reihum" ? Biomes.All[seed % Biomes.All.Count] : Biomes.All.First(b => b.Id == climate);
            var difficulty = hard == "reihum" ? (Difficulty)(seed / 3 % 3) : Enum.Parse<Difficulty>(hard, true);
            var w = Ready(seed, biome, difficulty, from[0], from[2]);
            foreach (var l in Layers.All.Take(layers))
            {
                if (!w.Realm.Open(l.Layer)) { Console.WriteLine($"{l.Name} geht nicht auf"); break; }
                var watch = Stopwatch.StartNew();
                var r = Play(w, l.Layer, good, from[1], seed, log: log ? t => Console.WriteLine(t) : null);
                Console.WriteLine(Line(r, $"{seed,2} {biome.Id,-6} {difficulty,-6} {l.Id,-9}") + $" [{watch.ElapsedMilliseconds / 1000} s]");
                if (!r.Passed) { var b = w.Realm[l.Layer]!; Console.WriteLine($"   hängt: {b.Exam}, {string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Name} {p.Level} {p.Limit} {(p.Held ? "gehalten" : "")}"))}; Markt {w.Realm.Rivals.AlliedPercent(b)} %"); break; }
            }
        }
    }

    static string Line(Record r, string head)
    {
        var all = r.Gap(r.News.Select(x => x.Second)); var study = r.Gap(r.Learned.Select(x => x.Second)); double sum = Math.Max(1, r.Mix.Sum());
        return $"{head} {(r.Passed ? "fertig" : "OFFEN ")} {r.Seconds / 60,3} min | Werk {At(r.FirstPlant),3} hell {At(r.FirstLit),3} zweiter {At(r.SecondLit),3} | +25% {At(r.More),3} +100% {At(r.Double),3} | Pause {r.Idle / 60.0,4:0.0} ab {r.IdleFrom / 60,3}, pleite {r.Poor / 60.0,4:0.0} ab {r.PoorFrom / 60,3} | Lücke {all.Length / 60,3} ab {all.From / 60,3}, Forschung {study.Length / 60,3} ab {study.From / 60,3} ({r.Learned.Count}) | bis 30: {r.News.Count(x => x.Second < 1800),2} bis 60: {r.News.Count(x => x.Second is >= 1800 and < 3600),2} | dunkel {r.Dark / 60,3} | Prüfung {r.Tries} | Geld {r.MoneyStart / 1000.0:N0} T auf {r.MoneyEnd / 1000.0:N0} T, {r.IncomeStart / 1000.0:N0} auf {r.Income / 1000.0:N0} T/min"
            + (Environment.GetEnvironmentVariable("MEHR") == null ? "" : "\n     " + string.Join(", ", r.Learned.Select(x => $"{x.Second / 60} {x.What}")) + "\n     Mix " + string.Join(", ", Stations.All.Where(s => r.Mix[(int)s.Kind] / sum > 0.005).OrderByDescending(s => r.Mix[(int)s.Kind]).Select(s => $"{s.Name} {r.Mix[(int)s.Kind] * 100 / sum:0}")) + "\n     " + r.Mw);
    }
}
