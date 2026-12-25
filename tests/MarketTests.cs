using Fabrik.Sim;

/// <summary>Teil "konkurrenz": alle Regeln für Konkurrenten und Ansehen. Gespielt wird in RivalTests.</summary>
static partial class MarketTests
{
    public static void Run(Action<string, bool, string> check, int seeds = 6) => TestParts.Run(check, [Tables, Start, Region, Campaigns, Scandal, Prices, Dark, Bridge, Buying, Pacts, Holding, Perks, Saves, Climbing, .. Edges, c => Wild(c, seeds)]);

    static void Seconds(World w, int n) { for (int i = 0; i < n * World.TicksPerSecond; i++) w.Step(); }
    const int Minute = 60;

    /// <summary>Land mit viel Geld und viel Strom aus der Heimat. Die ersten Orte hängen daran, ohne dass die Karte eine Rolle spielt.</summary>
    internal static (World w, Board b) Land(int seed = 1, Difficulty difficulty = Difficulty.Normal, int connect = 7)
    {
        var w = RivalTests.Ready(seed, 2_000_000_000, difficulty, 60_000);
        w.Do(CommandType.RealmOpen, 0);
        var b = w.Realm[Layer.Country]!;
        Seconds(w, 1);
        for (int i = 1; i <= connect; i++) Join(b, b.Places[i]);
        return (w, b);
    }
    /// <summary>Dicke Leitung bis nach Hause, egal was dazwischen liegt.</summary>
    static void Join(Board b, Place p)
    {
        b.AddLine(new Line(LineKind.Power, b.Places[0].Cell, p.Cell, b.Map.Distance(b.Places[0].Cell, p.Cell)) { Level = 3 });
    }
    static Rival Firm(World w, string id) => w.Realm.Rivals.All.First(r => r.Info.Id == id);

    static void Tables(Checker Check)
    {
        Check("Gruppen stehen in der Reihenfolge ihrer Nummern", Factions.All.Select((f, i) => (int)f.Faction == i).All(x => x) && Factions.All.Count == Standing.Count && Enum.GetValues<Faction>().Length == Standing.Count);
        Check("Drei Gruppen am Anfang, drei mehr je Ebene, zusammen zwölf", Factions.All.Count(f => f.From == null) == 3 && Layers.All.All(l => Factions.All.Count(f => f.From == l.Layer) == 3));
        Check("Jede Id gibt es nur einmal", Factions.All.Select(f => f.Id).Distinct().Count() == 12 && RivalTable.All.Select(r => r.Id).Distinct().Count() == RivalTable.All.Count);
        Check("Jede Gruppe und jede Firma bringt etwas mit und sagt es auch", Factions.All.All(f => f.Perk != Perk.None && f.PerkText.Contains(f.PerkSize.ToString())) && RivalTable.All.All(r => r.Perk != Perk.None && r.PerkText.Contains(r.PerkSize.ToString())));
        Check("Jede Gruppe kann man zufriedenstellen und verärgern", Factions.All.All(f => f.Base + f.Cares.Sum(c => Math.Max(0, c.Points)) >= StandingRules.Loyal && f.Base + f.Cares.Sum(c => Math.Min(0, c.Points)) - (f.PointsFor(Reason.Steady) + f.PointsFor(Reason.Price) + f.PointsFor(Reason.Profit)) < StandingRules.Access),
            string.Join(", ", Factions.All.Where(f => f.Base + f.Cares.Sum(c => Math.Max(0, c.Points)) < StandingRules.Loyal).Select(f => f.Name)));
        Check("Jede Ebene hat eigene Konkurrenten", Layers.All.All(l => RivalTable.All.Count(r => r.Layer == l.Layer) >= 3));
        Check("Für jede Meinung gibt es Worte", Factions.All.All(f => Enumerable.Range(-100, 201).All(i => f.Word(i).Length > 0)));
        var (w, b) = Land(connect: 0);
        Check("Für jede Meldung gibt es einen Satz", Enum.GetValues<NewsKind>().All(k => w.Realm.Rivals.TextOf(new(0, k, 0, 0, 1, 1)) is { Length: > 10 } t && t.EndsWith('.')));
        Check("Jede Kraftwerksart hat eine Meinung, Speicher und Knoten nicht", Stations.All.All(s => Factions.ClassOf(s.Kind) != null == (s.MakesPower && !s.IsStore)), string.Join(", ", Stations.All.Where(s => Factions.ClassOf(s.Kind) != null != (s.MakesPower && !s.IsStore)).Select(s => s.Name)));
    }

    static void Start(Checker Check)
    {
        foreach (var d in Enum.GetValues<Difficulty>())
            foreach (int seed in new[] { 1, 2, 3, 4 })
            {
                var (w, b) = Land(seed, d, 0);
                var m = w.Realm.Rivals;
                var held = b.Places.Where(p => p.RivalPermille > 0).ToList();
                int want = d switch { Difficulty.Easy => 2, Difficulty.Hard => 4, _ => 3 };
                Check($"{d}, Seed {seed}: So viele Orte sind schon vergeben", held.Count == want && held.All(p => p.RivalPermille == 1000), $"{held.Count}");
                Check($"{d}, Seed {seed}: Die Heimat und die nächsten Orte sind frei", held.All(p => p.Index > RivalRules.YoursFirst));
                Check($"{d}, Seed {seed}: Leicht zahlen die Orte mehr, schwer weniger", b.Places.Where(p => !p.Own).All(p => p.PricePercent * 100 / RivalRules.PayPercent(d) is >= 99 and <= 100 + StandingRules.LoyalPlacePercent) && RivalRules.PayPercent(Difficulty.Normal) == 100);
                Check($"{d}, Seed {seed}: Drei Firmen sind da und gemeldet", m.On(Layer.Country).Count() == 3 && m.News.Count(n => n.Kind == NewsKind.Arrived) == want);
            }
        var (x, y) = Land(1, connect: 0); int size = y.Places.Sum(p => p.Size);
        Seconds(x, 10 * Minute);
        Check("Orte der Konkurrenten wachsen von selbst, freie nicht", y.Places.Where(p => !p.IsHome).All(p => p.Size > 0 == p.RivalPermille > 0));
        Check("Vor dem Land gibt es niemanden", new World(16, 16, 1) is var early && !early.Realm.Rivals.All.Any(r => r.State != RivalState.Waiting));
    }

    /// <summary>In der Region: Verträge hängen am Ansehen.</summary>
    static void Region(Checker Check)
    {
        World? w = null; City? spa = null;
        for (int seed = 1; seed < 60 && spa == null; seed++)
        {
            w = World.NewRegion(seed, null, Difficulty.Normal);
            spa = w.Cities.Skip(2).FirstOrDefault(c => c.Type.Id == "kurort");
        }
        var s = w!.Realm.Standing;
        Seconds(w, 5);
        Check("Am Anfang kennt einen niemand", !s.Known && !s.Present.Any() && w.Do(CommandType.Campaign, (int)Faction.Greens, 1) == 0);
        w.Cities[1].Offered = true;
        Seconds(w, 2);
        Check("Ein Angebot allein ändert das nicht", !s.Known && w.Welcome(w.Cities[1]));
        w.Cities[1].Contract = new Contract { Kw = 5000, Price = 300, SignedAt = w.Tick };
        Seconds(w, 2);
        w.Cities[1].Contract = null;
        Check("Mit dem ersten Vertrag gibt es drei Gruppen", s.Known && s.Present.Count() == 3 && s.OpinionOf(Faction.Towns) == 20, $"{s.OpinionOf(Faction.Towns)}");
        Check("Die erste Stadt redet immer mit einem", w.Welcome(w.Cities[1]));
        spa!.Offered = true;
        Check("Der Kurort nicht, solange einen die Grünen nicht mögen", !w.Welcome(spa));
        spa.Contract = new Contract { Kw = 5000, Price = 300 };
        Check("Ein laufender Vertrag bleibt", w.Welcome(spa));
        spa.Contract = null;
        int price = w.LoyalPrice(spa);
        s.Load(s.Save() with { Mind = Enumerable.Repeat(60_000_000L, 12).ToArray() });
        Check("Treue Kunden zahlen knapp ein Drittel mehr", price == spa.OfferPrice && w.LoyalPrice(spa) == spa.OfferPrice * 130 / 100, $"{spa.OfferPrice} und {w.LoyalPrice(spa)} $/MWh");
        var old = SaveGame.Read(SaveGame.Write(w).Replace("\"Rivals\"", "\"Weg\""));
        Check("Ein Spielstand ohne Ansehen lädt", !old.Realm.Standing.Known);
        old.Cities[1].Contract = new Contract { Kw = 5000, Price = 300, SignedAt = old.Tick - 5000 };
        Seconds(old, 1);
        Check("Und wer schon Verträge hat, ist kein Unbekannter", old.Realm.Standing.Known && Enumerable.Range(0, 3).All(f => Math.Abs(old.Realm.Standing.OpinionOf((Faction)f) - old.Realm.Standing.Natural((Faction)f)) <= 1));
    }

    static void Campaigns(Checker Check)
    {
        var (w, b) = Land(connect: 2);
        var s = w.Realm.Standing;
        for (int c = 0, n = 0; c < b.Map.Count && n < 6; c++) if (w.Do(CommandType.BoardBuild, c, (int)StationKind.Coal) > 0) n++;
        Seconds(w, 60 * Minute);
        int before = s.OpinionOf(Faction.Greens);
        Check("Viel Kohle verärgert die Grünen", before < -30 && s.Natural(Faction.Greens) < -30, $"{before}");
        Check("Je größer die Kampagne, desto teurer, und mehr als im Verhältnis", s.CostOf(Faction.Greens, 1) > 0 && s.CostOf(Faction.Greens, 2) > s.CostOf(Faction.Greens, 1) * 75 / 40, string.Join(" ", Enumerable.Range(0, 4).Select(i => s.CostOf(Faction.Greens, i))));
        long cost = s.CostOf(Faction.Greens, 3), share = cost * 100 / Math.Max(1, s.Deeds.Worth.Sum());
        Check("Ein sehr schlechtes Bild zu überdecken kostet spürbar", share is >= 4 and <= 30, $"{share} % vom Wert des Stroms, {cost:N0} $/min");
        Check("Unsinnige Kampagnen gehen nicht", w.Do(CommandType.Campaign, 99, 1) == 0 && w.Do(CommandType.Campaign, -1, 1) == 0 && w.Do(CommandType.Campaign, 2, 9) == 0 && w.Do(CommandType.Campaign, 2, -1) == 0 && w.Do(CommandType.Campaign, (int)Faction.Council, 1) == 0);
        Check("Kampagne läuft", w.Do(CommandType.Campaign, (int)Faction.Greens, 3) == 1);
        long money = w.Money, income = b.Earned, spent = s.Spent;
        Seconds(w, 30 * Minute);
        int bought = s.OpinionOf(Faction.Greens);
        Check("Sie hebt die Meinung bis zum Zugang, nie bis zur Treue", bought > StandingRules.Access && bought <= StandingRules.CampaignTop && s.IsOpen(Faction.Greens) && !s.IsLoyal(Faction.Greens), $"{before} auf {bought}");
        Check("Bezahlt wird genau, was sie kostet", w.Money - money == b.Earned - income + w.Realm.Rivals.FirmIncome - (s.Spent - spent), $"{w.Money - money} gegen {b.Earned - income} minus {s.Spent - spent}");
        w.Do(CommandType.Campaign, (int)Faction.Greens, 0);
        Seconds(w, 40 * Minute);
        Check("Ohne Kampagne lässt es wieder nach", s.OpinionOf(Faction.Greens) < 0 && !s.IsOpen(Faction.Greens), $"{s.OpinionOf(Faction.Greens)}");
        w.Do(CommandType.Campaign, (int)Faction.Greens, 2);
        bool below = false, paused = false;
        for (int i = 0; i < 30; i++) { w.Money = 0; w.Step(); below |= w.Money < 0; }
        for (int i = 0; i < 40; i++) { w.Money = Math.Min(w.Money, 20); w.Step(); below |= w.Money < 0; paused |= s.IsPaused(Faction.Greens); }
        Check("Ohne Geld pausiert sie, Schulden macht sie nie", paused && !below);
    }

    static void Scandal(Checker Check)
    {
        World Dirty(int level)
        {
            var (w, b) = Land(connect: 2);
            for (int c = 0, n = 0; c < b.Map.Count && n < 6; c++) if (w.Do(CommandType.BoardBuild, c, (int)StationKind.Coal) > 0) n++;
            Seconds(w, 20 * Minute);
            w.Do(CommandType.Campaign, (int)Faction.Greens, level);
            return w;
        }
        var w = Dirty(3); var s = w.Realm.Standing; bool Told(World x, NewsKind k) => x.Realm.Rivals.News.Any(n => n.Kind == k);
        Seconds(w, StandingRules.HotSeconds + 10);
        Check("Nach langer großer Kampagne fragt eine Zeitung nach", s.IsHot(Faction.Greens) && Told(w, NewsKind.Hot) && s.LevelOf(Faction.Greens) == 3, $"hebt {s.LiftOf(Faction.Greens, 3)}");
        var safe = SaveGame.Read(SaveGame.Write(w));
        safe.Do(CommandType.Campaign, (int)Faction.Greens, 2);
        Seconds(safe, 30 * Minute);
        Check("Wer dann kleiner wird, kommt davon", !safe.Realm.Standing.IsHot(Faction.Greens) && !Told(safe, NewsKind.Scandal) && safe.Realm.Standing.LevelOf(Faction.Greens) == 2);
        int before = s.OpinionOf(Faction.Greens);
        Seconds(w, StandingRules.WarnSeconds + 5);
        Check("Wer weitermacht, hat einen Skandal", Told(w, NewsKind.Scandal) && s.OpinionOf(Faction.Greens) <= before - StandingRules.ScandalPoints + 1 && s.LevelOf(Faction.Greens) == 0, $"{before} auf {s.OpinionOf(Faction.Greens)}");
        Check("Danach glaubt einem einen Tag lang niemand", w.Do(CommandType.Campaign, (int)Faction.Greens, 1) == 0 && s.ShutFor(Faction.Greens) > 0);
        Seconds(w, World.DayTicks / World.TicksPerSecond);
        Check("Dann geht es wieder", w.Do(CommandType.Campaign, (int)Faction.Greens, 1) == 1);
        var small = Dirty(2); Seconds(small, 60 * Minute);
        Check("Mittlere Kampagnen bleiben unauffällig", !Told(small, NewsKind.Hot));
    }

    static void Prices(Checker Check)
    {
        (int share, long income, int size) Try(int step)
        {
            var (w, b) = Land(connect: 7);
            var p = b.Places.First(p => p.RivalPermille > 0);
            foreach (var q in b.Places) w.Do(CommandType.PlacePrice, q.Index, step, c: 0);
            Seconds(w, 30 * Minute);
            return (w.Realm.Rivals.YourShareAt(b, p), b.IncomePerMinute, b.Places.Where(q => q.RivalPermille == 0).Sum(q => q.Size / 1000));
        }
        var (cheap, normal, dear) = (Try(-1), Try(0), Try(1));
        Check("Günstiger Strom bringt mehr Kunden, teurer weniger", cheap.share > normal.share + 80 && normal.share > dear.share + 80, $"{cheap.share} {normal.share} {dear.share}");
        Check("Günstiger Strom lässt Orte schneller wachsen", cheap.size > normal.size && normal.size > dear.size, $"{cheap.size} {normal.size} {dear.size}");
        var (w, b) = Land(connect: 7);
        Check("Unsinnige Preise gehen nicht", w.Do(CommandType.PlacePrice, 1, 2, c: 0) == 0 && w.Do(CommandType.PlacePrice, 1, 0, c: 0) == 0 && w.Do(CommandType.PlacePrice, 99, 1, c: 0) == 0 && w.Do(CommandType.PlacePrice, -1, 1, c: 0) == 0 && w.Do(CommandType.PlacePrice, 0, 1, c: 0) == 0 && w.Do(CommandType.PlacePrice, 1, 1, c: 1) == 0 && w.Do(CommandType.PlacePrice, 1, 1, c: -1) == 0 && w.Do(CommandType.PlacePrice, 1, 1, c: 9) == 0);
        var m = w.Realm.Rivals; var held = b.Places.First(p => p.RivalPermille > 0);
        int last = 1000; bool jump = false;
        for (int i = 0; i < 60 * 40; i++) { Seconds(w, 1); int now = held.RivalPermille; jump |= Math.Abs(now - last) > 15; last = now; }
        Check("Kunden wandern langsam, nie auf einen Schlag", !jump && last < 1000, $"jetzt {last}");
        Check("Bedarf richtet sich nach deinen Kunden", held.YourDayMw == (int)((long)held.DayMw * (1000 - last) / 1000));
    }

    static void Dark(Checker Check)
    {
        var (w, b) = Land(connect: 7);
        var m = w.Realm.Rivals; var p = b.Places.First(p => p.RivalPermille > 0);
        w.Do(CommandType.Trade, 0);
        w.Do(CommandType.PlacePrice, p.Index, -1, c: 0);
        Seconds(w, 40 * Minute);
        int share = m.YourShareAt(b, p), habit = m.HabitAt(Layer.Country, p.Index), steady = w.Realm.Standing.Deeds[Reason.Steady];
        w.Realm.FactoryMw = 0;
        Seconds(w, 15 * Minute);
        Check("Im Dunkeln laufen die Kunden weg", !p.FullyLit && m.YourShareAt(b, p) < share - 100 && m.HabitAt(Layer.Country, p.Index) < habit - 40, $"{share} auf {m.YourShareAt(b, p)}, Gewohnheit {habit} auf {m.HabitAt(Layer.Country, p.Index)}");
        Check("Und alle Gruppen merken es", w.Realm.Standing.Deeds[Reason.Steady] < steady - 50, $"{steady} auf {w.Realm.Standing.Deeds[Reason.Steady]}");
    }

    static void Bridge(Checker Check)
    {
        var (w, b) = Land(connect: 1); var p = b.Places[1];
        Seconds(w, 15 * Minute);
        Check("Solange genug da ist, kauft niemand zu", p.SuppliedMw > 0 && p.BoughtMw == 0 && w.Realm.Rivals.BridgeAt(Layer.Country, 1) == RivalRules.BridgeSeconds);
        w.Realm.FactoryMw = p.DemandMw * 85 / 100;
        Seconds(w, 30);
        Check("Fehlt etwas, springen andere ein, und es bleibt hell", p.BoughtMw > 0 && p.FullyLit, $"{p.SuppliedMw - p.BoughtMw} und {p.BoughtMw} von {p.DemandMw} MW");
        Check("Der Ort sagt trotzdem, dass etwas fehlt", p.Limit is PlaceLimit.NoPower or PlaceLimit.FullLine);
        int size = p.Size;
        var off = SaveGame.Read(SaveGame.Write(w)); off.Do(CommandType.Trade, 0); var dark = off.Realm[Layer.Country]!;
        long withIt = b.Earned, without = dark.Earned;
        Seconds(off, 5); Seconds(w, 5);
        Check("Durch gekauften Strom wächst nichts", p.Size == size && !p.Built);
        Check("Man kann es abstellen, dann wird es dunkel", dark.Places[1].BoughtMw == 0 && !dark.Places[1].FullyLit && off.Do(CommandType.Trade, 0) == 0);
        Check("Zukaufen bringt nie Gewinn", b.Earned - withIt < dark.Earned - without, $"{b.Earned - withIt:N0} gegen {dark.Earned - without:N0} $");
        w.Realm.FactoryMw = p.DemandMw / 2;
        Seconds(w, 5);
        Check("Mehr als ein Viertel liefern sie nicht", p.BoughtMw == p.DemandMw / 4 && !p.FullyLit, $"{p.BoughtMw} von {p.DemandMw} MW");
        w.Realm.FactoryMw = p.DemandMw * 80 / 100; bool lasts = true;
        for (int i = 0; i < 200; i++) { Seconds(w, 1); lasts &= p.BoughtMw > 0 || p.FullyLit; }
        Seconds(w, RivalRules.BridgeSeconds);
        Check("Nach fünf Minuten ist damit Schluss", lasts && p.BoughtMw == 0 && !p.FullyLit);
        w.Realm.FactoryMw = 60_000; Seconds(w, 60);
        Check("Wer wieder selbst liefert, bekommt neue Hilfe, halb so schnell", w.Realm.Rivals.BridgeAt(Layer.Country, 1) is >= 28 and <= 31, $"{w.Realm.Rivals.BridgeAt(Layer.Country, 1)} s");
    }

    static World Rich(int seed = 1)
    {
        var (w, b) = Land(seed);
        foreach (var p in b.Places) w.Do(CommandType.PlacePrice, p.Index, -1, c: 0);
        w.Realm.FactoryMw = 400_000;
        Seconds(w, 70 * Minute);
        return w;
    }

    static void Buying(Checker Check)
    {
        var (w, b) = Land(connect: 1);
        var m = w.Realm.Rivals; var r = Firm(w, "luftikus");
        Check("Als Kleiner kauft man keine Firma", m.WhyNotBuy(r) == DealLimit.TooSmall && w.Do(CommandType.BuyRival, r.Index) == 0);
        Check("Unsinnige Käufe gehen nicht", w.Do(CommandType.BuyRival, -1) == 0 && w.Do(CommandType.BuyRival, 99) == 0 && w.Do(CommandType.BuyRival, Firm(w, "urgestein").Index) == 0);
        Check("Das Stromamt verkauft nie", m.WhyNotBuy(Firm(w, "stromamt")) == DealLimit.NeverSells);
        w = Rich(); b = w.Realm[Layer.Country]!; m = w.Realm.Rivals; r = Firm(w, "luftikus");
        Check("Wer groß genug ist, darf", m.WhyNotBuy(r) == DealLimit.None, $"{m.WhyNotBuy(r)}, du {m.YourPercent(b)} %, sie {m.PercentOf(r, b)} %");
        long price = m.PriceOf(r), money = w.Money; int campaigns = m.GiftOf(Perk.Campaigns);
        w.Money = price / 2;
        Check("Ohne Geld geht es nicht", m.WhyNotBuy(r) == DealLimit.Money && w.Do(CommandType.BuyRival, r.Index) == 0);
        w.Money = money;
        Check("Kaufen kostet den gezeigten Preis", w.Do(CommandType.BuyRival, r.Index) == 1 && w.Money == money - price && r.State == RivalState.Owned, $"{price:N0} $");
        Check("Ein zweites Mal geht nicht", w.Do(CommandType.BuyRival, r.Index) == 0 && w.Money == money - price);
        Check("Ihr Vorteil gehört jetzt dir", m.GiftOf(Perk.Campaigns) == campaigns + r.Info.PerkSize);
        int left = m.PercentOf(r, b);
        Seconds(w, 25 * Minute);
        Check("Ihre Kunden gehen nach und nach zu dir", m.PercentOf(r, b) == 0 && r.State == RivalState.Owned, $"von {left} % auf {m.PercentOf(r, b)} %");
        // Gewinn aus Orten, die man selbst noch nicht erreicht
        var (x, c) = Land(connect: 2); var n = x.Realm.Rivals; var q = Firm(x, "luftikus"); q.State = RivalState.Owned;
        Seconds(x, 5 * Minute);
        Check("Wo du noch kein Kabel hast, versorgt sie weiter und bringt Gewinn", n.FirmIncome > 0 && n.PercentOf(q, c) > 0, $"{n.FirmIncome:N0} $");
    }

    static void Pacts(Checker Check)
    {
        var (w, b) = Land(connect: 5);
        var m = w.Realm.Rivals; var r = Firm(w, "luftikus"); var other = Firm(w, "stromamt");
        Check("Freunde werden braucht Zeit", m.WhyNotPartner(r) == DealLimit.Relation && w.Do(CommandType.Partner, r.Index, 1) == 0);
        Seconds(w, 40 * Minute);
        int was = w.Realm.Top!.Changes;
        Check("Ohne Preiskampf und mit genug Größe schlägt Luftikus ein", w.Do(CommandType.Partner, r.Index, 1) == 1 && r.State == RivalState.Partner, $"Verhältnis {r.Relation}");
        Check("Die Karte merkt es sofort, auch in der Pause", w.Realm.Top!.Changes != was);
        other.Mood = 90_000;
        Check("Ein zweiter Partner auf derselben Ebene geht nicht", m.WhyNotPartner(other) == DealLimit.OnePartner && w.Do(CommandType.Partner, other.Index, 1) == 0);
        var shares = b.Places.Select(p => r.ShareAt(Layer.Country, p.Index)).ToArray();
        Seconds(w, 10 * Minute);
        Check("Partner nehmen sich keine Kunden weg", b.Places.All(p => !p.Connected || r.ShareAt(Layer.Country, p.Index) == shares[p.Index]));
        Check("Zusammen zählt mehr als allein", m.AlliedPercent(b) == m.YourPercent(b) + m.PercentOf(r, b) || Math.Abs(m.AlliedPercent(b) - m.YourPercent(b) - m.PercentOf(r, b)) <= 1);
        var y = SaveGame.Read(SaveGame.Write(w));
        foreach (var p in y.Realm[Layer.Country]!.Places) y.Do(CommandType.PlacePrice, p.Index, -1, c: 0);
        Seconds(y, 40 * Minute);
        Check("Wer beim Partner die Preise drückt, verliert ihn", Firm(y, "luftikus").State == RivalState.Active && y.Realm.Rivals.News.Any(n => n.Kind == NewsKind.PartnerEnds), $"Verhältnis {Firm(y, "luftikus").Relation}");
        int before = r.Relation;
        Check("Man kann das Bündnis beenden, das nimmt sie übel", w.Do(CommandType.Partner, r.Index, 0) == 1 && r.State == RivalState.Active && r.Relation <= before - 39 && w.Do(CommandType.Partner, r.Index, 0) == 0);
        int gift = m.GiftOf(Perk.LineLoad); other.State = RivalState.Partner;
        Check("Wer nie verkauft, teilt seinen ganzen Vorteil mit Partnern", m.GiftOf(Perk.LineLoad) == gift + other.Info.PerkSize);
        gift = m.GiftOf(r.Info.Perk); r.State = RivalState.Partner;
        Check("Wer zu kaufen ist, gibt Partnern die Hälfte", m.GiftOf(r.Info.Perk) == gift + r.Info.PerkSize / 2);
    }

    static void Holding(Checker Check)
    {
        var (w, b) = Land(connect: 2);
        var m = w.Realm.Rivals;
        Seconds(w, 150 * Minute);
        var theirs = b.Places.Where(p => m.LeaderAt(b, p) is { Competes: true }).ToList();
        Check("Fremde Orte wachsen nur bis 70 Prozent", theirs.Count > 0 && theirs.All(p => p.Size <= RivalRules.GrowthTop && p.Held == (p.Size == RivalRules.GrowthTop) && !p.Built) && theirs.Count(p => p.Held) >= 3, string.Join(", ", theirs.Select(p => $"{p.Index} {p.Size / 10_000} % {p.RivalPermille} {m.YourBid(b, p)} gegen {m.BidOf(m.LeaderAt(b, p)!, b, p)}")));
        foreach (var p in b.Places.Where(p => !p.Built && !p.Held)) p.Size = Place.Full;
        Seconds(w, 2);
        Check("Für die Prüfung reichen sie so", b.AllBuilt && b.Exam == ExamState.Ready);
        Check("Aber nicht, wenn zu wenig an dir hängt", !b.MarketReady && m.AlliedPercent(b) < m.ExamPercent && w.Do(CommandType.BoardExam, 0) == 0, $"{m.AlliedPercent(b)} von {m.ExamPercent} %");
        foreach (var r in m.On(Layer.Country)) if (r.Info.Sells) r.State = RivalState.Owned;
        Seconds(w, 1);
        Check("Eigene Firmen zählen mit", b.MarketReady == m.AlliedPercent(b) >= m.ExamPercent && m.AlliedPercent(b) > m.YourPercent(b));
        for (int i = 3; i <= 7; i++) Join(b, b.Places[i]);
        w.Realm.FactoryMw = 400_000;
        foreach (var p in b.Places) w.Do(CommandType.PlacePrice, p.Index, -1, c: 0);
        Seconds(w, 60 * Minute);
        foreach (var p in b.Places) p.Size = Place.Full;
        Seconds(w, 2);
        Check("Mit genug Kunden darf man antreten", w.Do(CommandType.BoardExam, 0) == 1, $"{m.AlliedPercent(b)} %");
        var before = b.Places.Select(p => p.RivalPermille).ToArray(); int news = m.NewsCount;
        Seconds(w, 10 * Minute);
        Check("Während der Prüfung steht der Markt still", before.SequenceEqual(b.Places.Select(p => p.RivalPermille)) && b.Places.All(p => p.TradePercent == 0) && b.Exam is ExamState.Coming or ExamState.Running && w.Do(CommandType.BuyRival, 0) == 0);
        Check("Und die Preise bleiben auch, sonst verlangte man dann einfach mehr", m.PricesFixed(b) && b.Places.Where(p => !p.Own).All(p => w.Do(CommandType.PlacePrice, p.Index, 1, c: 0) == 0 && w.Do(CommandType.PlacePrice, p.Index, 0, c: 0) == 0));
    }

    static void Perks(Checker Check)
    {
        foreach (var perk in Enum.GetValues<Perk>().Where(p => p != Perk.None))
        {
            var (w, b) = Land(connect: 0);
            var r = w.Realm.Rivals.All.FirstOrDefault(r => r.Info.Perk == perk);
            string Values() => $"{b.CostPercent} {b.LossPercent} {b.LinePercent} {b.StorePercent} {b.GrowthPercent} {string.Join(" ", b.PowerBonus)} {w.Realm.Rivals.GiftOf(Perk.Firms)} {w.Realm.Rivals.GiftOf(Perk.Campaigns)}";
            string before = Values(), with;
            if (r != null)
            {
                var state = r.State; r.State = RivalState.Owned; w.Realm.Refit(); with = Values(); w.Realm.Refit(); bool once = Values() == with;
                r.State = state; w.Realm.Refit();
                Check($"{perk}: {r.Info.Name} ändert etwas, genau einmal, und es geht wieder weg", with != before && once && Values() == before, $"{before} / {with}");
            }
            var f = Factions.All.FirstOrDefault(f => f.Perk == perk);
            if (f == null) continue;
            var s = w.Realm.Standing; var d = s.Save(); var loyal = new bool[12];
            s.Load(d with { Loyal = loyal }); w.Realm.Refit(); before = Values(); loyal[(int)f.Faction] = true;
            s.Load(d with { Loyal = loyal }); w.Realm.Refit();
            Check($"{perk}: treue {f.Name} ändern etwas", Values() != before, Values());
        }
        foreach (var f in Factions.All)
        {
            var (w, _) = Land(connect: 0); var s = w.Realm.Standing; var d = s.Save(); var open = new bool[12]; open[(int)f.Faction] = true;
            s.Load(d with { Open = open, Loyal = new bool[12] });
            int half = f.Cities == null ? f.PerkSize / 2 : 0;
            Check($"{f.Name} mit Zugang: {(half > 0 ? "halber Vorteil" : "Verträge, noch kein Vorteil")}", s.PerkOf(f.Faction) == half && w.Realm.Rivals.GiftOf(f.Perk) == half && (half == 0 || f.HalfText.Contains($" {half} %") && f.HalfText != f.PerkText));
        }
        foreach (var r in RivalTable.All) Check($"{r.Name} als Partner: {r.PartnerText}", r.PartnerText.Contains($" {r.PartnerPerk} %") && r.PartnerPerk == (r.Sells ? r.PerkSize / 2 : r.PerkSize));
        foreach (var reason in Enum.GetValues<Reason>()) Check($"Grund {reason} hat Worte", new[] { -100, 0, 20, 100 }.All(p => Factions.TextOf(reason, p).Length > 5));
    }

    static void Saves(Checker Check)
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var w = Rich(seed);
            w.Do(CommandType.Campaign, (int)Faction.Greens, 2); w.Do(CommandType.BuyRival, Firm(w, "luftikus").Index);
            Seconds(w, 90);
            string text = SaveGame.Write(w); var copy = SaveGame.Read(text);
            Check($"Seed {seed}: Laden und Speichern ergibt dasselbe", SaveGame.Write(copy) == text);
            var (a, b) = (w.Realm[Layer.Country]!, copy.Realm[Layer.Country]!);
            Check($"Seed {seed}: Vorteile gelten nach dem Laden", a.CostPercent == b.CostPercent && a.GrowthPercent == b.GrowthPercent && a.PowerBonus.SequenceEqual(b.PowerBonus));
            string where = "";
            for (int i = 0; i < 40 && where == ""; i++)
            {
                Seconds(w, 30); Seconds(copy, 30); string one = SaveGame.Write(w), two = SaveGame.Write(copy);
                if (one != two) { int at = one.Zip(two).TakeWhile(c => c.First == c.Second).Count(); where = $"nach {i * 30 + 30} s ab {at}: {one.Substring(Math.Max(0, at - 120), 200)} / {two.Substring(Math.Max(0, at - 20), 60)}"; }
            }
            Check($"Seed {seed}: Danach läuft es genau gleich weiter", where == "", where);
        }
        var x = Rich(); var old = SaveGame.Read(SaveGame.Write(x).Replace("\"Rivals\"", "\"Weg\""));
        Seconds(old, 60);
        Check("Ein Land von vor den Konkurrenten bekommt welche, ohne dass dir etwas genommen wird", old.Realm.Rivals.On(Layer.Country).Count() == 3 && old.Realm[Layer.Country]!.Places.Where(p => p.Connected).All(p => p.RivalPermille == 0));
        Check("Und die Leute kennen dich dort schon", old.Realm.Standing.OpinionOf(Faction.Towns) != 20);
    }

    static void Climbing(Checker Check)
    {
        var (w, b) = Land(connect: 3);
        var m = w.Realm.Rivals;
        Seconds(w, 20 * Minute);
        var strongest = m.All.Where(r => r.Competes).MaxBy(r => m.MwOf(r, Layer.Country))!;
        b.Exam = ExamState.Passed;
        int share = strongest.ShareAt(Layer.Country, b.Places.First(p => strongest.ShareAt(Layer.Country, p.Index) > 0).Index);
        Check("Der Kontinent geht auf", w.Do(CommandType.RealmOpen, 1) == 1);
        Seconds(w, 2);
        var up = m.On(Layer.Continent).ToList();
        Check("Die stärkste Firma vom Land kommt mit, die anderen sind neu", up.Count == 5 && up.Contains(strongest) && up.Count(r => r.Info.Layer == Layer.Continent) == 4, string.Join(", ", up.Select(r => r.Info.Name)));
        Check("Unten hat sie ihre Kunden noch", strongest.IsOn(Layer.Country) && m.PercentOf(strongest, b) > 0 && share > 0);
        Check("Drei neue Gruppen melden sich", w.Realm.Standing.Present.Count() == 9);
        Check("Unten plant niemand mehr neue Orte", m.All.Where(r => r.Target >= 0).All(r => r.IsOn(Layer.Continent)));
        Seconds(w, 60 * Minute);
        Check("Beides läuft weiter", m.On(Layer.Continent).Sum(r => m.MwOf(r, Layer.Continent)) > 0);
    }

    /// <summary>Wilde Spieler: jeder Befehl, auch unsinnige, und in jeder Sekunde müssen alle Werte stimmen.</summary>
    static void Wild(Checker Check, int seeds)
    {
        for (int seed = 1; seed <= seeds; seed++)
        {
            var r = new Random(seed * 77);
            var w = RivalTests.Ready(seed, 3_000_000, (Difficulty)(seed % 3), 4000);
            w.Do(CommandType.RealmOpen, 0);
            w.Log = new();
            string start = SaveGame.Write(w), wrong = "";
            var bot = new RealmBot(w, Layer.Country); var factory = new List<int>(); int minutes = seed % 2 == 0 ? 240 : 100;
            for (int second = 0; second < minutes * 60 && wrong == ""; second++)
            {
                long money = w.Money, balance = w.Realm.Balance;
                Seconds(w, 1);
                if (w.Money - money != w.Realm.Balance - balance) wrong = $"Sekunde {second}: Geld {w.Money - money}, Buch {w.Realm.Balance - balance}";
                wrong += Wrong(w);
                if (second % 600 == 599) factory.Add(w.Realm.FactoryMw = r.Next(3) == 0 ? 0 : r.Next(20_000)); // Störung in der Fabrik
                if (second % 5 == 0 && r.Next(3) > 0) bot.Act();
                if (r.Next(12) == 0) w.Do((CommandType)r.Next(60, 65), r.Next(-1, 13), r.Next(-2, 4), c: r.Next(-1, 3));
            }
            Check($"Wilder Spieler {seed}: In jeder Sekunde stimmen Geld, Anteile und Meinungen", wrong == "", wrong);
            string end = SaveGame.Write(w);
            Check($"Wilder Spieler {seed}: Der Spielstand hält alles fest", SaveGame.Write(SaveGame.Read(end)) == end);
            // Dieselben Befehle und Störungen noch einmal
            var again = SaveGame.Read(start); int next = 0, trouble = 0;
            for (int second = 0; again.Tick < w.Tick; second++)
            {
                Seconds(again, 1);
                if (second % 600 == 599) again.Realm.FactoryMw = factory[trouble++];
                while (next < w.Log.Count && w.Log[next].Tick == again.Tick) again.Do(w.Log[next++]);
            }
            Check($"Wilder Spieler {seed}: Dieselben Befehle ergeben dasselbe Spiel", SaveGame.Write(again) == end, $"{next} Befehle");
        }
    }

    static int Pays(World w) => RivalRules.PayPercent(w.Difficulty);
    static string Wrong(World w)
    {
        var m = w.Realm.Rivals; var s = w.Realm.Standing;
        foreach (var b in w.Realm.Boards)
            foreach (var p in b.Places)
            {
                int sum = 0;
                foreach (var r in m.All) if (r.Shares[(int)b.Spec.Layer] is { } own) { if (own[p.Index] < 0) return $"{r.Info.Name} hat {own[p.Index]} in {p.Name}"; sum += own[p.Index]; }
                if (sum > RivalRules.All) return $"In {p.Name} sind {sum} verteilt";
                if (p.RivalPermille is < 0 or > 1000 || !p.Own && (p.PricePercent < 85 * Pays(w) / 100 || p.PricePercent > 130 * Pays(w) / 100) || p.BoughtMw < 0 || p.SuppliedMw > p.DemandMw || p.Size is < 0 or > Place.Full) return $"{p.Name}: {p.RivalPermille} {p.PricePercent} {p.BoughtMw} {p.SuppliedMw} {p.DemandMw} {p.Size}";
                if (m.HabitAt(b.Spec.Layer, p.Index) is < RivalRules.HabitLow or > RivalRules.HabitTop) return "Gewohnheit";
                if (m.On(b.Spec.Layer).Count(r => r.Competes && r.ShareAt(b.Spec.Layer, p.Index) > 0) > 3) return $"Zu viele in {p.Name}";
            }
        foreach (var r in m.All) if (r.Purse < 0 || r.Relation is < -100 or > 100 || r.Trade < 0) return $"{r.Info.Name}: {r.Purse} {r.Relation} {r.Trade}";
        foreach (var f in Enum.GetValues<Faction>()) if (s.OpinionOf(f) is < -100 or > 100 || s.Loyalty(f) is < 0 or > 100) return $"{f}: {s.OpinionOf(f)}";
        if (w.Money < 0) return "Schulden";
        return m.News.Count > Rivals.NewsKept ? "Meldungen" : "";
    }
}
