namespace Fabrik.Sim;

// Ansehen: Jede Gruppe hat eine Meinung von -100 bis 100. Sie folgt langsam dem, was die Firma wirklich tut, auf allen Ebenen zusammen.
// Eine Kampagne hebt sie darüber hinaus, aber nur bis zum Zugang, nie bis zur Treue. Sie kostet, solange sie läuft, und hört sie auf, sinkt die Meinung wieder.

/// <summary>Stellschrauben des Ansehens. Hergeleitet in ansehen-modell/ im Projektordner.</summary>
public static class StandingRules
{
    /// <summary>Ab hier gibt es Verträge. Wieder zu ist die Tür erst etwas darunter, sonst klappert sie.</summary>
    public const int Access = 10, Shut = 7;
    /// <summary>Ab hier bringt eine Gruppe ihren Vorteil mit, darunter ist er wieder weg.</summary>
    public const int Loyal = 45, Unloyal = 40;
    /// <summary>Treue Kunden zahlen mehr, bei LoyalFull am meisten.</summary>
    public const int LoyalFull = 58, LoyalPricePercent = 30, LoyalPlacePercent = 15;
    /// <summary>So viele Sekunden braucht die Meinung für zwei Drittel des Wegs.</summary>
    public const int Seconds = 750;

    /// <summary>So viele Punkte hebt eine Kampagne je Stufe: keine, klein, mittel, groß. Höher als CampaignTop kommt sie nie.</summary>
    public static readonly int[] Lift = [0, 40, 75, 100];
    public static readonly string[] LevelNames = ["Keine", "Klein", "Mittel", "Groß"];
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
    readonly long[] _mind = Fresh();
    readonly int[] _level = new int[Count], _heat = new int[Count];
    readonly long[] _shutUntil = new long[Count];
    readonly bool[] _open = new bool[Count], _loyal = new bool[Count], _paused = new bool[Count];
    long _owed;    // Rest unter einem Dollar, in Sechzigsteln
    long _missing; // Gedächtnis für Ausfälle, in Millionsteln des Bedarfs
    static long[] Fresh() { var m = new long[Count]; m[(int)Faction.Towns] = 20 * Point; return m; }

    /// <summary>Leute haben erst eine Meinung, wenn die Firma mehr als ein Dorf versorgt. Einmal bekannt bleibt bekannt.</summary>
    public bool Known { get; private set; }
    public readonly Deeds Deeds = new();
    /// <summary>Bezahlt für Kampagnen, alles zusammen.</summary>
    public long Spent { get; private set; }

    public bool Exists(Faction f) => Known && (Factions.Of(f).From is not { } layer || realm[layer] != null);
    public IEnumerable<FactionInfo> Present => Factions.All.Where(f => Exists(f.Faction));
    public int OpinionOf(Faction f) => (int)(_mind[(int)f] / Point);
    /// <summary>Verkauft sie Verträge an uns, oder ist die Tür zu?</summary>
    public bool IsOpen(Faction f) => Factions.Of(f).Always || _open[(int)f];
    public bool IsLoyal(Faction f) => _loyal[(int)f];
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
            if (realm.Top == null && !w.ContractsKnown && w.Cities.Count(c => c.Connected) < 2) return;
            Known = true;
        }
        Look();
        bool changed = false;
        foreach (var info in Factions.All)
        {
            var f = info.Faction; int i = (int)f;
            if (!Exists(f)) continue;
            int lift = Campaign(f);
            long target = Math.Clamp(Natural(f) + lift, -100, 100) * Point;
            _mind[i] += (target - _mind[i]) / StandingRules.Seconds;
            _open[i] = _mind[i] >= (_open[i] ? StandingRules.Shut : StandingRules.Access) * Point;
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
        // Die Fabrik selbst. Mix der Ebene darunter in Tausendsteln, Baupläne machen Strom wie das Vorbild
        var below = new long[Deeds.Worth.Length];
        w.AddMix(below);
        long kw = 0;
        for (int c = 0; c < below.Length; c++) { Deeds.Worth[c] += World.IncomeAt(1000) * below[c] / 1000; kw += below[c]; }
        if (kw == 0) (below[(int)PowerClass.Coal], kw) = (1, 1);
        foreach (var b in realm.Boards)
        {
            var mw = new long[below.Length];
            for (int k = 0; k < b.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) is { } c) mw[(int)c] += b.MwOf[k];
            long copied = b.MwOf[(int)StationKind.Copy];
            foreach (var p in b.Places) if (p.Own && !p.IsHome) copied += p.TakenMw;
            long all = 0;
            for (int c = 0; c < mw.Length; c++) { mw[c] += copied * below[c] / kw; Deeds.Worth[c] += mw[c] * b.MeanPrice / 60; all += mw[c]; }
            if (all > 0) (below, kw) = (mw, all);
            foreach (var p in b.Places) if (p.Connected && !p.Own) { wanted += p.DemandMw; missing += Math.Max(0, p.DemandMw - p.SuppliedMw); }
        }
        long sum = Math.Max(1, Deeds.Worth.Sum());
        for (int c = 0; c < Deeds.Worth.Length; c++) Deeds[(Reason)c] = (int)(Deeds.Worth[c] * 100 / sum);

        if (wanted > 0) _missing += (missing * 1_000_000 / wanted - _missing) / StandingRules.DarkSeconds;
        Deeds[Reason.Steady] = (int)Math.Max(-100, 100 - _missing / 1000);

        if (realm.Top is not { } top) return;
        long price = 0, sold = 0, bought = 0, live = 0, lit = 0;
        foreach (var p in top.Places)
        {
            if (p.Own) continue;
            int step = realm.Rivals.PriceStepOf(top.Spec.Layer, p.Index);
            price += (long)p.SuppliedMw * -step; sold += p.SuppliedMw; bought += p.BoughtMw;
            live += p.DayMw;
            lit += (long)p.DayMw * p.RivalPermille / 1000 + (p.Connected && p.FullyLit ? p.YourDayMw : 0);
        }
        Deeds[Reason.Price] = sold == 0 ? 0 : (int)(price * 100 / sold);
        Deeds[Reason.Dependent] = sold == 0 ? 0 : (int)Math.Min(100, bought * 400 / sold);
        Deeds[Reason.Everyone] = live == 0 ? 0 : (int)(lit * 100 / live);
        Deeds[Reason.Alone] = Math.Clamp((realm.Rivals.YourPercent(top) - 40) * 100 / 60, 0, 100);
        long made = 0, most = 0; int kinds = 0;
        for (int k = 0; k < top.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) != null) made += top.MwOf[k];
        for (int k = 0; k < top.MwOf.Length; k++) if (Factions.ClassOf((StationKind)k) != null && top.MwOf[k] * 25L >= Math.Max(1, made)) kinds++;
        Deeds[Reason.Variety] = Math.Clamp((kinds - 1) * 20, 0, 100);
        Deeds[Reason.Crowd] = top.CrowdPercent;
        most = sold * top.MeanPrice / 60;
        Deeds[Reason.Profit] = most == 0 ? 0 : (int)Math.Clamp(top.IncomePerMinute * 100 / most, -100, 100);
        Deeds[Reason.Sea] = made == 0 ? 0 : (int)Math.Min(100, top.MwOf[(int)StationKind.Oil] * 300L / made);
        Deeds[Reason.Orbit] = Math.Min(100, top.Satellites * 10);
    }

    // ---- Spielstand ----

    internal sealed record Data(bool Known, long[] Mind, int[] Level, int[] Heat, long[] Shut, bool[] Open, bool[] Loyal, long Owed, long Missing, long Spent);
    internal Data Save() => new(Known, (long[])_mind.Clone(), (int[])_level.Clone(), (int[])_heat.Clone(), (long[])_shutUntil.Clone(), (bool[])_open.Clone(), (bool[])_loyal.Clone(), _owed, _missing, Spent);
    internal void Load(Data d)
    {
        (Known, _owed, _missing, Spent) = (d.Known, d.Owed, d.Missing, d.Spent);
        Fill(d.Mind, _mind); Fill(d.Level, _level); Fill(d.Heat, _heat); Fill(d.Shut, _shutUntil); Fill(d.Open, _open); Fill(d.Loyal, _loyal);
        for (int i = 0; i < Count; i++) { _level[i] = Math.Clamp(_level[i], 0, StandingRules.Lift.Length - 1); _mind[i] = Math.Clamp(_mind[i], -100 * Point, 100 * Point); }
        static void Fill<T>(T[] from, T[] to) => Array.Copy(from, to, Math.Min(from.Length, to.Length));
    }
}
