using System.Text.Json;

namespace Fabrik.Sim;

/// <summary>Spielstand als JSON-Text. Wohin er geschrieben wird, entscheidet die Oberfläche.</summary>
public static class SaveGame
{
    public const int Version = 1;

    internal sealed record Data(int Version, int Width, int Height, int Seed, long Tick, long Money, long Earned,
        long CoalMined, long CoalBurned, long EnergySold, int[] Levels, string Coal,
        BeltData[] Belts, MinerData[] Miners, PlantData[] Plants, int[][] Cables,
        int CitySteps, int CityGrowth, PlayerData Player, int HelperLevel, double[][] Helpers, double[]? Post, OrderData[] Orders,
        long[]? Income = null, int[]? CityFloors = null, int[][]? CitySites = null, int[][]? Poles = null); // ab hier später dazugekommen, fehlt in älteren Spielständen
    internal sealed record BeltData(int X, int Y, Dir Dir, ItemData[] Items, long[]? Rate = null);
    internal sealed record ItemData(ItemType Type, Dir From, int Pos, int Moved);
    internal sealed record MinerData(int X, int Y, Dir Dir, int Progress, int Output, long[]? Rate = null, bool OwnPower = true); // ohne Angabe von vor den Masten
    internal sealed record PlantData(int X, int Y, Dir Dir, int Coal, int Fire, int Steam = 0, int Cold = 0, bool Hungry = false, bool Saving = false, int FactoryKw = 0);
    internal sealed record PlayerData(double X, double Y, int Pocket, long CoalByHand);
    internal sealed record OrderData(OrderType Type, EntityKind Kind, int X, int Y, Dir Dir);

    public static string Write(World w) => JsonSerializer.Serialize(w.ToData());

    /// <summary>Wirft eine Ausnahme, wenn der Text kein passender Spielstand ist.</summary>
    public static World Read(string json)
    {
        var d = JsonSerializer.Deserialize<Data>(json) ?? throw new InvalidDataException("leerer Spielstand");
        if (d.Version != Version) throw new InvalidDataException($"Spielstand hat Version {d.Version}, erwartet {Version}");
        return World.FromData(d);
    }
}

public sealed partial class World
{
    internal SaveGame.Data ToData() => new(SaveGame.Version, Width, Height, Seed, Tick, Money, Earned,
        CoalMined, CoalBurned, EnergySold, (int[])_levels.Clone(),
        string.Concat(_coal.Select(c => c ? '1' : '0')),
        _belts.Select(b => new SaveGame.BeltData(b.X, b.Y, b.Dir,
            b.Items.ToArray().Select(i => new SaveGame.ItemData(i.Type, i.From, i.Pos, i.Moved)).ToArray(), b.Meter.Save())).ToArray(),
        _miners.Select(m => new SaveGame.MinerData(m.X, m.Y, m.Dir, m.Progress, m.Output, m.Meter.Save(), m.OwnPower)).ToArray(),
        _plants.Select(p => new SaveGame.PlantData(p.X, p.Y, p.Dir, p.Coal, p.Fire, p.Steam, p.Cold, p.Hungry, p.Saving, p.FactoryKw)).ToArray(),
        _cables.Select(c => new[] { c.X, c.Y }).ToArray(),
        City.Steps, 0, new(Player.X, Player.Y, Player.Pocket, Player.CoalByHand),
        HelperLevel, _helpers.Select(h => new[] { h.X, h.Y }).ToArray(),
        Post is var (px, py) ? new[] { px, py } : null,
        _orders.Select(o => new SaveGame.OrderData(o.Type, o.Kind, o.X, o.Y, o.Dir)).ToArray(), (long[])_income.Clone(),
        City.SaveFloors(), City.SaveSites(), _poles.Select(p => new[] { p.X, p.Y }).ToArray());

    internal static World FromData(SaveGame.Data d)
    {
        var w = new World(d.Width, d.Height, d.Seed)
        {
            Tick = d.Tick, Money = d.Money, Earned = d.Earned, CoalMined = d.CoalMined,
            CoalBurned = d.CoalBurned, EnergySold = d.EnergySold,
            HelperLevel = d.HelperLevel, Post = d.Post is { } p ? (p[0], p[1]) : null,
        };
        Array.Copy(d.Levels, w._levels, d.Levels.Length);
        if (d.Income?.Length == w._income.Length) Array.Copy(d.Income, w._income, d.Income.Length);
        for (int i = 0; i < w._coal.Length; i++) w._coal[i] = d.Coal[i] == '1';

        foreach (var b in d.Belts)
        {
            var belt = new Belt(b.X, b.Y, b.Dir);
            foreach (var i in b.Items) belt.Slots[belt.Count++] = new BeltItem { Type = i.Type, From = i.From, Pos = i.Pos, Moved = i.Moved, Tick = d.Tick };
            belt.Meter.Load(b.Rate);
            w.Add(belt);
        }
        foreach (var m in d.Miners)
        {
            var miner = (Miner)w.Create(EntityKind.Miner, m.X, m.Y, m.Dir);
            miner.Progress = m.Progress; miner.Output = m.Output; miner.OwnPower = m.OwnPower;
            miner.Meter.Load(m.Rate);
            w.Add(miner);
        }
        foreach (var q in d.Plants) w.Add(new Plant(q.X, q.Y, q.Dir) { Coal = q.Coal, Fire = q.Fire, Steam = q.Steam, Cold = q.Cold, Hungry = q.Hungry, Saving = q.Saving, FactoryKw = q.FactoryKw });
        foreach (var c in d.Cables) w.Add(new Cable(c[0], c[1]));
        foreach (var at in d.Poles ?? []) w.Add(new Pole(at[0], at[1]));
        if (d.CityFloors?.Length == City.LotCount) w.City.Load(d.CityFloors, d.CitySites ?? []);
        else // früher wuchs immer nur ein Haus
        {
            w.City.SetSteps(d.CitySteps);
            if (w.City.NextLot() is >= 0 and var lot) w.City.Load(w.City.SaveFloors(), [[lot, d.CityGrowth]]);
        }

        var me = w.Player;
        me.X = me.PrevX = d.Player.X; me.Y = me.PrevY = d.Player.Y;
        me.Pocket = d.Player.Pocket; me.CoalByHand = d.Player.CoalByHand;
        foreach (var h in d.Helpers) w._helpers.Add(new Helper { X = h[0], Y = h[1], PrevX = h[0], PrevY = h[1] });
        foreach (var o in d.Orders)
        {
            if (o.Type == OrderType.Build) w._planned[(int)o.Kind]++;
            w.AddOrder(new Order(o.Type, o.Kind, o.X, o.Y, o.Dir));
        }
        w.HelpIfStuck();
        return w;
    }
}
