using Fabrik.Sim;
using static OilTests;
using static WindTests;

/// <summary>Teil "wasser": Wer bekommt wie viel, und läuft alles von selbst wieder an? Jeder Fall hier ging einmal schief.</summary>
static class WaterShareTests
{
    internal static readonly Action<Checker>[] All = [Wells, FarAndNear, Boosters, Pipes, Restart, Steps, ThinCoal, Bought, Leaving, WithSun, Overload, TwoGrids, LabsOnly, Reload, Prices, Huge];

    internal const int Top = 5, Bus = 43;
    /// <summary>Wiese mit einem See am linken Rand und Städten rechts. Unter dem Hauptrohr in Zeile 5 stehen die Kraftwerke, in Zeile 43 läuft ihr gemeinsames Kabel.</summary>
    internal static World Map(int goal, int width = 160, int small = 0, CityPlan? plan = null)
    {
        var map = new MapData(width, 84, 1, Biomes.Meadow) { Start = (4, 78) };
        for (int y = 0; y < 30; y++) for (int x = 0; x < 12; x++) map.Cells[y * width + x] = Terrain.Water;
        City Town(int y, int kw) => City.Square(width - 12, y, CityPlans.Of(0, 1) with { StartKw = kw, GoalKw = kw, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } });
        var w = new World(width, 84, 1, map, small > 0 ? [Town(Bus - 3, goal), plan != null ? City.Square(width - 12, 63, plan) : Town(63, small)] : [Town(Bus - 3, goal)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, Wet = true };
        while (w.LevelOf(Upgrade.CableCapacity) < 8 && w.TryBuy(Upgrade.CableCapacity)) { }
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        w.Learn(Tech.Waterworks); return w;
    }
    internal static Plant Unit(World w, int x, EntityKind k = EntityKind.Plant2, bool wired = true)
    {
        var p = Put<Plant>(w, k, x, Top + 6); var at = p.Ports.First(q => q.Side == Dir.North); int right = x + World.SizeOf(k);
        Draw(w, (at.X, at.Y - 1), (at.X, Top));
        if (wired) { Wire(w, right, Top + 7, right, Bus); Wire(w, right, Bus, w.Width - 13, Bus); }
        return p;
    }
    /// <summary>Masten am Rohr entlang und rechts hinunter bis ans Kabel.</summary>
    internal static void Masts(World w, int from, int to)
    {
        bool Near(int x, int y) { foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (-1, 0), (2, 0), (0, 1), (0, -1) }) if (w.TryPlace(EntityKind.Pole, x + dx, y + dy, Dir.East)) return true; return false; }
        for (int x = from; x < to; x += 6) Near(x, Top + 2);
        for (int y = Top + 2; y < Bus - 2; y += 6) Near(to, y);
        Put<Pole>(w, EntityKind.Pole, to, Bus - 1);
    }
    static WaterPump Shore(World w, int y = Top - 1) => Put<WaterPump>(w, EntityKind.ShorePump, 11, y);
    internal static WaterPump Well(World w, int x = 20) => Put<WaterPump>(w, EntityKind.WellPump, x, Top - 1);
    internal static void Full(World w, params Plant[] none) { foreach (var p in w.Plants) p.Coal = none.Contains(p) ? 0 : p.Spec.Capacity; }
    internal static void Burn(World w, int ticks, params Plant[] none) => Go(w, ticks, () => Full(w, none));
    static string Show(World w) => string.Join(" ", w.Plants.Select(p => p.WaterKw)) + ", Pumpen " + string.Join(" ", w.WaterPumps.Select(p => $"{p.GramsPerSecond / 1000:0.0}"));
    static bool Same(World w, int kw) => w.Plants.All(p => Math.Abs(p.WaterKw - kw) <= 100);

    static void Wells(Checker Check)
    {
        var w = Map(150_000); Well(w); Draw(w, (22, Top), (60, Top)); var us = Enumerable.Range(0, 3).Select(i => Unit(w, 24 + 9 * i, EntityKind.Plant)).ToArray(); Masts(w, 20, 63);
        Burn(w, 4_000); Check("Wasser teilen: drei Kraftwerke 1 an einer Grundwasserpumpe bekommen gleich viel", Same(w, 6_600), Show(w));
        while (w.TryBuy(Upgrade.Plant1)) { }
        Burn(w, 4_000); Check("Wasser teilen: voller Ausbau bringt ohne mehr Wasser nichts", w.StageOf(EntityKind.Plant) == 6 && Same(w, 6_600) && us.All(p => w.WaterLackOf(p) == WaterLack.Pumps), Show(w));
        Well(w, 18); Well(w, 16); Burn(w, 4_000); Check("Wasser teilen: mit zwei Pumpen mehr laufen alle doppelt so stark", Same(w, 20_000), Show(w));
        w = Map(150_000); Well(w); Draw(w, (22, Top), (60, Top)); us = [.. Enumerable.Range(0, 3).Select(i => Unit(w, 24 + 9 * i, EntityKind.Plant, wired: i < 2))]; Masts(w, 20, 63);
        Burn(w, 6_000); Check("Wasser teilen: was eins ohne Kabel nicht braucht, bekommen die anderen", us[0].WaterKw > 9_000 && us[1].WaterKw > 9_000, Show(w));
        // Erst laufen zwei, dann kommt eins dazu, das nicht laufen kann. Auf welcher Stufe, darf den beiden gleich sein. Steht es neben einem Mast, treibt es nur die Pumpe
        string bad = "";
        foreach (var (kind, wired, coal) in new[] { (EntityKind.Plant, false, false), (EntityKind.Plant, false, true), (EntityKind.Plant, true, false), (EntityKind.Plant2, false, true), (EntityKind.Plant2, true, false) })
        {
            w = Map(150_000); while (w.TryBuy(Upgrade.Plant2)) { }
            Well(w); Draw(w, (22, Top), (60, Top)); us = [.. Enumerable.Range(0, 2).Select(i => Unit(w, 24 + 9 * i, EntityKind.Plant))]; Masts(w, 20, 63); Burn(w, 4_000);
            var idle = Unit(w, 42, kind, wired); int least = int.MaxValue, most = 0;
            Go(w, 3_000, () => { Full(w, coal ? [] : [idle]); least = Math.Min(least, us.Min(p => p.WaterKw)); most = Math.Max(most, idle.LoadKw); });
            if (least < (most > 0 ? 9_400 : 10_000) || most > 300) bad += $" {kind}{(wired ? "" : " ohne Kabel")}{(coal ? "" : " ohne Kohle")}: noch {least} kW, selbst {most};";
        }
        Check("Wasser teilen: ein neues Kraftwerk, das stillsteht, nimmt den laufenden keinen Augenblick etwas weg", bad == "", bad);
    }

    static void FarAndNear(Checker Check)
    {
        // Acht Kraftwerke, 300 Felder vom See. Ohne Pumpe in der Nähe kommt nichts an, ein Brunnen gibt nur, was er selbst fördert
        World Away(bool well, int from = 300)
        {
            var w = Map(300_000, 480); Shore(w); Draw(w, (13, Top), (from + 130, Top));
            for (int i = 0; i < 8; i++) Unit(w, from + 15 * i);
            Masts(w, 14, from + 134); if (well) Well(w, from + 131); Burn(w, 9_000); return w;
        }
        var none = Away(false); var one = Away(true); int all = one.Plants.Sum(p => p.WaterKw);
        Check("Wasser teilen: 300 Felder vom See kommt nichts mehr an", none.Plants.All(p => p.WaterKw == 0 && none.WaterLackOf(p) == WaterLack.Pressure), Show(none));
        Check("Wasser teilen: ein Brunnen am Ende gibt nur sein eigenes Wasser weiter", all is > 18_000 and <= 20_000 && one.Plants.Max(p => p.WaterKw) - one.Plants.Min(p => p.WaterKw) <= 100, Show(one));
        Check("Wasser teilen: und die Anzeige der Pumpen stimmt dazu", one.WaterPumps[0].GramsPerSecond < 100 && one.WaterPumps[1].GramsPerSecond > 9_000, Show(one));
        // Zwei Pumpen, die nähere kam später: Jede gibt etwas, beide zusammen reichen
        var w = Map(150_000); Shore(w); Draw(w, (13, Top), (100, Top)); Unit(w, 80); Unit(w, 90); Masts(w, 14, 103); Burn(w, 4_000); int before = w.Plants.Sum(p => p.WaterKw);
        Well(w, 101); Burn(w, 4_000);
        Check("Wasser teilen: eine zweite, nähere Pumpe hilft", before < 55_000 && w.Plants.Sum(p => p.WaterKw) > before + 4_000 && w.WaterPumps.All(p => p.GramsPerSecond > 3_000), $"vorher {before}, dann {Show(w)}");
    }

    static void Boosters(Checker Check)
    {
        World Behind(int stations)
        {
            var w = Map(150_000); int y = 31; var pump = Put<WaterPump>(w, EntityKind.ShorePump, 11, 27); y = pump.Ports[0].Y;
            Draw(w, (13, y), (40, y)); for (int i = 0; i < stations; i++) Put<Booster>(w, EntityKind.Booster, 41, y - 1 - 2 * i);
            Draw(w, (40, y), (40, y - 2 * (stations - 1))); Draw(w, (43, y - 2 * (stations - 1)), (43, y)); Draw(w, (43, y), (60, y));
            var p = Put<Plant>(w, EntityKind.Plant, 50, y + 4); var at = p.Ports.First(q => q.Side == Dir.North); Draw(w, (at.X, at.Y - 1), (at.X, y));
            Wire(w, 53, y + 5, 53, Bus); Wire(w, 53, Bus, w.Width - 13, Bus); return w;
        }
        string bad = "";
        for (int n = 1; n <= 7; n++) { var w = Behind(n); for (int t = 0; t < 4_000; t++) { foreach (var b in w.Boosters) b.Power = 100; w.WaterPumps[0].Power = 100; Full(w); w.Step(); } if (w.Plants[0].WaterKw != 10_000) bad += $" {n}: {w.Plants[0].WaterKw} kW;"; }
        Check("Druckstation: auch mehrere nebeneinander nehmen sich nichts weg", bad == "", bad);
        {
            var w = Map(150_000); Shore(w); Draw(w, (13, Top), (40, Top)); var b = Put<Booster>(w, EntityKind.Booster, 41, Top - 1); Draw(w, (43, Top), (100, Top)); Unit(w, 60); Unit(w, 75); Masts(w, 14, 103);
            Burn(w, 6_000); int before = w.Plants.Min(p => p.WaterKw); Well(w, 101); Burn(w, 6_000);
            Check("Druckstation: ein Brunnen dahinter nimmt nichts weg", before == 30_000 && Same(w, 30_000) && b.GramsPerSecond > 15_000, $"vorher {before}, dann {Show(w)}, Station {b.GramsPerSecond / 1000:0.0}");
            Draw(w, (40, Top), (40, Top - 2), (44, Top - 2), (44, Top)); w.Step();
            Check("Druckstation: führt ein Rohr außen herum, ruht sie", b.Idle); Burn(w, 4_000);
            Check("Druckstation: das Wasser fließt dann durch das Rohr", w.Plants.All(p => p.WaterKw > 15_000) && b.Grams == 0, Show(w));
        }
        {
            var w = Map(150_000); Shore(w); Draw(w, (13, Top), (40, Top)); var b = Put<Booster>(w, EntityKind.Booster, 41, OilRules.PortsAt(EntityKind.Booster, 41, Top, Dir.West)[0].Y == Top ? Top : Top - 1, Dir.West); Draw(w, (43, Top), (60, Top)); var p = Unit(w, 50); Burn(w, 400);
            Check("Druckstation: steht sie falsch herum, sagen sie und das Kraftwerk es", b.In.Net == p.Ports[0].Net && w.NoPumpBefore(b) && w.Reversed(b) && w.WaterLackOf(p) == WaterLack.Reversed && p.WaterKw == 0, $"{b.In.Net == p.Ports[0].Net}, {w.WaterLackOf(p)}");
        }
    }

    static void Pipes(Checker Check)
    {
        // Vier Kraftwerke 2 brauchen 60 kg/s, ein Rohr trägt 50
        (World, Plant[]) Four() { var w = Map(150_000); Shore(w); Draw(w, (13, Top), (115, Top)); var us = Enumerable.Range(0, 4).Select(i => Unit(w, 18 + 14 * i)).ToArray(); Masts(w, 14, 118); Burn(w, 6_000); return (w, us); }
        var (w, us) = Four(); var q = Shore(w, Top + 4); w.TryPlace(EntityKind.Pole, 14, Top + 6, Dir.East); Draw(w, (13, q.Ports[0].Y), (13, Top)); Burn(w, 4_000);
        Check("Rohr: 50 kg/s sind die Grenze, auch mit zweiter Pumpe", Same(w, 25_000) && us.All(p => w.WaterLackOf(p) == WaterLack.PipeFull), $"{Show(w)}, {string.Join(" ", us.Select(p => w.WaterLackOf(p)))}");
        (w, us) = Four(); Burn(w, 6_000, us[0], us[1]);
        Check("Rohr: wer keine Kohle hat, hält den anderen nichts zurück", us[2].WaterKw == 30_000 && us[3].WaterKw == 30_000 && us[0].WaterKw >= 1_000, Show(w));
        Burn(w, 6_000); Check("Rohr: kommt wieder Kohle, teilen sie wieder gleich", Same(w, 25_000), Show(w));
        // Eine zweite Pumpe am anderen Ende, im selben Netz
        (w, us) = Four(); Well(w, 116); Burn(w, 6_000);
        Check("Rohr: eine Pumpe am anderen Ende kommt oben drauf", Same(w, 30_000), Show(w));
    }

    // ---- Anlaufen ----

    /// <summary>Kraftwerke mit gerade genug Pumpen, dazu Öfen für so viele MW am Mastnetz. Oder die Pumpen hängen für sich allein am Kabel, wie am Fluss.</summary>
    static (World W, Plant[] Us) Plantation(EntityKind k, int wells, int mw, bool own)
    {
        var w = Map(5_000); Learn(w, Tech.Wind, Tech.Solar, Tech.ElectricFurnace, Tech.Batteries);
        for (int i = 0; i < wells; i++) Well(w, 20 + 2 * i);
        Draw(w, (20 + 2 * wells, Top), (62, Top)); var us = new[] { Unit(w, 40, k), Unit(w, 52, k) };
        if (own) { Wire(w, 18, Top + 3, 18, Bus); Wire(w, 18, Bus, 60, Bus); Put<Pole>(w, EntityKind.Pole, 18, Top + 2); Put<Pole>(w, EntityKind.Pole, 23, Top + 2); Put<Pole>(w, EntityKind.Pole, 93, Bus - 1); }
        else Masts(w, 20, 93);
        for (int x = 99; x <= 135; x += 6) Put<Pole>(w, EntityKind.Pole, x, Bus - 1);
        for (int x = 97; mw > 0; x += 4) { var k2 = mw >= 10 ? EntityKind.ElectricFurnace : mw >= 5 ? EntityKind.GlassFurnace : EntityKind.CellWorks; Put<Works>(w, k2, x, Bus - 5); mw -= WorksSpec.Of(k2)!.Kw / 1000; }
        w.Step(); if (w.Factories.Any(o => o.Feeder == null) || w.WaterPumps.Any(p => p.Feeder == null)) throw new Exception("nicht alles am Mast");
        return (w, us);
    }

    static void Restart(Checker Check)
    {
        foreach (var (k, wells, mw, name) in new[] { (EntityKind.Plant, 1, 18, "Kraftwerke 1"), (EntityKind.Plant2, 3, 54, "Kraftwerke 2") })
            foreach (bool own in new[] { false, true })
            {
                var (w, us) = Plantation(k, wells, mw, own); Burn(w, 24_000); int load = us.Sum(p => p.LoadKw), first = load;
                string where = own ? ", Pumpe am eigenen Mast" : "";
                int need = w.FactoryNeedKw, got = w.Poles.Where(p => p.Net != null).Select(p => p.Net!).Distinct().Sum(n => n.SuppliedKw);
                Check($"Anlauf: zwei {name} mit großer Fabrik kommen von selbst hoch{where}", got >= need && w.WaterPumps.All(p => p.Power == 100), $"{load} kW, Fabrik {got} von {need}, {Show(w)}");
                Burn(w, 2_400, us); Burn(w, 24_000); load = us.Sum(p => p.LoadKw);
                Check($"Anlauf: und nach zwei Minuten ohne Kohle wieder{where}", load >= first * 98 / 100, $"{load} von {first} kW, {Show(w)}");
                Burn(w, 2_400, us[0]); Burn(w, 24_000); load = us.Sum(p => p.LoadKw);
                Check($"Anlauf: auch wenn nur einem die Kohle ausging{where}", load >= first * 98 / 100, $"{load} von {first} kW");
            }
        // Viele Kraftwerke an einer einzigen Pumpe: Mit einem Viertel Wasser für alle muss trotzdem eins genug für die Pumpe haben
        string bad = "";
        foreach (int n in new[] { 2, 4, 5, 6, 8, 10, 11, 12 })
        {
            var w = Map(150_000); Well(w); Draw(w, (22, Top), (27 + 9 * n, Top)); for (int i = 0; i < n; i++) Unit(w, 24 + 9 * i); Masts(w, 20, 24 + 9 * n); Burn(w, 9_000);
            int cold = w.Plants.Sum(p => p.LoadKw); Burn(w, 2_400, [.. w.Plants]); Burn(w, 9_000); int again = w.Plants.Sum(p => p.LoadKw);
            if (cold < 17_000 || again < 17_000 || w.Plants.Any(p => p.Ports.All(q => q.Net != w.WaterPumps[0].Ports[0].Net))) bad += $" {n}: erst {cold}, nach dem Ausfall {again} kW;";
        }
        Check("Anlauf: bis zu zwölf Kraftwerke 2 an einer Grundwasserpumpe laufen an", bad == "", bad);
    }

    /// <summary>Jedes Upgrade holt aus demselben Wasser mehr heraus, auch wenn viele sich eine Pumpe teilen und der Zuwachs für jeden klein ist.</summary>
    static void Steps(Checker Check)
    {
        foreach (var (kind, n) in new[] { (EntityKind.Plant, 3), (EntityKind.Plant2, 2), (EntityKind.Plant2, 3), (EntityKind.Plant2, 5) })
        {
            var w = Map(900_000); Well(w); Draw(w, (22, Top), (27 + 9 * n, Top)); for (int i = 0; i < n; i++) Unit(w, 24 + 9 * i, kind); Masts(w, 20, 24 + 9 * n); Burn(w, 4_000); string bad = "";
            for (int level = 1; level < UpgradeRules.Stages; level++)
            {
                w.TryBuy(UpgradeRules.Of(kind)); Burn(w, 2_400);
                int want = (int)Math.Min(w.MaxKwOf(kind), 500.0 / n * w.MaxKwOf(kind) / w.ThirstOf(kind)), least = w.Plants.Min(p => p.WaterKw);
                if (least < want * 94 / 100) bad += $" Level {level}: {least} statt {want} kW;";
            }
            Check($"Wasser teilen: jedes Upgrade wirkt, {n} {(kind == EntityKind.Plant ? "Kraftwerke 1" : "Kraftwerke 2")} an einer Pumpe", bad == "", bad);
        }
    }

    /// <summary>Wenig Kohle und wenig Wasser zugleich: Das Licht darf nicht öfter ausgehen als bei einem Kraftwerk, dem nur die Kohle fehlt.</summary>
    static void ThinCoal(Checker Check)
    {
        foreach (var (shore, n, thin, every) in new[] { (false, 2, 1, 14), (true, 3, 1, 9), (true, 3, 2, 9), (false, 2, 2, 14), (true, 3, 1, 14), (false, 3, 1, 20) })
        {
            (int Turns, long Kw) Run(bool wet)
            {
                var w = Map(150_000); if (shore) Shore(w); else Well(w); Draw(w, (shore ? 13 : 22, Top), (27 + 9 * n, Top)); if (!shore) Well(w, 28 + 9 * n);
                for (int i = 0; i < n; i++) Unit(w, 24 + 9 * i); Masts(w, shore ? 14 : 20, 24 + 9 * n); if (!wet) w = With(w, dry: true);
                void Feed() { for (int i = 0; i < n; i++) if (i >= thin) w.Plants[i].Coal = w.Plants[i].Spec.Capacity; else if (w.Tick % every == 0 && w.Plants[i].Coal < 24) w.Plants[i].Coal++; }
                Go(w, 24_000, Feed); int turns = 0, last = w.Cities[0].SuppliedKw; long kw = 0, at = 0; // was binnen einer Sekunde hin und her geht, sieht man als einen Wechsel
                Go(w, 12_000, () => { Feed(); kw += w.Cities[0].SuppliedKw; if (w.Cities[0].SuppliedKw != last) { if (w.Tick - at > World.TicksPerSecond) turns++; at = w.Tick; last = w.Cities[0].SuppliedKw; } });
                return (turns, kw / 12_000);
            }
            var (wet, dry) = (Run(true), Run(false));
            Check($"Wenig Kohle, wenig Wasser: das Licht bleibt ruhig ({n} Kraftwerke an {(shore ? "einer Uferpumpe" : "zwei Brunnen")}, {thin} mit wenig Kohle)", wet.Turns <= dry.Turns + 10, $"{wet.Turns} Wechsel bei {wet.Kw} kW, ohne Wasserpflicht {dry.Turns} bei {dry.Kw} kW");
        }
    }

    /// <summary>Dieselbe Welt, und alle Kraftwerke laufen ohne Wasser oder brauchen welches.</summary>
    static World With(World w, bool dry)
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!.AsObject(); json["Wet"] = !dry;
        foreach (var p in json["Plants"]!.AsArray()) { p!["Dry"] = dry; p["WaterKw"] = 0; }
        w = SaveGame.Read(json.ToJsonString()); w.Money = 1_000_000_000; return w;
    }

    /// <summary>Wer mehr Leistung kauft, hat deshalb nicht einen Augenblick lang zu wenig Wasser. Reicht es wirklich nicht, steht es nach dem nächsten Einteilen da.</summary>
    static void Bought(Checker Check)
    {
        var w = Map(150_000); Well(w); Draw(w, (22, Top), (40, Top)); var p = Unit(w, 24, EntityKind.Plant); Masts(w, 20, 45); Burn(w, 4_001);
        bool full = p.WaterKw == w.MaxKwOf(p.Kind), lack = false;
        for (int i = 0; i < 2; i++) { w.TryBuy(Upgrade.Plant1); lack |= p.WaterKw < w.MaxKwOf(p.Kind); Go(w, WaterRules.Hold + 7, () => { Full(w); lack |= p.Limit is PlantLimit.LittleWater or PlantLimit.NoWater; }); }
        while (w.TryBuy(Upgrade.Plant1)) { }
        Burn(w, 2 * WaterRules.Hold);
        Check("Upgrade: das Kraftwerk meldet danach nicht kurz zu wenig Wasser, und dauerhaft nur, wenn die Pumpe wirklich nicht reicht", full && !lack && p.WaterKw == 20_000 && w.WaterLackOf(p) == WaterLack.Pumps, $"voll {full}, gemeldet {lack}, am Ende {p.WaterKw} kW {p.Limit}");
    }

    /// <summary>Wer beim Weggehen stillsteht, nimmt den anderen an derselben Leitung danach nichts weg.</summary>
    static void Leaving(Checker Check)
    {
        foreach (var (cable, late) in new[] { (false, false), (true, false), (true, true) })
        {
            var w = With(ExportTests.Mined(10), dry: false); var all = w.Plants.ToArray(); int y = all[0].Ports[0].Y;
            var ends = all.Select(p => (L: p.Ports.Min(q => q.X), R: p.Ports.Max(q => q.X))).ToArray();
            for (int i = 0; i < 2; i++)
            {
                int x = ends[i].R + 1, top = y - (OilRules.PortsAt(EntityKind.WellPump, x, y, Dir.East)[0].Y == y ? 0 : 1);
                Put<WaterPump>(w, EntityKind.WellPump, x, top); Draw(w, (x + 2, y), (ends[i + 1].L - 1, y)); w.TryPlace(EntityKind.Pole, x + 1, top + 2, Dir.East); w.TryPlace(EntityKind.Pole, x - 1, y + 4, Dir.East);
            }
            w.Step(); bool joined = all.Select(p => p.Ports[0].Net).Distinct().Count() == 1 && w.WaterPumps.All(p => p.Feeder != null);
            if (cable) w.Remove(all[2].X + 1, all[2].Y - 1); var (lastX, lastY, lastDir) = (all[2].X, all[2].Y, all[2].Dir); if (late) w.Remove(lastX, lastY); foreach (var m in w.Miners.Where(m => m.X > (cable ? 50 : 25)).ToList()) w.Remove(m.X, m.Y);
            w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); Go(w, 2 * World.DayTicks + 1_200);
            long before = w.Earned; Go(w, World.DayTicks); double here = (w.Earned - before) * 60.0 * World.TicksPerSecond / World.DayTicks;
            if (late) { joined &= w.TryPlace(EntityKind.Plant2, lastX, lastY, lastDir); w.Step(); } // gerade erst gebaut, noch ohne Kabel, und gleich los
            w = RegionTests.Travel(w, RegionTests.FreePlace(w)); Go(w, 2_400); long away = w.Regions.IncomePerMinute;
            Check($"Weggehen: Kraftwerke ohne {(cable ? "Kabel" : "Kohle")}{(late ? ", eben erst gebaut," : "")} nehmen den laufenden kein Wasser weg", joined && here > 50 && away >= here * 0.95, $"verbunden {joined}, hier {here:0} $/min, danach {away}");
        }
    }

    /// <summary>Ein Solarfeld dazu darf das Wachstum nicht bremsen. Reichen Kohle und Wasser je für zwei Drittel, sind es zusammen auch zwei Drittel.</summary>
    static void WithSun(Checker Check)
    {
        int Grown(bool sun, out int most)
        {
            var w = With(ExportTests.Mined(5, 100, 100), dry: false); foreach (var c in w.Cities) c.SetSteps(3);
            foreach (var p in w.Plants) if (WaterTests.Offer(w, p.Ports[0]) is { } pump) WaterTests.Mast(w, pump);
            if (sun) { Learn(w, Tech.SmokeFilters, Tech.Solar); RegionTests.SunTile(w, 95, 30); Wire(w, 103, 34, 105, 34); Wire(w, 105, 34, 105, 25); Wire(w, 86, 25, 105, 25); }
            Go(w, 10 * World.DayTicks); most = w.Cities.Sum(c => c.MaxSteps); return w.Cities.Sum(c => c.Steps);
        }
        int without = Grown(false, out int all), with = Grown(true, out _);
        Check("Mit Sonne im Netz zählen knappe Kohle und knappes Wasser nicht doppelt", without > all * 8 / 10 && with > without * 8 / 10, $"{with} Stockwerke mit Solarfeld, {without} ohne, von {all}");
    }

    /// <summary>Mehr Öfen, als der Strom trägt: Die Öfen werden langsamer, das Wasser bleibt.</summary>
    static void Overload(Checker Check)
    {
        foreach (bool own in new[] { false, true })
        {
            var (w, us) = Plantation(EntityKind.Plant, 1, 24, own); Burn(w, 24_000); int load = us.Sum(p => p.LoadKw);
            Check($"Anlauf: zu viele Öfen bremsen nur die Öfen{(own ? ", Pumpe am eigenen Mast" : "")}", load > 19_000 && w.WaterPumps[0].Power == 100 && w.Factories.All(o => o.Power is > 40 and < 100), $"{load} kW, Öfen {w.Factories[0].Power} %, Pumpe {w.WaterPumps[0].Power} %, Bedarf {w.FactoryNeedKw}");
        }
    }

    /// <summary>Zwei getrennte Stromnetze an einer Leitung: Das Wasser darf nicht zwischen ihnen hin und her gehen.</summary>
    static void TwoGrids(Checker Check)
    {
        foreach (int every in new[] { 0, 30, 60 })
        {
            var w = Map(60_000, small: 2_000); Well(w); Draw(w, (22, Top), (90, Top)); var big = Unit(w, 50); var small = Unit(w, 75, EntityKind.Plant, wired: false);
            Wire(w, 78, Top + 7, 156, Top + 7); Wire(w, 156, Top + 7, 156, 76); Wire(w, 145, 76, 156, 76); Wire(w, 145, 66, 145, 76); Wire(w, 145, 66, 147, 66);
            for (int x = 20; x < 46; x += 6) Put<Pole>(w, EntityKind.Pole, x, Top + 2); for (int y = Top + 2; y < Bus - 2; y += 6) Put<Pole>(w, EntityKind.Pole, 47, y); Put<Pole>(w, EntityKind.Pole, 47, Bus - 1); Wire(w, 48, Bus, 58, Bus);
            void Feed() { big.Coal = big.Spec.Capacity; if (every == 0) small.Coal = small.Spec.Capacity; else if (w.Tick % every == 0 && small.Coal < 24) small.Coal++; }
            Go(w, 6_000, Feed); int turns = 0, dark = 0, last = small.WaterKw;
            Go(w, 18_000, () => { Feed(); if (small.WaterKw != last) { turns++; last = small.WaterKw; } if (w.Cities[1].SuppliedKw < w.Cities[1].DemandKw) dark++; });
            Check($"Zwei Stromnetze an einer Leitung bleiben ruhig{(every == 0 ? "" : $", ein Stück Kohle alle {every} Ticks")}", turns <= 2 && dark == 0 && big.WaterKw > 16_000, $"{turns} Wechsel, {dark / 20} s dunkel, {Show(w)}");
        }
    }

    static void LabsOnly(Checker Check)
    {
        foreach (var (pump, mast, want) in new[] { (false, false, PlantLimit.NoWater), (true, false, PlantLimit.LittleWater), (true, true, PlantLimit.None) })
        {
            var w = Map(20_000); w.LabsFree = true; var p = Put<Plant>(w, EntityKind.Plant, 50, 20); Put<Pole>(w, EntityKind.Pole, 54, 21);
            for (int i = 0; i < 5; i++) { Put<Lab>(w, EntityKind.Lab, 56 + 4 * i, 23); w.TryPlace(EntityKind.Pole, 58 + 5 * i, 21, Dir.East); }
            if (pump)
            {
                var at = p.Ports.First(q => q.Side == Dir.South); Draw(w, (at.X, at.Y + 1), (at.X, at.Y + 3), (at.X - 9, at.Y + 3)); Put<WaterPump>(w, EntityKind.WellPump, at.X - 11, at.Y + 2);
                if (mast) { int x = 54; while (x > at.X - 11) { x -= 5; for (int y = 18; y > 10; y--) if (w.TryPlace(EntityKind.Pole, x, y, Dir.East)) break; } for (int y = 18; y <= at.Y + 4; y += 4) w.TryPlace(EntityKind.Pole, at.X - 12, y, Dir.East); }
            }
            Burn(w, 4_000); if (mast && w.WaterPumps[0].Feeder == null) throw new Exception("Pumpe ohne Mast");
            Check($"Nur Labore am Kraftwerk, {(!pump ? "keine Pumpe" : mast ? "Pumpe" : "Pumpe ohne Mast")}: die Meldung stimmt", p.Limit == want, $"{p.Limit}, {p.LoadKw} kW");
        }
    }

    /// <summary>Steht noch keine Pumpe, ist das Wasser im Anschluss trotzdem im Spielstand.</summary>
    static void Reload(Checker Check)
    {
        var w = Map(20_000); var p = Put<Plant>(w, EntityKind.Plant, 50, 20); var u = WaterTests.Offer(w, p.Ports[0])!; Burn(w, 2_000);
        var (x, y, d) = (u.X, u.Y, u.Dir); w.Remove(x, y); w.Step(); long had = p.Ports[0].Net.Grams; var v = SaveGame.Read(SaveGame.Write(w)); bool same = had > 0 && v.Plants[0].Ports[0].Net.Grams == had;
        foreach (var z in new[] { w, v }) Put<WaterPump>(z, EntityKind.WellPump, x, y, d);
        for (int t = 0; t < 2_000; t++) { w.Step(); v.Step(); same &= w.Checksum() == v.Checksum(); }
        Check("Wasser: auch ohne Pumpe steht es im Spielstand", same, $"{had} g, geladen {v.Plants[0].Ports[0].Net.Grams} g");
    }

    static void Prices(Checker Check)
    {
        var w = Map(20_000); int Need(EntityKind k, int x) { w.TryPlace(k, x, k == EntityKind.ShorePump ? 15 : 50, Dir.East); return w.NeedKw(w.At(x, k == EntityKind.ShorePump ? 15 : 50)!); }
        long shore = w.CostOf(EntityKind.ShorePump), station = w.CostOf(EntityKind.Booster);
        Check("Wasser: Preise und Stromverbrauch wie beschrieben", shore == 60 && station == 80 && Need(EntityKind.WellPump, 40) == 20 && Need(EntityKind.ShorePump, 11) == 100 && Need(EntityKind.Booster, 50) == 100, $"{shore} $, {station} $");
        int first = World.PlantBaseKw / PowerRules.MinesPerPlant - PowerRules.MinerKw - WaterRules.WellKw;
        Check("Wasser: Eine Mine reicht für sich, ihre Pumpe und die Startstadt", first >= 3 * PowerRules.HouseKw, $"{first} kW");
    }

    /// <summary>Sehr große Leitung: Einteilen darf kein Ruckeln machen.</summary>
    static void Huge(Checker Check)
    {
        var map = new MapData(480, 200, 1, Biomes.Meadow) { Start = (4, 194) }; for (int y = 0; y < 200; y++) for (int x = 0; x < 12; x++) map.Cells[y * 480 + x] = Terrain.Water;
        var w = new World(480, 200, 1, map, [City.Square(460, 185, CityPlans.Of(0, 1))]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, Wet = true }; w.Learn(Tech.Waterworks);
        for (int r = 0; r < 8; r++)
        {
            int y = 5 + 22 * r; Put<WaterPump>(w, EntityKind.ShorePump, 11, y - 1); Draw(w, (13, y), (60, y)); for (int b = 0; b < 3; b++) { int x = 61 + 100 * b; Put<Booster>(w, EntityKind.Booster, x, y - 1); Draw(w, (x + 2, y), (x + 99, y)); }
            for (int i = 0; i < 9; i++) { var p = Put<Plant>(w, EntityKind.Plant2, 70 + 32 * i, y + 6); var at = p.Ports.First(q => q.Side == Dir.North); Draw(w, (at.X, at.Y - 1), (at.X, y)); }
            if (r > 0) Draw(w, (355, y), (355, y - 22)); // hinten hängt alles zusammen
        }
        Burn(w, 200); var took = new double[400]; var clock = new System.Diagnostics.Stopwatch();
        for (int t = 0; t < took.Length; t++) { Full(w); clock.Restart(); w.Step(); took[t] = clock.Elapsed.TotalMilliseconds; }
        double worst = took.OrderDescending().ElementAt(3); // neu eingeteilt wird alle zwei Sekunden, das wäre zehnmal langsam. Einmal hakt auch der Rechner selbst
        w.TryPlace(EntityKind.Pipe, 30, 4, Dir.East); double build = 0; for (int t = 0; t < 41; t++) { clock.Restart(); w.Step(); build = Math.Max(build, clock.Elapsed.TotalMilliseconds); }
        Check("Wasser: eine riesige Leitung rechnet sich schnell genug", worst < 50 && build < 120, $"{w.Pipes.Count} Rohre, {w.Plants.Count} Kraftwerke, {w.Boosters.Count} Druckstationen: höchstens {worst:0.0} ms je Tick, nach einem Umbau {build:0.0} ms");
        // Ein geplantes Rohr daneben: Jetzt geht die Vorschau in jedem Bild durch die ganze Leitung
        (w.Player.X, w.Player.Y) = (200.5, 14.5); bool plan = w.Do(CommandType.Plan, 200, 3, EntityKind.Pipe) != 0 && w.Do(CommandType.Plan, 200, 4, EntityKind.Pipe, Dir.South, PipeRules.Drawn) != 0 && w.Orders.Count == 2; bool free = true;
        for (int t = 0; t < 40; t++) { clock.Restart(); free &= w.PipeClash(200, 5, Dir.South, PipeRules.Drawn) == null; took[t] = clock.Elapsed.TotalMilliseconds; }
        double look = took.Take(40).Order().ElementAt(20); Check("Wasser: auch beim Ziehen an eine riesige Leitung hakt nichts", plan && free && look < 8, $"{look:0.0} ms je Blick");
    }
}
