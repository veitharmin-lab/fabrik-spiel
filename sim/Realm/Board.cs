namespace Fabrik.Sim;

/// <summary>Ein Werk, ein Speicher oder ein Knoten auf der Landkarte.</summary>
public sealed class Station(StationKind kind, int cell)
{
    public readonly StationKind Kind = kind;
    public readonly int Cell = cell;
    public StationSpec Spec => Kind.Spec();
    public int Level { get; internal set; } = 1;
    /// <summary>Speicher und Stausee: Energie in MW mal Sekunde. Algen: Bewuchs in Millionsteln.</summary>
    public long Stock { get; internal set; }
    /// <summary>Wie gut der Platz ist, in Tausendsteln vom besten.</summary>
    public int Site { get; internal set; }

    /// <summary>So viel könnte es in dieser Sekunde geben.</summary>
    public int Can { get; internal set; }
    /// <summary>So viel gibt es wirklich ab.</summary>
    public int Load { get; internal set; }
    /// <summary>Speicher: so viel fließt gerade hinein. Institut und Fusion beim Zünden: so viel verbraucht es.</summary>
    public int Taken { get; internal set; }
    internal int Last; // womit Kohle weiterläuft, sie regelt nur langsam

    /// <summary>Atomkraft: so viele Sekunden bleibt es noch aus.</summary>
    public int Rest { get; internal set; }
    internal int Unsold; // Sekunden ohne genug Abnehmer
    /// <summary>Fusion: brennt sie?</summary>
    public bool Lit { get; internal set; }
    /// <summary>Fusion: so viel Prozent des Zündens sind geschafft. Unter 0 zündet niemand.</summary>
    public int Heat { get; internal set; } = -1;

    internal int Node = -1, Edge = -1; // Platz im Netz, Edge führt vom Rohr oder vom Satelliten hierher
    internal int Beside = 100;         // was die Nachbarn ausmachen, in Prozent, ändert sich nur beim Bauen
    internal Field[] Coal = [];        // Kohle in Reichweite, für Kohlekraftwerke
    internal int Smoke;                // Kohle, Gas und Öl: wie sehr der Schornstein in den letzten Minuten rauchte, in Millionsteln
}

/// <summary>Stromleitung oder Rohr von Feld zu Feld.</summary>
public sealed class Line(LineKind kind, int a, int b, int length)
{
    public readonly LineKind Kind = kind;
    public readonly int A = a, B = b;
    /// <summary>In Hundertsteln eines Felds.</summary>
    public readonly int Length = length;
    public int Level { get; internal set; } = 1;
    /// <summary>MW von A nach B, negativ andersherum.</summary>
    public int Flow { get; internal set; }
    public int Limit { get; internal set; }
    /// <summary>
    /// So voll wäre sie am schlimmsten Abend, in MW. Daran erkennt man einen Engpass, bevor er da ist. -1 = noch nicht gerechnet: Nach dem Laden
    /// und nach dem Bauen weiß man es erst nach ein paar Sekunden.
    /// </summary>
    public int EveningFlow { get; internal set; } = -1;
    /// <summary>Bis zu diesem Tick ist sie ausgefallen.</summary>
    public long OutUntil { get; internal set; }
    internal int Edge = -1;
    /// <summary>Belastungsprobe: So viel hat sie seit dem letzten Ausfall höchstens getragen, in MW.</summary>
    internal int Busy;
    /// <summary>Fernleitung: Sie kann in der Belastungsprobe ausfallen. Kurze Kabel dicht am eigenen Ort nie.</summary>
    public bool Far { get; internal set; }
    /// <summary>So lang oder so weit draußen, dass der Sonnensturm sie trifft.</summary>
    public bool Exposed { get; internal set; }
    internal (int, int) Ends => A < B ? (A, B) : (B, A);
    public bool Joins(int a, int b) => A == a && B == b || A == b && B == a;
}

/// <summary>Warum ein Ort gerade nicht wächst.</summary>
public enum PlaceLimit : byte { None, NoLine, NoPower, Evening, Average, Dirty, SecondLine, Done, FullLine }

/// <summary>Region, Land oder Kontinent auf der Karte.</summary>
public sealed class Place(int index, PlaceSite site, int cell)
{
    public readonly int Index = index;
    public readonly PlaceSite Site = site;
    public readonly int Cell = cell;
    public string Name => Site.Title;
    public PlaceType Type => Site.Type;
    public const int Full = 1_000_000, MaxLevel = 10;
    /// <summary>Wie weit er gewachsen ist, in Millionsteln.</summary>
    public int Size { get; internal set; }
    public bool Built => Size >= Full;
    public int Level => 1 + (int)((long)(MaxLevel - 1) * Size / Full);
    /// <summary>Stufe des Bauplans, 0 = keiner.</summary>
    public int Copy { get; internal set; }
    public int CopyLoad { get; internal set; }
    internal int PaidLevel = 1;

    /// <summary>Bedarf am Tag bei der jetzigen Größe.</summary>
    public int DayMw => MwAt(Size);
    /// <summary>Bedarf am Tag, wenn er dieses Level erreicht.</summary>
    public int MwAtLevel(int level) => MwAt((int)(((long)Full * (level - 1) + MaxLevel - 2) / (MaxLevel - 1)));
    internal int MwAt(int size) => Site.StartMw + (int)((long)(Site.GoalMw - Site.StartMw) * size / Full);
    public int DemandMw { get; internal set; }
    public int SuppliedMw { get; internal set; }
    public int CleanMw { get; internal set; }
    // Nur für die Vorschau: auf dem Weg hierher verloren, Wachstum in der letzten Sekunde, Kunden in Tausendsteln, die in den letzten zehn Sekunden zu Konkurrenten gingen
    internal int LostMw, Pace, SizeWas = -1, Drift, ShareWas = -1;
    /// <summary>Davon will er von dir, der Rest kommt von Konkurrenten.</summary>
    public int YourDayMw => (int)((long)DayMw * (1000 - RivalPermille) / 1000);
    public int PeakMw => (int)((long)YourDayMw * Math.Max(100, Type.EveningPercent) / 100);
    public int CleanPercent => SuppliedMw == 0 ? 0 : (int)((long)CleanMw * 100 / SuppliedMw);
    /// <summary>Geglättet über etwa sieben Minuten, in Hundertsteln eines Prozents. Eine Nacht ohne Sonne soll nicht alles anhalten.</summary>
    public int CleanMean => Clean / 100;
    internal int Clean; // in Millionsteln
    public bool Connected { get; internal set; }
    public bool FullyLit => SuppliedMw >= DemandMw;
    public PlaceLimit Limit { get; internal set; }
    /// <summary>Alles, was er je gezahlt hat, in Dollar.</summary>
    public long Earned { get; internal set; }
    /// <summary>Hier fing alles an.</summary>
    public bool IsHome => Index == 0;
    /// <summary>Hier steht eine eigene Fabrik oder die Ebene darunter. Er versorgt sich selbst und gibt ab, was übrig ist.</summary>
    public bool Own { get; internal set; } = index == 0;
    /// <summary>So viel könnte er gerade abgeben, in MW. Kommt von unten.</summary>
    public int OfferMw { get; internal set; }
    /// <summary>So viel davon wurde in der letzten Sekunde genommen.</summary>
    public int TakenMw { get; internal set; }
    internal int Exported; // davon ging so viel nach oben
    /// <summary>So viel Prozent sind sauber: vom Strom, den er abgibt, und vom Strom seines Bauplans. Setzt das Ansehen jede Sekunde vor dem Rechnen.</summary>
    internal int OfferClean = 100, CopyClean;
    internal bool Firm;

    // ---- Von außen gesetzt, jede Sekunde vor dem Rechnen ----

    /// <summary>Anteil, den Konkurrenten hier schon versorgen, in Tausendsteln. Der Ort will von dir nur den Rest.</summary>
    public int RivalPermille { get; internal set; }
    /// <summary>Zuschlag oder Abschlag auf den Preis, etwa durch Ansehen. 100 = wie im Vertrag.</summary>
    public int PricePercent { get; internal set; } = 100;
    /// <summary>Schneller oder langsamer wachsen, 100 = normal.</summary>
    public int GrowthPercent { get; internal set; } = 100;
    /// <summary>Fertig, soweit es ohne dich geht: Eine fremde Firma führt hier. Für die Prüfung ist das in Ordnung.</summary>
    public bool Held { get; internal set; }
    /// <summary>So viel Prozent vom Bedarf würden andere Firmen im Notfall liefern, und was das kostet, in Prozent vom Preis.</summary>
    public int TradePercent { get; internal set; }
    public int TradeCost { get; internal set; } = 200;
    /// <summary>So viel davon kam in der letzten Sekunde. Steckt schon in SuppliedMw.</summary>
    public int BoughtMw { get; internal set; }
}

/// <summary>Warum hier nicht gebaut werden kann.</summary>
public enum BuildLimit : byte { None, Occupied, Ground, Law, NoCoal, NoGas, NoOil, NoHeat, NoRiver, NoDrop, NoWater, NoHill, NoCoast, TooFarOut, TooClose, NoTown, TooCold, NotIce, NotEquator, NeedsEmptyField, Locked, Money }

/// <summary>
/// Eine Ebene über der Region. Rechnet einmal je Sekunde: Wetter, Bedarf, Verteilung, Wachstum. Kennt weder Fabrik noch Oberfläche,
/// was von unten kommt und nach oben geht, reicht Realm herein.
/// </summary>
public sealed partial class Board
{
    public readonly LayerSpec Spec;
    public readonly BoardMap Map;
    public readonly Weather Weather;
    public readonly int Seed;
    readonly List<Station> _stations = new();
    readonly List<Line> _lines = new();
    readonly List<Place> _places = new();
    readonly Station?[] _at;
    readonly int[] _placeAt; // Nummer des Orts plus eins auf den neun Feldern, die er belegt
    public IReadOnlyList<Station> Stations => _stations;
    public IReadOnlyList<Line> Lines => _lines;
    public IReadOnlyList<Place> Places => _places;
    bool _dirty = true;
    /// <summary>Zählt mit, wenn sich am Bau etwas ändert, damit die Oberfläche weiß, wann sie neu zeichnen muss.</summary>
    public int Changes { get; private set; }

    public Board(int seed, BoardMap map)
    {
        (Seed, Spec, Map, Weather) = (seed, map.Spec, map, new Weather(seed, map));
        _at = new Station?[map.Count]; _placeAt = new int[map.Count];
        for (int i = 0; i < map.Places.Count; i++)
        {
            int cell = map.Cell(map.Places[i].X, map.Places[i].Y);
            _places.Add(new Place(i, map.Places[i], cell));
            _placeAt[cell] = i + 1;
            foreach (int c in map.Around(cell)) _placeAt[c] = i + 1;
        }
        _places[0].Size = Place.Full; _places[0].PaidLevel = Place.MaxLevel;
        Learned.Add(_places[0].Site.Climate);
    }

    /// <summary>Seed, Ebene und Klima der Heimat ergeben immer dasselbe Brett.</summary>
    public static Board New(int seed, Layer layer, Climate home, int homeMw) => new(seed, BoardGenerator.Generate(seed, layer, home, homeMw));

    public Station? StationAt(int cell) => cell < 0 ? null : _at[cell];
    public Place? PlaceAt(int cell) => cell < 0 || _placeAt[cell] == 0 ? null : _places[_placeAt[cell] - 1];
    /// <summary>Zu welchem Ort das Feld gehört, auch außerhalb der Stadt.</summary>
    public Place? OwnerOf(int cell) => Map.Owner[cell] == 255 ? null : _places[Map.Owner[cell]];
    /// <summary>Klimata, für die es schon einen Bauplan gibt.</summary>
    public readonly HashSet<Climate> Learned = new();

    // ---- Was die Forschung freigibt und verbessert. Ohne Forschung (Tests) ist alles offen ----

    public HashSet<StationKind>? Unlocked;
    public bool IsUnlocked(StationKind k) => Unlocked == null || Unlocked.Contains(k);
    /// <summary>Mehr Leistung in Prozent je Gruppe, dazu billiger bauen, weniger Verlust und schnelleres Wachsen.</summary>
    public readonly int[] PowerBonus = new int[Enum.GetValues<StationGroup>().Length];
    public int CostPercent = 100, LossPercent = 100, LinePercent = 100, StorePercent = 100;

    // ---- Preise ----

    public long CostOf(StationKind k, int level = 1) => Scaled((long)k.Spec().Cost * StationSpec.LevelCostPercent[level] / 100);
    long Scaled(long dollars) => dollars * Spec.Scale * CostPercent / 100;
    public const int CopyPercent = 30, CopyDollarsPerMw = 140;
    public long CopyCost(Place p) => (long)p.Site.GoalMw * CopyPercent / 100 * CopyDollarsPerMw * CostPercent / 100;
    public int CopyMw(Place p) => (int)((long)p.Site.GoalMw * CopyPercent * p.Copy / 100);

    public long LineCost(LineKind kind, int a, int b, int level = 1)
    {
        if (a > b) (a, b) = (b, a); // hin so teuer wie zurück
        int length = Map.Distance(a, b);
        if (kind == LineKind.Power && length <= LineRules.FreeCells * 150 && (PlaceAt(a) != null || PlaceAt(b) != null)) return 0; // Ortsnetz
        int sea = 0, steps = Math.Max(1, length / 100);
        for (int i = 1; i < steps; i++) if (CellBetween(a, b, i, steps) is >= 0 and var c && Map.Ground[c] == Ground.Sea) sea++;
        long percent = (100 + (long)(SeaPercent - 100) * sea / steps) * LineCostPercent / 100;
        return Scaled((long)(kind == LineKind.Pipe ? LineRules.PipeCostPerCell : LineRules.CostPerCell) * length / 100 * percent / 100 * LineRules.StepPercent(level) / 100);
    }

    /// <summary>Feld auf dem Weg von a nach b, auf dem Planeten auch hinten herum.</summary>
    public int CellBetween(int a, int b, int i, int steps)
    {
        int ax = Map.X(a), dx = Map.X(b) - ax;
        if (Spec.Wraps && Math.Abs(dx) > Map.Width / 2) dx -= Math.Sign(dx) * Map.Width;
        return Map.Cell(ax + (dx * i * 2 + Math.Sign(dx) * steps) / (2 * steps), Map.Y(a) + ((Map.Y(b) - Map.Y(a)) * i * 2 + Math.Sign(Map.Y(b) - Map.Y(a)) * steps) / (2 * steps));
    }

    // ---- Wo passt was hin ----

    static bool Dry(Ground g) => g is Ground.Plain or Ground.Forest or Ground.Desert or Ground.Hills or Ground.Ice;

    public BuildLimit Why(StationKind k, int cell)
    {
        var s = k.Spec();
        if (!s.Buildable || !s.On.Contains(Spec.Layer) || !IsUnlocked(k)) return BuildLimit.Locked;
        if (_at[cell] != null || _placeAt[cell] != 0) return BuildLimit.Occupied;
        var g = Map.Ground[cell];
        var field = Map.FieldOn(cell);
        if (OwnerOf(cell)?.Site.Law.Forbids(k) == true) return BuildLimit.Law;
        if (Map.River[cell] > 0 && k != StationKind.Hydro) return BuildLimit.Ground;
        if (s.Apart > 0 && _stations.Any(o => o.Kind == k && Map.Distance(o.Cell, cell) < s.Apart * 100)) return BuildLimit.TooClose;
        bool offshore = g == Ground.Sea && Map.Owner[cell] != 255, dry = Dry(g), hill = g is Ground.Hills or Ground.Mountain;
        switch (k)
        {
            case StationKind.Coal:
                return !dry || field?.Kind == Deposit.Coal ? BuildLimit.Ground : CoalNear(cell) == null ? BuildLimit.NoCoal : BuildLimit.None;
            case StationKind.GasWell: return field is { Kind: Deposit.Gas, Empty: false } ? BuildLimit.None : BuildLimit.NoGas;
            case StationKind.OilRig: return field is { Kind: Deposit.Oil, Empty: false } ? BuildLimit.None : BuildLimit.NoOil;
            case StationKind.Geo: return field?.Kind == Deposit.Heat ? BuildLimit.None : BuildLimit.NoHeat;
            case StationKind.Hydrogen: return field is not { Kind: Deposit.Gas } ? BuildLimit.NoGas : field.Percent > 5 ? BuildLimit.NeedsEmptyField : BuildLimit.None;
            case StationKind.Hydro: return Map.River[cell] == 0 ? BuildLimit.NoRiver : Map.Dam[cell] < 20 ? BuildLimit.NoDrop : BuildLimit.None;
            case StationKind.Wind: return dry || g == Ground.Mountain || offshore ? BuildLimit.None : g == Ground.Sea ? BuildLimit.TooFarOut : BuildLimit.Ground;
            case StationKind.Waste: return !dry ? BuildLimit.Ground : TownNear(cell) is not { } town ? BuildLimit.NoTown : _stations.Any(o => o.Kind == k && TownNear(o.Cell) == town) ? BuildLimit.TooClose : BuildLimit.None;
            case StationKind.Nuclear: case StationKind.Fusion: return !dry ? BuildLimit.Ground : Map.HasWater(cell) ? BuildLimit.None : BuildLimit.NoWater;
            case StationKind.Oil: return !dry ? BuildLimit.Ground : Map.IsCoast(cell) ? BuildLimit.None : BuildLimit.NoCoast;
            case StationKind.Algae: return g == Ground.Lake || IsPitLake(cell) ? BuildLimit.None : g != Ground.Sea ? BuildLimit.NoWater : offshore ? BuildLimit.None : BuildLimit.TooFarOut;
            case StationKind.Tide: return g != Ground.Sea ? BuildLimit.NoCoast : Map.Around(cell).Any(c => !Map.IsWater(c)) ? BuildLimit.None : BuildLimit.TooFarOut;
            case StationKind.Updraft: return g is Ground.Desert or Ground.Plain ? BuildLimit.None : BuildLimit.Ground;
            case StationKind.Lightning: return hill ? BuildLimit.None : BuildLimit.NoHill;
            case StationKind.Pumped: return !hill ? BuildLimit.NoHill : Map.HasWater(cell) || Map.Around(cell).Any(IsPitLake) ? BuildLimit.None : BuildLimit.NoWater;
            case StationKind.Ocean: return g != Ground.Sea ? BuildLimit.NoCoast : Math.Abs(Map.LatOf(Map.Y(cell))) < 28 ? BuildLimit.None : BuildLimit.TooCold;
            case StationKind.Aurora: return g == Ground.Ice ? BuildLimit.None : BuildLimit.NotIce;
            case StationKind.SpacePort: return !dry ? BuildLimit.Ground : Math.Abs(Map.LatOf(Map.Y(cell))) < 24 ? BuildLimit.None : BuildLimit.NotEquator;
            default: return dry ? BuildLimit.None : BuildLimit.Ground;
        }
    }

    /// <summary>Vorkommen, aus dem ein Kohlekraftwerk hier schöpfen kann, das vollste zuerst.</summary>
    public Field? CoalNear(int cell) => Fullest(CoalAround(cell));
    Field[] CoalAround(int cell) => Map.Around(cell, 2).Select(Map.FieldOn).Where(f => f?.Kind == Deposit.Coal).Distinct().ToArray()!;
    static Field? Fullest(Field[] all) { Field? best = null; foreach (var f in all) if (!f.Empty && (best == null || f.Left > best.Left)) best = f; return best; }
    public Place? TownNear(int cell) => Map.Around(cell).Select(PlaceAt).FirstOrDefault(p => p != null);
    /// <summary>Ausgebaggerte Kohle läuft voll und wird ein See.</summary>
    public bool IsPitLake(int cell) => Map.FieldOn(cell) is { Kind: Deposit.Coal } f && Array.IndexOf(f.Cells, cell) < f.Dug;

    // ---- Wie gut ist der Platz ----

    /// <summary>Güte des Platzes in Tausendsteln, ohne das Wetter und ohne Nachbarn.</summary>
    public int SiteOf(StationKind k, int cell)
    {
        var g = Map.Ground[cell];
        switch (k)
        {
            case StationKind.Wind:
                int w = g switch { Ground.Sea => 960, Ground.Mountain => 900, Ground.Hills => 780, Ground.Forest => 480, Ground.Desert => 600, _ => 620 };
                if (g != Ground.Sea && Map.IsCoast(cell)) w = Math.Max(w, 840);
                return Math.Clamp(w + (int)(Rng.Mix((ulong)(uint)Seed * 977 + (ulong)cell) % 121) - 60, 300, 1000);
            case StationKind.Solar: case StationKind.Updraft:
                int s = g switch { Ground.Desert => 1000, Ground.Plain => 820, Ground.Hills => 800, Ground.Forest => 700, Ground.Ice => 650, _ => 750 };
                return Spec.Layer == Layer.Planet ? s : s * (1000 - (int)Math.Clamp((Math.Abs(Map.LatOf(Map.Y(cell))) - 25) * 6, 0, 260)) / 1000;
            case StationKind.Hydro: return Map.Dam[cell] * 10;
            case StationKind.Tide: return 550 + (int)(Rng.Mix((ulong)(uint)Seed * 541 + (ulong)(cell / 3)) % 451);
            default: return 1000;
        }
    }

    /// <summary>Was die Nachbarn ausmachen, in Prozent: Windparks nehmen sich den Wind, Solarfelder teilen sich die Technik, Algen lieben Abgase, Meereswärme kühlt das Wasser.</summary>
    public int NeighbourPercent(StationKind k, int cell) => k switch
    {
        StationKind.Wind => Math.Max(40, 100 - 14 * _stations.Count(o => o.Kind == k && o.Cell != cell && Map.Distance(o.Cell, cell) < 230)),
        StationKind.Ocean => Math.Max(40, 100 - 15 * _stations.Count(o => o.Kind == k && o.Cell != cell && Map.Distance(o.Cell, cell) < 520)),
        StationKind.Solar => 100 + 5 * Math.Min(6, Map.Around(cell).Count(c => _at[c]?.Kind == k)),
        StationKind.Algae => AlgaePercent(cell),
        StationKind.Updraft => 100 - 6 * Map.Around(cell).Count(c => _at[c] != null || _placeAt[c] != 0 || !Dry(Map.Ground[c])),
        _ => 100,
    };

    /// <summary>Ein Schornstein, der voll raucht, reicht für drei Farmen, dann teilen sie sich die Abgase. Ein kalter gibt nichts.</summary>
    int AlgaePercent(int cell)
    {
        long smoke = 0; int farms = 1;
        foreach (int c in Map.Around(cell, 2))
            if (_at[c] is { } o) { smoke += o.Smoke; if (o.Kind == StationKind.Algae && c != cell) farms++; }
        return 100 + (int)Math.Min(AlgaeExtra, 3 * AlgaeExtra * smoke / 1_000_000 / farms);
    }

    /// <summary>Höchste Leistung in MW. Kohle, Gas und Speicher schaffen sie immer, Wind und Sonne nur an besten Tagen.</summary>
    public int PeakMw(StationKind k, int level = 1)
    {
        var s = k.Spec();
        return (int)((long)s.Mw * Spec.Scale * StationSpec.LevelPercent[level] / 100 * (100 + PowerBonus[(int)s.Group] + KindBonus[(int)k]) / 100);
    }
    public int PeakMw(Station s) => PeakMw(s.Kind, s.Level);

    /// <summary>Womit man hier im Schnitt rechnen kann, in Prozent der höchsten Leistung. Das zeigt die Karte beim Bauen.</summary>
    public int MeanPercent(StationKind k, int cell) => MeanPercent(k, cell, SiteOf(k, cell), NeighbourPercent(k, cell));
    int MeanPercent(StationKind k, int cell, int site, int beside)
    {
        site = site * beside / 100;
        return k switch
        {
            StationKind.Wind => site * 50 / 1000,
            StationKind.Hydro => 50 * site / 1000,
            StationKind.Tide => 32 * site / 1000,
            StationKind.Solar or StationKind.Updraft or StationKind.Kite or StationKind.Lightning or StationKind.Aurora => (RowMean(k, Map.Y(cell)) * site / 1000 + 5) / 10,
            StationKind.Algae => 95 * beside / 200,
            StationKind.Ocean => beside,
            _ => 100,
        };
    }

    public long StoreRoom(Station s) => (long)PeakMw(s) * s.Spec.StoreSeconds * StorePercent / 100;
    /// <summary>Der Stausee hängt am Fluss, nicht an den Turbinen. Mehr Stufen geben mehr Spitze, aber nicht mehr Wasser.</summary>
    public long LakeRoom(Station s) => (long)Inflow(s) * 700;
    public int Inflow(Station s) => PeakMw(s.Kind) / 2 * s.Site / 1000;

    // ---- Bauen ----

    /// <summary>Nächster Knoten im Stromnetz, an den ein neues Werk angeschlossen würde, oder -1.</summary>
    public int NearestNode(int cell, bool pipe = false)
    {
        int best = -1, least = int.MaxValue;
        void Try(int c) { int d = Map.Distance(cell, c); if (c != cell && d <= LineRules.MaxCells * 100 && d < least) (best, least) = (c, d); }
        foreach (var s in _stations)
            if (pipe ? s.Kind is StationKind.Gas or StationKind.GasWell : s.Kind is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort)) Try(s.Cell);
        if (!pipe) foreach (var p in _places) if (!IsVisited(p)) Try(p.Cell);
        return best;
    }

    /// <summary>In diesem Ort ist man gerade selbst. Setzt Realm.</summary>
    internal Func<int>? Visiting;
    /// <summary>
    /// Hier sieht man sich gerade um und könnte jeden Augenblick eine Fabrik anfangen. So lange endet hier keine Leitung, und es kommt kein Bauplan
    /// her, sonst wüchse der Ort auf zwei Arten zugleich.
    /// </summary>
    public bool IsVisited(Place p) => !p.Own && Visiting?.Invoke() == p.Index;

    /// <summary>So groß war ein Ort, bevor man dort selbst gebaut hat. Setzt Realm.</summary>
    internal Func<Place, int>? SizeBefore;
    /// <summary>So viel brauchen alle zusammen, die dort wohnen. Auch die, die deine eigene Fabrik dort noch nicht versorgt, werfen Müll weg.</summary>
    int PeopleMw(Place p) => p.Own ? p.MwAt(Math.Max(p.Size, SizeBefore?.Invoke(p) ?? 0)) : p.DayMw;

    static bool HasPower(StationKind k) => k is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort);

    /// <summary>Preis mit der Leitung, die gleich mitgebaut wird.</summary>
    public (long Cost, int To) Quote(StationKind k, int cell)
    {
        int to = HasPower(k) ? NearestNode(cell) : -1;
        return (CostOf(k) + (to >= 0 ? LineCost(LineKind.Power, cell, to) : 0), to);
    }

    internal bool Build(StationKind k, int cell, bool join = true)
    {
        if (cell < 0 || cell >= Map.Count || Why(k, cell) != BuildLimit.None) return false;
        int to = join && HasPower(k) ? NearestNode(cell) : -1;
        Add(new Station(k, cell) { Stock = k == StationKind.Algae ? 60_000 : 0 });
        if (to >= 0) AddLine(new Line(LineKind.Power, cell, to, Map.Distance(cell, to)));
        return true;
    }

    internal void Add(Station s)
    {
        s.Site = SiteOf(s.Kind, s.Cell);
        if (s.Kind == StationKind.Coal) s.Coal = CoalAround(s.Cell);
        _stations.Add(s); _at[s.Cell] = s;
        Touch();
    }
    internal void AddLine(Line l) { if (l.Kind == LineKind.Power && _outages.TryGetValue(l.Ends, out long until) && until > Now) l.OutUntil = until; _lines.Add(l); Touch(); }
    void Touch() { _dirty = true; Changes++; }
    /// <summary>Muss neu verdrahtet werden, und wie oft hat sich etwas geändert? Zum Zurücksetzen, wenn man nur kurz etwas nachsehen wollte, siehe RealmResearch.With.</summary>
    internal (bool Dirty, int Changes) Wires { get => (_dirty, Changes); set => (_dirty, Changes) = value; }

    /// <summary>Kann zwischen diesen Feldern eine Leitung liegen?</summary>
    public bool CanJoin(LineKind kind, int a, int b)
    {
        if (a == b || Map.Distance(a, b) > LineRules.MaxCells * 100 || _lines.Any(l => l.Kind == kind && l.Joins(a, b))) return false;
        return Ends(kind, a) && Ends(kind, b);
    }
    /// <summary>Darf hier so eine Leitung enden?</summary>
    public bool Ends(LineKind kind, int cell) => kind == LineKind.Pipe ? _at[cell]?.Kind is StationKind.Gas or StationKind.GasWell
        : _at[cell] is { } s ? HasPower(s.Kind) : PlaceAt(cell) is { } p && p.Cell == cell && !IsVisited(p);
    internal bool Join(LineKind kind, int a, int b)
    {
        if (!CanJoin(kind, a, b)) return false;
        AddLine(new Line(kind, a, b, Map.Distance(a, b)));
        return true;
    }

    /// <summary>Beim Abreißen gibt es die Hälfte zurück.</summary>
    public long RefundOf(Station s) => Scaled((long)s.Spec.Cost * StationSpec.PaidPercent(s.Level) / 100) / 2;
    internal bool Remove(int cell)
    {
        if (_at[cell] is not { } s) return false;
        _stations.Remove(s); _at[cell] = null;
        Cut(l => l.A == cell || l.B == cell);
        Touch();
        return true;
    }
    internal bool RemoveLine(LineKind kind, int a, int b)
    {
        if (Cut(l => l.Kind == kind && l.Joins(a, b)) == 0) return false;
        Touch();
        return true;
    }
    int Cut(Predicate<Line> which)
    {
        // Mitten in der Belastungsprobe wäre eine Leitung sonst im richtigen Augenblick weg und gleich wieder da
        if (Tests) foreach (var l in _lines) if (l.Far && which(l)) _outages[l.Ends] = Math.Max(_outages.GetValueOrDefault(l.Ends), Now + OutageSeconds * World.TicksPerSecond);
        return _lines.RemoveAll(which);
    }

    /// <summary>
    /// Kurze Kabel im eigenen Gebiet, höchstens so weit vom Ort weg. Alles andere ist eine Fernleitung, egal in wie viele Stücke man sie teilt: Irgendein
    /// Stück liegt immer weit draußen oder führt über die Grenze.
    /// </summary>
    bool IsLocal(Line l, int reach) => l.Length <= reach && Map.Owner[l.A] == Map.Owner[l.B] && OwnerOf(l.A) is { } p && Map.Distance(l.A, p.Cell) <= reach && Map.Distance(l.B, p.Cell) <= reach;
    public const int TownReach = LineRules.FreeCells * 150;
    const int StormReach = 500;
    internal bool Upgrade(Station s)
    {
        if (s.Level >= LevelCap(s.Kind)) return false;
        s.Level++; Touch();
        return true;
    }
    internal bool Upgrade(Line l)
    {
        if (l.Level >= LineCap || l.Kind == LineKind.Pipe) return false;
        l.Level++; Touch();
        return true;
    }
    /// <summary>Aus dem alten Kohlekraftwerk wird ein Speicher, Gebäude und Leitungen bleiben.</summary>
    internal bool Convert(Station s)
    {
        if (!CanConvert(s)) return false;
        _stations.Remove(s);
        Add(new Station(StationKind.HeatStore, s.Cell) { Level = s.Level });
        return true;
    }
    public bool CanConvert(Station s) => s.Kind == StationKind.Coal && IsUnlocked(StationKind.HeatStore) && Fullest(s.Coal) == null;
}
