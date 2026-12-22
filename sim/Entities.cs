namespace Fabrik.Sim;

public enum Dir : byte { East, South, West, North }
public enum ItemType : byte { None, IronOre, IronPlate }
public enum EntityKind : byte { Belt, Miner, Smelter, Hub, Market }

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

    /// <summary>Nimmt ein Item an. <paramref name="from"/> ist die Seite, von der es kommt.</summary>
    internal abstract bool TryInsert(World w, ItemType type, Dir from, int pos, int moved);
}

public struct BeltItem
{
    public ItemType Type;
    public Dir From;   // Seite, über die das Item auf dieses Feld kam
    public int Pos;    // 0 = Eintrittskante, Belt.Length = Austrittskante
    public int Moved;  // Strecke im letzten Tick, damit die Grafik weich interpolieren kann
    internal long Tick;
}

public sealed class Belt(int x, int y, Dir dir) : Entity(EntityKind.Belt, x, y, dir)
{
    public const int Length = 256, Spacing = 64, Capacity = 4;
    internal readonly BeltItem[] Slots = new BeltItem[Capacity]; // [0] ist das vorderste Item
    public int Count { get; internal set; }
    public ReadOnlySpan<BeltItem> Items => Slots.AsSpan(0, Count);
    internal bool Visited;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (from == Dir || Count == Capacity) return false; // nie gegen die Laufrichtung
        if (Count > 0 && Slots[Count - 1].Pos < pos + Spacing) return false;
        Slots[Count++] = new BeltItem { Type = type, From = from, Pos = pos, Moved = moved, Tick = w.Tick };
        return true;
    }

    internal void Step(World w, int speed)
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
                int limit = Length - 1;
                if (Target is Belt b && b != this && b.Count > 0 && b.Dir != Dir.Opposite())
                    limit = Math.Min(limit, b.Slots[b.Count - 1].Pos + Length - Spacing);
                Advance(w, ref front, next, limit);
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

    static void Advance(World w, ref BeltItem it, int next, int limit)
    {
        int p = Math.Max(it.Pos, Math.Min(next, limit));
        it.Moved = p - it.Pos;
        it.Pos = p;
        it.Tick = w.Tick;
    }
}

/// <summary>Gebäude mit Arbeitsfortschritt und Ausgabepuffer.</summary>
public abstract class Machine(EntityKind kind, int x, int y, Dir dir) : Entity(kind, x, y, dir)
{
    public const int OutputCapacity = 4;
    public int Progress { get; protected set; }
    public abstract int ProgressNeeded { get; }
    public int Output { get; protected set; }
    public bool Working { get; protected set; }

    internal abstract void Step(World w);

    protected void Eject(World w, ItemType type)
    {
        if (Output > 0 && Target != null && Target.TryInsert(w, type, Dir.Opposite(), 0, w.BeltSpeed)) Output--;
    }
}

public sealed class Miner(int x, int y, Dir dir, int oreCells) : Machine(EntityKind.Miner, x, y, dir)
{
    public readonly int OreCells = oreCells;
    public override int ProgressNeeded => 16000; // 4 Erzfelder bei 100 % = 40 Ticks

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;

    internal override void Step(World w)
    {
        Working = Output < OutputCapacity;
        if (Working)
        {
            Progress += OreCells * w.MinerSpeedPercent;
            if (Progress >= ProgressNeeded) { Progress -= ProgressNeeded; Output++; w.OreMined++; }
        }
        Eject(w, ItemType.IronOre);
    }
}

public sealed class Smelter(int x, int y, Dir dir) : Machine(EntityKind.Smelter, x, y, dir)
{
    public const int OrePerPlate = 2, InputCapacity = 6;
    public int Input { get; private set; }
    public override int ProgressNeeded => 4000; // 40 Ticks bei 100 %

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (type != ItemType.IronOre || Input >= InputCapacity) return false;
        Input++;
        return true;
    }

    internal override void Step(World w)
    {
        // Das Erz wird erst am Ende verbraucht, dadurch geht beim Warten nichts verloren.
        Working = Input >= OrePerPlate && Output < OutputCapacity;
        if (Working)
        {
            Progress += w.SmelterSpeedPercent;
            if (Progress >= ProgressNeeded) { Progress = 0; Input -= OrePerPlate; Output++; w.PlatesMade++; }
        }
        Eject(w, ItemType.IronPlate);
    }
}

/// <summary>
/// Basis. Verkauft alles sofort oder lagert Platten und gibt sie rechts auf ein Band Richtung Markt aus.
/// </summary>
public sealed class Hub(int x, int y) : Entity(EntityKind.Hub, x, y, Dir.East)
{
    public const int Capacity = 200;
    public int Stock { get; private set; }
    public bool Shipping { get; private set; }
    public bool Connected => Target is Belt b && b.Dir != Dir.Opposite();

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        // Volles Lager: Überschuss geht zum Basispreis weg, damit die Fabrik nie stillsteht
        if (Shipping && type == ItemType.IronPlate && Stock < Capacity) Stock++;
        else w.Sell(type);
        return true;
    }

    internal void SetShipping(World w, bool on)
    {
        Shipping = on;
        if (!on) for (; Stock > 0; Stock--) w.Sell(ItemType.IronPlate);
    }

    internal void Step(World w)
    {
        if (Stock > 0 && Target != null && Target.TryInsert(w, ItemType.IronPlate, Dir.Opposite(), 0, w.BeltSpeed)) Stock--;
    }
}
