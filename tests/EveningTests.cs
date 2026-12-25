using System.Collections.Concurrent;
using Fabrik.Sim;

/// <summary>
/// Teil "abend" [Karten]: lange Spiele mit vielen Städten über mehrere Tage, dabei fällt immer wieder etwas aus. Geprüft wird die Regel für den Abend (erst
/// bekommt jede Stadt so viel wie am Tag, dann den Aufschlag) und die fürs Wachsen (keine Stadt wächst in Strom hinein, der morgens fehlt).
/// Teil "bandwerk" [Karten]: in laufende Fabriken Splitter und Brücken einsetzen, danach muss jedes Kraftwerk genauso viel Kohle bekommen wie ohne.
/// </summary>
static class EveningTests
{
    static World Factory(int seed, int plants, bool wind, out Site site, Difficulty d = Difficulty.Normal)
    {
        site = new Site(seed, Biomes.All[seed % Biomes.All.Count], d); var w = site.World;
        w.Money = long.MaxValue / 8; w.CoalMined = MillRules.CoalToUnlock; w.SecondStageSeen = true;
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries }) w.Learn(t);
        for (int i = 0; i < 5; i++) { w.TryBuy(Upgrade.CableCapacity); w.TryBuy(Upgrade.BeltSpeed); }
        foreach (var c in w.Cities)
            for (int i = 0; i < plants; i++)
                if (site.Find(EntityKind.Plant, 6, Site.Middle(c, true), Site.Middle(c, false), 160, 24) is { } l && site.Build(l) is { } p) { site.Connect(p, c); p.Coal = 20; w.CoalMined += 8; } else break;
        foreach (var c in w.Cities) if (!c.Connected) site.Branch(c);
        if (wind) foreach (var c in w.Cities) for (int i = 0; i < 3; i++) site.Raise(i == 2 ? EntityKind.Battery : EntityKind.Turbine2, Site.Middle(c, true), Site.Middle(c, false), 110);
        for (int i = 0; i < 400; i++) w.Step();
        return w;
    }

    public static void Run(int count, Action<string, bool, string> check)
    {
        var bad = new ConcurrentBag<string>(); long evenings = 0, unfair = 0, grown = 0, all = 0, tight = 0, brighter = 0, cities = 0, checkedShort = 0, outages = 0;
        Parallel.For(1, count + 1, new ParallelOptions { MaxDegreeOfParallelism = 3 }, seed =>
        {
            var r = new Random(seed); var w = Factory(seed, 1 + seed % 3, seed % 2 == 0, out _);
            Interlocked.Add(ref cities, w.Cities.Count(c => c.Connected));
            var steps = w.Cities.Select(c => c.Steps).ToArray(); var lit = new bool[w.Cities.Count]; long power = 0; // wer seit dem letzten Ausfall tagsüber schon hell war, und mit wie viel Kraftwerksleistung
            for (int t = 0; t < 3 * World.DayTicks; t++)
            {
                if (seed % 3 != 0 && r.Next(9_000) == 0 && w.Plants.Count > 3) { var p = w.Plants[r.Next(w.Plants.Count)]; w.Remove(p.X, p.Y); Array.Clear(lit); power = 0; Interlocked.Increment(ref outages); }
                w.Step();
                if (w.Tick % 10 != 0) continue;
                string where = $"Karte {seed}, Tick {w.Tick}";
                for (int i = 0; i < w.Cities.Count; i++)
                {
                    var c = w.Cities[i];
                    if (c.Steps < steps[i]) { bad.Add($"{where}: {c.Name} schrumpft von {steps[i]} auf {c.Steps}"); return; }
                    if (c.Steps > steps[i] && c.LoadPercent > 100) Interlocked.Increment(ref grown);
                    if (c.Steps > steps[i]) Interlocked.Increment(ref all);
                    steps[i] = c.Steps;
                    if (c.ReachKw < 0 || c.SpareKw < 0 || c.GrowsToKw < c.DayKw || c.LacksForLevelKw < 0) { bad.Add($"{where}: {c.Name} reicht {c.ReachKw}, frei {c.SpareKw}, wächst bis {c.GrowsToKw} von {c.DayKw}, fehlt {c.LacksForLevelKw}"); return; }
                }
                // Ungerecht wäre: Eine Stadt bekommt mehr als am Tag, eine andere im selben Netz nicht einmal das. Hinter einem vollen Kabel darf das sein
                if (w.Cities.Any(c => c.LoadPercent > 100)) Interlocked.Increment(ref evenings);
                if (!w.Settled) continue;
                if (w.Turbines.Count == 0 && w.Cities.All(c => c.LoadPercent <= 100))
                    for (int i = 0; i < lit.Length; i++) if (w.Cities[i] is { Connected: true, FullyLit: true, Contract: null } && !lit[i]) { lit[i] = true; power = Math.Max(power, w.Plants.Sum(p => (long)p.AvailableKw)); Interlocked.Increment(ref brighter); }
                if (w.Cities.Any(c => c.Connected && c.SuppliedKw > c.DayKw) && w.Cities.Any(c => c.Connected && c.SuppliedKw < c.DemandKw && c.SuppliedKw >= c.DayKw)) Interlocked.Increment(ref tight);
                foreach (var c in w.Cities)
                {
                    if (!c.Connected || c.Contract != null || c.SuppliedKw >= Math.Min(c.DemandKw, c.DayKw) - Floor(c)) continue;
                    Interlocked.Increment(ref checkedShort);
                    int at = w.Cities.ToList().IndexOf(c);
                    if (lit[at] && c.LoadPercent <= 100 && w.Plants.Sum(p => (long)p.AvailableKw) >= power) { bad.Add($"{where}: {c.Name} war hell, ohne Ausfall fehlt ihr tagsüber Strom: {c.SuppliedKw} von {c.DemandKw} kW, {string.Join(", ", w.Plants.GroupBy(p => p.Limit).Select(g => $"{g.Count()}x {g.Key}"))}"); return; }
                    foreach (var o in w.Cities) if (o != c && o.Connected && o.Contract == null && w.SameNet(o, c) && o.SuppliedKw > o.DayKw + Floor(o) && !w.Plants.Any(p => p.Limit == PlantLimit.CableFull)) Interlocked.Increment(ref unfair);
                }
            }
        });
        foreach (string b in bad.Take(10)) Console.WriteLine("       " + b);
        check($"Viele Städte über drei Tage ({count} Karten)", bad.IsEmpty, $"{cities} Städte am Netz, {evenings} Blicke am Abend, {outages} Ausfälle, {all} mal gewachsen, davon {grown} am Abend, {tight} Blicke mit zu wenig für jeden Aufschlag, {brighter} mal hell geworden und geblieben");
        check("Abends bekommt keine Stadt den Aufschlag, solange einer anderen der Strom vom Tag fehlt", unfair == 0, $"{unfair} von {checkedShort} Blicken auf Städte mit zu wenig Strom");
    }
    static int Floor(City c) => c.Plan.GoalKw / Math.Max(1, c.MaxSteps) * 40;

    // ---- Splitter und Brücken in laufenden Fabriken ----

    public static void Belts(int count, Action<string, bool, string> check)
    {
        var bad = new ConcurrentBag<string>(); long set = 0, burned = 0;
        Parallel.For(1, count + 1, new ParallelOptions { MaxDegreeOfParallelism = 3 }, seed =>
        {
            var r = new Random(seed); var plain = Factory(seed, 2, false, out _); for (int i = 0; i < 6_000; i++) plain.Step();
            var built = SaveGame.Read(SaveGame.Write(plain)); plain = SaveGame.Read(SaveGame.Write(plain)); int n = 0;
            // Nur mitten in geraden Strecken, wo von der Seite nichts dazukommt. Dort darf man keinen Unterschied merken
            foreach (var b in built.Belts.ToArray())
            {
                var side = b.Dir.Next(); var back = side.Opposite(); int x = b.X, y = b.Y;
                bool Quiet(Dir d) => built.At(x + d.Dx(), y + d.Dy()) is null or Pole;
                if (built.At(x + b.Dir.Dx(), y + b.Dir.Dy()) is not Belt f || f.Dir != b.Dir || built.At(x - b.Dir.Dx(), y - b.Dir.Dy()) is not Belt e || e.Dir != b.Dir || !Quiet(side) || !Quiet(back) || r.Next(2) == 0) continue;
                var kind = r.Next(2) == 0 ? EntityKind.Splitter : EntityKind.Crossing;
                if (built.TryPlace(kind, x, y, kind == EntityKind.Splitter ? b.Dir : b.Dir.Dy() == 0 ? Crossing.DirOf(b.Dir, Dir.South) : Crossing.DirOf(Dir.East, b.Dir))) n++;
                else { bad.Add($"Karte {seed}: {kind} passt nicht auf das Band {x},{y}"); return; }
            }
            Interlocked.Add(ref set, n);
            long before = built.CoalBurned;
            for (int t = 0; t < 24_000; t++)
            {
                plain.Step(); built.Step();
                if (t % 200 == 0 && JunctionTests.Odd(built) is { } odd) { bad.Add($"Karte {seed}, Schritt {t}: {odd}"); return; }
                if (t == 9_000) built = SaveGame.Read(SaveGame.Write(built));
            }
            Interlocked.Add(ref burned, built.CoalBurned - before);
            // Je Platz im Splitter liegt etwas mehr oder weniger auf dem Weg, mehr Unterschied darf nicht sein
            for (int i = 0; i < plain.Plants.Count; i++)
                if (Math.Abs((plain.Plants[i].Coal) - (long)built.Plants[i].Coal) > 12) { bad.Add($"Karte {seed}: Kraftwerk {i} hat {built.Plants[i].Coal} statt {plain.Plants[i].Coal} Kohle"); return; }
            if (Math.Abs(plain.CoalMined - built.CoalMined) > 6 * plain.Plants.Count || Math.Abs(plain.CoalBurned - built.CoalBurned) > 6 * plain.Plants.Count) bad.Add($"Karte {seed}: gefördert {built.CoalMined} statt {plain.CoalMined}, verbrannt {built.CoalBurned} statt {plain.CoalBurned}");
        });
        foreach (string b in bad.Take(10)) Console.WriteLine("       " + b);
        check($"Splitter und Brücken in laufenden Fabriken bremsen nichts ({count} Karten)", bad.IsEmpty && set > count, $"{set} eingesetzt, {burned} Kohle verbrannt, {bad.Count} Karten weichen ab");
    }

    /// <summary>Spielt einen Stand einen Tag weiter, ohne etwas zu tun. Zum Vergleich zweier Fassungen, "vergleich DATEI".</summary>
    public static void Compare(string file)
    {
        var w = SaveGame.Read(File.ReadAllText(file)); long earned = w.Earned; var dark = new int[w.Cities.Count]; var before = w.Cities.Select(c => c.Steps).ToArray();
        for (int t = 0; t < World.DayTicks; t++) { w.Step(); for (int i = 0; i < dark.Length; i++) if (w.Cities[i].Connected && !w.Cities[i].FullyLit) dark[i]++; }
        Console.WriteLine($"{Path.GetFileName(file),-26} verdient {w.Earned - earned,9} $, " + string.Join("; ", w.Cities.Select((c, i) => (c, i)).Where(q => q.c.Connected).Select(q => $"{q.c.Name}: {before[q.i]}->{q.c.Steps}/{q.c.MaxSteps}, dunkel {dark[q.i] * 100 / World.DayTicks} %")));
    }
}
