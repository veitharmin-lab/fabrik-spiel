using Fabrik.Sim;
using static ExportTests;

// Teil "naehte": was zwischen zwei Bereichen passiert, die jeder für sich schon geprüft sind.
static partial class RegionTests
{
    public static void Seams(Action<string, bool, string> check) => TestParts.Run(check, MixAway, CalmAbroad, HalfFull, OilAbroad, CopyClean, Lines, Hops);

    /// <summary>Tags läuft sie mit Sonne, nachts mit Kohle. Wann man weggeht, darf für das Ansehen keinen Unterschied machen.</summary>
    static void MixAway(Checker Check)
    {
        var w = Opened(TwoNets(4)); int to = FreePlace(w);
        var sum = new long[Enum.GetValues<PowerClass>().Length]; var stay = Copied(w); for (int i = 0; i < World.DayTicks; i++) { stay.Step(); stay.AddMix(sum); }
        int Coal(long[] v) => (int)(v[0] * 100 / Math.Max(1, v.Sum()));
        var seen = new List<int>();
        foreach (int at in new[] { 1_000, 8_000, 16_000, 22_000 }) { var x = Copied(w); Until(x, at); x = Travel(Copied(x), to); Go(x, 40); seen.Add(Coal(x.Realm.Standing.Deeds.Worth)); }
        Check("Woraus der Strom einer verlassenen Region kommt, hängt nicht an der Tageszeit", Coal(sum) is > 20 and < 80 && seen.All(c => Math.Abs(c - Coal(sum)) <= 3), $"Tagesschnitt {Coal(sum)} % Kohle, danach {string.Join(", ", seen)}");
    }

    static World WindExport(int turbines, int batteries, int goal, int coal, bool line)
    {
        var w = new World(400, 120, 1, new MapData(400, 120, 1, Biomes.Meadow) { Start = (4, 114) }, [City.Square(200, 60, Even(0, goal))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries); while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        w.GivePieces(EntityKind.Turbine, 200); w.GivePieces(EntityKind.Battery, 50);
        Wire(w, 5, 40, 390, 40); Wire(w, 203, 40, 203, 59);
        for (int i = 0; i < turbines; i++) Put<Turbine>(w, EntityKind.Turbine, 6 + 13 * (i % 29), i < 29 ? 38 : 41 + 12);
        for (int i = 0; i < turbines; i++) if (i >= 29) Wire(w, 6 + 13 * (i % 29), 41, 6 + 13 * (i % 29), 52);
        for (int i = 0; i < batteries; i++) Put<Battery>(w, EntityKind.Battery, 10 + 13 * i, 37);
        for (int i = 0; i < coal; i++)
        {
            int x = 60 + 12 * i; Put<Plant>(w, EntityKind.Plant2, x, 60, Dir.North).Coal = 1; Wire(w, x + 1, 59, x + 1, 41);
            for (int y = 64; y < 90; y++) w.TryPlace(EntityKind.Belt, x + 1, y, Dir.North);
            for (int m = 0; m < 6; m++) { int y = 66 + m / 2 * 3, mx = m % 2 == 0 ? x - 1 : x + 2; w.PutCoal(mx, y, 2); Put<Miner>(w, EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West).OwnPower = true; }
        }
        w.City.SetSteps(w.City.MaxSteps);
        if (line) { Put<GridStation>(w, EntityKind.GridStation, 300, 41, Dir.South); Put<GridTower>(w, EntityKind.GridTower, 301, 75); Put<GridTower>(w, EntityKind.GridTower, 301, 108); }
        w.FinaleDone = true; w.Realm.RegionDone = true; Go(w, 40); w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
        return w;
    }

    /// <summary>In der Flaute brauchen die eigenen Städte die Batterien. Das Land darf sie vorher nicht leeren.</summary>
    static void CalmAbroad(Checker Check)
    {
        var dark = new int[2]; long sent = 0;
        for (int k = 0; k < 2; k++)
        {
            var w = WindExport(40, 6, 50_000, 1, k == 1); if (k == 1) JoinCountry(w, 2); Go(w, 3 * World.DayTicks);
            for (int i = 0; i < 6 * World.DayTicks; i++) { w.Step(); if (!w.City.FullyLit) dark[k]++; if (k == 1) sent += w.ExportKw; }
        }
        sent /= 6 * World.DayTicks;
        Check("Flaute: Die Fernleitung lässt den Städten die Batterien", dark[1] <= dark[0] + 20 && sent > 1_000, $"dunkel {dark[1]}, ohne Leitung {dark[0]}, ans Land {sent} kW");
    }

    /// <summary>Halb voll ist die Grenze, ab der Batterien ans Land geben. Dort dürfen sie nicht in jedem Tick zwischen Laden und Abgeben springen.</summary>
    static void HalfFull(Checker Check)
    {
        var w = WindExport(40, 16, 40_000, 3, true); JoinCountry(w, 2); Go(w, World.DayTicks); int turns = 0, row = 0, longest = 0; long sent = 0; bool[] gave = [];
        for (int i = 0; i < 3 * World.DayTicks; i++)
        {
            w.Step(); sent += w.ExportKw; bool[] gives = [.. w.Batteries.Select(b => b.LoadKw > 0)]; bool turned = gave.Length > 0 && !gives.SequenceEqual(gave); gave = gives;
            if (turned) turns++; longest = Math.Max(longest, row = turned ? row + 1 : 0);
        }
        var twin = Copied(w); var again = Copied(w); Go(twin, 700); again = Copied(again); Go(again, 700);
        Check("Halb volle Batterien springen mit der Fernleitung nicht zwischen Laden und Abgeben", longest < 20 && turns < 2_000 && sent > 0 && again.Checksum() == twin.Checksum(), $"{turns} Wechsel, höchstens {longest} Ticks in Folge, ans Land {sent / (3 * World.DayTicks)} kW");
    }

    /// <summary>Beide Kraftwerke hängen an derselben Ölleitung. Das obere speist auch die Fernleitung, die untere Stadt braucht mehr als die Hälfte vom Öl.</summary>
    static void OilAbroad(Checker Check)
    {
        var w = OilNets(4_000, 20_000, 1); Put<GridStation>(w, EntityKind.GridStation, 50, 14, Dir.South); Put<GridTower>(w, EntityKind.GridTower, 51, 45); Put<GridTower>(w, EntityKind.GridTower, 51, 78);
        w = Opened(w); w.Do(CommandType.Trade, 0); JoinCountry(w, 2); int before = DarkIn(w, World.DayTicks), dark = 0; long sent = 0;
        for (int i = 0; i < 4 * World.DayTicks; i++) { w.Step(); if (!w.Cities[1].FullyLit) dark++; sent += w.ExportKw; }
        Check("Öl fürs Land fehlt nicht der Stadt, die an derselben Leitung hängt", dark == 0, $"{dark} Ticks dunkel, davor {before}, ans Land {sent / (4 * World.DayTicks)} kW, auf Dauer {string.Join(" und ", w.Burners.Select(b => b.SteadyKw))} kW");
    }

    /// <summary>Ein Bauplan macht Strom wie die eigene Region im selben Klima. Wer dort nur Windräder hat, kopiert Windräder und nicht die Kohle von zu Hause.</summary>
    static void CopyClean(Checker Check)
    {
        var w = Mined(10); w.Money = 1_000_000_000; WindTests.Learn(w, Tech.SmokeFilters, Tech.Wind); w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); Go(w, 1_200);
        var b = w.Realm[Layer.Country]!; var home = b.Places[0].Site.Climate;
        int to = b.Places.First(p => p.Site.Climate != home && w.Regions.CanFound(p.Index) && b.Places.Count(q => q.Site.Climate == p.Site.Climate && !q.Own) > 1).Index;
        var plan = w.Regions.PlanOf(to)!; var land = new MapData(420, 120, plan.Seed, plan.Biome) { Start = (4, 114) };
        w.Regions.Supply(plan, new World(420, 120, plan.Seed, land, Enumerable.Range(0, plan.CityCount).Select(i => City.Square(20 + 32 * i, 60, Even(i, 2_000))).ToList()));
        w = Travel(w, to); w.GivePieces(EntityKind.Turbine, 20); Wire(w, 5, 40, 410, 40);
        for (int i = 0; i < 20; i++) Put<Turbine>(w, EntityKind.Turbine, 6 + 13 * i, 38);
        for (int i = 0; i < w.Cities.Count; i++) Wire(w, 23 + 32 * i, 41, 23 + 32 * i, 59);
        w.FinaleDone = true; Go(w, 2_400); w = Travel(w, 0); Go(w, 40); b = w.Realm[Layer.Country]!;
        long[] Now() { Go(w, 1_200); return (long[])w.Realm.Standing.Deeds.Worth.Clone(); }
        var before = Now(); var like = b.Places.First(p => !p.Own && p.Site.Climate == b.Places[to].Site.Climate); w.Do(CommandType.BoardCopy, like.Index); var after = Now();
        Check("Der Bauplan einer Windregion macht Windstrom, auch wenn zu Hause Kohle brennt", b.MwOf[(int)StationKind.Copy] > 0 && after[(int)PowerClass.Green] > before[(int)PowerClass.Green] + 20 && after[(int)PowerClass.Coal] <= before[(int)PowerClass.Coal] + 5,
            $"{string.Join("/", before)}, danach {string.Join("/", after)}, Bauplan {b.MwOf[(int)StationKind.Copy]} MW");
        Check("Orte, die sauberen Strom wollen, zählen ihn auch so, Kohlestrom von zu Hause nicht", like.CopyLoad > 0 && like.CleanMw * 10 >= like.CopyLoad * 9 && b.Places[0].OfferClean < 10 && b.Places[to].OfferClean > 90,
            $"Bauplan {like.CopyLoad} MW, davon sauber {like.CleanMw}, zu Hause {b.Places[0].OfferClean} %, Windregion {b.Places[to].OfferClean} %");
    }

    /// <summary>Zufällig gemischte, fertige Region mit Umspannwerk und Fernleitung. Null, wenn sie nichts für das Land übrig hat.</summary>
    static World? MixedLine(Random r, out string what)
    {
        var w = Mixed(r, out what, 60); foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        if (r.Next(2) == 0) { foreach (var m in w.Modules.ToList()) w.Remove(m.X, m.Y); what = "ohne Sonne, " + what; }
        w = Opened(w); w.Do(CommandType.Trade, 0); Put<GridStation>(w, EntityKind.GridStation, 104, 18, Dir.North); Put<GridTower>(w, EntityKind.GridTower, 105, 7); Go(w, World.DayTicks);
        if (w.ExportOfferKw < 1_000) return null;
        JoinCountry(w, 3); return Copied(w);
    }

    /// <summary>Was das Land bekommt, fehlt keiner Stadt und keinem Vertrag. Daneben läuft dieselbe Region ohne Fernleitung. Ein knapper Abend, an dem 1 % des Stroms fehlt, dauert 200 bis 290 Schritte und fällt mit und ohne Leitung auf verschiedene Tage, deshalb sind 300 erlaubt. Die gelieferte Menge muss trotzdem stimmen. Mehr mit FAELLE=60, andere mit SAAT=2.</summary>
    static void Lines(Checker Check)
    {
        int n = int.Parse(Environment.GetEnvironmentVariable("FAELLE") ?? "16"), seed = int.Parse(Environment.GetEnvironmentVariable("SAAT") ?? "1"), ran = 0; var odd = new List<string>(); var gate = new object();
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            if (MixedLine(new Random(seed * 1_000 + k), out string what) is not { } line) return;
            var alone = Copied(line); alone.Remove(105, 7); World[] both = [line, alone]; int[] dark = [0, 0], late = [0, 0]; long[] lit = [0, 0]; long sent = 0;
            for (int i = 0; i < 4 * World.DayTicks; i++)
                for (int x = 0; x < 2; x++)
                {
                    var w = both[x]; if (i % 1_200 == 0) for (int c = 0; c < w.Cities.Count; c++) w.Do(CommandType.SignContract, c);
                    w.Step(); lit[x] += w.SuppliedKw; if (x == 0) sent += w.ExportKw;
                    if (w.Cities.Any(c => c.Connected && !c.FullyLit)) dark[x]++; if (w.Cities.Any(c => c.Contract is { Failing: true })) late[x]++;
                }
            var again = Copied(line); again = Copied(again); Go(again, 700); Go(line, 700); var twin = Copied(line); again = Copied(again); Go(again, 1); Go(twin, 1);
            lock (gate)
            {
                ran++; if (dark[0] > dark[1] + 300 || late[0] > late[1] + 200 || lit[0] < lit[1] / 1000 * 995 || again.Checksum() != twin.Checksum())
                    odd.Add($"\n   Fall {k}: {what}, ans Land {sent / (4 * World.DayTicks)} kW, dunkel {dark[0]} statt {dark[1]}, Verträge {late[0]} statt {late[1]}, Städte {lit[0] / (4 * World.DayTicks)} statt {lit[1] / (4 * World.DayTicks)} kW{(again.Checksum() == twin.Checksum() ? "" : ", geladen anders")}");
            }
        });
        Check($"{n} zufällig gemischte Regionen: Die Fernleitung nimmt den Städten und Verträgen nichts weg", odd.Count == 0 && ran >= n / 4, $"{ran} geben dem Land etwas{string.Concat(odd)}");
    }

    /// <summary>Wer dauernd hin und her reist, verdient mit Fernleitung so viel wie einer, der bleibt, und findet keine dunkle Stadt vor.</summary>
    static void Hops(Checker Check)
    {
        int n = int.Parse(Environment.GetEnvironmentVariable("FAELLE") ?? "3"), seed = int.Parse(Environment.GetEnvironmentVariable("SAAT") ?? "3"), ran = 0; var odd = new List<string>(); var gate = new object();
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            var r = new Random(seed * 1_000 + k); if (MixedLine(r, out string what) is not { } start) return;
            Go(start, 2 * World.DayTicks); start = Copied(start); int to = FreePlace(start), next = r.Next(500, 5_000), dark = 0, stayed = 0; bool away = false; var stay = Copied(start); var hop = Copied(start);
            for (int i = 0; i < 2 * World.DayTicks; i++)
            {
                if (--next == 0) { hop = Travel(hop, away ? 0 : to); away = !away; next = r.Next(500, 5_000); }
                hop.Step(); stay.Step(); if (stay.Cities.Any(c => c.Connected && !c.FullyLit)) stayed++; if (!away && hop.Cities.Any(c => c.Connected && !c.FullyLit)) dark++;
            }
            long a = stay.Money - start.Money, b = hop.Money - start.Money;
            lock (gate) { ran++; if (Math.Abs(a - b) * 100 > a * 5 + 10_000 || dark > stayed + 200) odd.Add($"\n   Fall {k}: {what}, {b} statt {a} $, dunkel {dark} statt {stayed}"); }
        });
        Check($"{n} zufällig gemischte Regionen: Hin und her reisen bringt so viel wie bleiben", odd.Count == 0 && ran > 0, $"{ran} geben dem Land etwas{string.Concat(odd)}");
    }
}
