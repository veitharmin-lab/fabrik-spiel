using Fabrik.Sim;

/// <summary>Übriger Strom geht billig ins Netz, und neue Stadt-Level bringen einmal Geld.</summary>
static class SurplusTests
{
    /// <summary>Kraftwerk mit gerader Leitung zur Stadt, die nicht wächst.</summary>
    static (World w, Plant p) Line(int steps, bool cable = true)
    {
        var w = new World(64, 40, 1) { Money = 100_000 };
        int y = w.City.Y + 3, x = w.City.X - 6;
        w.TryPlace(EntityKind.Plant, x - 3, y - 1, Dir.East);
        if (cable) for (; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
        w.City.SetSteps(steps);
        return (w, w.Plants[0]);
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        {   // Voller Bunker: Die Stadt nimmt 3 MW, 7 MW gehen für ein Fünftel ins Netz
            var (w, p) = Line(3);
            for (int i = 0; i < 1400; i++) { p.Coal = p.Spec.Capacity; p.Endless = true; w.City.SetSteps(3); if (i == 200) (w.Money, w._surplusRevenue) = (0, 0); w.Step(); }
            Check("Übriger Strom bringt ein Fünftel", w.SurplusIncome == 8 && w.Money is 25 or 26 or 27 && w.SurplusKw == 7_000, $"{w.SurplusIncome} $ von {w.Money} $ in einer Minute, {w.SurplusKw} kW");
            Check("Die Anzeige der Last bleibt, was die Stadt nimmt", p.LoadKw == 3_000 && w.PlantsKw == 3_000 && w.City.FullyLit && p.LimitNow == PlantLimit.CityFull);
        }
        {   // Kohle für 5 MW, die Stadt braucht 3: Verkauft wird nur, was sonst nicht mehr in den Bunker passt
            var (w, p) = Line(3);
            p.Coal = p.Spec.Capacity; p.Endless = true; // gefüttert wird von Hand, ohne Minen
            bool lit = true, kept = true; long feed = 0; int start = p.Coal;
            for (int i = 0; i < 20 * 600; i++)
            {
                if ((feed += 5_000) >= PowerRules.CoalEnergy && p.Coal < p.Spec.Capacity) { feed -= PowerRules.CoalEnergy; p.Coal++; }
                w.City.SetSteps(3); w.Step();
                lit &= w.City.FullyLit; kept &= p.Stocked && w.SpareKw >= 7_000;
            }
            double got = w._surplusRevenue / (double)PowerRules.SurplusPrice / (20 * 600);
            Check("Bei knapper Kohle geht nur der Rest ins Netz", got is > 1_900 and < 2_150, $"{got:F0} kW im Schnitt");
            Check("Stadt und ihre Reserve merken davon nichts", lit && kept && p.Steam == Plant.FullSteam);
            long made = w.CoalBurned * PowerRules.CoalEnergy - p.Fire, used = w.EnergySold + w._surplusRevenue / PowerRules.SurplusPrice;
            Check("Kein Strom aus dem Nichts", made == used, $"{made} und {used}");
        }
        {
            var (w, p) = Line(3);
            for (int i = 0; i < 400; i++) { p.Coal = 15; w.City.SetSteps(3); w.Step(); }
            Check("Ohne vollen Bunker wird nichts verkauft", w.SurplusIncome == 0 && w.SurplusKw == 0);
            (w, p) = Line(3, cable: false);
            for (int i = 0; i < 400; i++) { p.Coal = p.Spec.Capacity; w.Step(); }
            Check("Ohne Kabel zu einer Stadt auch nicht", w._surplusRevenue == 0 && w.CoalBurned <= 1);
        }
        {   // Mehr als das Kabel trägt, kommt nicht hinaus
            var w = new World(64, 40, 1) { Money = 1_000_000 };
            int y = w.City.Y + 3, x0 = w.City.X - 18;
            for (int i = 0; i < 4; i++) w.TryPlace(EntityKind.Plant, x0 + i * 4, y - 3, Dir.South);
            for (int x = x0; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            for (int i = 0; i < 400; i++) { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.City.SetSteps(3); w.Step(); }
            Check("Das Kabel begrenzt den Verkauf", w.Plants.Count == 4 && Math.Abs(w.SurplusKw + 3_000 - w.CableMaxKw) <= 4 && w.CableMaxKw < 40_000, $"{w.SurplusKw} kW, Kabel {w.CableMaxKw} kW");
            string saved = SaveGame.Write(w); var again = SaveGame.Read(saved); int shown = w.SurplusKw;
            for (int i = 0; i < 20; i++) { foreach (var p in again.Plants) p.Coal = p.Spec.Capacity; again.Step(); }
            Check("Eine Sekunde nach dem Laden steht schon wieder da, was übrig ist", shown > 0 && Math.Abs(again.SurplusKw - shown) * 20 < shown, $"{again.SurplusKw} statt {shown} kW");
            again = SaveGame.Read(saved);
            for (int i = 0; i < 2000; i++) { w.Step(); again.Step(); }
            Check("Verkauf übersteht Speichern", again.Checksum() == w.Checksum() && again.SurplusIncome == w.SurplusIncome && w.SurplusIncome > 0);
        }
        {   // Städte bleiben klar das bessere Geschäft
            Check("Jede Stadt zahlt mindestens das Vierfache", World.NewRegion(77, null, Difficulty.Normal).Cities.All(c => c.Plan.DollarsPerMwh >= 4 * PowerRules.SurplusPrice));
            // Kraftwerk mit drei Minen nur für übrigen Strom, ohne Band und Kabel gerechnet
            double Minutes(int plants) => (World.PriceOf(EntityKind.Plant, plants) + Enumerable.Range(3 * plants, 3).Sum(i => (double)World.PriceOf(EntityKind.Miner, i)))
                / World.IncomeAt(World.PlantBaseKw - 3 * PowerRules.MinerKw, PowerRules.SurplusPrice);
            Check("Nur für übrigen Strom bauen lohnt sich kaum", Minutes(3) > 15 && Minutes(6) > 40 && Minutes(12) > 150, string.Join(", ", new[] { 1, 3, 6, 12, 30 }.Select(n => $"Kraftwerk {n + 1}: {Minutes(n):F0} min")));
        }
        {   // Level: einmal Geld, nicht noch einmal nach dem Laden
            var w = World.NewRegion(77, null, Difficulty.Normal);
            bool once = true, small = true; string info = "";
            foreach (var c in w.Cities)
            {
                long bonus = 0, paid = 0; int ups = 0, from = c.Level;
                c.Connected = true;
                for (int i = 0; i < 20 * 3600 * 6 && !c.Built; i++)
                {
                    c.Supply(c.DemandKw); c.ReserveKw = c.UsefulReserveKw; c.Sooty = false;
                    if (c.WantsCoal) c.TryInsert(w, ItemType.Coal, Dir.East, 0, 0);
                    c.Step(); paid += c.SuppliedKw;
                    if (c.TakeLevelBonus() is > 0 and var b) { ups++; bonus += b; }
                }
                once &= c.Built && c.Level == c.MaxLevel && ups == c.MaxLevel - from && c.TakeLevelBonus() == 0;
                long earned = paid * c.Plan.DollarsPerMwh / World.RevenuePerDollar;
                small &= bonus > 0 && bonus * 6 < earned;
                info += $"{ups} Level {bonus} von {earned} $, ";
            }
            Check("Jedes neue Level zahlt genau einmal", once, info);
            Check("Der Bonus bleibt klein", small);
            w = World.NewRegion(77, null, Difficulty.Normal);
            w.City.SetSteps(w.City.MaxSteps / 2); w.Step();
            Check("Und kommt nur fürs Wachsen", w.LevelBonus == 0);
            var again = SaveGame.Read(SaveGame.Write(w)); again.Step();
            Check("Nach dem Laden kommt er nicht noch einmal", again.LevelBonus == w.LevelBonus);
            var old = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!;
            foreach (var c in old["Cities"]!.AsArray()) c!.AsObject().Remove("PaidLevel");
            old.AsObject().Remove("LevelBonus");
            again = SaveGame.Read(old.ToJsonString()); again.Step();
            Check("Ein Spielstand aus 0.8 bekommt ihn nur für neue Level", again.LevelBonus == 0);
        }
        {   // Echter Spielstand aus Version 0.8: drei Städte, 14 Kraftwerke
            using var file = new StreamReader(typeof(SurplusTests).Assembly.GetManifestResourceStream("0.8.json")!);
            var w = SaveGame.Read(file.ReadToEnd());
            long money = w.Money, earned = w.Earned; var levels = w.Cities.Select(c => c.Level).ToArray();
            Check("Spielstand aus 0.8 lädt", w.Plants.Count == 14 && w.Cities.Count == 11 && money > 500_000 && w.Blueprints.Count == 0 && w.LevelBonus == 0, $"{money} $, Level {string.Join(" ", levels)}");
            for (int i = 0; i < 20 * 600; i++) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } w.Step(); }
            Check("und läuft mit den neuen Regeln weiter", w.BlueprintsFree && w.SurplusIncome > 0 && w.Money == money + w.Earned - earned, $"Level jetzt {string.Join(" ", w.Cities.Select(c => c.Level))}, Bonus {w.LevelBonus} $, übriger Strom {w.SurplusIncome} $");
            var again = SaveGame.Read(SaveGame.Write(w));
            Check("Neu gespeichert bleibt alles gleich", again.Checksum() == w.Checksum());
        }
        {   // Jede einzelne Zahl einer Stadt verdreht: Entweder lehnt das Laden ab, oder das Spiel läuft
            var w = World.NewRegion(77, null, Difficulty.Normal); w.Step();
            string text = SaveGame.Write(w); int refused = 0, fine = 0; string broken = "";
            foreach (var key in new[] { "StartKw", "GoalKw", "Minutes", "Price", "Coal", "Burnt", "PaidLevel" })
                foreach (long bad in new long[] { 0, -1, 1, 2_000_000_000 })
                {
                    var data = System.Text.Json.Nodes.JsonNode.Parse(text)!;
                    data["Cities"]![0]![key] = bad;
                    World again;
                    try { again = SaveGame.Read(data.ToJsonString()); } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { refused++; continue; } catch (Exception e) { broken += $"{key}={bad} beim Laden {e.GetType().Name}, "; continue; }
                    try { foreach (var c in again.Cities) c.Connected = true; for (int i = 0; i < 100; i++) again.Step(); fine++; } catch (Exception e) { broken += $"{key}={bad} {e.GetType().Name}, "; }
                }
            foreach (int part in new[] { 2, 3 })
            {
                var data = System.Text.Json.Nodes.JsonNode.Parse(text)!;
                data["Cities"]![0]!["Layout"]!["Lots"]![0]![part] = 0;
                try { SaveGame.Read(data.ToJsonString()); broken += $"Haus {part}, "; } catch (InvalidDataException) { refused++; }
            }
            Check("Verdrehte Stadtwerte stürzen nicht ab", broken == "" && refused >= 6, $"{refused} abgelehnt, {fine} spielbar {broken}");
        }
    }
}
