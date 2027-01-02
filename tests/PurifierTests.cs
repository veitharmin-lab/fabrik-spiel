using Fabrik.Sim;
using static OilTests;
using static WaterTests;
using static WindTests;

/// <summary>Teil "aufbereitung": Wasseraufbereitung und Kraftwerk 3, das nur aufbereitetes Wasser nimmt. Siehe docs/wasser.md.</summary>
static class PurifierTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, [Free, Chain, Apart, Plans, Presses, Limits, Reasons, Stages, Dark, Leaving, Saves]);

    static World Lake3(int width = 200) { var w = Lake(width: width); w.Learn(Tech.Purification); return w; }
    static void Full(World w) { foreach (var p in w.Plants) if (p.Endless) p.Coal = p.Spec.Capacity; foreach (var u in w.WaterPumps) u.Power = 100; foreach (var b in w.Boosters) b.Power = 100; }

    static void Free(Checker Check)
    {
        var w = Lake();
        Check("Aufbereitung: Kraftwerk 3 steht erst grau da, und die Aufbereitung kommt mit derselben Forschung", w.StateOf(EntityKind.Plant3) == BuildState.Locked && w.StateOf(EntityKind.Purifier) == BuildState.Hidden, $"{w.StateOf(EntityKind.Plant3)}, {w.StateOf(EntityKind.Purifier)}");
        (w.LabsFree, w.Points) = (true, 100_000); var tech = ResearchTree.Of(Tech.Purification);
        w.Learn(Tech.Purification);
        Check("Aufbereitung: nach der Forschung ist beides frei", w.StateOf(EntityKind.Plant3) == BuildState.Free && w.StateOf(EntityKind.Purifier) == BuildState.Free && tech.Branch == Branch.Water && tech.Step == 1, $"{tech.Points} Punkte, {tech.Probes} Proben");
        var dry = Lake(wet: false); Check("Aufbereitung: auf Karten ohne Wasserregel gibt es sie nicht", dry.StateOf(EntityKind.Purifier) == BuildState.Hidden);
    }

    /// <summary>Uferpumpe, Rohr, Aufbereitung, Rohr, Kraftwerk, alles auf einer Höhe.</summary>
    static (World W, Plant P, Booster B) Line(int before, int after, EntityKind k = EntityKind.Plant3)
    {
        var w = Lake3(420); var pump = Put<WaterPump>(w, EntityKind.ShorePump, 11, 4, Dir.East); var (x, y) = (pump.Ports[0].X, pump.Ports[0].Y);
        if (before > 0) Draw(w, (x + 1, y), (x + before, y));
        var b = Put<Booster>(w, EntityKind.Purifier, x + before + 1, y - 1, Dir.East);
        int end = x + before + 3 + after; if (after > 0) Draw(w, (end - after + 1, y), (end, y));
        return (w, At(w, k, end, y), b);
    }
    /// <summary>Ein Kraftwerk, dessen Anschluss gleich rechts von diesem Feld liegt, samt Kabel zur Stadt.</summary>
    static Plant At(World w, EntityKind k, int x, int y)
    {
        var d = Enumerable.Range(0, 4).Select(i => (Dir)i).First(d => OilRules.PortsAt(k, 0, 0, d)[0].Side == Dir.West); var spec = OilRules.PortsAt(k, 0, 0, d)[0];
        var p = Put<Plant>(w, k, x + 1 - spec.X, y - spec.Y, d); (p.Coal, p.Endless) = (p.Spec.Capacity, true);
        var (ox, oy) = Exit(p); int low = Math.Max(oy, y + 6);
        Wire(w, ox, oy, ox, low); Wire(w, ox, low, w.Width - 13, low); Wire(w, w.Width - 13, low, w.Width - 13, w.Height / 2);
        return p;
    }

    static void Chain(Checker Check)
    {
        var (w, p, b) = Line(6, 6); Go(w, 3_000, () => Full(w));
        Check("Aufbereitung: davor Wasser, dahinter aufbereitetes", b.In.Net.Fluid == Fluid.Water && b.Out.Net.Fluid == Fluid.Pure && p.Ports[0].Net == b.Out.Net, $"{b.In.Net.Fluid}, {b.Out.Net.Fluid}");
        Check("Aufbereitung: Kraftwerk 3 läuft damit voll", w.MaxKwOf(p) == 40_000 && p.LoadKw > 34_000, $"{p.LoadKw} von {w.MaxKwOf(p)} kW");
        Check("Aufbereitung: hinten geht so viel hinein, wie vorn herauskommt und verbraucht wird", Math.Abs(b.GramsPerSecond - w.ThirstPerSecond(p)) < 1_000 && Math.Abs(w.WaterPumps[0].GramsPerSecond - b.GramsPerSecond) < 1_000, $"{w.WaterPumps[0].GramsPerSecond:0}, {b.GramsPerSecond:0}, {w.ThirstPerSecond(p):0} g/s");
        long start = w.PipeNets.Sum(n => n.Grams), drunk = w.WaterDrunk, pumped = 0; Go(w, 2_000, () => { Full(w); });
        for (int i = 0; i < 400; i++) { Full(w); w.Step(); pumped += w.WaterPumps.Sum(u => u.Grams); if (i == 0) { start = w.PipeNets.Sum(n => n.Grams) - pumped + 0; drunk = w.WaterDrunk; pumped = 0; start = w.PipeNets.Sum(n => n.Grams); } }
        Check("Aufbereitung: kein Gramm verschwindet", start + pumped == w.PipeNets.Sum(n => n.Grams) + w.WaterDrunk - drunk, $"{pumped} g gepumpt, {w.WaterDrunk - drunk} g verbraucht");
        // Kohlenstaub bringt doppelt so viel wie Kohle im Kraftwerk 1
        Check("Aufbereitung: aus Kohlenstaub doppelt so viel Strom wie Kraftwerk 1 aus Kohle", w.EnergyOf(EntityKind.Plant3, ItemType.Dust) == 2 * w.EnergyOf(EntityKind.Plant, ItemType.Coal) && w.EnergyOf(EntityKind.Plant3, ItemType.Coal) == w.EnergyOf(EntityKind.Plant2, ItemType.Coal));
    }

    static void Apart(Checker Check)
    {
        var (w, p, b) = Line(20, 20); Go(w, 600, () => Full(w)); int y = b.In.Y; var raw = b.In.Net; var clean = b.Out.Net;
        // Ein Rohr um die Aufbereitung herum
        bool led = Draw(w, (b.In.X - 4, y), (b.In.X - 4, y + 4), (b.Out.X + 4, y + 4), (b.Out.X + 4, y)); Go(w, 200, () => Full(w));
        Check("Aufbereitung: um sie herum lässt sich kein Rohr schließen", !led && b.In.Net != b.Out.Net && b.Out.Net.Fluid == Fluid.Pure && b.In.Net.Fluid == Fluid.Water);
        Check("Aufbereitung: Kraftwerk 3 passt nicht an rohes Wasser, Kraftwerk 1 und 2 passen an beides", Clash(EntityKind.Plant3, raw) && !Clash(EntityKind.Plant3, clean) && !Clash(EntityKind.Plant, raw) && !Clash(EntityKind.Plant2, raw) && !Clash(EntityKind.Plant, clean) && !Clash(EntityKind.Plant2, clean));
        Check("Aufbereitung: eine Grundwasserpumpe passt nicht hinter sie", Clash(EntityKind.WellPump, clean) && !Clash(EntityKind.WellPump, raw));
        // Passt dieses Gebäude mit seinem ersten Anschluss unter das Rohr dieser Leitung?
        bool Clash(EntityKind k, PipeNet net)
        {
            int x = net == raw ? b.In.X - 10 : b.Out.X + 10; var d = Enumerable.Range(0, 4).Select(i => (Dir)i).First(d => OilRules.PortsAt(k, 0, 0, d)[0].Side == Dir.North); var port = OilRules.PortsAt(k, 0, 0, d)[0];
            return w.Clash(k, x - port.X, y + 1 - port.Y, d) != null;
        }
        // Druckstationen reichen beides weiter, mischen aber auch nichts
        var (v, q, c) = Line(4, 30); var mid = c.Out.X + 10;
        foreach (int x in new[] { mid, mid + 1 }) v.Remove(x, y);
        var s = Put<Booster>(v, EntityKind.Booster, mid, y - 1, Dir.East); Go(v, 3_000, () => Full(v));
        Check("Aufbereitung: eine Druckstation schiebt auch aufbereitetes Wasser", s.In.Net.Fluid == Fluid.Pure && s.Out.Net.Fluid == Fluid.Pure && v.MaxKwOf(q) == 40_000 && s.GramsPerSecond > 15_000, $"{s.In.Net.Fluid}, {s.Out.Net.Fluid}, {s.GramsPerSecond:0} g/s, {v.MaxKwOf(q)} kW");
        v.Remove(c.X, c.Y); Go(v, 200, () => Full(v)); // jetzt fehlt die Aufbereitung: Die Lücke lässt sich nicht mit einem Rohr schließen
        bool closed = Draw(v, (c.In.X - 1, y), (c.Out.X + 1, y));
        Check("Aufbereitung: über eine Druckstation hinweg kommt kein rohes Wasser zu Kraftwerk 3", !closed && q.Ports[0].Net.Fluid is Fluid.Pure or Fluid.None && s.In.Net.Fluid is Fluid.Pure or Fluid.None, $"{s.In.Net.Fluid}, {q.Ports[0].Net.Fluid}");
        // Andersherum: Druckstation zwischen Pumpe und Kraftwerk 3
        var u = Lake3(); var well = Put<WaterPump>(u, EntityKind.WellPump, 40, 20, Dir.East); var at = well.Ports[0]; Put<Booster>(u, EntityKind.Booster, at.X + 1, at.Y - 1, Dir.East);
        var d3 = Enumerable.Range(0, 4).Select(i => (Dir)i).First(d => OilRules.PortsAt(EntityKind.Plant3, 0, 0, d)[0].Side == Dir.West); var p3 = OilRules.PortsAt(EntityKind.Plant3, 0, 0, d3)[0];
        Check("Aufbereitung: auch direkt hinter einer Druckstation mit rohem Wasser passt Kraftwerk 3 nicht", u.Clash(EntityKind.Plant3, at.X + 3 - p3.X, at.Y - p3.Y, d3) != null && !u.TryPlace(EntityKind.Plant3, at.X + 3 - p3.X, at.Y - p3.Y, d3));
    }

    /// <summary>Wer schneller zieht, als gebaut wird: Abgelehnt wird, was am Ende zwei Wasser mischen würde, und nichts bleibt für immer liegen.</summary>
    static void Plans(Checker Check)
    {
        const int y = 30;
        // Links eine Grundwasserpumpe, so viele Felder weiter die Wasseraufbereitung mit ihrem Auslass nach links
        static (World W, int From, int To) Gap(int cells, double below)
        {
            var w = Lake3(); var well = OilRules.PortsAt(EntityKind.WellPump, 0, 0, Dir.East).First(p => p.Side == Dir.East); Put<WaterPump>(w, EntityKind.WellPump, 40 - well.X, y - well.Y, Dir.East); int from = 41;
            var outlet = OilRules.PortsAt(EntityKind.Purifier, 0, 0, Dir.West).First(p => p.Gives); Put<Booster>(w, EntityKind.Purifier, from + cells - outlet.X, y - outlet.Y, Dir.West);
            (w.Player.X, w.Player.Y) = (from + cells * 0.5, y + below); return (w, from, from + cells);
        }
        static bool Lay(World w, int x, int row, Dir d, int how = PipeRules.Drawn) => w.Do(CommandType.Plan, x, row, EntityKind.Pipe, d, how) != 0;
        static int Pull(World w, int from, int to, int row = y) { int n = 0; while (from + n < to && Lay(w, from + n, row, Dir.East, n == 0 && w.PipeJoins(from - 1, row) == 0 ? PipeRules.Single : PipeRules.Drawn)) n++; return n; }
        static void Build(World w) { w.HireForTest(1); Go(w, 20 * 240); }

        string got = "";
        foreach (int cells in new[] { 13, 21 }) foreach (double at in new[] { 2.5, 14 })
        {
            var (w, from, to) = Gap(cells, at); int laid = Pull(w, from, to); Build(w);
            if (laid != cells - 1 || w.Orders.Count > 0 || w.Pipes.Count != laid || !Lay(w, to - 2, y + 1, Dir.South)) got += $" {cells} Felder, Figur {at} darunter: {laid} gelegt, {w.Orders.Count} offen;";
        }
        Check("Geplante Rohre: auch mit der Figur mitten in der Strecke endet der Zug vor dem falschen Wasser", got == "", got);
        {
            var (w, from, to) = Gap(17, 14); Put<Booster>(w, EntityKind.Booster, from + 7, y - 1, Dir.East); var (into, ahead) = (w.Boosters.Last().In, w.Boosters.Last().Out);
            int first = Pull(w, from, into.X), second = Pull(w, ahead.X + 1, to); Build(w);
            Check("Geplante Rohre: durch eine Druckstation hindurch zählen sie auch", into.Y == y && first == into.X - from && second == to - ahead.X - 2 && w.Orders.Count == 0, $"{first} davor, {second} dahinter, {w.Orders.Count} offen");
        }
        {
            // Ein Stück zurücknehmen, hinten weiterziehen, das Stück wieder anklicken: Beide Nachbarn zeigen noch dorthin
            var (w, from, to) = Gap(12, 14); int first = Pull(w, from, from + 8); bool back = w.Do(CommandType.Cancel, from + 4, y) != 0; int second = Pull(w, from + 8, to);
            bool click = Lay(w, from + 4, y, Dir.East, PipeRules.Single), draw = Lay(w, from + 4, y, Dir.East) && Lay(w, from + 5, y, Dir.East); int open = w.Orders.Count; Build(w);
            Check("Geplante Rohre: die Lücke zwischen zwei Wassern lässt sich auch mit einem Klick nicht schließen", first == 8 && back && second == 4 && click && !draw && open == 12 && w.Orders.Count == 0 && w.Boosters[0].Out.Net != w.WaterPumps[0].Ports[0].Net, $"{first} und {second} Rohre, Klick {click}, Ziehen {draw}, {open} geplant, {w.Orders.Count} offen");
        }
        {   // Die alte Leitung ist schon zum Abriss vorgemerkt, die neue darf dann weiter
            var (w, from, to) = Gap(23, 14); var at = (w.Player.X, w.Player.Y); Draw(w, (from, y), (from + 8, y)); (w.Player.X, w.Player.Y) = at; int laid = Pull(w, from + 9, from + 15), gone = 0;
            for (int x = from; x < from + 9; x++) if (w.Do(CommandType.Remove, x, y) != 0) gone++;
            int more = Pull(w, from + 15, to); Build(w);
            Check("Geplante Rohre: eine Leitung, die abgerissen wird, hält die neue nicht auf", laid == 6 && gone == 9 && more == to - from - 15 && w.Orders.Count == 0 && w.Pipes.Count == laid + more, $"{laid} und {more} gelegt, {gone} vorgemerkt, {w.Orders.Count} offen, {w.Pipes.Count} Rohre");
        }
        {   // Gebäude an geplanten Rohren und Rohre zu geplanten Gebäuden
            var (w, from, to) = Gap(20, 14); int laid = 0; for (int x = to - 1; x >= to - 8; x--) if (Lay(w, x, y, Dir.West, laid == 0 ? PipeRules.Single : PipeRules.Drawn)) laid++;
            var port = OilRules.PortsAt(EntityKind.WellPump, 0, 0, Dir.East).First(p => p.Side == Dir.East); int px = to - 9 - port.X, py = y - port.Y;
            bool pump = w.Do(CommandType.Plan, px, py, EntityKind.WellPump, Dir.East) != 0, clash = w.PlanClash(EntityKind.WellPump, px, py, Dir.East) is (Fluid.Water, Fluid.Pure) or (Fluid.Pure, Fluid.Water);
            bool away = w.Do(CommandType.Plan, px - 1, py, EntityKind.WellPump, Dir.East) != 0, last = Lay(w, to - 9, y, Dir.West); Build(w);
            Check("Geplante Rohre: eine Pumpe am falschen Ende wird gleich abgelehnt, und zu einer geplanten Pumpe geht kein falsches Rohr", laid == 8 && !pump && clash && away && !last && w.Orders.Count == 0 && w.WaterPumps.Count == 2, $"{laid} gelegt, Pumpe {pump} {clash}, daneben {away}, letztes Rohr {last}, {w.Orders.Count} offen");
        }
        {   // Ein leerer Tank am anderen Ende: Der Hinweis soll ihn nennen, nicht das Rohöl, das er nehmen könnte
            var (w, from, _) = Gap(16, 14); w.Learn(Tech.Oil); Put<OilTank>(w, EntityKind.Tank, from + 9, y - 1); int laid = 0; for (int x = from + 8; x > from; x--) if (Lay(w, x, y, Dir.West, laid == 0 ? PipeRules.Single : PipeRules.Drawn)) laid++;
            Check("Geplante Rohre: hinter ihnen ist der leere Tank bekannt", laid == 8 && !Lay(w, from, y, Dir.West) && w.Behind(from, y, Dir.East) is { Tank: true } && w.Behind(from, y, Dir.West) is { Tank: false, Accepts: WaterRules.Bit } && w.Behind(from, y, Dir.South) == null, $"{laid} gelegt, {w.Behind(from, y, Dir.East)}, {w.Behind(from, y, Dir.West)}");
        }
        {   // Verkauf und Lieferung zusammen sind nie mehr, als das Kraftwerk kann
            var w = Lake(goal: 30_000); var p = Station(w, 40, 20); double most = 0, top = w.ThirstOf(p.Kind) * World.TicksPerSecond; int sold = 0; w.Cities[0].SetSteps(3); Mast(w, Offer(w, p.Ports[0])!);
            for (int i = 0; i < 20 * 120; i++) { if (i == 1_210) { sold = p.SurplusKw; w.Cities[0].SetSteps(w.Cities[0].Steps + 6); } p.Coal = p.Spec.Capacity; w.Step(); if (i > 1_210) most = Math.Max(most, w.ThirstPerSecond(p)); }
            Check("Wasser: die Anzeige verbraucht nie mehr, als das Kraftwerk höchstens braucht", sold > 1_000 && most > 0 && most <= top, $"{most:0} von {top:0} g/s, vorher {sold} kW verkauft");
        }
    }

    /// <summary>Die Aufbereitung ersetzt keine Druckstation: Der Weg zählt durch sie hindurch weiter.</summary>
    static void Presses(Checker Check)
    {
        string got = "";
        foreach (var (before, after) in new[] { (20, 20), (28, 30), (50, 50), (2, 98), (98, 2), (80, 75) })
        {
            var (w, p, _) = Line(before, after); Go(w, 3_000, () => Full(w));
            int cells = before + after, percent = WaterRules.PercentAfter(cells), kw = w.MaxKwOf(p) / 400; // in Prozent
            if (Math.Abs(kw - percent) > 3) got += $" {before}+{after} Felder: {kw} % statt {percent} %;";
        }
        Check("Aufbereitung: sie gibt keinen neuen Druck, der Weg davor und dahinter zählt zusammen", got == "", got);
        {
            var (w, p, b) = Line(50, 50); w.Remove(b.In.X - 20, b.In.Y); w.Remove(b.In.X - 21, b.In.Y); Put<Booster>(w, EntityKind.Booster, b.In.X - 21, b.In.Y - 1, Dir.East); Go(w, 3_000, () => Full(w));
            Check("Aufbereitung: eine Druckstation davor hilft auch dahinter", w.MaxKwOf(p) is var kw && Math.Abs(kw - 400 * WaterRules.PercentAfter(70)) <= 1_200, $"{kw} kW");
        }
    }

    static void Limits(Checker Check)
    {
        var (w, p, b) = Line(6, 6); Go(w, 3_000, () => { Full(w); b.Power = 0; });
        Check("Aufbereitung: ohne Strom schafft sie ein Viertel, und das Kraftwerk weiß, woran es liegt", Math.Abs(w.MaxKwOf(p) - 25_000) < 500 && w.WaterLackOf(p) == WaterLack.PurifierPower, $"{w.MaxKwOf(p)} kW, {w.WaterLackOf(p)}");
        var far = w.WaterPumps[0]; w.Remove(far.X, far.Y); Go(w, 3_000, () => Full(w));
        Check("Aufbereitung: ohne Pumpe davor steht alles", w.MaxKwOf(p) == 0 && p.Limit == PlantLimit.NoWater && w.NoPumpBefore(b) && w.WaterLackOf(p) == WaterLack.NoPump, $"{w.MaxKwOf(p)} kW, {p.Limit}, {w.WaterLackOf(p)}");
        // Zwei Kraftwerke 3 an einer Aufbereitung sind genau versorgt, drei teilen sich, was sie schafft
        var (v, one, c) = Line(4, 4); int x = one.Ports[0].X - 2, y = one.Ports[0].Y;
        foreach (int i in new[] { 1, 2 }) { Draw(v, (x, y), (x, y + 10 * i)); Draw(v, (x, y + 10 * i), (x + 1, y + 10 * i)); At(v, EntityKind.Plant3, x + 1, y + 10 * i); }
        Go(v, 4_000, () => Full(v)); var got = v.Plants.Select(q => v.MaxKwOf(q)).ToList();
        Check("Aufbereitung: reicht sie nicht, bekommt jeder gleich viel", got.Count == 3 && got.Max() - got.Min() <= 1_600 && got.Sum() is > 96_000 and <= 101_000, string.Join(" ", got));
    }

    /// <summary>Was im Fenster von Kraftwerk 3 steht, wenn Wasser fehlt, auch wenn eine Druckstation dazwischenliegt.</summary>
    static void Reasons(Checker Check)
    {
        foreach (bool station in new[] { false, true })
        {
            string how = station ? "mit Druckstation dahinter" : "ohne Druckstation";
            (World, Plant, Booster) New() { var (w, p, b) = Line(6, 8); if (station) { foreach (int i in new[] { 3, 4 }) w.Remove(b.Out.X + i, b.Out.Y); Put<Booster>(w, EntityKind.Booster, b.Out.X + 3, b.Out.Y - 1, Dir.East); } return (w, p, b); }
            var (w, p, b) = New(); Go(w, 3_000, () => { Full(w); w.WaterPumps[0].Power = 0; });
            Check($"Aufbereitung, der Rat stimmt {how}: der Pumpe fehlt Strom", w.MaxKwOf(p) < 30_000 && w.WaterLackOf(p) == WaterLack.PumpPower, $"{w.MaxKwOf(p)} kW, {w.WaterLackOf(p)}");
            Go(w, 1_000, () => { Full(w); b.Power = 0; });
            Check($"Aufbereitung, der Rat stimmt {how}: der Aufbereitung fehlt Strom", w.MaxKwOf(p) < 30_000 && w.WaterLackOf(p) == WaterLack.PurifierPower, $"{w.MaxKwOf(p)} kW, {w.WaterLackOf(p)}");
            w.Remove(w.WaterPumps[0].X, w.WaterPumps[0].Y); Go(w, 200, () => Full(w));
            Check($"Aufbereitung, der Rat stimmt {how}: vor ihr ist keine Pumpe", w.WaterLackOf(p) == WaterLack.NoPump, $"{w.WaterLackOf(p)}");
            w.Remove(b.X, b.Y); Go(w, 200, () => Full(w));
            Check($"Aufbereitung, der Rat stimmt {how}: es gibt gar keine", w.WaterLackOf(p) == WaterLack.NoPurifier, $"{w.WaterLackOf(p)}");
            // Ab Stufe 5 braucht es mehr, als ein Rohr trägt
            string got = ""; (w, p, b) = New();
            for (int s = 1; s <= UpgradeRules.Stages; s++) { Go(w, 1_000, () => Full(w)); got += $" {w.WaterLackOf(p)}"; w.TryBuy(Upgrade.Plant3); }
            Check($"Aufbereitung, der Rat stimmt {how}: ab Stufe 5 fehlt die zweite Leitung", got == " None None None None OnePipe OnePipe", got);
        }
    }

    static void Stages(Checker Check)
    {
        var (w, p, b) = Line(6, 6); string kws = "";
        for (int s = 1; s <= UpgradeRules.Stages; s++) { kws += $" {w.MaxKwOf(EntityKind.Plant3) / 1000}"; if (s < UpgradeRules.Stages && !w.TryBuy(Upgrade.Plant3)) kws += " nicht gekauft"; }
        Check("Aufbereitung: Kraftwerk 3 hat sechs eigene Stufen von 40 bis 120 MW", kws == " 40 56 72 88 104 120" && w.StageOf(EntityKind.Plant3) == 6 && w.StageOf(EntityKind.Plant2) == 1 && !w.TryBuy(Upgrade.Plant3), kws);
        Go(w, 4_000, () => Full(w)); int alone = w.MaxKwOf(p); var lack = w.WaterLackOf(p);
        // Am anderen Anschluss kommt eine zweite Leitung dazu
        var back = p.Ports[1]; var c = Put<Booster>(w, EntityKind.Purifier, back.X + back.Side.Dx(), back.Y - 1, Dir.West);
        for (int i = 0; i < 2; i++) { var well = Offer(w, w.Boosters[^1].In); if (well != null) { var end = well.Ports[1]; Draw(w, (end.X + end.Side.Dx(), end.Y + end.Side.Dy()), (end.X + end.Side.Dx() * 2, end.Y + end.Side.Dy() * 2)); } }
        Go(w, 4_000, () => Full(w));
        Check("Aufbereitung: voll ausgebaut braucht es mehr als ein Rohr, eine zweite Leitung auf der anderen Seite hilft", alone == 100_000 && lack == WaterLack.OnePipe && w.MaxKwOf(p) >= 119_000, $"{alone} kW ({lack}), dann {w.MaxKwOf(p)} kW");
    }

    /// <summary>Nur Kraftwerk 3, Grundwasser und eine Mühle, alles am eigenen Strom: Kommt das nach einem Stillstand ohne Hilfe von außen wieder hoch?</summary>
    static void Dark(Checker Check)
    {
        foreach (var biome in new[] { Biomes.Meadow, Biomes.Desert })
        {
            var (w, p, mill, b) = Alone(biome); string how = ""; int least = 0;
            foreach (int coal in new[] { 6, 12, CrewRules.PocketSize })
            {
                Empty(); bool dark = p.LoadKw == 0 && b.Power == 0 && mill.Power == 0 && w.WaterPumps.All(u => u.Power == 0) && w.PipeNets.All(n => n.Grams == 0);
                int took = Shoveled(coal); how += $" {coal} Kohle: {(took < 0 ? "reicht nicht" : $"nach {took / 20} s")}{(dark ? "" : ", war nicht dunkel")};"; if (took >= 0 && least == 0 && dark) least = coal;
            }
            Check($"Aufbereitung: {biome.Name}: Ein ganz dunkles, leeres Netz nur mit Kraftwerk 3 kommt mit einem Rucksack Kohle wieder hoch", least > 0, how);
            Go(w, 12_000); Check($"Aufbereitung: {biome.Name}: und läuft dann mit Kohlenstaub weiter", p.Fuel == ItemType.Dust && p.LoadKw > 3_000 && b.Power == 100, $"{p.LoadKw} kW, {p.Limit}, {p.Dust} Staub");
            Empty(); int tries = 0; while (++tries < 6 && Shoveled(6) < 0) { }
            Check($"Aufbereitung: {biome.Name}: auch mit kleinen Mengen, wenn man nachlegt", tries < 6, $"{tries} mal 6 Kohle");

            // Alles leer: Bunker, Mühle, Bänder, Rohre
            void Empty()
            {
                foreach (var belt in w.Belts.ToArray()) { var d = belt.Dir; w.Remove(belt.X, belt.Y); w.TryPlace(EntityKind.Belt, belt.X, belt.Y, d); }
                mill.Input = mill.Output = mill.Progress = 0; p.Coal = p.Dust = 0; foreach (var m in w.Miners) m.Output = 0;
                Go(w, 2_000, () => { p.Coal = p.Dust = 0; }); foreach (var n in w.PipeNets) n.Take(n.Grams);
                foreach (var belt in w.Belts.ToArray()) { var d = belt.Dir; w.Remove(belt.X, belt.Y); w.TryPlace(EntityKind.Belt, belt.X, belt.Y, d); }
                mill.Input = mill.Output = mill.Progress = 0;
            }
            int Shoveled(int coal) { w.Player.Pocket = coal; (w.Player.X, w.Player.Y) = (p.X - 1, p.Y - 1); return w.Shovel(p) != coal ? -1 : Until(w, 3_000, () => p.Dust >= 6 && p.Fuel == ItemType.Dust && b.Power == 100 && mill.Power == 100 && p.LoadKw > 3_000); }
        }
    }
    static (World W, Plant P, Mill M, Booster B) Alone(Biome biome, int startKw = 4_000)
    {
        var plan = CityPlans.Of(0, 1) with { StartKw = startKw, GoalKw = startKw * 2, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } };
        var map = new MapData(120, 60, 1, biome) { Start = (4, 54) };
        for (int y = 18; y < 22; y++) for (int x = 20; x < 28; x++) map.Cells[y * 120 + x] = Terrain.Coal;
        var w = new World(120, 60, 1, map, [City.Square(108, 27, plan)]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, Wet = true };
        w.Learn(Tech.Waterworks); w.Learn(Tech.Purification);
        // Vier Minen auf ein Band, die Mühle, das Kraftwerk
        for (int i = 0; i < 4; i++) Put<Miner>(w, EntityKind.Miner, 20 + 2 * i, 20, Dir.South);
        for (int x = 20; x < 32; x++) Put<Belt>(w, EntityKind.Belt, x, 22, Dir.East);
        var mill = Put<Mill>(w, EntityKind.Mill, 32, 21, Dir.East);
        for (int x = 34; x < 40; x++) Put<Belt>(w, EntityKind.Belt, x, 22, Dir.East);
        var p = Put<Plant>(w, EntityKind.Plant3, 40, 20, Dir.East);
        Wire(w, 44, 21, w.Width - 13, 21); Wire(w, w.Width - 13, 21, w.Width - 13, w.Height / 2);
        // Zwei Grundwasserpumpen hintereinander, die Aufbereitung genau vor dem Anschluss
        var port = p.Ports.First(q => q.Side == Dir.South); var d = Dir.North; var at = OilRules.PortsAt(EntityKind.Purifier, 0, 0, d)[1];
        var b = Put<Booster>(w, EntityKind.Purifier, port.X - at.X, port.Y + 1 - at.Y, d);
        var one = Offer(w, b.In) ?? throw new Exception("kein Platz für die Pumpe"); Offer(w, one.Ports[1]);
        foreach (var e in w.Miners.Concat<Entity>([mill, b]).Concat(w.WaterPumps).ToArray()) Mast(w, e);
        Link(w); p.Coal = 20; Go(w, 6_000);
        return (w, p, mill, b);
    }
    /// <summary>Stellt Masten dazwischen, bis alle an einem Netz hängen und es ein Kraftwerk berührt.</summary>
    static void Link(World w)
    {
        for (int y = 17; y < 36; y += 4) for (int x = 18; x < 50; x += 4) for (int i = 0; i < 4; i++) if (w.TryPlace(EntityKind.Pole, x + i % 2, y + i / 2, Dir.East)) break;
    }

    /// <summary>Wer auf Kraftwerk 3 umsteigt, lässt oft alte Kraftwerke stehen. Die verbrennen nichts und dürfen die Rechnung für die Kohle nicht verschlechtern.</summary>
    static void Leaving(Checker Check)
    {
        var (w, p, _, _) = Alone(Biomes.Meadow, 30_000); Go(w, 4_000); w.Settle(); var alone = w.DayLimit(); long missing = w.MissingCoalKw();
        for (int i = 0; i < 6; i++) { var old = Put<Plant>(w, EntityKind.Plant, 60 + 4 * (i % 3), 40 + 4 * (i / 3), Dir.East); if (i % 2 == 0) old.Coal = old.Spec.Capacity; }
        Go(w, 40); w.Settle(); var with = w.DayLimit();
        Check("Weggehen: alte Kraftwerke ohne Kabel drücken nicht, was Kraftwerk 3 am Tag verdient", alone.Cities + alone.Surplus > 0 && p.Fuel == ItemType.Dust && with == alone, $"{alone.Cities + alone.Surplus} $, mit ihnen {with.Cities + with.Surplus} $");
        Check("Fernleitung: und auch nicht, was die Minen auf Dauer hergeben", Math.Abs(w.MissingCoalKw() - missing) < 100, $"es fehlen {missing} kW, mit ihnen {w.MissingCoalKw()} kW");
    }

    static void Saves(Checker Check)
    {
        var (w, p, b) = Line(10, 12); Go(w, 900, () => Full(w)); w.TryBuy(Upgrade.Plant3); p.Endless = false; int apart = 0;
        for (int i = 0; i < 8; i++)
        {
            Go(w, 217 + 31 * i, () => { if (w.Tick % 50 == 0) p.Coal = Math.Min(p.Spec.Capacity, p.Coal + 4); });
            w = SaveGame.Read(SaveGame.Write(w)); var v = SaveGame.Read(SaveGame.Write(w)); p = w.Plants[0];
            for (int t = 0; t < 300; t++) { w.Step(); v.Step(); if (w.Checksum() != v.Checksum()) { apart++; break; } }
        }
        Check("Aufbereitung: gespeichert und geladen läuft es genauso weiter", apart == 0 && w.Plants[0].Kind == EntityKind.Plant3 && w.Boosters[0].Cleans && w.LevelOf(Upgrade.Plant3) == 1, $"{apart} von 8 auseinander");
        string good = SaveGame.Write(w), took = "";
        bool Taken(Action<System.Text.Json.Nodes.JsonObject> spoil)
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(good)!; spoil(json.AsObject());
            try { Go(SaveGame.Read(json.ToJsonString()), 200); return true; } catch (InvalidDataException) { return false; }
        }
        if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Boosters"]![0]![5] = 1)) took += " ein Band als Aufbereitung,";
        if (Taken(o => o["Energies"]!["Oil"]!["Nets"]!.AsArray().Last(n => (int)n![0]! == (int)Fluid.Pure)![0] = (int)Fluid.Water)) took += " rohes Wasser vor Kraftwerk 3,";
        if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Boosters"]![0]!.AsArray().RemoveAt(5))) took += " eine Druckstation ohne Art,";
        if (Taken(o => o["Energies"]!["Oil"]!["Water"]!["Pumps"]![0]!.AsArray().RemoveAt(5))) took += " eine Pumpe ohne letzten Wert,";
        Check("Aufbereitung: beschädigte Spielstände werden abgelehnt", took == "", $"angenommen:{took}");
    }
}
