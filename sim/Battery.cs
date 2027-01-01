namespace Fabrik.Sim;

// Batterien: klein, stark und fast ohne Verlust. Wie alle Speicher laden und abgeben, steht in Energies/Store.cs.

public static class BatteryRules
{
    public const int Kw = 10_000;                       // laden und abgeben
    public const long Capacity = 1_000L * 3600 * World.TicksPerSecond; // 1 MWh in kW mal Tick, reicht sechs Minuten
    public const int EfficiencyPercent = 90;            // so viel vom Geladenen kommt wieder heraus
}

public sealed class Battery : Store
{
    public Battery(int x, int y) : base(EntityKind.Battery, x, y) => (MaxKw, TakeKw, Capacity) = (BatteryRules.Kw, BatteryRules.Kw, BatteryRules.Capacity);
    public override int EfficiencyPercent => BatteryRules.EfficiencyPercent;
    internal override int Rank => Late || Holding ? 6 : 1;
}

public sealed partial class World
{
    readonly List<Battery> _batteries = new();
    public IReadOnlyList<Battery> Batteries => _batteries;
}
