using Fabrik.Sim;

/// <summary>
/// Die Vorlagen „Erster Anschluss“, „Stadt“ und „Wachstum“, „Bänder und Splitter“, „Forschung“ und „Konkurrenz“ des Testlabors auf echten Karten, gebaut mit "labor vorlagen ORDNER".
/// Jede steht beim Öffnen so im Bild, dass man ihre Frage ohne einen Schritt beantworten kann. Was sie verspricht, prüft FactorySceneTests nach.
/// </summary>
static class FactoryScenes
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second, Morning = World.DayTicks * 15 / 100;
    /// <summary>Die ersten passenden Karten. Gesucht wird nur weiter, wenn eine neue Regel sie unbrauchbar macht, von vorn dauert das eine Minute.</summary>
    const int FirstSeed = 3, TownSeed = 34, BeltSeed = 1, ResearchSeed = 24;
    static void Go(World w, double seconds) { for (int i = 0; i < seconds * Second; i++) w.Step(); }

    // ---- Was im Bild ist ----

    internal readonly record struct Box(double X, double Y, double W, double H);
    internal static Box Of(Entity e) => e is City c ? new(c.X, c.Y, c.Layout.Width, c.Layout.Height) : new(e.X, e.Y, e.Size, e.Size);
    /// <summary>Die Häuser, die schon stehen oder gerade wachsen.</summary>
    static Box[] Lots(City c) => [.. c.Layout.Lots.Select(l => new Box(c.X + l.X, c.Y + l.Y, l.W, l.H))];
    internal static IEnumerable<Box> Houses(City c) => c.Layout.Lots.Where((_, i) => c.Floors(i) > 0 || c.GrowsAt(i)).Select(l => new Box(c.X + l.X, c.Y + l.Y, l.W, l.H));

    /// <summary>
    /// Sieht man das beim Öffnen ganz, wenn die Figur hier steht? 1600x900 bei 44,8 Punkten je Feld, ohne die Leisten oben und unten und ohne den Zettel,
    /// der oben links 480x290 Punkte verdeckt. Häuser und Türme ragen etwas über ihr Feld hinaus.
    /// </summary>
    internal static bool Sees(double x, double y, Box b) => b.X - x > -17.6 && b.X + b.W - x < 17.6 && b.Y - 0.7 - y > -8 && b.Y + b.H - y < 5.9 && !(b.X - x < -7 && b.Y - 0.7 - y < -3.6);
    internal static bool Sees(World w, Entity e) => Sees(w.Player.X, w.Player.Y, Of(e));

    /// <summary>
    /// Stellt die Figur auf ein freies Feld oder eine Straße, von wo aus all das im Bild ist, und möglichst viel von dem, was nur schön wäre. Sonst möglichst in die Mitte davon. Falsch, wenn es nicht hineinpasst.
    /// </summary>
    internal static bool Frame(World w, IReadOnlyList<Box> must, IReadOnlyList<Box> nice)
    {
        double x = (must.Min(b => b.X) + must.Max(b => b.X + b.W)) / 2, y = (must.Min(b => b.Y) + must.Max(b => b.Y + b.H)) / 2; (int Nice, double Far, int X, int Y)? best = null;
        for (int cy = (int)y - 9; cy <= y + 9; cy++) for (int cx = (int)x - 12; cx <= x + 12; cx++)
        {
            double px = cx + 0.5, py = cy + 0.5, far = Math.Abs(px - x) + Math.Abs(py - y);
            if (!w.InBounds(cx, cy) || !(w.At(cx, cy) is City town ? !town.Layout.Blocks(cx, cy) : w.Top(cx, cy) == null && w.At(cx, cy - 1) is null or City && w.Fits(EntityKind.Belt, cx, cy)) || !must.All(b => Sees(px, py, b))) continue;
            int seen = nice.Count(b => Sees(px, py, b));
            if (best is not { } had || seen > had.Nice || seen == had.Nice && far < had.Far) best = (seen, far, cx, cy);
        }
        if (best is not { } at) return false;
        (w.Player.X, w.Player.Y) = (w.Player.PrevX, w.Player.PrevY) = (at.X + 0.5, at.Y + 0.5); return true;
    }

    // ---- Anlagen ----

    static Site Fresh(int seed)
    {
        var site = new Site(seed, Biomes.Meadow, Difficulty.Easy); var w = site.World;
        (w.Money, w.SecondStageSeen, w.CoalMined, w.Wet) = (1_000_000, true, MillRules.CoalToUnlock, true); return site;
    }

    /// <summary>Alle Plätze für eine Reihe Minen mit Kraftwerk, höchstens so weit weg von der Stadt, das Kraftwerk mit dem kürzesten Kabel zuerst.</summary>
    static List<Site.Line> Lines(World w, City c, EntityKind plant, int mines, int gap, int reach)
    {
        var all = new List<(double Far, Site.Line Line)>();
        for (int y = c.Y - reach; y < c.Y + c.Layout.Height + reach; y++) for (int x = c.X - reach; x < c.X + c.Layout.Width + reach; x++) foreach (bool east in new[] { true, false })
        {
            if (!w.HasCoal(x, y - 1) || !w.HasCoal(x, y + 1)) continue;
            var l = new Site.Line(plant, x, y, east, mines, 0, Gap: gap); int cells = 0; bool fits = true;
            foreach (var (kind, px, py, _) in Site.Parts(l)) { if (!(fits = w.Fits(kind, px, py))) break; if (kind == EntityKind.Miner) cells += w.CoalUnder(px, py); }
            if (!fits || cells < mines * 4 - 2) continue;
            int end = x + (east ? l.Length + World.SizeOf(plant) : -l.Length - World.SizeOf(plant));
            all.Add((c.Layout.Sockets.Min(s => Math.Abs(c.X + s.X - end) + Math.Abs(c.Y + s.Y - y)), l with { CoalCells = cells }));
        }
        return [.. all.OrderBy(a => a.Far).Select(a => a.Line)];
    }

    /// <summary>
    /// Alles steht, aber noch hat kein Ofen gebrannt: Die Kohle liegt auf den Rutschen und auf dem ersten Stück Band und läuft los, sobald die Zeit läuft. Der Weg bis zum
    /// Kraftwerk ist so lang, dass man vorher sieht, worauf man wartet.
    /// </summary>
    internal static World First()
    {
        for (int seed = FirstSeed; ; seed++)
        {
            var site = Fresh(seed); var w = site.World; var c = w.City;
            if (Lines(w, c, EntityKind.Plant, 4, 11, 30).FirstOrDefault() is not { } line || site.Build(line) is not { } p || site.Connect(p, c) is < 1 or > 12 || !LabScenes.Water(w, p)) continue;
            if (!Frame(w, [.. Houses(c), Of(p), .. w.Miners.Select(Of), .. w.Belts.Select(Of)], Lots(c))) continue;
            p.Coal = 0; w.JumpTo(Morning); w.Money = 40; w.CoalMined = 0; w.SecondStageSeen = false;
            foreach (var m in w.Miners) m.Output = Miner.OutputCapacity;
            foreach (var b in w.Belts.Take(4)) for (int k = Belt.Capacity - 1; k >= 0; k--) b.TryInsert(w, ItemType.Coal, b.Dir.Opposite(), k * Belt.Spacing, 0);
            return w;
        }
    }

    /// <summary>
    /// Dieselbe Stadt, dieselbe Karte, dieselbe Uhrzeit: einmal mit zwei Kraftwerken, einmal mit vier. Die ersten beiden stehen mit im Bild. Auf der Karte ist immer Platz für alle vier, und
    /// am Ende bekommt die Stadt in beiden Lagen dieselben Häuser. Mit zwei Kraftwerken ist Strom für einen Kran übrig, mit vier für alle fünf.
    /// </summary>
    internal static World Town(int plants)
    {
        for (int seed = TownSeed; ; seed++)
        {
            if (Grown(seed, 4) is null || Grown(seed, plants) is not { } w) continue;
            var c = w.City;
            w.JumpTo(Morning - 2 * Minute); Go(w, 115); c.SetSteps(c.MaxSteps * TownPercent / 100); w.Money = 400; Go(w, 5);
            // Die Kräne haben nacheinander angefangen. Sonst stünden fünf Häuser im selben Augenblick da und zwei Minuten lang keins
            var now = c.Save(false); c.Load(now with { Sites = [.. now.Sites.Select((s, i) => new[] { s[0], HouseTicks(c, s[0]) * (plants > 2 ? 9 - 2 * i : 5) / 10 })] });
            return w;
        }
    }
    static World? Grown(int seed, int plants)
    {
        var site = Fresh(seed); var w = site.World; var c = w.City;
        for (int n = 0; n < plants; n++)
        {
            if (Lines(w, c, EntityKind.Plant, 4, 0, 25).FirstOrDefault() is not { } line || site.Build(line) is not { } p || site.Connect(p, c) < 1 || !LabScenes.Water(w, p)) return null;
            if (n == 1 && !Frame(w, [.. Lots(c), .. w.Plants.Select(Of)], [.. w.Miners.Select(Of)])) return null;
        }
        return w;
    }
    const int TownPercent = 14;
    /// <summary>So viel Arbeit steckt in einem Stockwerk auf diesem Grundstück.</summary>
    static int HouseTicks(City c, int lot) => Math.Max(1, (int)((long)CityRules.GrowthNeeded / 100 * c.Plan.MinutesToGoal / c.MaxSteps)) * c.Layout.Lots[lot].W * c.Layout.Lots[lot].H;

    /// <summary>
    /// Zwei Bänder von echten Minen kreuzen sich auf einer Brücke. Das obere teilt ein Splitter: Geradeaus läuft es frei ins Kraftwerk, nach unten staut es sich vor einer Mühle, an die kein Mast reicht.
    /// Steht dort einer, mahlt sie, und ihr Staub kommt auf demselben Weg ins Kraftwerk. Von hier aus nach Osten, gespiegelt geht es nach Westen.
    /// </summary>
    static IEnumerable<(EntityKind Kind, int X, int Y, Dir Dir)> Junction()
    {
        for (int x = 0; x < 13; x++) if (x != 7) yield return (EntityKind.Belt, x, 0, Dir.East);
        yield return (EntityKind.Splitter, 7, 0, Dir.East); yield return (EntityKind.Plant2, 13, -1, Dir.East);
        for (int x = 0; x < 12; x++) if (x != 7) yield return (EntityKind.Belt, x, 3, Dir.East);
        yield return (EntityKind.Crossing, 7, 3, Dir.East); yield return (EntityKind.Belt, 12, 3, Dir.North); yield return (EntityKind.Belt, 12, 2, Dir.East);
        foreach (int y in new[] { 1, 2, 4 }) yield return (EntityKind.Belt, 7, y, Dir.South);
        yield return (EntityKind.Belt, 7, 5, Dir.East); yield return (EntityKind.Belt, 8, 5, Dir.East); yield return (EntityKind.Mill, 9, 4, Dir.East);
        yield return (EntityKind.Belt, 11, 5, Dir.North); yield return (EntityKind.Belt, 11, 4, Dir.North);
        foreach (int x in new[] { 0, 2 }) { yield return (EntityKind.Miner, x, -2, Dir.South); yield return (EntityKind.Miner, x, 1, Dir.North); yield return (EntityKind.Miner, x, 4, Dir.North); }
        yield return (EntityKind.Pole, 4, -1, Dir.East); yield return (EntityKind.Pole, 4, 5, Dir.East); yield return (EntityKind.Pole, 11, -2, Dir.East);
    }

    internal static World Belts()
    {
        for (int seed = BeltSeed; ; seed++)
        {
            var site = Fresh(seed); var w = site.World; var c = w.City; (int Far, List<(EntityKind Kind, int X, int Y, Dir Dir)> Parts)? best = null;
            for (int y = c.Y - 25; y < c.Y + c.Layout.Height + 25; y++) for (int x = c.X - 45; x < c.X + c.Layout.Width + 45; x++) foreach (bool east in new[] { true, false })
            {
                if (!w.HasCoal(x, y - 1) || !w.HasCoal(x, y + 2) || !w.HasCoal(x, y + 4)) continue;
                int far = c.Layout.Sockets.Min(s => Math.Abs(c.X + s.X - x - (east ? 17 : -17)) + Math.Abs(c.Y + s.Y - y));
                if (best is { } had && far >= had.Far) continue;
                var parts = Junction().Select(q => east ? (q.Kind, x + q.X, y + q.Y, q.Dir) : (q.Kind, x - q.X - World.SizeOf(q.Kind) + 1, y + q.Y, q.Dir is Dir.East ? Dir.West : q.Dir)).ToList();
                if (parts.All(q => w.Fits(q.Kind, q.Item2, q.Item3) && (q.Kind != EntityKind.Miner || w.CoalUnder(q.Item2, q.Item3) > 2))) best = (far, parts);
            }
            if (best is not { } at || !at.Parts.All(q => w.TryPlace(q.Kind, q.X, q.Y, q.Dir))) continue;
            var (p, mill) = (w.Plants[0], w.Mills[0]);
            if (site.Connect(p, c) is < 1 or > 30 || !LabScenes.Water(w, p) || !Frame(w, [.. w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Mills).Concat(w.Crossings).Select(Of)], [])) continue;
            w.TryBuy(Upgrade.CableCapacity); p.Coal = 12; c.SetSteps(c.MaxSteps * 16 / 100); Go(w, 240); // so lange, bis der Stau steht
            if (mill.Feeder != null || !c.FullyLit) continue;
            w.Money = 300; return w;
        }
    }

    sealed class Enough : Exception;

    /// <summary>
    /// Eine Region nach knapp vier Stunden, gespielt vom Testspieler: drei Städte am Netz, alle hell, Baupläne und Kraftwerk 2 sind frei. Seine Punkte nimmt man ihm jede Sekunde weg, erforscht ist am Ende
    /// nur der Rauchfilter: So stehen Windrad und Solarmodul schon gesperrt im Katalog und sind noch weit weg, während die Uferpumpe nur auf die Entscheidung wartet.
    /// Drei Labore kommen dorthin, wo der Rest Strom auf Dauer für sie reicht, und so, dass man sie sieht.
    /// </summary>
    internal static World Research()
    {
        for (int seed = ResearchSeed; ; seed++)
        {
            var map = MapGenerator.Generate(seed, Biomes.Meadow, MapSettings.Region(seed, Difficulty.Easy)); var w = World.NewRegion(seed, Biomes.Meadow, Difficulty.Easy, true); var player = new RegionPlayer(w, map); bool there = false;
            player.EachSecond = () => { w.Points = 0; if (there = w.BlueprintsFree && w.LabsFree && w.DayTick is > World.DayTicks / 20 and < World.DayTicks / 4 && w.Cities.Count(c => c.Connected) > 2 && Lit(w)) throw new Enough(); };
            try { player.BuildCities(); } catch (Enough) { }
            if (!there) continue;
            string text = SaveGame.Write(w); (long Made, World? World) best = (0, null);
            foreach (var at in w.Poles.Where((_, i) => i % 3 == 0)) // Nachbarmasten ergeben dasselbe Bild
            {
                var t = SaveGame.Read(text); t.Money = 100_000;
                for (int k = 0; k < 121 && t.Labs.Count < 3; k++) if (t.PoleFor(at.X - 5 + k % 11, at.Y - 5 + k / 11, 3) != null) t.TryPlace(EntityKind.Lab, at.X - 5 + k % 11, at.Y - 5 + k / 11, Dir.East);
                if (t.Labs.Count < 3 || !Frame(t, [.. t.Labs.Select(Of)], [.. t.Plants.Concat<Entity>(t.Miners).Select(Of), .. t.Cities.SelectMany(Houses)])) continue;
                string start = SaveGame.Write(t); long least = long.MaxValue; Go(t, 20);
                for (int s = 0; s < 60 && least > best.Made; s++) { Go(t, 1); least = Math.Min(least, Lit(t) ? t.LabKw : 0); }
                if (least > best.Made) best = (least, SaveGame.Read(start));
            }
            if (best.World is not { } done) continue;
            done.Money = 12_000; Go(done, 20); done.Points = 350 + ResearchTree.Of(Tech.SmokeFilters).Points; done.Do(CommandType.Research, (int)Tech.SmokeFilters); return done;
        }
    }
    static bool Lit(World w) => w.Cities.All(c => !c.Connected || c.FullyLit);

    /// <summary>
    /// Konkurrenz gibt es erst ab dem Land. Der gespielte Stand dafür liegt schon im Testlabor („Land · Wüste“), hier geht er bis zum nächsten Morgen weiter, ohne Kampagne.
    /// Die Grünen denken so schlecht über die Firma, wie es ihrer Kohle entspricht: Von allein ändert sich daran nichts mehr, und was sich bewegt, kommt von der Kampagne.
    /// </summary>
    internal static World Rivals()
    {
        var w = SaveGame.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../testlabor/vorlagen/0.14/land.json"))); var standing = w.Realm.Standing;
        for (int f = 0; f < Standing.Count; f++) w.Do(CommandType.Campaign, f, 0);
        do Go(w, 1); while (w.DayTick / Second != Morning / Second);
        var now = standing.Save(); now.Mind[(int)Faction.Greens] = -28 * 1_000_000L; Array.Clear(now.Extra); Array.Clear(now.Heat); Array.Clear(now.Shut); standing.Load(now);
        w.Money = 50_000; return w;
    }
}
