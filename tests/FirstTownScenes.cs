using Fabrik.Sim;

/// <summary>
/// Die Vorlagen „Einstieg A bis D“ des Testlabors: dieselbe Karte, derselbe Platz, dieselbe Tageszeit, nur die Anlage ist verschieden groß. "kette vorlagen ORDNER" baut sie,
/// "kette vergleich [Minuten]" spielt sie weiter und druckt, was man der Stadt ansieht. Damit lassen sich zwei Fassungen der Wachstumsregel nebeneinanderlegen.
/// </summary>
static class FirstTownScenes
{
    const int Minute = 60 * World.TicksPerSecond, Seed = 3, Morning = World.DayTicks * 35 / 100;
    static readonly (string Name, int Mines, bool Stages)[] All = [("einstieg-a", 1, false), ("einstieg-b", 2, false), ("einstieg-c", 4, false), ("einstieg-d", 4, true)];

    /// <summary>Ein Kraftwerk mit Wasser und so vielen von vier Minen, dann so lange gespielt, bis sich an der Stadt nichts mehr tut. Mit Stufen kurz vorher alle gekauft, dann wächst sie gerade wieder.</summary>
    static World Build(int mines, bool stages)
    {
        for (int seed = Seed; ; seed++)
        {
            var site = new Site(seed, Biomes.Meadow); var w = site.World; (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet) = (1_000_000_000, true, MillRules.CoalToUnlock, true);
            if (site.Find(EntityKind.Plant, 4, Site.Middle(w.City, true), Site.Middle(w.City, false), 60, 16) is not { } line || site.Build(line) is not { } p || site.Connect(p, w.City) < 0) continue;
            if (!LabScenes.Water(w, p)) continue; // alle vier auf derselben Karte, auch wenn nur eine ein zweites Mal Pumpen braucht
            while (w.Miners.Count > mines) { var far = w.Miners.MaxBy(m => Math.Abs(m.X - p.X) + Math.Abs(m.Y - p.Y))!; w.Remove(far.X, far.Y); }
            (w.Player.X, w.Player.Y) = (w.Player.PrevX, w.Player.PrevY) = (w.City.X + w.City.Layout.Width / 2 + 0.5, w.City.Y + w.City.Layout.Height + 2.5);
            Until(w, 3, stages ? Morning - 3 * Minute / 2 : Morning);
            if (stages)
            {
                w.Boost(5); foreach (var u in new[] { Upgrade.Plant1, Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.CableCapacity }) while (w.LevelOf(u) < World.MaxUpgradeLevel && w.TryBuy(u)) { }
                if (!LabScenes.Water(w, p)) continue;
                Until(w, 1, Morning);
            }
            w.Money = 500; return w;
        }
        static void Until(World w, int days, int time) { for (int i = 0; i < (days - 1) * World.DayTicks; i++) w.Step(); do w.Step(); while (w.DayTick != time); }
    }

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, mines, stages) in All)
        {
            var w = Build(mines, stages); File.WriteAllText(Path.Combine(folder, name + ".json"), SaveGame.Write(w));
            Console.WriteLine($"{name}: Karte {w.Seed}, Minen {w.Miners.Count}, Pumpen {w.WaterPumps.Count}, Stufe {w.LevelOf(Upgrade.Plant1)}, {State(w)}, Tageszeit {100 * w.DayTick / World.DayTicks} %");
        }
    }
    static string State(World w) => $"Stadt {w.City.SuppliedKw / 1000.0:0.0} von {w.City.DemandKw / 1000.0:0.0} MW, Baustellen {w.City.ActiveSites}, Reserve {w.City.ReserveKw / 1000.0:0.0} MW, {w.City.Limit}, Kraftwerk {w.Plants[0].LimitNow}";

    /// <summary>Jede Vorlage zeigt, wofür sie da ist, auch noch nach den 30 Sekunden, die man zusehen soll.</summary>
    public static void Run(Action<string, bool, string> Check)
    {
        foreach (var (name, mines, stages) in All)
        {
            var w = Build(mines, stages); string from = State(w); bool fits = w.City.FullyLit && w.City.ActiveSites == (stages ? 5 : 0); var watch = new FirstTownTests.Watch(w, lit: true);
            for (int i = 0; i < Minute / 2; i++) { w.Step(); watch.Look(); }
            if (mines < 4) Check($"Vorlage {name}: Am Kraftwerk steht, dass mehr Kohle helfen würde", w.Plants[0].LimitNow == PlantLimit.LittleCoal, $"{w.Plants[0].LimitNow}, Dampf {w.Plants[0].Steam}, Vorrat {w.Plants[0].Stock}");
            Check($"Vorlage {name}: {(stages ? "viel Reserve, fünf Kräne" : "hell, und es wird nicht gebaut")}", fits && watch.Dark == 0 && w.City.ActiveSites == (stages ? 5 : 0), from);
        }
    }

    public static void Compare(int minutes)
    {
        foreach (var (name, mines, stages) in All)
        {
            var w = Build(mines, stages); string from = State(w); var watch = new FirstTownTests.Watch(w, lit: true);
            for (int i = 0; i < minutes * Minute; i++) { w.Step(); watch.Look(); }
            Console.WriteLine($"{name}: {from}; nach {minutes} min {State(w)}, {watch}");
        }
    }
}
