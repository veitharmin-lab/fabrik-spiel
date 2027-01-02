using Fabrik.Sim;
using Fabrik.Testlabor;
using static PowerScenes;

/// <summary>
/// Die zwei Szenen des Testlabors zu Kraftwerk 3 auf echten Karten, gebaut von "labor vorlagen ORDNER" (LabScenes.Write). Beide zeigen denselben Hof: Ein Splitter teilt den Kohlenstaub
/// zwischen Kraftwerk 2 und Kraftwerk 3, einmal mit und einmal ohne Wasseraufbereitung. Ob sie noch zeigen, wonach ihre Frage fragt, prüft Run.
/// </summary>
static class PurifierScenes
{
    const int Second = World.TicksPerSecond;
    /// <summary>Die erste passende Karte, und so viele probiert die Suche höchstens. Auch wenn keine passt, steht das nach einer Minute fest. Von diesen vierzig passen drei.</summary>
    const int FirstMap = 14, Maps = 40;
    /// <summary>Hier steht die Aufbereitung, oder hier ist die Lücke dafür. Alle Maße im Hof zählen vom Splitter aus.</summary>
    const int CleanX = 6, CleanY = 4;
    /// <summary>Hier steht die Figur. Der Zettel liegt dann genau links neben Kraftwerk 2, und der Rest passt darunter und daneben ins Bild.</summary>
    const int StandX = 7, StandY = 0;

    public static void Write(Action<string, World> save)
    {
        var both = FirstOf("kraftwerk3 und reinwasser", FirstMap, Maps, seed => Yard(seed, true) is { } with && Yard(seed, false) is { } without ? new[] { with, without } : null);
        save("kraftwerk3", both[0]); save("reinwasser", both[1]);
    }

    // ---- Der Hof ----

    /// <summary>Rechts vom Splitter: oben Kraftwerk 2, unten Kraftwerk 3, beide mit zwei Pumpen an derselben Stelle. Dem einen reicht dazwischen ein Rohr, das andere braucht dort die Aufbereitung.</summary>
    static List<(EntityKind Kind, int X, int Y, Dir Dir)> Halls()
    {
        var all = new List<(EntityKind, int, int, Dir)>(); void Add(EntityKind k, int x, int y, Dir d = Dir.East) => all.Add((k, x, y, d));
        Add(EntityKind.Splitter, 0, 0); Add(EntityKind.Belt, 0, -1, Dir.North); Add(EntityKind.Belt, 0, -2); Add(EntityKind.Belt, 0, 1, Dir.South); Add(EntityKind.Belt, 0, 2);
        Add(EntityKind.Plant2, 1, -5); Add(EntityKind.Plant3, 1, 2); Add(EntityKind.Purifier, CleanX, CleanY, Dir.West);
        foreach (int x in new[] { 9, 11 }) { Add(EntityKind.WellPump, x, -6, Dir.West); Add(EntityKind.WellPump, x, 4); } // die oberen gedreht, dann liegt ihr Rohr hinter ihnen und nicht davor
        Add(EntityKind.Pole, 0, -3); Add(EntityKind.Pole, 8, -4); Add(EntityKind.Pole, 8, 3);
        for (int y = -2; y <= 2; y++) Add(EntityKind.Cable, 5, y);
        for (int x = 6; x < 13; x++) Add(EntityKind.Cable, x, 1);
        return all;
    }
    static readonly (int X, int Y)[][] Pipes = [[(3, -6), (8, -6)], [(3, 6), (5, 6), (5, 5)]];

    /// <summary>Links davon vier Minen mit ihren Mühlen an einem Band, je nach Kohlefeld auf beiden Seiten oder alle darunter. Höher als hier liegt schon der Zettel.</summary>
    static List<(EntityKind Kind, int X, int Y, Dir Dir)> Pit(bool both, int at, int row)
    {
        var all = new List<(EntityKind, int, int, Dir)>(); void Add(EntityKind k, int x, int y, Dir d) => all.Add((k, x, y, d));
        for (int x = at; x < (row == 0 ? 0 : -1); x++) Add(EntityKind.Belt, x, row, Dir.East);
        for (int y = row; y != 0; y -= Math.Sign(row)) Add(EntityKind.Belt, -1, y, row > 0 ? Dir.North : Dir.South);
        if (row != 0) Add(EntityKind.Belt, -1, 0, Dir.East);
        foreach (int x in both ? new[] { 0, 2 } : [0, 2, 5, 7])
        {
            Add(EntityKind.Mill, at + x, row + 1, Dir.North); Add(EntityKind.Miner, at + x, row + 3, Dir.North);
            if (both) { Add(EntityKind.Mill, at + x, row - 2, Dir.South); Add(EntityKind.Miner, at + x, row - 4, Dir.South); }
        }
        Add(EntityKind.Pole, at + 4, row + 2, Dir.East); if (both) Add(EntityKind.Pole, at + 4, row - 2, Dir.East);
        return all;
    }

    /// <summary>
    /// Der Hof links neben einer Stadt, und zwar dort, wo man am meisten von ihr sieht. Es muss eine sein, die abends nicht mehr braucht als am Tag: Jede andere wächst über Tag so weit,
    /// dass sie abends im Dunkeln säße.
    /// </summary>
    static World? Yard(int seed, bool clean)
    {
        var w = new Site(seed, Biomes.Meadow, Difficulty.Easy).World; var halls = Halls(); (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet) = (1_000_000, true, MillRules.CoalToUnlock, true);
        foreach (var t in new[] { Tech.Waterworks, Tech.Purification, Tech.Blasting, Tech.FastMills }) w.Learn(t);
        var pits = (from both in new[] { true, false } from row in both ? new[] { 1, 2 } : [0, 1, 2, -1] from at in Enumerable.Range(-10, both ? 5 : 2).Reverse() select Pit(both, at, row)).ToList();
        bool Free(List<(EntityKind Kind, int X, int Y, Dir Dir)> parts, int ox, int oy) => parts.TrueForAll(o => w.InBounds(ox + o.X, oy + o.Y) && w.Fits(o.Kind, ox + o.X, oy + o.Y));
        bool Rich(List<(EntityKind Kind, int X, int Y, Dir Dir)> parts, int ox, int oy) => parts.Where(o => o.Kind == EntityKind.Miner).Sum(o => w.CoalUnder(ox + o.X, oy + o.Y)) >= 15; // so viel verbrennen beide zusammen, wenn sie voll laufen
        (int Seen, int X, int Y, City? City, int Pit) best = (49, 0, 0, null, 0);
        foreach (var c in w.Cities.Where(c => c.Type.Id != "kurort" && c.Type.EveningPercent <= 100)) for (int y = c.Y - 6; y < c.Y + c.Layout.Height + 6; y++) for (int x = c.X - 20; x <= c.X - 13; x++)
        {
            int seen = Seen(new View(x + StandX, y + StandY), c); if (seen <= best.Seen || !Free(halls, x, y)) continue;
            int pit = pits.FindIndex(p => Free(p, x, y) && Rich(p, x, y)); if (pit >= 0) best = (seen, x, y, c, pit);
        }
        if (best.City is not { } city) return null;
        Buy(w, Upgrade.MinerSpeed, World.MaxUpgradeLevel); Buy(w, Upgrade.BeltSpeed, 4); Buy(w, Upgrade.CableCapacity, 5); // vier Minen und ein Band reichen so für beide
        foreach (var o in pits[best.Pit].Concat(halls)) if ((clean || o.Kind != EntityKind.Purifier) && !w.TryPlace(o.Kind, best.X + o.X, best.Y + o.Y, o.Dir)) return null;
        foreach (var line in Pipes) if (!OilTests.Draw(w, [.. line.Select(o => (best.X + o.X, best.Y + o.Y))])) return null;
        if (!Link(w, w.CableAt(best.X + 12, best.Y + 1)!, city)) return null;
        (w.Player.X, w.Player.Y) = (w.Player.PrevX, w.Player.PrevY) = (best.X + StandX + 0.5, best.Y + StandY + 0.5);
        var (two, three) = (w.Plants[0], w.Plants[1]); two.Coal = 20; Size(city, 56_000); // ab hier ernährt sich der Hof selbst
        long morning = World.DayTicks - 20 * Second; while (w.Tick < morning) w.Step();
        if (two.LoadKw == 0 || three.Dust < three.Spec.Capacity * 3 / 4 || clean != city.FullyLit || clean != three.LoadKw > two.LoadKw) return null;
        w.Money = 5_000; if (!clean) w.HireForTest(1); return w; // in die Lücke reicht die Figur selbst, alles andere baut der Gehilfe
    }

    // ---- Zeigen sie noch, wonach sie fragen? ----

    public static void Run(Checker check, LabCatalog lab)
    {
        World Load(string id) { var w = SaveGame.Read(File.ReadAllText(lab.PathOf(lab.Find(id)!))); w.Step(); return w; }
        void Frames(string id, World w)
        {
            var v = new View((int)w.Player.X, (int)w.Player.Y); var c = Town(w); var all = w.Plants.Concat<Entity>(w.Miners).Concat(w.Mills).Concat(w.WaterPumps).Concat(w.Boosters).Concat(w.Splitters).Concat(w.Belts).ToList(); var away = all.Where(e => !v.Shows(e)).ToList();
            check($"Szene {id}: Beim Öffnen stehen beide Kraftwerke, Minen, Mühlen und Pumpen im Bild, und von der Stadt mindestens die Hälfte", away.Count == 0 && w.Plants.Count == 2 && w.Miners.Count == 4 && w.Mills.Count == 4 && w.WaterPumps.Count == 4 && Seen(v, c) >= 50, $"Häuser {Seen(v, c)} %, nicht im Bild {string.Join(", ", away.Select(e => $"{e.Kind} {e.X} {e.Y}"))}");
        }

        var w = Load("kraftwerk3"); Frames("kraftwerk3", w); var (two, three, c, hub) = (w.Plants.First(p => p.Kind == EntityKind.Plant2), w.Plants.First(p => p.Kind == EntityKind.Plant3), Town(w), w.Splitters[0]);
        int dark = 0, uneven = 0, weak = 0, runs = 0; double up = 0, down = 0;
        for (int s = 0; s < 20 * 60; s++)
        {
            Go(w, 1); if (!c.FullyLit) dark++; if (w.Miners.Any(m => m.Power < 100) || w.Mills.Any(m => m.Power < 100) || w.WaterPumps.Any(p => p.Power < 100) || w.Boosters[0].Power < 100) weak++;
            if (three.LoadKw * 100L < two.LoadKw * 130L) uneven++;
            up += w.RateOf(hub.Out(hub.IndexOf(Dir.North))); down += w.RateOf(hub.Out(hub.IndexOf(Dir.South)));
        }
        check("  zwanzig Minuten lang bekommen beide gleich viel Kohlenstaub, und Kraftwerk 3 macht daraus ein Drittel mehr Strom", uneven == 0 && up > 1_000 && Math.Abs(up - down) < up * 0.03, $"{up / 1200:0.00} und {down / 1200:0.00} kg/s, {two.LoadKw / 1000.0:0.0} und {three.LoadKw / 1000.0:0.0} MW");
        check("  nur Kraftwerk 3 hängt an der Aufbereitung, und alles bleibt hell und hat Strom", dark == 0 && weak == 0 && w.Boosters is [{ Cleans: true } b] && three.Ports[0].Net == b.Out.Net && two.Ports[0].Net != b.Out.Net && two.Ports[0].Net != b.In.Net, $"{dark} s dunkel, {weak} s zu wenig Strom");

        w = Load("reinwasser"); Frames("reinwasser", w); three = w.Plants.First(p => p.Kind == EntityKind.Plant3); var (gx, gy) = (three.X + CleanX - 1, three.Y + CleanY - 2);
        var lit = Lit(w, Town(w), 120, () => { if (three.LoadKw > 0) runs++; });
        check("  Kraftwerk 3 steht, obwohl Staub und Pumpen mit Strom da sind, und der Grund ist die fehlende Aufbereitung", runs == 0 && lit.Max() < 60 && w.Boosters.Count == 0 && three.Dust > three.Spec.Capacity * 3 / 4 && w.WaterPumps.All(p => p.Power == 100) && w.WaterLackOf(three) == WaterLack.NoPurifier, $"hell {lit.Max()} %, {three.Dust} kg Staub, {w.WaterLackOf(three)}");
        foreach (bool quick in new[] { false, true }) // der naheliegende erste Versuch: die Lücke nur mit Rohr schließen, einmal zügig gezogen und einmal so, dass jedes Stück gleich steht
        {
            w = Load("reinwasser"); bool laid = true;
            for (int x = gx; x < gx + 2; x++) { laid &= w.TryPlan(EntityKind.Pipe, x, gy + 1, Dir.East, PipeRules.Drawn); if (!quick) Wait(w); }
            bool mixed = w.PipeClash(gx + 2, gy + 1, Dir.East, PipeRules.Drawn) is (Fluid.Water, Fluid.Pure) or (Fluid.Pure, Fluid.Water), last = w.TryPlan(EntityKind.Pipe, gx + 2, gy + 1, Dir.East, PipeRules.Drawn); int open = w.Orders.Count; Wait(w);
            check($"  nur mit Rohr geht es nicht, und das steht {(quick ? "auch beim zügigen" : "beim langsamen")} Ziehen gleich da, statt dass ein Stück ewig auf den Bau wartet", laid && mixed && !last && w.Orders.Count == 0, $"{open} vorgemerkt, am Ende {w.Orders.Count}");
        }
        // Nachrüsten wie mit der Maus: einmal von dort, wo die Figur steht, einmal ist sie schon weggelaufen, und der Gehilfe muss hin
        foreach (bool far in new[] { false, true })
        {
            w = Load("reinwasser"); three = w.Plants.First(p => p.Kind == EntityKind.Plant3); var v = new View((int)w.Player.X, (int)w.Player.Y); long money = w.Money;
            if (far) w.Player.X = w.Player.PrevX = w.Player.X + 15;
            bool asked = v.Shows(gx, gy, 3, 3) && w.TryPlan(EntityKind.Purifier, gx, gy, Dir.West), late = w.Orders.Count > 0; int took = Wait(w); long cost = money - w.Money;
            lit = Lit(w, Town(w), 20 * 60); int bright = lit.FindIndex(p => p == 100);
            check($"  mit einer in der Lücke, {(far ? "vom Gehilfen" : "von der Figur")} gebaut, läuft es an, und die ganze Stadt wird hell und bleibt es", asked && late == far && took < 20 && cost is > 0 and < 1_000 && bright is >= 0 and < 30 && lit.Skip(bright).All(p => p == 100) && three.LoadKw > 30_000, $"gebaut nach {took} s für {cost} $, ganz hell {bright + 1} s danach, {three.LoadKw / 1000.0:0.0} MW");
        }
    }
}
