using Fabrik.Sim;

/// <summary>Ausbau der Kraftwerke: je Level sechs Stufen, jedes Upgrade gilt für alle Anlagen seiner Art und für keine andere.</summary>
static class UpgradeTests
{
    static readonly Upgrade[] Power = [Upgrade.Plant1, Upgrade.Plant2, Upgrade.Wind, Upgrade.Sun, Upgrade.Oil];

    public static void Run(Checker Check) { Kinds(Check); Prices(Check); Shown(Check); Saves(Check); Running(Check); }

    static World Empty() => new(200, 80, 1) { Money = 100_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, Wet = true };

    /// <summary>Alles, was ein Upgrade verändern könnte.</summary>
    static Dictionary<string, (Upgrade Of, long Value)> Values(World w) => new()
    {
        ["Kraftwerk 1"] = (Upgrade.Plant1, w.MaxKwOf(EntityKind.Plant)), ["Wasser 1"] = (Upgrade.Plant1, w.ThirstOf(EntityKind.Plant)),
        ["Kraftwerk 2"] = (Upgrade.Plant2, w.MaxKwOf(EntityKind.Plant2)), ["Wasser 2"] = (Upgrade.Plant2, w.ThirstOf(EntityKind.Plant2)),
        ["Windrad"] = (Upgrade.Wind, w.TurbineKwOf(EntityKind.Turbine)), ["großes Windrad"] = (Upgrade.Wind, w.TurbineKwOf(EntityKind.Turbine2)),
        ["Wechselrichter"] = (Upgrade.Sun, w.InverterMaxKw), ["Sandspeicher"] = (Upgrade.Sun, w.SandMaxKw), ["Sand fasst"] = (Upgrade.Sun, w.SandCapacity),
        ["Ölkraftwerk"] = (Upgrade.Oil, w.BurnerKwOf(EntityKind.OilPlant)), ["Dieselgeneratorfarm"] = (Upgrade.Oil, w.BurnerKwOf(EntityKind.MotorHall)),
    };

    static void Kinds(Checker Check)
    {
        string bad = "";
        foreach (var u in Power)
        {
            var w = Empty(); var before = Values(w); int bought = 0;
            while (w.TryBuy(u))
            {
                bought++;
                foreach (var (name, (of, now)) in Values(w)) if (now * 100 != before[name].Value * (of == u ? 100 + 40 * bought : 100)) bad += $" {u} Kauf {bought}: {name} {before[name].Value} auf {now};";
            }
            if (bought != 5 || w.CostOf(u) != -1) bad += $" {u} {bought} Mal gekauft;";
        }
        Check("Ausbau: fünf Käufe je Art, jeder gibt 40 % der Grundleistung, und nur der eigenen Art", bad == "", bad);
        var one = Empty(); one.TryBuy(Upgrade.Plant1); one.TryBuy(Upgrade.Plant2); one.TryBuy(Upgrade.Plant2);
        Check("Ausbau: die Stufe zählt ab eins und je Level", one.StageOf(EntityKind.Plant) == 2 && one.StageOf(EntityKind.Plant2) == 3 && World.SizeOf(EntityKind.Plant) == 3 && World.SizeOf(EntityKind.Plant2) == 4);
    }

    static void Prices(Checker Check)
    {
        var w = Empty(); long start = w.Money; var paid = new List<long>();
        while (w.CostOf(Upgrade.Plant1) is > 0 and var cost) { w.TryBuy(Upgrade.Plant1); paid.Add(cost); }
        Check("Ausbau: jede Stufe kostet das Zweieinhalbfache der vorigen, und alles steht in der Statistik", paid is [1_000, 2_500, 6_250, 15_625, 39_062 or 39_063] && start - w.Money == paid.Sum() && w.SpentOnUpgrades == paid.Sum(), string.Join(" ", paid));
        var poor = Empty(); poor.Money = 1_999;
        Check("Ausbau: ohne genug Geld geht nichts, und die Zahl im Befehl muss stimmen", !poor.TryBuy(Upgrade.Plant2) && poor.Money == 1_999 && poor.Do(CommandType.BuyUpgrade, World.UpgradeCount) == 0 && poor.Do(CommandType.BuyUpgrade, -1) == 0);
    }

    static void Shown(Checker Check)
    {
        var w = Empty(); w.Credit(10_000_000);
        bool Only(params Upgrade[] all) => Power.All(u => w.IsVisible(u) == all.Contains(u));
        bool start = Only(Upgrade.Plant1); w.TryPlace(EntityKind.Plant2, 60, 40, Dir.East); bool two = Only(Upgrade.Plant1, Upgrade.Plant2);
        w.Learn(Tech.Wind); bool known = Only(Upgrade.Plant1, Upgrade.Plant2); w.TryBuy(Upgrade.Plant2); w.Remove(60, 40);
        Check("Ausbau: im Fenster steht nur, was man schon gebaut oder verbessert hat", start && two && known && Only(Upgrade.Plant1, Upgrade.Plant2));
        var fresh = new World(64, 40, 7); Check("Ausbau: am Anfang ist nichts davon zu sehen", Power.All(u => !fresh.IsVisible(u)));
    }

    static void Saves(Checker Check)
    {
        var w = Empty(); for (int i = 0; i < Power.Length; i++) for (int k = 0; k <= i % 5; k++) w.TryBuy(Power[i]); w.TryBuy(Upgrade.BeltSpeed);
        var v = SaveGame.Read(SaveGame.Write(w));
        Check("Ausbau: Speichern und Laden behält jede Stufe", Enum.GetValues<Upgrade>().All(u => v.LevelOf(u) == w.LevelOf(u)) && v.Checksum() == w.Checksum());
        string levels = "\"Levels\":[" + string.Join(",", Enum.GetValues<Upgrade>().Select(w.LevelOf)), why = ""; try { SaveGame.Read(SaveGame.Write(w).Replace(levels, levels[..^1] + "6")); } catch (Exception e) { why = e.Message; }
        Check("Ausbau: eine siebte Stufe im Spielstand fällt auf", why.Contains("Upgrade"), why);
        int[][] old = [.. Enumerable.Range(0, 9).Select(l => UpgradeRules.Renewed([3, 2, l, 7]))];
        Check("Ausbau: aus dem alten gemeinsamen Upgrade wird je Art die nächste Stufe, nie weniger Leistung als vorher", old.Select((n, l) => n[0] == 3 && n[1] == 2 && n[3] == 7 && Power.All(u => n[(int)u] is var s && s <= 5 && World.PowerPercentAt(s) >= 100 + 25 * l)).All(ok => ok), string.Join(" ", old.Select(n => n[2])));
    }

    /// <summary>Im laufenden Betrieb: Ein Kauf wirkt auf alle stehenden Kraftwerke dieses Levels und auf neue, und der Brennstoff reicht für mehr Strom.</summary>
    static void Running(Checker Check)
    {
        var w = Empty(); w.Wet = false; var c = w.City; c.SetSteps(c.MaxSteps);
        w.TryPlace(EntityKind.Plant, 20, 20, Dir.East); w.TryPlace(EntityKind.Plant, 20, 26, Dir.East); w.TryPlace(EntityKind.Plant2, 20, 32, Dir.East);
        w.TryBuy(Upgrade.Plant1); w.TryPlace(EntityKind.Plant, 20, 40, Dir.East); w.Step();
        Check("Ausbau: gilt sofort für alle Kraftwerke dieses Levels, auch für später gebaute", w.Plants.Where(p => p.Kind == EntityKind.Plant).All(p => w.MaxKwOf(p) == 14_000) && w.Plants.Count == 4 && w.Plants.Single(p => p.Kind == EntityKind.Plant2) is var big && w.MaxKwOf(big) == 30_000, string.Join(" ", w.Plants.Select(p => w.MaxKwOf(p))));
    }
}
