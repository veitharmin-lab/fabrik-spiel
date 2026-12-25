using System.Diagnostics;
using System.Text.Json;
using Fabrik.Sim;
using static ExportTests;

/// <summary>Teil "regionen": in eine andere Region ziehen und zurück, was mitreist, was dort bleibt und was ruhende Regionen weiter bringen.</summary>
static class RegionTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Plans, Surveys, Trip, Quiet, Fields, Finish, Replays, Curves, Old);

    /// <summary>Fertige Heimat mit laufender Fabrik, das Land ist offen.</summary>
    internal static World Open()
    {
        var w = Mined(10);
        w.Money = 50_000_000;
        w.HireForTest(3);
        w.BlueprintsFree = true;
        w.LabsFree = true; w.Learn(Tech.SmokeFilters); w.Learn(Tech.Blasting);
        w.Do(CommandType.SaveBlueprint, 30 * w.Width + 9, 40 * w.Width + 13);
        Go(w, 1_200);
        if (w.Do(CommandType.RealmOpen, 0) != 1) throw new Exception("Das Land geht nicht auf");
        return w;
    }
    internal static World Travel(World w, int place) => w.Do(CommandType.Travel, place) == 1 ? w.Successor! : throw new Exception($"Reise nach {place} geht nicht");
    internal static int FreePlace(World w) => w.Realm[Layer.Country]!.Places.First(p => w.Regions.CanFound(p.Index)).Index;

    static void Plans(Checker Check)
    {
        int near = 0, all = 0, climate = 0; var counts = new HashSet<int>(); var seeds = new HashSet<int>(); string worst = ""; double far = 0;
        foreach (int seed in Enumerable.Range(1, 12))
        {
            var w = new World(64, 40, seed);
            var map = w.Realm.MapOf(Layer.Country);
            for (int i = 1; i < map.Places.Count; i++)
            {
                var p = w.Regions.PlanOf(i)!; all++;
                counts.Add(p.CityCount); seeds.Add(p.Seed);
                int least = CityPlans.Roll(p.Seed, 8).Sum(c => c.GoalKw / 1000), most = CityPlans.Roll(p.Seed, 12).Sum(c => c.GoalKw / 1000), goal = Math.Clamp(map.Places[i].GoalMw, least, most);
                double off = Math.Abs(p.GoalMw - goal) / (double)goal;
                if (off < 0.15) near++; if (off > far) (far, worst) = (off, $"{p.GoalMw} statt {map.Places[i].GoalMw} MW mit {p.CityCount} Städten");
                if (Climates.Of(p.Biome.Id) == map.Places[i].Climate || map.Places[i].Climate > Climate.Mountains && p.Biome == Biomes.Meadow) climate++;
            }
            Check($"Seed {seed}: Der Plan ist immer derselbe", w.Regions.PlanOf(1)!.Seed == new World(64, 40, seed).Regions.PlanOf(1)!.Seed && w.Regions.PlanOf(0) == null && w.Regions.PlanOf(99) == null);
        }
        Check("Die Städte passen zum Bedarf auf der Landkarte", near >= all * 9 / 10, $"{near} von {all}, am weitesten weg {worst}");
        Check("Jede Region hat eine eigene Karte und das Biom ihres Klimas", seeds.Count == all && climate == all && counts.Count > 2, $"{string.Join("/", counts.Order())} Städte");
    }

    static void Surveys(Checker Check)
    {
        var w = new World(64, 40, 5);
        var plan = w.Regions.PlanOf(2)!; var there = plan.Build();
        var s = RegionSurvey.Of(there);
        Check("Die Vorschau zählt, was dort wirklich liegt", s.Ore.SequenceEqual(RegionSurvey.Kinds.Select(k => Enumerable.Range(0, there.Width * there.Height).Count(i => there.OreAt(i % there.Width, i / there.Width) == k))) && s.Ore.All(n => n > 0), $"{s}, {string.Join("/", s.Ore)}");
        Check("Die Anteile ergeben zusammen das ganze Land", s.FreePercent + s.WoodPercent + s.WaterPercent + s.RockPercent is > 95 and <= 100);
        Check("Vergleich mit sich selbst ist hundert", Enumerable.Range(0, s.Ore.Length).All(i => s.PercentOf(s, i) == 100) && s.PercentOf(s with { Ore = [1, 0, 0, 0] }, 1) == 999);
        World a = Open(), b = Open(); int to = FreePlace(a); var ahead = b.Regions.PlanOf(to)!;
        b.Regions.Supply(ahead, new RegionPlan(to, ahead.Seed + 1, ahead.Biome, ahead.Difficulty, ahead.CityCount).Build()); // falsche Karte zählt nicht
        b.Regions.Supply(ahead, ahead.Build());
        var clock = Stopwatch.StartNew(); var fast = Travel(b, to); long took = clock.ElapsedMilliseconds;
        Check("Eine nebenher gebaute Region ergibt dasselbe Spiel", SaveGame.Write(Travel(a, to)) == SaveGame.Write(fast), $"Reise dann {took} ms");
        var dry = new RegionPlan(1, 5, Biomes.Desert, Difficulty.Normal, 8).Build(); var green = new RegionPlan(1, 5, Biomes.Meadow, Difficulty.Normal, 8).Build(); var high = new RegionPlan(1, 5, Biomes.Mountains, Difficulty.Normal, 8).Build();
        Check("Man sieht den Unterschied der Landschaften", RegionSurvey.Of(high).RockPercent > RegionSurvey.Of(green).RockPercent + 5 && RegionSurvey.Of(dry).WoodPercent < RegionSurvey.Of(green).WoodPercent, $"Wiese {RegionSurvey.Of(green)}, Wüste {RegionSurvey.Of(dry)}, Berge {RegionSurvey.Of(high)}");
    }

    static void Trip(Checker Check)
    {
        var w = Open();
        Check("Vor dem Land geht keine Reise", Mined(10) is var early && early.Do(CommandType.Travel, 1) == 0 && early.Successor == null);
        int to = FreePlace(w);
        Check("Nicht zu sich selbst und nicht ins Nichts", w.Do(CommandType.Travel, 0) == 0 && w.Do(CommandType.Travel, -1) == 0 && w.Do(CommandType.Travel, 99) == 0);
        w.Do(CommandType.BuyUpgrade, (int)Upgrade.MinerSpeed); w.SetBar(6, EntityKind.Lab); w.Player.Pocket = 7;
        var plan = w.Regions.PlanOf(to)!; string before = Home(w); long money = w.Money, tick = w.Tick; var firm = Firm(w);
        var clock = Stopwatch.StartNew();
        var n = Travel(w, to);
        long took = clock.ElapsedMilliseconds;
        Check("Die neue Region hat ihre eigene Karte und eigene Städte", n.Seed == plan.Seed && n.BiomeId == plan.Biome.Id && n.Cities.Count == plan.CityCount && n.Cities.Select(c => c.GoalKw).SequenceEqual(plan.Cities.Select(c => c.GoalKw)), $"{took} ms");
        Check("Sie ist leer wie am Anfang", n.Plants.Count + n.Miners.Count + n.Belts.Count + n.Cables.Count + n.Orders.Count == 0 && n.Station == null && !n.FinaleDone && n.Cities.All(c => !c.Built) && n.CostOf(EntityKind.Plant) == 50 && n.CostOf(EntityKind.Miner) == 10);
        Check("Die Figur steht am Startplatz", Math.Abs(n.Player.X - n.StartX - 1.5) < 0.01 && Math.Abs(n.Player.Y - n.StartY - 1.5) < 0.01 && n.Helpers.Count == w.Helpers.Count && n.Helpers.All(h => Math.Abs(h.X - n.Player.X) < 2));
        Check("Was der Firma gehört, ist dabei", Firm(n) == firm && n.Money == money && n.Tick == tick, $"\n{firm}\n{Firm(n)}");
        Check("Forschung wirkt auch hier", n.Cities.Where(c => c.Type.CleanAirRadius > 0).All(c => c.SmokeRadius < c.Type.CleanAirRadius));
        Check("Land und Regionen sind mitgezogen", n.Realm[Layer.Country] is { } b && b.Places[to].Own && b.Places[to].Size < Place.Full / 10 && n.Regions.Active == to && n.Regions.Idle is [{ Place: 0, Done: true, Built: 2, Cities: 2 }] && n.Realm.RegionDone);
        Check("Mühle und Kraftwerk 2 sind gleich frei", n.StateOf(EntityKind.Plant2) == BuildState.Free && n.StateOf(EntityKind.Mill) == BuildState.Free);
        bool stopped = false; try { w.Step(); } catch (InvalidOperationException) { stopped = true; }
        Check("Die alte Welt steht still", stopped);
        Check("Die Karten darüber bleiben die der Heimat", n.Regions.HomeSeed == 1 && n.Regions.HomeBiomeId == Biomes.Meadow.Id && n.Regions.HomeGoalMw == 60 && n.Realm.MapOf(Layer.Continent).Pack().SequenceEqual(Fresh().Realm.MapOf(Layer.Continent).Pack()));
        Go(n, 3_000);
        n.TryPlace(EntityKind.Pole, n.StartX, n.StartY, Dir.East);
        string there = Home(n);
        var back = Travel(n, 0);
        Check("Zu Hause ist alles, wie man es verlassen hat", Home(back) == before, Differ(before, Home(back)));
        Check("Die Zeit lief weiter", back.Tick == tick + 3_000 && back.Regions.Active == 0 && back.Regions.Idle is [{ Place: var p, Built: 0, Done: false }] && p == to);
        Go(back, 400);
        Check("Und die Fabrik läuft weiter", back.Cities.All(c => c.FullyLit) && back.ExportOfferKw > 14_000, $"{back.SuppliedKw} kW, {back.ExportOfferKw}");
        var again = Travel(back, to);
        Check("In der anderen Region auch", Home(again) == there && again.Poles.Count == 1, Differ(there, Home(again)));

        // Verbundene Orte gehören zur Landkarte
        w = Open(); var c = w.Realm[Layer.Country]!; w.Money = 1_000_000_000;
        var next = c.Places.Skip(1).OrderBy(p => c.Map.Distance(c.Places[0].Cell, p.Cell)).First();
        Check("Vorher könnte man dort selbst bauen", w.Regions.CanFound(next.Index));
        Road(w, c, c.Places[0].Cell, next.Cell); Go(w, 40);
        Check("Mit Leitung nicht mehr", next.Connected && !w.Regions.CanFound(next.Index) && w.Do(CommandType.Travel, next.Index) == 0);
        World Fresh() { var f = Mined(10); f.Do(CommandType.RealmOpen, 0); return f; }
    }

    /// <summary>Alles, was der Region gehört, ohne Uhrzeit.</summary>
    static string Home(World w)
    {
        var d = w.ToData(true);
        return JsonSerializer.Serialize(new { d.Width, d.Seed, d.Land, d.Belts, d.Miners, d.Plants, d.Mills, d.Cables, d.Poles, d.Orders, d.Cities, d.Parts!.Works, d.Parts.Turbines, d.Parts.Batteries, d.Research!.Labs, d.Player.X, d.Player.Y, d.Regions!.Export });
    }
    static string Firm(World w)
    {
        var d = w.ToData(true);
        return JsonSerializer.Serialize(new { d.Tick, d.Earned, d.Revenue, d.Levels, d.CoalMined, d.CoalBurned, d.CoalMilled, d.EnergySold, d.HelperLevel, d.Player.Pocket, d.Player.CoalByHand, d.Bar, d.Blueprints, d.BlueprintsFree, d.SecondStageSeen, d.Research!.Known, d.Research.Studied, d.Research.Spent, d.Research.Probes, d.Research.Free, d.Research.Mode, d.Parts!.Spare, d.Parts.Built, d.Parts.Made, d.LevelBonus, d.Fines, w.SpentOnBuildings, w.SpentOnUpgrades });
    }
    static int Proben(World w) => Enum.GetValues<Probe>().Sum(w.ProbesOf);
    static string Differ(string a, string b)
    {
        int i = 0; while (i < Math.Min(a.Length, b.Length) && a[i] == b[i]) i++;
        return a == b ? "" : $"bei {i}: {a[Math.Max(0, i - 60)..Math.Min(a.Length, i + 60)]} | {b[Math.Max(0, i - 20)..Math.Min(b.Length, i + 60)]}";
    }

    static void Quiet(Checker Check)
    {
        var w = Open();
        w.TryPlace(EntityKind.Lab, 60, 60, Dir.East);
        long start = w.Earned - w.LevelBonus; int t = 0;
        for (; t < World.DayTicks + 2_400; t++) { if (t == 2_400) start = w.Earned - w.LevelBonus; w.Step(); }
        long day = w.Earned - w.LevelBonus - start; int offer = w.ExportOfferKw / 1000;
        int to = FreePlace(w);
        var n = Travel(w, to); var idle = n.Regions.Idle[0];
        Check("Eine ruhende Region verdient so viel wie an ihrem letzten Tag", Math.Abs(idle.DayMoney - day) <= day / 50 && idle.IncomePerMinute == idle.DayMoney / 20, $"{idle.DayMoney} $ am Tag, vorher {day} $");
        long money = n.Money, earned = n.Earned, balance = n.Realm.Balance, built = n.SpentOnBuildings; Go(n, World.DayTicks);
        Check("Das Geld kommt wirklich an, jede Sekunde ein Teil", Math.Abs(n.Money - money - idle.DayMoney) <= 1 && n.Regions.Earned == n.Money - money && n.Earned == earned && n.Realm.Balance == balance, $"{n.Money - money} $");
        Check("Es zählt nicht als Ausgabe", n.SpentOnBuildings == built, $"{n.SpentOnBuildings} {built}");
        Check("Die Heimat gibt dem Land weiter ab, was sie konnte", Math.Abs(n.Realm.FactoryMw - offer) <= 1 && n.Realm[Layer.Country]!.Places[0].OfferMw == n.Realm.FactoryMw, $"{n.Realm.FactoryMw} MW, vorher {offer}");
        Check("Städte dort liefern weiter Proben", Proben(n) > Proben(w));
        // Kurz vorbeischauen verfälscht den Schnitt nicht
        var home = Travel(n, 0); Go(home, 600); n = Travel(home, to);
        Check("Ein kurzer Besuch ändert den Schnitt kaum", Math.Abs(n.Regions.Idle[0].DayMoney - idle.DayMoney) <= idle.DayMoney / 50, $"{n.Regions.Idle[0].DayMoney}");
        Check("Eine Region ohne Strom bringt nichts", Travel(Travel(n, 0), to) is var x && x.Regions.Idle.Count == 1 && Travel(x, 0).Regions.Idle[0].DayMoney == 0);
    }

    /// <summary>Jedes Feld im Spielstand muss bewusst der Region oder der Firma gehören. Kommt eins dazu, erinnert dieser Test daran.</summary>
    static void Fields(Checker Check)
    {
        string[] land = ["Version", "Width", "Height", "Seed", "Coal", "Belts", "Miners", "Plants", "Cables", "CitySteps", "CityGrowth", "Orders", "CityFloors", "CitySites", "Poles", "Mills", "Land", "Cities", "History", "Regions", "Energies"],
            firm = ["Tick", "Money", "Earned", "CoalMined", "CoalBurned", "EnergySold", "Levels", "HelperLevel", "SecondStageSeen", "CoalMilled", "Bar", "Revenue", "DustBurned", "ShortSeconds", "ContractRevenue", "ContractBonus", "Fines", "BlueprintsFree", "Blueprints", "SurplusRevenue", "LevelBonus"],
            both = ["Player", "Helpers", "Post", "Income", "Placed", "Research", "Parts", "Realm", "Rivals", "Freight"];
        var all = typeof(SaveGame.Data).GetProperties().Select(p => p.Name).ToArray();
        var open = all.Except(land).Except(firm).Except(both).ToArray();
        Check("Für jedes Feld im Spielstand steht fest, ob es mitreist", open.Length == 0, open.Length == 0 ? $"{all.Length} Felder" : $"fehlt in Regions.Merge und hier: {string.Join(", ", open)}");
        var a = Open().ToData(true); var b = Mined(4) is var m && m.TryBuy(Upgrade.PlantPower) ? m.ToData(true) : null!;
        var mix = Regions.Merge(a, b);
        bool Same(string name, SaveGame.Data d) { var p = typeof(SaveGame.Data).GetProperty(name)!; return JsonSerializer.Serialize(p.GetValue(mix)) == JsonSerializer.Serialize(p.GetValue(d)); }
        Check("Region bleibt, Firma reist", land.All(f => Same(f, a)) && firm.All(f => Same(f, b)), string.Join(" ", land.Where(f => !Same(f, a)).Concat(firm.Where(f => !Same(f, b)))));
    }

    static void Finish(Checker Check)
    {
        var w = Open(); int to = w.Realm[Layer.Country]!.Places.First(p => w.Regions.CanFound(p.Index) && p.Site.Climate != Climate.Meadow).Index; // Wiesen kennt man schon von zu Hause
        var climate = w.Realm[Layer.Country]!.Places[to].Site.Climate;
        var n = Travel(w, to); var place = n.Realm[Layer.Country]!.Places[to]; var b = n.Realm[Layer.Country]!;
        b.Learned.Remove(climate);
        foreach (var c in n.Cities) c.SetSteps(c.MaxSteps / 2);
        Go(n, 20);
        Check("Auf der Landkarte wächst sie mit ihren Städten", place.Size is > 450_000 and < 520_000 && place.DemandMw == 0, $"{place.Size}");
        foreach (var c in n.Cities) c.SetSteps(c.MaxSteps);
        Go(n, 40);
        Check("Ganz fertig ist sie erst mit ihrer eigenen Aufgabe", place.Size == Place.Full - 1 && !b.Learned.Contains(climate) && n.Finale == FinaleStage.Line && n.FinaleKw >= 400_000 && n.FinaleKw % 10_000 == 0, $"{n.FinaleKw / 1000} MW");
        n.FinaleDone = true; n.Regions.Finish(); Go(n, 40);
        Check("Danach gilt ihr Klima als gelernt", place.Built && b.Learned.Contains(climate) && b.Places.Where(p => !p.Own && p.Site.Climate == climate).All(b.CanCopy));
        var home = Travel(n, 0); Go(home, 40);
        Check("Auch von zu Hause aus bleibt das so", b.Places[to].Built && home.Regions.Idle[0].Done && !home.FinaleDone == false);
    }

    static void Replays(Checker Check)
    {
        World Start() { var w = Open(); w.Log = new(); return w; }
        var w = Start(); var log = w.Log!; var sums = new List<ulong>(); var r = new Random(5); int trips = 0;
        int[] goals = [FreePlace(w), 0];
        for (int t = 0; t < 6_000; t++)
        {
            if (t % 900 == 450) { w.Do(CommandType.Travel, w.Regions.Active == 0 ? goals[0] : 0); if (w.Successor != null) { w = w.Successor; trips++; } }
            if (r.Next(6) == 0) w.Do(CommandType.Walk, r.Next(-1, 2), r.Next(-1, 2));
            if (r.Next(9) == 0) w.Do(CommandType.Plan, (int)w.Player.X + r.Next(-6, 7), (int)w.Player.Y + r.Next(-6, 7), new[] { EntityKind.Belt, EntityKind.Pole, EntityKind.Plant2, EntityKind.Cable, EntityKind.Miner }[r.Next(5)], (Dir)r.Next(4));
            w.Step();
            if (t % 100 == 0) sums.Add(w.Checksum());
            if (t % 1_000 == 999)
            {   // Speichern und laden, auch unterwegs
                var l = SaveGame.Read(SaveGame.Write(w));
                (l.Player.MoveX, l.Player.MoveY, l.Player.MineTarget, l.Player.MineProgress) = (w.Player.MoveX, w.Player.MoveY, w.Player.MineTarget, w.Player.MineProgress);
                if (l.Checksum() != w.Checksum()) { Check("Geladen ist alles gleich", false, $"Tick {t}: {Differ(SaveGame.Write(w, false), SaveGame.Write(l, false))}"); return; }
                l.Log = log; w = l;
            }
        }
        var again = Start(); again.Log = null; int next = 0, apart = -1;
        for (int t = 0; t < 6_000 && apart < 0; t++)
        {
            while (next < log.Count && log[next].Tick == again.Tick) { again.Do(log[next++]); if (again.Successor != null) again = again.Successor; }
            again.Step();
            if (t % 100 == 0 && again.Checksum() != sums[t / 100]) apart = t;
        }
        Check("Dieselben Befehle samt Reisen ergeben dasselbe Spiel, auch nach dem Laden", apart < 0 && trips >= 6 && next == log.Count, $"{log.Count} Befehle, {trips} Reisen, auseinander ab {apart}");
        string json = SaveGame.Write(w);
        var clock = Stopwatch.StartNew(); SaveGame.Write(w); long write = clock.ElapsedMilliseconds; clock.Restart(); SaveGame.Read(json);
        Check("Der Spielstand bleibt handlich", json.Length < 3_000_000 && write < 500, $"{json.Length / 1000} kB, schreiben {write} ms, laden {clock.ElapsedMilliseconds} ms, ruhende Region {w.Regions.Idle[0].Packed.Length / 1000} kB");
        // Kaputtes darf höchstens die Reise verhindern
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!; node["Regions"]!["Idle"]![0]!["Packed"] = "H4sIAAAAAAAAA" + "kaputt";
        var broken = SaveGame.Read(node.ToJsonString()); int at = broken.Regions.Idle[0].Place;
        Check("Eine beschädigte Region stürzt nicht ab", broken.Do(CommandType.Travel, at) == 0 && broken.Successor == null && broken.Regions.IsIdle(at));
    }

    static void Curves(Checker Check)
    {
        var w = Open(); Go(w, 20 * 130);
        long made = w.History.TotalOf("geld.verdient"), seconds = w.History.Seconds; long[] stand = w.History.Read("geld.stand", 1);
        long[] city = w.History.Read("stadt2.bekommt", 0);
        var n = Travel(w, FreePlace(w));
        Check("Die Kurven der Firma gehen lückenlos weiter", n.History.Seconds == seconds && n.History.TotalOf("geld.verdient") == made && n.History.Read("geld.stand", 1).SequenceEqual(stand));
        Check("Die neuen Städte haben noch keine Vergangenheit", n.History.Read("stadt2.bekommt", 0).All(v => v == 0) && n.History.All.Any(s => s.Type.Id == $"stadt{n.Cities.Count}.bekommt"));
        Go(n, 20 * 70);
        var back = SaveGame.Read(SaveGame.Write(Travel(n, 0))); var curve = back.History.Read("stadt2.bekommt", 0);
        Check("Zu Hause sind die alten wieder da, dazwischen steht null", curve.Take(city.Length).SequenceEqual(city) && curve.Skip(city.Length).Count() == 70 && curve.Skip(city.Length).All(v => v == 0) && city[^1] > 0, $"{city.Length} und {curve.Length}");
        Check("Gebaut bleibt gebaut", back.History.Read("stadt1.gebaut", 0)[^1] == 1000);
        Check("Was andere Regionen brachten, hat eine eigene Kurve", back.History.Read("geld.regionen", 0).Sum() == back.Regions.Earned && back.Regions.Earned > 0);
        Go(back, 40);
        Check("Danach geht es ohne Sprung weiter", back.History.Read("geld.verdient", 0)[^2..].All(v => v is >= 0 and < 1_000), string.Join(" ", back.History.Read("geld.verdient", 0)[^3..]));
    }

    static void Old(Checker Check)
    {
        foreach (string v in new[] { "0.8", "0.9" })
        {
            var w = SaveGame.Read(OldSave(v)); Go(w, 200);
            w.FinaleDone = true; w.Realm.RegionDone = true; w.Money += 1_000_000; Go(w, 60);
            w.Do(CommandType.RealmOpen, 0); string before = Home(w); int cities = w.Cities.Count;
            var n = Travel(w, FreePlace(w)); Go(n, 200);
            var back = Travel(SaveGame.Read(SaveGame.Write(n)), 0);
            Check($"Mit einem Spielstand aus {v} kann man auch reisen", Home(back) == before && back.Cities.Count == cities, Differ(before, Home(back)));
        }
    }
}
