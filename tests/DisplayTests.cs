using Fabrik.Sim;

/// <summary>
/// Teil "anzeige": Rechnungen, die nur ein Fenster zeigt. Der Reiter Geld geht auf, das Ende kommt genau einmal, Hinweise in der Forschung stimmen.
/// "anzeige" [Ordner mit weiteren Spielständen].
/// </summary>
static class DisplayTests
{
    public static void Run(Action<string, bool, string> check, string? folder = null)
    {
        // Je Stand: gibt es dort Geld von den Landkarten?
        (string file, bool maps)[] files = [("fabrik", false), ("ebenen/wueste-2-land-mitte", true), ("planet-mitte", true), ("ebenen", true)];
        TestParts.Run(check, [.. files.Select(f => (Action<Checker>)(c => Played(c, f.file, StandTests.Text(f.file), f.maps))), Fresh, Resting, Ending, Elsewhere]);
        if (folder != null) foreach (string f in Directory.GetFiles(folder, "*.json").Order()) TestParts.Run(check, c => Played(c, Path.GetFileNameWithoutExtension(f), File.ReadAllText(f), null));
    }

    // ---- Reiter Geld ----

    /// <summary>Rechnet weiter und merkt sich zu jeder Spielsekunde den wirklichen Kontostand.</summary>
    static void Go(World w, int seconds, Dictionary<long, long> money)
    {
        for (int i = 0; i < seconds; i++)
        {
            do w.Step(); while (w.Tick % World.TicksPerSecond != 0);
            money[w.History.Seconds] = w.Money;
        }
    }

    /// <summary>Stimmen Zeile Kontostand und die Summe der übrigen Zeilen mit dem wirklichen Kontostand überein?</summary>
    static void Adds(Checker Check, string name, World w, int range, Dictionary<long, long> money)
    {
        var h = w.History; var spans = h.Spans(range == 0 ? h.Since : h.Seconds - range); var lines = h.MoneyLines(w, spans);
        long real = w.Money - money[spans[0].From], shown = h.MoneyChange(spans), sum = lines.Sum(l => l.InRange);
        Check($"{name}: {(range == 0 ? "Alles" : $"{range / 60} min")}, die Zeilen ergeben den Kontostand", shown == real && sum == real, $"wirklich {real:N0}, Zeile {shown:N0}, Summe {sum:N0} = {string.Join(" ", lines.Where(l => l.InRange != 0).Select(l => $"{l.Id[5..]} {l.InRange:N0}"))}");
        Check($"{name}: Das ganze Spiel geht auch auf", 120 + lines.Sum(l => l.Total) == w.Money);
    }
    static void Agree(Checker Check, string name, World w)
    {
        var h = w.History; var off = new List<string>();
        foreach (int range in new[] { 60, 600, 3600, 0 })
        {
            var spans = h.Spans(range == 0 ? h.Since : h.Seconds - range); long shown = h.MoneyChange(spans), sum = h.MoneyLines(w, spans).Sum(l => l.InRange);
            if (shown != sum) off.Add($"{(range == 0 ? "Alles" : $"{range / 60} min")}: Zeile {shown:N0}, Summe {sum:N0}");
        }
        Check($"{name}: In jedem Zeitraum ergeben die Zeilen die Zeile Kontostand", off.Count == 0, string.Join(", ", off));
    }
    static long Last(World w, string id) => w.History.Value(id, w.History.Spans(w.History.Seconds - 1)[^1]);
    static bool Has(World w, string id) => w.History.MoneyLines(w, w.History.Spans(w.History.Seconds - 60)).Any(l => l.Id == id);

    static void Played(Checker Check, string name, string json, bool? maps)
    {
        var w = SaveGame.Read(json); var money = new Dictionary<long, long>();
        long balance = w.Realm.Balance; bool own = w.Tick / World.TicksPerSecond == w.History.Seconds; // die übrigen tragen den Verlauf einer anderen Fabrik
        Agree(Check, name + " gerade geladen", w);
        Go(w, 1, money);
        if (own) Check($"{name}: Nach dem Laden springt nichts", Last(w, "geld.landkarten") == w.Realm.Balance - balance, $"{Last(w, "geld.landkarten"):N0} von {w.Realm.Balance:N0}");
        Go(w, 620, money);
        Adds(Check, name, w, 60, money); Adds(Check, name, w, 600, money); Agree(Check, name, w);
        if (maps is { } some) Check($"{name}: Eine Zeile gibt es erst, wenn es dort Geld gibt", Has(w, "geld.landkarten") == some && !Has(w, "geld.regionen"));
        if (w.Realm.Top is not { } b) return;
        // Bauen auf der Landkarte steht dort, nicht bei den Gebäuden der Fabrik
        w.Credit(1_000_000_000); Go(w, 1, money); long had = w.Money, before = w.Realm.Balance;
        var kind = Stations.All.Select(s => s.Kind).First(k => b.IsUnlocked(k) && Enumerable.Range(0, b.Map.Count).Any(c => b.Why(k, c) == BuildLimit.None));
        int cell = Enumerable.Range(0, b.Map.Count).First(c => b.Why(kind, c) == BuildLimit.None), done = w.Do(CommandType.BoardBuild, cell, (int)kind, c: (int)b.Spec.Layer);
        long price = had - w.Money; Go(w, 1, money);
        Check($"{name}: Was man dort baut, geht von den Landkarten ab", done == 1 && price > 0 && Last(w, "geld.landkarten") == w.Realm.Balance - before && Last(w, "geld.landkarten") <= w.Money - had && Last(w, "geld.gebaeude") == 0, $"{kind} für {price:N0} $");
        var again = SaveGame.Read(SaveGame.Write(w)); Go(w, 5, money); Go(again, 5, []);
        Check($"{name}: Speichern und Laden ändert daran nichts", again.History.Read("geld.landkarten", 0).SequenceEqual(w.History.Read("geld.landkarten", 0)));
    }

    /// <summary>Am Anfang bleibt das Fenster, wie es immer war.</summary>
    static void Fresh(Checker Check)
    {
        var w = new World(64, 40, 1); var money = new Dictionary<long, long> { [0] = w.Money };
        Go(w, 90, money);
        w.Credit(5_000); w.Do(CommandType.BuyUpgrade, (int)Upgrade.BeltSpeed); w.Do(CommandType.BuyHelper); Go(w, 30, money);
        Check("Neues Spiel: nur Verkauf, Gebäude, Upgrades und Gehilfen", w.History.MoneyLines(w, w.History.Spans(0)).Select(l => l.Id).SequenceEqual(["geld.verdient", "geld.gebaeude", "geld.upgrades", "geld.gehilfen"]));
        Adds(Check, "Neues Spiel", w, 60, money); Adds(Check, "Neues Spiel", w, 0, money);
    }

    /// <summary>Von Anfang an aufgezeichnet: Land offen, die Heimat ruht eine Weile. Danach stimmt jeder Zeitraum, auch die groben und „Alles“.</summary>
    static void Resting(Checker Check)
    {
        var w = RegionTests.Open(); var money = new Dictionary<long, long> { [0] = 120 }; // damit fängt jedes Spiel an
        w = RegionTests.Travel(w, RegionTests.FreePlace(w));
        w.TryPlace(EntityKind.Pole, w.StartX, w.StartY, Dir.East); long home = w.Regions.Idle[0].DayMoney;
        Go(w, 621, money);
        Check("Ruhende Region: Sie hat ihre eigene Zeile", home > 0 && Has(w, "geld.regionen") && w.Regions.Earned > 0, $"{w.Regions.Earned:N0} $");
        Adds(Check, "Ruhende Region", w, 60, money); Adds(Check, "Ruhende Region", w, 600, money);
        w = SaveGame.Read(SaveGame.Write(w)); w = RegionTests.Travel(w, 0); Go(w, 120, money);
        Adds(Check, "Wieder daheim", w, 60, money); Adds(Check, "Wieder daheim", w, 600, money);
        var land = w.Realm[Layer.Country]!; int cell = Enumerable.Range(0, land.Map.Count).First(c => land.Why(StationKind.Wind, c) == BuildLimit.None);
        w.Do(CommandType.BoardBuild, cell, (int)StationKind.Wind); Go(w, 3_650, money);
        foreach (int range in new[] { 60, 600, 3600, 0 }) Adds(Check, "Nach einer Stunde", w, range, money);
    }

    // ---- Das Ende ----

    static void Ending(Checker Check)
    {
        var w = SaveGame.Read(StandTests.Text("planet-mitte")); var planet = w.Realm[Layer.Planet]!;
        int See(World on, Layer l = Layer.Planet) => on.Do(CommandType.BoardExam, b: 1, c: (int)l);
        World Again(World on) => SaveGame.Read(SaveGame.Write(on));
        Check("Vor der letzten Prüfung gibt es kein Ende", !w.Realm.EndingDue && See(w) == 0);
        planet.Exam = ExamState.Passed; w = Again(w);
        Check("Nach dem Laden wartet die Schrift noch", w.Realm.EndingDue);
        ulong was = w.Checksum();
        Check("Land und Kontinent haben kein eigenes Ende", See(w, Layer.Country) == 0 && See(w, Layer.Continent) == 0 && w.Do(CommandType.BoardExam, b: 2, c: (int)Layer.Planet) == 0 && w.Checksum() == was && w.Realm.EndingDue);
        Check("Gesehen wird sie genau einmal, auch nach dem Laden", See(w) == 1 && !w.Realm.EndingDue && See(w) == 0 && !Again(w).Realm.EndingDue && See(Again(w)) == 0);
    }

    // ---- Forschung ----

    static void Elsewhere(Checker Check)
    {
        var info = ResearchTree.Of(Tech.Nuclear); var above = RealmTree.All.First(t => t.Frees.Contains(StationKind.Nuclear));
        Check("Atomkraft: Der Hinweis nennt das Land, und dort gibt es sie", !info.Ready && info.Elsewhere.Contains("Land") && above.Layer == Layer.Country && above.Name == info.Name && StationKind.Nuclear.Spec().On.Contains(Layer.Country));
        var w = new World(64, 40, 1); w.Realm.RegionDone = true; w.Do(CommandType.RealmOpen, 0); var b = w.Realm[Layer.Country]!;
        bool before = b.IsUnlocked(StationKind.Nuclear); foreach (var t in RealmTree.In(Layer.Country, above.Branch).Take(above.Step + 1)) w.Realm.Research.Learn(t.Tech);
        Check("Atomkraft: Im Land schaltet die Forschung sie frei", !before && b.IsUnlocked(StationKind.Nuclear));
        Check("Einen solchen Hinweis hat nur, was in der Region fehlt", ResearchTree.All.All(t => t.Elsewhere == "" || !t.Ready));
    }
}
