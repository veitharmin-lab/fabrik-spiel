using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>
/// Teil "windmix": Wind im Zusammenspiel. Zwei getrennte Netze dürfen sich nicht beeinflussen, alte Spielstände laufen mit Wind weiter,
/// die Fertigung überlebt jede Drehung im Bauplan, und Abriss mitten im Bau verschenkt und verliert nichts.
/// </summary>
static class WindMixTests
{
    static void Learn(World w) { foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace }) w.Learn(t); }

    public static void Run(Action<string, bool, string> check, int count)
    {
        Apart(check, count);
        OldSaves(check);
        TurnedChain(check);
        TornDown(check);
        BatteryBooks(check, count);
        Damaged(check);
    }

    // ---- Zwei getrennte Netze ----

    /// <summary>Eine Stadt links, eine rechts, dazwischen genug Platz, dass sich auch der Wind nicht trifft.</summary>
    static World Meadow(int seed)
    {
        var r = new Random(seed);
        City Town(int x) => City.Square(x, 30, CityPlans.Of(0, 1) with { GoalKw = r.Next(4, 40) * 1000 });
        var map = new MapData(150, 70, seed, Biomes.Meadow) { Start = (74, 66) };
        var w = new World(150, 70, seed, map, [Town(28), Town(112)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, LabsFree = true };
        Learn(w);
        foreach (var c in w.Cities) { c.SetSteps(r.Next(1, c.MaxSteps)); c.Offered = true; }
        if (seed % 5 == 0) w.Do(CommandType.SetLabs, (int)LabMode.First); // Labore vor den Städten
        return w;
    }

    /// <summary>Zufällige Quellen und Verbraucher rund um eine Stadt, alle an einer Leitung oder direkt daneben.</summary>
    static void Fill(World w, int city, int seed, bool wind)
    {
        var r = new Random(seed * 2 + city); var c = w.Cities[city]; int left = c.X - 26, right = c.X + 32;
        for (int x = left; x < c.X; x++) w.TryPlace(EntityKind.Cable, x, c.Y + 3, Dir.East);
        for (int x = c.X + c.Layout.Width; x <= right; x++) w.TryPlace(EntityKind.Cable, x, c.Y + 3, Dir.East);
        int n = r.Next(3, 14); var extra = new Random(seed * 2 + city + 1); // Labore mit eigenem Zufall, sonst entstünden andere Netze
        for (int i = 0; i < n; i++)
        {
            var k = r.Next(wind ? 6 : 2) switch { 0 => EntityKind.Plant, 1 => EntityKind.Plant2, 2 or 3 => EntityKind.Turbine, 4 => EntityKind.Turbine2, _ => EntityKind.Battery };
            int size = World.SizeOf(k), x = r.Next(left, right - size), up = r.Next(1, 9); bool above = r.Next(2) == 0;
            int y = above ? c.Y + 3 - up - size : c.Y + 3 + 1 + up;
            if (World.NeedsPiece(k)) w.GivePieces(k, 1);
            if (!w.TryPlace(k, x, y, above ? Dir.South : Dir.North)) continue;
            for (int cy = above ? y + size : y - 1; cy != c.Y + 3; cy += above ? 1 : -1) w.TryPlace(EntityKind.Cable, x + 1, cy, Dir.East);
            if (r.Next(3) == 0) w.TryPlace(EntityKind.Pole, x + size, above ? y - 1 : y + size, Dir.East);
            if (r.Next(3) == 0) w.TryPlace(EntityKind.Furnace, x + size + 1, above ? y - 3 : y + size + 1, Dir.East);
            if (r.Next(4) == 0) w.TryPlace(EntityKind.ElectricFurnace, x + size + 1, above ? y - 6 : y + size + 4, Dir.East);
            if (extra.Next(3) == 0) w.TryPlace(EntityKind.Lab, x + size + 1, above ? y : y + size - 3, Dir.East);
        }
    }

    /// <summary>Alles, was der Spieler von einer Seite sieht. Wie sich mehrere Kraftwerke die Arbeit teilen, darf sich dabei ändern, das merkt niemand.</summary>
    static string Side(World w, int city, bool words)
    {
        var c = w.Cities[city]; bool Here(Entity e) => e.X < 75 == (city == 0);
        string s = $"{c.Steps} Schritte, {c.SuppliedKw} von {c.DemandKw} kW, {c.Limit}, Wind {c.OnWind}, Vertrag {c.Contract?.SuppliedKw} von {c.Contract?.Kw}, {(c.Offer is { } o ? $"Angebot {o.Kw} passt {o.Fits} {o.Calm}" : "kein Angebot")}, Vertrauen {c.Trust}"
            + $" | Wind {w.Turbines.Where(Here).Sum(t => t.LoadKw)} von {w.Turbines.Where(Here).Sum(t => t.AvailableKw)} | {string.Join(" ", w.Factories.Where(Here).Select(f => f.Power))}"
            + $" | Labore {string.Join(" ", w.Labs.Where(Here).Select(l => l.Power))} | laden {string.Join(" ", w.Batteries.Where(Here).Select(b => b.ChargeKw))}";
        return words ? s + " | " + string.Join(" ", w.Plants.Where(Here).Select(p => p.LimitNow)) : s;
    }

    static void Apart(Action<string, bool, string> check, int count)
    {
        var numbers = new ConcurrentBag<string>(); var words = new ConcurrentDictionary<string, int>(); long same = 0, deals = 0, calm = 0, charged = 0, studied = 0;
        Parallel.For(1, count + 1, seed =>
        {
            bool windA = seed % 4 != 3, windB = seed % 4 == 1; // auch Wind neben reiner Kohle
            var both = Meadow(seed); Fill(both, 0, seed, windA); Fill(both, 1, seed, windB);
            var onlyA = Meadow(seed); Fill(onlyA, 0, seed, windA);
            var onlyB = Meadow(seed); Fill(onlyB, 1, seed, windB);
            foreach (var w in new[] { both, onlyA, onlyB }) w.JumpTo(seed * 1777L / 100 * 100);
            bool counts = true, says = true;
            for (int t = 0; t < 14_000 && counts; t++)
            {
                foreach (var w in new[] { both, onlyA, onlyB })
                {
                    foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } // knappe Kohle verteilt sich nach Zufall und machte den Vergleich unscharf
                    if (t % 500 == 77) for (int i = 0; i < 2; i++) if (w.TrySign(i) && w == both) Interlocked.Increment(ref deals);
                    if (t == 9000) for (int i = 0; i < 2; i++) w.TryCancel(i);
                    w.Step();
                }
                if (WindRules.IsCalm(both.WindPercent)) Interlocked.Increment(ref calm);
                if (both.ChargeKw > 0) Interlocked.Increment(ref charged);
                if (both.LabKw > 0) Interlocked.Increment(ref studied);
                foreach (var (alone, city) in new[] { (onlyA, 0), (onlyB, 1) })
                {
                    string a = Side(both, city, false), b = Side(alone, city, false);
                    if (a != b) { numbers.Add($"Netz {seed}, Schritt {t}, Stadt {city + 1}\n         zusammen {a}\n         allein   {b}"); counts = false; break; }
                    if (!says) continue;
                    string x = Side(both, city, true), y = Side(alone, city, true);
                    if (x != y) { says = false; string wa = x[(x.LastIndexOf('|') + 2)..], wb = y[(y.LastIndexOf('|') + 2)..]; words.TryAdd($"Netz {seed}, Schritt {t}, Stadt {city + 1} (Bedarf gedeckt: {both.Cities[city].FullyLit}, andere: {both.Cities[1 - city].FullyLit}): {wa} statt {wb}", 0); }
                }
                if (counts) Interlocked.Increment(ref same);
            }
        });
        foreach (string n in numbers.Take(4)) Console.WriteLine("       " + n);
        check("Zwei getrennte Netze beeinflussen sich nicht: Strom, Wachstum, Reserve, Verträge, Labore, Batterien", numbers.IsEmpty && deals > count / 2 && calm > 0 && charged > 0 && studied > 0, $"{same} gleiche Schritte, {deals} Verträge, {studied} mit laufendem Labor, {numbers.Count} von {count} weichen ab");
        foreach (string n in words.Keys.Take(4)) Console.WriteLine("       " + n);
        check("Auch die Meldung am Kraftwerk hängt nur am eigenen Netz", words.IsEmpty, $"{words.Count} von {count} weichen ab");
    }

    // ---- Alte Spielstände ----

    static void OldSaves(Action<string, bool, string> check)
    {
        foreach (string file in new[] { "0.8", "0.9", "0.10", "0.11", "0.11-wind" })
        {
            string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../spielstaende", file + ".json"));
            var w = SaveGame.Read(text); long money = w.Money;
            for (int i = 0; i < 2000; i++) w.Step();
            string? bad = null;
            Learn(w); w.CoalMined = Math.Max(w.CoalMined, 500); w.SecondStageSeen = true;
            for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
            // Auf jedes Erz eine Mine, je zwei Windräder und eine Batterie an vorhandene Kabel
            int mines = 0; w.Money = 10_000_000;
            foreach (var ore in OreRules.All)
                for (int k = 0, n = 0; k < w.Width * w.Height && n < 3; k++)
                    if (w.OreUnder(k % w.Width, k / w.Width) == (ore.Item, 4) && w.TryPlace(EntityKind.Miner, k % w.Width, k / w.Width, Dir.East)) { ((Miner)w.At(k % w.Width, k / w.Width)!).OwnPower = true; n++; mines++; }
            var site = new Site(w); int raised = 0;
            if (w.Cables.Count == 0) foreach (var q in w.City.Layout.Sockets) if (w.TryPlace(EntityKind.Cable, w.City.X + q.X + q.Dir.Dx(), w.City.Y + q.Y + q.Dir.Dy(), Dir.East)) break;
            for (int i = 0; i < 8; i++) if (site.Raise(i % 3 == 2 ? EntityKind.Battery : i % 2 == 0 ? EntityKind.Turbine : EntityKind.Turbine2, Site.Middle(w.City, true), Site.Middle(w.City, false)) != null) raised++;
            long wind = 0, charge = 0;
            for (int i = 0; i < 20_000 && bad == null; i++)
            {
                w.Step(); wind += w.WindKw; charge += w.ChargeKw;
                bad = WindTests.Balance(w) is { } b && w.Turbines.Count > 0 ? $"Schritt {i}: {b}" : WindTests.Lost(w);
                if (i % 5000 != 4999) continue;
                string once = SaveGame.Write(w); var copy = SaveGame.Read(once);
                if (SaveGame.Write(copy) != once) bad = "Speichern nach dem Laden ist anders";
                var twin = SaveGame.Read(once);
                for (int k = 0; k < 500; k++) { copy.Step(); twin.Step(); }
                for (int k = 0; k < 500; k++) w.Step();
                if (copy.Checksum() != twin.Checksum() || copy.Checksum() != w.Checksum()) bad = $"Schritt {i}: geladen läuft es anders weiter";
            }
            check($"Spielstand aus {file} läuft mit Wind weiter", bad == null && mines == 9 && raised >= 6 && wind > 0 && (charge > 0 || w.Turbines.All(t => t.SurplusKw == 0)), $"{mines} Erzminen, {raised} Windräder und Batterien, {w.MadeOf(ItemType.IronOre)} Eisenerz, {w.Cities.Count} Städte. {bad}");
        }
    }

    // ---- Gedrehte Fertigung ----

    /// <summary>Die ganze Linie bis zum Windrad als Bauplan, in alle Richtungen gedreht und von Gehilfen aufgebaut.</summary>
    static void TurnedChain(Action<string, bool, string> check)
    {
        var first = WindTests.Chain(out _);
        var parts = new List<BlueprintPart>();
        foreach (var e in first.Miners.Concat<Entity>(first.Factories).Concat(first.Plants).Concat(first.Poles).Concat(first.Belts)) parts.Add(new(e.Kind, e.X, e.Y, e.Dir));
        var plan = new Blueprint(parts);
        var made = new List<string>(); bool all = true;
        foreach (var turn in Enum.GetValues<Dir>())
        {
            var w = new World(200, 160, 1) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500, BlueprintsFree = true };
            Learn(w); w.HireForTest(4);
            void Ground(int left, int top, Dir d)
            {
                foreach (var m in first.Miners)
                {
                    int x = m.X - parts.Min(p => p.X), y = m.Y - parts.Min(p => p.Y), height = plan.Height, width = plan.Width;
                    for (int i = 0; i < (int)d; i++) (x, y, width, height) = (height - y - 2, x, height, width);
                    if (m.Ore == ItemType.Coal) w.PutCoal(left + x, top + y, 2); else w.PutOre(m.Ore, left + x, top + y, 2);
                }
            }
            Ground(20, 20, Dir.East);
            foreach (var p in plan.Parts) w.TryPlace(p.Kind, 20 + p.X, 20 + p.Y, p.Dir);
            int cell(int x, int y) => y * w.Width + x; int before = w.Factories.Count;
            w.Player.X = w.Player.PrevX = 50; w.Player.Y = w.Player.PrevY = 40;
            int saved = w.Do(CommandType.SaveBlueprint, cell(20, 20), cell(20 + plan.Width - 1, 20 + plan.Height - 1));
            w.Player.X = w.Player.PrevX = 110; w.Player.Y = w.Player.PrevY = 70;
            Ground(100, 60, turn); int put = w.Do(CommandType.PlaceBlueprint, 100, 60, dir: turn);
            for (int i = 0; i < 2400 && w.Orders.Count > 0; i++) w.Step();
            int open = w.Orders.Count; long start = w.BuiltOf(EntityKind.Turbine);
            var there = w.Factories.Where(f => f.X >= 90 && f.Kind == EntityKind.Hall).FirstOrDefault();
            for (int i = 0; i < 20 * 60 * 11; i++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } w.Step(); }
            made.Add($"{turn}: {there?.YardCount} Windräder, {put} Teile, {open} offen");
            all &= saved == 1 && open == 0 && there is { YardCount: 4 or 5 } && WindTests.Lost(w) == null;
        }
        check("Die Windrad-Fertigung läuft in jeder Drehung des Bauplans gleich", all, string.Join("; ", made));
    }

    // ---- Abriss mitten im Bau ----

    static void TornDown(Action<string, bool, string> check)
    {
        string? bad = null; int torn = 0;
        for (int seed = 1; seed <= 60 && bad == null; seed++)
        {
            var r = new Random(seed); var w = WindTests.Chain(out var hall); w.CountBuilt(EntityKind.Turbine);
            var kinds = w.Factories.Select(f => (f.Kind, f.X, f.Y, f.Dir)).ToArray();
            long pieces = 0, money = w.Money, gap = 0;
            for (int i = 0; i < 6 && bad == null; i++)
            {
                int wait = r.Next(200, 4000);
                for (int t = 0; t < wait; t++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } w.Step(); }
                foreach (var (kind, x, y, dir) in kinds)
                {
                    if (r.Next(3) == 0) continue;
                    var f = (Works)w.At(x, y)!; int yard = f.YardCount, have = w.PiecesOf(EntityKind.Turbine); long parts = Enum.GetValues<ItemType>().Where(q => q is not (ItemType.None or ItemType.Coal)).Sum(q => (long)f.StockOf(q)) + f.Output;
                    if (!w.Remove(x, y)) { bad = $"{seed}: {kind} lässt sich nicht abreißen"; break; }
                    if (w.PiecesOf(EntityKind.Turbine) != have) bad = $"{seed}: {have} Windräder vor, {w.PiecesOf(EntityKind.Turbine)} nach dem Abriss";
                    gap += parts; torn++;
                    if (!w.TryPlace(kind, x, y, dir)) bad = $"{seed}: {kind} passt nicht wieder hin";
                    var n = (Works)w.At(x, y)!;
                    if (n.Part != 0 || n.YardCount != 0 || n.Output != 0) bad = $"{seed}: Neue {kind} beginnt nicht bei null";
                    if (w.Money != money) bad = $"{seed}: Abriss und Neubau kosten {money - w.Money} $";
                    long lost = Enum.GetValues<ItemType>().Where(q => q is not (ItemType.None or ItemType.Coal)).Sum(q => w.MadeOf(q) - WindTests.Found(w, q));
                    if (lost != gap) bad ??= $"{seed}: {lost} Teile fehlen, {gap} waren im Gebäude";
                }
                money = w.Money;
                for (int t = 0; t < 20 && bad == null; t++) { long was = w.Money; w.Step(); money += w.Money - was; }
                pieces = w.PiecesOf(EntityKind.Turbine);
                if (pieces + w.Turbines.Count != w.BuiltOf(EntityKind.Turbine) - 1) bad ??= $"{seed}: {w.BuiltOf(EntityKind.Turbine) - 1} gebaut, {pieces} da";
                for (int k = 0; k < 3 && bad == null; k++) // aufstellen und wieder abbauen
                    if (w.TryPlace(EntityKind.Turbine, 60, 5 + 6 * k, Dir.East)) { w.Step(); if (r.Next(2) == 0) w.Remove(60, 5 + 6 * k); }
                money = w.Money;
            }
        }
        check("Abriss mitten im Bau verschenkt und verliert kein Windrad und kein Geld", bad == null && torn > 200, $"{torn} Abrisse. {bad}");
    }

    // ---- Batterien über Stunden ----

    static void BatteryBooks(Action<string, bool, string> check, int count)
    {
        var bad = new ConcurrentBag<string>(); double given = 0, taken = 0; object sync = new();
        Parallel.For(1, count + 1, seed =>
        {
            var w = Meadow(seed + 5000); Fill(w, 0, seed + 5000, true); Fill(w, 1, seed + 5000, true);
            if (w.Batteries.Count == 0) return;
            long into = 0, from = 0;
            for (int t = 0; t < 20 * 60 * 40; t++)
            {
                foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; }
                w.Step(); into += w.ChargeKw; from += w.BatteryKw;
                if (WindTests.Balance(w) is { } odd && w.Cities.All(c => c.Limit != CityLimit.None)) { bad.Add($"Netz {seed}, Schritt {t}: {odd}"); return; }
                if (w.ChargeKw > w.Turbines.Sum(q => q.LoadKw)) { bad.Add($"Netz {seed}, Schritt {t}: lädt {w.ChargeKw} aus {w.WindKw} kW Wind"); return; }
                if (w.BatteryKw > 0 && w.SurplusKw > w.Turbines.Sum(q => q.SurplusKw) + w.Plants.Sum(q => q.SurplusKw)) { bad.Add($"Netz {seed}: Batterie verkauft"); return; }
            }
            long should = into * BatteryRules.EfficiencyPercent / 100 - from; // gerundet wird je Batterie und Tick
            if (Math.Abs(w.Stored - should) > 20L * 60 * 40 * 3 * w.Batteries.Count) bad.Add($"Netz {seed}: {w.Stored} gespeichert, gerechnet {should}");
            lock (sync) { given += from; taken += into; }
        });
        foreach (string b in bad.Take(4)) Console.WriteLine("       " + b);
        check("Batterien geben über Stunden nie mehr, als hineinging, und laden nur aus Wind", bad.IsEmpty && given > 0 && taken > given, $"{taken / 72000 / 1000:0} MWh geladen, {given / 72000 / 1000:0} MWh abgegeben, {bad.Count} Fehler");
    }

    // ---- Beschädigte Spielstände ----

    static void Damaged(Action<string, bool, string> check)
    {
        var w = WindTests.Chain(out _); Learn(w); for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
        foreach (var (k, x) in new[] { (EntityKind.Turbine, 50), (EntityKind.Battery, 53), (EntityKind.Turbine2, 57) }) { w.GivePieces(k, 1); w.TryPlace(k, x, 20, Dir.East); }
        foreach (var (k, y) in new[] { (EntityKind.GeneratorWorks, 40), (EntityKind.RotorWorks, 44), (EntityKind.CellWorks, 48), (EntityKind.BatteryWorks, 52) }) w.TryPlace(k, 40, y, Dir.East);
        for (int i = 0; i < 3000; i++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } w.Step(); }
        string json = SaveGame.Write(w); int refused = 0, fine = 0; var later = new Dictionary<string, string>();
        void Try(string what, string text)
        {
            World loaded;
            try { loaded = SaveGame.Read(text); } catch { refused++; return; }
            try { for (int i = 0; i < 1500; i++) loaded.Step(); SaveGame.Write(loaded); fine++; }
            catch (Exception e) { later.TryAdd(what, $"{e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        }
        void Walk(Func<JsonNode, JsonNode?> find, string path)
        {
            switch (find(JsonNode.Parse(json)!))
            {
                case JsonObject o: foreach (string k in o.Select(p => p.Key).ToArray()) { Change(find, path + "." + k, n => n[k] = null); Walk(n => find(n)![k], path + "." + k); } break;
                case JsonArray a: Change(find, path + " kürzer", n => { var l = n.AsArray(); if (l.Count > 0) l.RemoveAt(l.Count - 1); }); for (int i = 0; i < a.Count; i++) { int at = i; Walk(n => find(n)![at], $"{path}[{i}]"); } break;
                case JsonValue v when v.TryGetValue<long>(out _): foreach (long odd in new[] { -7, 99, int.MaxValue }) { var root = JsonNode.Parse(json)!; find(root)!.ReplaceWith(odd); Try($"{path} = {odd}", root.ToJsonString()); } break;
            }
        }
        void Change(Func<JsonNode, JsonNode?> find, string what, Action<JsonNode> how) { var root = JsonNode.Parse(json)!; how(find(root)!); Try(what, root.ToJsonString()); }
        Walk(n => n["Parts"], "Parts");
        for (int m = 0; m < 2; m++) { int at = m; Walk(n => n["Miners"]![at], $"Miners[{m}]"); }
        foreach (var (what, text) in later.Take(12)) Console.WriteLine($"       {what}: {text}");
        check("Beschädigte Spielstände mit Wind fallen beim Laden auf, nicht erst im Spiel", later.Count == 0 && fine + refused > 100, $"{refused} abgelehnt, {fine} spielbar, {later.Count} stürzen später ab");
    }
}
