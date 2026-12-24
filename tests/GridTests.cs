using System.Collections.Concurrent;
using Fabrik.Sim;

/// <summary>
/// Teil "netz": viele kleine Zufallsnetze mit Schleifen, Doppelleitungen, geschlossenen Ringen, Masten, Verträgen, Laboren, Forschung, Abriss und Laden mitten im Betrieb.
/// Nach jedem Schritt wird jedes Kabelfeld nachgerechnet. Ein zweites Argument schreibt alle Ergebnisse in eine Datei, zum Vergleich mit einer anderen Fassung.
/// </summary>
static class GridTests
{
    public static void Run(int count, Action<string, bool, string> check, string? dump = null)
    {
        var bad = new ConcurrentBag<(int seed, string text)>(); var lines = new string[count];
        long solved = 0, narrow = 0, rings = 0, loaded = 0, labs = 0;
        Parallel.For(0, count, seed =>
        {
            var log = new List<string>();
            try { Play(seed, log, t => bad.Add((seed, t)), ref solved, ref narrow, ref rings, ref loaded, ref labs); }
            catch (Exception e) { bad.Add((seed, "Absturz " + e)); }
            lines[seed] = string.Join("\n", log);
        });
        if (dump != null) File.WriteAllLines(dump, lines);
        foreach (var g in bad.GroupBy(b => b.text.Split(':')[0])) Console.WriteLine($"       {g.Count()}x, Netze {string.Join(" ", g.Select(b => b.seed).Order().Take(12))}: {g.OrderBy(b => b.seed).First().text}");
        check("Zufallsnetze: Strom stimmt in jedem Feld", bad.IsEmpty, $"{count} Netze, {solved} Schritte, {narrow} mit vollem Kabel, {rings} mit geschlossenem Ring, {loaded} mal geladen, {labs} mit laufendem Labor, {bad.Count} Fehler");
    }

    static void Play(int seed, List<string> log, Action<string> bad, ref long solved, ref long narrow, ref long rings, ref long loaded, ref long labs)
    {
        var r = new Random(seed);
        int towns = 1 + r.Next(3);
        var plan = CityPlans.Of(0, 1) with { GoalKw = 100_000 };
        var map = new MapData(56, 40, seed, Biomes.Meadow) { Start = (28, 36) };
        for (int i = 0; i < map.Cells.Length; i++) map.Cells[i] = r.Next(3) == 0 ? Terrain.Coal : Terrain.Meadow;
        var w = new World(56, 40, seed, map, Enumerable.Range(0, towns).Select(i => City.Square(8 + i * 16, 16, plan)).ToList()) { Money = long.MaxValue / 4, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = seed % 4 != 0 };
        for (int i = r.Next(5); i > 0; i--) w.TryBuy(Upgrade.CableCapacity);
        for (int i = r.Next(6); i > 0; i--) w.TryBuy(Upgrade.PlantPower);
        for (int i = 2 + r.Next(6); i > 0; i--) Plant();
        for (int i = r.Next(7); i > 0; i--) // Minen mit Mast in Reichweite, sie nehmen sich ihren Strom zuerst
        {
            int x = r.Next(54), y = r.Next(38);
            w.TryPlace(EntityKind.Miner, x, y, Dir.East); w.TryPlace(EntityKind.Miner, x, y + 3, Dir.East); w.TryPlace(EntityKind.Pole, x + r.Next(2), y + 2, Dir.East);
        }
        for (int i = r.Next(5); i > 0; i--) Lab();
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
            if (w.LabsFree && r.Next(3) == 0) { Lab(); w.Do(CommandType.SetLabs, r.Next(4) % 3); }
            if (w.LabsFree && r.Next(12) == 0) w.Learn((Tech)r.Next(ResearchTree.All.Length));
            if (r.Next(3) == 0) foreach (var c in w.Cities) c.SetSteps(1 + r.Next(c.MaxSteps));
            if (r.Next(4) == 0) { var c = w.Cities[r.Next(w.Cities.Count)]; c.Offered = true; c.Contract = r.Next(3) == 0 ? null : new Contract { Kw = 5_000 * (1 + r.Next(5)), Price = 900, SignedAt = w.Tick }; }
            Touch();
            foreach (var p in w.Plants) { p.Coal = r.Next(3) == 0 ? 0 : r.Next(p.Spec.Capacity + 1); p.Dust = 0; p.Fire = r.Next(6) == 0 ? 0 : r.Next(200_000); p.Steam = 1 + r.Next(10); p.Hungry = false; p.Cold = 0; p.Selling = false; p.FeedsLabs = p.Stock >= p.Spec.Capacity * 3 / 4 + 2; }
            if (w.LabKw > 0 && w.LabMode == LabMode.Rest && SaveGame.Read(SaveGame.Write(w)) is var with && SaveGame.Read(SaveGame.Write(w)) is var without)
            {   // Labore am Rest dürfen Fabrik, Verträgen und Städten nichts wegnehmen
                without.Do(CommandType.SetLabs, (int)LabMode.Off); with.Step(); without.Step();
                if (Cities(with) != Cities(without)) { bad($"Labore nehmen anderen Strom weg: Schritt {turn}, mit {Cities(with)}, ohne {Cities(without)}"); return; }
            }
            World? twin = null;
            if (turn % 6 == 5) { for (int i = r.Next(60); i >= 0; i--) w.Step(); twin = SaveGame.Read(SaveGame.Write(w)); twin.Step(); Interlocked.Increment(ref loaded); }
            w.Step(); Interlocked.Increment(ref solved);
            if (twin != null)
            {
                for (int i = 0; i < 40 && Sum(twin) == Sum(w); i++) { twin.Step(); w.Step(); }
                if (Sum(twin) != Sum(w) || twin.Checksum() != w.Checksum()) bad($"Nach dem Laden anders: Schritt {turn}, weiter {Sum(w)}, geladen {Sum(twin)}");
            }
            if (Wrong(w, out bool ring, out bool strained) is { } text) { bad($"{text}, Schritt {turn}"); return; }
            if (w.LabKw > 0) Interlocked.Increment(ref labs);
            if (ring) Interlocked.Increment(ref rings);
            if (strained) Interlocked.Increment(ref narrow);
            log.Add($"{seed} {turn} {Sum(w)}");
        }

        // Der Vertrag oben kam am Spiel vorbei, deshalb muss das Netz von Hand neu gerechnet werden
        void Touch()
        {
            for (int x = 0; x < 56; x++) if (w.TryPlace(EntityKind.Cable, x, 0, Dir.East)) { w.Remove(x, 0); return; }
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
            int kind = r.Next(5);
            if (kind < 2 && w.Plants.Count > 0) { var p = w.Plants[r.Next(w.Plants.Count)]; int i = r.Next(p.Size); return p.Dir switch { Dir.East => (p.X + p.Size, p.Y + i), Dir.West => (p.X - 1, p.Y + i), Dir.South => (p.X + i, p.Y + p.Size), _ => (p.X + i, p.Y - 1) }; }
            if (kind < 4) { var c = w.Cities[r.Next(w.Cities.Count)]; var s = c.Layout.Sockets[r.Next(c.Layout.Sockets.Count)]; return (c.X + s.X + s.Dir.Dx(), c.Y + s.Y + s.Dir.Dy()); }
            if (w.Poles.Count > 0 && r.Next(2) == 0) { var p = w.Poles[r.Next(w.Poles.Count)]; return (p.X + 1, p.Y); }
            return (r.Next(56), r.Next(40));
        }
    }

    static string Cities(World w) => $"fabrik={w.FactoryKw} staedte={string.Join("/", w.Cities.Select(c => $"{c.SuppliedKw}+{c.Contract?.SuppliedKw}+{c.ReserveKw}"))}";
    static string Sum(World w) => $"labor={w.LabKw} stadt={string.Join("/", w.Cities.Select(c => c.SuppliedKw + (c.Contract?.SuppliedKw ?? 0)))} von={w.DemandKw} fabrik={w.FactoryKw} last={w.Plants.Sum(p => p.LoadKw)} verlust={w.LossKw} rest={string.Join("/", w.Cities.Select(c => c.ReserveKw))} verkauf={w.Plants.Sum(p => p.OutletKw)} grund={string.Join("", w.Plants.Select(p => (int)p.Limit))} tot={w.Cables.Count(c => c.State == CableState.Dead)} voll={w.Cables.Count(c => c.State == CableState.Strained)}";

    /// <summary>Rechnet jedes Kabelfeld nach, ohne die Rechnung des Spiels zu benutzen.</summary>
    static string? Wrong(World w, out bool ring, out bool strained)
    {
        ring = strained = false;
        var live = new HashSet<Cable>(); var queue = new Queue<Cable>();
        void Visit(Cable? c) { if (c != null && live.Add(c)) queue.Enqueue(c); }
        void Flood() { while (queue.TryDequeue(out var c)) for (var d = Dir.East; d <= Dir.North; d++) Visit(w.CableAt(c.X + d.Dx(), c.Y + d.Dy())); }
        foreach (var p in w.Plants.Where(p => p.AvailableKw > 0))
            for (int i = 0; i < p.Size; i++)
                Visit(p.Dir switch { Dir.East => w.CableAt(p.X + p.Size, p.Y + i), Dir.West => w.CableAt(p.X - 1, p.Y + i), Dir.South => w.CableAt(p.X + i, p.Y + p.Size), _ => w.CableAt(p.X + i, p.Y - 1) });
        Flood();
        if (w.Plants.Sum(p => p.LoadKw) != w.FactoryKw + w.SuppliedKw + w.LabKw + w.LossKw || w.LossKw < 0) return $"Bilanz stimmt nicht: {Sum(w)}";
        if (w.LabKw < 0 || w.LabKw > w.LabNeedKw || w.Labs.Any(l => l.Power is < 0 or > 100)) return $"Labore bekommen das Falsche: {w.LabKw} von {w.LabNeedKw}";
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
                    if (e is City or Pole && f < 0) return $"Strom kommt aus Stadt oder Mast: {at}";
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
        foreach (var p in w.Plants) if (p.LoadKw > p.AvailableKw || p.LoadKw + p.OutletKw > p.AvailableKw) return $"Kraftwerk überlastet: {p.X},{p.Y}";
        // Ein Ring, an dem nichts hängt: lauter Felder mit genau zwei Kabelnachbarn und sonst nichts
        foreach (var g in w.Cables.GroupBy(c => c.Line)) ring |= g.All(c => Enumerable.Range(0, 4).Count(d => c.Linked((Dir)d)) == 2 && Enumerable.Range(0, 4).Count(d => w.CableAt(c.X + ((Dir)d).Dx(), c.Y + ((Dir)d).Dy()) != null) == 2);
        return null;
    }
}
