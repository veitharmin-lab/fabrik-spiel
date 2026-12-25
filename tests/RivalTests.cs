using System.Diagnostics;
using Fabrik.Sim;

/// <summary>
/// Prüft Konkurrenten und Ansehen. "konkurrenz" prüft alle Regeln, "konkurrenzspiel SEED STIL SCHWIERIGKEIT [log] [Ebenen]" spielt gegen sie.
/// Stile: preis (unterbietet), kauf (kauft Firmen), bund (verbündet sich), nichts (kümmert sich nicht), teuer, alles.
/// </summary>
static class RivalTests
{
    public static World Ready(int seed, long money, Difficulty difficulty = Difficulty.Normal, int factoryMw = 2000)
    {
        var w = difficulty == Difficulty.Normal ? new World(16, 16, seed) { Money = money } : World.NewRegion(seed, null, difficulty);
        w.Money = money; w.Realm.RegionDone = true; w.Realm.FactoryMw = factoryMw;
        return w;
    }
    static void Second(World w) { for (int i = 0; i < World.TicksPerSecond; i++) w.Step(); }

    /// <summary>Kümmert sich um Preise, Firmen und Kampagnen, der RealmBot baut.</summary>
    public sealed class Trader(World w, string style)
    {
        public Action<string>? Log;
        public int Prices, Buys, Pacts, Campaigns;
        public void Act()
        {
            if (w.Realm.Top is not { } b) return;
            var m = w.Realm.Rivals;
            int l = (int)b.Spec.Layer;
            foreach (var p in b.Places.Where(p => !p.Own))
            {
                bool rival = m.All.Any(r => r.Competes && (r.ShareAt(b.Spec.Layer, p.Index) > 0 || r.Target == p.Index));
                bool partner = m.All.Any(r => r.State == RivalState.Partner && r.IsOn(b.Spec.Layer)), theirs = m.All.Any(r => r.State == RivalState.Partner && r.ShareAt(b.Spec.Layer, p.Index) > 0);
                int want = style switch { "nichts" => 0, "teuer" => 1, "bund" => partner && rival && !theirs ? -1 : 0, _ => rival ? -1 : 0 };
                if (m.PriceStepOf(b.Spec.Layer, p.Index) != want && w.Do(CommandType.PlacePrice, p.Index, want, c: l) > 0) Prices++;
            }
            foreach (var r in m.All)
            {
                if (style is "kauf" or "alles" && w.Money > m.PriceOf(r) * 3 / 2 && w.Do(CommandType.BuyRival, r.Index) > 0) { Buys++; Log?.Invoke($"kauft {r.Info.Name}"); }
                if (style is "bund" or "alles" && w.Do(CommandType.Partner, r.Index, 1) > 0) { Pacts++; Log?.Invoke($"verbündet mit {r.Info.Name}"); }
            }
            if (style is "nichts") return;
            foreach (var f in w.Realm.Standing.Present)
            {
                // Kampagne nur, wo Orte dieser Gruppe umkämpft sind
                bool useful = b.Places.Any(p => !p.Own && Factions.Of(p.Type) == f.Faction && p.RivalPermille > 300);
                // Hält ein anderer einen Ort fest, wirbt er dort mit allem, was er hat
                int level = m.HeldPlaces(b).Any(p => Factions.Of(p.Type) == f.Faction) && w.Money > 50_000L * b.Spec.Scale ? 3 : useful && w.Realm.Standing.Natural(f.Faction) < 20 ? 2 : 0;
                if (w.Realm.Standing.LevelOf(f.Faction) != level && w.Do(CommandType.Campaign, (int)f.Faction, level) > 0) Campaigns++;
            }
        }
    }

    public static void Play(int seed, string style, Difficulty difficulty, bool log, int layers = 3)
    {
        var w = Ready(seed, 1_000_000, difficulty);
        var m = w.Realm.Rivals; var fame = w.Realm.Standing;
        // 7 und 9 fangen gleich beim Kontinent oder Planeten an, das geht schneller. Darunter gilt dann einfach alles als fertig
        int skip = layers == 7 ? 1 : layers == 9 ? 2 : 0, pocket = 40_000;
        foreach (var l in Layers.All.Take(skip))
        {
            w.Realm.Open(l.Layer);
            foreach (var p in w.Realm[l.Layer]!.Places) p.Size = Place.Full;
            w.Realm[l.Layer]!.Exam = ExamState.Passed;
            foreach (var t in new RealmBot(w, l.Layer).Wishes(l.Layer).Take(10).ToList()) w.Realm.Research.Learn(t.Tech);
            (w.Money, pocket) = l.Layer == Layer.Country ? (12_000_000, 400_000) : (100_000_000, 3_000_000);
        }
        foreach (var l in Layers.All.Take(layers).Skip(skip))
        {
            if (!w.Realm.Open(l.Layer)) { Console.WriteLine($"{l.Name} geht nicht auf"); return; }
            var b = w.Realm[l.Layer]!;
            long purse = w.Money;
            bool alles = Environment.GetEnvironmentVariable("ALLES") == "1"; // zeigt im Protokoll jeden Bau
            var bot = new RealmBot(w, l.Layer); var trader = new Trader(w, style);
            long start = w.Tick; int seconds = 0, seen = m.NewsCount; long spent = fame.Spent, bought = 0, crowd = 0;
            if (log) trader.Log = t => Console.WriteLine($"  {(w.Tick - start) / 1200,4} min  {t}");
            if (log) bot.Log = t => { if (alles || t.StartsWith("Prüfung") || t.StartsWith("erforscht")) trader.Log!(t); };
            var watch = Stopwatch.StartNew(); var exam = b.Exam; string? stands = Environment.GetEnvironmentVariable("STAENDE");
            for (; seconds < 8 * 3600 && b.Exam != ExamState.Passed; seconds++)
            {
                Second(w);
                w.Money += pocket / 60;
                bought += b.Places.Sum(p => (long)p.BoughtMw);
                if (seconds % 5 == 0 && (!b.AllBuilt || b.MarketReady || b.Exam is ExamState.Coming or ExamState.Running)) for (int i = 0; i < 4 && bot.Act(); i++) { }
                if (seconds % 30 == 7) trader.Act();
                if (stands != null && seconds % 1800 == 1799) File.WriteAllText($"{stands}/{style}-{seed}-{l.Id}-{seconds / 60 + 1}.json", SaveGame.Write(w)); // Spielstände für game/rivals_probe.tscn
                if (log && b.Exam != exam && b.Exam == ExamState.Failed) Console.WriteLine($"  {seconds / 60,4} min  durchgefallen nach {(b.Now - b.ExamStart) / 1200} min, am dunkelsten {b.ExamWorst?.Name}, es fehlten {b.ExamGapMw:N0} von {b.DemandMw:N0} MW, volle Leitungen {b.Lines.Count(l => l.Kind == LineKind.Power && Math.Abs(l.Flow) >= l.Limit * 97L / 100)}, Speicher {b.Stations.Where(s => s.Spec.IsStore).Sum(s => s.Stock) * 100 / Math.Max(1, b.Stations.Where(s => s.Spec.IsStore).Sum(b.StoreRoom))} % voll; {string.Join(", ", b.Stations.GroupBy(s => s.Kind).Where(g => g.Key.Spec().MakesPower).Select(g => $"{g.Key.Spec().Name} {g.Sum(s => s.Load):N0}/{g.Sum(s => s.Can):N0}/{g.Sum(b.PeakMw):N0}"))}");
                exam = b.Exam;
                if (log) for (; seen < m.NewsCount; seen++) Console.WriteLine($"  {seconds / 60,4} min  * {m.TextOf(m.News[Math.Max(0, m.News.Count - (m.NewsCount - seen))])}");
                if (log && seconds % 900 == 0)
                {
                    Console.WriteLine($"  {seconds / 60,4} min: Geld {w.Money:N0}, {b.IncomePerMinute:N0} $/min, du {m.YourPercent(b)} %, zusammen {m.AlliedPercent(b)} %; " + string.Join("  ", b.Places.Skip(1).Select(p => $"{p.Name[..Math.Min(5, p.Name.Length)]} {p.Level}{(p.Limit is PlaceLimit.None or PlaceLimit.Done ? "" : p.Limit)} {m.YourShareAt(b, p) / 10}/{string.Join("/", m.On(l.Layer).Select(r => r.ShareAt(l.Layer, p.Index) / 10))}")));
                    Console.WriteLine("        " + string.Join(", ", m.On(l.Layer).Select(r => $"{r.Info.Name} {r.State} {m.PercentOf(r, b)} % Kasse {r.Purse:N0} Preis {m.PriceOf(r):N0} Verhältnis {r.Relation} {m.WhyNotBuy(r)}")));
                    Console.WriteLine("        " + bot.Standing);
                    Console.WriteLine("        " + string.Join(", ", fame.Present.Select(f => $"{f.Name} {fame.OpinionOf(f.Faction)}({fame.Natural(f.Faction)}{(fame.LevelOf(f.Faction) > 0 ? $"+{fame.LiftOf(f.Faction, fame.LevelOf(f.Faction))} für {fame.CostOf(f.Faction, fame.LevelOf(f.Faction)):N0}" : "")})")));
                }
            }
            crowd = b.Crowd;
            Console.WriteLine($"{l.Name}, Seed {seed}, {style}, {difficulty}: {(b.Exam == ExamState.Passed ? "geschafft" : $"NICHT geschafft, {b.Exam}, gehalten: {string.Join(", ", m.HeldPlaces(b).Select(p => p.Name))}, {bot.Trouble}")} nach {seconds / 60} min, dunkel {b.ShortSeconds / 60} min, {b.IncomePerMinute:N0} $/min, du {m.YourPercent(b)} %, zusammen {m.AlliedPercent(b)} %, Käufe {trader.Buys}, Bündnisse {trader.Pacts}, Kampagnen {fame.Spent - spent:N0} $, zugekauft {bought / 3600:N0} MWh, Masten {crowd}, Prüfungen {bot.Tries}, {watch.ElapsedMilliseconds / 1000} s");
            Console.WriteLine("  " + string.Join(", ", m.On(l.Layer).Select(r => $"{r.Info.Name} {r.State} {m.PercentOf(r, b)} %")) + "; " + string.Join(", ", fame.Present.Select(f => $"{f.Name} {fame.OpinionOf(f.Faction)}{(fame.IsLoyal(f.Faction) ? "!" : "")}")));
            Console.WriteLine($"  Geld am Anfang {purse:N0}, am Ende {w.Money:N0}, für Werke {bot.Spent:N0}; {bot.Summary()}");
            if (b.Exam != ExamState.Passed) return;
        }
    }
}
