namespace Fabrik.Sim;

// Konkurrenten: Ab dem Land versorgen auch andere Firmen Orte. Jede hat an jedem Ort einen Anteil der Kunden, und Kunden gehen langsam dorthin,
// wo das bessere Angebot ist: Preis, Ansehen, Gewohnheit. Gekämpft wird nur so, niemand macht etwas kaputt.
// Drei Wege führen an ihnen vorbei: Kunden abwerben, die Firma kaufen oder sich mit ihr verbünden.

/// <summary>Stellschrauben der Konkurrenz. Alles relativ zu Preisen und Größen der Ebenen, damit es mitwächst.</summary>
public static class RivalRules
{
    /// <summary>Deine Preise: günstig, normal, teuer.</summary>
    public const int PriceStep = 15, PointsPerPercent = 2;
    public static readonly TextList PriceNames = ["Günstig", "Normal", "Teuer"];
    /// <summary>Billiger Strom lässt Orte schneller wachsen, teurer langsamer.</summary>
    public const int CheapGrowth = 20, DearGrowth = -30;

    /// <summary>Gewohnheit: Wer immer Strom liefert, dem bleiben die Kunden. Wer sie im Dunkeln sitzen lässt, verliert sie viel schneller.</summary>
    public const int HabitTop = 25, HabitLow = -40, HabitPerMinute = 1, DarkPerMinute = 8;
    /// <summary>
    /// Erst nach so vielen Sekunden Licht gilt ein Ort beim Kaufen als wirklich versorgt. Dunkelheit zählt doppelt zurück. Und so lange erinnern sich
    /// Leute, denen man die Leitung gekappt hat: Solange zählt ihre Dunkelheit weiter fürs Ansehen.
    /// </summary>
    public const int ServedSeconds = 300, RememberSeconds = 1200;
    /// <summary>So viele Punkte bringt es einer Firma, dort zu Hause zu sein.</summary>
    public const int AtHome = 20;
    /// <summary>So viele Punkte Vorsprung verdoppeln die Kunden.</summary>
    public const int PointsToDouble = 14;

    /// <summary>Anteile in Millionsteln. So schnell wandern Kunden höchstens, in zehn Sekunden.</summary>
    public const int All = 1_000_000, Fastest = 6_700, Slowness = 30, HandOver = 10_000;
    /// <summary>Mit weniger lohnt sich ein Ort nicht, dann zieht sich eine Firma zurück.</summary>
    public const int Least = 80_000, LastOnes = 100_000, WorthIt = 200_000, StillWorthIt = 130_000, FirstShare = 30_000, PerPlace = 2;

    /// <summary>So schnell wächst ein Ort durch andere Firmen, in Prozent, und so weit. Ganz fertig wird er nur, wo du, ein Partner oder eine deiner Firmen führt.</summary>
    public const int GrowthPercent = 60, GrowthTop = 700_000;
    /// <summary>Die nächsten Orte gehören am Anfang dir, erst wenn sie angeschlossen sind, kommen andere.</summary>
    public const int YoursFirst = 2;

    /// <summary>Gewinn der Firmen in Prozent ihrer Einnahmen, und was ein Kampfpreis davon wieder auffrisst.</summary>
    public const int Margin = 20, FightCost = 40, FightMinutes = 15, PurseMinutes = 60;
    /// <summary>Ab diesem Anteil von dir macht sie Kampfpreise, erst deutlich darunter hört sie wieder auf.</summary>
    public const int FightFrom = 250_000, FightUntil = 200_000;
    public const int MoveMinutes = 25, NoticeMinutes = 5;

    /// <summary>Wer verkauft, will so viele Minuten seiner Einnahmen. Und nur an jemanden, der doppelt so groß ist und genug versorgt.</summary>
    public const int PriceMinutes = 45, BuyFrom = 40, BuyTimes = 2;
    /// <summary>Ab diesem Verhältnis schlägt eine Firma ein Bündnis nicht aus, darunter kündigt sie es.</summary>
    public const int PartnerFrom = 35, PartnerUntil = 15, PartnerBreak = 40;

    /// <summary>
    /// Strom von anderen, wenn sonst das Licht ausginge: höchstens so viel Prozent vom Bedarf, so viel Prozent vom Preis. Er überbrückt nur:
    /// Nach BridgeSeconds ist Schluss, und erst wer wieder doppelt so lange selbst liefert, bekommt neuen. So lebt niemand davon, und keiner verdient daran.
    /// </summary>
    public const int TradeTop = 25, TradeCost = 200, TradeCostPartner = 125, BridgeSeconds = 300;

    /// <summary>So viel Prozent der Ebene müssen vor der Prüfung du, deine Partner und deine Firmen versorgen.</summary>
    public static int ExamPercent(Difficulty d) => d switch { Difficulty.Easy => 50, Difficulty.Hard => 65, _ => 60 }; // mit 70 reichten günstige Preise allein auf dem Planeten oft knapp nicht
    public static int PacePercent(Difficulty d) => d switch { Difficulty.Easy => 160, Difficulty.Hard => 65, _ => 100 };
    /// <summary>So viel zahlen die Orte für Strom.</summary>
    public static int PayPercent(Difficulty d) => d switch { Difficulty.Easy => 135, Difficulty.Hard => 85, _ => 100 };
}

/// <summary>Die Nummern stehen im Spielstand.</summary>
public enum RivalState : byte { Waiting, Active, Partner, Owned }

/// <summary>Eine andere Stromfirma.</summary>
public sealed class Rival(RivalInfo info, int index)
{
    public readonly RivalInfo Info = info;
    public readonly int Index = index;
    public RivalState State { get; internal set; }
    /// <summary>Kunden je Ebene und Ort in Millionsteln, null = dort ist sie nicht.</summary>
    internal readonly int[]?[] Shares = new int[]?[Layers.All.Count];
    /// <summary>Je Ebene der Ort, an dem sie angefangen hat, -1 = keiner.</summary>
    internal readonly int[] HomeAt = [-1, -1, -1];
    /// <summary>Ihre Kasse in Dollar.</summary>
    public long Purse { get; internal set; }
    internal int Mood; // Verhältnis in Tausendsteln
    /// <summary>-100 bis 100, wie sie zu dir steht.</summary>
    public int Relation => Mood / 1000;
    internal int Trade; // geglättet, was du bei ihr kaufst, in Millionsteln ihrer Leistung
    internal long NextMove;
    /// <summary>Hierhin will sie als Nächstes, -1 = nirgendwohin. Kommt sie, dann zu diesem Tick.</summary>
    public int Target { get; internal set; } = -1;
    public long EnterAt { get; internal set; }
    internal int Fights; // Bit je Ort der obersten Ebene, an dem sie gerade Kampfpreise macht

    public bool IsOn(Layer l) => Shares[(int)l] != null;
    /// <summary>Anteil der Kunden an einem Ort, in Tausendsteln.</summary>
    public int ShareAt(Layer l, int place) => (Shares[(int)l]?[place] ?? 0) / 1000;
    public bool IsHomeAt(Layer l, int place) => HomeAt[(int)l] == place;
    public bool FightsAt(int place) => (Fights >> place & 1) != 0;
    /// <summary>Tritt sie gegen dich an?</summary>
    public bool Competes => State == RivalState.Active;
}

/// <summary>Warum ein Kauf oder ein Bündnis nicht geht.</summary>
public enum DealLimit : byte { None, NotHere, NeverSells, Exam, TooSmall, NotTwice, Asks, StillStrong, Money, Relation, OnePartner, Unproven }

/// <summary>Was jemand an einem Ort in die Waagschale legt, in Punkten.</summary>
public readonly record struct Bid(int Price, int Opinion, int Habit, int Home, int Fight) { public int Sum => Price + Opinion + Habit + Home + Fight; }

/// <summary>Die Nummern stehen im Spielstand, Neues nur hinten anhängen.</summary>
public enum NewsKind : byte { Arrived, Climbed, Plans, Entered, StaysAway, Left, YouLead, TheyLead, Fight, FightEnds, Bought, Partner, PartnerEnds, Loyal, Unloyal, Hot, Scandal, FightOver }

/// <summary>Eine Meldung. Firma, Ort und Gruppe sind Nummern, -1 = keine.</summary>
public readonly record struct MarketNews(long Tick, NewsKind Kind, int Firm, int Layer, int Place, int Faction);

public sealed class Rivals
{
    readonly Realm _realm;
    public readonly IReadOnlyList<Rival> All = RivalTable.All.Select((r, i) => new Rival(r, i)).ToArray();
    readonly int[]?[] _price = new int[]?[Layers.All.Count], _habit = new int[]?[Layers.All.Count], _bridge = new int[]?[Layers.All.Count]; // Gewohnheit in Tausendsteln, Zukauf in halben Sekunden
    readonly int[]?[] _since = new int[]?[Layers.All.Count]; // so viele Sekunden hat ein Ort schon Licht von dir, unter null: so lange ist deine Leitung schon ab
    readonly int[]?[] _was = new int[]?[Layers.All.Count];   // so groß war ein Ort, bevor du dort selbst gebaut hast
    /// <summary>Kauft Strom bei anderen, bevor es irgendwo dunkel wird.</summary>
    public bool Trades { get; internal set; } = true;
    /// <summary>Was der Zukauf und deine Firmen bisher gebracht oder gekostet haben.</summary>
    public long FirmIncome { get; private set; }
    internal Rivals(Realm realm) => _realm = realm;

    Difficulty Difficulty => _realm.World.Difficulty;
    const int StepSeconds = 10;

    /// <summary>Alle, die es auf dieser Ebene gibt.</summary>
    public IEnumerable<Rival> On(Layer l) => All.Where(r => r.IsOn(l));

    // ---- Wer versorgt was ----

    /// <summary>Dein Anteil der Kunden an einem Ort in Millionsteln, auch wenn er noch kein Kabel hat.</summary>
    int YoursAt(Layer l, int place) { int left = RivalRules.All; foreach (var r in All) left -= r.Shares[(int)l]?[place] ?? 0; return left; }
    /// <summary>Dein Anteil in Tausendsteln, ohne Leitung 0. In einer eigenen Region so viel, wie dort schon steht.</summary>
    public int YourShareAt(Board b, Place p) => Yours(b, p) / 1000;
    int Yours(Board b, Place p) => p.Own ? OwnShare(b, p) : p.Connected ? YoursAt(b.Spec.Layer, p.Index) : 0;

    /// <summary>So viel Strom braucht ein Ort, in MW. Baust du dort selbst, verschwinden die Leute nicht, die es schon gab.</summary>
    long MarketMw(Board b, Place p)
    {
        int size = p.Own && _was[(int)b.Spec.Layer] is { } was ? Math.Max(p.Size, was[p.Index]) : p.Size;
        return p.Site.StartMw + (long)(p.Site.GoalMw - p.Site.StartMw) * size / Place.Full;
    }
    /// <summary>So groß war ein Ort im Land, bevor du dort selbst gebaut hast.</summary>
    internal int SizeBefore(Place p) => _was[(int)Layer.Country]?[p.Index] ?? 0;
    /// <summary>So viel davon versorgt deine eigene Region dort schon, in Millionsteln.</summary>
    int OwnShare(Board b, Place p) => (int)Math.Min(RivalRules.All, (long)p.Site.GoalMw * p.Size / Place.Full * RivalRules.All / Math.Max(1, MarketMw(b, p)));

    /// <summary>Wer an einem Ort die meisten Kunden hat. Null heißt du, solange es dort Strom gibt.</summary>
    public Rival? LeaderAt(Board b, Place p)
    {
        int most = p.Connected || p.Own ? YoursAt(b.Spec.Layer, p.Index) : 0; Rival? best = null;
        foreach (var r in All) if (r.Shares[(int)b.Spec.Layer] is { } s && s[p.Index] > most) (most, best) = (s[p.Index], r);
        return best;
    }

    long MwAt(Board b, Place p, int share) => MarketMw(b, p) * share / RivalRules.All;
    public int MwOf(Rival r, Layer l) => r.Shares[(int)l] is { } s && _realm[l] is { } b ? (int)b.Places.Sum(p => MwAt(b, p, s[p.Index])) : 0;
    long RevenueOf(Rival r, Layer l) => r.Shares[(int)l] is { } s && _realm[l] is { } b ? b.Places.Sum(p => MwAt(b, p, s[p.Index]) * p.Site.Price * r.Info.PricePercent / 100 / 60) : 0;
    /// <summary>Einnahmen je Minute auf allen Ebenen.</summary>
    public long RevenueOf(Rival r) => Layers.All.Sum(l => RevenueOf(r, l.Layer));

    /// <summary>Anteil am ganzen Bedarf einer Ebene in Prozent. Die Heimat zählt nicht mit.</summary>
    int Percent(Board b, Func<Place, int> share)
    {
        long mine = 0, all = 0;
        foreach (var p in b.Places) if (!p.IsHome) { all += MarketMw(b, p); mine += MwAt(b, p, share(p)); }
        return all == 0 ? 0 : (int)(mine * 100 / all);
    }
    public int YourPercent(Board b) => Percent(b, p => Yours(b, p));
    /// <summary>Dasselbe, aber nur, wo die Leute schon ein paar Minuten lang wirklich Strom von dir haben. Leitungen allein beeindrucken beim Kaufen niemanden.</summary>
    int ServedPercent(Board b) => Percent(b, p => p.Own || _since[(int)b.Spec.Layer]?[p.Index] >= RivalRules.ServedSeconds ? Yours(b, p) : 0);
    public int PercentOf(Rival r, Board b) => r.Shares[(int)b.Spec.Layer] is { } s ? Percent(b, p => s[p.Index]) : 0;
    /// <summary>Du, deine Partner und deine Firmen zusammen.</summary>
    public int AlliedPercent(Board b) => Percent(b, p => Yours(b, p) + All.Sum(r => r.State is RivalState.Partner or RivalState.Owned ? r.Shares[(int)b.Spec.Layer]?[p.Index] ?? 0 : 0));
    public int ExamPercent => RivalRules.ExamPercent(Difficulty);
    /// <summary>Diese Orte führt eine fremde Firma. Solange das so ist, wachsen sie nicht zu Ende.</summary>
    public IEnumerable<Place> HeldPlaces(Board b) => b.Places.Where(p => !p.Built && !p.Own && LeaderAt(b, p) is { State: RivalState.Active });

    // ---- Preise ----

    /// <summary>Während einer Prüfung wechselt kein Kunde die Firma. Dafür bleiben auch die Preise, sonst nähme man dann einfach mehr.</summary>
    public bool PricesFixed(Board b) => IsFrozen(b);
    /// <summary>-1 günstig, 0 normal, 1 teuer.</summary>
    public int PriceStepOf(Layer l, int place) => _price[(int)l]?[place] ?? 0;
    internal bool SetPrice(int layer, int place, int step)
    {
        if (step is < -1 or > 1 || layer < 0 || layer >= _price.Length || _realm[(Layer)layer] is not { } b || place < 0 || place >= b.Places.Count || b.Places[place].Own || IsFrozen(b)) return false;
        Ready(b);
        if (_price[layer]![place] == step) return false;
        _price[layer]![place] = step;
        return true;
    }

    // ---- Angebote ----

    /// <summary>-40 bis 25: So sehr haben sich die Leute an dich gewöhnt.</summary>
    public int HabitAt(Layer l, int place) => (_habit[(int)l]?[place] ?? 0) / 1000;
    /// <summary>So viele Sekunden könnten andere hier noch aushelfen.</summary>
    public int BridgeAt(Layer l, int place) => (_bridge[(int)l]?[place] ?? 0) / 2;
    public Bid YourBid(Board b, Place p)
    {
        var l = b.Spec.Layer;
        return new(-PriceStepOf(l, p.Index) * RivalRules.PriceStep * RivalRules.PointsPerPercent, _realm.Standing.OpinionOf(Factions.Of(p.Type)) / 2, HabitAt(l, p.Index), 0, 0);
    }
    public Bid BidOf(Rival r, Board b, Place p) => new((100 - r.Info.PricePercent) * RivalRules.PointsPerPercent, r.Info.OpinionOf(Factions.Of(p.Type)) / 2, r.Info.Steady,
        r.IsHomeAt(b.Spec.Layer, p.Index) ? RivalRules.AtHome : 0, b == _realm.Top && r.FightsAt(p.Index) ? r.Info.Fight : 0);

    /// <summary>Alle PointsToDouble Punkte doppelt so viele Kunden, dazwischen gerade Linien.</summary>
    static long Weight(int points)
    {
        int at = Math.Clamp(points, -140, 140) + 140, whole = at / RivalRules.PointsToDouble, rest = at % RivalRules.PointsToDouble;
        return (1000L + 1000L * rest / RivalRules.PointsToDouble) << whole;
    }

    /// <summary>So viele Kunden hätte diese Firma hier irgendwann, in Millionsteln.</summary>
    long Expected(Rival r, Board b, Place p)
    {
        long mine = Weight(BidOf(r, b, p).Sum), all = mine + (p.Connected ? Weight(YourBid(b, p).Sum) : 0), free = RivalRules.All;
        foreach (var o in All)
        {
            if (o == r || o.Shares[(int)b.Spec.Layer] is not { } s || s[p.Index] == 0) continue;
            if (o.Competes) all += Weight(BidOf(o, b, p).Sum); else free -= s[p.Index];
        }
        return free * mine / all;
    }

    // ---- Einmal je Sekunde, vor dem Brett ----

    /// <summary>In der Prüfung steht der Markt still.</summary>
    static bool IsFrozen(Board b) => b.Exam is ExamState.Coming or ExamState.Running;

    internal void Step(Board b)
    {
        Ready(b);
        int l = (int)b.Spec.Layer;
        long tick = _realm.World.Tick;
        foreach (var p in b.Places) if (!p.Own) _was[l]![p.Index] = p.Size;
        Sell(b);
        if (tick / World.TicksPerSecond % StepSeconds == 0 && !IsFrozen(b))
        {
            foreach (var p in b.Places) { Accustom(b, p); Compete(b, p); }
            foreach (var r in All)
            {
                if (r.Shares[l] == null) continue;
                Earn(r, b);
                if (b != _realm.Top) continue;
                Feel(r, b);
                if (r.Competes && b.Exam != ExamState.Passed) { Fight(r, b); Move(r, b); continue; }
                if (r.Competes && r.Target >= 0 && r.Target < b.Places.Count) Note(NewsKind.StaysAway, r.Index, l, r.Target); // die Ebene ist entschieden, der angekündigte Besuch fällt aus
                (r.Fights, r.Target) = (0, -1);
            }
        }
        foreach (var p in b.Places) Set(b, p);
    }

    /// <summary>Welche Orte ohne dich fertig sind, und ob für die Prüfung genug Kunden an dir hängen.</summary>
    internal void Judge(Board b)
    {
        foreach (var p in b.Places) p.Held = IsHeld(p, LeaderAt(b, p));
        b.MarketReady = AlliedPercent(b) >= ExamPercent;
    }

    /// <summary>Was der Rechenkern an den Orten braucht.</summary>
    void Set(Board b, Place p)
    {
        if (p.Own) { (p.RivalPermille, p.PricePercent, p.GrowthPercent, p.TradePercent) = (0, 100, 100, 0); return; }
        int l = (int)b.Spec.Layer, step = _price[l]![p.Index];
        p.RivalPermille = 1000 - YoursAt(b.Spec.Layer, p.Index) / 1000;
        p.PricePercent = (100 + step * RivalRules.PriceStep + StandingRules.LoyalPlacePercent * _realm.Standing.Loyalty(Factions.Of(p.Type)) / 100) * RivalRules.PayPercent(Difficulty) / 100;
        var leader = LeaderAt(b, p);
        p.GrowthPercent = leader != null ? 0 : 100 + (step < 0 ? RivalRules.CheapGrowth : step > 0 ? RivalRules.DearGrowth : 0);
        if (leader != null && !IsFrozen(b)) b.GrowBy(p, RivalRules.GrowthPercent, leader.Competes ? RivalRules.GrowthTop : Place.Full, leader.State == RivalState.Owned);
        ref int bridge = ref _bridge[l]![p.Index];
        if (p.BoughtMw > 0) bridge = Math.Max(0, bridge - 2); else if (p.Connected && p.FullyLit && p.SuppliedMw > 0) bridge = Math.Min(RivalRules.BridgeSeconds * 2, bridge + 1);
        var seller = Trades && bridge > 0 && p.Connected && !IsFrozen(b) && _realm.World.Money > (long)p.DemandMw * p.Site.Price / 60 ? SellerAt(b, p) : null;
        p.TradePercent = seller == null ? 0 : RivalRules.TradeTop;
        p.TradeCost = seller?.State == RivalState.Partner ? RivalRules.TradeCostPartner : RivalRules.TradeCost;
    }

    /// <summary>Wächst er gerade, durch dich oder durch die Firma, die ihn führt? Sonst muss man erst etwas für ihn tun.</summary>
    public bool Grows(Board b, Place p) => !p.Own && !p.Built && !p.Held && (LeaderAt(b, p) != null || p.Limit == PlaceLimit.None && p.FullyLit && p.BoughtMw == 0);
    /// <summary>Weiter wächst ein Ort nicht, den eine fremde Firma führt.</summary>
    static bool IsHeld(Place p, Rival? leader) => !p.Own && leader is { Competes: true } && p.Size >= RivalRules.GrowthTop && !p.Built;

    /// <summary>Beim ersten Mal auf einer Ebene: Wer ist schon da?</summary>
    void Ready(Board b)
    {
        int l = (int)b.Spec.Layer;
        if (_price[l] != null) return;
        (_price[l], _habit[l], _bridge[l], _since[l], _was[l]) = (new int[b.Places.Count], new int[b.Places.Count], new int[b.Places.Count], new int[b.Places.Count], b.Places.Select(p => p.Size).ToArray());
        long minute = World.TicksPerSecond * 60, pace = RivalRules.MoveMinutes * minute * RivalRules.PacePercent(Difficulty) / 100;
        var here = All.Where(r => r.Info.Layer == b.Spec.Layer).ToList();
        // Wer eine Ebene tiefer am stärksten geblieben ist, kommt mit
        if (l > 0 && All.Where(r => r.Competes && r.IsOn(b.Spec.Layer - 1)).MaxBy(r => MwOf(r, b.Spec.Layer - 1)) is { } strongest && MwOf(strongest, b.Spec.Layer - 1) > 0) here.Add(strongest);
        foreach (var r in All) (r.Target, r.Fights) = (-1, 0); // was auf der Ebene darunter noch geplant war, fällt aus
        for (int i = 0; i < here.Count; i++)
        {
            var r = here[i];
            bool climbs = r.Info.Layer != b.Spec.Layer, late = Difficulty == Difficulty.Easy && i == here.Count - 1;
            r.State = RivalState.Active; r.Shares[l] = new int[b.Places.Count];
            r.Trade = 0;
            if (!climbs) r.Mood = r.Info.Friendly * 1000;
            r.NextMove = _realm.World.Tick + pace * r.Info.PacePercent / 100 * (late ? 300 : 60 + 40 * i) / 100;
            int starts = late ? 0 : Difficulty == Difficulty.Hard && i == 0 ? 2 : 1;
            for (int n = 0; n < starts; n++)
            {
                var start = b.Places.Where(p => !p.Own && !p.Connected && p.Size == 0 && p.Index > RivalRules.YoursFirst && YoursAt(b.Spec.Layer, p.Index) == RivalRules.All)
                    .MaxBy(p => BidOf(r, b, p).Sum * 10 + p.Index * 40 + Chance(b, r, p.Index, 200));
                if (start == null) break;
                if (n == 0) r.HomeAt[l] = start.Index;
                r.Shares[l]![start.Index] = RivalRules.All;
                Note(climbs ? NewsKind.Climbed : NewsKind.Arrived, r.Index, l, start.Index);
            }
            r.Purse = Math.Max(r.Purse, RevenueOf(r, b.Spec.Layer) * RivalRules.FightMinutes * RivalRules.Margin / 100);
        }
    }

    /// <summary>Zufall aus Seed, Firma und Nummer, 0 bis unter „below“.</summary>
    static int Chance(Board b, Rival r, long number, int below) => (int)(Rng.Mix(Rng.Mix((ulong)(uint)b.Seed * 31 + (ulong)b.Spec.Layer) + (ulong)r.Index * 7919 + (ulong)number) % (ulong)below);

    /// <summary>Hatten die Leute hier schon Strom von dir und warten darauf, dass er wiederkommt?</summary>
    internal bool Remembers(Board b, Place p) => p.Earned > 0 && _since[(int)b.Spec.Layer]?[p.Index] > -RivalRules.RememberSeconds;

    void Accustom(Board b, Place p)
    {
        if (p.Own || !p.Connected && p.Earned == 0) return;
        ref int habit = ref _habit[(int)b.Spec.Layer]![p.Index];
        int change = !p.FullyLit ? -RivalRules.DarkPerMinute : p.BoughtMw > 0 || p.DemandMw == 0 ? 0 : RivalRules.HabitPerMinute;
        habit = Math.Clamp(habit + change * 1000 * StepSeconds / 60, RivalRules.HabitLow * 1000, RivalRules.HabitTop * 1000);
        ref int since = ref _since[(int)b.Spec.Layer]![p.Index];
        since = p.Connected ? Math.Clamp(Math.Max(0, since) + Math.Sign(change) * StepSeconds * (change < 0 ? 2 : 1), 0, RivalRules.ServedSeconds) : Math.Max(Math.Min(0, since) - StepSeconds, -RivalRules.RememberSeconds);
    }

    // ---- Kunden wandern ----

    /// <summary>Neue Kunden bekommst du nur, wenn du sie auch versorgen kannst, sogar am schlimmsten Abend.</summary>
    public static bool CanServe(Place p) => p.Connected && p.FullyLit && p.Firm && p.BoughtMw == 0;

    /// <summary>Baust du dort selbst eine Region, bleiben den anderen die Kunden, die sie noch nicht versorgt.</summary>
    void GiveWay(Board b, Place p)
    {
        int l = (int)b.Spec.Layer, i = p.Index;
        long room = RivalRules.All - OwnShare(b, p), held = RivalRules.All - YoursAt(b.Spec.Layer, i);
        if (held <= room) return;
        foreach (var r in All)
        {
            if (r.Shares[l] is not { } s || s[i] == 0) continue;
            s[i] = (int)(s[i] * room / held);
            if (s[i] == 0 && b == _realm.Top && r.State != RivalState.Owned) Note(NewsKind.Left, r.Index, l, i);
        }
    }

    void Compete(Board b, Place p)
    {
        int l = (int)b.Spec.Layer, i = p.Index;
        if (p.Own) { GiveWay(b, p); return; }
        bool serve = CanServe(p);
        long all = p.Connected ? Weight(YourBid(b, p).Sum) : 0, free = RivalRules.All, taken = 0;
        var before = LeaderAt(b, p);
        foreach (var r in All)
        {
            if (r.Shares[l] is not { } s || s[i] == 0) continue;
            if (r.State == RivalState.Owned && serve) s[i] = Math.Max(0, s[i] - RivalRules.HandOver);
            if (r.Competes) { all += Weight(BidOf(r, b, p).Sum); taken += s[i]; } else free -= s[i];
        }
        if (taken == 0)
        {
            // Wo sonst keiner ist, versorgen Partner und eigene Firmen allmählich alle
            if (!p.Connected) foreach (var r in All) if (r.Shares[l] is { } s && s[i] > 0) { s[i] += (int)Math.Min(free, RivalRules.Fastest); break; }
            return;
        }
        long up = 0, down = 0;
        var change = new int[All.Count];
        foreach (var r in All)
        {
            if (!r.Competes || r.Shares[l] is not { } s || s[i] == 0) continue;
            long target = free * Weight(BidOf(r, b, p).Sum) / all;
            int d = (int)Math.Clamp((target - s[i]) / RivalRules.Slowness, -RivalRules.Fastest, RivalRules.Fastest);
            if (target < RivalRules.Least && s[i] < RivalRules.Least && s[i] + d < RivalRules.Least) d = serve || !p.Connected || taken > s[i] ? -s[i] : d;
            change[r.Index] = d;
            if (d > 0) up += d; else down -= d;
        }
        if (up > free - taken + down) foreach (var r in All) if (change[r.Index] > 0) change[r.Index] = (int)(change[r.Index] * Math.Max(0, free - taken + down) / up);
        if (down > up && !serve && p.Connected) foreach (var r in All) if (change[r.Index] < 0) change[r.Index] = (int)(change[r.Index] * up / down);
        foreach (var r in All)
        {
            if (change[r.Index] == 0) continue;
            var s = r.Shares[l]!;
            s[i] += change[r.Index];
            if (s[i] > 0) continue;
            s[i] = 0;
            if (b == _realm.Top) { r.Fights &= ~(1 << i); Note(NewsKind.Left, r.Index, l, i); } // gekämpft wird nur oben
        }
        var after = LeaderAt(b, p);
        if (b != _realm.Top || before == after || !p.Connected) return;
        if (after == null) Note(NewsKind.YouLead, before!.Index, l, i); else if (before == null) Note(NewsKind.TheyLead, after.Index, l, i);
    }

    // ---- Was Firmen tun ----

    void Earn(Rival r, Board b)
    {
        long revenue = RevenueOf(r, b.Spec.Layer), profit = revenue * RivalRules.Margin / 100 * StepSeconds / 60;
        if (r.State == RivalState.Owned) { if (profit > 0) { _realm.Book(profit); FirmIncome += profit; } return; }
        r.Purse = Math.Min(r.Purse + profit, Math.Max(r.Purse, revenue * RivalRules.Margin / 100 * RivalRules.PurseMinutes));
    }

    /// <summary>Wie sie zu dir steht: von Natur aus, ob du sie unterbietest, ob du bei ihr kaufst und ob man mit dir rechnen muss.</summary>
    void Feel(Rival r, Board b)
    {
        var s = r.Shares[(int)b.Spec.Layer]!;
        int steps = 0, places = 0; long bought = 0;
        foreach (var p in b.Places)
        {
            if (p.Connected && !p.Own && s[p.Index] > 0) { steps += PriceStepOf(b.Spec.Layer, p.Index); places++; }
            if (p.BoughtMw > 0 && SellerAt(b, p) == r) bought += p.BoughtMw;
        }
        int mw = MwOf(r, b.Spec.Layer);
        r.Trade += (int)((Math.Min(200_000, bought * 1_000_000 / Math.Max(1, mw)) - r.Trade) / 120);
        int mood = places == 0 ? 0 : steps * (steps < 0 ? 30 : 20) / places;
        int respect = YourPercent(b) >= PercentOf(r, b) * RivalRules.BuyTimes && YourPercent(b) > 0 ? 20 : 0;
        long target = Math.Clamp(r.Info.Friendly + mood + respect + Math.Min(40, r.Trade / 2_500), -100, 100) * 1000L;
        r.Mood += (int)((target - r.Mood) / 60);
        if (r.State != RivalState.Partner || r.Relation >= RivalRules.PartnerUntil) return;
        r.State = RivalState.Active;
        Note(NewsKind.PartnerEnds, r.Index, (int)b.Spec.Layer);
        _realm.Refit();
    }

    /// <summary>Kampfpreise, wo du ihr Kunden nimmst. Sie kosten mehr, als sie bringen, also hält das nur, bis die Kasse leer ist.</summary>
    void Fight(Rival r, Board b)
    {
        if (r.Info.Fight == 0) return;
        var s = r.Shares[(int)b.Spec.Layer]!;
        foreach (var p in b.Places)
        {
            long revenue = MwAt(b, p, s[p.Index]) * p.Site.Price / 60, cost = revenue * RivalRules.FightCost / 100;
            bool here = p.Connected && !p.Own && s[p.Index] >= RivalRules.Least; int yours = YoursAt(b.Spec.Layer, p.Index);
            if (r.FightsAt(p.Index))
            {
                r.Purse -= cost * StepSeconds / 60;
                bool broke = r.Purse <= 0;
                if (here && yours >= RivalRules.FightUntil && !broke) continue;
                r.Purse = Math.Max(0, r.Purse);
                r.Fights &= ~(1 << p.Index);
                if (here) Note(broke ? NewsKind.FightEnds : NewsKind.FightOver, r.Index, (int)b.Spec.Layer, p.Index);
            }
            else if (here && yours >= RivalRules.FightFrom && r.Fights == 0 && r.Target < 0 && r.Purse >= cost * RivalRules.FightMinutes)
            {
                r.Fights |= 1 << p.Index;
                Note(NewsKind.Fight, r.Index, (int)b.Spec.Layer, p.Index);
            }
        }
    }

    /// <summary>Ab und zu will sie an einen neuen Ort. Das sagt sie vorher.</summary>
    void Move(Rival r, Board b)
    {
        var s = r.Shares[(int)b.Spec.Layer]!;
        long tick = _realm.World.Tick, minute = World.TicksPerSecond * 60;
        if (r.Target >= 0)
        {
            if (tick < r.EnterAt) return;
            var p = b.Places[r.Target];
            r.Target = -1;
            if (!MayEnter(r, b, p, RivalRules.StillWorthIt)) { Note(NewsKind.StaysAway, r.Index, (int)b.Spec.Layer, p.Index); return; }
            // Die ersten Kunden kommen von dir. Hast du hier keine, wirbt sie sie der Firma ab, die schon da ist
            int l = (int)b.Spec.Layer, missing = RivalRules.FirstShare - YoursAt(b.Spec.Layer, p.Index);
            if (missing > 0) All.Where(o => o.Competes && o != r && o.IsOn(b.Spec.Layer)).MaxBy(o => o.Shares[l]![p.Index])!.Shares[l]![p.Index] -= missing;
            s[p.Index] = RivalRules.FirstShare;
            if (r.HomeAt[(int)b.Spec.Layer] < 0) r.HomeAt[(int)b.Spec.Layer] = p.Index;
            r.Purse = Math.Max(0, r.Purse - MoveCost(p));
            Note(NewsKind.Entered, r.Index, (int)b.Spec.Layer, p.Index);
            return;
        }
        if (tick < r.NextMove) return;
        r.NextMove = tick + RivalRules.MoveMinutes * minute * RivalRules.PacePercent(Difficulty) / 100 * r.Info.PacePercent / 100;
        var best = b.Places.Where(p => MayEnter(r, b, p, RivalRules.WorthIt) && (r.Purse >= MoveCost(p) || s.All(x => x == 0)))
            .MaxBy(p => Expected(r, b, p) / 1000 + (PriceStepOf(b.Spec.Layer, p.Index) > 0 ? 300 : 0) + Chance(b, r, tick / minute * 64 + p.Index, 300));
        if (best == null) return;
        (r.Target, r.EnterAt) = (best.Index, tick + RivalRules.NoticeMinutes * minute);
        Note(NewsKind.Plans, r.Index, (int)b.Spec.Layer, best.Index);
    }
    static long MoveCost(Place p) => (long)p.DayMw * p.Site.Price / 60 * RivalRules.NoticeMinutes * RivalRules.Margin / 100;
    bool MayEnter(Rival r, Board b, Place p, int worth) => !p.Own && r.Shares[(int)b.Spec.Layer]![p.Index] == 0 && (p.Connected || p.Index > RivalRules.YoursFirst)
        && All.Count(o => o.Competes && o.ShareAt(b.Spec.Layer, p.Index) > 0) < RivalRules.PerPlace && Expected(r, b, p) >= worth;

    // ---- Strom von anderen ----

    /// <summary>Wer im Notfall liefert: ein Partner, sonst wer hier die meisten Kunden hat, sonst die größte Firm der Ebene.</summary>
    public Rival? SellerAt(Board b, Place p)
    {
        Rival? best = null; long most = -1;
        foreach (var r in All)
        {
            if (!r.IsOn(b.Spec.Layer) || r.State is not (RivalState.Active or RivalState.Partner)) continue;
            int mw = MwOf(r, b.Spec.Layer);
            if (mw == 0) continue;
            long rank = (r.State == RivalState.Partner ? 1L << 50 : 0) + ((long)r.Shares[(int)b.Spec.Layer]![p.Index] << 24) + mw / Math.Max(1, b.Spec.Scale);
            if (rank > most) (most, best) = (rank, r);
        }
        return best;
    }

    /// <summary>Was in der letzten Sekunde zugekauft wurde, füllt die Kasse des Verkäufers.</summary>
    void Sell(Board b)
    {
        foreach (var p in b.Places)
            if (p.BoughtMw > 0 && SellerAt(b, p) is { } r) r.Purse += (long)p.BoughtMw * p.Site.Price * p.PricePercent / 100 * (p.TradeCost - 100) / 100 / 3600;
    }

    // ---- Kaufen und verbünden ----

    /// <summary>Auf dieser Ebene wird mit ihr verhandelt.</summary>
    public Layer? HighestOf(Rival r) { for (int l = Layers.All.Count - 1; l >= 0; l--) if (r.Shares[l] != null) return (Layer)l; return null; }

    /// <summary>So viel verlangt sie für alles.</summary>
    public long PriceOf(Rival r)
    {
        if (HighestOf(r) is not { } l || _realm[l] is not { } b) return 0;
        long whole = b.Places.Where(p => !p.IsHome).Sum(p => MarketMw(b, p) * p.Site.Price / 60);
        long revenue = Math.Max(RevenueOf(r), whole / 12);
        return revenue * RivalRules.PriceMinutes * r.Info.ValuePercent / 100 * (100 - GiftOf(Perk.Firms)) / 100;
    }

    public DealLimit WhyNotBuy(Rival r)
    {
        if (r.State is not (RivalState.Active or RivalState.Partner) || HighestOf(r) is not { } l || _realm[l] is not { } b) return DealLimit.NotHere;
        if (!r.Info.Sells) return DealLimit.NeverSells;
        if (IsFrozen(b)) return DealLimit.Exam;
        int yours = ServedPercent(b), theirs = PercentOf(r, b);
        if (yours < RivalRules.BuyFrom) return YourPercent(b) < RivalRules.BuyFrom ? DealLimit.TooSmall : DealLimit.Unproven;
        if (yours < theirs * RivalRules.BuyTimes) return YourPercent(b) < theirs * RivalRules.BuyTimes ? DealLimit.NotTwice : DealLimit.Unproven;
        if (theirs >= r.Info.SellsBelow) return DealLimit.StillStrong;
        if (r.Info.Asks is { } asks && _realm.Standing.OpinionOf(asks.Faction) < asks.Opinion) return DealLimit.Asks;
        return _realm.World.CanAfford(PriceOf(r)) ? DealLimit.None : DealLimit.Money;
    }

    internal bool Buy(int firm)
    {
        if (firm < 0 || firm >= All.Count || WhyNotBuy(All[firm]) != DealLimit.None) return false;
        var r = All[firm];
        _realm.Book(-PriceOf(r));
        r.State = RivalState.Owned;
        (r.Purse, r.Target, r.Fights) = (0, -1, 0);
        Note(NewsKind.Bought, firm, (int)HighestOf(r)!);
        _realm.Refit();
        return true;
    }

    public DealLimit WhyNotPartner(Rival r)
    {
        if (r.State != RivalState.Active || HighestOf(r) is not { } l || _realm[l] is not { } b || b != _realm.Top) return DealLimit.NotHere;
        if (IsFrozen(b)) return DealLimit.Exam;
        if (All.Any(o => o.State == RivalState.Partner && o.IsOn(l))) return DealLimit.OnePartner; // zwei wären ein Kartell
        return r.Relation < RivalRules.PartnerFrom ? DealLimit.Relation : DealLimit.None;
    }

    public DealLimit WhyNotEnd(Rival r) => r.State != RivalState.Partner ? DealLimit.NotHere : HighestOf(r) is { } l && _realm[l] is { } b && IsFrozen(b) ? DealLimit.Exam : DealLimit.None;

    internal bool SetPartner(int firm, bool on)
    {
        if (firm < 0 || firm >= All.Count) return false;
        var r = All[firm];
        if ((on ? WhyNotPartner(r) : WhyNotEnd(r)) != DealLimit.None) return false;
        r.State = on ? RivalState.Partner : RivalState.Active;
        if (on) (r.Target, r.Fights) = (-1, 0); else r.Mood = Math.Max(-100_000, r.Mood - RivalRules.PartnerBreak * 1000);
        Note(on ? NewsKind.Partner : NewsKind.PartnerEnds, firm, (int)HighestOf(r)!);
        _realm.Refit();
        return true;
    }

    /// <summary>
    /// Startet die Prüfung, wenn dein Anteil in diesem Augenblick reicht. Danach steht der Markt still. Wo deine Leitung schon länger ab ist und eine
    /// andere Firma fast alle versorgt, übernimmt sie vorher auch die letzten, sonst säßen die in der ganzen Prüfung im Dunkeln.
    /// </summary>
    internal bool StartExam(Board b)
    {
        Judge(b);
        if (!b.StartExam()) return false;
        foreach (var p in b.Places)
        {
            if (p.Own || p.Connected || LeaderAt(b, p) is not { } leader) continue;
            var s = leader.Shares[(int)b.Spec.Layer]!; int rest = YoursAt(b.Spec.Layer, p.Index);
            if (rest > RivalRules.LastOnes) continue;
            s[p.Index] += rest; p.RivalPermille = 1000;
        }
        return true;
    }

    /// <summary>Was treue Gruppen, gekaufte Firmen und Partner zusammen bringen, in Prozent.</summary>
    public int GiftOf(Perk perk)
    {
        int sum = 0;
        foreach (var r in All) if (r.Info.Perk == perk) sum += r.State switch { RivalState.Owned => r.Info.PerkSize, RivalState.Partner => r.Info.PartnerPerk, _ => 0 };
        foreach (var f in Factions.All) if (f.Perk == perk) sum += _realm.Standing.PerkOf(f.Faction);
        return sum;
    }

    // ---- Meldungen ----

    public const int NewsKept = 12;
    readonly List<MarketNews> _news = new();
    /// <summary>Die letzten Meldungen, die neueste zuletzt.</summary>
    public IReadOnlyList<MarketNews> News => _news;
    /// <summary>Zählt jede Meldung mit, damit die Oberfläche weiß, ob es etwas Neues gibt.</summary>
    public int NewsCount { get; private set; }
    internal void Note(NewsKind kind, int firm = -1, int layer = -1, int place = -1, int faction = -1)
    {
        long tick = _realm.World.Tick;
        // Schwankt etwas um die Schwelle, steht es trotzdem nur einmal da
        _news.RemoveAll(n => n.Kind == kind && n.Firm == firm && n.Layer == layer && n.Place == place && n.Faction == faction && tick - n.Tick < World.DayTicks / 2);
        _news.Add(new(tick, kind, firm, layer, place, faction));
        if (_news.Count > NewsKept) _news.RemoveAt(0);
        NewsCount++;
    }

    public string TextOf(MarketNews n)
    {
        string firm = n.Firm >= 0 ? All[n.Firm].Info.Said : "", place = n.Place >= 0 && _realm[(Layer)n.Layer] is { } b ? b.Places[n.Place].Name : "", group = n.Faction >= 0 ? Factions.All[n.Faction].Said : ""; bool one = n.Faction >= 0 && Factions.All[n.Faction].One;
        return n.Kind switch
        {
            NewsKind.Arrived => T($"{firm} versorgt {place}."),
            NewsKind.Climbed => T($"{firm} ist mit dir gewachsen und versorgt jetzt {place}."),
            NewsKind.Plans => T($"{firm} will nach {place}."),
            NewsKind.Entered => T($"{firm} wirbt jetzt um Kunden in {place}."),
            NewsKind.StaysAway => T($"{firm} kommt doch nicht nach {place}. Gegen dich lohnt es sich nicht."),
            NewsKind.Left => T($"{firm} gibt {place} auf."),
            NewsKind.YouLead => T($"In {place} hast du jetzt die meisten Kunden."),
            NewsKind.TheyLead => T($"{firm} hat dich in {place} überholt."),
            NewsKind.Fight => T($"{firm} macht Kampfpreise in {place}."),
            NewsKind.FightEnds => T($"{firm} hat kein Geld mehr für Kampfpreise in {place}."),
            NewsKind.FightOver => T($"{firm} macht in {place} wieder normale Preise."),
            NewsKind.Bought => T($"{firm} gehört jetzt dir."),
            NewsKind.Partner => T($"{firm} und du seid Partner."),
            NewsKind.PartnerEnds => T($"Das Bündnis mit {(n.Firm >= 0 ? All[n.Firm].Info.Name : "")} ist vorbei."),
            NewsKind.Loyal => T($"{group} {(one ? T("verlässt") : T("verlassen"))} sich auf dich. {Factions.All[Math.Max(0, n.Faction)].PerkText}."),
            NewsKind.Unloyal => T($"{group} {(one ? T("verlässt") : T("verlassen"))} sich nicht mehr auf dich."),
            NewsKind.Hot => T($"Eine Zeitung stellt Fragen zu deiner Werbung. {group} {(one ? T("wird") : T("werden"))} misstrauisch."),
            NewsKind.Scandal => T($"Skandal: Deine Werbung war zu schön. {group} {(one ? T("glaubt") : T("glauben"))} dir erst einmal nichts mehr."),
            _ => "",
        };
    }

    // ---- Spielstand ----

    internal sealed record Data(Standing.Data Standing, RivalData[] Firms, int[]?[] Price, int[]?[] Habit, int[]?[] Bridge, bool Trades, long[][] News, long FirmIncome, Board.Live?[] Live, int[]?[]? Since = null, int[]?[]? Was = null);
    internal sealed record RivalData(string Id, RivalState State, int[]?[] Shares, int[] Home, long Purse, int Mood, int Trade, long NextMove, int Target, long EnterAt, int Fights);

    internal Data Save() => new(_realm.Standing.Save(),
        All.Where(r => r.State != RivalState.Waiting).Select(r => new RivalData(r.Info.Id, r.State, Copy(r.Shares), (int[])r.HomeAt.Clone(), r.Purse, r.Mood, r.Trade, r.NextMove, r.Target, r.EnterAt, r.Fights)).ToArray(),
        Copy(_price), Copy(_habit), Copy(_bridge), Trades, _news.Select(n => new[] { n.Tick, (long)n.Kind, n.Firm < 0 ? -1 : n.Firm, n.Layer, n.Place, n.Faction }).ToArray(), FirmIncome, Layers.All.Select(l => _realm[l.Layer]?.SaveLive()).ToArray(), Copy(_since), Copy(_was));
    static int[]?[] Copy(int[]?[] from) => from.Select(a => (int[]?)a?.Clone()).ToArray();

    internal void Load(Data? d)
    {
        if (d?.Bridge == null || d.Live == null) return; // vor dem Zukauf gespeichert, dann fängt der Markt neu an
        _realm.Standing.Load(d.Standing);
        (Trades, FirmIncome) = (d.Trades, d.FirmIncome);
        for (int l = 0; l < _price.Length; l++)
        {
            // Nur übernehmen, was zum Brett passt, sonst fängt der Markt dort neu an
            if (_realm[(Layer)l] is not { } b || l >= d.Price.Length || d.Price[l]?.Length != b.Places.Count || d.Habit[l]?.Length != b.Places.Count || d.Bridge?[l]?.Length != b.Places.Count) continue;
            (_price[l], _habit[l], _bridge[l]) = (Within(d.Price[l]!, -1, 1), Within(d.Habit[l]!, RivalRules.HabitLow * 1000, RivalRules.HabitTop * 1000), Within(d.Bridge[l]!, 0, RivalRules.BridgeSeconds * 2));
            // Ältere Spielstände: Wer dich lange kennt, wird wohl schon versorgt
            _since[l] = d.Since?.ElementAtOrDefault(l) is { } since && since.Length == b.Places.Count ? Within(since, -RivalRules.RememberSeconds, RivalRules.ServedSeconds) : _habit[l]!.Select(h => h >= 5_000 ? RivalRules.ServedSeconds : 0).ToArray();
            _was[l] = d.Was?.ElementAtOrDefault(l) is { } was && was.Length == b.Places.Count ? Within(was, 0, Place.Full) : b.Places.Select(p => p.Size).ToArray();
        }
        foreach (var q in d.Firms)
        {
            if (All.FirstOrDefault(r => r.Info.Id == q.Id) is not { } r) continue;
            (r.State, r.Purse, r.Mood, r.Trade, r.NextMove, r.EnterAt, r.Fights) = (Enum.IsDefined(q.State) ? q.State : RivalState.Active, Math.Max(0, q.Purse), Math.Clamp(q.Mood, -100_000, 100_000), Math.Clamp(q.Trade, 0, 200_000), q.NextMove, q.EnterAt, q.Fights);
            r.Target = IsPlace(_realm.Top, q.Target) ? q.Target : -1;
            for (int l = 0; l < r.Shares.Length; l++)
            {
                if (_price[l] == null || l >= q.Shares.Length || q.Shares[l]?.Length != _price[l]!.Length) continue;
                r.Shares[l] = Within(q.Shares[l]!, 0, RivalRules.All); r.HomeAt[l] = IsPlace(_realm[(Layer)l], q.Home[l]) ? q.Home[l] : -1;
                // Mehr als alle Kunden kann es nirgends geben
                for (int p = 0; p < r.Shares[l]!.Length; p++) r.Shares[l]![p] += Math.Min(0, YoursAt((Layer)l, p));
            }
        }
        foreach (var n in d.News) if (n.Length == 6 && n[1] >= 0 && Enum.IsDefined((NewsKind)n[1]) && n[2] >= -1 && n[2] < All.Count && n[5] >= -1 && n[5] < Factions.All.Count && n[3] >= -1 && n[3] < Layers.All.Count
            && (n[4] == -1 || n[3] >= 0 && IsPlace(_realm[(Layer)n[3]], n[4]))) _news.Add(new(n[0], (NewsKind)n[1], (int)n[2], (int)n[3], (int)n[4], (int)n[5]));
        NewsCount = _news.Count;
        foreach (var b in _realm.Boards) if ((int)b.Spec.Layer < d.Live?.Length) b.LoadLive(d.Live[(int)b.Spec.Layer]);

        // Ein beschädigter Spielstand soll beim Laden auffallen oder harmlos sein, nicht erst mitten im Spiel stören
        static int[] Within(int[] values, int low, int high) => values.Select(v => Math.Clamp(v, low, high)).ToArray();
        static bool IsPlace(Board? b, long place) => b != null && place >= 0 && place < b.Places.Count;
    }
}

// ---- Anschluss an die Ebenen ----

public sealed partial class Realm
{
    internal World World => _w;
    public Standing Standing => _standing ??= new Standing(this);
    public Rivals Rivals => _rivals ??= new Rivals(this);
    Standing? _standing; Rivals? _rivals;

    partial void BeforeStep(Board b) => Rivals.Step(b);
    /// <summary>Bucht Geld aus Kampagnen, Firmenkäufen und eigenen Firmen.</summary>
    internal void Book(long money) => Take(money);
    /// <summary>Vorteile sind dazugekommen oder weg.</summary>
    internal void Refit() { foreach (var b in Boards) Equip(b); Settle(); Judge(); }
    /// <summary>Nach jedem Umbau sofort neu verdrahten. Sonst rechneten Markt und Ansehen bis zur nächsten Sekunde mit alten Leitungen, ein geladenes Spiel aber mit neuen.</summary>
    void Settle() { foreach (var b in Boards) b.Settle(); }

    partial void AfterEquip(Board b)
    {
        int Gift(Perk p) => Rivals.GiftOf(p);
        b.CostPercent = b.CostPercent * (100 - Gift(Perk.Cost)) / 100;
        b.LossPercent = b.LossPercent * (100 - Gift(Perk.LineLoss)) / 100;
        b.LinePercent += Gift(Perk.LineLoad); b.StorePercent += Gift(Perk.Store); b.GrowthPercent += Gift(Perk.Growth);
        b.PowerBonus[(int)StationGroup.Green] += Gift(Perk.GreenPower);
        b.PowerBonus[(int)StationGroup.Tech] += Gift(Perk.TechPower);
        b.PowerBonus[(int)StationGroup.Fossil] += Gift(Perk.FossilPower);
        b.Rewire();
    }

    /// <summary>Null, solange die Leute dich noch nicht kennen.</summary>
    internal Rivals.Data? SaveMarket() => Standing.Known || Top != null ? Rivals.Save() : null;
    internal void LoadMarket(Rivals.Data? d) { if (d == null) return; Rivals.Load(d); Refit(); }

    /// <summary>Befehle für Konkurrenten und Ansehen.</summary>
    internal bool DoMarket(Command c)
    {
        switch (c.Type)
        {
            case CommandType.Campaign: return Standing.SetLevel(c.A, c.B);
            case CommandType.PlacePrice: return Rivals.SetPrice(c.C, c.A, c.B);
            case CommandType.BuyRival: return Rivals.Buy(c.A);
            case CommandType.Partner: return Rivals.SetPartner(c.A, c.B != 0);
            case CommandType.Trade:
                if (Top == null || Rivals.Trades == (c.A != 0)) return false;
                Rivals.Trades = c.A != 0;
                return true;
            default: return false;
        }
    }
}

public sealed partial class Board
{
    /// <summary>Genug von dieser Ebene hängt an dir, deinen Partnern und deinen Firmen. Ohne Konkurrenten immer.</summary>
    public bool MarketReady { get; internal set; } = true;
    /// <summary>Vorteile oder Kunden sind jetzt andere: Das Netz muss neu gerechnet und die Anzeige neu geschrieben werden, auch in der Pause.</summary>
    internal void Rewire() => Touch();
    internal void Settle() { if (_dirty) Wire(); }

    /// <summary>Ein Ort wächst durch jemand anderen, eine Sekunde lang.</summary>
    internal void GrowBy(Place p, int percent, int top, bool learn)
    {
        if (p.Size >= top) return;
        p.Size = Math.Min(top, p.Size + Place.Full / (Spec.Minutes * 60) * percent / 100);
        p.PaidLevel = Math.Max(p.PaidLevel, p.Level); // dafür gibt es keinen Bonus
        if (!p.Built) return;
        if (learn) Learned.Add(p.Site.Climate);
        Changes++;
    }

    /// <summary>Bevor es dunkel wird, springen andere ein. Der Ort zahlt wie immer, sie verlangen mehr.</summary>
    long Trade()
    {
        long cents = 0;
        foreach (var p in _places)
        {
            int gap = p.DemandMw - p.SuppliedMw;
            p.BoughtMw = p.TradePercent == 0 || gap <= 0 ? 0 : (int)Math.Min(gap, (long)p.DemandMw * p.TradePercent / 100);
            if (p.BoughtMw == 0) continue;
            p.SuppliedMw += p.BoughtMw;
            long paid = (long)p.BoughtMw * p.Site.Price * p.PricePercent / 100;
            _paid[p.Index] += paid;
            cents += paid - paid * p.TradeCost / 100;
        }
        return cents;
    }

    /// <summary>Üblicher Preis auf dieser Ebene in $/MWh.</summary>
    public int MeanPrice => (int)_places.Where(p => !p.IsHome).Average(p => p.Site.Price);
    /// <summary>Wie vollgebaut die Karte ist: Leitungen und Werke, 100 = überall Masten.</summary>
    public int CrowdPercent => (int)Math.Min(100, Crowd * 100 / CrowdFull);
    /// <summary>Felder, auf denen etwas im Weg steht. Ein Werk stört so sehr wie drei Felder Leitung.</summary>
    public long Crowd
    {
        get
        {
            long cells = 0;
            foreach (var l in _lines) if (l.Kind == LineKind.Power) cells += l.Length / 100;
            foreach (var s in _stations) cells += s.Spec.MakesPower && !s.Spec.IsStore ? 3 : 1;
            return cells;
        }
    }
    const int CrowdFull = 900;
}

public sealed partial class World
{
    /// <summary>Womit die Fabrik gerade Strom macht, in kW je Art. Ohne Batterien, die geben nur zurück.</summary>
    internal void AddMix(long[] into) { foreach (var s in AllSources) if (s is not Store) into[(int)Factions.ClassOf(s.Kind)] += s.LoadKw + (s.Selling ? s.OutletKw : 0); foreach (var t in _sunTowers) into[(int)PowerClass.Green] += t.HeatKw; } // SurplusKw ist geglättet und steht nicht im Spielstand
}
