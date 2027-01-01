using Fabrik.Sim;

/// <summary>
/// Der echte Anfang: 120 $, eine oder zwei Minen, eine Pumpe, alles nur mit Befehlen gebaut und danach gewartet. Misst, was man der ersten Stadt ansieht:
/// wie weit sie wächst, wie lange Fenster dunkel sind, ob sie ganz ausgeht und ob ein Kran steht, obwohl nichts übrig ist.
/// </summary>
static class FirstTownTests
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second;

    public sealed class Watch(World w)
    {
        public int Ticks, Dark, Out, Outages, Changes, Idle, LastGrowth, Least = int.MaxValue, FirstOut = -1; int _steps = w.City.Steps, _lit = -1; bool _out, _seen;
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
}
