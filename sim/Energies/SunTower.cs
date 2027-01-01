namespace Fabrik.Sim;

// Sonnenturm: Spiegel werfen das Licht auf seine Spitze. Sand rieselt hindurch und fällt glühend in die Sandspeicher, die an ihm stehen,
// ganz ohne Umweg über Strom. Je weiter ein Spiegel weg ist, desto mehr Platz braucht er nach vorn, so entstehen von selbst Gassen.

public static class TowerRules
{
    public const int Kw = 1_000;    // Eigenverbrauch, die Förderbänder heben den Sand nach oben
    public const double Price = 12_000, Growth = 1.3; public const int Calm = 5;
    /// <summary>So viel läuft auch ganz ohne Strom. Sonst käme ein Netz, das nur vom Turm lebt, nach einer dunklen Nacht nie wieder hoch.</summary>
    public const int IdlePercent = 25;
}

/// <summary>Dreht sich mit der Sonne und wirft das Licht auf den nächsten Turm.</summary>
public sealed class Mirror(int x, int y) : Entity(EntityKind.Mirror, x, y, Dir.East)
{
    public SunTower? Tower { get; internal set; }
    /// <summary>So viel Prozent vom Licht kommen oben an: Himmelsrichtung mal freie Sicht.</summary>
    public int YieldPercent { get; internal set; }
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

public sealed class SunTower(int x, int y) : Entity(EntityKind.SunTower, x, y, Dir.East)
{
    public readonly List<Mirror> Mirrors = new();
    /// <summary>Alle Sandspeicher, in die er schüttet, auch hintereinander.</summary>
    public readonly List<SandStore> Stores = new();
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    /// <summary>Hitze zur Mittagszeit mit Upgrades und Klima, schon als Strom gerechnet, der daraus wird.</summary>
    public int NoonKw { get; internal set; }
    /// <summary>Davon sicher. Ohne Mast läuft nur der kleine Teil, der keinen Strom braucht.</summary>
    internal int SteadyNoonKw => Feeder != null ? NoonKw : NoonKw * TowerRules.IdlePercent / 100;
    /// <summary>Im Tagesmittel.</summary>
    internal int DayHeatKw => (int)((long)SteadyNoonKw * SunRules.MeanPercent / 100);
    /// <summary>So viel kommt gerade in den Speichern an.</summary>
    public int HeatKw { get; internal set; }
    /// <summary>Alle Speicher sind voll, oder es steht keiner da: Die Hitze geht verloren.</summary>
    public bool Wasting { get; internal set; }
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

public sealed partial class World
{
    readonly List<Mirror> _mirrors = new();
    readonly List<SunTower> _sunTowers = new();
    public IReadOnlyList<Mirror> Mirrors => _mirrors;
    public IReadOnlyList<SunTower> SunTowers => _sunTowers;
    public int HeatKw => _sunTowers.Sum(t => t.HeatKw);

    /// <summary>Doppelte Entfernung der Mitten in Feldern.</summary>
    static (int dx, int dy) FromTower(int tx, int ty, int x, int y) => (2 * x + 2 - 2 * tx - 4, 2 * y + 2 - 2 * ty - 4);

    /// <summary>Welcher Turm steht einem Spiegel an dieser Stelle am nächsten? Null, wenn keiner in Reichweite ist.</summary>
    public SunTower? TowerFor(int x, int y)
    {
        SunTower? best = null; long least = 4L * SunRules.TowerReach * SunRules.TowerReach + 1;
        foreach (var t in _sunTowers) { var (dx, dy) = FromTower(t.X, t.Y, x, y); long d = (long)dx * dx + dy * dy; if (d < least) (best, least) = (t, d); }
        return best;
    }

    /// <summary>
    /// So viel Prozent vom Licht eines Spiegels an dieser Stelle kommen am Turm an: Himmelsrichtung mal freie Sicht.
    /// </summary>
    public int MirrorYieldAt(int x, int y, SunTower tower)
    {
        var (dx, dy) = FromTower(tower.X, tower.Y, x, y);
        return SunRules.DirectionPercent(dx, dy) * MirrorSightAt(x, y, tower) / 100;
    }

    /// <summary>
    /// Wie frei ein Spiegel an dieser Stelle den Turm sieht, in Prozent. Das Licht steigt vom Spiegel zur Turmspitze an: Was dicht davor
    /// steht, verdeckt sie, dasselbe weiter vorn nicht mehr.
    /// </summary>
    /// <param name="also">weitere Spiegel, die noch nicht stehen</param>
    int MirrorSightAt(int x, int y, SunTower tower, IReadOnlySet<(int x, int y)>? also = null)
    {
        var (dx2, dy2) = FromTower(tower.X, tower.Y, x, y);
        double dx = dx2 / 2.0, dy = dy2 / 2.0, far = Math.Sqrt(dx * dx + dy * dy);
        if (far == 0) return 0;
        double ux = -dx / far, uy = -dy / far, cx = x + 1, cy = y + 1; // Blick vom Spiegel zum Turm
        for (int s = 1; s < far; s++)
        {
            int px = (int)Math.Floor(cx + ux * s), py = (int)Math.Floor(cy + uy * s);
            if (At(px, py) == tower) break;
            double blocks = At(px, py) is { } e ? e is Mirror || e.Size < 3 || e is SunModule ? 0 : 3 : TerrainAt(px, py) is Terrain.Forest or Terrain.Rock ? 2 : 0;
            if (s < far * blocks / 6) return 0;
        }
        double shade = 0; int need = (int)Math.Ceiling(far / 6) + 1;
        for (int oy = y - need; oy <= y + need; oy++)
            for (int ox = x - need; ox <= x + need; ox++)
            {
                if (ox == x && oy == y || !(At(ox, oy) is Mirror m && m.X == ox && m.Y == oy || also != null && also.Contains((ox, oy)))) continue;
                shade += ShadeOf(x, y, ox, oy, tower);
            }
        return (int)Math.Max(20, 100 - shade);
    }

    /// <summary>So viel Prozent Licht nimmt ein Spiegel bei (ox, oy) dem bei (x, y) weg.</summary>
    static double ShadeOf(int x, int y, int ox, int oy, SunTower tower)
    {
        var (dx2, dy2) = FromTower(tower.X, tower.Y, x, y);
        double dx = dx2 / 2.0, dy = dy2 / 2.0, far = Math.Sqrt(dx * dx + dy * dy);
        if (far == 0) return 0;
        double ux = -dx / far, uy = -dy / far, ax = ox - x, ay = oy - y;
        return SunRules.ShadePercent(far, ax * ux + ay * uy, Math.Abs(ax * uy - ay * ux));
    }

    /// <summary>Ordnet jeden Spiegel dem nächsten Turm zu und jeden Speicher den Türmen, die ihn heizen.</summary>
    void AimMirrors()
    {
        foreach (var t in _sunTowers) { t.Mirrors.Clear(); t.Stores.Clear(); }
        foreach (var m in _mirrors)
        {
            m.Tower = TowerFor(m.X, m.Y);
            m.YieldPercent = m.Tower == null ? 0 : MirrorYieldAt(m.X, m.Y, m.Tower);
            m.Tower?.Mirrors.Add(m);
        }
        foreach (var t in _sunTowers) StoresAround(t.X, t.Y, t.Size, t.Stores);
    }

    /// <summary>Jeden Speicher, den ein Turm hier heizt: die daneben und von Speicher zu Speicher weiter.</summary>
    public List<SandStore> StoresAround(int x, int y, int size, List<SandStore> found)
    {
        foreach (var e in Around(x, y, size)) if (e is SandStore s && !found.Contains(s)) found.Add(s);
        for (int i = 0; i < found.Count; i++)
            foreach (var e in Around(found[i].X, found[i].Y, found[i].Size)) if (e is SandStore s && !found.Contains(s)) found.Add(s);
        return found;
    }

    void RebuildTowers()
    {
        int power = PowerPercentOf(Upgrade.Sun);
        int pots = 0;
        foreach (var s in _sandStores) s.Pot = 0;
        foreach (var t in _sunTowers)
        {
            long percent = 0;
            foreach (var m in t.Mirrors) percent += m.YieldPercent;
            t.NoonKw = (int)(percent * SunRules.MirrorKw / 100 * power / 100 * SunPercent / 100 * SandRules.EfficiencyPercent / 100);
            if (t.NoonKw == 0) continue;
            var next = new Dictionary<int, int>(); // jeder weitere Turm teilt einen Topf in den Teil, den er mitheizt, und den Rest
            foreach (var s in t.Stores) s.Pot = next.TryGetValue(s.Pot, out int pot) ? pot : next[s.Pot] = ++pots;
        }
    }

    /// <summary>
    /// Verteilt die Hitze eines Turms auf die Tagespläne seiner Speicher. Hängen sie an mehreren Kabelnetzen, bekommt erst jedes, was es braucht, denn wo mehr
    /// verbraucht wird, ist es am leersten. Den Rest teilen sie sich nach der Größe. Was an keiner Stadt hängt, ist bald voll und nimmt nichts mehr.
    /// </summary>
    void ShareHeat(SunTower t)
    {
        var used = t.Stores.FindAll(s => s.ReachesCity);
        if (used.Count == 0) used = t.Stores;
        var nets = used.GroupBy(s => _islandOf[_sources.IndexOf(s)]).Where(n => PlanAt(n.Key) != null).ToList();
        long kw = t.SteadyNoonKw, need = nets.Sum(n => PlanAt(n.Key)!.HeatNeedKw), first = Math.Min(kw, need), size = nets.Sum(n => n.Sum(s => s.Capacity));
        foreach (var net in nets)
        {
            var plan = PlanAt(net.Key)!;
            plan.AddHeat((int)((need == 0 ? 0 : first * plan.HeatNeedKw / need) + (Int128)(kw - first) * net.Sum(s => s.Capacity) / size), net);
        }
    }

    /// <summary>Glühender Sand fällt in den leersten Speicher.</summary>
    void HeatStores()
    {
        foreach (var t in _sunTowers)
        {
            t.HeatKw = 0;
            int kw = (int)((long)t.NoonKw * SunArc / SunRules.Full * Math.Max(TowerRules.IdlePercent, t.Power) / 100);
            t.Wasting = kw > 0;
            if (kw == 0) continue;
            SandStore? least = null;
            foreach (var s in t.Stores) if (s.Stored < s.Capacity && (least == null || s.Stored < least.Stored)) least = s;
            if (least == null) continue;
            least.Stored = Math.Min(least.Capacity, least.Stored + kw);
            (t.HeatKw, t.Wasting) = (kw, false);
        }
    }
}
