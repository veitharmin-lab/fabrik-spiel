using Fabrik.Sim;

/// <summary>
/// Die sieben Vorlagen „Wirtschaft“ mit einem Vertrag: "labor vorlagen ORDNER" schreibt sie. Sie kommen aus zwei Partien des Testspielers, der die Region vom Startgeld an selbst
/// aufbaut: Die erste Stadt ist fertig, alle Anlagen sind gesund, und was eine Szene zeigt, hat nur die eine Ursache. Sechs sind derselbe Vertrag zu verschiedenen Zeiten, nur das Angebot zum
/// Abwägen liegt woanders. Ob jede noch zeigt, was sie soll, prüft DealSceneTests.
/// </summary>
static class DealScenes
{
    sealed class Enough : Exception;
    /// <summary>Die Vertragsstadt, und womit A bis D alle anfangen, damit man das Geld nach einer Minute vergleichen kann.</summary>
    internal const int Town = 1, Money = 1_000;
    const int Second = World.TicksPerSecond, Minute = 60 * Second;

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, w) in Build())
        {
            File.WriteAllText(Path.Combine(folder, name + ".json"), SaveGame.Write(w)); var now = Copy(w); Go(now, 1); var c = now.Cities[Town];
            Console.WriteLine($"{name}: Karte {w.Seed}, {w.Tick / Minute} min, {c.Name} {c.SuppliedKw / 1000.0:0.0} von {c.DemandKw / 1000.0:0.0} MW, {now.StandOf(c)} mit {(c.Contract?.Kw ?? c.Offer?.Kw ?? 0) / 1000} MW, {w.Money} $, Figur bei {w.Player.X:0} {w.Player.Y:0}");
        }
    }

    /// <summary>Karte 30 zuerst: Minen, Kraftwerk, Kabel und Stadt stehen dort in einer Reihe und passen nebeneinander auf den Bildschirm. Passt sie nach neuen Regeln nicht mehr, kommt die nächste dran.</summary>
    internal static List<(string Name, World World)> Build()
    {
        var all = Maps(30).Select(Signed).First(s => s != null)!; all.Add(("angebot", Maps(23).Select(Choice).First(w => w != null)!)); return all;
    }
    /// <summary>Immer eine Rechenstadt: Sie braucht abends nicht mehr als am Tag, so fehlt ihr später nichts, und sie wächst nur mit Strom in Reserve. Die nimmt ihr ein Vertrag.</summary>
    static IEnumerable<int> Maps(int from) => Enumerable.Range(from, 60).Where(seed => CityPlans.Of(seed, Town + 1).Type.Id == "rechenstadt");

    /// <summary>Lässt den Testspieler die Region aufbauen, bis es so weit ist. Null, wenn es in vier Stunden nicht dazu kommt.</summary>
    static World? Play(int seed, Func<World, RegionPlayer, bool> ready)
    {
        var map = MapGenerator.Generate(seed, Biomes.Meadow, MapSettings.Region(seed, Difficulty.Easy)); var w = World.NewRegion(seed, Biomes.Meadow, Difficulty.Easy, true);
        var player = new RegionPlayer(w, map); World? found = null;
        player.EachSecond = () => { if (ready(w, player)) found = Copy(w); if (found != null || w.Tick > 240 * Minute) throw new Enough(); };
        try { player.BuildCities(); } catch (Exception e) when (e is Enough or RegionPlayer.Stuck) { }
        found?.Step(); return found; // ein Angebot gibt es erst einen Schritt nach dem Laden
    }

    /// <summary>Alles mit dem Vertrag von B: davor, danach, mit der Lücke im Kabel, kurz vor dem Bonus, am zweiten Tag und ohne Kohle.</summary>
    static List<(string Name, World World)>? Signed(int seed)
    {
        long since = -1; Site.Line? line = null;
        // Eine Viertelminute nach dem Anschluss sind die Meldungen dazu weg, und die Stadt ist noch nicht in den freien Strom hineingewachsen
        if (Play(seed, (w, player) =>
        {
            if (w.StandOf(w.Cities[Town]) != DealStand.Ready) return false;
            if (since < 0) since = w.Tick;
            line = player.Lines.Last(l => l.City == Town).Line; return w.Tick - since >= 15 * Second;
        }) is not { } w || Wire(w) is not { } gap) return null;

        w.Money = Money; Stand(w, gap.X, gap.Y + 2); var free = Copy(w);
        if (!w.TrySign(Town)) return null;
        var torn = Copy(w); torn.Remove(gap.X, gap.Y); torn.Money = Money;
        var proof = Copy(torn); Go(proof, 1); if (proof.Cities[Town].SuppliedKw > 0) return null; // ein zweites Kabel führt hin, dann fällt nichts aus
        // D und der laufende Vertrag: B, nur später. Wer zusieht, tut ja nichts anderes
        var later = Copy(w); var deal = later.Cities[Town].Contract!;
        while (deal.CleanTicks < World.DayTicks - 20 * Second) { later.Step(); if (later.Tick - w.Tick > World.DayTicks) return null; }
        var bonus = Copy(later); bonus.Money = Money; Go(later, 20 + 7 * 60);
        // Strafe: Dasselbe Kraftwerk steht, weil das Band kurz davor aufhört. Die Kohle liegt bis an die Lücke, mit dem Band läuft es gleich wieder an
        var dry = Copy(w); Go(dry, 5 * 60); int step = line!.East ? 1 : -1, end = line.X + (line.Length - 1) * step;
        dry.Remove(end, line.Y); dry.Remove(end - step, line.Y);
        for (int s = 0; dry.Fines == 0; s++) { if (s > 600) return null; Go(dry, 1); }
        Go(dry, 10); Stand(dry, end + 5 * step, line.Y - 3);
        return [("frei", free), ("gebunden", w), ("bruch", torn), ("bonus", bonus), ("lieferung", later), ("ausfall", dry)];
    }

    /// <summary>Der Strom reicht für den Vertrag oder für das Wachsen, aber nicht für beides: Mit ihm bliebe etwas übrig, doch längst nicht genug für die ganze Stadt. Und nichts steht halb fertig herum.</summary>
    static World? Choice(int seed)
    {
        var w = Play(seed, (w, _) => w.Cities[Town] is { Offer: { Fits: true } o } c && c.DayKw > c.GoalKw * 2 / 5 && o.LastsKw - o.NeedKw is > 15_000 and var left && left < (c.GoalKw - c.DayKw) / 2
            && w.Orders.Count == 0 && w.Cities.All(t => !t.Connected || t.FullyLit) && w.Plants.All(p => p.ReachesCity));
        if (w == null) return null;
        // Zwischen Stadt und nächstem Kraftwerk, so sind beide im Bild
        var t = w.Cities[Town]; double x = Site.Middle(t, true), y = Site.Middle(t, false); var near = w.Plants.MinBy(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y))!;
        Stand(w, (int)(x + near.X + 2) / 2, (int)(y + near.Y + 2) / 2); return w;
    }

    /// <summary>Die Mitte des Kabels vom Kraftwerk zur Vertragsstadt, wo es ein gutes Stück geradeaus geht.</summary>
    static (int X, int Y)? Wire(World w)
    {
        var c = w.Cities[Town]; var q = new Queue<(int X, int Y, int N)>(); var far = new Dictionary<(int, int), int>();
        void Visit(int x, int y, int n) { if (w.CableAt(x, y) != null && far.TryAdd((x, y), n)) q.Enqueue((x, y, n)); }
        foreach (var k in c.Layout.Sockets) Visit(c.X + k.X + k.Dir.Dx(), c.Y + k.Y + k.Dir.Dy(), 1);
        while (q.TryDequeue(out var a)) for (var d = Dir.East; d <= Dir.North; d++) Visit(a.X + d.Dx(), a.Y + d.Dy(), a.N + 1);
        int most = far.Count == 0 ? 0 : far.Values.Max(); if (most is < 10 or > 24) return null; // zu kurz sieht man die Lücke schlecht, zu lang passt es nicht aufs Bild
        return far.Where(f => far.ContainsKey((f.Key.Item1 - 2, f.Key.Item2)) && far.ContainsKey((f.Key.Item1 + 2, f.Key.Item2))).OrderBy(f => Math.Abs(f.Value - most / 2)).ThenBy(f => f.Key).Select(f => ((int, int)?)f.Key).FirstOrDefault();
    }

    static World Copy(World w) => SaveGame.Read(SaveGame.Write(w));
    static void Go(World w, int seconds) { for (int i = 0; i < seconds * Second; i++) w.Step(); }
    /// <summary>Die Figur und ihre Gehilfen auf das nächste freie Feld.</summary>
    static void Stand(World w, int x, int y)
    {
        for (int d = 0; d < 20; d++) for (int cy = y - d; cy <= y + d; cy++) for (int cx = x - d; cx <= x + d; cx++)
            if (w.InBounds(cx, cy) && w.At(cx, cy) == null && w.CableAt(cx, cy) == null && w.Fits(EntityKind.Belt, cx, cy))
            {
                w.Player.MoveX = w.Player.MoveY = 0;
                foreach (var f in w.Helpers.Append<Worker>(w.Player)) (f.X, f.Y) = (f.PrevX, f.PrevY) = (cx + 0.5, cy + 0.5);
                return;
            }
    }
}
