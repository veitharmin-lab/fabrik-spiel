using Fabrik.Sim;

/// <summary>
/// Was an den Kraftwerken der ersten Städte sonst noch hängt: eine Fabrik aus Minen, eine zweite Stadt an denselben Minen, ein Bunker, der sich erst füllt.
/// </summary>
static class FirstTownShared
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second;

    internal static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity
    {
        if (k == EntityKind.Plant3) w.Learn(Tech.Purification);
        return w.TryPlace(k, x, y, d) && w.At(x, y) is T e ? e : throw new Exception($"{k} passt nicht auf {x}, {y}");
    }
    internal static void Line(World w, int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) Put<Belt>(w, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d); }
    internal static void Cable(World w, int x, int y, int to) { for (; x < to; x++) if (!w.TryPlace(EntityKind.Cable, x, y, Dir.East)) throw new Exception($"Kabel passt nicht auf {x}, {y}"); }

    /// <summary>Ein Band nach Osten, daran Minen ohne eigenen Strombedarf mit zusammen so vielen Feldern Kohle.</summary>
    internal static void Mines(World w, int x, int y, int cells, int length)
    {
        Line(w, x, y, Dir.East, length);
        for (int i = 0; i < cells / 4; i++)
        {
            int mx = x + i / 2 * 2, my = i % 2 == 0 ? y - 2 : y + 1; w.PutCoal(mx, my, 2);
            Put<Miner>(w, EntityKind.Miner, mx, my, i % 2 == 0 ? Dir.South : Dir.North).OwnPower = true;
        }
    }

    /// <summary>Den ganzen Tag gleich viel Bedarf, damit ein dunkles Fenster hier immer an der Kohle liegt.</summary>
    internal static City Town(int x, int y, int goalMw = 100) => City.Square(x, y, CityPlans.Of(0, 1) with { StartKw = 1000, GoalKw = goalMw * 1000, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } });
    static World Empty(params City[] cities) => Empty(90, cities);
    internal static World Empty(int height, params City[] cities) => new(160, height, 1, new MapData(160, height, 1, Biomes.Meadow) { Start = (4, height - 6) }, cities.ToList()) { Money = 10_000_000, BlueprintsFree = true, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };

    /// <summary>Eine Stadt, die 4 MW will, und so viele Minen mit Strom vom selben Kraftwerk. Wie oft geht sie je Minute ganz aus, und wie viel bekommt die Fabrik?</summary>
    static (double Outs, double Changes, double Factory) WithFactory(int miners, int cells)
    {
        var c = Town(60, 20); var w = Empty(c); c.SetSteps(4); Mines(w, 20, 23, cells, 20); Put<Plant>(w, EntityKind.Plant, 40, 22).Coal = 8; Cable(w, 43, 23, 60);
        for (int i = 0; i < miners; i++) { int x = 23 + i % 10 * 3, y = 30 + i / 10 * 4; w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y, Dir.South); }
        for (int i = 0; i < 27; i++) w.TryPlace(EntityKind.Pole, 25 + i % 9 * 3, 30 + i / 9 * 4, Dir.East);
        w.TryPlace(EntityKind.Pole, 40, 26, Dir.East);
        int outs = 0, changes = 0, last = -1; long got = 0, need = 0;
        for (int t = 0; t < 10 * Minute; t++)
        {
            w.Step(); if (c.Steps != 4) { c.SetSteps(4); w._gridDirty = true; } if (t < 4 * Minute) continue;
            got += w.FactoryKw; need += w.FactoryNeedKw; if (c.SuppliedKw == last) continue;
            if (last >= 0) { changes++; if (c.SuppliedKw == 0) outs++; } last = c.SuppliedKw;
        }
        return (outs / 6.0, changes / 6.0, got / (double)Math.Max(1, need));
    }

    /// <summary>Ein Band, ein Splitter, zwei Kraftwerke, jedes mit eigenem Kabel zu seiner Stadt. Die erste Stadt ist mit so viel MW fertig gebaut, die zweite fängt an.</summary>
    static (World World, City One, City Two) TwoTowns(int done, int goal, int cells)
    {
        var (one, two) = (Town(60, 20, done), Town(60, 50, goal)); var w = Empty(one, two); one.SetSteps(done >= 100 ? 2 : one.MaxSteps); two.SetSteps(2);
        Mines(w, 10, 23, cells, 20); Put<Splitter>(w, EntityKind.Splitter, 30, 23); Line(w, 31, 23, Dir.East, 9); Put<Plant>(w, EntityKind.Plant, 40, 22); Cable(w, 43, 23, 60);
        Line(w, 30, 24, Dir.South, 29); Line(w, 30, 53, Dir.East, 10); Put<Plant>(w, EntityKind.Plant, 40, 52); Cable(w, 43, 53, 60);
        return (w, one, two);
    }

    sealed record Pair(string Name, long CoalKw, int OneKw, int TwoKw, int Dark, int Stuck);

    static Pair Play(int done, int goal, int cells)
    {
        var (w, one, two) = TwoTowns(done, goal, cells); int dark = 0, stuck = 0;
        for (int t = 1; t <= 50 * Minute; t++) // so lange füllen sich das Band zur zweiten Stadt und beide Bunker
        {
            w.Step();
            if (two.StartKw > two.RoomKw || one.StartKw > one.RoomKw) stuck++; // ein Haus begänne, für das der Strom auf Dauer nicht reicht
            if (t > 40 * Minute && !(one.FullyLit && two.FullyLit)) dark++;
        }
        return new($"{done} und {goal} MW an {cells} Feldern", w._coalWayKw[0], one.DemandKw, two.DemandKw, dark, stuck);
    }

    /// <summary>Alle zwei Minuten gespeichert und geladen: Laufen beide gleich weiter?</summary>
    static int Apart(int done, int goal, int cells)
    {
        var w = SaveGame.Read(SaveGame.Write(TwoTowns(done, goal, cells).World)); World? twin = null; int apart = 0; // erst nach dem Laden haben die Städte eine echte Art
        for (int t = 1; t <= 20 * Minute; t++)
        {
            w.Step(); twin?.Step(); if (t % (2 * Minute + 7) != 0) continue;
            if (twin != null && twin.Checksum() != w.Checksum()) apart++;
            twin = SaveGame.Read(SaveGame.Write(w));
        }
        return apart;
    }

    /// <summary>Drei Häuser, frisch angeschlossen, und reichlich Minen: Was sagt das Kraftwerk, während sich der Bunker füllt?</summary>
    static (bool Filling, int Wrong, int Turns) FirstPower(EntityKind kind, int cells)
    {
        var c = Town(60, 20); var w = Empty(c); c.SetSteps(3); Mines(w, 20, 23, cells, 20); var p = Put<Plant>(w, kind, 40, 22); Cable(w, 40 + World.SizeOf(kind), 23, 60);
        bool filling = false; int wrong = 0, turns = 0; PlantLimit last = p.LimitNow;
        for (int t = 0; t < 10 * Minute; t++)
        {
            w.Step(); var now = p.LimitNow; if (now != last) { if (t > 2 * Minute) turns++; last = now; }
            filling |= now == PlantLimit.Filling; if (now == PlantLimit.Remainder && p.RestKw >= c.NextFloorKw && c.NextFloorKw > 0) wrong++;
        }
        return (filling, wrong, turns);
    }

    public static void Run(Action<string, bool, string> Check)
    {
        var works = (from miners in new[] { 6, 9, 14, 20 } from cells in new[] { 4, 8, 12 } select (miners, cells)).AsParallel().AsOrdered().Select(f => (f.miners, f.cells, Got: WithFactory(f.miners, f.cells))).ToList();
        Check("Hängt auch eine Fabrik am Kraftwerk und fehlt Kohle, flackert nicht die ganze Stadt", works.All(f => f.Got.Outs <= 1.5), $"höchstens {works.Max(f => f.Got.Outs):0.0} Mal ganz aus je Minute, Licht wechselt {works.Max(f => f.Got.Changes):0.0} Mal");

        var pairs = new[] { (1, 100, 12), (3, 100, 16), (1, 200, 16), (3, 200, 16), (5, 200, 16), (100, 100, 8), (100, 100, 16), (100, 200, 12) }.AsParallel().AsOrdered().Select(p => Play(p.Item1, p.Item2, p.Item3)).ToList();
        string Names(IEnumerable<Pair> which) => string.Join("; ", which.Select(p => p.ToString()));
        Check("Zwei Städte an denselben Minen brauchen zusammen nicht mehr, als die Minen liefern", pairs.All(p => p.OneKw + p.TwoKw <= p.CoalKw), Names(pairs.Where(p => p.OneKw + p.TwoKw > p.CoalKw)));
        Check("Beide bleiben hell, auch wenn nur eine noch wächst", pairs.All(p => p.Dark <= 10 * Minute / 50), string.Join("/", pairs.Select(p => p.Dark)));
        Check("Die fertige Stadt hält die andere nicht auf", pairs.Where(p => p.OneKw <= 5000).All(p => p.TwoKw >= Math.Min(8000, p.CoalKw - p.OneKw - 2000)), string.Join(", ", pairs.Select(p => $"{p.OneKw}+{p.TwoKw}/{p.CoalKw}")));
        Check("Es beginnt nie ein Haus, für das der Strom auf Dauer nicht reicht", pairs.All(p => p.Stuck == 0), string.Join("/", pairs.Select(p => p.Stuck)));
        var apart = new[] { (1, 100, 12), (3, 200, 16), (100, 100, 8), (100, 200, 12) }.AsParallel().AsOrdered().Select(p => Apart(p.Item1, p.Item2, p.Item3)).ToList();
        Check("Nach dem Laden geht es mit zwei Städten an denselben Minen genau gleich weiter", apart.All(n => n == 0), string.Join("/", apart));

        var firsts = (from kind in new[] { EntityKind.Plant, EntityKind.Plant2, EntityKind.Plant3 } from cells in new[] { 4, 8, 12 } select (kind, cells)).AsParallel().AsOrdered().Select(f => FirstPower(f.kind, f.cells)).ToList();
        Check("Beim ersten Strom sagt das Kraftwerk, dass sich der Bunker füllt", firsts.All(f => f.Wrong == 0) && firsts.Count(f => f.Filling) >= 4, $"{firsts.Count(f => f.Filling)} von {firsts.Count}, falscher Grund {firsts.Max(f => f.Wrong)} Ticks");
        Check("Steht die Anlage, springt der Grund am Kraftwerk nicht hin und her", firsts.All(f => f.Turns <= 3), string.Join("/", firsts.Select(f => f.Turns)));
    }
}
