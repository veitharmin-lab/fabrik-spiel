using Fabrik.Sim;

/// <summary>
/// Grobe Rechnung für eine ganze Region: Wann ist welche Stadt fertig, und worauf wartet man bis dahin?
/// Städte und Preise sind echt, die Fabrik ist nur eine Zahl: Kohle kommt überall an, Kabel und Bänder kosten nichts, Verträge gibt es nicht.
/// Der erste Entwurf stammt aus dem Test von Version 0.7.
/// </summary>
static class RegionBalance
{
    struct Fleet { public int Mines, Mills, First, Second; }
    enum Buy { Mine, Mill, First, Second, Speed, Power }

    const int BuildStep = World.TicksPerSecond; // einmal je Sekunde entscheidet der Spieler
    const double NextCityAt = 0.6;              // so weit ist eine Stadt gebaut, wenn er die nächste anschließt
    const int MaxHours = 30;

    public static void Run()
    {
        (int seed, double seconds, bool plans)[] runs = [(77, 25, false), (77, 25, true), (3, 25, false), (3, 25, true), (77, 45, false), (77, 45, true)];
        var texts = new string[runs.Length];
        Parallel.For(0, runs.Length, i => texts[i] = Play(runs[i].seed, runs[i].seconds, runs[i].plans));
        foreach (var t in texts) Console.WriteLine(t + "\n");
    }

    /// <summary>Leistung nach Abzug des Eigenverbrauchs, wenn alles eingeschwungen ist, in kW.</summary>
    static double Net(Fleet f, int speed, int power)
    {
        const double energy = PowerRules.CoalEnergy / (double)World.TicksPerSecond;
        double coal = f.Mines * 0.5 * (4 + speed) / 4, room1 = f.First * 2500.0 * (4 + power), room2 = f.Second * 7500.0 * (4 + power);
        double dust = Math.Min(Math.Min(f.Mills * World.MillMaxRate, coal), room2 / (1.5 * energy)), made = dust * 1.5 * energy;
        coal -= dust;
        double raw = Math.Min(coal, (room2 - made) / (1.2 * energy));
        made += raw * 1.2 * energy; coal -= raw;
        return made + Math.Min(room1, coal * energy) - f.Mines * PowerRules.MinerKw * (4 + speed) / 4.0 - f.Mills * MillRules.Kw;
    }

    static string Play(int seed, double seconds, bool plans)
    {
        var w = World.NewRegion(seed, Biomes.Meadow, Difficulty.Normal);
        var cities = w.Cities;
        var f = new Fleet { Mines = 1, First = 1 };
        double money = 30, mined = 0, until = 0;
        double earned = 0, surplus = 0, bonuses = 0, spareKw = 0;
        int planned = 0, speed = 0, power = 0, open = 1, ready = 0, wait = 0;
        long tick = 0;
        cities[0].Connected = true;
        var lines = new List<string>();
        // Forschung: Er hält Labore für ein Zehntel seiner Leistung und kauft immer das Billigste, was gerade geht. Die Wirkung zählt hier nicht mit
        int labs = 0; double points = 0, labShare = 0; var probes = new double[4]; var known = new List<string>(); long labSeconds = 0;
        int busy = 0, poor = 0, idle = 0, longest = 0; double since = 0;

        double PriceFor(Buy b, Fleet g, bool free) => b switch
        {
            Buy.Mine => World.PriceOf(EntityKind.Miner, g.Mines) + 10, // mit Band und Mast
            Buy.First => World.PriceOf(EntityKind.Plant, g.First) + 15,
            Buy.Second => free ? World.PriceOf(EntityKind.Plant2, g.Second) + 30 : double.MaxValue,
            Buy.Mill => free ? World.PriceOf(EntityKind.Mill, g.Mills) + 15 : double.MaxValue,
            Buy.Speed => speed < World.MaxUpgradeLevel ? World.CostOf(Upgrade.MinerSpeed, speed) : double.MaxValue,
            _ => power < World.MaxUpgradeLevel ? World.CostOf(Upgrade.PlantPower, power) : double.MaxValue,
        };
        static Fleet With(Fleet g, Buy b) { switch (b) { case Buy.Mine: g.Mines++; break; case Buy.Mill: g.Mills++; break; case Buy.First: g.First++; break; case Buy.Second: g.Second++; break; } return g; }

        while (ready < cities.Count && tick < (long)MaxHours * 3600 * World.TicksPerSecond)
        {
            double net = Net(f, speed, power);
            for (int i = 0; i < BuildStep; i++, tick++)
            {
                double left = net;
                for (int k = 0; k < open; k++)
                {
                    var c = cities[k];
                    if (i == 0)
                    {
                        c.SetTime((int)(tick % World.DayTicks));
                        c.Supply((int)Math.Clamp(left, 0, c.DemandKw));
                        left -= c.SuppliedKw;
                        if (c.WantsCoal) for (int q = 0; q < 10; q++) c.TryInsert(w, ItemType.Coal, Dir.East, 0, 0);
                    }
                    c.Step();
                    double paid = (double)c.SuppliedKw * c.Plan.DollarsPerMwh / World.RevenuePerDollar, bonus = c.TakeLevelBonus();
                    money += paid + bonus; earned += paid + bonus; bonuses += bonus;
                }
                if (i == 0) for (int k = 0; k < open; k++) cities[k].ReserveKw = (int)(spareKw = Math.Max(0, left));
            }
            double extraPay = Math.Max(0, spareKw) * PowerRules.SurplusPrice / World.RevenuePerDollar * BuildStep;
            money += extraPay; earned += extraPay; surplus += extraPay;
            double now = tick / (double)World.TicksPerSecond;
            if (open >= ResearchRules.FromCity)
            {
                w.LabsFree = true; w.BlueprintsFree |= open >= BlueprintRules.FromCity;
                double left = net; for (int k = 0; k < open; k++) left -= cities[k].SuppliedKw;
                double used = Math.Clamp(left, 0, labs * ResearchRules.LabKw);
                points += used * World.TicksPerSecond / ResearchRules.EnergyPerPoint * (w.Knows(Tech.Instruments) ? 1.5 : 1);
                labShare += net > 0 ? used / net : 0; labSeconds++;
                for (int k = 0; k < open; k++) { var p = ResearchTree.ProbeOf(cities[k].Type); if (cities[k].FullyLit) probes[(int)p] = Math.Min(w.ProbeRoom(p), probes[(int)p] + (k > 0 && k < open - 1 ? 2.0 : 1.0) * World.TicksPerSecond / ResearchRules.ProbeTicks); }
                if (labs * ResearchRules.LabKw < net / 10 && World.PriceOf(EntityKind.Lab, labs) is var price1 && money > 3 * price1) { money -= price1; labs++; }
                if (ResearchTree.All.Where(t => t.Ready && w.StateOf(t.Tech) == TechState.Open && points >= t.Points && probes[(int)t.Kind] >= t.Probes).MinBy(t => t.Points) is { } next)
                { points -= next.Points; probes[(int)next.Kind] -= next.Probes; w.Learn(next.Tech); known.Add($"{next.Name} {now / 3600:F1} h"); }
            }
            mined += f.Mines * 0.5 * (4 + speed) / 4;
            while (ready < cities.Count && cities[ready].Built)
            {
                double all = Math.Max(1, busy + poor + idle);
                lines.Add($"  {ready + 1,2} {cities[ready].Name,-17} {cities[ready].GoalKw / 1000,5} MW fertig nach {now / 3600,5:F1} h, Abschnitt {(now - since) / 60,4:F0} min: baut {busy / all,4:P0}, wartet auf Geld {poor / all,4:P0}, auf die Stadt {idle / all,4:P0}, am längsten {longest,4} s. {f.Mines} Minen, {f.Mills} Mühlen, {f.First}+{f.Second} Kraftwerke, {net / 1e6:F2} GW, übriger Strom {surplus / earned:P0} und Level {bonuses / earned:P1} aller Einnahmen");
                ready++; since = now; busy = poor = idle = longest = 0;
            }
            if (open < cities.Count && cities[open - 1].Steps >= NextCityAt * cities[open - 1].MaxSteps)
            {
                double far = Math.Sqrt(Math.Pow(cities[open].X - cities[0].X, 2) + Math.Pow(cities[open].Y - cities[0].Y, 2)) * 1.4;
                if (money > far * Prices.Cable) { money -= far * Prices.Cable; cities[open++].Connected = true; until = Math.Max(until, now) + far / 5; }
            }
            if (now < until) { busy++; wait = 0; continue; }

            double need = 0; for (int k = 0; k < open; k++) need += cities[k].DemandKw;
            if (net >= need + Math.Max(16_000, need / 4)) { idle++; longest = Math.Max(longest, ++wait); continue; }
            bool unlocked = mined >= MillRules.CoalToUnlock;
            Buy best = Buy.Mine; double score = 0;
            // Jeder Kauf zählt zusammen mit den Minen, die er danach braucht
            foreach (var b in Enum.GetValues<Buy>())
            {
                double cost = PriceFor(b, f, unlocked);
                if (cost == double.MaxValue) continue;
                var g = With(f, b);
                int s = speed + (b == Buy.Speed ? 1 : 0), p = power + (b == Buy.Power ? 1 : 0);
                for (int extra = 0; extra < 12; extra++)
                {
                    double gain = (Net(g, s, p) - net) / cost;
                    if (gain > score * 1.001) (score, best) = (gain, b);
                    cost += PriceFor(Buy.Mine, g, true); g = With(g, Buy.Mine);
                }
            }
            double price = PriceFor(best, f, unlocked);
            if (money < price) { poor++; longest = Math.Max(longest, ++wait); continue; }
            money -= price; wait = 0;
            if (best == Buy.Speed) speed++; else if (best == Buy.Power) power++; else f = With(f, best);
            // Mit Bauplan ab der dritten Stadt: Hinlegen ist ein Handgriff für bis zu 16 Gebäude, solange Geld da ist. Die Hälfte passt
            // nicht zur Kohle und wird von Hand gesetzt
            if (plans && open >= BlueprintRules.FromCity && best is not (Buy.Speed or Buy.Power) && planned < 16)
            {
                planned++;
                until = now + (planned % 2 == 0 ? seconds : 2);
                continue;
            }
            planned = 0;
            until = now + (best is Buy.Speed or Buy.Power ? 5 : best == Buy.Second ? 2 * seconds : seconds);
        }
        return $"Region {seed}, {cities.Count} Städte, {seconds} s je Handgriff{(plans ? ", mit Bauplänen" : "")}{(ready < cities.Count ? $", nach {MaxHours} h noch nicht fertig" : "")}\n{string.Join("\n", lines)}\n  Forschung: {string.Join(", ", known)}. Am Ende {labs} Labore, im Schnitt {labShare / Math.Max(1, labSeconds):P0} des Stroms, {points:F0} Punkte übrig";
    }
}
