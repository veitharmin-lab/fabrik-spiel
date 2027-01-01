namespace Fabrik.Sim;

public enum Dir : byte { East, South, West, North }
public enum ItemType : byte { None, Coal, Dust, IronOre, CopperOre, Steel, Generator, Blade, Lithium, Cell, Quartz = 10, Glass = 11, Silicon = 12, Crystal = 13, Oil = 14, Coke = 15 } // ebenso
public enum EntityKind : byte { Belt, Miner, Plant, Cable, City, Pole, Mill, Plant2, Lab, Furnace, Hall, Turbine, GeneratorWorks, RotorWorks, Turbine2, ElectricFurnace, CellWorks, BatteryWorks, Battery,
    GridStation = 19, GridTower = 20,
    Freight = 21,
    GlassFurnace = 22, ModuleWorks = 23, Module = 24, Inverter = 25, SandStore = 26, MirrorWorks = 27, Mirror = 28, SunTower = 29, SiliconFurnace = 30, CrystalPuller = 31, CrystalModule = 32,
    Pipe = 33, Pump = 34, Tank = 35, OilPlant = 36, Column = 37, MotorHall = 38, Coker = 39, Injector = 40,
    Splitter = 41, Crossing = 42,
    WellPump = 43, ShorePump = 44, Booster = 45,
    Purifier = 46, Plant3 = 47 } // Zahlen stehen in Spielständen, Neues nur anhängen, ohne Lücken

public static class DirExt
{
    static readonly int[] Xs = { 1, 0, -1, 0 };
    static readonly int[] Ys = { 0, 1, 0, -1 };
    public static int Dx(this Dir d) => Xs[(int)d];
    public static int Dy(this Dir d) => Ys[(int)d];
    public static Dir Opposite(this Dir d) => (Dir)(((int)d + 2) & 3);
    public static Dir Next(this Dir d) => (Dir)(((int)d + 1) & 3);
}

public abstract class Entity(EntityKind kind, int x, int y, Dir dir)
{
    public readonly EntityKind Kind = kind;
    public readonly int X = x, Y = y;
    public Dir Dir { get; internal set; } = dir;
    public int Size => World.SizeOf(Kind);

    /// <summary>Nachbar, an den dieses Gebäude ausgibt. Wird nach jedem Umbau neu bestimmt.</summary>
    internal Entity? Target;
    /// <summary>Der nächste Mast in Reichweite.</summary>
    public Pole? Feeder { get; internal set; }

    /// <summary>Nimmt ein Item an. <paramref name="from"/> ist die Seite, von der es kommt.</summary>
    internal abstract bool TryInsert(World w, ItemType type, Dir from, int pos, int moved);
}

/// <summary>
/// Misst Stücke pro Sekunde aus den letzten acht Abständen. Kommt lange nichts mehr, sinkt der Wert auf null.
/// Sind die neuesten Abstände alle kürzer oder alle länger als die davor, zählen nur sie: So stimmt der Wert
/// nach einem Upgrade schnell, ohne bei ungleichmäßigem Nachschub zu springen. Reine Anzeige.
/// </summary>
public struct RateMeter
{
    const int Marks = 9;
    [System.Runtime.CompilerServices.InlineArray(Marks)]
    struct Ring { long _first; }
    Ring _ticks;
    int _count;

    internal void Mark(long tick) => _ticks[_count++ % Marks] = tick;
    /// <summary>Wann zuletzt etwas kam, -1 = noch nie.</summary>
    internal readonly long Last => _count == 0 ? -1 : _ticks[(_count - 1) % Marks];

    internal readonly long[]? Save()
    {
        int n = Math.Min(_count, Marks);
        if (n == 0) return null;
        var all = new long[n];
        for (int i = 0; i < n; i++) all[i] = _ticks[(_count - n + i) % Marks];
        return all;
    }
    internal void Load(long[]? ticks) { foreach (long t in ticks ?? []) Mark(t); }

    readonly long Gap(int back) => _ticks[(_count - back) % Marks] - _ticks[(_count - back - 1) % Marks]; // 1 = neuester

    /// <summary>So viele der neuesten Abstände gehören zum jetzigen Tempo.</summary>
    readonly int Current(int gaps)
    {
        for (int k = 2; k < gaps; k++)
        {
            long lo = long.MaxValue, hi = 0, oldLo = long.MaxValue, oldHi = 0;
            for (int i = 1; i <= gaps; i++)
            {
                long g = Gap(i);
                if (i <= k) { lo = Math.Min(lo, g); hi = Math.Max(hi, g); }
                else { oldLo = Math.Min(oldLo, g); oldHi = Math.Max(oldHi, g); }
            }
            if (hi * 10 < oldLo * 9 || lo * 9 > oldHi * 10) return k;
        }
        return gaps;
    }

    /// <summary>Null, solange noch keine zwei Stücke vorbeikamen.</summary>
    public readonly double? PerSecond(long now)
    {
        int n = Math.Min(_count, Marks);
        if (n < 2) return null;
        n = Current(n - 1) + 1;
        long gap = 0, last = _ticks[(_count - 1) % Marks], first = _ticks[(_count - n) % Marks];
        for (int i = _count - n + 1; i < _count; i++) gap = Math.Max(gap, _ticks[i % Marks] - _ticks[(i - 1) % Marks]);
        if (now - last > 2 * gap + World.TicksPerSecond) return 0;
        double mean = (last - first) / (n - 1.0);
        return World.TicksPerSecond * (n - 1) / Math.Max(1, Math.Max(last - first, now - first - mean));
    }
}

public struct BeltItem
{
    public ItemType Type;
    public Dir From;   // Seite, über die das Item auf dieses Feld kam
    public int Pos;    // 0 = Eintrittskante, Belt.Length = Austrittskante
    public int Moved;  // Strecke im letzten Tick, damit die Grafik weich interpolieren kann
    internal long Tick;
}

public sealed class Belt(int x, int y, Dir dir) : Conveyor(EntityKind.Belt, x, y, dir)
{
    public const int Length = 256, Spacing = 64, Capacity = 4;
    internal readonly BeltItem[] Slots = new BeltItem[Capacity]; // [0] ist das vorderste Item
    public int Count { get; internal set; }
    public ReadOnlySpan<BeltItem> Items => Slots.AsSpan(0, Count);
    internal RateMeter Meter;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from == Dir || Count == Capacity) return false; // nie gegen die Laufrichtung
        if (Count > 0 && Slots[Count - 1].Pos < pos + Spacing) return false;
        Slots[Count++] = new BeltItem { Type = type, From = from, Pos = pos, Moved = moved, Tick = w.Tick };
        Meter.Mark(w.Tick);
        return true;
    }

    internal override void Step(World w, int speed)
    {
        int i = 0;
        if (Count > 0 && Slots[0].Tick != w.Tick)
        {
            ref var front = ref Slots[0];
            int next = front.Pos + speed;
            if (next >= Length && Target != null
                && Target.TryInsert(w, front.Type, Dir.Opposite(), next - Length, speed))
            {
                Count--;
                Array.Copy(Slots, 1, Slots, 0, Count);
            }
            else
            {
                Advance(w, ref front, next, LimitBefore(Target, Dir));
                i = 1;
            }
        }
        for (; i < Count; i++)
        {
            ref var it = ref Slots[i];
            if (it.Tick == w.Tick) continue;
            Advance(w, ref it, it.Pos + speed, i == 0 ? Length - 1 : Slots[i - 1].Pos - Spacing);
        }
    }

    /// <summary>Die Ware vom vordersten Teil an, auf Wunsch so, als liefe das Band andersherum.</summary>
    internal static BeltItem[] Along(Belt b, bool turned)
    {
        var items = b.Items.ToArray();
        for (int i = 0; i < items.Length; i++) { items[i].Moved = 0; if (turned) items[i].Pos = Math.Max(0, Length - 1 - items[i].Pos); }
        if (turned) Array.Reverse(items);
        return items;
    }

    /// <summary>Nur für die Bahn einer Brücke: Was darauf liegt, läuft dorthin zurück, wo es herkam.</summary>
    internal void Reverse(Dir dir)
    {
        if (dir == Dir) return;
        Dir = dir;
        Along(this, true).CopyTo(Slots, 0);
        for (int i = 0; i < Count; i++) Slots[i].From = dir.Opposite();
    }
}

/// <summary>Holt Kohle oder Erz aus dem Boden und gibt es auf das Band vor der Rutsche.</summary>
public sealed class Miner(int x, int y, Dir dir, int cells, ItemType ore = ItemType.Coal) : Entity(EntityKind.Miner, x, y, dir)
{
    public const int OutputCapacity = 4;
    public const int ProgressNeeded = 16000; // 4 Kohlefelder bei 100 % = 40 Ticks
    /// <summary>Was sie fördert, und auf wie vielen ihrer vier Felder es liegt.</summary>
    public readonly ItemType Ore = ore;
    public readonly int Cells = cells;
    public int Progress { get; internal set; }
    public int Output { get; internal set; }
    public bool Working { get; private set; }
    /// <summary>So viel Prozent des nötigen Stroms kommen an. Ohne Strom steht sie still.</summary>
    public int Power { get; internal set; }
    /// <summary>Stammt aus einem Spielstand von vor den Strommasten und läuft weiter ohne Strom.</summary>
    public bool OwnPower { get; internal set; }
    internal RateMeter Meter;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;

    internal void Step(World w)
    {
        Working = Output < OutputCapacity && Power > 0;
        if (Working)
        {
            Progress += w.MinerStep(this);
            if (Progress >= ProgressNeeded) { Progress -= ProgressNeeded; Output++; if (Ore == ItemType.Coal) w.CoalMined++; else w.Made[(int)Ore]++; Meter.Mark(w.Tick); }
        }
        if (Output > 0 && Target != null && Target.TryInsert(w, Ore, Dir.Opposite(), 0, w.BeltSpeed)) Output--;
    }
}
