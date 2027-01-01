using Fabrik.Sim;

/// <summary>Was das nächste Level einer Stadt ändert (City.Ahead) und was eine Rechenstadt den Laboren bringt (CityPerks).</summary>
static class CityPerkTests
{
    static CityPlan Plan(string type, int goalMw, int price = 360) => new(2, CityTypes.Find(type)!, goalMw * 60, goalMw * 1000, 40, price);

    /// <summary>Wiese mit quadratischen Städten, an jeder so viele Kraftwerke 2. Labore sind frei.</summary>
    static World With(int plants, params CityPlan[] plans)
    {
        var w = new World(40 + plans.Length * 40, 60, 1, null, plans.Select((p, i) => City.Square(30 + i * 40, 25, p)).ToList()) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = true };
        while (w.LevelOf(Upgrade.CableCapacity) < 4) w.TryBuy(Upgrade.CableCapacity);
        foreach (var c in w.Cities)
            for (int i = 0; i < plants; i++) w.TryPlace(EntityKind.Plant2, i < 2 ? c.X - 4 : c.X + City.Cells, c.Y + 4 * (i % 2), i < 2 ? Dir.East : Dir.West);
        return w;
    }
    static void Run(World w, int ticks, bool fuel = true)
    {
        for (int i = 0; i < ticks; i++) { if (fuel) foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); }
    }
    static void Dark(World w) { foreach (var p in w.Plants) p.Coal = 0; Run(w, 30, fuel: false); }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Ahead(Check); Needs(Check); Labs(Check); Gifts(Check); Kept(Check);
    }

    /// <summary>Was vorher angekündigt war, muss beim Aufstieg auch kommen.</summary>
    static void Ahead(Action<string, bool, string> check)
    {
        foreach (var type in new[] { "kleinstadt", "wohnstadt", "industriestadt", "kurort", "rechenstadt" })
        {
            var plan = Plan(type, 100); var w = With(3, plan with { Type = plan.Type with { CleanAirRadius = 0 } }); var c = w.City;
            for (int i = 0; i < c.Type.CoalGramsPerMw / 1000 * 2 + (c.WantsCoal ? 40 : 0); i++) c.TryInsert(w, ItemType.Coal, Dir.East, 0, 0);
            Run(w, 20);
            if (c.Ahead is not { } said) { check($"Vorschau {type}", false, "keine"); continue; }
            int from = c.DayKw, level = c.Level; ulong sum = w.Checksum(); _ = c.Ahead; _ = c.LevelWith(50_000);
            bool quiet = sum == w.Checksum();
            static long Pays(City c) => World.IncomeAt(c.DayKw, c.Plan.DollarsPerMwh);
            long income = Pays(c); int guard = 0; w.TakeLevelUps();
            while (c.Level == level && guard++ < 200_000) { if (c.WantsCoal && c.Coal < 20) c.TryInsert(w, ItemType.Coal, Dir.East, 0, 0); Run(w, 1); }
            var ups = w.TakeLevelUps(); long paid = ups.Length > 0 ? ups[^1].Bonus : 0;
            int over = c.DayKw - said.AtKw, house = 2 * c.Plan.GoalKw / 100; // stehen im selben Augenblick zwei Häuser, ist es etwas mehr
            bool right = c.Level == said.Level && over >= 0 && over <= house && said.MoreKw == said.AtKw - from && paid >= said.Once && paid <= said.Once * 1.1 && Pays(c) - income - said.MorePerMinute is >= 0 and var extra && extra <= World.IncomeAt(house, c.Plan.DollarsPerMwh);
            check($"Vorschau {type}: Level, Strom, Zahlung und Mehreinnahmen kommen wie angekündigt, und Nachsehen ändert nichts", right && quiet && said.Need == LevelNeed.None, $"Level {c.Level}/{said.Level} {c.DayKw}/{said.AtKw} kW, {paid}/{said.Once} $, +{Pays(c) - income}/{said.MorePerMinute} $ pro Minute, {said.Need}, {guard} Ticks");
        }
        // Was das nächste Level bringt, darf nicht mit der Uhrzeit springen. Ein Kraftwerk reicht am Tag, am Abend nicht
        {
            var w = With(1, Plan("wohnstadt", 100)); var c = w.City; int steps = c.MaxSteps / 4;
            LevelAhead At(Func<bool> time) { while (!time()) Run(w, 20); c.SetSteps(steps); Run(w, 5); return c.Ahead!.Value; }
            var noon = At(() => c.LoadPercent == 100); bool bright = c.Lit; int got = c.SuppliedKw;
            var late = At(() => c.LoadPercent == c.Type.EveningPercent); bool dark = !c.Lit && c.ShortAtEvening; int evening = c.SuppliedKw;
            var night = At(() => c.LoadPercent < 100);
            check("Abends im Dunkeln verspricht das nächste Level dasselbe wie am Mittag", bright && dark && late.MoreKw == noon.MoreKw && late.MorePerMinute == noon.MorePerMinute && late.Once == noon.Once && night.MoreKw == noon.MoreKw, $"{noon.MoreKw} {late.MoreKw} {night.MoreKw} kW, {noon.MorePerMinute} {late.MorePerMinute} $, mittags {got} und abends {evening} von {c.EveningKw} kW");
            check("Am Abend zählt dazu, was heute schon fehlt", late.MoreEveningKw == (int)((long)late.AtKw * c.Type.EveningPercent / 100) - evening && late.MoreEveningKw > late.MoreKw, $"{late.MoreEveningKw} kW");
        }
        var done = With(3, Plan("wohnstadt", 100)); done.City.SetSteps(done.City.MaxSteps);
        check("Eine fertige Stadt hat kein nächstes Level", done.City.Ahead == null && done.City.LevelWith(int.MaxValue) == done.City.MaxLevel, "");
    }

    /// <summary>Der echte Grund, nicht immer „es fehlen MW“.</summary>
    static void Needs(Action<string, bool, string> check)
    {
        void Is(string name, City c, LevelNeed need, Func<LevelAhead, bool> also) { var a = c.Ahead!.Value; check(name, a.Need == need && also(a), $"{a.Need}, es fehlen {a.LacksKw} kW, {c.Limit}, frei {c.NetSpareKw}"); }

        var apart = With(0, Plan("kleinstadt", 100), Plan("wohnstadt", 100)); for (int i = 0; i < 2; i++) apart.TryPlace(EntityKind.Plant2, apart.Cities[0].X - 4, apart.Cities[0].Y + 4 * i, Dir.East); Run(apart, 20);
        Is("Ohne Kabel heißt es Kabel, und der freie Strom der anderen zählt schon mit", apart.Cities[1], LevelNeed.Cable, a => a.LacksKw == 0 && apart.Cities[1].NetSpareKw > a.AtKw);
        check("Mit dem freien Strom ist zu sehen, bis zu welchem Level er reicht", apart.Cities[1].LevelWith(apart.Cities[1].NetSpareKw) is > 1 and < 5, $"{apart.Cities[1].LevelWith(apart.Cities[1].NetSpareKw)}");
        var none = With(0, Plan("kleinstadt", 100)); Run(none, 20);
        Is("Ganz ohne Kraftwerk fehlen Kabel und Strom", none.City, LevelNeed.Cable, a => a.LacksKw == a.AtKw);

        var coal = With(2, Plan("industriestadt", 100)); coal.City.SetSteps(coal.City.MaxSteps / 4); Run(coal, 20);
        Is("Industriestadt ohne Kohle: Es fehlt Kohle, kein Strom", coal.City, LevelNeed.Coal, a => a.LacksKw == 0);
        check("Sie nennt auch, wie viel mehr Kohle das nächste Level will", coal.City.Ahead!.Value.MoreCoal is > 0 and var g && Math.Abs(g - coal.City.Ahead!.Value.MoreKw / 1000.0 * coal.City.Type.CoalGramsPerMw / 1000) < 1e-6, "");

        var spa = With(2, Plan("kurort", 100)); Run(spa, 20);
        Is("Kurort mit Schornstein daneben: Es ist die Luft, kein Strom", spa.City, LevelNeed.Air, a => a.LacksKw == 0);

        var full = With(1, Plan("wohnstadt", 200)); full.City.SetSteps(full.City.MaxSteps / 10); Run(full, 20); int until = 0;
        while (full.City.Ahead is { Need: LevelNeed.None } && until++ < 200_000) Run(full, 1);
        Is("Ist der Strom verteilt, steht da, wie viel noch her muss", full.City, LevelNeed.Power, a => a.LacksKw > 0 && a.LacksKw == full.City.LacksForLevelKw);

        Dark(full);
        Is("Im Dunkeln geht es um Licht", full.City, LevelNeed.Light, _ => !full.City.Lit);
    }

    /// <summary>Eine Rechenstadt neben einer Kleinstadt, ein Labor an der Kleinstadt.</summary>
    static (World w, Lab lab) Science(int level, int centres = 1)
    {
        var w = With(2, [Plan("kleinstadt", 60), .. Enumerable.Repeat(Plan("rechenstadt", 60), centres)]);
        foreach (var c in w.Cities) c.SetSteps(c.Type.Id == "rechenstadt" ? c.MaxSteps * (level - 1) / (c.MaxLevel - 1) + 1 : c.MaxSteps);
        w.Do(CommandType.SetLabs, (int)LabMode.First);
        var lab = ResearchTests.AddLab(w, w.Plants[0])!; Run(w, 40);
        return (w, lab);
    }

    static void Labs(Action<string, bool, string> check)
    {
        static long Made(World w) { long had = w.Points; Run(w, World.TicksPerSecond * 60); return w.Points - had; }
        var (w, lab) = Science(5); var city = w.Cities[1];
        check("Labor läuft voll, die Rechenstadt ist auf Level 5", lab.Power == 100 && city.Level == 5 && city.Lit, $"{lab.Power} % Level {city.Level}");
        long bare = Made(Without(Science(5).w)), with = Made(w);
        check("Level 5 heißt 20 % mehr Punkte, gemessen über eine Minute", w.LabPerkPercent == 20 && bare > 0 && Math.Abs(with * 100.0 / bare - 120) <= 100.0 / bare * 2 + 0.01, $"{bare} {with}");
        check("Auf Level 1 bringt sie noch nichts", Science(1).w.LabPerkPercent == 0, "");
        check("Zwei Rechenstädte zählen zusammen", Science(3, 2).w.LabPerkPercent == 20, $"{Science(3, 2).w.LabPerkPercent}");
        w.Learn(Tech.Instruments);
        check("Mit Messtechnik wird malgenommen, 20 % schneller bleiben 20 %", w.LabRate == 150 * 120, $"{w.LabRate}");
        check("Die Anzeige im Labor rechnet mit derselben Zahl", Math.Abs(w.LabPoints - 10 * 1.5 * 1.2) < 1e-9, $"{w.LabPoints}");

        long best = w.BestLabRate; foreach (var p in w.Plants) p.Coal = 0; w.Money = 0; Run(w, 60, fuel: false);
        check("Ist sie dunkel, ruht ihr Vorteil", !city.Lit && w.LabPerkPercent == 0 && w.LabRate == 150 * 100, $"{w.LabPerkPercent} %");
        check("Was die Region an einem Tag höchstens schafft, hängt nicht am Licht gerade eben", w.BestLabRate == best, $"{w.BestLabRate}");
        Run(w, 60);
        check("Mit Licht ist er sofort wieder da", city.Lit && w.LabPerkPercent == 20, $"{w.LabPerkPercent} %");

        var far = With(0, Plan("kleinstadt", 60), Plan("rechenstadt", 60)); far.Cities[1].SetSteps(far.Cities[1].MaxSteps); Run(far, 10);
        check("Ohne Kabel bringt sie nichts", far.LabPerkPercent == 0 && far.BestLabRate == 100 * 100, "");
    }
    static World Without(World w) { w.Perks = new(0, 0); return w; }

    static void Gifts(Action<string, bool, string> check)
    {
        // Kurz vor dem nächsten Level: so viele Proben kommen beim Aufstieg
        static (int got, int said, City c) Rise(Action<World>? first = null, Action<World>? each = null, string type = "rechenstadt", bool alone = false)
        {
            var w = alone ? With(3, Plan(type, 100)) : With(3, Plan("kleinstadt", 60), Plan(type, 100)); var c = w.Cities[^1]; c.SetSteps(c.MaxSteps / 4); first?.Invoke(w);
            int level = c.Level; var kind = ResearchTree.ProbeOf(c.Type); int before = 0, said = 0, guard = 0;
            while (c.Level == level && guard++ < 200_000) { each?.Invoke(w); before = w.ProbesOf(kind); said = w.ProbesForLevel(c); Run(w, 1); }
            return (w.ProbesOf(kind) - before, said, c);
        }
        var a = Rise();
        check("Beim Aufstieg kommen sofort fünf blaue Proben", a.got is 5 or 6 && a.said == 5 && a.c.GotProbes == 5, $"{a.got} {a.said}"); // 6, wenn in derselben Sekunde auch eine gewöhnliche voll wurde
        var b = Rise(each: w => w.GiveProbes(Probe.Blue, w.ProbeRoom(Probe.Blue) - 2));
        check("Ist das Lager fast voll, nur so viele, wie hineinpassen", b.got == 2 && b.c.GotProbes == 2 && b.said == 2, $"{b.got} {b.said}");
        var early = Rise(w => w.LabsFree = false, alone: true);
        check("Bevor es Labore gibt, kommen keine", early.c.GotProbes == 0 && early.got == 0, $"{early.got}");
        var other = Rise(type: "wohnstadt");
        check("Eine Wohnstadt verschenkt keine", other.said == 0 && other.c.GotProbes == 0, "");
    }

    static void Kept(Action<string, bool, string> check)
    {
        // Auf einer echten Karte, sonst lässt sich nichts speichern
        static World Real(int part)
        {
            var w = Enumerable.Range(1, 50).Select(i => ResearchTests.Fresh(i)).First(w => w.Cities[1].Type.Id == "rechenstadt");
            w.Cities[0].SetSteps(w.Cities[0].MaxSteps / 2); w.Cities[1].SetSteps(w.Cities[1].MaxSteps * part / 100);
            ResearchTests.Plants(w, 0, 3); ResearchTests.Plants(w, 1, 3); ResearchTests.AddLab(w, w.Plants[0]);
            return w;
        }
        var w = Real(25); Run(w, 20); int level = w.Cities[1].Level;
        string plain = SaveGame.Write(w);
        check("Gewöhnliche Werte stehen nicht im Spielstand", !plain.Contains("\"Perks\":["), "");
        w.Perks = new(10, 7); string json = SaveGame.Write(w); var again = SaveGame.Read(json); bool stays = SaveGame.Write(again) == json; Run(again, 1); // der erste Schritt verteilt den Strom
        check("Andere Werte für das Testlabor überstehen Speichern", again.Perks == new CityPerkRules(10, 7) && stays && again.LabPerkPercent == 10 * (level - 1) && level > 1, $"{again.Perks} {again.LabPerkPercent} %, Level {level}, {w.Plants.Count} Kraftwerke, {w.Cities[1].SuppliedKw} von {w.Cities[1].DemandKw} kW, {w.Cities[1].Limit}");
        // Mitten im Wachsen speichern und neu laden darf nichts ändern, auch nicht beim Aufstieg
        var run = Real(16);
        bool same = true; int first = run.Cities[1].Level, rounds = 0;
        while (rounds++ < 30 && run.Cities[1].Level < first + 1)
        {
            var copy = SaveGame.Read(SaveGame.Write(run));
            for (int i = 0; i < 500; i++) { Run(run, 1); Run(copy, 1); }
            same &= run.Checksum() == copy.Checksum() && run.ProbesOf(Probe.Blue) == copy.ProbesOf(Probe.Blue);
        }
        check("Gespeichert und weitergespielt ist gleich durchgespielt, auch über einen Aufstieg", same && run.Cities[1].Level > first, $"Level {run.Cities[1].Level} nach {rounds} Runden, {run.Cities[1].SuppliedKw} von {run.Cities[1].DemandKw} kW, {run.Cities[1].Limit}, Ziel {run.Cities[1].GoalKw}");
    }
}
