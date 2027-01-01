namespace Fabrik.Sim;

// Kohlemühle und Kraftwerk 2: Was sie können und ab wann es sie gibt. Alle Zahlen stehen in MillRules und PlantSpec.

public static class MillRules
{
    public const int TicksPer3 = 40;   // drei Stück in so vielen Ticks: 1,5 je Sekunde, so viel wie drei Minen
    public const int Kw = 800;         // Eigenverbrauch. Der Gewinn durch Staub ist größer, sonst lohnte sie sich nicht
    public const int Capacity = 6;     // so viel wartet vor und hinter dem Mahlwerk
    public const int CoalToUnlock = 500;
    public const int PlantsToReveal = 2;
}

/// <summary>Bauart eines Kraftwerks.</summary>
/// <param name="BaseKw">Leistung ohne Upgrades</param>
/// <param name="CoalPercent">Strom aus einem Stück Kohle, 100 = Kraftwerk 1</param>
/// <param name="DustPercent">Strom aus einem Stück Kohlenstaub, 0 = nimmt keinen</param>
/// <param name="Capacity">Platz im Bunker, je Brennstoff</param>
public sealed record PlantSpec(int BaseKw, int CoalPercent, int DustPercent, int Capacity)
{
    public static readonly PlantSpec First = new(World.PlantBaseKw, 100, 0, Plant.CoalCapacity);
    public static readonly PlantSpec Second = new(3 * World.PlantBaseKw, 120, 150, 48);
    public static readonly PlantSpec Third = new(4 * World.PlantBaseKw, 120, 200, 48);
    public static PlantSpec Of(EntityKind k) => k switch { EntityKind.Plant3 => Third, EntityKind.Plant2 => Second, _ => First };
    /// <summary>Kohlekraftwerke, gleich welchen Levels.</summary>
    public static bool Is(EntityKind k) => k is EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3;

    public int EnergyOf(ItemType fuel) => (int)((long)PowerRules.CoalEnergy * (fuel == ItemType.Dust ? DustPercent : CoalPercent) / 100);
}

/// <summary>Mahlt Kohle zu Staub. Kohle kommt hinten herein, Staub geht vorn über die Rutsche hinaus, an derselben Stelle wie bei der Mine.</summary>
public sealed class Mill(int x, int y, Dir dir) : Entity(EntityKind.Mill, x, y, dir)
{
    public const int ProgressNeeded = MillRules.TicksPer3 * 100; // bei vollem Strom kommen je Tick 300 dazu
    public int Input { get; internal set; }
    public int Output { get; internal set; }
    public int Progress { get; internal set; }
    public bool Working { get; private set; }
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    /// <summary>Zählt mit, damit sich die Trommel gleichmäßig weiterdreht. Reine Anzeige.</summary>
    public int Turns { get; private set; }
    internal RateMeter Meter;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (type is not (ItemType.Coal or ItemType.Coke) || from != Dir.Opposite() || Input >= MillRules.Capacity) return false;
        Input++;
        return true;
    }

    internal void Step(World w)
    {
        Working = Input > 0 && Output < MillRules.Capacity && Power > 0;
        if (Working)
        {
            Progress += w.MillStep(this);
            if (Progress >= ProgressNeeded) { Progress -= ProgressNeeded; Input--; Output++; Turns ^= 1; w.CoalMilled++; Meter.Mark(w.Tick); }
        }
        if (Output > 0 && Target != null && Target.TryInsert(w, ItemType.Dust, Dir.Opposite(), 0, w.BeltSpeed)) Output--;
    }
}

/// <summary>Was der Baukatalog von einem Gebäude zeigt.</summary>
public enum BuildState : byte { Hidden, Locked, Free }

public sealed partial class World
{
    readonly List<Mill> _mills = new();
    public IReadOnlyList<Mill> Mills => _mills;
    public long CoalMilled { get; internal set; }

    /// <summary>Alles, was Strom braucht oder an einem Mast hängen kann.</summary>
    IEnumerable<Entity> Wired() => _miners.Concat<Entity>(_mills).Concat(_works).Concat(_yards).Concat(_labs).Concat(_sunTowers).Concat(AllSources).Concat(OilUsers()).Concat(WaterUsers());

    public int MillStep(Mill m) => 3 * m.Power * (Knows(Tech.FastMills) ? ResearchRules.MillPercent : 100) / 100;
    /// <summary>Ohne Forschung.</summary>
    public const double MillMaxRate = 3.0 * TicksPerSecond / MillRules.TicksPer3;
    public double RateOf(Mill m) => Math.Min(MillRate, m.Meter.PerSecond(Tick) ?? (m.Working ? MillRate : 0));

    /// <summary>Einmal gesehen bleibt gesehen, auch wenn man ein Kraftwerk wieder abreißt.</summary>
    public bool SecondStageSeen { get; internal set; }

    public BuildState StateOf(EntityKind k) => k switch
    {
        EntityKind.Lab => LabsFree ? BuildState.Free : ContractsKnown ? BuildState.Locked : BuildState.Hidden,
        EntityKind.GridStation or EntityKind.GridTower => StateOfExport(),
        EntityKind.Freight => StateOfFreight(),
        EntityKind.Pipe when Wet => BuildState.Free,
        EntityKind.WellPump when Wet => BuildState.Free,
        EntityKind.WellPump or EntityKind.ShorePump or EntityKind.Booster or EntityKind.Purifier when !Wet => BuildState.Hidden,
        EntityKind.Plant3 when !SecondStageSeen && !Knows(Tech.Purification) => BuildState.Hidden, // erst Kraftwerk 2, dann das nächste
        EntityKind.Mill or EntityKind.Plant2 => !SecondStageSeen ? BuildState.Hidden : CoalMined < MillRules.CoalToUnlock ? BuildState.Locked : BuildState.Free,
        EntityKind.Column or EntityKind.MotorHall when Knows(Tech.Oil) => OilBurned >= OilRules.BurnedToUnlock ? BuildState.Free : BuildState.Locked,
        EntityKind.Column or EntityKind.MotorHall => BuildState.Hidden,
        EntityKind.GeneratorWorks or EntityKind.RotorWorks or EntityKind.Turbine2 =>
            BuiltOf(EntityKind.Turbine) >= PartRules.TurbinesToUnlock ? BuildState.Free : BuiltOf(EntityKind.Turbine) > 0 ? BuildState.Locked : BuildState.Hidden,
        _ => NeededFor(k) is not { } tech || Knows(tech) ? BuildState.Free : IsFaceOf(k) && StateOf(tech) == TechState.Open && ResearchTree.Of(tech).Ready ? BuildState.Locked : BuildState.Hidden,
    };

    /// <summary>Vor der Forschung steht nur das Wichtigste grau im Katalog, sonst kämen ein Dutzend Gebäude auf einmal. Der Rest folgt mit der Forschung.</summary>
    static bool IsFaceOf(EntityKind k) => k is EntityKind.ShorePump or EntityKind.Turbine or EntityKind.Battery or EntityKind.ElectricFurnace or EntityKind.Module or EntityKind.SunTower or EntityKind.CrystalModule or EntityKind.OilPlant or EntityKind.Coker or EntityKind.Plant3;

    /// <summary>Diese Forschung schaltet das Gebäude frei.</summary>
    public static Tech? NeededFor(EntityKind k) => k switch
    {
        EntityKind.GlassFurnace or EntityKind.ModuleWorks or EntityKind.Module or EntityKind.Inverter or EntityKind.SandStore => Tech.Solar,
        EntityKind.MirrorWorks or EntityKind.Mirror or EntityKind.SunTower => Tech.SunTower,
        EntityKind.SiliconFurnace or EntityKind.CrystalPuller or EntityKind.CrystalModule => Tech.Crystals,
        EntityKind.Pipe or EntityKind.Pump or EntityKind.Tank or EntityKind.OilPlant or EntityKind.Column or EntityKind.MotorHall => Tech.Oil,
        EntityKind.Coker or EntityKind.Injector => Tech.Gas,
        EntityKind.ShorePump or EntityKind.Booster => Tech.Waterworks,
        EntityKind.Purifier or EntityKind.Plant3 => Tech.Purification,
        EntityKind.Furnace or EntityKind.Hall or EntityKind.Turbine => Tech.Wind,
        EntityKind.CellWorks or EntityKind.BatteryWorks or EntityKind.Battery => Tech.Batteries,
        EntityKind.ElectricFurnace => Tech.ElectricFurnace,
        _ => null,
    };

    void NoteStage() => SecondStageSeen |= _plants.Count >= MillRules.PlantsToReveal;

    /// <summary>Leistung eines Kraftwerks mit dem Ausbau seines Levels.</summary>
    public int MaxKwOf(EntityKind k) => PlantSpec.Of(k).BaseKw / 100 * PowerPercentOf(UpgradeRules.Of(k));
    /// <summary>Dazu, was sein Wasser gerade zulässt.</summary>
    public int MaxKwOf(Plant p) => Math.Min(MaxKwOf(p.Kind), p.WaterKw);
    /// <summary>So viele Stück je Sekunde verbrennt es bei voller Leistung.</summary>
    public double MaxRateOf(EntityKind k, ItemType fuel) => (double)MaxKwOf(k) * TicksPerSecond / EnergyOf(k, fuel);

    // ---- Bauleiste ----

    public const int BarSlots = 8;
    /// <summary>Was auf welchem Platz der Bauleiste liegt. City steht für einen leeren Platz, die kann man nicht bauen.</summary>
    public readonly EntityKind[] Bar = [EntityKind.Belt, EntityKind.Miner, EntityKind.Plant, EntityKind.Cable, EntityKind.Pole, EntityKind.City, EntityKind.City, EntityKind.City];
    public const EntityKind Empty = EntityKind.City;

    /// <summary>Legt etwas auf einen Platz. Lag es schon woanders, tauschen die beiden.</summary>
    public bool SetBar(int slot, EntityKind k)
    {
        if (StateOf(k) != BuildState.Free) return false;
        int old = Array.IndexOf(Bar, k);
        if (old >= 0 && k != Empty) Bar[old] = Bar[slot];
        Bar[slot] = k;
        return true;
    }
}
