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
        void Go(World w, int ticks, bool fuel = true) { for (int i = 0; i < ticks; i++) { foreach (var p in w.Plants) { p.Endless = fuel; if (fuel) p.Coal = p.Spec.Capacity; } w.Step(); } }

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
        Check("Dann will sie mehr, und die nächste Stadt meldet sich. Der Kurort will keinen Kohlestrom und schweigt", city.Offer?.Kw > offer.Kw && w.Cities[2].Offer == null && !w.Welcome(w.Cities[2]) && w.Cities[3].Offer != null);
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

        // Flackern: Aus und an in kurzen Abständen ist ein einziger Ausfall
        void Switch(bool on, int ticks) { for (int i = 0; i < ticks; i++) { foreach (var p in far.Plants) { p.Endless = on; p.Coal = on ? p.Spec.Capacity : 0; if (!on) p.Fire = p.Steam = p.Dust = 0; } far.Step(); } }
        void Settle() { Switch(true, 600); Check("Strom ist wieder da", there.Contract is { ShortTicks: 0 }); }
        Settle(); there.Trust = 3;
        long paid = far.Fines;
        for (int i = 0; i < 10; i++) { Switch(false, 120); Switch(true, 20); }
        Check("Zehnmal kurz weg: ein Ausfall, höchstens eine Stufe Vertrauen weniger", there.Trust == 2 && far.Fines - paid <= 2 * there.Contract!.Fine && far.Fines > paid, $"Strafe {far.Fines - paid} $, je Minute {there.Contract!.Fine} $");
        Settle(); there.Trust = 3; paid = far.Fines;
        for (int i = 0; i < 6; i++) { Switch(false, 70); Switch(true, 10); }
        Check("Flackern unter der Schonfrist zählt trotzdem", there.Trust == 2 && far.Fines > paid, $"Vertrauen {there.Trust}");
        Settle();

        // Erweitern kurz vor Tagesende bringt nicht den ganzen neuen Bonus
        there.Trust = 1; there.TrustDays = 0; far.Cities[0].SetSteps(1); Switch(true, 5);
        int guard2 = 0; while (there.Contract!.CleanTicks % World.DayTicks != World.DayTicks - 30 && guard2++ < World.DayTicks + 5) Switch(true, 1);
        long small = there.Contract.Bonus, before2 = far.ContractBonus;
        foreach (var c in far.Cities) c.SetSteps(1); Switch(true, 1);
        bool grown = far.TrySign(1); Switch(true, 40);
        Check("Erweitert kurz vor Tagesende: fast nur der alte Bonus", grown && there.Contract.Bonus > small && far.ContractBonus - before2 - small is >= 0 and <= 5, $"{small} $, jetzt {there.Contract.Bonus} $, bezahlt {far.ContractBonus - before2} $");

        // Kündigen in der Schonfrist, und Strafen lassen das Geld fürs erste Kraftwerk stehen
        far.CoalMined = 0; paid = far.Fines; Switch(false, 200); // bis alles leer ist
        Settle(); paid = far.Fines;
        int guard3 = 0; while (there.Contract!.ShortTicks == 0 && guard3++ < 1000) Switch(false, 1);
        far.TryCancel(1);
        Check("Kündigen in der Schonfrist kostet die Strafe", far.Fines > paid);
        far.TrySign(1); there.Contract = new Contract { Kw = 40_000, Price = 400 };
        foreach (var p in far.Plants.ToList()) far.Remove(p.X, p.Y);
        far.Money = 300; for (int i = 0; i < 10 * ContractRules.FineEvery; i++) far.Step();
        Check("Ohne Kraftwerk bleibt das Geld für eines übrig", far.Money == far.CostOf(EntityKind.Plant), $"{far.Money} $");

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
