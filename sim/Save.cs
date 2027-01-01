using System.Text.Json;

namespace Fabrik.Sim;

/// <summary>Spielstand als JSON-Text. Wohin er geschrieben wird, entscheidet die Oberfläche.</summary>
public static class SaveGame
{
    /// <summary>
    /// Nummer des Formats. Sie muss steigen, sobald ein Feld dazukommt, dessen Fehlen Fortschritt kostet: Eine alte Version überginge es sonst still und schriebe
    /// den Stand ohne es zurück. Der Dateiname in game/SaveFile.cs hängt daran, damit alte Versionen den neuen Stand gar nicht erst finden.
    /// 1 bis Spielversion 0.12, 2 seit 0.13, 3 seit es Wasser gibt.
    /// </summary>
    public const int Version = 3;
    /// <summary>Ältestes Format, das noch gelesen wird.</summary>
    public const int OldestVersion = 1;

    sealed record Stamp(int Version);
    internal sealed record Data(int Version, int Width, int Height, int Seed, long Tick, long Money, long Earned,
        long CoalMined, long CoalBurned, long EnergySold, int[] Levels, string Coal,
        BeltData[] Belts, MinerData[] Miners, PlantData[] Plants, int[][] Cables,
        int CitySteps, int CityGrowth, PlayerData Player, int HelperLevel, double[][] Helpers, double[]? Post, OrderData[] Orders,
        long[]? Income = null, int[]? CityFloors = null, int[][]? CitySites = null, int[][]? Poles = null, MillData[]? Mills = null, bool SecondStageSeen = false, long CoalMilled = 0, EntityKind[]? Bar = null, LandData? Land = null, CityData[]? Cities = null, long? Revenue = null, long DustBurned = 0, long ShortSeconds = 0, long ContractRevenue = 0, long ContractBonus = 0, long Fines = 0, HistoryData? History = null, bool BlueprintsFree = false, int[][][]? Blueprints = null, int Placed = 0, long SurplusRevenue = 0, long LevelBonus = 0, ResearchData? Research = null, PartsData? Parts = null, Realm.Data? Realm = null, Regions.Data? Regions = null, Rivals.Data? Rivals = null, World.EnergiesData? Energies = null, World.FreightData? Freight = null, World.JunctionData? Junctions = null, bool? Wet = null, World.SightData? Sight = null); // ab hier später dazugekommen, fehlt in älteren Spielständen
    internal sealed record LandData(string Biome, string Cells, int StartX, int StartY, int[][] Cities, int MapVersion, int CityVersion, Difficulty Difficulty = Difficulty.Normal, int Ore = 0);
    internal sealed record CityData(string Type, int StartKw, int GoalKw, int Minutes, int Price, int[] Floors, int[][] Sites, int Coal, long Burnt, long[]? Rate, LayoutData? Layout, long Revenue = 0, long CoalGot = 0, DealData? Deal = null, int? PaidLevel = null);
    /// <summary>Vertrauen und Vertrag einer Stadt, fehlt vor dem ersten Angebot. Contract: Leistung, Preis, unterschrieben, Ausfall, ohne Ausfall, Bonus minus Strafen, dann seit 0.8 Strom seit der letzten Lücke und Korrektur am Bonus. Money: was ihre Verträge bisher gebracht haben, als Strom (in kW mal Tick mal Preis), Bonus und Strafe.</summary>
    internal sealed record DealData(int Trust, int Days, long NoOfferUntil, long[]? Contract, long[]? Money = null);
    /// <summary>Verläufe. Steps und Sizes sind die Auflösungen, Values alle Kurven in der Reihenfolge von Ids. From: seit wann jede gemessen ist, fehlt, wenn es bei allen Since ist. Away: je zwei Sekunden, von und bis, in denen die Städte ruhten.</summary>
    internal sealed record HistoryData(long Since, long Seconds, int[] Steps, int[] Sizes, string[] Ids, string Values, long[]? From = null, long[]? Away = null);
    /// <summary>Der ganze Grundriss, damit ein geänderter Generator keinen Spielstand zerlegt. Boden ein Zeichen je Feld, Bauarten als Nummer in Kinds.</summary>
    internal sealed record LayoutData(int X, int Y, int Width, int Height, string Ground, string[] Kinds, int[][] Lots, int[][] Sockets, int[][] Decor);
    internal sealed record BeltData(int X, int Y, Dir Dir, ItemData[] Items, long[]? Rate = null);
    internal sealed record ItemData(ItemType Type, Dir From, int Pos, int Moved);
    internal sealed record MinerData(int X, int Y, Dir Dir, int Progress, int Output, long[]? Rate = null, bool OwnPower = true, ItemType Ore = ItemType.None, int Cells = 0); // ohne Angabe von vor den Masten, ohne Ore von vor dem Erz
    internal sealed record PlantData(int X, int Y, Dir Dir, int Coal, int Fire, int Press = 0, int Cold = 0, bool Hungry = false, bool Eased = false, bool Pushed = false, int LoadKw = 0, bool Saving = false, int FactoryKw = 0, EntityKind Kind = EntityKind.Plant, int Dust = 0, ItemType Fuel = ItemType.Coal, bool Selling = false, bool FeedsLabs = false, int FirmKw = 0, bool Holding = false, bool Dry = true, int WaterKw = 0, int Thirst = 0, int Lately = 0, int Before = 0); // Dry: braucht kein Wasser, auch alles aus Ständen von vor Format 3
    internal sealed record MillData(int X, int Y, Dir Dir, int Input, int Output, int Progress, long[]? Rate = null);
    /// <summary>Studied und Spent in kW mal Tick, Probes in Ticks je Sorte, Known mit den Id aus ResearchTree. Perks nur, wenn das Testlabor andere Werte als CityPerkRules.Standard ausprobiert.</summary>
    internal sealed record ResearchData(bool Free, LabMode Mode, long Studied, long Spent, long[] Probes, string[] Known, int[][] Labs, long[] Rate, int[]? Perks = null);
    /// <summary>Fabriken, Windräder (Art, x, y), Batterien, abgebaute Stücke und Zähler je Gebäudeart und Teil. Seit Wind.</summary>
    internal sealed record PartsData(WorksData[] Works, int[][] Turbines, BatteryData[] Batteries, int[] Spare, long[] Built, long[] Made, long[] Used);
    internal sealed record WorksData(EntityKind Kind, int X, int Y, Dir Dir, int[] Stock, int Output, int[] Yard, int Making, int Done, int Progress, long[]? Rate = null);
    internal sealed record BatteryData(int X, int Y, long Stored, bool Ready, bool Room, long Planned = 0, bool Half = false, long Keep = 0, bool Holding = false);
    internal sealed record PlayerData(double X, double Y, int Pocket, long CoalByHand);
    internal sealed record OrderData(OrderType Type, EntityKind Kind, int X, int Y, Dir Dir, int Site = 0, bool Unpaid = false);

    /// <param name="land">Der Prüfwert lässt das Gelände weg, es ändert sich nie, und die Verläufe, sie sind nur Anzeige.</param>
    public static string Write(World w, bool land = true) => JsonSerializer.Serialize(w.ToData(land));

    /// <summary>Wirft eine Ausnahme, wenn der Text kein passender Spielstand ist.</summary>
    public static World Read(string json)
    {
        // Die Nummer zuerst: In einem neueren Format können Felder auch anders gebaut sein, dann wäre die Meldung sonst unverständlich
        int version = (JsonSerializer.Deserialize<Stamp>(json) ?? throw new InvalidDataException("leerer Spielstand")).Version;
        if (version > Version) throw new InvalidDataException($"Spielstand stammt aus einer neueren Version des Spiels: Format {version}, diese hier kennt nur bis {Version}");
        if (version < OldestVersion) throw new InvalidDataException($"Spielstand hat Format {version}, lesbar sind {OldestVersion} bis {Version}");
        return World.FromData(JsonSerializer.Deserialize<Data>(json)!);
    }
}

public sealed partial class World
{
    /// <param name="past">auch die Verläufe</param>
    internal SaveGame.Data ToData(bool land, bool past = true) => new(SaveGame.Version, Width, Height, Seed, Tick, Money, Earned,
        CoalMined, CoalBurned, EnergySold, (int[])_levels.Clone(),
        _land != null ? "" : string.Concat(_coal.Select(c => c ? '1' : '0')), // steckt sonst im Gelände
        _belts.Select(b => new SaveGame.BeltData(b.X, b.Y, b.Dir,
            b.Items.ToArray().Select(i => new SaveGame.ItemData(i.Type, i.From, i.Pos, i.Moved)).ToArray(), b.Meter.Save())).ToArray(),
        _miners.Select(m => new SaveGame.MinerData(m.X, m.Y, m.Dir, m.Progress, m.Output, m.Meter.Save(), m.OwnPower, m.Ore, m.Cells)).ToArray(),
        _plants.Select(p => new SaveGame.PlantData(p.X, p.Y, p.Dir, p.Coal, p.Fire, p.Steam, p.Cold, p.Hungry, p.Eased, p.Pushed, p.LoadKw, p.Saving, p.FactoryKw, p.Kind, p.Dust, p.Fuel, p.Selling, p.FeedsLabs, p.FirmKw, p.Holding, !p.NeedsWater, p.NeedsWater ? p.WaterKw : 0, p.Thirst, p.Lately, p.Before)).ToArray(),
        _cables.Select(c => new[] { c.X, c.Y }).ToArray(),
        0, 0, new(Player.X, Player.Y, Player.Pocket, Player.CoalByHand),
        HelperLevel, _helpers.Select(h => new[] { h.X, h.Y, h.Job == null ? -1 : _orders.IndexOf(h.Job) }).ToArray(),
        Post is var (px, py) ? new[] { px, py } : null,
        _orders.Select(o => new SaveGame.OrderData(o.Type, o.Kind, o.X, o.Y, o.Dir, o.Site, o.Unpaid)).ToArray(), (long[])_income.Clone(),
        null, null, _poles.Select(p => new[] { p.X, p.Y }).ToArray(),
        _mills.Select(m => new SaveGame.MillData(m.X, m.Y, m.Dir, m.Input, m.Output, m.Progress, m.Meter.Save())).ToArray(), SecondStageSeen, CoalMilled, (EntityKind[])Bar.Clone(), land ? SaveLand() : null,
        _cities.Select(c => c.Save(land && _land != null, land)).ToArray(), _revenue, DustBurned, ShortSeconds, _contractRevenue, ContractBonus, Fines, land && past ? History.Save() : null,
        BlueprintsFree, _blueprints.Select(b => b.Save()).ToArray(), _placed, _surplusRevenue, LevelBonus, SaveResearch(), SaveParts(), Realm.Save(), Regions.Save(land), Realm.SaveMarket(), SaveEnergies(), SaveFreight(), SaveJunctions(), Wet, SaveSight());

    internal static World FromData(SaveGame.Data d)
    {
        SaveCheck.Check(d);
        var w = d.Land == null ? new World(d.Width, d.Height, d.Seed) : FromLand(d.Width, d.Height, d.Seed, d.Land, d.Cities?.Select(City.Restore).ToList());
        w.Wet = d.Wet ?? d.Land != null; // in Regionen von früher brauchen nur neue Kraftwerke Wasser
        (w.Tick, w.Money, w.Earned, w.CoalMined) = (d.Tick, d.Money, d.Earned, d.CoalMined);
        (w.CoalBurned, w.EnergySold, w.HelperLevel) = (d.CoalBurned, d.EnergySold, d.HelperLevel);
        w._revenue = d.Revenue ?? d.EnergySold * PowerRules.BasePrice; // früher gab es nur einen Preis
        w.Post = d.Post is { } p ? (p[0], p[1]) : null;
        UpgradeRules.Renewed(d.Levels).CopyTo(w._levels, 0);
        if (d.Income?.Length == w._income.Length) for (int i = 0; i < d.Income.Length; i++) w._income[i] = d.Income[i] * (d.Revenue == null ? PowerRules.BasePrice : 1);
        if (d.Land == null) for (int i = 0; i < w._coal.Length; i++) w._coal[i] = d.Coal[i] == '1';

        w.LoadResearch(d.Research);
        foreach (var b in d.Belts)
        {
            var belt = new Belt(b.X, b.Y, b.Dir);
            foreach (var i in b.Items) belt.Slots[belt.Count++] = new BeltItem { Type = i.Type, From = i.From, Pos = i.Pos, Moved = i.Moved, Tick = d.Tick };
            belt.Meter.Load(b.Rate);
            w.Add(belt);
        }
        w.LoadJunctions(d.Junctions);
        foreach (var m in d.Miners)
        {
            if (m.Ore is not (ItemType.None or ItemType.Coal) && !OreRules.All.Any(o => o.Item == m.Ore) || m.Cells is < 0 or > 4) throw new InvalidDataException($"Mine fördert {m.Ore} auf {m.Cells} Feldern");
            // Auf gemischtem Boden bleibt sie bei dem, was sie beim Bauen gefunden hat, auch wenn sie inzwischen etwas anderes könnte
            var miner = m.Ore == ItemType.None ? (Miner)w.Create(EntityKind.Miner, m.X, m.Y, m.Dir) : new Miner(m.X, m.Y, m.Dir, m.Cells, m.Ore);
            miner.Progress = m.Progress; miner.Output = m.Output; miner.OwnPower = m.OwnPower;
            miner.Meter.Load(m.Rate);
            w.Add(miner);
        }
        foreach (var q in d.Plants) w.Add(new Plant(q.X, q.Y, q.Dir, q.Kind, !q.Dry) { WaterKw = q.Dry ? int.MaxValue : q.WaterKw, Thirst = q.Thirst, Lately = q.Lately, Before = q.Before, Dust = q.Dust, Fuel = q.Fuel, Coal = q.Coal, Fire = q.Fire, Steam = q.Press, Cold = q.Cold, Hungry = q.Hungry, Eased = q.Eased, Pushed = q.Pushed, LoadKw = q.LoadKw, Saving = q.Saving, FactoryKw = q.FactoryKw, Selling = q.Selling, FeedsLabs = q.FeedsLabs, FirmKw = q.FirmKw, Holding = q.Holding });
        foreach (var q in d.Mills ?? [])
        {
            var mill = new Mill(q.X, q.Y, q.Dir) { Input = q.Input, Output = q.Output, Progress = q.Progress };
            mill.Meter.Load(q.Rate);
            w.Add(mill);
        }
        w.SecondStageSeen |= d.SecondStageSeen; w.CoalMilled = d.CoalMilled;
        if (d.Bar?.Length == BarSlots) d.Bar.CopyTo(w.Bar, 0);
        foreach (var c in d.Cables) w.Add(new Cable(c[0], c[1]));
        foreach (var at in d.Poles ?? []) w.Add(new Pole(at[0], at[1]));
        foreach (var at in d.Research?.Labs ?? []) w.Add(new Lab(at[0], at[1]));
        LoadParts(w, d.Parts);
        w.LoadEnergies(d.Energies);
        w.LoadFreight(d.Freight);
        w.LoadSight(d.Sight);
        if (d.Cities is { } cities) for (int i = 0; i < cities.Length; i++) w._cities[i].Load(cities[i]);
        else w.City.LoadOld(d);

        var me = w.Player;
        me.X = me.PrevX = d.Player.X; me.Y = me.PrevY = d.Player.Y;
        me.Pocket = d.Player.Pocket; me.CoalByHand = d.Player.CoalByHand;
        foreach (var h in d.Helpers) w._helpers.Add(new Helper { X = h[0], Y = h[1], PrevX = h[0], PrevY = h[1] });
        foreach (var o in d.Orders)
        {
            if (o.Type == OrderType.Build && !o.Unpaid) w._planned[(int)o.Kind]++;
            w.AddOrder(new Order(o.Type, o.Kind, o.X, o.Y, o.Dir) { Site = o.Site, Unpaid = o.Unpaid });
        }
        for (int i = 0; i < d.Helpers.Length; i++) // woran jeder gerade arbeitet, fehlt bis Version 0.7
            if (d.Helpers[i] is [_, _, >= 0 and var job] && job < w._orders.Count) { w._helpers[i].Job = w._orders[(int)job]; w._orders[(int)job].Claim = w._helpers[i]; }
        w.BlueprintsFree = d.BlueprintsFree; w._placed = d.Placed;
        foreach (var b in d.Blueprints ?? []) w._blueprints.Add(Blueprint.Load(b));
        if (d.Land is { Ore: < OreRules.Version } old) w.PlaceOres(old.Ore); // ältere Spielstände, erst wenn alles steht
        w.DustBurned = d.DustBurned; w.ShortSeconds = d.ShortSeconds;
        w._surplusRevenue = d.SurplusRevenue; w.LevelBonus = d.LevelBonus;
        w._contractRevenue = d.ContractRevenue; w.ContractBonus = d.ContractBonus; w.Fines = d.Fines;
        w.Regions.Load(d.Regions); // erst, wenn alles Geld stimmt
        w.HelpIfStuck();
        w.Realm.Load(d.Realm);
        w.Realm.LoadMarket(d.Rivals);
        w.History.Load(w, d.History); // erst, wenn auch das Geld der Landkarten stimmt
        return w;
    }

    SaveGame.PartsData SaveParts() => new(
        _works.Select(m => new SaveGame.WorksData(m.Kind, m.X, m.Y, m.Dir, (int[])m.Stock.Clone(), m.Output, (int[])m.Yard.Clone(), m.Making, m.Done, m.Progress, m.Meter.Save())).ToArray(),
        _turbines.Select(t => new[] { (int)t.Kind, t.X, t.Y }).ToArray(),
        _batteries.Select(b => new SaveGame.BatteryData(b.X, b.Y, b.Stored, b.Ready, b.Room, b.Planned, b.Half, b.Keep, b.Holding)).ToArray(),
        (int[])_spare.Clone(), (long[])_built.Clone(), (long[])Made.Clone(), (long[])Used.Clone());

    static void LoadParts(World w, SaveGame.PartsData? d)
    {
        if (d == null) return;
        foreach (var q in d.Works)
        {
            var m = (Works)w.Create(q.Kind, q.X, q.Y, q.Dir);
            (m.Output, m.Making, m.Done, m.Progress) = (q.Output, Math.Clamp(q.Making, 0, m.Spec.Recipes.Length - 1), q.Done, q.Progress);
            Fill(q.Stock, m.Stock); Fill(q.Yard, m.Yard);
            m.Meter.Load(q.Rate);
            w.Add(m);
        }
        foreach (var t in d.Turbines) w.Add(new Turbine(t[1], t[2], (EntityKind)t[0]));
        foreach (var b in d.Batteries) w.Add(new Battery(b.X, b.Y) { Stored = b.Stored, Ready = b.Ready, Room = b.Room, Planned = b.Planned, Half = b.Half, Keep = b.Keep, Holding = b.Holding });
        Fill(d.Spare, w._spare); Fill(d.Built, w._built); Fill(d.Made, w.Made); Fill(d.Used, w.Used);
        // Später kommen Arten dazu, dann sind die Listen im Spielstand kürzer
        static void Fill<T>(T[] from, T[] to) => Array.Copy(from, to, Math.Min(from.Length, to.Length));
    }
}
