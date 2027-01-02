using Fabrik.Sim;

/// <summary>
/// Teil "ebenen", Abschnitt Preview: Stimmt die Vorschau? In vielen Ständen wird der nächste Tag vorhergesagt und dann wirklich gerechnet.
/// VORSCHAU=ordner nimmt die Stände aus diesem Ordner statt der eingebauten, LAUT=1 zeigt jeden Fehlgriff.
/// </summary>
static partial class RealmLogicTests
{
    const int Points = 120, Seconds = World.DayTicks / World.TicksPerSecond / Points;

    sealed class Tally
    {
        public int Days, Right, Missed, Alarm, Slots, SlotsRight; public double Off;
        public void Add(bool[] said, bool[] was, double off)
        {
            lock (this)
            {
                bool a = said.Contains(true), b = was.Contains(true); Days++; Off += off;
                if (a == b) Right++; else if (b) Missed++; else Alarm++;
                Slots += was.Length; SlotsRight += said.Zip(was).Count(x => x.First == x.Second);
            }
        }
        public int Percent => Days == 0 ? 100 : Right * 100 / Days;
        public int SlotPercent => Slots == 0 ? 100 : (int)(SlotsRight * 100L / Slots);
        public override string ToString() => $"{Days} Tage: {Percent} % richtig, {Missed} mal Mangel übersehen, {Alarm} mal falscher Alarm, Zeitpunkte {SlotPercent} %, im Schnitt {Off / Math.Max(1, Days):0.0} % des Bedarfs daneben";
    }

    /// <summary>Ein gespieltes Spiel über alle drei Ebenen, alle vierzig Minuten ein Stand.</summary>
    static List<(string, string)> Played(int seed)
    {
        var all = new List<(string, string)>(); var w = RivalTests.Ready(seed, 1_000_000);
        foreach (var l in Layers.All)
        {
            if (!w.Realm.Open(l.Layer)) break;
            var b = w.Realm[l.Layer]!; var bot = new RealmBot(w, l.Layer) { JoinsNets = true }; var trader = new RivalTests.Trader(w, "preis");
            for (int s = 1; s < 5 * 3600 && b.Exam != ExamState.Passed; s++)
            {
                Go(w, 1); w.Money += 40_000 / 60;
                if (s % 5 == 0) for (int i = 0; i < 4 && bot.Act(); i++) { }
                if (s % 30 == 7) trader.Act();
                if (s % 2400 == 0) all.Add(($"{l.Id}-{seed}-{s / 60}", SaveGame.Write(w)));
            }
        }
        return all;
    }

    /// <summary>Stände zum Vergleichen: gespielte und ganz wilde, dazu Abwandlungen mit weniger Leitungen, Werken und anderen Speicherständen.</summary>
    static IEnumerable<(string Name, Func<World> Make)> Days(int variants)
    {
        var saves = new List<(string, string)>();
        if (Environment.GetEnvironmentVariable("VORSCHAU") is { Length: > 0 } folders)
            foreach (string folder in folders.Split(':')) foreach (string file in Directory.GetFiles(folder, "*.json").Order()) saves.Add((Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)));
        else { saves.Add(("eingebaut", StandTests.Text("ebenen"))); saves.AddRange(Played(6)); }
        foreach (var (name, json) in saves)
            for (int v = 0; v < variants; v++)
            {
                int n = v;
                yield return ($"{name}/{v}", () =>
                {
                    var w = SaveGame.Read(json);
                    var r = new Random(name.Length * 7919 + name.Sum(c => c) + n);
                    Go(w, 1 + r.Next(n == 0 ? 1 : 600));
                    if (n > 0) foreach (var b in w.Realm.Boards)
                    {
                        // Ein paar Werke und Leitungen weniger, dann wird es an manchen Stellen eng
                        for (int i = r.Next(1 + b.Stations.Count / 12); i > 0; i--) b.Remove(b.Stations[r.Next(b.Stations.Count)].Cell);
                        for (int i = r.Next(1 + b.Lines.Count / 20); i > 0 && b.Lines.Count > 0; i--) { var l = b.Lines[r.Next(b.Lines.Count)]; b.RemoveLine(l.Kind, l.A, l.B); }
                        foreach (var l in b.Lines) if (r.Next(8) == 0) l.Level = 1;
                        foreach (var s in b.Stations) if (s.Spec.IsStore && r.Next(4) == 0) s.Stock = b.StoreRoom(s) * r.Next(101) / 100;
                    }
                    Go(w, 25);
                    return w;
                });
            }
        for (int seed = 1; seed <= 4 * variants; seed++) { int s = seed; yield return ($"wild {s}", () => { var r = new Random(s); var w = Wild(s, r, 60 + 20 * (s % 5), (Layer)(s % 3)); Go(w, 200 + r.Next(300)); return w; }); }
    }

    static void Preview(Checker Check)
    {
        bool loud = Environment.GetEnvironmentVariable("LAUT") == "1"; int variants = int.TryParse(Environment.GetEnvironmentVariable("ARTEN"), out int n) ? n : 2;
        Tally[] plain = [new(), new(), new()], exams = [new(), new(), new()];
        string? only = Environment.GetEnvironmentVariable("NUR"); var spies = new System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), string>();
        Parallel.ForEach(Days(variants).Where(d => only == null || only.Split(',').Contains(d.Name)), new ParallelOptions { MaxDegreeOfParallelism = 2 }, day =>
        {
            for (int exam = 0; exam <= 1; exam++)
            {
                var w = day.Make(); var boards = w.Realm.Boards.Where(b => b.Places.Any(p => p.Connected && !p.Own)).ToList();
                if (exam == 1) // nur die oberste Ebene
                {
                    boards = boards.Where(b => b == w.Realm.Top).ToList();
                    foreach (var b in boards) foreach (var p in b.Places) if (!p.Connected) p.Own = true; // was nirgends hängt, wäre immer dunkel
                    foreach (var b in boards) { b.Exam = ExamState.Ready; }
                }
                var said = boards.Select(b => b.Outlook(Points, exam == 1)).ToList();
                if (exam == 1) foreach (var b in boards) { b.Exam = ExamState.Coming; b.ExamStart = b.Now + World.TicksPerSecond; }
                var need = boards.Select(_ => new long[Points]).ToList(); var gap = boards.Select(_ => new long[Points]).ToList(); var darkest = boards.Select(_ => new long[Points]).ToList();
                var apart = boards.Select(b => b.Places.Where(p => !p.Own && !p.Connected).ToList()).ToList();
                var alone = boards.Select((b, i) => Enumerable.Range(0, Points).Select(k => apart[i].Sum(p => (long)b.DemandAt(p, (b.DayTick + k * Seconds * World.TicksPerSecond) % World.DayTicks))).ToArray()).ToList();
                for (int s = 0; s < Points * Seconds; s++)
                {
                    Go(w, 1);
                    for (int i = 0; i < boards.Count; i++)
                    {
                        long want = 0, miss = 0;
                        foreach (var p in boards[i].Places) if (!p.Own && !apart[i].Contains(p)) { want += p.DemandMw; miss += p.DemandMw - (p.SuppliedMw - p.BoughtMw); }
                        need[i][s / Seconds] += want; gap[i][s / Seconds] += miss; darkest[i][s / Seconds] = Math.Max(darkest[i][s / Seconds], want == 0 ? 0 : miss * 1000 / want);
                        if (loud && s % Seconds == 5 && miss * 100 > want) { var b = boards[i]; spies.TryAdd((day.Name, exam, i), $"      bei {s} s fehlen {miss * 100.0 / want:0.0} %: " + string.Join(", ", b.Stations.Where(x => b.PeakMw(x) > 0).GroupBy(x => x.Kind).Select(g => $"{g.Key} {g.Sum(x => x.Load):N0}/{g.Sum(x => x.Can):N0}/{g.Sum(b.PeakMw):N0}{(g.Any(x => x.Rest > 0) ? " ruht" : "")}")) + $"; Bedarf {want:N0} vorher {said[i][s / Seconds].Demand:N0}, Heimat {b.Places[0].TakenMw:N0}/{b.Places[0].OfferMw:N0}, nach oben {b.ExportMw:N0}/{b.ExportWish:N0}, volle Leitungen {b.Lines.Count(l => l.Kind == LineKind.Power && Math.Abs(l.Flow) >= l.Limit * 99L / 100)}, dunkel {string.Join(" ", b.Places.Where(p => !p.Own && p.SuppliedMw - p.BoughtMw < p.DemandMw * 99L / 100).Select(p => $"{p.Name} {p.SuppliedMw}/{p.DemandMw} (Verlust {p.LostMw}, Leitungen {string.Join(" ", b.Lines.Where(l => l.A == p.Cell || l.B == p.Cell).Select(l => $"{Math.Abs(l.Flow)}/{l.Limit}"))}, gewachsen {p.Size / 10_000}, Limit {p.Limit}, Konkurrenz {p.RivalPermille})"))}; Vorschau {said[i][s / Seconds]}, jetzt {b.Outlook(120, exam == 1)[0]}"); }
                    }
                }
                for (int i = 0; i < boards.Count; i++)
                {
                    int layer = (int)boards[i].Spec.Layer;
                    var was = Enumerable.Range(0, Points).Select(k => gap[i][k] * 100 > need[i][k]).ToArray();
                    var a = said[i]; var miss = a.Select((x, j) => Math.Max(0, x.Missing - alone[i][j])).ToArray();
                    var says = a.Select((x, j) => miss[j] * 100L > x.Demand - alone[i][j]).ToArray();
                    if (exam == 1)
                    {
                        // In der Prüfung zählt, ob man sie besteht: Vierzig Sekunden dunkel sind erlaubt
                        bool failed = boards[i].ExamDark > Board.ExamSlack, doubt = says.Count(x => x) * Seconds > (layer == (int)Layer.Continent ? 0 : Board.ExamSlack);
                        exams[layer].Add([doubt], [failed], 0);
                        if (loud && doubt != failed) Console.WriteLine($"  Prüfung {boards[i].Spec.Name} {day.Name}: sagt {(doubt ? "dunkel" : "hält")}, war {(failed ? "dunkel" : "hell")}, {says.Count(x => x)} Punkte, {boards[i].ExamDark} s\n{spies.GetValueOrDefault((day.Name, 1, i))}");
                        continue;
                    }
                    plain[layer].Add(says, was, Enumerable.Range(0, Points).Average(j => Math.Abs(miss[j] - gap[i][j] / (double)Seconds)) * 100 / Math.Max(1, need[i].Average() / Seconds));
                    if (loud && says.Contains(true) != was.Contains(true)) Console.WriteLine($"  {boards[i].Spec.Name} {day.Name}: sagt {says.Count(x => x)}, war {was.Count(x => x)} Punkte, höchstens {a.Select((x, j) => miss[j] * 100.0 / Math.Max(1, x.Demand - alone[i][j])).Max():0.0} statt {Enumerable.Range(0, Points).Max(j => gap[i][j] * 100.0 / Math.Max(1, need[i][j])):0.0} %\n{spies.GetValueOrDefault((day.Name, 0, i))}");
                }
            }
        });
        foreach (var l in Layers.All) Check($"Vorschau {l.Name}: sie sagt, was dann kommt", plain[(int)l.Layer].Percent >= 80, plain[(int)l.Layer].ToString());
        foreach (var l in Layers.All) Check($"Vorschau {l.Name}: sie sagt, ob die Prüfung hält", exams[(int)l.Layer].Percent >= 70, exams[(int)l.Layer].ToString());
    }
}
