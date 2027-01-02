using Fabrik.Sim;

/// <summary>
/// Der echte Anfang: 120 $, eine oder zwei Minen, eine Pumpe, alles nur mit Befehlen gebaut und danach gewartet. Misst, was man der ersten Stadt ansieht:
/// wie weit sie wächst, wie lange Fenster dunkel sind, ob sie ganz ausgeht und ob ein Kran steht, obwohl nichts übrig ist.
/// </summary>
static class FirstTownTests
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second;

    /// <param name="lit">Die Stadt hatte schon volles Licht, es zählt ab jetzt</param>
    public sealed class Watch(World w, bool lit = false)
    {
        public int Ticks, Dark, Out, Outages, Changes, Idle, LastGrowth, Least = int.MaxValue, FirstOut = -1; int _steps = w.City.Steps, _lit = -1; bool _out, _seen = lit;
        /// <summary>Nach jedem Schritt.</summary>
        public void Look()
        {
            var c = w.City; Ticks++;
            if (c.Steps > _steps) { _steps = c.Steps; LastGrowth = Ticks; }
            _seen |= c.FullyLit; if (!_seen) return; // erst ab dem ersten vollen Licht
            if (!c.FullyLit) Dark++;
            int lit = 0; for (int i = 0; i < c.LotCount; i++) lit += c.LitFloors(i);
            if (lit != _lit) { if (_lit >= 0) Changes++; _lit = lit; }
            bool dark = c.SuppliedKw == 0; if (dark) { Out++; if (!_out) { Outages++; if (FirstOut < 0) FirstOut = Ticks; } } _out = dark;
            Least = Math.Min(Least, c.SuppliedKw);
            if (c.ActiveSites > 0 && c.ReserveKw == 0) Idle++;
        }
        public override string ToString() => $"{w.City.DemandKw / 1000.0,5:0.0} MW, Level {w.City.Level}, {w.City.Limit,-9} zuletzt gewachsen {LastGrowth / (double)Minute,5:0.0} min, teils dunkel {100.0 * Dark / Math.Max(1, Ticks),5:0.0} %, ganz aus {Outages,3} Mal ({Out / (double)Second:0.0} s, zuerst nach {FirstOut / (double)Minute:0.0} min), Lichtwechsel {Changes}, Kran ohne Reserve {Idle / (double)Second:0} s";
    }

    /// <summary>Neue Region mit Wasserpflicht, wie im Spiel, und die Anlage vom Startgeld.</summary>
    public static (World World, RegionPlayer Player)? Begin(int seed, Biome biome, int mines, bool wet = true)
    {
        var w = World.NewRegion(seed, biome, Difficulty.Normal, wet); var map = MapGenerator.Generate(seed, biome, MapSettings.Region(seed, Difficulty.Normal));
        var player = new RegionPlayer(w, map);
        try { player.Begin(mines > 1); } catch (RegionPlayer.Stuck) { return null; }
        return (w, player);
    }

    public static void Measure(int minutes, int[] seeds)
    {
        var rows = new string[seeds.Length * 4];
        Parallel.For(0, rows.Length, i =>
        {
            int seed = seeds[i / 4], mines = 1 + i % 2; bool wet = i % 4 < 2; var biome = Biomes.All[seed % Biomes.All.Count];
            string name = $"Karte {seed,2} {biome.Id,-7} {(wet ? "nass   " : "trocken")} {mines} Mine{(mines > 1 ? "n" : " ")}";
            if (Begin(seed, biome, mines, wet) is not { } b) { rows[i] = $"{name}: erste Anlage geht nicht"; return; }
            var (w, _) = b; double at = w.Tick / (double)Minute; var watch = new Watch(w); var early = "";
            for (int t = 0; t < minutes * Minute; t++) { w.Step(); watch.Look(); if (t == 3 * Minute) early = $"{w.City.SuppliedKw / 1000.0:0.0}/{w.City.DemandKw / 1000.0:0.0}"; }
            rows[i] = $"{name}: nach 3 min {early}, {watch}; Kohle {w._plantCoalKw[0]} kW, Fabrik {w.FactoryNeedKw}, Bunker {w.Plants[0].Stock}, Dampf {w.Plants[0].Steam}, Geld {w.Money}";
        });
        foreach (string row in rows) Console.WriteLine(row);
    }

    public static void Steam(int minutes)
    {
        foreach (var (kind, clump, floors, percent) in Feeds([1, 4])) if (Feed(kind, clump, floors, percent, minutes) is { } f) Console.WriteLine($"{kind,-6} je {clump} Stück, Stadt {floors,2} MW, Kohle für {percent,3} %: {f}");
    }

    static IEnumerable<(EntityKind Kind, int Clump, int Floors, int Percent)> Feeds(int[] clumps) =>
        from kind in new[] { EntityKind.Plant, EntityKind.Plant2, EntityKind.Plant3 } from clump in clumps from floors in new[] { 4, 10, 18 } from percent in new[] { 30, 50, 70, 90, 97, 100, 103 } select (kind, clump, floors, percent);

    sealed record Fed(double Minutes, int Outs, int Out, int Changes, double Sold, double Full, int Press)
    {
        public override string ToString() => $"{Outs / Minutes,5:0.0} Mal ganz aus je Minute, {Out / Minutes / Second,5:0.0} s, Wechsel {Changes / Minutes,5:0.0} je Minute, Strom {100 * Sold,5:0.0} %, ganz hell {100 * Full,5:0.0} %, Dampf {Press}";
    }

    /// <summary>Ein Kraftwerk, von Hand gleichmäßig oder stoßweise gefüttert, und eine Stadt, die mehr will, als die Kohle hergibt: Wie oft geht sie ganz aus, und wie viel vom Strom kommt an?</summary>
    static Fed? Feed(EntityKind kind, int clump, int floors, int percent, int minutes)
    {
        var w = new World(64, 40, 1) { Money = 100_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock }; w.Learn(Tech.Purification); int y = w.City.Y + 3, x = w.City.X - 6;
        w.TryPlace(kind, x - World.SizeOf(kind), kind == EntityKind.Plant ? y - 1 : y - 2, Dir.East); for (; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
        var p = w.Plants[0]; w.City.SetSteps(floors); p.Coal = 8; if (floors * 1000 > w.MaxKwOf(p)) return null;
        long feed = 0, perTick = floors * 10L * percent, one = w.EnergyOf(kind, ItemType.Coal) * (long)clump, fed = 0, sold = 0; int outs = 0, dark = 0, changes = 0, last = -1, full = 0; bool was = false;
        for (int t = 0; t < minutes * Minute; t++)
        {
            if ((feed += perTick) >= one) { feed -= one; p.Coal = Math.Min(p.Spec.Capacity, p.Coal + clump); }
            w.City.SetSteps(floors); w.Step(); if (t < Minute) continue;
            fed += perTick; sold += w.City.SuppliedKw; bool now = w.City.SuppliedKw == 0; if (now) { dark++; if (!was) outs++; } was = now;
            if (w.City.SuppliedKw != last) { changes++; last = w.City.SuppliedKw; } if (w.City.FullyLit) full++;
        }
        double m = minutes - 1;
        return new(m, outs, dark, changes, sold / (double)Math.Min(fed, (long)floors * 1000 * (long)(m * Minute)), full / m / Minute, p.Steam);
    }

    public static void Run(Action<string, bool, string> Check)
    {
        // Eine und zwei Minen, sechs Karten, vom Startgeld gebaut und dann eine halbe Stunde gewartet
        int[] seeds = [1, 2, 3, 4, 5, 6]; var played = new (Watch Watch, World World)?[seeds.Length * 2];
        Parallel.For(0, played.Length, i =>
        {
            if (Begin(seeds[i / 2], Biomes.All[seeds[i / 2] % Biomes.All.Count], 1 + i % 2) is not { } b) return;
            var watch = new Watch(b.World); for (int t = 0; t < 30 * Minute; t++) { b.World.Step(); watch.Look(); } played[i] = (watch, b.World);
        });
        foreach (int mines in new[] { 1, 2 })
        {
            var all = played.Where((p, i) => i % 2 == mines - 1 && p != null).Select(p => p!.Value).ToList(); string on = $"Echter Anfang mit {(mines == 1 ? "einer Mine" : "zwei Minen")}"; bool any = all.Count >= 5; string info = $"{all.Count} Karten, {all.FirstOrDefault().Watch}";
            Check($"{on}: Auf Dauer sind die Häuser hell, nur abends fehlt manchem etwas", any && all.All(p => p.Watch.Dark < p.Watch.Ticks * 8 / 100), info);
            Check($"{on}: Nie geht die ganze Stadt aus", any && all.All(p => p.Watch.Outages == 0), string.Join("/", all.Select(p => p.Watch.Outages)));
            Check($"{on}: Ohne Reserve steht kein Kran", any && all.All(p => p.Watch.Idle <= 3 * Second && p.World.City is { ActiveSites: 0, Limit: CityLimit.NoSpare }), string.Join("/", all.Select(p => p.Watch.Idle)));
            Check($"{on}: Warten allein bringt kein Level, und sie wächst nur so weit, wie die Minen liefern", any && all.All(p => p.World.City.Level == 1 && p.World.City.DemandKw + p.World.FactoryNeedKw <= p.World._plantCoalKw[0]), string.Join("/", all.Select(p => p.World.City.DemandKw)));
        }
        Check("Echter Anfang: Mit zwei Minen ist sie größer als mit einer", Enumerable.Range(0, seeds.Length).All(i => played[2 * i] is not { } one || played[2 * i + 1] is not { } two || two.World.City.Steps > one.World.City.Steps), "");

        // Zu wenig Kohle, gleichmäßig geliefert: ein Teil der Fenster ist dunkel, nie alle, und der Strom kommt trotzdem an
        var fed = Feeds([1]).AsParallel().Select(c => (c, Fed: Feed(c.Kind, c.Clump, c.Floors, c.Percent, 5))).Where(f => f.Fed != null).ToList();
        Check("Mit zu wenig Kohle geht nie die ganze Stadt aus", fed.Count > 20 && fed.All(f => f.Fed!.Outs == 0), string.Join(", ", fed.Where(f => f.Fed!.Outs > 0).Take(3)));
        Check("Und was die Kohle hergibt, kommt an", fed.All(f => f.Fed!.Sold > 0.95), $"mindestens {100 * fed.Min(f => f.Fed!.Sold):0} %");
        FirstTownShared.Run(Check);
        FirstTownNets.Run(Check);
        FirstTownScenes.Run(Check);
    }
}
