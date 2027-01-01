using Fabrik.Sim;

/// <summary>Bandstrecken zum Anklicken: wo sie anfangen und enden, und was darauf wirklich fährt, nachgezählt Stück für Stück.</summary>
static class RouteTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Reach, Single, Mixed, Merging, Jammed, Sparse, Changing, Ends, Wild, Untouched);

    static World Empty(int speed = 0) { var w = new World(120, 80, 1) { Money = 10_000_000, BlueprintsFree = true }; for (int i = 0; i < speed; i++) w.TryBuy(Upgrade.BeltSpeed); w.Player.X = w.Player.Y = 2; return w; }
    static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity => w.TryPlace(k, x, y, d) && w.At(x, y) is T e ? e : throw new Exception($"{k} passt nicht auf {x}, {y}");
    static Belt Line(World w, int x, int y, Dir d, int n) { Belt b = null!; for (int i = 0; i < n; i++) b = Put<Belt>(w, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d); return b; }
    static bool Feed(World w, int x, int y, ItemType t) => w.At(x, y) is Belt b && b.TryInsert(w, t, b.Dir.Opposite(), b.Count == 0 ? 0 : Math.Clamp(b.Items[^1].Pos - Belt.Spacing, 0, w.BeltSpeed - 1), 0);
    /// <summary>Nimmt am Ende weg, was ankommt, höchstens alle so viele Ticks ein Stück.</summary>
    static ItemType Take(World w, Belt b, ref long next, int every = 0)
    {
        if (w.Tick < next || b.Count == 0 || b.Items[0].Pos < Belt.Length - Belt.Spacing) return ItemType.None;
        var t = b.Items[0].Type; b.Count--; Array.Copy(b.Slots, 1, b.Slots, 0, b.Count); next = w.Tick + every; return t;
    }
    static RouteWatch Watch(World w, int x, int y, bool over = false) { var r = new RouteWatch(); r.Follow(w, Route.At(w, w.At(x, y), over)!); return r; }
    static string Cells(Route r) => string.Join(" ", r.Pieces.Select(p => $"{p.On.X},{p.On.Y}"));
    static string Text(RouteLoad l) => $"{l.PerSecond:0.00}/s, {l.Queued} Felder Stau{(l.Moves ? "" : ", steht")}{(l.Full ? ", voll" : "")}: " + string.Join(", ", l.Goods.Select(g => $"{g.Item} {g.PerSecond:0.00}/s, {g.Lying} liegen"));

    static void Reach(Checker Check)
    {
        var w = Empty();
        Line(w, 20, 20, Dir.East, 6); Put<Splitter>(w, EntityKind.Splitter, 26, 20); Line(w, 27, 20, Dir.East, 4); Line(w, 26, 21, Dir.South, 3);
        Line(w, 23, 24, Dir.North, 4); // mündet von unten ein
        var first = Route.At(w, w.At(20, 20), false)!;
        Check("Bis zum Splitter, an der Einmündung vorbei", Cells(first) == "20,20 21,20 22,20 23,20 24,20 25,20", Cells(first));
        Check("Von jedem Feld aus dieselbe", Enumerable.Range(20, 6).All(x => Route.At(w, w.At(x, 20), false)!.Same(first)) && !Route.At(w, w.At(27, 20), false)!.Same(first) && !first.Same(null));
        Check("Die Einmündung zählt für sich", Cells(Route.At(w, w.At(23, 22), false)!) == "23,24 23,23 23,22 23,21");
        Check("Sie führt zum Splitter", first.EndOf(w) is Splitter && Route.At(w, w.At(23, 22), false)!.EndOf(w) is Belt { X: 23, Y: 20 } && Route.At(w, w.At(28, 20), false)!.EndOf(w) == null);

        w = Empty(); Line(w, 20, 20, Dir.East, 5); Put<Crossing>(w, EntityKind.Crossing, 25, 20); Line(w, 26, 20, Dir.East, 3); Line(w, 25, 17, Dir.South, 3); Line(w, 25, 21, Dir.South, 3);
        Route over = Route.At(w, w.At(25, 20), true)!, under = Route.At(w, w.At(25, 20), false)!;
        Check("Auf der Brücke zwei getrennte Strecken", over.Pieces.Count == 9 && under.Pieces.Count == 7 && !over.Same(under) && over.Same(Route.At(w, w.At(20, 20), false)) && under.Same(Route.At(w, w.At(25, 23), false)), $"{Cells(over)} | {Cells(under)}");

        w = Empty(); Line(w, 20, 20, Dir.East, 3); Line(w, 23, 20, Dir.South, 3); Line(w, 23, 23, Dir.West, 3); Line(w, 20, 23, Dir.North, 3);
        Check("Ein Ring hat ein Ende", Route.At(w, w.At(21, 20), false)!.Pieces.Count == 12);
    }

    static void Single(Checker Check)
    {
        foreach (int speed in new[] { 0, 4, 8 })
        {
            var w = Empty(speed); var end = Line(w, 20, 20, Dir.East, 30); var r = Watch(w, 25, 20); long next = 0; int got = 0;
            void Go(int ticks) { for (int i = 0; i < ticks; i++) { Feed(w, 20, 20, ItemType.Coal); w.Step(); r.Look(w); if (Take(w, end, ref next) != ItemType.None) got++; } }
            Go(1_200); got = 0; Go(600); var l = r.Read(w);
            Check($"Volles Band, Ausbau {speed}: Kohle, so viel es trägt", l is { Goods: [{ Item: ItemType.Coal } g], Full: true, Queued: 0, Moves: true } && Math.Abs(g.PerSecond - got / 30.0) < 0.03 * got / 30.0 && g.PerSecond == l.PerSecond, $"{Text(l)}, gezählt {got / 30.0:0.00}/s");
        }
    }

    static void Mixed(Checker Check)
    {
        var rng = new Random(7); var bad = new List<string>(); double worst = 0;
        ItemType[] all = [ItemType.Coal, ItemType.Dust, ItemType.IronOre, ItemType.Steel];
        for (int run = 0; run < 60; run++)
        {
            int length = rng.Next(1, 40), kinds = rng.Next(2, 5), every = rng.Next(0, 12); double[] share = [.. Enumerable.Range(0, kinds).Select(_ => 0.1 + rng.NextDouble())]; double sum = share.Sum();
            var w = Empty(rng.Next(0, 9)); var end = Line(w, 20, 20, Dir.East, length); var r = Watch(w, 20, 20); long next = 0;
            var came = new Dictionary<ItemType, int>(); var shown = new Dictionary<ItemType, double>();
            ItemType Pick() { double x = rng.NextDouble() * sum; for (int i = 0; i < kinds; i++) if ((x -= share[i]) < 0) return all[i]; return all[0]; }
            void Go(int ticks, bool count) { for (int i = 0; i < ticks; i++) { if (every == 0 || w.Tick % every == 0) Feed(w, 20, 20, Pick()); w.Step(); r.Look(w); var t = Take(w, end, ref next); if (!count) continue; if (t != ItemType.None) came[t] = came.GetValueOrDefault(t) + 1; foreach (var g in r.Read(w).Goods) shown[g.Item] = shown.GetValueOrDefault(g.Item) + g.PerSecond / ticks; } }
            Go(1_500, false); Go(4_000, true);
            foreach (var (t, n) in came)
            {
                double real = n / 200.0, off = Math.Abs(shown.GetValueOrDefault(t) - real) / (came.Values.Sum() / 200.0); worst = Math.Max(worst, off);
                if (off > 0.04) bad.Add($"Lauf {run}, {length} Felder, {t}: gezeigt {shown.GetValueOrDefault(t):0.00}, wirklich {real:0.00}");
            }
            if (shown.Keys.Except(came.Keys).Any()) bad.Add($"Lauf {run}: zeigt etwas, das nie kam");
            if (r.Read(w) is var l && Math.Abs(l.Goods.Sum(g => g.PerSecond) - l.PerSecond) > 1e-9) bad.Add($"Lauf {run}: Summe {Text(l)}");
        }
        Check($"60 gemischte Bänder: Im Mittel stimmt jede Ware (größte Abweichung {worst * 100:0.0} % des Bands)", bad.Count == 0, string.Join("; ", bad.Take(4)));
    }

    static void Merging(Checker Check)
    {
        var w = Empty(4); var end = Line(w, 20, 20, Dir.East, 20); Line(w, 30, 25, Dir.North, 5); var r = Watch(w, 22, 20); long next = 0; int coal = 0, iron = 0;
        for (int i = 0; i < 6_000; i++)
        {
            if (i % 20 == 0) Feed(w, 20, 20, ItemType.Coal); if (i % 30 == 0) Feed(w, 30, 25, ItemType.IronOre);
            w.Step(); r.Look(w); var t = Take(w, end, ref next); if (i >= 4_000) { if (t == ItemType.Coal) coal++; if (t == ItemType.IronOre) iron++; }
        }
        var l = r.Read(w);
        Check("Was unterwegs einmündet, kommt am Ende mit an", l is { Goods: [{ Item: ItemType.Coal } a, { Item: ItemType.IronOre } b] } && Math.Abs(a.PerSecond - coal / 100.0) < 0.1 && Math.Abs(b.PerSecond - iron / 100.0) < 0.1, $"{Text(l)}, gezählt {coal / 100.0:0.00} und {iron / 100.0:0.00}");
    }

    static void Jammed(Checker Check)
    {
        // Am Ende nimmt niemand etwas ab: Das Band läuft voll und steht, und das muss anders aussehen als ein fahrendes
        var w = Empty(); Line(w, 20, 20, Dir.East, 10); var r = Watch(w, 20, 20);
        for (int i = 0; i < 60; i++) { Feed(w, 20, 20, ItemType.Coal); w.Step(); r.Look(w); }
        var early = r.Read(w);
        for (int i = 0; i < 2_000; i++) { Feed(w, 20, 20, ItemType.Coal); w.Step(); r.Look(w); }
        var l = r.Read(w);
        Check("Noch unterwegs: Ware liegt darauf, am Ende kommt noch nichts an", early is { PerSecond: 0, Moves: true, Queued: 0, Goods: [{ PerSecond: 0, Lying: > 0 }] }, Text(early));
        Check("Voll und niemand nimmt ab: 0 am Ende, alles steht", l is { PerSecond: 0, Moves: false, Queued: 10, Full: false, Goods: [{ PerSecond: 0, Lying: 40 }] }, Text(l));

        // Am Ende geht es langsamer weiter, als das Band könnte
        var bad = new List<string>();
        foreach (int every in new[] { 8, 15, 40, 90 })
        {
            w = Empty(); var end = Line(w, 20, 20, Dir.East, 15); r = Watch(w, 20, 20); long next = 0; int got = 0;
            for (int i = 0; i < 4_000; i++) { Feed(w, 20, 20, i % 3 == 0 ? ItemType.Steel : ItemType.Coal); w.Step(); r.Look(w); if (Take(w, end, ref next, every) != ItemType.None && i >= 2_000) got++; }
            l = r.Read(w);
            if (l.Queued < 14 || l.Full || Math.Abs(l.PerSecond - got / 100.0) > 0.06 * got / 100.0) bad.Add($"alle {every} Ticks: {Text(l)}, gezählt {got / 100.0:0.00}");
        }
        Check("Rückstau: Der Durchsatz am Ende stimmt, und die Schlange reicht bis nach hinten", bad.Count == 0, string.Join("; ", bad));
    }

    static void Sparse(Checker Check)
    {
        // Selten ein Stück auf kurzer Strecke: Zwischendurch ist sie leer, die Liste darf trotzdem nicht flackern
        var w = Empty(8); var end = Line(w, 20, 20, Dir.East, 3); var r = Watch(w, 20, 20); long next = 0; int changes = 0, empty = 0; string was = "";
        for (int i = 0; i < 6_000; i++)
        {
            if (i % 60 == 0) Feed(w, 20, 20, i % 120 == 0 ? ItemType.Coal : ItemType.Steel);
            w.Step(); r.Look(w); Take(w, end, ref next); if (i < 2_000) continue;
            var l = r.Read(w); string now = string.Join(",", l.Goods.Select(g => g.Item)); if (now != was && was != "") changes++; was = now; if (l.Goods.Sum(g => g.Lying) == 0) empty++;
        }
        var last = r.Read(w);
        Check($"Selten ein Stück: Beide Waren bleiben stehen, auch wenn gerade nichts darauf liegt ({empty} leere Ticks)", changes == 0 && empty > 500 && last.Goods.Length == 2 && Math.Abs(last.Goods[0].PerSecond - last.Goods[1].PerSecond) < 0.06, $"{changes} Wechsel, {Text(last)}");
        for (int i = 0; i < 40 * World.TicksPerSecond; i++) { w.Step(); r.Look(w); Take(w, end, ref next); }
        Check("Kommt nichts mehr, ist die Liste leer", r.Read(w) is { PerSecond: 0, Goods: [] }, Text(r.Read(w)));
    }

    static void Changing(Checker Check)
    {
        // Die Ladung wechselt, und die Strecke wird länger, kürzer und geteilt, während das Fenster offen ist
        var w = Empty(2); var end = Line(w, 20, 20, Dir.East, 12); var r = Watch(w, 20, 20); long next = 0;
        void Go(int ticks, ItemType t) { for (int i = 0; i < ticks; i++) { Feed(w, 20, 20, t); w.Step(); if (w.At(20, 20) is { } b && Route.At(w, b, false) is { } route) r.Follow(w, route); r.Look(w); Take(w, end, ref next); } }
        Go(1_000, ItemType.Coal); Go(1_000, ItemType.IronOre); var l = r.Read(w);
        Check("Andere Ware: Nach kurzer Zeit steht nur noch die neue da", l.Goods is [{ Item: ItemType.IronOre }], Text(l));
        w.Remove(25, 20); Put<Splitter>(w, EntityKind.Splitter, 25, 20); Go(5, ItemType.IronOre); Check("Mit einem Splitter darin endet sie dort", Route.At(w, w.At(20, 20), false)!.Pieces.Count == 5 && r.Read(w).Goods.Sum(g => g.Lying) <= 20, Text(r.Read(w)));
        w.Remove(22, 20); Go(5, ItemType.IronOre); Check("Mit einer Lücke auch", Route.At(w, w.At(20, 20), false)!.Pieces.Count == 2, Text(r.Read(w)));
    }

    static void Ends(Checker Check)
    {
        var w = Empty(); var p = Put<Plant>(w, EntityKind.Plant, 40, 20, Dir.East); var (x, y) = (39, 21); Line(w, 30, y, Dir.East, 10);
        Check("Führt ins Kraftwerk", Route.At(w, w.At(x, y), false)!.EndOf(w) == p, $"{Route.At(w, w.At(x, y), false)!.EndOf(w)?.Kind}");
        Line(w, 30, 40, Dir.East, 5); Put<Pole>(w, EntityKind.Pole, 35, 40); Check("Ein Mast nimmt nichts an", Route.At(w, w.At(31, 40), false)!.EndOf(w) == null);
        Line(w, 0, 60, Dir.East, 2); Line(w, 5, 60, Dir.West, 3); Check("Zwei Bänder gegeneinander enden im Leeren", Route.At(w, w.At(1, 60), false)!.EndOf(w) == null);
        Line(w, 3, 70, Dir.West, 4); Check("Am Kartenrand auch", Route.At(w, w.At(2, 70), false)!.EndOf(w) == null);
    }

    /// <summary>Beliebige Knäuel: Jedes Feld gehört zu genau einer Strecke, und von jedem ihrer Felder aus findet man dieselbe.</summary>
    static void Wild(Checker Check)
    {
        var bad = new List<string>(); int routes = 0;
        for (int seed = 0; seed < 200 && bad.Count < 4; seed++)
        {
            var rng = new Random(seed); var w = Empty(); const int x0 = 30, y0 = 30, size = 14;
            for (int i = 0; i < 160; i++) { int k = rng.Next(12); w.TryPlace(k == 0 ? EntityKind.Splitter : k < 3 ? EntityKind.Crossing : EntityKind.Belt, x0 + rng.Next(size), y0 + rng.Next(size), (Dir)rng.Next(4)); }
            var owner = new Dictionary<(Entity, Dir), Route>();
            foreach (var (e, over) in Enumerable.Range(0, size * size).Select(i => w.At(x0 + i % size, y0 + i / size)).Where(e => e is Belt or Crossing).SelectMany(e => e is Crossing ? new[] { (e, false), (e, true) } : [(e, false)]))
            {
                var r = Route.At(w, e, over)!; routes++;
                var way = e is Crossing c ? (over ? c.Over : c.Under).Dir : e!.Dir;
                if (!r.Pieces.Exists(p => p.On == e && p.Way == way)) bad.Add($"{seed}: {e!.X},{e.Y} fehlt in der eigenen Strecke");
                if (r.Pieces.Select(p => (p.On, p.Way)).Distinct().Count() != r.Pieces.Count) bad.Add($"{seed}: ein Feld doppelt");
                // Ein Ring fängt da an, wo man hineinzeigt. Sonst ist es von überall dieselbe Liste
                bool ring = r.Pieces[^1] is var last && (last.On.X + last.Way.Dx(), last.On.Y + last.Way.Dy()) == (r.Pieces[0].On.X, r.Pieces[0].On.Y);
                foreach (var p in r.Pieces)
                {
                    if (!owner.TryAdd((p.On, p.Way), r) && owner[(p.On, p.Way)] is var other && !(ring ? other.Pieces.Select(q => (q.On, q.Way)).ToHashSet().SetEquals(r.Pieces.Select(q => (q.On, q.Way))) : other.Same(r))) { bad.Add($"{seed}: {p.On.X},{p.On.Y} gehört zu zwei Strecken: {Cells(other)} | {Cells(r)}"); break; }
                }
                var watch = new RouteWatch(); watch.Follow(w, r); watch.Look(w); watch.Read(w);
            }
        }
        Check($"200 Knäuel: Jedes Feld gehört zu genau einer Strecke ({routes} angesehen)", bad.Count == 0, string.Join("; ", bad.Take(3)));
    }

    /// <summary>Zusehen ändert nichts am Spiel.</summary>
    static void Untouched(Checker Check)
    {
        World Play(bool look)
        {
            var w = Empty(3); JunctionTests.Knot(w); var all = look ? w.Belts.Where(b => w.At(b.X, b.Y) == b).Select(b => { var r = new RouteWatch(); r.Follow(w, Route.At(w, b, false)!); return r; }).ToList() : [];
            for (int i = 0; i < 2_000; i++) { w.Step(); foreach (var r in all) { r.Look(w); if (i % 50 == 0) r.Read(w); } }
            return w;
        }
        Check("Zusehen ändert nichts am Spiel", SaveGame.Write(Play(true)) == SaveGame.Write(Play(false)));
    }
}
