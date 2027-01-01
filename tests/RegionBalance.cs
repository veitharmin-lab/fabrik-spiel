using Fabrik.Sim;

/// <summary>
/// Grobe Rechnung für eine ganze Region: Wann ist welche Stadt fertig, und worauf wartet man bis dahin?
/// Städte und Preise sind echt, die Fabrik ist nur eine Zahl: Kohle kommt überall an, Kabel und Bänder kosten nichts, Verträge gibt es nicht.
/// Der erste Entwurf stammt aus dem Test von Version 0.7.
/// </summary>
static class RegionBalance
{
    struct Fleet { public int Mines, Mills, First, Second, Fields, Refined; }
    /// <summary>Field: ein Ölfeld mit Pumpen, Tank und Ölkraftwerken. Refine: dieselbe Menge Öl geht durch Kolonne, Koker und Dieselgeneratorfarmen, das Gas zurück ins Feld.</summary>
    enum Buy { Mine, Mill, First, Second, Speed, Power, Power2, PowerOil, Field, Refine }
    /// <summary>Gekaufte Stufen von Kraftwerk 1, Kraftwerk 2 und Öl.</summary>
    readonly record struct Stages(int One, int Two, int Oil)
    {
        public Stages With(Buy b) => b switch { Buy.Power => this with { One = One + 1 }, Buy.Power2 => this with { Two = Two + 1 }, Buy.PowerOil => this with { Oil = Oil + 1 }, _ => this };
    }
    static bool IsUpgrade(Buy b) => b is Buy.Speed or Buy.Power or Buy.Power2 or Buy.PowerOil;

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

    /// <summary>Dieselben Regionen mit Öl. Dazu, was herauskäme, wenn alles aus Öl das Eineinhalbfache kostete.</summary>
    public static void RunOil(double[] factors)
    {
        var runs = (from seed in new[] { 77, 3 } from plans in new[] { false, true } from factor in factors.Prepend(0) select (seed, plans, factor)).ToArray();
        var texts = new string[runs.Length];
        Parallel.For(0, runs.Length, i => texts[i] = Play(runs[i].seed, 25, runs[i].plans, runs[i].factor));
        for (int i = 0; i < runs.Length; i++) Console.WriteLine($"{(runs[i].factor == 0 ? "OHNE ÖL" : $"MIT ÖL, Preise mal {runs[i].factor}")}: {texts[i]}\n");
    }

    /// <summary>So viele Pumpen stellt ein Spieler auf ein Feld: ein Drittel mehr, als am sparsamsten wäre.</summary>
    static int PumpsOn(long strength) => (int)Math.Max(2, Math.Round(strength * 4 / 3 / 3_000.0));
    static double CrudeFrom(long strength) => OilRules.Settle(strength, PumpsOn(strength) * 3_000).Flow; // Gramm je Sekunde
    /// <summary>Was ein Feld gibt, in kW. Verfeinert gemessen in OilTests: 89,2 statt 60 MW aus 6 kg/s.</summary>
    /// <param name="power">Das Upgrade holt aus jedem Kilo mehr Strom, es braucht also nie mehr Kraftwerke je Pumpe.</param>
    static double OilKw(long strength, bool refined, int power) => CrudeFrom(strength) * 10 * (refined ? 1.49 : 1) * World.PowerPercentAt(power) / 100 - PumpsOn(strength) * OilRules.PumpKw;

    /// <summary>Leistung nach Abzug des Eigenverbrauchs, wenn alles eingeschwungen ist, in kW.</summary>
    static double Net(Fleet f, int speed, Stages power)
    {
        const double energy = PowerRules.CoalEnergy / (double)World.TicksPerSecond;
        double coal = f.Mines * 0.5 * (4 + speed) / 4, room1 = f.First * 100.0 * World.PowerPercentAt(power.One), room2 = f.Second * 300.0 * World.PowerPercentAt(power.Two);
        double dust = Math.Min(Math.Min(f.Mills * World.MillMaxRate, coal), room2 / (1.5 * energy)), made = dust * 1.5 * energy;
        coal -= dust;
        double raw = Math.Min(coal, (room2 - made) / (1.2 * energy));
        made += raw * 1.2 * energy; coal -= raw;
        return made + Math.Min(room1, coal * energy) - f.Mines * PowerRules.MinerKw * (4 + speed) / 4.0 - f.Mills * MillRules.Kw;
    }

    /// <param name="oil">0: niemand baut Öl, sonst so oft sein Preis</param>
    static string Play(int seed, double seconds, bool plans, double oil = 0)
    {
        var w = World.NewRegion(seed, Biomes.Meadow, Difficulty.Normal);
        var cities = w.Cities;
        // Zu jeder Stadt ab der dritten gehört ein Ölfeld, draußen sind sie größer
        long[] fields = [.. w.OilFields.Select(o => o.Strength).Order()]; int hands = 0;
        double Net(Fleet g, int speed, Stages power) { double kw = RegionBalance.Net(g, speed, power); for (int i = 0; i < g.Fields; i++) kw += OilKw(fields[i], i < g.Refined, power.Oil); return kw; }
        int Halls(long strength, bool refined) => (int)Math.Ceiling(OilKw(strength, refined, 0) / 30_000.0);
        double Many(EntityKind k, double had, double more) { double sum = 0; for (int i = 0; i < Math.Ceiling(more); i++) sum += World.PriceOf(k, (int)had + i); return sum * oil; }
        double FieldPrice(Fleet g)
        {
            long at = fields[g.Fields]; double pumps = 0, plants = 0;
            for (int i = 0; i < g.Fields; i++) { pumps += PumpsOn(fields[i]); if (i >= g.Refined) plants += Halls(fields[i], false); }
            return Many(EntityKind.Pump, pumps, PumpsOn(at)) + Many(EntityKind.Tank, g.Fields, 1) + Many(EntityKind.OilPlant, plants, Halls(at, false)) + 80 * World.PriceOf(EntityKind.Pipe, 0) * oil;
        }
        double RefinePrice(Fleet g)
        {
            double Columns(int i) => Math.Ceiling(CrudeFrom(fields[i]) / 6_000); double had = 0, halls = 0;
            for (int i = 0; i < g.Refined; i++) { had += Columns(i); halls += Halls(fields[i], true); }
            double n = Columns(g.Refined);
            return Many(EntityKind.Column, had, n) + Many(EntityKind.Coker, had, n) + Many(EntityKind.Injector, had, n) + Many(EntityKind.MotorHall, halls, Halls(fields[g.Refined], true)) + Many(EntityKind.Tank, g.Fields + 2 * g.Refined, 2) + 200 * World.PriceOf(EntityKind.Pipe, 0) * oil;
        }
        var f = new Fleet { Mines = 1, First = 1 };
        double money = 30, mined = 0, until = 0;
        double earned = 0, surplus = 0, bonuses = 0, spareKw = 0;
        var power = new Stages(); int planned = 0, speed = 0, open = 1, ready = 0, wait = 0;
        long tick = 0;
        cities[0].Connected = true;
        var lines = new List<string>();
        // Forschung: Er hält Labore für ein Zehntel seiner Leistung und kauft immer das Billigste, was gerade geht. Die Wirkung zählt hier nicht mit
        int labs = 0; double points = 0, labShare = 0; var probes = new double[4]; var known = new List<string>(); long labSeconds = 0;
        int busy = 0, poor = 0, idle = 0, longest = 0; double since = 0;

        static double Stage(Upgrade u, int had, int plants) => plants > 0 && had < UpgradeRules.MostOf(u) ? World.CostOf(u, had) : double.MaxValue;
        double PriceFor(Buy b, Fleet g, bool free) => b switch
        {
            Buy.Mine => World.PriceOf(EntityKind.Miner, g.Mines) + 10, // mit Band und Mast
            Buy.First => World.PriceOf(EntityKind.Plant, g.First) + 15,
            Buy.Second => free ? World.PriceOf(EntityKind.Plant2, g.Second) + 30 : double.MaxValue,
            Buy.Mill => free ? World.PriceOf(EntityKind.Mill, g.Mills) + 15 : double.MaxValue,
            Buy.Speed => speed < World.MaxUpgradeLevel ? World.CostOf(Upgrade.MinerSpeed, speed) : double.MaxValue,
            Buy.Power => Stage(Upgrade.Plant1, power.One, g.First),
            Buy.Power2 => Stage(Upgrade.Plant2, power.Two, g.Second),
            Buy.PowerOil => Stage(Upgrade.Oil, power.Oil, g.Fields),
            Buy.Field => oil > 0 && w.Knows(Tech.Oil) && g.Fields < Math.Min(fields.Length, open - 2) ? FieldPrice(g) : double.MaxValue,
            _ => oil > 0 && w.Knows(Tech.Gas) && g.Refined < g.Fields ? RefinePrice(g) : double.MaxValue,
        };
        // Je Pumpe, Tank und Kraftwerk ein Handgriff, zwei für die Leitung. Die Raffinerie ist mehr Arbeit, weil drei Stoffe auseinander müssen
        int HandsFor(Buy b) => b == Buy.Field ? PumpsOn(fields[f.Fields]) + 1 + Halls(fields[f.Fields], false) + 2 : 3 * (int)Math.Ceiling(CrudeFrom(fields[f.Refined]) / 6_000) + 2 + Halls(fields[f.Refined], true) + 6;
        static Fleet With(Fleet g, Buy b) { switch (b) { case Buy.Mine: g.Mines++; break; case Buy.Mill: g.Mills++; break; case Buy.First: g.First++; break; case Buy.Second: g.Second++; break; case Buy.Field: g.Fields++; break; case Buy.Refine: g.Refined++; break; } return g; }

        while (ready < cities.Count && tick < (long)MaxHours * 3600 * World.TicksPerSecond)
        {
            double net = Net(f, speed, power), before = earned;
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
                    if (bonus > 0 && w.ProbesForLevel(c) is > 0) { int p = (int)ResearchTree.ProbeOf(c.Type); probes[p] = Math.Min(w.ProbeRoom((Probe)p), probes[p] + w.Perks.Probes); } // die Proben führt diese Rechnung selbst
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
                points += used * World.TicksPerSecond / ResearchRules.EnergyPerPoint * w.LabRate / 10_000;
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
            Buy best = Buy.Mine; double score = 0, coalPrice = 0, coalGain = 0; int coalHands = 1;
            // Jeder Kauf zählt zusammen mit den Minen, die er danach braucht
            foreach (var b in Enum.GetValues<Buy>())
            {
                double cost = PriceFor(b, f, unlocked);
                if (cost == double.MaxValue || b is Buy.Field or Buy.Refine) continue;
                var g = With(f, b);
                int s = speed + (b == Buy.Speed ? 1 : 0); var p = power.With(b);
                for (int extra = 0; extra < 12; extra++)
                {
                    double gain = (Net(g, s, p) - net) / cost;
                    if (gain > score * 1.001) (score, best, coalPrice, coalGain, coalHands) = (gain, b, cost, Net(g, s, p) - net, IsUpgrade(b) ? extra : extra + (b == Buy.Second ? 2 : 1));
                    cost += PriceFor(Buy.Mine, g, true); g = With(g, Buy.Mine);
                }
            }
            // Auf Öl spart er höchstens zehn Minuten, und nur wenn es ihn je Sekunde Sparen und Bauen weiter bringt als Kohle
            double income = Math.Max(1, (earned - before) / BuildStep * World.TicksPerSecond), hand = plans && open >= BlueprintRules.FromCity ? seconds * 0.54 : seconds;
            double coal = coalGain / Math.Max(coalPrice / income, Math.Max(1, coalHands) * hand);
            foreach (var b in new[] { Buy.Field, Buy.Refine })
                if (PriceFor(b, f, unlocked) is var ask && ask < double.MaxValue && Math.Max(0, ask - money) / income is var save && save < 600 && (Net(With(f, b), speed, power) - net) / (save + HandsFor(b) * hand) is var worth && worth > coal) { best = b; coal = worth; }
            double price = PriceFor(best, f, unlocked);
            if (money < price) { poor++; longest = Math.Max(longest, ++wait); continue; }
            money -= price; wait = 0; hands++; double oilTime = best is Buy.Field or Buy.Refine ? HandsFor(best) * hand : 0;
            if (best == Buy.Speed) speed++; else if (IsUpgrade(best)) power = power.With(best); else f = With(f, best);
            // Mit Bauplan ab der dritten Stadt: Hinlegen ist ein Handgriff für bis zu 16 Gebäude, solange Geld da ist. Die Hälfte passt
            // nicht zur Kohle und wird von Hand gesetzt
            if (plans && open >= BlueprintRules.FromCity && !IsUpgrade(best) && best is not (Buy.Field or Buy.Refine) && planned < 16)
            {
                planned++;
                until = now + (planned % 2 == 0 ? seconds : 2);
                continue;
            }
            planned = 0;
            until = now + (IsUpgrade(best) ? 5 : best == Buy.Second ? 2 * seconds : oilTime > 0 ? oilTime : seconds);
            if (best is Buy.Field or Buy.Refine) lines.Add($"     {now / 3600,5:F1} h: {(best == Buy.Field ? $"Ölfeld {f.Fields} mit {PumpsOn(fields[f.Fields - 1])} Pumpen" : $"Raffinerie an Feld {f.Refined}")} für {price:N0} $, gibt {Net(f, speed, power) / 1e3 - net / 1e3:N0} MW, {price / Math.Max(1, (Net(f, speed, power) - net) / 1e3):N0} $ je MW");
        }
        return $"Region {seed}, {cities.Count} Städte in {tick / 3600.0 / World.TicksPerSecond:F1} h, {hands} Käufe, {seconds} s je Handgriff{(plans ? ", mit Bauplänen" : "")}{(ready < cities.Count ? $", nach {MaxHours} h noch nicht fertig" : "")}\n{string.Join("\n", lines)}\n  Forschung: {string.Join(", ", known)}. Am Ende {labs} Labore, im Schnitt {labShare / Math.Max(1, labSeconds):P0} des Stroms, {points:F0} Punkte übrig";
    }
}
