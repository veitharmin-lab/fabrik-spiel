using System.Diagnostics;
using Fabrik.Sim;

/// <summary>
/// Misst, wie sich eine Ebene für jemanden anfühlt, der gerade erst seine Region geschafft hat. Aufruf: "einstieg gut|neu SEEDS [EBENEN] [KLIMA] [SCHWIERIGKEIT] [log]",
/// Seeds wie 1-8 oder 3,5. Klima wiese, wueste, berge oder reihum. "einstiegwerke [SEEDS]" vergleicht die Stromarten.
/// Umgebung: BIS=Minuten (nur der Anfang), MEHR=1 (Forschung und Stromarten), ANFANG=Geld,Einnahmen,MW, STAND=Ordner (Spielstände schreiben).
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
        public int Seconds, FirstPlant = -1, FirstLit = -1, FirstUp = -1, More = -1, Double = -1, SecondLit = -1, Dark, Idle, IdleFrom, Tries, Shops, Poor, PoorFrom;
        public long MoneyStart, MoneyEnd, Income, IncomeStart;
        public readonly List<(int Second, string What)> News = new();
        public readonly List<(int Second, string What)> Learned = new();
        public readonly double[] Mix = new double[Enum.GetValues<StationKind>().Length];
        public string Mw = "";
        /// <summary>Woran es beim ersten Ort lag, bis er zum ersten Mal wuchs, in Sekunden.</summary>
        public readonly int[] Held = new int[Enum.GetValues<PlaceLimit>().Length];
        /// <summary>Alle fünf Minuten Geld und was die Ebene je Minute einbringt.</summary>
        public readonly List<(long Money, long Income)> Course = new();
        /// <summary>Längste Zeit ohne Aufstieg, neuen Ort oder Forschung.</summary>
        public (int From, int Length) Gap(IEnumerable<int> at, int from = 0)
        {
            int last = from; (int From, int Length) best = (0, 0);
            foreach (int s in at.Where(s => s >= from).Append(Seconds)) { if (s - last > best.Length) best = (last, s - last); last = s; }
            return best;
        }
    }

    /// <summary>Spielt eine Ebene zu Ende. factory ist, was die Region je Minute einbringt.</summary>
    public static Record Play(World w, Layer layer, bool good, long factory, int nature = 0, double hours = 9, Action<string>? log = null)
    {
        var b = w.Realm[layer]!;
        var r = new Record { Seed = w.Seed, Layer = layer, MoneyStart = w.Money, IncomeStart = factory + w.Realm.Boards.Where(o => o != b).Sum(o => o.IncomePerMinute) };
        var bot = good ? new RealmBot(w, layer) { Pocket = r.IncomeStart } : null; var trader = good ? new RivalTests.Trader(w, "preis") : null; var fresh = good ? null : new Newcomer(w, layer, nature);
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
                if (p.Level > level[p.Index]) { level[p.Index] = p.Level; if (p.Connected && p.RivalPermille < 500) { r.News.Add((now, $"{p.Name} {p.Level}")); if (r.FirstUp < 0) r.FirstUp = now; } }
            }
            if (r.FirstUp < 0 && b.Places.Where(p => p.Connected && !p.Own).ToList() is { Count: > 0 } mine) r.Held[(int)mine.MinBy(p => (p.Limit == PlaceLimit.None ? 0 : 1, -p.Size, p.Index))!.Limit]++;
            foreach (var t in RealmTree.In(layer)) if (!knew.Contains(t.Tech) && w.Realm.Research.Knows(t.Tech)) { knew.Add(t.Tech); r.News.Add((now, t.Name)); r.Learned.Add((now, t.Name)); }
            income += ((b.Earned - earned) * 60 - income) / 120; earned = b.Earned; // geglättet über zwei Minuten
            if (r.More < 0 && income >= r.IncomeStart / 4) r.More = now;
            if (r.Double < 0 && income >= r.IncomeStart) r.Double = now;
            if (now % 300 == 299) r.Course.Add((w.Money, (long)income));
            poor = w.Money < cheapest && !b.AllBuilt ? poor + 1 : 0;
            if (poor > r.Poor) (r.Poor, r.PoorFrom) = (poor, now - poor);
            for (int i = 0; i < r.Mix.Length; i++) r.Mix[i] = r.Mix[i] * 0.9985 + b.MwOf[i];
            if (log != null && now % 600 == 0) log($"{now / 60,4} min: Geld {w.Money:N0}, {b.IncomePerMinute:N0} $/min, {b.SuppliedMw:N0} von {b.DemandMw:N0} MW; " + string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Name[..Math.Min(5, p.Name.Length)]} {p.Level}{(p.Limit is PlaceLimit.None or PlaceLimit.Done ? "" : p.Limit)}")) + $"; Punkte {w.Realm.Research.Points(layer)} (+{w.Realm.Research.PointsPerMinute(layer):0}), Proben {string.Join("/", Enum.GetValues<Probe>().Select(x => w.Realm.Research.ProbesOf(layer, x)))} (+{string.Join("/", Enum.GetValues<Probe>().Select(x => w.Realm.Research.ProbesPerMinute(layer, x).ToString("0.0")))})");
        }
        (r.Passed, r.MoneyEnd, r.Income, r.Dark, r.Tries) = (b.Exam == ExamState.Passed, w.Money, b.IncomePerMinute, b.ShortSeconds is var d ? (int)d : 0, bot?.Tries ?? fresh!.Tries);
        r.Mw = string.Join(", ", (bot?.Built ?? fresh!.Built).OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key.Spec().Name}"));
        return r;
    }

    /// <summary>Teil von „ebenenforschung“: Mit dem Geld aus der Region kommt jeder ins Land hinein und hindurch, auch wer sich ungeschickt anstellt.</summary>
    public static void Check(Action<string, bool, string> check)
    {
        World Map(int seed) { var w = Ready(seed, Biomes.All[seed % Biomes.All.Count], (Difficulty)(seed / 3 % 3)); w.Realm.Open(Layer.Country); return w; }
        // Leitung, Institut und ein Kohlekraftwerk samt Leitung gehen gleich am Anfang, dann muss niemand warten, bevor etwas passiert
        var first = Enumerable.Range(1, 9).Select(seed =>
        {
            var b = Map(seed).Realm[Layer.Country]!; int home = b.Places[0].Cell, to = b.Places[1].Cell;
            long coal = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(StationKind.Coal, c) == BuildLimit.None && b.Quote(StationKind.Coal, c).To >= 0).Min(c => b.Quote(StationKind.Coal, c).Cost);
            return (Seed: seed, Cost: coal + b.CostOf(StationKind.Institute) + (b.Map.Distance(home, to) <= LineRules.MaxCells * 100 ? b.LineCost(LineKind.Power, home, to) : 0));
        }).ToList();
        check("Leitung, Institut und Kohlekraftwerk kann man sich fast überall sofort leisten", first.Count(x => x.Cost <= Money) >= 7 && first.Max(x => x.Cost) <= Money + 3 * PerMinute, string.Join(" ", first.Select(x => $"{x.Cost / 1000}")) + " Tausend $");

        var good = new[] { 2, 4, 9 }.Select(seed => Play(Map(seed), Layer.Country, true, PerMinute, seed, 1)).ToList();
        check("Guter Spieler: der erste Ort wächst in gut einer halben Stunde, bis dahin ist schon etwas passiert", good.All(r => r.FirstUp is > 0 and < 45 * 60) && good.Average(r => r.News.Count(x => x.Second < 1800)) >= 4, string.Join(", ", good.Select(r => $"{At(r.FirstUp)} min, {r.News.Count(x => x.Second < 1800)} Ereignisse")));
        var clumsy = new[] { 3, 7 }.Select(seed => Play(Map(seed), Layer.Country, false, PerMinute, seed, 8)).ToList();
        check("Ungeschickter Spieler: das Land ist nie eine Sackgasse", clumsy.All(r => r.Passed && r.Poor < 15 * 60), string.Join(", ", clumsy.Select(r => $"{r.Seconds / 60} min, höchstens {r.Poor / 60.0:0.0} min ohne Geld")));
    }

    static string At(int seconds) => seconds < 0 ? "nie" : $"{seconds / 60}";
    static IEnumerable<int> Seeds(string text) => text.Split(',').SelectMany(t => t.Split('-') is [var a, var z] ? Enumerable.Range(int.Parse(a), int.Parse(z) - int.Parse(a) + 1) : [int.Parse(t)]);

    public static void Run(string[] args)
    {
        bool good = args.ElementAtOrDefault(1) != "neu", log = args.Contains("log");
        double hours = Environment.GetEnvironmentVariable("BIS") is { } until ? int.Parse(until) / 60.0 : 9; // Minuten, für den Anfang allein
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
                var r = Play(w, l.Layer, good, from[1], seed, hours, log: log ? t => Console.WriteLine(t) : null);
                Console.WriteLine(Line(r, $"{seed,2} {biome.Id,-6} {difficulty,-6} {l.Id,-9}") + $" [{watch.ElapsedMilliseconds / 1000} s]");
                if (Environment.GetEnvironmentVariable("STAND") is { } folder) File.WriteAllText(Path.Combine(folder, $"{(good ? "gut" : "neu")}-{seed}-{l.Id}.json"), SaveGame.Write(w)); // zum Ansehen im Spiel
                if (hours < 9) { Console.WriteLine("     alle 5 min Tausend $ und $/min: " + string.Join("  ", r.Course.Select(c => $"{c.Money / 1000}/{c.Income / 1000.0:0.0}")) + "\n     " + string.Join(", ", r.News.Select(x => $"{x.Second / 60} {x.What}")) + $"\n     {w.Realm[l.Layer]!.Places[1].Type.Name}, bis zum ersten Aufstieg: " + string.Join(", ", Enum.GetValues<PlaceLimit>().Where(x => r.Held[(int)x] >= 30).Select(x => $"{x} {r.Held[(int)x] / 60.0:0}"))); break; }
                if (!r.Passed) { var b = w.Realm[l.Layer]!; Console.WriteLine($"   hängt: {b.Exam}, {string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Name} {p.Level} {p.Limit} {(p.Held ? "gehalten" : "")}"))}; Markt {w.Realm.Rivals.AlliedPercent(b)} %"); break; }
            }
        }
    }

    static string Line(Record r, string head)
    {
        var all = r.Gap(r.News.Select(x => x.Second)); var study = r.Gap(r.Learned.Select(x => x.Second)); double sum = Math.Max(1, r.Mix.Sum());
        return $"{head} {(r.Passed ? "fertig" : "OFFEN ")} {r.Seconds / 60,3} min | Werk {At(r.FirstPlant),3} hell {At(r.FirstLit),3} zweiter {At(r.SecondLit),3} Aufstieg {At(r.FirstUp),3} | +25% {At(r.More),3} +100% {At(r.Double),3} | Pause {r.Idle / 60.0,4:0.0} ab {r.IdleFrom / 60,3}, pleite {r.Poor / 60.0,4:0.0} ab {r.PoorFrom / 60,3} | Lücke {all.Length / 60,3} ab {all.From / 60,3}, Forschung {study.Length / 60,3} ab {study.From / 60,3} ({r.Learned.Count}) | bis 30: {r.News.Count(x => x.Second < 1800),2} bis 60: {r.News.Count(x => x.Second is >= 1800 and < 3600),2} | dunkel {r.Dark / 60,3} | Prüfung {r.Tries} | Geld {r.MoneyStart / 1000.0:N0} T auf {r.MoneyEnd / 1000.0:N0} T, {r.IncomeStart / 1000.0:N0} auf {r.Income / 1000.0:N0} T/min"
            + (Environment.GetEnvironmentVariable("MEHR") == null ? "" : "\n     " + string.Join(", ", r.Learned.Select(x => $"{x.Second / 60} {x.What}")) + "\n     Mix " + string.Join(", ", Stations.All.Where(s => r.Mix[(int)s.Kind] / sum > 0.005).OrderByDescending(s => r.Mix[(int)s.Kind]).Select(s => $"{s.Name} {r.Mix[(int)s.Kind] * 100 / sum:0}")) + "\n     " + r.Mw);
    }

    /// <summary>
    /// Was jede Stromart auf einer echten Karte kostet: mittlerer der zwölf besten freien Plätze, mit Leitung, je MW im Schnitt und je MW am Abend,
    /// dazu, wie viel davon auf eine Karte passt. Aufruf: "einstiegwerke [SEEDS]".
    /// </summary>
    public static void Compare(string[] args)
    {
        var seeds = Seeds(args.ElementAtOrDefault(1) ?? "1-12").ToList();
        foreach (var l in Layers.All)
        {
            Console.WriteLine($"{l.Name}: Kosten je MW im Schnitt / am Abend in $, laufend $/MWh, je Feld MW, Plätze, größter Anteil am Bedarf ({seeds.Count} Karten, Stufe 1 und höchste)");
            foreach (var s in Stations.All.Where(s => s.MakesPower && s.On.Contains(l.Layer) && s.Kind != StationKind.Home))
            {
                var mean = new List<double>(); var firm = new List<double>(); var top = new List<double>(); var spots = new List<double>(); var share = new List<double>(); var way = new List<double>();
                foreach (int seed in seeds)
                {
                    var b = Board.New(seed, l.Layer, Climates.Of(Biomes.All[seed % 3].Id), 8_000 * l.Scale);
                    double all = b.Places.Where(p => !p.IsHome).Sum(p => (double)p.Site.GoalMw);
                    long line = b.CostOf(StationKind.Hub) * 0 + (long)LineRules.CostPerCell * 4 * l.Scale; // meist vier Felder bis zum Netz
                    double per = 0, evening = 0, count = 0, sum = 0;
                    if (s.Kind == StationKind.Copy)
                    {
                        var p = b.Places[1]; per = evening = b.CopyCost(p) / ((double)p.Site.GoalMw * Board.CopyPercent / 100); count = 7; sum = all * 0.6;
                        mean.Add(per); firm.Add(evening); top.Add(per); spots.Add(count); share.Add(sum * 100 / all); continue;
                    }
                    var free = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(s.Kind, c) == BuildLimit.None).OrderByDescending(c => b.MeanPercent(s.Kind, c)).ToList();
                    if (free.Count == 0) { spots.Add(0); share.Add(0); continue; }
                    // Nacheinander setzen, mit allem, was sich die Nachbarn nehmen
                    var put = new List<Station>();
                    foreach (int c in free) { if (put.Count >= 150 || b.Why(s.Kind, c) != BuildLimit.None || b.NeighbourPercent(s.Kind, c) < 85) continue; var o = new Station(s.Kind, c) { Stock = s.Kind == StationKind.Algae ? 1_000_000 : 0 }; b.Add(o); put.Add(o); }
                    b.Settle();
                    double Extra(int level) => s.Kind switch
                    {
                        StationKind.Gas => (b.CostOf(StationKind.GasWell) * b.PeakMw(s.Kind, level) / (double)b.PeakMw(StationKind.GasWell)) + 3.0 * LineRules.PipeCostPerCell * l.Scale,
                        StationKind.Oil => b.CostOf(StationKind.OilRig) * b.PeakMw(s.Kind, level) / (0.7 * b.PeakMw(StationKind.OilRig)),
                        StationKind.Receiver => b.PeakMw(s.Kind, level) / ((double)Board.SatelliteMw * l.Scale) * (b.LaunchCost + b.CostOf(StationKind.SpacePort) / Board.SatellitesPerPort),
                        _ => 0,
                    };
                    double Mean(Station o, int level) => s.Kind switch
                    {
                        StationKind.Hydro => b.Inflow(o), StationKind.Waste => Math.Min(b.PeakMw(s.Kind, level), (b.TownNear(o.Cell)?.Site.GoalMw ?? 0) * (2 + 2 * level) / 100.0),
                        StationKind.Geo => Math.Min(b.PeakMw(s.Kind, level), b.Map.FieldOn(o.Cell)!.Max / 1200.0),
                        _ => b.PeakMw(s.Kind, level) * b.MeanPercent(s.Kind, o.Cell) / 100.0,
                    };
                    double Firm(Station o, int level) => s.Kind switch
                    {
                        StationKind.Wind => b.PeakMw(s.Kind, level) * o.Site / 1000.0 * b.NeighbourPercent(s.Kind, o.Cell) / 100 * 0.15,
                        StationKind.Solar or StationKind.Tide or StationKind.Lightning => 0,
                        StationKind.Updraft => b.PeakMw(s.Kind, level) * o.Site / 1000.0 * 0.6, StationKind.Kite => b.PeakMw(s.Kind, level) * 0.1, StationKind.Aurora => b.PeakMw(s.Kind, level) * 0.09,
                        StationKind.Receiver => b.PeakMw(s.Kind, level) * 0.1, StationKind.Hydro => Math.Min(b.PeakMw(s.Kind, level), b.Inflow(o) * 3.0), _ => Mean(o, level),
                    };
                    double Cost(int level) => Enumerable.Range(1, level).Sum(i => (double)b.CostOf(s.Kind, i)) + line + Extra(level);
                    var best = put.OrderByDescending(o => Mean(o, 1)).Take(12).ToList();
                    int high = s.Levels;
                    way.Add(best.Average(o => b.Places.Min(p => b.Map.Distance(p.Cell, o.Cell))) / 100.0);
                    mean.Add(Cost(1) / Math.Max(1, best.Average(o => Mean(o, 1)))); firm.Add(Cost(1) / Math.Max(1, best.Average(o => Firm(o, 1)))); top.Add(Cost(high) / Math.Max(1, best.Average(o => Mean(o, high))));
                    double fields = s.Kind switch { StationKind.Gas => 0, _ => put.Sum(o => Mean(o, high)) };
                    if (s.Kind == StationKind.Geo) fields = b.Map.Fields.Where(f => f.Kind == Deposit.Heat).Sum(f => f.Max / 1200.0);
                    if (s.Kind == StationKind.Gas) fields = b.Map.Fields.Where(f => f.Kind == Deposit.Gas).Sum(f => f.Cells.Length) * (double)b.PeakMw(StationKind.GasWell);
                    spots.Add(put.Count); share.Add(fields * 100 / all);
                }
                string M(List<double> v) => v.Count == 0 ? "   -" : v.Average() > 5000 ? "   -" : $"{v.Average(),4:0}";
                Console.WriteLine($"  {s.Name,-16} {M(mean)} / {M(firm)}, Stufe {s.Levels}: {M(top)} | läuft {s.Run,3} | Weg {(way.Count > 0 ? way.Average() : 0),4:0.0} Felder, Verlust {(way.Count > 0 ? way.Average() * LineRules.LossOf(1) / 10_000 : 0):0.0} % | {s.Mw * StationSpec.LevelPercent[s.Levels] / 100 * l.Scale,8:N0} MW je Feld | Plätze {spots.Average(),4:0} ({spots.Min():0} bis {spots.Max():0}), schafft {share.Average(),4:0} % ({share.Min():0} bis {share.Max():0})");
            }
        }
    }
}
