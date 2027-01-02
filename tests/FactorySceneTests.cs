using Fabrik.Sim;
using Fabrik.Testlabor;

/// <summary>
/// Zeigen die Vorlagen aus FactoryScenes.cs und „Band anklicken“ noch, wonach ihre Frage fragt? Gemessen wird an den Dateien, mit der Figur dort, wo sie beim Öffnen steht.
/// Schlägt hier etwas fehl, hat eine neue Regel die Lage entwertet: "labor vorlagen ORDNER" baut sie neu.
/// </summary>
static class FactorySceneTests
{
    const int Second = World.TicksPerSecond;

    public static void Run(Checker check, LabCatalog lab)
    {
        World Open(string id) => SaveGame.Read(lab.Prepare(lab.Find(id)!, out _));
        First(check, Open("anschluss")); Towns(check, Open("stadt"), Open("wachstum")); Belts(check, Open("band")); Click(check, Open("bandklick"));
        Research(check, Open("forschung")); Rivals(check, () => Open("konkurrenz")); Resort(check, Open("kurort"));
    }

    static void Go(World w, double seconds) { for (int i = 0; i < seconds * Second; i++) w.Step(); }
    static bool Seen(World w, IEnumerable<Entity> all) => all.Any() && all.All(e => FactoryScenes.Sees(w, e));
    static bool Seen(World w, City c) => FactoryScenes.Houses(c).Any() && FactoryScenes.Houses(c).All(b => FactoryScenes.Sees(w.Player.X, w.Player.Y, b));

    static void First(Checker check, World w)
    {
        var c = w.City; int coal = w.Belts.Sum(b => b.Count), ticks = 0; bool seen = Seen(w, c) && Seen(w, w.Plants.Concat<Entity>(w.Miners).Concat(w.Belts));
        while (c.SuppliedKw == 0 && ticks < 60 * Second) { w.Step(); ticks++; }
        check("Erster Anschluss: Die Kohle ist unterwegs, und der erste Strom kommt nach 12 bis 20 Sekunden", coal > 0 && ticks is > 12 * Second and < 20 * Second, $"{coal} Stück auf dem Band, Strom nach {ticks / (double)Second:0.0} s");
        Go(w, 10); int dark = 0; for (int s = 0; s < 120; s++) { Go(w, 1); if (!c.FullyLit) dark++; }
        check("  Häuser, Kraftwerk, Band und Minen sind im Bild, und danach bleibt es hell", seen && dark == 0, $"{dark} s dunkel");
    }

    static void Towns(Checker check, World two, World four)
    {
        static int Floors(World w) => w.City.Steps;
        bool same = two.Seed == four.Seed && (two.City.X, two.City.Y, Floors(two)) == (four.City.X, four.City.Y, Floors(four)) && two.Tick == four.Tick && (two.Player.X, two.Player.Y) == (four.Player.X, four.Player.Y);
        check("Stadt und Wachstum: dieselbe Stadt, gleich groß, zur selben Zeit, mit zwei und mit vier Kraftwerken", same && two.Plants.Count == 2 && four.Plants.Count == 4, $"{two.City.Name}, {Floors(two)} und {Floors(four)} Stockwerke, Tick {two.Tick} und {four.Tick}");
        check("  beide im Bild, samt zwei Kraftwerken", Seen(two, two.City) && Seen(four, four.City) && Seen(two, two.Plants) && Seen(four, four.Plants.Take(2)));
        int from = Floors(two); bool run = true;
        for (int s = 0; s < 120; s++) foreach (var w in new[] { two, four }) { Go(w, 1); run &= w.City.FullyLit && w.Plants.All(p => p.LoadKw > 0) && w.Miners.All(m => m.Power == 100); }
        int slow = Floors(two) - from, fast = Floors(four) - from;
        check("  nach zwei Minuten ist sie mit vieren sichtbar mehr gewachsen, und alles lief die ganze Zeit", run && slow is > 0 and < 3 && fast >= slow + 3, $"{slow} gegen {fast} Stockwerke");
    }

    static void Belts(Checker check, World w)
    {
        bool seen = Seen(w, w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Mills).Concat(w.Splitters).Concat(w.Crossings)); var (mill, plant) = (w.Mills[0], w.Plants[0]); Go(w, 1);
        check("Bänder und Splitter: Minen, Splitter, Brücke und beide Abnehmer sind im Bild", seen && w.Splitters.Count == 1 && w.Crossings.Count == 1 && w.Miners.All(m => m.Power == 100), $"{w.Miners.Count} Minen");
        // Genau das, was beim Anklicken der beiden Strecken dasteht
        (RouteLoad Load, Entity? End) Look(Entity end) { var route = Route.At(w, w.Belts.First(b => w.At(b.X + b.Dir.Dx(), b.Y + b.Dir.Dy()) == end), false)!; var watch = new RouteWatch(); watch.Follow(w, route); for (int i = 0; i < 20 * Second; i++) { w.Step(); watch.Look(w); } return (watch.Read(w), route.EndOf(w)); }
        var (stuck, free) = (Look(mill), Look(plant));
        check("  die Strecke zur Mühle steht, die zum Kraftwerk läuft frei", stuck.End == mill && free.End == plant && !stuck.Load.Moves && stuck.Load.Goods.Length > 0 && free.Load is { PerSecond: > 1, Queued: 0 }, $"{free.Load.PerSecond:0.0} je Sekunde ins Kraftwerk");
        bool pole = false, cause = mill.Feeder == null && w.CoalMilled == 0; w.Money = 1_000;
        for (int k = 0; k < 169 && !pole; k++) if (w.PolesNear(mill.X - 6 + k % 13, mill.Y - 6 + k / 13).Any() && Pole.DistanceTo(mill.X - 6 + k % 13, mill.Y - 6 + k / 13, mill.X, mill.Y, 2) <= PoleRules.Reach) pole = w.TryPlace(EntityKind.Pole, mill.X - 6 + k % 13, mill.Y - 6 + k / 13, Dir.East);
        Go(w, 30);
        check("  der Grund ist der fehlende Mast: Mit einem mahlt die Mühle, und der Stau löst sich", pole && cause && Look(mill).Load is { PerSecond: > 0 } after && after.Queued < stuck.Load.Queued, $"{w.CoalMilled} kg gemahlen");
    }

    static void Click(Checker check, World w)
    {
        bool seen = Seen(w, w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Mills)); var busy = new int[w.Mills.Count]; int idle = 0;
        for (int i = 0; i < 60 * Second; i++)
        {
            w.Step(); for (int m = 0; m < busy.Length; m++) if (w.Mills[m].Working) busy[m]++;
            if (i >= Second && (w.Miners.Any(m => m.Power < 100) || w.Belts.SelectMany(b => b.Items.ToArray()).Select(t => t.Type).Distinct().Count() < 2)) idle++;
        }
        check("Band anklicken: Alles ist im Bild, jede Mine hat Strom, beide Mühlen mahlen, und auf dem Band liegt beides", seen && idle == 0 && busy.Length == 2 && busy.All(n => n > 15 * Second), $"die Mühlen mahlen {string.Join(" und ", busy.Select(n => n / Second))} von 60 s");
    }

    static void Research(Checker check, World w)
    {
        var open = Enum.GetValues<Tech>().Where(w.CanResearch).ToList(); int price = open.Select(t => ResearchTree.Of(t).Points).DefaultIfEmpty(1).Min(), least = int.MaxValue; long points = w.Points; bool seen = Seen(w, w.Labs);
        check("Forschung: Die Punkte reichen sofort für zwei oder drei erste Forschungen, nicht für alle", open.Count > 3 && points / price is 2 or 3, $"{points} Punkte, {open.Count} zur Wahl zu je {price}");
        check("  für den Katalog und die Bauleiste: Mühle und Kraftwerk 2 sind frei, und es ist Geld zum Bauen da", w.StateOf(EntityKind.Mill) == BuildState.Free && w.StateOf(EntityKind.Plant2) == BuildState.Free && w.Money > 2 * World.PriceOf(EntityKind.Plant2, w.Plants.Count(p => p.Kind == EntityKind.Plant2)));
        // Die Katalogfrage braucht beides: einen vollen Balken, dem nur der Klick fehlt, und einen, an dem man sieht, wie viel noch fehlt
        var shut = Enum.GetValues<EntityKind>().Where(k => w.StateOf(k) == BuildState.Locked && World.NeededFor(k) != null).ToList(); bool Enough(EntityKind k) => points >= ResearchTree.Of(World.NeededFor(k)!.Value).Points;
        check("  gesperrt stehen mehrere im Katalog: Für eins reichen die Punkte schon, für die anderen fehlt noch viel", shut.Any(Enough) && shut.Count(k => !Enough(k)) >= 2, string.Join(", ", shut.Select(k => $"{k} {Math.Min(points, ResearchTree.Of(World.NeededFor(k)!.Value).Points)} von {ResearchTree.Of(World.NeededFor(k)!.Value).Points}")));
        for (int s = 0; s < 120; s++) { Go(w, 1); least = Math.Min(least, w.LabKw); }
        check("  drei Labore stehen im Bild und arbeiten durch", seen && w.Labs.Count == 3 && least > 0.9 * w.LabNeedKw, $"mindestens {least / 1000.0:0.0} von {w.LabNeedKw / 1000.0:0.0} MW, {w.Points - points} Punkte in zwei Minuten");
    }

    static void Rivals(Checker check, Func<World> open)
    {
        var w = open(); var s = w.Realm.Standing; int from = s.OpinionOf(Faction.Greens), there = w.Realm.Rivals.All.Count(r => r.State == RivalState.Active);
        check("Konkurrenz: drei sind aktiv, keine Kampagne läuft, kein Skandal droht", there == 3 && Factions.All.All(f => s.LevelOf(f.Faction) == 0 && s.ShutFor(f.Faction) == 0 && !s.IsHot(f.Faction)), $"{there} aktiv");
        string Word(World at) => Factions.Of(Faction.Greens).Word(at.Realm.Standing.OpinionOf(Faction.Greens));
        string was = Word(w); Go(w, 120); int alone = s.OpinionOf(Faction.Greens); string still = Word(w);
        w = open(); w.Do(CommandType.Campaign, (int)Faction.Greens, 2); Go(w, 120); int pushed = w.Realm.Standing.OpinionOf(Faction.Greens);
        check("  ohne Kampagne bleiben die Grünen zwei Minuten bei ihrer Meinung, mit einer mittleren wird sie sichtbar besser", Math.Abs(alone - from) <= 2 && still == was && pushed >= from + 8 && Word(w) != was, $"{from}, ohne {alone} („{still}“), mit {pushed} („{Word(w)}“)");
    }

    static void Resort(Checker check, World w)
    {
        w.Step(); var near = w.Cities.SelectMany(c => w.Plants.Where(p => c.IsNear(p)).Select(p => (City: c, Plant: p))).ToList(); var (spa, plant) = near.OrderByDescending(n => FactoryScenes.Sees(w, n.Plant)).FirstOrDefault();
        // Der Klick auf den Ort öffnet rechts die Tafel mit dem Grund. Sie fängt 353 Punkte neben der Figur an, dahinter sähe man das Kraftwerk nicht mehr
        check("Kurort: Man sieht das Kraftwerk, das stört, und Häuser vom Ort, auch neben der Tafel", near.Count > 0 && FactoryScenes.Sees(w, plant) && plant.X + plant.Size - w.Player.X < 7.8 && FactoryScenes.Houses(spa).Count(b => FactoryScenes.Sees(w.Player.X, w.Player.Y, b)) >= 2, near.Count > 0 ? $"{plant.X} {plant.Y}" : "");
        bool named = near.Count > 0 && spa.FullyLit && spa.Limit == CityLimit.Soot; if (near.Count > 0) { w.Remove(plant.X, plant.Y); w.Step(); }
        check("  nur dieses eine hält ihn auf: Ohne es ist die Luft rein", named && near.Count == 1 && !spa.Sooty, $"{near.Count} zu nah");
    }
}
