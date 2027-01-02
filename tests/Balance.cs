using Fabrik.Sim;

/// <summary>
/// Wie lange dauert die erste Stadt? Preise, Kraftwerke, Netz und Stadt sind echt, nur der Weg der Kohle ist vereinfacht:
/// Alle Minen speisen alle Kraftwerke. Wer nicht baut, wartet entweder auf Geld oder darauf, dass die Stadt wächst.
/// </summary>
static class Balance
{
    /// <param name="Seconds">Zeit je Handgriff: hinlaufen, überlegen, Mine samt Band oder Kraftwerk samt Kabel bauen</param>
    /// <param name="AheadKw">So viel Reserve will er haben, bevor er aufhört zu bauen</param>
    sealed record Style(string Name, double Seconds, int AheadKw, bool Upgrades = true, bool Second = true, bool Mills = true);

    static readonly Style[] Styles =
    [
        new("gut", 25, 16_000), new("mittel", 45, 5_000), new("langsam", 75, 0),
        new("ohne Upgrades", 25, 10_000, Upgrades: false), new("ohne Mühle", 25, 10_000, Mills: false), new("ohne Kraftwerk 2", 25, 10_000, Second: false),
    ];
    const int Firsts = 12, Seconds2 = 3;

    public static void Run(bool verbose)
    {
        var texts = new string[Styles.Length];
        Parallel.For(0, Styles.Length, i => texts[i] = Play(Styles[i], verbose));
        foreach (var t in texts) Console.WriteLine(t);
    }

    struct Fleet { public int Mines, Mills, First, Second; }

    static string Play(Style style, bool verbose)
    {
        var w = Site();
        var have = new Fleet { Mines = 1, First = 1 };
        w.Money = 30; // nach der ersten Mine, dem ersten Kraftwerk und der Leitung
        double busy = 0, poor = 0, idle = 0, until = 0, coal = 0, dust = 0, mined = 0; int next = 0; long sites = 0; int longest = 0, run = 0;
        int seen = -1, free = -1;
        var log = new List<string>(); var lines = new List<string>();
        var first = w.Plants.Where(p => p.Kind == EntityKind.Plant).ToArray();
        var second = w.Plants.Where(p => p.Kind == EntityKind.Plant2).ToArray();

        double MineRate(int speed) => 0.5 * speed / 100;
        // Nutzbare Leistung in kW, wenn alles eingeschwungen ist
        double Net(Fleet f, int speed, int power, int power2) { var (one, two) = Lasts(f, speed, power, power2); return one + two; }
        // Dasselbe getrennt für alle Kraftwerke 1 und alle Kraftwerke 2, die zuerst gefüttert werden. Den Eigenverbrauch tragen beide
        (double One, double Two) Lasts(Fleet f, int speed, int power, int power2)
        {
            double c = f.Mines * MineRate(speed), e = PowerRules.CoalEnergy * 20.0; // kW je Stück und Sekunde
            double cap1 = f.First * 100.0 * power, cap2 = f.Second * 300.0 * power2; // Ausbau in Prozent
            e = PowerRules.CoalEnergy / 20.0;
            double d = Math.Min(Math.Min(f.Mills * World.MillMaxRate, c), cap2 / (1.5 * e));
            double two = d * 1.5 * e; c -= d;
            double raw = Math.Min(c, (cap2 - two) / (1.2 * e)); two += raw * 1.2 * e; c -= raw;
            double one = Math.Min(cap1, c * e), own = f.Mines * PowerRules.MinerKw * speed / 100 + f.Mills * MillRules.Kw, left = one + two > 0 ? 1 - own / (one + two) : 0;
            return (one * left, two * left);
        }

        while (w.Tick < 20 * 3600 * 4 && !w.City.Complete)
        {
            int speed = w.MinerSpeedPercent, power = w.PowerPercentOf(Upgrade.Plant1), power2 = w.PowerPercentOf(Upgrade.Plant2);
            double got = have.Mines * MineRate(speed) / 20;
            if (coal < have.Mines) { coal += got; mined += got; } // sonst stehen die Minen
            double mill = Math.Min(coal, have.Mills * World.MillMaxRate / 20);
            if (have.Second > 0 && dust < have.Mills * 4) { coal -= mill; dust += mill; }
            for (int k = 0; k < have.Second; k++)
            {
                var p = second[(next + k) % have.Second];
                if (dust >= 1 && p.Dust < p.Spec.Capacity) { dust--; p.Dust++; }
                else if (coal >= 1 && p.Coal < p.Spec.Capacity && p.Dust < p.Spec.Capacity / 2) { coal--; p.Coal++; }
            }
            for (int k = 0; k < have.First && coal >= 1; k++)
            {
                next++;
                var p = first[next % have.First];
                if (p.Coal < p.Spec.Capacity) { coal--; p.Coal++; }
            }
            // Eigenverbrauch
            int own = have.Mines * PowerRules.MinerKw * speed / 100 + have.Mills * MillRules.Kw;
            foreach (var p in w.Plants.OrderByDescending(p => p.Fire)) { int take = Math.Min(own, p.Fire / 2); p.Fire -= take; own -= take; if (own == 0) break; }

            double now = w.Tick / 20.0;
            if (seen < 0 && have.First >= MillRules.PlantsToReveal) seen = (int)now;
            bool unlocked = style.Second && seen >= 0 && mined >= MillRules.CoalToUnlock;
            if (unlocked && free < 0) { free = (int)now; log.Add($"[{now / 60:F0}: FREI]"); }
            if (now < until) { busy++; run = 0; }
            else
            {
                double net = Net(have, speed, power, power2);
                bool stuck = (!w.City.FullyLit || w.City.Limit == CityLimit.NoSpare) && net > w.City.DemandKw + 2000 && w.City.ReserveKw == 0 && w.Cables.Any(c => c.State == CableState.Strained);
                double PriceOf(string what, Fleet f) => what switch
                {
                    "Mine" => Prices.Mine * Math.Pow(Prices.MineGrowth, f.Mines) + 10,
                    "Kraftwerk" => f.First >= Firsts ? 1e12 : Prices.Plant * Math.Pow(Prices.PlantGrowth, f.First) + 15,
                    "Kraftwerk2" => f.Second >= Seconds2 || !unlocked ? 1e12 : Prices.Plant2 * Math.Pow(Prices.Plant2Growth, f.Second) + 30,
                    "Mühle" => !unlocked || !style.Mills ? 1e12 : Prices.Mill * Math.Pow(Prices.MillGrowth, f.Mills) + 15,
                    "Minentempo" => style.Upgrades && w.CostOf(Upgrade.MinerSpeed) is > 0 and var c ? c : 1e12,
                    "Kraftwerkstärke" => style.Upgrades && w.CostOf(Upgrade.Plant1) is > 0 and var c ? c : 1e12,
                    _ => style.Upgrades && f.Second > 0 && w.CostOf(Upgrade.Plant2) is > 0 and var c ? c : 1e12,
                };
                static Fleet With(Fleet f, string what) { switch (what) { case "Mine": f.Mines++; break; case "Kraftwerk": f.First++; break; case "Kraftwerk2": f.Second++; break; case "Mühle": f.Mills++; break; } return f; }
                string best = "Mine"; double score = 0;
                // Jeder Kauf wird mit den Minen zusammen bewertet, die er danach braucht. Was sofort wirkt, geht vor.
                foreach (var what in new[] { "Mine", "Kraftwerk", "Kraftwerk2", "Mühle", "Minentempo", "Kraftwerkstärke", "Kraftwerkstärke2" })
                {
                    var f = With(have, what); double cost = PriceOf(what, have);
                    int sp = what == "Minentempo" ? speed + 25 : speed, po = what == "Kraftwerkstärke" ? power + UpgradeRules.StagePercent : power, po2 = what == "Kraftwerkstärke2" ? power2 + UpgradeRules.StagePercent : power2;
                    for (int extra = 0; extra < 8; extra++)
                    {
                        double s = (Net(f, sp, po, po2) - net) / cost;
                        if (s > score * 1.001) (score, best) = (s, what);
                        cost += PriceOf("Mine", f); f = With(f, "Mine");
                    }
                }
                double price = PriceOf(best, have);
                if (stuck) (best, price) = ("Kabel", w.CostOf(Upgrade.CableCapacity) is > 0 and var cc ? cc : 1e12);
                int goal = Math.Min(w.City.GoalKw, w.City.DemandKw + style.AheadKw);
                bool asks = w.City is { Limit: CityLimit.NoSpare, WaitsForBunker: false }; // dann steht dort, dass ihr Strom fehlt, und jeder baut weiter
                if (!stuck && !asks && w.City.FullyLit && net >= goal) { idle++; longest = Math.Max(longest, ++run); }
                else if (w.Money < price) { poor++; longest = Math.Max(longest, ++run); }
                else
                {
                    if (best == "Minentempo") w.TryBuy(Upgrade.MinerSpeed);
                    else if (best == "Kraftwerkstärke") w.TryBuy(Upgrade.Plant1);
                    else if (best == "Kraftwerkstärke2") w.TryBuy(Upgrade.Plant2);
                    else if (best == "Kabel") w.TryBuy(Upgrade.CableCapacity);
                    else { w.Money -= (long)price; have = With(have, best); }
                    until = now + (best is "Mine" or "Kraftwerk" or "Mühle" ? style.Seconds : best == "Kraftwerk2" ? 2 * style.Seconds : 5);
                    log.Add($"{now / 60:F0}:{best}"); run = 0;
                }
            }
            var (lasts1, lasts2) = Lasts(have, w.MinerSpeedPercent, w.PowerPercentOf(Upgrade.Plant1), w.PowerPercentOf(Upgrade.Plant2));
            Supply(w, p => Array.IndexOf(first, p) is >= 0 and var i ? i < have.First ? lasts1 / have.First : 0 : Array.IndexOf(second, p) < have.Second ? lasts2 / have.Second : 0);
            w.Step();
            sites += w.City.ActiveSites;
            if (verbose && w.Tick % (20 * 300) == 0) lines.Add($"  Minute {w.Tick / 1200,2}: {w.City.SuppliedKw / 1000,3} von {w.City.Steps,3} MW, möglich {Net(have, w.MinerSpeedPercent, w.PowerPercentOf(Upgrade.Plant1), w.PowerPercentOf(Upgrade.Plant2)) / 1000:F0}, {have.First}+{have.Second} Kraftwerke, {have.Mines} Minen, {have.Mills} Mühlen, {w.Money} $, {w.IncomePerMinute} $/min");
        }
        double all = w.Tick;
        string text = $"{style.Name}: {(w.City.Complete ? "fertig" : "NICHT fertig")} nach {all / 1200:F0} Minuten, frei ab {free / 60}, {have.First}+{have.Second} Kraftwerke, {have.Mines} Minen, {have.Mills} Mühlen, {log.Count} Käufe, baut {busy / all:P0}, wartet auf Geld {poor / all:P0}, auf die Stadt {idle / all:P0}, am längsten {longest / 20} s, im Schnitt {sites / all:F1} Baustellen, übrig {w.Money} $";
        return verbose ? string.Join("\n", lines) + (lines.Count > 0 ? "\n" : "") + text + "\n  " + string.Join(" ", log) : text;
    }

    /// <summary>So viel Strom ergibt die Kohle auf Dauer an jedem Kraftwerk. Im Spiel steht das in Minen und Bändern, die es hier nicht gibt, und ohne sie wüchse die Stadt nicht.</summary>
    static void Supply(World w, Func<Plant, double> lasts)
    {
        long[] kw = [.. w.Plants.Select(p => (long)lasts(p))]; if (kw.SequenceEqual(w._plantCoalKw)) return;
        w._coalWay = [.. Enumerable.Range(0, kw.Length)]; w._coalWayKw = kw; w._plantCoalKw = kw; w._plantShareKw = kw; w._gridDirty = true;
    }

    /// <summary>Zwölf Kraftwerke 1 auf zwei Leitungen und drei Kraftwerke 2 auf der anderen Seite der Stadt. Ohne Kohle bleiben sie aus.</summary>
    static World Site()
    {
        var w = new World(64, 40, 7) { Money = 10_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        var c = w.City;
        for (int i = 0; i < Firsts; i++)
        {
            bool west = i % 2 == 0;
            int x = c.X - 5 - i / 2 * 4, y = west ? c.Y - 4 : c.Y + City.Cells + 1;
            w.TryPlace(EntityKind.Plant, x, y, west ? Dir.South : Dir.North);
            int row = west ? y + 3 : y - 1;
            for (int cx = x; cx < c.X + 5; cx++) w.TryPlace(EntityKind.Cable, cx, row, Dir.East);
        }
        for (int i = 0; i < Seconds2; i++)
        {
            int py = c.Y + 2 + (i - 1) * 6, row = c.Y + 2 + i, at = Math.Clamp(row, py, py + 3);
            if (!w.TryPlace(EntityKind.Plant2, c.X + 11, py, Dir.West)) throw new Exception("Kraftwerk 2 passt nicht");
            for (int cx = c.X + 10; cx > c.X + 8; cx--) w.TryPlace(EntityKind.Cable, cx, at, Dir.West);
            for (int cy = at; cy != row; cy += Math.Sign(row - at)) w.TryPlace(EntityKind.Cable, c.X + 9, cy, Dir.West);
            for (int cx = c.X + 9; cx >= c.X + City.Cells; cx--) w.TryPlace(EntityKind.Cable, cx, row, Dir.West);
        }
        w.Money = 0;
        return w;
    }
}
