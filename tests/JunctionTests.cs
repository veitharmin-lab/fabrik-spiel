using System.Text.Json.Nodes;
using Fabrik.Sim;

/// <summary>Splitter und Bandbrücken: verteilen, kreuzen, umbauen, speichern.</summary>
static class JunctionTests
{
    public static void Run(Action<string, bool, string> check, int maps)
        => TestParts.Run(check, Shares, Mixed, Blocked, Closing, Neighbours, Independent, Rows, Directions, Loops, Replacing, Planning, Dragging, Turning, Buildings, Saves, Damaged, Speed, C => Random(C, maps));

    // ---- Werkzeug ----

    static World Empty(int speed = 0) { var w = new World(120, 80, 1) { Money = 10_000_000, BlueprintsFree = true }; for (int i = 0; i < speed; i++) w.TryBuy(Upgrade.BeltSpeed); w.Player.X = w.Player.Y = 38; return w; }
    static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity => w.TryPlace(k, x, y, d) && w.At(x, y) is T e ? e : throw new Exception($"{k} passt nicht auf {x}, {y}");
    /// <summary>Eine Reihe Bänder, Ergebnis ist das letzte.</summary>
    static Belt Line(World w, int x, int y, Dir d, int n) { Belt b = null!; for (int i = 0; i < n; i++) b = Put<Belt>(w, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d); return b; }
    static Belt BeltAt(World w, int x, int y) => (Belt)w.At(x, y)!;
    /// <summary>Legt hinten auf, sooft Platz ist, so dicht wie ein volles Band davor.</summary>
    static bool Feed(World w, Belt b, ItemType t = ItemType.Coal) => b.TryInsert(w, t, b.Dir.Opposite(), b.Count == 0 ? 0 : Math.Clamp(b.Items[^1].Pos - Belt.Spacing, 0, w.BeltSpeed - 1), 0);
    /// <summary>Nimmt vorn weg, was ankommt. Bremst das Band nie.</summary>
    static ItemType Take(Belt b)
    {
        if (b.Count == 0 || b.Items[0].Pos < Belt.Length - Belt.Spacing) return ItemType.None;
        var t = b.Items[0].Type; b.Count--; Array.Copy(b.Slots, 1, b.Slots, 0, b.Count); return t;
    }
    static (int x, int y) From(int x, int y, Dir d, int n) => (x + n * d.Dx(), y + n * d.Dy());

    /// <summary>Eine Acht mit Splitter und Brücke, auf der Kohle kreist, irgendwo auf dieser Karte. Für andere Tests.</summary>
    internal static void Knot(World w)
    {
        for (int y = 2; y < w.Height - 10; y++) for (int x = 2; x < w.Width - 10; x++)
        {
            if (!Enumerable.Range(0, 64).All(i => w.Fits(EntityKind.Pole, x + i % 8, y + i / 8) && w.OrderAt(x + i % 8, y + i / 8) == null)) continue;
            Line(w, x, y + 3, Dir.East, 6); Line(w, x + 6, y + 3, Dir.South, 3); Line(w, x + 6, y + 6, Dir.West, 3); Line(w, x + 3, y + 6, Dir.North, 5); Line(w, x + 3, y + 1, Dir.West, 3); Line(w, x, y + 1, Dir.South, 2);
            Put<Crossing>(w, EntityKind.Crossing, x + 3, y + 3); Put<Splitter>(w, EntityKind.Splitter, x + 6, y + 5, Dir.South); Line(w, x + 7, y + 5, Dir.South, 1);
            foreach (var b in w.Belts) if (b.X >= x && b.X < x + 8 && b.Y >= y && b.Y < y + 8 && b.X % 2 == 0 && b.TryInsert(w, ItemType.Coal, b.Dir.Opposite(), 9, 0)) w.CoalMined++;
            return;
        }
        throw new Exception("kein Platz");
    }

    static IEnumerable<Entity> Things(World w) => w.Belts.Concat<Entity>(w.Splitters).Concat(w.Crossings);
    static int OnBelts(World w) => Things(w).Sum(e => World.ItemsOn(e).Count);

    /// <summary>Was auf Bändern, Splittern und Brücken in jedem Tick stimmen muss.</summary>
    internal static string? Odd(World w)
    {
        foreach (var e in Things(w))
        {
            foreach (var i in World.ItemsOn(e)) if (Math.Abs(i.Moved) > w.BeltSpeed) return $"{e.Kind} {e.X},{e.Y}: ein Teil springt um {i.Moved}";
            switch (e)
            {
                case Belt b: if (Lies(b.Items, 0, Belt.Length - 1, b.Dir, false) is { } a) return $"Band {b.X},{b.Y}: {a}"; break;
                case Crossing c:
                    if ((c.Over.Dir, c.Under.Dir) != Crossing.WaysOf(c.Dir)) return $"Brücke {c.X},{c.Y} zeigt {c.Dir}, läuft aber {c.Over.Dir} und {c.Under.Dir}";
                    if ((Lies(c.Over.Items, 0, Belt.Length - 1, c.Over.Dir, true) ?? Lies(c.Under.Items, 0, Belt.Length - 1, c.Under.Dir, true)) is { } o) return $"Brücke {c.X},{c.Y}: {o}";
                    break;
                case Splitter s:
                    if (Lies(s.In.Items, 0, Splitter.Middle - 1, s.Dir, true) is { } p) return $"Splitter {s.X},{s.Y} Eingang: {p}";
                    for (int i = 0; i < Splitter.Ways; i++) if (Lies(s.Out(i).Items, Splitter.Middle, Belt.Length - 1, s.Dir, true) is { } q) return $"Splitter {s.X},{s.Y} Ausgang {i}: {q}";
                    break;
            }
        }
        return null;

        static string? Lies(ReadOnlySpan<BeltItem> items, int from, int to, Dir dir, bool straight)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Pos < from || items[i].Pos > to) return $"Teil bei {items[i].Pos}";
                if (i > 0 && items[i - 1].Pos - items[i].Pos < Belt.Spacing) return $"zu eng: {items[i - 1].Pos} und {items[i].Pos}";
                if (straight && items[i].From != dir.Opposite()) return $"Teil kam von {items[i].From}";
            }
            return null;
        }
    }

    /// <summary>Ein Splitter mit Bändern an den gewünschten Ausgängen (Bit 0 geradeaus, 1 rechts, 2 links), drei Felder lang.</summary>
    static (World w, Belt start, Splitter s, Belt?[] ends) Star(Dir d, int open, int speed = 0)
    {
        var w = Empty(speed); const int X = 40, Y = 40;
        var (bx, by) = From(X, Y, d.Opposite(), 3); Line(w, bx, by, d, 3);
        var s = Put<Splitter>(w, EntityKind.Splitter, X, Y, d);
        var ends = new Belt?[3];
        for (int i = 0; i < 3; i++) if ((open >> i & 1) != 0) { var (ox, oy) = From(X, Y, s.WayOf(i), 1); ends[i] = Line(w, ox, oy, s.WayOf(i), 3); }
        return (w, BeltAt(w, bx, by), s, ends);
    }

    // ---- Splitter ----

    static void Shares(Checker Check)
    {
        string bad = ""; double least = 99;
        for (int speed = 0; speed <= World.MaxUpgradeLevel; speed++)
            for (var d = Dir.East; d <= Dir.North; d++)
                for (int open = 1; open < 8; open++)
                {
                    var (w, start, s, ends) = Star(d, open, speed);
                    var got = new int[3]; int ways = int.PopCount(open);
                    for (int t = 0; t < 2400; t++)
                    {
                        Feed(w, start); w.Step(); if (Odd(w) is { } o) bad = o;
                        for (int i = 0; i < 3; i++) if (ends[i] is { } e && Take(e) != ItemType.None && t >= 400) got[i]++;
                    }
                    double rate = got.Sum() / 100.0, share = rate / w.BeltMaxRate; least = Math.Min(least, share);
                    var used = got.Where((_, i) => (open >> i & 1) != 0).ToArray();
                    if (used.Max() - used.Min() > 1) bad = $"Stufe {speed}, {d}, Ausgänge {open}: {string.Join("/", got)}";
                    if (got.Where((_, i) => (open >> i & 1) == 0).Sum() > 0) bad = "Ware an geschlossenem Ausgang";
                }
        Check("Splitter teilt gerecht, in jeder Richtung, jedem Tempo und mit ein bis drei Ausgängen", bad == "", bad);
        Check("Er bremst das Band nicht", least > 0.97, $"mindestens {least:P1}");
        // Genau der Reihe nach
        {
            var (w, start, s, ends) = Star(Dir.East, 7); var order = new List<int>(); var last = new int[3];
            for (int t = 0; t < 600; t++) { Feed(w, start); w.Step(); for (int i = 0; i < 3; i++) { if (s.Out(i).Count > last[i]) order.Add(i); last[i] = s.Out(i).Count; Take(ends[i]!); } }
            Check("Er gibt reihum ab: geradeaus, rechts, links", order.Count > 20 && order.Select((o, i) => o == i % 3).All(x => x), string.Concat(order.Take(12)));
        }
        // Hintereinander: ein Halb, ein Viertel, ein Achtel
        {
            var w = Empty(); Line(w, 20, 20, Dir.East, 2); var got = new int[4]; var ends = new Belt[4];
            for (int i = 0; i < 3; i++) { Put<Splitter>(w, EntityKind.Splitter, 22 + 3 * i, 20); ends[i] = Line(w, 22 + 3 * i, 21, Dir.South, 3); var last = Line(w, 23 + 3 * i, 20, Dir.East, 2); if (i == 2) ends[3] = last; }
            for (int t = 0; t < 8000; t++) { Feed(w, BeltAt(w, 20, 20)); w.Step(); for (int i = 0; i < 4; i++) if (Take(ends[i]) != ItemType.None) got[i]++; }
            double all = got.Sum(); Check("Drei hintereinander: ein Halb, ein Viertel, zwei Achtel", Math.Abs(got[0] / all - 0.5) < 0.01 && Math.Abs(got[1] / all - 0.25) < 0.01 && Math.Abs(got[2] - got[3]) <= 2, string.Join("/", got));
        }
        // Direkt aneinander, ohne Band dazwischen
        {
            var w = Empty(); Line(w, 20, 20, Dir.East, 2); var got = new int[4]; var ends = new Belt[4];
            for (int i = 0; i < 3; i++) { Put<Splitter>(w, EntityKind.Splitter, 22 + i, 20); ends[i] = Line(w, 22 + i, i % 2 == 0 ? 21 : 19, i % 2 == 0 ? Dir.South : Dir.North, 3); }
            ends[3] = Line(w, 25, 20, Dir.East, 2); string odd = "";
            for (int t = 0; t < 8000; t++) { Feed(w, BeltAt(w, 20, 20)); w.Step(); if (Odd(w) is { } o) odd = o; for (int i = 0; i < 4; i++) if (Take(ends[i]) != ItemType.None) got[i]++; }
            double all = got.Sum(); Check("Auch direkt aneinander", odd == "" && all / 400 > 0.97 * w.BeltMaxRate && Math.Abs(got[0] / all - 0.5) < 0.01 && Math.Abs(got[2] - got[3]) <= 2, $"{string.Join("/", got)} {odd}");
        }
    }

    /// <summary>Ein Band mit mehreren Waren: Jede wird für sich geteilt, sonst bekäme ein Werk immer nur die eine.</summary>
    static void Mixed(Checker Check)
    {
        string bad = "";
        foreach (int open in new[] { 3, 5, 6, 7 }) foreach (var mix in new ItemType[][] { [ItemType.Lithium, ItemType.CopperOre], [ItemType.IronOre, ItemType.IronOre, ItemType.IronOre, ItemType.Coal], [ItemType.Coal, ItemType.IronOre, ItemType.Lithium] })
        {
            var (w, start, _, ends) = Star(Dir.East, open); var got = new Dictionary<(int, ItemType), int>(); int fed = 0;
            for (int t = 0; t < 20_000; t++) { if (Feed(w, start, mix[fed % mix.Length])) fed++; w.Step(); for (int i = 0; i < 3; i++) if (ends[i] is { } e && Take(e) is var g and not ItemType.None) got[(i, g)] = got.GetValueOrDefault((i, g)) + 1; }
            foreach (var kinds in got.GroupBy(g => g.Key.Item2)) if (kinds.Count() != ends.Count(e => e != null) || kinds.Max(k => k.Value) - kinds.Min(k => k.Value) > 1) bad += $"Ausgänge {open}, {kinds.Key}: {string.Join("/", kinds.Select(k => k.Value))}. ";
        }
        Check("Kommen Waren abwechselnd, bekommt trotzdem jeder Ausgang von allen gleich viel", bad == "", bad);
        {
            var w = Empty(); foreach (var tech in ResearchTree.All) w.Learn(tech.Tech); Line(w, 30, 40, Dir.East, 6); Put<Splitter>(w, EntityKind.Splitter, 36, 40); Line(w, 37, 40, Dir.East, 5); Line(w, 36, 41, Dir.South, 6); Line(w, 36, 47, Dir.East, 6);
            Entity? one = null, two = null;
            foreach (int off in new[] { 0, 1, 2 }) { one ??= w.TryPlace(EntityKind.CellWorks, 42, 40 - off, Dir.East) ? w.At(42, 40) : null; two ??= w.TryPlace(EntityKind.CellWorks, 42, 47 - off, Dir.East) ? w.At(42, 47) : null; }
            int fed = 0; for (int t = 0; t < 6_000; t++) { if (Feed(w, BeltAt(w, 30, 40), fed % 2 == 0 ? ItemType.Lithium : ItemType.CopperOre)) fed++; w.Step(); }
            Check("Zwei Zellenwerke hinter einem Splitter bekommen beide Zutaten", new[] { one, two }.All(e => e is Works z && z.Stock[(int)ItemType.Lithium] > 0 && z.Stock[(int)ItemType.CopperOre] > 0), $"{fed} Teile, {string.Join(" und ", new[] { one, two }.Select(e => e is Works z ? $"{z.Stock[(int)ItemType.Lithium]}/{z.Stock[(int)ItemType.CopperOre]}" : "kein Werk"))}");
        }
    }

    static void Blocked(Checker Check)
    {
        string bad = "";
        for (int stuck = 1; stuck < 7; stuck++)
        {
            var (w, start, s, ends) = Star(Dir.South, 7); var got = new int[3];
            for (int t = 0; t < 4000; t++) { Feed(w, start); w.Step(); if (Odd(w) is { } o) bad = o; for (int i = 0; i < 3; i++) if ((stuck >> i & 1) == 0 && Take(ends[i]!) != ItemType.None && t >= 2000) got[i]++; }
            var free = got.Where((_, i) => (stuck >> i & 1) == 0).ToArray();
            if (free.Sum() / 100.0 < 0.97 * w.BeltMaxRate || free.Max() - free.Min() > 1) bad = $"voll {stuck}: {string.Join("/", got)}";
        }
        Check("Ist ein Ausgang voll, bekommen die anderen alles", bad == "", bad);
        {
            var (w, start, s, ends) = Star(Dir.West, 7); int fed = 0;
            for (int t = 0; t < 3000; t++) { if (Feed(w, start)) fed++; w.Step(); }
            Check("Sind alle voll, staut es sich zurück, und nichts geht verloren", OnBelts(w) == fed && !Feed(w, start) && s.In.Count == 2 && s.Count == 8, $"{fed} drauf, {OnBelts(w)} da, {s.Count} im Splitter");
            int got = 0; for (int t = 0; t < 3000; t++) { w.Step(); for (int i = 0; i < 3; i++) if (Take(ends[i]!) != ItemType.None) got++; }
            Check("Danach läuft alles ab", got == fed && OnBelts(w) == 0, $"{got} von {fed}");
        }
        {   // Zwei Sorten: Will vorn niemand die eine, bleibt nur dieser Ausgang stehen
            var w = Empty(); Line(w, 20, 20, Dir.East, 2); Put<Splitter>(w, EntityKind.Splitter, 22, 20); Line(w, 23, 20, Dir.East, 2);
            var p = Put<Plant>(w, EntityKind.Plant, 25, 19); var end = Line(w, 22, 21, Dir.South, 3); int ore = 0, coal = 0;
            for (int t = 0; t < 6000; t++) { Feed(w, BeltAt(w, 20, 20), t / 60 % 2 == 0 ? ItemType.Coal : ItemType.IronOre); w.Step(); var got = Take(end); if (got == ItemType.Coal) coal++; if (got == ItemType.IronOre) ore++; }
            Check("Ein Kraftwerk, das Erz nicht nimmt, hält nur seinen Ausgang auf", ore > 200 && coal > 100 && p.Coal + w.CoalBurned > 0, $"{ore} Erz und {coal} Kohle am anderen");
        }
    }

    static void Closing(Checker Check)
    {
        string bad = "";
        for (int gone = 0; gone < 3; gone++)
        {
            var (w, start, s, ends) = Star(Dir.East, 7); int fed = 0, got = 0;
            for (int t = 0; t < 1500; t++) { if (Feed(w, start)) fed++; w.Step(); } // alles voll
            var way = s.WayOf(gone); w.Remove(s.X + way.Dx(), s.Y + way.Dy()); int lost = 4; w.Remove(ends[gone]!.X, ends[gone]!.Y); w.Remove(ends[gone]!.X - way.Dx(), ends[gone]!.Y - way.Dy()); lost = 12;
            for (int t = 0; t < 3000; t++) { w.Step(); if (Odd(w) is { } o) bad = o; for (int i = 0; i < 3; i++) if (i != gone && Take(ends[i]!) != ItemType.None) got++; }
            if (s.Count != 0 || got != fed - lost) bad = $"Ausgang {gone}: {fed} drauf, {lost} abgerissen, {got} angekommen, {s.Count} liegen noch";
        }
        Check("Wird ein Ausgang abgerissen, nimmt seine Ware einen anderen", bad == "", bad);
        {
            var (w, start, s, ends) = Star(Dir.East, 1); for (int t = 0; t < 800; t++) { Feed(w, start); w.Step(); }
            w.Remove(s.X + 1, s.Y); int n = s.Count; for (int t = 0; t < 200; t++) w.Step();
            bool kept = s.Count == n; Put<Belt>(w, EntityKind.Belt, s.X + 1, s.Y); int got = 0; for (int t = 0; t < 800; t++) { w.Step(); if (Take(ends[0]!) != ItemType.None) got++; }
            Check("Ohne Ausgang wartet sie, bis es wieder einen gibt", kept && s.Count == 0 && got > n, $"{n} gewartet");
        }
        {
            var w = Empty(); var s = Put<Splitter>(w, EntityKind.Splitter, 40, 40); w.Step();
            Check("Steht er allein, ist kein Ausgang offen", !s.IsOpen(0) && !s.IsOpen(1) && !s.IsOpen(2));
            Line(w, 40, 41, Dir.South, 2); w.Step(); Check("Ein Band daneben öffnet genau seinen Ausgang", !s.IsOpen(0) && s.IsOpen(1) && !s.IsOpen(2));
        }
    }

    /// <summary>Was rechts und links am Splitter liegt.</summary>
    static void Neighbours(Checker Check)
    {
        bool Open(Action<World> build, int way = 1, Dir d = Dir.East) { var w = Empty(); Line(w, 37, 40, Dir.East, 3); var s = Put<Splitter>(w, EntityKind.Splitter, 40, 40, d); build(w); w.Step(); return s.IsOpen(way); }
        Check("Ein Band, das nebenher läuft, bekommt nichts ab", !Open(w => Line(w, 36, 41, Dir.East, 9)) && !Open(w => Line(w, 44, 41, Dir.West, 9)));
        Check("Eins, das neben ihm anfängt, schon", Open(w => Line(w, 40, 41, Dir.East, 5)) && Open(w => Line(w, 40, 41, Dir.West, 5)) && Open(w => Line(w, 40, 39, Dir.East, 5), 2));
        Check("Bekommt es später eigene Ware von hinten, gehört es nicht mehr dazu", !Open(w => { Line(w, 40, 41, Dir.East, 5); Line(w, 39, 41, Dir.East, 1); }));
        Check("Eins, das auf ihn zuläuft, bekommt nichts", !Open(w => Line(w, 40, 43, Dir.North, 3)));
        Check("Zwei Splitter dürfen dasselbe Band anfangen", Open(w => { Line(w, 40, 41, Dir.East, 5); Line(w, 37, 42, Dir.East, 3); Put<Splitter>(w, EntityKind.Splitter, 40, 42); }));
        Check("Ein Kraftwerk mit der Klappe zu ihm bekommt Kohle, eins mit der Wand nicht", Open(w => Put<Plant>(w, EntityKind.Plant, 39, 41, Dir.South)) && !Open(w => Put<Plant>(w, EntityKind.Plant, 39, 41, Dir.East)));
        Check("Von einem Splitter in den nächsten nur von hinten", Open(w => Put<Splitter>(w, EntityKind.Splitter, 40, 41, Dir.South)) && !Open(w => Put<Splitter>(w, EntityKind.Splitter, 40, 41, Dir.East)));
        Check("Geradeaus läuft es wie jedes Band auch seitlich auf ein anderes", Open(w => Line(w, 41, 36, Dir.South, 9), 0) && !Open(w => Line(w, 43, 40, Dir.West, 3), 0));
        Check("Masten und Minen sind kein Ausgang", !Open(w => Put<Pole>(w, EntityKind.Pole, 40, 41)));
        {   // Von der Seite nimmt er nichts an
            var w = Empty(); Line(w, 37, 40, Dir.East, 3); var s = Put<Splitter>(w, EntityKind.Splitter, 40, 40); Line(w, 41, 40, Dir.East, 3); Line(w, 40, 43, Dir.North, 3);
            for (int t = 0; t < 600; t++) { Feed(w, BeltAt(w, 40, 43)); w.Step(); Take(BeltAt(w, 43, 40)); }
            Check("Von der Seite nimmt er nichts an", s.Count == 0 && BeltAt(w, 40, 41).Count == 4);
        }
        {   // Mine gibt direkt hinein
            var w = Empty(); w.PutCoal(40, 40, 2); var m = Put<Miner>(w, EntityKind.Miner, 40, 40); m.OwnPower = true; var (ox, oy) = World.OutputCell(40, 40, 2, Dir.East);
            var s = Put<Splitter>(w, EntityKind.Splitter, ox, oy); var a = Line(w, ox + 1, oy, Dir.East, 2); var b = Line(w, ox, oy + 1, Dir.South, 2); int na = 0, nb = 0;
            for (int t = 0; t < 4000; t++) { w.Step(); if (Take(a) != ItemType.None) na++; if (Take(b) != ItemType.None) nb++; }
            Check("Die Rutsche einer Mine darf direkt hineingeben", na > 30 && Math.Abs(na - nb) <= 1, $"{na} und {nb}");
        }
    }

    // ---- Brücke ----

    /// <summary>Zwei Bänder, die sich auf 40, 40 kreuzen.</summary>
    static (Belt a, Belt b, Belt endA, Belt endB) Cross(World w, Dir over, Dir under, Dir placed)
    {
        foreach (var d in new[] { over, under }) { var (x, y) = From(40, 40, d.Opposite(), 3); Line(w, x, y, d, 3); (x, y) = From(40, 40, d, 1); Line(w, x, y, d, 3); }
        Put<Crossing>(w, EntityKind.Crossing, 40, 40, placed);
        Belt At(Dir d, int n) { var (x, y) = From(40, 40, d, n); return BeltAt(w, x, y); }
        return (At(over.Opposite(), 3), At(under.Opposite(), 3), At(over, 3), At(under, 3));
    }

    static void Independent(Checker Check)
    {
        string bad = ""; double least = 9;
        foreach (var over in new[] { Dir.East, Dir.West }) foreach (var under in new[] { Dir.South, Dir.North })
            for (var placed = Dir.East; placed <= Dir.North; placed++)
                foreach (int speed in new[] { 0, 3, 8 })
                {
                    var w = Empty(speed); var (a, b, endA, endB) = Cross(w, over, under, placed); int na = 0, nb = 0;
                    for (int t = 0; t < 1400; t++)
                    {
                        Feed(w, a, ItemType.Coal); Feed(w, b, ItemType.IronOre); w.Step(); if (Odd(w) is { } o) bad = o;
                        var (ga, gb) = (Take(endA), Take(endB)); if (ga == ItemType.IronOre || gb == ItemType.Coal) bad = "vermischt";
                        if (t >= 400) { if (ga != ItemType.None) na++; if (gb != ItemType.None) nb++; }
                    }
                    least = Math.Min(least, Math.Min(na, nb) / 50.0 / w.BeltMaxRate);
                    if (Crossing.WaysOf(((Crossing)w.At(40, 40)!).Dir) != (over, under)) bad = $"{over} und {under}, hingelegt {placed}: läuft {((Crossing)w.At(40, 40)!).Dir}";
                }
        Check("Beide Bänder laufen in jeder Richtung aneinander vorbei, egal wie herum die Brücke hingelegt wurde", bad == "", bad);
        Check("Keins wird langsamer", least > 0.97, $"mindestens {least:P1}");
        foreach (bool top in new[] { true, false })
        {
            var w = Empty(); var (a, b, endA, endB) = Cross(w, Dir.East, Dir.South, Dir.East); int n = 0;
            for (int t = 0; t < 2000; t++) { Feed(w, a); Feed(w, b, ItemType.IronOre); w.Step(); if (Take(top ? endB : endA) != ItemType.None && t >= 1000) n++; }
            Check($"Steht {(top ? "oben" : "unten")} alles still, läuft es {(top ? "unten" : "oben")} weiter", n / 50.0 > 0.97 * w.BeltMaxRate, $"{n / 50.0:0.00} je Sekunde");
        }
        {
            var w = Empty(); Line(w, 37, 40, Dir.East, 3); Put<Crossing>(w, EntityKind.Crossing, 40, 40); int fed = 0;
            for (int t = 0; t < 1000; t++) { if (Feed(w, BeltAt(w, 37, 40))) fed++; w.Step(); }
            Check("Endet die Brücke im Nichts, bleibt die Ware darauf liegen", fed == 16 && OnBelts(w) == 16, $"{fed}");
        }
    }

    static void Rows(Checker Check)
    {
        string bad = "";
        for (int n = 2; n <= 6; n++) foreach (var d in new[] { Dir.East, Dir.West, Dir.North, Dir.South })
        {   // quer über n Bänder, die abwechselnd hin und her laufen
            var w = Empty(); var side = d.Next(); var starts = new List<Belt>(); var ends = new List<Belt>();
            for (int i = 0; i < n; i++)
            {
                var way = i % 2 == 0 ? side : side.Opposite(); var (x, y) = From(40, 40, d, i); var (x0, y0) = From(x, y, way.Opposite(), 2);
                starts.Add(Line(w, x0, y0, way, 2)); (x0, y0) = From(x, y, way, 1); ends.Add(Line(w, x0, y0, way, 2));
            }
            var (sx, sy) = From(40, 40, d.Opposite(), 2); starts.Add(Line(w, sx, sy, d, 2)); starts[^1] = BeltAt(w, sx, sy); (sx, sy) = From(40, 40, d, n); ends.Add(Line(w, sx, sy, d, 2));
            for (int i = 0; i < n; i++) { var way = i % 2 == 0 ? side : side.Opposite(); var (x, y) = From(40, 40, d, i); (x, y) = From(x, y, way.Opposite(), 2); starts[i] = BeltAt(w, x, y); }
            for (int i = 0; i < n; i++) { var (x, y) = From(40, 40, d, i); Put<Crossing>(w, EntityKind.Crossing, x, y, (Dir)(i * 7 % 4)); }
            var got = new int[n + 1];
            for (int t = 0; t < 1600; t++) { for (int i = 0; i <= n; i++) Feed(w, starts[i], (ItemType)(i + 1)); w.Step(); if (Odd(w) is { } o) bad = o; for (int i = 0; i <= n; i++) { var g = Take(ends[i]); if (g == ItemType.None) continue; if (g != (ItemType)(i + 1)) bad = "vermischt"; if (t >= 600) got[i]++; } }
            if (got.Min() / 50.0 < 0.97 * w.BeltMaxRate) bad = $"{n} Bänder nach {d}: {string.Join("/", got)}";
        }
        Check("Mehrere Brücken hintereinander führen über zwei bis sechs Bänder", bad == "", bad);
        {   // Ein ganzes Feld aus Brücken
            var w = Empty(); const int N = 8; bad = ""; var got = new int[2 * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) Put<Crossing>(w, EntityKind.Crossing, 30 + x, 30 + y, (Dir)((x * 3 + y) % 4));
            for (int i = 0; i < N; i++) { bool on = i % 3 != 0; Line(w, on ? 28 : 30 + N + 1, 30 + i, on ? Dir.East : Dir.West, 2); Line(w, on ? 30 + N : 29, 30 + i, on ? Dir.East : Dir.West, 2); Line(w, 30 + i, on ? 28 : 30 + N + 1, on ? Dir.South : Dir.North, 2); Line(w, 30 + i, on ? 30 + N : 29, on ? Dir.South : Dir.North, 2); }
            for (int t = 0; t < 2400; t++)
            {
                for (int i = 0; i < N; i++) { bool on = i % 3 != 0; Feed(w, BeltAt(w, on ? 28 : 30 + N + 1, 30 + i), (ItemType)(1 + i)); Feed(w, BeltAt(w, 30 + i, on ? 28 : 30 + N + 1), (ItemType)(1 + i)); }
                w.Step(); if (Odd(w) is { } o) bad = o;
                for (int i = 0; i < N; i++) { bool on = i % 3 != 0; foreach (var (k, e) in new[] { (i, BeltAt(w, on ? 30 + N + 1 : 28, 30 + i)), (N + i, BeltAt(w, 30 + i, on ? 30 + N + 1 : 28)) }) { var g = Take(e); if (g == ItemType.None) continue; if (g != (ItemType)(1 + i)) bad = "vermischt"; if (t >= 1400) got[k]++; } }
            }
            Check("Ein Feld aus 8 mal 8 Brücken trägt sechzehn Bänder", bad == "" && got.Min() / 50.0 > 0.97 * w.BeltMaxRate, $"{bad} {string.Join("/", got)}");
        }
    }

    static void Directions(Checker Check)
    {
        Dir Over(Action<World> build, Dir placed) { var w = Empty(); Put<Crossing>(w, EntityKind.Crossing, 40, 40, placed); build(w); w.Step(); w.Step(); return ((Crossing)w.At(40, 40)!).Over.Dir; }
        bool Both(Action<World> build, Dir want) => Over(build, Dir.East) == want && Over(build, Dir.West) == want;
        Check("Ein Band davor bestimmt die Richtung", Both(w => Line(w, 38, 40, Dir.East, 2), Dir.East) && Both(w => Line(w, 42, 40, Dir.West, 2), Dir.West));
        Check("Sonst das Band dahinter", Both(w => Line(w, 41, 40, Dir.East, 2), Dir.East) && Both(w => Line(w, 39, 40, Dir.West, 2), Dir.West));
        Check("Ein Splitter zeigt mit der Seite hinein", Both(w => Put<Splitter>(w, EntityKind.Splitter, 39, 40, Dir.South), Dir.East) && Both(w => { Put<Splitter>(w, EntityKind.Splitter, 39, 40, Dir.South); Line(w, 42, 40, Dir.West, 2); }, Dir.West));
        Check("Ein Kraftwerk am Ende auch", Both(w => Put<Plant>(w, EntityKind.Plant, 41, 39, Dir.East), Dir.East) && Both(w => Put<Plant>(w, EntityKind.Plant, 37, 39, Dir.West), Dir.West));
        Check("Ein Band, das quer liegt, nimmt nur ab, wenn sonst nichts zu sehen ist", Both(w => Line(w, 41, 38, Dir.South, 5), Dir.East) && Both(w => { Line(w, 41, 38, Dir.South, 5); Line(w, 39, 40, Dir.West, 1); }, Dir.West));
        Check("Laufen zwei Bänder aufeinander zu, bleibt sie, wie sie ist", Over(w => { Line(w, 39, 40, Dir.East, 1); Line(w, 41, 40, Dir.West, 1); }, Dir.West) == Dir.West && Over(w => { Line(w, 39, 40, Dir.East, 1); Line(w, 41, 40, Dir.West, 1); }, Dir.East) == Dir.East);
        {   // Mitten im Betrieb umgedreht
            var w = Empty(); Line(w, 37, 40, Dir.East, 3); var c = Put<Crossing>(w, EntityKind.Crossing, 40, 40); Line(w, 41, 40, Dir.East, 3); int fed = 0;
            for (int t = 0; t < 400; t++) { if (Feed(w, BeltAt(w, 37, 40))) fed++; w.Step(); }
            for (int x = 37; x <= 43; x++) if (x != 40) w.TryPlace(EntityKind.Belt, x, 40, Dir.West);
            string bad = ""; int got = 0; for (int t = 0; t < 1200; t++) { w.Step(); if (Odd(w) is { } o) bad = o; if (Take(BeltAt(w, 37, 40)) != ItemType.None) got++; }
            Check("Dreht man das Band um, dreht die Brücke mit, und alles läuft zurück", c.Over.Dir == Dir.West && got == fed && bad == "" && c.Under.Dir == Dir.South, $"{got} von {fed} {bad}");
        }
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            var (o, u) = Crossing.WaysOf(d); var (o1, u1) = Crossing.WaysOf(d.Next());
            Check($"Eine Vierteldrehung dreht beide Bahnen ({d})", Crossing.DirOf(o, u) == d && u1 == o.Next() && o1 == u.Next() && Crossing.With(d, Dir.West) is var west && Crossing.WaysOf(west) == (Dir.West, u) && Crossing.WaysOf(Crossing.With(d, Dir.North)) == (o, Dir.North));
        }
    }

    static void Loops(Checker Check)
    {
        // Eine Acht: ein Band, das sich selbst kreuzt, mit einem Splitter darin, der im Kreis führt
        var w = Empty(); string bad = "";
        Line(w, 30, 30, Dir.East, 10); Line(w, 40, 30, Dir.South, 5); Line(w, 40, 35, Dir.West, 5); Line(w, 35, 35, Dir.North, 10); Line(w, 35, 25, Dir.West, 5); Line(w, 30, 25, Dir.South, 5);
        Put<Crossing>(w, EntityKind.Crossing, 35, 30, Dir.West); int fed = 0;
        for (int t = 0; t < 900; t++) { if (t % 9 == 0 && Feed(w, BeltAt(w, 30, 30))) fed++; w.Step(); if (Odd(w) is { } o) bad = o; }
        var c = (Crossing)w.At(35, 30)!; long marks = 0; for (int t = 0; t < 3000; t++) { w.Step(); if (Odd(w) is { } o) bad = o; marks += c.Over.Count + c.Under.Count; }
        Check("Eine Acht läuft über und unter sich selbst hindurch, ewig und ohne Verlust", bad == "" && OnBelts(w) == fed && marks > 1000 && (c.Over.Dir, c.Under.Dir) == (Dir.East, Dir.North), $"{fed} Teile {bad}");
        Put<Splitter>(w, EntityKind.Splitter, 38, 30); Line(w, 38, 31, Dir.South, 2); Line(w, 38, 33, Dir.East, 2);
        for (int t = 0; t < 3000; t++) { w.Step(); if (Odd(w) is { } o) bad = o; }
        Check("Ein Splitter im Kreis verliert auch nichts", bad == "" && OnBelts(w) == fed, $"{OnBelts(w)} von {fed} {bad}");
        // Vier Splitter, die sich gegenseitig füttern
        w = Empty(); bad = ""; Put<Splitter>(w, EntityKind.Splitter, 40, 40, Dir.East); Put<Splitter>(w, EntityKind.Splitter, 41, 40, Dir.South); Put<Splitter>(w, EntityKind.Splitter, 41, 41, Dir.West); Put<Splitter>(w, EntityKind.Splitter, 40, 41, Dir.North);
        w.TryPlace(EntityKind.Belt, 39, 40, Dir.East); fed = 0;
        for (int t = 0; t < 2000; t++) { if (t < 500 && Feed(w, BeltAt(w, 39, 40))) fed++; w.Step(); if (Odd(w) is { } o) bad = o; }
        Check("Splitter in einem geschlossenen Kreis bleiben heil", bad == "" && OnBelts(w) == fed, $"{fed} Teile {bad}");
    }

    // ---- Bauen ----

    static void Replacing(Checker Check)
    {
        string bad = ""; int kept = 0, all = 0;
        foreach (var k in new[] { EntityKind.Splitter, EntityKind.Crossing }) for (var old = Dir.East; old <= Dir.North; old++) for (var now = Dir.East; now <= Dir.North; now++) for (int full = 0; full < 2; full++)
        {
            var w = Empty(); var (x, y) = From(40, 40, old.Opposite(), 3); Line(w, x, y, old, 4 + 3 * (1 - full)); for (int t = 0; t < 300; t++) { Feed(w, BeltAt(w, x, y)); w.Step(); }
            int before = OnBelts(w), here = BeltAt(w, 40, 40).Count; long money = w.Money; w.TakeRefunds();
            if (!w.CanPlan(k, 40, 40) || !w.TryPlan(k, 40, 40, now)) { bad = "geht nicht"; continue; }
            if (w.Money != money - w.CostOf(k) + w.CostOf(EntityKind.Belt)) bad = $"kostet {money - w.Money}";
            if (w.TakeRefunds().Length > 0) bad = "meldet einen Abriss";
            all += here; kept += World.ItemsOn(w.At(40, 40)).Count; if (OnBelts(w) != before) bad = $"{k} nach {now} auf Band nach {old}: {before} Teile, danach {OnBelts(w)}";
            for (int t = 0; t < 100; t++) { w.Step(); if (Odd(w) is { } o) bad = $"{k} nach {now} auf Band nach {old}: {o}"; }
        }
        Check("Beides darf auf ein Band, kostet nur den Unterschied und behält alle Ware", bad == "" && kept == all && all > 100, $"{kept} von {all} {bad}");
        {
            var w = Empty(); Line(w, 37, 40, Dir.East, 6); long money = w.Money;
            bool ok = w.TryPlan(EntityKind.Splitter, 40, 40, Dir.East) && w.TryPlan(EntityKind.Splitter, 40, 40, Dir.South) && w.At(40, 40) is Splitter { Dir: Dir.South };
            Check("Nochmal darüber dreht ihn nur", ok && w.Money == money - 19 && w.MissingFor(EntityKind.Splitter, 40, 40) == 0, $"{money - w.Money} $");
            Check("Splitter und Brücke nicht übereinander, und kein Band darauf", !w.TryPlan(EntityKind.Crossing, 40, 40, Dir.East) && !w.TryPlan(EntityKind.Belt, 40, 40, Dir.East) && !w.TryPlan(EntityKind.Pole, 40, 40, Dir.East));
            w.Player.X = 40; w.TryPlanRemove(40, 40); for (int x = 37; x < 43; x++) w.TryPlanRemove(x, 40);
            Check("Der Abriss gibt alles zurück", w.Money == money + 6, $"{w.Money - money}");
        }
        {
            var w = Empty(); w.Learn(Tech.Oil); w.TryPlace(EntityKind.Cable, 40, 40, Dir.East); w.TryPlace(EntityKind.Pipe, 41, 40, (Dir)5);
            bool on = w.TryPlace(EntityKind.Splitter, 40, 40, Dir.East) && w.TryPlace(EntityKind.Crossing, 41, 40, Dir.East);
            Check("Kabel und Rohre laufen darunter durch, auch nachträglich", on && w.CableAt(40, 40) != null && w.TryPlace(EntityKind.Cable, 41, 40, Dir.East));
            w.Player.X = 39.5; w.Player.Y = 40.5; w.Player.MoveX = 1; for (int t = 0; t < 40; t++) w.Step();
            Check("Man läuft darüber hinweg", w.Player.X > 43, $"{w.Player.X:0.0}");
        }
        {
            var w = Empty(); w.Money = 5; Check("Ohne Geld geht es nicht, und der Betrag stimmt", !w.TryPlan(EntityKind.Splitter, 30, 30, Dir.East) && w.MissingFor(EntityKind.Splitter, 30, 30) == 15 && w.MissingFor(EntityKind.Crossing, 30, 30) == 5 && w.Money == 5);
        }
    }

    /// <summary>Weit weg bleibt ein Bauplan liegen, bis jemand kommt.</summary>
    static void Planning(Checker Check)
    {
        foreach (var k in new[] { EntityKind.Splitter, EntityKind.Crossing })
        {
            var w = Empty(); w.Player.X = 40 - CrewRules.PlayerReach - 3; w.Player.Y = 40; long money = w.Money;
            bool ok = w.TryPlan(k, 40, 40, Dir.South) && w.Orders.Count == 1 && w.At(40, 40) == null && w.Money == money - w.CostOf(k);
            ok &= w.TryPlan(k, 40, 40, Dir.West) && w.Orders.Count == 1 && w.Orders[0].Dir == Dir.West && w.Money == money - w.CostOf(k);
            ok &= w.CancelOrder(40, 40) && w.Money == money && w.Orders.Count == 0;
            Check($"{k}: planen, drehen, abbrechen", ok);
            ok = w.TryPlan(EntityKind.Belt, 40, 40, Dir.East) && w.CanPlan(k, 40, 40) && w.TryPlan(k, 40, 40, Dir.East) && w.Orders.Count == 1 && w.Orders[0].Kind == k && w.Money == money - w.CostOf(k);
            Check($"{k}: ersetzt ein geplantes Band", ok); w.CancelOrder(40, 40);
            w.TryPlace(EntityKind.Belt, 40, 40, Dir.East); w.At(40, 40)!.TryInsert(w, ItemType.Coal, Dir.West, 30, 0); money = w.Money;
            ok = w.TryPlan(k, 40, 40, Dir.East) && w.Orders.Count == 1 && w.At(40, 40) is Belt && w.Capture(38, 38, 42, 42) is { Parts: [{ } only] } && only.Kind == k;
            Check($"{k}: über einem fertigen Band geplant, im Bauplan zählt nur er", ok);
            string saved = SaveGame.Write(w); var again = SaveGame.Read(saved); ulong sum = w.Checksum();
            w.Player.X = again.Player.X = 38; w.Step(); again.Step();
            Check($"{k}: gebaut, sobald die Figur da ist", w.At(40, 40)?.Kind == k && w.Orders.Count == 0 && OnBelts(w) == 1 && w.Money == money - w.CostOf(k) + 1 && again.Checksum() == w.Checksum() && again.At(40, 40)?.Kind == k, $"{w.At(40, 40)?.Kind} {w.Orders.Count} {w.Money - money}");
            w.Player.X = 40 - CrewRules.PlayerReach - 3; ok = w.TryPlan(k, 40, 40, Dir.North) && w.Orders is [{ Type: OrderType.Rotate }]; w.Player.X = 38; w.Step();
            Check($"{k}: aus der Ferne gedreht", ok && w.At(40, 40)!.Dir == Dir.North && w.Orders.Count == 0);
            w.Player.X = 40 - CrewRules.PlayerReach - 3; ok = w.TryPlanRemove(40, 40) && !w.CanPlan(k, 40, 40) && w.Orders is [{ Type: OrderType.Remove }]; w.Player.X = 38; w.Step();
            Check($"{k}: aus der Ferne abgerissen", ok && w.At(40, 40) == null);
        }
    }

    /// <summary>Quer über ein Band gezogen: wo eine Brücke entsteht und wie sie liegt. Und wie herum ein Splitter in der Hand liegt.</summary>
    static void Dragging(Checker Check)
    {
        string bad = "";
        foreach (Dir lies in Enum.GetValues<Dir>()) foreach (var way in new[] { lies.Next(), lies.Next().Opposite() })
        {
            var w = Empty(); var (bx, by) = From(40, 40, lies.Opposite(), 3); Line(w, bx, by, lies, 7); var (ex, ey) = From(40, 40, lies, 3); string at = $"{lies} quer {way}";
            if (w.BridgeFor(40, 40, way) is not { } dir || Crossing.WaysOf(dir) is var (over, under) && (lies.Dy() == 0 ? (over, under) != (lies, way) : (over, under) != (way, lies))) { bad += $"{at}: keine oder falsch herum. "; continue; }
            if (w.BridgeFor(40, 40, lies) != null || w.BridgeFor(40, 40, lies.Opposite()) != null) bad += $"{at}: auch längs. ";
            if (w.BridgeFor(ex, ey, way) != null || w.BridgeFor(bx, by, way) != null) bad += $"{at}: auch an Anfang oder Ende. ";
            if (w.BridgeFor(40 + 5 * way.Dx(), 40 + 5 * way.Dy(), way) != null) bad += $"{at}: auch auf der Wiese. ";
            var (tx, ty) = From(40, 40, way, 1); var (hx, hy) = From(40, 40, way.Opposite(), 1);
            Put<Belt>(w, EntityKind.Belt, tx, ty, way.Opposite()); if (w.BridgeFor(40, 40, way) != null) bad += $"{at}: auch gegen ein Band, das entgegenkommt. "; w.Remove(tx, ty);
            Put<Belt>(w, EntityKind.Belt, hx, hy, way); Put<Crossing>(w, EntityKind.Crossing, 40, 40, dir); Put<Belt>(w, EntityKind.Belt, tx, ty, way); w.Step();
            var c = (Crossing)w.At(40, 40)!; if (c.Lane(lies) == null || c.Lane(way) == null || c.Dir != dir) bad += $"{at}: gebaut liegt sie anders. ";
        }
        Check("Quer über ein durchlaufendes Band wird es eine Brücke, und so herum bleibt sie auch", bad == "", bad);
        {
            var w = Empty(); Line(w, 36, 40, Dir.East, 4); Line(w, 40, 40, Dir.South, 4);
            Check("In einer Kurve nicht", w.BridgeFor(40, 40, Dir.South) == null && w.BridgeFor(40, 40, Dir.East) == null && w.BridgeFor(40, 40, Dir.West) == null);
            Line(w, 40, 38, Dir.South, 2); Check("Mündet hier schon ein Band ein, führt man es darüber hinweg weiter. Von drüben entgegen geht es nicht", w.BridgeFor(40, 40, Dir.East) == Crossing.DirOf(Dir.East, Dir.South) && w.BridgeFor(40, 40, Dir.West) == null);
        }
        {
            var w = Empty(); Line(w, 36, 40, Dir.East, 9); Put<Crossing>(w, EntityKind.Crossing, 40, 40); Put<Splitter>(w, EntityKind.Splitter, 42, 40);
            Check("Neben Brücke und Splitter auch, auf ihnen selbst nicht", w.BridgeFor(39, 40, Dir.South) != null && w.BridgeFor(41, 40, Dir.North) != null && w.BridgeFor(43, 40, Dir.South) != null && w.BridgeFor(40, 40, Dir.South) == null && w.BridgeFor(42, 40, Dir.South) == null);
            Check("Ein Splitter liegt so, wie das Band läuft", w.FittingDir(EntityKind.Splitter, 38, 40) == Dir.East && w.FittingDir(EntityKind.Splitter, 45, 40) == Dir.East && w.FittingDir(EntityKind.Splitter, 42, 40) == Dir.East && w.FittingDir(EntityKind.Splitter, 42, 41) == Dir.South && w.FittingDir(EntityKind.Splitter, 42, 39) == Dir.North && w.FittingDir(EntityKind.Splitter, 60, 60) == null);
            foreach (var (from, to) in new[] { (Dir.East, Dir.South), (Dir.East, Dir.North), (Dir.North, Dir.West) })
            {
                var v = Empty(); var (sx, sy) = From(30, 30, from.Opposite(), 3); Line(v, sx, sy, from, 3); Line(v, 30, 30, to, 4);
                Check($"Auf einer Kurve von {from} nach {to} mit dem Eingang dorthin, wo es herkommt", v.FittingDir(EntityKind.Splitter, 30, 30) == from, $"{v.FittingDir(EntityKind.Splitter, 30, 30)}");
            }
            Line(w, 45, 43, Dir.North, 3); Check("Kommen zwei Bänder an, entscheidet der Spieler", w.FittingDir(EntityKind.Splitter, 45, 40) == null && w.FittingDir(EntityKind.Crossing, 45, 40) == Crossing.DirOf(Dir.East, Dir.North));
        }
        foreach (bool far in new[] { false, true })
        {
            // Zwei Linien direkt untereinander, auf der oberen steht schon eine Brücke, durch die noch nichts läuft
            var w = Empty(); if (far) w.Player.X = 30; else w.Player.X = 40; w.Player.Y = 40;
            for (int x = 36; x < 45; x++) for (int y = 40; y < 42; y++) if (far) w.TryPlan(EntityKind.Belt, x, y, Dir.East); else Put<Belt>(w, EntityKind.Belt, x, y);
            foreach (Dir d in Enum.GetValues<Dir>())
            {
                w.TryPlan(EntityKind.Crossing, 40, 40, d);
                Check($"Neben einer leeren Brücke nach {d}{(far ? ", nur geplant" : "")} entsteht auch eine", w.BridgeFor(40, 41, Dir.North) == Crossing.DirOf(Dir.East, Dir.North) && w.BridgeFor(39, 40, Dir.South) != null && w.BridgeFor(41, 40, Dir.South) != null, $"{w.BridgeFor(40, 41, Dir.North)}");
            }
        }
        // Geplant oder gebaut darf keinen Unterschied machen
        int same = 0, bridges = 0; bad = "";
        for (int seed = 1; seed <= 40 && bad == ""; seed++)
        {
            var r = new Random(seed); World a = Empty(), b = Empty(); b.Player.X = 29; b.Player.Y = 40;
            for (int i = 0; i < 260; i++)
            {
                int x = 34 + r.Next(14), y = 34 + r.Next(12); var d = (Dir)r.Next(4); var k = r.Next(8) switch { 0 => EntityKind.Splitter, 1 => EntityKind.Crossing, _ => EntityKind.Belt };
                if (a.At(x, y) == null && a.TryPlace(k, x, y, d) != b.TryPlan(k, x, y, d)) bad = $"Karte {seed}: {k} auf {x}, {y} nur einmal erlaubt";
            }
            if (bad != "") break;
            // Gebaute Brücken richten sich aus, geplante noch nicht. Verglichen wird, was danebenliegt, nur ohne sie
            if (a.Crossings.Any(c => b.OrderAt(c.X, c.Y)!.Dir != c.Dir)) foreach (var c in a.Crossings.ToArray()) { b.CancelOrder(c.X, c.Y); a.Remove(c.X, c.Y); }
            for (int y = 33; y < 47; y++) for (int x = 33; x < 49; x++) foreach (Dir way in Enum.GetValues<Dir>())
            {
                var one = a.BridgeFor(x, y, way); if (one != b.BridgeFor(x, y, way)) bad = $"Karte {seed}: {x}, {y} nach {way}: gebaut {one}, geplant {b.BridgeFor(x, y, way)}"; else same++;
                if (one != null) bridges++;
                foreach (var k in new[] { EntityKind.Splitter, EntityKind.Crossing }) if (a.FittingDir(k, x, y) != b.FittingDir(k, x, y)) bad = $"Karte {seed}: {k} auf {x}, {y}: gebaut {a.FittingDir(k, x, y)}, geplant {b.FittingDir(k, x, y)}";
            }
        }
        Check("Geplante Bänder zählen genau wie gebaute", bad == "" && bridges > 200, $"{same} Felder, {bridges} Brücken {bad}");
    }

    /// <summary>Ein Bauplan mit Mine, Splittern und Brücken läuft in jeder Drehung gleich.</summary>
    static void Turning(Checker Check)
    {
        var results = new List<string>();
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            var w = Empty();
            // Zwei Reihen, die sich kreuzen, dahinter ein Splitter auf drei Bänder
            Line(w, 20, 24, Dir.East, 9); Line(w, 24, 20, Dir.South, 9); Put<Crossing>(w, EntityKind.Crossing, 24, 24, Dir.West); Put<Splitter>(w, EntityKind.Splitter, 27, 24, Dir.East); Line(w, 27, 25, Dir.South, 3); Line(w, 27, 23, Dir.North, 3);
            Put<Splitter>(w, EntityKind.Splitter, 24, 27, Dir.South); Line(w, 23, 27, Dir.West, 3); w.Step();
            int n = w.Do(CommandType.SaveBlueprint, 18 * w.Width + 18, 30 * w.Width + 30); var plan = w.Blueprints[n - 1];
            w.HireForTest(3); w.Player.X = 70; w.Player.Y = 40; int placed = w.Do(CommandType.PlaceBlueprint, 64, 34, dir: d, c: n - 1);
            for (int t = 0; t < 6000 && w.Orders.Count > 0; t++) w.Step();
            // Eingänge und Ausgänge aus der alten Lage gedreht
            var turned = plan.Turned(d); int crossings = turned.Count(EntityKind.Crossing), splitters = turned.Count(EntityKind.Splitter);
            var ins = new List<Belt>(); var outs = new List<Belt>();
            foreach (var b in w.Belts.Where(b => b.X >= 60 && b.Y >= 30)) { if (!w.Hands(b.X, b.Y, b.Dir)) ins.Add(b); if (w.At(b.X + b.Dir.Dx(), b.Y + b.Dir.Dy()) == null) outs.Add(b); }
            // Der Reihe nach von der Kreuzung aus gesehen, damit die Zahlen vergleichbar sind
            var c = w.Crossings.First(q => q.X >= 60); Dir Back(Dir q) => (Dir)(((int)q - (int)d + 4) & 3);
            (int, int) Spot(Belt b) { int x = b.X - c.X, y = b.Y - c.Y; for (int i = 0; i < (int)d; i++) (x, y) = (y, -x); return (x, y); }
            ins = ins.OrderBy(Spot).ToList(); outs = outs.OrderBy(Spot).ToList(); var got = new int[outs.Count]; string mixed = "";
            for (int t = 0; t < 3000; t++) { for (int i = 0; i < ins.Count; i++) Feed(w, ins[i], (ItemType)(i + 1)); w.Step(); for (int i = 0; i < outs.Count; i++) { var g = Take(outs[i]); if (g != ItemType.None && t >= 1000) got[i]++; } if (Odd(w) is { } o) mixed = o; }
            results.Add($"{placed} Teile, {crossings} Brücke, {splitters} Splitter, {ins.Count} hinein, {outs.Count} hinaus: {string.Join("/", got)} {mixed}");
        }
        Check("Ein Bauplan mit Brücke und Splittern liefert in jeder Drehung dasselbe", results.Distinct().Count() == 1 && results[0].Contains("2 hinein, 5 hinaus") && !results[0].EndsWith("/0 "), string.Join(" | ", results.Distinct()));
        {
            var w = Empty(); Line(w, 30, 30, Dir.East, 5); Line(w, 32, 28, Dir.South, 5); Put<Crossing>(w, EntityKind.Crossing, 32, 30); w.Step();
            Check("Über einer Brücke gilt ein passendes Band als gebaut", w.FitOf(new(EntityKind.Belt, 0, 0, Dir.East), 32, 30) == PartFit.There && w.FitOf(new(EntityKind.Belt, 0, 0, Dir.South), 32, 30) == PartFit.There && w.FitOf(new(EntityKind.Belt, 0, 0, Dir.West), 32, 30) == PartFit.Blocked && w.FitOf(new(EntityKind.Crossing, 0, 0, Dir.West), 32, 30) == PartFit.There);
            Check("Ein Bauplan darf Bänder durch Splitter ersetzen", w.FitOf(new(EntityKind.Splitter, 0, 0, Dir.East), 33, 30) == PartFit.Free);
        }
        // Mine mit Splitter oder Brücke direkt an der Rutsche: Gedreht liegt der Ausgang daneben, dann rückt die Mine nach
        string bad = ""; int good = 0;
        for (var made = Dir.East; made <= Dir.North; made++) for (var d = Dir.East; d <= Dir.North; d++) for (int only = 0; only <= 4; only++)
        {
            var w = Empty(); w.PutCoal(30, 30, 2); Put<Miner>(w, EntityKind.Miner, 30, 30, made).OwnPower = true; var (ox, oy) = World.OutputCell(30, 30, 2, made); int outs = 1;
            if (only == 4) { var side = made.Next(); var (bx, by) = From(ox, oy, side.Opposite(), 1); var (ax, ay) = From(ox, oy, side, 1); if (w.At(bx, by) == null) Put<Belt>(w, EntityKind.Belt, bx, by, side); if (w.At(ax, ay) == null) Line(w, ax, ay, side, 2); Put<Crossing>(w, EntityKind.Crossing, ox, oy); }
            else Put<Splitter>(w, EntityKind.Splitter, ox, oy, made);
            var (fx, fy) = From(ox, oy, made, 1); Line(w, fx, fy, made, 3); w.Step();
            if (w.At(ox, oy) is Splitter s) for (int side = 1; side <= 2; side++) if ((only >> side - 1 & 1) != 0) { var (px, py) = From(ox, oy, s.WayOf(side), 1); if (Enumerable.Range(0, 2).All(i => From(px, py, s.WayOf(side), i) is var (qx, qy) && w.At(qx, qy) == null)) { Line(w, px, py, s.WayOf(side), 2); outs++; } }
            int n = w.Do(CommandType.SaveBlueprint, 22 * w.Width + 22, 40 * w.Width + 40); var plan = w.Blueprints[n - 1].Turned(d); string at = $"{(only == 4 ? "Brücke" : "Splitter")}, Mine nach {made}, Plan nach {d}";
            foreach (var p in plan.Parts) if (p.Kind == EntityKind.Miner) w.PutCoal(64 + p.X, 34 + p.Y, 2);
            foreach (var p in plan.Parts.OrderBy(p => p.Kind == EntityKind.Miner ? 1 : 0)) if (!w.TryPlace(p.Kind, 64 + p.X, 34 + p.Y, p.Dir)) bad += $"{at}: {p.Kind} passt nicht. ";
            foreach (var m in w.Miners) m.OwnPower = true;
            for (int t = 0; t < 4000; t++) w.Step();
            var mine = w.Miners.First(q => q.X >= 60);
            if (only == 4) { var c = w.Crossings.First(q => q.X >= 60); if (c.Lane(mine.Dir) is { Count: > 0 } && (c.Over.Dir == mine.Dir ? c.Under : c.Over).Count == 0) good++; else bad += $"{at}: oben {c.Over.Count}, unten {c.Under.Count}. "; }
            else { var there = w.Splitters.First(q => q.X >= 60); int open = Enumerable.Range(0, 3).Count(there.IsOpen); if (there.Count > 0 && open >= outs) good++; else bad += $"{at}, Seiten {only}: {there.Count} Teile, {open} von {outs} Ausgängen. "; }
        }
        Check("Auch direkt hinter einer Mine, egal wie gedreht", bad == "", $"{good} laufen. {bad}");
        {
            // Über einer Linie, die erst geplant ist, gilt dasselbe wie über einer gebauten
            var done = Empty(); var planned = Empty(); planned.Player.X = 26; planned.Player.Y = 60;
            foreach (var w in new[] { done, planned })
            {
                Line(w, 60, 30, Dir.East, 8); Put<Splitter>(w, EntityKind.Splitter, 63, 30); Put<Crossing>(w, EntityKind.Crossing, 65, 30); w.Do(CommandType.SaveBlueprint, 30 * w.Width + 60, 30 * w.Width + 67); for (int x = 60; x < 68; x++) w.Remove(x, 30);
                w.Player.X = 34; w.Player.Y = 40;
                for (int x = 40; x < 48; x++) if (w == done) Put<Belt>(w, EntityKind.Belt, x, 40); else if (!w.TryPlan(EntityKind.Belt, x, 40, Dir.East)) throw new Exception("nicht geplant");
                long money = w.Money; w.Do(CommandType.PlaceBlueprint, 40, 40, c: 0); int open = w.Orders.Count; w.Player.X = 42; w.Step(); w.Player.X = 46; for (int t = 0; t < 40; t++) w.Step();
                string row = string.Concat(Enumerable.Range(40, 8).Select(x => w.At(x, 40) switch { Belt => ">", Splitter => "E", Crossing => "+", _ => "." }));
                Check($"Bauplan mit Splitter und Brücke über einer {(w == done ? "gebauten" : "geplanten")} Linie", row == ">>>E>+>>" && open == (w == done ? 2 : 8) && w.Orders.Count == 0, $"{row}, {open} Aufträge, {money - w.Money} $");
            }
        }
    }

    static void Buildings(Checker Check)
    {
        var w = Empty(); Line(w, 20, 30, Dir.East, 4); Put<Splitter>(w, EntityKind.Splitter, 24, 30);
        var a = Put<Plant>(w, EntityKind.Plant, 25, 29); var b = Put<Plant>(w, EntityKind.Plant, 22, 31, Dir.South); var c = Put<Plant>(w, EntityKind.Plant, 22, 27, Dir.North); long fed = 0;
        for (int t = 0; t < 1200; t++) { if (Feed(w, BeltAt(w, 20, 30))) { fed++; w.CoalMined++; } w.Step(); }
        Check("Ein Splitter versorgt drei Kraftwerke ohne ein weiteres Band", a.Coal > 3 && Math.Abs(a.Coal - b.Coal) <= 1 && Math.Abs(a.Coal - c.Coal) <= 1, $"{a.Coal}/{b.Coal}/{c.Coal}");
        Check("Keine Kohle geht verloren", fed == a.Coal + b.Coal + c.Coal + w.CoalBurned + Things(w).Sum(World.CoalIn), $"{fed}");
        var k = Empty(); k.Learn(Tech.Oil); Check("Preise", k.CostOf(EntityKind.Splitter) == JunctionRules.SplitterPrice && k.RefundOf(EntityKind.Crossing) == JunctionRules.CrossingPrice && k.StateOf(EntityKind.Splitter) == BuildState.Free);
    }

    // ---- Speichern ----

    /// <summary>Alles durcheinander: Splitter, Brücken, Stau und Kreise.</summary>
    static World Busy(int seed)
    {
        var w = Empty(seed % 9); var r = new Random(seed);
        for (int i = 0; i < 260; i++)
        {
            int x = 25 + r.Next(14), y = 25 + r.Next(12); var d = (Dir)r.Next(4);
            switch (r.Next(9))
            {
                case 0 or 1: w.TryPlace(EntityKind.Splitter, x, y, d); break;
                case 2 or 3: w.TryPlace(EntityKind.Crossing, x, y, d); break;
                case 4: if (i % 7 == 0) w.TryPlace(EntityKind.Plant, x, y, d); break;
                default: for (int n = r.Next(1, 7); n > 0; n--, x += d.Dx(), y += d.Dy()) w.TryPlace(EntityKind.Belt, x, y, d); break;
            }
        }
        return w;
    }
    static int Pour(World w, Random r) { int n = 0; for (int k = 0; k < 3 && w.Belts.Count > 0; k++) if (Feed(w, w.Belts[r.Next(w.Belts.Count)], r.Next(3) == 0 ? ItemType.IronOre : ItemType.Coal)) n++; return n; }

    static void Saves(Checker Check)
    {
        string bad = ""; int items = 0;
        Parallel.For(1, 25, seed =>
        {
            var w = Busy(seed); var r = new Random(seed); for (int t = 0; t < 500; t++) { Pour(w, r); w.Step(); }
            var again = SaveGame.Read(SaveGame.Write(w)); lock (Check) items += w.Splitters.Sum(s => s.Count) + w.Crossings.Sum(c => World.ItemsOn(c).Count);
            if (again.Checksum() != w.Checksum()) { bad = $"{seed}: gleich nach dem Laden anders"; return; }
            var (r1, r2) = (new Random(9), new Random(9));
            for (int t = 0; t < 700; t++)
            {
                Pour(w, r1); Pour(again, r2); if (t % 97 == 5) { Change(w, r1); Change(again, r2); }
                w.Step(); again.Step(); if (t % 10 == 0 && w.Checksum() != again.Checksum()) { bad = $"{seed}: nach {t} Ticks auseinander"; return; }
            }
        });
        Check("Mitten im Lauf gespeichert, läuft es genau gleich weiter", bad == "" && items > 200, $"{items} Teile auf Splittern und Brücken {bad}");
        {
            var w = Empty(); Line(w, 20, 20, Dir.East, 3); var node = JsonNode.Parse(SaveGame.Write(w))!.AsObject();
            Check("Ohne Splitter und Brücken steht nichts davon im Spielstand", node["Junctions"] == null); node.Remove("Junctions");
            Check("Ein Spielstand von früher lädt", SaveGame.Read(node.ToJsonString()).Belts.Count == 3);
        }
        {   // Anzeige stimmt gleich nach dem Laden
            var (w, start, s, ends) = Star(Dir.East, 7); for (int t = 0; t < 900; t++) { Feed(w, start); w.Step(); foreach (var e in ends) Take(e!); }
            var copy = SaveGame.Read(SaveGame.Write(w)); var q = copy.Splitters[0];
            Check("Die Messwerte auch", Math.Abs(w.RateOf(s.In) - w.BeltMaxRate) < 0.1 && Math.Abs(w.RateOf(s.Out(1)) - w.BeltMaxRate / 3) < 0.1 && copy.RateOf(q.In) == w.RateOf(s.In) && copy.RateOf(q.Out(2)) == w.RateOf(s.Out(2)), $"{w.RateOf(s.In):0.00} hinein, {w.RateOf(s.Out(1)):0.00} je Ausgang");
        }
    }

    static void Damaged(Checker Check)
    {
        var w = Empty(); Line(w, 20, 20, Dir.East, 9); Put<Splitter>(w, EntityKind.Splitter, 22, 20); Put<Crossing>(w, EntityKind.Crossing, 25, 20); for (int t = 0; t < 400; t++) { Feed(w, BeltAt(w, 20, 20)); w.Step(); }
        string json = SaveGame.Write(w); SaveGame.Read(json); int refused = 0, tried = 0; string bad = "";
        void Try(string what, Action<JsonNode> spoil)
        {
            tried++; var node = JsonNode.Parse(json)!; spoil(node["Junctions"]!);
            try { SaveGame.Read(node.ToJsonString()); bad += $"{what} geht durch. "; } catch (InvalidDataException) { refused++; } catch (Exception e) { bad += $"{what}: {e.GetType().Name}. "; }
        }
        Try("Stelle", j => j["Splitters"]![0]!["X"] = -3); Try("Stelle", j => j["Crossings"]![0]!["Y"] = 80); Try("Richtung", j => j["Splitters"]![0]!["Dir"] = 7); Try("Richtung", j => j["Crossings"]![0]!["Dir"] = 9);
        Try("Ausgang", j => j["Splitters"]![0]!["Turns"] = new JsonArray(3)); Try("Ausgang", j => j["Splitters"]![0]!["Turns"] = new JsonArray(0, -1)); Try("Waren", j => j["Splitters"]![0]!["Turns"] = new JsonArray([.. Enumerable.Range(0, PartRules.ItemTypes + 1).Select(_ => (JsonNode)1)])); Try("Ausgänge", j => j["Splitters"]![0]!["Out"]!.AsArray().RemoveAt(0)); Try("Messwerte", j => j["Crossings"]![0]!["Rates"]!.AsArray().RemoveAt(0));
        Try("Teil", j => j["Splitters"]![0]!["In"]![0]!["Pos"] = 200); Try("Teil", j => j["Crossings"]![0]!["Over"]![0]!["Pos"] = -1); Try("Sorte", j => j["Crossings"]![0]!["Over"]![0]!["Type"] = 200);
        Try("Reihenfolge", j => { var items = j["Crossings"]![0]!["Over"]!.AsArray(); var first = items[0]!; items.RemoveAt(0); items.Add(first); });
        Try("Zu viele", j => { var items = j["Splitters"]![0]!["In"]!.AsArray(); for (int i = 0; i < 4; i++) items.Add(items[0]!.DeepClone()); });
        Check("Beschädigte Splitter und Brücken werden abgelehnt", refused == tried, $"{refused} von {tried} {bad}");
    }

    static void Speed(Checker Check)
    {
        var w = new World(200, 200, 1) { Money = 100_000_000 };
        for (int y = 4; y < 190; y += 2) for (int x = 4; x < 190; x++) w.TryPlace(x % 6 == 0 ? EntityKind.Splitter : EntityKind.Belt, x, y, Dir.East);
        for (int y = 5; y < 190; y += 2) for (int x = 6; x < 190; x += 6) w.TryPlace(EntityKind.Crossing, x, y, Dir.East);
        int n = 0; for (int t = 0; t < 200; t++) { foreach (var b in w.Belts) if (b.X % 6 == 1 && Feed(w, b)) n++; w.Step(); }
        var clock = System.Diagnostics.Stopwatch.StartNew(); for (int t = 0; t < 200; t++) w.Step(); double ms = clock.Elapsed.TotalMilliseconds / 200;
        clock.Restart(); for (int i = 0; i < 10; i++) { w.TryPlace(EntityKind.Pole, 1, 1 + i, Dir.East); w.Step(); } double build = clock.Elapsed.TotalMilliseconds / 10;
        Check("Tausende davon bremsen nicht (Budget 50 ms je Tick)", ms < 15 && build < 60 && Odd(w) == null, $"{w.Splitters.Count} Splitter, {w.Crossings.Count} Brücken, {w.Belts.Count} Bänder, {OnBelts(w)} Teile, {ms:F2} ms je Tick, {build:F1} ms nach einem Umbau {Odd(w)}");
    }

    /// <summary>Irgendetwas umbauen, was auch ein Spieler täte.</summary>
    static void Change(World w, Random r)
    {
        int x = 25 + r.Next(14), y = 25 + r.Next(12);
        if (r.Next(3) == 0) w.Remove(x, y); else w.TryPlace(new[] { EntityKind.Belt, EntityKind.Splitter, EntityKind.Crossing, EntityKind.Belt }[r.Next(4)], x, y, (Dir)r.Next(4));
    }

    static void Random(Checker Check, int maps)
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); long items = 0, moved = 0, flips = 0;
        Parallel.For(1, maps + 1, seed =>
        {
            var w = Busy(seed); var r = new Random(seed); long poured = 0, lost = 0, ate = 0;
            for (int t = 0; t < 2500; t++)
            {
                poured += Pour(w, r);
                if (r.Next(12) == 0) { int before = OnBelts(w); var dirs = w.Crossings.Sum(c => (long)c.Dir); Change(w, r); lost += before - OnBelts(w); if (OnBelts(w) > before) { bad.Add($"{seed}: beim Umbauen kamen Teile dazu"); return; } }
                int here = OnBelts(w); var ways = w.Crossings.Select(c => c.Dir).ToArray(); long coal = w.Plants.Sum(p => (long)p.Coal) + w.CoalBurned;
                w.Step();
                ate += w.Plants.Sum(p => (long)p.Coal) + w.CoalBurned - coal; if (here - OnBelts(w) != w.Plants.Sum(p => (long)p.Coal) + w.CoalBurned - coal) { bad.Add($"{seed}, Tick {t}: {here} Teile, danach {OnBelts(w)}"); return; }
                Interlocked.Add(ref flips, ways.Zip(w.Crossings).Count(p => p.First != p.Second.Dir));
                foreach (var e in Things(w)) foreach (var i in World.ItemsOn(e)) if (i.Moved != 0) Interlocked.Increment(ref moved);
                if (Odd(w) is { } odd) { bad.Add($"{seed}, Tick {t}: {odd}"); return; }
                if (r.Next(60) == 0) // alles, was sich leeren kann, soll sich auch leeren
                    foreach (var b in w.Belts) if (r.Next(3) == 0 && Take(b) != ItemType.None) lost++;
            }
            if (poured != OnBelts(w) + lost + ate) bad.Add($"{seed}: {poured} drauf, {OnBelts(w)} da, {lost} weg, {ate} verbrannt");
            Interlocked.Add(ref items, poured);
            var again = SaveGame.Read(SaveGame.Write(w)); if (again.Checksum() != w.Checksum()) bad.Add($"{seed}: nach dem Laden anders");
        });
        Check($"{maps} zufällige Knäuel: Nichts verschwindet, springt oder liegt zu eng", bad.IsEmpty && moved > 1000, $"{items} Teile, {moved} Bewegungen, {flips} Brücken umgedreht. {string.Join(" | ", bad.Take(3))}");
    }
}
