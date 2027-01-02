using Fabrik.Sim;

/// <summary>
/// Mehrere Kraftwerke und Kabelnetze an denselben Minen: Jede Stadt bekommt ihren Teil der Kohle, keine nimmt der anderen das Licht, und keine bleibt stehen,
/// solange für ein ganzes Haus Kohle übrig ist.
/// </summary>
static class FirstTownNets
{
    const int Minute = 60 * World.TicksPerSecond, Apart = 30;

    /// <summary>Ein Stammband mit Minen, je Stadt ein Splitter und ein Ast nach Osten, daran ein Kraftwerk mit eigenem Kabel.</summary>
    static World Chain(City[] towns, int cells, int cableTo = 60)
    {
        var w = FirstTownShared.Empty(Apart * towns.Length + 40, towns); FirstTownShared.Mines(w, 10, 23, cells, 20);
        for (int i = 0; i < towns.Length; i++)
        {
            int y = 23 + i * Apart;
            if (i < towns.Length - 1) { Put<Splitter>(w, EntityKind.Splitter, 30, y, i == 0 ? Dir.East : Dir.South); Line(w, 31, y, Dir.East, 9); Line(w, 30, y + 1, Dir.South, Apart - 1); } else Line(w, 30, y, Dir.East, 10);
            Put<Plant>(w, EntityKind.Plant, 40, y - 1); Cable(w, 43, y, cableTo);
        }
        return w;
    }
    static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity => FirstTownShared.Put<T>(w, k, x, y, d);
    static void Line(World w, int x, int y, Dir d, int n) => FirstTownShared.Line(w, x, y, d, n);
    static void Cable(World w, int x, int y, int to) => FirstTownShared.Cable(w, x, y, to);
    static City Town(int i, int goalMw = 100, bool done = false, int steps = 1) { var c = FirstTownShared.Town(60, 20 + i * Apart, goalMw); c.SetSteps(done ? c.MaxSteps : steps); return c; }

    /// <summary>Spielt so lange und zählt am Ende, wie oft in den letzten zehn Minuten Fenster dunkel waren.</summary>
    static int Dark(World w, int minutes, params City[] towns)
    {
        int dark = 0; for (int t = 1; t <= minutes * Minute; t++) { w.Step(); if (t > (minutes - 10) * Minute && towns.Any(c => !c.FullyLit)) dark++; }
        return dark;
    }
    static int Load(World w) => w.Cities.Sum(c => c.DemandKw);

    /// <summary>Gleiche Städte an denselben Minen. So viel Kohle bleibt am Ende liegen, und so viele Häuser sind angefangen und werden nicht fertig.</summary>
    static (long Left, int Frozen, int Dark) Equal(int towns, int cells)
    {
        var w = Chain([.. Enumerable.Range(0, towns).Select(i => Town(i))], cells); int dark = Dark(w, 40, [.. w.Cities]);
        return (w._coalWayKw[0] - Load(w), w.Cities.Count(c => c.Builds), dark);
    }

    /// <summary>Die erste Stadt hat dazu ein Kraftwerk an eigenen Minen. Die zweite ist mit so viel MW fertig und lebt nur von den gemeinsamen.</summary>
    static (int Dark, long Left) Own(int shared, int own, int otherMw)
    {
        City a = Town(0, steps: 2), b = Town(1, otherMw, done: true); var w = Chain([a, b], shared);
        FirstTownShared.Mines(w, 32, 35, own, 8); Put<Plant>(w, EntityKind.Plant, 40, 34); Cable(w, 43, 35, 47); for (int y = 24; y < 35; y++) w.TryPlace(EntityKind.Cable, 46, y, Dir.East);
        int dark = Dark(w, 40, a, b); return (dark, w._coalWayKw.Sum() - Load(w));
    }

    /// <summary>Zwei verschieden gut versorgte Kraftwerke an einer Stadt, zusammen mit gerade so viel Kohle, wie sie braucht. Dunkle Ticks, und so lange klagt das gut versorgte über Kohle.</summary>
    static (int Dark, int Wrong) TwoPlants(EntityKind first, int cells, EntityKind second, int more, int mw)
    {
        var c = Town(0, mw, done: true); var w = FirstTownShared.Empty(90, c);
        FirstTownShared.Mines(w, 20, 23, cells, 20); var p = Put<Plant>(w, first, 40, 22); Cable(w, 40 + World.SizeOf(first), 23, 60);
        FirstTownShared.Mines(w, 20, 35, more, 20); Put<Plant>(w, second, 40, 34); int x = 40 + World.SizeOf(second); Cable(w, x, 35, 47); for (int y = 24; y < 35; y++) w.TryPlace(EntityKind.Cable, 46, y, Dir.East);
        int dark = 0, wrong = 0;
        for (int t = 1; t <= 30 * Minute; t++) { w.Step(); if (t <= 10 * Minute) continue; if (!c.FullyLit) dark++; if (p.LimitNow == PlantLimit.LittleCoal) wrong++; }
        return (dark, wrong);
    }

    /// <summary>Am zweiten Kraftwerk hängt nur eine Fabrik aus Minen. Wächst die Stadt am ersten in deren Kohle hinein?</summary>
    static (int Dark, double Factory, long Left) Shop(int cells, int miners)
    {
        var a = Town(0); var w = FirstTownShared.Empty(100, a); FirstTownShared.Mines(w, 10, 23, cells, 20);
        Put<Splitter>(w, EntityKind.Splitter, 30, 23); Line(w, 31, 23, Dir.East, 9); Line(w, 30, 24, Dir.South, 29); Line(w, 30, 53, Dir.East, 10);
        Put<Plant>(w, EntityKind.Plant, 40, 22); Cable(w, 43, 23, 60); Put<Plant>(w, EntityKind.Plant, 40, 52); Cable(w, 43, 53, 46); Put<Pole>(w, EntityKind.Pole, 46, 53);
        for (int i = 0; i < miners; i++) { int x = 50 + i % 10 * 3, y = 56 + i / 10 * 4; w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y, Dir.South); }
        for (int i = 0; i < 33; i++) w.TryPlace(EntityKind.Pole, 49 + i % 11 * 3, 56 + i / 11 * 4, Dir.East);
        long got = 0, want = 0; int dark = 0;
        for (int t = 1; t <= 40 * Minute; t++) { w.Step(); if (t <= 30 * Minute) continue; got += w.FactoryKw; want += w.FactoryNeedKw; if (!a.FullyLit) dark++; }
        return (dark, got / (double)Math.Max(1, want), w._coalWayKw[0] - a.DemandKw - w.FactoryKw);
    }

    /// <summary>Die erste Stadt ist fertig und bekommt ein Vertragsangebot, die zweite braucht die Kohle selbst. Heißt es je, der Strom reiche dafür?</summary>
    static bool Promised(int cells, int otherMw)
    {
        City a = Town(0, 5, done: true), b = Town(1, steps: otherMw); var w = Chain([a, b], cells); a.Offered = true; b.NoOfferUntil = long.MaxValue;
        for (int t = 1; t <= 12 * Minute; t++) { w.Step(); if (a.Offer is { Fits: true } o && o.Kw + Load(w) > w._coalWayKw[0]) return true; }
        return false;
    }

    /// <summary>Die zweite Stadt steht vor einem vollen Kabel. Verkauft das Kraftwerk der ersten, was an Kohle übrig ist?</summary>
    static (int Sold, long Left) FullCable()
    {
        City a = Town(0, 3, done: true), b = Town(1, steps: 20); var w = FirstTownShared.Empty(100, a, b);
        FirstTownShared.Mines(w, 10, 23, 24, 20); Put<Splitter>(w, EntityKind.Splitter, 30, 23); Line(w, 31, 23, Dir.East, 9); Line(w, 30, 24, Dir.South, 29); Line(w, 30, 53, Dir.East, 10);
        for (int i = 0; i < 3; i++) { int x = i % 2 == 0 ? 28 : 31, y = 27 + i / 2 * 2; w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y, i % 2 == 0 ? Dir.East : Dir.West).OwnPower = true; }
        var p = Put<Plant>(w, EntityKind.Plant, 40, 22); Cable(w, 43, 23, 60); Put<Plant>(w, EntityKind.Plant2, 40, 52); Cable(w, 44, 53, 60);
        for (int t = 0; t < 30 * Minute; t++) w.Step();
        return (p.OutletKw, Math.Min(w._coalWayKw[0] - Load(w), w.MaxKwOf(p) - p.LoadKw));
    }

    /// <summary>Kraftwerke untereinander, jedes an eigenen Minen, alle am selben Kabel zur Stadt. Darunter noch eines mit eigenem Kabel, wenn es Felder dafür gibt.</summary>
    static World Column(City town, (EntityKind Kind, int Cells)[] plants, int own = 0)
    {
        var w = FirstTownShared.Empty(150, town); int row = 0;
        foreach (var (kind, cells) in plants)
        {
            int y = 23 + row++ * 16; FirstTownShared.Mines(w, 2, y, cells, 38); Put<Plant>(w, kind, 40, y - 1); Cable(w, 40 + World.SizeOf(kind), y, 51);
            if (row > 1) for (int q = y - 1; q > y - 16; q--) w.TryPlace(EntityKind.Cable, 50, q, Dir.East);
        }
        Cable(w, 51, 23, 60); if (own == 0) return w;
        int z = 23 + row * 16; FirstTownShared.Mines(w, 2, z, own, 38); Put<Plant>(w, EntityKind.Plant, 40, z - 1); Cable(w, 43, z, 64); for (int q = z - 1; q > town.Y + 6; q--) w.TryPlace(EntityKind.Cable, 63, q, Dir.East);
        return w;
    }

    /// <summary>Städte an einer einzigen halben Mine, abends braucht ein Stockwerk mehr. So lange am Stück bleibt eine ganz dunkel, obwohl ihr Bunker voll ist.</summary>
    static int Idle(int towns, int evening)
    {
        City Of(int i) => City.Square(60, 20 + i * Apart, CityPlans.Of(0, 1) with { StartKw = 1000, GoalKw = 100_000, Type = CityTypes.Small with { EveningPercent = evening, NightPercent = 80 } });
        var w = Chain([.. Enumerable.Range(0, towns).Select(Of)], 0); w.PutCoal(12, 21, 1); w.PutCoal(13, 21, 1); Put<Miner>(w, EntityKind.Miner, 12, 21, Dir.South).OwnPower = true;
        int most = 0; var run = new int[towns];
        for (int t = 0; t < 60 * Minute; t++) { w.Step(); for (int i = 0; i < towns; i++) most = Math.Max(most, run[i] = w.Cities[i].SuppliedKw == 0 && w.Plants[i].Stock >= w.Plants[i].Spec.Capacity ? run[i] + 1 : 0); }
        return most;
    }

    /// <summary>Drei Kraftwerke, eines mit wenig Kohle, zusammen stärker als das Kabel. So viel verkaufen sie im Schnitt, und so viel wäre übrig und ginge durch.</summary>
    static (long Sold, long Could) ThreeSell((EntityKind, int)[] plants, int mw)
    {
        var c = Town(0, mw, done: true); var w = Column(c, plants); long sold = 0;
        for (int t = 1; t <= 30 * Minute; t++) { w.Step(); if (t > 20 * Minute) sold += w.Plants.Where(p => p.Selling).Sum(p => p.OutletKw); }
        return (sold / (10 * Minute), Math.Min(w.CableMaxKw, w._coalWayKw.Sum()) - c.DemandKw);
    }

    /// <summary>Ein Kabel ist voll, dahinter liegt noch viel Kohle. Am zweiten hängt ein Kraftwerk mit wenigen Minen. So weit wächst die Stadt, und so weit reicht es.</summary>
    static (int Dark, int Kw, long Could) TwoCables((EntityKind, int)[] plants, int own)
    {
        var c = Town(0, steps: 10); var w = Column(c, plants, own); int dark = Dark(w, 60, c);
        return (dark, c.DemandKw, Math.Min(w.CableMaxKw, w._coalWayKw.Take(plants.Length).Sum()) + w._coalWayKw[^1]);
    }

    /// <summary>Zwei Städte an denselben Minen. So lange warten sie auf fremde Bunker, und so oft stünde dort falsch, im eigenen fehle Kohle.</summary>
    static (int Others, int Wrong) Waiting(int cells)
    {
        var w = Chain([Town(0), Town(1)], cells); int others = 0, wrong = 0;
        for (int t = 1; t <= 60 * Minute; t++)
        {
            w.Step(); if (t % 20 != 0) continue;
            for (int i = 0; i < 2; i++) { bool other = w.WaitsForOthers(w.Cities[i]); if (other) others++; if (w.Cities[i].WaitsForBunker && w.Plants[i].Stocked != other) wrong++; }
        }
        return (others, wrong);
    }

    public static void Run(Action<string, bool, string> Check)
    {
        var wait = new[] { 8, 12, 16 }.AsParallel().AsOrdered().Select(Waiting).ToList();
        Check("Wartet eine Stadt nur auf den Bunker am Nachbarkabel, nennt sie nicht ihren eigenen", wait.Any(t => t.Others > 0) && wait.All(t => t.Wrong == 0), string.Join("; ", wait.Select(t => $"{t.Others} s gewartet, {t.Wrong} s falsch")));
        var equal = new[] { (2, 12), (3, 12), (3, 16), (4, 16), (5, 20) }.AsParallel().AsOrdered().Select(e => Equal(e.Item1, e.Item2)).ToList();
        Check("Gleiche Städte an denselben Minen wachsen, bis für kein ganzes Haus mehr Kohle da ist", equal.All(e => e.Left is >= 0 and < 1000), string.Join("/", equal.Select(e => e.Left)) + " kW übrig");
        Check("Keine davon bleibt auf einem angefangenen Haus sitzen", equal.All(e => e.Frozen == 0), string.Join("/", equal.Select(e => e.Frozen)));

        var own = new[] { (8, 8, 5), (8, 12, 6), (12, 12, 9), (12, 8, 8) }.AsParallel().AsOrdered().Select(o => Own(o.Item1, o.Item2, o.Item3)).ToList();
        Check("Hat eine Stadt dazu eigene Minen, nimmt sie der am Nachbarkabel nicht die Kohle weg", own.All(o => o.Dark <= 10 * Minute / 50), string.Join("/", own.Select(o => o.Dark)) + " Ticks dunkel");
        Check("Und wächst trotzdem, solange genug da ist", own.All(o => o.Left is >= 0 and < 2000), string.Join("/", own.Select(o => o.Left)) + " kW übrig");

        var two = new[] { (EntityKind.Plant, 12, EntityKind.Plant2, 4, 14), (EntityKind.Plant, 12, EntityKind.Plant2, 8, 18), (EntityKind.Plant, 12, EntityKind.Plant, 4, 13), (EntityKind.Plant2, 16, EntityKind.Plant, 4, 17), (EntityKind.Plant, 8, EntityKind.Plant, 4, 9), (EntityKind.Plant3, 12, EntityKind.Plant, 4, 15), (EntityKind.Plant2, 16, EntityKind.Plant3, 4, 17) }
            .AsParallel().AsOrdered().Select(t => TwoPlants(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5)).ToList();
        Check("Von zwei Kraftwerken an einer Stadt gibt das mit mehr Kohle mehr, und sie bleibt hell", two.All(t => t.Dark == 0), string.Join("/", two.Select(t => t.Dark)) + " Ticks dunkel");
        Check("Das gut versorgte sagt nicht, ihm fehle Kohle", two.All(t => t.Wrong == 0), string.Join("/", two.Select(t => t.Wrong)) + " Ticks");

        var shop = new[] { (16, 26), (12, 20), (16, 18), (12, 25), (16, 33) }.AsParallel().AsOrdered().Select(s => Shop(s.Item1, s.Item2)).ToList();
        Check("Hängt am anderen Kraftwerk nur die Fabrik, nimmt ihr die Stadt die Kohle weder zum Wachsen noch zum Verkaufen weg", shop.All(s => s.Dark == 0 && s.Factory >= 0.98 && s.Left is >= 0 and < 1000), string.Join("; ", shop.Select(s => $"dunkel {s.Dark}, Fabrik {s.Factory:0%}, übrig {s.Left}")));

        var deals = new[] { (16, 6), (16, 7), (20, 9), (12, 5) }.AsParallel().AsOrdered().Select(d => Promised(d.Item1, d.Item2)).ToList();
        Check("Ein Vertrag verspricht nicht, was die Stadt am Nachbarkabel an Kohle braucht", deals.All(d => !d), string.Join("/", deals));
        var (sold, left) = FullCable();
        Check("Steht die Nachbarstadt vor einem vollen Kabel, verkauft das andere Kraftwerk alles, was übrig ist", sold >= left * 9 / 10 && left > 3000, $"{sold} von {left} kW");

        var (big, small) = (EntityKind.Plant2, EntityKind.Plant);
        var three = new[] { (new[] { (big, 4), (small, 12), (small, 12) }, 9), ([(small, 4), (small, 4), (small, 12)], 12) }.AsParallel().AsOrdered().Select(t => ThreeSell(t.Item1, t.Item2)).ToList();
        Check("Ein Kraftwerk mit wenig Kohle versperrt den anderen nicht das Kabel für übrigen Strom", three.All(t => t.Sold >= t.Could * 3 / 4), string.Join("; ", three.Select(t => $"{t.Sold} von {t.Could} kW")));
        var wide = new[] { (new[] { (big, 32) }, 4), ([(small, 12), (small, 12), (small, 12)], 4), ([(big, 24)], 8) }.AsParallel().AsOrdered().Select(t => TwoCables(t.Item1, t.Item2)).ToList();
        Check("Kohle hinter einem vollen Kabel lässt die Stadt nicht weiter wachsen, als Strom ankommt", wide.All(t => t.Dark == 0 && t.Could - t.Kw is >= 0 and < 2000), string.Join("; ", wide.Select(t => $"dunkel {t.Dark}, {t.Kw} von {t.Could} kW")));
        var idle = new[] { (2, 110), (2, 150), (3, 150) }.AsParallel().AsOrdered().Select(t => Idle(t.Item1, t.Item2)).ToList();
        Check("Mit vollem Bunker bleibt keine Stadt ganz dunkel, auch wenn der Druck vorher für kein Stockwerk reichte", idle.All(i => i < 20), string.Join("/", idle) + " Ticks am Stück");
    }
}
