using Fabrik.Sim;
using static WindTests;

/// <summary>Wer nimmt dem Kraftwerk unterwegs Kohle weg? Öfen an einem oder zwei Bändern, am eigenen Ast und quer davor, eine Industriestadt am selben Band und ein altes Kraftwerk am Mast.</summary>
static class CoalEaterTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, TwoBelts, OwnBranch, Town, OnPoles);

    static void Cut(World w, int x, int y) { (w.Player.X, w.Player.Y) = (x + 0.5, y + 0.5); w.Remove(x, y); }
    static void Swap<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity { Cut(w, x, y); Put<T>(w, k, x, y, d); }

    /// <summary>Ein Kraftwerk mit Minen am Band y 30, zwei Solarfelder und zwei Städte. Noch ohne Verbraucher am Band.</summary>
    static World Base(int mines, int goal, CityType? type = null, int sun = 2, Action<World>? before = null)
    {
        var w = DealYards.Land(City.Square(150, 16, CityPlans.Of(0, 1) with { GoalKw = goal, Type = type ?? CityTypes.Small }), DealYards.Town(150, 56, 5_000)); before?.Invoke(w);
        DealYards.Line(w, 4, 30, Dir.East, 76); DealYards.Mines(w, 4, 30, mines); DealYards.Plant(w, 80, 29); Wire(w, 84, 30, 110, 30); Wire(w, 110, 4, 110, 29); Wire(w, 110, 31, 110, 41); Wire(w, 111, 20, 149, 20);
        for (int i = 0; i < sun; i++) DealYards.Solar(w, 112 + 9 * i, 24); if (sun > 0) Wire(w, 111, 28, 111 + 9 * sun, 28);
        w.Boost(2); foreach (var c in w.Cities) c.SetSteps(1); return w;
    }
    static void Poles(World w, int y) { for (int x = 44; x < 107; x += 6) Put<Pole>(w, EntityKind.Pole, x, y); for (int k = y; k > 32; k -= 6) Put<Pole>(w, EntityKind.Pole, 109, k); }

    /// <summary>So lange war die erste Stadt an den letzten Tagen dunkel, und so viel Strom brachte ihr Kraftwerk davon höchstens auf Dauer. Die Öfen haben immer Erz.</summary>
    static (int Dark, int Steps, long Said, long Came) Watch(World w, int days, int last)
    {
        int dark = 0; long got = 0; int from = (days - last) * World.DayTicks; var p = w.Plants[0];
        for (int t = 0; t < days * World.DayTicks; t++)
        {
            if (t % 20 == 0) foreach (var o in w.Factories) { o.Stock[(int)ItemType.IronOre] = 12; o.Output = 0; }
            w.Step(); if (t >= from && w.Cities[0].SuppliedKw < w.Cities[0].DemandKw) dark++;
        }
        int steps = w.Cities[0].Steps; long said = w._coalWayRestKw[w._coalWay[0]];
        for (int t = 0; t < 8_000; t++) { if (t % 20 == 0) foreach (var o in w.Factories) { o.Stock[(int)ItemType.IronOre] = 12; o.Output = 0; } w.Step(); if (t >= 2_000) got += (long)p.Coal * w.EnergyOf(p.Kind, ItemType.Coal) + p.LoadKw; p.Coal = 0; }
        return (dark, steps, said, got / 6_000);
    }

    /// <summary>Jeder Ofen liegt an zwei Bändern. Er holt alles von dem, das zuerst dran ist, und das hängt daran, was zuerst gebaut wurde.</summary>
    static void TwoBelts(Checker Check)
    {
        World Two(int ovens, bool other)
        {
            var w = Base(8, 60_000, before: other ? Second : null); if (!other) Second(w); DealYards.Mines(w, 24, 33, 1); Poles(w, 41);
            for (int i = 0; i < ovens; i++)
            {
                int x = 44 + 5 * i; Swap<Splitter>(w, EntityKind.Splitter, x, 30); DealYards.Line(w, x, 31, Dir.South, 2); Swap<Crossing>(w, EntityKind.Crossing, x, 33); DealYards.Line(w, x, 34, Dir.South, 2);
                if (i == ovens - 1) { Swap<Belt>(w, EntityKind.Belt, x + 2, 33, Dir.South); for (int q = x + 3; q < 70; q++) Cut(w, q, 33); } else Swap<Splitter>(w, EntityKind.Splitter, x + 2, 33);
                DealYards.Line(w, x + 2, 34, Dir.South, 2); Put<Works>(w, EntityKind.Furnace, x, 36, Dir.South);
            }
            return w;
        }
        static void Second(World w) => DealYards.Line(w, 24, 33, Dir.East, 46);
        var rows = new List<string>(); bool lit = true, fits = true;
        foreach (bool other in new[] { false, true })
        {
            var w = Two(4, other); var (dark, steps, said, came) = Watch(w, 7, 3); lit &= dark == 0 && steps > 8 && w.Factories.All(f => f.Feeder != null); fits &= came >= said * 0.98; rows.Add($"{(other ? "das zweite Band" : "das Kraftwerksband")} zuerst: {steps} Stockwerke, dunkel {dark} Ticks, gerechnet {said}, angekommen {came} kW");
        }
        Check("Öfen an zwei Bändern: Die Stadt bleibt nachts hell, egal welches Band zuerst gebaut wurde", lit, string.Join("; ", rows));
        Check("Öfen an zwei Bändern: Es ist nie mehr gerechnet, als ankommt", fits, string.Join("; ", rows));
    }

    /// <summary>Alle Öfen hängen am eigenen Ast hinter einem Splitter: Dem Kraftwerk bleibt trotzdem die Hälfte. Steht ein Ofen quer davor, nimmt er nichts.</summary>
    static void OwnBranch(Checker Check)
    {
        World Branch(int mines, int ovens)
        {
            var w = Base(mines, 60_000); Swap<Splitter>(w, EntityKind.Splitter, 40, 30); DealYards.Line(w, 40, 31, Dir.South, 3); DealYards.Line(w, 40, 34, Dir.East, 4); Poles(w, 41);
            for (int i = 0, x = 44; i < ovens; i++, x += 5)
            {
                if (i == ovens - 1) Put<Belt>(w, EntityKind.Belt, x, 34, Dir.South); else { Put<Splitter>(w, EntityKind.Splitter, x, 34); DealYards.Line(w, x + 1, 34, Dir.East, 4); }
                Put<Belt>(w, EntityKind.Belt, x, 35, Dir.South); Put<Works>(w, EntityKind.Furnace, x - 1, 36, Dir.South);
            }
            return w;
        }
        var rows = new List<string>(); bool good = true;
        foreach (var (mines, ovens) in new[] { (4, 6), (6, 7), (8, 3) })
        {
            var w = Branch(mines, ovens); var (dark, steps, said, came) = Watch(w, 5, 2); good &= dark == 0 && said <= came * 1.02 && said >= came * 0.9 && steps > 3 && w.Factories.All(f => f.Feeder != null);
            rows.Add($"{mines} Minen, {ovens} Öfen: {steps} Stockwerke, dunkel {dark} Ticks, gerechnet {said}, angekommen {came} kW");
        }
        Check("Öfen am eigenen Ast: Dem Kraftwerk bleibt sein Anteil, und damit wird gerechnet", good, string.Join("; ", rows));

        var side = Base(6, 60_000); for (int i = 0; i < 3; i++) { int x = 44 + 6 * i; Swap<Splitter>(side, EntityKind.Splitter, x, 30); DealYards.Line(side, x, 31, Dir.South, 2); Put<Works>(side, EntityKind.Furnace, x, 33); } Poles(side, 38); side.Step();
        Check("Ofen quer vor dem Band: Er nimmt nichts, also geht auch nichts ab", side.Factories.All(f => f.Feeder != null) && side._coalWayRestKw[0] == side._coalWayKw[0] && side._coalWayKw[0] > 20_000, $"{side._coalWayRestKw[0]} von {side._coalWayKw[0]} kW");
    }

    /// <summary>Ein Abzweig vom Band des Kraftwerks führt in die Industriestadt. Je größer sie wird, desto mehr Kohle nimmt sie ihm weg, mit Sonne und ohne.</summary>
    static void Town(Checker Check)
    {
        World Hungry(int mines, int sun) { var w = Base(mines, 100_000, CityTypes.Drawn[1], sun); Swap<Splitter>(w, EntityKind.Splitter, 62, 30); DealYards.Line(w, 62, 29, Dir.North, 11); DealYards.Line(w, 62, 18, Dir.East, 88); return w; }
        var rows = new List<string>(); bool lit = true;
        foreach (var (mines, sun) in new[] { (12, 2), (12, 0), (6, 2), (6, 0) })
        {
            var w = Hungry(mines, sun); var (dark, steps, _, _) = Watch(w, 12, 3); var c = w.Cities[0]; lit &= dark == 0 && c.CoalGot > 200 && steps > 3 * mines / 2;
            rows.Add($"{mines} Minen, {(sun > 0 ? "mit" : "ohne")} Sonne: {steps} Stockwerke, dunkel {dark} Ticks, {c.CoalGot} Kohle");
        }
        Check("Industriestadt am Band des Kraftwerks: Sie wächst nur so weit, wie ihm genug Kohle bleibt", lit, string.Join("; ", rows));

        var grown = Hungry(12, 2); grown.Step(); long first = grown._coalWayKw[0]; grown.Cities[0].SetSteps(grown.Cities[0].MaxSteps / 2); grown.Step(); grown.Step(); long half = grown._coalWayKw[0];
        grown.Cities[0].SetSteps(grown.Cities[0].MaxSteps); grown.Step(); grown.Step(); long done = grown._coalWayKw[0];
        Check("Industriestadt am Band des Kraftwerks: Je größer sie ist, desto mehr geht ab, und fertig gebaut nimmt sie nichts mehr", first > half + 8_000 && done > first, $"{first}, halb {half}, fertig {done} kW");
    }

    /// <summary>Ein altes Kraftwerk ohne Kabel steht noch am Mast der Minen: Es verbrennt nur, was die Fabrik dort braucht.</summary>
    static void OnPoles(Checker Check)
    {
        World Old(bool pole)
        {
            var w = Base(8, 100_000); foreach (var m in w.Miners) m.OwnPower = false; for (int x = 6; x < 84; x += 5) Put<Pole>(w, EntityKind.Pole, x, 33);
            Swap<Splitter>(w, EntityKind.Splitter, 40, 30); DealYards.Line(w, 40, 31, Dir.South, 9); DealYards.Plant(w, 39, 40).Dir = Dir.South; if (pole) Put<Pole>(w, EntityKind.Pole, 38, 38); return w;
        }
        var with = Old(true); var without = Old(false); var a = Watch(with, 5, 2); var b = Watch(without, 5, 2);
        Check("Altes Kraftwerk ohne Kabel am Mast: Der Stadt geht nur ab, was die Fabrik braucht", a.Dark == 0 && b.Dark == 0 && with.Plants[1] is { HasUse: true, ReachesCity: false } && a.Steps >= b.Steps * 8 / 10 && b.Steps > 10, $"Stockwerke {a.Steps} mit Mast, {b.Steps} ohne, dunkel {a.Dark} und {b.Dark} Ticks");
    }
}
