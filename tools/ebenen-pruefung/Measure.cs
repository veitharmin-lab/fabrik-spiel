using System.Diagnostics;
using Fabrik.Ebenen;
using Fabrik.Sim;

/// <summary>Misst Laufzeit und Speicher, von der heutigen Größe bis weit darüber.</summary>
static class Measure
{
    static long Memory() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }

    /// <param name="each">so viele Werke je Brett, ein Brett je Land, Kontinent und Planet</param>
    static LevelWorld World(int boards, int each, double touched, Random r, out long machines, out int changes)
    {
        var w = new LevelWorld { Coins = long.MaxValue / 4 }; machines = 0; changes = 0;
        var all = new[] { PlanBook.HeatStore, PlanBook.HeatStoreContinent, PlanBook.HeatStorePlanet };
        for (int b = 0; b < boards; b++)
        {
            int kind = b == 0 ? 2 : b <= Math.Max(1, boards / 20) ? 1 : 0; // ein Planet, einige Kontinente, der Rest Länder
            w.Countries.Add(new Country(b, 4_600 * each, 1_500 * each));
            for (int i = 0; i < each; i++)
            {
                var p = w.Place(all[kind], b, i, 0); machines += p.Plan.Machines;
                for (int k = 0, n = (int)Math.Ceiling(p.Plan.Machines * touched); k < n; k++)
                {
                    var (plan, path) = (p.Plan, PartPath.Whole);
                    while (plan.Children.Length > 0) { int c = r.Next(plan.Children.Length - plan.Free); path = path.Child(c); plan = plan.Children[c]; }
                    w.Do(Act.Switch, p.Id, path);
                }
                changes += p.Changes.Count;
            }
        }
        return w;
    }

    /// <summary>Kürzeste von fünf Messungen in Mikrosekunden, die anderen stört nur der Rechner.</summary>
    static double Best(Action run) { double best = double.MaxValue; for (int i = 0; i < 5; i++) { var t = Stopwatch.StartNew(); run(); best = Math.Min(best, t.Elapsed.TotalMicroseconds); } return best; }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Single(int n)
    {
        long before = Memory(); var all = new Machine[n]; for (int i = 0; i < n; i++) all[i] = new Machine { Mw = 250 };
        long size = Memory() - before; const int seconds = 50;
        double step = Best(() => { for (int s = 0; s < seconds; s++) foreach (var m in all) if (m.On) { m.Load = Math.Min(m.Mw, m.Mw * (s % 100) / 100 + 1); m.Done += m.Load; m.Wear++; } }) / seconds;
        Console.WriteLine($"{"jede Maschine einzeln, einmal je Sekunde",-46}{n,12:n0}{"",10}{step,10:n1} µs{"",11}{size / 1e6,8:n2} MB");
        GC.KeepAlive(all);
    }

    sealed class Machine { public required int Mw; public bool On = true; public long Done; public int Load, Wear; }

    public static void Run(string? save)
    {
        Console.WriteLine($"{Environment.ProcessorCount} Kerne, {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}, alles auf einem Kern gerechnet");
        World(3, 20, 0.01, new Random(1), out _, out _).Run(200_000); // warmlaufen
        Console.WriteLine($"{"Welt",-46}{"Maschinen",12}{"Abweich.",10}{"je Sekunde",13}{"Schalten",11}{"Speicher",11}{"Spielstand",12}{"Laden",9}");
        foreach (var (name, boards, each, touched) in new[] { ("wie heute: 3 Karten mit je 40 Werken", 3, 40, 0.0), ("dasselbe, jede 100. Maschine verstellt", 3, 40, 0.01), ("21 Karten mit je 60 Werken, 1 % verstellt", 21, 60, 0.01), ("201 Karten mit je 60 Werken, 1 % verstellt", 201, 60, 0.01) })
        {
            long before = Memory();
            var w = World(boards, each, touched, new Random(1), out long machines, out int changes);
            long size = Memory() - before;
            const int seconds = 1_000; double step = Best(() => w.Run(seconds * LevelWorld.TicksPerSecond)) / seconds;
            var planet = w.Facilities[0]; var at = PartPath.Parse(boards > 0 ? "3.5.2.1.2" : ""); const int times = 2_000;
            double change = Best(() => { for (int i = 0; i < times; i++) w.Do(Act.Switch, planet.Id, at, i % 2 == 1); }) / times;
            string json = LevelSave.Write(w); double load = Best(() => LevelSave.Read(json)) / 1000;
            Console.WriteLine($"{name,-46}{machines,12:n0}{changes,10:n0}{step,10:n1} µs{change,8:n1} µs{size / 1e6,8:n2} MB{json.Length / 1e3,9:n0} kB{load,6:n0} ms");
            GC.KeepAlive(w);
        }

        // Zum Vergleich: jede Maschine als eigenes Ding, das jede Sekunde rechnet
        foreach (int n in new[] { 117_600, 614_880 }) Single(n);

        {   // Das Innere ausklappen, wie beim Hineinzoomen
            var w = World(1, 1, 0, new Random(1), out _, out _); var p = w.Place(PlanBook.HeatStore, 0, 9, 9); const int times = 2_000;
            var t = Stopwatch.StartNew(); int parts = 0; for (int i = 0; i < times; i++) parts = Inside.Of(p).Count;
            Console.WriteLine($"Ein Speicher aufgeklappt: {parts} Teile in {t.Elapsed.TotalMicroseconds / times:n1} µs");
        }

        if (save == null) return;
        {   // Die echte Fabrik: so viel kostet eine Region, die wirklich läuft
            long before = Memory(); string json = File.ReadAllText(save); var t = Stopwatch.StartNew(); var w = SaveGame.Read(json); double load = t.Elapsed.TotalMilliseconds;
            w.Run(200); long size = Memory() - before - json.Length * 2; const int ticks = 2_000; t.Restart(); w.Run(ticks); double step = t.Elapsed.TotalMilliseconds / ticks;
            Console.WriteLine($"Echte Region aus {Path.GetFileName(save)}: {w.Belts.Count + w.Cables.Count:n0} Bänder und Kabel, {step * 1000:n0} µs je Tick, also {step * LevelWorld.TicksPerSecond:n2} ms je Sekunde, {size / 1e6:n1} MB, Laden {load:n0} ms");
            GC.KeepAlive(w);
        }
    }
    static void Run(this World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
}
