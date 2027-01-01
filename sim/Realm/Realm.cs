namespace Fabrik.Sim;

/// <summary>
/// Alles über der Region: höchstens drei Bretter übereinander. Jedes gibt nach oben ab, was es übrig hat, und bezahlt wird aus derselben Kasse
/// wie die Fabrik. Rechnet einmal je Sekunde im Takt der Welt.
/// </summary>
public sealed partial class Realm(World world)
{
    World _w = world;
    readonly Board?[] _boards = new Board?[Layers.All.Count];
    public Board? this[Layer l] => _boards[(int)l];
    public IEnumerable<Board> Boards => _boards.Where(b => b != null)!;
    /// <summary>Die höchste Ebene, die es schon gibt.</summary>
    public Board? Top => _boards.LastOrDefault(b => b != null);

    /// <summary>Beim Wechsel in eine andere Region zieht alles darüber in die neue Welt um.</summary>
    internal void MoveTo(World w) => _w = w;

    /// <summary>Karte einer Ebene, auch wenn sie noch im Nebel liegt. Für Umrisse und zum Zoomen.</summary>
    public BoardMap MapOf(Layer l) => this[l]?.Map ?? (_preview[(int)l] ??= BoardGenerator.Generate(_w.Regions.HomeSeed, l, Climates.Of(_w.Regions.HomeBiomeId), HomeOf(l)));
    readonly BoardMap?[] _preview = new BoardMap?[Layers.All.Count];
    int HomeOf(Layer l) => l == Layer.Country ? HomeMw : MapOf(l - 1).Places.Sum(p => p.GoalMw);

    /// <summary>So viel gibt die Fabrik der Heimat über die Fernleitung ab, in MW.</summary>
    public int FactoryMw;
    /// <summary>Bedarf der Heimatregion, danach richtet sich ihre Größe auf der Landkarte.</summary>
    int HomeMw => Math.Max(5_000, _w.Regions.HomeGoalMw);

    /// <summary>Kommt diese Ebene als Nächstes, und ist alles davor geschafft?</summary>
    public bool CanOpen(Layer l) => this[l] == null && (l == Layer.Country ? RegionDone : this[l - 1] is { Exam: ExamState.Passed });
    /// <summary>Die Region ist geschafft, das Land darf aufgehen.</summary>
    public bool RegionDone { get; internal set; }

    internal bool Open(Layer l)
    {
        if (!CanOpen(l)) return false;
        Start(l);
        return true;
    }

    internal Board Start(Layer l)
    {
        var b = new Board(_w.Regions.HomeSeed, MapOf(l));
        _boards[(int)l] = b;
        Equip(b);
        return b;
    }

    /// <summary>Was Forschung und Fabrik an diesem Brett verbessern.</summary>
    internal void Equip(Board b)
    {
        // Immer ganz neu setzen, das hier läuft auch mitten im Spiel
        Research.Equip(b);
        if (b.Spec.Layer == Layer.Country) (b.Visiting, b.SizeBefore) = (() => _w.Regions.Active, p => Rivals.SizeBefore(p));
        AfterEquip(b);
    }
    /// <summary>Vorteile aus Ansehen, Partnern und gekauften Firmen, auf alles andere obendrauf.</summary>
    partial void AfterEquip(Board b);

    /// <summary>Konkurrenten und Ansehen setzen hier ihre Werte an den Orten.</summary>
    partial void BeforeStep(Board b);

    /// <summary>Die ganze Welt hat Strom, aber die Schrift dazu hat noch niemand gesehen.</summary>
    public bool EndingDue => !EndingSeen && this[Layer.Planet] is { Exam: ExamState.Passed };
    internal bool EndingSeen;
    bool SeeEnding() => EndingDue && (EndingSeen = true);

    /// <summary>Einmal je Sekunde.</summary>
    internal void Step()
    {
        Settle();
        Standing.Step();
        for (int i = 0; i < _boards.Length; i++)
        {
            if (_boards[i] is not { } b) return;
            b.Places[0].OfferMw = i == 0 ? FactoryMw : _boards[i - 1]!.ExportOffer;
            b.ExportWish = i + 1 < _boards.Length ? _boards[i + 1]?.HomeTaken ?? 0 : 0;
            BeforeStep(b);
            long money = b.Step(_w.Tick, _w.DayTick);
            Settle(money);
            Research.Step(b);
            Judge(b);
        }
    }

    // ---- Befehle ----

    /// <summary>Was man mit einem Werk noch machen kann, außer es auszubauen.</summary>
    public enum Act { Ignite, Convert, Launch }

    /// <summary>Was über der Region verdient und ausgegeben wurde, zusammengerechnet.</summary>
    public long Balance { get; private set; }
    void Take(long money) { _w.Money += money; Balance += money; }

    /// <summary>Laufende Kosten, für die kein Geld da war, in Dollar.</summary>
    public long Owed { get; private set; }
    const int OwedSeconds = 1_200; // mehr als einen Tag wartet niemand auf sein Geld
    /// <summary>
    /// Was ein Brett in einer Sekunde gebracht oder gekostet hat. Reicht das Geld nicht, gehen die Kosten von den nächsten Einnahmen ab, aber nur
    /// zur Hälfte. So lohnt es sich nicht, pleite zu sein, und man kommt trotzdem immer wieder heraus.
    /// </summary>
    void Settle(long money)
    {
        if (money >= 0) { long back = Math.Min(Owed, money / 2); Owed -= back; Take(money - back); return; }
        long open = Math.Max(0, -money - _w.Money);
        Take(money + open);
        if (Owed < open * OwedSeconds) Owed += open;
    }

    /// <summary>Gilt eine Ebene als fertig, und darf die Prüfung beginnen? Nach jeder Sekunde und jedem Befehl, damit die Anzeige nie etwas anderes sagt als der Start.</summary>
    void Judge(Board b) { Rivals.Judge(b); b.Judge(); }
    internal void Judge() { foreach (var b in Boards) Judge(b); }

    internal bool Do(Command c)
    {
        if (!Run(c)) return false; // ein abgelehnter Befehl ändert gar nichts
        Settle();
        Judge();
        return true;
    }

    bool Run(Command c)
    {
        if (c.C is < 0 or > 15) return false;
        var layer = (Layer)(c.C & 7); var kind = (LineKind)(c.C >> 3 & 1);
        if (c.Type == CommandType.RealmOpen) return c.A is >= 0 and < 3 && Open((Layer)c.A);
        if ((int)layer >= _boards.Length || this[layer] is not { } b) return false;
        bool On(int cell) => cell >= 0 && cell < b.Map.Count;
        Line? Between() => b.Lines.FirstOrDefault(l => l.Kind == kind && l.Joins(c.A, c.B));
        switch (c.Type)
        {
            case CommandType.BoardBuild:
                if (!On(c.A) || c.B < 0 || c.B >= Stations.All.Count || !b.IsUnlocked((StationKind)c.B) || b.Why((StationKind)c.B, c.A) != BuildLimit.None) return false;
                return Pay(PriceAfterParts(b, (StationKind)c.B, c.A), layer, c.A) && b.Build((StationKind)c.B, c.A);
            case CommandType.BoardRemove:
                return On(c.A) && b.StationAt(c.A) is { } gone && Refund(b, gone);
            case CommandType.BoardUpgrade:
                return On(c.A) && b.StationAt(c.A) is { } s && s.Level < b.LevelCap(s.Kind) && Pay(PriceAfterParts(s.Kind, b.CostOf(s.Kind, s.Level + 1)), layer, c.A) && b.Upgrade(s);
            case CommandType.BoardJoin:
                return On(c.A) && On(c.B) && b.CanJoin(kind, c.A, c.B) && Pay(PriceAfterParts(kind, b.LineCost(kind, c.A, c.B))) && b.Join(kind, c.A, c.B);
            case CommandType.BoardCut: return b.RemoveLine(kind, c.A, c.B);
            case CommandType.BoardUpgradeLine:
                return Between() is { } l && l.Kind == LineKind.Power && l.Level < b.LineCap && Pay(PriceAfterParts(kind, b.LineCost(kind, c.A, c.B, l.Level + 1))) && b.Upgrade(l);
            case CommandType.BoardCopy:
                return c.A >= 0 && c.A < b.Places.Count && b.CanCopy(b.Places[c.A]) && Pay(PriceAfterParts(StationKind.Copy, b.CopyCost(b.Places[c.A]))) && b.PlaceCopy(b.Places[c.A]);
            case CommandType.BoardAct:
                if (!On(c.A) || b.StationAt(c.A) is not { } at) return false;
                return (Act)c.B switch
                {
                    Act.Ignite => b.Ignite(at),
                    Act.Convert => b.CanConvert(at) && Pay(PriceAfterParts(StationKind.HeatStore, b.ConvertCost(at)), layer, c.A) && b.Convert(at),
                    Act.Launch => at.Kind == StationKind.SpacePort && b.CanLaunch && Pay(LaunchAfterParts(b)) && b.Launch(),
                    _ => false,
                };
            case CommandType.BoardExam: return c.B switch { 0 => Rivals.StartExam(b), 1 => layer == Layer.Planet && SeeEnding(), _ => false };
            case CommandType.BoardResearch: return c.B switch { 0 => Research.Research(layer, c.A), 1 => Research.SetMode(layer, c.A), _ => false };
            default: return false;
        }
    }

    // ---- Spielstand ----

    internal sealed record Data(bool RegionDone, int FactoryMw, BoardData?[] Boards, long Balance = 0, RealmResearch.Data? Research = null, long Owed = 0, bool EndingSeen = false);
    /// <param name="Outages">Belastungsprobe: von Feld, zu Feld, noch so viele Ticks weg, war schon dran</param>
    /// <param name="Last">Einnahmen je Minute, die laufenden zehn Sekunden (Geld und Sekunde), ob der Markt eine Prüfung erlaubt, Uhrzeit. Fehlt wie MwOf in älteren Spielständen</param>
    internal sealed record BoardData(string[] Map, double Lon, double Lat, FieldData[] Fields, PlaceData[] Places, long[][] Stations, int[][] Lines, Climate[] Learned, long Earned, long Study, long ShortSeconds, long OilStock, int Satellites, long LaunchDone, long[] Exam, int Version = BoardGenerator.Version, long[]? Last = null, int[]? MwOf = null, long[][]? Outages = null);
    internal sealed record FieldData(Deposit Kind, int[] Cells, long Max, long Left);
    /// <param name="Last">Was in der letzten Sekunde war, damit es nach dem Laden genauso weitergeht: Bedarf, bekommen, sauber, zugekauft, Grund, reicht es abends, Rest unter einem Dollar, dunkle Sekunden der Prüfung, Anteil der Konkurrenten, Preis, Preis des Zukaufs</param>
    internal sealed record PlaceData(int X, int Y, string Name, string Type, Climate Climate, int StartMw, int GoalMw, int Price, Law Law, int Size, int Copy, int PaidLevel, long Earned, int Clean, bool Own, int OfferMw, int TakenMw, int[]? Last = null);

    internal Data? Save() => Top == null && !RegionDone && FactoryMw == 0 ? null : new(RegionDone, FactoryMw, _boards.Select(b => b?.Save()).ToArray(), Balance, Research.Save(), Owed, EndingSeen);

    internal void Load(Data? d)
    {
        if (d == null) return;
        (RegionDone, FactoryMw, Balance, Owed, EndingSeen) = (d.RegionDone, d.FactoryMw, d.Balance, Math.Max(0, d.Owed), d.EndingSeen);
        for (int i = 0; i < Math.Min(d.Boards.Length, _boards.Length); i++)
        {
            if (d.Boards[i] is not { } q) continue;
            _boards[i] = Board.Load(_w.Regions.HomeSeed, (Layer)i, q);
        }
        Research.Load(d.Research);
        foreach (var b in Boards) Equip(b);
    }
}

public sealed partial class Board
{
    public bool CanCopy(Place p) => !p.Own && !IsVisited(p) && p.Copy < CopyLevels && Learned.Contains(p.Site.Climate) && IsUnlocked(StationKind.Copy);
    internal bool PlaceCopy(Place p) { if (!CanCopy(p)) return false; p.Copy++; Touch(); return true; }
    public long ConvertCost(Station s) => Scaled((long)StationKind.HeatStore.Spec().Cost * StationSpec.PaidPercent(s.Level) / 100);
    internal bool Ignite(Station s)
    {
        if (s.Kind != StationKind.Fusion || s.Lit) return false;
        s.Heat = s.Heat < 0 ? 0 : -1; // noch einmal drücken bricht ab
        return true;
    }
    internal bool Launch()
    {
        if (!CanLaunch) return false;
        LaunchDone = Now + LaunchSeconds * World.TicksPerSecond;
        return true;
    }

    internal Realm.BoardData Save() => new(Map.Pack(), Map.Lon, Map.Lat, Map.Fields.Select(f => new Realm.FieldData(f.Kind, f.Cells, f.Max, f.Left)).ToArray(),
        _places.Select(p => new Realm.PlaceData(p.Site.X, p.Site.Y, p.Site.Name, p.Type.Id, p.Site.Climate, p.Site.StartMw, p.Site.GoalMw, p.Site.Price, p.Site.Law, p.Size, p.Copy, p.PaidLevel, p.Earned, p.Clean, p.Own, p.OfferMw, p.TakenMw,
            [p.DemandMw, p.SuppliedMw, p.CleanMw, p.BoughtMw, (int)p.Limit, p.Firm ? 1 : 0, (int)_paid[p.Index], _examDark.Length > p.Index ? _examDark[p.Index] : 0, p.RivalPermille, p.PricePercent, p.TradeCost])).ToArray(),
        _stations.Select(s => new long[] { (long)s.Kind, s.Cell, s.Level, s.Stock, s.Last, s.Rest, s.Unsold, s.Lit ? 1 : 0, s.Heat, s.Smoke }).ToArray(),
        _lines.Select(l => new[] { (int)l.Kind, l.A, l.B, l.Level, (int)Math.Max(0, l.OutUntil - Now), l.Flow, l.Busy }).ToArray(),
        Learned.Order().ToArray(), Earned, Study, ShortSeconds, OilStock, Satellites, LaunchDone, [(long)Exam, ExamStart, ExamDark, Now, ExportMw, ExportOffer, _cents, ExamGapMw, ExamKnown ? 1 : 0],
        Last: [IncomePerMinute, _minute, _minuteSeconds, MarketReady ? 1 : 0, DayTick], MwOf: (int[])MwOf.Clone(), Outages: SaveOutages());

    internal static Board Load(int seed, Layer layer, Realm.BoardData d)
    {
        var map = new BoardMap(Layers.Of(layer)) { Lon = d.Lon, Lat = d.Lat };
        map.Unpack(d.Map);
        foreach (var p in d.Places) map.Places.Add(new PlaceSite(p.X, p.Y, p.Name, PlaceTypes.Find(p.Type), p.Climate, p.StartMw, p.GoalMw, p.Price, p.Law));
        if (layer == Layer.Planet) AddMissingType(map.Places, d.Places);
        foreach (var f in d.Fields) map.AddField(new Field(f.Kind, f.Cells, f.Max) { Left = f.Left });
        var b = new Board(seed, map) { Earned = d.Earned, Study = d.Study, ShortSeconds = d.ShortSeconds, OilStock = d.OilStock, Satellites = d.Satellites, LaunchDone = d.LaunchDone };
        for (int i = 0; i < d.Places.Length; i++) { var (p, q) = (b._places[i], d.Places[i]); (p.Size, p.Copy, p.PaidLevel, p.Earned, p.Clean, p.Own, p.OfferMw, p.TakenMw) = (q.Size, q.Copy, q.PaidLevel, q.Earned, q.Clean, q.Own, q.OfferMw, q.TakenMw); }
        b._examDark = new int[d.Places.Length];
        for (int i = 0; i < d.Places.Length; i++)
        {
            if (d.Places[i].Last is not { Length: >= 11 } v) continue;
            var p = b._places[i];
            (p.DemandMw, p.SuppliedMw, p.CleanMw, p.BoughtMw, p.Limit, p.Firm, b._paid[i], b._examDark[i]) = (v[0], v[1], v[2], v[3], (PlaceLimit)v[4], v[5] != 0, v[6], v[7]);
            (p.RivalPermille, p.PricePercent, p.TradeCost) = (v[8], v[9], v[10]);
        }
        foreach (var s in d.Stations) b.Add(new Station((StationKind)s[0], (int)s[1]) { Level = (int)s[2], Stock = s[3], Last = (int)s[4], Rest = (int)s[5], Unsold = (int)s[6], Lit = s[7] != 0, Heat = (int)s[8], Smoke = SmokeOf(b, s) });
        foreach (var c in d.Learned) b.Learned.Add(c);
        (b.Exam, b.ExamStart, b.ExamDark, b.Now, b.ExportMw, b.ExportOffer, b._cents) = ((ExamState)d.Exam[0], d.Exam[1], (int)d.Exam[2], d.Exam[3], (int)d.Exam[4], (int)d.Exam[5], d.Exam[6]);
        if (d.Exam.Length > 7) b.ExamGapMw = (int)d.Exam[7];
        b.ExamKnown |= d.Exam.Length > 8 ? d.Exam[8] != 0 : b.ExamStart != 0; // alte Stände wissen nur, ob sie schon einmal lief
        if (d.Last is { Length: >= 5 } last) (b.IncomePerMinute, b._minute, b._minuteSeconds, b.MarketReady, b.DayTick) = (last[0], last[1], (int)last[2], last[3] != 0, (int)last[4]);
        d.MwOf?.Take(b.MwOf.Length).ToArray().CopyTo(b.MwOf, 0); // später kommen Werke dazu
        b.LoadOutages(d.Outages);
        foreach (var l in d.Lines) b.AddLine(new Line((LineKind)l[0], l[1], l[2], map.Distance(l[1], l[2])) { Level = l[3], OutUntil = l[4] == 0 ? 0 : b.Now + l[4], Flow = l.Length > 5 ? l[5] : 0, Busy = l.Length > 6 ? l[6] : 0 });
        b.Settle();
        return b;
    }
    /// <summary>
    /// Früher konnte auf dem Planeten eine Ortsart fehlen, ein Zweig der Forschung bliebe dann für immer zu. Die fehlende bekommt der Ort, der am wenigsten
    /// gewachsen ist und dessen Art es zweimal gibt, bei Gleichstand der letzte wie im BoardGenerator. Sonst ändert sich nichts, auch sein Preis bleibt.
    /// </summary>
    static void AddMissingType(List<PlaceSite> sites, Realm.PlaceData[] saved)
    {
        foreach (var t in PlaceTypes.All)
        {
            if (sites.Skip(1).Any(s => s.Type == t)) continue;
            int at = Enumerable.Range(0, sites.Count).Where(i => i > 0 && sites.Skip(1).Count(s => s.Type == sites[i].Type) > 1).OrderBy(i => saved[i].Size).ThenByDescending(i => i).FirstOrDefault();
            if (at > 0) sites[at] = sites[at] with { Type = t };
        }
    }
    /// <summary>Früher rauchte jeder Schornstein immer, auch in einem älteren Spielstand fängt er so an. Bei Kohle weiß man es besser.</summary>
    static int SmokeOf(Board b, long[] s)
    {
        var k = (StationKind)s[0];
        return s.Length > 9 ? (int)s[9] : !k.IsFossil() ? 0 : k == StationKind.Coal ? s[4] > 0 ? 1_000_000 : 0 : 1_000_000;
    }
}
