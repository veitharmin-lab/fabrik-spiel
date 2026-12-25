namespace Fabrik.Sim;

// Das Lager der Firma. Es hängt an Realm und zieht deshalb mit, wenn man in eine andere Region geht. Was darin liegt, bezahlt beim Bauen auf den
// Karten von selbst einen Teil des Preises. Fehlt etwas, kostet es eben Geld, es ist nie eine Sperre.

/// <summary>So viel Prozent vom Preis können aus diesem Teil bestehen.</summary>
public readonly record struct FreightShare(ItemType Item, int Percent);

public static class FreightNeeds
{
    static readonly FreightShare[] None = [];
    static FreightShare[] Of(int steel = 0, int blades = 0, int generators = 0, int cells = 0) =>
        new FreightShare[] { new(ItemType.Steel, steel), new(ItemType.Blade, blades), new(ItemType.Generator, generators), new(ItemType.Cell, cells) }.Where(s => s.Percent > 0).ToArray();

    /// <summary>Woraus ein Werk besteht. Zusammen höchstens 65 %, Geld braucht es immer.</summary>
    static readonly Dictionary<StationKind, FreightShare[]> Stations = new()
    {
        [StationKind.Copy] = Of(steel: 25, generators: 15),
        [StationKind.Hub] = Of(steel: 45),
        [StationKind.Institute] = Of(steel: 15, cells: 15),
        [StationKind.Coal] = Of(steel: 40, generators: 15),
        [StationKind.Gas] = Of(steel: 30, generators: 20),
        [StationKind.GasWell] = Of(steel: 50),
        [StationKind.Wind] = Of(steel: 15, blades: 30, generators: 20),
        [StationKind.Solar] = Of(steel: 15),
        [StationKind.Hydro] = Of(steel: 20, generators: 25),
        [StationKind.Geo] = Of(steel: 35, generators: 15),
        [StationKind.Waste] = Of(steel: 35, generators: 15),
        [StationKind.Nuclear] = Of(steel: 30, generators: 15),
        [StationKind.Oil] = Of(steel: 30, generators: 20),
        [StationKind.OilRig] = Of(steel: 55),
        [StationKind.Algae] = Of(steel: 20),
        [StationKind.Tide] = Of(steel: 20, blades: 20, generators: 25),
        [StationKind.Updraft] = Of(steel: 25, blades: 5, generators: 15),
        [StationKind.Kite] = Of(steel: 10, blades: 20, generators: 25),
        [StationKind.Lightning] = Of(steel: 35, cells: 20),
        [StationKind.Ocean] = Of(steel: 35, generators: 20),
        [StationKind.Aurora] = Of(steel: 40, cells: 10),
        [StationKind.Fusion] = Of(steel: 35, generators: 10, cells: 10),
        [StationKind.SpacePort] = Of(steel: 45),
        [StationKind.Receiver] = Of(steel: 35, cells: 10),
        [StationKind.Battery] = Of(steel: 10, cells: 55),
        [StationKind.Pumped] = Of(steel: 25, generators: 25),
        [StationKind.Hydrogen] = Of(steel: 35, cells: 15),
        [StationKind.HeatStore] = Of(steel: 30),
    };
    public static FreightShare[] Of(StationKind k) => Stations.GetValueOrDefault(k, None);
    public static FreightShare[] Of(LineKind k) => k == LineKind.Pipe ? Pipe : Power;
    static readonly FreightShare[] Power = Of(steel: 40), Pipe = Of(steel: 50);
    /// <summary>Ein Solarsatellit mit seiner Rakete.</summary>
    public static readonly FreightShare[] Launch = Of(steel: 15, cells: 25);
}

/// <summary>Was ein Kauf auf der Karte wirklich kostet.</summary>
/// <param name="Cost">Voller Preis</param>
/// <param name="Cash">Davon bleibt so viel in Geld zu zahlen</param>
/// <param name="Parts">So viele Stücke kommen aus dem Lager, je ItemType</param>
/// <param name="Inside">Davon stecken so viele im Werk selbst, der Rest in der Leitung</param>
public sealed record PartBill(long Cost, long Cash, int[] Parts, int[] Inside)
{
    /// <summary>So viel Prozent vom Preis kommen aus dem Lager.</summary>
    public int Percent => Cost == 0 ? 0 : (int)((Cost - Cash) * 100 / Cost);
}

public sealed class Depot
{
    readonly int[] _have = new int[FreightRules.Items];
    readonly long[] _came = new long[FreightRules.Items], _used = new long[FreightRules.Items], _back = new long[FreightRules.Items];
    public int CountOf(ItemType t) => _have[(int)t];
    /// <summary>Je angekommen, beim Bauen verbraucht und beim Abreißen zurückgekommen.</summary>
    public long CameOf(ItemType t) => _came[(int)t];
    public long UsedOf(ItemType t) => _used[(int)t];
    public long BackOf(ItemType t) => _back[(int)t];
    /// <summary>Hier lag schon einmal etwas, ab dann lohnt es sich, das Lager zu zeigen.</summary>
    public bool Known => _came.Any(n => n > 0);

    static long Worth(Func<ItemType, long> count) => FreightRules.Parts.Sum(p => p.Value * count(p.Item));
    /// <summary>Wert in Dollar: was da liegt, was je kam und was je verbaut wurde.</summary>
    public long Value => Worth(t => CountOf(t));
    public long CameValue => Worth(CameOf);
    public long UsedValue => Worth(UsedOf);

    /// <summary>Ein Zug aus dieser Region kommt an.</summary>
    internal void Put(ItemType t, int n, int place)
    {
        _have[(int)t] += n; _came[(int)t] += n;
        SupplyOf(place).Now[(int)t] += n;
    }
    internal void Use(int[] parts) { for (int i = 0; i < parts.Length; i++) { _have[i] -= parts[i]; _used[i] += parts[i]; } }
    /// <summary>Aus einem abgerissenen Werk. Das darf über die Grenze gehen, dann nehmen die Bahnhöfe so lange nichts an.</summary>
    internal void Return(int[] parts) { for (int i = 0; i < parts.Length; i++) { _have[i] += parts[i]; _back[i] += parts[i]; } }

    // ---- Was in den Werken auf den Karten steckt ----

    readonly SortedDictionary<int, int[]> _inside = new(); // nach Ebene und Feld
    static int Key(Layer l, int cell) => (int)l * 100_000 + cell;
    /// <summary>Null, wenn dort nur Geld verbaut ist.</summary>
    public int[]? InsideOf(Layer l, int cell) => _inside.GetValueOrDefault(Key(l, cell));
    internal void BuiltIn(Layer l, int cell, int[] parts)
    {
        if (parts.All(n => n == 0)) return;
        if (!_inside.TryGetValue(Key(l, cell), out var sum)) _inside[Key(l, cell)] = sum = new int[FreightRules.Items];
        for (int i = 0; i < parts.Length; i++) sum[i] += parts[i];
    }
    internal void Forget(Layer l, int cell) => _inside.Remove(Key(l, cell));

    // ---- Was jede Region liefert ----

    /// <summary>
    /// Die letzten zwanzig Minuten einer Region. Ruht sie, liefert sie im Schnitt so weiter. Minuten, in denen das Lager für ein Teil voll war,
    /// zählen für dieses Teil nicht. Sonst hieße ein volles Lager, dass die Fabrik nichts schafft.
    /// </summary>
    internal sealed class Supply
    {
        public const int Minutes = World.DayTicks / World.TicksPerSecond / 60;
        /// <summary>Je Teil die Stücke der gezählten Minuten.</summary>
        public readonly List<int>[] Day = Enumerable.Range(0, FreightRules.Items).Select(_ => new List<int>()).ToArray();
        public readonly int[] Now = new int[FreightRules.Items];
        public readonly bool[] Full = new bool[FreightRules.Items];
        public readonly long[] Rest = new long[FreightRules.Items];
        public int Second;
        public int Sum(int item) { int n = 0; foreach (int m in Day[item]) n += m; return n; }
    }
    readonly SortedDictionary<int, Supply> _supply = new();
    Supply SupplyOf(int place) => _supply.TryGetValue(place, out var s) ? s : _supply[place] = new();
    /// <summary>Dort steht kein Bahnhof mehr.</summary>
    internal void StopSupply(int place) => _supply.Remove(place);

    /// <summary>Wer weggeht: Weiter kommt höchstens, was die Fabrik so, wie sie jetzt dasteht, noch machen kann.</summary>
    /// <param name="most">je ItemType Stücke je Minute</param>
    internal void Limit(int place, double[] most)
    {
        if (!_supply.TryGetValue(place, out var s)) return;
        foreach (var p in FreightRules.Parts)
        {
            var day = s.Day[(int)p.Item];
            long sum = s.Sum((int)p.Item), max = (long)Math.Ceiling(most[(int)p.Item] * day.Count);
            if (sum <= max) continue;
            long before = 0, given = 0; // gleichmäßig weniger, ohne dass beim Runden etwas verschwindet
            for (int i = 0; i < day.Count; i++) { before += day[i]; int n = (int)(before * max / sum - given); given += n; day[i] = n; }
        }
    }

    /// <summary>So viele Stücke je Minute bringt eine Region im Schnitt.</summary>
    public double PerMinute(int place, ItemType t) => _supply.TryGetValue(place, out var s) && s.Day[(int)t].Count is > 0 and var n ? (double)s.Sum((int)t) / n : 0;
    /// <summary>Dasselbe in Dollar.</summary>
    public long ValuePerMinute(int place) => (long)FreightRules.Parts.Sum(p => p.Value * PerMinute(place, p.Item));

    /// <summary>Einmal je Sekunde: in der eigenen Region mitschreiben, die anderen liefern lassen.</summary>
    internal void Step(World w)
    {
        int active = w.Regions.Active;
        if (w.FreightYards.Count > 0) Count(w, SupplyOf(active));
        foreach (var (place, s) in _supply)
        {
            if (place == active) continue;
            foreach (var p in FreightRules.Parts)
            {
                int i = (int)p.Item, whole = s.Day[i].Count * 60;
                if (whole == 0) continue;
                s.Rest[i] += s.Sum(i);
                int n = (int)(s.Rest[i] / whole);
                if (n == 0) continue;
                s.Rest[i] -= (long)n * whole;
                n = Math.Min(n, Math.Max(0, w.DepotRoomFor(p.Item))); // ist das Lager voll, wartet auch dort das Band
                _have[i] += n; _came[i] += n;
            }
        }
    }

    static void Count(World w, Supply s)
    {
        foreach (var p in FreightRules.Parts) s.Full[(int)p.Item] |= w.DepotRoomFor(p.Item) <= 0;
        if (++s.Second < 60) return;
        s.Second = 0;
        foreach (var p in FreightRules.Parts)
        {
            int i = (int)p.Item;
            if (!s.Full[i]) s.Day[i].Add(s.Now[i]);
            if (s.Day[i].Count > Supply.Minutes) s.Day[i].RemoveAt(0);
            (s.Now[i], s.Full[i]) = (0, false);
        }
    }

    // ---- Spielstand ----

    /// <param name="Inside">Ebene, Feld, dann je ItemType die Stücke</param>
    internal sealed record Data(int[] Have, long[] Came, long[] Used, long[] Back, int[][] Inside, SupplyData[] Supply);
    /// <param name="Day">Je ItemType die Minuten</param>
    internal sealed record SupplyData(int Place, int[][] Day, int[] Now, bool[] Full, long[] Rest, int Second);

    internal Data? Save() => !Known && _supply.Count == 0 ? null : new((int[])_have.Clone(), (long[])_came.Clone(), (long[])_used.Clone(), (long[])_back.Clone(),
        _inside.Select(e => (int[])[e.Key / 100_000, e.Key % 100_000, .. e.Value]).ToArray(),
        _supply.Select(e => new SupplyData(e.Key, e.Value.Day.Select(m => m.ToArray()).ToArray(), (int[])e.Value.Now.Clone(), (bool[])e.Value.Full.Clone(), (long[])e.Value.Rest.Clone(), e.Value.Second)).ToArray());

    internal void Load(Data? d)
    {
        if (d == null) return;
        Fill(d.Have, _have); Fill(d.Came, _came); Fill(d.Used, _used); Fill(d.Back, _back);
        foreach (var row in d.Inside) { var parts = new int[FreightRules.Items]; Fill(row[2..], parts); _inside[Key((Layer)row[0], row[1])] = parts; }
        foreach (var q in d.Supply)
        {
            var s = SupplyOf(q.Place);
            for (int i = 0; i < Math.Min(q.Day.Length, s.Day.Length); i++) s.Day[i].AddRange(q.Day[i]);
            Fill(q.Now, s.Now); Fill(q.Full, s.Full); Fill(q.Rest, s.Rest); s.Second = q.Second;
        }
    }
    /// <summary>Später kommen Teile dazu, dann sind die Listen im Spielstand kürzer.</summary>
    internal static void Fill<T>(T[] from, T[] to) => Array.Copy(from, to, Math.Min(from.Length, to.Length));
}

public sealed partial class Realm
{
    /// <summary>Lager der Firma für alles, was auf den Karten verbaut wird.</summary>
    public Depot Depot { get; } = new();

    /// <summary>Was ein Werk hier samt Leitung wirklich kostet. Board.Quote bleibt der volle Preis.</summary>
    public PartBill PriceAfterParts(Board b, StationKind k, int cell) => PriceAfterParts(k, b.CostOf(k), b.Quote(k, cell).Cost - b.CostOf(k));
    /// <summary>Auch für Ausbau, Umbau und Bauplan. <paramref name="line"/> ist der Preis der Leitung, die gleich mitgebaut wird.</summary>
    public PartBill PriceAfterParts(StationKind k, long cost, long line = 0) => Bill(FreightNeeds.Of(k), cost, FreightNeeds.Of(LineKind.Power), line);
    public PartBill PriceAfterParts(LineKind k, long cost) => Bill([], 0, FreightNeeds.Of(k), cost);
    public PartBill LaunchAfterParts(Board b) => Bill([], 0, FreightNeeds.Launch, b.LaunchCost);

    PartBill Bill(FreightShare[] station, long cost, FreightShare[] line, long lineCost)
    {
        var parts = new int[FreightRules.Items]; var inside = new int[FreightRules.Items]; long saved = 0;
        void Take(FreightShare[] need, long price, bool stays)
        {
            foreach (var (item, percent) in need)
            {
                int i = (int)item, value = FreightRules.Of(item)!.Value;
                int n = (int)Math.Clamp(price * percent / 100 / value, 0, Depot.CountOf(item) - parts[i]);
                parts[i] += n; saved += (long)n * value;
                if (stays) inside[i] += n;
            }
        }
        Take(station, cost, true); Take(line, lineCost, false);
        return new(cost + lineCost, cost + lineCost - saved, parts, inside);
    }

    /// <summary>Einzige Stelle, an der auf den Karten bezahlt wird: erst Teile aus dem Lager, der Rest in Geld.</summary>
    /// <param name="cell">Werk, in dem die Teile danach stecken</param>
    bool Pay(PartBill bill, Layer layer = 0, int cell = -1)
    {
        if (bill.Cash > _w.Money) return false;
        Take(-bill.Cash);
        Depot.Use(bill.Parts);
        if (cell >= 0) Depot.BuiltIn(layer, cell, bill.Inside);
        return true;
    }

    /// <summary>
    /// Beim Abreißen kommt die Hälfte zurück: vom Geld als Geld, von den Teilen als Teile. Zusammen ist es nie mehr als Board.RefundOf,
    /// und aus Teilen wird so nie Geld.
    /// </summary>
    public (long Cash, int[] Parts) RefundAfterParts(Board b, Station s)
    {
        long worth = b.RefundOf(s), half = 0;
        var back = new int[FreightRules.Items];
        if (Depot.InsideOf(b.Spec.Layer, s.Cell) is { } inside)
        {
            foreach (var p in FreightRules.Parts) { half += (long)inside[(int)p.Item] * p.Value; back[(int)p.Item] = inside[(int)p.Item] / 2; }
            half /= 2;
            if (half > worth) { for (int i = 0; i < back.Length; i++) back[i] = (int)(back[i] * worth / half); half = worth; } // nach einem Umbau
        }
        return (worth - half, back);
    }

    bool Refund(Board b, Station s)
    {
        var (cash, parts) = RefundAfterParts(b, s);
        if (!b.Remove(s.Cell)) return false;
        Take(cash);
        Depot.Return(parts); Depot.Forget(b.Spec.Layer, s.Cell);
        return true;
    }
}
