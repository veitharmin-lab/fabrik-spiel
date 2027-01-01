using Fabrik.Sim;

/// <summary>Prüft die Forschung auf Land, Kontinent und Planet. Aufruf: "ebenenforschung".</summary>
static class RealmResearchTests
{
    static void Seconds(World w, int n) { for (int i = 0; i < n * World.TicksPerSecond; i++) w.Step(); }
    static bool Do(World w, RealmTech t, Layer? on = null) => w.Do(CommandType.BoardResearch, (int)t, c: (int)(on ?? RealmTree.Of(t).Layer)) > 0;
    static bool Mode(World w, Layer l, LabMode m) => w.Do(CommandType.BoardResearch, (int)m, 1, c: (int)l) > 0;

    /// <summary>Eine Welt mit offenen Ebenen bis zu dieser, alles darunter ist geschafft.</summary>
    static World At(Layer top, int seed = 1, long money = 2_000_000_000)
    {
        var w = RivalTests.Ready(seed, money);
        for (var l = Layer.Country; l <= top; l++)
        {
            w.Realm.Open(l);
            if (l == top) break;
            foreach (var p in w.Realm[l]!.Places) p.Size = Place.Full;
            w.Realm[l]!.Exam = ExamState.Passed;
        }
        return w;
    }

    /// <summary>Alles am Brett, woran die Forschung drehen kann.</summary>
    static string Look(Board b) => string.Join(" ", b.PowerBonus) + "|" + string.Join(" ", b.KindBonus) + "|" + string.Join(" ", b.Unlocked!.Order()) + "|"
        + string.Join(" ", Enum.GetValues<StationGroup>().Select(b.LevelCap)) + $"|{b.LineCap} {b.CostPercent} {b.LossPercent} {b.LinePercent} {b.StorePercent} {b.GrowthPercent} {b.LineCostPercent} {b.SeaPercent} {b.StudyPercent} {b.ProbePercent} {b.CopyLevels} {b.AlgaeExtra} {b.FossilClean} {b.FieldUse} {b.NuclearRest} {b.IgniteSpeed} {b.IgnitePercent} {b.StormSky} {b.StormLines}";

    /// <summary>Erstes Feld, auf dem dieses Werk stehen kann. Baut es ohne Leitung.</summary>
    static Station Put(Board b, StationKind k, int cell = -1, int level = 1)
    {
        if (cell < 0) cell = Enumerable.Range(0, b.Map.Count).First(c => b.Why(k, c) == BuildLimit.None);
        var s = new Station(k, cell) { Level = level };
        b.Add(s);
        return s;
    }

    /// <summary>Ein Institut neben der Heimat, an ihrem Netz.</summary>
    static Station Lab(World w, Board b)
    {
        int home = b.Places[0].Cell, cell = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(StationKind.Institute, c) == BuildLimit.None).OrderBy(c => b.Map.Distance(c, home)).First();
        w.Do(CommandType.BoardBuild, cell, (int)StationKind.Institute, c: (int)b.Spec.Layer);
        if (b.CanJoin(LineKind.Power, cell, home)) w.Do(CommandType.BoardJoin, cell, home, c: (int)b.Spec.Layer);
        return b.StationAt(cell)!;
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Tree(Check); Visible(Check); Facts(Check); Prices(Check); Caps(Check); Effects(Check); Points(Check); Modes(Check); Probes(Check); Layers3(Check); WithRivals(Check); Saves(Check); Nonsense(Check); StartTests.Check(Check);
    }

    static void Tree(Action<string, bool, string> check)
    {
        check("Jede Ebene hat vier Zweige mit vier Stufen", Layers.All.All(l => Enum.GetValues<RealmBranch>().All(b => RealmTree.In(l.Layer, b).Select(t => t.Step).SequenceEqual([0, 1, 2, 3]))), $"{RealmTree.All.Length} Stufen");
        check("Ids und Namen gibt es nur einmal", RealmTree.All.DistinctBy(t => t.Id).Count() == RealmTree.All.Length && RealmTree.All.DistinctBy(t => t.Name).Count() == RealmTree.All.Length, "");
        check("Texte: ganze Sätze ohne Gedankenstrich", RealmTree.All.All(t => t.Text.EndsWith('.') && !t.Text.Contains('–') && !t.Text.Contains(" - ")), "");
        // Jedes Werk ist dort, wo es zum ersten Mal vorkommt, entweder von Anfang an frei oder durch genau eine Stufe
        var lost = Stations.All.Where(s => s.Kind != StationKind.Home).Where(s => (RealmTree.First.Contains(s.Kind) ? 1 : 0) + RealmTree.All.Count(t => t.Frees.Contains(s.Kind)) != 1 || !RealmTree.First.Contains(s.Kind) && RealmTree.NeededFor(s.On.Min(), s.Kind) == null).Select(s => s.Name).ToList();
        check("Jedes Werk ist frei oder wird von genau einer Stufe freigegeben", lost.Count == 0, string.Join(", ", lost));
        check("Nötige Forschung: Atomkraft, Ausbau und Leitungen", RealmTree.NeededFor(Layer.Country, StationKind.Nuclear) == RealmTech.Nuclear && RealmTree.NeededFor(Layer.Country, StationGroup.Green, 3) == RealmTech.GreenThree
            && RealmTree.NeededForLine(Layer.Country, 2) == RealmTech.HighVoltage && RealmTree.NeededFor(Layer.Country, StationKind.Wind) == null && RealmTree.NeededFor(Layer.Continent, StationKind.Nuclear) == null, "");
    }

    static void Visible(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var r = w.Realm.Research;
        string Row(Layer l, RealmBranch b) => string.Join(" ", RealmTree.In(l, b).Select(t => r.StateOf(t.Tech)));
        check("Am Anfang: die erste Stufe offen, dann grau, schwarz, nichts", Enum.GetValues<RealmBranch>().All(b => Row(Layer.Country, b) == "Open Next Dark Hidden"), Row(Layer.Country, RealmBranch.Green));
        check("Von den Ebenen darüber sieht man nichts", Enum.GetValues<RealmBranch>().All(b => Row(Layer.Continent, b) == "Hidden Hidden Hidden Hidden") && r.WhyNot(RealmTech.Oil) == ResearchLimit.NoLayer, "");
        r.Give(Layer.Country, 200, 0);
        check("Mit genug Punkten ist sie bereit", r.StateOf(RealmTech.Gas) == RealmTechState.Ready && r.WhyNot(RealmTech.FossilTwo) == ResearchLimit.EarlierFirst, "");
        check("Danach rückt der Zweig um eine Stufe weiter", Do(w, RealmTech.Gas) && Row(Layer.Country, RealmBranch.Industry) == "Done Open Next Dark" && Row(Layer.Country, RealmBranch.Green) == "Open Next Dark Hidden", Row(Layer.Country, RealmBranch.Industry));
    }

    /// <summary>Was das Forschungsfenster zeigt: Werte vorher und nachher.</summary>
    static void Facts(Action<string, bool, string> check)
    {
        var bad = new List<string>();
        foreach (var l in Layers.All)
        {
            var w = At(l.Layer); var r = w.Realm.Research; var b = w.Realm[l.Layer]!;
            foreach (var t in RealmTree.All.Where(t => t.Layer == l.Layer))
            {
                ulong sum = w.Checksum(); var wires = b.Wires; string now = Look(b), then = r.With(b, t.Tech, true, Look);
                if (Look(b) != now || w.Checksum() != sum || r.Knows(t.Tech) || b.Wires != wires) bad.Add($"{t.Name} verändert");
                r.Learn(t.Tech);
                if (Look(b) != then) bad.Add($"{t.Name}: nachher");
                if (r.With(b, t.Tech, false, Look) != now) bad.Add($"{t.Name}: vorher");
            }
        }
        check("Das Fenster zeigt vorher und nachher, was man wirklich bekommt, und ändert beim Nachsehen nichts", bad.Count == 0, string.Join("; ", bad.Take(4)));
        var c = At(Layer.Country);
        check("Ohne Institut gibt es keine Wartezeit, mit genug Punkten keine mehr", double.IsInfinity(c.Realm.Research.MinutesUntil(RealmTech.Gas)), "");
        c.Realm.Research.Give(Layer.Country, 200, 0);
        check("Mit genug Punkten wartet man nicht", c.Realm.Research.MinutesUntil(RealmTech.Gas) == 0, "");
    }

    static void Prices(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var r = w.Realm.Research;
        r.Give(Layer.Country, 199, 0);
        check("Ein Punkt zu wenig reicht nicht", !Do(w, RealmTech.Gas) && r.WhyNot(RealmTech.Gas) == ResearchLimit.Points && r.Points(Layer.Country) == 199, "");
        var (points, probes) = RealmResearchRules.Costs(Layer.Country)[1];
        r.Give(Layer.Country, points + 201, probes - 1);
        check("Die erste Stufe braucht nur Punkte", Do(w, RealmTech.Gas) && r.Points(Layer.Country) == points + 200 && r.ProbesOf(Layer.Country, Probe.Red) == probes - 1, $"{r.Points(Layer.Country)} Punkte");
        check("Eine Probe zu wenig reicht nicht", !Do(w, RealmTech.FossilTwo) && r.WhyNot(RealmTech.FossilTwo) == ResearchLimit.Probes, "");
        r.Give(Layer.Country, 0, 1);
        check("Bezahlt wird genau der Preis, nur in der eigenen Farbe", Do(w, RealmTech.FossilTwo) && r.Points(Layer.Country) == 200 && r.ProbesOf(Layer.Country, Probe.Red) == 0 && r.ProbesOf(Layer.Country, Probe.Green) == probes && r.PointsMade(Layer.Country) == points + 400, "");
        check("Zweimal dasselbe geht nicht", !Do(w, RealmTech.Gas) && r.WhyNot(RealmTech.Gas) == ResearchLimit.Done, "");
        long money = w.Money;
        check("Forschung kostet kein Geld", Do(w, RealmTech.Rivers) && w.Money == money, "");

        var far = At(Layer.Country);
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries }) far.Learn(t);
        var f = far.Realm.Research;
        check("Wer in der Fabrik weit beim Wind ist, zahlt für die ersten grünen Stufen die Hälfte", f.Cost(RealmTech.Rivers) == (100, 0) && f.Cost(RealmTech.GreenTwo) == (points / 2, probes) && f.Cost(RealmTech.GreenPower) == RealmResearchRules.Costs(Layer.Country)[2] && f.Cost(RealmTech.Gas) == (200, 0), "");
        f.Give(Layer.Country, 100, 0);
        check("Und bekommt sie auch dafür", Do(far, RealmTech.Rivers) && f.Points(Layer.Country) == 0, "");
    }

    static void Caps(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var b = w.Realm[Layer.Country]!; var r = w.Realm.Research;
        bool Build(StationKind k) { int c = Enumerable.Range(0, b.Map.Count).FirstOrDefault(c => { var was = b.Unlocked; b.Unlocked = null; bool ok = b.Why(k, c) == BuildLimit.None; b.Unlocked = was; return ok; }, -1); return c >= 0 && w.Do(CommandType.BoardBuild, c, (int)k) > 0; }
        long money = w.Money;
        check("Ohne Forschung kein Gas, kein Staudamm, keine Atomkraft, kein Pumpspeicher", !Build(StationKind.Gas) && !Build(StationKind.Hydro) && !Build(StationKind.Nuclear) && !Build(StationKind.Pumped) && w.Money == money && b.Stations.Count == 0, "");
        check("Das Brett nennt den Grund", b.Why(StationKind.Nuclear, 0) == BuildLimit.Locked, "");
        check("Wind, Solar, Batterie und Institut gehen sofort", Build(StationKind.Wind) && Build(StationKind.Solar) && Build(StationKind.Battery) && Build(StationKind.Institute), "");
        var wind = b.Stations.First(s => s.Kind == StationKind.Wind); var hub = Put(b, StationKind.Hub);
        bool Up(Station s) => w.Do(CommandType.BoardUpgrade, s.Cell) > 0;
        money = w.Money;
        check("Ausbauen geht ohne Forschung nicht und kostet dann auch nichts", !Up(wind) && w.Money == money && wind.Level == 1 && b.LevelCap(StationGroup.Green) == 1, "");
        r.Learn(RealmTech.Rivers); r.Learn(RealmTech.GreenTwo);
        check("Stufe 2 geht mit Forschung, Stufe 3 noch nicht", Up(wind) && !Up(wind) && wind.Level == 2, "");
        check("Andere Gruppen bleiben, wo sie waren", !Up(b.Stations.First(s => s.Kind == StationKind.Battery)) && b.LevelCap(StationGroup.Fossil) == 1, "");
        r.Learn(RealmTech.GreenPower); r.Learn(RealmTech.GreenThree);
        check("Danach bis zur letzten Stufe", Up(wind) && !Up(wind) && wind.Level == 3, "");
        check("Ein Umspannwerk hat nie mehr als eine Stufe", !Up(hub) && b.LevelCap(StationKind.Hub) == 1, "");
        var line = b.Lines.First(l => l.Kind == LineKind.Power);
        bool Thicker() => w.Do(CommandType.BoardUpgradeLine, line.A, line.B) > 0;
        bool before = Thicker(); r.Learn(RealmTech.HighVoltage); bool two = Thicker(), three = Thicker(); r.Learn(RealmTech.LineThree);
        check("Leitungen: Stufe 2 mit Hochspannung, Stufe 3 mit Höchstspannung", !before && two && !three && Thicker() && line.Level == 3, "");

        var coal = Put(b, StationKind.Coal); foreach (var f in b.Map.Fields) if (f.Kind == Deposit.Coal) f.Left = 0;
        bool Turn() => w.Do(CommandType.BoardAct, coal.Cell, (int)Realm.Act.Convert) > 0;
        bool early = b.CanConvert(coal) || Turn(); r.Learn(RealmTech.SecondLife);
        check("Leere Kohlekraftwerke werden erst mit Forschung zum Speicher", !early && Turn() && b.StationAt(coal.Cell)!.Kind == StationKind.HeatStore, "");
        var up = At(Layer.Continent).Realm[Layer.Continent]!;
        check("Auf dem Kontinent sind alle Stufen offen", Enum.GetValues<StationGroup>().All(g => up.LevelCap(g) == 3) && up.LineCap == 3, "");
    }

    static void Effects(Action<string, bool, string> check)
    {
        // Jede einzelne Stufe muss am Brett etwas ändern, und zweimal ausrüsten darf nichts verdoppeln
        var idle = new List<string>(); var twice = new List<string>();
        foreach (var l in Layers.All)
        {
            var w = At(l.Layer); var b = w.Realm[l.Layer]!;
            foreach (var t in RealmTree.In(l.Layer))
            {
                string before = Look(b); w.Realm.Research.Learn(t.Tech); string after = Look(b);
                if (before == after) idle.Add(t.Name);
                w.Realm.Refit(); w.Realm.Refit();
                if (Look(b) != after) twice.Add(t.Name);
            }
        }
        check("Jede Stufe bewirkt etwas", idle.Count == 0, string.Join(", ", idle));
        check("Neu ausrüsten ändert nichts", twice.Count == 0, string.Join(", ", twice));

        {   // Land
            var w = At(Layer.Country); var b = w.Realm[Layer.Country]!; var r = w.Realm.Research;
            var (coal, wind) = (b.PeakMw(StationKind.Coal), b.PeakMw(StationKind.Wind)); long cost = b.CostOf(StationKind.Wind); int loss = b.LossPercent;
            r.Learn(RealmTech.GreenPower); r.Learn(RealmTech.StoreThree); r.Learn(RealmTech.LineThree);
            check("Feinschliff: Wind leistet mehr, Kohle nicht", b.PeakMw(StationKind.Wind) == wind * 115 / 100 && b.PeakMw(StationKind.Coal) == coal, $"{wind} auf {b.PeakMw(StationKind.Wind)} MW");
            check("Landesnetz: Bauen wird billiger, Höchstspannung: weniger Verlust", b.CostOf(StationKind.Wind) == cost * 90 / 100 && b.LossPercent == loss * 75 / 100, "");
            int Resting(bool quick)
            {
                var v = At(Layer.Country); var o = v.Realm[Layer.Country]!; v.Realm.Research.Learn(RealmTech.Nuclear); if (quick) v.Realm.Research.Learn(RealmTech.Restart);
                var s = Put(o, StationKind.Nuclear); int rest = 0;
                for (int i = 0; i < 400; i++) { Seconds(v, 1); if (s.Rest > 0) rest++; else if (rest > 0) break; }
                return rest;
            }
            var (slow, fast) = (Resting(false), Resting(true));
            check("Schneller Neustart: Atomkraft ruht nur halb so lange", Math.Abs(slow - 2 * fast) <= 2 && fast > 100, $"{slow} s und {fast} s");
        }
        {   // Kontinent
            var w = At(Layer.Continent); var b = w.Realm[Layer.Continent]!; var r = w.Realm.Research;
            var mine = b.Map.Fields.First(f => f.Kind == Deposit.Coal);
            int spot = Enumerable.Range(0, b.Map.Count).First(c => b.Why(StationKind.Coal, c) == BuildLimit.None && b.CoalNear(c) == mine);
            var plant = Put(b, StationKind.Coal, spot, 3); plant.Smoke = 1_000_000;
            r.Learn(RealmTech.Coasts);
            int pond = b.Map.Around(spot, 2).FirstOrDefault(c => b.StationAt(c) == null && b.PlaceAt(c) == null && b.Map.FieldOn(c) == null, -1);
            int two = b.NeighbourPercent(StationKind.Algae, pond); r.Learn(RealmTech.Exhaust);
            check("Abgasleitung: am Schornstein dreimal statt doppelt so gut", two == 200 && b.NeighbourPercent(StationKind.Algae, pond) == 300, $"{two} und {b.NeighbourPercent(StationKind.Algae, pond)} %");
            // Ein Ort nur mit Kohle: ein Viertel zählt als sauber
            var p = b.Places.First(p => !p.Own); b.Join(LineKind.Power, spot, p.Cell); b.AddLine(new Line(LineKind.Power, spot, p.Cell, 500));
            w.Realm.FactoryMw = 0; foreach (var below in w.Realm[Layer.Country]!.Places) below.OfferMw = 0;
            Seconds(w, 200);
            check("Ein Viertel vom Kohlestrom zählt als sauber", p.SuppliedMw > 0 && p.CleanPercent is >= 24 and <= 26, $"{p.CleanPercent} % von {p.SuppliedMw} MW");
            long Used(int seconds) { long left = mine.Left, load = 0; for (int i = 0; i < seconds; i++) { Seconds(w, 1); load += plant.Load; } return load == 0 ? -1 : (left - mine.Left) * 100 / load; }
            long normal = Used(30); int peak = b.PeakMw(StationKind.Coal); r.Learn(RealmTech.DeepMining); r.Learn(RealmTech.HotSteam);
            check("Tiefbau: aus derselben Kohle doppelt so viel Strom", normal == 100 && Used(30) is >= 50 and <= 51, $"{normal} %");
            check("Heißdampf und Tiefbau: zusammen 35 % mehr", b.PeakMw(StationKind.Coal) == peak * 135 / 100, "");
            int coast = Enumerable.Range(0, b.Map.Count).First(c => b.Map.IsCoast(c));
            var (sea, other) = Enumerable.Range(0, b.Map.Count).Where(c => b.Map.Ground[c] == Ground.Sea && b.Map.Distance(c, coast) is > 400 and < 1200).Select(c => (c, coast)).First();
            long wet = b.LineCost(LineKind.Power, sea, other); r.Learn(RealmTech.CheapLines); long cheap = b.LineCost(LineKind.Power, sea, other); r.Learn(RealmTech.SeaCables); long cable = b.LineCost(LineKind.Power, sea, other);
            check("Gerade Trassen und Seekabel: Leitungen über Wasser werden viel billiger", Math.Abs(cheap * 4.0 / wet - 3) < 0.02 && cable < cheap * 3 / 4, $"{wet:N0}, {cheap:N0}, {cable:N0} $");
            var store = Put(b, StationKind.Battery); int room = b.StorePercent; r.Learn(RealmTech.BigStores);
            check("Tiefe Speicher fassen 40 % mehr", b.StorePercent == room + 40 && b.StoreRoom(store) == (long)b.PeakMw(store) * store.Spec.StoreSeconds * b.StorePercent / 100, $"{room}, {b.StorePercent} %");
        }
        {   // Planet
            var w = At(Layer.Planet); var b = w.Realm[Layer.Planet]!; var r = w.Realm.Research;
            r.Learn(RealmTech.Space); r.Learn(RealmTech.Fusion);
            long storm = Enumerable.Range(0, 5000).Select(i => i * 100L).First(t => b.SolarStorm(t) == 1000);
            b.Satellites = 5; Put(b, StationKind.SpacePort);
            int dark = b.SkyAt(storm); r.Learn(RealmTech.Shielding);
            check("Abschirmung: Satelliten liefern auch im Sonnensturm", dark * 9 < b.SkyMw && b.SkyAt(storm) == b.SkyMw, $"{dark:N0} und {b.SkyAt(storm):N0} MW");
            var p = b.Places.First(o => !o.Own && b.CanCopy(o)); int Copies() { while (w.Do(CommandType.BoardCopy, p.Index, c: 2) > 0) { } return p.Copy; }
            int had = Copies(); r.Learn(RealmTech.ThirdCopy);
            check("Ganze Städte: ein dritter Bauplan", had == 2 && Copies() == 3 && b.CopyMw(p) == p.Site.GoalMw * 90 / 100, "");
            int kite = b.PeakMw(StationKind.Kite), wind = b.PeakMw(StationKind.Wind); r.Learn(RealmTech.HighWinds);
            check("Hoch hinaus: nur Drachen und Aufwindtürme leisten mehr", b.PeakMw(StationKind.Kite) > kite && b.PeakMw(StationKind.Wind) == wind, "");
            int Ignites(bool quick)
            {
                var v = At(Layer.Planet); var o = v.Realm[Layer.Planet]!; v.Realm.Research.Learn(RealmTech.Fusion); if (quick) v.Realm.Research.Learn(RealmTech.FastIgnition);
                v.Realm.FactoryMw = 0;
                var f = Put(o, StationKind.Fusion); foreach (int c in o.Map.Around(f.Cell, 2)) if (o.Why(StationKind.Battery, c) == BuildLimit.None) { var s = Put(o, StationKind.Battery, c, 3); s.Stock = o.StoreRoom(s); o.AddLine(new Line(LineKind.Power, c, f.Cell, 100) { Level = 3 }); }
                v.Do(CommandType.BoardAct, f.Cell, (int)Realm.Act.Ignite, c: 2);
                for (int i = 1; i < 200; i++) { Seconds(v, 1); if (f.Lit) return i; }
                return -1;
            }
            var (slow, fast) = (Ignites(false), Ignites(true));
            check("Schnelle Zündung: halb so lange", slow is >= 58 and <= 63 && fast is >= 28 and <= 33, $"{slow} s und {fast} s");
        }
    }

    static void Points(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var b = w.Realm[Layer.Country]!; var r = w.Realm.Research; w.Realm.FactoryMw = 5_000;
        var lab = Lab(w, b);
        Seconds(w, 61);
        double first = r.PointsMade(Layer.Country), rate = r.PointsPerMinute(Layer.Country);
        check("Ein Institut mit genug Strom macht seine Punkte", lab.Taken == b.PeakMw(lab) && Math.Abs(first - r.PointsOf(b, 1)) <= 1 && Math.Abs(rate - first) <= 1, $"{first} in einer Minute, {rate:0.0} je Minute");
        r.Learn(RealmTech.Institutes); Seconds(w, 60);
        check("Bessere Institute: 50 % mehr aus demselben Strom", Math.Abs(r.PointsMade(Layer.Country) - first * 2.5) <= 2 && lab.Taken == b.PeakMw(lab), $"{r.PointsMade(Layer.Country)}");
        foreach (var t in RealmTree.In(Layer.Country)) r.Learn(t.Tech);
        Seconds(w, 2);
        check("Ist alles erforscht, brauchen Institute keinen Strom mehr", lab.Taken == 0 && b.Labs == LabMode.Off && !r.Left(Layer.Country), "");
        check("Punkte wachsen mit der Größe der Ebene mit", Math.Abs(r.PointsOf(At(Layer.Planet).Realm[Layer.Planet]!, 1) - (double)StationKind.Institute.Spec().Mw / RealmResearchRules.MwPerPoint) < 0.1, "");
    }

    static void Modes(Action<string, bool, string> check)
    {
        // Genau so viel Strom, dass er für den Ort reicht, aber nicht für beide
        (int Lab, int Place, World World) Try(LabMode mode, int spare)
        {
            var w = At(Layer.Country); var b = w.Realm[Layer.Country]!;
            var lab = Lab(w, b); var p = b.Places[1];
            b.AddLine(new Line(LineKind.Power, b.Places[0].Cell, p.Cell, 100) { Level = 3 }); b.AddLine(new Line(LineKind.Power, lab.Cell, p.Cell, 100) { Level = 3 });
            if (mode != LabMode.Rest) Mode(w, Layer.Country, mode);
            Seconds(w, 1); w.Realm.FactoryMw = p.DemandMw + spare; Seconds(w, 1);
            return (lab.Taken, p.SuppliedMw * 100 / p.DemandMw, w);
        }
        var none = Try(LabMode.Rest, 10); var rest = Try(LabMode.Rest, 1_000); var first = Try(LabMode.First, 10); var off = Try(LabMode.Off, 1_000);
        int lab = StationKind.Institute.Spec().Mw;
        check("Nur Rest: erst der Ort, dann das Institut", none.Lab < 20 && none.Place >= 99 && rest.Lab == lab && rest.Place >= 99, $"{none.Lab} und {rest.Lab} MW, Ort {none.Place} %");
        check("Vorrang: das Institut bekommt alles, dem Ort fehlt etwas", first.Lab == lab && first.Place < 99, $"{first.Lab} MW, Ort {first.Place} %");
        check("Aus: kein Strom", off.Lab == 0 && off.World.Realm.Research.ModeOf(Layer.Country) == LabMode.Off, "");
        check("Andere Ebenen behalten ihre Betriebsart", off.World.Realm.Research.ModeOf(Layer.Continent) == LabMode.Rest, "");

        // Was das Institut nur als Rest bekommt, darf nach oben gehen
        var up = At(Layer.Country); var c = up.Realm[Layer.Country]!; Lab(up, c); up.Realm.FactoryMw = 1_000; Seconds(up, 2);
        int with = c.ExportOffer; Mode(up, Layer.Country, LabMode.First); Seconds(up, 1);
        check("Der Ebene darüber wird der Strom der Institute mit angeboten, bei Vorrang nicht", with >= 940 && c.ExportOffer < with - lab * 3 / 4, $"{with} und {c.ExportOffer} MW");
    }

    static void Probes(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var b = w.Realm[Layer.Country]!; var r = w.Realm.Research;
        w.Realm.FactoryMw = 200_000;
        foreach (var p in b.Places.Where(p => !p.IsHome)) b.AddLine(new Line(LineKind.Power, b.Places[0].Cell, p.Cell, 100) { Level = 3 });
        r.Learn(RealmTech.Gas); r.Learn(RealmTech.Rivers); r.Learn(RealmTech.Institutes); r.Learn(RealmTech.HighVoltage);
        var red = b.Places.Where(p => p.Type == PlaceTypes.Industry && !p.Own).ToList();
        double sum = 0;
        for (int i = 0; i < 300; i++) { Seconds(w, 1); sum += red.Sum(p => (1000 - p.RivalPermille) / 60_000.0); }
        check("Industriegebiete liefern rote Proben, eine je Minute und Ort", Math.Abs(r.ProbesOf(Layer.Country, Probe.Red) - sum) <= 1 && sum > 2, $"{r.ProbesOf(Layer.Country, Probe.Red)} statt {sum:0.0}");
        check("Rechnen blau, Ferien grün, Wohnen weiß", RealmTree.ProbeOf(PlaceTypes.Computing) == Probe.Blue && RealmTree.ProbeOf(PlaceTypes.Holiday) == Probe.Green && RealmTree.ProbeOf(PlaceTypes.Homes) == Probe.White, "");
        var p1 = red[0]; p1.RivalPermille = 400;
        check("Was Konkurrenten versorgen, zählt nicht", RealmResearch.ProbeSpeed(b, p1) == 600, "");
        p1.RivalPermille = 0; p1.SuppliedMw = p1.DemandMw - 1;
        check("Im Dunkeln keine Proben, aus der Heimat auch nicht", RealmResearch.ProbeSpeed(b, p1) == 0 && RealmResearch.ProbeSpeed(b, b.Places[0]) == 0, "");
        Seconds(w, 1); foreach (var p in red) w.Realm.Rivals.All.ToList().ForEach(o => { if (o.Shares[0] is { } s) s[p.Index] = 0; });
        int room = RealmResearchRules.Costs(Layer.Country)[1].Probes + RealmResearchRules.Costs(Layer.Country)[2].Probes;
        r.Give(Layer.Country, 0, room - 1); Seconds(w, 200);
        check("Es passen nur Proben für die nächsten zwei Stufen ins Lager", r.ProbeRoom(Layer.Country, Probe.Red) == room && r.ProbesOf(Layer.Country, Probe.Red) >= room && r.ProbesOf(Layer.Country, Probe.Red) <= room + 10, $"{r.ProbesOf(Layer.Country, Probe.Red)}");
    }

    static void Layers3(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var r = w.Realm.Research;
        r.Learn(RealmTech.GreenPower); r.Learn(RealmTech.LineThree);
        foreach (var p in w.Realm[Layer.Country]!.Places) p.Size = Place.Full;
        w.Realm[Layer.Country]!.Exam = ExamState.Passed;
        w.Do(CommandType.RealmOpen, 1);
        var b = w.Realm[Layer.Continent]!;
        check("Was auf dem Land erforscht ist, gilt auf dem Kontinent weiter", b.PowerBonus[(int)StationGroup.Green] == 15 && b.LossPercent == 75, "");
        check("Alles, was es auf dem Land gab, ist frei, auch ohne Forschung", new[] { StationKind.Gas, StationKind.Hydro, StationKind.Nuclear, StationKind.Pumped, StationKind.Hydrogen, StationKind.HeatStore, StationKind.Copy }.All(b.IsUnlocked), "");
        check("Neues nicht", new[] { StationKind.Oil, StationKind.OilRig, StationKind.Algae, StationKind.Tide, StationKind.Kite, StationKind.Updraft, StationKind.Lightning }.All(k => !b.IsUnlocked(k)), "");
        r.Learn(RealmTech.GreenGrid); r.Learn(RealmTech.Oil);
        check("Forschung vom Kontinent wirkt dort, aber nicht auf dem Land", b.PowerBonus[(int)StationGroup.Green] == 35 && b.IsUnlocked(StationKind.Oil) && w.Realm[Layer.Country]!.PowerBonus[(int)StationGroup.Green] == 15, "");
        r.Give(Layer.Country, 500, 0);
        check("Jede Ebene hat ihr eigenes Konto", r.Points(Layer.Continent) == 0 && !Do(w, RealmTech.Coasts), "");
        check("Das Land kann weiter forschen", Do(w, RealmTech.Gas) && !Do(w, RealmTech.Rivers, Layer.Continent) && Do(w, RealmTech.Rivers), "");
        var top = At(Layer.Planet).Realm[Layer.Planet]!;
        check("Auf dem Planeten ist frei, was es darunter gab, Neues nicht", new[] { StationKind.Nuclear, StationKind.Kite, StationKind.Tide, StationKind.Algae, StationKind.Updraft, StationKind.Copy }.All(top.IsUnlocked)
            && new[] { StationKind.Ocean, StationKind.Aurora, StationKind.Fusion, StationKind.SpacePort, StationKind.Receiver }.All(k => !top.IsUnlocked(k)), "");
    }

    static void WithRivals(Action<string, bool, string> check)
    {
        var w = At(Layer.Country); var b = w.Realm[Layer.Country]!; var r = w.Realm.Research;
        var firm = w.Realm.Rivals.All.First(f => f.Info.Perk == Perk.Cost); var amt = w.Realm.Rivals.All.First(f => f.Info.Perk == Perk.LineLoad);
        firm.State = RivalState.Owned; amt.State = RivalState.Partner; w.Realm.Refit();
        int cost = b.CostPercent, load = b.LinePercent;
        check("Vorteile einer gekauften Firma und eines Partners gelten", cost == 100 - firm.Info.PerkSize && load == 100 + amt.Info.PerkSize, $"{cost} und {load} %");
        r.Learn(RealmTech.StoreThree);
        check("Forschung kommt obendrauf, der Vorteil bleibt", b.CostPercent == 90 * (100 - firm.Info.PerkSize) / 100 && b.LinePercent == load, $"{b.CostPercent} %");
        amt.State = RivalState.Active; w.Realm.Refit();
        check("Fällt das Bündnis weg, bleibt die Forschung", b.LinePercent == 100 && b.CostPercent == 90 * (100 - firm.Info.PerkSize) / 100, "");
    }

    static void Saves(Action<string, bool, string> check)
    {
        // Mitten im Spiel mit forschendem Bot speichern, beide müssen danach gleich weiterlaufen
        var w = RivalTests.Ready(3, 1_000_000); w.Realm.Open(Layer.Country);
        var bot = new RealmBot(w, Layer.Country);
        for (int s = 0; s < 3000; s++) { Seconds(w, 1); w.Money += 700; if (s % 5 == 0) bot.Act(); }
        var r = w.Realm.Research; Mode(w, Layer.Country, LabMode.First);
        var again = SaveGame.Read(SaveGame.Write(w)); var q = again.Realm.Research;
        check("Speichern und Laden: Stufen, Punkte, Proben, Betriebsart", RealmTree.All.All(t => r.Knows(t.Tech) == q.Knows(t.Tech)) && bot.Learned.Count > 2 && r.Points(Layer.Country) == q.Points(Layer.Country) && r.PointsMade(Layer.Country) == q.PointsMade(Layer.Country)
            && Enum.GetValues<Probe>().All(p => r.ProbesOf(Layer.Country, p) == q.ProbesOf(Layer.Country, p)) && q.ModeOf(Layer.Country) == LabMode.First && Look(w.Realm[Layer.Country]!) == Look(again.Realm[Layer.Country]!), $"{bot.Learned.Count} Stufen, {r.PointsMade(Layer.Country)} Punkte");
        int apart = -1;
        for (int s = 0; s < 300 && apart < 0; s++) { Seconds(w, 1); Seconds(again, 1); if (w.Checksum() != again.Checksum()) apart = s; }
        check("Geladen läuft es genauso weiter", apart < 0, apart < 0 ? "" : $"auseinander nach {apart} s");

        // Dieselben Befehle, dasselbe Spiel
        World Again() { var v = At(Layer.Country, 5); v.Realm.FactoryMw = 6_000; var b = v.Realm[Layer.Country]!; Lab(v, b); for (int s = 0; s < 1_200; s++) { Seconds(v, 1); if (s % 60 == 0) for (int t = 0; t < 16; t++) Do(v, (RealmTech)t); if (s == 400) Mode(v, Layer.Country, LabMode.First); } return v; }
        var (one, two) = (Again(), Again());
        check("Dieselben Befehle ergeben dieselbe Forschung", one.Checksum() == two.Checksum() && one.Realm.Research.Knows(RealmTech.Gas), "");

        using var file = new StreamReader(typeof(RealmResearchTests).Assembly.GetManifestResourceStream("ebenen-ohne-forschung.json")!);
        Old(check, "ebenen-ohne-forschung.json", file.ReadToEnd(), true);
        foreach (var (name, text) in StandTests.Late()) Old(check, name + ".json", text, false);
    }

    /// <summary>Ein Spielstand aus der Zeit vor der Forschung: Alles, was steht, muss weiter gehen, und danach kann man forschen.</summary>
    static void Old(Action<string, bool, string> check, string name, string text, bool must)
    {
        var w = SaveGame.Read(text); var r = w.Realm.Research;
        if (!must && !text.Contains("\"Realm\":{") || text.Contains("\"Research\":{\"Known\":[\"") && text.Contains("\"Layers\":[{\"Studied\"")) return; // keine Ebenen oder schon mit Forschung
        var bad = new List<string>();
        foreach (var b in w.Realm.Boards)
        {
            var l = b.Spec.Layer;
            foreach (var s in b.Stations) if (!b.IsUnlocked(s.Kind) || s.Level > b.LevelCap(s.Kind)) bad.Add($"{l} {s.Spec.Name} {s.Level}");
            if (b.Lines.Any(o => o.Level > b.LineCap)) bad.Add($"{l} Leitungen");
            foreach (var branch in Enum.GetValues<RealmBranch>())
            {
                var row = RealmTree.In(l, branch).Select(t => r.Knows(t.Tech)).ToList();
                if (!row[0] || row.SkipWhile(k => k).Any(k => k)) bad.Add($"{l} {branch} mit Lücke");
            }
        }
        Seconds(w, 30);
        var back = SaveGame.Read(SaveGame.Write(w));
        check($"Alter Spielstand {name} lädt und geht weiter", bad.Count == 0 && back.Checksum() == w.Checksum(), bad.Count > 0 ? string.Join(", ", bad.Distinct().Take(6)) : string.Join(", ", w.Realm.Boards.Select(b => $"{b.Spec.Name} {RealmTree.In(b.Spec.Layer).Count(t => r.Knows(t.Tech))} Stufen")));
    }

    static void Nonsense(Action<string, bool, string> check)
    {
        var w = At(Layer.Continent); var r = w.Realm.Research; r.Give(Layer.Continent, 100, 10);
        string before = Look(w.Realm[Layer.Continent]!); ulong sum = w.Checksum(); int done = 0;
        foreach (int a in new[] { int.MinValue, -1, 0, 7, 16, 47, 48, 255, 256, 272, int.MaxValue })
            foreach (int b in new[] { int.MinValue, -1, 0, 1, 2, 256, int.MaxValue })
                foreach (int c in new[] { int.MinValue, -1, 0, 1, 2, 3, 7, 1000, int.MaxValue })
                    if (!(b == 1 && a is 0 or 1 or 2)) done += w.Do(CommandType.BoardResearch, a, b, c: c);
        check("Unsinnige Befehle ändern nichts", done == 0 && Look(w.Realm[Layer.Continent]!) == before && w.Checksum() == sum, $"{done} angenommen");
        check("Forschung der falschen Ebene geht nicht", !Do(w, RealmTech.Oil, Layer.Country) && !Do(w, RealmTech.Oil, Layer.Planet), "");
    }
}
