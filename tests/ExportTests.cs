using Fabrik.Sim;

/// <summary>Teil "abschluss": Umspannwerk, Fernmasten, Abschlussaufgabe und was danach ins Land geht.</summary>
static class ExportTests
{
    internal static void Go(World w, int ticks, Action? each = null) { for (int i = 0; i < ticks; i++) { each?.Invoke(); w.Step(); } }
    internal static void Fuel(World w) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } }
    internal static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity
    {
        if (!w.TryPlace(k, x, y, d)) throw new Exception($"{k} passt nicht auf {x},{y}");
        return (T)w.At(x, y)!;
    }
    internal static void Wire(World w, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x != x1; x += Math.Sign(x1 - x0)) w.TryPlace(EntityKind.Cable, x, y0, Dir.East);
        for (int y = y0; y != y1; y += Math.Sign(y1 - y0)) w.TryPlace(EntityKind.Cable, x1, y, Dir.East);
        w.TryPlace(EntityKind.Cable, x1, y1, Dir.East);
    }

    /// <summary>
    /// Zwei fertige Städte mit einem Kraftwerk 2 für jede, dazu eins für das Umspannwerk, alles an einer Leitung. Es geht 10 MW mehr hinaus, als die Städte am Tag brauchen.
    /// Zusammen 90 MW, Bedarf am Tag 60 MW, am Abend 72 MW, nachts 36 MW.
    /// </summary>
    internal static World Ready(bool station = true, bool line = true, int width = 120, int plants = 3, int evening = 120, int night = 60)
    {
        var plan = CityPlans.Of(0, 1) with { GoalKw = 30_000, Type = CityTypes.Small with { EveningPercent = evening, NightPercent = night } };
        var map = new MapData(width, 80, 1, Biomes.Meadow) { Start = (4, 74) };
        var w = new World(width, 80, 1, map, [City.Square(20, 10, plan), City.Square(60, 10, plan)]) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500 };
        while (w.TryBuy(Upgrade.CableCapacity)) { }
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        for (int i = 0; i < plants; i++) Put<Plant>(w, EntityKind.Plant2, 10 + 25 * i, 30, Dir.North); // sie stehen unter der Leitung und geben nach oben
        Wire(w, 11, 25, 85, 25);
        for (int i = 0; i < plants; i++) Wire(w, 11 + 25 * i, 29, 11 + 25 * i, 26);
        foreach (int x in new[] { 23, 63 }) Wire(w, x, 17, x, 24);
        if (station) { Put<GridStation>(w, EntityKind.GridStation, 80, 26, Dir.South); }
        if (line) { Put<GridTower>(w, EntityKind.GridTower, 81, 45); Put<GridTower>(w, EntityKind.GridTower, 81, 68); }
        Go(w, 40, () => Fuel(w));
        return w;
    }

    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Free, Lines, Grid, Apart, Exam, Offer, Saves);

    static void Free(Checker Check)
    {
        var w = Ready(false, false);
        w.Cities[1].SetSteps(3);
        Check("Vorher steht das Umspannwerk nur ausgegraut da", w.StateOf(EntityKind.GridStation) == BuildState.Locked && !w.CanPlace(EntityKind.GridStation, 80, 26));
        w.Cities[0].SetSteps(3);
        Check("Ganz am Anfang sieht man es nicht", w.StateOf(EntityKind.GridTower) == BuildState.Hidden && w.Finale == FinaleStage.Cities);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        Check("Frei, sobald alle Städte fertig sind", w.StateOf(EntityKind.GridStation) == BuildState.Free && w.Finale == FinaleStage.Line);
        long money = w.Money;
        Check("Es kostet festes Geld", w.TryPlace(EntityKind.GridStation, 80, 26, Dir.South) && money - w.Money == ExportRules.StationPrice && w.At(84, 30) == w.Station);
        Check("Nur eins je Region, auch geplant", !w.CanPlace(EntityKind.GridStation, 90, 40) && !w.Fits(EntityKind.GridStation, 90, 40));
        w.Remove(80, 26);
        Check("Abriss erstattet voll", w.Money == money && w.Station == null && w.At(84, 30) == null);
        w.Player.X = 100; w.Player.Y = 60;
        Check("Geplant und dann gebaut", w.TryPlan(EntityKind.GridStation, 80, 60, Dir.South) && w.Station == null && !w.CanPlace(EntityKind.GridStation, 100, 40));
        w.Player.X = 86; Go(w, 2);
        Check("Steht nach dem Hinlaufen", w.Station is { X: 80, Y: 60, Dir: Dir.South });
        w.TryPlace(EntityKind.GridTower, 90, 60, Dir.East); w.TryPlace(EntityKind.Pole, 95, 60, Dir.East);
        w.BlueprintsFree = true;
        Check("Gehört in keinen Bauplan", w.Capture(78, 58, 96, 66) is { Parts: [{ Kind: EntityKind.Pole }] });
        long tower = w.CostOf(EntityKind.GridTower);
        Check("Jeder Mast kostet gleich viel", tower == ExportRules.TowerPrice && w.RefundOf(EntityKind.GridTower) == tower);
        long all = w.SpentOnBuildings; w.Remove(90, 60);
        Check("Die Ausgaben stimmen in der Übersicht", all - w.SpentOnBuildings == tower);
    }

    static void Lines(Checker Check)
    {
        var w = Ready(true, false, 300);
        GridTower Tower(int x, int y) { var t = Put<GridTower>(w, EntityKind.GridTower, x, y); w.Step(); return t; }
        // Umspannwerk 80,26 mit Portal nach Süden, Mitte 82,5 und 28,5
        var side = Tower(100, 26);
        Check("Nur auf der Seite mit dem Portal geht die Leitung weg", side.From == null && !w.LineComplete);
        w.Remove(100, 26);
        Check("Die Vorschau sagt dasselbe", w.LineFrom(100, 26) == null && w.LineFrom(82, 40) == w.Station && w.LineFrom(82, 72) == null);
        var a = Tower(82, 58); // 30,5 Felder darunter
        Check("Der erste Mast hängt am Umspannwerk", a.From == w.Station && !w.LineComplete);
        Check("Bis 40 Felder weit", w.LineFrom(122, 58) == a && w.LineFrom(123, 58) == null);
        w.Remove(82, 58);
        var far = Tower(112, 36); // ohne den ersten zu weit
        Check("Weiter hängt nichts", w.LineFrom(140, 36) == far == (far.From != null), $"{far.From}");
        w.Remove(112, 36);
        a = Tower(82, 40); var b = Tower(120, 40); var c = Tower(158, 40); var lost = Tower(230, 40);
        Check("Masten hängen sich aneinander", a.From == w.Station && b.From == a && c.From == b && lost.From == null && !w.LineComplete);
        var d = Tower(195, 40);
        Check("Eine Lücke schließen verbindet alles dahinter", d.From == c && lost.From == d);
        (w.Player.X, w.Player.Y) = (247, 66);
        w.TryPlan(EntityKind.GridTower, 230, 70, Dir.East);
        w.TryPlan(EntityKind.GridTower, 262, 70, Dir.East);
        var plan = w.PlanLine();
        Check("Der Plan rechnet mit, was noch nicht steht", plan.From(290, 70) is GridTower { X: 262, Y: 70, From: GridTower { X: 230, Y: 70, From: GridTower { X: 230, Y: 40 } } } && w.LineFrom(290, 70) == null && plan.Station is { X: 80, Dir: Dir.South } && w.Towers.All(t => t.From != null));
        w.Do(CommandType.Cancel, 230, 70); w.Do(CommandType.Cancel, 262, 70);
        Check("Ohne die Planung wieder nicht", w.PlanLine().From(290, 70) == null && w.Orders.Count == 0);
        var end = Tower(262, 41);
        Check("20 Felder vor dem Rand reichen noch nicht ganz", !w.LineComplete && w.EdgeAt(262, 41) == null && w.EdgeAt(279, 41) == Dir.East, $"{w.EdgeAt(262, 41)}");
        var exit = Tower(279, 41);
        Check("Dann geht sie hinaus", w.LineComplete && w.ExitTower == exit && w.ExitSide == Dir.East);
        Check("Der Weg stimmt", w.LineWay().SequenceEqual([a, b, c, d, lost, end, exit]));
        var south = Tower(120, 65);
        Check("Näher am Rand gewinnt", w.ExitTower == south && w.ExitSide == Dir.South && w.LineWay().SequenceEqual([a, b, south]));
        w.Remove(120, 65); w.Remove(158, 40); w.Step();
        Check("Ein fehlender Mast unterbricht sie", !w.LineComplete && exit.From == null && lost.From == null && b.From == a);
        w.Remove(80, 26); w.Step();
        Check("Ohne Umspannwerk hängt nichts mehr", w.Towers.All(t => t.From == null));
    }

    static void Grid(Checker Check)
    {
        var w = Ready();
        Check("Zur Aufgabe gehört ein Zehntel vom Bedarf der Städte, in Schritten von 10 MW", w.FinaleKw == 10_000 && w.ExportWantKw == 10_000);
        Check("Es kommt an", w.ExportKw == 10_000 && w.Cities.All(c => c.FullyLit) && w.PlantsKw == w.ExportKw + w.SuppliedKw + w.LossKw, $"{w.PlantsKw} = {w.ExportKw} + {w.SuppliedKw} + {w.LossKw}");
        var long_ = Ready(false, false, 400); Wire(long_, 86, 25, 330, 25); Put<GridStation>(long_, EntityKind.GridStation, 331, 24, Dir.South); Put<GridTower>(long_, EntityKind.GridTower, 332, 50); Put<GridTower>(long_, EntityKind.GridTower, 332, 72);
        Go(long_, 40, () => Fuel(long_));
        Check("Der Verlust im langen Kabel geht extra", long_.ExportKw == 10_000 && long_.LossKw is > 600 and < 2_500 && long_.SuppliedKw == 60_000 && long_.PlantsKw == 70_000 + long_.LossKw, $"{long_.LossKw} kW");
        w.Remove(60, 30); w.Remove(35, 30); Go(w, 40, () => Fuel(w)); // ein Kraftwerk für zwei Städte
        Check("Städte gehen vor", w.ExportKw < 1_000 && w.SuppliedKw > 25_000, $"{w.ExportKw}, Städte {w.SuppliedKw}");
        // Direkt nebeneinander, ohne ein Kabel
        w = Ready(false, false);
        var p = Put<Plant>(w, EntityKind.Plant2, 80, 50, Dir.South); Put<GridStation>(w, EntityKind.GridStation, 80, 54, Dir.South); Put<GridTower>(w, EntityKind.GridTower, 81, 64);
        Go(w, 40, () => Fuel(w));
        Check("Ein Kraftwerk darf direkt daran stehen", w.ExportKw == 10_000 && p.LoadKw == 10_000 && p.Limit != PlantLimit.NoCity && w.Wired(80, 53, Dir.South), $"{w.ExportKw}, {p.Limit}");
        w.Remove(80, 54); Put<GridStation>(w, EntityKind.GridStation, 80, 54, Dir.North); Go(w, 5, () => Fuel(w));
        Check("Unter dem Portal ist kein Anschluss", p.LoadKw == 0 && p.Limit == PlantLimit.NoCable && !w.Wired(80, 53, Dir.South), $"{p.LoadKw} {p.Limit}");
        // Voller Bunker verkauft weiter, was übrig ist
        w = Ready(); long before = w.SurplusIncome, coal = w.CoalBurned; Go(w, 20 * 120, () => Fuel(w));
        Check("Während der Aufgabe zahlt das Netz wenig", w.SurplusIncome > before && w.IncomePerMinute < World.IncomeAt(w.SuppliedKw) * 13 / 10);
    }

    static void Exam(Checker Check)
    {
        var w = Ready();
        Check("Die Uhr läuft von selbst los", w.Finale == FinaleStage.Running && w.FinaleClean == 0 || w.FinaleClean < 40, $"{w.Finale} {w.FinaleClean}");
        Go(w, 2_000, () => Fuel(w));
        long clean = w.FinaleClean;
        Check("Sie zählt jeden Tick", clean is > 1_880 and <= 2_040 && w.FinaleTries == 0, $"{clean}");
        // Kurzer Aussetzer
        w.Remove(80, 25); Go(w, 60, () => Fuel(w));
        Check("Drei Sekunden ohne Strom sind noch kein Ausfall", w.ExportKw == 0 && w.FinaleClean == clean + 60 && w.Finale == FinaleStage.Running);
        w.TryPlace(EntityKind.Cable, 80, 25, Dir.East); Go(w, 150, () => Fuel(w));
        Check("Danach geht es weiter", w.FinaleClean == clean + 210 && w.ExportFull);
        // Flackern zählt als ein Ausfall
        for (int i = 0; i < 3; i++) { w.Remove(80, 25); Go(w, 40, () => Fuel(w)); w.TryPlace(EntityKind.Cable, 80, 25, Dir.East); Go(w, 30, () => Fuel(w)); }
        Check("Dreimal zwei Sekunden Flackern bricht ab", w.FinaleClean < 100 && w.FinaleTries == 1 && w.FinaleOutage == -1, $"{w.FinaleClean} {w.FinaleTries} {w.FinaleOutage}");
        Go(w, 400, () => Fuel(w));
        w.Remove(63, 20); Go(w, 110, () => Fuel(w));
        Check("Eine Stadt ohne Strom bricht auch ab", w.Finale == FinaleStage.Power && w.FinaleOutage == 1 && w.FinaleTries == 2 && w.DarkSpot() == 1, $"{w.Finale} {w.FinaleOutage}");
        w.TryPlace(EntityKind.Cable, 63, 20, Dir.East); Go(w, 200, () => Fuel(w));
        w.Cities[0].Offered = true; w.Cities[0].Contract = new Contract { Kw = 60_000, Price = 400, SignedAt = w.Tick };
        w.Remove(81, 68); Go(w, 1, () => Fuel(w));
        Check("Ohne Mast am Rand fängt alles von vorn an", w.Finale == FinaleStage.Line && w.FinaleClean == 0 && w.ExportWantKw == 0);
        w.TryPlace(EntityKind.GridTower, 81, 68, Dir.East); Go(w, 200, () => Fuel(w));
        Check("Auch ein Vertrag muss versorgt sein", w.Finale == FinaleStage.Power && w.DarkSpot() == 0, $"{w.Finale} {w.DarkSpot()}");
        w.Cities[0].Contract = null; w.Remove(11, 60); Go(w, 200, () => Fuel(w));
        // Ein ganzer Tag samt Abend und Nacht
        var seen = new HashSet<int>(); long start = w.Tick - w.FinaleClean;
        while (!w.FinaleDone && w.Tick < start + 2 * World.DayTicks) { Fuel(w); w.Step(); seen.Add(w.Cities[0].LoadPercent); }
        Check("Nach einem Tag und einer Nacht ist die Region geschafft", w.FinaleDone && w.Realm.RegionDone && w.Tick - start is >= World.DayTicks and < World.DayTicks + 10 && seen.Min() == 60 && seen.Max() == 120, $"{(w.Tick - start) / 1200.0:0.00} min, Bedarf {seen.Min()} bis {seen.Max()} %");
        Check("Danach will das Umspannwerk nichts mehr, bis das Land es braucht", w.ExportWantKw == 0 && w.Finale == FinaleStage.Done && w.FinaleProgress == 1);
        w.Remove(80, 26); Go(w, 100, () => Fuel(w));
        Check("Geschafft bleibt geschafft", w.Realm.RegionDone && w.Finale == FinaleStage.Done && w.Realm.CanOpen(Layer.Country));
        // Abends knapp: Am Tag reicht es, am Abend nicht
        w = Ready(plants: 2); // 60 MW für 60 und 10
        Go(w, 400, () => Fuel(w));
        Check("Ohne genug Kraftwerke läuft die Uhr nicht", w.Finale == FinaleStage.Power && w.FinaleClean == 0 && w.FinaleTries == 0);
    }

    /// <summary>Echte Minen statt Schaufeln, damit das Angebot auf Dauer hält.</summary>
    internal static World Mined(int mines, int evening = 120, int night = 60)
    {
        var w = Ready(evening: evening, night: night);
        w.FinaleDone = true; w.Realm.RegionDone = true;
        // Drei Bänder von Westen, eins je Kraftwerk, dazu die Minen beiderseits
        for (int i = 0; i < 3; i++)
        {
            int x = 11 + 25 * i;
            for (int y = 34; y < 70; y++) w.TryPlace(EntityKind.Belt, x, y, Dir.North);
            for (int m = 0; m < mines; m++)
            {
                int y = 36 + m / 2 * 3, mx = m % 2 == 0 ? x - 2 : x + 1;
                w.PutCoal(mx, y, 2);
                // Die Rutsche liegt bei Osten und Westen an der unteren Zeile
                if (!w.TryPlace(EntityKind.Miner, mx, y, m % 2 == 0 ? Dir.East : Dir.West)) throw new Exception($"Mine {mx},{y}");
                w.Miners[^1].OwnPower = true;
            }
        }
        return w;
    }

    static void Offer(Checker Check)
    {
        var fed = Ready(); fed.FinaleDone = true; Go(fed, 60, () => Fuel(fed));
        Check("Von Hand geschaufelte Kohle zählt nicht als Angebot", fed.ExportOfferKw == 0, $"{fed.ExportOfferKw}");
        var w = Mined(10); // je Kraftwerk 5 kg/s, das reicht für viel mehr als 30 MW
        Go(w, 20 * 60 * 6);
        // 90 MW können sie, 72 brauchen die Städte abends, dazu Verlust
        Check("Es bietet an, was abends noch übrig ist", w.ExportOfferKw is > 14_000 and <= 18_000 && w.Realm.FactoryMw == w.ExportOfferKw / 1000, $"{w.ExportOfferKw} kW");
        var few = Mined(7); Go(few, 20 * 60 * 25);
        Check("Zu wenig Kohle senkt das Angebot", few.ExportOfferKw < w.ExportOfferKw - 4_000 && few.ExportOfferKw > 4_000, $"{few.ExportOfferKw} statt {w.ExportOfferKw} kW, Bedarf {few.DemandKw}, gibt {few.PlantsKw}");
        // Das Land nimmt alles. Dabei darf keine Stadt der Region dunkel werden, auch abends nicht
        w.Money = 100_000_000;
        Check("Das Land geht auf", w.Do(CommandType.RealmOpen, 0) == 1);
        w.Do(CommandType.Trade, 0); // ohne Zukauf von anderen Firmen, sonst zählte deren Rechnung mit
        var b = w.Realm[Layer.Country]!; var home = b.Places[0];
        foreach (var p in b.Places.Skip(1).OrderBy(p => b.Map.Distance(home.Cell, p.Cell)))
            if (Road(w, b, home.Cell, p.Cell)) break;
        int dark = 0, short_ = 0; long taken = 0, least = long.MaxValue, most = 0; int ticks = World.DayTicks * 3 / 2;
        for (int i = 0; i < ticks; i++)
        {
            w.Step();
            if (w.Cities.Any(c => !c.FullyLit)) dark++;
            if (i < 1200) continue;
            if (w.ExportKw < w.ExportWantKw) short_++;
            taken += w.ExportKw; least = Math.Min(least, w.ExportOfferKw); most = Math.Max(most, w.ExportOfferKw);
        }
        Check("Was das Land nimmt, fließt wirklich hinaus", taken / ticks > 12_000 && short_ < ticks / 100, $"im Schnitt {taken / ticks} kW, fehlt {short_ / 20} s, Ort {string.Join(" ", b.Places.Where(p => p.Connected).Select(p => p.Name))}");
        Check("Den Städten fehlt dabei nichts, auch abends nicht", dark == 0, $"{dark} Ticks dunkel");
        Check("Das Angebot bleibt über den Tag gleich", most - least <= 3_000, $"{least} bis {most} kW");
        Check("Bezahlt wird es vom Land", home.TakenMw * 1000 <= w.ExportOfferKw + 1000 && b.IncomePerMinute > 0, $"{home.TakenMw} MW, {b.IncomePerMinute} $/min");
    }

    /// <summary>Ein volles Kabel in einem Netz ohne Umspannwerk darf im Netz mit Umspannwerk nichts melden.</summary>
    static void Apart(Checker Check)
    {
        World Make(bool second)
        {
            var plan = CityPlans.Of(0, 1) with { GoalKw = 60_000 };
            var w = new World(150, 70, 1, new MapData(150, 70, 1, Biomes.Meadow) { Start = (74, 66) }, [City.Square(28, 30, plan), City.Square(112, 30, plan)]) { Money = 10_000_000, SecondStageSeen = true, CoalMined = 500 };
            foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
            void Burn(int x, EntityKind kind = EntityKind.Plant2) { Put<Plant>(w, kind, x, 36, Dir.North); Wire(w, x + 1, 35, x + 1, 34); }
            var a = w.Cities[0]; Put<GridStation>(w, EntityKind.GridStation, 60, 34, Dir.South); Put<GridTower>(w, EntityKind.GridTower, 61, 50); Put<GridTower>(w, EntityKind.GridTower, 61, 66);
            Wire(w, 5, 33, a.X - 1, 33); Burn(6); Wire(w, a.X + a.Layout.Width, 33, 60, 33); Burn(42, EntityKind.Plant); Burn(50, EntityKind.Plant); // zusammen knapp unter der Grenze des Kabels
            if (second) { Wire(w, 90, 33, w.Cities[1].X - 1, 33); Burn(91); Burn(99); }
            a.SetSteps(1); w.Cities[1].Offered = true; w.Cities[1].Contract = new Contract { Kw = 5000, Price = 900, SignedAt = w.Tick };
            for (int i = 0; i < 60 * 20; i++) { a.SetSteps(1); foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; } SetWant(w, 90_000); w.Step(); }
            return w;
        }
        var alone = Make(false); var both = Make(true);
        string Left(World w) => string.Join(" ", w.Plants.Where(p => p.X < 75).Select(p => $"{p.LoadKw} {p.LimitNow}")) + " | " + string.Join(" ", w.Cables.Where(c => c.X < 75).GroupBy(c => (c.State, c.LoadKw)).Select(g => $"{g.Count()}x {g.Key}"));
        Check("Ein volles Kabel ohne Umspannwerk meldet drüben nichts", alone.ExportKw > 0 && alone.ExportKw == both.ExportKw && both.Cables.Any(c => c.X > 75 && c.State == CableState.Strained) && Left(alone) == Left(both), $"{alone.ExportKw} kW | allein {Left(alone)} | zusammen {Left(both)} | drüben {both.Cities[1].SuppliedKw} und {both.Cities[1].Contract!.SuppliedKw}, {string.Join(" ", both.Cables.Where(c => c.X > 75).GroupBy(c => (c.State, c.LoadKw)).Select(g => $"{g.Count()}x {g.Key}"))}");
    }
    static void SetWant(World w, int kw) => typeof(World).GetProperty(nameof(World.ExportWantKw))!.SetValue(w, kw);

    /// <summary>Freileitungen von Feld zu Feld, so weit eine reicht.</summary>
    internal static bool Road(World w, Board b, int from, int to)
    {
        var before = new Dictionary<int, int> { [from] = -1 }; var queue = new Queue<int>(); queue.Enqueue(from);
        while (queue.TryDequeue(out int at))
        {
            if (at == to)
            {
                for (int k = to; before[k] >= 0; k = before[k]) if (w.Do(CommandType.BoardJoin, before[k], k) == 0) return false;
                return true;
            }
            for (int c = 0; c < b.Map.Count; c++) if (!before.ContainsKey(c) && b.CanJoin(LineKind.Power, at, c)) { before[c] = at; queue.Enqueue(c); }
        }
        return false;
    }

    internal static string OldSave(string version)
    {
        using var file = new StreamReader(typeof(ExportTests).Assembly.GetManifestResourceStream(version + ".json")!);
        return file.ReadToEnd();
    }

    static void Saves(Checker Check)
    {
        var w = Ready(); Go(w, 1_000, () => Fuel(w));
        w.Remove(63, 20); Go(w, 130, () => Fuel(w)); w.TryPlace(EntityKind.Cable, 63, 20, Dir.East); Go(w, 70, () => Fuel(w));
        var l = SaveGame.Read(SaveGame.Write(w));
        Check("Umspannwerk, Masten und Uhr stehen im Spielstand", l.Station is { X: 80, Y: 26, Dir: Dir.South } && l.Towers.Count == 2 && l.FinaleClean == w.FinaleClean && l.FinaleTries == w.FinaleTries && l.FinaleOutage == w.FinaleOutage && l.Checksum() == w.Checksum());
        int apart = 0;
        for (int i = 0; i < 3_000 && apart == 0; i++) { Fuel(w); Fuel(l); if (i == 700) { w.Remove(80, 25); l.Remove(80, 25); } if (i == 760) { w.TryPlace(EntityKind.Cable, 80, 25, Dir.East); l.TryPlace(EntityKind.Cable, 80, 25, Dir.East); } w.Step(); l.Step(); if (w.Checksum() != l.Checksum()) apart = i; }
        Check("Geladen läuft sie genauso weiter", apart == 0, $"auseinander ab {apart}");
        w.FinaleDone = true; w.Realm.RegionDone = true; Go(w, 100, () => Fuel(w)); l = SaveGame.Read(SaveGame.Write(w));
        Check("Geschafft steht im Spielstand", l.Finale == FinaleStage.Done && l.Realm.RegionDone && l.Checksum() == w.Checksum());
        // Unter einem Viertel Vorrat zählt ein Kraftwerk nicht mehr zum Angebot. Der Stand dazwischen darf das Netz nicht anders rechnen lassen, nur weil es gerade geladen wurde
        w = SaveGame.Read(SaveGame.Write(Mined(10))); Go(w, 20 * 120); apart = 0; string first = ""; int least = int.MaxValue, most = 0;
        for (int n = 0; n < 40; n++)
        {
            foreach (var p in w.Plants) p.Coal = p.Spec.Capacity / 4 + 3 - n % 7;
            Go(w, 57); l = SaveGame.Read(SaveGame.Write(w)); Go(w, 20); Go(l, 20); least = Math.Min(least, w.Realm.FactoryMw); most = Math.Max(most, w.Realm.FactoryMw);
            if (w.Checksum() != l.Checksum() && apart++ == 0) first = $"zuerst bei Schritt {w.Tick}: angeboten {w.Realm.FactoryMw} MW, geladen {l.Realm.FactoryMw} MW";
        }
        Check("Nach dem Laden bietet sie dem Land dasselbe an wie ohne", apart == 0 && most > least, $"{apart} von 40 Mal anders {first}, dabei {least} bis {most} MW");
        foreach (long[] odd in new long[][] { [], [1], [1, 2], [-5, 1, 0], [1, int.MaxValue, 0], [1, 2, -3], [1, 2, long.MaxValue], [1, 2, 3, 4] })
        {
            bool refused = false; string text = SaveGame.Write(w), bad = System.Text.RegularExpressions.Regex.Replace(text, "\"Offered\":\\[[-\\d,]*\\]", $"\"Offered\":[{string.Join(",", odd)}]");
            try { SaveGame.Read(bad); } catch (InvalidDataException) { refused = true; }
            Check($"Ein unsinniges Angebot [{string.Join(", ", odd)}] im Spielstand wird abgelehnt", refused && bad != text);
        }
        {   // Unterwegs vergeht Zeit, bei der Rückkehr sind Wind und Sonne andere
            var trip = RegionTests.Open(); while (trip.Tick % WindRules.Hold != 30) trip.Step(); long told = trip.SaveExport()!.Offered![2];
            trip = RegionTests.Travel(trip, RegionTests.FreePlace(trip)); do trip.Step(); while (trip.Tick < told + 1_000 || trip.Tick % WindRules.Hold != 30);
            trip = RegionTests.Travel(trip, 0); long home = trip.Tick; Go(trip, 20); long again = trip.SaveExport()!.Offered![2];
            Check("Wer aus einer anderen Region zurückkommt, sagt dem Land gleich den neuen Stand", told < home && again >= home, $"gegangen mit {told}, zurück bei {home}, gerechnet bei {again}");
        }
        l = SaveGame.Read(System.Text.RegularExpressions.Regex.Replace(SaveGame.Write(w), ",\"Offered\":\\[[-\\d,]*\\]", "")); Go(l, 1_200);
        Check("Ein Stand aus 0.12 kennt das nicht und läuft trotzdem", l.Realm.FactoryMw == l.ExportNowKw / 1000 && l.ExportNowKw > 0, $"{l.Realm.FactoryMw} MW, {l.ExportNowKw} kW");
        foreach (string v in new[] { "0.8", "0.9" })
        {
            var old = SaveGame.Read(OldSave(v));
            Go(old, 400);
            Check($"Spielstand aus {v}: nichts davon ist da, und es läuft", old.Station == null && old.Finale == FinaleStage.Cities && old.ExportKw == 0 && !old.Realm.RegionDone && old.Regions.Active == 0 && old.StateOf(EntityKind.GridStation) == BuildState.Hidden);
        }
    }
}
