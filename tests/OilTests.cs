using Fabrik.Sim;
using static WindTests;

/// <summary>Öl: Rohre, Netze, Felder, Pumpen, Kraftwerke, Raffinerie.</summary>
static class OilTests
{
    public static void Run(Action<string, bool, string> check, int count) =>
        TestParts.Run(check, Fields, Drawing, Ports, Mixing, Firing, Refining, Coking, Plans, Selling, Bots, Saves, Unlocks, Ground, c => Wild((n, ok, i) => c(n, ok, i), count));

    /// <summary>Nur der Verkauf ans Land.</summary>
    public static void Abroad(Action<string, bool, string> check) => TestParts.Run(check, Selling);

    /// <summary>Nur die Zufallsnetze.</summary>
    public static void Nets(Action<string, bool, string> check, int count) => TestParts.Run(check, c => Wild((n, ok, i) => c(n, ok, i), count));

    /// <summary>Wiese mit einer Stadt rechts und allem fürs Öl. Das Ölfeld liegt links und ist acht mal acht Kacheln groß.</summary>
    internal static World Oily(int goal = 25_000, int width = 90, int height = 60, int side = 8, bool steady = true)
    {
        var plan = CityPlans.Of(0, 1) with { GoalKw = goal, Type = steady ? CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } : CityTypes.Small };
        var map = new MapData(width, height, 1, Biomes.Meadow) { Start = (4, height - 6) };
        var w = new World(width, height, 1, map, [City.Square(width - 12, height / 2 - 3, plan)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500 };
        Learn(w, Tech.Blasting, Tech.Oil, Tech.Gas); w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        w.PutOre(ItemType.Oil, 4, 4, side);
        return w;
    }
    /// <summary>Zieht ein Rohr durch alle diese Ecken, wie mit der Maus.</summary>
    internal static bool Draw(World w, params (int x, int y)[] corners)
    {
        var (x, y) = corners[0]; bool ok = w.PlaceFor(x, y, Dir.East, PipeRules.Single);
        for (int i = 1; i < corners.Length; i++)
            while ((x, y) != corners[i])
            {
                var d = corners[i].x > x ? Dir.East : corners[i].x < x ? Dir.West : corners[i].y > y ? Dir.South : Dir.North;
                x += d.Dx(); y += d.Dy();
                bool on = (x, y) != corners[i]; // geht es danach geradeaus weiter?
                ok &= w.PlaceFor(x, y, d, on && w.PipeAt(x, y) != null && w.CanCross(x, y, d) ? PipeRules.Crossed : PipeRules.Drawn);
            }
        return ok;
    }
    /// <summary>Ein Zug, ohne dass die Figur daneben stehen muss.</summary>
    static bool PlaceFor(this World w, int x, int y, Dir d, int how)
    {
        (w.Player.X, w.Player.Y) = (x + 0.5, y + 0.5);
        return w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, how) == 1;
    }
    static PipeNet NetAt(World w, int x, int y, Dir side = Dir.East) => w.PipeAt(x, y)!.On(side).Net;
    static void Go(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
    /// <summary>Alles Öl, das je aus dem Boden kam, ist noch irgendwo.</summary>
    static long Missing(World w, long before)
    {
        long now = w.PipeNets.Sum(n => n.Grams) + w.Burnt + w.Pressed + w.Spilled + w.GasFlared + w.Made[(int)ItemType.Coke] * 1000 + w.Refiners.Sum(r => (long)r.CokeGrams);
        return before + Pumped(w) - now;
    }
    static long Pumped(World w) => w.PumpedGrams;

    // ---- Feld ----

    static void Fields(Checker Check)
    {
        // Was die Formel sagt, muss sich im Spiel auch einstellen
        foreach (int pumps in new[] { 1, 2, 4, 6, 9, 12, 16 })
        {
            var w = Oily(); w.HireForTest(1);
            for (int i = 0; i < pumps; i++) { var p = Put<Pump>(w, EntityKind.Pump, 4 + 2 * (i % 4), 4 + 2 * (i / 4), Dir.East); }
            var f = w.OilFields.Single();
            Go(w, 1);
            for (int t = 0; t < 40_000; t++) { foreach (var p in w.Pumps) { p.Power = 100; p.Ports[0].Net.Take(p.Ports[0].Net.Grams); } w.Step(); }
            long was = f.Held, got = 0, start = Pumped(w); int ticks = 4_000;
            for (int t = 0; t < ticks; t++) { foreach (var p in w.Pumps) { p.Power = 100; p.Ports[0].Net.Take(p.Ports[0].Net.Grams); } w.Step(); }
            got = (Pumped(w) - start) * 20 / ticks;
            var (pressure, flow) = OilRules.Settle(f.Strength, 3_000L * pumps);
            Check($"Öl: mit {pumps} Pumpen pendelt sich das Feld ein", Math.Abs(got - flow) <= Math.Max(30, flow / 50) && Math.Abs(f.Held * 10_000 / f.Room - pressure) < 200, $"{got} statt {flow} g/s, Druck {f.Pressure:P1} statt {pressure / 100.0:0.0} %");
        }
        {
            var one = OilRules.Settle(12_000, 12_000); var two = OilRules.Settle(12_000, 24_000); var many = OilRules.Settle(12_000, 40_000);
            Check("Öl: wenige Pumpen lassen viel Druck, doppelt so viele holen das Meiste, danach wird es weniger", one is { Pressure: 7_500, Flow: 9_000 } && Math.Abs(two.Flow - 12_000) < 10 && many == (2_500, 9_000), $"{one} {two} {many}");
            Check("Öl: unter einem Viertel Druck bleiben drei Viertel der Stärke", OilRules.Settle(12_000, 400_000) == (2_500, 9_000) && OilRules.Settle(12_000, 12_000, 4_000).Flow > 9_000 && OilRules.Settle(0, 5) == (10_000, 0));
        }
        {
            var w = Oily(); var f = w.OilFields.Single();
            Check("Öl: das Feld kennt seine Kacheln", f.Cells == 64 && f.Strength == 9_600 && f.Held == f.Room && w.FieldAt(4, 4) == f && w.FieldAt(12, 4) == null);
            Check("Öl: Pumpen stehen nur auf dem Feld", w.Fits(EntityKind.Pump, 3, 3) && w.OilUnder(3, 3).Cells == 1 && !w.Fits(EntityKind.Pump, 2, 2) && !w.Fits(EntityKind.Miner, 5, 5) && w.Fits(EntityKind.Injector, 11, 11) && !w.Fits(EntityKind.Injector, 20, 20));
            var a = w.PumpPreview(4, 4)!.Value; Put<Pump>(w, EntityKind.Pump, 4, 4); var b = w.PumpPreview(6, 4)!.Value;
            Check("Öl: die Vorschau sagt vorher, was das Feld danach hergibt", a.Before == 0 && a.After == OilRules.Settle(9_600, 3_000).Flow && b.Before == a.After && b.After == OilRules.Settle(9_600, 6_000).Flow, $"{a} {b}");
            w.PutOre(ItemType.Oil, 20, 4, 3);
            Check("Öl: zwei Felder haben je ihren Druck", w.OilFields.Count == 2 && w.OilFields[1].Cells == 9 && w.PumpPreview(4, 8)!.Value.Field.Cells == 64);
        }
    }

    // ---- Ziehen ----

    static void Drawing(Checker Check)
    {
        {
            var w = Oily(); bool ok = Draw(w, (20, 20), (26, 20), (26, 24));
            Check("Rohre: ein gezogener Strang ist ein Netz", ok && w.Pipes.Count == 11 && w.PipeNets.Count == 1 && w.PipeAt(20, 20)!.Joined == 1 && w.PipeAt(23, 20)!.Joined == 5 && w.PipeAt(26, 20)!.Joined == 6 && w.PipeAt(26, 24)!.Joined == 8, $"{w.PipeNets.Count} Netze");
            Draw(w, (20, 21), (25, 21));
            Check("Rohre: nebeneinander bleiben sie getrennt", w.PipeNets.Count == 2 && w.PipeAt(22, 20)!.Joined == 5 && w.PipeAt(22, 21)!.Joined == 5);
            Draw(w, (22, 17), (22, 23));
            Check("Rohre: quer darüber gibt eine Brücke", w.PipeAt(22, 20)!.IsBridge && w.PipeAt(22, 21)!.IsBridge && w.PipeNets.Count == 3 && NetAt(w, 22, 20) == NetAt(w, 20, 20) && NetAt(w, 22, 20, Dir.South) == NetAt(w, 22, 23) && NetAt(w, 22, 23) != NetAt(w, 20, 21), $"{w.PipeNets.Count} Netze");
            Draw(w, (24, 17), (24, 20));
            Check("Rohre: darauf enden verbindet", !w.PipeAt(24, 20)!.IsBridge && w.PipeAt(24, 20)!.Joined == 13 && NetAt(w, 24, 17) == NetAt(w, 20, 20) && w.PipeNets.Count == 3);
            Draw(w, (24, 21), (24, 20));
            Check("Rohre: auch von unten hinein", w.PipeAt(24, 20)!.Joined == 15 && w.PipeNets.Count == 2);
            Draw(w, (28, 20), (23, 20));
            Check("Rohre: am eigenen Strang entlang ändert nichts als das Ende", w.PipeAt(26, 20)!.Joined == 7 && w.PipeNets.Count == 2 && w.PipeAt(24, 20)!.Joined == 15);
            w.Remove(25, 20); w.Step();
            Check("Rohre: ein Loch trennt wieder", w.PipeNets.Count == 3 && w.PipeAt(24, 20)!.Joined == 14);
            w.PlaceFor(25, 20, Dir.East, PipeRules.Single);
            Check("Rohre: einzeln ins Loch gesetzt greift es auf beiden Seiten", w.PipeNets.Count == 2 && w.PipeAt(25, 20)!.Joined == 5);
        }
        {
            var w = Oily(); Draw(w, (30, 10), (30, 20)); Draw(w, (25, 15), (35, 15)); Draw(w, (25, 16), (35, 16));
            Check("Rohre: zwei Brücken hintereinander halten den senkrechten Strang zusammen", w.PipeAt(30, 15)!.IsBridge && w.PipeAt(30, 16)!.IsBridge && NetAt(w, 30, 10) == NetAt(w, 30, 20) && w.PipeNets.Count == 3);
            for (int x = 25; x <= 35; x++) { Put<Belt>(w, EntityKind.Belt, x, 15); w.TryPlace(EntityKind.Cable, x, 15, Dir.East); }
            Check("Rohre: Bänder und Kabel laufen darüber", w.At(30, 15) is Belt && w.CableAt(30, 15) != null && w.PipeAt(30, 15) != null && !w.Fits(EntityKind.Pole, 27, 16) && !w.Fits(EntityKind.Plant, 28, 16));
            w.Remove(30, 15); w.Remove(30, 15);
            Check("Rohre: Abreißen nimmt erst das Band, dann das Kabel, dann das Rohr", w.At(30, 15) == null && w.CableAt(30, 15) == null && w.PipeAt(30, 15) != null && w.Remove(30, 15) && w.PipeAt(30, 15) == null);
            Draw(w, (40, 10), (44, 10), (44, 14)); bool cross = w.CanCross(44, 10, Dir.East);
            Check("Rohre: über eine Ecke kommt man nicht mit einer Brücke", !cross && w.CanCross(42, 10, Dir.South) && !w.CanCross(42, 10, Dir.East));
            long money = w.Money; Draw(w, (42, 10), (42, 6)); Check("Rohre: 10 $ je Feld, Verbinden kostet nichts", money - w.Money == 40, $"{money - w.Money} $");
        }
        {
            var w = Oily(); (w.Player.X, w.Player.Y) = (30.5, 30.5); // weit weg: alles wird erst geplant
            for (int x = 40; x <= 46; x++) w.Do(CommandType.Plan, x, 30, EntityKind.Pipe, Dir.East, x == 40 ? 0 : 1);
            for (int y = 27; y <= 33; y++) w.Do(CommandType.Plan, 43, y, EntityKind.Pipe, Dir.South, y == 27 ? 0 : y == 30 ? 2 : 1);
            Check("Rohre: auch Geplantes verbindet und kreuzt sich", w.Pipes.Count == 0 && w.Orders.Count == 13 && (int)w.OrderAt(43, 30)!.Dir == PipeRules.Bridge && w.PipeJoins(41, 30) == 5 && w.PipeJoins(43, 27) == 2);
            w.HireForTest(1); Go(w, 1_500);
            Check("Rohre: Bots bauen es so, wie es geplant war", w.Orders.Count == 0 && w.Pipes.Count == 13 && w.PipeNets.Count == 2 && w.PipeAt(43, 30)!.IsBridge, $"{w.Orders.Count} offen, {w.PipeNets.Count} Netze");
        }
    }

    // ---- Anschlüsse ----

    static void Ports(Checker Check)
    {
        foreach (var k in OilRules.Machines.Where(k => k != EntityKind.Tank))
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                var w = Oily(); int x = 6, y = 6, size = World.SizeOf(k); w.PutOre(ItemType.Oil, 0, 0, 20);
                Put<Entity>(w, k, x, y, d); var m = (IPiped)w.At(x, y)!;
                bool ok = m.Ports.Length == OilRules.PortsOf(k).Length; var cells = new HashSet<(int, int)>();
                foreach (var p in m.Ports)
                {
                    int fx = p.X + p.Side.Dx(), fy = p.Y + p.Side.Dy();
                    ok &= w.At(p.X, p.Y) == (Entity)m && w.At(fx, fy) == null && cells.Add((fx, fy));
                    ok &= !p.Used && w.PlaceFor(fx, fy, Dir.East, 0) && p.Used && w.PipeAt(fx, fy)!.Joined == 1 << (int)p.Side.Opposite() && p.Net == w.PipeAt(fx, fy)!.Main.Net;
                }
                if (World.HasChute(k)) ok &= !cells.Contains(World.OutputCell(x, y, size, d));
                Check($"Anschlüsse: {k} nach {d} greift in jedes Rohr davor", ok && w.PipeNets.Count == m.Ports.Length);
            }
        {
            var w = Oily(); Put<OilTank>(w, EntityKind.Tank, 20, 20); Put<OilTank>(w, EntityKind.Tank, 22, 21);
            Check("Tank: zwei nebeneinander gehören zusammen", w.PipeNets.Count == 1 && w.PipeNets[0].Tanks == 2 && w.PipeNets[0].Room == 8_000_000);
            int n = 0; foreach (var (x, y) in new[] { (19, 20), (19, 21), (20, 19), (21, 19), (20, 22), (24, 22) }) { w.PlaceFor(x, y, Dir.East, 0); if (w.PipeAt(x, y)!.Main.Net.Tanks == 2) n++; }
            Check("Tank: rundherum Anschlüsse", n == 6, $"{n}");
            var p = Put<Burner>(w, EntityKind.OilPlant, 30, 30); Put<OilTank>(w, EntityKind.Tank, 28, 31);
            Check("Tank: steht er direkt am Kraftwerk, braucht es kein Rohr", p.Net.Tanks == 1 && p.Ports[0].Used);
            var c = Put<Refiner>(w, EntityKind.Column, 40, 30); var h = Put<Burner>(w, EntityKind.MotorHall, 43, 29);
            Check("Anschluss an Anschluss geht auch", c.Ports[2].Net == h.Net && h.Net.Mask == 4 && h.Net.Fluid == Fluid.Diesel);
        }
    }

    // ---- Ein Netz, ein Stoff ----

    static void Mixing(Checker Check)
    {
        var w = Oily(); var c = Put<Refiner>(w, EntityKind.Column, 30, 20); // Schweröl hinaus bei (33, 22), Diesel bei (33, 20), Gas bei (31, 23)
        Draw(w, (33, 20), (40, 20)); w.PlaceFor(33, 22, Dir.East, 0);
        bool near = w.PlaceFor(33, 21, Dir.South, PipeRules.Drawn), last = w.PlaceFor(33, 22, Dir.South, PipeRules.Drawn);
        Check("Mischen: von Diesel zu Schweröl geht der Zug bis kurz davor, das letzte Stück nicht", near && !last && w.PipeClash(33, 22, Dir.South, 1) is (Fluid.Heavy, Fluid.Diesel) or (Fluid.Diesel, Fluid.Heavy) && w.PipeAt(33, 21)!.Joined == 8 && w.PipeAt(33, 22)!.Joined == 4);
        Check("Mischen: mit einer Brücke kommt man vorbei", w.PlaceFor(34, 22, Dir.East, 1) && w.PlaceFor(35, 22, Dir.East, 1) && w.PlaceFor(34, 21, Dir.East, 1) && w.PlaceFor(34, 22, Dir.South, 2) && w.PlaceFor(34, 23, Dir.South, 1) && w.PipeAt(34, 22)!.IsBridge && NetAt(w, 34, 23).Fluid == Fluid.Diesel && NetAt(w, 35, 22).Fluid == Fluid.Heavy);
        var other = Oily(); Put<Refiner>(other, EntityKind.Column, 30, 20);
        Check("Mischen: ein Tank vor zwei Ausgängen geht nicht", other.Fits(EntityKind.Tank, 33, 20) && other.Clash(EntityKind.Tank, 33, 21, Dir.East) == null && !other.TryPlace(EntityKind.OilPlant, 33, 19, Dir.East) == (other.Clash(EntityKind.OilPlant, 33, 19, Dir.East) != null));
        Check("Mischen: Dieselgeneratorfarm am Schweröl geht nicht, Ölkraftwerk schon", other.Clash(EntityKind.MotorHall, 33, 21, Dir.East) is (Fluid.Diesel, Fluid.Heavy) && !other.TryPlace(EntityKind.MotorHall, 33, 21, Dir.East) && other.Clash(EntityKind.OilPlant, 33, 21, Dir.East) == null);
        // Rohöl im Tank, dann ans Schweröl
        var tank = Put<OilTank>(other, EntityKind.Tank, 50, 20); tank.Node.Net.Put(Fluid.Crude, 500_000);
        Draw(other, (33, 22), (49, 22));
        Check("Mischen: ein Tank mit Rohöl kommt nicht ans Schweröl", !Draw(other, (49, 22), (49, 21)) && tank.Node.Net.Grams == 500_000 && tank.Node.Net.Tanks == 1);
        tank.Node.Net.Take(500_000);
        Check("Mischen: leer schon", Draw(other, (49, 22), (49, 21)) && tank.Node.Net.Fluid == Fluid.Heavy);
        // Ein Rest nur in Rohren wird ausgespült
        Draw(other, (10, 40), (20, 40)); NetAt(other, 10, 40).Put(Fluid.Crude, 100_000); long spilled = other.Spilled;
        var hall = Put<Burner>(other, EntityKind.MotorHall, 21, 39);
        Check("Mischen: ein Rest in Rohren wird ausgespült", hall.Net.Fluid == Fluid.Diesel && hall.Net.Grams == 0 && other.Spilled - spilled == 100_000);
        // Tank gegen lange Leitung: Was im Tank steht, bleibt
        var fourth = Oily(); var keep = Put<OilTank>(fourth, EntityKind.Tank, 20, 20); keep.Node.Net.Put(Fluid.Diesel, 300_000); Draw(fourth, (23, 20), (60, 20)); NetAt(fourth, 30, 20).Put(Fluid.Crude, 700_000);
        Check("Mischen: ein fast leerer Tank behält seinen Stoff gegen eine volle Leitung", fourth.PlaceFor(22, 20, Dir.West, 1) && keep.Node.Net is { Fluid: Fluid.Diesel, Grams: 300_000 } && fourth.Spilled == 700_000, $"{keep.Node.Net.Fluid} {keep.Node.Net.Grams} g");
        {   // Eine neue Brücke verbindet auch das, was quer dazu liegt: oben Diesel, unten Rohöl, dazwischen ein einzelnes Rohr
            var v = Oily(); Draw(v, (30, 10), (30, 20)); v.Remove(30, 15); (v.Player.X, v.Player.Y) = (30.5, 15.5); v.Remove(30, 15);
            Put<Burner>(v, EntityKind.MotorHall, 31, 9); v.PutOre(ItemType.Oil, 27, 18, 4); Put<Pump>(v, EntityKind.Pump, 28, 19);
            v.PlaceFor(30, 15, Dir.East, 0); v.PlaceFor(29, 15, Dir.East, 0); bool gap = NetAt(v, 30, 14).Mask == 4 && NetAt(v, 30, 16).Mask == 1;
            Check("Mischen: auch quer unter einer neuen Brücke kommt nichts zusammen", gap && v.PipeClash(30, 15, Dir.East, 2) != null && !v.PlaceFor(30, 15, Dir.East, 2) && v.PipeNets.All(n => n.Mask != 0), $"Lücke {gap}, {v.PipeClash(30, 15, Dir.East, 2)}, {Odd(v)}");
            Check("Mischen: hineinziehen geht dort weiter", v.PlaceFor(30, 15, Dir.East, 1) && Odd(v) == null);
        }
        // Anteile
        var third = Oily(); Put<OilTank>(third, EntityKind.Tank, 20, 20); Draw(third, (22, 20), (29, 20)); Put<OilTank>(third, EntityKind.Tank, 30, 20);
        var net = third.PipeNets.Single(); net.Put(Fluid.Diesel, 1_234_567); third.Remove(26, 20);
        Check("Rohre: Trennen teilt nach Größe", third.PipeNets.Count == 2 && Math.Abs(third.PipeNets[0].Grams - third.PipeNets[1].Grams) < 30_000 && third.PipeNets.Sum(n => n.Grams) + third.Spilled == 1_234_567 && third.PipeNets.All(n => n.Fluid == Fluid.Diesel), string.Join(", ", third.PipeNets.Select(n => n.Grams)));
        third.PlaceFor(26, 20, Dir.East, 0);
        Check("Rohre: wieder verbunden ist alles wieder zusammen", third.PipeNets.Single().Grams == 1_234_567 - third.Spilled);
    }

    // ---- Stufe 1 ----

    /// <summary>Pumpen in zwei Spalten, dazwischen die Sammelleitung nach unten, davon rechts Kraftwerke mit Kabel zur Stadt. Masten versorgen die Pumpen.</summary>
    internal static World Stage1(int pumps, int plants, int tanks, int goal, int side = 8, int steps = 0, bool steady = true)
    {
        var w = Oily(goal, 110, 90, side, steady); var c = w.City;
        for (int i = 0; i < pumps; i++) { bool left = i % 2 == 0; Put<Pump>(w, EntityKind.Pump, left ? 5 : 8, 4 + 2 * (i / 2), left ? Dir.East : Dir.West); }
        Draw(w, (7, 4), (7, 40));
        for (int i = 0; i < tanks; i++) Put<OilTank>(w, EntityKind.Tank, 5, 30 + 2 * i);
        for (int i = 0; i < plants; i++) { Put<Burner>(w, EntityKind.OilPlant, 14, 8 + 4 * i); Draw(w, (7, 9 + 4 * i), (13, 9 + 4 * i)); w.TryPlace(EntityKind.Cable, 17, 9 + 4 * i, Dir.East); }
        Wire(w, 18, 4, 18, 84); Wire(w, 18, c.Y + 3, c.X - 1, c.Y + 3);
        w.TryPlace(EntityKind.Pole, 10, 7, Dir.East); w.TryPlace(EntityKind.Pole, 16, 7, Dir.East);
        c.SetSteps(steps == 0 ? c.MaxSteps : steps);
        return w;
    }

    static void Firing(Checker Check)
    {
        {
            var w = Stage1(4, 3, 1, 60_000); w.Step();
            Check("Öl Stufe 1: alles hängt zusammen", w.PipeNets.Count == 1 && w.Burners.All(b => b.HasUse) && w.Pumps.All(p => p.Feeder != null), $"{w.PipeNets.Count} Netze, {w.Pumps.Count(p => p.Feeder == null)} ohne Mast");
            var f = w.OilFields.Single(); long flow = OilRules.Settle(9_600, 12_000).Flow;
            Check("Öl: auf Dauer zählt der Zufluss", Math.Abs(w.Burners.Sum(b => (long)b.SteadyKw) - flow * 10) < 200 && Math.Abs(f.SteadyGrams - flow) < 5, $"{w.Burners.Sum(b => (long)b.SteadyKw)} kW aus {flow} g/s");
            int flicker = 0, last = -1; bool right = true;
            for (int t = 0; t < 30_000; t++)
            {
                w.Step(); int kw = w.PlantsKw;
                if (kw != last) flicker++; last = kw;
                right &= w.PipeNets.All(n => w.Reserved(n) <= n.Grams) && w.Burners.All(b => b.Fire >= 0 && b.LoadKw <= b.AvailableKw && b.AvailableKw <= b.MaxKw);
            }
            Check("Öl: das Zurückgelegte reicht immer", right);
            Check("Öl: genug Öl, ruhiges Netz, helle Stadt", w.City.FullyLit && flicker < 40, $"{flicker} Wechsel, {w.City.SuppliedKw} von {w.City.DemandKw} kW, Tank {w.PipeNets[0].Level:P0}");
            Check("Öl: nichts geht verloren", Missing(w, 0) == 0, $"{Missing(w, 0)} g fehlen");
            Check("Öl: am Anfang kommt es ohne Strom in Gang", w.Pumps.All(p => p.Power == 100));
        }
        {   // Mehr Bedarf als Zufluss: Alle Kraftwerke laufen gedrosselt, aber gleichmäßig
            var w = Stage1(4, 3, 0, 90_000); Go(w, 20_000);
            int least = int.MaxValue, most = 0; long energy = 0;
            for (int t = 0; t < 10_000; t++) { w.Step(); least = Math.Min(least, w.PlantsKw); most = Math.Max(most, w.PlantsKw); energy += w.PlantsKw; }
            long steady = w.Burners.Sum(b => (long)b.SteadyKw);
            Check("Öl: zu wenig Öl heißt weniger Strom, nicht flackern", least > steady * 85 / 100 && Math.Abs(energy / 10_000 - steady) < steady / 12, $"{least} bis {most} kW, im Schnitt {energy / 10_000}, auf Dauer {steady}");
        }
        {   // Wachsende Stadt: hält an, wo der Zufluss endet, auch wenn der Tank noch voll ist
            var w = Stage1(2, 3, 3, 90_000, steps: 1); w.PipeNets[0].Put(Fluid.Crude, 10_000_000); Go(w, 60_000); long steady = w.Burners.Sum(b => (long)b.SteadyKw);
            Check("Öl: die Stadt wächst nur, soweit der Zufluss reicht", w.City.DemandKw <= steady && w.City.DemandKw > steady * 6 / 10 && w.City.Limit is CityLimit.NoReserve or CityLimit.NoWind or CityLimit.NoSpare && w.City.FullyLit, $"{w.City.DemandKw} von {steady} kW, {w.City.Limit}");
        }
        {   // Rangfolge
            var w = Stage1(4, 2, 0, 40_000); var coal = Put<Plant>(w, EntityKind.Plant, 40, 60); Wire(w, 43, 61, 43, 80); Wire(w, 18, 80, 42, 80); coal.Coal = 24;
            for (int t = 0; t < 4_000; t++) { coal.Coal = 24; w.Step(); }
            Check("Öl: Kohle gibt vor Öl", coal.LoadKw == w.MaxKwOf(coal) && w.OilKw > 0, $"Kohle {coal.LoadKw}, Öl {w.OilKw}");
            Check("Öl: volle Leitung verkauft den Rest", w.Burners.All(b => b.Over) && w.SurplusKw > 0, $"{w.PipeNets[0].Level:P0}, {w.SurplusKw} kW");
        }
        {   // Upgrade: mehr Strom aus demselben Öl
            var w = Stage1(4, 3, 1, 60_000); w.Step(); int before = w.Burners[0].MaxKw, per = w.Burners[0].PerGram;
            w.TryBuy(Upgrade.Plant1); w.Step(); bool other = w.Burners[0].MaxKw == before; w.TryBuy(Upgrade.Oil); w.Step();
            Check("Öl: das eigene Upgrade holt mehr aus jedem Gramm, das für Kohle nicht", other && before == 30_000 && w.Burners[0].MaxKw == 42_000 && per == 200 && w.Burners[0].PerGram == 280);
        }
        {   // Kurort
            var w = Oily(); w.City.SmokeRadius = 10; var c = w.City; Put<Burner>(w, EntityKind.MotorHall, c.X - 8, c.Y - 5); w.Step(); bool clean = !c.Sooty;
            Put<Burner>(w, EntityKind.OilPlant, c.X - 8, c.Y + 5); w.Step();
            Check("Öl: das Ölkraftwerk rußt, die Dieselgeneratorfarm nicht", clean && c.Sooty);
        }
    }

    // ---- Stufe 2 und 3 ----

    static void Refining(Checker Check)
    {
        {
            var w = Oily(); var c = Put<Refiner>(w, EntityKind.Column, 30, 20);
            Put<OilTank>(w, EntityKind.Tank, 28, 21); Put<OilTank>(w, EntityKind.Tank, 33, 22); Put<OilTank>(w, EntityKind.Tank, 33, 19);
            var (crude, heavy, diesel, gas) = (c.Ports[0].Net, c.Ports[1].Net, c.Ports[2].Net, c.Ports[3].Net);
            crude.Put(Fluid.Crude, 2_400_000);
            for (int t = 0; t < 2_000; t++) { w.Step(); c.Power = 100; }
            Check("Kolonne: 6 kg/s werden 3 Schweröl, 2,5 Diesel und 0,5 Gas", Math.Abs(crude.Grams - 1_800_000) < 700 && Math.Abs(heavy.Grams - 300_000) < 400 && Math.Abs(diesel.Grams - 250_000) < 300 && gas.Fluid == Fluid.Gas, $"{crude.Grams} {heavy.Grams} {diesel.Grams} {gas.Grams}");
            Check("Kolonne: Gas ohne Leitung brennt oben ab", w.GasFlared == 50_000 - gas.Grams - (600_000 - (2_400_000 - crude.Grams)) / 12 && gas.Free == 0 && c.FlarePerSecond > 480, $"{w.GasFlared} g, {c.FlarePerSecond} g/s");
            diesel.Put(Fluid.Diesel, 9_000_000); long was = crude.Grams; for (int t = 0; t < 200; t++) { w.Step(); c.Power = 100; }
            Check("Kolonne: ein voller Dieseltank hält sie an", crude.Grams == was && c.Halt == RefinerHalt.DieselFull && c.GramsPerSecond == 0);
        }
        {   // Ohne Strom läuft sie mit einem Viertel weiter, sonst käme eine Raffinerie nie wieder in Gang
            var w = Oily(); var c = Put<Refiner>(w, EntityKind.Column, 30, 20); Put<OilTank>(w, EntityKind.Tank, 28, 21); Put<OilTank>(w, EntityKind.Tank, 33, 22); Put<OilTank>(w, EntityKind.Tank, 33, 19); c.Ports[0].Net.Put(Fluid.Crude, 2_400_000);
            Go(w, 1_000); Check("Kolonne: ohne Strom ein Viertel", c.Power == 0 && Math.Abs(2_400_000 - c.Ports[0].Net.Grams - 75_000) < 200, $"{2_400_000 - c.Ports[0].Net.Grams}");
        }
        {   // Halber Strom, halbes Tempo
            var w = Oily(); var c = Put<Refiner>(w, EntityKind.Column, 30, 20); Put<OilTank>(w, EntityKind.Tank, 28, 21); Put<OilTank>(w, EntityKind.Tank, 33, 22); Put<OilTank>(w, EntityKind.Tank, 33, 19); c.Ports[0].Net.Put(Fluid.Crude, 2_400_000);
            for (int t = 0; t < 1_000; t++) { w.Step(); c.Power = 37; }
            Check("Kolonne: mit 37 % Strom läuft sie mit 37 %", Math.Abs(2_400_000 - c.Ports[0].Net.Grams - 111_000) < 200, $"{2_400_000 - c.Ports[0].Net.Grams}");
        }
        {
            var w = Oily(60_000); var h = Put<Burner>(w, EntityKind.MotorHall, 30, 20); Put<OilTank>(w, EntityKind.Tank, 28, 21); h.Net.Put(Fluid.Diesel, 3_000_000); Wire(w, 33, 21, 33, w.City.Y + 3); Wire(w, 33, w.City.Y + 3, w.City.X - 1, w.City.Y + 3); w.City.SetSteps(w.City.MaxSteps);
            Go(w, 100); long was = h.Net.Grams; Go(w, 1_000);
            Check("Dieselgeneratorfarm: 30 MW aus 1,5 kg/s", h.LoadKw > 29_000 && Math.Abs(was - h.Net.Grams - h.LoadKw * 5 / 2) <= 200, $"{h.LoadKw} kW, {was - h.Net.Grams} g");
            Check("Dieselgeneratorfarm: der Tank zählt nicht als Dauer", h.SteadyKw == 0 && h.ReserveKw < 0);
        }
        {   // Läuft Schweröl über, ist es vor der Kohle dran
            var w = Stage1(0, 1, 1, 60_000); var coal = Put<Plant>(w, EntityKind.Plant2, 40, 60); Wire(w, 44, 61, 44, 80); Wire(w, 18, 80, 43, 80);
            var b = w.Burners[0]; b.Net.Put(Fluid.Heavy, 9_000_000); for (int t = 0; t < 300; t++) { coal.Coal = 48; w.Step(); }
            Check("Schweröl: aus einer vollen Leitung kommt es vor der Kohle dran", b.Over && b.Rank == 2 && b.LoadKw == 30_000 && coal.LoadKw > 0, $"{b.LoadKw}, Kohle {coal.LoadKw}");
        }
    }

    /// <summary>Alles zusammen: Feld, Kolonne, Koker, Sonde, Kraftwerke. Ohne Tanks außer je einem.</summary>
    internal static World Works(bool coker, bool inject, int pumps = 4, int side = 6, int halls = -1, int plants = -1, bool belt = true, bool tanks = true)
    {
        var w = Oily(200_000, 120, 90, side);
        // Pumpen in zwei Spalten, dazwischen die Sammelleitung
        for (int i = 0; i < pumps; i++) { bool left = i % 2 == 0; Put<Pump>(w, EntityKind.Pump, left ? 5 : 8, 4 + 3 * (i / 2), left ? Dir.East : Dir.West); }
        Draw(w, (7, 4), (7, 20), (19, 20)); if (tanks) Put<OilTank>(w, EntityKind.Tank, 14, 21);
        var c = Put<Refiner>(w, EntityKind.Column, 20, 19);       // Schweröl (23, 21), Diesel (23, 19), Gas (21, 22)
        Draw(w, (23, 19), (40, 19)); if (tanks) Put<OilTank>(w, EntityKind.Tank, 30, 17); // Diesel
        Draw(w, (23, 21), (40, 21), (40, 40)); if (tanks) Put<OilTank>(w, EntityKind.Tank, 41, 30); // Schweröl
        for (int i = 0; i < (halls >= 0 ? halls : coker ? 3 : 2); i++) { Draw(w, (36, 19), (36, 14 - 4 * i), (43, 14 - 4 * i)); Put<Burner>(w, EntityKind.MotorHall, 44, 13 - 4 * i); }
        if (plants != 0) { Put<Burner>(w, EntityKind.OilPlant, 44, 35); Draw(w, (40, 36), (43, 36)); }
        if (coker) { Put<Refiner>(w, EntityKind.Coker, 28, 30); Draw(w, (40, 40), (25, 40), (25, 31), (27, 31)); Draw(w, (32, 31), (34, 31), (34, 19)); if (belt) for (int x = 32; x < 36; x++) Put<Belt>(w, EntityKind.Belt, x, 33); Put<Plant>(w, EntityKind.Plant2, 36, 31); }
        else { Put<Burner>(w, EntityKind.OilPlant, 44, 39); Draw(w, (40, 40), (43, 40)); }
        if (inject) { Put<Injector>(w, EntityKind.Injector, 5, 9); Draw(w, (21, 22), (21, 24), (3, 24), (3, 10), (4, 10)); if (coker) Draw(w, (29, 34), (29, 36), (21, 36), (21, 24)); }
        Wire(w, 48, 2, 48, 84); if (coker) Wire(w, 40, 33, 47, 33); foreach (var b in w.Burners) for (int x = b.X + 3; x < 48; x++) w.TryPlace(EntityKind.Cable, x, b.Y + 1, Dir.East);
        Wire(w, 48, w.City.Y + 3, w.City.X - 1, w.City.Y + 3);
        foreach (var (x, y) in new[] { (10, 6), (9, 12), (13, 18), (19, 17), (26, 18), (26, 26), (33, 24), (41, 26), (47, 30), (12, 16) }) w.TryPlace(EntityKind.Pole, x, y, Dir.East);
        var gen = Put<Plant>(w, EntityKind.Plant2, 60, 60); Wire(w, 48, 84, 64, 84); Wire(w, 64, 84, 64, 61); gen.Coal = 48; // zum Anfahren
        w.City.SetSteps(w.City.MaxSteps);
        return w;
    }

    static void Coking(Checker Check)
    {
        long[] flows = new long[3], power = new long[3];
        for (int i = 0; i < 3; i++)
        {
            var w = Works(i > 0, i > 1); w.Step();
            bool wired = w.Pumps.All(p => p.Feeder != null) && w.Refiners.All(r => r.Feeder != null) && w.Injectors.All(r => r.Feeder != null);
            bool joined = w.Refiners.All(r => r.Ports.All(p => p.Used || p.Accepts == 8 && i < 2)) && w.Burners.All(b => b.Ports[0].Used) && w.Injectors.All(r => r.Ports[0].Used);
            Check($"Raffinerie {i + 1}: steht und hängt zusammen", wired && joined && w.PipeNets.Count(n => n.Nodes.Count > 1) == (i == 2 ? 4 : 3), $"Mast {wired} ({string.Join(", ", w.Pumps.Where(p => p.Feeder == null).Concat<Entity>(w.Refiners.Where(p => p.Feeder == null)).Concat(w.Injectors.Where(p => p.Feeder == null)).Select(p => $"{p.Kind} {p.X},{p.Y}"))}), Rohre {joined}, {w.PipeNets.Count(n => n.Nodes.Count > 1)} Netze");
            Go(w, 48_000);
            long energy = 0, pumped = Pumped(w); int ticks = 24_000, dark = 0; bool right = true;
            for (int t = 0; t < ticks; t++) { w.Step(); energy += w.OilKw + w.DieselKw; if (!w.City.FullyLit) dark++; right &= w.PipeNets.All(n => w.Reserved(n) <= n.Grams && n.Grams <= n.Room); }
            flows[i] = (Pumped(w) - pumped) * 20 / ticks; power[i] = energy / ticks; long steady = w.Burners.Sum(b => (long)b.SteadyKw);
            Check($"Raffinerie {i + 1}: Vorräte stimmen", right && Missing(w, 0) == 0, $"{Missing(w, 0)} g fehlen");
            Check($"Raffinerie {i + 1}: auf Dauer so viel wie gerechnet", Math.Abs(power[i] - steady) < steady / 12, $"{power[i]} kW, gerechnet {steady}; Feld {flows[i]} g/s, gerechnet {w.OilFields[0].SteadyGrams}; Fackel {w.Refiners[0].FlarePerSecond:0} g/s, {w.Refiners[0].Halt}");
            if (i > 0) Check("Koker: Koks kommt vorn heraus und brennt im Kohlekraftwerk", w.Plants.Any(p => p.X == 36 && p.LoadKw > 0) && w.MadeOf(ItemType.Coke) > 100, $"{w.MadeOf(ItemType.Coke)} kg");
            if (i > 1) Check("Sonde: die Flamme ist aus", w.Refiners.Sum(r => r.FlarePerSecond) < 50 && w.Injectors[0].GramsPerSecond > 300, $"{w.Refiners.Sum(r => r.FlarePerSecond):0} g/s Fackel, {w.Injectors[0].GramsPerSecond:0} g/s hinein");
        }
        // Jede Mischung aus Dieselgeneratorfarmen und Ölkraftwerken: Der Dauerwert muss stimmen, danach wachsen die Städte
        foreach (var (halls, plants, belt) in new[] { (1, 0, true), (2, 0, true), (3, 0, true), (1, 1, true), (2, 1, true), (3, 0, false), (3, 1, false) })
        {
            var w = Works(true, false, 4, 8, halls, plants, belt, false); w.Step(); // ohne Tanks, sonst füllen die sich eine Stunde lang
            long steady = w.Burners.Sum(b => (long)b.SteadyKw), energy = 0;
            Go(w, 40_000); for (int t = 0; t < 20_000; t++) { w.Step(); energy += w.OilKw + w.DieselKw; }
            Check($"Koker: {halls} Dieselgeneratorfarmen, {plants} Ölkraftwerke, {(belt ? "mit" : "ohne")} Band für den Koks", Math.Abs(energy / 20_000 - steady) <= Math.Max(1_500, steady / 20) && (belt || w.Refiners[1].Halt == RefinerHalt.CokeFull), $"{energy / 20_000} kW, gerechnet {steady}");
        }
        {   // Koks zählt auch in Netzen mit Sonne als Kohle
            var w = Works(true, false); w.Step(); long with = w._coalWayRestKw.Sum(); foreach (int x in new[] { 32, 33, 34, 35 }) { (w.Player.X, w.Player.Y) = (x + 0.5, 35.5); w.Remove(x, 33); }
            w.Step(); Check("Koks: zählt auf Dauer wie geförderte Kohle", with > 1_000 && w._coalWayRestKw.Sum() == 0, $"{with} und {w._coalWayRestKw.Sum()} kW");
        }
        Check("Öl: jede Stufe bringt mehr", power[1] > power[0] && flows[2] > flows[1] && power[2] >= power[1], $"{string.Join(", ", power)} kW, {string.Join(", ", flows)} g/s");
        {
            var w = Oily(); var p = Put<Plant>(w, EntityKind.Plant, 30, 20); var mill = Put<Mill>(w, EntityKind.Mill, 30, 30);
            Check("Koks: brennt überall wie Kohle", p.TryInsert(w, ItemType.Coke, Dir.West, 0, 0) && p.Coal == 1 && mill.TryInsert(w, ItemType.Coke, Dir.West, 0, 0) && mill.Input == 1);
            Learn(w, Tech.Wind); var f = Put<Works>(w, EntityKind.Furnace, 40, 30); Check("Koks: auch im Schmelzofen", f.TryInsert(w, ItemType.Coke, Dir.West, 0, 0) && f.StockOf(ItemType.Coal) == 1);
        }
    }

    // ---- Baupläne ----

    static void Plans(Checker Check)
    {
        var w = Works(true, true); w.BlueprintsFree = true; w.Step();
        var plan = w.Capture(18, 2, 48, 42)!; // ohne Feld
        int Nets(World v) => v.PipeNets.Count;
        int want = 0;
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            var v = Oily(25_000, 120, 120, 2); v.BlueprintsFree = true; v.HireForTest(4); v.PutOre(ItemType.Oil, 4, 4, 2);
            var turned = plan.Turned(d); (v.Player.X, v.Player.Y) = (50, 50);
            foreach (var p in turned.Parts.OrderBy(p => World.LayerOf(p.Kind) == 2 ? 0 : 1)) v.TryPlace(p.Kind, 30 + p.X, 30 + p.Y, p.Dir);
            v.Step();
            if (d == Dir.East) want = Nets(v);
            bool same = v.Pipes.Count == plan.Count(EntityKind.Pipe) && v.Refiners.Count == 2 && v.Burners.Count == 4 && v.Refiners.All(r => r.Ports.All(p => p.Used)) && v.Burners.All(b => b.Ports[0].Used);
            Check($"Baupläne: nach {d} gedreht hängt alles genauso zusammen", same && Nets(v) == want && v.Pipes.Count(p => p.IsBridge) == w.Pipes.Count(p => p.IsBridge && p.X >= 18), $"{Nets(v)} Netze statt {want}, {v.Pipes.Count} von {plan.Count(EntityKind.Pipe)} Rohren");
            var again = v.Capture(30, 30, 30 + turned.Width - 1, 30 + turned.Height - 1)!;
            Check("Baupläne: noch einmal aufgenommen ist er derselbe", again.Parts.SequenceEqual(turned.Parts));
        }
        {
            var v = Oily(); Put<Refiner>(v, EntityKind.Column, 20, 20); Draw(v, (23, 20), (30, 20)); // Diesel
            var hall = new BlueprintPart(EntityKind.MotorHall, 0, 0, Dir.East); var tank = Put<OilTank>(v, EntityKind.Tank, 40, 20); tank.Node.Net.Put(Fluid.Crude, 100_000);
            Check("Baupläne: was den falschen Stoff bekäme, passt nicht", v.FitOf(hall, 31, 19) == PartFit.Free && v.FitOf(hall, 42, 19) == PartFit.Blocked && v.FitOf(hall, 50, 50) == PartFit.Free);
            Draw(v, (26, 17), (26, 23)); PartFit Pipe(int links) => v.FitOf(new BlueprintPart(EntityKind.Pipe, 0, 0, (Dir)links), 26, 20);
            Check("Baupläne: eine Brücke ist keine Kreuzung", v.PipeAt(26, 20)!.IsBridge && Pipe(15) == PartFit.Blocked && Pipe(3) == PartFit.Blocked && Pipe(5) == PartFit.There && Pipe(10) == PartFit.There && Pipe(31) == PartFit.There);
        }
    }

    /// <summary>Hängt ein Umspannwerk an die Leitung dieser Firma und macht das Land auf, das den Strom braucht. Die Stadt fängt klein an und wächst.</summary>
    static World Abroad(World w, int trunk, int steps)
    {
        w.City.SetSteps(w.City.MaxSteps); w.FinaleDone = w.Realm.RegionDone = true;
        Wire(w, trunk, 72, 32, 72); Put<GridStation>(w, EntityKind.GridStation, 30, 73, Dir.South); Put<GridTower>(w, EntityKind.GridTower, 31, 83); w.City.SetSteps(steps);
        w.Do(CommandType.RealmOpen, 0);
        return WholeGameTests.Under(w, "planet-mitte");
    }

    /// <summary>Was Öl dem Land zusagt, geht auch hinaus, einen ganzen Tag lang und während die Stadt daneben wächst. Tanks zählen nicht als Dauer.</summary>
    static void Selling(Checker Check)
    {
        void Watch(string name, World w, int least, Action<World>? each = null)
        {
            int late = 0, asked = 0, dark = 0, grown = 0; long sent = 0, got = 0, over = 0; string worst = "", twin = ""; World? copy = null;
            for (int t = 0; t < World.DayTicks; t++)
            {
                if (t == 9_010) copy = SaveGame.Read(SaveGame.Write(w)); // mitten im Einteilen
                int steps = w.City.Steps;
                each?.Invoke(w); w.Step();
                if (w.City.Steps != steps) grown = t;
                if (copy != null) { each?.Invoke(copy); copy.Step(); if (t == 13_000) { twin = copy.Checksum() == w.Checksum() ? "gleich" : "anders"; copy = null; } }
                if (t < 1_200) continue;
                if (!w.City.FullyLit && w.City.Steps == steps) dark++; // ein neues Stockwerk leuchtet erst einen Schritt später
                sent += w.ExportKw; got += w.Regions.TakenMw * 1000;
                if (w.Tick % 200 != 180) continue; // alle zehn Sekunden fragt das Land neu
                over = Math.Max(over, w.ExportNowKw - w.ExportOfferKw);
                if (t - grown <= 400) continue; // sind gerade Häuser fertig geworden, erfährt es das Land erst beim nächsten oder übernächsten Mal
                asked++;
                if (w.ExportWantKw > w.ExportKw * 1.02 + 2_000) { late++; worst = $"in Schritt {w.Tick} {w.ExportKw} von {w.ExportWantKw} kW, zugesagt {w.ExportNowKw}"; }
            }
            long n = World.DayTicks - 1_200;
            Check($"Öl ans Land, {name}: Was zugesagt ist, geht hinaus", got <= sent * 101 / 100 && late == 0 && asked > 50 && over == 0 && dark == 0 && sent / n >= least && (least > 0 || sent == 0) && twin == "gleich", $"hinaus {sent / n} kW, angekommen {got / n}, {late} von {asked} mal zu wenig, {dark} Schritte dunkel, geladen {twin} {worst}");
        }
        Watch("genug Öl", Abroad(Stage1(4, 3, 1, 60_000), 18, 6), 50_000);
        Watch("zu wenig Öl", Abroad(Stage1(2, 3, 0, 60_000), 18, 6), 20_000);
        { var w = Stage1(2, 3, 3, 60_000); w.PipeNets[0].Put(Fluid.Crude, 20_000_000); Watch("voller Tank und wenig Pumpen", Abroad(w, 18, 3), 20_000); }
        { var w = Stage1(0, 3, 3, 60_000); w.PipeNets[0].Put(Fluid.Crude, 20_000_000); Watch("nur ein Tank", Abroad(w, 18, 3), 0); }
        {
            var w = Stage1(4, 3, 1, 60_000); Put<Plant>(w, EntityKind.Plant2, 40, 50); Wire(w, 44, 51, 44, 54); Wire(w, 18, 54, 43, 54);
            for (int i = 0; i < 12; i++) { w.PutCoal(60 + 3 * i, 80, 2); Put<Miner>(w, EntityKind.Miner, 60 + 3 * i, 80).OwnPower = true; } // damit die Kohle auf Dauer zählt
            Watch("neben Kohle", Abroad(w, 18, 6), 80_000, x => { foreach (var p in x.Plants) p.Coal = p.Spec.Capacity; });
        }
        foreach (int pumps in new[] { 4, 1 })
        {
            var w = SunTests.Park(12, 11, 25_000, start: 20); Learn(w, Tech.Blasting, Tech.Oil, Tech.Gas); w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; w.PutOre(ItemType.Oil, 4, 40, 8);
            for (int i = 0; i < pumps; i++) { bool left = i % 2 == 0; Put<Pump>(w, EntityKind.Pump, left ? 5 : 8, 40 + 2 * (i / 2), left ? Dir.East : Dir.West); }
            Draw(w, (7, 40), (7, 52), (45, 52)); Draw(w, (45, 52), (45, 38)); foreach (var (x, y) in new[] { (10, 43), (18, 43), (26, 43), (34, 43), (42, 43), (48, 41) }) w.TryPlace(EntityKind.Pole, x, y, Dir.East);
            for (int i = 0; i < 3; i++) { Put<Burner>(w, EntityKind.OilPlant, 50, 38 + 4 * i); Draw(w, (45, 39 + 4 * i), (49, 39 + 4 * i)); Wire(w, 53, 39 + 4 * i, 59, 39 + 4 * i); }
            Watch(pumps == 1 ? "neben Sonne und wenig Öl" : "neben Sonne", Abroad(w, 60, 8), 70_000);
        }
        Watch("Raffinerie", Abroad(Works(false, false), 48, 3), 15_000);
        Watch("Raffinerie ohne Tanks", Abroad(Works(false, false, tanks: false), 48, 3), 15_000);
        Watch("Koker", Abroad(Works(true, true), 48, 3), 25_000);
        {
            var w = Works(false, false, halls: 1, tanks: false);
            var hall = w.Burners.Single(b => b.Kind == EntityKind.MotorHall);
            w.City.SetSteps(w.City.MaxSteps);
            int y = hall.Y + 1;
            w.Remove(47, y);
            w.Step();
            Check("Dieselgeneratorfarm ohne Kabel", !hall.HasUse && hall.SteadyKw == 0 && hall.LoadKw == 0);
            Check("Kabel anschließen", w.TryPlace(EntityKind.Cable, 47, y, Dir.East));
            Go(w, 20000);
            Check("Dieselgeneratorfarm unter Last", hall.HasUse && hall.SteadyKw > 0 && hall.LoadKw > 0,
                $"Dauer {hall.SteadyKw}, Last {hall.LoadKw}");
            w.Remove(47, y);
            w.Step();
            Check("Dieselgeneratorfarm wieder getrennt", !hall.HasUse && hall.SteadyKw == 0 && hall.LoadKw == 0);
        }
        for (int cut = 0; cut < 2; cut++)
        {   // Zwei Dieselgeneratorfarmen am selben Rohr, nur eine hat ein Kabel: Die andere nimmt ihr nichts weg, auch nicht in der Rechnung
            var w = Works(false, false, halls: 2, tanks: false); var halls = w.Burners.Where(b => b.Kind == EntityKind.MotorHall).ToList(); var (off, on) = (halls[cut], halls[1 - cut]); string which = cut == 0 ? "die erste" : "die zweite"; w.Step();
            Check($"Zwei Dieselgeneratorfarmen an einem Rohr teilen sich den Diesel ({which} kommt gleich ab)", off.Net == on.Net && off.HasUse && on.HasUse && off.SteadyKw == on.SteadyKw && on.SteadyKw is > 20_000 and < 29_000, $"{off.SteadyKw} und {on.SteadyKw} kW");
            w.Remove(47, off.Y + 1); w.Step();
            Check("Ist eine getrennt, rechnet nur noch die andere, und die ganz", off.Net == on.Net && !off.HasUse && off.SteadyKw == 0 && on.HasUse && on.SteadyKw == on.MaxKw, $"getrennt {off.SteadyKw}, angeschlossen {on.SteadyKw} von {on.MaxKw} kW");
            Go(w, 20_000); long idle = 0, energy = 0, burnt = w.Burnt, needed = 0; for (int t = 0; t < 10_000; t++) { w.Step(); idle += off.LoadKw; energy += on.LoadKw; foreach (var b in w.Burners) if (b != off) needed += b.LoadKw * 1000L / b.PerGram; } // in Milligramm
            burnt = w.Burnt - burnt; needed /= 1000;
            Check("Die getrennte Farm verbrennt nichts, die andere läuft auf Dauer wie gerechnet", idle == 0 && !off.HasUse && Math.Abs(burnt - needed) < 500 && Math.Abs(energy / 10_000 - on.SteadyKw) < on.SteadyKw / 50, $"getrennt {idle} kW, angeschlossen {energy / 10_000} von {on.SteadyKw} kW, {burnt} g verbrannt, ohne die getrennte nötig {needed}");
            Check("Mit Kabel teilen sie wieder", w.TryPlace(EntityKind.Cable, 47, off.Y + 1, Dir.East) && Stepped(w) && off.HasUse && off.SteadyKw == on.SteadyKw && on.SteadyKw is > 20_000 and < 29_000, $"{off.SteadyKw} und {on.SteadyKw} kW");
            static bool Stepped(World w) { w.Step(); return true; }
        }
        {   // Dieselgeneratorfarmen ohne Kabel verbrennen nichts. Dann läuft der Diesel voll, die Kolonne steht, und auch das Schweröl bleibt aus
            var w = Works(false, false); foreach (var h in w.Burners.Where(b => b.Kind == EntityKind.MotorHall)) w.Remove(47, h.Y + 1);
            w.City.SetSteps(3); w.Step(); var heavy = w.Burners.Where(b => b.Kind == EntityKind.OilPlant).ToList();
            Check("Raffinerie: Dieselgeneratorfarmen ohne Kabel zählen nicht als Abnehmer", heavy.All(b => b.HasUse && b.SteadyKw == 0) && w.Burners.Count(b => !b.HasUse) == 2, string.Join(" ", w.Burners.Select(b => $"{b.Kind} {b.SteadyKw} {b.HasUse}")));
            w.Refiners[0].Ports[2].Net.Put(Fluid.Diesel, 60_000_000); Go(w, 30_000);
            Check("Raffinerie: sie bleibt dann wirklich stehen", w.Refiners[0].Halt == RefinerHalt.DieselFull && heavy.All(b => b.AvailableKw == 0), $"{w.Refiners[0].Halt}, {string.Join(" ", heavy.Select(b => b.AvailableKw))} kW");
            foreach (var h in w.Burners.Where(b => b.Kind == EntityKind.MotorHall)) w.TryPlace(EntityKind.Cable, 47, h.Y + 1, Dir.East);
            Go(w, 4_000); Check("Raffinerie: mit Kabel läuft alles wieder", heavy.All(b => b.SteadyKw > 10_000) && w.Refiners[0].Halt == RefinerHalt.None && w.City.FullyLit, $"{w.Refiners[0].Halt}, {string.Join(" ", w.Burners.Select(b => $"{b.LoadKw}/{b.SteadyKw}"))}");
            Watch("Dieselgeneratorfarmen ohne Kabel", Abroad(Cut(Works(false, false)), 48, 3), 0);
            static World Cut(World x) { foreach (var h in x.Burners.Where(b => b.Kind == EntityKind.MotorHall)) x.Remove(47, h.Y + 1); return x; }
        }
    }

    static void Bots(Checker Check)
    {
        {   // Ein ganzer Bauplan durch Befehle und Bots, Stück für Stück in beliebiger Reihenfolge
            var w = Works(true, true); w.BlueprintsFree = true; w.Step(); var plan = w.Capture(18, 2, 48, 42)!;
            var v = Oily(25_000, 140, 120, 2); v.BlueprintsFree = true; v.HireForTest(4); (v.Player.X, v.Player.Y) = (50, 60);
            v.TryPlace(EntityKind.Cable, 100, 100, Dir.East); foreach (var p in plan.Parts) if (World.LayerOf(p.Kind) == 2) v.TryPlace(p.Kind, 100 - 0 * p.X, 101, Dir.East);
            typeof(World).GetField("_blueprints", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(v)!.GetType().GetMethod("Add")!.Invoke(typeof(World).GetField("_blueprints", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(v), [plan]);
            int added = v.Do(CommandType.PlaceBlueprint, 40, 40, c: 0); int ticks = 0; while (v.Orders.Count > 0 && ticks++ < 20_000) v.Step();
            Check("Bots: der Bauplan wird fertig", added == plan.Parts.Length && v.Orders.Count == 0 && v.Refiners.All(r => r.Ports.All(p => p.Used)), $"{added} Teile, {v.Orders.Count} offen nach {ticks} Ticks");
        }
        {   // Was mischen würde, wartet, der Rest geht weiter
            var w = Oily(); Put<Refiner>(w, EntityKind.Column, 40, 20); (w.Player.X, w.Player.Y) = (30, 30); // Diesel bei (43, 20), Schweröl bei (43, 22)
            w.Do(CommandType.Plan, 43, 21, EntityKind.Tank); bool never = w.Do(CommandType.Plan, 43, 20, EntityKind.Pipe) == 0;
            // Der Tank steht unten am Schweröl, oben käme ein Dieselrohr daran. Das geht erst, wenn die Kolonne weg soll, und dann soll sie doch bleiben
            w.Do(CommandType.Remove, 40, 20); w.Do(CommandType.Plan, 43, 20, EntityKind.Pipe); w.Do(CommandType.Cancel, 40, 20); w.Do(CommandType.Plan, 46, 30, EntityKind.Pipe);
            w.HireForTest(1); Go(w, 800);
            Check("Bots: was mischen würde, bleibt liegen", never && w.Orders.Count == 1 && w.Mixes(w.Orders[0]) && w.PipeAt(46, 30) != null, $"{w.Orders.Count} offen, {string.Join(", ", w.Orders.Select(o => $"{o.Kind} {o.X},{o.Y} {w.Mixes(o)}"))}, Tank {w.Tanks.Count}");
            w.Remove(40, 20); Go(w, 400); Check("Bots: ist der Grund weg, geht es weiter", w.Orders.Count == 0);
        }
        {   // Schnell gezogen ist alles erst geplant. Auch dann geht der Zug nur so weit, wie man es bauen kann
            var w = Oily(); Put<Refiner>(w, EntityKind.Column, 40, 20); (w.Player.X, w.Player.Y) = (30, 30); bool Lay(int x, int y, Dir d, int how = PipeRules.Drawn) => w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, how) != 0;
            bool laid = Lay(43, 20, Dir.East, 0) && Lay(44, 20, Dir.East) && Lay(44, 21, Dir.South), mixed = Lay(44, 22, Dir.South) && Lay(43, 22, Dir.West), around = Lay(44, 23, Dir.South) && Lay(44, 24, Dir.South); int open = w.Orders.Count;
            w.HireForTest(1); Go(w, 1_200); Check("Bots: was erst geplant ist, zählt beim Ziehen mit, und nichts bleibt liegen", laid && !mixed && around && open == 6 && w.Orders.Count == 0 && NetAt(w, 44, 24).Mask == 4, $"{open} geplant, {w.Orders.Count} offen");
        }
    }

    // ---- Spielstand ----

    static void Saves(Checker Check)
    {
        int apart = 0, tries = 0; string how = "";
        foreach (var make in new Func<World>[] { () => Stage1(4, 3, 1, 90_000), () => Works(true, true), () => Works(false, false, 3) })
        {
            var w = make(); w.HireForTest(2); w = SaveGame.Read(SaveGame.Write(w)); // die gleichmäßige Stadt der anderen Tests gibt es im Spielstand nicht
            for (int i = 0; i < 12; i++)
            {
                Go(w, 1_337 + 61 * i); tries++;
                if (i == 5) w.TryBuy(Upgrade.Oil);
                var v = SaveGame.Read(SaveGame.Write(w));
                if (v.Checksum() != w.Checksum()) { apart++; continue; }
                for (int t = 0; t < 700; t++) { w.Step(); v.Step(); if (w.Checksum() != v.Checksum()) { apart++; how += $"\n {i}, {t} Ticks: {Diff(w, v)}\n   {State(w)}\n   {State(v)}"; break; } }
            }
        }
        Check("Öl: ein geladenes Spiel läuft genauso weiter", apart == 0, $"{tries} Vergleiche, {apart} auseinander{how}");
        {
            var w = Works(true, true); Go(w, 5_000); string good = SaveGame.Write(w), took = "";
            bool Taken(Action<System.Text.Json.Nodes.JsonObject> spoil)
            {
                var json = System.Text.Json.Nodes.JsonNode.Parse(good)!; spoil(json["Energies"]!["Oil"]!.AsObject());
                try { var v = SaveGame.Read(json.ToJsonString()); Go(v, 200); return true; } catch (InvalidDataException) { return false; }
            }
            if (Taken(o => o["Nets"]!.AsArray().RemoveAt(0))) took += " eine Leitung zu wenig,";
            if (Taken(o => o["Nets"]![0]![0] = 9)) took += " Stoff 9,";
            if (Taken(o => o["Nets"]![0]![0] = 4)) took += " Gas in der Rohölleitung,";
            if (Taken(o => { foreach (var p in o["Pipes"]!.AsArray()) if ((int)p![0]! == 23 && (int)p[1]! is 19 or 21) p[2] = 15; o["Pipes"]!.AsArray().Add(new System.Text.Json.Nodes.JsonArray(23, 20, 15)); })) took += " Diesel und Schweröl verbunden,";
            Check("Öl: ein Spielstand mit falschen Leitungen wird abgelehnt", took == "", $"angenommen:{took}");
            Check("Öl: unsinnige Mengen werden zurechtgerückt", Taken(o => { o["Fields"]![0] = -5; o["Refiners"]![0]![5] = 1_000_000; o["Nets"]![0]![1] = 1_000_000_000_000; }));
            var a = Oily(); a.Step(); ulong before = a.Checksum(); _ = a.PumpPreview(4, 4); Check("Öl: nur Ansehen ändert nichts am Spiel", a.Checksum() == before);
        }
    }

    static void Unlocks(Checker Check)
    {
        var plan = CityPlans.Of(0, 1); var map = new MapData(60, 60, 1, Biomes.Meadow) { Start = (4, 50) };
        var w = new World(60, 60, 1, map, [City.Square(45, 20, plan)]) { Money = 1_000_000 }; w.PutOre(ItemType.Oil, 4, 4, 8);
        Check("Öl: ohne Forschung sieht man nichts davon", OilRules.Machines.Append(EntityKind.Pipe).All(k => w.StateOf(k) == BuildState.Hidden) && !w.Fits(EntityKind.Pump, 4, 4));
        w.Learn(Tech.Blasting); w.Learn(Tech.Oil);
        Check("Öl: danach Pumpe, Rohr, Tank, Kraftwerk, die Raffinerie noch grau", new[] { EntityKind.Pump, EntityKind.Pipe, EntityKind.Tank, EntityKind.OilPlant }.All(k => w.StateOf(k) == BuildState.Free) && w.StateOf(EntityKind.Column) == BuildState.Locked && w.StateOf(EntityKind.MotorHall) == BuildState.Locked && w.StateOf(EntityKind.Coker) is BuildState.Hidden or BuildState.Locked);
        w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; Check("Öl: nach 30 t verbranntem Rohöl kommt die Raffinerie", w.StateOf(EntityKind.Column) == BuildState.Free && w.StateOf(EntityKind.MotorHall) == BuildState.Free);
        w.Learn(Tech.Gas); Check("Öl: Gas nutzen bringt Koker und Sonde", w.StateOf(EntityKind.Coker) == BuildState.Free && w.StateOf(EntityKind.Injector) == BuildState.Free);
        Check("Öl: ohne Mast hebt der Druck ein Viertel", Run() is > 700 and < 800);
        double Run() { var v = Oily(); var p = Put<Pump>(v, EntityKind.Pump, 6, 6); Put<OilTank>(v, EntityKind.Tank, 8, 7); Go(v, 200); return p.Meter.PerSecond; }
    }

    /// <summary>Auf echten Karten liegt ab der dritten Stadt Öl, alles Ältere bleibt, wo es war.</summary>
    static void Ground(Checker Check)
    {
        int bad = 0, cities = 0; double near = double.MaxValue, far = 0; int small = int.MaxValue, big = 0;
        foreach (var biome in Biomes.All)
            foreach (int seed in new[] { 3, 8, 21, 34 })
            {
                var w = World.NewRegion(seed, biome, Difficulty.Normal);
                if (w.OilFields.Count < w.Cities.Count - 2) bad++;
                cities += w.Cities.Count - 2;
                foreach (var f in w.OilFields) { small = Math.Min(small, f.Cells); big = Math.Max(big, f.Cells); }
            }
        Check("Ölfelder: je Stadt ab der dritten eins, zwischen klein und groß", bad == 0 && small >= 40 && big is > 120 and < 420, $"{bad} Karten zu wenig, {small} bis {big} Kacheln");
    }

    // ---- Zufall ----

    /// <summary>Wilde Spieler mit Rohren, Maschinen, Bauplänen und Bots. Nach jedem Schritt wird mit einer zweiten, einfachen Rechnung verglichen.</summary>
    static void Wild(Checker Check, int count)
    {
        var errors = new System.Collections.Concurrent.ConcurrentBag<string>(); long built = 0, nets = 0, saves = 0, bridges = 0, burnt = 0, refused = 0;
        Parallel.For(0, count, seed =>
        {
            var r = new Random(seed); bool ready = seed % 2 == 0; // jeder zweite fängt mit einer fertigen Raffinerie an
            var w = ready ? Works(seed % 4 == 0, seed % 8 == 0) : Oily(40_000, 60, 44, 8); w.BlueprintsFree = true; w.HireForTest(1 + seed % 4);
            w.PutOre(ItemType.Oil, 30, 4, 6); (w.Player.X, w.Player.Y) = (22.5, 14.5); w.City.SetSteps(w.City.MaxSteps / 2);
            if (ready) for (int t = 0; t < 3_000; t++) w.Step();
            else { for (int x = 20; x < 48; x++) w.TryPlace(EntityKind.Cable, x, 22, Dir.East); Put<Plant>(w, EntityKind.Plant, 17, 21).Coal = 24; }
            w = SaveGame.Read(SaveGame.Write(w)); w.BlueprintsFree = true;
            EntityKind[] kinds = [EntityKind.Pump, EntityKind.Pump, EntityKind.Tank, EntityKind.OilPlant, EntityKind.Column, EntityKind.MotorHall, EntityKind.Coker, EntityKind.Injector, EntityKind.Pole, EntityKind.Belt, EntityKind.Cable];
            long extra = -Missing(w, 0); // die Prüfzähler stehen nicht im Spielstand
            for (int step = 0; step < 260 && errors.Count < 5; step++)
            {
                int x = r.Next(1, 46), y = r.Next(1, 40);
                switch (r.Next(12))
                {
                    case < 5: // ein Zug mit ein paar Ecken
                        var d = (Dir)r.Next(4); bool go = w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d) == 1;
                        for (int i = r.Next(3, 22); i > 0 && go; i--)
                        {
                            if (r.Next(6) == 0) d = r.Next(2) == 0 ? d.Next() : d.Next().Opposite();
                            x += d.Dx(); y += d.Dy();
                            if (w.PipeClash(x, y, d, 1) != null) Interlocked.Increment(ref refused);
                            go = w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, r.Next(3) == 0 ? 1 : 2) == 1;
                        }
                        break;
                    case < 9: w.Do(CommandType.Plan, x, y, kinds[r.Next(kinds.Length)], (Dir)r.Next(4)); break;
                    case 9: for (int i = 0; i < 3; i++) w.Do(CommandType.Remove, x + r.Next(-3, 4), y + r.Next(-3, 4)); break;
                    case 10: w.Do(CommandType.SaveBlueprint, y * w.Width + x, Math.Min(43, y + 9) * w.Width + Math.Min(59, x + 12)); break;
                    default: if (w.Blueprints.Count > 0) w.Do(CommandType.PlaceBlueprint, x, y, dir: (Dir)r.Next(4), c: r.Next(w.Blueprints.Count)); if (w.Blueprints.Count > 8) w.Do(CommandType.DeleteBlueprint); break;
                }
                if (r.Next(12) == 0 && w.PipeNets.Count > 0) { var net = w.PipeNets[r.Next(w.PipeNets.Count)]; if (net.Fluid != Fluid.None) { long more = net.Put(net.Fluid, net.Room / (1 + r.Next(6))); extra += more; } }
                if (Odd(w) is { } now) { errors.Add($"{seed}/{step}: {now}"); return; }
                for (int t = r.Next(1, 60); t > 0; t--)
                {
                    long oil = w.PipeNets.Sum(n => n.Grams); w.Step();
                    if (Odd(w) is { } after) { errors.Add($"{seed}/{step}: {after} im Tick {w.Tick}"); return; }
                }
                if (Missing(w, extra) != 0) { errors.Add($"{seed}/{step}: {Missing(w, extra)} g verschwunden"); return; }
                if (step % 26 != 25) continue;
                Interlocked.Increment(ref saves);
                var v = SaveGame.Read(SaveGame.Write(w)); if (v.Checksum() != w.Checksum()) { errors.Add($"{seed}/{step}: geladen anders"); return; }
                var ghost = SaveGame.Read(SaveGame.Write(w));
                for (int t = 0; t < 250; t++) { ghost.Step(); v.Step(); } // zwei geladene laufen gleich
                var copy = SaveGame.Read(SaveGame.Write(w));
                for (int t = 0; t < 130; t++)
                {
                    w.Step(); copy.Step();
                    if (w.Checksum() != copy.Checksum()) { errors.Add($"{seed}/{step}: läuft nach dem Laden nach {t + 1} Ticks auseinander{Diff(w, copy)}"); return; }
                }
            }
            Interlocked.Add(ref built, w.Pipes.Count + w.Tanks.Count + w.Pumps.Count + w.Burners.Count + w.Refiners.Count); Interlocked.Add(ref nets, w.PipeNets.Count(n => n.Nodes.Count > 1)); Interlocked.Add(ref bridges, w.Pipes.Count(p => p.IsBridge)); Interlocked.Add(ref burnt, w.Burnt / 1000);
        });
        Check($"Öl: {count} wilde Spieler, jedes Netz nachgerechnet", errors.IsEmpty, errors.IsEmpty ? $"{built} Teile, {nets} Netze, {bridges} Brücken, {burnt} kg verbrannt, {saves}-mal geladen, {refused}-mal wäre gemischt worden" : string.Join("\n   ", errors));
    }

    static string State(World w) => string.Join(" | ", w.Burners.Select(b => $"{b.LoadKw}/{b.AvailableKw}/{b.MaxKw} auf Dauer {b.SteadyKw} Rang {b.Rank}{(b.Selling ? " verkauft" : "")} {b.Fire}")) + " | " + string.Join(", ", w.Pumps.Select(p => p.Power).Concat(w.Refiners.Select(p => p.Power)).Concat(w.Injectors.Select(p => p.Power))) + $" | {w.City.DemandKw} {w.City.SuppliedKw} {w.LossKw} {w.FactoryKw}";
    static string Diff(World a, World b)
    {
        var (x, y) = (SaveGame.Write(a, false), SaveGame.Write(b, false)); int i = 0;
        while (i < Math.Min(x.Length, y.Length) && x[i] == y[i]) i++;
        return $"\n     …{x[Math.Max(0, i - 160)..Math.Min(x.Length, i + 60)]}\n     …{y[Math.Max(0, i - 160)..Math.Min(y.Length, i + 60)]}";
    }

    /// <summary>Der erste Fehler im jetzigen Zustand, oder null.</summary>
    internal static string? Odd(World w)
    {
        // Zweite Rechnung: Jede Stelle, an der etwas hinausgeht, einzeln, danach alles zusammenlegen, was sich trifft
        var id = new Dictionary<PipeNode, int>(); var all = new List<PipeNode>(); var root = new List<int>();
        void Add(PipeNode n) { if (!id.ContainsKey(n)) { id[n] = all.Count; root.Add(all.Count); all.Add(n); } }
        foreach (var p in w.Pipes) { Add(p.Main); if (p.Over != null) Add(p.Over); }
        foreach (var t in w.Tanks) Add(t.Node);
        foreach (var m in w.Pumps.Concat<IPiped>(w.Burners).Concat(w.Refiners).Concat(w.Injectors).Concat(w.WaterPumps).Concat(w.Boosters).Concat(w.Plants)) foreach (var p in m.Ports) Add(p);
        int Find(int i) { while (root[i] != i) i = root[i]; return i; }
        foreach (var m in w.WaterPumps.Concat<IPiped>(w.Plants)) if (m.Ports.Length == 2) root[Find(id[m.Ports[0]])] = Find(id[m.Ports[1]]); // innen verbunden
        (PipeNode? Node, bool Pipe, bool Wants) Open(int x, int y, Dir side)
        {
            if (w.PipeAt(x, y) is { } p) return (p.IsBridge && side is Dir.North or Dir.South && p.IsBridge ? p.Over : p.Main, true, (p.Links & 1 << (int)side) != 0);
            if (w.At(x, y) is OilTank t) return (t.Node, false, true);
            if (w.At(x, y) is IPiped m) return (m.Ports.FirstOrDefault(q => q.X == x && q.Y == y && q.Side == side), false, true);
            return (null, false, false);
        }
        for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
                foreach (var d in new[] { Dir.East, Dir.South })
                {
                    var (a, ap, aw) = Open(x, y, d); var (b, bp, bw) = Open(x + d.Dx(), y + d.Dy(), d.Opposite());
                    if (a == null || b == null || a == b || ap && bp && !(aw && bw)) continue;
                    root[Find(id[a])] = Find(id[b]);
                }
        var groups = new Dictionary<int, PipeNet>();
        foreach (var n in all)
        {
            if (n.Net == null || !w.PipeNets.Contains(n.Net) || !n.Net.Nodes.Contains(n)) return $"Stück bei {n.X},{n.Y} ohne Netz";
            int g = Find(id[n]);
            if (groups.TryGetValue(g, out var net) ? net != n.Net : groups.ContainsValue(n.Net)) return $"Netz bei {n.X},{n.Y} falsch zusammengestellt";
            groups[g] = n.Net;
        }
        if (groups.Count != w.PipeNets.Count) return $"{w.PipeNets.Count} Netze statt {groups.Count}";
        foreach (var net in w.PipeNets)
        {
            int set = PipeRules.AnyFluid; foreach (var n in net.Nodes) set &= n is Port p ? p.Accepts : n.Size == 2 ? PipeRules.TankFluids : set;
            if (set == 0 || set != net.Mask) return $"Netz mit Anschlüssen für zwei Stoffe ({set}, {net.Mask})";
            if (net.Room != net.Nodes.Sum(n => (long)n.Room) || net.Tanks != net.Nodes.Count(n => n.Size == 2)) return "Größe falsch";
            if (net.Grams < 0 || net.Grams > net.Room) return $"{net.Grams} g in {net.Room}";
            if (net.Grams > 0 && (PipeRules.Bit(net.Fluid) & set) == 0) return $"{net.Fluid} in einem Netz für {set}";
            if (w.Reserved(net) > net.Grams) return $"{w.Reserved(net)} g zurückgelegt, nur {net.Grams} da";
        }
        foreach (var f in w.OilFields) if (f.Held < 0 || f.Held > f.Room) return $"Feld mit {f.Held} von {f.Room}";
        foreach (var b in w.Burners)
        {
            if (b.Fire < 0 || b.LoadKw < 0 || b.AvailableKw > b.MaxKw || b.SteadyKw < 0 || b.SteadyKw > b.MaxKw) return $"{b.Kind}: Feuer {b.Fire}, {b.LoadKw} von {b.AvailableKw} von {b.MaxKw}, auf Dauer {b.SteadyKw}";
            if (!w.PipeNets.Contains(b.Net) || !b.Net.Burners.Contains(b)) return "Kraftwerk nicht an seinem Netz";
        }
        foreach (var c in w.Refiners) if (c.Coke < 0 || c.Coke > Refiner.CokeRoom || c.Progress < 0) return $"{c.Kind}: {c.Coke} Koks, {c.Progress}";
        foreach (var p in w.Pipes)
        {
            if (w.At(p.X, p.Y) is { } e && !World.OverCables(e.Kind)) return $"{e.Kind} steht auf dem Rohr bei {p.X},{p.Y}";
            if (p.Joined != w.PipeJoins(p.X, p.Y) && w.OrderOn(EntityKind.Pipe, p.X, p.Y) == null && Enumerable.Range(0, 4).All(d => w.OrderOn(EntityKind.Pipe, p.X + ((Dir)d).Dx(), p.Y + ((Dir)d).Dy()) == null)) return $"Rohr bei {p.X},{p.Y} zeigt {p.Joined} statt {w.PipeJoins(p.X, p.Y)}";
        }
        return null;
    }
}
