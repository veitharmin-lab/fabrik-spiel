using Fabrik.Sim;
using static OilTests;
using static WaterShareTests;
using static WindTests;

/// <summary>Teil "wasser": Teilen sich alle das Wasser auch über Druckstationen hinweg gerecht, und bleibt es dabei ruhig? Jeder Fall hier ging einmal schief.</summary>
static class WaterGridTests
{
    internal static readonly Action<Checker>[] All = [Lines, LongWays, Reasons, Notes, Ring, SmallLoads, LeftOver, WildLines, CalmLines];

    /// <summary>
    /// Baut eine Leitung von links nach rechts. S Uferpumpe (nur ganz vorn, SS zwei), W Grundwasserpumpe, 1 und 2 Kraftwerk, B Druckstation, R eine falsch herum,
    /// P zwei nebeneinander, X eine richtig und eine falsch herum, -n so viele Felder Rohr. Alles hat Strom.
    /// </summary>
    static World Line(string spec, int goal = 300_000)
    {
        var parts = spec.Split(' '); int x = parts[0][0] == 'S' ? 13 : 20, from = x, wide = 80 + parts.Sum(s => s[0] == '-' ? int.Parse(s[1..]) : 7);
        var w = Map(goal, Math.Max(160, wide)); var units = new List<(int X, EntityKind Kind)>();
        void Pipe() { if (x > from) Draw(w, (from, Top), (x - 1, Top)); }
        void Station(int y, Dir d) => Put<Booster>(w, EntityKind.Booster, x, 2 * y - OilRules.PortsAt(EntityKind.Booster, x, y, d)[0].Y, d);
        foreach (string s in parts)
            switch (s[0])
            {
                case 'S': for (int i = 0; i < s.Length; i++) { var q = Put<WaterPump>(w, EntityKind.ShorePump, 11, Top - 1 + 3 * i); if (i > 0) Draw(w, (13, q.Ports[0].Y), (13, Top)); } x += 2; break;
                case 'W': Pipe(); Well(w, x); x += 2; from = x++; break;
                case 'B' or 'R': Pipe(); Station(Top, s == "B" ? Dir.East : Dir.West); x += 2; from = x++; break;
                case 'P' or 'X':
                    x++; Pipe(); Station(Top, Dir.East); Station(Top - 4, s == "X" ? Dir.West : Dir.East); Draw(w, (x - 1, Top), (x - 1, Top - 4)); Draw(w, (x + 2, Top), (x + 2, Top - 4)); Put<Pole>(w, EntityKind.Pole, x, Top - 2); w.TryPlace(EntityKind.Pole, x, Top + 1, Dir.East); x += 2; from = x; x += 2; break;
                case '-': x += int.Parse(s[1..]); break;
                default: units.Add((x, s == "1" ? EntityKind.Plant : EntityKind.Plant2)); x += 7; break;
            }
        Pipe(); foreach (var u in units) Unit(w, u.X, u.Kind);
        Masts(w, parts[0][0] == 'S' ? 14 : 20, x + 3); w.Step();
        foreach (var e in w.WaterPumps.Concat<Entity>(w.Boosters)) if (e.Feeder == null) throw new Exception($"{spec}: {e.Kind} auf {e.X}, {e.Y} ohne Strom");
        return w;
    }

    /// <summary>
    /// Unabhängig vom Spiel nachgerechnet: In einer geraden Leitung steigen alle gleich weit, bis etwas davor voll oder leer ist. Ob eine Verteilung möglich ist, sagt der
    /// Bereich, in dem der Fluss an jeder Stelle liegen kann. In Prozent der vollen Leistung.
    /// </summary>
    static double[] Fair(string spec)
    {
        var parts = spec.Split(' '); var at = parts.Select((s, i) => s is "1" or "2" ? i : -1).Where(i => i >= 0).ToArray();
        bool Fits(double[] level)
        {
            double low = 0, high = 0; int next = 0;
            foreach (string s in parts)
            {
                if (s[0] == '-') continue;
                if (s[0] == 'S') high += 2_500 * s.Length; else if (s == "W") high += 500;
                else if (s is "1" or "2") { double takes = level[next++] * (s == "1" ? 250 : 750); low -= takes; high -= takes; }
                (low, high) = (Math.Max(low, s is "B" or "P" ? 0 : -2_500), Math.Min(high, s == "R" ? 0 : 2_500));
                if (low > high + 1e-6) return false;
            }
            return low <= 1e-6 && high >= -1e-6;
        }
        var got = new double[at.Length]; var done = new bool[at.Length];
        while (done.Contains(false))
        {
            double lo = done.Select((d, i) => d ? 0 : got[i]).Max(), hi = 1; double[] To(double f) => [.. got.Select((g, i) => done[i] ? g : f)];
            if (Fits(To(1))) return [.. To(1).Select(g => 100 * g)];
            for (int k = 0; k < 50; k++) { double mid = (lo + hi) / 2; if (Fits(To(mid))) lo = mid; else hi = mid; }
            got = To(lo); bool any = false;
            for (int i = 0; i < got.Length; i++) if (!done[i]) { var more = (double[])got.Clone(); more[i] += 1e-5; if (!Fits(more)) any = done[i] = true; }
            if (!any) break;
        }
        return [.. got.Select(g => 100 * g)];
    }
    static double[] Got(World w) => [.. w.Plants.Select(p => 100.0 * p.WaterKw / w.MaxKwOf(p.Kind))];
    static string Shares(World w, double[] fair) => $"{string.Join(" ", Got(w).Select(g => $"{g:0}"))} %, gerecht {string.Join(" ", fair.Select(f => $"{f:0}"))}";

    static void Lines(Checker Check)
    {
        foreach (var (name, spec) in new[]
        {
            ("wer davor steht, behält sein Wasser, wenn dahinter eigene Pumpen sind", "W 1 1 B 1 1 W W"), ("davor und dahinter bekommt jeder gleich viel", "S 2 B 2 2 2 2 2 2"),
            ("auch mit je einer Pumpe davor und dahinter", "W 2 B W 2"), ("und über fünf Stationen hinweg", "S 2 B 1 B 1 B 1 B 1 B 2 2 2 2"), ("umgekehrt gebaut bringt sie Wasser von hinten nach vorn", "W 2 2 R W W W W 2"),
        })
        {
            var w = Line(spec); Burn(w, 6_000); var fair = Fair(spec); var got = Got(w);
            Check($"Druckstation: {name}", got.Zip(fair).All(p => Math.Abs(p.First - p.Second) < 1.5), Shares(w, fair));
        }
    }

    /// <summary>Steht eine Druckstation zu weit hinter der Pumpe, schiebt sie weniger weiter. Den Pumpen hinter ihr darf sie dabei nicht im Weg stehen.</summary>
    static void LongWays(Checker Check)
    {
        foreach (var (spec, want) in new[]
        {
            ("S -150 B 2 -20 W W W", 100), ("S -150 B -20 2 -30 W W W", 100), ("S -110 B 2 W W W", 100), ("S -100 B 2 2 2 -20 W W W W W W W W W", 100), ("S -150 B -30 2 -20 W W W", 100), // eigene Brunnen dahinter
            ("S -50 B 2 2", 100), ("S -90 B 2 2 2", 75), ("S -110 B 2", 100), ("S -150 B 2", 27), ("S -150 B 2 2", 13), ("S -170 B 2", 0), ("S -150 B 2 W", 93), // 50 kg/s mal dem, was vom Druck noch übrig ist
            ("S -90 B -50 B 2 2 2", 75), ("S -50 B -90 B 2 2 2", 75), ("S -50 B -50 B -50 B 2 2", 100), // die schwächste Station zählt, nicht jede noch einmal
        })
        {
            var w = Line(spec); Burn(w, 9_000); var got = Got(w);
            Check($"Druckstation weit weg: {spec} gibt {want} %", got.All(g => Math.Abs(g - want) < 2), Shares(w, [.. got.Select(_ => (double)want)]));
        }
    }

    /// <summary>Der Rat im Fenster muss der sein, der wirklich hilft.</summary>
    static void Reasons(Checker Check)
    {
        foreach (var (spec, want, name) in new[]
        {
            ("SS B 2 2 2 2", WaterLack.PipeFull, "schiebt eine Station schon 50 kg/s, fehlt ein Rohr und keine Pumpe"), ("W B 2 2", WaterLack.Pumps, "hinter einer Station fehlt eine Pumpe"),
            ("S -90 B 2 2 2", WaterLack.PressureBefore, "der Druck fehlt schon vor der Station"), ("S B -90 2 2", WaterLack.Pressure, "der Druck fehlt dahinter"),
            ("S -170 B 2", WaterLack.PressureBefore, "bis zur Station kommt gar nichts"), ("S B -10 R 2", WaterLack.Reversed, "die zweite Station steht falsch herum"), ("B 2", WaterLack.NoPump, "es gibt gar keine Pumpe"),
        })
        {
            var w = Line(spec); Burn(w, 4_000); var got = w.Plants.Select(w.WaterLackOf).Distinct().ToList();
            Check($"Wasser, der Rat stimmt: {name}", got is [var one] && one == want, $"{string.Join(" ", got)}, {string.Join(" ", w.Plants.Select(p => p.WaterKw))} kW, Station davor {(w.WaterWay(w.Boosters[0]) is { } far ? WaterRules.PercentAfter(far) : 0)} %");
        }
        {
            var w = Line("SS B 2 2 2 2"); foreach (var b in w.Boosters) for (int x = b.X - 8; x < b.X + 10; x++) for (int y = 0; y < Bus - 5; y++) if (w.At(x, y) is Pole) w.Remove(x, y);
            Burn(w, 4_000); Check("Wasser, der Rat stimmt: der Station fehlt Strom", w.Boosters[0].Power == 0 && w.Plants.All(p => w.WaterLackOf(p) == WaterLack.Booster), $"{w.Boosters[0].Power} %, {string.Join(" ", w.Plants.Select(w.WaterLackOf))}");
        }
    }

    /// <summary>Was Pumpen und Druckstationen selbst melden.</summary>
    static void Notes(Checker Check)
    {
        var w = Line("W -20 2"); Draw(w, (23, Top - 4), (24, Top - 4)); var b = Put<Booster>(w, EntityKind.Booster, 25, 2 * (Top - 4) - OilRules.PortsAt(EntityKind.Booster, 25, Top - 4, Dir.East)[0].Y); Draw(w, (27, Top - 4), (27, Top)); Burn(w, 200);
        Check("Druckstation: fehlt ihr nur noch die Pumpe, steht sie nicht falsch herum", b.Out.Net == w.Plants[0].Ports[0].Net && w.NoPumpBefore(b) && !w.Reversed(b), $"{w.NoPumpBefore(b)}, {w.Reversed(b)}");
        var v = Line("S B -10 R 2"); Burn(v, 200); Check("Druckstation: die zweite steht falsch herum, die erste nicht", !v.Reversed(v.Boosters[0]) && !v.NoPumpBefore(v.Boosters[0]) && v.Reversed(v.Boosters[1]));
        string bad = "";
        foreach (int goal in new[] { 3_000, 12_000, 30_000, 66_000, 74_000, 150_000 })
        {
            var g = Line("SS 2 2 2 2", goal); Go(g, 4_000, () => { foreach (var p in g.Plants) p.Coal = p.Spec.Capacity / 2; }); bool dark = g.Cities[0].SuppliedKw < g.Cities[0].DemandKw;
            if (g.WaterShort(g.WaterPumps[0].Ports[0].Net) != dark) bad += $" {goal} kW: {(dark ? "dunkel" : "hell")}, {string.Join(" ", g.Plants.Select(p => p.Limit))};";
        }
        Check("Pumpe: „mehr kommt nicht durch“ nur, wenn wirklich jemandem Wasser fehlt", bad == "", bad);
    }

    /// <summary>Zwei Druckstationen gegeneinander: Hier rief sich die Suche nach dem Grund endlos selbst auf, und das Spiel war weg.</summary>
    static void Ring(Checker Check)
    {
        foreach (string spec in new[] { "W X 1 1 1", "W 1 X 1 1", "W 1 X 2 X 1", "W P 1 1 1" })
        {
            var w = Line(spec); Burn(w, 4_000); var fair = Fair(spec); var why = w.Plants.Select(w.WaterLackOf).ToList(); foreach (var b in w.Boosters) { w.WaterWay(b); w.NoPumpBefore(b); w.Reversed(b); w.WaterShort(b.In.Net); }
            Check($"Druckstationen im Kreis, {spec}: gerecht geteilt, und der Grund stimmt", why.All(l => l == WaterLack.Pumps) && Got(w).Zip(fair).All(p => Math.Abs(p.First - p.Second) < 1.5), $"{Shares(w, fair)}, {string.Join(" ", why)}");
        }
    }

    /// <summary>Ein Kraftwerk 2 an der großen Stadt und ein Kraftwerk 1 an einer eigenen kleinen, beide an einer Grundwasserpumpe.</summary>
    static (World W, Plant Big, Plant Small) TwoGrids(int kw, CityPlan? plan = null)
    {
        var w = Map(60_000, small: kw, plan: plan); Well(w); Draw(w, (22, Top), (90, Top)); var big = Unit(w, 50); var small = Unit(w, 75, EntityKind.Plant, wired: false);
        Wire(w, 78, Top + 7, 156, Top + 7); Wire(w, 156, Top + 7, 156, 76); Wire(w, 145, 76, 156, 76); Wire(w, 145, 66, 145, 76); Wire(w, 145, 66, 147, 66);
        for (int x = 20; x < 46; x += 6) Put<Pole>(w, EntityKind.Pole, x, Top + 2); for (int y = Top + 2; y < Bus - 2; y += 6) Put<Pole>(w, EntityKind.Pole, 47, y); Put<Pole>(w, EntityKind.Pole, 47, Bus - 1); Wire(w, 48, Bus, 58, Bus);
        return (w, big, small);
    }
    static int Turns(World w, int ticks) { int turns = 0; var last = w.Plants.Select(p => p.WaterKw).ToArray(); Go(w, ticks, () => { Full(w); for (int i = 0; i < last.Length; i++) if (w.Plants[i].WaterKw is var now && now != last[i]) { turns++; last[i] = now; } }); return turns; }

    static void SmallLoads(Checker Check)
    {
        string bad = ""; int count = 0;
        foreach (int level in new[] { 0, 2, 5 })
            for (int kw = 600; kw <= 3_000; kw += level == 0 ? 100 : 300)
            {
                var (w, _, _) = TwoGrids(kw); for (int i = 0; i < level; i++) w.TryBuy(Upgrade.PlantPower);
                Burn(w, 4_000); int turns = Turns(w, 2_000), dark = w.Cities[1].DemandKw - w.Cities[1].SuppliedKw; count++; if (turns > 0 || dark > 0) bad += $" {kw} kW nach {level} Upgrades: {turns} Wechsel, {dark} kW fehlen;";
            }
        Check("Wasser: auch bei kleiner Last bleibt es ruhig", bad == "", bad == "" ? $"{count} Lasten" : bad);
    }

    /// <summary>Reicht volle Leistung für kein weiteres Stockwerk, soll das Wasser dort auch nicht liegen bleiben.</summary>
    static void LeftOver(Checker Check)
    {
        var (w, big, small) = TwoGrids(1, CityPlans.Of(0, 9)); Burn(w, 4_000); int turns = Turns(w, 2_000);
        Check("Wasser: wer damit kein Stockwerk mehr schafft, lässt es den anderen", small.Limit == PlantLimit.Remainder && small.WaterKw <= 1_200 && big.WaterKw > 18_000 && turns == 0, $"Stockwerk {w.Cities[1].StepKw} kW, {small.Limit}, {small.WaterKw} und {big.WaterKw} kW, {turns} Wechsel");
    }

    static string Random(Random rng, string sorts)
    {
        var spec = new List<string> { rng.Next(4) switch { 0 => "S", 1 => "SS", _ => "W" } };
        for (int nets = rng.Next(1, 5), i = 0; i < nets; i++)
        {
            if (i > 0) spec.Add($"{sorts[rng.Next(sorts.Length)]}");
            for (int k = rng.Next(1, 6); k > 0; k--) spec.Add(rng.Next(5) switch { 0 or 1 => "W", 2 => "1", _ => "2" });
        }
        return string.Join(" ", spec.Append("2"));
    }

    static void WildLines(Checker Check)
    {
        const int count = 250;
        string bad = ""; int tight = 0, wrong = 0; object key = new();
        Parallel.For(0, count, i =>
        {
            string spec = Random(new Random(500 + i), "BBBBPXR"); var w = Line(spec); Burn(w, 400); w.SettleWater(); var fair = Fair(spec); double off = Got(w).Zip(fair).Max(p => Math.Abs(p.First - p.Second));
            var why = w.Plants.Select(w.WaterLackOf).ToArray(); bool odd = w.Plants.Where((p, k) => (why[k] == WaterLack.None) != (fair[k] > 99.5) && Math.Abs(fair[k] - 99.5) > 1).Any();
            lock (key) { if (fair.Min() < 99) tight++; if (off > 1.5 || odd) { wrong++; if (wrong <= 3) bad += $" {spec}: {Shares(w, fair)} {string.Join(" ", why)};"; } }
        });
        Check($"Wasser: {count} zufällige Leitungen mit Druckstationen, überall genau der gerechte Anteil", wrong == 0, $"{tight} davon knapp, {wrong} daneben{bad}");
    }

    static void CalmLines(Checker Check)
    {
        const int count = 40;
        string bad = ""; object key = new();
        Parallel.For(0, count, i =>
        {
            string spec = Random(new Random(900 + i), "BBBPX"); var w = Line(spec); string odd = "";
            foreach (int wait in new[] { 300 + 7 * i, 1_500, 6_000 }) // mitten im Anlaufen, kurz danach, in Ruhe
            {
                Burn(w, wait); var v = SaveGame.Read(SaveGame.Write(w));
                for (int t = 0; t < 400 && odd == ""; t++) { Full(w); Full(v); w.Step(); v.Step(); if (w.Checksum() != v.Checksum()) odd = $"geladen nach {wait} Ticks ab Schritt {t + 1} anders"; }
            }
            int turns = Turns(w, 2_000); if (turns > 0 || odd != "") lock (key) bad += $" {spec}: {turns} Wechsel, {odd};";
        });
        Check($"Wasser: {count} solche Leitungen laufen ruhig und nach dem Laden gleich weiter", bad == "", bad);
    }
}
