namespace Fabrik.Sim;

// Strommasten: Sie verteilen Strom in der Fabrik an alles im Umkreis, ohne Verlust und ohne Grenze.
// Hinein kommt er aus einem Kraftwerk im Umkreis oder aus einem Kabel am Mast, zurück ins Kabel fließt nichts.
// Weite Strecken und die Stadt bleiben Sache der Kabel.

public static class PoleRules
{
    public const double Reach = 4; // Felder von der Mitte des Masts bis zum Rand eines Gebäudes
    public const double Link = 9;  // Masten bis zu diesem Abstand verbinden sich von selbst
}

public sealed class Pole(int x, int y) : Entity(EntityKind.Pole, x, y, Dir.East)
{
    internal PoleNet? Net;
    /// <summary>Hier kommt Strom an.</summary>
    public bool Live => Net is { Live: true };
    /// <summary>Alles, was an verbundenen Masten hängt: gebraucht und bekommen.</summary>
    public int NetNeedKw => Net == null ? 0 : Net.NeedKw + Net.LabNeedKw;
    public int NetSuppliedKw => Net == null ? 0 : Net.SuppliedKw + Net.LabKw;
    internal double DistanceTo(Entity e) => DistanceTo(X, Y, e.X, e.Y, e.Size);
    internal static double DistanceTo(int px, int py, int x, int y, int size) => Worker.Distance(px + 0.5, py + 0.5, x, y, size);
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Verbundene Masten.</summary>
internal sealed class PoleNet
{
    public int NeedKw, SuppliedKw, LabNeedKw, LabKw;
    /// <summary>Davon für Wasserpumpen und Druckstationen.</summary>
    public int WaterNeedKw;
    public bool Live;
}

public sealed partial class World
{
    readonly List<Pole> _poles = new();
    readonly List<PoleNet> _poleNets = new();
    readonly List<(Pole a, Pole b)> _poleWires = new();
    public IReadOnlyList<Pole> Poles => _poles;
    /// <summary>Leitungen von Mast zu Mast, so wenige wie möglich.</summary>
    public IReadOnlyList<(Pole a, Pole b)> PoleWires => _poleWires;

    /// <summary>So viel Strom braucht die eigene Fabrik, und so viel bekommt sie. Sie kommt vor der Stadt dran.</summary>
    public int FactoryNeedKw { get; private set; }
    public int FactoryKw { get; private set; }
    /// <summary>Was alle Quellen zusammen gerade liefern.</summary>
    public int PlantsKw => AllSources.Sum(p => p.LoadKw);
    /// <summary>Was gut gefüllte Kraftwerke mit Anschluss zur Stadt noch dauerhaft mehr liefern könnten, dazu was vom Wind auf Dauer frei ist.</summary>
    public int SpareKw { get; private set; }
    /// <summary>Davon gerade jetzt zu haben. Ohne Wind dasselbe.</summary>
    public int FreeKw { get; private set; }
    /// <summary>So viel käme insgesamt zusammen, wenn es Fabrik und Städte brauchten. Was Labore vom Rest nehmen, steckt schon darin.</summary>
    public int PossibleKw { get; private set; }

    /// <summary>Strombedarf eines Gebäudes. Wer neue Verbraucher baut, trägt sie hier ein. Bänder brauchen keinen.</summary>
    public int NeedKw(Entity e) => e switch
    {
        Miner { OwnPower: false } => MinerKw,
        Mill => MillKw,
        Works m => m.Spec.Kw,
        SunTower => TowerRules.Kw,
        FreightYard => FreightRules.Kw,
        Pump => OilRules.PumpKw,
        WaterPump { Kind: EntityKind.ShorePump } => WaterRules.ShoreKw,
        WaterPump => WaterRules.WellKw,
        Booster => WaterRules.BoosterKw,
        Refiner r => r.Spec.Kw,
        Injector => InjectorRules.Kw,
        Lab => LabMode != LabMode.Off && ResearchLeft ? ResearchRules.LabKw : 0,
        _ => 0,
    };
    public int MinerKw => PowerRules.MinerKw * MinerSpeedPercent / 100 * Saving / 100;

    /// <summary>Gebäude, die ein Mast an dieser Stelle versorgt oder anzapft.</summary>
    public IEnumerable<Entity> InPoleReach(int x, int y) =>
        Wired().Where(e => Pole.DistanceTo(x, y, e.X, e.Y, e.Size) <= PoleReach);
    /// <summary>Masten, mit denen sich einer an dieser Stelle verbinden kann, der nächste zuerst.</summary>
    public IEnumerable<Pole> PolesNear(int x, int y) => _poles.Where(p => Apart(p, x, y) <= PoleLink).OrderBy(p => Apart(p, x, y));
    /// <summary>Der nächste Mast, der ein Gebäude dieser Größe an dieser Stelle versorgen würde.</summary>
    public Pole? PoleFor(int x, int y, int size) =>
        _poles.Where(p => Pole.DistanceTo(p.X, p.Y, x, y, size) <= PoleReach).MinBy(p => Pole.DistanceTo(p.X, p.Y, x, y, size));
    static double Apart(Pole p, int x, int y) => Math.Sqrt(Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2));

    /// <summary>Welche Masten gehören zusammen, und wer hängt an welchem?</summary>
    void RebuildPoles()
    {
        var root = new int[_poles.Count];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
        bool Union(int a, int b) { a = Find(a); b = Find(b); root[b] = a; return a != b; }

        _poleWires.Clear();
        var near = new List<(double d, int a, int b)>();
        for (int a = 0; a < _poles.Count; a++)
            for (int b = a + 1; b < _poles.Count; b++)
                if (Apart(_poles[a], _poles[b].X, _poles[b].Y) is var d && d <= PoleLink) near.Add((d, a, b));
        near.Sort();
        foreach (var (_, a, b) in near) if (Union(a, b)) _poleWires.Add((_poles[a], _poles[b]));

        foreach (var e in Wired())
        {
            e.Feeder = null;
            int first = -1; double best = double.MaxValue;
            for (int i = 0; i < _poles.Count; i++)
            {
                double d = _poles[i].DistanceTo(e);
                if (d > PoleReach) continue;
                if (first >= 0) Union(first, i); else first = i; // über ein gemeinsames Gebäude hängen sie auch zusammen
                if (d < best) { best = d; e.Feeder = _poles[i]; }
            }
        }

        _poleNets.Clear();
        var nets = new PoleNet?[_poles.Count];
        for (int i = 0; i < _poles.Count; i++)
        {
            ref var net = ref nets[Find(i)];
            if (net == null) _poleNets.Add(net = new PoleNet());
            _poles[i].Net = net;
        }
        FactoryNeedKw = 0;
        foreach (var m in _miners.Concat<Entity>(_mills).Concat(_works).Concat(_yards).Concat(_sunTowers).Concat(OilUsers()).Concat(WaterUsers()))
        {
            if (m.Feeder?.Net is { } net) net.NeedKw += NeedKw(m);
            FactoryNeedKw += NeedKw(m);
        }
        foreach (var e in WaterUsers()) if (e.Feeder?.Net is { } net) net.WaterNeedKw += NeedKw(e);
        LabNeedKw = 0;
        foreach (var l in _labs) if (l.Feeder?.Net is { } net) { net.LabNeedKw += NeedKw(l); LabNeedKw += NeedKw(l); }
    }

    /// <summary>Reicht es nicht für alle an einem Netz, laufen dort alle gleich viel langsamer. Nur Wasser geht vor, denn ohne das gäbe es gleich noch weniger Strom.</summary>
    void PowerFactory()
    {
        FactoryKw = 0;
        foreach (var net in _poleNets) FactoryKw += net.SuppliedKw;
        foreach (var m in _miners) m.Power = NeedKw(m) == 0 ? 100 : Share(m);
        foreach (var m in _mills) m.Power = Share(m);
        foreach (var m in _works) m.Power = Share(m);
        foreach (var t in _sunTowers) t.Power = Share(t);
        foreach (var p in _waterPumps) p.Power = First(p);
        foreach (var b in _boosters) b.Power = First(b);
        foreach (var f in _yards) f.Power = Share(f);
        foreach (var p in _pumps) p.Power = Share(p);
        foreach (var r in _refiners) r.Power = Share(r);
        foreach (var i in _injectors) i.Power = Share(i);
        static int Share(Entity e) => e.Feeder?.Net is { } net && net.NeedKw - net.WaterNeedKw is > 0 and var need ? (int)(100L * Math.Max(0, net.SuppliedKw - net.WaterNeedKw) / need) : 0;
        static int First(Entity e) => e.Feeder?.Net is { WaterNeedKw: > 0 } net ? (int)Math.Min(100, 100L * net.SuppliedKw / net.WaterNeedKw) : 0;
    }
}
