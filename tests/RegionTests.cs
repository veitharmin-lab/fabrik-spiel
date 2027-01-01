using System.Diagnostics;
using System.Text.Json;
using Fabrik.Sim;
using static ExportTests;

/// <summary>Teil "regionen": in eine andere Region ziehen und zurück, was mitreist, was dort bleibt und was ruhende Regionen weiter bringen.</summary>
static partial class RegionTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Plans, Surveys, Trip, Quiet, Fields, Finish, Replays, Curves, Old, Visit, Left, Trips, Days, Windy, Stay, Rivals, Parts, Mines, Pumps, Evening, Line, Country, Given, Exams, Rubbish, Towers, Nets, Cut, Drawn, Reload, Oil, Mixes);

    /// <summary>Fertige Heimat mit laufender Fabrik, das Land ist offen.</summary>
    internal static World Open()
    {
        var w = Mined(10);
        w.Money = 50_000_000;
        w.HireForTest(3);
        w.BlueprintsFree = true;
        w.LabsFree = true; w.Learn(Tech.SmokeFilters); w.Learn(Tech.Blasting);
        w.Do(CommandType.SaveBlueprint, 30 * w.Width + 9, 40 * w.Width + 13);
        JunctionTests.Knot(w);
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
        Check("Land und Regionen sind mitgezogen", n.Realm[Layer.Country] is { } b && n.Regions.Active == to && n.Regions.Idle is [{ Place: 0, Done: true, Built: 2, Cities: 2 }] && n.Realm.RegionDone);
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
        d = Regions.Later(d, -d.Tick); // Messwerte zählen von jetzt an rückwärts
        return JsonSerializer.Serialize(new { d.Width, d.Seed, d.Land, d.Belts, d.Junctions, d.Miners, d.Plants, d.Mills, d.Cables, d.Poles, d.Orders, d.Cities, d.Parts!.Works, d.Parts.Turbines, d.Parts.Batteries, d.Research!.Labs, d.Player.X, d.Player.Y, d.Regions!.Export });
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
        var n = Travel(w, to); var idle = n.Regions.Idle[0]; n.TryPlace(EntityKind.Pole, n.StartX, n.StartY, Dir.East);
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
        string[] land = ["Version", "Width", "Height", "Seed", "Coal", "Belts", "Miners", "Plants", "Cables", "CitySteps", "CityGrowth", "Orders", "CityFloors", "CitySites", "Poles", "Mills", "Land", "Cities", "History", "Regions", "Energies", "Wet", "Junctions"],
            firm = ["Tick", "Money", "Earned", "CoalMined", "CoalBurned", "EnergySold", "Levels", "HelperLevel", "SecondStageSeen", "CoalMilled", "Bar", "Revenue", "DustBurned", "ShortSeconds", "ContractRevenue", "ContractBonus", "Fines", "BlueprintsFree", "Blueprints", "SurplusRevenue", "LevelBonus"],
            both = ["Player", "Helpers", "Post", "Income", "Placed", "Research", "Parts", "Realm", "Rivals", "Freight", "Sight"];
        var all = typeof(SaveGame.Data).GetProperties().Select(p => p.Name).ToArray();
        var open = all.Except(land).Except(firm).Except(both).ToArray();
        Check("Für jedes Feld im Spielstand steht fest, ob es mitreist", open.Length == 0, open.Length == 0 ? $"{all.Length} Felder" : $"fehlt in Regions.Merge und hier: {string.Join(", ", open)}");
        var a = Open().ToData(true); var b = Mined(4) is var m && m.TryBuy(Upgrade.Plant1) ? m.ToData(true) : null!;
        var mix = Regions.Merge(a, b); a = Regions.Later(a, b.Tick - a.Tick);
        bool Same(string name, SaveGame.Data d) { var p = typeof(SaveGame.Data).GetProperty(name)!; return JsonSerializer.Serialize(p.GetValue(mix)) == JsonSerializer.Serialize(p.GetValue(d)); }
        Check("Region bleibt, Firma reist", land.All(f => Same(f, a)) && firm.All(f => Same(f, b)), string.Join(" ", land.Where(f => !Same(f, a)).Concat(firm.Where(f => !Same(f, b)))));
    }

    static void Finish(Checker Check)
    {
        var w = Open(); int to = w.Realm[Layer.Country]!.Places.First(p => w.Regions.CanFound(p.Index) && p.Site.Climate != Climate.Meadow).Index; // Wiesen kennt man schon von zu Hause
        var climate = w.Realm[Layer.Country]!.Places[to].Site.Climate;
        var n = Travel(w, to); var place = n.Realm[Layer.Country]!.Places[to]; var b = n.Realm[Layer.Country]!;
        b.Learned.Remove(climate);
        n.TryPlace(EntityKind.Pole, n.StartX, n.StartY, Dir.East);
        foreach (var c in n.Cities) c.SetSteps(c.MaxSteps / 2);
        Go(n, 20);
        Check("Städte, die noch nie Strom hatten, zählen nicht", place.Size == 0);
        foreach (var c in n.Cities) c.Revenue = 1;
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
            if (r.Next(9) == 0) w.Do(CommandType.Plan, (int)w.Player.X + r.Next(-6, 7), (int)w.Player.Y + r.Next(-6, 7), new[] { EntityKind.Belt, EntityKind.Pole, EntityKind.Plant2, EntityKind.Cable, EntityKind.Miner, EntityKind.Splitter, EntityKind.Crossing }[r.Next(7)], (Dir)r.Next(4));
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

    /// <summary>Umsehen kostet nichts und ändert nichts.</summary>
    static void Visit(Checker Check)
    {
        var w = Open(); Go(w, 1_200); var b = w.Realm[Layer.Country]!; int to = FreePlace(w);
        // Alle Orte einmal ansehen. Daneben läuft dasselbe Spiel, in dem niemand reist
        var stay = SaveGame.Read(SaveGame.Write(w)); int trips = 0;
        foreach (var p in b.Places.Skip(1).Where(p => w.Regions.CanFound(p.Index)).ToList()) { w = Travel(w, p.Index); Go(w, 40); trips++; if (p.Own || w.Regions.IsIdle(p.Index)) Check("Ein Besuch nimmt nichts in Besitz", false, p.Name); }
        w = Travel(w, 0); Go(w, 40); Go(stay, 40 * (trips + 1));
        int Mine(World x) { var c = x.Realm[Layer.Country]!; return c.Places.Count(p => p.Own); }
        string Shares(World x) => string.Join(" ", x.Realm.Rivals.All.Select(r => r.Shares[0] is { } s ? s.Sum() / 1000 : 0));
        Check("Alle Orte ansehen ändert nichts", Mine(w) == 1 && w.Regions.Idle.Count == 0 && Shares(w) == Shares(stay) && b.MarketReady == stay.Realm[Layer.Country]!.MarketReady, $"{trips} Orte, Anteile {Shares(w)}, ohne Reisen {Shares(stay)}");
        // Mit dem ersten Mast gehört sie dir, ohne ihn wieder nicht
        w = Travel(w, to); var here = b.Places[to];
        w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); Go(w, 20);
        Check("Mit dem ersten Mast versorgst du sie selbst", here.Own && here.Size < Place.Full / 10);
        w.Remove(w.StartX, w.StartY);
        w = Travel(w, 0);
        Check("Alles wieder abgerissen: Der Ort ist frei wie vorher", !here.Own && w.Regions.Idle.Count == 0 && w.Regions.CanFound(to), $"{here.Own} {w.Regions.Idle.Count} {here.Connected} {here.Copy}");
        w = Travel(w, to); w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East);
        w = Travel(w, 0);
        Check("Auch wer gleich nach dem Bauen geht, behält sie", here.Own && w.Regions.IsIdle(to) && w.Realm[Layer.Country]!.Places[to].Own);
        w = Travel(w, to); w.Remove(w.StartX, w.StartY); (w.Player.X, w.Player.Y) = (w.StartX + 40, w.StartY + 20); // zu weit weg, das bleibt ein Auftrag
        int planned = 0;
        for (int d = 3; d < 60 && w.Orders.Count == 0; d++) if (w.TryPlan(EntityKind.Pole, w.StartX + d, w.StartY, Dir.East)) planned++;
        Check("Geplantes zählt wie Gebautes", w.Orders.Count > 0 && Travel(w, 0).Regions.IsIdle(to), $"{planned}");
        w = Open(); w = Travel(w, to); w.Money = 1_000_000_000;
        Check("Wo du gerade bist, legt die Landkarte keinen Bauplan an", w.Do(CommandType.BoardCopy, to, 0, 0) == 0);
    }

    /// <summary>Eine verlassene Region bringt nur, was dort wirklich noch läuft.</summary>
    static void Left(Checker Check)
    {
        var full = Open(); Go(full, World.DayTicks + 1_200); int to = FreePlace(full); string save = SaveGame.Write(full);
        World Again() => SaveGame.Read(save);
        var (day, offer) = (Travel(Again(), to).Regions.Idle[0].DayMoney, 0);
        var w = Again(); foreach (var e in w.Plants.Concat<Entity>(w.Miners).Concat(w.Belts).ToList()) w.Remove(e.X, e.Y);
        long left = w.Regions.IncomeIfLeft; w = Travel(w, to); offer = w.Realm.FactoryMw;
        Check("Abgerissen und gleich weg: Es kommt nichts mehr", day > 1_000 && w.Regions.Idle[0].DayMoney == 0 && w.Regions.Idle[0].DayStudy == 0 && offer == 0, $"{w.Regions.Idle[0].DayMoney} $ am Tag, vorher {day}, Angebot {offer} MW");
        w = Again(); foreach (var e in w.Miners.ToList()) w.Remove(e.X, e.Y); w = Travel(w, to);
        Check("Ohne Minen zählt der volle Bunker nicht", w.Regions.Idle[0].DayMoney == 0 && w.Realm.FactoryMw == 0, $"{w.Regions.Idle[0].DayMoney} $, {w.Realm.FactoryMw} MW");
        w = Again(); w.Remove(w.Plants[2].X, w.Plants[2].Y); w.Remove(w.Plants[1].X, w.Plants[1].Y); w = Travel(w, to);
        Check("Ein Kraftwerk von dreien reicht nur für einen Teil", w.Regions.Idle[0].DayMoney > day / 4 && w.Regions.Idle[0].DayMoney < day * 2 / 3, $"{w.Regions.Idle[0].DayMoney} $ statt {day}");
        w = Again(); for (int x = 12; x < 36; x++) { w.Remove(x, 25); } for (int x = 37; x < 86; x++) w.Remove(x, 25); w = Travel(w, to);
        Check("Ohne Kabel auch nichts", w.Regions.Idle[0].DayMoney == 0, $"{w.Regions.Idle[0].DayMoney} $");
        w = Again(); w = Travel(w, to); Go(w, 400); var home = Travel(w, 0); Go(home, 200);
        Check("Steht noch alles, bleibt der Schnitt", Math.Abs(Travel(home, to).Regions.Idle[0].DayMoney - day) <= day / 50, $"{day}");
        w = Again(); w.Do(CommandType.Travel, to); var late = Again(); Go(late, 1); var ran = SaveGame.Read(SaveGame.Write(late)); late = Travel(late, to); ran = Travel(ran, to);
        Check("Laden und gleich gehen ergibt dasselbe", late.Checksum() == ran.Checksum() && w.Successor!.Regions.Idle[0].DayMoney == day, $"{late.Regions.Idle[0].DayMoney} und {ran.Regions.Idle[0].DayMoney}");
        // Zu jeder Tageszeit gehen ergibt fast dasselbe
        var at = new List<long>(); w = Again();
        for (int i = 0; i < 12; i++) { Go(w, World.DayTicks / 12); at.Add(w.Regions.IncomeIfLeft); }
        Check("Wann man geht, ist fast egal", at.Min() * 100 >= at.Max() * 95, string.Join(" ", at));
    }

    /// <summary>Nichts wird mit jeder Reise mehr.</summary>
    static void Trips(Checker Check)
    {
        var w = Open(); Put<Lab>(w, EntityKind.Lab, 68, 30); Put<Pole>(w, EntityKind.Pole, 69, 26);
        foreach (var c in w.Cities) for (int i = 0; i < 5_000; i++) c.TryInsert(w, ItemType.Coal, Dir.North, 0, 0);
        Go(w, World.DayTicks + 1_200); int to = FreePlace(w); long coal = w.CoalToCities, curve = w.History.TotalOf("kohle.staedte");
        w = Travel(w, to); w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East);
        long study = w.Regions.Idle[0].DayStudy, money = w.Regions.Idle[0].DayMoney; var all = new List<string>(); bool same = true;
        var n = SaveGame.Read(SaveGame.Write(w)); n.Points = 0; double pace = n.StudyPerMinute; Go(n, 20 * 60 * 4);
        Check("Die Wartezeit im Forschungsfenster rechnet mit den Laboren dort", n.Labs.Count == 0 && n.PointsPerMinute == 0 && pace > 1 && Math.Abs(n.Points / 4.0 / pace - 1) < 0.05 && !double.IsInfinity(w.MinutesUntil(Tech.Cameras)), $"{pace:F1} Punkte pro Minute gerechnet, {n.Points / 4.0:F1} gekommen");
        for (int i = 0; i < 6; i++)
        {
            Go(w, 3_000); w = Travel(w, w.Regions.Active == 0 ? to : 0);
            foreach (var r in w.Regions.Idle) { all.Add($"{r.Place}: {r.DayStudy / 1200}"); same &= r.Place == 0 ? Math.Abs(r.DayStudy - study) <= study / 20 : r.DayStudy == 0; }
        }
        Check("Forschung ruhender Regionen zählt nicht noch einmal", same && study > 0, string.Join(", ", all));
        Check("Auch das Geld bleibt gleich", Math.Abs((w.Regions.Active == 0 ? w.Regions.IncomeIfLeft * 20 : w.Regions.Idle[0].DayMoney) - money) <= money / 20, $"{money}");
        Go(w, 40); if (w.Regions.Active != 0) { w = Travel(w, 0); Go(w, 40); }
        var points = w.History.Read("kohle.staedte", 1);
        Check("Kohle an Städte springt nicht", w.CoalToCities == coal && w.History.TotalOf("kohle.staedte") == curve && points.All(v => v >= 0), $"{coal}, Kurve {points.Min()} bis {points.Max()}");
        int busy = Enumerable.Range(0, w.Miners.Count).MaxBy(i => w.RateOf(w.Miners[i])); double rate = w.RateOf(w.Miners[busy]); w = Travel(w, to); Go(w, 6_000); w = Travel(w, 0);
        Check("Die Mine zeigt nach der Rückkehr gleich wieder ihr Tempo", rate > 0.1 && Math.Abs(w.RateOf(w.Miners[busy]) - rate) < 0.02, $"{w.RateOf(w.Miners[busy]):0.00} statt {rate:0.00} je Sekunde");
        // Die Aufgabe beginnt nach einer Reise von vorn
        w = Open(); w.FinaleDone = false; Go(w, 8_000); long clean = w.FinaleClean;
        w = Travel(Travel(w, to), 0); Go(w, 200);
        Check("Ein Tag ohne Ausfall gilt nur am Stück", clean > 5_000 && w.FinaleClean <= 200 && w.Finale == FinaleStage.Running, $"{clean}, dann {w.FinaleClean} {w.Finale}");
    }

    /// <summary>Der Schnitt gilt für den ganzen Tag, und übriger Strom wird nur einmal bezahlt.</summary>
    static void Days(Checker Check)
    {
        var w = SaveGame.Read(SaveGame.Write(Open())); Go(w, World.DayTicks + 1_200); int to = FreePlace(w); long day = w.Regions.IncomeIfLeft; // die Städte aus dem Test haben eigene Abende, geladen gelten die normalen
        for (int i = 0; i < 4; i++)
        {
            while (w.DayTick * 1000L / World.DayTicks is < 700 or > 780) w.Step(); // nur den Abend
            Go(w, 3_600); w = Travel(w, to); w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); w = Travel(w, 0);
        }
        Check("Wer nur abends da ist, macht den Tag nicht länger", Math.Abs(w.Regions.IncomeIfLeft - day) <= day / 50, $"{w.Regions.IncomeIfLeft} statt {day} $ pro Minute");
        // Das Land kauft den übrigen Strom, dann geht er nicht auch noch ans große Netz
        w.Money = 100_000_000; var b = w.Realm[Layer.Country]!; w.Do(CommandType.Trade, 0);
        w = Travel(w, to); var idle = w.Regions.Idle[0]; Go(w, 40); long before = idle.DayMoney;
        foreach (var p in b.Places.Skip(1).Where(p => p.Index != to).OrderBy(p => b.Map.Distance(b.Places[0].Cell, p.Cell))) if (Road(w, b, b.Places[0].Cell, p.Cell)) break;
        Go(w, 200);
        Check("Übriger Strom wird nicht doppelt bezahlt", b.Places[0].TakenMw > 0 && idle.DayMoney < before && idle.DayMoney > before * 8 / 10, $"{before} dann {idle.DayMoney} $ am Tag, ins Land {b.Places[0].TakenMw} von {b.Places[0].OfferMw} MW");
    }

    /// <summary>Das Land zahlt nur für Wind, der auch weht.</summary>
    static void Windy(Checker Check)
    {
        var w = Ready(plants: 0); w.FinaleDone = true; w.Realm.RegionDone = true; w.Money = 100_000_000; w.Learn(Tech.SmokeFilters); w.Learn(Tech.Wind); for (int i = 0; i < 12; i++) w.CountBuilt(EntityKind.Turbine);
        foreach (var c in w.Cities) c.SetSteps(3);
        for (int i = 0; i < 6; i++) { w.GivePieces(EntityKind.Turbine2, 1); Put<Turbine>(w, EntityKind.Turbine2, 8 + 12 * i, 26); }
        Go(w, 40); w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
        var b = w.Realm[Layer.Country]!; var home = b.Places[0];
        foreach (var p in b.Places.Skip(1).OrderBy(p => b.Map.Distance(home.Cell, p.Cell))) if (Road(w, b, home.Cell, p.Cell)) break;
        long paid = 0, gone = 0; int calm = 0, n = 0;
        for (int i = 0; i < World.DayTicks; i++) { w.Step(); if (i < 1_200) continue; n++; paid += home.TakenMw * 1000L; gone += w.ExportKw; if (home.TakenMw * 1000 > w.ExportKw + 2_000) calm++; }
        Check("Bezahlt wird nur Strom, der hinausgeht", gone > 0 && paid <= gone * 105 / 100 + n * 100L && calm < n / 20, $"bezahlt {paid / n} kW, hinaus {gone / n} kW, {calm / 20} s mit deutlich mehr");
    }

    /// <summary>Gehen oder bleiben bringt fast dasselbe, wie auch immer die Fabrik läuft: satt, knapp, mit Staub, mit Wind oder in zwei Netzen.</summary>
    static void Stay(Checker Check)
    {
        World Coal(int mines, bool poles = false)
        {
            var w = Mined(mines); w.Money = 100_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
            if (poles) { foreach (var m in w.Miners) m.OwnPower = false; for (int i = 0; i < 3; i++) for (int y = 35; y < 37 + mines / 2 * 3; y += 6) Put<Pole>(w, EntityKind.Pole, 14 + 25 * i, y); }
            return w;
        }
        World Dust(int mines)
        {
            var w = Coal(mines);
            for (int i = 0; i < 3; i++)
            {
                int x = 11 + 25 * i; w.Remove(x, 34); w.Remove(x, 35);
                Put<Mill>(w, EntityKind.Mill, x, 34, Dir.North); Put<Pole>(w, EntityKind.Pole, x - 1, 35);
            }
            return w;
        }
        World Split(int mines) { var w = Coal(mines); for (int x = 38; x < 60; x++) if (x != 61) w.Remove(x, 25); return w; }
        World Deal(int mines)
        {
            var w = Coal(mines);
            for (int i = 0; i < World.DayTicks && w.Cities.All(c => c.Contract == null); i++) { w.Step(); if (i % 40 == 0) for (int c = 0; c < 2; c++) w.Do(CommandType.SignContract, c); }
            return w.Cities.Any(c => c.Contract != null) ? w : throw new Exception("kein Vertrag");
        }
        World Wind(int turbines, int batteries)
        {
            var w = Ready(plants: 0); w.FinaleDone = true; w.Realm.RegionDone = true; w.Money = 100_000_000; w.Learn(Tech.SmokeFilters); w.Learn(Tech.Wind); for (int i = 0; i < 12; i++) w.CountBuilt(EntityKind.Turbine);
            foreach (var c in w.Cities) c.SetSteps(4);
            for (int i = 0; i < turbines; i++) { w.GivePieces(EntityKind.Turbine2, 1); Put<Turbine>(w, EntityKind.Turbine2, 8 + 12 * i, 26); }
            for (int i = 0; i < batteries; i++) { w.GivePieces(EntityKind.Battery, 1); w.TryPlace(EntityKind.Battery, 14 + 12 * i, 26, Dir.North); }
            Go(w, 40); w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
            return w;
        }
        World Sun(World w)
        {
            w.FinaleDone = true; w.Realm.RegionDone = true; Go(w, 40); w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0);
            return w;
        }
        World Tower()
        {
            var w = SunTests.TowerWorld(out _, 6, 60_000); w.GivePieces(EntityKind.Mirror, 400);
            foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, 28, 24, 78, 48).Take(80)) w.TryPlace(EntityKind.Mirror, x, y, Dir.East);
            w.City.SetSteps(3); return Sun(w);
        }
        var ways = new (string name, Func<World> make, int near)[]
        {
            ("zwei Minen je Kraftwerk", () => Coal(2), 10), ("vier Minen", () => Coal(4), 6), ("fünf Minen", () => Coal(5), 6), ("zehn Minen", () => Coal(10), 4),
            ("vier Minen am Mast", () => Coal(4, true), 10), ("Staub, vier Minen", () => Dust(4), 8), ("Staub, acht Minen", () => Dust(8), 5),
            ("zwei Netze, sechs Minen", () => Split(6), 6), ("Vertrag, zehn Minen", () => Deal(10), 6), ("Vertrag, fünf Minen", () => Deal(5), 10),
            ("Wind", () => Wind(6, 0), 15), ("Wind mit Batterien", () => Wind(5, 4), 15),
            ("Solar ohne Speicher", () => Sun(SunTests.Park(5, 0, 60_000, start: 4)), 10), ("Solar mit Sandspeichern", () => Sun(SunTests.Park(10, 8, 60_000, start: 6)), 10),
            ("Solar mit zu wenig Speicher", () => Sun(SunTests.Park(8, 1, 60_000, start: 20)), 10), ("Sonnenturm", Tower, 10),
            ("fünf Minen, acht volle Öfen", () => Furnaces(Coal(5)), 6), ("Solar mit Kohle in Reserve, zweites Netz mit Kohle", () => Sun(TwoNets()), 10),
            ("Turm für zwei Netze", () => { var w = Sun(TowerFor(2, pole: true)); Go(w, 6 * World.DayTicks); return w; }, 10), ("Turm ohne Mast", () => Sun(TowerFor(1, pole: false)), 10),
            ("Öl, vier Pumpen", () => Sun(OilTests.Stage1(4, 2, 2, 25_000)), 6), ("Öl reicht nicht", () => Sun(OilTests.Stage1(3, 3, 1, 90_000)), 10), ("Öl, am Abend mehr Bedarf", () => Sun(OilTests.Stage1(4, 2, 6, 50_000, steady: false)), 10),
            ("Öl, eine Leitung für zwei Netze", () => Sun(OilNets()), 10), ("Raffinerie mit Koker und Sonde", () => Sun(OilTests.Works(true, true)), 10),
        };
        TestParts.Run((name, ok, info) => Check(name, ok, info), ways.Where(way => Environment.GetEnvironmentVariable("WEG") is not { } only || way.name.Contains(only)).Select(way => (Action<Checker>)(check => One(check, way.name, way.make, way.near))).ToArray());

        static void One(Checker Check, string name, Func<World> make, int near)
        {
            var w = make(); w = SaveGame.Read(SaveGame.Write(w)); Go(w, 2 * World.DayTicks + 777);
            long Money() => w.Earned - w.LevelBonus - w.Fines - w.Regions.Earned;
            long start = Money(); var left = new List<long>(); int to = FreePlace(w); bool same = true;
            for (int i = 0; i < 9; i++)
            {
                var gone = SaveGame.Read(SaveGame.Write(w)); long said = w.Regions.IncomeIfLeft;
                gone = Travel(gone, to); left.Add(gone.Regions.Idle[0].DayMoney); same &= Math.Abs(gone.Regions.Idle[0].DayMoney / 20 - said) <= 1 + said / 100;
                Go(w, World.DayTicks / 9 + i % 3 * 7);
            }
            long stay = Money() - start, least = left.Min(), most = left.Max();
            Check($"Gehen bringt so viel wie Bleiben: {name}", stay > 0 && least * 100 >= stay * (100 - near) && most * 100 <= stay * (100 + near), $"geblieben {stay} $ am Tag, gegangen {least} bis {most}");
            Check($"und die Anzeige sagt es vorher: {name}", same);
        }
    }

    /// <summary>Wo du selbst baust, verlieren die anderen nur die Kunden, die du wirklich versorgst.</summary>
    static void Rivals(Checker Check)
    {
        var w = Open(); var b = w.Realm[Layer.Country]!; int l = (int)Layer.Country; Go(w, 400);
        var firm = w.Realm.Rivals.All.First(r => r.IsOn(Layer.Country)); int to = FreePlace(w); var p = b.Places[to];
        foreach (var r in w.Realm.Rivals.All) if (r.Shares[l] is { } s) s[to] = 0;
        firm.Shares[l]![to] = RivalRules.All; p.Size = 500_000; Go(w, 20); int percent = w.Realm.Rivals.YourPercent(b), theirs = w.Realm.Rivals.PercentOf(firm, b);
        w = Travel(w, to); w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); Go(w, 1_200);
        Check("Ein Mast nimmt niemandem Kunden weg", p.Own && firm.Shares[l]![to] == RivalRules.All && w.Realm.Rivals.YourPercent(b) == percent && w.Realm.Rivals.PercentOf(firm, b) >= theirs - 1 && w.Realm.Rivals.YourShareAt(b, p) == 0, $"{firm.Shares[l]![to]}, du {percent} dann {w.Realm.Rivals.YourPercent(b)} %");
        var twin = SaveGame.Read(SaveGame.Write(w)); Go(w, 200); Go(twin, 200);
        Check("Laden ändert daran nichts", w.Checksum() == twin.Checksum() && twin.Realm.Rivals.YourPercent(twin.Realm[Layer.Country]!) == w.Realm.Rivals.YourPercent(b));
        // Städte wachsen und zahlen
        foreach (var c in w.Cities) { c.SetSteps(c.MaxSteps / 4); c.Revenue = 1; }
        Go(w, 400); int quarter = firm.Shares[l]![to];
        Check("Mit den ersten Städten gehen die ersten Kunden", quarter is > RivalRules.All * 4 / 10 and < RivalRules.All * 6 / 10 && Math.Abs(w.Realm.Rivals.YourShareAt(b, p) + quarter / 1000 - 1000) <= 1, $"{quarter / 10_000} %, du {w.Realm.Rivals.YourShareAt(b, p) / 10} %");
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps * 3 / 4);
        Go(w, 400);
        Check("Ist sie größer als der Ort vorher, gehört er fast ganz dir", firm.Shares[l]![to] <= RivalRules.All / 10 && w.Realm.Rivals.YourShareAt(b, p) >= 900 && p.Size > 500_000, $"{firm.Shares[l]![to] / 10_000} %, {p.Size / 10_000} % groß");
        // Nur zu Besuch: Danach ist der Ort wieder wie vorher
        w = Open(); b = w.Realm[Layer.Country]!; Go(w, 400); to = FreePlace(w); p = b.Places[to]; p.Size = 400_000; Go(w, 20);
        w = Travel(w, to); w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); Go(w, 400); w.Remove(w.StartX, w.StartY); w = Travel(w, 0);
        Check("Alles abgerissen: Der Ort ist so groß wie vorher", !p.Own && p.Size >= 400_000, $"{p.Size}");
        // Solange man sich dort umsieht, endet dort keine Leitung
        w = Travel(w, to); w.Money = 100_000_000;
        bool Joined() => b.Lines.Any(x => x.A == p.Cell || x.B == p.Cell);
        int spot = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(StationKind.Hub, c) == BuildLimit.None).OrderBy(c => b.Map.Distance(c, p.Cell)).First();
        Check("Umspannwerk der Landkarte hängt sich nicht an den Ort, in dem du dich umsiehst", w.Do(CommandType.BoardBuild, spot, (int)StationKind.Hub) == 1 && !Joined() && b.IsVisited(p), $"{b.Map.Distance(spot, p.Cell)}");
        Check("und von Hand geht es auch nicht", w.Do(CommandType.BoardJoin, spot, p.Cell) == 0 && !Joined());
        w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); Go(w, 20);
        Check("Steht dort deine Fabrik, geht es", w.Do(CommandType.BoardJoin, spot, p.Cell) == 1 && Joined() && !b.IsVisited(p));
        w = Open(); b = w.Realm[Layer.Country]!; to = FreePlace(w); w = Travel(w, to); w = Travel(w, 0);
        Check("Wer wieder weg ist, hält nichts mehr auf", !b.IsVisited(b.Places[to]) && w.Regions.CanFound(to));
        // Kohle von Hand in eine Stadt zählt als Spur
        City? eats = null;
        foreach (var q in w.Realm[Layer.Country]!.Places.Skip(1).Where(q => w.Regions.CanFound(q.Index)).ToList()) { w = Travel(w, q.Index); if ((eats = w.Cities.FirstOrDefault(c => c.WantsCoal)) != null) break; }
        eats!.TryInsert(w, ItemType.Coal, Dir.North, 0, 0);
        long coal = w.CoalToCities; w = Travel(w, 0);
        Check("Kohle an Städte geht beim Weggehen nicht verloren", coal > 0 && w.CoalToCities == coal, $"{coal} und {w.CoalToCities}");
    }

    /// <summary>Ruhende Regionen liefern nur Teile, die ihre Fabrik noch machen kann.</summary>
    static void Parts(Checker Check)
    {
        var w = Open(); int to = FreePlace(w); w.Money = 1_000_000_000; w.Learn(Tech.Wind);
        // Zwei Öfen mit Erz und Kohle, der Rest kommt für den Test von Hand
        int x = 95, y = 30;
        for (int i = 0; i < 2; i++) { Put<Works>(w, EntityKind.Furnace, x, y + 8 * i); Put<Pole>(w, EntityKind.Pole, x + 1, y + 8 * i - 1); }
        var yard = Put<FreightYard>(w, EntityKind.Freight, x + 8, y); Put<Pole>(w, EntityKind.Pole, x + 7, y + 3); Put<Plant>(w, EntityKind.Plant, x + 8, y + 10); Put<Pole>(w, EntityKind.Pole, x + 7, y + 8);
        for (int i = 0; i < 6; i++) { w.PutOre(ItemType.IronOre, x - 12 + 3 * i, 50, 2); Put<Miner>(w, EntityKind.Miner, x - 12 + 3 * i, 50).OwnPower = true; }
        foreach (var p in w.Plants) p.Coal = 20;
        Go(w, 20); var makes = w.MakesPerMinute();
        Check("Was die Fabrik höchstens macht, folgt aus Minen und Öfen", makes[(int)ItemType.Steel] is > 5 and <= 121 && makes[(int)ItemType.Blade] == 0 && makes[(int)ItemType.IronOre] > 0, $"{makes[(int)ItemType.Steel]:0.0} Stahl, {makes[(int)ItemType.IronOre]:0.0} Erz je Minute");
        int perMinute = (int)makes[(int)ItemType.Steel];
        for (int m = 0; m < 20; m++) for (int s = 0; s < 1200; s++)
        {
            foreach (var p in w.Plants) p.Coal = Math.Max(p.Coal, 20);
            if (s % (1200 / perMinute + 1) == 0) { yard.TryInsert(w, ItemType.Steel, yard.Dir.Opposite(), 0, 0); w.Made[(int)ItemType.Steel]++; }
            if (s % 400 == 0 && yard.TryInsert(w, ItemType.Blade, yard.Dir.Opposite(), 0, 0)) w.Made[(int)ItemType.Blade]++;
            w.Step();
        }
        double Steel(World q) => q.Realm.Depot.PerMinute(0, ItemType.Steel);
        double now = Steel(w); string save = SaveGame.Write(w); World Again() => SaveGame.Read(save);
        var a = Travel(Again(), to);
        Check("Läuft alles noch, liefert sie weiter wie bisher", now > 1 && Math.Abs(Steel(a) - now) < 0.1, $"{Steel(a):0.0} von {now:0.0} je Minute");
        Check("Rotorblätter, die hier keiner baut, kommen nicht mehr", w.Realm.Depot.PerMinute(0, ItemType.Blade) > 0 && a.Realm.Depot.PerMinute(0, ItemType.Blade) == 0);
        a = Again(); foreach (var m in a.Factories.ToList()) a.Remove(m.X, m.Y); a = Travel(a, to);
        int had = a.Realm.Depot.CountOf(ItemType.Steel); Go(a, 4_000);
        Check("Alle Öfen abgerissen, nur der Bahnhof steht: Es kommt nichts", Steel(a) == 0 && a.Realm.Depot.CountOf(ItemType.Steel) == had, $"{Steel(a):0.0} je Minute");
        a = Again(); foreach (var p in a.Plants.ToList()) a.Remove(p.X, p.Y); a = Travel(a, to); had = a.Realm.Depot.CountOf(ItemType.Steel); Go(a, 4_000);
        Check("Alle Kraftwerke abgerissen: Ohne Strom kommt auch nichts", Steel(a) == 0 && a.Realm.Depot.CountOf(ItemType.Steel) == had, $"{Steel(a):0.0} je Minute");
        a = Again(); foreach (var m in a.Miners.Where(m => m.Ore == ItemType.IronOre).Skip(1).ToList()) a.Remove(m.X, m.Y); Go(a, 1); double one = a.MakesPerMinute()[(int)ItemType.Steel]; a = Travel(a, to);
        Check("Mit einer Erzmine noch so viel, wie sie hergibt", Steel(a) <= one + 0.1 && Steel(a) > Math.Min(one, now) * 0.9, $"{Steel(a):0.0}, möglich {one:0.0}, vorher {now:0.0}");
    }
}
