namespace Fabrik.Sim;

// Die Fabrik liefert Teile aufs Land. Der Güterbahnhof nimmt sie hinten von den Bändern, ein Kran lädt sie auf den Wagen, und der Zug
// bringt sie ins Lager der Firma (FreightDepot.cs). Dort bezahlen sie einen Teil von allem, was man auf Land, Kontinent und Planet baut.
// Ein neues Teil ist eine weitere Zeile in FreightRules.Parts, dazu sein Anteil an den Werken in FreightNeeds.

/// <param name="Value">So viele Dollar ersetzt ein Stück beim Bauen</param>
/// <param name="Weight">Platz auf dem Wagen</param>
/// <param name="Room">So viele warten höchstens im Trog</param>
/// <param name="Cap">So viele fasst das Lager der Firma. Alles zusammen ist je Teil rund 300.000 $ wert</param>
public sealed record FreightPart(ItemType Item, int Value, int Weight, int Room, int Cap);

public static class FreightRules
{
    public const double Price = 25_000, Growth = 1.3;
    public const int Calm = 5, Size = 5, Kw = 1_000;
    /// <summary>So viel passt auf den Wagen: 240 Stahl, 24 Rotorblätter oder 6 Generatoren.</summary>
    public const int WagonRoom = 240;
    /// <summary>Stücke je Tick, die der Kran bei vollem Strom verlädt.</summary>
    public const int LiftsPerTick = 2;
    /// <summary>Spätestens so lange nach dem ersten Stück fährt der Zug, auch halb leer. Sonst käme ein einzelnes Generatorwerk nie an.</summary>
    public const int WaitTicks = 180 * World.TicksPerSecond;
    /// <summary>In den Tunnel hinein, dann leer wieder zurück.</summary>
    public const int LeaveTicks = 4 * World.TicksPerSecond, ReturnTicks = 6 * World.TicksPerSecond;

    public static readonly FreightPart[] Parts =
    [
        new(ItemType.Steel, 50, 1, 120, 6_000),
        new(ItemType.Blade, 700, 10, 8, 400),
        new(ItemType.Generator, 3_000, 40, 3, 100),
        new(ItemType.Cell, 40, 1, 120, 7_500),
    ];

    /// <summary>Felder, die für jedes Teil einen Platz haben, sind so lang.</summary>
    internal static readonly int Items = Enum.GetValues<ItemType>().Length;
    static readonly FreightPart?[] ByItem = Enum.GetValues<ItemType>().Select(t => Parts.FirstOrDefault(p => p.Item == t)).ToArray();
    /// <summary>Null, wenn man es auf dem Land nicht braucht.</summary>
    public static FreightPart? Of(ItemType t) => (int)t < ByItem.Length ? ByItem[(int)t] : null;
}

/// <summary>Hinten auf ganzer Breite der Trog, vorn längs das Gleis. Der Zug fährt durch einen Tunnel, deshalb kann der Bahnhof überall stehen.</summary>
public sealed class FreightYard(int x, int y, Dir dir) : Entity(EntityKind.Freight, x, y, dir)
{
    internal readonly int[] Trough = new int[FreightRules.Items], Wagon = new int[FreightRules.Items];
    public int TroughOf(ItemType t) => Trough[(int)t];
    public int WagonOf(ItemType t) => Wagon[(int)t];
    /// <summary>So viel vom Platz auf dem Wagen ist belegt.</summary>
    public int Loaded { get; internal set; }
    public double Filled => (double)Loaded / FreightRules.WagonRoom;

    /// <summary>0 = der Zug steht am Bahnhof, sonst so viele Ticks unterwegs.</summary>
    public int Trip { get; internal set; }
    public bool Leaving => Trip is > 0 and <= FreightRules.LeaveTicks;
    public bool Away => Trip > 0;
    /// <summary>So lange steht schon etwas auf dem Wagen.</summary>
    public int Waited { get; internal set; }
    /// <summary>So viele Züge sind schon abgefahren.</summary>
    public int Trains { get; internal set; }
    internal int Lift; // Hundertstel eines Stücks, die der Kran schon gehoben hat

    /// <summary>So viel Prozent des nötigen Stroms kommen an. Ohne Strom steht der Kran, der Zug fährt trotzdem.</summary>
    public int Power { get; internal set; }
    /// <summary>Der Kran lädt gerade.</summary>
    public bool Working { get; private set; }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from != Dir.Opposite() || FreightRules.Of(type) is not { } part || Trough[(int)type] >= part.Room || w.DepotRoomFor(type) <= 0) return false;
        Trough[(int)type]++;
        w.Bound[(int)type]++;
        return true;
    }

    /// <summary>Was der Kran als Nächstes nimmt: wovon am meisten wartet, wenn es noch auf den Wagen passt.</summary>
    FreightPart? Next()
    {
        FreightPart? best = null; int most = 0;
        foreach (var p in FreightRules.Parts)
            if (Trough[(int)p.Item] * p.Weight > most && Loaded + p.Weight <= FreightRules.WagonRoom) (best, most) = (p, Trough[(int)p.Item] * p.Weight);
        return best;
    }
    bool TroughEmpty { get { foreach (int n in Trough) if (n > 0) return false; return true; } }

    internal void Step(World w)
    {
        Working = false;
        if (Trip > 0)
        {
            if (Trip == FreightRules.LeaveTicks) { w.Deliver(Wagon); Loaded = 0; }
            if (++Trip > FreightRules.LeaveTicks + FreightRules.ReturnTicks) Trip = 0;
            return;
        }
        var next = Next();
        if (next != null && Power > 0)
        {
            Working = true;
            for (Lift += Power * FreightRules.LiftsPerTick; Lift >= 100 && next != null; next = Next())
            {
                Lift -= 100;
                Trough[(int)next.Item]--; Wagon[(int)next.Item]++; Loaded += next.Weight;
            }
            if (next == null) Lift = 0;
        }
        if (Loaded == 0) return;
        Waited++;
        if (Loaded < FreightRules.WagonRoom && Waited < FreightRules.WaitTicks && (next != null || TroughEmpty)) return;
        (Trip, Waited, Lift) = (1, 0, 0);
        Trains++;
    }
}

public sealed partial class World
{
    readonly List<FreightYard> _yards = new();
    public IReadOnlyList<FreightYard> FreightYards => _yards;
    /// <summary>In Trögen und auf Wagen, dafür ist im Lager schon Platz vergeben.</summary>
    internal readonly int[] Bound = new int[FreightRules.Items];
    /// <summary>So viele nimmt das Lager der Firma noch an.</summary>
    public int DepotRoomFor(ItemType t) => FreightRules.Of(t) is { } p ? p.Cap - Realm.Depot.CountOf(t) - Bound[(int)t] : 0;

    /// <summary>Frei mit dem Land, vorher grau, sobald alle Städte stehen.</summary>
    BuildState StateOfFreight() => Realm.Top != null ? BuildState.Free : Realm.RegionDone || CitiesBuilt ? BuildState.Locked : BuildState.Hidden;

    void AddYard(FreightYard f)
    {
        _yards.Add(f);
        for (int i = 0; i < Bound.Length; i++) Bound[i] += f.Trough[i] + f.Wagon[i];
    }
    /// <summary>Was schon verladen oder im Trog ist, geht nicht verloren.</summary>
    void RemoveYard(FreightYard f)
    {
        _yards.Remove(f);
        Deliver(f.Wagon); Deliver(f.Trough);
        if (_yards.Count == 0) Realm.Depot.StopSupply(Regions.Active); // sonst käme von hier weiter etwas, wenn man wegzieht
    }

    /// <summary>Teile kommen im Lager an.</summary>
    internal void Deliver(int[] parts)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == 0) continue;
            Realm.Depot.Put((ItemType)i, parts[i], Regions.Active);
            Bound[i] -= parts[i];
            parts[i] = 0;
        }
    }

    void StepFreight()
    {
        foreach (var f in _yards) f.Step(this);
        if (Tick % TicksPerSecond == 0 && Realm.Top != null) Realm.Depot.Step(this);
    }

    // ---- Spielstand ----

    /// <summary>Die Bahnhöfe gehören der Region, das Lager der Firma.</summary>
    internal sealed record FreightData(YardData[] Yards, Depot.Data? Depot = null)
    {
        internal FreightData? OfRegion() => Yards.Length == 0 ? null : new(Yards);
    }
    /// <param name="State">unterwegs, gewartet, abgefahrene Züge, Kran</param>
    internal sealed record YardData(int X, int Y, Dir Dir, int[] Trough, int[] Wagon, int[] State);

    FreightData? SaveFreight()
    {
        var depot = Realm.Depot.Save();
        return _yards.Count == 0 && depot == null ? null : new(_yards.Select(f => new YardData(f.X, f.Y, f.Dir, (int[])f.Trough.Clone(), (int[])f.Wagon.Clone(), [f.Trip, f.Waited, f.Trains, f.Lift])).ToArray(), depot);
    }

    void LoadFreight(FreightData? d)
    {
        if (d == null) return;
        Realm.Depot.Load(d.Depot);
        foreach (var q in d.Yards)
        {
            var f = new FreightYard(q.X, q.Y, q.Dir) { Trip = q.State[0], Waited = q.State[1], Trains = q.State[2], Lift = q.State[3] };
            Depot.Fill(q.Trough, f.Trough); Depot.Fill(q.Wagon, f.Wagon);
            foreach (var p in FreightRules.Parts) f.Loaded += f.Wagon[(int)p.Item] * p.Weight;
            Add(f);
        }
    }
}
