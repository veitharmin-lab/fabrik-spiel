using Fabrik.Sim;

/// <summary>Dieselben Befehle ergeben dasselbe Spiel, Tick für Tick.</summary>
static class ReplayTests
{
    const int Ticks = 20 * 150;

    /// <summary>Ein wilder Spieler: läuft, baut, reißt ab und kauft ohne Plan, aber immer gleich beim selben Seed.</summary>
    internal static void Act(World w, Random r)
    {
        int x = (int)w.Player.X + r.Next(-14, 15), y = (int)w.Player.Y + r.Next(-10, 11);
        EntityKind[] kinds = [EntityKind.Belt, EntityKind.Belt, EntityKind.Belt, EntityKind.Splitter, EntityKind.Crossing, EntityKind.Miner, EntityKind.Miner, EntityKind.Miner, EntityKind.Plant, EntityKind.Cable, EntityKind.Pole, EntityKind.Mill, EntityKind.Plant2];
        if (w.Knows(Tech.Wind)) kinds = [.. kinds, .. WorksSpec.All.Select(s => s.Kind), EntityKind.Turbine, EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery, EntityKind.Battery];
        if (w.Knows(Tech.Solar))
        {
            kinds = [.. kinds, EntityKind.Module, EntityKind.Module, EntityKind.CrystalModule, EntityKind.Inverter, EntityKind.Inverter, EntityKind.SandStore, EntityKind.Mirror, EntityKind.SunTower];
            if (r.Next(12) == 0) { var k = r.Next(4) switch { 0 => EntityKind.Mirror, 1 => EntityKind.CrystalModule, _ => EntityKind.Module }; w.Do(CommandType.PlanArea, x, y, k, c: Math.Clamp(y + r.Next(-8, 9), 0, w.Height - 1) * w.Width + Math.Clamp(x + r.Next(-10, 11), 0, w.Width - 1)); return; }
        }
        if (w.Wet) kinds = [.. kinds, .. WaterRules.Machines, EntityKind.WellPump, EntityKind.Pipe];
        if (w.Wet && w.Knows(Tech.Purification)) kinds = [.. kinds, EntityKind.Plant3, EntityKind.Plant3, EntityKind.Purifier];
        if (w.Knows(Tech.Oil) || w.Wet)
        {
            if (w.Knows(Tech.Oil)) kinds = [.. kinds, .. OilRules.Machines, EntityKind.Pump, EntityKind.OilPlant, EntityKind.Pipe];
            if (r.Next(5) == 0) // ein Rohr ziehen
            {
                var d = (Dir)r.Next(4); bool go = w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d) == 1;
                for (int i = r.Next(2, 12); i > 0 && go; i--) { if (r.Next(5) == 0) d = (Dir)r.Next(4); x += d.Dx(); y += d.Dy(); go = w.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, r.Next(3) == 0 ? 1 : 2) == 1; }
                return;
            }
        }
        if (w.Realm.Top != null) kinds = [.. kinds, EntityKind.Freight, EntityKind.Freight];
        switch (r.Next(14))
        {
            case 0: w.Do(CommandType.Walk, r.Next(-1, 2), r.Next(-1, 2)); break;
            case 1: w.Do(CommandType.Mine, x, y); break;
            case 2: w.Do(CommandType.StopMining); break;
            case 3: if ((x + y) % 24 == 0) w.Do(CommandType.RemoveArea, x, y, c: Math.Clamp(y + 2, 0, w.Height - 1) * w.Width + Math.Clamp(x + 3, 0, w.Width - 1)); else w.Do(CommandType.Remove, x, y); break; // selten ein ganzer Bereich
            case 4: w.Do(CommandType.Cancel, x, y); break;
            case 5: w.Do(CommandType.SendHelpers, x * Command.Fine + 345, y * Command.Fine + 678); break;
            case 6: w.Do(CommandType.BuyUpgrade, r.Next(World.UpgradeCount)); break;
            case 7: w.Do(CommandType.BuyHelper); w.Do(CommandType.SetBar, r.Next(World.BarSlots), kind: kinds[r.Next(kinds.Length)]); break;
            case 8: if (w.Plants.Count > 0) { var p = w.Plants[r.Next(w.Plants.Count)]; w.Do(CommandType.Shovel, p.X, p.Y); } break;
            case 9: w.Do(CommandType.SaveBlueprint, Math.Max(0, (y - 4) * w.Width + x - 5), Math.Min(w.Height * w.Width - 1, (y + 4) * w.Width + x + 5)); break;
            case 10: w.Do(CommandType.PlaceBlueprint, x - 5, y - 4, dir: (Dir)r.Next(4), c: r.Next(w.Blueprints.Count + 1)); if (r.Next(5) == 0) w.Do(CommandType.DeleteBlueprint, c: 0); break;
            default: w.Do(CommandType.Plan, x, y, kinds[r.Next(kinds.Length)], (Dir)r.Next(4)); break;
        }
    }

    /// <summary>Eine kleine laufende Fabrik mit Leitung zur Stadt, ab 5 mit Wasserpumpe, damit auch ohne Geschick etwas geschieht.</summary>
    static World Start(int seed)
    {
        var w = new World(64, 40, seed) { Money = 200_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true, Wet = seed > 4 };
        if (seed % 4 == 0) // Erz steht nur mit einer Karte im Spielstand, deshalb dieselbe Wiese noch einmal als Karte
        {
            var plain = w; w = new World(64, 40, seed, new MapData(64, 40, seed, Biomes.Meadow) { Start = (plain.StartX, plain.StartY) }, [City.Square(plain.City.X, plain.City.Y, plain.City.Plan)]) { Money = 200_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true, Wet = plain.Wet };
            for (int cy = 0; cy < w.Height; cy++) for (int cx = 0; cx < w.Width; cx++) if (plain.HasCoal(cx, cy)) w.PutCoal(cx, cy, 1);
        }
        int x = w.StartX - 5, y = w.StartY - 1;
        w.TryPlace(EntityKind.Miner, x - 2, y - 1, Dir.East);
        w.TryPlace(EntityKind.Belt, x, y, Dir.East);
        w.TryPlace(EntityKind.Pole, x, y - 2, Dir.East);
        w.TryPlace(EntityKind.Plant, x + 1, y - 2, Dir.East);
        for (int cx = x + 4; cx < w.City.X; cx++) w.TryPlace(EntityKind.Cable, cx, y - 1, Dir.East);
        for (int cy = y; cy <= w.City.Y + 2; cy++) w.TryPlace(EntityKind.Cable, w.City.X - 1, cy, Dir.South);
        w.Plants[0].Coal = 6;
        if (w.Wet) WaterTests.Offer(w, w.Plants[0].Ports[0]);
        if (seed % 4 != 0) return w;
        for (var t = Tech.Blasting; t <= Tech.Crystals; t++) w.Learn(t); // jede vierte mit Öl, Wind, Sonne, Kraftwerk 3 und allem, was dazugehört
        w.Learn(Tech.Waterworks); w.Learn(Tech.Purification);
        for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine); w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery, EntityKind.Module, EntityKind.Module, EntityKind.CrystalModule, EntityKind.Mirror }) w.GivePieces(k, 5);
        w.PutOre(ItemType.IronOre, x - 8, y - 7, 5); w.PutOre(ItemType.CopperOre, x + 2, y + 5, 3); w.PutOre(ItemType.Lithium, x + 10, y - 6, 4); w.PutOre(ItemType.Quartz, x - 14, y + 3, 4); w.PutOre(ItemType.Oil, x + 7, y + 4, 5);
        Somewhere(w, EntityKind.Pump);
        if (w.Wet) { Third(w); Somewhere(w, EntityKind.Booster); }
        return w;
    }

    static void Somewhere(World w, EntityKind k) { for (int y = 2; y < w.Height - 4; y++) for (int x = 2; x < w.Width - 4; x++) if (w.Fits(k, x, y) && w.TryPlace(k, x, y, Dir.East)) return; }
    /// <summary>Kraftwerk 3, die Aufbereitung vor seinem Anschluss und eine Pumpe dahinter, wo zuerst Platz ist.</summary>
    static void Third(World w)
    {
        for (int y = 2; y < w.Height - 12; y++)
            for (int x = 2; x < w.Width - 6; x++)
            {
                if (!w.Fits(EntityKind.Plant3, x, y)) continue;
                var port = OilRules.PortsAt(EntityKind.Plant3, x, y, Dir.East).First(p => p.Side == Dir.South); var at = OilRules.PortsAt(EntityKind.Purifier, 0, 0, Dir.North)[1];
                int px = port.X - at.X, py = port.Y + 1 - at.Y;
                if (!w.Fits(EntityKind.Purifier, px, py) || !w.TryPlace(EntityKind.Purifier, px, py, Dir.North)) continue;
                if (WaterTests.Offer(w, w.Boosters[^1].In) == null) { w.Remove(px, py); continue; }
                w.TryPlace(EntityKind.Plant3, x, y, Dir.East); return;
            }
    }

    static List<ulong> Replay(World w, List<Command> log)
    {
        var sums = new List<ulong>();
        int next = 0;
        for (int t = 0; t < Ticks; t++)
        {
            while (next < log.Count && log[next].Tick == w.Tick) w.Do(log[next++]);
            w.Step();
            if (t % 20 == 0) sums.Add(w.Checksum());
        }
        return sums;
    }

    static (string What, int Count)[] Standing(World w) =>
    [
        ("Bänder", w.Belts.Count), ("Minen", w.Miners.Count), ("Mühlen", w.Mills.Count), ("Kraftwerke 1", Plants(w, EntityKind.Plant)), ("Kraftwerke 2", Plants(w, EntityKind.Plant2)), ("Kraftwerke 3", Plants(w, EntityKind.Plant3)),
        ("Wasserpumpen", w.WaterPumps.Count), ("Druckstationen", w.Boosters.Count(b => !b.Cleans)), ("Aufbereitungen", w.Boosters.Count(b => b.Cleans)), ("Ölpumpen", w.Pumps.Count), ("Ölkraftwerke", w.Burners.Count),
        ("Fabriken", w.Factories.Count), ("Windräder", w.Turbines.Count), ("Batterien", w.Batteries.Count), ("Module", w.Modules.Count), ("Solarbauten", w.Inverters.Count + w.SandStores.Count + w.SunTowers.Count),
        ("Spiegel", w.Mirrors.Count), ("Bots", w.Helpers.Count),
    ];
    static int Plants(World w, EntityKind k) => w.Plants.Count(p => p.Kind == k);

    public static void Run(Action<string, bool, string> check)
    {
        var most = new Dictionary<string, int>();
        foreach (int seed in new[] { 1, 2, 3, 4, 5, 28 }) // 5 und 28 mit Wasser
        {
            var w = Start(seed); w.Log = new(); int start = Standing(w).Sum(s => s.Count);
            var r = new Random(seed);
            var sums = new List<ulong>();
            for (int t = 0; t < Ticks; t++)
            {
                if (r.Next(4) == 0) Act(w, r);
                w.Step();
                if (t % 20 == 0) foreach (var (what, n) in Standing(w)) most[what] = Math.Max(most.GetValueOrDefault(what), n);
                if (t % 20 == 0) sums.Add(w.Checksum());
            }
            var again = Replay(Start(seed), w.Log);
            int first = Enumerable.Range(0, sums.Count).FirstOrDefault(i => sums[i] != again[i], -1);
            string info = $"{w.Log.Count} Befehle, {string.Join(", ", Standing(w).Where(s => s.Count > 0).Select(s => $"{s.Count} {s.What}"))}";
            check($"Dieselben Befehle, dasselbe Spiel (Karte {seed})", first < 0, first < 0 ? info : $"auseinander ab Sekunde {first}");
            int stands = Standing(w).Sum(s => s.Count);
            check("Dabei ist auch wirklich etwas passiert", stands > start + 10 && w.Helpers.Count > 0 && w.CoalMined > MillRules.CoalToUnlock, $"{start} Dinge am Anfang, {stands} am Ende, {w.CoalMined - MillRules.CoalToUnlock} kg Kohle");

            // Ein einziger anderer Befehl muss auffallen
            var other = new List<Command>(w.Log);
            int at = other.FindIndex(c => c.Type == CommandType.Walk && (c.A != 0 || c.B != 0));
            other[at] = other[at] with { A = -other[at].A, B = -other[at].B };
            check("Ein anderer Befehl ändert den Prüfwert", !Replay(Start(seed), other).SequenceEqual(sums), "");
        }

        // Was auf einer einzelnen Karte steht, hängt am Zufall und verschiebt sich mit jedem neuen Gebäude. Zusammen muss alles vorkommen
        var never = most.Where(m => m.Value == 0).Select(m => m.Key).ToList();
        check("Auf allen Karten zusammen kam alles einmal vor", never.Count == 0, never.Count == 0 ? "höchstens " + string.Join(", ", most.Select(m => $"{m.Value} {m.Key}")) : "nie: " + string.Join(", ", never));

        // Laden mitten im Spiel: Beide laufen danach genau gleich weiter, auch die Bots bleiben bei ihrer Arbeit
        int compared = 0, apart = 0;
        foreach (int seed in Enumerable.Range(11, 12))
        {
            var w = Start(seed);
            var r = new Random(seed);
            for (int round = 0; round < 8; round++)
            {
                for (int t = 300 + r.Next(400); t > 0; t--) { if (r.Next(4) == 0) Act(w, r); w.Step(); }
                var loaded = SaveGame.Read(SaveGame.Write(w));
                (loaded.Player.MoveX, loaded.Player.MoveY, loaded.Player.MineTarget, loaded.Player.MineProgress) = (w.Player.MoveX, w.Player.MoveY, w.Player.MineTarget, w.Player.MineProgress); // Tasten gehören nicht in den Spielstand
                compared++;
                for (int t = 0; t < 200; t++) { w.Step(); loaded.Step(); if (w.Checksum() != loaded.Checksum()) { apart++; break; } }
            }
        }
        check("Geladenes Spiel läuft genauso weiter", apart == 0, $"{compared} Vergleiche, {apart} auseinander");
    }
}
