using Fabrik.Sim;

/// <summary>
/// Veiths Lage vom 24.12.: Kraftwerke haben Leistung übrig, die Stadt will nicht mehr. Wie lange wartet man, und hilft Stadt 2?
/// Alles echt gerechnet auf echten Karten: Minen, Bänder, Masten, Kabel samt Verlust. Gebaut wird am Anfang, danach schaut man nur zu.
/// </summary>
static class Waiting
{
    const int Minute = 60 * World.TicksPerSecond;

    public static void Run()
    {
        Console.WriteLine("Nur Stadt 1, je Kraftwerk drei volle Minen:");
        foreach (int plants in new[] { 1, 2, 3 }) Console.WriteLine("  " + Alone(plants));
        Console.WriteLine("Zwei Kraftwerke an Stadt 1, nach drei Minuten kommt Stadt 2 per Kabel dazu oder nicht:");
        int[] seeds = [1, 2, 3, 4, 5, 9, 13, 12, 14]; // jede Stadtart kommt als zweite vor
        var texts = new string[seeds.Length];
        Parallel.For(0, texts.Length, i => texts[i] = Second(seeds[i], Biomes.All[i % 3]));
        foreach (string t in texts) Console.WriteLine("  " + t);
    }

    /// <summary>Unbegrenzt Kohle, damit nur das Wachstum der Stadt zählt.</summary>
    static string Alone(int plants)
    {
        var w = new World(64, 40, 7) { Money = 100_000 };
        var c = w.City;
        (int x, int y, Dir dir)[] sides = [(c.X - 3, c.Y + 2, Dir.East), (c.X + 7, c.Y + 2, Dir.West), (c.X + 2, c.Y - 3, Dir.South)];
        foreach (var (x, y, dir) in sides.Take(plants)) if (!w.TryPlace(EntityKind.Plant, x, y, dir)) throw new Exception("Kraftwerk passt nicht");
        int full = plants * (World.PlantBaseKw - PowerRules.MinesPerPlant * PowerRules.MinerKw); // was nach dem Eigenverbrauch bleibt
        long spare = 0; int at = -1; var marks = new List<string>();
        for (int t = 0; t < 90 * Minute && at < 0; t++)
        {
            foreach (var p in w.Plants) p.Coal = p.Spec.Capacity;
            w.Step();
            spare += Math.Max(0, full - c.DemandKw);
            if (t % (5 * Minute) == 5 * Minute - 1) marks.Add($"{(t + 1) / Minute} min: {c.DemandKw / 1000} MW");
            if (c.DemandKw + c.StepKw > full) at = t;
        }
        return $"{plants} Kraftwerk(e), nutzbar {full / 1000.0:F1} MW: Stadt braucht {at / (double)Minute:F1} min, bis sie alles abnimmt. {string.Join(", ", marks)}. Ungenutzt {(double)spare / at / full:P0}";
    }

    static string Second(int seed, Biome biome)
    {
        var site = new Site(seed, biome);
        var w = site.World; w.Money = 1_000_000;
        var (a, b) = (w.Cities[0], w.Cities[1]);
        string where = $"{biome.Name} {seed}, Stadt 2 ist {b.Type.Name}";
        var plants = new List<Plant>();
        for (int i = 0; i < 2; i++)
            if (site.Find(EntityKind.Plant, 4, w.StartX, w.StartY, 90, 12) is { } l && site.Build(l) is { } p) plants.Add(p);
        if (plants.Count < 2 || site.Connect(plants[0], a) < 0) return where + ": kein Platz für zwei Kraftwerke";
        if (site.Connect(plants[1], a) < 0) return where + ": kein zweites Kabel zu Stadt 1";
        for (int i = 0; i < 3 * Minute; i++) w.Step(); // bis hier dasselbe, dann hat man Zeit und schließt Stadt 2 an oder nicht
        string save = SaveGame.Write(w);
        int cable = site.Branch(b);
        if (cable < 0) return where + ": kein Weg für das Kabel";
        var only = SaveGame.Read(save);
        long start = w.Earned, price = cable * Prices.Cable; double back = -1; var parts = new List<string>();
        for (int t = 1; t <= 20 * Minute; t++)
        {
            w.Step(); only.Step();
            if (back < 0 && w.Earned - only.Earned >= price) back = t / (double)Minute;
            if (t % (5 * Minute) == 0) parts.Add($"{t / Minute} min: {w.IncomePerMinute} statt {only.IncomePerMinute} $/min (Stadt 1 {a.DemandKw / 1000} statt {only.City.DemandKw / 1000} MW, Stadt 2 {b.SuppliedKw / 1000} von {b.DemandKw / 1000} MW)");
        }
        return $"{where}: Kabel {cable} Felder = {price} $, {(back < 0 ? "in 20 min nicht hereingeholt" : $"hereingeholt nach {back:F0} min")}\n     {string.Join("\n     ", parts)}";
    }
}
