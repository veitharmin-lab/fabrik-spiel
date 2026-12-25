namespace Fabrik.Sim;

// Ansehen: Jede Gruppe hat eine Meinung von -100 bis 100. Sie folgt langsam dem, was die Firma wirklich tut, auf allen Ebenen zusammen.
// Eine Kampagne legt Punkte obendrauf, aber nur bis zum Zugang, nie bis zur Treue: Die muss man sich verdienen. Sie kostet, solange sie läuft, und hört
// sie auf, schmelzen die gekauften Punkte wieder.

/// <summary>Stellschrauben des Ansehens. Hergeleitet in ansehen-modell/ im Projektordner.</summary>
public static class StandingRules
{
    /// <summary>Ab hier gibt es Verträge. Wieder zu ist die Tür erst etwas darunter, sonst klappert sie.</summary>
    public const int Access = 10, Shut = 7;
    /// <summary>Ab hier bringt eine Gruppe ihren ganzen Vorteil mit, darunter ist er wieder weg.</summary>
    public const int Loyal = 45, Unloyal = 40;
    /// <summary>Treue Kunden zahlen mehr, bei LoyalFull am meisten.</summary>
    public const int LoyalFull = 58, LoyalPricePercent = 30, LoyalPlacePercent = 15;
    /// <summary>So viele Sekunden braucht die Meinung für zwei Drittel des Wegs.</summary>
    public const int Seconds = 750;

    /// <summary>So viele Punkte hebt eine Kampagne je Stufe: keine, klein, mittel, groß. Höher als CampaignTop kommt sie nie.</summary>
    public static readonly int[] Lift = [0, 40, 75, 100];
    public static readonly TextList LevelNames = ["Keine", "Klein", "Mittel", "Groß"];
    public const int CampaignTop = 40;
    /// <summary>So viel Promille vom Wert des Stroms, der einer Gruppe nicht gefällt, kosten LiftBase gekaufte Punkte. Mehr Punkte kosten überproportional mehr.</summary>
    public const int CostPermille = 300, LiftBase = 70;
    /// <summary>Kleine Gruppen kosten weniger. Zählt ihr Anteil an den Kunden, in Prozent.</summary>
    public const int SmallestSize = 20, OtherSize = 25;

    /// <summary>
    /// Wer dauerhaft sehr viel mehr verspricht, als er tut, fliegt auf. Das würfelt nicht: Nach HotSeconds fragt eine Zeitung nach,
    /// und wer dann noch WarnSeconds weitermacht, hat einen Skandal. Eine kleinere Kampagne kühlt es wieder ab.
    /// </summary>
    public static readonly bool Scandals = true;
    public const int HotLift = 80, HotSeconds = 40 * 60, WarnSeconds = 5 * 60, ScandalPoints = 20, ScandalDays = 1;

    /// <summary>Ausfälle bleiben so viele Sekunden im Gedächtnis.</summary>
    public const int DarkSeconds = 600;
}

/// <summary>Was die Firma gerade tut, über alle Ebenen, in Prozent je Grund.</summary>
public sealed class Deeds
{
    readonly int[] _percent = new int[Enum.GetValues<Reason>().Length];
    public int this[Reason r] { get => _percent[(int)r]; internal set => _percent[(int)r] = value; }
    /// <summary>Wert des Stroms je Art, in Dollar pro Minute.</summary>
    public readonly long[] Worth = new long[Enum.GetValues<PowerClass>().Length];
}

public sealed class Standing(Realm realm)
{
    public const int Count = 12;
    const long Point = 1_000_000;
    readonly long[] _mind = Fresh(), _extra = new long[Count]; // verdient, und was Kampagnen gerade obendrauf legen
    readonly int[] _level = new int[Count], _heat = new int[Count];
    readonly long[] _shutUntil = new long[Count];
    readonly bool[] _open = new bool[Count], _loyal = new bool[Count], _paused = new bool[Count];
    long _owed;    // Rest unter einem Dollar, in Sechzigsteln
    long _missing; // Gedächtnis für Ausfälle, in Millionsteln des Bedarfs
    static long[] Fresh() { var m = new long[Count]; m[(int)Faction.Towns] = 20 * Point; return m; }

    /// <summary>Leute haben erst eine Meinung, wenn die Firma ihren ersten Vertrag hat. Einmal bekannt bleibt bekannt.</summary>
    public bool Known { get; private set; }
    public readonly Deeds Deeds = new();
    /// <summary>Bezahlt für Kampagnen, alles zusammen.</summary>
    public long Spent { get; private set; }

    public bool Exists(Faction f) => Known && (Factions.Of(f).From is not { } layer || realm[layer] != null);
    public IEnumerable<FactionInfo> Present => Factions.All.Where(f => Exists(f.Faction));
    public int OpinionOf(Faction f) => (int)(At((int)f) / Point);
    long At(int i) => _mind[i] + Math.Clamp(StandingRules.CampaignTop * Point - _mind[i], 0, _extra[i]);
    /// <summary>Langsam zum Ziel. Das letzte Stück ganz, sonst bliebe es beim Runden knapp davor stehen.</summary>
    static long Near(long now, long target) => Math.Abs(target - now) < StandingRules.Seconds ? target : now + (target - now) / StandingRules.Seconds;
    /// <summary>Verkauft sie Verträge an uns, oder ist die Tür zu?</summary>
    public bool IsOpen(Faction f) => Factions.Of(f).Always || _open[(int)f];
    public bool IsLoyal(Faction f) => _loyal[(int)f];
    /// <summary>So groß ist ihr Vorteil gerade: ganz bei Treue, halb ab dem Zugang, wenn sie sonst nichts zu bieten hat.</summary>
    public int PerkOf(Faction f) => IsLoyal(f) ? Factions.Of(f).PerkSize : IsOpen(f) && Factions.Of(f).Cities == null ? Factions.Of(f).HalfPerk : 0;
    /// <summary>0 bis 100, so treu sind ihre Kunden.</summary>
    public int Loyalty(Faction f) => Math.Clamp((OpinionOf(f) - StandingRules.Loyal) * 100 / (StandingRules.LoyalFull - StandingRules.Loyal), 0, 100);

    // ---- Kampagnen ----

    public int LevelOf(Faction f) => _level[(int)f];
    /// <summary>Läuft sie, aber das Geld reicht nicht?</summary>
    public bool IsPaused(Faction f) => _paused[(int)f];
    /// <summary>Nach einem Skandal glaubt einem so lange niemand, in Ticks.</summary>
    public long ShutFor(Faction f) => Math.Max(0, _shutUntil[(int)f] - realm.World.Tick);
    /// <summary>Eine Zeitung stellt Fragen: Noch ein paar Minuten so weiter, und es wird ein Skandal.</summary>
    public bool IsHot(Faction f) => _heat[(int)f] >= StandingRules.HotSeconds;

    internal bool SetLevel(int faction, int level)
    {
        if (faction < 0 || faction >= Count || level < 0 || level >= StandingRules.Lift.Length || !Exists((Faction)faction)) return false;
        if (level > 0 && ShutFor((Faction)faction) > 0 || level == _level[faction]) return false;
        _level[faction] = level; _paused[faction] = false;
        return true;
    }

    /// <summary>So viele Punkte kauft diese Stufe gerade wirklich.</summary>
    public int LiftOf(Faction f, int level) => Math.Clamp(StandingRules.CampaignTop - Natural(f), 0, StandingRules.Lift[level]);

    /// <summary>So groß ist die Gruppe unter den Kunden, in Prozent.</summary>
    public int SizeOf(Faction f)
    {
        long mine = 0, all = 0;
        if (realm.Top is { } top) foreach (var p in top.Places) { all += p.Site.GoalMw; if (Factions.Of(p.Type) == f) mine += p.Site.GoalMw; }
        else foreach (var c in realm.World.Cities) { all += c.GoalKw; if (Factions.Of(c.Type) == f) mine += c.GoalKw; }
        return mine == 0 ? StandingRules.OtherSize : (int)Math.Max(StandingRules.SmallestSize, mine * 100 / Math.Max(1, all));
    }

    /// <summary>So viel kostet diese Stufe gerade, in Dollar pro Minute. Mit mehr Kohle wird es teurer, mit mehr Strom auch.</summary>
    public long CostOf(Faction f, int level)
    {
        int lift = LiftOf(f, level);
        if (lift == 0) return 0;
        var info = Factions.Of(f);
        long worth = 0;
        for (int c = 0; c < Deeds.Worth.Length; c++) if (info.PointsFor((Reason)c) < StandingRules.Access) worth += Deeds.Worth[c];
        // (Punkte / 70) hoch anderthalb, in Promille
        long steep = (long)lift * (long)Math.Sqrt(lift * 1_000_000L / StandingRules.LiftBase) / StandingRules.LiftBase;
        long cost = worth * SizeOf(f) / 100 * StandingRules.CostPermille / 1000 * steep / 1000;
        return cost * (100 - realm.Rivals.GiftOf(Perk.Campaigns)) / 100;
    }

    // ---- Was die Leute denken ----

    /// <summary>Diese Meinung hätte sie ohne Kampagne, irgendwann.</summary>
    public int Natural(Faction f)
    {
        var info = Factions.Of(f);
        int sum = info.Base * 100;
        foreach (var (reason, points) in info.Cares) sum += points * Deeds[reason];
        return Math.Clamp(sum / 100, -100, 100);
    }

    /// <summary>Was die Meinung gerade hebt oder senkt, das Wichtigste zuerst.</summary>
    public IEnumerable<(Reason Reason, int Points)> Why(Faction f) =>
        Factions.Of(f).Cares.Select(c => (c.Reason, Points: c.Points * Deeds[c.Reason] / 100)).Where(c => Math.Abs(c.Points) >= 3).OrderByDescending(c => Math.Abs(c.Points)).ThenBy(c => c.Reason);

    /// <summary>Einmal je Sekunde, vor den Ebenen.</summary>
    internal void Step()
    {
        var w = realm.World;
        if (!Known)
        {
            if (realm.Top == null && !w.Cities.Any(c => c.Contract != null || c.Trust > 0)) return;
            Known = true;
            Look();
            // Alter Spielstand mitten im Spiel: Sie kennen dich schon lange
            if (realm.Top != null || w.Cities.Any(c => c.Trust > 0 || c.Contract is { } v && w.Tick - v.SignedAt > 60 * World.TicksPerSecond)) foreach (var f in Present) { _mind[(int)f.Faction] = Natural(f.Faction) * Point; _open[(int)f.Faction] = Natural(f.Faction) >= StandingRules.Access; }
        }
        else Look();
        bool changed = false;
        foreach (var info in Factions.All)
        {
            var f = info.Faction; int i = (int)f;
            if (!Exists(f)) continue;
            int lift = Campaign(f);
            _mind[i] = Near(_mind[i], Natural(f) * Point);
            _extra[i] = Near(_extra[i], lift * Point);
            bool open = At(i) >= (_open[i] ? StandingRules.Shut : StandingRules.Access) * Point;
            changed |= open != _open[i] && info.Cities == null;
            _open[i] = open;
            bool loyal = _mind[i] >= (_loyal[i] ? StandingRules.Unloyal : StandingRules.Loyal) * Point;
            if (loyal != _loyal[i]) { _loyal[i] = loyal; changed = true; realm.Rivals.Note(loyal ? NewsKind.Loyal : NewsKind.Unloyal, faction: i); }
        }
        if (changed) realm.Refit();
    }

    /// <summary>Bezahlt die Kampagne für eine Sekunde und gibt zurück, was sie hebt.</summary>
    int Campaign(Faction f)
    {
        int i = (int)f, lift = LiftOf(f, _level[i]);
        if (lift > 0)
        {
            _owed += CostOf(f, _level[i]);
            long cost = _owed / 60;
            _paused[i] = !realm.World.CanAfford(cost);
            _owed -= cost * 60;
            if (_paused[i]) lift = 0; else { realm.Book(-cost); Spent += cost; }
        }
        else _paused[i] = false;
        if (!StandingRules.Scandals) return lift;
        bool was = IsHot(f);
        _heat[i] = lift >= StandingRules.HotLift ? _heat[i] + 1 : Math.Max(0, _heat[i] - 1);
        if (!was && IsHot(f)) realm.Rivals.Note(NewsKind.Hot, faction: i);
        if (_heat[i] < StandingRules.HotSeconds + StandingRules.WarnSeconds) return lift;
        _heat[i] = 0; _level[i] = 0;
        _shutUntil[i] = realm.World.Tick + StandingRules.ScandalDays * World.DayTicks;
        _mind[i] = Math.Max(-100 * Point, _mind[i] - StandingRules.ScandalPoints * Point);
        realm.Rivals.Note(NewsKind.Scandal, faction: i);
        return 0;
    }

    // ---- Hinschauen ----

    /// <summary>Zählt zusammen, was die Firma auf allen Ebenen tut.</summary>
    void Look()
    {
        var w = realm.World;
        Array.Clear(Deeds.Worth);
        long missing = Math.Max(0, w.DemandKw - w.SuppliedKw) / 1000, wanted = w.DemandKw / 1000;
        // Die Region, in der man gerade ist. Für die anderen zählt, womit sie an ihrem letzten Tag liefen
        var made = new long[Deeds.Worth.Length];
        w.AddMix(made);
        var day = w.Regions.DayMix(); long whole = day.Sum();
        if (whole > 0) _mix[w.Regions.Active] = day.Select(kw => (int)(kw * 1000 / whole)).ToArray();
        for (int c = 0; c < made.Length; c++) Deeds.Worth[c] += World.IncomeAt(1000) * made[c] / 1000;
        foreach (var r in w.Regions.Idle) { var mix = MixOf(r.Place); for (int c = 0; c < mix.Length; c++) Deeds.Worth[c] += r.IncomePerMinute * mix[c] / 1000; }
        // Mischung der Ebene darunter in Tausendsteln. Baupläne machen Strom wie das Vorbild
        var below = MixOf(0);
        foreach (var b in realm.Boards)
        {
            var mw = new long[below.Length];
            for (int k = 0; k < b.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) is { } c) mw[(int)c] += b.MwOf[k];
            long copied = b.MwOf[(int)StationKind.Copy]; var plans = CopyMix(b, below);
            for (int c = 0; c < mw.Length; c++) mw[c] += copied * plans[c] / 1000;
            // Was andere eigene Regionen abgeben. Die, in der man gerade ist, zählt nicht noch einmal, ihr Strom steht schon oben
            int active = b.Spec.Layer == Layer.Country ? w.Regions.Active : 0;
            foreach (var p in b.Places) if (p.Own) p.OfferClean = CleanOf(p.IsHome ? below : MixOf(p.Index)); else if (p.Copy > 0) p.CopyClean = CleanOf(PlanMix(b, p, below));
            foreach (var p in b.Places) if (p.Own && p.Index != active && p.TakenMw > 0) { var mix = MixOf(p.Index); for (int c = 0; c < mw.Length; c++) mw[c] += (long)p.TakenMw * mix[c] / 1000; }
            long all = mw.Sum();
            for (int c = 0; c < mw.Length; c++) Deeds.Worth[c] += mw[c] * b.MeanPrice / 60;
            if (all > 0) below = mw.Select(x => (int)(x * 1000 / all)).ToArray();
            // Wer Kunden die Leitung kappt, lässt sie genauso im Dunkeln sitzen, bis sie ihn vergessen haben
            foreach (var p in b.Places) if (!p.Own && (p.Connected || realm.Rivals.Remembers(b, p))) { wanted += p.DemandMw; missing += Math.Max(0, p.DemandMw - p.SuppliedMw); }
        }
        long sum = Math.Max(1, Deeds.Worth.Sum());
        for (int c = 0; c < Deeds.Worth.Length; c++) Deeds[(Reason)c] = (int)(Deeds.Worth[c] * 100 / sum);

        if (wanted > 0) _missing += (missing * 1_000_000 / wanted - _missing) / StandingRules.DarkSeconds;
        Deeds[Reason.Steady] = (int)Math.Max(-100, 100 - _missing / 1000);

        if (realm.Top is not { } top) return;
        // Jede Ebene zählt so viel, wie dort verkauft wird. Eine frisch geöffnete wirft deshalb nichts um
        long price = 0, sold = 0, bought = 0, total = 0, oil = 0, income = 0, most = 0, weights = 0, variety = 0, crowd = 0;
        foreach (var b in realm.Boards)
        {
            long sale = 0, all = 0; int kinds = 0;
            foreach (var p in b.Places)
            {
                if (p.Own) continue;
                price += (long)p.SuppliedMw * -realm.Rivals.PriceStepOf(b.Spec.Layer, p.Index); sale += p.SuppliedMw; bought += p.BoughtMw;
            }
            for (int k = 0; k < b.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) != null) all += b.MwOf[k];
            for (int k = 0; k < b.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) != null && b.MwOf[k] * 25L >= Math.Max(1, all)) kinds++;
            long weight = Math.Max(1, sale);
            (sold, total, oil, weights) = (sold + sale, total + all, oil + b.MwOf[(int)StationKind.Oil], weights + weight);
            variety += weight * Math.Clamp((kinds - 1) * 20, 0, 100); crowd += weight * b.CrowdPercent;
            income += b.IncomePerMinute; most += sale * b.MeanPrice / 60;
        }
        Deeds[Reason.Price] = sold == 0 ? 0 : (int)(price * 100 / sold);
        Deeds[Reason.Dependent] = sold == 0 ? 0 : (int)Math.Min(100, bought * 400 / sold);
        Deeds[Reason.Variety] = (int)(variety / weights);
        Deeds[Reason.Crowd] = (int)(crowd / weights);
        Deeds[Reason.Profit] = most == 0 ? 0 : (int)Math.Clamp(income * 100 / most, -100, 100);
        Deeds[Reason.Sea] = total == 0 ? 0 : (int)Math.Min(100, oil * 300 / total);
        Deeds[Reason.Orbit] = Math.Min(100, realm.Boards.Max(b => b.Satellites) * 4);
        // Wer wie viel versorgt, zählt nur auf der neuesten Ebene, dort geht es um etwas
        long live = 0, lit = 0;
        foreach (var p in top.Places)
        {
            if (p.Own) continue;
            live += p.DayMw;
            lit += (long)p.DayMw * p.RivalPermille / 1000 + (p.Connected && p.FullyLit ? p.YourDayMw : 0);
        }
        Deeds[Reason.Everyone] = live == 0 ? 0 : (int)(lit * 100 / live);
        Deeds[Reason.Alone] = Math.Clamp((realm.Rivals.YourPercent(top) - 40) * 100 / 60, 0, 100);
    }

    readonly Dictionary<int, int[]> _mix = new(); // je Region, womit sie Strom macht, in Tausendsteln
    static readonly int[] OnlyCoal = [1000, 0, 0, 0, 0];
    int[] MixOf(int region) => _mix.GetValueOrDefault(region, OnlyCoal);
    /// <summary>So viel Prozent davon ohne Kohle, Öl und Gas.</summary>
    static int CleanOf(int[] mix) => 100 - (mix[(int)PowerClass.Coal] + mix[(int)PowerClass.OilGas]) / 10;
    int[] PlanMix(Board b, Place p, int[] below) => b.Spec.Layer == Layer.Country && b.Places.FirstOrDefault(o => o.Own && o.Built && o.Site.Climate == p.Site.Climate) is { } like ? MixOf(like.Index) : below;
    /// <summary>Womit alle Baupläne dieser Ebene Strom machen, in Tausendsteln: jeder wie die eigene Region im selben Klima, ohne eine solche wie die Ebene darunter.</summary>
    int[] CopyMix(Board b, int[] below)
    {
        long all = b.Places.Sum(p => (long)b.CopyMw(p));
        if (all == 0 || b.Spec.Layer != Layer.Country) return below;
        var sum = new long[below.Length];
        foreach (var p in b.Places)
        {
            if (p.Copy == 0) continue;
            var mix = PlanMix(b, p, below);
            for (int c = 0; c < sum.Length; c++) sum[c] += (long)b.CopyMw(p) * mix[c];
        }
        return sum.Select(n => (int)(n / all)).ToArray();
    }

    // ---- Spielstand ----

    internal sealed record Data(bool Known, long[] Mind, int[] Level, int[] Heat, long[] Shut, bool[] Open, bool[] Loyal, long Owed, long Missing, long Spent, int[][] Mix, long[]? Extra = null);
    internal Data Save() => new(Known, (long[])_mind.Clone(), (int[])_level.Clone(), (int[])_heat.Clone(), (long[])_shutUntil.Clone(), (bool[])_open.Clone(), (bool[])_loyal.Clone(), _owed, _missing, Spent, _mix.OrderBy(m => m.Key).Select(m => new[] { m.Key }.Concat(m.Value).ToArray()).ToArray(), (long[])_extra.Clone());
    internal void Load(Data d)
    {
        (Known, _owed, _missing, Spent) = (d.Known, d.Owed, d.Missing, d.Spent);
        Fill(d.Mind, _mind); Fill(d.Level, _level); Fill(d.Heat, _heat); Fill(d.Shut, _shutUntil); Fill(d.Open, _open); Fill(d.Loyal, _loyal); Fill(d.Extra ?? [], _extra);
        for (int i = 0; i < Count; i++) { _level[i] = Math.Clamp(_level[i], 0, StandingRules.Lift.Length - 1); (_mind[i], _extra[i], _heat[i]) = (Math.Clamp(_mind[i], -100 * Point, 100 * Point), Math.Clamp(_extra[i], 0, 200 * Point), Math.Max(0, _heat[i])); }
        foreach (var m in d.Mix ?? []) if (m.Length == OnlyCoal.Length + 1) _mix[m[0]] = m[1..].Select(x => Math.Clamp(x, 0, 1000)).ToArray();
        static void Fill<T>(T[] from, T[] to) => Array.Copy(from, to, Math.Min(from.Length, to.Length));
    }
}

public sealed partial class World
{
    /// <summary>
    /// Redet diese Stadt über Verträge mit dir? Ist ihre Gruppe schlecht auf dich zu sprechen, kommt kein neues Angebot. Laufende Verträge bleiben,
    /// und die erste Stadt, die sich meldet, tut das immer.
    /// </summary>
    public bool Welcome(City c) => c.Contract != null || Realm.Standing.IsOpen(Factions.Of(c.Type)) || c == _cities[ContractRules.CityAt(0, _cities.Count)];
    /// <summary>Die Meinung ändert sich, ohne dass das Netz neu gerechnet wird. Der Preis im Angebot geht trotzdem mit.</summary>
    void FreshOffers() { foreach (var c in _cities) if (c.Offer is { } o && o.Price != LoyalPrice(c)) c.Offer = o with { Price = LoyalPrice(c) }; }
    /// <summary>Wer dir vertraut, zahlt mehr.</summary>
    public int LoyalPrice(City c) => c.OfferPrice * (100 + StandingRules.LoyalPricePercent * Realm.Standing.Loyalty(Factions.Of(c.Type)) / 100) / 100;
}
