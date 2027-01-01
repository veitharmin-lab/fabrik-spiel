using Fabrik.Sim;

/// <summary>
/// Baut die Ausgangslagen "Nutzen der Städte" für das Testlabor: eine echte Karte, echte Minen, eine Rechenstadt kurz vor Level 4 und vier Labore.
/// Die Lagen ohne, mit und mit doppeltem Vorteil sind bis auf diesen einen Wert gleich. Ändert sich das Kohlekraftwerk, entstehen sie hiermit neu.
/// Aufruf: tests stadtlagen testlabor/vorlagen/0.14, danach die Zeilen in PRUEFSUMMEN.txt erneuern
/// </summary>
static class CityScenes
{
    public static void Write(string dir)
    {
        Directory.CreateDirectory(dir);
        void Measure(string name)
        {
            var w = SaveGame.Read(File.ReadAllText(Path.Combine(dir, name + ".json"))); long first = w.Points; int ready = 0, up = 0, level = w.Cities[1].Level;
            for (int s = 1; s <= 900; s++) { Run(w, 1); if (up == 0 && w.Cities[1].Level > level) up = s; if (ready == 0 && w.StateOf(Tech.HighVoltage) == TechState.Open && w.Points >= 1500 && w.ProbesOf(Probe.Blue) >= 30) ready = s; if (s == 300) Console.WriteLine($"  nach 5 min {w.Points - first} Punkte mehr, {w.ProbesOf(Probe.Blue)} Proben, Labore {w.LabKw / 1000} MW"); }
            Console.WriteLine($"  {name}: Level {level + 1} nach {up} s, Hochspannung nach {ready} s, nach 15 min {w.Points - first} Punkte, Level {w.Cities[1].Level}");
        }
        void Save(string name, World w) { string json = SaveGame.Write(w); w = SaveGame.Read(json); w.Step(); File.WriteAllText(Path.Combine(dir, name + ".json"), json); Console.WriteLine($"{name}: {json.Length / 1024} KB, {Tell(w)}"); }

        string start = SaveGame.Write(Build());
        World Again(CityPerkRules? perks = null) { var w = SaveGame.Read(start); if (perks != null) w.Perks = perks; return w; }
        Save("rechenstadt-ohne", Again(new(0, 0))); Save("rechenstadt-fuenf", Again()); Save("rechenstadt-zehn", Again(new(10, 5)));

        // Zwei Kraftwerke sind ausgefallen: Die Stadt ist zum Teil dunkel, ihr Vorteil ruht. Die Labore laufen weiter
        var dark = Again();
        Cut(dark, dark.Plants[^1]); Cut(dark, dark.Plants[^2]);
        Run(dark, 5); Save("rechenstadt-dunkel", dark);

        // Der Strom ist verteilt, Geld für mehr ist da: Lohnt sich das nächste Level?
        var full = Again(); var town = full.Cities[1]; Cut(full, full.Plants[^1]);
        for (int i = 0; i < 60 && town.Ahead is not { Need: LevelNeed.Power }; i++) Run(full, 30);
        full.Money = 4_000; Save("naechstes-level", full);
        foreach (string name in new[] { "ohne", "fuenf", "zehn", "dunkel" }) Measure("rechenstadt-" + name);
    }

    /// <summary>Nimmt das Kabel gleich hinter dem Kraftwerk weg.</summary>
    static void Cut(World w, Plant p) { if (w.Cables.FirstOrDefault(c => c.X >= p.X - 1 && c.X <= p.X + p.Size && c.Y >= p.Y - 1 && c.Y <= p.Y + p.Size) is { } c) w.Remove(c.X, c.Y); }
    static void Run(World w, int seconds) { for (int i = 0; i < seconds * World.TicksPerSecond; i++) w.Step(); }
    static string Tell(World w) => $"{w.Points} Punkte, {w.ProbesOf(Probe.Blue)} blaue Proben, Labore {w.Labs.Count} mit {w.LabKw / 1000} von {w.LabNeedKw / 1000} MW, {string.Join(", ", w.Cities.Where(c => c.Connected).Select(c => $"{c.Name} Level {c.Level} {c.SuppliedKw / 1000} von {c.DemandKw / 1000} MW {c.Limit} {c.Ahead?.Need} frei {c.SpareKw / 1000} fehlen {c.Ahead?.LacksKw / 1000} {c.TicksToLevel() / World.TicksPerSecond} s"))}";

    const int Centre = 4; // die letzten Kraftwerke hängen an der Rechenstadt
    static World Build()
    {
        var site = new Site(31, Biomes.Meadow); var w = site.World; var (home, centre) = (w.Cities[0], w.Cities[1]);
        w.Money = 50_000_000; w.SecondStageSeen = true; w.CoalMined = MillRules.CoalToUnlock; w.Wet = true; w.BlueprintsFree = true; // sonst zeigt sich die Richtung Technik erst mit der dritten Stadt
        for (int i = 0; i < 4; i++) foreach (var u in new[] { Upgrade.MinerSpeed, Upgrade.Plant2, Upgrade.CableCapacity, Upgrade.BeltSpeed }) w.TryBuy(u);
        int Plants(City c, int count)
        {
            int built = 0;
            for (int i = 0; i < count; i++) if (site.Find(EntityKind.Plant2, 8, Site.Middle(c, true), Site.Middle(c, false), 90, 16) is { } line && site.Build(line) is { } p && site.Connect(p, c) > 0)
                {
                    w.Step(); if (!LabRefit.Irrigate(w, p)) Console.WriteLine($"FEHLER: kein Wasser für {p.X},{p.Y}");
                    built++;
                }
            return built;
        }
        Console.WriteLine($"Kraftwerke: {Plants(home, 3)} an der {home.Name}, {Plants(centre, Centre)} an der {centre.Name}");
        home.SetSteps(home.MaxSteps); centre.SetSteps(centre.MaxSteps * 49 / 100); w.Learn(Tech.Instruments); Run(w, 1);
        ResearchTests.AddLab(w, w.Plants[^Centre], 4);
        for (int i = 0; i < 900; i++) { Run(w, 1); foreach (var p in w.Plants) if (p.Coal < 4) p.Coal = 12; } // anlaufen lassen, im Spiel schaufelt man von Hand nach
        w.Do(CommandType.SetLabs, (int)LabMode.First); // so bekommen sie in allen Lagen gleich viel Strom, verglichen wird nur der Vorteil
        centre.SetSteps(centre.MaxSteps * 47 / 100); Run(w, 20);
        while (centre.TicksToLevel() is not < 75 * World.TicksPerSecond) Run(w, 1);
        (w.Player.X, w.Player.Y) = (Site.Middle(centre, true), centre.Y + centre.Layout.Height + 2); (w.Player.PrevX, w.Player.PrevY) = (w.Player.X, w.Player.Y);
        w.Money = 20_000; w.Points = 1_200; w.GiveProbes(Probe.Blue, 26);
        return w;
    }
}
