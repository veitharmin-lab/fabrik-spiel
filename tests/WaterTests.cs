using Fabrik.Sim;
using static OilTests;
using static WindTests;

/// <summary>Teil "wasser": Pumpen, Druckstationen und Kohlekraftwerke, die Wasser brauchen. Entwurf, siehe docs/wasser.md.</summary>
static class WaterTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, [Placing, Cold, Blackout, Far, Shared, Mixing, Saves, Old, Books, Biomes3, c => Wild(c, 60), .. WaterShareTests.All, .. WaterGridTests.All]);

    /// <summary>Wiese mit einer Stadt rechts und einem See links oben.</summary>
    internal static World Lake(int goal = 200_000, int width = 200, int height = 60, bool wet = true, bool all = true)
    {
        var plan = CityPlans.Of(0, 1) with { StartKw = goal / 2, GoalKw = goal, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } };
        var map = new MapData(width, height, 1, Biomes.Meadow) { Start = (4, height - 6) };
        for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++) map.Cells[y * width + x] = Terrain.Water;
        var w = new World(width, height, 1, map, [City.Square(width - 12, height / 2 - 3, plan)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, Wet = wet };
        while (w.LevelOf(Upgrade.CableCapacity) < 8) w.TryBuy(Upgrade.CableCapacity);
        if (wet && all) w.Learn(Tech.Waterworks);
        return w;
    }
    /// <summary>Kraftwerk mit Kabel zur Stadt und einem Mast daneben.</summary>
    internal static Plant Station(World w, int x, int y, EntityKind k = EntityKind.Plant, bool coal = true)
    {
        var p = Put<Plant>(w, k, x, y); int size = World.SizeOf(k);
        if (coal) { p.Coal = p.Spec.Capacity; p.Endless = true; }
        Wire(w, x + size, y + 1, w.Width - 13, y + 1); Wire(w, w.Width - 13, y + 1, w.Width - 13, w.Height / 2);
        return p;
    }
    /// <summary>Setzt eine Grundwasserpumpe so hin, dass ihr Ausgang genau in diesen Anschluss führt.</summary>
    static WaterPump Beside(World w, Port to) => Offer(w, to) ?? throw new Exception("neben dem Anschluss ist kein Platz");
    internal static WaterPump? Offer(World w, Port to)
    {
        for (var d = Dir.East; d <= Dir.North; d++)
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    int x = to.X + dx, y = to.Y + dy; var port = OilRules.PortsAt(EntityKind.WellPump, x, y, d)[0];
                    if (port.Side == to.Side.Opposite() && port.X == to.X + to.Side.Dx() && port.Y == to.Y + to.Side.Dy() && w.Fits(EntityKind.WellPump, x, y)) return Put<WaterPump>(w, EntityKind.WellPump, x, y, d);
                }
        return null;
    }
    internal static void Mast(World w, Entity e) { for (int x = e.X - 2; x <= e.X + 3; x++) for (int y = e.Y - 2; y <= e.Y + 3; y++) if (w.At(x, y) == null && w.PipeAt(x, y) == null && w.TryPlace(EntityKind.Pole, x, y, Dir.East)) { if (w.Water(e)) return; w.Remove(x, y); } throw new Exception("kein Mast"); }
    /// <summary>Das mittlere Feld vor dem Stromausgang.</summary>
    internal static (int X, int Y) Exit(Plant p) { int s = World.SizeOf(p.Kind); return p.Dir switch { Dir.East => (p.X + s, p.Y + 1), Dir.West => (p.X - 1, p.Y + 1), Dir.South => (p.X + 1, p.Y + s), _ => (p.X + 1, p.Y - 1) }; }
    static bool Water(this World w, Entity e) { w.Step(); return e.Feeder != null; }

    // ---- Bauen ----

    static void Placing(Checker Check)
    {
        var w = Lake(all: false); string States() => string.Join(" ", WaterRules.Machines.Append(EntityKind.Pipe).Select(w.StateOf));
        Check("Wasser: Grundwasserpumpe und Rohr sind von Anfang an frei, die Uferpumpe steht grau daneben", States() == "Free Locked Hidden Hidden Free" && w.Do(CommandType.Plan, 11, 4, EntityKind.ShorePump) == 0, States());
        (w.LabsFree, w.Points) = (true, 150); Check("Wasser: eine der ersten Forschungen schaltet Uferpumpe und Druckstation frei", w.Do(CommandType.Research, (int)Tech.Waterworks) == 1 && States() == "Free Free Free Hidden Free", States());
        var dry = Lake(wet: false);
        Check("Wasser: auf Karten ohne Wasserregel sieht man nichts davon", WaterRules.Machines.Append(EntityKind.Pipe).All(k => dry.StateOf(k) == BuildState.Hidden) && !Station(dry, 40, 20).NeedsWater);
        Check("Wasser: die Uferpumpe steht halb im Wasser", w.Fits(EntityKind.ShorePump, 11, 4) && !w.Fits(EntityKind.ShorePump, 12, 4) && !w.Fits(EntityKind.ShorePump, 4, 4) && w.Fits(EntityKind.ShorePump, 11, 11));
        Check("Wasser: die Grundwasserpumpe nur auf Land", w.Fits(EntityKind.WellPump, 12, 4) && !w.Fits(EntityKind.WellPump, 11, 4));
        long money = w.Money; Check("Wasser: die erste Grundwasserpumpe ist umsonst", w.CostOf(EntityKind.WellPump) == 0);
        var a = Put<WaterPump>(w, EntityKind.WellPump, 20, 30); var b = Put<WaterPump>(w, EntityKind.WellPump, 24, 30);
        Check("Wasser: die zweite kostet", money - w.Money == 20 && w.CostOf(EntityKind.WellPump) == 24, $"{money - w.Money}, dann {w.CostOf(EntityKind.WellPump)}");
        w.Remove(a.X, a.Y); w.Remove(b.X, b.Y);
        Check("Wasser: Abreißen gibt alles zurück", w.Money == money, $"{w.Money - money}");
        string off = "";
        foreach (var k in new[] { EntityKind.Plant, EntityKind.Plant2 })
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                var v = Lake(); var p = Put<Plant>(v, k, 40, 20, d); var pump = Beside(v, p.Ports[0]);
                if (pump.Ports[0].Net != p.Ports[0].Net) off += $" {k} {d}";
                // Wo der Strom hinausgeht, liegt kein Anschluss im Weg
                var (ox, oy) = Exit(p); if (!v.TryPlace(EntityKind.Cable, ox, oy, Dir.East)) off += $" {k} {d} Kabel";
            }
        Check("Wasser: in allen Richtungen passt eine Pumpe direkt an den Anschluss", off == "", off);
    }

    // ---- Kaltstart, Stromausfall ----

    internal static int Until(World w, int most, Func<bool> ok) { for (int t = 0; t < most; t++) { if (ok()) return t; Refuel(w); w.Step(); } return -1; }
    /// <summary>Was ewig reicht, muss man auch nachfüllen.</summary>
    static void Refuel(World w) { foreach (var p in w.Plants) if (p.Endless) p.Coal = p.Spec.Capacity; }
    static void Burn(World w, int ticks) => Go(w, ticks, () => Refuel(w));

    static void Cold(Checker Check)
    {
        foreach (var k in new[] { EntityKind.Plant, EntityKind.Plant2 })
        {
            var w = Lake(); var p = Station(w, 40, 20, k); int full = w.MaxKwOf(k);
            Burn(w, 400); Check($"Wasser: {k} ohne Wasser liefert nichts und sagt, warum", p.LoadKw == 0 && p.Limit == PlantLimit.NoWater, $"{p.LoadKw} kW, {p.Limit}");
            var pump = Beside(w, p.Ports[0]); Burn(w, 1_200);
            int alone = p.LoadKw;
            Check($"Wasser: {k} mit Pumpe ohne Mast läuft mit einem Viertel Wasser", alone is > 4_000 and <= 5_000 && w.MaxKwOf(p) is > 4_500 and <= 5_000 && p.Limit == PlantLimit.LittleWater, $"{alone} kW, {p.Limit}");
            Mast(w, pump); int took = Until(w, 4_000, () => p.LoadKw >= Math.Min(full, 10_000) * 85 / 100);
            Check($"Wasser: {k} mit Strom für die Pumpe kommt von selbst hoch", took >= 0 && pump.Power == 100, $"nach {took / 20} s, {p.LoadKw} kW, Pumpe {pump.Power} %");
            if (k == EntityKind.Plant) { Burn(w, 1_200); Check("Wasser: eine Grundwasserpumpe reicht für Kraftwerk 1", p.LoadKw > 8_500 && w.MaxKwOf(p) == full, $"{p.LoadKw} kW"); }
        }
    }

    static void Blackout(Checker Check)
    {
        var w = Lake(); var p = Station(w, 40, 20); var pump = Beside(w, p.Ports[0]); Mast(w, pump); Burn(w, 3_000);
        int before = p.LoadKw; p.Endless = false; p.Coal = 0; Burn(w, 6_000);
        Check("Wasser: ohne Kohle steht alles", p.LoadKw == 0 && pump.Power == 0 && p.Limit == PlantLimit.NoCoal, $"{p.LoadKw} kW, Pumpe {pump.Power} %, {p.Limit}");
        p.Ports[0].Net.Take(p.Ports[0].Net.Grams); w.Step(); // und auch die Leitung ist leer
        p.Coal = p.Spec.Capacity; p.Endless = true; int took = Until(w, 6_000, () => p.LoadKw >= before);
        Check("Wasser: nach einem Stromausfall fährt es ohne Zutun wieder hoch", took >= 0 && before > 8_500, $"nach {took / 20} s");
        // Einzig das Wasser fehlt: Pumpe weg, Pumpe wieder da
        w.Remove(pump.X, pump.Y); Burn(w, 4_000); int none = p.LoadKw; pump = Beside(w, p.Ports[0]); took = Until(w, 6_000, () => p.LoadKw >= before);
        Check("Wasser: ohne Pumpe geht es aus, mit Pumpe wieder an", none == 0 && took >= 0, $"{none} kW, nach {took / 20} s");
    }

    // ---- Strecke ----

    static (World W, Plant P) Long(int cells, EntityKind k = EntityKind.Plant2, int booster = -1, bool mast = true)
    {
        var w = Lake(width: 420); var pump = Put<WaterPump>(w, EntityKind.ShorePump, 11, 4, Dir.East); var from = pump.Ports[0];
        int x = from.X + cells, y = from.Y; var spec = OilRules.PortsAt(k, 0, 0, Dir.North)[0]; // Anschluss nach links
        for (var d = Dir.East; d <= Dir.North; d++) if (OilRules.PortsAt(k, 0, 0, d)[0].Side == Dir.West) { spec = OilRules.PortsAt(k, 0, 0, d)[0]; var p = Put<Plant>(w, k, x + 1 - spec.X, y - spec.Y, d); p.Coal = p.Spec.Capacity; p.Endless = true; }
        if (booster > 0) { Draw(w, (from.X + 1, y), (from.X + booster, y)); var b = Put<Booster>(w, EntityKind.Booster, from.X + booster + 1, y - 1); Draw(w, (from.X + booster + 3, y), (x, y)); }
        else Draw(w, (from.X + 1, y), (x, y));
        var plant = w.Plants[0]; int size = World.SizeOf(k); var (ox, oy) = Exit(plant);
        Wire(w, ox, oy, ox, Math.Max(oy, y + 6)); Wire(w, ox, Math.Max(oy, y + 6), w.Width - 13, Math.Max(oy, y + 6)); Wire(w, w.Width - 13, Math.Max(oy, y + 6), w.Width - 13, w.Height / 2);
        return (w, plant);
    }

    static void Far(Checker Check)
    {
        Check("Wasser: bis 60 Felder voller Druck, danach je 10 Felder ein Zehntel weniger", WaterRules.PercentAfter(1) == 100 && WaterRules.PercentAfter(60) == 100 && WaterRules.PercentAfter(70) == 90 && WaterRules.PercentAfter(110) == 50 && WaterRules.PercentAfter(160) == 0 && WaterRules.PercentAfter(400) == 0);
        string got = "";
        foreach (var (cells, percent) in new[] { (10, 100), (60, 100), (85, 75), (110, 50), (150, 10), (200, 0) })
        {
            var (w, p) = Long(cells); foreach (var u in w.WaterPumps) u.Power = 100; Go(w, 3_000, () => { foreach (var u in w.WaterPumps) u.Power = 100; });
            int want = 30_000 * percent / 100; if (Math.Abs(w.MaxKwOf(p) - want) > 400) got += $" {cells} Felder: {w.MaxKwOf(p)} statt {want};";
        }
        Check("Wasser: so viel kommt am Kraftwerk auch an", got == "", got);
        {
            var (w, p) = Long(240, booster: 60); Go(w, 200); int count = w.PipeNets.Count;
            Go(w, 4_000, () => { foreach (var u in w.WaterPumps) u.Power = 100; foreach (var b in w.Boosters) b.Power = 100; });
            int one = w.MaxKwOf(p);
            var (v, q) = Long(120, booster: 58); Go(v, 4_000, () => { foreach (var u in v.WaterPumps) u.Power = 100; foreach (var b in v.Boosters) b.Power = 100; });
            Check("Wasser: hinter einer Druckstation beginnt die Strecke von vorn", v.MaxKwOf(q) == 30_000 && one == 0, $"120 Felder mit einer: {v.MaxKwOf(q)} kW, 240 mit einer: {one} kW");
            Go(v, 6_000, () => { foreach (var u in v.WaterPumps) u.Power = 100; foreach (var b in v.Boosters) b.Power = 0; var n = q.Ports[0].Net; n.Take(Math.Min(n.Grams, v.MaxKwOf(q) / WaterRules.PerGram)); });
            Check("Wasser: ohne Strom schafft die Druckstation ein Viertel", Math.Abs(v.Boosters[0].GramsPerSecond - 12_500) < 500, $"{v.Boosters[0].GramsPerSecond:0} g/s, Kraftwerk {v.MaxKwOf(q)} kW");
        }
    }

    // ---- Teilen ----

    static void Shared(Checker Check)
    {
        // Drei Kraftwerke 2 an einer Leitung brauchen 45 kg/s, eine Uferpumpe gibt 40
        var w = Lake(600_000); var pump = Put<WaterPump>(w, EntityKind.ShorePump, 11, 4, Dir.East); int y = pump.Ports[0].Y;
        Draw(w, (13, y), (80, y));
        for (int i = 0; i < 4; i++)
        {
            var p = Put<Plant>(w, EntityKind.Plant2, 20 + 10 * i, 20); p.Coal = p.Spec.Capacity; p.Endless = true; var at = p.Ports[0];
            Draw(w, (at.X, at.Y + 1), (at.X, at.Y + 3)); Draw(w, (at.X, at.Y + 3), (at.X + 6, at.Y + 3), (at.X + 6, y)); 
        }
        Go(w, 2_000, () => pump.Power = 100);
        Check("Wasser: alle vier hängen an einer Leitung", w.Plants.Select(p => p.Ports[0].Net).Distinct().Count() == 1);
        var got = w.Plants.Select(p => w.MaxKwOf(p)).ToArray();
        Check("Wasser: ohne Verbrauch sind alle bereit", got.All(k => k >= 25_000), string.Join(" ", got));
        // Der Verbrauch wird nachgestellt, damit keine Kabel mitreden
        for (int t = 0; t < 30_000; t++) { pump.Power = 100; foreach (var p in w.Plants) p.Ports[0].Net.Take(Math.Min(p.Ports[0].Net.Grams, w.MaxKwOf(p) / WaterRules.PerGram)); w.Step(); }
        got = w.Plants.Select(p => w.MaxKwOf(p)).ToArray();
        Check("Wasser: reicht es nicht, bekommt jeder gleich viel", got.Max() - got.Min() <= 1_600 && got.Sum() is > 94_000 and <= 101_000, string.Join(" ", got));
        // Zwei Uferpumpen, ein Rohr
        var q = Put<WaterPump>(w, EntityKind.ShorePump, 11, 7, Dir.East); Draw(w, (13, 8), (13, y));
        for (int i = 0; i < 2; i++) { var p = Put<Plant>(w, EntityKind.Plant2, 60 + 10 * i, 20); var at = p.Ports[0]; Draw(w, (at.X, at.Y + 1), (at.X, at.Y + 3)); Draw(w, (at.X, at.Y + 3), (at.X + 6, at.Y + 3), (at.X + 6, y)); }
        for (int t = 0; t < 30_000; t++) { pump.Power = q.Power = 100; foreach (var p in w.Plants) p.Ports[0].Net.Take(Math.Min(p.Ports[0].Net.Grams, w.MaxKwOf(p) / WaterRules.PerGram)); w.Step(); }
        got = w.Plants.Select(p => w.MaxKwOf(p)).ToArray();
        Check("Wasser: ein Rohr trägt höchstens 50 kg/s, auch bei zwei Uferpumpen", got.Sum() is > 94_000 and <= 101_000, $"{string.Join(" ", got)}, {w.Plants.Select(p => p.Ports[0].Net).Distinct().Count()} Leitung");
    }

    static void Mixing(Checker Check)
    {
        var w = Lake(); Learn(w, Tech.Blasting, Tech.Oil); w.PutOre(ItemType.Oil, 30, 30, 4);
        var oil = Put<Pump>(w, EntityKind.Pump, 30, 30); var water = Put<WaterPump>(w, EntityKind.WellPump, 30, 40);
        Draw(w, (oil.Ports[0].X + 1, oil.Ports[0].Y), (40, oil.Ports[0].Y)); Draw(w, (water.Ports[0].X + 1, water.Ports[0].Y), (40, water.Ports[0].Y)); Go(w, 400);
        Check("Wasser: im Ölrohr ist Öl, im Wasserrohr Wasser", oil.Ports[0].Net.Fluid == Fluid.Crude && water.Ports[0].Net.Fluid == Fluid.Water);
        bool joined = Draw(w, (40, oil.Ports[0].Y), (40, water.Ports[0].Y));
        Check("Wasser: Öl und Wasser lassen sich nicht verbinden", !joined && oil.Ports[0].Net != water.Ports[0].Net);
        Check("Wasser: eine Pumpe passt nicht an ein Ölrohr", w.Clash(EntityKind.Booster, 41, oil.Ports[0].Y - 1, Dir.East) is (_, _) c && (c.A == Fluid.Water || c.B == Fluid.Water));
        // Ein Tank füllte sich mit Wasser, half aber keinem Kraftwerk. Auch ein leerer Tank nimmt deshalb keins
        int wy = water.Ports[0].Y;
        Check("Wasser: ein Tank passt nicht an eine Wasserleitung", w.Fits(EntityKind.Tank, 36, wy + 1) && w.Clash(EntityKind.Tank, 36, wy + 1, Dir.East) is (_, Fluid.Water) or (Fluid.Water, _) && !w.TryPlace(EntityKind.Tank, 36, wy + 1, Dir.East));
        bool stands = w.TryPlace(EntityKind.Tank, 36, wy + 6, Dir.East); var tank = w.At(36, wy + 6) as OilTank;
        bool led = Draw(w, (36, wy), (36, wy + 5));
        Check("Wasser: eine Wasserleitung lässt sich nicht in einen leeren Tank ziehen", stands && !led && tank!.Node.Net.Fluid != Fluid.Water && tank.Node.Net != water.Ports[0].Net && tank.Node.Net.Grams == 0);
        var p = Put<Plant>(w, EntityKind.Plant, 60, 20); var at = p.Ports[0];
        Check("Wasser: ein Ölrohr passt nicht an das Kraftwerk", w.PipeClash(at.X, at.Y + 1, Dir.South, PipeRules.Single) == null);
    }

    // ---- Spielstand ----

    static World Mixed(int seed)
    {
        var w = Lake(120_000); w.HireForTest(1); var r = new Random(seed);
        var shore = Put<WaterPump>(w, EntityKind.ShorePump, 11, 4, Dir.East); int y = shore.Ports[0].Y; Draw(w, (13, y), (60, y)); Put<Booster>(w, EntityKind.Booster, 61, y - 1); Draw(w, (63, y), (150, y));
        for (int i = 0; i < 2; i++) { var p = Station(w, 70 + 30 * i, 14 + 8 * i, i == 0 ? EntityKind.Plant : EntityKind.Plant2, false); p.Coal = 12; var at = p.Ports[0]; Draw(w, (at.X, at.Y + 1), (at.X + 8, at.Y + 1), (at.X + 8, y)); }
        var lone = Station(w, 30, 40, EntityKind.Plant, false); lone.Coal = 12; Mast(w, Beside(w, lone.Ports[0]));
        return w;
    }

    static void Saves(Checker Check)
    {
        int apart = 0, tries = 0; string how = "";
        for (int seed = 1; seed <= 3; seed++)
        {
            var w = SaveGame.Read(SaveGame.Write(Mixed(seed))); var r = new Random(seed);
            for (int i = 0; i < 14; i++)
            {
                Go(w, 333 + r.Next(300), () => { if (w.Tick % 97 == 0) foreach (var p in w.Plants) if (r.Next(3) > 0 && p.Coal < 8) p.Coal += 3; }); tries++;
                if (i == 4) w.Boost(1);
                if (i == 6) w.Remove(w.WaterPumps[^1].X, w.WaterPumps[^1].Y);
                if (i == 7) Beside(w, w.Plants[^1].Ports[0]);
                if (i == 9) w.Remove(40, w.WaterPumps[0].Ports[0].Y);
                if (i == 10) Draw(w, (39, w.WaterPumps[0].Ports[0].Y), (41, w.WaterPumps[0].Ports[0].Y));
                var v = SaveGame.Read(SaveGame.Write(w));
                if (SaveGame.Write(v) != SaveGame.Write(w)) { apart++; how += $"\n {seed}/{i}: schon der Text ist anders"; continue; }
                for (int t = 0; t < 700; t++) { w.Step(); v.Step(); if (w.Checksum() != v.Checksum()) { apart++; how += $"\n {seed}/{i}: nach {t} Ticks"; break; } }
            }
        }
        Check("Wasser: ein geladenes Spiel läuft genauso weiter", apart == 0, $"{tries} Vergleiche, {apart} auseinander{how}");
        {
            var w = Mixed(1); Go(w, 900); string good = SaveGame.Write(w), took = "";
            bool Taken(Action<System.Text.Json.Nodes.JsonObject> spoil)
            {
                var json = System.Text.Json.Nodes.JsonNode.Parse(good)!; spoil(json.AsObject());
                try { Go(SaveGame.Read(json.ToJsonString()), 200); return true; } catch (InvalidDataException) { return false; }
            }
            if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Pumps"]![0]![0] = 1)) took += " ein Band als Pumpe,";
            if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Pumps"]![0]![1] = 5_000)) took += " Pumpe neben der Karte,";
            if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Boosters"]![0]![2] = 7)) took += " Druckstation nach Richtung 7,";
            if (Taken(o => o["Energies"]!["Oil"]!["Nets"]![0]![0] = 1)) took += " Öl in der Wasserleitung,";
            if (Taken(o => o["Plants"]![0]!["WaterKw"] = -5)) took += " weniger als kein Wasser,";
            Check("Wasser: beschädigte Spielstände werden abgelehnt", took == "", $"angenommen:{took}");
        }
    }

    /// <summary>Spielstände von früher: gleiche Leistung ohne Wasser, erst Neues braucht welches.</summary>
    static void Old(Checker Check)
    {
        foreach (string name in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "../../../spielstaende"), "*.json").Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(name), file = Path.GetFileName(name); var w = SaveGame.Read(text); var dry = SaveGame.Read(text); dry.Wet = false;
            foreach (var v in new[] { w, dry }) for (int i = v.Orders.Count - 1; i >= 0; i--) if (i < v.Orders.Count && v.Orders[i].Kind is EntityKind.Plant or EntityKind.Plant2) v.Do(CommandType.Cancel, v.Orders[i].X, v.Orders[i].Y); // erst Geplantes ist schon neu
            if (w.Plants.Count == 0) continue;
            bool none = w.Plants.All(p => !p.NeedsWater), same = true; long a = w.EnergySold, b = dry.EnergySold;
            for (int i = 0; i < 6_000; i++) { w.Step(); dry.Step(); same &= w.SuppliedKw == dry.SuppliedKw && w.Money == dry.Money; }
            var again = SaveGame.Read(SaveGame.Write(w));
            Check($"Wasser: {file} läuft ohne Wasser genauso weiter", none && same && again.Plants.All(p => !p.NeedsWater) && again.Wet == w.Wet, $"{w.Plants.Count} Kraftwerke, {(w.EnergySold - a) / 1000} gegen {(dry.EnergySold - b) / 1000}, Wasserregel {(w.Wet ? "an" : "aus")}");
        }
        // Ein Stand, den diese Version ohne Wasserregel schrieb, als wäre er von 0.13
        {
            var w = World.NewRegion(5, Biomes.Meadow, Difficulty.Normal); w.Money = 100_000;
            var p = PlantSomewhere(w); w.Step(); var json = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!.AsObject();
            json["Version"] = 2; json.Remove("Wet"); foreach (var q in json["Plants"]!.AsArray()) foreach (string f in new[] { "Dry", "WaterKw", "Thirst" }) q!.AsObject().Remove(f);
            var v = SaveGame.Read(json.ToJsonString()); var fresh = PlantSomewhere(v);
            Check("Wasser: in einer Region von 0.13 braucht erst ein neues Kraftwerk Wasser", v.Wet && !v.Plants[0].NeedsWater && fresh.NeedsWater && v.MaxKwOf(v.Plants[0]) == 10_000 && v.MaxKwOf(fresh) == 0);
        }
    }
    static Plant PlantSomewhere(World w)
    {
        for (int r = 2; r < 40; r++) for (int dx = -r; dx <= r; dx++) if (w.Fits(EntityKind.Plant, w.StartX + dx, w.StartY + r)) return Put<Plant>(w, EntityKind.Plant, w.StartX + dx, w.StartY + r);
        throw new Exception("kein Platz");
    }

    /// <summary>Kein Gramm verschwindet: gepumpt = getrunken + in den Leitungen + beim Umbau verloren.</summary>
    static void Books(Checker Check)
    {
        var w = Mixed(4); foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; }
        long start = w.PipeNets.Sum(n => n.Grams) + w.Spilled, pumped = 0, drunk = 0; bool under = false;
        for (int t = 0; t < 9_000; t++)
        {
            Refuel(w); w.Step(); foreach (var p in w.WaterPumps) pumped += p.Grams;
            under |= w.PipeNets.Any(n => n.Grams < 0 || n.Grams > n.Room);
        }
        drunk = w.WaterDrunk; long now = w.PipeNets.Sum(n => n.Grams) + w.Spilled;
        Check("Wasser: kein Gramm verschwindet", !under && start + pumped == now + drunk, $"{pumped / 1000} kg gepumpt, {drunk / 1000} kg verbraucht, {start + pumped - now - drunk} g fehlen");
        Check("Wasser: 10 MW brauchen 5 kg/s", w.ThirstOf(EntityKind.Plant) * 20 == 5_000 && w.ThirstOf(EntityKind.Plant2) * 20 == 15_000);
        w.Boost();
        Check("Wasser: mit jedem Upgrade im selben Verhältnis mehr, ein Rohr reicht auch dann für ein Kraftwerk 2", w.ThirstOf(EntityKind.Plant) * 20 == 15_000 && w.ThirstOf(EntityKind.Plant2) * 20 == 45_000 && w.ThirstOf(EntityKind.Plant2) <= WaterRules.PipeGrams);
    }

    // ---- Landschaften ----

    static void Biomes3(Checker Check)
    {
        foreach (var biome in new[] { Biomes.Meadow, Biomes.Desert, Biomes.Mountains })
        {
            int wells = 0, shores = 0, fields = 0; var far = new List<int>();
            for (int seed = 1; seed <= 6; seed++)
            {
                var w = World.NewRegion(seed, biome, Difficulty.Normal, true); int near = int.MaxValue; bool well = false;
                for (int y = 0; y < w.Height - 1; y++)
                    for (int x = 0; x < w.Width - 1; x++)
                    {
                        int d = Math.Abs(x - w.StartX) + Math.Abs(y - w.StartY);
                        if (d < 15 && !well) well = w.Fits(EntityKind.WellPump, x, y);
                        if (d < near && w.Fits(EntityKind.ShorePump, x, y)) near = d;
                    }
                fields++; if (well) wells++; if (near < int.MaxValue) { shores++; far.Add(near); }
            }
            far.Sort();
            Check($"Wasser: {biome.Name}: Grundwasser geht überall schon am Start", wells == fields, $"{wells} von {fields}; Ufer in {shores} von {fields}, Felder bis dahin: {string.Join(" ", far)}");
        }
    }

    // ---- Zufall ----

    static void Wild(Checker Check, int count)
    {
        string bad = ""; long boosted = 0, flown = 0; int mixed = 0;
        Parallel.For(0, count, seed =>
        {
            var w = Lake(80_000, 80, 50); w.Learn(Tech.Purification); w.HireForTest(1); var r = new Random(seed); if (seed % 3 == 0) { Learn(w, Tech.Blasting, Tech.Oil, Tech.Gas); w.PutOre(ItemType.Oil, 30, 30, 6); }
            var kinds = new[] { EntityKind.WellPump, EntityKind.ShorePump, EntityKind.Booster, EntityKind.Plant, EntityKind.Plant2, EntityKind.Pole, EntityKind.Purifier, EntityKind.Plant3, EntityKind.Tank, EntityKind.Pump, EntityKind.OilPlant };
            string? odd = null;
            var first = Station(w, 30, 14, seed % 2 == 0 ? EntityKind.Plant : EntityKind.Plant2); first.Coal = 20; first.Endless = false; Mast(w, Beside(w, first.Ports[0]));
            if (w.Knows(Tech.Oil)) { var oil = Put<Pump>(w, EntityKind.Pump, 31, 31); Draw(w, (oil.Ports[0].X + 1, oil.Ports[0].Y), (40, oil.Ports[0].Y)); }
            w = SaveGame.Read(SaveGame.Write(w)); // die gleichmäßige Stadt gibt es im Spielstand nicht
            for (int step = 0; step < 260 && odd == null; step++)
            {
                int x = r.Next(w.Width), y = r.Next(w.Height);
                switch (r.Next(8))
                {
                    case 0 or 1: w.Player.X = x; w.Player.Y = y; w.TryPlace(kinds[r.Next(kinds.Length)], x, y, (Dir)r.Next(4)); break;
                    case 2 or 3 or 4:
                        int tx = Math.Clamp(x + r.Next(-20, 21), 1, 78), ty = Math.Clamp(y + r.Next(-12, 13), 1, 48);
                        if (w.Plants.Count > 0 && r.Next(4) > 0) { var port = w.Plants[r.Next(w.Plants.Count)].Ports[0]; (tx, ty) = (port.X + port.Side.Dx(), port.Y + port.Side.Dy()); }
                        if (w.WaterPumps.Count > 0 && r.Next(4) > 0) { var port = w.WaterPumps[r.Next(w.WaterPumps.Count)].Ports[0]; (x, y) = (port.X + port.Side.Dx(), port.Y + port.Side.Dy()); }
                        if (w.InBounds(x, y)) Draw(w, (x, y), (tx, y), (tx, ty)); break;
                    case 5: w.Player.X = x; w.Player.Y = y; w.Remove(x, y); break;
                    default: foreach (var p in w.Plants) if (r.Next(2) == 0) p.Coal = p.Spec.Capacity; Go(w, r.Next(90)); break;
                }
                foreach (var n in w.PipeNets) if (n.Grams < 0 || n.Grams > n.Room || n.Grams > 0 && (n.Mask & PipeRules.Bit(n.Fluid)) == 0) odd = $"Leitung mit {n.Grams} g {n.Fluid}";
                foreach (var p in w.Plants) if (p.WaterKw < 0 || p.LoadKw > w.MaxKwOf(p.Kind)) odd = $"Kraftwerk {p.LoadKw} kW bei {p.WaterKw}";
                if (step % 40 == 39)
                {
                    var v = SaveGame.Read(SaveGame.Write(w)); var u = SaveGame.Read(SaveGame.Write(w)); var u2 = SaveGame.Read(SaveGame.Write(w));
                    for (int t = 0; t < 130 && odd == null; t++) { v.Step(); u.Step(); }
                    if (v.Checksum() != u.Checksum()) odd = "nicht gleich";
                    for (int t = 0; t < 130 && odd == null; t++) { w.Step(); u2.Step(); if (w.Checksum() != u2.Checksum()) odd = $"geladen läuft es anders (Schritt {step}, nach {t} Ticks: {FullGameTests.Difference(w, u2)})"; }
                }
            }
            Interlocked.Add(ref boosted, w.Boosters.Sum(b => b.Idle ? 0 : 1)); Interlocked.Add(ref flown, w.WaterDrunk); if (w.PipeNets.Any(n => n.Fluid == Fluid.Water && n.Grams > 0) && w.PipeNets.Any(n => n.Fluid == Fluid.Crude)) Interlocked.Increment(ref mixed);
            if (odd != null) lock (Gate) bad += $" {seed}: {odd};";
        });
        Check($"Wasser: {count} Zufallsnetze ohne Fehler", bad == "", bad == "" ? $"{flown / 1000} kg verbraucht, {boosted} Druckstationen, {mixed} Karten mit Öl und Wasser" : bad);
    }
    static readonly object Gate = new();
}
