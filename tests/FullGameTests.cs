using System.Diagnostics;
using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>
/// Das ganze Spiel an einem Stück: von den ersten 120 $ und der ersten von Hand gehackten Kohle über alle Städte, die Fernleitung, Land und Kontinent bis der Planet versorgt ist.
/// Aufruf: "durchspiel [SEED] [SCHWIERIGKEIT] [KLIMA] [ORDNER] [log]". In den Ordner kommt nach jedem Abschnitt ein Spielstand, dazu einer, wenn die Hälfte der Orte einer Ebene angeschlossen ist. Daraus sind die Testlabor-Vorlagen land, kontinent, planet und finale. Liegt dort schon einer, geht es von ihm aus weiter.
/// </summary>
static class FullGameTests
{
    const double RegionHours = 40, LayerHours = 12;

    /// <summary>Die ersten Stellen, an denen sich zwei Spielstände unterscheiden.</summary>
    internal static string Difference(World a, World b)
    {
        var all = new List<string>();
        void Walk(JsonNode? x, JsonNode? y, string path)
        {
            if (all.Count >= 6 || (x?.ToJsonString() ?? "") == (y?.ToJsonString() ?? "")) return;
            if (x is JsonObject p && y is JsonObject q) foreach (string key in p.Select(e => e.Key).Union(q.Select(e => e.Key)).ToList()) Walk(p[key], q[key], $"{path}.{key}");
            else if (x is JsonArray c && y is JsonArray d && c.Count == d.Count) for (int i = 0; i < c.Count; i++) Walk(c[i], d[i], $"{path}[{i}]");
            else { string s = x?.ToJsonString() ?? "nichts", t = y?.ToJsonString() ?? "nichts"; all.Add($"{path} weiter {s[..Math.Min(60, s.Length)]}, geladen {t[..Math.Min(60, t.Length)]}"); }
        }
        Walk(JsonNode.Parse(SaveGame.Write(a)), JsonNode.Parse(SaveGame.Write(b)), "");
        return all.Count == 0 ? "gleicher Spielstand, nur die Figur steht anders" : string.Join("; ", all);
    }

    /// <summary>Einen Tag lang immer wieder speichern und laden: Geht es jedes Mal genauso weiter wie ohne?</summary>
    static void Reload(World w, string name, Action<string, bool, string> check, int times = 60)
    {
        int bad = 0; string first = "";
        for (int n = 0; n < times; n++)
        {
            for (int i = 0; i < 397; i++) w.Step(); // nie zweimal im selben Takt
            var again = SaveGame.Read(SaveGame.Write(w));
            for (int i = 0; i < 20; i++) { w.Step(); again.Step(); }
            if (w.Checksum() == again.Checksum()) continue;
            if (bad++ == 0) first = $"zuerst bei Schritt {w.Tick - 20}: {Difference(w, again)}";
        }
        check($"{name}: Laden ändert zu keiner Tageszeit etwas", bad == 0, bad == 0 ? $"{times} Mal geprüft" : $"{bad} von {times} Mal anders, {first}");
    }

    public static void Run(string[] args, Action<string, bool, string> check)
    {
        if (args.Length > 1 && args[1] == "suche")
        {   // Welche Regionen sind klein genug für einen Test?
            foreach (var d in Enum.GetValues<Difficulty>()) foreach (var (s, plans) in Enumerable.Range(1, 400).Select(s => (s, CityPlans.Roll(s, MapSettings.Region(s, d).Cities))).Where(x => x.Item2.Count == 8).OrderBy(x => x.Item2.Sum(c => (long)c.GoalKw * Math.Max(100, c.Type.EveningPercent))).Take(8))
                Console.WriteLine($"{d} {s}: {plans.Sum(c => c.GoalKw) / 1000} MW, " + string.Join(" ", plans.Select(c => $"{c.Type.Id[..4]} {c.GoalKw / 1000}")));
            return;
        }
        if (args.Length > 2 && args[1] == "laden") { Reload(SaveGame.Read(File.ReadAllText(args[2])), Path.GetFileNameWithoutExtension(args[2]), check); return; }
        if (args.Length > 2 && args[1] == "tempo")
        {   // Wie lange rechnet ein Schritt in diesem Stand? Zwanzig davon kommen je Sekunde, ein Bild dauert 16 ms
            var p = SaveGame.Read(File.ReadAllText(args[2])); var times = new List<double>();
            for (int i = 0; i < 12_000; i++) { long t = Stopwatch.GetTimestamp(); p.Step(); times.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
            times.RemoveRange(0, 1000); times.Sort();
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(args[2])}: {p.Plants.Count} Kraftwerke, {p.Cables.Count} Kabel; im Schnitt {times.Average():0.00} ms, die Hälfte unter {times[times.Count / 2]:0.00}, 95 % unter {times[times.Count * 95 / 100]:0.00}, 99 % unter {times[times.Count * 99 / 100]:0.0}, höchstens {times[^1]:0.0}; über 16 ms: {times.Count(t => t > 16)} von {times.Count}");
            return;
        }
        int seed = args.Length > 1 ? int.Parse(args[1]) : 1;
        var difficulty = args.Length > 2 ? Enum.Parse<Difficulty>(args[2], true) : Difficulty.Easy;
        var biome = args.Length > 3 ? Biomes.All.First(b => b.Id == args[3]) : Biomes.Meadow;
        string? folder = args.Length > 4 && args[4] != "log" ? args[4] : null; bool log = args.Contains("log");
        string name = $"{biome.Id}-{seed}-{difficulty}"; var watch = Stopwatch.StartNew();
        string FileOf(string stage) => Path.Combine(folder!, $"durchspiel-{name}-{stage}.json");
        void Say(World w, string text) { if (log) Console.WriteLine($"  {w.Tick / 72000,3}:{w.Tick / 1200 % 60:00} [{watch.ElapsedMilliseconds / 1000} s] {text}"); }

        // Nach jedem Abschnitt geht es aus dem Spielstand weiter, wie bei jemandem, der aufhört und am nächsten Tag weiterspielt
        World Pause(World w, string stage)
        {
            string text = SaveGame.Write(w); if (folder != null) File.WriteAllText(FileOf(stage), text);
            var again = SaveGame.Read(text);
            bool same = w.Checksum() == again.Checksum(); string odd = "";
            for (int i = 0; i < 1200 && same; i++) { w.Step(); again.Step(); if (i % 20 == 19 && w.Checksum() != again.Checksum()) { same = false; odd = $"nach {i + 1} Schritten: {Difference(w, again)}"; } }
            check($"{name}: Spielstand nach „{stage}“ geht gleich weiter", same, odd);
            check($"{name}: Bücher nach „{stage}“ stimmen", ThoroughTests.Broken(again, false) is null, ThoroughTests.Broken(again, false) ?? "");
            return again;
        }

        World? w = null; int from = 0; string[] stages = ["staedte", "region", .. Layers.All.Select(l => l.Id)];
        if (folder != null) for (int i = stages.Length - 1; i >= 0 && w == null; i--) if (File.Exists(FileOf(stages[i]))) { w = SaveGame.Read(File.ReadAllText(FileOf(stages[i]))); from = i + 1; Say(w, $"weiter nach „{stages[i]}“"); }

        if (from < 2)
        {
            var map = MapGenerator.Generate(seed, biome, MapSettings.Region(seed, difficulty));
            w ??= World.NewRegion(seed, biome, difficulty, args.Contains("wasser"));
            var player = new RegionPlayer(w, map) { Grinds = args.Contains("staub"), Third = args.Contains("stufe3") }; if (log) player.Log = t => Say(w, t);
            string? broken = null; long seconds = 0, start = w.Tick; double slow = 0;
            player.EachSecond = () =>
            {
                if (folder != null && player.Slowest.TotalMilliseconds > Math.Max(60, slow * 1.2)) { slow = player.Slowest.TotalMilliseconds; File.WriteAllText(FileOf("langsam"), SaveGame.Write(w)); Say(w, $"ein Schritt brauchte {slow:0} ms"); }
                if (++seconds % 600 == 0) { broken ??= ThoroughTests.Broken(w, false); if (folder != null && seconds % 3600 == 0) File.WriteAllText(FileOf($"stunde{w.Tick / 72000}"), SaveGame.Write(w)); Say(w, player.Summary() + "; " + string.Join(" ", w.Cities.Select(c => $"{c.Name[..4]} {c.Steps * 100 / c.MaxSteps}%{(c.Built ? "" : " " + c.Limit)}"))); }
                if (w.Tick - start > RegionHours * 72000) throw new RegionPlayer.Stuck($"nach {RegionHours} Stunden nicht fertig");
            };
            try
            {
                if (from == 0)
                {
                    player.BuildCities();
                    check($"{name}: Vom ersten Kohleabbau bis zur letzten fertigen Stadt", w.CitiesBuilt, player.Summary());
                    foreach (string what in new[] { "Kohle von Hand gehackt", "von Hand geschaufelt", "Kraftwerk 1 am Netz", "Kraftwerk 2 am Netz", "Upgrade gekauft", "Gehilfe gekauft", "Labor gebaut", "etwas erforscht", "Vertrag unterschrieben", "Kohleband zur Industriestadt" })
                        check($"{name}: {what}", player.Firsts.ContainsKey(what), player.Firsts.TryGetValue(what, out long at) ? $"nach {at / 1200} min" : "nie");
                    w = Pause(w, "staedte");
                    var next = new RegionPlayer(w, map) { Grinds = player.Grinds, Third = player.Third, Log = player.Log, EachSecond = player.EachSecond }; player = next; start = w.Tick;
                }
                player.Leave();
            }
            catch (RegionPlayer.Stuck e) { Say(w, player.Summary()); check($"{name}: Die Region lässt sich durchspielen", false, $"{e.Message}; {player.Summary()}"); return; }
            check($"{name}: Bücher in der Region stimmen die ganze Zeit", broken == null, broken ?? $"{seconds / 600} Mal geprüft");
            check($"{name}: Die Region ist abgeschlossen und das Land darf aufgehen", w.FinaleDone && w.Realm.RegionDone && w.Realm.CanOpen(Layer.Country), $"nach {w.Tick / 72000.0:0.0} h");
            w = Pause(w, "region"); from = 2;
        }

        foreach (var l in Layers.All.Skip(from - 2))
        {
            check($"{name}: {l.Name} geht auf", w!.Do(CommandType.RealmOpen, (int)l.Layer) > 0, "");
            if (w.Realm[l.Layer] is not { } b) return;
            var bot = new RealmBot(w, l.Layer) { JoinsNets = true }; var trader = new RivalTests.Trader(w, "preis"); if (log) bot.Log = t => { if (t.StartsWith("Prüfung") || t.StartsWith("erforscht")) Say(w, t); };
            int seconds = 0; string? broken = null; bool half = false;
            for (; seconds < LayerHours * 3600 && b.Exam != ExamState.Passed; seconds++)
            {
                for (int i = 0; i < World.TicksPerSecond; i++) w.Step();
                if (seconds % 5 == 0 && (!b.AllBuilt || b.MarketReady || b.Exam is ExamState.Coming or ExamState.Running || b.Places.Any(p => p.Connected && !p.Own && !Rivals.CanServe(p)))) for (int i = 0; i < 4 && bot.Act(); i++) { }
                if (seconds % 30 == 7) trader.Act();
                if (!half && folder != null && b.Places.Count(p => p.Connected && p.FullyLit) * 2 >= b.Places.Count) { half = true; File.WriteAllText(FileOf($"{l.Id}-mitte"), SaveGame.Write(w)); }
                if (seconds % 600 == 599) { broken ??= ThoroughTests.Broken(w, false); if (folder != null) File.WriteAllText(FileOf($"{l.Id}-unterwegs"), SaveGame.Write(w)); Say(w, $"{l.Name}: Geld {w.Money:N0}, {b.IncomePerMinute:N0} $/min, {b.SuppliedMw:N0} von {b.DemandMw:N0} MW, {b.Places.Count(p => p.Built)} von {b.Places.Count} Orten fertig, {b.Exam} {bot.Trouble}"); }
            }
            check($"{name}: {l.Name} ist versorgt, Prüfung bestanden", b.Exam == ExamState.Passed, $"nach {seconds / 60} min, {bot.Tries} Versuche, Geld {w.Money:N0} {bot.Trouble}");
            check($"{name}: Bücher stimmen, solange man im {l.Name} spielt", broken == null, broken ?? "");
            if (b.Exam != ExamState.Passed) return;
            w = Pause(w, l.Id);
        }
        // Danach darf man weiterspielen
        string? late = null; for (int i = 0; i < 2 * World.DayTicks; i++) { w!.Step(); if (i % 6000 == 5999) late ??= ThoroughTests.Broken(w, false); }
        check($"{name}: Zwei Tage danach stimmt noch alles", late == null, late ?? $"Geld {w!.Money:N0}");
        check($"{name}: Das ganze Spiel ist durchgespielt", w!.Realm[Layer.Planet] is { Exam: ExamState.Passed, AllBuilt: true }, $"{w.Tick / 72000.0:0.0} Stunden Spielzeit, gerechnet in {watch.ElapsedMilliseconds / 1000} s");
    }
}
