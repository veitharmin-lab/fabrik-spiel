namespace Fabrik.Sim;

/// <summary>Verträge: wann sie kommen, wer zuerst Strom bekommt, Bonus, Strafe, Vertrauen, Kündigen, Speichern.</summary>
static class ContractTests
{
    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        World Fresh(int seed = 1) => new(MapGenerator.Generate(seed, Biomes.Meadow)) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        void Plants(World w, int city, int count, EntityKind kind = EntityKind.Plant2)
        {
            var c = w.Cities[city];
            foreach (var s in c.Layout.Sockets.Take(count))
            {
                int x = c.X + s.X, y = c.Y + s.Y, size = World.SizeOf(kind);
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                w.TryPlace(kind, px, py, s.Dir.Opposite());
            }
        }
        void Go(World w, int ticks, bool fuel = true) { for (int i = 0; i < ticks; i++) { if (fuel) foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); } }

        var w = Fresh();
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 59 / 100); Go(w, 5);
        Check("Vor 60 % der ersten Stadt kein Angebot", !w.ContractsKnown && w.Cities.All(c => c.Offer == null));
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 61 / 100); Go(w, 5);
        var city = w.Cities[1];
        Check("Dann meldet sich Stadt 2, sonst keine", city.Offer != null && w.Cities.Where(c => c != city).All(c => c.Offer == null), $"{city.Type.Name} {city.Offer}");
        Check("Ohne Kabel kann man nicht unterschreiben", city.Offer is { Fits: false } && w.Do(CommandType.SignContract, 1) == 0 && city.Contract == null);
        for (int i = 0; i < 3; i++) { w.TryBuy(Upgrade.PlantPower); w.TryBuy(Upgrade.CableCapacity); }
        Plants(w, 1, 9); Go(w, 5);
        var offer = city.Offer!.Value;
        Check("Mit genug Strom schon", offer.Fits && offer.NeedKw == offer.Kw && offer.Price == city.Plan.DollarsPerMwh * 120 / 100, offer.ToString());
        int houses = city.SuppliedKw, all = w.SuppliedKw;
        Check("Unterschrieben", w.Do(CommandType.SignContract, 1) == 1 && city.Contract?.Kw == offer.Kw && city.Offer == null && w.Do(CommandType.SignContract, 1) == 0);
        Go(w, 2);
        Check("Der Vertrag kommt zum Verbrauch der Stadt dazu", city.Contract!.SuppliedKw == offer.Kw && city.SuppliedKw >= houses && w.SuppliedKw >= all + offer.Kw && w.LossKw == 0);
        long before = w.ContractIncome; Go(w, 1200);
        long minute = World.IncomeAt(offer.Kw, offer.Price);
        Check("Er zahlt den Vertragspreis", Math.Abs(w.ContractIncome - before - minute) <= 1, $"{minute} $ je Minute");
        Go(w, World.DayTicks - 1202);
        Check("Nach einem Tag Bonus und Vertrauen", w.ContractBonus == city.Contract.Bonus && city.Trust == 1 && city.Contract.Bonus > 0, $"Bonus {city.Contract.Bonus} $, Strafe {city.Contract.Fine} $");
        Go(w, 3);
        Check("Dann will sie mehr, und die nächste Stadt meldet sich", city.Offer?.Kw > offer.Kw && w.Cities[2].Offer != null && w.Cities[3].Offer == null);
        Check("Kontostand geht auf", 120 + w.Earned - w.SpentOnBuildings - w.SpentOnUpgrades - w.SpentOnHelpers - w.Fines == w.Money);

        // Knapper Strom: erst der Vertrag, dann die Häuser
        w.Cities[1].SetSteps(city.MaxSteps); Go(w, 5);
        foreach (var p in w.Plants.ToList()) w.Remove(p.X, p.Y);
        w = Reload(w); city = w.Cities[1];
        Check("Vertrag übersteht Speichern", city.Contract is { } k && k.Kw == offer.Kw && city.Trust == 1 && w.ContractBonus > 0);
        w.Plants.ToList().ForEach(p => w.Remove(p.X, p.Y));
        Plants(w, 1, 1); Go(w, 5);
        Check("Bei Strommangel geht der Vertrag vor", city.Contract!.SuppliedKw == Math.Min(city.Contract.Kw, w.PlantsKw) && !city.FullyLit, $"{w.PlantsKw} kW, Vertrag {city.Contract.SuppliedKw}, Häuser {city.SuppliedKw}");

        // Ausfall
        foreach (var p in w.Plants) p.Coal = p.Dust = 0;
        long money = w.Money, bonus = w.ContractBonus; int guard = 0;
        while (city.Contract.ShortTicks == 0 && guard++ < 20_000) { w.Step(); }
        long fines = w.Fines; int trust = city.Trust;
        Go(w, ContractRules.GraceTicks - 2, false);
        Check("Fünf Sekunden kosten nichts", w.Fines == fines && city.Trust == trust);
        Go(w, 3, false);
        Check("Danach Strafe und Vertrauen weg", w.Fines == fines + city.Contract.Fine && city.Trust == trust - 1 && city.Contract.Failing);
        Go(w, ContractRules.FineEvery, false);
        Check("Jede weitere Minute kostet wieder, Vertrauen nur einmal", w.Fines == fines + 2 * city.Contract.Fine && city.Trust == Math.Max(0, trust - 1));
        w.Money = 5; Go(w, ContractRules.FineEvery, false);
        Check("Niemand rutscht ins Minus", w.Money == 0);

        Check("Kündigen", w.Do(CommandType.CancelContract, 1) == 1 && city.Contract == null && w.Do(CommandType.CancelContract, 1) == 0);
        Go(w, 5);
        Check("Danach einen Tag kein Angebot", city.Offer == null);
        w = Reload(w); city = w.Cities[1];
        Go(w, World.DayTicks);
        Check("Dann wieder", city.Offer != null);

        // Verlust im Kabel: Das Angebot rechnet ihn mit ein, und wer unterschreibt, hat danach keinen Ausfall
        var plans = CityPlans.Roll(1, 2);
        var far = new World(240, 60, 1, null, [City.Square(20, 26, plans[0]), City.Square(200, 26, plans[1])]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        far.Cities[0].SetSteps(far.Cities[0].MaxSteps);
        while (far.TryBuy(Upgrade.PlantPower)) { }
        while (far.TryBuy(Upgrade.CableCapacity)) { }
        for (int line = 28; line <= 30; line += 2)
        {
            far.TryPlace(EntityKind.Plant2, 60, line == 28 ? line - 4 : line + 1, line == 28 ? Dir.South : Dir.North);
            for (int x = 27; x < 200; x++) far.TryPlace(EntityKind.Cable, x, line, Dir.East);
        }
        Go(far, 5);
        var there = far.Cities[1];
        var o = there.Offer!.Value;
        Check("Langes Kabel: Das Angebot rechnet den Verlust dazu", o.NeedKw > o.Kw * 105L / 100 && o.NeedKw < o.Kw * 130L / 100, $"{o}, frei {far.SpareKw}, Verlust {far.LossKw}");
        Check("Das reicht", o.Fits && far.TrySign(1));
        Go(far, 40);
        Check("Danach kein Ausfall", there.Contract!.ShortTicks == 0 && there.FullyLit && far.Cities[0].FullyLit, $"frei {far.SpareKw}, Verlust {far.LossKw}");

        var single = new World(64, 40, 7) { Money = 10_000 };
        single.City.SetSteps(single.City.MaxSteps); Go(single, 10);
        Check("Alte Karten mit einer Stadt haben keine Verträge", !single.ContractsKnown);

        World Reload(World x)
        {
            string json = SaveGame.Write(x);
            var y = SaveGame.Read(json);
            Check("Laden und Speichern ergibt dasselbe", SaveGame.Write(y) == json);
            return y;
        }
    }
}
