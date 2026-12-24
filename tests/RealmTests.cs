using System.Diagnostics;
using Fabrik.Sim;

/// <summary>Prüft Land, Kontinent und Planet. Aufruf: "ebenen" [Karten], "ebenenbild" [Seed] zeigt Karten als Text, "ebenenspiel" [Seed] spielt alles durch.</summary>
static class RealmTests
{
    public static void Sketch(int seed)
    {
        foreach (var home in new[] { Climate.Meadow, Climate.Desert, Climate.Mountains })
        {
            foreach (var l in Layers.All)
            {
                var t = Stopwatch.StartNew();
                var m = BoardGenerator.Generate(seed, l.Layer, home, 8000 * l.Scale);
                Console.WriteLine($"{l.Name}, {home}, Seed {seed}, {t.ElapsedMilliseconds} ms, Mitte {m.Lon:0.0} {m.Lat:0.0}");
                Console.Write(m.Sketch());
                foreach (var p in m.Places) Console.WriteLine($"  {m.Places.IndexOf(p)} {p.Name}, {p.Type.Name}, {p.Climate}, {p.StartMw} bis {p.GoalMw} MW, {p.Price} $/MWh {p.Law}");
                Console.WriteLine("  Dämme ab 30 %: " + m.Dam.Count(d => d >= 30) + ", Vorkommen: " + string.Join(" ", m.Fields.Select(f => $"{f.Kind}{f.Cells.Length}")));
            }
        }
    }

    /// <summary>Eine Welt, in der die Region schon fertig ist. Die Fabrik selbst steht still und kostet keine Rechenzeit.</summary>
    static World Ready(int seed, long money, int factoryMw = 2000)
    {
        var w = new World(16, 16, seed) { Money = money };
        w.Realm.RegionDone = true; w.Realm.FactoryMw = factoryMw;
        return w;
    }

    static void Second(World w) { for (int i = 0; i < World.TicksPerSecond; i++) w.Step(); }

    /// <summary>Spielt alle drei Ebenen durch und schreibt auf, wie lange es dauert und was gebaut wird.</summary>
    public static void Play(int seed, bool log)
    {
        var w = Ready(seed, 1_500_000);
        foreach (var l in Layers.All)
        {
            var clock = Stopwatch.StartNew();
            if (!w.Realm.Open(l.Layer)) { Console.WriteLine($"{l.Name} geht nicht auf"); return; }
            var b = w.Realm[l.Layer]!;
            var bot = new RealmBot(w, l.Layer);
            long start = w.Tick;
            if (log) bot.Log = text => Console.WriteLine($"  {(w.Tick - start) / 1200.0,6:0.0} min  {text}");
            int seconds = 0;
            var built = new int[b.Places.Count];
            for (; seconds < 12 * 3600 && b.Exam != ExamState.Passed; seconds++)
            {
                Second(w);
                if (seconds % 5 == 0) for (int i = 0; i < 4 && bot.Act(); i++) { }
                for (int i = 0; i < built.Length; i++) if (built[i] == 0 && b.Places[i].Built) built[i] = seconds;
                if (log && seconds % 600 == 0) Console.WriteLine($"  {seconds / 60} min: {b.SuppliedMw:N0} von {b.DemandMw:N0} MW, {b.IncomePerMinute:N0} $/min, Verlust {b.LostMw:N0}, Geld {w.Money:N0}; " + string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Level}{(p.Limit == PlaceLimit.None ? "" : p.Limit)}")));
            }
            Console.WriteLine($"{l.Name}, Seed {seed}: {(b.Exam == ExamState.Passed ? "geschafft" : "NICHT geschafft, " + b.Exam + ", " + bot.Trouble)} nach {seconds / 60} min, dunkel {b.ShortSeconds / 60} min, auf Geld gewartet {bot.WaitedForMoney * 5 / 60} min, Prüfungen {bot.Tries}, {b.IncomePerMinute:N0} $/min, rechnet {clock.ElapsedMilliseconds * 1000.0 / Math.Max(seconds, 1):0} µs je Sekunde");
            Console.WriteLine("  Orte fertig nach min: " + string.Join(" ", built.Skip(1).Select(x => x / 60)) + "; gebaut: " + string.Join(", ", bot.Built.OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key.Spec().Name}")));
            Console.WriteLine("  Leistung jetzt: " + string.Join(", ", Stations.All.Where(s => b.MwOf[(int)s.Kind] > 0).Select(s => $"{s.Name} {b.MwOf[(int)s.Kind]:N0}")));
            if (b.Exam != ExamState.Passed) return;
        }
    }
}
