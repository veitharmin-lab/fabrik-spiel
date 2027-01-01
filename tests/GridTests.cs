using System.Collections.Concurrent;
using Fabrik.Sim;

/// <summary>
/// Teil "netz": viele kleine Zufallsnetze mit Schleifen, Doppelleitungen, geschlossenen Ringen, Masten, Verträgen, Laboren, Forschung, Abriss und Laden mitten im Betrieb.
/// Nach jedem Schritt wird jedes Kabelfeld nachgerechnet. Ein zweites Argument schreibt alle Ergebnisse in eine Datei, zum Vergleich mit einer anderen Fassung.
/// Teil "netzwind" dasselbe mit Windrädern und Batterien dazwischen, auch in Ketten und Seite an Seite.
/// Teil "netzsonne" dazu Module, Wechselrichter, Sandspeicher und Sonnentürme, zu jeder Uhrzeit.
/// Teil "netzexport" dazu ein Umspannwerk, das unterschiedlich viel haben will, jedes zweite Netz mit Wind.
/// </summary>
static class GridTests
{
    public static void Run(int count, Action<string, bool, string> check, string? dump = null, bool windy = false, bool export = false, bool sunny = false)
    {
        var bad = new ConcurrentBag<(int seed, string text)>(); var lines = new string[count];
        long sent = 0, full = 0, solved = 0, narrow = 0, rings = 0, loaded = 0, labs = 0, charging = 0, helping = 0;
        Parallel.For(0, count, seed =>
        {
            var log = new List<string>();
            try { Play(seed, log, t => bad.Add((seed, t)), ref solved, ref narrow, ref rings, ref loaded, ref labs, ref charging, ref helping, windy || sunny || export && seed % 2 == 1, export, ref sent, ref full, sunny || export && seed % 4 == 3); }
            catch (Exception e) { bad.Add((seed, "Absturz " + e)); }
            lines[seed] = string.Join("\n", log);
        });
        if (dump != null) File.WriteAllLines(dump, lines);
        foreach (var g in bad.GroupBy(b => b.text.Split(':')[0])) Console.WriteLine($"       {g.Count()}x, Netze {string.Join(" ", g.Select(b => b.seed).Order().Take(12))}: {g.OrderBy(b => b.seed).First().text}");
        check(sunny ? "Zufallsnetze mit Sonne, Sand und Wind: Strom stimmt in jedem Feld" : export ? "Zufallsnetze mit Umspannwerk: Strom stimmt in jedem Feld" : windy ? "Zufallsnetze mit Wind und Batterien: Strom stimmt in jedem Feld" : "Zufallsnetze: Strom stimmt in jedem Feld", bad.IsEmpty, $"{count} Netze, {solved} Schritte, {narrow} mit vollem Kabel, {rings} mit geschlossenem Ring, {loaded} mal geladen, {labs} mit laufendem Labor, {(windy ? $"{charging} mal geladen, {helping} mal half eine Batterie aus, " : "")}{(export ? $"{sent} mal ging etwas hinaus, davon {full} mal genug, " : "")}{bad.Count} Fehler");
    }

    static void Play(int seed, List<string> log, Action<string> bad, ref long solved, ref long narrow, ref long rings, ref long loaded, ref long labs, ref long charging, ref long helping, bool windy, bool export, ref long sent, ref long enough, bool sunny)
    {
        var r = new Random(seed);
        int towns = 1 + r.Next(3);
        var plan = CityPlans.Of(0, 1) with { GoalKw = 100_000 };
        var map = new MapData(56, 40, seed, Biomes.Meadow) { Start = (28, 36) };
        for (int i = 0; i < map.Cells.Length; i++) map.Cells[i] = r.Next(3) == 0 ? Terrain.Coal : Terrain.Meadow;
        var w = new World(56, 40, seed, map, Enumerable.Range(0, towns).Select(i => City.Square(8 + i * 16, 16, plan)).ToList()) { Money = long.MaxValue / 4, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = seed % 4 != 0 };
        w.WaysMemory = (seed % 3) switch { 0 => w.WaysMemory, 1 => 1, _ => 5_000 }; // in zwei von drei Netzen ist der Zettel mit den gemerkten Wegen ständig voll
        for (int i = r.Next(5); i > 0; i--) w.TryBuy(Upgrade.CableCapacity);
        w.Boost(r.Next(4));
        for (int i = 2 + r.Next(6); i > 0; i--) Plant();
        for (int i = r.Next(7); i > 0; i--) // Minen mit Mast in Reichweite, sie nehmen sich ihren Strom zuerst
        {
            int x = r.Next(54), y = r.Next(38);
            w.TryPlace(EntityKind.Miner, x, y, Dir.East); w.TryPlace(EntityKind.Miner, x, y + 3, Dir.East); w.TryPlace(EntityKind.Pole, x + r.Next(2), y + 2, Dir.East);
        }
        for (int i = r.Next(5); i > 0; i--) Lab();
        if (windy)
        {
            w.Learn(Tech.Wind); w.Learn(Tech.Batteries); w.GivePieces(EntityKind.Turbine, 999); w.GivePieces(EntityKind.Turbine2, 999); w.GivePieces(EntityKind.Battery, 999);
            for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
            if (sunny) { w.Learn(Tech.Solar); w.Learn(Tech.SunTower); w.Learn(Tech.Crystals); foreach (var k in new[] { EntityKind.Module, EntityKind.CrystalModule, EntityKind.Mirror }) w.GivePieces(k, 9999); }
            for (int i = 2 + r.Next(9); i > 0; i--) Hub();
            w.JumpTo(r.Next(2_000_000));
        }
        if (export) Station();
        for (int i = 6 + r.Next(14); i > 0; i--) Wire();
        for (int turn = 0; turn < 24; turn++)
        {
            for (int i = r.Next(4); i > 0; i--)
                switch (r.Next(6))
                {
                    case 0: Wire(); break;
                    case 1: Plant(); break;
                    case 2: if (w.Plants.Count > 0 && r.Next(2) == 0) { var p = w.Plants[r.Next(w.Plants.Count)]; w.Remove(p.X, p.Y); } break;
                    default: if (w.Cables.Count > 0) { var c = w.Cables[r.Next(w.Cables.Count)]; w.Remove(c.X, c.Y); } break;
                }
            if (windy)
            {
                if (r.Next(3) == 0) Hub();
                if (r.Next(5) == 0 && w.Turbines.Count > 0) { var t = w.Turbines[r.Next(w.Turbines.Count)]; w.Remove(t.X, t.Y); }
                if (r.Next(8) == 0 && w.Batteries.Count > 0) { var b = w.Batteries[r.Next(w.Batteries.Count)]; w.Remove(b.X, b.Y); }
                if (sunny && r.Next(5) == 0 && w.Inverters.Count > 0) { var v = w.Inverters[r.Next(w.Inverters.Count)]; w.Remove(v.X, v.Y); }
                if (sunny && r.Next(5) == 0 && w.Modules.Count > 0) { var m = w.Modules[r.Next(w.Modules.Count)]; w.Remove(m.X, m.Y); }
                if (sunny && r.Next(8) == 0 && w.SandStores.Count > 0) { var s = w.SandStores[r.Next(w.SandStores.Count)]; w.Remove(s.X, s.Y); }
                foreach (var b in w.Stores) if (r.Next(2) == 0) b.Stored = r.Next(3) switch { 0 => 0, 1 => b.Capacity, _ => r.NextInt64(b.Capacity) };
                if (r.Next(2) == 0) w.JumpTo(r.Next(2_000_000));
            }
            if (w.LabsFree && r.Next(3) == 0) { Lab(); w.Do(CommandType.SetLabs, r.Next(4) % 3); }
            if (w.LabsFree && r.Next(12) == 0) w.Learn((Tech)r.Next(ResearchTree.All.Length));
            if (r.Next(3) == 0) foreach (var c in w.Cities) c.SetSteps(1 + r.Next(c.MaxSteps));
            if (r.Next(4) == 0) { var c = w.Cities[r.Next(w.Cities.Count)]; c.Offered = true; c.Contract = r.Next(3) == 0 ? null : new Contract { Kw = 5_000 * (1 + r.Next(5)), Price = 900, SignedAt = w.Tick }; }
            if (export) { if (r.Next(8) == 0 && w.Station is { } s) { w.Remove(s.X, s.Y); foreach (var t in w.Towers.ToArray()) w.Remove(t.X, t.Y); } if (w.Station == null) Station(); if (r.Next(2) == 0) w.LoadExport(new(null, [], r.Next(4) == 0 ? 0 : r.Next(90) * 1000 + r.Next(3), true, [0, 0, 0, 0, -2])); }
            Touch();
            foreach (var p in w.Plants) { p.Coal = r.Next(3) == 0 ? 0 : r.Next(p.Spec.Capacity + 1); p.Dust = 0; p.Fire = r.Next(6) == 0 ? 0 : r.Next(200_000); p.Steam = 1 + r.Next(Fabrik.Sim.Plant.FullSteam); p.Hungry = false; p.Cold = 0; p.Selling = false; p.FeedsLabs = p.Stock >= p.Spec.Capacity * 3 / 4 + 2; }
            if (w.LabKw > 0 && w.LabMode == LabMode.Rest && SaveGame.Read(SaveGame.Write(w)) is var with && SaveGame.Read(SaveGame.Write(w)) is var without)
            {   // Labore am Rest dürfen Fabrik, Verträgen und Städten nichts wegnehmen
                without.Do(CommandType.SetLabs, (int)LabMode.Off); with.Step(); without.Step();
                if (Cities(with) != Cities(without)) { bad($"Labore nehmen anderen Strom weg: Schritt {turn}, mit {Cities(with)}, ohne {Cities(without)}"); return; }
            }
            if (w.ChargeKw > 0)
            {   // Laden darf auch keinem etwas nehmen
                foreach (var b in w.Stores) b.Stored = b.Capacity / 100 * 98;
                string json = SaveGame.Write(w); World roomy = SaveGame.Read(json), full = SaveGame.Read(json);
                foreach (var b in roomy.Stores) b.Room = true;
                foreach (var b in full.Stores) b.Room = false;
                roomy.Step(); full.Step();
                if (Cities(roomy) != Cities(full) || full.ChargeKw > 0) { bad($"Laden nimmt anderen Strom weg: Schritt {turn}, mit {Cities(roomy)}, ohne {Cities(full)}, lädt noch {full.ChargeKw} in {string.Join(" ", full.Stores.Where(b => b.ChargeKw > 0).Select(b => $"{b.Kind} {b.Level:F3} {b.Room}"))}"); return; }
            }
            if (w.ExportKw > 0)
            {   // Auch die Fernleitung nimmt nur, was übrig ist
                string json = SaveGame.Write(w); World some = SaveGame.Read(json), none = SaveGame.Read(json);
                none.LoadExport(new(null, [], 0, true, [0, 0, 0, 0, -2]));
                some.Step(); none.Step();
                if (Cities(some) != Cities(none)) { bad($"Export nimmt anderen Strom weg: Schritt {turn}, mit {Cities(some)}, ohne {Cities(none)}"); return; }
            }
            World? twin = null;
            if (turn % 6 == 5) { for (int i = r.Next(60); i >= 0; i--) w.Step(); twin = SaveGame.Read(SaveGame.Write(w)); twin.ForgetWays = true; twin.Step(); Interlocked.Increment(ref loaded); }
            w.Step(); Interlocked.Increment(ref solved);
            if (twin != null)
            {
                for (int i = 0; i < 40 && Sum(twin) == Sum(w); i++) { twin.Step(); w.Step(); }
                if (Sum(twin) != Sum(w) || twin.Checksum() != w.Checksum()) bad($"Nach dem Laden anders: Schritt {turn}, weiter {Sum(w)}, geladen {Sum(twin)} {Apart(w, twin)}");
            }
            if (Wrong(w, out bool ring, out bool strained) is { } text) { bad($"{text}, Schritt {turn}"); return; }
            if (w.ExportKw > 0) { Interlocked.Increment(ref sent); if (w.ExportFull) Interlocked.Increment(ref enough); }
            if (w.LabKw > 0) Interlocked.Increment(ref labs);
            if (w.ChargeKw > 0) Interlocked.Increment(ref charging);
            if (w.BatteryKw + w.SandKw > 0) Interlocked.Increment(ref helping);
            if (ring) Interlocked.Increment(ref rings);
            if (strained) Interlocked.Increment(ref narrow);
            log.Add($"{seed} {turn} {Sum(w)}");
        }

        // Der Vertrag oben kam am Spiel vorbei, deshalb muss das Netz von Hand neu gerechnet werden
        void Touch()
        {
            for (int x = 0; x < 56; x++) if (w.TryPlace(EntityKind.Cable, x, 0, Dir.East)) { w.Remove(x, 0); return; }
        }
        void Station() // mit einem Mast, der bis zum Rand reicht, manchmal gleich neben einem Kraftwerk
        {
            for (int k = 0; k < 40; k++)
            {
                int x = r.Next(51), y = r.Next(35); var dir = (Dir)r.Next(4);
                if (r.Next(2) == 0 && w.Plants.Count > 0) { var p = w.Plants[r.Next(w.Plants.Count)]; (x, y) = p.Dir switch { Dir.East => (p.X + p.Size, p.Y - 1), Dir.West => (p.X - 5, p.Y - 1), Dir.South => (p.X - 1, p.Y + p.Size), _ => (p.X - 1, p.Y - 5) }; }
                int tx = x + 2 + dir.Dx() * 5, ty = y + 2 + dir.Dy() * 5;
                if (!Free(x, y, 5) || w.Towers.Count == 0 && !Free(tx, ty, 2)) continue;
                w.LoadExport(new([x, y, (int)dir], w.Towers.Count == 0 ? [[tx, ty]] : [], w.ExportWantKw, true, [0, 0, 0, 0, -2]));
                return;
            }
            bool Free(int x, int y, int size) { for (int i = 0; i < size * size; i++) if (!w.InBounds(x + i % size, y + i / size) || w.Top(x + i % size, y + i / size) != null) return false; return true; }
        }
        void Lab() // mit Mast, meist gleich neben einem Kraftwerk
        {
            var (x, y) = w.Plants.Count > 0 && r.Next(4) > 0 ? (w.Plants[r.Next(w.Plants.Count)].X + r.Next(-5, 8), w.Plants[^1].Y + r.Next(-5, 8)) : (r.Next(52), r.Next(36));
            w.TryPlace(EntityKind.Lab, x, y, Dir.East); w.TryPlace(EntityKind.Pole, x - 1, y + r.Next(3), Dir.East);
        }
        void Plant()
        {
            for (int k = 0; k < 20; k++) if (w.TryPlace(r.Next(2) == 0 ? EntityKind.Plant : EntityKind.Plant2, r.Next(52), r.Next(36), (Dir)r.Next(4))) return;
        }
        void Hub() // Windrad oder Batterie, oft Seite an Seite mit etwas anderem
        {
            var kind = r.Next(5) switch { < 2 => EntityKind.Battery, 2 => EntityKind.Turbine2, _ => EntityKind.Turbine };
            if (sunny && r.Next(4) > 0) kind = r.Next(6) switch { < 3 => EntityKind.Inverter, < 5 => EntityKind.SandStore, _ => EntityKind.SunTower };
            var near = Hubs(w).Concat<Entity>(w.SunTowers).Concat(w.Plants).Concat(w.Cities).ToList();
            for (int k = 0; k < 20; k++)
            {
                int size = World.SizeOf(kind), x = r.Next(52), y = r.Next(36);
                if (r.Next(2) == 0) { var e = near[r.Next(near.Count)]; int edge = e.Size + size; (x, y) = r.Next(4) switch { 0 => (e.X + e.Size, e.Y + r.Next(edge) - size + 1), 1 => (e.X - size, e.Y + r.Next(edge) - size + 1), 2 => (e.X + r.Next(edge) - size + 1, e.Y + e.Size), _ => (e.X + r.Next(edge) - size + 1, e.Y - size) }; }
                if (!w.TryPlace(kind, x, y, Dir.East)) continue;
                if (kind == EntityKind.Inverter) for (int i = 0; i < 9; i++) if (r.Next(4) > 0) w.TryPlace(r.Next(3) == 0 ? EntityKind.CrystalModule : EntityKind.Module, x - 3 + 3 * (i % 3), y - 3 + 3 * (i / 3), Dir.East);
                if (kind == EntityKind.SunTower) { w.TryPlace(EntityKind.Pole, x - 1, y - 1, Dir.East); w.TryPlace(EntityKind.SandStore, x + 4, y + r.Next(-2, 4), Dir.East); foreach (var (mx, my) in w.AreaSpots(EntityKind.Mirror, x - r.Next(8), y - 8, x + r.Next(9), y - 4)) w.TryPlace(EntityKind.Mirror, mx, my, Dir.East); }
                return;
            }
        }
        // Zufälliger Weg zwischen Kraftwerken, Städten und vorhandenen Kabeln, oft zweimal nebeneinander oder zurück zu sich selbst
        void Wire()
        {
            (int x, int y) from = Spot(), to = Spot();
            int x = from.x, y = from.y; bool first = r.Next(2) == 0;
            for (int k = 0; k < 90 && (x, y) != to; k++)
            {
                w.TryPlace(EntityKind.Cable, x, y, Dir.East);
                if (r.Next(12) == 0) first = !first;
                if (first && x != to.x || y == to.y) x += Math.Sign(to.x - x); else y += Math.Sign(to.y - y);
            }
            w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            if (r.Next(4) == 0) { int a = r.Next(48), b = r.Next(32), s = 1 + r.Next(6); for (int i = 0; i <= s; i++) foreach (var (cx, cy) in new[] { (a + i, b), (a + i, b + s), (a, b + i), (a + s, b + i) }) w.TryPlace(EntityKind.Cable, cx, cy, Dir.East); }
        }
        (int, int) Spot()
        {
            if (export && w.Station is { } g && r.Next(4) == 0)
            {
                int i = r.Next(5); var d = (Dir)r.Next(4); if (d == g.Dir) d = d.Next();
                return d switch { Dir.East => (g.X + 5, g.Y + i), Dir.West => (g.X - 1, g.Y + i), Dir.South => (g.X + i, g.Y + 5), _ => (g.X + i, g.Y - 1) };
            }
            if (windy && r.Next(2) == 0 && Hubs(w).Length > 0)
            {
                var hubs = Hubs(w); var h = hubs[r.Next(hubs.Length)]; int i = r.Next(h.Size);
                return r.Next(4) switch { 0 => (h.X + h.Size, h.Y + i), 1 => (h.X - 1, h.Y + i), 2 => (h.X + i, h.Y + h.Size), _ => (h.X + i, h.Y - 1) };
            }
            int kind = r.Next(5);
            if (kind < 2 && w.Plants.Count > 0) { var p = w.Plants[r.Next(w.Plants.Count)]; int i = r.Next(p.Size); return p.Dir switch { Dir.East => (p.X + p.Size, p.Y + i), Dir.West => (p.X - 1, p.Y + i), Dir.South => (p.X + i, p.Y + p.Size), _ => (p.X + i, p.Y - 1) }; }
            if (kind < 4) { var c = w.Cities[r.Next(w.Cities.Count)]; var s = c.Layout.Sockets[r.Next(c.Layout.Sockets.Count)]; return (c.X + s.X + s.Dir.Dx(), c.Y + s.Y + s.Dir.Dy()); }
            if (w.Poles.Count > 0 && r.Next(2) == 0) { var p = w.Poles[r.Next(w.Poles.Count)]; return (p.X + 1, p.Y); }
            return (r.Next(56), r.Next(40));
        }
    }

    /// <summary>
    /// Ein dichtes Gitter aus Kabeln, in dem jedes Feld eine Kreuzung ist, wie bei jemandem, der alles mit allem verbindet. Früher dauerte eine Rechnung dort
    /// eine halbe Sekunde, weil jeder Weg jedes Mal neu gesucht wurde. Gemerkte Wege dürfen nichts am Ergebnis ändern, auch nicht nach einem Umbau
    /// und auch nicht, wenn der Zettel dafür voll ist und wiederverwendet wird.
    /// </summary>
    public static void Dense(Action<string, bool, string> check)
    {
        World Build()
        {
            var map = new MapData(64, 48, 1, Biomes.Meadow) { Start = (32, 44) };
            for (int i = 0; i < map.Cells.Length; i++) map.Cells[i] = Terrain.Meadow;
            var plan = CityPlans.Of(0, 1) with { GoalKw = 100_000 };
            var w = new World(64, 48, 1, map, [.. Enumerable.Range(0, 3).Select(i => City.Square(8 + i * 18, 20, plan))]) { Money = long.MaxValue / 4, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
            for (int i = 0; i < 12; i++) w.TryPlace(EntityKind.Plant, 3 + i % 6 * 10, i < 6 ? 4 : 38, i < 6 ? Dir.South : Dir.North);
            for (int y = 0; y < 48; y++) for (int x = 0; x < 64; x++) if (x % 3 == 0 || y % 3 == 0) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
            return w;
        }
        Remembered(check, "Dichtes Kabelgitter", Build, 700);

        // Dasselbe mit allem außer Kohle. Räder und Speicher stehen mitten im Gitter, der Strom geht durch sie hindurch
        World Mixed()
        {
            var w = LullTests.Build(new(1, 8, 2, 2, 16, 0, 0, "", 2), 6);
            WindTests.Learn(w, Tech.Blasting, Tech.Oil);
            foreach (int y in new[] { 34, 44, 84 }) { WindTests.Put<Burner>(w, EntityKind.OilPlant, 90, y); WindTests.Put<OilTank>(w, EntityKind.Tank, 88, y + 1); }
            for (int y = 1; y < 100; y++) for (int x = 58; x < 118; x++) if (x % 4 == 0 || y % 4 == 0) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            return w;
        }
        Remembered(check, "Dichtes Gitter mit Sonne, Wind, Speichern und Öl", Mixed, 4_697); // so fallen neuer Wind und neues Öl in jeden Tag ab dem zweiten
    }

    /// <summary>Dreimal dieselbe Fabrik, mit gemerkten Wegen, ohne und mit zu kleinem Zettel, sechs Tage lang mit Umbauten und wechselnder Last.</summary>
    /// <param name="later">um so viele Ticks verschiebt sich die Uhrzeit von Tag zu Tag</param>
    static void Remembered(Action<string, bool, string> check, string name, Func<World> build, int later)
    {
        World w = build(), plain = build(), tight = build(); plain.ForgetWays = true; tight.WaysMemory = 60_000; // Platz für etwa zehn Suchen
        string? odd = null; int steps = 0; HashSet<EntityKind> gave = [], loaded = [];
        // Mit Uhr, denn an einem falsch gemerkten Weg dreht sich Distribute endlos: Es bekommt immer wieder denselben vollen Weg. Sonst dauert es eine Sekunde
        var run = Task.Run(Compare);
        if (Task.WaitAny([run], TimeSpan.FromMinutes(3)) < 0) odd = $"hängt nach {steps} Schritten, wahrscheinlich kommt ein falscher Weg aus dem Zettel";
        else if (run.Exception is { } e) odd = "Absturz " + e.InnerException;
        // Jede Art von Quelle muss einmal geliefert und jede Art von Speicher einmal geladen haben, sonst prüfte es zu wenig
        string idle = odd != null ? "" : string.Join(", ", Sources(w).Select(s => s.Kind).Distinct().Where(k => !gave.Contains(k)).Select(k => $"{k}").Concat(w.Stores.Where(s => !loaded.Contains(s.Kind)).Select(s => $"Laden von {s.Kind}").Distinct()));
        check($"{name}: Gemerkte Wege ändern nichts am Strom", odd == null && w.SuppliedKw > 0 && idle == "", odd ?? $"{steps} Schritte, {w.Cables.Count} Kabel, {w.SuppliedKw} kW{(idle == "" ? "" : ", kam nicht vor: " + idle)}");
        if (odd != null) return;
        check($"{name}: Die meisten Wege sind schon bekannt", w.WaysSearched * 5 < w.WaysAsked, $"{w.WaysSearched} von {w.WaysAsked} gesucht");
        check($"{name}: Auch der volle Zettel kam vor", w.WaysSearched < tight.WaysSearched, $"{tight.WaysSearched} statt {w.WaysSearched} gesucht");

        void Compare()
        {
            for (int day = 0; day < 6 && odd == null; day++)
            {
                foreach (var one in new[] { w, plain, tight })
                {
                    foreach (var p in one.Plants) { p.Coal = p.Spec.Capacity * (1 + (p.X + day) % 3) / 3; p.Fire = 200_000; p.Steam = Fabrik.Sim.Plant.FullSteam; }
                    foreach (var b in one.Stores) b.Stored = b.Capacity * ((b.X + day) % 3) / 3;
                    foreach (var b in one.Burners) b.Net.Put(Fluid.Crude, 1_000_000);
                    foreach (var c in one.Cities) c.SetSteps(Math.Max(1, c.MaxSteps - (c.X + day) % 4));
                    one.JumpTo(day * World.DayTicks + day * later); // jedes Mal eine andere Uhrzeit
                    if (day % 2 == 1 && one.Cables.Count > 40) { var cut = one.Cables[(day * 397) % one.Cables.Count]; one.Remove(cut.X, cut.Y); }
                }
                for (int i = 0; i < 25 && odd == null; i++, steps++)
                {
                    w.Step(); plain.Step(); tight.Step();
                    foreach (var s in Sources(w)) if (s.LoadKw > 0) gave.Add(s.Kind);
                    foreach (var s in w.Stores) if (s.ChargeKw > 0) loaded.Add(s.Kind);
                    foreach (var one in new[] { w, tight })
                        if (one.Checksum() != plain.Checksum() || !one.Cables.Select(c => (c.LoadKw, c.State)).SequenceEqual(plain.Cables.Select(c => (c.LoadKw, c.State)))) odd ??= $"Tag {day}, Schritt {i}{(one == tight ? ", voller Zettel" : "")}: {Sum(one)} statt {Sum(plain)} {Apart(one, plain)}";
                }
            }
        }
    }

    static string Apart(World a, World b)
    {
        string x = SaveGame.Write(a), y = SaveGame.Write(b); int at = x.Zip(y).TakeWhile(p => p.First == p.Second).Count(), from = Math.Max(0, at - 80);
        return $"{x[from..Math.Min(x.Length, at + 40)]} <> {y[from..Math.Min(y.Length, at + 40)]}";
    }
    static Source[] Hubs(World w) => [.. w.Turbines, .. w.Batteries, .. w.Inverters, .. w.SandStores];
    static Source[] Sources(World w) => [.. w.Plants, .. Hubs(w), .. w.Burners];
    static string Cities(World w) => $"fabrik={w.FactoryKw} staedte={string.Join("/", w.Cities.Select(c => $"{c.SuppliedKw}+{c.Contract?.SuppliedKw}+{c.ReserveKw}"))}";
    static string Sum(World w) => $"labor={w.LabKw} stadt={string.Join("/", w.Cities.Select(c => c.SuppliedKw + (c.Contract?.SuppliedKw ?? 0)))} von={w.DemandKw} fabrik={w.FactoryKw} last={w.Plants.Sum(p => p.LoadKw)} verlust={w.LossKw} rest={string.Join("/", w.Cities.Select(c => c.ReserveKw))} verkauf={w.Plants.Sum(p => p.OutletKw)} grund={string.Join("", w.Plants.Select(p => (int)p.Limit))} tot={w.Cables.Count(c => c.State == CableState.Dead)} voll={w.Cables.Count(c => c.State == CableState.Strained)}" + (w.Turbines.Count + w.Batteries.Count == 0 ? "" : $" wind={w.WindKw} von {w.Turbines.Sum(t => t.AvailableKw)} verkauf={w.Turbines.Sum(t => t.OutletKw)} batterie={w.BatteryKw} laden={w.ChargeKw} vorrat={w.Stored}") + (w.Station == null ? "" : $" hinaus={w.ExportKw} von {w.ExportWantKw} moeglich={w.ExportOfferKw}");

    /// <summary>Rechnet jedes Kabelfeld nach, ohne die Rechnung des Spiels zu benutzen.</summary>
    static string? Wrong(World w, out bool ring, out bool strained)
    {
        ring = strained = false;
        // Unter Spannung: alles, was von einer Quelle aus über Kabel, Windräder und Batterien zu erreichen ist
        var hubs = Hubs(w); var sources = w.Plants.Concat(hubs).ToArray();
        var live = new HashSet<Entity>(); var queue = new Queue<Entity>();
        void Visit(int x, int y) { Entity? c = w.CableAt(x, y); c ??= w.At(x, y) as Source is { IsHub: true } hub ? hub : null; if (c != null && live.Add(c)) queue.Enqueue(c); }
        void Leave(Entity e, Dir d) { for (int i = 0; i < e.Size; i++) { var (x, y) = d switch { Dir.East => (e.X + e.Size, e.Y + i), Dir.West => (e.X - 1, e.Y + i), Dir.South => (e.X + i, e.Y + e.Size), _ => (e.X + i, e.Y - 1) }; Visit(x, y); } }
        foreach (var p in w.Plants.Where(p => p.AvailableKw > 0)) Leave(p, p.Dir);
        foreach (var h in hubs.Where(h => h.AvailableKw > 0)) if (live.Add(h)) queue.Enqueue(h);
        while (queue.TryDequeue(out var c)) for (var d = Dir.East; d <= Dir.North; d++) Leave(c, d);
        if (sources.Sum(p => p.LoadKw) != w.FactoryKw + w.SuppliedKw + w.LabKw + w.ChargeKw + w.ExportKw + w.LossKw || w.LossKw < 0) return $"Bilanz stimmt nicht: {Sum(w)}";
        if (w.LabKw < 0 || w.LabKw > w.LabNeedKw || w.Labs.Any(l => l.Power is < 0 or > 100)) return $"Labore bekommen das Falsche: {w.LabKw} von {w.LabNeedKw}";
        if (w.ExportKw < 0 || w.ExportKw > w.ExportWantKw && w.Tick % CityRules.DemandStep != 0 || w.ExportKw > 0 && w.Station == null) return $"Fernleitung bekommt das Falsche: {Sum(w)}";
        var fed = new Dictionary<Entity, long>();
        foreach (var c in w.Cables)
        {
            string at = $"Feld {c.X},{c.Y}, Zustand {c.State}, Last {c.LoadKw}, Fluss {string.Join("/", c.Flow)}";
            long sum = 0; int most = 0;
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int f = c.FlowTo(d); sum += f; most = Math.Max(most, Math.Abs(f));
                int nx = c.X + d.Dx(), ny = c.Y + d.Dy();
                if (f != 0 && !w.Links(c.X, c.Y, d)) return $"Strom fließt ins Leere: {at}";
                if (w.CableAt(nx, ny) is { } o) { if (o.FlowTo(d.Opposite()) != -f) return $"Nachbarfelder widersprechen sich: {at}"; }
                else if (f != 0 && w.At(nx, ny) is { } e)
                {
                    if (e is Plant && f > 0) return $"Strom fließt ins Kraftwerk: {at}";
                    if (e is City or Pole or GridStation && f < 0) return $"Strom kommt aus Stadt oder Mast: {at}";
                    if (e is GridStation g && g.Dir == d.Opposite()) return $"Strom fließt unter dem Portal hinein: {at}";
                    fed[e] = fed.GetValueOrDefault(e) + Math.Abs(f);
                }
            }
            if (sum != 0) return $"Es kommt nicht so viel heraus wie hinein: {at}";
            if (most > w.CableMaxKw) return $"Kabel überladen: {at}";
            if (most != c.LoadKw) return $"Last passt nicht zum Fluss: {at}";
            if (live.Contains(c) == (c.State == CableState.Dead)) return $"Spannung falsch angezeigt: {at}, erreichbar {live.Contains(c)}";
            strained |= c.State == CableState.Strained;
        }
        foreach (var p in w.Plants) if (fed.GetValueOrDefault(p) > p.LoadKw) return $"Aus dem Kraftwerk kommt mehr als seine Last: {p.X},{p.Y}";
        int MostOf(Source p) => p is Plant { Pushed: true } q ? Math.Max(q.AvailableKw, q.DealKw) : p.AvailableKw; // für einen Vertrag zählt der Druck nicht
        foreach (var p in sources) if (p.LoadKw < 0 || p.LoadKw > MostOf(p) || p.LoadKw + p.OutletKw > MostOf(p)) return $"Quelle überlastet: {p.Kind} {p.X},{p.Y} gibt {p.LoadKw} und {p.OutletKw} von {p.AvailableKw}";
        foreach (var b in w.Stores) if (b.ChargeKw < 0 || b.ChargeKw > b.TakeKw || b.ChargeKw > 0 && b.LoadKw > 0 || b.OutletKw > 0 || b.Stored < 0 || b.Stored > b.Capacity) return $"Speicher falsch: {b.X},{b.Y} lädt {b.ChargeKw}, gibt {b.LoadKw}, Vorrat {b.Stored}";
        if (w.Station is { } st && fed.GetValueOrDefault(st) is var into && (into > 0 && w.ExportKw == 0 || into < w.ExportKw && !Enumerable.Range(0, 25).Any(i => Enumerable.Range(0, 4).Any(d => w.At(st.X + i % 5 + ((Dir)d).Dx(), st.Y + i / 5 + ((Dir)d).Dy()) is Source)))) return $"Am Umspannwerk kommt etwas anderes an: {into}, {Sum(w)}";
        if (w.ChargeKw != w.Stores.Sum(b => b.ChargeKw)) return "Ladeleistung passt nicht zur Summe: " + Sum(w);
        foreach (var h in hubs)
        {   // Steht nichts direkt daneben, muss an den Kabeln genau herauskommen, was es gibt, und beim Laden hinein
            bool alone = h.Feeder == null; long outward = 0;
            for (var d = Dir.East; d <= Dir.North; d++)
                for (int i = 0; i < h.Size; i++)
                {
                    var (x, y) = d switch { Dir.East => (h.X + h.Size, h.Y + i), Dir.West => (h.X - 1, h.Y + i), Dir.South => (h.X + i, h.Y + h.Size), _ => (h.X + i, h.Y - 1) };
                    if (w.CableAt(x, y) is { } c) outward -= c.FlowTo(d.Opposite()); else if (w.At(x, y) is Source or City or GridStation) alone = false;
                }
            int charge = (h as Store)?.ChargeKw ?? 0;
            if (alone && (h is Store { LoadKw: 0 } st1 ? outward > -charge || outward < -st1.TakeKw : outward != h.LoadKw)) // ein letztes kW kann ganz im Kabel bleiben
                return $"Am {h.Kind} kommt nicht heraus, was es gibt: {h.X},{h.Y} heraus {outward}, gibt {h.LoadKw}, lädt {charge}";
        }
        if (w.Plants.Any(p => p.LoadKw > 0) && w.Cables.All(c => c.State != CableState.Strained) && w.Cables.Select(c => c.Line).Distinct().Count() == 1 && w.Poles.Count == 0 && sources.All(s => s.ReachesCity) && w.Turbines.Concat<Source>(w.Inverters).Any(t => t.LoadKw < t.AvailableKw)) return $"Kohle brennt, obwohl noch Wind da ist: {Sum(w)}";
        // Ein Ring, an dem nichts hängt: lauter Felder mit genau zwei Kabelnachbarn und sonst nichts
        foreach (var g in w.Cables.GroupBy(c => c.Line)) ring |= g.All(c => Enumerable.Range(0, 4).Count(d => c.Linked((Dir)d)) == 2 && Enumerable.Range(0, 4).Count(d => w.CableAt(c.X + ((Dir)d).Dx(), c.Y + ((Dir)d).Dy()) != null) == 2);
        return null;
    }
}
