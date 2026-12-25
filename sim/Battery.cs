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
        int n = _joints.Length; var ends = _net[ChargeNode]; int Group(int battery) => _groupOf[ends[battery].To];
        var want = new int[_groups + 1]; var left = new long[_groups + 1]; var came = new int[_groups + 1];
        for (int i = 0; i < _batteries.Count; i++)
        {
            var b = _batteries[i];
            b.ChargeKw = 0;
            want[Group(i)] += ends[i].Back.Cap = b.Room && b.LoadKw == 0 ? BatteryRules.Kw : 0;
        }
        for (int i = 0; i < _sources.Count; i++) { var p = _sources[i]; left[_groupOf[n + i]] += (p.OfferKw = p is Turbine ? p.AvailableKw : p.LoadKw) - p.LoadKw; }
        var before = LossByGroup(); int[] closed = [.. _sinks, LabNode, ExportNode];
        for (int g = 1; g <= _groups; g++)
        {
            if (want[g] == 0 || left[g] == 0) continue;
            if (left[g] < want[g]) // reicht es nicht für alle, bekommt jede gleich viel
            {
                for (int i = 0; i < ends.Count; i++) if (Group(i) == g) ends[i].Back.Cap = (int)((ends[i].Back.Cap * left[g] + want[g] - 1) / want[g]);
                came[g] = Distribute((int)left[g], ChargeNode, closed, seen, g);
                for (int i = 0; i < ends.Count; i++) if (Group(i) == g && ends[i].Back is { Cap: > 0 } e) e.Cap = BatteryRules.Kw;
            }
            int rest = (int)Math.Min(want[g], left[g]) - came[g]; // kommt eine nicht an ihren Anteil, nehmen ihn die anderen
            if (rest > 0) came[g] += Distribute(rest, ChargeNode, closed, seen, g);
        }
        if (!came.Any(kw => kw > 0)) return;
        CountLoss(new int[_cities.Count]);
        var after = LossByGroup();
        for (int i = 0; i < _batteries.Count; i++)
            if (came[Group(i)] is > 0 and var kw) ChargeKw += _batteries[i].ChargeKw = (int)(ends[i].Back.Flow * (kw - Math.Clamp(after[Group(i)] - before[Group(i)], 0, kw)) / kw);
    }
}
