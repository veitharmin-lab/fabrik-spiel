namespace Fabrik.Sim;

// Batterien: Sie laden nur aus übrigem Wind und geben in der Flaute ab, bevor Kohle verbrannt wird.

public static class BatteryRules
{
    public const int Kw = 10_000;                       // laden und abgeben
    public const long Capacity = 1_000L * 3600 * World.TicksPerSecond; // 1 MWh in kW mal Tick, reicht sechs Minuten
    public const int EfficiencyPercent = 90;            // so viel vom Geladenen kommt wieder heraus
    // Leer heißt unter einer halben Sekunde Vorrat. Weiter geht es erst mit etwas Polster, sonst flackerte das Licht
    internal const long Empty = Kw * World.TicksPerSecond / 2, Again = Capacity / 20, NotFull = Capacity / 100 * 97;
}

/// <summary>Speicher mit Anschlüssen auf allen vier Seiten.</summary>
public sealed class Battery(int x, int y) : Source(EntityKind.Battery, x, y, Dir.East)
{
    internal override int Rank => 1;
    public override bool IsHub => true;
    /// <summary>Vorrat in kW mal Tick.</summary>
    public long Stored { get; internal set; }
    public double Level => (double)Stored / BatteryRules.Capacity;
    /// <summary>So viel lädt sie gerade.</summary>
    public int ChargeKw { get; internal set; }
    /// <summary>Hat genug Vorrat zum Abgeben. Leer bleibt sie leer, bis wieder ein Polster da ist.</summary>
    internal bool Ready;
    /// <summary>Hat noch Platz. Voll bleibt sie voll, bis etwas fehlt.</summary>
    internal bool Room = true;
    /// <summary>Nur mit gutem Vorrat hilft sie einem Vertrag über die Flaute.</summary>
    internal override int CalmKw => _half ? AvailableKw : 0;
    bool _half;

    /// <summary>Was sie gibt, muss erst wieder hinein.</summary>
    internal override int ReserveKw => -LoadKw;
    internal override int DayKw(World w) => 0; // sie gibt nur zurück, was andere hineingaben

    internal override void Decide() => Selling = false;
    internal override void Spend(int kw) => Stored = Math.Max(0, Stored - kw);
    internal void Charge() => Stored = Math.Min(BatteryRules.Capacity, Stored + (long)ChargeKw * BatteryRules.EfficiencyPercent / 100);

    /// <summary>Hat sich geändert, was sie kann?</summary>
    internal bool Refresh()
    {
        bool ready = Stored >= (Ready ? BatteryRules.Empty : BatteryRules.Again), room = Stored < (Room ? BatteryRules.Capacity : BatteryRules.NotFull);
        bool half = Stored >= BatteryRules.Capacity / 2, changed = ready != Ready || room != Room || half != _half;
        (Ready, Room, _half) = (ready, room, half);
        AvailableKw = Ready ? BatteryRules.Kw : 0;
        return changed;
    }
}

public sealed partial class World
{
    readonly List<Battery> _batteries = new();
    public IReadOnlyList<Battery> Batteries => _batteries;
    /// <summary>So viel fließt gerade in alle Batterien, gemessen an der Batterie.</summary>
    public int ChargeKw { get; private set; }
    public int BatteryKw => _batteries.Sum(b => b.LoadKw);
    public long Stored => _batteries.Sum(b => b.Stored);

    /// <summary>Knoten, in den alle Batterien zusammen laden. Er kommt nach den Laboren.</summary>
    int ChargeNode => LabNode + 1;

    /// <summary>Hat sich geändert, welche Batterie abgeben oder laden kann?</summary>
    bool RefreshBatteries()
    {
        bool changed = false;
        foreach (var b in _batteries) changed |= b.Refresh();
        return changed;
    }

    /// <summary>
    /// Verteilt übrigen Wind auf die Batterien. Fabrik, Verträge und Städte behalten genau, was sie haben. Was unterwegs verloren geht,
    /// fehlt beim Laden.
    /// </summary>
    void ChargeBatteries(bool[] seen)
    {
        ChargeKw = 0;
        if (_batteries.Count == 0) return;
        int want = 0;
        for (int i = 0; i < _batteries.Count; i++)
        {
            var b = _batteries[i];
            b.ChargeKw = 0;
            want += _net[ChargeNode][i].Back.Cap = b.Room && b.LoadKw == 0 ? BatteryRules.Kw : 0;
        }
        if (want == 0) return;
        long left = 0;
        foreach (var p in _sources) left += (p.OfferKw = p is Turbine ? p.AvailableKw : p.LoadKw) - p.LoadKw;
        if (left == 0) return;
        long before = _lines.Sum(l => (long)l.LossKw);
        int came = 0; int[] closed = [.. _sinks, LabNode, ExportNode];
        if (left < want) // reicht es nicht für alle, bekommt jede gleich viel
        {
            foreach (var e in _net[ChargeNode]) e.Back.Cap = (int)((e.Back.Cap * left + want - 1) / want);
            came = Distribute((int)left, ChargeNode, closed, seen, out _);
            for (int i = 0; i < _batteries.Count; i++) if (_net[ChargeNode][i].Back is { Cap: > 0 } e) e.Cap = BatteryRules.Kw;
        }
        int rest = (int)Math.Min(want, left) - came; // kommt eine nicht an ihren Anteil, nehmen ihn die anderen
        if (rest > 0) came += Distribute(rest, ChargeNode, closed, seen, out _);
        if (came == 0) return;
        CountLoss(new int[_cities.Count]);
        int loss = Math.Clamp((int)(_lines.Sum(l => (long)l.LossKw) - before), 0, came);
        for (int i = 0; i < _batteries.Count; i++) ChargeKw += _batteries[i].ChargeKw = (int)((long)_net[ChargeNode][i].Back.Flow * (came - loss) / came);
    }
}
