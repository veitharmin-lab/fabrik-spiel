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

    /// <summary>Schreibt Karten als JSON, damit man sie außerhalb des Spiels zeichnen kann.</summary>
    public static void Export(string folder, int seed)
    {
        foreach (var l in Layers.All)
        {
            var m = BoardGenerator.Generate(seed, l.Layer, Climate.Meadow, 8000 * l.Scale);
            var rows = m.Sketch().TrimEnd('\n').Split('\n');
            File.WriteAllText(Path.Combine(folder, $"{l.Id}-{seed}.json"), System.Text.Json.JsonSerializer.Serialize(new
            {
                ebene = l.Id, breite = m.Width, hoehe = m.Height, km_je_feld = l.KmPerCell, skizze = rows,
                boden = Enumerable.Range(0, m.Height).Select(y => string.Concat(Enumerable.Range(0, m.Width).Select(x => (char)('0' + (int)m.Ground[y * m.Width + x])))).ToArray(),
                boden_bedeutung = Enum.GetNames<Ground>(),
                relief = m.Relief.Select(v => (int)v).ToArray(), fluss = m.River.Select(v => (int)v).ToArray(), fluss_nach = m.RiverTo.Select(v => (int)v).ToArray(), gehoert_zu = m.Owner.Select(v => (int)v).ToArray(),
                vorkommen = m.Fields.Select(f => new { art = f.Kind.ToString(), felder = f.Cells }).ToArray(),
                orte = m.Places.Select(p => new { x = p.X, y = p.Y, name = p.Name, art = p.Type.Id, klima = p.Climate.ToString(), ziel_mw = p.GoalMw }).ToArray(),
            }));
        }
    }

    /// <summary>Eine Welt, in der die Region schon fertig ist. Die Fabrik selbst steht still und kostet keine Rechenzeit.</summary>
    static World Ready(int seed, long money, int factoryMw = 2000)
    {
        var w = new World(16, 16, seed) { Money = money };
        w.Realm.RegionDone = true; w.Realm.FactoryMw = factoryMw;
        return w;
    }

    /// <summary>Misst nach, ob die Schätzung beim Bauen stimmt: Leistung im Schnitt über viele Tage gegen MeanPercent.</summary>
    public static void Measure(int seeds)
    {
        foreach (var l in Layers.All)
            foreach (var spec in Stations.All.Where(s => s.Merit == Merit.Weather && s.On.Contains(l.Layer) && s.Kind != StationKind.Receiver))
            {
                double real = 0, said = 0; int cells = 0; var each = new List<double>();
                for (int seed = 1; seed <= seeds; seed++)
                {
                    var b = Board.New(seed, l.Layer, Climate.Meadow, 8000 * l.Scale);
                    var free = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(spec.Kind, c) == BuildLimit.None).ToList();
                    for (int i = 0; i < 12 && free.Count > 0; i++)
                    {
                        int cell = free[(int)((long)i * free.Count / 12)];
                        var s = new Station(spec.Kind, cell); b.Add(s);
                        double sum = 0; const int samples = 1500;
                        for (int t = 0; t < samples; t++) { long tick = t * 1237L; sum += b.WeatherAt(s, tick, (int)(tick % World.DayTicks)); }
                        double mean = sum / samples / b.PeakMw(s) * 100;
                        real += mean; said += b.MeanPercent(spec.Kind, cell); cells++; each.Add(mean / Math.Max(1, b.MeanPercent(spec.Kind, cell)));
                        b.Remove(cell);
                    }
                }
                if (cells > 0) Console.WriteLine($"{l.Name,-10} {spec.Name,-16} wirklich {real / cells,5:0.0} %, geschätzt {said / cells,5:0.0} %, Verhältnis {each.Min():0.00} bis {each.Max():0.00}, {spec.Mw * real / cells / 100 / (spec.Cost / 1000.0):0.0} MW im Schnitt je 1.000 $");
            }
    }

    /// <summary>Nur den Planeten, mit fertigem Kontinent aus der Schublade. Geht viel schneller als alles von vorn.</summary>
    static World AtPlanet(int seed)
    {
        var w = Ready(seed, 150_000_000);
        foreach (var l in new[] { Layer.Country, Layer.Continent })
        {
            w.Realm.Open(l);
            var b = w.Realm[l]!;
            foreach (var p in b.Places) p.Size = Place.Full;
            b.Exam = ExamState.Passed;
        }
        return w;
    }

    static void Second(World w) { for (int i = 0; i < World.TicksPerSecond; i++) w.Step(); }

    /// <summary>Spielt alle drei Ebenen durch und schreibt auf, wie lange es dauert und was gebaut wird.</summary>
    public static void Play(int seed, bool log, int layers = 3)
    {
        var w = layers == 9 ? AtPlanet(seed) : Ready(seed, 1_000_000);
        foreach (var l in layers == 9 ? Layers.All.Skip(2) : Layers.All.Take(layers))
        {
            var clock = Stopwatch.StartNew();
            if (!w.Realm.Open(l.Layer)) { Console.WriteLine($"{l.Name} geht nicht auf"); return; }
            var b = w.Realm[l.Layer]!;
            var bot = new RealmBot(w, l.Layer);
            long start = w.Tick;
            if (log) bot.Log = text => Console.WriteLine($"  {(w.Tick - start) / 1200.0,6:0.0} min  {text}");
            var exam = b.Exam; int seconds = 0; var sim = new Stopwatch();
            var built = new int[b.Places.Count];
            for (; seconds < 5 * 3600 && b.Exam != ExamState.Passed; seconds++)
            {
                sim.Start(); Second(w); sim.Stop();
                w.Money += (layers == 9 ? 5_000_000 : 40_000) / 60; // was darunter liegt, verdient weiter
                if (seconds % 5 == 0) for (int i = 0; i < 4 && bot.Act(); i++) { }
                if (log && b.Exam != exam)
                {
                    if (b.Exam == ExamState.Failed) Console.WriteLine($"  {seconds / 60} min: durchgefallen nach {(b.Now - b.ExamStart) / 1200} min, {b.SuppliedMw:N0} von {b.DemandMw:N0}; kann {string.Join(", ", b.Stations.GroupBy(s => s.Kind).Where(g => g.Key != StationKind.Hub).Select(g => $"{g.Key.Spec().Name} {g.Sum(s => s.Load):N0}/{g.Sum(s => s.Can):N0}/{g.Sum(b.PeakMw):N0}"))}; dunkel {string.Join(", ", b.Places.Where(p => !p.FullyLit).Select(p => $"{p.Name} {p.SuppliedMw * 100L / p.DemandMw} %"))}; volle Leitungen {b.Lines.Count(l => l.Kind == LineKind.Power && Math.Abs(l.Flow) >= l.Limit * 97L / 100)}");
                    exam = b.Exam;
                }
                for (int i = 0; i < built.Length; i++) if (built[i] == 0 && b.Places[i].Built) built[i] = seconds;
                if (log && seconds % 600 == 0) Console.WriteLine($"  {seconds / 60} min: {b.SuppliedMw:N0} von {b.DemandMw:N0} MW, {b.IncomePerMinute:N0} $/min, Verlust {b.LostMw:N0}, Geld {w.Money:N0}; " + string.Join(" ", b.Places.Skip(1).Select(p => $"{p.Level}{(p.Limit == PlaceLimit.None ? "" : p.Limit)}")));
            }
            Console.WriteLine($"{l.Name}, Seed {seed}: {(b.Exam == ExamState.Passed ? "geschafft" : "NICHT geschafft, " + b.Exam + ", " + bot.Trouble)} nach {seconds / 60} min, dunkel {b.ShortSeconds / 60} min, auf Geld gewartet {bot.WaitedForMoney * 5 / 60} min, Prüfungen {bot.Tries}, {b.IncomePerMinute:N0} $/min, rechnet {sim.ElapsedMilliseconds * 1000.0 / Math.Max(seconds, 1):0} µs je Sekunde, mit Spieler {clock.ElapsedMilliseconds / 1000} s");
            Console.WriteLine("  Orte fertig nach min: " + string.Join(" ", built.Skip(1).Select(x => x / 60)) + "; gebaut: " + string.Join(", ", bot.Built.OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key.Spec().Name}")));
            Console.WriteLine("  Leistung jetzt: " + string.Join(", ", Stations.All.Where(s => b.MwOf[(int)s.Kind] > 0).Select(s => $"{s.Name} {b.MwOf[(int)s.Kind]:N0}")));
            Console.WriteLine("  " + bot.Summary());
            if (b.Exam != ExamState.Passed) return;
        }
    }
}
