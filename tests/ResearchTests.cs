using Fabrik.Sim;

/// <summary>Labor und Forschung: Freischalten, Strom, Punkte, Proben, Baum, Wirkung, Speichern.</summary>
static class ResearchTests
{
    internal static World Fresh(int seed = 1, long money = 10_000_000) => new(MapGenerator.Generate(seed, Biomes.Meadow)) { Money = money, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = true, BlueprintsFree = true };
    static World Small() => new(64, 40, 1) { Money = 10_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = true, BlueprintsFree = true };

    /// <summary>Kraftwerke direkt an die Anschlüsse einer Stadt.</summary>
    internal static void Plants(World w, int city, int count, EntityKind kind = EntityKind.Plant2)
    {
        var c = w.Cities[city];
        foreach (var s in c.Layout.Sockets)
        {
            if (count == 0) return;
            int x = c.X + s.X, y = c.Y + s.Y, size = World.SizeOf(kind);
            var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
            if (w.TryPlace(kind, px, py, s.Dir.Opposite())) count--;
        }
    }

    /// <summary>Ein Labor mit Mast in der Nähe dieses Kraftwerks.</summary>
    internal static Lab? AddLab(World w, Plant p, int labs = 1)
    {
        Lab? last = null;
        for (int r = 1; r < 12 && labs > 0; r++)
            for (int y = p.Y - r - 3; y <= p.Y + p.Size + r && labs > 0; y++)
                for (int x = p.X - r - 3; x <= p.X + p.Size + r && labs > 0; x++)
                {
                    if (!w.Fits(EntityKind.Lab, x, y)) continue;
                    if (w.PoleFor(x, y, 3) == null)
                    {
                        bool ok = false;
                        for (int py = y - 4; py <= y + 6 && !ok; py++)
                            for (int px = x - 4; px <= x + 6 && !ok; px++)
                                if (!(px >= x && px < x + 3 && py >= y && py < y + 3) && w.Fits(EntityKind.Pole, px, py)
                                    && Pole.DistanceTo(px, py, p.X, p.Y, p.Size) <= w.PoleReach && Pole.DistanceTo(px, py, x, y, 3) <= w.PoleReach) ok = w.TryPlace(EntityKind.Pole, px, py, Dir.East);
                        if (!ok) continue;
                    }
                    if (w.TryPlace(EntityKind.Lab, x, y, Dir.East)) { last = w.Labs[^1]; labs--; }
                }
        return last;
    }

    static void Fuel(World w) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } }
    static void Go(World w, int ticks, bool fuel = true) { for (int i = 0; i < ticks; i++) { if (fuel) Fuel(w); w.Step(); } }

    /// <summary>Stimmt die Strombilanz, und bekommt niemand mehr, als er braucht?</summary>
    /// <param name="grew">Kam in diesem Tick ein Stockwerk dazu, rechnet die Stadt schon mit dem neuen Bedarf, das Netz erst im nächsten</param>
    static string? Broken(World w, bool grew = false)
    {
        if (!grew && w.PlantsKw != w.FactoryKw + w.SuppliedKw + w.LossKw + w.LabKw) return $"Bilanz {w.PlantsKw} ungleich {w.FactoryKw}+{w.SuppliedKw}+{w.LossKw}+{w.LabKw}";
        if (w.LossKw < 0) return $"Verlust {w.LossKw}";
        if (w.LabKw < 0 || w.LabKw > w.LabNeedKw) return $"Labor {w.LabKw} von {w.LabNeedKw}";
        if (w.Plants.FirstOrDefault(p => p.LoadKw > p.AvailableKw || p.LoadKw < 0) is { } p) return $"Kraftwerk {p.LoadKw} von {p.AvailableKw}";
        if (w.Labs.FirstOrDefault(l => l.Power is < 0 or > 100) is { } l) return $"Labor bei {l.Power} %";
        if (w.Cables.FirstOrDefault(c => c.LoadKw > w.CableMaxKw) is { } c) return $"Kabel {c.LoadKw}";
        return null;
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Tree(Check); Unlock(Check); Power(Check); Money(Check); Effects(Check); Facts(Check); Saving(Check);
        Fuzz(Check);
    }

    static void Tree(Action<string, bool, string> check)
    {
        check("Jede Forschung hat eigene Id und eigenen Namen", ResearchTree.All.Select(t => t.Id).Distinct().Count() == ResearchTree.All.Length && ResearchTree.All.Select(t => t.Name).Distinct().Count() == ResearchTree.All.Length, "");
        check("Nach etwas, das es noch nicht gibt, kommt nichts Fertiges", Enum.GetValues<Branch>().All(b => ResearchTree.In(b).SkipWhile(t => t.Ready).All(t => !t.Ready)), "");
        check("In jeder Richtung gibt es schon etwas zu erforschen", Enum.GetValues<Branch>().All(b => ResearchTree.In(b).First().Ready), "");
        int bad = 0, regions = 0;
        for (int seed = 1; seed <= 300; seed++)
            for (int count = 5; count <= 12; count += 7)
            {
                regions++;
                if (CityPlans.Roll(seed, count).Select(p => ResearchTree.ProbeOf(p.Type)).Distinct().Count() < 4) bad++;
            }
        check("Ab fünf Städten gibt es jede Sorte Proben", bad == 0, $"{regions} Regionen, {bad} ohne");

        // Beliebige Reihenfolge: Es bleibt immer bei einer offenen, einer grauen und einer schwarzen je Zweig, und am Ende ist alles erforscht
        bool rule = true, ends = true;
        for (int seed = 0; seed < 100; seed++)
        {
            var w = Small(); var r = new Random(seed); int steps = 0;
            while (w.ResearchLeft && steps++ < 100)
            {
                foreach (var b in Enum.GetValues<Branch>())
                {
                    var s = ResearchTree.In(b).Select(t => w.StateOf(t.Tech)).ToArray();
                    int done = s.TakeWhile(x => x == TechState.Done).Count();
                    var row = ResearchTree.In(b).ToArray();
                    var want = !w.IsVisible(b) ? s.Select(_ => TechState.Hidden) : Enumerable.Range(0, s.Length).Select(i => i < done ? TechState.Done : row[i].Planned ? TechState.Hidden : (i - done) switch { 0 => TechState.Open, 1 => TechState.Next, 2 => TechState.Dark, _ => TechState.Hidden });
                    rule &= s.SequenceEqual(want);
                }
                var can = ResearchTree.All.Where(t => t.Ready && w.StateOf(t.Tech) == TechState.Open).ToArray();
                if (can.Length == 0) { ends = false; break; }
                var pick = can[r.Next(can.Length)];
                w.Points = pick.Points; foreach (var p in Enum.GetValues<Probe>()) w.GiveProbes(p, pick.Probes);
                ends &= w.Do(CommandType.Research, (int)pick.Tech) == 1 && w.Points == 0 && w.ProbesOf(pick.Kind) == 0;
            }
            ends &= !w.ResearchLeft && ResearchTree.All.All(t => w.Knows(t.Tech) == (t.Ready && (w.Wet || t.Branch != Branch.Water)));
        }
        check("Sichtbar sind immer nur die nächsten drei Stufen", rule, "100 zufällige Reihenfolgen");
        check("In jeder Reihenfolge lässt sich alles erforschen", ends, "");

        var v = Small(); v.BlueprintsFree = false;
        check("Vor der dritten Stadt nur Kohle, Bots und Kameras", ResearchTree.All.All(t => (v.StateOf(t.Tech) != TechState.Hidden) == (t.Branch is Branch.Coal or Branch.Bots or Branch.Sight && t.Step < 3)), "");
        v.Wet = true; check("Wo Kraftwerke Wasser brauchen, steht der Wasserbau von Anfang an daneben", v.StateOf(Tech.Waterworks) == TechState.Open && ResearchTree.Of(Tech.Waterworks) is { Points: 150, Probes: 0 }, ""); v.Wet = false;
        v.Points = 99999; foreach (var p in Enum.GetValues<Probe>()) v.GiveProbes(p, 999);
        check("Versteckte Richtung lässt sich nicht erforschen", v.Do(CommandType.Research, (int)Tech.Instruments) == 0 && v.Points == 99999, "");
        check("Man kann keine Stufe überspringen", v.Do(CommandType.Research, (int)Tech.ThriftyMotors) == 0, "");
        check("Unsinnige Nummern schaden nicht", v.Do(CommandType.Research, -1) == 0 && v.Do(CommandType.Research, 9999) == 0 && v.Do(CommandType.SetLabs, -1) == 0 && v.Do(CommandType.SetLabs, 3) == 0, "");
        check("Erforscht wird nur einmal", v.Do(CommandType.Research, (int)Tech.FastMills) == 1 && v.Do(CommandType.Research, (int)Tech.FastMills) == 0, "");
        var price = ResearchTree.All.First(t => t.Tech == Tech.ThriftyMotors);
        v.Points = price.Points - 1; v.GiveProbes(Probe.Red, price.Probes);
        check("Ein Punkt zu wenig reicht nicht", v.Do(CommandType.Research, (int)Tech.ThriftyMotors) == 0, "");
        v.Points = price.Points; v.GiveProbes(Probe.Red, price.Probes - 1);
        check("Eine Probe zu wenig reicht nicht", v.Do(CommandType.Research, (int)Tech.ThriftyMotors) == 0, "");
        v.GiveProbes(Probe.Red, price.Probes);
        check("Genau genug reicht", v.Do(CommandType.Research, (int)Tech.ThriftyMotors) == 1, "");
        foreach (var t in ResearchTree.All.Where(t => t.Ready)) v.Learn(t.Tech);
        check("Mit der dritten Stadt kommen drei Richtungen, die Sonne erst mit dem Rauchfilter", SunComesLater(), "");
        v.BlueprintsFree = true; v.Points = 99999; v.GiveProbes(Probe.Red, 999);
        v.GiveProbes(Probe.Blue, 999);
        check("Atomkraft gibt es erst auf dem Land: Man sieht sie, kann sie hier aber nicht erforschen", v.StateOf(Tech.Nuclear) == TechState.Open && v.Do(CommandType.Research, (int)Tech.Nuclear) == 0, "");
        check("Was es nirgends gibt, sieht man nicht", new[] { Tech.Steam, Tech.Depot }.All(t => v.StateOf(t) == TechState.Hidden && v.Do(CommandType.Research, (int)t) == 0), "");
    }

    static bool SunComesLater()
    {
        var w = Small();
        bool before = w.StateOf(Tech.Solar) == TechState.Hidden && w.StateOf(EntityKind.Module) == BuildState.Hidden && w.StateOf(Tech.SmokeFilters) == TechState.Open && w.StateOf(EntityKind.Turbine) == BuildState.Hidden;
        w.Learn(Tech.SmokeFilters);
        bool after = w.StateOf(Tech.Solar) == TechState.Open && w.StateOf(EntityKind.Module) == BuildState.Locked && w.StateOf(EntityKind.Turbine) == BuildState.Locked;
        var old = Small(); old.Learn(Tech.Solar); // Spielstand, in dem die Sonne schon vor dem Rauchfilter erforscht war
        return before && after && old.StateOf(Tech.SunTower) == TechState.Open && old.StateOf(EntityKind.Module) == BuildState.Free;
    }

    static void Unlock(Action<string, bool, string> check)
    {
        var w = Fresh(); w.LabsFree = w.BlueprintsFree = false;
        check("Am Anfang ist vom Labor nichts zu sehen", w.StateOf(EntityKind.Lab) == BuildState.Hidden && !w.TryPlace(EntityKind.Lab, w.StartX, w.StartY, Dir.East), "");
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 70 / 100); Plants(w, 0, 1); Go(w, 40);
        check("Mit dem ersten Angebot von Stadt 2 ist es ausgegraut", w.StateOf(EntityKind.Lab) == BuildState.Locked && !w.Fits(EntityKind.Lab, w.StartX, w.StartY), "");
        Plants(w, 1, 1); Go(w, 40);
        check("Mit der zweiten Stadt am Netz kann man es bauen", w.StateOf(EntityKind.Lab) == BuildState.Free && !w.BlueprintsFree, "");
        var p = w.Plants.First(q => w.Cities[1].IsNear(q) || q != w.Plants[0]); w.Remove(p.X, p.Y); Go(w, 40);
        check("Einmal frei bleibt es frei", w.StateOf(EntityKind.Lab) == BuildState.Free && w.Cities.Count(c => c.Connected) == 1, "");
        check("Alte Karte mit einer Stadt hat kein Labor", new World(64, 40, 1).StateOf(EntityKind.Lab) == BuildState.Hidden, "");
    }

    static void Power(Action<string, bool, string> check)
    {
        // Zwillinge: Mit Laboren am Rest geht es der Stadt in jedem Tick genauso gut wie ohne
        foreach (bool deal in new[] { false, true })
            foreach (bool tight in new[] { false, true })
            {
                var pair = new[] { Fresh(), Fresh() };
                foreach (var q in pair) { q.Cities[0].SetSteps(q.Cities[0].MaxSteps * 65 / 100); q.Cities[1].SetSteps(q.Cities[1].MaxSteps / 10); Plants(q, 0, 4); Plants(q, 1, tight ? 1 : 3); Go(q, 100); }
                if (deal) foreach (var q in pair) q.Do(CommandType.SignContract, 1);
                foreach (var plant in pair[1].Plants.ToArray()) AddLab(pair[1], plant, 2);
                foreach (var q in pair) q.Money = 0; // verschiedene Baukosten herausnehmen
                string? broken = null, apart = null; long worked = 0;
                for (int t = 0; t < 20 * 60 * 6; t++)
                {
                    int steps = pair[1].Cities.Sum(c => c.Steps);
                    Go(pair[0], 1); Go(pair[1], 1);
                    broken ??= Broken(pair[1], steps != pair[1].Cities.Sum(c => c.Steps)); worked += pair[1].LabKw;
                    for (int i = 0; i < 2; i++)
                        if (apart == null && (pair[0].Cities[i].SuppliedKw != pair[1].Cities[i].SuppliedKw || pair[0].Cities[i].Steps != pair[1].Cities[i].Steps || pair[0].Cities[i].ReserveKw != pair[1].Cities[i].ReserveKw || pair[0].Cities[i].Contract?.SuppliedKw != pair[1].Cities[i].Contract?.SuppliedKw))
                            apart = $"Stadt {i + 1} in Tick {t}: {pair[0].Cities[i].SuppliedKw}/{pair[1].Cities[i].SuppliedKw} kW, Reserve {pair[0].Cities[i].ReserveKw}/{pair[1].Cities[i].ReserveKw}";
                }
                string name = $"{(deal ? "mit" : "ohne")} Vertrag, {(tight ? "knapper" : "reichlich")} Strom";
                check($"Labore am Rest nehmen den Städten nichts ({name})", apart == null && pair[0].Cities.Zip(pair[1].Cities).All(c => c.First.Revenue == c.Second.Revenue) && pair[0].LevelBonus == pair[1].LevelBonus, apart ?? $"{pair[1].Labs.Count} Labore, {worked / (20 * 60 * 6) / 1000} MW im Schnitt");
                check($"Ins Netz geht nur, was die Labore übrig lassen ({name})", pair[1].SurplusIncome < pair[0].SurplusIncome, $"{pair[0].SurplusIncome} $ ohne, {pair[1].SurplusIncome} $ mit Laboren");
                check($"Strombilanz mit Laboren geht auf ({name})", broken == null, broken ?? "");
                check($"Labore arbeiten dabei auch ({name})", worked > 0 && pair[1].Points > 0, $"{pair[1].Points} Punkte");
            }

        // Aus Kohle vom Band: Auch bei knappem Nachschub schadet das Labor der Stadt nicht. Es darf nur die obersten fünf Stück aus jedem der drei Bunker kosten
        foreach (int gap in new[] { 11, 14, 16, 19 })
        {
            long[] got = new long[2]; int[] grown = new int[2]; long points = 0; int flips = 0;
            for (int i = 0; i < 2; i++)
            {
                var w = Small(); w.City.SetSteps(w.City.MaxSteps / 8);
                Plants(w, 0, 3, EntityKind.Plant);
                if (i == 1) foreach (var p in w.Plants.ToArray()) AddLab(w, p, 1);
                int last = 0;
                for (int t = 0; t < 20 * 60 * 10; t++)
                {
                    if (t % gap == 0) foreach (var p in w.Plants) if (p.Coal < p.Spec.Capacity) p.Coal++; // volle Last braucht alle 13 Ticks eins
                    w.Step();
                    if (w.LabKw > 0 != last > 0) flips++;
                    last = w.LabKw;
                }
                got[i] = w.EnergySold; grown[i] = w.City.Steps; points = w.Points;
            }
            check($"Alle {gap} Ticks ein Stück Kohle: Die Stadt wächst neben einem Labor gleich", grown[0] == grown[1] && Math.Abs(got[0] - got[1]) <= 3L * 5 * PowerRules.CoalEnergy, $"{grown[0]} und {grown[1]} Schritte, Strom {100.0 * got[1] / got[0]:F2} %, {points} Punkte");
            check("Das Labor flackert dabei nicht ständig", flips <= 120, $"{flips} Wechsel in zehn Minuten");
        }

        // Vorrang
        {
            var w = Fresh(); w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 65 / 100); w.Cities[1].SetSteps(w.Cities[1].MaxSteps);
            Plants(w, 0, 4); Plants(w, 1, 3); Go(w, 100);
            bool signed = w.Do(CommandType.SignContract, 1) == 1 || w.Cities[1].Offer == null;
            AddLab(w, w.Plants[^1], 3); Go(w, 100);
            int rest = w.LabKw, city = w.Cities[1].SuppliedKw;
            w.Do(CommandType.SetLabs, (int)LabMode.First); Go(w, 100);
            check("Labore zuerst: Sie laufen voll, die Stadt bekommt weniger", w.LabKw == 30_000 && rest < 30_000 && w.Cities[1].SuppliedKw < city && Broken(w) == null, $"Labor {rest} dann {w.LabKw}, Stadt {city} dann {w.Cities[1].SuppliedKw}, {Broken(w)}");
            if (w.Cities[1].Contract is { } v) check("Der Vertrag geht trotzdem vor", v.SuppliedKw == v.Kw, $"{v.SuppliedKw} von {v.Kw}, {signed}");
            w.Do(CommandType.SetLabs, (int)LabMode.Off); Go(w, 100); long points = w.PointsMade; Go(w, 400);
            check("Aus heißt aus", w.LabKw == 0 && w.LabNeedKw == 0 && w.PointsMade == points && w.Cities[1].SuppliedKw == city, $"{w.LabKw}, Stadt {w.Cities[1].SuppliedKw}");
        }

        // Nur Kraftwerk, Mast und Labor
        {
            var w = Small(); w.TryPlace(EntityKind.Plant, 10, 5, Dir.East); var p = w.Plants[0]; AddLab(w, p); Go(w, 20);
            long before = w.PointsMade; w.Points = 0; Go(w, 60 * 20);
            check("Ein Labor macht 10 Punkte je Minute", w.Points == 10 && w.LabKw == 10_000 && w.Labs[0].Power == 100, $"{w.Points}");
            check("Die Anzeige sagt dasselbe", Math.Abs(w.PointsPerMinute - 10) < 0.01, $"{w.PointsPerMinute}");
            check("Ein Kraftwerk nur fürs Labor meldet kein fehlendes Kabel", p.LimitNow == PlantLimit.None, $"{p.LimitNow}");
            w.TryPlace(EntityKind.Pole, 40, 30, Dir.East); w.TryPlace(EntityKind.Lab, 41, 31, Dir.East); Go(w, 5);
            check("Ohne Strom am Mast steht ein Labor still", w.Labs[1].Power == 0 && w.Labs[0].Power == 100, $"{w.Labs[0].Power} {w.Labs[1].Power}");
            foreach (var t in ResearchTree.All.Where(t => t.Ready)) w.Learn(t.Tech);
            Go(w, 20);
            check("Ist alles erforscht, ziehen Labore keinen Strom mehr", w.LabKw == 0 && w.LabNeedKw == 0, "");
        }
    }

    static void Money(Action<string, bool, string> check)
    {
        var w = Fresh(); long money = w.Money, first = w.CostOf(EntityKind.Lab);
        Plants(w, 0, 1); long afterPlant = w.Money;
        AddLab(w, w.Plants[0], 2); long poles = w.Poles.Count * Prices.Pole;
        check("Das zweite Labor ist teurer", first == 1500 && afterPlant - w.Money == 1500 + 1950 + poles, $"{afterPlant - w.Money}");
        foreach (var l in w.Labs.ToArray()) w.Remove(l.X + 1, l.Y + 1);
        check("Abriss erstattet Labore voll", w.Money == afterPlant - poles && w.Labs.Count == 0, "");

        var plan = new Blueprint([new(EntityKind.Lab, 0, 0, Dir.East), new(EntityKind.Pole, 3, 0, Dir.East)]);
        foreach (var d in Enum.GetValues<Dir>()) check($"Labor im Bauplan, gedreht {d}", plan.Turned(d).Parts.Single(p => p.Kind == EntityKind.Lab).Dir == Dir.East && plan.Turned(d).Count(EntityKind.Pole) == 1, "");
        w.TryPlace(EntityKind.Lab, w.StartX, w.StartY, Dir.East);
        var taken = w.Capture(w.StartX, w.StartY, w.StartX + 2, w.StartY + 2);
        check("Labor lässt sich in einen Bauplan aufnehmen und kostet dort dasselbe", taken?.Count(EntityKind.Lab) == 1 && w.CostOf(taken!) == w.CostOf(EntityKind.Lab), "");
        w.Player.X = w.StartX + 1; w.Player.Y = w.StartY - 0.5;

        // Proben
        var c = World.NewRegion(3, Biomes.Meadow, Difficulty.Normal); (c.Money, c.SecondStageSeen, c.CoalMined, c.LabsFree, c.BlueprintsFree) = (100_000_000, true, 500, true, true); foreach (int i in new[] { 0, 1, 2, 3, 4 }) { Plants(c, i, i < 1 ? 4 : 5); }
        Go(c, 1 * 60 * 20);
        var lit = c.Cities.Where(q => q.Connected && q.FullyLit).ToArray();
        long[] start = Enum.GetValues<Probe>().Select(p => (long)c.ProbesOf(p)).ToArray();
        Go(c, 10 * 60 * 20);
        check("Versorgte Städte liefern stetig Proben ihrer Sorte", Enum.GetValues<Probe>().All(p => lit.Any(q => ResearchTree.ProbeOf(q.Type) == p) == c.ProbesOf(p) > start[(int)p]), $"{lit.Length} Städte, " + string.Join(" ", Enum.GetValues<Probe>().Select(p => $"{p} {start[(int)p]} dann {c.ProbesOf(p)}")));
        foreach (var p in Enum.GetValues<Probe>()) c.GiveProbes(p, c.ProbeRoom(p));
        var room = Enum.GetValues<Probe>().Select(c.ProbeRoom).ToArray(); Go(c, 5 * 60 * 20);
        check("Mehr als zwei Stufen Vorrat gibt es nicht", Enum.GetValues<Probe>().All(p => c.ProbesOf(p) <= room[(int)p]), string.Join(" ", room));
        var dark = Fresh(); Go(dark, 5 * 60 * 20);
        check("Ohne Strom keine Proben", Enum.GetValues<Probe>().All(p => dark.ProbesOf(p) == 0), "");
    }

    static void Effects(Action<string, bool, string> check)
    {
        var a = Small(); var b = Small();
        foreach (var t in ResearchTree.All.Where(t => t.Ready)) b.Learn(t.Tech);
        check("Schnelle Mühlen", b.MillRate == a.MillRate * 1.5, $"{a.MillRate} {b.MillRate}");
        check("Sparsame Motoren und Sprengtrupp", a.MinerKw == 300 && b.MinerKw == 300 * 115 / 100 * 75 / 100 && b.MillKw == 600 && b.MinerSpeedPercent == 115, $"{b.MinerKw} {b.MillKw}");
        check("Heißer Kessel", b.EnergyOf(EntityKind.Plant, ItemType.Coal) == a.EnergyOf(EntityKind.Plant, ItemType.Coal) * 110 / 100, "");
        check("Hochspannung", b.CableLossPpm * 2 == a.CableLossPpm, $"{a.CableLossPpm} {b.CableLossPpm}");
        check("Weite Masten", b.PoleReach > a.PoleReach && b.PoleLink > a.PoleLink, "");

        // Im laufenden Spiel gemessen, nicht nur gerechnet
        static long Burn(bool hot) { var w = Small(); if (hot) w.Learn(Tech.HotBoilers); w.City.SetSteps(w.City.MaxSteps / 5); Plants(w, 0, 2, EntityKind.Plant); for (int i = 0; i < 6000; i++) { Fuel(w); w.Step(); } return w.EnergySold / w.CoalBurned; }
        double gain = (double)Burn(true) / Burn(false);
        check("Heißer Kessel gemessen: 10 % mehr Strom je Kohle", Math.Abs(gain - 1.1) < 0.01, $"{gain:F3}");
        static long Milled(bool fast) { var w = Small(); if (fast) w.Learn(Tech.FastMills); w.TryPlace(EntityKind.Mill, 20, 5, Dir.East); w.TryPlace(EntityKind.Plant, 10, 5, Dir.East); for (int x = 14; x < 19; x += 4) w.TryPlace(EntityKind.Pole, x, 6, Dir.East); for (int i = 0; i < 4000; i++) { Fuel(w); foreach (var m in w.Mills) { m.Input = 6; m.Output = 0; } w.Step(); } return w.CoalMilled; }
        long slow = Milled(false), quick = Milled(true);
        check("Schnelle Mühlen gemessen", slow > 0 && Math.Abs((double)quick / slow - 1.5) < 0.02, $"{slow} {quick}");
        static double Travel(bool fast) { var w = Small(); if (fast) w.Learn(Tech.FastRotors); w.Do(CommandType.BuyHelper); w.SendHelpers(w.Player.X + 18, w.Player.Y); double x = w.Helpers[0].X; for (int i = 0; i < 40; i++) w.Step(); return w.Helpers[0].X - x; }
        double normal = Travel(false), faster = Travel(true);
        check("Schnelle Rotoren gemessen", Math.Abs(faster / normal - 1.4) < 0.05, $"{normal:F2} {faster:F2}");
        var s = Small(); s.Do(CommandType.BuyHelper); s.Learn(Tech.BigSwarm);
        check("Großer Schwarm kommt sofort", s.Helpers.Count == 5, $"{s.Helpers.Count}");
        s.Do(CommandType.BuyHelper); s.Do(CommandType.BuyHelper);
        check("Und bleibt bei der nächsten Stufe dabei", s.Helpers.Count == 7, $"{s.Helpers.Count}");
        var none = Small(); none.Learn(Tech.BigSwarm); none.Do(CommandType.BuyHelper);
        check("Schwarm vor dem ersten Gehilfen", none.Helpers.Count == 5, $"{none.Helpers.Count}");

        var spa = Enumerable.Range(1, 50).Select(i => Fresh(i)).First(w => w.Cities.Any(c => c.Type.CleanAirRadius > 0));
        var town = spa.Cities.First(c => c.Type.CleanAirRadius > 0);
        int before = town.SmokeRadius; spa.Learn(Tech.SmokeFilters);
        check("Rauchfilter: 105 m statt 175 m", before == 35 && town.SmokeRadius == 21, $"{before} {town.SmokeRadius}");
        var lab = Small(); lab.TryPlace(EntityKind.Plant, 10, 5, Dir.East); AddLab(lab, lab.Plants[0]); lab.Learn(Tech.Instruments); Go(lab, 20); lab.Points = 0; Go(lab, 1200);
        check("Messtechnik: 15 Punkte je Minute", lab.Points == 15, $"{lab.Points}");
    }

    /// <summary>Was das Forschungsfenster zeigt: Wege, Werte vorher und nachher, Wartezeit.</summary>
    static void Facts(Action<string, bool, string> check)
    {
        check("Zu jeder Stufe führt genau ein Weg, jede öffnet nur ihre Nachfolger", ResearchTree.All.All(t => ResearchLinks.WayTo(t.Tech) is var way && way[^1] == t.Tech && ResearchLinks.Before(way[0]) == null && way.Distinct().Count() == way.Count
            && way.Zip(way.Skip(1)).All(p => ResearchLinks.After(p.First).Contains(p.Second))), "");
        check("Zu den Solarmodulen führt der Rauchfilter", ResearchLinks.WayTo(Tech.Solar).SequenceEqual([Tech.SmokeFilters, Tech.Solar]), string.Join(" ", ResearchLinks.WayTo(Tech.Solar)));
        // Der Weg im Fenster ist derselbe, nach dem sich das Freischalten richtet
        var w = Small(); foreach (var p in Enum.GetValues<Probe>()) w.GiveProbes(p, 100_000); w.Points = 10_000_000; w.Wet = true;
        var wrong = new List<string>();
        foreach (var t in ResearchTree.All.Where(t => t.Ready && !t.Planned))
            foreach (var step in ResearchLinks.WayTo(t.Tech).Where(s => !w.Knows(s)))
                if (!w.CanResearch(step) || w.Do(CommandType.Research, (int)step) <= 0) wrong.Add($"{step}");
        check("Entlang der Wege lässt sich der ganze Baum erforschen", wrong.Count == 0, string.Join(" ", wrong));

        // „Danach“ ist genau das, was man bekommt, und Nachsehen ändert nichts
        string Look(World x) => $"{x.MillRate} {x.MinerKw} {x.MillKw} {x.EnergyOf(EntityKind.Plant, ItemType.Coal)} {x.MaxRateOf(EntityKind.Plant, ItemType.Coal)} {x.HelperSpeed} {x.HelperReach} {x.HelperCount} {x.LabPoints} {x.CableLossPpm} {x.PoleReach} {x.PoleLink} {x.MinerRate(4)} {x.CleanAirCells} {x.HasCameras}";
        var bad = new List<string>();
        foreach (var t in ResearchTree.All.Where(t => t.Ready))
        {
            var a = Small(); ulong sum = a.Checksum(); string now = Look(a), then = a.With(t.Tech, true, Look);
            if (Look(a) != now || a.Checksum() != sum) bad.Add($"{t.Name} verändert");
            a.Learn(t.Tech);
            if (Look(a) != then) bad.Add($"{t.Name}: {then} statt {Look(a)}");
            if (a.With(t.Tech, false, Look) != now) bad.Add($"{t.Name}: vorher {now}");
        }
        check("Vorher und nachher stimmen für jede Stufe", bad.Count == 0, string.Join("; ", bad.Take(3)));

        World dry = Small(), wet = Small(); dry.Wet = false; wet.Wet = true;
        check("Neu ist nur, was vorher nicht ging: Rohre stehen bei Öl nur ohne Wasser dabei", dry.NewWith(Tech.Oil).Contains(EntityKind.Pipe) && !wet.NewWith(Tech.Oil).Contains(EntityKind.Pipe) && wet.NewWith(Tech.Oil).Contains(EntityKind.OilPlant), string.Join(" ", wet.NewWith(Tech.Oil)));
        wet.Learn(Tech.Oil);
        check("  auch nachdem es erforscht ist", !wet.NewWith(Tech.Oil).Contains(EntityKind.Pipe) && wet.NewWith(Tech.Oil).Contains(EntityKind.OilPlant), "");

        // Wartezeit: gerechnet und gemessen
        var lab = Small(); lab.TryPlace(EntityKind.Plant, 10, 5, Dir.East); AddLab(lab, lab.Plants[0]); Go(lab, 660); lab.Points = 0; // gemittelt wird über zehn Sekunden
        double minutes = lab.MinutesUntil(Tech.Cameras); int ticks = 0;
        while (lab.Points < ResearchTree.Of(Tech.Cameras).Points && ticks < 40_000) { Go(lab, 20); ticks += 20; }
        check("Die Wartezeit stimmt auf 5 %", Math.Abs(ticks / 60.0 / World.TicksPerSecond / minutes - 1) < 0.05, $"gerechnet {minutes:F1}, gemessen {ticks / 60.0 / World.TicksPerSecond:F1} Minuten");
        check("Ist alles da, wartet man nicht", lab.MinutesUntil(Tech.Cameras) == 0, $"{lab.MinutesUntil(Tech.Cameras)}");
        check("Ohne Labor und ohne Proben gibt es keine Zahl", double.IsInfinity(Small().MinutesUntil(Tech.Cameras)) && double.IsInfinity(lab.MinutesUntil(Tech.Wind)), "");
    }

    static void Saving(Action<string, bool, string> check)
    {
        int apart = 0, compared = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = new Random(seed); var w = Fresh(seed);
            w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 65 / 100);
            Plants(w, 0, 3); Plants(w, 1, 2, EntityKind.Plant);
            foreach (var p in w.Plants.ToArray()) AddLab(w, p, 1);
            for (int round = 0; round < 5; round++)
            {
                for (int t = 200 + r.Next(300); t > 0; t--) { if (r.Next(12) == 0) foreach (var p in w.Plants) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + r.Next(4)); w.Step(); }
                if (round == 1) w.Do(CommandType.SetLabs, r.Next(3));
                if (round == 2) { w.Points = 5000; w.GiveProbes(Probe.White, 90); w.Do(CommandType.Research, (int)Tech.FastRotors); w.Do(CommandType.Research, (int)Tech.HotBoilers); w.Do(CommandType.Research, (int)Tech.Instruments); w.Do(CommandType.Research, (int)Tech.SmokeFilters); }
                var loaded = SaveGame.Read(SaveGame.Write(w)); compared++;
                if (SaveGame.Write(loaded) != SaveGame.Write(w)) { apart++; continue; }
                for (int t = 0; t < 300; t++)
                {
                    if (t % 40 == 0) foreach (var x in new[] { w, loaded }) foreach (var p in x.Plants) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + 2);
                    w.Step(); loaded.Step();
                    if (w.Checksum() != loaded.Checksum()) { apart++; break; }
                }
            }
        }
        check("Geladenes Spiel mit Laboren läuft genauso weiter", apart == 0, $"{compared} Vergleiche, {apart} auseinander");

        var old = Fresh(); old.LabsFree = false; Go(old, 50);
        var node = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(old))!.AsObject(); node.Remove("Research");
        foreach (var p in node["Plants"]!.AsArray()) p!.AsObject().Remove("FeedsLabs");
        var back = SaveGame.Read(node.ToJsonString());
        check("Spielstand von vor der Forschung lädt", !back.LabsFree && back.Labs.Count == 0 && back.Points == 0 && back.Cities.All(c => c.SmokeRadius == c.Type.CleanAirRadius), "");
        {   // Echter Spielstand aus Version 0.9: Bauplan gespeichert, Bauaufträge offen, übriger Strom verkauft, noch keine Forschung
            using var file = new StreamReader(typeof(ResearchTests).Assembly.GetManifestResourceStream("0.9.json")!);
            var w = SaveGame.Read(file.ReadToEnd());
            long money = w.Money, earned = w.Earned;
            check("Spielstand aus 0.9 lädt", w.Blueprints.Count == 1 && w.Orders.Count > 0 && w.SurplusIncome > 0 && w.Labs.Count == 0 && ResearchTree.All.All(t => !w.Knows(t.Tech)), $"{money} $, {w.Orders.Count} Aufträge");
            for (int i = 0; i < 20 * 600; i++) { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); }
            check("und das Labor ist darin frei", w.LabsFree && w.Earned > earned && w.Cities.Where(c => c.Connected && c.FullyLit).All(c => w.ProbesOf(ResearchTree.ProbeOf(c.Type)) > 0) && w.Cities.Any(c => c.Connected && c.FullyLit), $"{w.Earned - earned} $ verdient");
            var again = SaveGame.Read(SaveGame.Write(w));
            check("Neu gespeichert bleibt er gleich", again.Checksum() == w.Checksum(), "");
        }
    }

    /// <summary>Wild gebaute Netze aus Kraftwerken, Masten, Kabeln und Laboren. Die Bilanz muss in jedem Tick stimmen.</summary>
    static void Fuzz(Action<string, bool, string> check)
    {
        var found = new string?[80]; var worked = new long[80];
        Parallel.For(0, found.Length, seed =>
        {
            var r = new Random(seed); var w = Small();
            w.City.SetSteps(r.Next(1, w.City.MaxSteps));
            for (int i = 0; i < r.Next(3); i++) w.Learn((Tech)new[] { (int)Tech.WidePoles, (int)Tech.HighVoltage, (int)Tech.ThriftyMotors }[r.Next(3)]);
            Plants(w, 0, r.Next(3), EntityKind.Plant);
            EntityKind[] kinds = [EntityKind.Plant, EntityKind.Plant2, EntityKind.Lab, EntityKind.Lab, EntityKind.Pole, EntityKind.Pole, EntityKind.Pole, EntityKind.Miner, EntityKind.Mill];
            for (int t = 0; t < 1500; t++)
            {
                if (t % 5 == 0)
                {
                    int x = r.Next(w.Width), y = r.Next(w.Height);
                    if (r.Next(3) == 0) { var d = (Dir)r.Next(4); for (int i = 0; i < 12; i++) w.TryPlace(EntityKind.Cable, x + i * d.Dx(), y + i * d.Dy(), d); }
                    else if (r.Next(6) == 0) w.Remove(x, y);
                    else w.TryPlace(kinds[r.Next(kinds.Length)], x, y, (Dir)r.Next(4));
                    if (r.Next(20) == 0) w.Do(CommandType.SetLabs, r.Next(3));
                }
                foreach (var p in w.Plants) if (r.Next(25) == 0) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + r.Next(6));
                int steps = w.City.Steps;
                w.Step(); worked[seed] += w.LabKw;
                if (Broken(w, steps != w.City.Steps) is { } b) { found[seed] = $"Karte {seed}, Tick {t}: {b}"; return; }
            }
        });
        check("Wilde Netze: Die Strombilanz stimmt immer", found.All(f => f == null), found.FirstOrDefault(f => f != null) ?? $"{found.Length} Netze, in {worked.Count(x => x > 0)} liefen Labore");
        check("Dabei laufen in vielen Netzen Labore", worked.Count(x => x > 0) > found.Length / 2, "");
    }
}
