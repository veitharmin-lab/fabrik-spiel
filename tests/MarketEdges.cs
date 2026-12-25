using Fabrik.Sim;

/// <summary>Zweiter Teil von "konkurrenz": Stellen, an denen sich schon einmal ein Fehler versteckt hat. Jede Prüfung hier gehört zu einem davon.</summary>
static partial class MarketTests
{
    static readonly Action<Checker>[] Edges = [Earned, Cutting, Reloaded, Crowded, OwnRegion, Proof, ExamDay, Fighting, Rebuilt, Offers, NextLayer, Travelling, SmallThings, Twice, Shortcuts];

    static void Mind(World w, int points, int extra = 0, bool? loyal = null)
    {
        var s = w.Realm.Standing; var d = s.Save();
        s.Load(d with { Mind = Enumerable.Repeat(points * 1_000_000L, 12).ToArray(), Extra = Enumerable.Repeat(extra * 1_000_000L, 12).ToArray(), Loyal = loyal is { } l ? Enumerable.Repeat(l, 12).ToArray() : d.Loyal });
    }
    static void Share(World w, Place p, params (string Firm, int Permille)[] parts)
    {
        foreach (var r in w.Realm.Rivals.All) if (r.Shares[0] is { } s) s[p.Index] = parts.Where(q => q.Firm == r.Info.Id).Sum(q => q.Permille) * 1000;
    }
    static string Same(World a, World b, int seconds)
    {
        for (int i = 0; i <= seconds; i++)
        {
            string one = SaveGame.Write(a), two = SaveGame.Write(b);
            if (one != two) { int at = one.Zip(two).TakeWhile(c => c.First == c.Second).Count(); return $"nach {i} s: {one.Substring(Math.Max(0, at - 100), Math.Min(160, one.Length - Math.Max(0, at - 100)))} / {two.Substring(Math.Max(0, at - 20), 60)}"; }
            Seconds(a, 1); Seconds(b, 1);
        }
        return "";
    }

    /// <summary>Geld kauft Zugang, Treue nur, wer sie sich verdient.</summary>
    static void Earned(Checker Check)
    {
        var (w, _) = Land(connect: 2); var s = w.Realm.Standing;
        Mind(w, 30, 100, false); Seconds(w, 1);
        Check("Eine Kampagne hebt nie über den Zugang hinaus zur Treue", s.OpinionOf(Faction.Greens) == StandingRules.CampaignTop && !s.IsLoyal(Faction.Greens) && s.Loyalty(Faction.Greens) == 0, $"{s.OpinionOf(Faction.Greens)}");
        Mind(w, 38, 100, true); Seconds(w, 1);
        Check("Und sie hält auch niemanden treu, der es nicht mehr wäre", !s.IsLoyal(Faction.Greens) && s.IsOpen(Faction.Greens) && s.OpinionOf(Faction.Greens) >= 39);
        Mind(w, 50, 100, false); Seconds(w, 1);
        Check("Verdiente Treue gilt, die Kampagne legt nichts obendrauf", s.IsLoyal(Faction.Greens) && s.OpinionOf(Faction.Greens) is 49 or 50, $"{s.OpinionOf(Faction.Greens)}");
        int goal = s.Natural(Faction.Greens);
        Check("Die Meinung erreicht ihr Ziel ganz", goal is > -100 and < 100);
        var d = s.Save(); d.Mind[(int)Faction.Greens] = goal * 1_000_000L - 600; s.Load(d with { Extra = new long[12] }); Seconds(w, 1);
        Check("Auch das letzte Stück", Math.Abs(s.Save().Mind[(int)Faction.Greens] - s.Natural(Faction.Greens) * 1_000_000L) < 1 || s.Natural(Faction.Greens) != goal, $"{s.Save().Mind[(int)Faction.Greens]} von {goal}");
    }

    /// <summary>Wer im Stromausfall die Leitung kappt, kommt damit nicht davon.</summary>
    static void Cutting(Checker Check)
    {
        (int steady, int habit) Try(bool cut)
        {
            var (w, b) = Land(connect: 7); var p = b.Places[1];
            w.Do(CommandType.Trade, 0);
            Seconds(w, 15 * Minute);
            w.Realm.FactoryMw = 0;
            Seconds(w, 5);
            if (cut) for (int i = 1; i <= 7; i++) if (w.Do(CommandType.BoardCut, b.Places[0].Cell, b.Places[i].Cell) != 1) throw new Exception("kappen geht nicht");
            Seconds(w, 15 * Minute);
            return (w.Realm.Standing.Deeds[Reason.Steady], w.Realm.Rivals.HabitAt(Layer.Country, p.Index));
        }
        var (dark, gone) = (Try(false), Try(true));
        Check("Leitung kappen im Ausfall hilft beim Ansehen nicht", Math.Abs(gone.steady - dark.steady) <= 5 && gone.steady < 80, $"{dark.steady} dunkel, {gone.steady} gekappt");
        Check("Und die Leute gewöhnen sich genauso ab", gone.habit == dark.habit && gone.habit < 0, $"{dark.habit} und {gone.habit}");
        var (x, c) = Land(connect: 7);
        Seconds(x, 2);
        for (int i = 2; i <= 7; i++) x.Do(CommandType.BoardCut, c.Places[0].Cell, c.Places[i].Cell);
        Seconds(x, 60 * Minute);
        Check("Irgendwann ist es vergessen", c.Places.Skip(2).All(p => !x.Realm.Rivals.Remembers(c, p)) && x.Realm.Standing.Deeds[Reason.Steady] > 80, $"{x.Realm.Standing.Deeds[Reason.Steady]}");
    }

    static void Reloaded(Checker Check)
    {
        var (w, b) = Land(connect: 2);
        Seconds(w, 150 * Minute);
        var y = SaveGame.Read(SaveGame.Write(w)); var c = y.Realm[Layer.Country]!;
        Check("Nach dem Laden weiß man sofort, wo andere wachsen und ob es für die Prüfung reicht", b.Places.Any(p => p.Held) && !b.MarketReady && !c.MarketReady && b.Places.Select(p => p.Held).SequenceEqual(c.Places.Select(p => p.Held)));
        foreach (var p in c.Places) p.Size = Place.Full;
        Seconds(y, 2); c.MarketReady = true;
        Check("Die Prüfung schaut im letzten Augenblick selbst nach", c.Exam == ExamState.Ready && y.Do(CommandType.BoardExam, 0) == 0 && c.Exam == ExamState.Ready);
    }

    /// <summary>Kommt eine Firma an einen Ort, an dem du nichts hast, muss sie ihre ersten Kunden trotzdem irgendwoher bekommen.</summary>
    static void Crowded(Checker Check)
    {
        int entered = 0; string wrong = "";
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var (w, b) = Land(seed, connect: 0); var m = w.Realm.Rivals; Seconds(w, 11);
            string save = SaveGame.Write(w);
            foreach (var p in b.Places.Where(p => p.RivalPermille == 1000))
                foreach (var r in m.On(Layer.Country).Where(r => r.ShareAt(Layer.Country, p.Index) == 0))
                {
                    var x = SaveGame.Read(save); var f = x.Realm.Rivals.All[r.Index]; (f.Target, f.EnterAt) = (p.Index, 0);
                    int had = x.Realm.Rivals.NewsCount;
                    Seconds(x, 11);
                    if (x.Realm.Rivals.News.LastOrDefault(n => n.Firm == r.Index && n.Kind is NewsKind.Entered or NewsKind.StaysAway).Kind != NewsKind.Entered) continue;
                    entered++;
                    if (f.ShareAt(Layer.Country, p.Index) < RivalRules.FirstShare / 1000 - 7 || Wrong(x) != "") wrong += $"Seed {seed}, {r.Info.Name} in {p.Name}: {f.ShareAt(Layer.Country, p.Index)} {Wrong(x)}. ";
                }
        }
        Check("Auch an einem vollen Ort fängt eine neue Firma mit Kunden an", entered > 0 && wrong == "", $"{entered} Mal. {wrong}");
    }

    /// <summary>Wo man selbst eine Region baut, geben die anderen nur so viel ab, wie dort schon läuft.</summary>
    static void OwnRegion(Checker Check)
    {
        var (w, b) = Land(connect: 0); var m = w.Realm.Rivals; Seconds(w, 11);
        var p = b.Places.First(p => p.RivalPermille == 1000); var r = m.LeaderAt(b, p)!;
        p.Size = RivalRules.GrowthTop; Seconds(w, 11);
        (int yours, int theirs, int mw, long price) Now() => (m.YourPercent(b), m.PercentOf(r, b), m.MwOf(r, Layer.Country), m.PriceOf(r));
        var before = Now(); int town = p.DayMw;
        b.TakeOver(p); Seconds(w, 11);
        var after = Now();
        Check("Eine leere eigene Region nimmt niemandem etwas weg", r.ShareAt(Layer.Country, p.Index) == 1000 && m.YourShareAt(b, p) == 0 && after.yours == before.yours && Math.Abs(after.theirs - before.theirs) <= 1);
        Check("Und macht auch keine Firma billiger", after.mw >= before.mw && after.price >= before.price * 98 / 100, $"{before} {after}");
        var y = SaveGame.Read(SaveGame.Write(w)); var there = y.Realm[Layer.Country]!;
        Check("Das bleibt nach dem Laden so", y.Realm.Rivals.PriceOf(Firm(y, r.Info.Id)) == after.price && y.Realm.Rivals.YourPercent(there) == after.yours);
        p.Size = (int)(town / 2L * Place.Full / p.Site.GoalMw); Seconds(w, 11);
        Check("Versorgt sie halb so viel, wie der Ort braucht, gehört sie zur Hälfte dir", r.ShareAt(Layer.Country, p.Index) is >= 498 and <= 502 && m.YourShareAt(b, p) is >= 498 and <= 502 && m.YourPercent(b) > before.yours, $"{r.ShareAt(Layer.Country, p.Index)}");
        Check("Du musst sie dafür nicht mit Kabeln beliefern", p.RivalPermille == 0 && !m.HeldPlaces(b).Contains(p) && w.Do(CommandType.PlacePrice, p.Index, -1, c: 0) == 0);
        p.Size = Place.Full; Seconds(w, 11);
        var z = SaveGame.Read(SaveGame.Write(w)); var gone = z.Realm[Layer.Country]!.Places[p.Index];
        z.Realm[Layer.Country]!.Release(gone, z.Realm.Rivals.SizeBefore(gone)); Seconds(z, 2);
        Check("Reißt man dort wieder alles ab, ist der Ort so groß wie vorher", !gone.Own && gone.Size == RivalRules.GrowthTop, $"{gone.Size}");
        Check("Fertig ausgebaut ist die andere Firma weg und sagt das", r.ShareAt(Layer.Country, p.Index) == 0 && m.LeaderAt(b, p) == null && m.News.Any(n => n.Kind == NewsKind.Left && n.Firm == r.Index && n.Place == p.Index));
    }

    /// <summary>Leitungen allein reichen nicht, um eine Firma zu kaufen.</summary>
    static void Proof(Checker Check)
    {
        var (w, b) = Land(connect: 0); var m = w.Realm.Rivals; var r = Firm(w, "luftikus");
        foreach (var p in b.Places) { if (p.Own) continue; Share(w, p); Join(b, p); }
        Share(w, b.Places[^1], ("luftikus", 1000));
        w.Realm.FactoryMw = 0; w.Do(CommandType.Trade, 0); Seconds(w, 1);
        Check("Ohne Strom beeindrucken Leitungen niemanden", m.YourPercent(b) >= RivalRules.BuyFrom && m.WhyNotBuy(r) == DealLimit.Unproven && w.Do(CommandType.BuyRival, r.Index) == 0, $"{m.WhyNotBuy(r)}, {m.YourPercent(b)} %");
        w.Realm.FactoryMw = 400_000; Seconds(w, 3 * Minute);
        Check("Drei Minuten Strom auch noch nicht", m.WhyNotBuy(r) == DealLimit.Unproven, $"{m.WhyNotBuy(r)}");
        Seconds(w, 3 * Minute);
        Check("Nach fünf Minuten schon", m.WhyNotBuy(r) is not (DealLimit.Unproven or DealLimit.TooSmall), $"{m.WhyNotBuy(r)}");
    }

    static void ExamDay(Checker Check)
    {
        var (w, b) = Land(connect: 7); var m = w.Realm.Rivals;
        w.Realm.FactoryMw = 400_000;
        foreach (var q in b.Places) { if (!q.Own) { Share(w, q); if (!q.Connected) Join(b, q); } q.Size = Place.Full; }
        Seconds(w, 5);
        // Der letzte Ort: die Firma führt, der Rest kannte dich, aber die Leitung ist ab
        var p = b.Places[^1]; Share(w, p, ("luftikus", 920));
        w.Do(CommandType.BoardCut, b.Places[0].Cell, p.Cell); Seconds(w, 1);
        Check("Für die Prüfung reicht es", !p.Connected && w.Do(CommandType.BoardExam, 0) == 1, $"{m.AlliedPercent(b)} %");
        Check("Wo andere führen und dein Kabel fehlt, versorgen sie alle", p.RivalPermille == 1000 && Wrong(w) == "");
        Check("Während der Prüfung endet kein Bündnis", new[] { Firm(w, "luftikus") }.All(r => { r.State = RivalState.Partner; bool stays = m.WhyNotEnd(r) == DealLimit.Exam && w.Do(CommandType.Partner, r.Index, 0) == 0; r.State = RivalState.Active; return stays; }));
        for (int i = 0; i < 40 && b.Exam is ExamState.Coming or ExamState.Running; i++) Seconds(w, Minute);
        Check("Die Prüfung scheitert nicht an einem Ort, der dir gar nicht gehört", b.Exam == ExamState.Passed, $"{b.Exam}, {b.Broken?.Kind}");
        // Umgekehrt: Wer viele Kunden hat und kurz vor der Prüfung die Leitung kappt, ist sie nicht los
        var (x, c) = Land(connect: 7); x.Realm.FactoryMw = 400_000;
        foreach (var q in c.Places) { if (!q.Own) { Share(x, q); if (!q.Connected) Join(c, q); } q.Size = Place.Full; }
        Seconds(x, 5);
        p = c.Places[^1]; Share(x, p, ("luftikus", 510));
        x.Do(CommandType.BoardCut, c.Places[0].Cell, p.Cell); Seconds(x, 1);
        x.Do(CommandType.BoardExam, 0);
        Check("Deine eigenen Kunden nimmt dir niemand ab", p.RivalPermille < 600, $"{p.RivalPermille}, {c.Exam}");
        for (int i = 0; i < 40 && c.Exam is ExamState.Coming or ExamState.Running; i++) Seconds(x, Minute);
        Check("Und ohne Leitung scheitert man an ihnen", c.Exam == ExamState.Failed && c.ExamWorst == p, $"{c.Exam}, {c.ExamWorst?.Name}");
    }

    static void Fighting(Checker Check)
    {
        var (w, b) = Land(connect: 7); var m = w.Realm.Rivals;
        var r = m.On(Layer.Country).First(r => r.Info.Fight > 0); var p = b.Places[4];
        foreach (var q in b.Places) if (r.Shares[0]![q.Index] > 0) r.Shares[0]![q.Index] = 0;
        bool Told(NewsKind k) => m.News.Any(n => n.Kind == k && n.Firm == r.Index && n.Place == p.Index);
        void Hold(int yours) { Share(w, p, (r.Info.Id, 1000 - yours)); Seconds(w, 10); }
        r.Purse = 1L << 40; r.NextMove = long.MaxValue;
        Hold(240); Check("Mit wenigen Kunden bei dir bleibt sie ruhig", !r.FightsAt(p.Index));
        Hold(270); Check("Nimmst du ihr ein Viertel, kämpft sie", r.FightsAt(p.Index) && Told(NewsKind.Fight));
        Hold(225); Check("Ein kleines Hin und Her beendet das nicht", r.FightsAt(p.Index) && !Told(NewsKind.FightOver));
        Hold(170); Check("Holt sie deutlich auf, macht sie wieder normale Preise, und zwar nicht aus Geldnot", !r.FightsAt(p.Index) && Told(NewsKind.FightOver) && !Told(NewsKind.FightEnds));
        Hold(400); r.Purse = 1; Hold(400);
        Check("Ist die Kasse leer, sagt sie das", !r.FightsAt(p.Index) && Told(NewsKind.FightEnds) && r.Purse >= 0);
    }

    /// <summary>Speichern gleich nach dem Bauen, bevor die nächste Sekunde gerechnet ist.</summary>
    static void Rebuilt(Checker Check)
    {
        var (w, b) = Land(connect: 3); Seconds(w, 5 * Minute);
        // Der Markt rechnet alle zehn Sekunden. Gebaut wird kurz davor, da fiele eine alte Verdrahtung auf
        void Align() { while (w.Tick % (10 * World.TicksPerSecond) != 10 * World.TicksPerSecond - 9) w.Step(); }
        int joined = 0; string wrong = "";
        foreach (var to in b.Places.Where(p => !p.Connected).ToList())
        {
            Align();
            if (!b.Places.Where(p => p.Connected || p.IsHome).Any(from => w.Do(CommandType.BoardJoin, from.Cell, to.Cell) == 1)) continue;
            joined++;
            for (int i = 0; i < 3; i++) w.Step();
            if (!to.Connected) wrong += $"{to.Name} ist noch nicht verbunden. ";
            wrong += Same(w, SaveGame.Read(SaveGame.Write(w)), 25);
        }
        Check("Gleich nach dem Verbinden gespeichert, läuft es genauso weiter", joined > 0 && wrong == "", $"{joined} Leitungen. {wrong}");
        (w, b) = Land(connect: 3); Seconds(w, 5 * Minute); Align();
        bool cut = w.Do(CommandType.BoardCut, b.Places[0].Cell, b.Places[2].Cell) == 1 && !b.Places[2].Connected; w.Step();
        wrong = Same(w, SaveGame.Read(SaveGame.Write(w)), 25);
        Check("Gleich nach dem Kappen auch", cut && wrong == "", wrong);
        var z = SaveGame.Read(SaveGame.Write(w)); z.Realm[Layer.Country]!.Outlook(); z.Realm[Layer.Country]!.Outlook(60, true);
        string same = Same(w, z, 25);
        Check("In die Vorschau schauen ändert nichts am Spiel", same == "", same);
    }

    /// <summary>Der Preis im Angebot geht mit der Treue mit, auch wenn am Netz nichts passiert.</summary>
    static void Offers(Checker Check)
    {
        World? w = null; City? c = null;
        for (int i = 0; i < 1 && c == null; i++)
        {
            w = ExportTests.Mined(10); w.Money = 1_000_000;
            for (int n = 0; n < 40 && c == null; n++) { ExportTests.Go(w, 200); c = w.Cities.FirstOrDefault(c => c.Offer != null); }
        }
        if (c == null)
        {
            // Diese kleine Welt bietet gerade nichts an, dann eben von Hand
            c = w!.Cities[1]; c.Offered = true; c.Offer = new Offer(1000, w.LoyalPrice(c), 0, true, true);
        }
        int before = c.Offer!.Value.Price;
        w!.Cities[0].Trust = Math.Max(1, w.Cities[0].Trust); w.Step(); Seconds(w, 1);
        Mind(w, 60); Seconds(w, 1);
        Check("Mögen einen die Leute, steigt der Preis im Angebot sofort mit", c.Offer is { } o && o.Price == w.LoyalPrice(c) && o.Price > before, $"{before} auf {c.Offer?.Price}");
        var y = SaveGame.Read(SaveGame.Write(w)); int at = w.Cities.ToList().IndexOf(c); Seconds(w, 1); Seconds(y, 1);
        Check("Und nach dem Laden steht derselbe da", y.Cities[at].Offer?.Price == c.Offer?.Price, $"{y.Cities[at].Offer?.Price} und {c.Offer?.Price}");
    }

    /// <summary>Eine neue Ebene ist erst einmal leer. Was man unten aufgebaut hat, gilt trotzdem weiter.</summary>
    static void NextLayer(Checker Check)
    {
        var w = Rich(); var b = w.Realm[Layer.Country]!; var s = w.Realm.Standing;
        for (int c = 0, n = 0; c < b.Map.Count && n < 4; c++) if (w.Do(CommandType.BoardBuild, c, (int)StationKind.Coal) > 0) n++;
        Seconds(w, 30 * Minute);
        Reason[] kept = [Reason.Price, Reason.Dependent, Reason.Variety, Reason.Crowd, Reason.Sea, Reason.Orbit, Reason.Steady];
        var before = kept.Select(r => s.Deeds[r]).ToArray(); var minds = s.Present.Select(f => (f.Faction, s.OpinionOf(f.Faction))).ToArray();
        b.Exam = ExamState.Passed;
        Check("Der Kontinent geht auf", w.Do(CommandType.RealmOpen, 1) == 1);
        Seconds(w, 5);
        var after = kept.Select(r => s.Deeds[r]).ToArray();
        Check("Gleich danach gilt noch alles, was man im Land tut", before.Zip(after).All(x => Math.Abs(x.First - x.Second) <= 5) && before[0] > 90, string.Join(", ", kept.Zip(before, after).Select(x => $"{x.First} {x.Second}/{x.Third}")));
        Seconds(w, 5 * Minute);
        Check("Und niemand ändert deshalb plötzlich seine Meinung", minds.All(m => Math.Abs(s.OpinionOf(m.Faction) - m.Item2) <= 25), string.Join(", ", minds.Select(m => $"{m.Faction} {m.Item2}/{s.OpinionOf(m.Faction)}")));
    }

    /// <summary>Wohin die Figur reist, ändert nichts daran, womit die Firma ihr Geld verdient.</summary>
    static void Travelling(Checker Check)
    {
        var w = RegionTests.Open(); w.Money = 1_000_000_000; var b = w.Realm[Layer.Country]!;
        ExportTests.Road(w, b, b.Places[0].Cell, b.Places.Skip(1).MinBy(p => b.Map.Distance(b.Places[0].Cell, p.Cell))!.Cell); ExportTests.Go(w, 24_000);
        long Coal(World x) => x.Realm.Standing.Deeds.Worth[(int)PowerClass.Coal];
        if (!w.Realm.Standing.Known) { Check("Mit dem Land kennt man dich", false); return; }
        long before = Coal(w); int greens = w.Realm.Standing.OpinionOf(Faction.Greens);
        Check("Die Heimat verkauft auch ans Land", b.Places[0].TakenMw > 0, $"{b.Places[0].TakenMw} MW");
        var n = RegionTests.Travel(w, RegionTests.FreePlace(w)); Seconds(n, 2);
        long away = Coal(n);
        Check("Auf Reisen zählt die Kohle zu Hause weiter gleich viel", before > 0 && Math.Abs(away - before) * 100 <= before * 40, $"{before:N0} daheim, {away:N0} unterwegs");
        Check("Das Ansehen reist mit", Math.Abs(n.Realm.Standing.OpinionOf(Faction.Greens) - greens) <= 1 && n.Realm.Standing.Known);
        string same = Same(n, SaveGame.Read(SaveGame.Write(n)), 20);
        Check("Auch unterwegs gespeichert läuft es gleich weiter", same == "", same);
        var back = RegionTests.Travel(n, 0); Seconds(back, 2);
        Check("Wieder daheim ist alles wie vorher", Math.Abs(Coal(back) - before) * 100 <= before * 10, $"{Coal(back):N0}");
    }

    static void SmallThings(Checker Check)
    {
        var early = new World(16, 16, 1); early.Step();
        Check("Vor dem Land gibt es niemanden, bei dem man kaufen könnte", early.Do(CommandType.Trade, 0) == 0 && early.Realm.Rivals.Trades);
        Check("Wie allein man versorgt, sagt der Satz genau", new[] { 10, 40, 90 }.Select(p => Factions.TextOf(Reason.Alone, p)).Distinct().Count() == 3);
        var (w, b) = Land(connect: 1); var m = w.Realm.Rivals; var r = Firm(w, "luftikus");
        b.Exam = ExamState.Passed; w.Do(CommandType.RealmOpen, 1); Seconds(w, 1);
        Check("Man weiß, auf welcher Ebene mit einer Firma verhandelt wird", m.All.All(r => m.HighestOf(r) is { } l ? r.IsOn(l) && !Layers.All.Any(x => x.Layer > l && r.IsOn(x.Layer)) : r.State == RivalState.Waiting));
    }

    /// <summary>Auch beim zweiten Ausfall, wenn die Leute schon verärgert sind, hilft es nichts, sie abzuklemmen.</summary>
    static void Twice(Checker Check)
    {
        int Try(bool cut)
        {
            var (w, b) = Land(connect: 7);
            w.Do(CommandType.Trade, 0);
            Seconds(w, 5 * Minute); w.Realm.FactoryMw = 0; Seconds(w, 5 * Minute); w.Realm.FactoryMw = 60_000; Seconds(w, 5 * Minute);
            w.Realm.FactoryMw = b.Places[1].DemandMw * 11 / 10; Seconds(w, 5);
            if (cut) for (int i = 2; i <= 7; i++) w.Do(CommandType.BoardCut, b.Places[0].Cell, b.Places[i].Cell);
            Seconds(w, 15 * Minute);
            return w.Realm.Standing.Deeds[Reason.Steady];
        }
        var (dark, gone) = (Try(false), Try(true));
        Check("Beim zweiten Ausfall hilft Kappen auch nicht", gone <= dark + 25 && gone < 0, $"{dark} dunkel, {gone} gekappt");
        // Nach einem Ausfall ist man schnell wieder im Geschäft, auch wenn die Leute noch verärgert sind
        var (x, c) = Land(connect: 0); var m = x.Realm.Rivals; var r = Firm(x, "luftikus");
        foreach (var p in c.Places) { if (p.Own) continue; Share(x, p); Join(c, p); }
        Share(x, c.Places[^1], ("luftikus", 1000));
        x.Realm.FactoryMw = 0; x.Do(CommandType.Trade, 0); Seconds(x, 6 * Minute); x.Realm.FactoryMw = 400_000; Seconds(x, 5 * Minute + 20);
        Check("Fünf Minuten Licht reichen zum Kaufen, auch nach einem langen Ausfall", m.HabitAt(Layer.Country, 1) < 0 && m.WhyNotBuy(r) is not (DealLimit.Unproven or DealLimit.TooSmall or DealLimit.NotTwice), $"{m.WhyNotBuy(r)}, Gewohnheit {m.HabitAt(Layer.Country, 1)}");
    }

    static void Shortcuts(Checker Check)
    {
        // Verbünden und in derselben Sekunde antreten: Die Orte des Partners sind noch gar nicht fertig
        var (w, b) = Land(connect: 7); var m = w.Realm.Rivals; var r = Firm(w, "luftikus");
        w.Realm.FactoryMw = 400_000;
        foreach (var q in b.Places) { if (q.Own) continue; Share(w, q); if (!q.Connected) Join(b, q); q.Size = Place.Full; }
        foreach (var q in b.Places.TakeLast(5)) { Share(w, q, ("luftikus", 1000)); q.Size = RivalRules.GrowthTop; }
        Seconds(w, 3);
        Check("Vorher reicht es nicht", b.Exam == ExamState.Ready && !b.MarketReady && w.Do(CommandType.BoardExam, 0) == 0, $"{m.AlliedPercent(b)} %");
        r.Mood = 90_000;
        Check("Ein Bündnis macht aus halb fertigen Orten keine fertigen", w.Do(CommandType.Partner, r.Index, 1) == 1 && w.Do(CommandType.BoardExam, 0) == 0 && b.Exam == ExamState.Locked);

        // In der Prüfung darf man keinen Ort loswerden, indem man dort selbst baut
        var (x, c) = Land(connect: 7); x.Realm.FactoryMw = 400_000;
        foreach (var q in c.Places) { if (!q.Own) { Share(x, q); if (!q.Connected) Join(c, q); } q.Size = Place.Full; }
        Seconds(x, 5); int last = c.Places[^1].Index;
        x.Do(CommandType.BoardCut, c.Places[0].Cell, c.Places[last].Cell);
        bool before = x.Regions.CanFound(last); int started = x.Do(CommandType.BoardExam, 0);
        Check("In der Prüfung baut man nirgends neu", before && started == 1 && !x.Regions.CanFound(last) && x.Do(CommandType.Travel, last) == 0 && x.Successor == null);

        c.TakeOver(c.Places[last]); // war man schon dort und baut erst jetzt
        Check("Und wer es doch tut, muss die Prüfung neu anfangen", c.Exam == ExamState.Locked);

        // Ein angekündigter Besuch wartet die Prüfung ab. Ist sie bestanden, fällt er aus, und das steht in den Meldungen
        foreach (bool passed in new[] { true, false })
        {
            var (z, e) = Land(connect: 7); z.Realm.FactoryMw = 400_000; var h = Firm(z, "luftikus"); Seconds(z, 3);
            var goal = e.Places.First(q => !q.Own && h.ShareAt(Layer.Country, q.Index) == 0);
            (h.Target, h.EnterAt, e.Exam, e.ExamStart) = (goal.Index, z.Tick + 5 * World.TicksPerSecond, ExamState.Coming, e.Now + 1_000 * World.TicksPerSecond);
            Seconds(z, 60); bool waits = h.Target == goal.Index && h.ShareAt(Layer.Country, goal.Index) == 0;
            e.Exam = passed ? ExamState.Passed : ExamState.Failed;
            Seconds(z, 60); int away = z.Realm.Rivals.News.Count(n => n.Kind == NewsKind.StaysAway && n.Place == goal.Index), came = z.Realm.Rivals.News.Count(n => n.Kind == NewsKind.Entered && n.Place == goal.Index);
            Check(passed ? "Nach bestandener Prüfung wird der Besuch abgesagt" : "Nach verpatzter Prüfung kommt eine Antwort auf die Ankündigung", waits && h.Target < 0 && (passed ? (away, came) == (1, 0) : away + came == 1), $"wartet {waits}, abgesagt {away}, gekommen {came}");
        }

        // „Du musst doppelt so groß sein“ steht nur da, wenn es stimmt
        var (y, d) = Land(connect: 0); m = y.Realm.Rivals; r = Firm(y, "luftikus");
        foreach (var q in d.Places) if (!q.Own) Share(y, q);
        var order = d.Places.Where(q => !q.Own).ToList(); y.Realm.FactoryMw = 400_000;
        Share(y, order[^1], ("luftikus", 1000)); Share(y, order[^2], ("luftikus", 1000));
        foreach (var q in order) q.Size = Place.Full / 2;
        string seen = "";
        foreach (var q in order.Take(order.Count - 2))
        {
            Join(d, q); Seconds(y, 1); var no = m.WhyNotBuy(r); seen += $"{m.YourPercent(d)}/{m.PercentOf(r, d)} {no}, ";
            Check($"Mit {order.IndexOf(q) + 1} Orten passt die Begründung", no switch { DealLimit.NotTwice => m.YourPercent(d) < m.PercentOf(r, d) * RivalRules.BuyTimes, DealLimit.TooSmall => m.YourPercent(d) < RivalRules.BuyFrom, DealLimit.Unproven => m.YourPercent(d) >= RivalRules.BuyFrom, _ => true }, $"{m.YourPercent(d)}/{m.PercentOf(r, d)} {no}");
            Seconds(y, 2 * Minute);
        }
    }
}
