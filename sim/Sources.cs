namespace Fabrik.Sim;

// Alles, was Strom ins Netz gibt: Kraftwerke (Power.cs), Windräder und Batterien. Dazu der Wind selbst.

/// <summary>Eine Stromquelle. Was sie gerade kann und gibt, verteilt SolveGrid.</summary>
public abstract class Source(EntityKind kind, int x, int y, Dir dir) : Entity(kind, x, y, dir)
{
    internal const int Ranks = 7;
    /// <summary>Was zuerst Strom gibt: 0 Wind und Sonne, 1 Batterie, 2 Öl aus einer Leitung, die überläuft, 3 Kohle, 4 Öl, 5 Diesel, 6 Speicher für die Nacht. So bleibt Kohle übrig, solange es ohne geht.</summary>
    internal virtual int Rank => 3;
    /// <summary>Anschlüsse auf allen vier Seiten, und was von einer anderen Quelle kommt, darf hindurch. So hängen sie in einer Kette.</summary>
    public virtual bool IsHub => false;
    public bool GivesOn(Dir side) => IsHub || Dir == side;

    /// <summary>So viel könnte es gerade liefern.</summary>
    public int AvailableKw { get; internal set; }
    /// <summary>So viel nimmt das Netz wirklich ab.</summary>
    public int LoadKw { get; internal set; }
    /// <summary>Anteil, der gerade in die eigene Fabrik geht.</summary>
    public int FactoryKw { get; internal set; }
    internal PlantLimit Limit;
    /// <summary>
    /// Der letzte Rest im Ofen bleibt den eigenen Minen, die Stadt bekommt solange nichts. Sonst blieben sie bei jeder
    /// kleinen Lücke stehen, brächten noch weniger Kohle, und am Ende stünde alles.
    /// </summary>
    internal bool Saving;
    /// <summary>Anteil, der gerade in die eigene Fabrik und an Verträge geht.</summary>
    internal int FirmKw;
    /// <summary>Dasselbe für Verträge: Der Bunker ist leer, und was noch brennt, bleibt ihnen. Sonst nähmen die Städte die Kohle weg, die für den Vertrag gereicht hätte.</summary>
    internal bool Holding;
    /// <summary>So viel gäbe sie gerade noch dazu. Für einen Vertrag gibt ein Kraftwerk auch mehr, als sein Druck den Städten lässt, dann bleibt nichts.</summary>
    internal int RestKw => Holding && this is Store ? 0 : Math.Max(0, AvailableKw - LoadKw);
    /// <summary>So viel darf im jetzigen Rechenschritt verteilt werden.</summary>
    internal int OfferKw;
    internal int OwnKw, OwnKwCalm; // davon für die eigene Fabrik, auch bei Flaute
    internal bool ReachesCity;
    /// <summary>Führt es zu einer Stadt oder wenigstens zu einem Mast?</summary>
    public bool HasUse { get; internal set; } = true; // bis zum ersten Rechnen, in der Pause Gebautes ist noch nicht dran
    /// <summary>Leitung, zu der es gehört. Nur bei Quellen, durch die Strom hindurchdarf.</summary>
    internal CableLine? Line;

    /// <summary>So viel ist auch in einer Flaute sicher. Danach richtet sich, ob ein Vertrag passt.</summary>
    internal virtual int CalmKw => AvailableKw;
    /// <summary>Was es gerade übrig hat, darf in die Speicher. Kohle nicht, sie lässt sich selbst liegen lassen.</summary>
    internal virtual bool Charges => false;
    /// <summary>So viel zählt auf Dauer noch als frei, damit Städte wachsen. Negativ, solange Wind mehr bringt als im Schnitt oder eine Batterie aushilft.</summary>
    internal virtual int ReserveKw => 0;
    /// <summary>So viel bringt es im Schnitt eines Tages höchstens, wenn niemand mehr eingreift. Danach zahlt eine Region, in der man nicht ist.</summary>
    internal virtual int DayKw(World w) => AvailableKw;
    /// <summary>Darf mit dem Rest Labore versorgen.</summary>
    internal bool FeedsLabs;
    /// <summary>Hat schon einmal Strom geliefert, siehe World.StepSight.</summary>
    internal bool Ran;

    // ---- Übriger Strom ----

    /// <summary>So viel käme nach Fabrik, Verträgen und Städten noch durch die Kabel.</summary>
    internal int OutletKw;
    internal bool Selling;
    internal virtual bool MaySell => false;
    /// <summary>Verkauft es gerade, was keiner braucht?</summary>
    internal virtual void Decide() => Selling = OutletKw > 0;
    /// <summary>Einen Tick lang so viel hergeben.</summary>
    internal virtual void Spend(int kw) { }
    /// <summary>So viel ging in den letzten zehn Sekunden im Schnitt billig ins Netz. Nach dem Laden oder Bauen gilt erst der Schnitt seitdem, sonst stünde dort bis zu zehn Sekunden lang 0. Reine Anzeige.</summary>
    public int SurplusKw { get; private set; }
    long _sold;
    int _counted; // so viele Ticks stecken in _sold
    bool _measured; // schon einmal zehn Sekunden voll
    internal void CountSold(long tick)
    {
        if (Selling) _sold += OutletKw;
        _counted++;
        bool full = tick % (10 * World.TicksPerSecond) == 0;
        if (full || !_measured) SurplusKw = (int)(_sold / _counted);
        if (full) (_sold, _counted, _measured) = (0, 0, true);
    }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>
/// Der Wind hängt nur an Seed und Tick, deshalb steht er in keinem Spielstand und ist für alle derselbe. Windphasen von
/// fünf bis neun Minuten wechseln mit Flauten von anderthalb bis drei Minuten, dazwischen liegt je eine Minute Übergang.
/// </summary>
public static class WindRules
{
    public const int Hold = 5 * World.TicksPerSecond;      // so lange bleibt er gleich, sonst rechnete das Netz dauernd neu
    public const int Cycle = 11_200;                       // 9 Minuten 20 Sekunden, teilt den Tag nicht, die Flaute wandert also
    const int LatestStart = 2_000, ShortestCalm = 1_800, LongestCalm = 3_600, Change = 60 * World.TicksPerSecond, Gust = 45 * World.TicksPerSecond;
    public const int CalmMost = 8;                         // Prozent, mehr weht in einer Flaute nicht
    /// <summary>So viel Prozent bringt ein Windrad im Schnitt. Folgt aus den Zahlen hier, ein Test rechnet nach.</summary>
    public const int MeanPercent = 35;
    /// <summary>So viel Prozent zählen für das Wachsen der Städte: zwei Drittel vom Schnitt, der Rest füllt die Batterien.</summary>
    public const int CountPercent = 23;

    public const int TurbineKw = 5_000, BigTurbineKw = 10_000;
    /// <summary>Ab diesem Abstand (Mitte zu Mitte, in Feldern) nehmen sich Windräder keinen Wind mehr weg.</summary>
    public const int Spacing = 12, BigSpacing = 16;
    const int LeastYield = 40; // Prozent, wenn sie sich berühren

    static int Pick(int seed, long n, int what, int min, int max) =>
        min + (int)(Rng.Mix(Rng.Mix((uint)seed ^ 0x57494E4400000000UL) ^ Rng.Mix((ulong)n * 8 + (ulong)what)) % (ulong)(max - min + 1));

    /// <summary>Windstärke in Prozent.</summary>
    public static int At(int seed, long tick)
    {
        tick -= tick % Hold;
        long k = tick / Cycle; int now = (int)(tick % Cycle);
        // Abstand zur letzten, jetzigen und nächsten Flaute. Die Nummern beginnen bei 1, davor gibt es noch eine
        int away = int.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            int start = Pick(seed, k + i, 0, 0, LatestStart) + (i - 1) * Cycle, end = start + Pick(seed, k + i, 1, ShortestCalm, LongestCalm);
            away = Math.Min(away, Math.Max(0, Math.Max(start - now, now - end)));
        }
        long g = tick / Gust; int part = (int)(tick % Gust);
        int Between(int what, int min, int max) => (Pick(seed, g, what, min, max) * (Gust - part) + Pick(seed, g + 1, what, min, max) * part) / Gust;
        int breeze = (Between(2, 11, 90) + Between(3, 11, 99)) / 2, calm = Between(4, 0, CalmMost);
        return calm + (breeze - calm) * Math.Min(away, Change) / Change;
    }

    /// <summary>So oft weht wie viel Prozent, ausgezählt über viele Tage auf mehreren Karten.</summary>
    internal static readonly int[] Often = Count();
    static int[] Count()
    {
        var often = new int[101];
        for (int seed = 1; seed <= 4; seed++) for (long t = 0; t < 40L * World.DayTicks; t += Hold) often[At(seed, t)]++;
        return often;
    }

    /// <summary>Flaute, solange kaum etwas ankommt.</summary>
    public static bool IsCalm(int percent) => percent <= CalmMost;

    /// <summary>Ertrag in Prozent bei diesem Abstand zum nächsten Windrad.</summary>
    /// <param name="full">ab hier ist er voll</param>
    public static int YieldAt(double distance, int full) =>
        distance >= full ? 100 : LeastYield + (int)((100 - LeastYield) * Math.Max(0, distance - 2) / (full - 2));
}

/// <summary>Turm mit drei Blättern. Braucht nichts, gibt auf allen vier Seiten Strom, solange der Wind weht.</summary>
public sealed class Turbine : Source
{
    public Turbine(int x, int y, EntityKind kind) : base(kind, x, y, Dir.East) => FeedsLabs = true;

    public int BaseKw => Kind == EntityKind.Turbine2 ? WindRules.BigTurbineKw : WindRules.TurbineKw;
    internal override int Rank => 0;
    public override bool IsHub => true;
    internal override bool MaySell => true;
    internal override bool Charges => true;
    /// <summary>So viel Prozent bleiben, wenn andere Windräder in der Nähe Wind wegnehmen.</summary>
    public int YieldPercent { get; internal set; } = 100;
    /// <summary>Bei vollem Wind, mit Upgrades und Abstand.</summary>
    public int MaxKw { get; internal set; }
    internal override int CalmKw => 0; // in einer Flaute kann es auch ganz still werden
    internal override int ReserveKw => MaxKw * WindRules.CountPercent / 100 - LoadKw;
    internal override int DayKw(World w) => (int)((long)MaxKw * WindRules.MeanPercent / 100);
    internal static int FullSpacing(EntityKind k) => k == EntityKind.Turbine2 ? WindRules.BigSpacing : WindRules.Spacing;
}

public sealed partial class World
{
    readonly List<Turbine> _turbines = new();
    public IReadOnlyList<Turbine> Turbines => _turbines;
    /// <summary>Alle Quellen in der Reihenfolge, in der sie im Netz stehen. Gilt bis zum nächsten Umbau.</summary>
    readonly List<Source> _sources = new();
    IEnumerable<Source> AllSources => _plants.Concat<Source>(_turbines).Concat(_batteries).Concat(_inverters).Concat(_sandStores).Concat(_burners);
    bool IsHub(int node) => node >= _joints.Length && node < _joints.Length + _sources.Count && _sources[node - _joints.Length].IsHub;
    /// <summary>Rechnet gerade so, als wäre Flaute.</summary>
    bool _calm;

    /// <summary>Windstärke in Prozent, ändert sich alle paar Sekunden.</summary>
    public int WindPercent { get; private set; }
    public int WindKw => _turbines.Sum(t => t.LoadKw);

    /// <summary>Leistung bei vollem Wind mit Upgrades, ohne Nachbarn.</summary>
    public int TurbineKwOf(EntityKind k) => (k == EntityKind.Turbine2 ? WindRules.BigTurbineKw : WindRules.TurbineKw) / 100 * PowerPercentOf(Upgrade.Wind);

    /// <summary>Ertrag an dieser Stelle in Prozent, der nächste Nachbar zählt.</summary>
    public int YieldAt(EntityKind k, int x, int y, Turbine? self = null)
    {
        double best = double.MaxValue, half = SizeOf(k) / 2.0; int full = Turbine.FullSpacing(k);
        foreach (var t in _turbines)
        {
            if (t == self) continue;
            double dx = t.X + t.Size / 2.0 - x - half, dy = t.Y + t.Size / 2.0 - y - half;
            best = Math.Min(best, dx * dx + dy * dy);
        }
        return WindRules.YieldAt(Math.Sqrt(best), full);
    }

    /// <summary>Vorschau beim Hinstellen, auch Geplantes zählt: Ertrag hier in Prozent, und ob ein anderes dadurch weniger Wind bekäme.</summary>
    public (int yield, bool steals) WindPreview(EntityKind k, int x, int y)
    {
        var all = new List<(double x, double y, int full)>();
        void Add(EntityKind kind, int ox, int oy) => all.Add((ox + SizeOf(kind) / 2.0, oy + SizeOf(kind) / 2.0, Turbine.FullSpacing(kind)));
        foreach (var t in _turbines) Add(t.Kind, t.X, t.Y);
        foreach (var o in _orders) if (o is { Type: OrderType.Build, Kind: EntityKind.Turbine or EntityKind.Turbine2 }) Add(o.Kind, o.X, o.Y);
        static double Far((double x, double y, int) a, double x, double y) => Math.Sqrt((a.x - x) * (a.x - x) + (a.y - y) * (a.y - y));
        double best = double.MaxValue, cx = x + SizeOf(k) / 2.0, cy = y + SizeOf(k) / 2.0; bool steals = false;
        for (int i = 0; i < all.Count; i++)
        {
            double far = Far(all[i], cx, cy); best = Math.Min(best, far);
            if (steals || far >= all[i].full) continue;
            double near = double.MaxValue; // steht schon eins näher, ändert dieses nichts
            for (int j = 0; j < all.Count; j++) if (j != i) near = Math.Min(near, Far(all[j], all[i].x, all[i].y));
            steals = WindRules.YieldAt(far, all[i].full) < WindRules.YieldAt(near, all[i].full);
        }
        return (WindRules.YieldAt(best, Turbine.FullSpacing(k)), steals);
    }

    /// <summary>Nach jedem Umbau: Abstände und Leistung aller Windräder.</summary>
    void RebuildWind()
    {
        WindPercent = WindRules.At(Seed, Tick);
        foreach (var t in _turbines)
        {
            t.YieldPercent = YieldAt(t.Kind, t.X, t.Y, t);
            t.MaxKw = (int)((long)TurbineKwOf(t.Kind) * t.YieldPercent / 100);
            t.AvailableKw = (int)((long)t.MaxKw * WindPercent / 100);
        }
    }

    /// <summary>Hat sich mit dem Wind etwas geändert?</summary>
    bool StepWind()
    {
        if (Tick % WindRules.Hold != 0) return false;
        int now = WindRules.At(Seed, Tick);
        if (now == WindPercent) return false;
        WindPercent = now;
        foreach (var t in _turbines) t.AvailableKw = (int)((long)t.MaxKw * now / 100);
        return _turbines.Count > 0;
    }
}
