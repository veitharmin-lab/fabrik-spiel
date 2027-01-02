using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>
/// Umfangreiche Prüfungen vor jeder Version, in Teilen, die gleichzeitig laufen dürfen:
/// "zufall" wilde Spieler auf echten Karten mit Buchhaltung in jedem Schritt, "robust" unsinnige Befehle und beschädigte Spielstände,
/// "gross" späte Fabriken und die größten Städte.
/// </summary>
static class ThoroughTests
{
    public static void Run(string part, int count, Action<string, bool, string> check)
    {
        if (part == "zufall") Wild(count, check);
        if (part == "robust") { Nonsense(check); Damaged(check); DamagedLand(check); }
        if (part == "gross") { Sockets(check); Large(check); }
        if (part == "park") foreach (int cities in new[] { 4, 10 }) Large(cities, check, 0, 20);
    }

    // ---- Buchhaltung ----

    /// <summary>Alles, was in dieser Region steht oder schon bezahlt ist.</summary>
    internal static long Worth(World w)
    {
        long worth = 0;
        foreach (var k in WorksSpec.All.Select(s => s.Kind).Concat([EntityKind.Miner, EntityKind.Mill, EntityKind.Plant, EntityKind.Plant2, EntityKind.Plant3, EntityKind.Lab, EntityKind.Freight, EntityKind.Inverter, EntityKind.SandStore, EntityKind.SunTower, EntityKind.GridStation, EntityKind.GridTower, .. WaterRules.Machines]))
        {
            int n = w.Orders.Count(o => o is { Type: OrderType.Build, Unpaid: false } && o.Kind == k) + k switch { EntityKind.Miner => w.Miners.Count, EntityKind.Mill => w.Mills.Count, EntityKind.Lab => w.Labs.Count, EntityKind.Freight => w.FreightYards.Count, EntityKind.Inverter => w.Inverters.Count, EntityKind.SandStore => w.SandStores.Count, EntityKind.SunTower => w.SunTowers.Count, EntityKind.GridStation => w.Station == null ? 0 : 1, EntityKind.GridTower => w.Towers.Count, EntityKind.Booster or EntityKind.Purifier => w.Boosters.Count(b => b.Kind == k), _ when WaterRules.IsPump(k) => w.WaterPumps.Count(p => p.Kind == k), _ => w.Plants.Count(p => p.Kind == k) + w.Factories.Count(p => p.Kind == k) };
            for (int i = 0; i < n; i++) worth += World.PriceOf(k, i);
        }
        foreach (var k in OilRules.Machines)
        {
            int n = w.Orders.Count(o => o is { Type: OrderType.Build, Unpaid: false } && o.Kind == k) + w.Pumps.Concat<Entity>(w.Tanks).Concat(w.Burners).Concat(w.Refiners).Concat(w.Injectors).Count(e => e.Kind == k);
            for (int i = 0; i < n; i++) worth += World.PriceOf(k, i);
        }
        foreach (var (k, n) in new[] { (EntityKind.Belt, w.Belts.Count), (EntityKind.Cable, w.Cables.Count), (EntityKind.Pole, w.Poles.Count), (EntityKind.Pipe, w.Pipes.Count), (EntityKind.Splitter, w.Splitters.Count), (EntityKind.Crossing, w.Crossings.Count) })
            worth += w.CostOf(k) * (n + w.Orders.Count(o => o is { Type: OrderType.Build, Unpaid: false } && o.Kind == k));
        return worth;
    }

    /// <summary>Alles, was in jedem Augenblick stimmen muss. Gibt den ersten Fehler zurück.</summary>
    /// <param name="settled">false, wenn Figur oder Bots am Ende des Schritts noch gebaut haben. Der Strom wird dann erst im nächsten neu verteilt.</param>
    /// <param name="gift">Geld, das der Test verschenkt hat und das in keiner Einnahme steht.</param>
    /// <param name="sold">Was Städte anderer Regionen je bezahlt haben.</param>
    public static string? Broken(World w, bool settled = true, long gift = 0, long sold = 0)
    {
        if (w.Money < 0) return $"Geld {w.Money}";
        long worth = Worth(w);
        if (worth != w.SpentOnBuildings + gift) return $"Gebäude sind {worth} $ wert, ausgegeben wurden {w.SpentOnBuildings + gift} $";
        int cents = w.Cities.Count + (sold > 0 ? 50 : 2);
        sold += w.SurplusIncome + w.Cities.Sum(c => c.Earned) + w.ContractBonus + w.LevelBonus;
        if (Math.Abs(w.Earned - sold) > cents) return $"Eingenommen {w.Earned} $, einzeln gezählt {sold} $";
        foreach (var c in w.Cities) if (c.Level < 1 || c.Level > c.MaxLevel || c.Built != (c.Level == c.MaxLevel)) return $"{c.Name}: Level {c.Level} von {c.MaxLevel}";
        if (settled && WindTests.Balance(w) is { } odd) return odd;
        if (w.LabKw < 0 || w.LabKw > w.LabNeedKw) return $"Labore bekommen {w.LabKw} von {w.LabNeedKw}";
        foreach (var l in w.Labs) if (l.Power is < 0 or > 100) return $"Labor mit {l.Power} % Strom";
        if (w.Points < 0 || Enum.GetValues<Probe>().Any(p => w.ProbesOf(p) < 0)) return $"{w.Points} Forschungspunkte";
        foreach (var t in ResearchTree.All) if (w.Knows(t.Tech) && t.Step > 0 && ResearchLinks.Before(t.Tech) is { } first && !w.Knows(first)) return $"{t.Name} ohne die Stufe davor";
        if (w.LossKw < 0) return $"Verlust {w.LossKw}";
        foreach (var p in w.Plants)
        {
            bool split = p.NeedsWater && w.Tick % WaterRules.Hold == 0; // gerade wurde neu eingeteilt, der Strom folgt im nächsten Schritt
            if (p.LoadKw < 0 || p.LoadKw > (split ? w.MaxKwOf(p.Kind) : w.MaxKwOf(p))) return $"Kraftwerk liefert {p.LoadKw} von {w.MaxKwOf(p)}";
            if (p.Fire < 0 || p.Coal < 0 || p.Dust < 0 || p.Coal > p.Spec.Capacity || p.Dust > p.Spec.Capacity) return $"Kraftwerk mit {p.Coal} Kohle, {p.Dust} Staub, Feuer {p.Fire}";
        }
        foreach (var p in w.WaterPumps) if (p.Grams < 0 || p.Grams > p.Most || p.Power is < 0 or > 100) return $"{p.Kind} pumpt {p.Grams} von {p.Most}";
        foreach (var b in w.Boosters) if (b.Grams is < 0 or > WaterRules.PipeGrams || b.Idle && b.Grams > 0) return $"Druckstation schiebt {b.Grams}";
        foreach (var t in w.Turbines) if (t.LoadKw < 0 || t.LoadKw > t.AvailableKw || t.AvailableKw > w.TurbineKwOf(t.Kind) || t.YieldPercent is < 40 or > 100) return $"Windrad liefert {t.LoadKw} von {t.AvailableKw}, Ertrag {t.YieldPercent}";
        foreach (var v in w.Inverters) if (v.LoadKw < 0 || v.LoadKw > v.AvailableKw || v.AvailableKw > v.MaxKw || settled && w.SunArc == 0 && v.LoadKw > 0) return $"Wechselrichter liefert {v.LoadKw} von {v.AvailableKw}";
        foreach (var m in w.Modules) if (m.Field == null ? settled : m.YieldPercent is < 50 or > 100) return $"Modul mit {m.YieldPercent} %";
        foreach (var m in w.Mirrors) if (m.YieldPercent is < 0 or > 100) return $"Spiegel mit {m.YieldPercent} %";
        foreach (var b in w.Stores) if (b.Stored < 0 || b.Stored > b.Capacity || b.LoadKw > b.MaxKw || b.ChargeKw > b.TakeKw || b.LoadKw > 0 && b.ChargeKw > 0) return $"{b.Kind} mit {b.Stored}, gibt {b.LoadKw}, lädt {b.ChargeKw}";
        foreach (var b in w.Burners) if (b.LoadKw < 0 || b.LoadKw > b.AvailableKw || b.AvailableKw > b.MaxKw || b.Fire < 0) return $"{b.Kind} liefert {b.LoadKw} von {b.AvailableKw} von {b.MaxKw}, Feuer {b.Fire}";
        foreach (var n in w.PipeNets) if (n.Grams < 0 || n.Grams > n.Room || n.Grams > 0 && n.Fluid == Fluid.None || w.Reserved(n) > n.Grams) return $"Leitung mit {n.Grams} von {n.Room} g {n.Fluid}";
        foreach (var m in w.Factories)
        {
            foreach (var t in Enum.GetValues<ItemType>()) if (m.StockOf(t) < 0 || m.StockOf(t) > m.Spec.RoomFor(t)) return $"{m.Kind} mit {m.StockOf(t)} {t}";
            if (m.Output is < 0 or > WorksSpec.OutputRoom + 1 || m.YardCount < 0 || m.YardCount > m.Spec.Yard || m.Power is < 0 or > 100 || m.Part is < 0 or > 1) return $"{m.Kind}: {m.Output} fertig, {m.YardCount} auf dem Hof, {m.Power} % Strom, {m.Part:P0}";
        }
        if (FreightTests.Broken(w) is { } freight) return freight;
        foreach (var c in w.Cables) if (c.LoadKw > w.CableMaxKw) return $"Kabel trägt {c.LoadKw} von {w.CableMaxKw}";
        if (JunctionTests.Odd(w) is { } belts) return belts;
        foreach (var c in w.Cities)
        {
            if (c.SuppliedKw < 0 || c.SuppliedKw > c.DemandKw) return $"{c.Name} bekommt {c.SuppliedKw} von {c.DemandKw}";
            if (c.Steps < 0 || c.Steps > c.MaxSteps || c.ReserveKw < 0 || c.Coal < 0) return $"{c.Name}: {c.Steps} Schritte, Reserve {c.ReserveKw}, Kohle {c.Coal}";
            if (c.Contract is { } v && (v.SuppliedKw < 0 || v.SuppliedKw > v.Kw)) return $"Vertrag bekommt {v.SuppliedKw} von {v.Kw}";
        }
        var p0 = w.Player;
        if (double.IsNaN(p0.X) || p0.X < 0 || p0.Y < 0 || p0.X > w.Width || p0.Y > w.Height) return $"Figur steht bei {p0.X},{p0.Y}";
        return null;
    }

    /// <summary>Alle Kohle und aller Koks, was noch irgendwo liegt oder verbraucht ist. Muss dem Geförderten und Gebackenen gleichen, bis auf das beim Abriss Verlorene.</summary>
    static long CoalFound(World w) => w.Belts.Concat<Entity>(w.Splitters).Concat(w.Crossings).Sum(b => (long)World.CoalIn(b)) + w.Miners.Sum(m => (long)World.CoalIn(m)) + w.Factories.Sum(m => (long)World.CoalIn(m)) + w.UsedOf(ItemType.Coal) + w.Mills.Sum(m => (long)m.Input + m.Output) + w.Refiners.Sum(m => (long)m.Coke)
        + w.Plants.Sum(p => (long)p.Coal + p.Dust) + w.CoalBurned + w.Player.Pocket + w.Cities.Sum(c => c.CoalGot);

    // ---- Wilde Spieler ----

    static void Wild(int count, Action<string, bool, string> check)
    {
        var errors = new ConcurrentBag<string>();
        long commands = 0, signed = 0, saves = 0, lit = 0, copied = 0, studied = 0, learned = 0, windy = 0, made = 0, raised = 0, charged = 0, solar = 0, sunlit = 0, shipped = 0, oily = 0, piped = 0;
        Parallel.For(1, count + 1, seed =>
        {
            string where = $"Karte {seed}";
            try
            {
                var site = new Site(seed, Biomes.All[seed % Biomes.All.Count], (Difficulty)(seed % 3));
                var w = site.World; w.Wet = seed % 3 == 2; // jede dritte Karte mit Wasserregel
                w.Money = seed % 4 == 0 ? 20_000 : 5_000_000; w.SecondStageSeen = w.BlueprintsFree = w.LabsFree = true; // jede vierte Karte wird knapp mit Geld
                w.CoalMined = MillRules.CoalToUnlock;
                long gift = w.Money - 120, lost = MillRules.CoalToUnlock;
                var r = new Random(seed);
                bool wind = seed % 2 == 1; // jede zweite Karte mit Erz, Fabriken, Windrädern und Batterien
                EntityKind[] big = [EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery, EntityKind.Module, EntityKind.CrystalModule, EntityKind.Mirror]; var given = new long[big.Length]; var gaps = new long[PartRules.ItemTypes];
                if (wind) { for (var tech = Tech.SmokeFilters; tech <= (seed % 4 == 1 ? Tech.Crystals : Tech.ElectricFurnace); tech++) w.Learn(tech); for (int i = 0; i < seed % 4 * 4; i++) { w.CountBuilt(EntityKind.Turbine); given[0]--; } }
                if (seed % 4 == 1) { for (var tech = Tech.Blasting; tech <= Tech.Gas; tech++) w.Learn(tech); w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; }
                if (seed % 4 == 1) { w.Realm.RegionDone = true; w.Do(CommandType.RealmOpen, 0); } // dazu Güterbahnhöfe
                for (int i = 0; i < 4; i++) // Fabriken an den ersten beiden Städten, damit Strom fließt und Verträge kommen
                {
                    var c = w.Cities[i % 2];
                    if (site.Find(i < 2 ? EntityKind.Plant2 : EntityKind.Plant, 6, Site.Middle(c, true), Site.Middle(c, false), 110, 16) is { } line && site.Build(line) is { } p) { site.Connect(p, c); if (w.Wet) WaterTests.Offer(w, p.Ports[0]); }
                }
                w.City.SetSteps(w.City.MaxSteps * 65 / 100);
                for (int t = 0; t < 20 * 400; t++)
                {
                    if (t % 400 == 0) // von Ort zu Ort springen, die wilden Befehle wirken nur in Sichtweite
                    {
                        var at = r.Next(3) switch { 0 when w.Plants.Count > 0 => (w.Plants[r.Next(w.Plants.Count)].X - 2, w.Plants[0].Y), 1 => (w.Cities[r.Next(2)].X - 3, w.Cities[0].Y - 3), _ => (w.StartX, w.StartY) };
                        if (wind && r.Next(3) == 0) for (int tries = 0; tries < 4000; tries++) { int ox = r.Next(w.Width), oy = r.Next(w.Height); if (w.OreAt(ox, oy) is not (ItemType.None or ItemType.Coal)) { at = (ox, oy); break; } }
                        w.Player.X = w.Player.PrevX = Math.Clamp(at.Item1 + 0.5, 1, w.Width - 1); w.Player.Y = w.Player.PrevY = Math.Clamp(at.Item2 + 0.5, 1, w.Height - 1);
                    }
                    if (r.Next(3) == 0) { ReplayTests.Act(w, r); Interlocked.Increment(ref commands); }
                    if (r.Next(40) == 0) // Baupläne: merken, hinlegen, wegwerfen
                    {
                        int x = Math.Clamp((int)w.Player.X + r.Next(-14, 6), 0, w.Width - 1), y = Math.Clamp((int)w.Player.Y + r.Next(-14, 6), 0, w.Height - 1);
                        int x1 = Math.Min(w.Width - 1, x + r.Next(12)), y1 = Math.Min(w.Height - 1, y + r.Next(12));
                        if (r.Next(3) == 0) w.Do(CommandType.SaveBlueprint, y * w.Width + x, y1 * w.Width + x1);
                        else if (r.Next(20) == 0) w.Do(CommandType.DeleteBlueprint, c: r.Next(w.Blueprints.Count + 1));
                        else Interlocked.Add(ref copied, w.Do(CommandType.PlaceBlueprint, x, y, dir: (Dir)r.Next(4), c: r.Next(w.Blueprints.Count + 1)));
                    }
                    if (r.Next(60) == 0 && w.Do(CommandType.SignContract, r.Next(w.Cities.Count)) == 1) Interlocked.Increment(ref signed);
                    if (r.Next(2500) == 0) w.Do(CommandType.CancelContract, r.Next(w.Cities.Count));
                    if (r.Next(300) == 0 && w.Plants.Count > 0) // Labore mit Mast an ein Kraftwerk
                    {
                        var p = w.Plants[r.Next(w.Plants.Count)];
                        w.TryPlace(EntityKind.Pole, p.X + r.Next(-3, 7), p.Y + r.Next(-3, 7), Dir.East);
                        for (int k = 0; k < 8; k++) w.TryPlace(EntityKind.Lab, p.X + r.Next(-6, 9), p.Y + r.Next(-6, 9), Dir.East);
                        if (wind && w.TryPlace(EntityKind.Inverter, p.X + r.Next(-6, 9), p.Y + r.Next(-6, 9), Dir.East)) // Wechselrichter mit Modulen darum herum
                        {
                            var u = w.Inverters[^1]; w.GivePieces(EntityKind.Module, 8); given[3] += 8;
                            for (int k = 0; k < 12; k++) w.TryPlace(EntityKind.Module, u.X + r.Next(-3, 4), u.Y + r.Next(-3, 4), Dir.East);
                        }
                        for (int k = 0; k < 6 && w.Knows(Tech.Oil); k++) // und Kraftwerke mit einem Tank dahinter
                        {
                            int bx = p.X + r.Next(-6, 9), by = p.Y + r.Next(-6, 9);
                            if (w.TryPlace(r.Next(3) == 0 ? EntityKind.MotorHall : EntityKind.OilPlant, bx, by, Dir.East)) w.TryPlace(EntityKind.Tank, bx - 2, by + r.Next(2), Dir.East);
                        }
                    }
                    if (wind && r.Next(4) == 0 && w.Factories.Count > 0) // Teile, als kämen sie per Band
                    {
                        var m = w.Factories[r.Next(w.Factories.Count)];
                        foreach (var item in m.Spec.Inputs) while (r.Next(8) > 0 && m.TryInsert(w, item, m.Dir.Opposite(), 0, 0)) if (item == ItemType.Coal) w.CoalMined++; else w.Made[(int)item]++;
                    }
                    if (w.FreightYards.Count > 0 && r.Next(3) == 0)
                    {
                        var f = w.FreightYards[r.Next(w.FreightYards.Count)]; var part = FreightRules.Parts[r.Next(4)].Item;
                        for (int k = r.Next(12); k > 0 && f.TryInsert(w, part, f.Dir.Opposite(), 0, 0); k--) w.Made[(int)part]++;
                        if (r.Next(200) == 0) w.TryPlace(EntityKind.Pole, f.X + r.Next(-2, 7), f.Y - 1, Dir.East);
                    }
                    if (w.PipeNets.Count > 0 && r.Next(60) == 0 && w.PipeNets[r.Next(w.PipeNets.Count)] is { Fluid: not Fluid.None } net) net.Put(net.Fluid, net.Room / 3); // Öl, als käme es von anderswo
                    if (wind && r.Next(150) == 0) { int k = r.Next(big.Length); if (k > 2 && !w.Knows(Tech.Crystals)) k -= 3; int n = k > 2 ? 8 : 1; w.GivePieces(big[k], n); given[k] += n; }
                    if (wind && r.Next(400) == 0) w.JumpTo(w.Tick + r.Next(20_000) / OilRules.Hold * OilRules.Hold); // in ganzen Takten, für die das Öl eingeteilt ist
                    if (r.Next(200) == 0) w.Do(CommandType.SetLabs, r.Next(-1, 4));
                    if (r.Next(1500) == 0) { w.Points += r.Next(12_000); w.GiveProbes((Probe)r.Next(4), 200); }
                    if (r.Next(100) == 0 && w.Do(CommandType.Research, r.Next(-1, ResearchTree.All.Length + 1)) == 1) Interlocked.Increment(ref learned);
                    Entity[] Sources() => [.. w.Plants, .. w.Turbines, .. w.Batteries, .. w.Inverters, .. w.SandStores, .. w.Modules, .. w.Burners];
                    var sources = Sources(); long steps = w.Cities.Sum(c => (long)c.Steps);
                    w.Step();
                    bool settled = sources.SequenceEqual(Sources()) && steps == w.Cities.Sum(c => (long)c.Steps); // ein neues Stockwerk rechnet erst der nächste Schritt ein
                    bool torn = false; foreach (var back in w.TakeRefunds()) { lost += back.CoalLost; torn = true; }
                    if (w.SuppliedKw > 0) Interlocked.Increment(ref lit);
                    if (w.LabKw > 0) Interlocked.Increment(ref studied);
                    string? bad = Broken(w, settled, gift);
                    if (bad == null && CoalFound(w) + lost != w.CoalMined + w.MadeOf(ItemType.Coke)) bad = $"Kohle: gefördert {w.CoalMined} und {w.MadeOf(ItemType.Coke)} Koks, gefunden {CoalFound(w)}, verloren {lost}";
                    for (int k = 0; k < big.Length && bad == null; k++)
                    {
                        long there = w.PiecesOf(big[k]) + (k == 2 ? w.Batteries.Count : k == 5 ? w.Mirrors.Count : k > 2 ? w.Modules.Count(q => q.Kind == big[k]) : w.Turbines.Count(q => q.Kind == big[k])), should = w.BuiltOf(big[k]) + given[k];
                        if (there != should) bad = $"{big[k]}: {should} gebaut, {there} da";
                    }
                    if (bad == null && w.Pipes.Count > 0 && t % 40 == 0) bad = OilTests.Odd(w);
                    for (var item = ItemType.IronOre; item < ItemType.Oil; item++) // Öl und Koks prüft OilTests
                    {   // Teile verschwinden nur beim Abriss
                        long gap = w.MadeOf(item) - WindTests.Found(w, item);
                        if (gap < gaps[(int)item] || gap > gaps[(int)item] && !torn) bad ??= $"{item}: es fehlen {gap}, vorher {gaps[(int)item]}";
                        gaps[(int)item] = gap;
                    }
                    if (w.WindKw > 0) Interlocked.Increment(ref windy);
                    if (w.OilKw + w.DieselKw > 0) Interlocked.Increment(ref oily);
                    if (w.ChargeKw > 0) Interlocked.Increment(ref charged);
                    if (w.SunKw > 0) Interlocked.Increment(ref sunlit);
                    if (bad != null) { errors.Add($"{where}, Tick {w.Tick}: {bad}"); return; }
                    if (t % 1999 != 1998) continue;
                    string json = SaveGame.Write(w);
                    var again = SaveGame.Read(json);
                    Interlocked.Increment(ref saves);
                    if (SaveGame.Write(again) != json) { errors.Add($"{where}, Tick {w.Tick}: Spielstand ändert sich beim Laden"); return; }
                    var copy = SaveGame.Read(json);
                    for (int k = 0; k < 60; k++) { again.Step(); copy.Step(); }
                    if (again.Checksum() != copy.Checksum()) { errors.Add($"{where}, Tick {w.Tick}: zweimal geladen, zwei Verläufe"); return; }
                }
                Interlocked.Add(ref made, w.MadeOf(ItemType.Steel)); Interlocked.Add(ref raised, w.Turbines.Count + w.Batteries.Count); Interlocked.Add(ref solar, w.Modules.Count + w.Mirrors.Count); Interlocked.Add(ref shipped, w.Realm.Depot.Value); Interlocked.Add(ref piped, w.Pipes.Count + w.Pumps.Count);
            }
            catch (Exception e) { errors.Add($"{where}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        });
        foreach (var e in errors.Take(10)) Console.WriteLine("       " + e);
        check($"Wilde Spieler auf {count} Karten: Geld, Kohle und Strom stimmen in jedem Schritt", errors.IsEmpty, $"{commands} Befehle, {signed} Verträge, {copied} Teile aus Bauplänen, {saves} Spielstände, {errors.Count} Karten mit Fehlern");
        check("Dabei floss auch Strom, und es gab Verträge", lit > count * 1000 && signed > 0 && copied > 0, $"{lit} Schritte mit Strom");
        check("Windräder drehten sich, Fabriken machten Stahl, Batterien luden", windy > count * 500 && made > count * 10 && raised > count && charged > count * 5, $"{windy} Schritte mit Windstrom, {charged} mit ladender Batterie, {made} Stahl, {raised} Windräder und Batterien stehen");
        check("Auch mit Modulen, Spiegeln und Sandspeichern", solar > 0 && sunlit > count * 20, $"{solar} Module und Spiegel, {sunlit} Schritte mit Sonnenstrom");
        check("Auch mit Rohren und Öl", piped > 0 && (count < 20 || oily > 0), $"{piped} Rohre und Pumpen, {oily} Schritte mit Ölstrom");
        check("Güterzüge brachten Teile ins Lager", shipped > count * 100, $"Teile für {shipped} $");
        check("Labore liefen mit, und es wurde geforscht", studied > count * 100 && learned > count, $"{studied} Schritte mit Strom im Labor, {learned} Stufen erforscht");
    }

    // ---- Unsinn ----

    static void Nonsense(Action<string, bool, string> check)
    {
        int[] odd = [int.MinValue, -1_000_000, -1, 0, 1, 3, 4, 8, 63, 64, 1000, int.MaxValue - 1, int.MaxValue];
        var types = Enum.GetValues<CommandType>().Append((CommandType)99).ToArray();
        var kinds = Enum.GetValues<EntityKind>().Append((EntityKind)77).ToArray();
        var failed = new Dictionary<string, string>();
        int tried = 0;
        foreach (var type in types)
            foreach (int a in type is CommandType.Plan ? [.. odd, (int)Small.Value.Player.X + 2] : odd) // auch gleich neben der Figur
                foreach (int b in type is CommandType.Plan ? [.. odd, (int)Small.Value.Player.Y + 2] : odd)
                    foreach (var kind in kinds)
                        foreach (var dir in new[] { Dir.East, Dir.North, (Dir)9 })
                        {
                            if (type is not (CommandType.Plan or CommandType.SetBar or CommandType.PlaceBlueprint) && (kind != 0 || dir != 0)) continue;
                            var w = Small.Value;
                            if (type != CommandType.Walk && tried % 4000 == 0) Small = new(NewSmall);
                            tried++;
                            try { w.Do(type, a, b, kind, dir, c: type >= CommandType.SaveBlueprint ? odd[tried % odd.Length] : 0); w.Step(); if (Broken(w) is { } bad && !bad.Contains("wert")) failed.TryAdd($"{type}", $"a={a} b={b} {kind} {dir}: {bad}"); }
                            catch (Exception e) { failed.TryAdd($"{type}", $"a={a} b={b} {kind} {(int)dir}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); Small = new(NewSmall); }
                        }
        foreach (var (type, text) in failed) Console.WriteLine($"       {type}: {text}");
        check("Unsinnige Befehle bringen nichts durcheinander", failed.Count == 0, $"{tried} Befehle, {failed.Count} Arten mit Fehlern");
    }
    static World NewSmall()
    {
        var w = new World(64, 40, 7) { Money = 100_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        for (var tech = Tech.SmokeFilters; tech <= Tech.Crystals; tech++) w.Learn(tech); for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery, EntityKind.Module, EntityKind.CrystalModule, EntityKind.Mirror }) w.GivePieces(k, 20);
        for (int i = 0; i < 4; i++) w.TryPlace(EntityKind.Belt, w.StartX + i, w.StartY - 4, Dir.East);
        w.Do(CommandType.SaveBlueprint, 0, w.Width * w.Height - 1); // zu groß, wird abgelehnt oder nicht, beides ist recht
        w.Do(CommandType.SaveBlueprint, (w.StartY - 4) * w.Width + w.StartX, (w.StartY - 4) * w.Width + w.StartX + 3);
        return w;
    }
    static Lazy<World> Small = new(NewSmall);

    /// <summary>Beschädigte Spielstände müssen beim Lesen auffallen. Ein Absturz mitten im Spiel wäre schlimmer als „nicht lesbar“.</summary>
    static void Damaged(Action<string, bool, string> check)
    {
        var site = new Site(5, Biomes.Meadow);
        var w = site.World; w.Money = 1_000_000; w.SecondStageSeen = true; w.CoalMined = 500; w.BlueprintsFree = true;
        var line = site.Find(EntityKind.Plant, 6, Site.Middle(w.City, true), Site.Middle(w.City, false), 120, 16)!;
        site.Connect(site.Build(line)!, w.City);
        for (int i = 0; i < 2000; i++) w.Step();
        string json = SaveGame.Write(w);
        int unread = 0, fine = 0; var later = new Dictionary<string, string>();
        void Try(string what, string text)
        {
            World loaded;
            try { loaded = SaveGame.Read(text); } catch { unread++; return; }
            try { for (int i = 0; i < 100; i++) loaded.Step(); SaveGame.Write(loaded); fine++; }
            catch (Exception e) { later.TryAdd(what, $"{e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        }
        var r = new Random(1);
        foreach (int cut in new[] { 0, 1, json.Length / 3, json.Length / 2, json.Length - 1 }) Try("abgeschnitten", json[..cut]);
        for (int i = 0; i < 60; i++) { var s = json.ToCharArray(); s[r.Next(s.Length)] = (char)('0' + r.Next(10)); Try("eine Ziffer verändert", new string(s)); }
        foreach (string key in new[] { "StartKw", "GoalKw", "Minutes", "Price" }) // was der Zufall selten trifft
            foreach (int value in new[] { 0, -5, int.MaxValue }) { var o = JsonNode.Parse(json)!.AsObject(); o["Cities"]![0]![key] = value; Try($"Stadt mit {key} = {value}", o.ToJsonString()); }
        foreach (string key in JsonNode.Parse(json)!.AsObject().Select(p => p.Key).ToArray())
        {
            var o = JsonNode.Parse(json)!.AsObject(); o.Remove(key); Try($"ohne {key}", o.ToJsonString());
            o = JsonNode.Parse(json)!.AsObject(); o[key] = null; Try($"{key} leer", o.ToJsonString());
        }
        foreach (var (what, text) in later) Console.WriteLine($"       {what}: {text}");
        check("Beschädigte Spielstände fallen beim Laden auf, nicht erst im Spiel", later.Count == 0, $"{unread} abgelehnt, {fine} spielbar, {later.Count} stürzen später ab");
    }

    /// <summary>Dasselbe mit Land, Konkurrenten und Ansehen: jeder Wert einmal unsinnig, jede Liste einmal zu kurz.</summary>
    static void DamagedLand(Action<string, bool, string> check)
    {
        var (w, b) = MarketTests.Land(2, connect: 5);
        for (int c = 0, n = 0; c < b.Map.Count && n < 5; c++) if (w.Do(CommandType.BoardBuild, c, n % 5) > 0) n++;
        w.Do(CommandType.Campaign, (int)Faction.Greens, 1);
        for (int i = 0; i < 30_000; i++) w.Step();
        string json = SaveGame.Write(w);
        // Jeder Wert unter „Realm“ und „Rivals“, von langen Listen nur die ersten und der letzte. Karten und Felder sind Geländedaten, die kommen aus dem Seed
        var paths = new List<string[]>();
        void Walk(JsonNode? node, string[] at)
        {
            if (at.Length > 0) paths.Add(at);
            if (at.Length > 0 && at[^1] is "Map" or "Fields") return;
            if (node is JsonObject o) foreach (var (key, value) in o) Walk(value, [.. at, key]);
            else if (node is JsonArray a) for (int i = 0; i < a.Count; i++) if (i < 3 || i == a.Count - 1) Walk(a[i], [.. at, i.ToString()]);
        }
        foreach (string part in new[] { "Realm", "Rivals" }) Walk(JsonNode.Parse(json)![part]!, [part]);
        int unread = 0, fine = 0; var later = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(); var seen = new HashSet<string>();
        var tries = new List<(string What, string Text)>();
        foreach (var path in paths)
        {
            // Gleichartige Stellen nur ein paar Mal: der zehnte Ort geht genauso kaputt wie der erste
            string kind = string.Join('.', path.Select(p => char.IsDigit(p[0]) ? "#" : p)); int nth = 0; while (!seen.Add(kind + nth)) nth++;
            if (nth >= 12) continue;
            foreach (string what in new[] { "null", "-1", "7", "2000000000", "-9000000000000000", "kurz", "weg" })
            {
                var all = JsonNode.Parse(json)!; JsonNode at = all;
                foreach (string p in path[..^1]) at = at is JsonArray l ? l[int.Parse(p)]! : at[p]!;
                var old = at is JsonArray x ? x[int.Parse(path[^1])] : at[path[^1]];
                if (what == "kurz") { if (old is JsonArray { Count: > 0 } list) list.RemoveAt(list.Count - 1); else continue; }
                else if (what == "weg") { if (at is JsonObject o) o.Remove(path[^1]); else continue; }
                else
                {
                    if (old is JsonArray or JsonObject && what != "null") continue;
                    var value = JsonNode.Parse(what);
                    if (at is JsonArray l) l[int.Parse(path[^1])] = value; else at[path[^1]] = value;
                }
                tries.Add(($"{kind} = {what}", all.ToJsonString()));
            }
        }
        System.Threading.Tasks.Parallel.ForEach(tries, t =>
        {
            World loaded;
            try { loaded = SaveGame.Read(t.Text); } catch { Interlocked.Increment(ref unread); return; }
            try { for (int i = 0; i < 260; i++) loaded.Step(); loaded.Realm.Boards.ToList().ForEach(b => b.Outlook()); SaveGame.Write(loaded); Interlocked.Increment(ref fine); }
            catch (Exception e) { later.TryAdd(t.What, $"{e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
        });
        foreach (var (what, text) in later.OrderBy(l => l.Key)) Console.WriteLine($"       {what}: {text}");
        check("Auch ein beschädigtes Land fällt beim Laden auf, nicht erst im Spiel", later.IsEmpty, $"{tries.Count} Versuche, {unread} abgelehnt, {fine} spielbar, {later.Count} Arten stürzen später ab");
    }

    // ---- Große Fabriken ----

    /// <summary>Kann überhaupt genug Strom in jede Stadt? Je Anschluss passt ein Kabel, und das trägt höchstens die letzte Stufe.</summary>
    static void Sockets(Action<string, bool, string> check)
    {
        var small = NewSmall();
        {   // Mehr als eine volle Leitung kommt durch einen Anschluss wirklich nicht hinein
            var w = NewSmall(); w.Money = long.MaxValue / 4;
            while (w.CableMaxKw < 80_000 && w.TryBuy(Upgrade.CableCapacity)) { } // weniger, als die Stadt will
            w.Boost();
            var c = w.City; c.SetSteps(c.MaxSteps);
            int x = c.X + 3;
            for (int y = c.Y - 10; y < c.Y; y++) w.TryPlace(EntityKind.Cable, x, y, Dir.South);
            for (int i = 0; i < 2; i++) { w.TryPlace(EntityKind.Plant2, x + 1, c.Y - 9 + i * 4, Dir.West); w.TryPlace(EntityKind.Plant2, x - 4, c.Y - 9 + i * 4, Dir.East); }
            int had = 0;
            for (int i = 0; i < 40; i++) { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); had = w.Plants.Sum(p => p.AvailableKw); }
            check("Ein Anschluss lässt genau eine volle Leitung durch", had > 300_000 && c.SuppliedKw <= w.CableMaxKw && c.SuppliedKw >= w.CableMaxKw * 95 / 100, $"{had / 1000} MW bereit, {c.SuppliedKw / 1000} MW kommen an");
        }
        long most = small.CableMaxKwAt(World.MaxUpgradeLevel);
        var bad = new ConcurrentBag<(int stage, string text)>(); int cities = 0, dark = 0;
        Parallel.For(1, 25, seed =>
        {
            var w = World.NewRegion(seed, Biomes.All[seed % Biomes.All.Count], (Difficulty)(seed % 3));
            foreach (var (c, i) in w.Cities.Select((c, i) => (c, i)))
            {
                Interlocked.Increment(ref cities);
                long into = c.Layout.Sockets.Count * most, day = (long)c.GoalKw * Math.Min(100, c.Type.NightPercent) / 100 * (100 + c.Type.ReservePercent) / 100; // nachts zu wachsen genügt
                if (into < c.PeakKw) Interlocked.Increment(ref dark);
                if (into < day) bad.Add((i + 1, $"Karte {seed}, Stadt {i + 1} ({c.Name}): braucht {day / 1000} MW, hinein passen {into / 1000} MW"));
            }
        });
        foreach (var (_, text) in bad.OrderBy(b => b.stage).Take(6)) Console.WriteLine("       " + text);
        check("In jede Stadt passt genug Strom, um sie fertig zu bauen", bad.IsEmpty, $"{bad.Count} von {cities} Städten nicht, die früheste ist Stadt {(bad.IsEmpty ? 0 : bad.Min(b => b.stage))}. Fertig gebaut bliebe es abends in {dark} Städten teilweise dunkel");
    }

    /// <summary>Region mit wachsender Fabrik: Wie lange rechnet ein Tick, und wie lange der Tick nach einem Bau?</summary>
    static void Large(Action<string, bool, string> check)
    {
        foreach (int cities in new[] { 2, 4, 6, 8, 10 }) Large(cities, check);
        foreach (int cities in new[] { 4, 10 }) Large(cities, check, 3);
        foreach (int cities in new[] { 4, 10 }) Large(cities, check, 0, 20);
    }

    /// <param name="labs">so viele Labore je Kraftwerk</param>
    /// <param name="wind">so viele Windräder je Stadt, dazu ein Viertel davon Batterien</param>
    static void Large(int cities, Action<string, bool, string> check, int labs = 0, int wind = 0)
    {
        string name = $"Fabrik an {cities} Städten" + (labs > 0 ? " mit Laboren" : wind > 0 ? " mit Windparks" : "");
        var site = new Site(77, Biomes.Meadow);
        var w = site.World; w.Money = long.MaxValue / 4; w.SecondStageSeen = true; w.CoalMined = 500;
        while (w.TryBuy(Upgrade.CableCapacity)) { }
        int wired = 0, blocked = 0;
        foreach (var c in w.Cities.Take(cities))
            for (int i = 0; i < 9; i++)
            {
                if (site.Find(EntityKind.Plant2, 8, Site.Middle(c, true), Site.Middle(c, false), 150, 24) is not { } l || site.Build(l) is not { } p) { blocked++; continue; }
                if (site.Connect(p, c) > 0) wired++;
            }
        if (labs > 0) { w.LabsFree = true; foreach (var p in w.Plants.ToArray()) ResearchTests.AddLab(w, p, labs); }
        if (wind > 0)
        {
            for (var tech = Tech.SmokeFilters; tech <= Tech.ElectricFurnace; tech++) w.Learn(tech);
            for (int i = 0; i < 10; i++) w.CountBuilt(EntityKind.Turbine);
            foreach (var c in w.Cities.Take(cities))
                for (int i = 0; i < wind; i++) { site.Raise(i % 3 == 0 ? EntityKind.Turbine2 : EntityKind.Turbine, Site.Middle(c, true), Site.Middle(c, false), 110, 80); if (i % 4 == 0) site.Raise(EntityKind.Battery, Site.Middle(c, true), Site.Middle(c, false)); }
        }
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps / 4);
        for (int i = 0; i < 1200; i++) w.Step();
        var times = new List<double>(); var builds = new List<double>();
        var clock = new System.Diagnostics.Stopwatch();
        for (int i = 0; i < 1000; i++) { clock.Restart(); w.Step(); times.Add(clock.Elapsed.TotalMilliseconds); }
        for (int i = 0; i < 40; i++)
        {
            int x = w.StartX + i % 3, y = w.StartY + i / 3 % 3;
            if (w.At(x, y) == null) w.TryPlace(EntityKind.Belt, x, y, Dir.East); else w.Remove(x, y);
            clock.Restart(); w.Step(); builds.Add(clock.Elapsed.TotalMilliseconds);
        }
        double solves = times.Count(t => t > times.Max() / 3) / (times.Count / (double)World.TicksPerSecond), mean = times.Average();
        times.Sort(); builds.Sort();
        string size = $"{w.Miners.Count} Minen, {w.Plants.Count} Kraftwerke ({wired} verkabelt, {blocked} ohne Platz), {w.Cables.Count} Kabel, {w.Poles.Count} Masten, {w.Labs.Count} Labore mit {w.LabKw / 1000} von {w.LabNeedKw / 1000} MW, {w.Turbines.Count} Windräder, {w.Batteries.Count} Batterien";
        check($"{name} läuft wirklich", w.Miners.Count(m => m.Working) > 20 && w.SuppliedKw > w.DemandKw / 2, $"{w.Miners.Count(m => m.Working)} Minen arbeiten, {w.SuppliedKw / 1000} von {w.DemandKw / 1000} MW");
        check($"{name}: Ein Tick bleibt unter 10 ms", times[times.Count * 99 / 100] < 10, $"Mitte {times[times.Count / 2]:F2}, 99 % unter {times[times.Count * 99 / 100]:F2}, höchstens {times[^1]:F1}, im Schnitt {mean:F1} ms, {solves:F1} lange Ticks je Sekunde. {size}");
        check($"{name}: Bauen ruckelt nicht (unter 16 ms)", builds[builds.Count / 2] < 16, $"Mitte {builds[builds.Count / 2]:F1}, höchstens {builds[^1]:F1} ms");
        string json = ""; var writes = new List<double>();
        for (int i = 0; i < 7; i++) { clock.Restart(); json = SaveGame.Write(w); writes.Add(clock.Elapsed.TotalMilliseconds); }
        writes.Sort(); double write = writes[3];
        check($"{name}: Speichern ruckelt nicht (unter 50 ms)", write < 50, $"{write:F0} ms, {json.Length / 1024} KB, alle 30 s");
    }
}
