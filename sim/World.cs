namespace Fabrik.Sim;

public enum Upgrade { MinerSpeed, BeltSpeed, SmelterSpeed, PlateValue, MarketDemand }

/// <summary>
/// Kompletter Spielzustand. Kennt Godot nicht und läuft in festen Ticks,
/// die Grafik liest nur mit.
/// </summary>
public sealed partial class World
{
    public const int TicksPerSecond = 20;
    public const int MaxUpgradeLevel = 8;
    public const int UpgradeCount = 5;

    public readonly int Width, Height;
    public readonly Hub Hub;
    public readonly Market Market;
    public long Tick { get; private set; }
    public long Money { get; private set; } = 60;
    public long OreMined { get; internal set; }
    public long PlatesMade { get; internal set; }
    public long OreSold { get; private set; }
    public long PlatesSold { get; private set; }

    readonly bool[] _ore;
    readonly Entity?[] _grid;
    readonly List<Belt> _belts = new();
    readonly List<Machine> _machines = new();
    readonly List<Belt> _order = new();
    readonly int[] _levels = new int[UpgradeCount];
    readonly long[] _income = new long[10]; // Einnahmen der letzten 10 Sekunden
    int _miners, _smelters;
    bool _dirty = true;

    public IReadOnlyList<Belt> Belts => _belts;
    public IReadOnlyList<Machine> Machines => _machines;

    public World(int width, int height, int seed)
    {
        Width = width; Height = height;
        _ore = new bool[width * height];
        _grid = new Entity?[width * height];
        Hub = new Hub(width / 2 - 1, height / 2 - 1);
        Occupy(Hub, Hub);
        Player.X = Player.PrevX = Hub.X - 2.5;
        Player.Y = Player.PrevY = Hub.Y + 1.5;

        var rng = new Random(seed);
        AddOrePatch(rng, width / 2 - 8, height / 2 - 1, 3); // sicheres Startfeld neben der Basis
        for (int i = 0, n = width * height / 300; i < n; i++)
            AddOrePatch(rng, rng.Next(width), rng.Next(height), rng.Next(2, 5));

        // Erst nach dem Erz setzen, damit die Karte gleich bleibt
        Market = new Market(width * 3 / 4 - 1, height / 2 - 1, seed + 1);
        Occupy(Market, Market);
        for (int y = Market.Y; y < Market.Y + Market.Size; y++)
            for (int x = Market.X; x < Market.X + Market.Size; x++) _ore[y * width + x] = false;
    }

    void AddOrePatch(Random rng, int cx, int cy, int r)
    {
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (InBounds(x, y) && _grid[y * Width + x] == null && d <= r * r - rng.Next(0, r + 1))
                    _ore[y * Width + x] = true;
            }
    }

    // ---- Abfragen ----

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public bool HasOre(int x, int y) => InBounds(x, y) && _ore[y * Width + x];
    public Entity? At(int x, int y) => InBounds(x, y) ? _grid[y * Width + x] : null;

    public static int SizeOf(EntityKind k) => k switch { EntityKind.Belt => 1, EntityKind.Hub or EntityKind.Market => 3, _ => 2 };

    public static (int x, int y) OutputCell(int x, int y, int size, Dir dir) => dir switch
    {
        Dir.East => (x + size, y + size - 1),
        Dir.West => (x - 1, y + size - 1),
        Dir.South => (x, y + size),
        _ => (x, y - 1),
    };

    public long IncomePerMinute => _income.Sum() * 6;

    // ---- Preise und Upgrades ----

    /// <summary>Preis des nächsten Gebäudes. Maschinen werden mit jeder weiteren teurer.</summary>
    public long CostOf(EntityKind k) => k switch
    {
        EntityKind.Belt => 1,
        EntityKind.Miner => Scaled(10, 1.12, _miners + _planned[(int)k]),
        EntityKind.Smelter => Scaled(25, 1.15, _smelters + _planned[(int)k]),
        _ => 0,
    };

    static long Scaled(double basis, double growth, int n) => (long)Math.Round(basis * Math.Pow(growth, n));

    public int LevelOf(Upgrade u) => _levels[(int)u];

    /// <summary>Preis der nächsten Stufe oder -1, wenn die höchste Stufe erreicht ist.</summary>
    public long CostOf(Upgrade u) => LevelOf(u) >= MaxUpgradeLevel ? -1 : u switch
    {
        Upgrade.MinerSpeed => Scaled(60, 1.8, LevelOf(u)),
        Upgrade.BeltSpeed => Scaled(80, 1.8, LevelOf(u)),
        Upgrade.SmelterSpeed => Scaled(100, 1.8, LevelOf(u)),
        Upgrade.MarketDemand => Scaled(400, 1.9, LevelOf(u)),
        _ => Scaled(150, 2.0, LevelOf(u)),
    };

    public int MinerSpeedPercent => 100 + 25 * LevelOf(Upgrade.MinerSpeed);
    public int SmelterSpeedPercent => 100 + 25 * LevelOf(Upgrade.SmelterSpeed);
    public int BeltSpeed => 12 + 3 * LevelOf(Upgrade.BeltSpeed); // Einheiten pro Tick
    public int PlateValue => 5 + 2 * LevelOf(Upgrade.PlateValue);

    /// <summary>So viel mehr Platten verträgt der Markt, bis der Kurs gleich stark fällt.</summary>
    public int MarketDemandPercent => 100 + 40 * LevelOf(Upgrade.MarketDemand);

    // ---- Befehle des Spielers ----

    public bool MarketAvailable => PlatesSold >= Market.UnlockPlates;

    public bool TryOpenMarket()
    {
        if (Market.Open || !MarketAvailable || Money < Market.UnlockCost) return false;
        Money -= Market.UnlockCost;
        Market.Open = true;
        return true;
    }

    /// <summary>Basis verkauft sofort (false) oder schickt Platten zum Markt (true).</summary>
    public void SetShipping(bool on) { if (Market.Open) Hub.SetShipping(this, on); }

    public bool TryBuy(Upgrade u)
    {
        long cost = CostOf(u);
        if (cost < 0 || cost > Money || (u == Upgrade.MarketDemand && !Market.Open)) return false;
        Money -= cost;
        _levels[(int)u]++;
        return true;
    }

    /// <summary>Erz von Hand abbauen und direkt verkaufen. So kann man nie ganz festsitzen.</summary>
    public bool HandMine(int x, int y)
    {
        if (!HasOre(x, y) || At(x, y) != null) return false;
        OreMined++;
        Sell(ItemType.IronOre);
        return true;
    }

    public bool CanPlace(EntityKind k, int x, int y)
    {
        if (k is EntityKind.Hub or EntityKind.Market) return false;
        int size = SizeOf(k), ore = 0;
        for (int cy = y; cy < y + size; cy++)
            for (int cx = x; cx < x + size; cx++)
            {
                if (!InBounds(cx, cy) || At(cx, cy) != null) return false;
                if (HasOre(cx, cy)) ore++;
            }
        return (k != EntityKind.Miner || ore > 0) && Money >= CostOf(k);
    }

    public bool TryPlace(EntityKind k, int x, int y, Dir dir)
    {
        if (k == EntityKind.Belt && At(x, y) is Belt old) { SetBeltDir(old, dir); return true; }
        if (!CanPlace(k, x, y)) return false;
        Money -= CostOf(k);
        switch (k)
        {
            case EntityKind.Belt:
                var b = new Belt(x, y, dir);
                _belts.Add(b); Occupy(b, b);
                break;
            case EntityKind.Miner:
                int ore = 0;
                for (int i = 0; i < 4; i++) if (HasOre(x + i % 2, y + i / 2)) ore++;
                var m = new Miner(x, y, dir, ore);
                _machines.Add(m); Occupy(m, m); _miners++;
                break;
            case EntityKind.Smelter:
                var s = new Smelter(x, y, dir);
                _machines.Add(s); Occupy(s, s); _smelters++;
                break;
        }
        _dirty = true;
        return true;
    }

    void SetBeltDir(Belt b, Dir dir)
    {
        if (b.Dir == dir) return;
        b.Dir = dir;
        // Items, die jetzt aus der neuen Laufrichtung kämen, von hinten einlaufen lassen
        for (int i = 0; i < b.Count; i++)
            if (b.Slots[i].From == dir) b.Slots[i].From = dir.Opposite();
        _dirty = true;
    }

    public bool CanRemove(int x, int y) => At(x, y) is { Kind: not (EntityKind.Hub or EntityKind.Market) };

    /// <summary>Reißt ab und erstattet den vollen Preis. Items darauf gehen verloren.</summary>
    public bool Remove(int x, int y)
    {
        if (!CanRemove(x, y)) return false;
        var e = At(x, y)!;
        Occupy(e, null);
        switch (e)
        {
            case Belt b: _belts.Remove(b); break;
            case Miner m: _machines.Remove(m); _miners--; break;
            case Smelter s: _machines.Remove(s); _smelters--; break;
        }
        Money += CostOf(e.Kind);
        _dirty = true;
        return true;
    }

    void Occupy(Entity e, Entity? value)
    {
        for (int cy = e.Y; cy < e.Y + e.Size; cy++)
            for (int cx = e.X; cx < e.X + e.Size; cx++)
                _grid[cy * Width + cx] = value;
    }

    internal void Sell(ItemType t)
    {
        if (t == ItemType.IronPlate) CreditPlate(PlateValue);
        else { OreSold++; Credit(1); }
    }

    internal void CreditPlate(long value) { PlatesSold++; Credit(value); }

    void Credit(long value)
    {
        Money += value;
        _income[Tick / TicksPerSecond % _income.Length] += value;
    }

    // ---- Ablauf ----

    public void Step()
    {
        if (_dirty) Rebuild();
        Tick++;
        if (Tick % TicksPerSecond == 0) _income[Tick / TicksPerSecond % _income.Length] = 0;
        int speed = BeltSpeed;
        foreach (var b in _order) b.Step(this, speed);
        foreach (var m in _machines) m.Step(this);
        Hub.Step(this);
        Market.Step(this);
        StepCrew();
    }

    /// <summary>Verbindungen neu bestimmen und Bänder so ordnen, dass das vorderste zuerst läuft.</summary>
    void Rebuild()
    {
        _dirty = false;
        foreach (var b in _belts)
        {
            b.Target = At(b.X + b.Dir.Dx(), b.Y + b.Dir.Dy());
            b.Visited = false;
        }
        foreach (var m in _machines)
        {
            var (ox, oy) = OutputCell(m.X, m.Y, m.Size, m.Dir);
            m.Target = At(ox, oy);
        }
        var (hx, hy) = OutputCell(Hub.X, Hub.Y, Hub.Size, Hub.Dir);
        Hub.Target = At(hx, hy);
        _order.Clear();
        var chain = new Stack<Belt>();
        foreach (var start in _belts)
        {
            for (Belt? b = start; b is { Visited: false }; b = b.Target as Belt) { b.Visited = true; chain.Push(b); }
            while (chain.Count > 0) _order.Add(chain.Pop());
        }
    }
}
