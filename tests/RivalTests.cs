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
                int level = useful && w.Realm.Standing.Natural(f.Faction) < 20 ? 2 : 0;
                if (w.Realm.Standing.LevelOf(f.Faction) != level && w.Do(CommandType.Campaign, (int)f.Faction, level) > 0) Campaigns++;
            }
        }
    }

    public static void Play(int seed, string style, Difficulty difficulty, bool log, int layers = 3)
    {
        var w = Ready(seed, 1_000_000, difficulty);
        var m = w.Realm.Rivals; var fame = w.Realm.Standing;
        foreach (var l in Layers.All.Take(layers))
        {
            if (!w.Realm.Open(l.Layer)) { Console.WriteLine($"{l.Name} geht nicht auf"); return; }
            var b = w.Realm[l.Layer]!;
            var bot = new RealmBot(w, l.Layer); var trader = new Trader(w, style);
            long start = w.Tick; int seconds = 0, seen = m.NewsCount; long spent = fame.Spent, bought = 0, crowd = 0;
            if (log) trader.Log = t => Console.WriteLine($"  {(w.Tick - start) / 1200,4} min  {t}");
            var watch = Stopwatch.StartNew(); string? stands = Environment.GetEnvironmentVariable("STAENDE");
            for (; seconds < 8 * 3600 && b.Exam != ExamState.Passed; seconds++)
            {
                Second(w);
                w.Money += 40_000 / 60;
                bought += b.Places.Sum(p => (long)p.BoughtMw);
                // Ist alles gebaut und fehlen nur noch Kunden, baut er weiter, solange er neue gar nicht versorgen könnte
                if (seconds % 5 == 0 && (!b.AllBuilt || b.MarketReady || b.Exam is ExamState.Coming or ExamState.Running || b.Places.Any(p => p.Connected && !p.Own && !Rivals.CanServe(p)))) for (int i = 0; i < 4 && bot.Act(); i++) { }
                if (seconds % 30 == 7) trader.Act();
                if (stands != null && seconds % 1800 == 1799) File.WriteAllText($"{stands}/{style}-{seed}-{l.Id}-{seconds / 60 + 1}.json", SaveGame.Write(w)); // Spielstände für game/rivals_probe.tscn
                if (log) for (; seen < m.NewsCount; seen++) Console.WriteLine($"  {seconds / 60,4} min  * {m.TextOf(m.News[Math.Max(0, m.News.Count - (m.NewsCount - seen))])}");
                if (log && seconds % 900 == 0)
                {
                    Console.WriteLine($"  {seconds / 60,4} min: Geld {w.Money:N0}, {b.IncomePerMinute:N0} $/min, du {m.YourPercent(b)} %, zusammen {m.AlliedPercent(b)} %; " + string.Join("  ", b.Places.Skip(1).Select(p => $"{p.Name[..Math.Min(5, p.Name.Length)]} {p.Level}{(p.Limit is PlaceLimit.None or PlaceLimit.Done ? "" : p.Limit)} {m.YourShareAt(b, p) / 10}/{string.Join("/", m.On(l.Layer).Select(r => r.ShareAt(l.Layer, p.Index) / 10))}")));
                    Console.WriteLine("        " + string.Join(", ", m.On(l.Layer).Select(r => $"{r.Info.Name} {r.State} {m.PercentOf(r, b)} % Kasse {r.Purse:N0} Preis {m.PriceOf(r):N0} Verhältnis {r.Relation} {m.WhyNotBuy(r)}")));
                    Console.WriteLine("        " + string.Join(", ", fame.Present.Select(f => $"{f.Name} {fame.OpinionOf(f.Faction)}({fame.Natural(f.Faction)}{(fame.LevelOf(f.Faction) > 0 ? $"+{fame.LiftOf(f.Faction, fame.LevelOf(f.Faction))} für {fame.CostOf(f.Faction, fame.LevelOf(f.Faction)):N0}" : "")})")));
                }
            }
            crowd = b.Crowd;
            Console.WriteLine($"{l.Name}, Seed {seed}, {style}, {difficulty}: {(b.Exam == ExamState.Passed ? "geschafft" : $"NICHT geschafft, {b.Exam}, gehalten: {string.Join(", ", m.HeldPlaces(b).Select(p => p.Name))}, {bot.Trouble}")} nach {seconds / 60} min, dunkel {b.ShortSeconds / 60} min, {b.IncomePerMinute:N0} $/min, du {m.YourPercent(b)} %, zusammen {m.AlliedPercent(b)} %, Käufe {trader.Buys}, Bündnisse {trader.Pacts}, Kampagnen {fame.Spent - spent:N0} $, zugekauft {bought / 3600:N0} MWh, Masten {crowd}, Prüfungen {bot.Tries}, {watch.ElapsedMilliseconds / 1000} s");
            Console.WriteLine("  " + string.Join(", ", m.On(l.Layer).Select(r => $"{r.Info.Name} {r.State} {m.PercentOf(r, b)} %")) + "; " + string.Join(", ", fame.Present.Select(f => $"{f.Name} {fame.OpinionOf(f.Faction)}{(fame.IsLoyal(f.Faction) ? "!" : "")}")));
            if (b.Exam != ExamState.Passed) return;
        }
    }

    /// <summary>
    /// Spielstände einer Region mit Verträgen für game/rivals_probe.tscn: "angebot" (das erste liegt da), "erster" (gerade
    /// unterschrieben) und "kohle" (nach einer Stunde Kohle: Der Kurort will nicht mehr). Dazu ein Land voller Kohle kurz vor dem Skandal.
    /// </summary>
    public static void RegionStands(string folder)
    {
        for (int seed = 1; seed < 80; seed++)
        {
            var w = World.NewRegion(seed, null, Difficulty.Normal);
            if (!w.Cities.Skip(2).Take(3).Any(c => c.Type.Id == "kurort")) continue;
            w.Money = 1_000_000_000; w.SecondStageSeen = true; w.CoalMined = MillRules.CoalToUnlock;
            for (int i = 0; i < World.MaxUpgradeLevel; i++) { w.TryBuy(Upgrade.PlantPower); w.TryBuy(Upgrade.CableCapacity); }
            void Build(City c, int percent)
            {
                c.SetSteps(c.MaxSteps * percent / 100);
                foreach (var s in c.Layout.Sockets)
                {
                    int x = c.X + s.X, y = c.Y + s.Y;
                    var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - 4, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - 4) };
                    w.TryPlace(EntityKind.Plant2, px, py, s.Dir.Opposite());
                }
            }
            void Wait(int seconds) { for (int i = 0; i < seconds * World.TicksPerSecond; i++) { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); } }
            void Save(string name) { w.Money = 250_000; File.WriteAllText($"{folder}/region-{name}.json", SaveGame.Write(w)); w.Money = 1_000_000_000; Console.WriteLine($"{name}: Seed {seed}, " + string.Join(", ", w.Cities.Take(6).Select(c => $"{c.Name} ({c.Type.Id}) {(c.Contract != null ? "Vertrag" : c.Offer != null ? "Angebot" : !c.Offered ? "still" : w.Welcome(c) ? "wartet" : "will nicht")}"))); }
            Build(w.Cities[0], 100); Build(w.Cities[1], 5); Wait(5);
            Save("angebot");
            if (!w.TrySign(1)) throw new Exception("Der erste Vertrag geht nicht");
            Wait(20);
            Save("erster");
            foreach (var c in w.Cities.Skip(1).Take(4)) Build(c, 70);
            for (int minute = 0; minute < 60; minute++) { Wait(60); for (int c = 0; c < w.Cities.Count; c++) if (w.Cities[c].Offer is { Fits: true }) w.TrySign(c); }
            Save("kohle");
            // Ein Land voller Kohle, in dem gleich eine Zeitung nach der Werbung fragt
            var (dirty, b) = MarketTests.Land(connect: 2);
            for (int c = 0, n = 0; c < b.Map.Count && n < 6; c++) if (dirty.Do(CommandType.BoardBuild, c, (int)StationKind.Coal) > 0) n++;
            for (int i = 0; i < 1200; i++) Second(dirty);
            dirty.Do(CommandType.Campaign, (int)Faction.Greens, 3);
            for (int i = 0; i < StandingRules.HotSeconds - 5; i++) Second(dirty);
            File.WriteAllText($"{folder}/land-kohle.json", SaveGame.Write(dirty));
            return;
        }
    }
}
