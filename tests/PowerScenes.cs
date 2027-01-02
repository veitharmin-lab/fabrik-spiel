using Fabrik.Sim;
using Fabrik.Testlabor;

/// <summary>
/// Die Stromszenen des Testlabors auf echten Karten, gebaut von "labor vorlagen ORDNER" (LabScenes.Write). Jede zeigt in den ersten ein bis zwei Minuten,
/// wonach ihre Frage fragt, und alles Wichtige steht beim Öffnen im Bild. Ob das so bleibt, prüft Run.
/// </summary>
static class PowerScenes
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second;
    /// <summary>So viele Karten probiert eine Szene höchstens. Findet sie keine, ist etwas kaputt, und das soll man lesen können, statt endlos zu warten.</summary>
    const int Maps = 100;

    /// <summary>Jede Szene nimmt die erste Karte ab einer festen Nummer, auf der sie zeigt, was sie soll. Ändert sich eine Regel, findet sie sich selbst eine andere.</summary>
    public static void Write(Action<string, World> save)
    {
        void Make(string name, int first, Func<int, World?> build) => save(name, FirstOf(name, first, Maps, build));
        Make("windpark", 8, WindPark); Make("speicher", 45, Buffer); Make("nacht", 13, Night); Make("abend", 24, Evening); Make("solar", 16, Tower);
        Make("oel", 9, Refinery); Make("ausbau", 67, Stages); Make("abriss", 45, Works); Make("kurort", 20, Spa);
    }

    /// <summary>Die erste Karte, auf der die Szene gelingt. Sonst steht in der Meldung, welche Szene es ist und wo sie gebaut wird.</summary>
    internal static T FirstOf<T>(string name, int first, int maps, Func<int, T?> build, [System.Runtime.CompilerServices.CallerFilePath] string file = "") where T : class
    {
        for (int seed = first; seed < first + maps; seed++) if (build(seed) is { } found) return found;
        throw new InvalidOperationException($"Szene {name}: Auf {maps} Karten ab Nummer {first} zeigt keine, was sie soll. Der Bau der Szene in {Path.GetFileName(file)} passt nicht mehr zu den Regeln.");
    }

    // ---- Was man beim Öffnen sieht ----

    /// <summary>Der Ausschnitt um die Figur bei 1600x900, in Feldern. Oben und unten liegen die Leisten, oben links der Zettel mit der Frage.</summary>
    internal readonly record struct View(int X, int Y)
    {
        public bool Shows(int x, int y, int w = 1, int h = 1) => x >= X - 17 && x + w <= X + 18 && y >= Y - 7 && y + h <= Y + 7 && !(x < X - 6 && y < Y - 3);
        public bool Shows(Entity e) => Shows(e.X, e.Y, e.Size, e.Size);
    }

    /// <summary>So viele Häuser der Stadt sieht man von hier, in Prozent.</summary>
    internal static int Seen(View v, City c) => 100 * c.Layout.Lots.Count(l => v.Shows(c.X + l.X, c.Y + l.Y, l.W, l.H)) / c.Layout.Lots.Count;

    /// <summary>Stellt die Figur so, dass alles davon im Bild ist und möglichst viel von der Stadt. Falsch, wenn es nicht zusammen hineinpasst.</summary>
    static bool Frame(World w, City c, int least, IEnumerable<Entity> must)
    {
        var all = must.ToList(); var best = (Seen: least - 1, X: 0, Y: 0); var (x0, y0) = ((int)all.Average(e => e.X), (int)all.Average(e => e.Y));
        for (int y = y0 - 14; y <= y0 + 14; y++) for (int x = x0 - 30; x <= x0 + 30; x++)
        {
            var v = new View(x, y); if (!w.InBounds(x, y) || w.At(x, y) != null || w.CableAt(x, y) != null || w.PipeAt(x, y) != null || !w.Fits(EntityKind.Belt, x, y) || !all.TrueForAll(v.Shows)) continue;
            if (w.Turbines.Any(t => t.X <= x + 1 && t.X + t.Size > x - 1 && t.Y > y && t.Y < y + 7) || w.SunTowers.Any(t => t.X <= x && t.X + 4 > x && t.Y > y && t.Y < y + 5)) continue; // dahinter sähe man sie nicht
            int seen = Seen(v, c); if (seen > best.Seen) best = (seen, x, y);
        }
        if (best.X == 0) return false;
        (w.Player.X, w.Player.Y) = (w.Player.PrevX, w.Player.PrevY) = (best.X + 0.5, best.Y + 0.5); return true;
    }

    // ---- Bauen ----

    internal static void Go(World w, int seconds) { for (int i = 0; i < seconds * Second; i++) w.Step(); }
    /// <summary>Läuft bis zu diesem Tick. Anfangs schaufelt jemand nach, wie im Spiel auch.</summary>
    static void Until(World w, long tick) { while (w.Tick < tick) { if (w.Tick < 3 * Minute && w.Tick % Minute == 0) foreach (var p in w.Plants) p.Coal = Math.Max(p.Coal, 20); w.Step(); } }

    /// <summary>Eine echte Karte mit Wasserregel und reichlich Geld zum Bauen. Was es kostet, zählt hier nicht.</summary>
    static Site Open(int seed, Biome biome, Difficulty how = Difficulty.Easy, params Tech[] known)
    {
        var site = new Site(seed, biome, how); var w = site.World; (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet, w.BlueprintsFree) = (1_000_000_000, true, MillRules.CoalToUnlock, true, true);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) w.CountBuilt(EntityKind.Turbine);
        foreach (var t in known) w.Learn(t);
        return site;
    }
    /// <summary>So groß, dass die Stadt am Tag ungefähr so viel braucht.</summary>
    internal static void Size(City c, int kw) { int n = 0; do c.SetSteps(++n); while (c.DayKw < kw && n < c.MaxSteps); }
    internal static void Buy(World w, Upgrade u, int times) { for (int i = 0; i < times; i++) w.TryBuy(u); }

    /// <summary>Kohlekraftwerk mit Minen, Masten, Kabel zur Stadt und so viel Wasser, wie es voll braucht. Null ohne Platz.</summary>
    static Plant? Coal(Site site, City c, EntityKind kind, int mines, int reach = 60, double? nearX = null, double? nearY = null)
    {
        var w = site.World;
        return site.Find(kind, mines, nearX ?? Site.Middle(c, true), nearY ?? Site.Middle(c, false), reach, mines * 7 / 2) is { } line && site.Build(line) is { } p && site.Connect(p, c) > 0 && LabScenes.Water(w, p) ? p : null;
    }

    /// <summary>Ein Windrad ragt mit Mast und Flügeln nach hinten über alles, was dort steht. Vor einer Batterie nähme es die Sicht auf ihren Füllstand.</summary>
    static bool Hides(EntityKind turbine, int x, int y, Entity e)
    {
        var (up, wide) = turbine == EntityKind.Turbine2 ? (6, 2.2) : (4, 1.3); // so weit in Feldern, über dem Sockel und zu beiden Seiten
        return y > e.Y && y - up < e.Y + e.Size && Math.Abs(x + World.SizeOf(turbine) / 2.0 - e.X - e.Size / 2.0) < wide + e.Size / 2.0;
    }

    /// <summary>Stellt etwas möglichst nah an diesen Punkt und hängt es an das nächste Kabel. Das Bild ist breiter als hoch, deshalb zählt auf und ab doppelt.</summary>
    static Source? Near(Site site, EntityKind k, double x, double y, int reach, int minYield = 0)
    {
        var w = site.World; int size = World.SizeOf(k);
        bool Free(int px, int py) { for (int cy = py - 1; cy <= py + size; cy++) for (int cx = px - 1; cx <= px + size; cx++) if (w.At(cx, cy) != null || w.CableAt(cx, cy) != null || w.PipeAt(cx, cy) != null || w.HasCoal(cx, cy)) return false; return w.Fits(k, px, py); }
        foreach (var (px, py) in (from py in Enumerable.Range((int)y - reach, 2 * reach) from px in Enumerable.Range((int)x - reach, 2 * reach)
                                  let dx = px + size / 2.0 - x let dy = 2 * (py + size / 2.0 - y) let d = dx * dx + dy * dy where d <= reach * reach orderby d select (px, py)))
        {
            if (!Free(px, py) || k is EntityKind.Turbine or EntityKind.Turbine2 && (w.YieldAt(k, px, py) < minYield || w.Batteries.Any(b => Hides(k, px, py, b)))) continue;
            if (World.NeedsPiece(k)) w.GivePieces(k, 1);
            if (!w.TryPlace(k, px, py, Dir.East)) return null;
            var s = (Source)w.At(px, py)!; if (site.Attach(s) >= 0) return s;
            w.Remove(px, py); if (World.NeedsPiece(k)) w.GivePieces(k, -1);
        }
        return null;
    }

    /// <summary>
    /// Der Augenblick vor einer Flaute, mitten am Tag, damit nur der Wind mitspielt: So viele Sekunden weht es noch mit so viel Prozent, anderthalb Minuten nach
    /// dem Öffnen kaum noch, und dabei bleibt es eine gute Minute. -1, wenn das in zwei Tagen nicht vorkommt.
    /// </summary>
    static long Calm(int seed, int strong, int lead)
    {
        for (long t = 4 * Minute; t < 2 * World.DayTicks; t += WindRules.Hold)
        {
            int day = (int)((t + World.DayTicks / 20) % World.DayTicks); bool fits = day > World.DayTicks / 20 && day < World.DayTicks * 48 / 100;
            for (int s = 0; fits && s <= lead; s += 5) fits = WindRules.At(seed, t + s * Second) >= strong;
            for (int s = 95; fits && s <= 170; s += 5) fits = WindRules.At(seed, t + s * Second) <= WindRules.CalmMost;
            if (fits) return t;
        }
        return -1;
    }

    // ---- Die Szenen ----

    /// <summary>Die erste Stadt lebt zum größten Teil vom Wind. Erst weht es kräftig, dann kommt die Flaute, und nur was das Kohlekraftwerk schafft, bleibt hell.</summary>
    internal static World? WindPark(int seed)
    {
        long calm = Calm(seed, 60, 20); if (calm < 0) return null;
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy, Tech.SmokeFilters, Tech.Wind); var w = site.World; var c = w.City;
        Buy(w, Upgrade.CableCapacity, 5); Buy(w, Upgrade.Wind, 3);
        if (Coal(site, c, EntityKind.Plant, 4, 34) is not { } p) return null;
        int side = p.X > c.X ? 1 : -1; var mills = new List<Entity>();
        for (int i = 0; i < 5; i++) if (Near(site, i % 2 == 0 ? EntityKind.Turbine2 : EntityKind.Turbine, Site.Middle(c, true) + side * 12, Site.Middle(c, false) + 1, 26, 45) is { } t) mills.Add(t); else return null;
        if (!Frame(w, c, 50, mills.Take(4).Append(p))) return null;
        Until(w, calm - 20 * Second); Size(c, 30_000);
        Until(w, calm); w.Money = 5_000; return w;
    }

    /// <summary>Kohle, Windräder und Batterien an der ersten Stadt. Erst bläst es mehr Strom, als sie braucht, und die Batterien laden. In der Flaute geben sie ihn zurück, und es bleibt hell.</summary>
    internal static World? Buffer(int seed)
    {
        long calm = Calm(seed, 60, 20); if (calm < 0) return null;
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy, Tech.SmokeFilters, Tech.Wind, Tech.Batteries); var w = site.World; var c = w.City;
        Buy(w, Upgrade.CableCapacity, 5); Buy(w, Upgrade.Wind, 8); Buy(w, Upgrade.Plant1, 1);
        if (Coal(site, c, EntityKind.Plant, 6, 34) is not { } p) return null;
        int side = p.X > c.X ? 1 : -1; var parts = new List<Entity> { p }; double x = Site.Middle(c, true) + side * 12, y = Site.Middle(c, false) + 1;
        foreach (var k in new[] { EntityKind.Battery, EntityKind.Battery, EntityKind.Battery, EntityKind.Turbine2, EntityKind.Turbine2, EntityKind.Turbine2, EntityKind.Turbine }) if (Near(site, k, x, y, 26, 45) is { } s) parts.Add(s); else return null;
        if (!Frame(w, c, 40, parts.Take(6).Concat(w.Miners))) return null;
        Until(w, calm - 20 * Second); Size(c, 22_000);
        foreach (var b in w.Batteries) b.Stored = BatteryRules.Capacity * 61 / 100; // knapp unter dem fünften von sechs Leuchtstreifen: Den gewinnen alle drei zugleich, wenn sie laden, und verlieren ihn, wenn sie liefern
        Until(w, calm); if (w.ChargeKw < 18_000) return null;
        w.Money = 5_000; w.GivePieces(EntityKind.Turbine, 2); w.GivePieces(EntityKind.Battery, 1); w.SetBar(6, EntityKind.Turbine); w.SetBar(7, EntityKind.Battery); return w;
    }

    /// <summary>Kohle und ein Solarfeld ohne Speicher. Es wird Abend, und was die Sonne trug, geht aus. Die Fabrik und der Rest der Stadt laufen mit Kohle durch die Nacht.</summary>
    internal static World? Night(int seed)
    {
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy, Tech.SmokeFilters, Tech.Solar); var w = site.World; var c = w.City;
        Buy(w, Upgrade.CableCapacity, 5); Buy(w, Upgrade.Sun, 8); Buy(w, Upgrade.Plant1, 2);
        if (Coal(site, c, EntityKind.Plant, 6, 34) is not { } p) return null;
        int side = p.X > c.X ? 1 : -1; if (Tile(site, Site.Middle(c, true) + side * 13, Site.Middle(c, false) + 2, 20) is not { } v) return null;
        if (!Frame(w, c, 25, w.Modules.Append<Entity>(v).Append(p))) return null;
        Until(w, SunRules.Sunset - Minute - World.DayTicks / 20 - 20 * Second); Size(c, 18_000);
        Until(w, SunRules.Sunset - Minute - World.DayTicks / 20); w.Money = 5_000; return w;
    }

    /// <summary>Zwei Reihen Module, und am Rand, wo das Kabel herankommt, ihr Wechselrichter.</summary>
    static Inverter? Tile(Site site, double x, double y, int reach)
    {
        var w = site.World; const int wide = 4, last = 2 * wide - 1;
        foreach (var (px, py) in (from py in Enumerable.Range((int)y - reach, 2 * reach) from px in Enumerable.Range((int)x - reach, 2 * reach)
                                  let dx = px + 1.5 * wide - x let dy = 2 * (py + 3 - y) let d = dx * dx + dy * dy where d <= reach * reach orderby d select (px, py)))
            foreach (int at in new[] { last, wide, 0, wide - 1 }) // der Wechselrichter liegt an einer Ecke
            {
                bool free = true; for (int cy = py - 1; free && cy <= py + 6; cy++) for (int cx = px - 1; free && cx <= px + 3 * wide; cx++) free = w.At(cx, cy) == null && w.CableAt(cx, cy) == null && w.PipeAt(cx, cy) == null;
                for (int i = 0; free && i <= last; i++) free = w.Fits(i == at ? EntityKind.Inverter : EntityKind.Module, px + 3 * (i % wide), py + 3 * (i / wide));
                if (!free) break;
                w.GivePieces(EntityKind.Module, last); for (int i = 0; i <= last; i++) w.TryPlace(i == at ? EntityKind.Inverter : EntityKind.Module, px + 3 * (i % wide), py + 3 * (i / wide), Dir.East);
                if (site.Attach(w.Inverters[^1]) >= 0) return w.Inverters[^1];
                for (int i = 0; i <= last; i++) w.Remove(px + 3 * (i % wide), py + 3 * (i / wide));
            }
        return null;
    }

    /// <summary>Eine Wohnstadt kurz vor dem Abend. Am Tag reicht ihr Kraftwerk gut, doch der Bedarf steigt um die Hälfte, und nach einer guten Minute ist es zu wenig.</summary>
    internal static World? Evening(int seed)
    {
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy); var w = site.World; if (w.Cities.FirstOrDefault(c => c.Type.Id == "wohnstadt") is not { } c) return null;
        Buy(w, Upgrade.CableCapacity, 5);
        if (Coal(site, c, EntityKind.Plant2, 8, 44) is not { } p) return null;
        if (!Frame(w, c, 30, [p])) return null;
        long start = World.DayTicks * 58 / 100 - 20 * Second - World.DayTicks / 20;
        Until(w, start - 20 * Second); Size(c, 21_000);
        Until(w, start); w.Money = 5_000; return w;
    }

    /// <summary>Ein Kurort, der weiter wachsen könnte, und sein Kraftwerk mit Schornstein steht zu nah. Strom ist genug da, daran liegt es nicht.</summary>
    internal static World? Spa(int seed)
    {
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy, Tech.SmokeFilters); var w = site.World; if (w.Cities.Take(5).FirstOrDefault(c => c.Type.Id == "kurort") is not { } c) return null;
        Buy(w, Upgrade.CableCapacity, 4); Buy(w, Upgrade.Plant1, 3); Buy(w, Upgrade.MinerSpeed, 1);
        if (Coal(site, c, EntityKind.Plant, 6, 44) is not { } p) return null;
        if (!Frame(w, c, 30, w.Miners.Append<Entity>(p))) return null;
        if (Coal(site, w.City, EntityKind.Plant, 4, 60) == null) return null;
        Until(w, 5 * Minute); Size(c, 12_000); w.City.SetSteps(7);
        Go(w, 20); w.Money = 5_000; return w;
    }

    /// <summary>Zwei Kraftwerke mit Minen, Masten und Pumpen an einer Stadt, beide werden gebraucht. Je nachdem, was man einrahmt, fällt etwas anderes aus.</summary>
    internal static World? Works(int seed)
    {
        var site = Open(seed, Biomes.Meadow); var w = site.World; var c = w.City;
        Buy(w, Upgrade.CableCapacity, 3); Buy(w, Upgrade.Plant1, 1);
        if (Coal(site, c, EntityKind.Plant, 4, 34) is not { } p) return null;
        if (Coal(site, c, EntityKind.Plant, 4, 30, p.X, p.Y) is not { } q) return null;
        if (!Frame(w, c, 15, w.Miners.Append<Entity>(p).Append(q))) return null;
        long morning = World.DayTicks - 20 * Second; // der zweite Morgen, damit bis zum Abend viel Zeit bleibt
        Until(w, morning - 20 * Second); Size(c, 20_000);
        Until(w, morning); w.Money = 5_000; w.HireForTest(3); return w; // mit Gehilfen, denn die Figur reicht nur vier Felder weit, und die Folge soll man gleich nach dem Klick sehen
    }

    /// <summary>Kürzester Weg für ein Kabel von diesem Gebäude zu einem Anschluss der Stadt.</summary>
    internal static bool Link(World w, Entity from, City c)
    {
        var before = new Dictionary<(int x, int y), (int x, int y)?>(); var queue = new Queue<(int x, int y)>();
        void Visit(int x, int y, (int, int)? was) { if (w.InBounds(x, y) && w.At(x, y) == null && w.Fits(EntityKind.Cable, x, y) && before.TryAdd((x, y), was)) queue.Enqueue((x, y)); }
        for (int i = 0; i < from.Size; i++) { Visit(from.X + from.Size, from.Y + i, null); Visit(from.X - 1, from.Y + i, null); Visit(from.X + i, from.Y + from.Size, null); Visit(from.X + i, from.Y - 1, null); }
        while (before.Count < 6000 && queue.TryDequeue(out var at))
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                var (x, y) = (at.x + d.Dx(), at.y + d.Dy());
                if (w.At(x, y) != c || !c.IsSocket(x, y, d.Opposite())) { Visit(x, y, at); continue; }
                for ((int x, int y)? k = at; k != null; k = before[k.Value]) w.TryPlace(EntityKind.Cable, k.Value.x, k.Value.y, Dir.East);
                return true;
            }
        return false;
    }

    /// <summary>Ein Sonnenturm mit Spiegeln und zwei Sandspeichern, von denen die Stadt allein lebt. Vor Sonnenuntergang füllen sie sich noch, danach zehrt die Stadt von ihnen.</summary>
    internal static World? Tower(int seed)
    {
        var site = Open(seed, Biomes.Desert, Difficulty.Easy, Tech.SmokeFilters, Tech.Solar, Tech.SunTower); var w = site.World; var c = w.City; Buy(w, Upgrade.CableCapacity, 3);
        var (mx, my) = ((int)Site.Middle(c, true), (int)Site.Middle(c, false));
        foreach (var (tx, ty, side) in from dx in Enumerable.Range(13, 8) from side in new[] { -1, 1 } from dy in Enumerable.Range(-6, 13) orderby dx * 2 + Math.Abs(dy) select (mx + side * dx - 2, my + dy - 2, side))
        {
            int sx = side < 0 ? tx + 4 : tx - 3; bool free = true;
            for (int y = ty - 3; free && y < ty + 7; y++) for (int x = tx - 4; free && x < tx + 8; x++) free = w.Fits(EntityKind.Belt, x, y) && w.At(x, y) == null;
            if (!free || !w.Fits(EntityKind.SunTower, tx, ty)) continue;
            w.TryPlace(EntityKind.SunTower, tx, ty, Dir.East); w.TryPlace(EntityKind.SandStore, sx, ty - 1, Dir.East); w.TryPlace(EntityKind.SandStore, sx, ty + 2, Dir.East);
            if (w.SandStores.Count < 2 || !Link(w, w.SandStores[1], c) || site.Attach(w.SandStores[0]) < 0) return null;
            var tower = w.SunTowers[0]; foreach (var o in w.SandStores) o.Stored = o.Capacity * 45 / 100; w.Step();
            // Ein Mast am Kabel, damit der Turm seine Förderbänder betreiben kann
            foreach (var o in w.Cables.ToList()) for (var d = Dir.East; d <= Dir.North && tower.Feeder == null; d++)
                if (Pole.DistanceTo(o.X + d.Dx(), o.Y + d.Dy(), tx, ty, tower.Size) <= PoleRules.Reach && w.At(o.X + d.Dx(), o.Y + d.Dy()) == null && w.CableAt(o.X + d.Dx(), o.Y + d.Dy()) == null && w.TryPlace(EntityKind.Pole, o.X + d.Dx(), o.Y + d.Dy(), Dir.East)) w.Step();
            if (tower.Feeder is not { Live: true }) return null;
            if (!Frame(w, c, 30, w.SandStores.Append<Entity>(tower))) return null;
            var v = new View((int)w.Player.X, (int)w.Player.Y); int seen = 0;
            foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, v.X - 20, v.Y - 10, v.X + 20, v.Y + 10)) if (Math.Abs(x - v.X) > 2 || Math.Abs(y - v.Y) > 2) { w.GivePieces(EntityKind.Mirror, 1); if (w.TryPlace(EntityKind.Mirror, x, y, Dir.East) && v.Shows(x, y, 2, 2)) seen++; }
            w.Step(); if (seen < 18) return null;
            long start = SunRules.Sunset - 150 * Second - World.DayTicks / 20;
            Size(c, 12_000); Until(w, start - 20 * Second); Size(c, 12_000); foreach (var s in w.SandStores) s.Stored = s.Capacity * 45 / 100;
            Until(w, start); w.Money = 5_000; return w;
        }
        return null;
    }

    /// <summary>
    /// Die ganze Kette in einem Bild: zwei Pumpen, ein Tank, die Kolonne, dahinter oben die Dieselgeneratorfarm und unten das Ölkraftwerk, beide an einem Kabel zur Stadt.
    /// Liegt die Stadt auf der anderen Seite, steht alles auf dem Kopf.
    /// </summary>
    internal static World? Refinery(int seed)
    {
        var site = Open(seed, Biomes.Meadow, Difficulty.Easy, Tech.SmokeFilters, Tech.Blasting, Tech.Oil, Tech.Gas); var w = site.World; w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        Buy(w, Upgrade.CableCapacity, 5);
        for (int gap = 20; gap < 28; gap++) foreach (var c in w.Cities.Where(c => c.Type.Id != "kurort")) for (int oy = c.Y - 6; oy < c.Y + c.Layout.Height + 6; oy++) foreach (int s in new[] { 1, -1 })
        {
            int ox = s > 0 ? c.X - gap - 2 : c.X + c.Layout.Width + gap + 1;
            (int X, int Y) At(int x, int y, int size = 1) => s > 0 ? (ox + x, oy + y) : (ox - x - size + 1, oy - y - size + 1);
            var parts = new List<(EntityKind Kind, int X, int Y, Dir Dir)>(); var front = s > 0 ? Dir.East : Dir.West;
            void Add(EntityKind k, int x, int y) { var (px, py) = At(x, y, World.SizeOf(k)); parts.Add((k, px, py, front)); }
            Add(EntityKind.Pump, 0, 1); Add(EntityKind.Pump, 0, 3); Add(EntityKind.Tank, 6, 1); Add(EntityKind.Column, 10, 2); Add(EntityKind.MotorHall, 17, -1); Add(EntityKind.OilPlant, 17, 5);
            Add(EntityKind.Pole, 4, 2); Add(EntityKind.Pole, 8, 5); Add(EntityKind.Pole, 16, 3); for (int y = 0; y <= 6; y++) Add(EntityKind.Cable, 20, y);
            if (!parts.Take(2).All(o => w.InBounds(o.X, o.Y) && w.InBounds(o.X + 1, o.Y + 1) && w.OilUnder(o.X, o.Y).Cells == 4) || !parts.All(o => w.Fits(o.Kind, o.X, o.Y))) continue;
            (int, int)[][] pipes = [[At(2, 2), At(2, 4)], [At(2, 3), At(9, 3)], [At(13, 2), At(14, 2), At(14, 0), At(16, 0)], [At(13, 4), At(14, 4), At(14, 6), At(16, 6)]];
            foreach (var o in parts) if (!w.TryPlace(o.Kind, o.X, o.Y, o.Dir)) return null;
            foreach (var line in pipes) if (!OilTests.Draw(w, line)) return null;
            var (ex, ey) = At(20, 3); if (!Link(w, w.CableAt(ex, ey)!, c)) return null;
            if (!Frame(w, c, 10, parts.Where(o => o.Kind is not EntityKind.Cable and not EntityKind.Pole).Select(o => w.At(o.X, o.Y)!))) return null;
            w.Step(); int kw = w.Burners.Sum(b => b.SteadyKw);
            if (w.Pumps.Any(p => p.Feeder == null) || w.Refiners[0].Feeder == null) return null;
            long morning = World.DayTicks - 20 * Second;
            Size(c, kw * 7 / 10); Until(w, morning - 20 * Second); Size(c, kw * 7 / 10);
            Until(w, morning); w.Money = 5_000; return w;
        }
        return null;
    }

    /// <summary>
    /// Drei Kraftwerke an einem Kohlefeld vor einer Stadt, die viel mehr braucht, und daneben Platz und Kohle für ein viertes. Jeder Weg aus der Frage bringt gleich etwas,
    /// das man ablesen kann: Kraftwerk 1 und ein Kraftwerk 2 haben Wasser und Kohle für mehr Stufen, dem anderen Kraftwerk 2 fehlt eine Pumpe.
    /// </summary>
    internal static World? Stages(int seed)
    {
        var site = Open(seed, Biomes.Meadow); var w = site.World;
        foreach (var u in new[] { Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.CableCapacity }) Buy(w, u, World.MaxUpgradeLevel); // zu kaufen bleibt nur, wonach gefragt wird, und vier Minen reichen für ein Kraftwerk 2
        foreach (var c in w.Cities.Where(c => c.Type.Id != "kurort")) foreach (var rows in Rows(w, c))
        {
            if (Four(site, c, rows))
            {
                long morning = World.DayTicks - 20 * Second;
                Until(w, morning - 20 * Second); Size(c, 95_000);
                Until(w, morning); w.Money = 20_000; w.SetBar(6, EntityKind.Plant2); w.HireForTest(2); return w;
            }
            foreach (var e in w.Miners.Concat<Entity>(w.Plants).Concat(w.Poles).Concat(w.WaterPumps).Concat(w.Belts).ToList()) w.Remove(e.X, e.Y);
            foreach (var e in w.Cables.ToList()) w.Remove(e.X, e.Y);
        }
        return null;
    }

    /// <summary>Baut die vier Reihen auf, stellt die Figur und nimmt die letzte wieder weg. Falsch, wenn Kabel, Wasser oder Bild nicht passen.</summary>
    static bool Four(Site site, City c, Site.Line[] rows)
    {
        var w = site.World; var all = new List<Plant>(); int before = 0;
        foreach (var l in rows) if (site.Build(l) is { } p) all.Add(p); else return false;
        foreach (var p in all) { before = w.Cables.Count; if (!(before == 0 ? site.Connect(p, c) > 0 : Tie(w, p))) return false; }
        foreach (var p in all) if (!LabScenes.Water(w, p)) return false;
        LabScenes.Water(w, all[0]); w.Step(); // auf der anderen Seite noch mehr, für die nächsten Stufen
        List<WaterPump> Of(int i) => [.. w.WaterPumps.Where(u => u.Ports[0].Net == all[i].Ports[0].Net)];
        if (all.Select(p => p.Ports[0].Net).Distinct().Count() < 4 || Of(0).Count < 3) return false;
        var gone = Of(3).Concat<Entity>(Of(1).TakeLast(1)).Concat(Of(0).Skip(3)).ToList();
        if (!Frame(w, c, 50, w.Plants.Concat<Entity>(w.Miners).Concat(w.WaterPumps).Except(Of(3)))) return false;
        foreach (var e in gone.Concat(w.Cables.Skip(before).ToList())) w.Remove(e.X, e.Y);
        foreach (var (_, x, y, _) in Site.Parts(rows[3])) w.Remove(x, y);
        w.Step(); return true;
    }

    /// <summary>Lagen für vier Reihen an der Kohle bei dieser Stadt, die zusammen ins Bild passen: das Kraftwerk 2 mit Luft nach oben, das durstige, Kraftwerk 1 und der freie Platz.</summary>
    static IEnumerable<Site.Line[]> Rows(World w, City c)
    {
        var known = new Dictionary<Site.Line, bool>(); double mx = Site.Middle(c, true), my = Site.Middle(c, false); int rx = 14 + c.Layout.Width / 2, ry = 6 + c.Layout.Height / 2;
        bool Good(Site.Line l) => known.TryGetValue(l, out bool ok) ? ok : known[l] = Ground(w, l);
        static Site.Line Big(int x, int y, bool east) => new(EntityKind.Plant2, x, y, east, 4, 0);
        // Zwei Reihen Rücken an Rücken, die dritte darüber oder darunter
        var trios = (from y in Enumerable.Range((int)my - ry, 2 * ry + 1) from x in Enumerable.Range((int)mx - rx, 2 * rx + 1) let a = Big(x, y, false) where Good(a)
                     from side in Enumerable.Range(x + 1, 2) from next in Enumerable.Range(y - 2, 5) let b = Big(side, next, true) where Good(b)
                     from dy in Enumerable.Range(-9, 19) where Math.Abs(dy) >= 6 && Math.Abs(y + dy - next) >= 6 from dx in Enumerable.Range(x - 1, side - x + 3) from east in new[] { true, false } let d = Big(dx, y + dy, east) where Good(d)
                     orderby Math.Abs(x - mx) + 2 * Math.Abs(y + dy / 2 - my) select new[] { a, b, d }).ToList();
        foreach (var t in trios.Where((_, i) => i % (1 + trios.Count / 100) == 0)) // Nachbarn gleichen sich, deshalb nur jede soundsovielte
        {
            var boxes = t.Select(Box).ToList(); int x0 = boxes.Min(b => b.X), y0 = boxes.Min(b => b.Y), x1 = boxes.Max(b => b.Right), y1 = boxes.Max(b => b.Bottom);
            for (int y = y1 - 12; y <= y0 + 12; y++) for (int x = x0 - 8; x <= x1 + 8; x++) foreach (bool east in new[] { true, false })
            {
                var one = new Site.Line(EntityKind.Plant, x, y, east, 2, 0); if (!Good(one)) continue; var o = Box(one);
                if (Math.Max(y1, o.Bottom) - Math.Min(y0, o.Y) > 14 || boxes.Exists(b => o.X < b.Right && o.Right > b.X && o.Y < b.Bottom && o.Bottom > b.Y)) continue;
                foreach (var (i, j, k) in new[] { (0, 1, 2), (1, 0, 2), (2, 0, 1), (2, 1, 0), (0, 2, 1), (1, 2, 0) }) yield return [t[i], t[j], one, t[k]];
            }
        }
    }
    static (int X, int Y, int Right, int Bottom) Box(Site.Line l) { var all = Site.Parts(l).ToList(); return (all.Min(o => o.x), all.Min(o => o.y), all.Max(o => o.x + World.SizeOf(o.kind)), all.Max(o => o.y + World.SizeOf(o.kind))); }

    /// <summary>Passt die Reihe hierhin, und liegt unter jeder Mine genug Kohle?</summary>
    static bool Ground(World w, Site.Line l) => Site.Parts(l).All(o => w.Fits(o.kind, o.x, o.y)) && Site.Parts(l).Where(o => o.kind == EntityKind.Miner).Sum(o => w.CoalUnder(o.x, o.y)) >= l.Mines * 3;

    /// <summary>Kürzester Weg für ein Kabel vom Kraftwerk zum nächsten, das schon liegt.</summary>
    static bool Tie(World w, Plant p)
    {
        var before = new Dictionary<(int x, int y), (int x, int y)?>(); var queue = new Queue<(int x, int y)>();
        void Visit(int x, int y, (int, int)? was) { if (w.InBounds(x, y) && w.At(x, y) == null && w.Fits(EntityKind.Cable, x, y) && before.TryAdd((x, y), was)) queue.Enqueue((x, y)); }
        for (int i = 0; i < p.Size; i++) Visit(p.Dir == Dir.East ? p.X + p.Size : p.X - 1, p.Y + i, null);
        while (before.Count < 6000 && queue.TryDequeue(out var at))
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                if (w.CableAt(at.x + d.Dx(), at.y + d.Dy()) == null) { Visit(at.x + d.Dx(), at.y + d.Dy(), at); continue; }
                for ((int x, int y)? k = at; k != null; k = before[k.Value]) w.TryPlace(EntityKind.Cable, k.Value.x, k.Value.y, Dir.East);
                return true;
            }
        return false;
    }

    // ---- Zeigt jede Szene noch, wonach sie fragt? ----

    public static void Run(Checker check, LabCatalog lab)
    {
        World Load(string id) { var w = SaveGame.Read(File.ReadAllText(lab.PathOf(lab.Find(id)!))); w.Step(); return w; } // erst danach weiß jede Stadt, woran sie hängt
        string S(IEnumerable<int> values) => string.Join(" ", values.Where((_, i) => i % 15 == 14));
        void Seen(string id, World w, City c, params IEnumerable<Entity>[] must)
        {
            var v = new View((int)w.Player.X, (int)w.Player.Y); var away = must.SelectMany(m => m).Where(e => !v.Shows(e)).ToList();
            check($"Szene {id}: Beim Öffnen steht alles im Bild, und die Stadt ist zu sehen", away.Count == 0 && must.All(m => m.Any()) && PowerScenes.Seen(v, c) >= 25, $"Häuser {PowerScenes.Seen(v, c)} %, nicht im Bild {string.Join(", ", away.Select(e => $"{e.Kind} {e.X} {e.Y}"))}");
        }

        var w = Load("windpark"); var c = Town(w); Seen("windpark", w, c, w.Turbines.OrderBy(t => Math.Abs(t.X - w.Player.X)).Take(4), w.Plants);
        var lit = Lit(w, c, 120);
        check("  erst hell, zwei Minuten später trägt nur noch die Kohle", lit[5..40].All(p => p == 100) && lit[119] is > 10 and < 50 && w.Plants[0].LoadKw > 8_000, $"hell {S(lit)} %, Wind {w.WindPercent} %");

        w = Load("speicher"); c = Town(w); Seen("speicher", w, c, w.Batteries, w.Turbines.Take(2), w.Plants, w.Miners);
        var bare = Load("speicher"); foreach (var b in bare.Batteries.ToList()) bare.Remove(b.X, b.Y);
        var full = new List<int>(); var bars = w.Batteries.Select(_ => new List<int>()).ToArray(); // sechs Leuchtstreifen, siehe DrawHub im Spiel
        lit = Lit(w, c, 120, () => { full.Add((int)(w.Batteries.Sum(b => b.Level) * 100 / w.Batteries.Count)); for (int i = 0; i < bars.Length; i++) bars[i].Add(1 + (int)(w.Batteries[i].Level * 6)); });
        check("  jede Batterie bekommt beim Laden einen Leuchtstreifen dazu und verliert ihn in der Flaute wieder", bars.All(b => b[40] > b[5] && b[75] > b[5] && b[115] < b[75]), $"voll {S(full)} %, Streifen {string.Join(" | ", bars.Select(S))}");
        check("  kein Windrad verdeckt eine Batterie", !w.Turbines.Any(t => w.Batteries.Any(b => Hides(t.Kind, t.X, t.Y, b))));
        check("  nur ihretwegen bleibt es hell", lit.Skip(5).All(p => p == 100) && Lit(bare, Town(bare), 120)[119] < 95, $"hell {S(lit)} %, ohne sie am Ende {100L * Town(bare).SuppliedKw / Town(bare).DemandKw} %");

        w = Load("nacht"); c = Town(w); Seen("nacht", w, c, w.Inverters, w.Modules, w.Plants); var sun = new List<int>();
        lit = Lit(w, c, 120, () => sun.Add(w.Inverters.Sum(v => v.LoadKw)));
        check("  die Sonne geht unter, und was sie trug, geht aus", sun[5] > 3_000 && sun[119] == 0 && w.Stores.Count == 0 && lit[5..15].All(p => p == 100) && lit[119] < 90, $"hell {S(lit)} %, Sonne {S(sun)} kW");
        check("  die Fabrik und der größte Teil der Stadt laufen mit Kohle weiter", lit.Min() > 60 && w.Plants[0].LoadKw > 15_000 && w.Miners.All(m => m.Feeder is { Live: true }), $"Kohle {w.Plants[0].LoadKw} kW");

        w = Load("abend"); c = Town(w); Seen("abend", w, c, w.Plants); var need = new List<int>();
        lit = Lit(w, c, 120, () => need.Add(c.DemandKw));
        check("  der Bedarf steigt, und nach einer guten Minute reicht es nicht mehr", lit[5..60].All(p => p == 100) && lit[119] is > 70 and < 97 && need[119] > need[5] * 13L / 10, $"hell {S(lit)} %, Bedarf {S(need)} kW");

        w = Load("kurort"); c = w.Cities.First(o => o.Type.Id == "kurort"); var near = w.Plants.MinBy(p => Math.Abs(p.X - c.X))!; Seen("kurort", w, c, [near], w.Miners.Take(6));
        lit = Lit(w, c, 60);
        check("  nur der Rauch hält ihn auf, Strom ist übrig", lit.Skip(5).All(p => p == 100) && c.Limit == CityLimit.Soot && w.MaxKwOf(near) - near.LoadKw > 4_000, $"{c.Limit}, Kraftwerk {near.LoadKw} von {w.MaxKwOf(near)} kW");

        w = Load("abriss"); c = Town(w); Seen("abriss", w, c, w.Plants, w.Miners); int parts = w.Plants.Count;
        // Einrahmen und bestätigen, wie im Spiel: Die Gehilfen müssen gleich fertig sein
        World Cut(Entity e, out int took) { var cut = Load("abriss"); cut.Do(CommandType.RemoveArea, e.X, e.Y, c: (e.Y + e.Size - 1) * cut.Width + e.X + e.Size - 1); took = Wait(cut); return cut; }
        int slowest = 0; var without = w.Plants.Select(p => { var cut = Cut(p, out int took); slowest = Math.Max(slowest, took); return cut.Plants.Count == parts - 1 ? Lit(cut, Town(cut), 60)[59] : 100; }).ToList();
        var poles = w.Poles.Select(p => { var cut = Cut(p, out int took); slowest = Math.Max(slowest, took); cut.Step(); return cut.Miners.Count(m => m.Feeder is not { Live: true }); }).ToList();
        check("  wer abreißt, sieht gleich, was fehlt: Jedes Kraftwerk und jeder Mast hat eine Folge", slowest < 10 && without.All(p => p < 80) && poles.All(n => n > 0), $"fertig nach {slowest} s, ohne ein Kraftwerk hell {string.Join(" ", without)} %, ohne einen Mast stehen {string.Join(" ", poles)} Minen");
        check("  vorher ist alles hell", parts == 2 && Lit(w, c, 120).Skip(5).All(p => p == 100));

        w = Load("solar"); c = Town(w); Seen("solar", w, c, w.SunTowers, w.SandStores); full.Clear(); var heat = new List<int>();
        lit = Lit(w, c, 240, () => { full.Add((int)(100 * w.SandStores.Sum(s => s.Stored) / w.SandStores.Sum(s => s.Capacity))); heat.Add(w.SunTowers[0].HeatKw); });
        check("  die Speicher füllen sich bis zum Abend und halten die Stadt danach allein hell", full[90] >= full[0] + 15 && full[239] < full.Max() - 5 && heat[20] > 20_000 && heat[200] == 0 && lit.Skip(5).Count(p => p < 100) < 3, $"voll {S(full)} %, Wärme {S(heat)} kW");

        w = Load("oel"); c = Town(w); Seen("oel", w, c, w.Pumps, w.Refiners, w.Burners); var still = new List<string>(); Go(w, 10);
        lit = Lit(w, c, 290, () => { foreach (var p in w.Pumps) if (p.Grams == 0) still.Add("Pumpe"); foreach (var r in w.Refiners) if (r.GramsPerSecond <= 0) still.Add("Kolonne"); foreach (var b in w.Burners) if (b.LoadKw == 0) still.Add($"{b.Kind}"); });
        check("  von der Pumpe bis zur Stadt steht nichts still", lit.Skip(5).All(p => p == 100) && still.Count == 0 && w.Burners.Count == 2, $"{w.Pumps.Sum(p => p.GramsPerSecond):0} g/s, {string.Join(" und ", w.Burners.Select(b => $"{b.LoadKw} kW"))}, still: {string.Join(", ", still.GroupBy(s => s).Select(g => $"{g.Key} {g.Count()} s"))}");

        Ways(check, Load); w = Load("ausbau"); Seen("ausbau", w, Town(w), w.Plants, w.Miners, w.WaterPumps);
    }

    internal static City Town(World w) => w.Cities.Where(c => c.Connected).MaxBy(c => c.DayKw)!;

    /// <summary>So viel Prozent ihres Bedarfs bekommt die Stadt, Sekunde für Sekunde.</summary>
    internal static List<int> Lit(World w, City c, int seconds, Action? each = null)
    {
        var all = new List<int>();
        for (int s = 0; s < seconds; s++) { Go(w, 1); all.Add(c.DemandKw == 0 ? 0 : (int)(100L * c.SuppliedKw / c.DemandKw)); each?.Invoke(); }
        return all;
    }

    /// <summary>Jeder Weg aus der Frage zum Ausbauen, auf seiner eigenen Kopie, mit dem Geld, das da ist, und in zwei Minuten. Die Stufen zählen für jede Kraftwerksart einzeln.</summary>
    static void Ways(Checker check, Func<string, World> load)
    {
        int took = 0;
        (int Kw, long Cost) Try(Func<World, bool> build)
        {
            var w = load("ausbau"); long money = w.Money; if (!build(w)) return (0, 0);
            long cost = money - w.Money; took = Wait(w); Go(w, 90 - took); long sum = 0; for (int s = 0; s < 30; s++) { Go(w, 1); sum += Town(w).SuppliedKw; }
            return ((int)(sum / 30), cost);
        }
        var now = Try(_ => true);
        var pump = Try(w => Ask(w, plan => { var dry = plan.Plants.Where(p => p.Kind == EntityKind.Plant2).MinBy(p => p.WaterKw)!; foreach (var u in plan.WaterPumps.Where(u => u.Ports[0].Net == dry.Ports[0].Net).ToList()) plan.Remove(u.X, u.Y); return LabScenes.Water(plan, dry); }));
        var first = Try(w => w.TryBuy(Upgrade.Plant1)); var second = Try(w => w.TryBuy(Upgrade.Plant2));
        var plant = Try(w => Ask(w, plan => Spots(plan).Any(l => new Site(plan).Build(l) is { } p && Tie(plan, p) && LabScenes.Water(plan, p))));
        string info = $"jetzt {now.Kw} kW, Pumpe {pump.Kw - now.Kw} kW für {pump.Cost} $, Stufe Kraftwerk 1 {first.Kw - now.Kw} kW für {first.Cost} $, Stufe Kraftwerk 2 {second.Kw - now.Kw} kW für {second.Cost} $, neues Kraftwerk 2 {plant.Kw - now.Kw} kW für {plant.Cost} $, gebaut in {took} s";
        check("Szene ausbau: Pumpe, jede Stufe und Kraftwerk 2 bringen in zwei Minuten alle etwas, das neue Kraftwerk mit Abstand am meisten", new[] { pump, first, second }.All(t => t.Kw > now.Kw + 2_500 && plant.Kw > t.Kw + 8_000), info);
        check("  und jeder Weg ist zu bezahlen, und der Gehilfe baut schnell genug", new[] { pump, first, second, plant }.All(t => t.Cost is > 0 and <= 20_000) && took is > 0 and < 30, info);
    }

    /// <summary>Plätze im Bild, auf die noch ein Kraftwerk 2 mit vier Minen passt.</summary>
    static IEnumerable<Site.Line> Spots(World w)
    {
        var v = new View((int)w.Player.X, (int)w.Player.Y);
        return from y in Enumerable.Range(v.Y - 7, 14) from x in Enumerable.Range(v.X - 17, 35) from east in new[] { true, false } let l = new Site.Line(EntityKind.Plant2, x, y, east, 4, 0)
               where Ground(w, l) && Site.Parts(l).All(o => v.Shows(o.x, o.y, World.SizeOf(o.kind), World.SizeOf(o.kind))) select l;
    }

    /// <summary>Plant alles, was auf einer Kopie dazukommt, auch hier, wie mit der Maus. Bauen müssen es die Gehilfen.</summary>
    static bool Ask(World w, Func<World, bool> build)
    {
        static IEnumerable<Entity> All(World w) => w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Poles).Concat(w.WaterPumps).Concat(w.Cables);
        var plan = SaveGame.Read(SaveGame.Write(w)); plan.Step();
        return build(plan) && All(plan).Where(e => (e.Kind == EntityKind.Cable ? w.CableAt(e.X, e.Y) : w.At(e.X, e.Y)) == null).ToList().TrueForAll(e => w.TryPlan(e.Kind, e.X, e.Y, e.Dir));
    }
    /// <summary>So viele Sekunden, bis kein Auftrag mehr offen ist.</summary>
    internal static int Wait(World w) { int s = 0; for (; w.Orders.Count > 0 && s < 90; s++) Go(w, 1); return s; }
}
