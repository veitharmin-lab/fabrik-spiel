namespace Fabrik.Sim;

/// <summary>Was bringt ein Vertrag? Die Rechnung auf den Kopien, die Messwerte je Vertrag und wie es gerade um ihn steht.</summary>
static class DealTwinTests
{
    /// <summary>Zwei Städte in einem Netz, zwei Kraftwerke mit eigenen Minen. Stadt 2 bietet einen Vertrag an, und er passt.</summary>
    static World Yard(int mines = 24, EntityKind kind = EntityKind.Plant2)
    {
        var w = DealYards.Land(DealYards.Town(150, 16, 60_000), DealYards.Town(150, 56, 60_000));
        foreach (int y in new[] { 20, 60 })
        {
            DealYards.Line(w, 10, y, Dir.East, 40); DealYards.Mines(w, 10, y, mines); DealYards.Plant(w, 50, y - 1, kind); WindTests.Wire(w, 50 + World.SizeOf(kind), y, 149, y);
        }
        WindTests.Wire(w, 100, 20, 100, 60);
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 61 / 100);
        for (int i = 0; i < 20 * 20; i++) w.Step();
        return w;
    }
    /// <summary>Ab jetzt kommt keine Kohle mehr nach, nur der Bunker reicht noch eine Weile.</summary>
    static void Cut(World w) { foreach (var m in w.Miners.ToList()) w.Remove(m.X, m.Y); }
    static void Go(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }

    public static void Run(Action<string, bool, string> check, string? stands = null)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        Predicts(Check); Accounts(Check); Fair(Check); Measures(Check); Stands(Check); Travels(Check);
        Templates(Check, stands ?? Path.Combine(SetupTests.Root, "tests/spielstaende/labor"));
    }

    static string Show(TwinResult? r) => r == null ? "nichts" : $"{r.Case}, nach {r.Seconds} s: mit {r.End.With} $, ohne {r.End.Without} $, zusätzlich {r.End.Gain} $ = Strom {r.End.Paid} + Bonus {r.End.Bonus} - Strafe {r.End.Fines} + Netz {r.End.Net} + Häuser {r.End.Homes} + sonst {r.End.Rest}, Ausfall bei {r.FailsAt} s, Häuser im Schnitt {r.HomesKw} statt {r.HomesKwWithout} kW, Städte {r.GrowthKw} kW größer";

    /// <summary>Die Rechnung sagt auf den Dollar voraus, was im Spiel passiert, wenn niemand etwas baut, und sie ändert nichts am Spiel.</summary>
    static void Predicts(Action<string, bool, string> check)
    {
        foreach (bool cut in new[] { false, true })
        {
            var w = Yard(); if (cut) { check("Unterschreiben", w.Do(CommandType.SignContract, 1) == 1, $"{w.Cities[1].Offer}"); Cut(w); Go(w, 20); }
            ulong sum = w.Checksum(); string copy = DealTwin.Copy(w); var kind = cut ? TwinCase.Runs : TwinCase.Offer;
            check($"Die Kopie ist die ganze Welt ({kind})", SaveGame.Read(copy).Checksum() == sum && w.Checksum() == sum && DealTwin.CaseOf(w.Cities[1]) == kind, $"{copy.Length / 1024} KB, {w.Cities[1].Offer}");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var r = DealTwin.Run(copy, 1, kind);
            check("Die Rechnung ändert das Spiel nicht", r != null && w.Checksum() == sum, $"{clock.ElapsedMilliseconds} ms, {Show(r)}");
            if (r == null) continue;

            World with = SaveGame.Read(copy);
            if (!cut) with.Step();
            check("Derselbe Vertrag wie im Spiel", (cut || with.Do(CommandType.SignContract, 1) == 1) && with.Cities[1].Contract is { } c && (c.Kw, c.Price) == (r.Kw, r.Price), "");
            int wrong = 0, fails = -1, less = 0;
            for (int s = 0; s <= r.Seconds; s++)
            {
                if (r.Points[s].With != with.Money) wrong++;
                if (r.Delivered[s] != with.Cities[1].Contract!.SuppliedKw) less++;
                if (fails < 0 && with.Cities[1].Contract!.Lacking) fails = s;
                Go(with, World.TicksPerSecond);
            }
            check("Der Kontostand mit Vertrag stimmt in jeder Sekunde mit dem Spiel überein", wrong == 0, $"{wrong} von {r.Seconds + 1} falsch");
            check("Und die gelieferte Leistung", less == 0 && r.Delivered.Count == r.Points.Count && r.Delivered.Any(k => k < r.Kw) == cut, $"{less} falsch");
            check("Und der Zeitpunkt des ersten Ausfalls auch", fails == r.FailsAt && cut == fails > 0, $"{fails}, {r.FailsAt}");
            if (cut) continue;
            var without = SaveGame.Read(copy); wrong = 0; without.Step();
            for (int s = 0; s <= r.Seconds; s++) { if (r.Points[s].Without != without.Money) wrong++; Go(without, World.TicksPerSecond); }
            check("Der Kontostand ohne Vertrag auch", wrong == 0, $"{wrong} von {r.Seconds + 1} falsch");
        }

        var none = Yard(0);
        check("Ohne Strom gibt es nichts zu vergleichen", DealTwin.CaseOf(none.Cities[1]) == null && DealTwin.Run(DealTwin.Copy(none), 1, TwinCase.Offer, 10) == null && DealTwin.Run(DealTwin.Copy(none), 1, TwinCase.Runs, 10) == null && DealTwin.Run(DealTwin.Copy(none), 99, TwinCase.Offer, 10) == null, "");
        using var stop = new CancellationTokenSource(); stop.Cancel();
        bool stopped = false; try { DealTwin.Run(DealTwin.Copy(Yard()), 1, TwinCase.Offer, 10, stop.Token); } catch (OperationCanceledException) { stopped = true; }
        check("Sie lässt sich abbrechen", stopped, "");
    }

    /// <summary>Strom, Bonus und Strafe stehen je genau einmal in der Rechnung.</summary>
    static void Accounts(Action<string, bool, string> check)
    {
        var w = Yard();
        var r = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.Offer, 60)!;
        long minute = World.IncomeAt(r.Kw, r.Price);
        check("Eine Minute Vertrag zahlt den vereinbarten Preis", Math.Abs(r.End.Paid - minute) <= 1 && r.End is { Bonus: 0, Fines: 0 } && r.FailsAt == -1, $"{minute} $, {Show(r)}");
        check("Die Teile ergeben zusammen den Unterschied", r.Points.All(p => p.Gain == p.Paid + p.Bonus - p.Fines + p.Net + p.Homes + p.Rest) && r.Points[0].Gain == 0, "");
        check("Ein Vertrag bringt weniger zusätzlich, als er zahlt: Ein Teil des Stroms wäre auch so verkauft worden", r.End.Gain < r.End.Paid && r.End.Net < 0, "");

        w.Do(CommandType.SignContract, 1); Go(w, World.DayTicks - 200);
        var runs = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.Runs, 20)!;
        var deal = w.Cities[1].Contract!;
        check("Kurz vor dem Tagesende steckt genau ein Bonus darin", runs.End.Bonus == deal.Bonus && runs.Points.Count(p => p.Bonus == 0) is 10 or 11 && runs.End.Fines == 0, Show(runs));
        long extra = deal.Extra; Go(w, 400);
        check("Bonus je Stadt und insgesamt gleich gezählt", w.Cities[1].DealBonus == w.ContractBonus && deal.Extra - extra == w.ContractBonus && w.ContractBonus > 0 && Math.Abs(w.Cities[1].DealPaid + w.Cities[1].DealBonus - w.ContractIncome) <= 1, $"{w.Cities[1].DealPaid} + {w.Cities[1].DealBonus} = {w.ContractIncome}");

        // Erweitern: nur der Unterschied zum jetzigen Vertrag zählt
        for (int i = 0; i < 3; i++) { w.TryBuy(Upgrade.MinerSpeed); w.TryBuy(Upgrade.Plant2); }
        Go(w, 2400); deal = w.Cities[1].Contract!;
        bool can = DealTwin.CaseOf(w.Cities[1], more: true) == TwinCase.More && DealTwin.CaseOf(w.Cities[1]) == TwinCase.Runs;
        check("Nach einem guten Tag will sie mehr", can, $"{w.Cities[1].Offer}");
        if (can)
        {
            var more = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.More, 60)!; var offer = w.Cities[1].Offer!.Value;
            check("Die Erweiterung zahlt nur den Unterschied", Math.Abs(more.End.Paid - World.IncomeAt(offer.Kw, offer.Price) + World.IncomeAt(deal.Kw, deal.Price)) <= 2 && more.Kw == offer.Kw, Show(more));
        }

        // Ausfall: Strafe genau einmal
        foreach (var p in w.Plants) p.Coal = p.Dust = 0;
        Cut(w); foreach (var b in w.Belts.ToList()) w.Remove(b.X, b.Y); Go(w, 20);
        var bad = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.Runs, 70)!;
        check("Im Ausfall stehen beide Strafen darin, abzüglich der einen, die eine Kündigung in der Schonfrist auch kostet, und wann er beginnt", bad.Points.Min(p => p.Fines) == -deal.Fine && bad.End.Fines == deal.Fine && bad.FailsAt is > 0 and < 10 && bad.ShortKw > 0, Show(bad));
    }

    /// <summary>Was sonst noch Geld bewegt, darf nicht wie eine Folge des Vertrags aussehen.</summary>
    static void Fair(Action<string, bool, string> check)
    {
        // Ein Bauplan wartet auf Geld: Nur mit Vertrag käme in dieser Zeit genug zusammen, und die Gehilfen bauten los
        var w = Yard(); var plain = DealTwin.Run(DealTwin.Copy(w), 1, TwinCase.Offer, 300)!;
        w.HireForTest(2); (w.Player.X, w.Player.Y) = (20, 40); w.Money = w.CostOf(EntityKind.Plant2) - (plain.End.With - plain.Points[0].With) + 50;
        w = World.FromData(w.ToData(true) with { Orders = [.. Enumerable.Range(0, 4).Select(i => new SaveGame.OrderData(OrderType.Build, EntityKind.Plant2, 10 + 8 * i, 38, Dir.East, 1, true))] }); w.Step();
        string copy = DealTwin.Copy(w); var planned = DealTwin.Run(copy, 1, TwinCase.Offer, 300)!;
        check("Ein Bauplan, der auf Geld wartet, verfälscht den Vergleich nicht", w.Orders.Count(o => o.Unpaid) == 4 && planned.End.Gain == plain.End.Gain && planned.End.Rest == 0, $"{Show(plain)}; mit Bauplan {Show(planned)}");

        // Nach der Abschlussaufgabe geht übriger Strom ins Land. Nimmt ihn ein Vertrag, fehlt er dort
        var far = ExportTests.Mined(10); Go(far, 7200); far.Money = 1_000_000_000; far.Do(CommandType.RealmOpen, 0); far.Do(CommandType.Trade, 0);
        var board = far.Realm[Layer.Country]!; var home = board.Places[0];
        foreach (var p in board.Places.Skip(1).OrderBy(p => board.Map.Distance(home.Cell, p.Cell))) if (ExportTests.Road(far, board, home.Cell, p.Cell)) break;
        Go(far, 2400);
        int at = far.Cities.ToList().FindIndex(c => DealTwin.CaseOf(c) == TwinCase.Offer);
        var nation = at < 0 ? null : DealTwin.Run(DealTwin.Copy(far), at, TwinCase.Offer, 300);
        check("Was das Land weniger zahlt, steht beim übrigen Strom und nicht bei anderen Verträgen", nation is { End: { Net: < -20, Rest: 0 } }, $"Stadt {at}, {far.ExportKw} kW ins Land, {Show(nation)}");
        var last = far.History.Spans(0)[^1]; string[] takers = ["staedte", "fabrik", "labore", "verlust", "laden", "land"]; // übriger Strom kommt obendrauf
        long all = takers.Sum(t => far.History.Value("strom." + t, last));
        check("Der Strom ins Land hat eine eigene Kurve, und alle Abnehmer zusammen sind genau der verteilte Strom", far.ExportKw > 0 && far.History.Value("strom.land", last) == far.ExportKw && Math.Abs(all - far.PlantsKw) < 20, $"{all} von {far.PlantsKw} kW");
    }

    /// <summary>Verläufe je Vertrag. Was nicht gemessen ist, gilt nicht als null.</summary>
    static void Measures(Action<string, bool, string> check)
    {
        var w = Yard(); long start = w.Tick / World.TicksPerSecond; w.Do(CommandType.SignContract, 1); Go(w, 130 * 20);
        var h = w.History; var c = w.Cities[1]; var spans = h.Spans(0);
        check("Zugesagt und geliefert je Stadt", h.Value("stadt2.zugesagt", spans[^1]) == c.Contract!.Kw && h.Value("stadt2.geliefert", spans[^1]) == c.Contract.Kw && h.Value("strom.zugesagt", spans[^1]) == c.Contract.Kw && h.Value("stadt1.zugesagt", spans[^1]) == 0, $"{c.Contract.Kw} kW");
        long all = spans.Sum(s => h.Value("geld.vertraege", s));
        check("Vertragsgeld geht auf", spans.Sum(s => h.Value("stadt2.vertragsgeld", s)) == c.DealPaid && c.DealPaid > 0 && Math.Abs(all - c.DealPaid) <= 1, $"{c.DealPaid} $");
        check("Alles ist gemessen", spans.All(s => h.All.All(x => h.Knows(x.Type.Id, s))), "");
        long before = h.Value("stufe.minen", spans[^1]); bool bought = w.TryBuy(Upgrade.MinerSpeed); Go(w, 40); spans = h.Spans(0);
        check("Ein gekauftes Upgrade steht im Verlauf", bought && h.Value("stufe.minen", spans[^1]) == before + 1 && h.Value("stufe.minen", spans[^3]) == before, "");

        var last = h.LastUpgrade();
        check("Wann es gekauft wurde, lässt sich ablesen", last is { What: Upgrade.MinerSpeed } u && u.Level == before + 1 && h.Bought(spans).Count == 1 && h.Bought(spans)[0] == u && Yard().History.LastUpgrade() == null, $"{last}");
        var (front, back) = h.Around(last!.Value.At, 20);
        check("Davor und danach getrennt, ohne Lücke dazwischen", front.Count == 20 && front[^1].To == last.Value.At && back[0].From == last.Value.At && back.Count is > 0 and < 20 && h.Value("stufe.minen", front[^1]) == before && h.Value("stufe.minen", back[0]) == before + 1, $"{front.Count} vorher, {back.Count} nachher");

        // Lange her: Dann ist der Kauf nur noch auf die Minute genau bekannt, und diese Minute gehört zu keiner Seite
        var late = SaveGame.Read(SaveGame.Write(w)); Go(late, 70 * 60 * 20);
        var kept = late.History.LastUpgrade()!.Value; var (a, z) = late.History.Around(kept.At, 60);
        check("Nach einer Stunde zählt die Minute des Kaufs nicht mehr mit", a.Count > 0 && z.Count > 0 && a[^1].To <= last.Value.At && z[0].From > last.Value.At && late.History.Value("stufe.minen", a[^1]) == before && late.History.Value("stufe.minen", z[0]) == before + 1, $"gekauft {last.Value.At}, vorher bis {a[^1].To}, nachher ab {z[0].From}");

        // Ein Spielstand von vorher kennt die neuen Kurven und Zähler nicht
        var old = w.ToData(true);
        check("Ohne Lücken steht nichts davon im Spielstand", old.History is { From: null, Away: null }, "");
        var ids = old.History!.Ids.Select(i => i is "stadt2.geliefert" or "stadt2.zugesagt" or "strom.vertraege" or "stufe.minen" ? "gab.es.nicht." + i : i).ToArray();
        var deals = old.Cities!.Select(x => x with { Deal = x.Deal == null ? null : x.Deal with { Money = null } }).ToArray();
        var early = World.FromData(old with { History = old.History with { Ids = ids }, Cities = deals });
        long then = early.History.Seconds; Go(early, 25 * 20);
        var eh = early.History; var es = eh.Spans(0);
        check("Alter Spielstand: vorher unbekannt, ab jetzt gemessen", es.All(s => eh.Knows("stadt2.geliefert", s) == s.From >= then) && es.Count(s => eh.Knows("stadt2.geliefert", s)) == 25 && es.All(s => eh.Knows("stadt2.bekommt", s)), "");
        check("Und die Mittel zählen nur, was gemessen ist", eh.Spans(0, 1).Where(s => s.Level == 1 && s.To > then).All(s => eh.Value("stadt2.geliefert", s) == early.Cities[1].Contract!.Kw), "");
        check("Seine Zähler fangen bei null an", early.Cities[1].DealPaid > 0 && early.Cities[1].DealPaid < World.IncomeAt(c.Contract.Kw, c.Contract.Price), $"{early.Cities[1].DealPaid} $");
        var again = SaveGame.Read(SaveGame.Write(early));
        check("Die Lücke übersteht das Speichern", es.All(s => again.History.Knows("stadt2.geliefert", s) == eh.Knows("stadt2.geliefert", s)) && SaveGame.Write(again) == SaveGame.Write(early), "");
        check("Der Prüfwert kennt die Zähler nicht", World.FromData(w.ToData(true) with { Cities = deals }).Checksum() == w.Checksum(), "");
    }

    /// <summary>Der Zustand, den die Liste zeigt, und die Uhr bis zur nächsten Strafe.</summary>
    static void Stands(Action<string, bool, string> check)
    {
        var w = Yard(0); var c = w.Cities[1];
        check("Angebot mit zu wenig Strom", w.StandOf(c) == DealStand.TooMuch && w.StandOf(w.Cities[0]) == DealStand.None, $"{w.StandOf(c)} {c.Offer}");
        foreach (var k in w.Cables.ToList()) w.Remove(k.X, k.Y); Go(w, 2);
        check("Angebot ohne Kabel", w.StandOf(c) == DealStand.NoCable, $"{w.StandOf(c)}");
        w = Yard(); c = w.Cities[1];
        check("Angebot, das passt", w.StandOf(c) == DealStand.Ready, $"{w.StandOf(c)}");
        w.Do(CommandType.SignContract, 1); w.Step();
        check("Läuft", w.StandOf(c) == DealStand.Runs, "");
        Cut(w); foreach (var b in w.Belts.ToList()) w.Remove(b.X, b.Y); foreach (var p in w.Plants) p.Coal = p.Dust = 0;
        int guard = 0; while (w.StandOf(c) == DealStand.Runs && guard++ < 20_000) w.Step();
        check("Erst die Schonfrist", w.StandOf(c) == DealStand.Slips && World.TicksToFine(c.Contract!) == ContractRules.GraceTicks - 1, $"{World.TicksToFine(c.Contract!)}");
        int wrong = 0, paid = 0;
        for (int i = 0; i < 3000; i++)
        {
            int left = World.TicksToFine(c.Contract!); long fines = c.DealFines, next = w.NextFine(c.Contract!);
            w.Step();
            bool now = c.DealFines > fines;
            if (now != (left == 1) || now && c.DealFines - fines != next) wrong++;
            if (now) paid++;
        }
        check("Die Uhr bis zur Strafe stimmt auf den Tick, der Betrag auf den Dollar", wrong == 0 && paid == 3 && w.StandOf(c) == DealStand.Fails && c.DealFines == w.Fines, $"{paid} Strafen, {wrong} falsch");
        foreach (var p in w.Plants) { p.Endless = true; p.Coal = p.Spec.Capacity; }
        guard = 0; while (w.StandOf(c) != DealStand.Recovers && guard++ < 2000) w.Step();
        int ticks = World.TicksToSteady(c.Contract!), took = 0; while (w.StandOf(c) == DealStand.Recovers && took < 1000) { w.Step(); took++; }
        check("Und wieder sicher nach fünf Sekunden", w.StandOf(c) == DealStand.Runs && took == ticks && ticks is > 90 and <= 100, $"{took} von {ticks}");
        w.Do(CommandType.CancelContract, 1);
        check("Nach der Kündigung wartet sie", w.StandOf(c) == DealStand.Waiting, $"{w.StandOf(c)}");
    }

    /// <summary>Wer in einer anderen Region war, hat hier nichts gemessen.</summary>
    static void Travels(Action<string, bool, string> check)
    {
        var far = Yard();
        var here = new World(MapGenerator.Generate(2, Biomes.Meadow));
        here.History.Follow(far.History);
        var spans = here.History.Spans(0);
        check("Eine neue Region kennt ihre Städte von vorher nicht, das Geld der Firma schon", spans.Count > 0 && spans.All(s => !here.History.Knows("stadt1.geliefert", s) && here.History.Knows("geld.stand", s)), "");
        Go(here, 20 * 5);
        check("Ab der Ankunft schon", here.History.Spans(0).Count(s => here.History.Knows("stadt1.geliefert", s)) == 5, "");
        var again = SaveGame.Read(SaveGame.Write(here));
        check("Auch das steht im Spielstand", here.History.Spans(0).All(s => again.History.Knows("stadt1.geliefert", s) == here.History.Knows("stadt1.geliefert", s)), "");
    }

    /// <summary>Die vier Stände aus dem Testlabor: A ohne Vertrag, B mit, C im Ausfall, D kurz vor dem Bonus. Die Zahlen sind im Paket von Hand nachgemessen.</summary>
    static void Templates(Action<string, bool, string> check, string folder)
    {
        string? a = Find("frei"), b = Find("gebunden"), c = Find("bruch"), d = Find("bonus");
        string? Find(string word) => Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json").Where(f => Path.GetFileNameWithoutExtension(f).EndsWith(word)).Order().FirstOrDefault() : null;
        if (a == null || b == null || c == null || d == null) { Console.WriteLine($"ausgelassen: Die Stände A bis D liegen nicht in {folder}"); return; }
        TwinResult? Go(string file, out World w, int seconds = 60)
        {
            var x = w = SaveGame.Read(File.ReadAllText(file)); w.Step();
            var all = Enumerable.Range(0, x.Cities.Count);
            int city = all.FirstOrDefault(i => x.Cities[i].Contract != null, all.FirstOrDefault(i => x.Cities[i].Offer is { Fits: true }));
            return DealTwin.CaseOf(w.Cities[city]) is { } k ? DealTwin.Run(DealTwin.Copy(w), city, k, seconds) : null;
        }
        var ra = Go(a, out _); check("Stand A: das Angebot annehmen", ra is { Case: TwinCase.Offer } && Math.Abs(ra.End.Gain - 246) <= 2 && ra.End.Paid == 296, Show(ra));
        // Warum den Häusern später Strom fehlt, obwohl jetzt viel frei ist, steht im Blatt: Kraftwerken im Netz der Stadt geht an diesem Tag die Kohle aus
        World now = SaveGame.Read(File.ReadAllText(a)); now.Step(); string copy = DealTwin.Copy(now); int town = Enumerable.Range(0, now.Cities.Count).First(i => now.Cities[i].Offer is { Fits: true }), most = now.NetOf(town).Kw;
        var day = DealTwin.Run(copy, town, TwinCase.Offer)!; World real = SaveGame.Read(copy); real.Step(); real.TrySign(town); var could = new List<int> { most }; for (int i = 1; i <= World.DayTicks; i++) { real.Step(); if (i % World.TicksPerSecond == 0) could.Add(real.NetOf(town).Kw); } int at = could.FindIndex(kw => kw <= (most + could[^1]) / 2);
        check("Stand A: Was im Netz der Stadt möglich ist, stimmt am Anfang und am Ende mit dem Spiel überein", day.FailsAt == -1 && day.StartKw == most && day.EndKw == could[^1] && (day.CoalAt == -1 || day.CoalAt == at), $"jetzt {most}, nach {day.CoalAt} s weniger, wirklich nach {at} s, am Ende {day.EndKw}, wirklich {could[^1]} kW, möglich überhaupt {now.PossibleKw} und {real.PossibleKw} kW");
        var rb = Go(b, out _); check("Stand B: der laufende Vertrag bringt dasselbe", rb is { Case: TwinCase.Runs } && Math.Abs(rb.End.Gain - 246) <= 2, Show(rb));
        var rc = Go(c, out _, 70); // die erste Strafe kostet hier auch das Kündigen, die zweite kommt nach 65 s
        check("Stand C: Er fällt aus und kostet Strafe", rc is { Case: TwinCase.Runs, FailsAt: >= 0, End.Fines: > 0 } && rc.End.Gain < 0, Show(rc));
        var rd = Go(d, out _); check("Stand D: Der Bonus kommt in dieser Minute", rd is { Case: TwinCase.Runs, FailsAt: -1, End.Bonus: > 0, CoalAt: -1 } && rd.End.Gain > 246, Show(rd));

        // Wer in der Schonfrist kündigt, zahlt die Strafe trotzdem. Der Vergleich mit „jetzt kündigen“ muss das wissen
        World slips = SaveGame.Read(File.ReadAllText(c)); slips.Step(); int lost = Enumerable.Range(0, slips.Cities.Count).First(i => slips.Cities[i].Contract != null);
        check("Stand C: Am Anfang läuft die Schonfrist", slips.StandOf(slips.Cities[lost]) == DealStand.Slips, $"{slips.StandOf(slips.Cities[lost])}");
        string before = DealTwin.Copy(slips); var compared = DealTwin.Run(before, lost, TwinCase.Runs)!; World ends = SaveGame.Read(before), stays = SaveGame.Read(before); long had = ends.Money; ends.TryCancel(lost); long fine = had - ends.Money;
        for (int i = 0; i < World.DayTicks; i++) { ends.Step(); stays.Step(); }
        check("Kündigen in der Schonfrist kostet im Vergleich dasselbe wie im Spiel", fine > 0 && compared.End.Without == ends.Money && compared.End.With == stays.Money, $"Strafe {fine} $, ohne ihn {compared.End.Without} $, wirklich gekündigt {ends.Money} $, Unterschied {compared.End.Gain} $");

        // Zwei Städte in getrennten Netzen: Der einen geht die Kohle aus, der Vertrag der anderen merkt davon nichts
        string apart = Path.Combine(folder, "angebot.json"); if (!File.Exists(apart)) { Console.WriteLine("ausgelassen: angebot.json fehlt"); return; }
        World two = SaveGame.Read(File.ReadAllText(apart)); two.Step(); int asks = Enumerable.Range(0, two.Cities.Count).First(i => two.Cities[i].Offer is { Fits: true }); var calm = DealTwin.Run(DealTwin.Copy(two), asks, TwinCase.Offer)!;
        check("Kohlemangel in einem anderen Netz steht nicht beim Vertrag", two.Cities.Any(o => o.Connected && !two.SameNet(o, two.Cities[asks])) && calm is { CoalAt: -1, FailsAt: -1 } && calm.StartKw < two.PossibleKw, $"im Netz {calm.StartKw} bis {calm.EndKw} kW, überhaupt {two.PossibleKw} kW, {Show(calm)}");
    }
}
