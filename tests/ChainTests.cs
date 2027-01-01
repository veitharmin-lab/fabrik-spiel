using Fabrik.Sim;

/// <summary>
/// Die erste spielbare Kette: Kohlemine, Band, Kraftwerk, Kabel, Stadt. Alles echt gebaut und echt gefördert, nichts nachgefüllt.
/// Prüft, was man ihr ansehen soll: erst Reserve lässt die Stadt wachsen, und reines Warten baut sie nicht fertig.
/// </summary>
static class ChainTests
{
    const int Minute = 60 * World.TicksPerSecond;

    /// <summary>Die übliche Startanlage auf einer echten Karte: vier Minen an einem Band, ein Kraftwerk, ein Mast, das Kabel zur ersten Stadt.</summary>
    static World? Start(int seed)
    {
        var site = new Site(seed, Biomes.All[seed % Biomes.All.Count]); var w = site.World;
        w.Money = 1_000_000;
        if (site.Find(EntityKind.Plant, 4, w.StartX, w.StartY, 90, 12) is not { } line) return null;
        if (site.Build(line) is not { } plant) return null;
        if (site.Connect(plant, w.City) < 0) return null;
        return w;
    }

    public static void Run(Action<string, bool, string> Check)
    {
        int[] seeds = [1, 2, 3, 4, 5, 6];
        var found = new List<(string Name, bool Ok, string Info)>[seeds.Length];
        Parallel.For(0, seeds.Length, i => found[i] = Play(seeds[i]));
        foreach (var list in found) foreach (var (name, ok, info) in list) Check(name, ok, info);
    }

    /// <summary>
    /// Spielstände zum Ansehen: am Anfang, wenn die Reserve aufgebraucht ist, und dieselbe Anlage kurz nach den halben und nach allen Verbesserungen,
    /// wenn die Stadt mit der neuen Reserve wieder baut.
    /// Danach lassen sie sich mit --laden=DATEI öffnen, auch in einer älteren Fassung desselben Formats, für Bilder vorher und nachher.
    /// </summary>
    public static void WriteScenes(string folder, int seed)
    {
        Directory.CreateDirectory(folder);
        var w = Start(seed) ?? throw new Exception("kein Platz");
        void Save(string name)
        {
            File.WriteAllText(Path.Combine(folder, name + ".json"), SaveGame.Write(w));
            var p = w.Plants[0];
            Console.WriteLine($"{name}: Kraftwerk {p.X}x{p.Y}, Stadt {w.City.X}x{w.City.Y} ({w.City.Layout.Width}x{w.City.Layout.Height}), {w.City.DemandKw / 1000.0:0.0} MW, {w.City.Limit}, Baustellen {w.City.ActiveSites}");
        }
        void Play(int minutes) { for (int i = 0; i < minutes * Minute; i++) w.Step(); }
        void Buy(int level) { w.Money = 1_000_000_000; w.Boost(level == World.MaxUpgradeLevel ? 5 : 3); foreach (var u in new[] { Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.CableCapacity }) while (w.LevelOf(u) < level && w.TryBuy(u)) { } w.Money = 5_000; }
        w.Money = 500;
        // Die Figur steht neben dem Kraftwerk
        (w.Player.X, w.Player.Y) = (w.Plants[0].X + 1.5, w.Plants[0].Y + 4.5);
        Play(3); Save("1-waechst");
        Play(25); Save("2-steht");
        Buy(4); Play(2); Save("3-ausgebaut");
        Buy(World.MaxUpgradeLevel); Play(2); Save("4-voll-ausgebaut");
    }

    static List<(string, bool, string)> Play(int seed)
    {
        const int hours = 4;
        var all = new List<(string, bool, string)>();
        string on = $"(Karte {seed}, {Biomes.All[seed % Biomes.All.Count].Name})";
        if (Start(seed) is not { } w) { all.Add(($"Kette steht {on}", false, "kein Platz")); return all; }
        var c = w.City;
        int first = c.Steps, steps = first, last = 0, dark = 0, ghosts = 0;
        for (int i = 0; i < hours * 60 * Minute; i++)
        {
            w.Step();
            if (c.Steps > steps) { steps = c.Steps; last = i; }
            if (c.Limit != CityLimit.None && c.ActiveSites > 0) ghosts++; // Baustelle, obwohl nichts wachsen kann
            if (i > Minute && !c.FullyLit) dark++;
        }
        string info = $"nach {hours} Stunden {c.DemandKw / 1000.0:0.0} von {c.GoalKw / 1000} MW, zuletzt gewachsen nach {last / Minute} min, dunkel {dark / World.TicksPerSecond} s, {c.Limit}";
        all.Add(($"Kette: Mit der Startanlage wächst die Stadt zuerst {on}", steps > first, info));
        all.Add(($"Kette: Reines Warten baut die Stadt nicht fertig {on}", !c.Built && c.DemandKw < c.GoalKw / 2 && last < hours * 30 * Minute, info));
        all.Add(($"Kette: Ohne Reserve steht das Wachstum, und keine Baustelle bleibt stehen {on}", c.Limit != CityLimit.None && c.ActiveSites == 0 && ghosts == 0, info));
        bool more = true;
        foreach (var u in new[] { Upgrade.Plant1, Upgrade.MinerSpeed, Upgrade.MinerSpeed, Upgrade.Plant1 }) more &= w.TryBuy(u);
        for (int i = 0; i < 40 * Minute; i++) w.Step();
        all.Add(($"Kette: Wer ausbaut, schafft Reserve, und sie wächst weiter {on}", more && c.Steps > steps && !c.Built, $"{steps} auf {c.Steps} von {c.MaxSteps} Stufen"));
        return all;
    }
}
