using System.Text.Json.Nodes;
using Fabrik.Sim;
using static ExportTests;

/// <summary>Teil "bahnhof": Güterbahnhof, Lager der Firma und was die Teile beim Bauen auf Land, Kontinent und Planet ersetzen.</summary>
static class FreightTests
{
    public static void Run(Action<string, bool, string> check) =>
        TestParts.Run(check, Tables, Loading, Timetable, Belts, FullDepot, Removing, Prices, NoProfit, Saves, Travels, Replays, Building);

    // ---- Hilfen ----

    static readonly ItemType[] All = FreightRules.Parts.Select(p => p.Item).ToArray();

    /// <summary>Kleine Wiese, auf der das Land schon offen ist. Mit Strom für den Bahnhof, wenn man will.</summary>
    static World Small(bool power = true)
    {
        var w = WindTests.Small(steady: false);
        w.Realm.RegionDone = true;
        if (w.Do(CommandType.RealmOpen, 0) != 1) throw new Exception("Das Land geht nicht auf");
        if (power) { Put<Plant>(w, EntityKind.Plant, 32, 15); Put<Pole>(w, EntityKind.Pole, 36, 18); Fuel(w); }
        return w;
    }
    static FreightYard Yard(World w, int x = 40, int y = 20, Dir d = Dir.East) => Put<FreightYard>(w, EntityKind.Freight, x, y, d);
    /// <summary>Als käme es von einem Band.</summary>
    static int Give(World w, FreightYard f, ItemType t, int n)
    {
        int got = 0;
        while (got < n && f.TryInsert(w, t, f.Dir.Opposite(), 0, 0)) { w.Made[(int)t]++; got++; }
        return got;
    }
    /// <summary>Legt Teile ins Lager, ohne Bahnhof.</summary>
    internal static void Stock(World w, ItemType t, int n) { w.Made[(int)t] += n; w.Realm.Depot.Put(t, n, w.Regions.Active); }
    internal static void StockAll(World w) { foreach (var p in FreightRules.Parts) Stock(w, p.Item, p.Cap - w.Realm.Depot.CountOf(p.Item)); }

    /// <summary>Was an Bahnhöfen und Lager nie passieren darf.</summary>
    internal static string? Broken(World w)
    {
        var d = w.Realm.Depot;
        foreach (var t in Enum.GetValues<ItemType>())
        {
            if (d.CountOf(t) < 0 || d.CountOf(t) != d.CameOf(t) + d.BackOf(t) - d.UsedOf(t)) return $"Lager: {d.CountOf(t)} {t}, gekommen {d.CameOf(t)}, zurück {d.BackOf(t)}, verbaut {d.UsedOf(t)}";
            int bound = w.FreightYards.Sum(f => f.TroughOf(t) + f.WagonOf(t));
            if (w.Bound[(int)t] != bound) return $"Vorgemerkt sind {w.Bound[(int)t]} {t}, unterwegs {bound}";
            if (FreightRules.Of(t) is not { } p) { if (d.CountOf(t) + bound > 0) return $"{t} gehört nicht in den Bahnhof"; continue; }
            if (d.CountOf(t) + bound > p.Cap && d.BackOf(t) == 0) return $"{d.CountOf(t)} und {bound} {t}, es passen {p.Cap}";
        }
        foreach (var f in w.FreightYards)
        {
            int load = FreightRules.Parts.Sum(p => f.WagonOf(p.Item) * p.Weight);
            if (f.Loaded != load || load is < 0 or > FreightRules.WagonRoom) return $"Wagen mit {f.Loaded}, gezählt {load}";
            if (FreightRules.Parts.Any(p => f.TroughOf(p.Item) < 0 || f.TroughOf(p.Item) > p.Room)) return "Trog zu voll";
            if (f.Trip < 0 || f.Trip > FreightRules.LeaveTicks + FreightRules.ReturnTicks || f.Trip > FreightRules.LeaveTicks && load > 0) return $"Zug bei {f.Trip} mit {load}";
            if (f.Waited < 0 || f.Waited > FreightRules.WaitTicks || f.Power is < 0 or > 100) return $"Zug wartet {f.Waited}, Strom {f.Power}";
        }
        return null;
    }
    static void Watch(World w, int ticks, ref string? bad)
    {
        for (int i = 0; i < ticks; i++) { w.Step(); bad ??= Broken(w) ?? WindTests.Lost(w); }
    }

    // ---- Was bringen Teile auf dem Land? ----

    /// <summary>
    /// Derselbe Spieler auf demselben Land, einmal ohne und einmal mit Lieferungen aus der Fabrik. Er rechnet noch mit vollen Preisen, wartet also länger
    /// als ein Mensch, der den Nachlass sieht. Der wirkliche Vorsprung ist eher größer.
    /// </summary>
    public static void Compare(int seeds, int minutes)
    {
        // Je Minute: Stahl, Rotorblätter, Generatoren, Zellen
        (string Name, int[] Rate)[] ways = [("ohne", [0, 0, 0, 0]), ("kleine Fabrik", [40, 1, 1, 20]), ("große Fabrik", [200, 6, 4, 150])];
        var lines = new string[seeds * ways.Length];
        Parallel.For(0, lines.Length, i =>
        {
            var (name, rate) = ways[i % ways.Length]; int seed = i / ways.Length + 1;
            var w = new World(16, 16, seed) { Money = 1_000_000 };
            w.Realm.RegionDone = true; w.Realm.FactoryMw = 2000; w.Realm.Open(Layer.Country);
            var b = w.Realm[Layer.Country]!; var bot = new RealmBot(w, Layer.Country); var marks = new List<string>(); long spent = 0, before = 0;
            for (int s = 1; s <= minutes * 60 && b.Exam != ExamState.Passed; s++)
            {
                for (int t = 0; t < World.TicksPerSecond; t++) w.Step();
                w.Money += 40_000 / 60;
                if (s % 60 == 0) for (int k = 0; k < 4; k++) Stock(w, All[k], Math.Min(rate[k], w.DepotRoomFor(All[k])));
                if (s % 5 == 0) for (int k = 0; k < 4 && bot.Act(); k++) { }
                if (s % 900 == 0) { marks.Add($"{b.SuppliedMw / 1000,3} GW {(b.Earned - before) / 15_000,4} k$/min"); before = b.Earned; } // Schnitt der Viertelstunde, samt Prämien
            }
            spent = bot.Built.Sum(x => (long)x.Key.Spec().Cost * x.Value);
            lines[i] = $"Seed {seed}, {name,-13}: {string.Join(" | ", marks)}, Teile verbaut {w.Realm.Depot.UsedValue / 1000} k$, Lager {w.Realm.Depot.Value / 1000} k$, Werke für {spent / 1000} k$, auf Geld gewartet {bot.WaitedForMoney * 5 / 60} min, Orte fertig {b.Places.Skip(1).Count(p => p.Built)} von {b.Places.Count - 1}{(b.Exam == ExamState.Passed ? $", geschafft nach {w.Tick / 1200} min" : "")}";
        });
        foreach (var l in lines) Console.WriteLine(l);
    }

    // ---- Tabellen ----

    static void Tables(Checker Check)
    {
        Check("Vom vollen Lager ist jedes Teil ungefähr gleich viel wert", FreightRules.Parts.All(p => (long)p.Value * p.Cap is >= 250_000 and <= 320_000), string.Join(", ", FreightRules.Parts.Select(p => $"{p.Item} {(long)p.Value * p.Cap}")));
        Check("Jedes Teil passt in Trog und Wagen", FreightRules.Parts.All(p => p.Weight > 0 && p.Weight * 2 <= FreightRules.WagonRoom && p.Room >= 2) && All.Distinct().Count() == All.Length);
        var lists = Enum.GetValues<StationKind>().Select(k => (Name: k.ToString(), Need: FreightNeeds.Of(k))).Append((Name: "Leitung", Need: FreightNeeds.Of(LineKind.Power))).Append((Name: "Rohr", Need: FreightNeeds.Of(LineKind.Pipe))).Append((Name: "Rakete", Need: FreightNeeds.Launch)).ToArray();
        Check("Teile bezahlen höchstens 65 Prozent", lists.All(l => l.Need.Sum(s => s.Percent) <= 65), string.Join(", ", lists.Select(l => $"{l.Name} {l.Need.Sum(s => s.Percent)}")));
        Check("Für alles, was man bauen kann, helfen Teile", Stations.All.Where(s => s.Buildable && s.Cost > 0).All(s => FreightNeeds.Of(s.Kind).Length > 0));
        Check("Jede Zeile nennt nur Teile, die der Bahnhof annimmt", lists.All(l => l.Need.All(s => FreightRules.Of(s.Item) != null) && l.Need.Select(s => s.Item).Distinct().Count() == l.Need.Length));
        // Ab 26 % Nachlass wäre Bauen und Abreißen ein Weg, aus Teilen Geld zu machen, siehe Realm.RefundAfterParts
        int off = Factions.All.Where(f => f.Perk == Perk.Cost).Sum(f => f.PerkSize) + RivalTable.All.Where(r => r.Perk == Perk.Cost).Sum(r => r.PerkSize);
        Check("Der größte Nachlass aufs Bauen bleibt klein genug", off <= 25, $"{off} %");
        var w = WindTests.Small();
        Check("Vorher sieht man vom Bahnhof nichts", w.StateOf(EntityKind.Freight) == BuildState.Hidden && w.Do(CommandType.Plan, 40, 20, EntityKind.Freight) == 0);
        w.Realm.RegionDone = true;
        Check("Mit der fertigen Region wird er grau sichtbar", w.StateOf(EntityKind.Freight) == BuildState.Locked);
        w.Do(CommandType.RealmOpen, 0);
        Check("Mit dem Land ist er frei", w.StateOf(EntityKind.Freight) == BuildState.Free && w.CostOf(EntityKind.Freight) == 25_000 && World.SizeOf(EntityKind.Freight) == FreightRules.Size);
    }

    // ---- Laden und fahren ----

    static void Loading(Checker Check)
    {
        foreach (var d in Enum.GetValues<Dir>())
        {
            var w = Small(); var f = Yard(w, d: d); w.Step();
            bool sides = Enum.GetValues<Dir>().Where(s => s != d.Opposite()).All(s => !f.TryInsert(w, ItemType.Steel, s, 0, 0));
            Check($"Richtung {d}: Teile kommen nur hinten hinein", sides && Give(w, f, ItemType.Steel, 1) == 1);
            Check($"Richtung {d}: Was das Land nicht braucht, bleibt draußen", Enum.GetValues<ItemType>().Except(All).All(t => Give(w, f, t, 1) == 0));
        }
        {
            var w = Small(power: false); var f = Yard(w); int n = Give(w, f, ItemType.Steel, 1000); Go(w, 600);
            Check("Ohne Strom steht der Kran, der Trog läuft voll", n == FreightRules.Of(ItemType.Steel)!.Room && f.TroughOf(ItemType.Steel) == n && f.Loaded == 0 && !f.Working && f.Trains == 0);
            Put<Plant>(w, EntityKind.Plant, 32, 15); Put<Pole>(w, EntityKind.Pole, 36, 18); Fuel(w); Go(w, 5);
            Check("Mit Strom lädt er", f.Power == 100 && f.Working && f.WagonOf(ItemType.Steel) > 0 && w.FactoryNeedKw == FreightRules.Kw);
        }
        {   // Zu wenig Strom: halb so schnell
            var w = Small(); var f = Yard(w); int[] got = new int[2];
            foreach (int half in new[] { 0, 1 })
            {
                var one = Small(); var y = Yard(one); one.Step(); Give(one, y, ItemType.Steel, 80);
                for (int i = 0; i < 20; i++) { if (half == 1) y.Power = 50; y.Step(one); }
                got[half] = y.WagonOf(ItemType.Steel);
            }
            Check("Mit halbem Strom lädt er halb so schnell", got[0] == 40 && got[1] == 20, $"{got[0]} und {got[1]} in einer Sekunde");
        }
        {   // Schwere Teile kommen dran, auch wenn viel Stahl wartet
            var w = Small(); var f = Yard(w); w.Step(); string? bad = null; int gave = 0, steel = 0;
            for (int i = 0; i < 20 * 300; i++) { steel += Give(w, f, ItemType.Steel, 1); if (i % 200 == 0) { gave += Give(w, f, ItemType.Generator, 1); Fuel(w); } Watch(w, 1, ref bad); }
            Check("Gemischte Züge bringen alles mit", bad == null && w.Realm.Depot.CameOf(ItemType.Generator) + f.TroughOf(ItemType.Generator) + f.WagonOf(ItemType.Generator) == gave && gave == 30 && w.Realm.Depot.CameOf(ItemType.Generator) >= 28 && steel > 3000, bad ?? $"{gave} Generatoren, {steel} Stahl, {f.Trains} Züge");
        }
    }

    static void Timetable(Checker Check)
    {
        var w = Small(); var f = Yard(w); w.Step(); string? bad = null;
        int full = FreightRules.WagonRoom, t = 0;
        for (; f.Trains == 0 && t < 2000; t++) { Give(w, f, ItemType.Steel, 80); Watch(w, 1, ref bad); }
        Check("Ist der Wagen voll, fährt der Zug sofort", f.Trains == 1 && f.WagonOf(ItemType.Steel) == full && f.Leaving && t < 200, $"nach {t} Ticks, {f.WagonOf(ItemType.Steel)} Stahl");
        Check("Erst im Tunnel zählt es im Lager", w.Realm.Depot.CountOf(ItemType.Steel) == 0);
        int trough = f.TroughOf(ItemType.Steel); Watch(w, FreightRules.LeaveTicks - 1, ref bad);
        Check("Während der Fahrt lädt niemand", f.TroughOf(ItemType.Steel) == trough && f.Away);
        Watch(w, 1, ref bad);
        Check("Dann ist alles da", w.Realm.Depot.CountOf(ItemType.Steel) == full && f.Loaded == 0 && f.Away && !f.Leaving && w.Realm.Depot.Known);
        Watch(w, FreightRules.ReturnTicks, ref bad);
        Check("Der leere Zug kommt zurück", !f.Away, $"{f.Trip}");
        Check("Dabei ging nichts verloren", bad == null, bad ?? "");

        // Sechs Generatoren oder 24 Rotorblätter füllen ihn auch
        foreach (var (item, n) in new[] { (ItemType.Generator, 6), (ItemType.Blade, 24), (ItemType.Cell, 240) })
        {
            w = Small(); f = Yard(w); w.Step(); int gave = 0;
            for (t = 0; f.Trains == 0 && t < 2000; t++) { gave += Give(w, f, item, n - gave); w.Step(); }
            Check($"{n} {item} füllen den Wagen", f.WagonOf(item) == n && f.Filled == 1, $"{f.WagonOf(item)} nach {t} Ticks");
        }
        // Ein einzelnes Stück fährt nach drei Minuten
        w = Small(); f = Yard(w); w.Step(); Give(w, f, ItemType.Generator, 1);
        for (t = 0; f.Trains == 0 && t < 10_000; t++) w.Step();
        Check("Ein einzelnes Teil wartet höchstens drei Minuten", t is > 3500 and <= FreightRules.WaitTicks + 2, $"{t / 20} s");
        Go(w, 10_000);
        Check("Ein leerer Zug bleibt stehen", f.Trains == 1 && f.Waited == 0 && w.Realm.Depot.CountOf(ItemType.Generator) == 1);
        // Reißt der Strom ab, fährt auch ein halber Zug
        w = Small(); f = Yard(w); w.Step(); Give(w, f, ItemType.Steel, 80); Go(w, 10); w.Remove(36, 18); Give(w, f, ItemType.Steel, 80); Go(w, FreightRules.WaitTicks + 200);
        Check("Auch ohne Strom kommt an, was schon geladen ist", w.Realm.Depot.CountOf(ItemType.Steel) is > 0 and < 160 && f.TroughOf(ItemType.Steel) > 0, $"{w.Realm.Depot.CountOf(ItemType.Steel)} im Lager, {f.TroughOf(ItemType.Steel)} im Trog");
    }

    static void Belts(Checker Check)
    {
        // Fünf Bänder nebeneinander, jedes mit einem anderen Teil
        ItemType[] load = [ItemType.Steel, ItemType.Blade, ItemType.Generator, ItemType.Cell, ItemType.Steel];
        foreach (var d in Enum.GetValues<Dir>())
        {
            var w = Small(); var f = Yard(w, d: d); string? bad = null;
            var ends = Enumerable.Range(0, 5).Select(i => d switch { Dir.East => (39, 20 + i), Dir.West => (45, 20 + i), Dir.South => (40 + i, 19), _ => (40 + i, 25) }).ToArray();
            var starts = ends.Select(e => { var b = Put<Belt>(w, EntityKind.Belt, e.Item1, e.Item2, d); var far = Put<Belt>(w, EntityKind.Belt, e.Item1 - d.Dx(), e.Item2 - d.Dy(), d); return far; }).ToArray();
            for (int i = 0; i < 20 * 240; i++)
            {
                for (int k = 0; k < 5; k++) if (i % 40 == k && starts[k].TryInsert(w, load[k], d.Opposite(), 0, 0)) w.Made[(int)load[k]]++;
                Watch(w, 1, ref bad);
            }
            var depot = w.Realm.Depot;
            Check($"Fünf Bänder nach {d} bringen vier Teile zugleich ins Lager", bad == null && All.All(t => depot.CameOf(t) > 0) && f.Trains >= 5, bad ?? $"{string.Join(", ", All.Select(t => $"{depot.CountOf(t)} {t}"))} in {f.Trains} Zügen");
        }
        {   // Ein volles Band aus einem Werk schafft der Bahnhof dauerhaft
            var w = Small(); var f = Yard(w); var b = Put<Belt>(w, EntityKind.Belt, 38, 21); Put<Belt>(w, EntityKind.Belt, 39, 21); int sent = 0, most = 0;
            for (int i = 0; i < 20 * 300; i++) { if (b.TryInsert(w, ItemType.Steel, Dir.West, 0, 0)) { w.Made[(int)ItemType.Steel]++; sent++; } w.Step(); Fuel(w); most = Math.Max(most, f.TroughOf(ItemType.Steel)); }
            double rate = sent / 300.0, belt = w.BeltMaxRate;
            Check("Ein volles Band staut sich nicht", rate > belt * 0.8 && most < FreightRules.Of(ItemType.Steel)!.Room, $"höchstens {most} im Trog, {rate:0.0} von {belt:0.0} je Sekunde, {f.Trains} Züge");
        }
    }

    static void FullDepot(Checker Check)
    {
        foreach (var p in FreightRules.Parts)
        {
            var w = Small(); FreightYard a = Yard(w), b = Yard(w, 50, 20); for (int x = 40; x < 50; x += 4) Put<Pole>(w, EntityKind.Pole, x, 18); w.Step(); string? bad = null;
            Stock(w, p.Item, p.Cap - p.Room - 1);
            for (int i = 0; i < 9_000; i++) { Give(w, a, p.Item, 1); Give(w, b, p.Item, 1); if (i % 200 == 0) Fuel(w); Watch(w, 1, ref bad); }
            Check($"{p.Item}: Volles Lager nimmt nichts mehr an, auch nicht von zwei Bahnhöfen", bad == null && w.Realm.Depot.CountOf(p.Item) == p.Cap && a.Loaded + b.Loaded == 0 && Give(w, a, p.Item, 1) == 0, bad ?? $"{w.Realm.Depot.CountOf(p.Item)} von {p.Cap}");
            var other = All.First(t => t != p.Item);
            Check($"{p.Item}: Anderes geht weiter hinein", Give(w, a, other, 1) == 1);
            var used = new int[FreightRules.Items]; used[(int)p.Item] = 2; w.Realm.Depot.Use(used);
            Check($"{p.Item}: Sobald etwas verbaut ist, läuft es weiter", Give(w, a, p.Item, 5) == 2);
        }
    }

    static void Removing(Checker Check)
    {
        var w = Small(); long money = w.Money; var f = Yard(w); w.Step(); Give(w, f, ItemType.Steel, 80); Give(w, f, ItemType.Blade, 5); Go(w, 20); Give(w, f, ItemType.Steel, 30);
        int there = f.TroughOf(ItemType.Steel) + f.WagonOf(ItemType.Steel); bool both = f.TroughOf(ItemType.Steel) > 0 && f.WagonOf(ItemType.Steel) > 0;
        w.Do(CommandType.Remove, 42, 22);
        while (w.FreightYards.Count > 0 && w.Orders.Count > 0) w.Step();
        if (w.FreightYards.Count > 0) w.Remove(42, 22);
        Check("Beim Abriss kommt alles ins Lager", both && w.Realm.Depot.CountOf(ItemType.Steel) == there && w.Realm.Depot.CountOf(ItemType.Blade) == 5 && Broken(w) == null && WindTests.Lost(w) == null, $"{w.Realm.Depot.CountOf(ItemType.Steel)} von {there}");
        Check("Der volle Preis kommt zurück", w.Money == money, $"{w.Money - money}");
        long first = w.CostOf(EntityKind.Freight); for (int i = 0; i < 6; i++) Yard(w, 40 + i % 3 * 6, 20 + i / 3 * 6);
        Check("Jeder weitere kostet etwas mehr", first == 25_000 && World.PriceOf(EntityKind.Freight, 1) == 32_500 && w.CostOf(EntityKind.Freight) == World.PriceOf(EntityKind.Freight, 6), $"der siebte {w.CostOf(EntityKind.Freight)} $");
    }

    // ---- Bauen auf den Karten ----

    static int Free(Board b, StationKind k) => Enumerable.Range(0, b.Map.Count).FirstOrDefault(c => b.Why(k, c) == BuildLimit.None, -1);
    static long Wealth(World w) => w.Money + w.Realm.Depot.Value;

    /// <summary>Alle drei Ebenen offen, ohne Fabrik.</summary>
    static World AllLayers(int seed, long money)
    {
        var w = new World(16, 16, seed) { Money = money };
        w.Realm.RegionDone = true;
        foreach (var l in Layers.All) { if (!w.Realm.Open(l.Layer)) throw new Exception("Ebene geht nicht auf"); w.Realm[l.Layer]!.Exam = ExamState.Passed; foreach (var p in w.Realm[l.Layer]!.Places) p.Size = Place.Full; }
        foreach (var t in Enum.GetValues<RealmTech>()) w.Realm.Research.Learn(t); // sonst fehlen Werke und höhere Stufen
        return w;
    }

    static void Prices(Checker Check)
    {
        var seen = new Dictionary<StationKind, int>(); string wrong = ""; int bought = 0, levels = 0, lines = 0;
        void Bad(string s) { if (wrong.Length < 400) wrong += s + "; "; }
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var w = AllLayers(seed, 1_000_000_000_000);
            foreach (var b in w.Realm.Boards.ToArray())
                foreach (var spec in Stations.All.Where(s => s.Buildable && s.On.Contains(b.Spec.Layer)))
                {
                    int cell = Free(b, spec.Kind); if (cell < 0) continue;
                    // Ohne Teile gilt der volle Preis
                    foreach (var p in All) { var none = new int[FreightRules.Items]; none[(int)p] = w.Realm.Depot.CountOf(p); w.Realm.Depot.Use(none); }
                    var dear = w.Realm.PriceAfterParts(b, spec.Kind, cell);
                    if (dear.Cash != dear.Cost || dear.Cost != b.Quote(spec.Kind, cell).Cost || dear.Percent != 0 || dear.Parts.Sum() != 0) Bad($"{spec.Name} ohne Teile {dear.Cash} statt {dear.Cost}");
                    // Mit vollem Lager
                    StockAll(w); var bill = w.Realm.PriceAfterParts(b, spec.Kind, cell);
                    var before = All.ToDictionary(t => t, w.Realm.Depot.CountOf);
                    long value = FreightRules.Parts.Sum(p => (long)p.Value * bill.Parts[(int)p.Item]);
                    if (bill.Cash + value != bill.Cost || bill.Cash * 100 < bill.Cost * 35) Bad($"{spec.Name}: {bill.Cash} und {value} von {bill.Cost}");
                    if (b.Spec.Layer == Layer.Country) seen[spec.Kind] = Math.Max(seen.GetValueOrDefault(spec.Kind), bill.Percent);
                    int to = b.Quote(spec.Kind, cell).To; long money = w.Money;
                    if (w.Do(CommandType.BoardBuild, cell, (int)spec.Kind, c: (int)b.Spec.Layer) != 1) { Bad($"{spec.Name} nicht gebaut"); continue; }
                    bought++;
                    if (money - w.Money != bill.Cash || All.Any(t => before[t] - w.Realm.Depot.CountOf(t) != bill.Parts[(int)t])) Bad($"{spec.Name}: bezahlt {money - w.Money}, versprochen {bill.Cash}");
                    var s = b.StationAt(cell)!;
                    while (s.Level < s.Spec.Levels)
                    {
                        StockAll(w); long cost = b.CostOf(s.Kind, s.Level + 1); bill = w.Realm.PriceAfterParts(s.Kind, cost); money = w.Money;
                        if (w.Do(CommandType.BoardUpgrade, cell, c: (int)b.Spec.Layer) != 1 || money - w.Money != bill.Cash || bill.Cost != cost) { Bad($"{spec.Name} Stufe {s.Level}"); break; }
                        levels++;
                    }
                    if (to >= 0 && b.Lines.FirstOrDefault(l => l.Joins(cell, to)) is { } line)
                    {
                        StockAll(w); bill = w.Realm.PriceAfterParts(line.Kind, b.LineCost(line.Kind, line.A, line.B, 2)); money = w.Money;
                        if (w.Do(CommandType.BoardUpgradeLine, line.A, line.B, c: (int)b.Spec.Layer | (int)line.Kind << 3) != 1 || money - w.Money != bill.Cash) Bad("Leitung verstärken");
                        lines++;
                    }
                    if (Broken(w) is { } odd && (wrong += odd) != "") break;
                }
        }
        Check("Bezahlt wird genau, was vorher dasteht, auf allen Ebenen, mit Ausbau und Leitung", wrong == "" && bought > 100 && levels > 200 && lines > 50, wrong != "" ? wrong : $"{bought} Werke, {levels} Stufen, {lines} Leitungen");
        Check("Auf dem Land zahlt ein volles Lager spürbar mit", seen.Values.Min() >= 10 && seen[StationKind.Wind] >= 55 && seen[StationKind.Battery] >= 55 && seen.Values.Max() <= 65, string.Join(", ", seen.Select(e => $"{e.Key.Spec().Name} {e.Value} %")));
        {   // Teile helfen, wenn das Geld allein nicht reicht
            var w = AllLayers(1, 0); var b = w.Realm[Layer.Country]!; int cell = Free(b, StationKind.Battery); long cost = b.Quote(StationKind.Battery, cell).Cost;
            w.Money = cost - 1;
            Check("Ohne Teile fehlt ein Dollar", w.Do(CommandType.BoardBuild, cell, (int)StationKind.Battery) == 0 && w.Money == cost - 1);
            Stock(w, ItemType.Cell, 100);
            Check("Mit ein paar Zellen reicht es", w.Do(CommandType.BoardBuild, cell, (int)StationKind.Battery) == 1 && w.Money == 100 * 40 - 1 && w.Realm.Depot.CountOf(ItemType.Cell) == 0);
            StockAll(w); int lager = w.Realm.Depot.CountOf(ItemType.Steel); w.Money = 0;
            Check("Ein abgelehnter Kauf verbraucht keine Teile", w.Do(CommandType.BoardUpgrade, cell) == 0 && w.Realm.Depot.CountOf(ItemType.Steel) == lager);
        }
        {   // Rohr, Bauplan, Umbau und Rakete
            var w = AllLayers(2, 1_000_000_000_000); StockAll(w); var b = w.Realm[Layer.Country]!;
            bool Pays(PartBill bill, Func<int> act) { long money = w.Money, value = w.Realm.Depot.Value; return bill.Cash < bill.Cost && act() == 1 && money - w.Money == bill.Cash && value - w.Realm.Depot.Value == bill.Cost - bill.Cash; }
            int from = b.Places[0].Cell, to = Enumerable.Range(0, b.Map.Count).First(c => b.CanJoin(LineKind.Power, from, c));
            Check("Eine Leitung allein", Pays(w.Realm.PriceAfterParts(LineKind.Power, b.LineCost(LineKind.Power, from, to)), () => w.Do(CommandType.BoardJoin, from, to)));
            int well = Free(b, StationKind.GasWell); w.Do(CommandType.BoardBuild, well, (int)StationKind.GasWell);
            int gas = Enumerable.Range(0, b.Map.Count).First(c => b.Why(StationKind.Gas, c) == BuildLimit.None && b.Map.Distance(well, c) <= 600); w.Do(CommandType.BoardBuild, gas, (int)StationKind.Gas); StockAll(w);
            Check("Ein Rohr", Pays(w.Realm.PriceAfterParts(LineKind.Pipe, b.LineCost(LineKind.Pipe, well, gas)), () => w.Do(CommandType.BoardJoin, well, gas, c: 1 << 3)));
            foreach (var c in Enum.GetValues<Climate>()) b.Learned.Add(c);
            var place = b.Places.First(b.CanCopy); StockAll(w);
            Check("Ein Bauplan für einen ganzen Ort", Pays(w.Realm.PriceAfterParts(StationKind.Copy, b.CopyCost(place)), () => w.Do(CommandType.BoardCopy, place.Index)));
            int coal = Free(b, StationKind.Coal); w.Do(CommandType.BoardBuild, coal, (int)StationKind.Coal); foreach (var field in b.Map.Fields) if (field.Kind == Deposit.Coal) field.Left = 0; StockAll(w);
            var old = w.Realm.Depot.InsideOf(Layer.Country, coal)!.Sum();
            Check("Der Umbau zum Wärmespeicher", Pays(w.Realm.PriceAfterParts(StationKind.HeatStore, b.ConvertCost(b.StationAt(coal)!)), () => w.Do(CommandType.BoardAct, coal, (int)Realm.Act.Convert)) && w.Realm.Depot.InsideOf(Layer.Country, coal)!.Sum() > old);
            var planet = w.Realm[Layer.Planet]!; int port = Free(planet, StationKind.SpacePort); w.Do(CommandType.BoardBuild, port, (int)StationKind.SpacePort, c: 2); StockAll(w);
            Check("Ein Satellit", Pays(w.Realm.LaunchAfterParts(planet), () => w.Do(CommandType.BoardAct, port, (int)Realm.Act.Launch, c: 2)));
        }
    }

    static void NoProfit(Checker Check)
    {
        string wrong = ""; int built = 0, torn = 0, turned = 0, mixed = 0;
        void Bad(string s) { if (wrong.Length < 400) wrong += s + "; "; }
        foreach (int seed in Enumerable.Range(1, 6))
        {
            const long start = 1_000_000_000_000;
            var w = AllLayers(seed, start); StockAll(w); var r = new Random(seed);
            var paid = new Dictionary<(Layer, int), long>(); long rich = Wealth(w); int came = 0;
            for (int i = 0; i < 1_500; i++)
            {
                var b = w.Realm.Boards.ElementAt(r.Next(3)); int c = (int)b.Spec.Layer;
                b.CostPercent = r.Next(3) switch { 0 => 77, 1 => 100, _ => r.Next(77, 101) }; // treue Gruppen kommen und gehen
                if (r.Next(12) == 0) { var t = FreightRules.Parts[r.Next(4)]; int n = r.Next(t.Cap / 3); Stock(w, t.Item, n); rich += (long)n * t.Value; came++; }
                long money = w.Money; var s = b.Stations.Count > 0 ? b.Stations[r.Next(b.Stations.Count)] : null;
                switch (r.Next(6))
                {
                    case 0 or 1:
                        var k = (StationKind)r.Next(Stations.All.Count); int cell = r.Next(b.Map.Count); if (b.Why(k, cell) != BuildLimit.None || !k.Spec().Buildable) break;
                        if (w.Do(CommandType.BoardBuild, cell, (int)k, c: c) == 1) { built++; paid[(b.Spec.Layer, cell)] = money - w.Money; }
                        break;
                    case 2 or 3 when s != null:
                        if (w.Do(CommandType.BoardUpgrade, s.Cell, c: c) == 1) paid[(b.Spec.Layer, s.Cell)] += money - w.Money;
                        break;
                    case 4 when s?.Kind == StationKind.Coal:
                        foreach (var f in b.Map.Fields) if (f.Kind == Deposit.Coal) f.Left = 0;
                        if (w.Do(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert, c: c) == 1) { turned++; paid[(b.Spec.Layer, s.Cell)] += money - w.Money; }
                        break;
                    case 5 when s != null: Tear(b, s); break;
                }
                if (Wealth(w) > rich) { Bad($"Vermögen {Wealth(w)} über {rich}"); rich = Wealth(w); }
                rich = Wealth(w);
            }
            foreach (var b in w.Realm.Boards) while (b.Stations.Count > 0) Tear(b, b.Stations[0]);
            if (w.Money > start) Bad($"Am Ende {w.Money - start} $ mehr");
            if (Broken(w) is { } odd) Bad(odd);
            if (w.Realm.Depot.Save()!.Inside.Length != 0) Bad("Es steckt noch etwas in Werken, die es nicht mehr gibt");
            void Tear(Board b, Station s)
            {
                long worth = b.RefundOf(s), money = w.Money, value = w.Realm.Depot.Value; var said = w.Realm.RefundAfterParts(b, s); var inside = w.Realm.Depot.InsideOf(b.Spec.Layer, s.Cell)?.ToArray();
                var had = All.ToDictionary(t => t, w.Realm.Depot.CountOf);
                if (w.Do(CommandType.BoardRemove, s.Cell, c: (int)b.Spec.Layer) != 1) { Bad("Abriss geht nicht"); return; }
                torn++; long cash = w.Money - money, all = cash + w.Realm.Depot.Value - value;
                if (cash != said.Cash || All.Any(t => w.Realm.Depot.CountOf(t) - had[t] != said.Parts[(int)t])) Bad("Beim Abriss kommt etwas anderes als angekündigt");
                if (all > worth || cash < 0) Bad($"{s.Kind}: {all} zurück, wert {worth}");
                if (cash > paid[(b.Spec.Layer, s.Cell)]) Bad($"{s.Kind}: {cash} $ zurück, bezahlt {paid[(b.Spec.Layer, s.Cell)]} $");
                if (inside == null ? cash != worth : All.Any(t => said.Parts[(int)t] > inside[(int)t] / 2)) Bad($"{s.Kind}: falsche Hälfte");
                if (inside != null) mixed++;
                rich = Wealth(w); paid.Remove((b.Spec.Layer, s.Cell));
            }
        }
        Check("Bauen, ausbauen, umbauen und abreißen bringt nie Gewinn, weder in Geld noch in Teilen", wrong == "" && built > 300 && mixed > 200, wrong != "" ? wrong : $"{built} gebaut, {torn} abgerissen, {mixed} davon mit Teilen, {turned} umgebaut");
    }

    // ---- Spielstand, Reisen, Wiederholen ----

    static World Busy(out FreightYard f)
    {
        var w = Small(); f = Yard(w); w.Step();
        for (int i = 0; i < 20 * 100; i++) { if (i % 3 == 0) Give(w, f, ItemType.Steel, 1); if (i % 30 == 0) Give(w, f, ItemType.Blade, 1); if (i % 150 == 0) Give(w, f, ItemType.Generator, 1); if (i % 5 == 0) Give(w, f, ItemType.Cell, 1); w.Step(); }
        var b = w.Realm[Layer.Country]!;
        foreach (var k in new[] { StationKind.Battery, StationKind.Wind, StationKind.Coal }) w.Do(CommandType.BoardBuild, Free(b, k), (int)k);
        return w;
    }

    static void Saves(Checker Check)
    {
        var w = Busy(out var f); string? bad = null; int trips = 0, waits = 0;
        for (int i = 0; i < 40; i++)
        {
            for (int k = 0; k < 37; k++) { Give(w, f, ItemType.Steel, 1); if (k == 0) Give(w, f, ItemType.Generator, 1); w.Step(); }
            string json = SaveGame.Write(w); var l = SaveGame.Read(json); var y = l.FreightYards[0];
            if (SaveGame.Write(l) != json) bad ??= $"Tick {w.Tick}: Spielstand ändert sich beim Laden";
            if (y.Loaded != f.Loaded || y.Trip != f.Trip || Broken(l) is { }) bad ??= Broken(l) ?? "Zug steht woanders";
            if (f.Away) trips++; else if (f.Loaded > 0) waits++;
            var twin = SaveGame.Read(json); for (int k = 0; k < 300; k++) { l.Step(); twin.Step(); }
            if (l.Checksum() != twin.Checksum()) bad ??= "zweimal geladen, zwei Verläufe";
        }
        Check("Speichern und Laden mitten im Verladen und unterwegs", bad == null && trips > 5 && waits > 2, bad ?? $"{trips} Mal unterwegs, {waits} Mal beim Laden");
        {
            var l = SaveGame.Read(SaveGame.Write(w)); var a = w.Realm.Depot; var b = l.Realm.Depot; var board = l.Realm[Layer.Country]!;
            Check("Geladen läuft es genauso weiter", Same(w, l, 3_000));
            Check("Auch was in den Werken steckt, ist noch da", board.Stations.Count(s => b.InsideOf(Layer.Country, s.Cell) != null) == 3 && All.All(t => a.UsedOf(t) == b.UsedOf(t) && a.CameOf(t) == b.CameOf(t)));
            static bool Same(World a, World b, int ticks) { a = SaveGame.Read(SaveGame.Write(a)); for (int i = 0; i < ticks; i++) { a.Step(); b.Step(); } return a.Checksum() == b.Checksum(); }
        }
        {   // Kommen später Teile dazu, sind die Listen in alten Spielständen kürzer
            var node = JsonNode.Parse(SaveGame.Write(w))!; int keep = (int)ItemType.Cell + 1;
            void Cut(JsonNode n) { if (n is JsonArray a) { while (a.Count > keep) a.RemoveAt(a.Count - 1); a.Add(0); a.RemoveAt(a.Count - 1); } }
            Cut(node["Freight"]!["Yards"]![0]!["Trough"]!); Cut(node["Freight"]!["Depot"]!["Have"]!);
            var l = SaveGame.Read(node.ToJsonString()); Go(l, 40);
            Check("Kürzere Listen gehen auch", All.All(t => l.Realm.Depot.CountOf(t) >= w.Realm.Depot.CountOf(t)));
            var target = new int[4]; Depot.Fill([1, 2], target); var less = new int[1]; Depot.Fill([1, 2], less);
            Check("Und längere", target.SequenceEqual([1, 2, 0, 0]) && less[0] == 1);
        }
        Check("Ohne Bahnhof steht nichts davon im Spielstand", new World(64, 40, 1).ToData(true).Freight == null && Small().ToData(true).Freight == null);
        foreach (string v in new[] { "0.8", "0.9" })
        {
            var old = SaveGame.Read(OldSave(v)); Go(old, 200);
            Check($"Ein Spielstand aus {v} läuft weiter", old.FreightYards.Count == 0 && old.Realm.Depot.Value == 0 && Broken(old) == null);
        }
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); string json = SaveGame.Write(w); int freight = System.Text.Json.JsonSerializer.Serialize(w.ToData(false).Freight).Length;
            Check("Er bleibt klein", freight < 6_000, $"{freight} von {json.Length} Zeichen, {clock.ElapsedMilliseconds} ms");
        }
    }

    static void Travels(Checker Check)
    {
        var w = RegionTests.Open(); var f = Yard(w, 100, 60); Put<Plant>(w, EntityKind.Plant, 92, 58); Put<Pole>(w, EntityKind.Pole, 96, 59); Fuel(w); w.Step();
        // Öfen und Generatorwerk mit genug Erz stehen da, nur die Bänder zum Bahnhof ersetzt Work. Ohne sie käme nach dem Wegziehen nichts mehr
        void Works(World at)
        {
            at.Learn(Tech.Wind); for (int i = 0; i < 12; i++) at.CountBuilt(EntityKind.Turbine);
            for (int i = 0; i < 4; i++) { Put<Works>(at, i < 3 ? EntityKind.Furnace : EntityKind.GeneratorWorks, 90 + 4 * i, 40); Put<Pole>(at, EntityKind.Pole, 91 + 4 * i, 39); }
            Put<Plant>(at, EntityKind.Plant, 106, 37); Put<Pole>(at, EntityKind.Pole, 105, 40); Fuel(at); // auch ohne Strom liefe nichts weiter
            for (int i = 0; i < 11; i++) { int x = 88 + 3 * (i % 8), y = 46 + i / 8 * 3; at.PutOre(i < 8 ? ItemType.IronOre : ItemType.CopperOre, x, y, 2); Put<Miner>(at, EntityKind.Miner, x, y).OwnPower = true; }
        }
        Works(w);
        void Work(World at, FreightYard y, int minutes, int every) { for (int i = 0; i < minutes * 1200; i++) { if (i % every == 0) Give(at, y, ItemType.Steel, 1); if (i % 1200 == 0) { Give(at, y, ItemType.Generator, 1); Fuel(at); } at.Step(); } }
        Work(w, f, 24, 10); // zwei Stahl je Sekunde, ein Generator je Minute
        var d = w.Realm.Depot; double steel = d.PerMinute(0, ItemType.Steel), gens = d.PerMinute(0, ItemType.Generator);
        Check("Mitgeschrieben wird, was in zwanzig Minuten ankommt", steel is > 110 and < 130 && gens is > 0.8 and < 1.2, $"{steel:0} Stahl und {gens:0.0} Generatoren je Minute, {d.ValuePerMinute(0)} $");
        Give(w, f, ItemType.Steel, 9); int load = f.TroughOf(ItemType.Steel) + f.WagonOf(ItemType.Steel), have = d.CountOf(ItemType.Steel); int to = RegionTests.FreePlace(w);
        var n = RegionTests.Travel(w, to);
        Check("Das Lager reist mit, der Bahnhof bleibt", n.Realm.Depot == d && d.CountOf(ItemType.Steel) == have && n.FreightYards.Count == 0 && n.Bound.All(b => b == 0) && n.StateOf(EntityKind.Freight) == BuildState.Free);
        long came = d.CameOf(ItemType.Steel), big = d.CameOf(ItemType.Generator);
        for (int i = 0; i < 1200 * 10; i++) n.Step();
        Check("Die ruhende Region liefert im Schnitt weiter", Math.Abs(d.CameOf(ItemType.Steel) - came - steel * 10) <= 2 && Math.Abs(d.CameOf(ItemType.Generator) - big - gens * 10) <= 1, $"{d.CameOf(ItemType.Steel) - came} Stahl, {d.CameOf(ItemType.Generator) - big} Generatoren in zehn Minuten");
        var l = SaveGame.Read(SaveGame.Write(n)); for (int i = 0; i < 2_000; i++) { n.Step(); l.Step(); }
        Check("Auch nach dem Laden unterwegs", l.Checksum() == n.Checksum() && l.Realm.Depot.CountOf(ItemType.Steel) == d.CountOf(ItemType.Steel));
        var back = RegionTests.Travel(n, 0); var y = back.FreightYards[0];
        Check("Zu Hause steht der Zug, wie man ihn verlassen hat", y.TroughOf(ItemType.Steel) + y.WagonOf(ItemType.Steel) == load && Broken(back) == null, Broken(back) ?? "");
        came = d.CameOf(ItemType.Steel); int trains = y.Trains; long before = came;
        for (int i = 0; i < 1200 * 4; i++) { back.Step(); }
        Check("Hier zählt wieder nur, was wirklich fährt", d.CameOf(ItemType.Steel) - before == load, $"{d.CameOf(ItemType.Steel) - before} von {load}");

        // Ein volles Lager heißt nicht, dass die Fabrik nichts schafft
        w = RegionTests.Open(); f = Yard(w, 100, 60); Put<Plant>(w, EntityKind.Plant, 92, 58); Put<Pole>(w, EntityKind.Pole, 96, 59); Works(w); Fuel(w); w.Step(); Work(w, f, 12, 10); d = w.Realm.Depot; double was = d.PerMinute(0, ItemType.Steel);
        Stock(w, ItemType.Steel, w.DepotRoomFor(ItemType.Steel)); Work(w, f, 30, 10);
        Check("Ein volles Lager verdirbt den Schnitt nicht", d.CountOf(ItemType.Steel) == 6_000 && Math.Abs(d.PerMinute(0, ItemType.Steel) - was) < was / 5 + 1, $"{was:0}, nach dreißig vollen Minuten {d.PerMinute(0, ItemType.Steel):0}");
        n = RegionTests.Travel(w, RegionTests.FreePlace(w)); Go(n, 1200);
        Check("Auch von fern geht nichts über die Grenze", d.CountOf(ItemType.Steel) == 6_000 && Broken(n) == null);
        var use = new int[FreightRules.Items]; use[(int)ItemType.Steel] = 1_000; d.Use(use); Go(n, 1200);
        Check("Ist wieder Platz, kommt es nach", d.CountOf(ItemType.Steel) is > 5_050 and < 5_300, $"{d.CountOf(ItemType.Steel)}");

        // Abgerissen und weggezogen: dann kommt nichts mehr
        back = RegionTests.Travel(n, 0); back.Remove(102, 62); Check("Ohne Bahnhof gibt es keinen Schnitt", d.PerMinute(0, ItemType.Steel) == 0);
        n = RegionTests.Travel(back, RegionTests.FreePlace(back) is var p && back.Regions.IsIdle(n.Regions.Active) ? n.Regions.Active : p); came = d.CameOf(ItemType.Steel); Go(n, 2400);
        Check("Und von dort kommt nichts mehr", d.CameOf(ItemType.Steel) == came);

        // Zwei Regionen liefern zugleich
        var second = Put<FreightYard>(n, EntityKind.Freight, Spot(n).x, Spot(n).y); Give(n, second, ItemType.Steel, 5);
        Check("In der zweiten Region geht es genauso", n.Realm.Depot == d && second.TroughOf(ItemType.Steel) == 5 && Broken(n) == null);
        static (int x, int y) Spot(World w) { for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++) if (w.CanPlace(EntityKind.Freight, x, y)) return (x, y); throw new Exception("kein Platz"); }
    }

    static void Replays(Checker Check)
    {
        World Start() { var w = Busy(out _); w.Player.X = 38; w.Player.Y = 18; w.Log = new(); return w; }
        var w = Start(); var log = w.Log!; var sums = new List<ulong>(); var r = new Random(3); var b0 = w.Realm[Layer.Country]!;
        for (int t = 0; t < 5_000; t++)
        {
            var b = w.Realm[Layer.Country]!;
            if (r.Next(60) == 0) w.Do(CommandType.Plan, 30 + r.Next(25), 10 + r.Next(25), new[] { EntityKind.Freight, EntityKind.Belt, EntityKind.Pole }[r.Next(3)], (Dir)r.Next(4));
            if (r.Next(200) == 0) w.Do(CommandType.Remove, 30 + r.Next(25), 10 + r.Next(25));
            if (r.Next(50) == 0) { var k = (StationKind)r.Next(Stations.All.Count); w.Do(CommandType.BoardBuild, Math.Max(0, Free(b, k)), (int)k); }
            if (r.Next(80) == 0 && b.Stations.Count > 0) w.Do(r.Next(3) == 0 ? CommandType.BoardRemove : CommandType.BoardUpgrade, b.Stations[r.Next(b.Stations.Count)].Cell);
            w.Step();
            if (t % 100 == 0) sums.Add(w.Checksum());
        }
        var again = Start(); again.Log = null; int next = 0, apart = -1;
        for (int t = 0; t < 5_000 && apart < 0; t++)
        {
            while (next < log.Count && log[next].Tick == again.Tick) again.Do(log[next++]);
            again.Step(); if (t % 100 == 0 && again.Checksum() != sums[t / 100]) apart = t;
        }
        Check("Dieselben Befehle ergeben dasselbe Spiel", apart < 0 && next == log.Count && Broken(w) == null && w.Realm.Depot.UsedValue > 0, $"{log.Count} Befehle, {w.FreightYards.Count} Bahnhöfe, auseinander ab {apart}");
    }

    static void Building(Checker Check)
    {
        var w = Small(); w.BlueprintsFree = true; w.HireForTest(2); w.Player.X = 37; w.Player.Y = 22;
        long money = w.Money, spent = w.SpentOnBuildings; int planned = w.Do(CommandType.Plan, 40, 20, EntityKind.Freight);
        for (int i = 0; i < 2_000 && w.FreightYards.Count == 0; i++) w.Step();
        Check("Gebaut wird er wie alles andere", planned == 1 && w.FreightYards.Count == 1 && money - w.Money == 25_000 && w.SpentOnBuildings == spent + 25_000);
        for (int y = 0; y < 5; y++) w.TryPlace(EntityKind.Belt, 39, 20 + y, Dir.East);
        w.Do(CommandType.SaveBlueprint, 20 * w.Width + 39, 24 * w.Width + 44);
        int laid = w.Do(CommandType.PlaceBlueprint, 39, 30, c: 0);
        for (int i = 0; i < 4_000 && w.Orders.Count > 0; i++) w.Step();
        Check("Mit einem Bauplan geht er auch", w.Blueprints.Count == 1 && laid > 0 && w.FreightYards.Count == 2, $"{laid} Teile, {w.FreightYards.Count} Bahnhöfe");
        var f = w.FreightYards[0]; Give(w, f, ItemType.Steel, 80); Go(w, 20 * 200);
        var h = w.History;
        Check("Die Statistik zählt mit", h.TotalOf("teile.geliefert") == 80 * 50 && h.Read("teile.lager", 0)[^1] == 80 * 50 && h.TotalOf("teile.verbaut") == 0, $"{h.TotalOf("teile.geliefert")} $");
        Check("In die Bauleiste passt er", w.SetBar(6, EntityKind.Freight) && SaveGame.Read(SaveGame.Write(w)).Bar[6] == EntityKind.Freight);
    }
}
