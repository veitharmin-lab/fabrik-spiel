using Fabrik.Sim;

/// <summary>
/// Ganze Bereiche abreißen und die reine Luft um den Kurort. Hauptregel: Was vorher angezeigt wird, geschieht genau so, auf den Dollar.
/// Gerechnet wird in den Vorlagen des Testlabors, also in echten Fabriken, und mit ausgelosten Rechtecken.
/// </summary>
static class ClearingTests
{
    static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../testlabor/vorlagen/0.14"));
    static World Load(string name) => SaveGame.Read(File.ReadAllText(Path.Combine(Folder, name + ".json")));
    static World Copy(World w) => SaveGame.Read(SaveGame.Write(w));
    static void Go(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
    static int Area(World w, int x0, int y0, int x1, int y1) => w.Do(CommandType.RemoveArea, x0, y0, c: y1 * w.Width + x1);
    /// <summary>Wiese ohne alles, mit Geld und freien Bauplänen.</summary>
    static World Empty(int helpers = 0)
    {
        var w = new World(200, 120, 1) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        if (helpers > 0) w.HireForTest(helpers);
        return w;
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Air(Check); Money(Check); Orders(Check); Sight(Check); Consequences(Check);
    }

    // ---- Kurort ----

    static void Air(Action<string, bool, string> check)
    {
        // Rund um den Kurort jede Stelle im Abstand 30 bis 40 und 15 bis 25, für Kraftwerke mit 3 und 4 Feldern: gleich wie die alte Formel, und die Lücke zählt von Rand zu Rand
        int places = 0, wrong = 0;
        foreach (int r in new[] { 35, 21 })
            foreach (int size in new[] { 3, 4 })
            {
                var c = City.Square(100, 60); c.SmokeRadius = r;
                for (int y = c.Y - 45; y < c.Y + City.Cells + 45; y++)
                    for (int x = c.X - 45; x < c.X + City.Cells + 45; x++)
                    {
                        int gapX = Math.Max(c.X - (x + size), x - (c.X + City.Cells)), gapY = Math.Max(c.Y - (y + size), y - (c.Y + City.Cells));
                        places++; if (c.IsNear(x, y, size) != Math.Max(gapX, gapY) < r) wrong++;
                    }
                var z = c.CleanZone!.Value;
                if (z.X != c.X - r || z.Right != c.X + City.Cells + r || z.Y != c.Y - r || z.Bottom != c.Y + City.Cells + r) wrong++;
            }
        check("Kurort: die gezeigte Zone ist genau der geprüfte Abstand", wrong == 0, $"{places} Stellen");
        check("Andere Städte haben keine Zone", City.Square(10, 10).CleanZone == null, "");

        // Und dieselbe Antwort gibt die Stadt im laufenden Spiel, auch nach dem Rauchfilter
        var w = Load("windpark"); var spa = w.Cities.First(c => c.Type.CleanAirRadius > 0); w.Step();
        check("Kurort im Windpark: zu nahe Kraftwerke hindern ihn", spa.Sooty && w.Plants.Count(p => spa.IsNear(p.X, p.Y, p.Size)) == 2 && spa.SmokeRadius == 21, $"{w.Plants.Count(p => spa.IsNear(p.X, p.Y, p.Size))} zu nah");
        foreach (var p in w.Plants.Where(p => spa.IsNear(p.X, p.Y, p.Size)).ToArray()) w.Remove(p.X, p.Y);
        w.Step();
        check("Ohne sie ist die Luft rein", !spa.Sooty, "");
        string bad = "";
        foreach (var k in new[] { EntityKind.Plant, EntityKind.Plant2, EntityKind.OilPlant, EntityKind.MotorHall, EntityKind.Furnace, EntityKind.ElectricFurnace })
            foreach (int gap in new[] { 20, 21 })
            {
                var o = Empty(); foreach (var t in Enum.GetValues<Tech>()) o.Learn(t); o.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; var city = o.City; city.SmokeRadius = 21;
                if (!o.TryPlace(k, city.X - gap - World.SizeOf(k), city.Y, Dir.East)) { bad += $"{k} steht nicht "; continue; }
                o.Step();
                if (city.Sooty != (CleanAir.HasChimney(k) && gap < 21)) bad += $"{k} bei {gap} ";
            }
        check("Nur Kraftwerke mit Schornstein stören, Dieselgeneratorfarm und Öfen nicht", bad == "", bad);
    }

    // ---- Geld und Inhalt ----

    static void Money(Action<string, bool, string> check)
    {
        int rects = 0, parts = 0; var bad = new List<string>(); long most = 0, wet = 0;
        var kinds = new HashSet<EntityKind>(); static long Oil(World w) => w.PipeNets.Where(n => n.Fluid != Fluid.Water).Sum(n => n.Grams);
        foreach (string name in new[] { "windpark", "stadt", "oel", "solar", "finale", "band", "ufer", "trocken" })
        {
            var all = Load(name); Go(all, 40); string save = SaveGame.Write(all); var dice = new Random(7);
            for (int i = 0; i < 16; i++)
            {
                var w = SaveGame.Read(save); w.HireForTest(4);
                var near = w.Miners.Concat<Entity>(w.Plants).Concat(w.Poles).Concat(w.Pipes).Concat(w.Modules).Concat(w.Belts).ToList(); var mid = near[dice.Next(near.Count)];
                (w.Player.X, w.Player.Y) = (mid.X + 0.5, mid.Y + 0.5);
                int x0 = Math.Clamp(mid.X + dice.Next(-20, 21), 0, w.Width - 1), y0 = Math.Clamp(mid.Y + dice.Next(-20, 21), 0, w.Height - 1), x1 = Math.Clamp(mid.X + dice.Next(-20, 21), 0, w.Width - 1), y1 = Math.Clamp(mid.Y + dice.Next(-20, 21), 0, w.Height - 1);
                var single = Copy(w); var now = w.ClearingOf(x0, y0, x1, y1);
                if (now.Count == 0) continue;
                rects++; parts += now.Count; most = Math.Max(most, now.Money);
                string where = $"{name} {x0},{y0} bis {x1},{y1}: ";
                long money = w.Money; var pieces = Enum.GetValues<EntityKind>().Where(World.NeedsPiece).ToDictionary(k => k, w.PiecesOf);
                int cities = w.Cities.Count, built = Count(w); long oil = Oil(w), stored = w.Stored, flows = now.Fluids.Values.Sum(); wet = Math.Max(wet, flows);
                w.Clear(now, all: true);
                if (stored - w.Stored != now.Stored) bad.Add(where + $"Speicher {now.Stored} angezeigt, {stored - w.Stored} weg");
                if (Math.Abs(oil - Oil(w) - flows) > 1000 + now.Parts.Count) bad.Add(where + $"{flows} g Öl angezeigt, {oil - Oil(w)} g ausgelaufen"); kinds.UnionWith(now.Kinds.Keys); // gerundet wird je Rohr
                if (w.Money - money != now.Money) bad.Add(where + $"angezeigt {now.Money}, gekommen {w.Money - money}");
                foreach (var (k, n) in pieces) if (w.PiecesOf(k) - n != now.Pieces.GetValueOrDefault(k)) bad.Add(where + $"{k} {n} {w.PiecesOf(k)}");
                if (Count(w) != built - now.Parts.Count || w.Cities.Count != cities) bad.Add(where + "es fehlt mehr oder weniger als angezeigt");
                if (w.ClearingOf(x0, y0, x1, y1).Count != 0) bad.Add(where + "etwas blieb stehen");
                // Stück für Stück abgerissen kommt dasselbe heraus
                foreach (var o in single.ClearingOf(x0, y0, x1, y1).Plans) single.Do(CommandType.Cancel, o.X, o.Y);
                foreach (var e in now.Parts) single.Clear(Only(single, e), all: true);
                if (now.Plans.Count == 0 && (single.Money != w.Money || Count(single) != Count(w) || single.PipeNets.Count != w.PipeNets.Count)) bad.Add(where + $"einzeln {single.Money} statt {w.Money}");
                Go(w, 100); var back = Copy(w);
                if (SaveGame.Write(back) != SaveGame.Write(w)) bad.Add(where + "Spielstand danach lädt anders");
            }
        }
        check("Flächenabriss bringt genau, was angezeigt war", rects > 50 && wet > 1_000_000 && bad.Count == 0, bad.Count == 0 ? $"{rects} Rechtecke, {parts} Teile, höchstens {most:N0} $ und {wet / 1000:N0} kg Öl, {kinds.Count} Arten" : string.Join("; ", bad.Take(4)));

        var s = Empty(); // die Staffel: jedes weitere Kraftwerk war teurer
        long start = s.Money;
        for (int i = 0; i < 6; i++) s.TryPlace(EntityKind.Plant, 20 + i * 4, 20, Dir.East);
        for (int i = 0; i < 10; i++) { s.TryPlace(EntityKind.Belt, 20 + i, 25, Dir.East); s.TryPlace(EntityKind.Cable, 20 + i, 25, Dir.East); }
        (s.Player.X, s.Player.Y) = (30, 22);
        var six = s.ClearingOf(18, 18, 45, 27);
        check("Sechs Kraftwerke geben zurück, was sie gekostet haben, nicht sechsmal den letzten Preis", six.Money == start - s.Money && six.Money < 6 * s.RefundOf(EntityKind.Plant) + 200 && six.Kinds[EntityKind.Plant] == 6 && six.Kinds[EntityKind.Cable] == 10, $"{six.Money} $, letzter Preis {s.RefundOf(EntityKind.Plant)} $");

        // Wasser: Pumpen, Druckstation und Rohre. Die erste Grundwasserpumpe war umsonst und bringt auch nichts, Wasser zählt nicht als Verlust
        var lake = Load("ufer"); foreach (var t in Enum.GetValues<Tech>()) lake.Learn(t);
        var bank = (from y in Enumerable.Range(20, lake.Height - 60) from x in Enumerable.Range(20, lake.Width - 60) where lake.Fits(EntityKind.ShorePump, x, y) && Enumerable.Range(2, 30).All(i => lake.Fits(EntityKind.Mill, x + i, y - 1)) select (x, y)).First();
        start = lake.Money; int px = bank.x, py = bank.y; bool all4 = lake.TryPlace(EntityKind.ShorePump, px, py, Dir.East);
        for (int i = 2; i < 12; i++) all4 &= lake.TryPlace(EntityKind.Pipe, px + i, py + 1, Dir.East);
        all4 &= lake.TryPlace(EntityKind.Booster, px + 12, py, Dir.East); for (int i = 0; i < 3; i++) all4 &= lake.TryPlace(EntityKind.WellPump, px + 14 + 2 * i, py, Dir.East);
        Go(lake, 400); long spent = start - lake.Money, rest = lake.Money; (lake.Player.X, lake.Player.Y) = (px + 10, py + 1); var pumps = lake.ClearingOf(px, py, px + 20, py + 1); var sorts = pumps.Kinds;
        check("Pumpen, Rohre und Druckstation bringen zurück, was sie gekostet haben", all4 && pumps.Money == spent && lake.PipeNets.Any(n => n.Fluid == Fluid.Water && n.Grams > 0) && pumps.Fluids.Count == 0 && sorts[EntityKind.WellPump] == 3 && sorts[EntityKind.ShorePump] == 1 && sorts[EntityKind.Booster] == 1 && sorts[EntityKind.Pipe] == 10, $"{pumps.Money} $ von {spent} $");
        lake.Clear(pumps, all: true); check("Und die Kasse stimmt danach", lake.Money == rest + pumps.Money && lake.WaterPumps.Count == 0 && lake.Boosters.Count == 0, $"{lake.Money - rest} $");
        check("Von allen Ecken aus gezogen ist es dasselbe", new[] { s.ClearingOf(45, 27, 18, 18), s.ClearingOf(18, 27, 45, 18), s.ClearingOf(45, 18, 18, 27) }.All(c => c.Money == six.Money && c.Count == six.Count && c.X == six.X && c.Y == six.Y), "");
        check("Ein Zipfel genügt, und jedes Gebäude zählt einmal", s.ClearingOf(22, 22, 24, 23) is { Count: 2 } two && two.Parts.All(p => p is Plant), "");
    }

    static Clearing Only(World w, Entity e)
    {
        var c = new Clearing(e.X, e.Y, 1, 1);
        c.Parts.Add(e.Kind switch { EntityKind.Cable => w.CableAt(e.X, e.Y)!, EntityKind.Pipe => w.PipeAt(e.X, e.Y)!, _ => w.At(e.X, e.Y)! });
        return c;
    }
    static int Count(World w) { int n = 0; for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++) foreach (var e in new[] { w.At(x, y), w.CableAt(x, y), w.PipeAt(x, y) }) if (e != null && e.X == x && e.Y == y) n++; return n; }

    // ---- Aufträge ----

    static void Orders(Action<string, bool, string> check)
    {
        var w = Empty(); (w.Player.X, w.Player.Y) = (30.5, 30.5); long start = w.Money;
        for (int x = 20; x < 42; x++) w.TryPlace(EntityKind.Belt, x, 30, Dir.East);
        w.Do(CommandType.Plan, 40, 30, EntityKind.Belt, Dir.West);      // nur gedreht
        w.Do(CommandType.Plan, 38, 33, EntityKind.Plant, Dir.East);     // geplant und bezahlt
        w.Do(CommandType.Plan, 22, 33, EntityKind.Plant, Dir.East);
        int orders = w.Orders.Count; var c = w.ClearingOf(20, 28, 41, 36);
        check("Geplantes zählt mit, und was es gekostet hat, kommt zurück", orders == 3 && c.Plans.Count == 2 && c.Parts.Count == 22 && c.Money == start - w.Money, $"{c.Plans.Count} geplant, {c.Parts.Count} gebaut, {c.Money} $ von {start - w.Money} $");
        long before = w.Money, plans = w.ClearingOf(38, 33, 40, 35).Money + w.RefundOf(EntityKind.Belt) * 0;
        int n = Area(w, 20, 28, 41, 36);
        int gone = 22 - w.Belts.Count;
        check("In Reichweite ist es sofort weg, der Rest vorgemerkt, Geplantes gestrichen", n == 24 && gone is > 6 and < 12 && w.Orders.Count == 22 - gone && w.Orders.All(o => o.Type == OrderType.Remove && o.Site > 0 && o.Site == w.Orders[0].Site), $"{gone} sofort, {w.Orders.Count} vorgemerkt");
        var again = w.ClearingOf(20, 28, 41, 36);
        check("Vorgemerktes wird nicht noch einmal gezählt", again.Count == 0 && again.Money == 0 && again.Marked == 22 - gone && Area(w, 20, 28, 41, 36) == 0, $"{again.Marked} vorgemerkt");
        var back = Copy(w);
        w.Do(CommandType.Cancel, 20, 30);
        check("Ein Klick nimmt den ganzen Abriss zurück", w.Orders.Count == 0 && w.Belts.Count == 22 - gone, $"{w.Orders.Count} {w.Belts.Count}");
        back.HireForTest(1); Go(back, 20 * 60);
        check("Der Gehilfe räumt den Rest, und am Ende stimmt die Kasse", back.Belts.Count == 0 && back.Orders.Count == 0 && back.Money == start, $"{back.Belts.Count} Bänder, {back.Money - start} $");

        // Ein hingelegter Bauplan: Nur was im Rechteck liegt, wird gestrichen, und Unbezahltes bringt nichts
        var b = Empty(); (b.Player.X, b.Player.Y) = (30.5, 30.5);
        for (int x = 60; x < 70; x++) b.TryPlace(EntityKind.Belt, x, 30, Dir.East);
        int nr = b.Do(CommandType.SaveBlueprint, 30 * b.Width + 60, 30 * b.Width + 69); int laid = b.Do(CommandType.PlaceBlueprint, 36, 36, c: nr - 1); long had = b.Money;
        var half = b.ClearingOf(36, 36, 40, 36); int took = Area(b, 36, 36, 40, 36);
        check("Aus einem Bauplan verschwindet nur das Markierte, ohne Geld", laid == 10 && half.Money == 0 && took == 5 && b.Orders.Count == 5 && b.Money == had, $"{laid} gelegt, {b.Orders.Count} übrig, {half.Money} $");

        // Ecken daneben, Unsinn und die größte Fläche
        var e = Empty(); var bad = new List<string>();
        foreach (var (x0, y0, corner) in new[] { (-1, 0, 5), (0, -1, 5), (0, 0, -1), (0, 0, e.Width * e.Height), (e.Width, 0, 5), (int.MaxValue, int.MaxValue, int.MaxValue), (int.MinValue, 3, int.MinValue) }) if (e.Do(CommandType.RemoveArea, x0, y0, c: corner) != 0) bad.Add($"{x0} {y0} {corner}");
        var wide = e.ClearingOf(0, 0, e.Width - 1, e.Height - 1);
        check("Unsinnige Ecken tun nichts, und größer als ein Bauplan wird es nie", bad.Count == 0 && wide.Width == BlueprintRules.MaxSide && wide.Height == BlueprintRules.MaxSide && Area(e, 0, 0, e.Width - 1, e.Height - 1) == 0, string.Join(", ", bad));
    }

    // ---- Sicht ----

    static void Sight(Action<string, bool, string> check)
    {
        var w = Empty(2); (w.Player.X, w.Player.Y) = (30.5, 30.5);
        for (int x = 20; x < 80; x++) w.TryPlace(EntityKind.Belt, x, 30, Dir.East);
        var c = w.ClearingOf(20, 30, 79, 30); int seen = c.Parts.Count;
        check("Gezählt wird nur, was in Sicht ist", seen == 31 && c.Hidden == 29, $"{seen} in Sicht, {c.Hidden} nicht");
        Area(w, 20, 30, 79, 30);
        (w.Player.X, w.Player.Y) = (110.5, 90.5); Go(w, 20 * 60); // weit weg
        check("Die Gehilfen räumen allein zu Ende, aber nichts, was beim Markieren außer Sicht war", w.Belts.Count == 29 && w.Belts.All(b => b.X > 50) && w.Orders.Count == 0, $"{w.Belts.Count} stehen noch");
        var city = Empty(); (city.Player.X, city.Player.Y) = (city.City.X - 2, city.City.Y);
        check("Eine Stadt reißt niemand ab", city.ClearingOf(city.City.X - 1, city.City.Y - 1, city.City.X + 8, city.City.Y + 8).Count == 0 && Area(city, city.City.X - 1, city.City.Y - 1, city.City.X + 8, city.City.Y + 8) == 0 && city.Cities.Count == 1, "");
    }

    // ---- Folgen ----

    static void Consequences(Action<string, bool, string> check)
    {
        var w = Load("stadt"); Go(w, 200); string save = SaveGame.Write(w);
        static ClearingOutlook At(World of, Entity e, int seconds = ClearingOutlook.Seconds) { (of.Player.X, of.Player.Y) = (e.X + 1, e.Y + 1); return ClearingOutlook.Of(SaveGame.Write(of), e.X, e.Y, e.X, e.Y, Until(seconds)); }
        static Func<bool> Until(int reached) { int s = 0; return () => ++s >= reached; } // gefragt wird ab der ersten Sekunde, für die etwas feststeht
        ulong sum = w.Checksum();
        var lit = w.Cities.First(c => c.SuppliedKw > 0);
        var plant = w.Plants.OrderByDescending(p => p.LoadKw).First(); var o = At(SaveGame.Read(save), plant, 120);
        check("Ohne das stärkste Kraftwerk fehlt einer Stadt Strom", o.Cities.Count > 0 && o.Cities[0].LackKw > 0, string.Join(", ", o.Cities.Select(c => $"{w.Cities[c.City].Name} {c.LackKw} kW")) + $", Verträge {o.Deals.Count}, Maschinen {o.Idle}");
        check("Die echte Welt merkt von der Vorschau nichts", w.Checksum() == sum, "");
        // Ein loses Stück Band: zehn Minuten weit keine falsche Warnung, auch wenn es Nacht wird, Wind weht und Verträge laufen
        var loose = new[] { "stadt", "windpark", "oel", "bonus", "speicher", "land" }.AsParallel().Select(name =>
        {
            var free = Load(name); Go(free, 200); int fx = 0, fy = 0;
            for (int y = 2; y < free.Height - 2 && fx == 0; y++) for (int x = 2; x < free.Width - 2; x++) if (free.Fits(EntityKind.Belt, x, y) && free.Fits(EntityKind.Belt, x + 1, y) && free.At(x - 1, y) == null && free.At(x + 2, y) == null) { (fx, fy) = (x, y); break; }
            free.TryPlace(EntityKind.Belt, fx, fy, Dir.East); var none = At(free, free.At(fx, fy)!);
            return (bad: none.Any || none.Reached != ClearingOutlook.Seconds, text: $"{name} {none.Cities.Count} {none.Deals.Count} {none.Idle} {none.Slow} {none.ExportKw} {none.Reached}");
        }).ToList();
        check("Ein loses Stück Band reißt man ohne Folgen ab", loose.All(l => !l.bad), string.Join(", ", loose.Where(l => l.bad).Select(l => l.text)));

        // Hinter einer Batterie fällt es erst später auf, und die Vorschau sagt auch, wann
        var late = Load("speicher"); Go(late, 400); foreach (var b in late.Batteries) b.Stored = BatteryRules.Capacity * 3 / 10;
        late.Step(); var then = At(late, late.Plants[0]);
        check("Was eine Batterie noch eine Weile versorgt, wird trotzdem genannt, mit der Zeit bis dahin", late.Batteries.Count > 0 && then.Cities.Any(c => c.From is > 60 and < 590), $"{late.Batteries.Count} Batterien, {string.Join(", ", then.Cities.Select(c => $"{c.LackKw} kW ab {c.From} s"))}");

        // Ohne die Pumpe geht dem Kraftwerk das Wasser aus, und das trifft die Stadt dahinter
        var wet = Load("stadt"); Go(wet, 400); var pump = wet.WaterPumps.MaxBy(p => p.Grams)!; var dry = Copy(wet); var thirst = At(wet, pump, 60);
        dry.Remove(pump.X, pump.Y); Go(wet, 60 * World.TicksPerSecond); Go(dry, 60 * World.TicksPerSecond); int less = wet.Cities.Sum(c => c.SuppliedKw) - dry.Cities.Sum(c => c.SuppliedKw);
        check("Ohne die Wasserpumpe steht da, welcher Stadt Strom fehlt", less > 0 && thirst.Cities.Count == 1 && Math.Abs(thirst.Cities[0].LackKw - less) <= less / 5, $"{string.Join(", ", thirst.Cities.Select(c => $"{c.LackKw} kW ab {c.From} s"))}, in echt {less} kW");

        // Was ohne den Abriss genauso fehlt, nur etwas früher oder später, liegt nicht an ihm. Die drei Fälle fand die Gegenprüfung, sie warnten vorher alle
        string Said(ClearingOutlook o) => $"{string.Join(", ", o.Cities.Select(c => $"{c.LackKw} kW ab {c.From} s"))}, {o.Deals.Count} Verträge, {o.Reached} s";
        var land = SaveGame.Read(StandTests.Text("kurort-dunkel")); var soon = At(land, land.At(319, 144)!);
        check("Dem Kurort geht ohnehin die Kohle aus: Elf Sekunden früher sind keine Folge", land.At(319, 144) is Plant && soon is { Cities.Count: 0, Deals.Count: 0, Reached: ClearingOutlook.Seconds }, Said(soon));
        var town = Load("stadt"); Go(town, 200); var shift = At(town, town.At(302, 309)!);
        check("Fällt der Strom ohnehin immer wieder aus, zählt nicht, dass es zu anderen Zeiten geschieht", town.At(302, 309) is Pole && shift is { Cities.Count: 0, Reached: ClearingOutlook.Seconds }, Said(shift));
        var doomed = Load("bonus"); doomed.Remove(323, 347); Go(doomed, 2 * World.TicksPerSecond); var lost = At(doomed, doomed.At(326, 345)!);
        check("Ein Vertrag, der auch so scheitert, steht nicht da", doomed.At(326, 345) is Miner && doomed.At(323, 347) == null && lost is { Deals.Count: 0, Reached: ClearingOutlook.Seconds }, Said(lost));

        check("Dort wird es ohnehin dunkel, und das weiß die Vorschau auch. Wer schon jetzt im Dunkeln sitzt, zählt dafür nicht", soon is { Any: false, Anyway: true } && !shift.Anyway, $"{soon.Any} {soon.Anyway}, {shift.Anyway}");
        // Die Regel selbst, Sekunde für Sekunde: so viel fehlt einer Stadt mit 100 MW Bedarf mit dem Abriss, und so viel ohne ihn
        static ClearingOutlook.Toll Sum(int seconds, Func<int, int> with, Func<int, int> without)
        {
            var t = new ClearingOutlook.Toll(); const int least = 2000;
            for (int s = 0; s < seconds; s++) { int has = with(s), had = without(s); t.Add(has - had, has - had > least ? has - had : 0, s, (has > least ? 1 : 0) - (had > least ? 1 : 0), least); }
            return t;
        }
        var fades = Sum(600, s => s < 60 ? 12_000 - s * 160 : 0, _ => 0);
        check("Auch ein Ausfall, der stark beginnt und nach einer Minute abgeklungen ist, steht da", fades is { Counts: true, From: 0, Usual: > 6000 and < 8000 }, $"{fades.Counts} {fades.Usual} kW ab {fades.From} s");
        var early = Sum(600, s => s >= 56 ? 100_000 : 0, s => s >= 100 ? 100_000 : 0);
        check("Kommt derselbe Ausfall nur 44 Sekunden früher, steht er nicht da", !early.Counts, $"{early.Usual} kW");
        var sways = Sum(600, s => 50_000 + (s / 40 % 2 == 0 ? 3000 : 0), s => 50_000 + (s / 40 % 2 == 0 ? 0 : 3000));
        check("Schwankt ein Mangel, den es ohnehin gibt, steht er nicht da", !sways.Counts, $"{sways.Usual} kW");
        var spike = Sum(600, s => s is >= 200 and < 205 ? 19_000 : 3000, _ => 0);
        check("Fünf Sekunden mit 19 MW machen aus 3 MW keine 19", spike is { Counts: true, Usual: 3000 }, $"{spike.Usual} kW");

        // Die Fernleitung: das Umspannwerk weg, und sie ist unterbrochen. Läuft gerade der letzte Auftrag, fehlt dem Land der Strom, und der Tag fängt neu an
        var far = Load("land"); Go(far, 200); var cut = At(far, far.Station!, 20);
        check("Ohne das Umspannwerk ist die Fernleitung unterbrochen", cut is { LineCut: true, FinaleLost: false, Any: true }, $"{cut.LineCut} {cut.ExportKw}");
        far = RegionTests.Open(); far.FinaleDone = false; Go(far, 90 * World.TicksPerSecond); var again = At(far, far.Station!, 30);
        check("Und der Tag ohne Ausfall beginnt von vorn", far.ExportKw > 0 && far.FinaleClean > 31 * World.TicksPerSecond && again is { LineCut: true, FinaleLost: true, ExportKw: > 0 }, $"{far.FinaleClean} Ticks geschafft, {far.ExportKw} kW hinaus, {again.ExportKw} weniger");

        // Jeder Mast einzeln: Was die Vorschau sagt, tritt in der echten Welt ein
        var park = Load("windpark"); Go(park, 200); string before = SaveGame.Write(park); int hits = 0, wrong = 0, tried = 0, slower = 0;
        var same = SaveGame.Read(before); Go(same, 60 * World.TicksPerSecond + 1); var usual = same.Users().ToDictionary(u => (u.User.Kind, u.User.X, u.User.Y), u => u.Power);
        var alone = park.WaterPumps.Select(w => park.Poles.Where(p => p.DistanceTo(w) <= park.PoleReach).ToList()).Where(l => l.Count == 1).Select(l => l[0]).Distinct().Take(2); // ohne Strom fördert eine Pumpe nur noch langsamer
        foreach (var p in park.Poles.Where((_, i) => i % Math.Max(1, park.Poles.Count / 5) == 0).Concat(alone))
        {
            var real = SaveGame.Read(before); (real.Player.X, real.Player.Y) = (p.X + 1, p.Y + 1); var say = At(real, p, 60);
            real.Step(); var on = real.Users().Where(u => u.Power > 0).Select(u => (u.User.Kind, u.User.X, u.User.Y)).ToHashSet();
            Area(real, p.X, p.Y, p.X, p.Y); Go(real, say.Reached * World.TicksPerSecond);
            int off = real.Users().Count(u => u.Power < u.Least && on.Contains((u.User.Kind, u.User.X, u.User.Y)));
            int dull = real.Users().Count(u => u.Power >= u.Least && u.Power * 4 < usual[(u.User.Kind, u.User.X, u.User.Y)] * 3);
            tried++; slower += dull; if (off + dull > 0) hits++; if (off != say.Idle || dull != say.Slow) wrong++;
        }
        check("Ohne einen Mast steht still oder läuft langsamer, was die Vorschau sagt", tried >= 4 && hits > 0 && slower > 0 && wrong == 0, $"{tried} Masten, {hits} mit Folgen, {slower} langsamer, {wrong} falsch");

        var deal = Load("bonus"); Go(deal, 200); int with = deal.Cities.ToList().FindIndex(c => c.Contract is { Failing: false });
        if (with < 0) { check("Vertrag in der Vorlage", false, "keiner"); return; }
        var cable = deal.Cables.Where(c => c.LoadKw > 0).MinBy(c => Math.Abs(c.X - deal.Cities[with].X) + Math.Abs(c.Y - deal.Cities[with].Y))!;
        (deal.Player.X, deal.Player.Y) = (cable.X + 1, cable.Y + 1);
        var broke = ClearingOutlook.Of(SaveGame.Write(deal), cable.X - 15, cable.Y - 15, cable.X + 15, cable.Y + 15, Until(60));
        check("Ohne Kabel fällt der Vertrag aus, mit der Strafe je Minute", broke.Deals.Any(d => d.City == with && d.Fine == deal.Cities[with].Contract!.Fine && d.Fine > 0), string.Join(", ", broke.Deals.Select(d => $"{deal.Cities[d.City].Name} {d.Fine} $")) + $" Städte {broke.Cities.Count}");
        int calls = 0; var quick = ClearingOutlook.Of(SaveGame.Write(deal), cable.X - 15, cable.Y - 15, cable.X + 15, cable.Y + 15, () => { calls++; return true; });
        check("Auch mit wenig Geduld kommt eine Antwort", calls == 1 && quick.Cities.Count > 0 && quick.Reached == 1, $"{calls} Mal gefragt, {quick.Cities.Count} Städte");
    }
}
