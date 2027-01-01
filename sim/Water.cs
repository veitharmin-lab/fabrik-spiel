namespace Fabrik.Sim;

// Wasser für Kohlekraftwerke, ENTWURF, siehe docs/wasser.md. Es fließt durch dieselben Rohre wie Öl. Eine Uferpumpe steht halb im Fluss oder See,
// eine Grundwasserpumpe überall, auch mehrere hintereinander. Ohne Strom schaffen beide ein Viertel, deshalb kommt jede Anlage von selbst wieder hoch.
// Anders als Öl reicht ein Rohr hier nicht beliebig weit: Jedes Kraftwerk bekommt sein Wasser auf dem kürzesten Weg von der nächsten Pumpe,
// hinter 60 Feldern lässt der Druck nach, und ein Rohr trägt höchstens so viel wie eine Uferpumpe. Eine Druckstation fängt wieder bei voll an.

public static class WaterRules
{
    /// <summary>Energie in kW mal Tick, für die ein Gramm ohne Upgrade reicht: 10 MW brauchen 5 kg/s. Ein Upgrade holt aus demselben Wasser mehr Strom, siehe World.ThirstOf.</summary>
    public const int PerGram = 40;
    public const int WellGrams = 500, ShoreGrams = 2_000, PipeGrams = 2_000; // je Tick, mal 20 sind 10, 40 und 40 kg/s
    public const int WellKw = 300, ShoreKw = 200, BoosterKw = 200;
    /// <summary>So viel schaffen Pumpen und Druckstationen ohne Strom.</summary>
    public const int IdlePercent = 25;
    /// <summary>So weit kommt das Wasser mit vollem Druck, danach fehlt je Schritt ein Zehntel.</summary>
    public const int FreeCells = 60, LossCells = 10;
    /// <summary>In diesem Takt (2 Sekunden) wird eingeteilt, was in den Leitungen steht.</summary>
    public const int Hold = 40;
    /// <summary>Kraftwerke ändern ihre Grenze nur in solchen Schritten.</summary>
    public const int KwStep = 100;
    public const double WellPrice = 20, WellGrowth = 1.2, ShorePrice = 60, ShoreGrowth = 1.15, BoosterPrice = 80, BoosterGrowth = 1.1;
    public const int Calm = 10;
    internal const int Bit = 16;

    public static bool IsPump(EntityKind k) => k is EntityKind.WellPump or EntityKind.ShorePump;
    public static bool Is(EntityKind k) => IsPump(k) || k == EntityKind.Booster;
    public static readonly EntityKind[] Machines = [EntityKind.WellPump, EntityKind.ShorePump, EntityKind.Booster];
    /// <summary>Nach so vielen Rohren kommen noch so viele Prozent an.</summary>
    public static int PercentAfter(int cells) => Math.Clamp(100 - 100 * Math.Max(0, cells - FreeCells) / (10 * LossCells), 0, 100);
}

/// <summary>Holt Wasser aus dem Fluss oder aus dem Boden.</summary>
public sealed class WaterPump : Entity, IPiped
{
    public WaterPump(int x, int y, Dir dir, EntityKind kind) : base(kind, x, y, dir)
    {
        Ports = PortSpec.Build(OilRules.PortsOf(kind), x, y, World.SizeOf(kind), dir);
        if (Ports.Length == 2) Port.Join(Ports);
    }
    public Port[] Ports { get; }
    /// <summary>Gramm je Tick mit Strom.</summary>
    public int Most => Kind == EntityKind.ShorePump ? WaterRules.ShoreGrams : WaterRules.WellGrams;
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    /// <summary>So viel schafft sie gerade je Tick.</summary>
    public int Now => Most * Math.Max(WaterRules.IdlePercent, Power) / 100;
    /// <summary>Förderte im letzten Tick so viel Gramm.</summary>
    public int Grams { get; private set; }
    internal FlowMeter Meter;
    public double GramsPerSecond => Meter.PerSecond;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
    internal void Step(World w) { Grams = (int)Ports[0].Net.Put(Fluid.Water, Now); Meter.Add(Grams, w.Tick); }
}

/// <summary>Druckstation: Hinten herein, vorn mit vollem Druck wieder hinaus. Davor und dahinter sind zwei getrennte Leitungen.</summary>
public sealed class Booster(int x, int y, Dir dir) : Entity(EntityKind.Booster, x, y, dir), IPiped
{
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(EntityKind.Booster), x, y, World.SizeOf(EntityKind.Booster), dir);
    public Port In => Ports[0];
    public Port Out => Ports[1];
    /// <summary>Führt außen herum noch ein Rohr, schöbe sie das Wasser nur im Kreis.</summary>
    public bool Idle => In.Net == Out.Net;
    public int Power { get; internal set; }
    /// <summary>So viel Gramm je Tick bekommt sie gerade zugeteilt.</summary>
    internal int Allowed;
    public int Grams { get; private set; }
    internal FlowMeter Meter;
    public double GramsPerSecond => Meter.PerSecond;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
    internal int Now => WaterRules.PipeGrams * Math.Max(WaterRules.IdlePercent, Power) / 100;
    internal void Step(World w)
    {
        Grams = 0;
        if (!Idle) { Grams = (int)Out.Net.Put(Fluid.Water, Math.Min(Math.Min(Allowed, Now), In.Net.Grams)); In.Net.Take(Grams); }
        Meter.Add(Grams, w.Tick);
    }
}

public sealed partial class World
{
    /// <summary>In dieser Region brauchen neue Kohlekraftwerke Wasser. Auf der kleinen Wiese der Tests nicht.</summary>
    public bool Wet { get; internal set; }
    readonly List<WaterPump> _waterPumps = new();
    readonly List<Booster> _boosters = new();
    public IReadOnlyList<WaterPump> WaterPumps => _waterPumps;
    public IReadOnlyList<Booster> Boosters => _boosters;
    IEnumerable<Entity> WaterUsers() => _waterPumps.Concat<Entity>(_boosters);

    /// <summary>So viele der vier Felder einer Uferpumpe stehen im Wasser.</summary>
    public int WaterUnder(int x, int y) { int n = 0; for (int i = 0; i < 4; i++) if (TerrainAt(x + i % 2, y + i / 2) == Terrain.Water) n++; return n; }

    /// <summary>Ein Rohr oder Anschluss, an dem Wasser gebraucht wird, und was auf dem Weg dorthin gilt.</summary>
    sealed class Tap(Port at) { public readonly Port At = at; public Plant? Plant; public Booster? Booster; public int Cells = -1; public long Want, Most, Claim; public readonly List<PipeNode> Way = new(); }
    readonly List<(PipeNet Net, List<Tap> Taps, int Sources)> _water = new();
    bool _waterDirty = true;
    /// <summary>Verbrauchte Gramm seit dem Laden. Nur für Prüfungen.</summary>
    internal long WaterDrunk;

    /// <summary>Gramm je Tick, die dieses Kraftwerk bei voller Leistung braucht. Ein Upgrade ändert daran nichts, sonst fehlte danach überall Wasser.</summary>
    public static int ThirstOf(EntityKind plant) => PlantSpec.Of(plant).BaseKw / WaterRules.PerGram;
    /// <summary>So viel trinkt es gerade, in Gramm je Sekunde.</summary>
    public double ThirstPerSecond(Plant p) => p.NeedsWater ? (double)BurntKw(p) * TicksPerSecond / PerGramOf(p) : 0;
    /// <summary>Weg von der nächsten Pumpe oder Druckstation bis hierher in Feldern. Null ohne Pumpe in der Leitung, oder solange noch gerechnet wird.</summary>
    public int? WaterWay(Entity e)
    {
        foreach (var (_, taps, _) in _water) foreach (var t in taps) if (((Entity?)t.Plant ?? t.Booster) == e) return t.Cells < 0 ? null : t.Cells;
        return null;
    }
    /// <summary>Hängt an genau diesem Anschluss etwas?</summary>
    public bool Hangs(Port p) { foreach (var n in Beside(p)) if (n != p.Twin) return true; return false; }
    /// <summary>Energie in kW mal Tick aus einem Gramm.</summary>
    int PerGramOf(Plant p) => MaxKwOf(p.Kind) / ThirstOf(p.Kind);

    /// <summary>Nach einem Umbau: kürzeste Wege von den Pumpen, und wer sich welches Rohr mit wem teilt.</summary>
    void FindWaterWays()
    {
        _waterDirty = false; _water.Clear();
        var taps = new Dictionary<PipeNet, List<Tap>>(); var starts = new Dictionary<PipeNet, List<PipeNode>>();
        List<T> Of<T>(Dictionary<PipeNet, List<T>> all, PipeNet net) { if (!all.TryGetValue(net, out var list)) all[net] = list = new(); return list; }
        foreach (var p in _plants) if (p.Ports.Length > 0) Of(taps, p.Ports[0].Net).Add(new Tap(p.Ports[0]) { Plant = p });
        foreach (var b in _boosters) if (!b.Idle) { Of(taps, b.In.Net).Add(new Tap(b.In) { Booster = b }); Of(starts, b.Out.Net).Add(b.Out); }
        foreach (var p in _waterPumps) Of(starts, p.Ports[0].Net).Add(p.Ports[0]);
        foreach (var net in _pipeNets)
        {
            if (!taps.TryGetValue(net, out var here)) continue;
            var from = starts.GetValueOrDefault(net) ?? [];
            if (from.Count > 0) WaterWays(here, from);
            _water.Add((net, here, from.Count));
        }
        // Was eine Druckstation weitergeben soll, steht erst fest, wenn die Leitung dahinter gerechnet ist
        for (int round = 0; round <= Math.Min(_boosters.Count, 40); round++)
        {
            foreach (var (net, here, _) in _water)
                foreach (var t in here) if (t.Plant is { } p) t.Want = ThirstOf(p.Kind);
            foreach (var (_, here, _) in _water) Share(here);
            foreach (var (_, here, _) in _water)
                foreach (var t in here)
                    if (t.Booster is { } b && t.Cells >= 0)
                    {
                        var (_, behind, sources) = _water.Find(n => n.Net == b.Out.Net);
                        t.Want = behind == null ? 0 : Math.Min(WaterRules.PipeGrams, behind.Sum(o => o.Most) / Math.Max(1, sources));
                    }
        }
        foreach (var (_, here, _) in _water) Share(here);
    }

    void WaterWays(List<Tap> taps, List<PipeNode> starts)
    {
        var before = new Dictionary<PipeNode, (PipeNode? From, int Cells)>(); var queue = new Queue<PipeNode>();
        foreach (var s in starts) { before[s] = (null, 0); queue.Enqueue(s); }
        while (queue.TryDequeue(out var n))
        {
            int next = before[n].Cells + 1;
            foreach (var o in Beside(n)) if (before.TryAdd(o, (n, next))) queue.Enqueue(o);
        }
        foreach (var t in taps)
        {
            if (!before.TryGetValue(t.At, out var at)) continue; // kommt nicht vor, das Netz hängt zusammen
            t.Cells = Math.Max(0, at.Cells - 1); // der Anschluss selbst zählt nicht
            for (var n = at.From; n != null; n = before[n].From) if (n.Room == PipeRules.Room && n is not Port) t.Way.Add(n);
        }
    }

    /// <summary>Wollen mehrere zusammen mehr, als ein Rohr trägt, bekommt jeder denselben Anteil.</summary>
    static void Share(List<Tap> taps)
    {
        var load = new Dictionary<PipeNode, long>();
        foreach (var t in taps) foreach (var n in t.Way) load[n] = load.GetValueOrDefault(n) + t.Want;
        foreach (var t in taps)
        {
            if (t.Cells < 0) { t.Most = 0; continue; } // keine Pumpe in dieser Leitung
            long most = t.Want;
            foreach (var n in t.Way) if (load[n] > WaterRules.PipeGrams) most = Math.Min(most, t.Want * WaterRules.PipeGrams / load[n]);
            t.Most = Math.Min(most, t.Want * WaterRules.PercentAfter(t.Cells) / 100);
        }
    }

    /// <summary>
    /// Teilt alle zwei Sekunden ein, was die Pumpen schaffen. Reicht es nicht für alle, bekommt jeder denselben Teil seines Bedarfs, und wer gerade wenig
    /// braucht, lässt den Rest den anderen. Was in den Rohren steht, zählt nicht mit: Sonst ginge das Licht jedes Mal kurz an, sobald sich etwas
    /// angesammelt hat. Kommt nach der Verteilung des Stroms dran, dann stimmt es auch im ersten Schritt nach dem Laden.
    /// </summary>
    void StepWater()
    {
        if (Tick % WaterRules.Hold != 0) return;
        if (_waterDirty) FindWaterWays();
        if (_water.Count == 0) return;
        foreach (var (_, taps, _) in _water)
            foreach (var t in taps) t.Claim = t.Plant is { } p ? ClaimOf(p, t.Most) : 0;
        for (int round = 0; round < Math.Min(_boosters.Count, 40); round++) // eine Druckstation will so viel, wie dahinter gebraucht wird
            foreach (var (_, taps, _) in _water)
                foreach (var t in taps)
                    if (t.Booster is { } b && _water.Find(n => n.Net == b.Out.Net) is { Taps: { } behind, Sources: var sources }) t.Claim = Math.Min(t.Most, behind.Sum(o => o.Claim) / Math.Max(1, sources));
        var comes = new Dictionary<PipeNet, long>();
        foreach (var p in _waterPumps) comes[p.Ports[0].Net] = comes.GetValueOrDefault(p.Ports[0].Net) + p.Now;
        foreach (var b in _boosters) if (!b.Idle) comes[b.Out.Net] = comes.GetValueOrDefault(b.Out.Net) + Math.Min(b.Allowed, b.Now);
        foreach (var (net, taps, _) in _water)
        {
            long have = comes.GetValueOrDefault(net), claims = 0, room = 0;
            foreach (var t in taps) { claims += t.Claim; room += t.Most - t.Claim; }
            foreach (var t in taps)
            {
                long most = claims > have ? t.Claim * have / claims : room <= have - claims ? t.Most : t.Claim + (t.Most - t.Claim) * (have - claims) / room;
                if (t.Booster is { } b) { b.Allowed = (int)most; continue; }
                var p = t.Plant!; int full = MaxKwOf(p.Kind), kw = most >= ThirstOf(p.Kind) ? full : (int)(most * PerGramOf(p)) / WaterRules.KwStep * WaterRules.KwStep;
                if (kw > p.WaterKw && kw < full && kw < p.WaterKw + full / 20) continue; // nach oben erst in einem größeren Schritt, sonst ginge es dauernd hin und her
                if (kw != p.WaterKw) { p.WaterKw = kw; _gridDirty = true; }
            }
        }
    }

    /// <summary>So viel verfeuert es in diesem Tick, samt dem, was es verkauft.</summary>
    static int BurntKw(Plant p) => p.LoadKw + (p.Selling ? p.OutletKw : 0);

    /// <summary>So viel Wasser will es: alles, wenn es gern mehr liefern würde, sonst etwas mehr als jetzt.</summary>
    long ClaimOf(Plant p, long most)
    {
        long use = BurntKw(p);
        if (p.Limit is not (PlantLimit.CityFull or PlantLimit.Enough or PlantLimit.NoCity or PlantLimit.NoCable or PlantLimit.NoCoal or PlantLimit.CableFull) || use * 100 >= p.WaterKw * 85L) return most;
        return Math.Min(most, Math.Max(ThirstOf(p.Kind) / 10, use * 5 / 4 / PerGramOf(p)));
    }

    /// <summary>Nach dem Strom: Pumpen füllen ihre Leitungen, Druckstationen schieben weiter.</summary>
    void PumpWater()
    {
        foreach (var p in _waterPumps) p.Step(this);
        foreach (var b in _boosters) b.Step(this);
    }

    /// <summary>Was das Kraftwerk in diesem Tick verbraucht, geht aus der Leitung.</summary>
    void DrinkWater()
    {
        foreach (var p in _plants)
        {
            if (p.Ports.Length == 0) continue;
            p.Thirst += BurntKw(p);
            int per = PerGramOf(p); long grams = p.Thirst / per; p.Thirst %= per;
            p.Ports[0].Net.Take(grams = Math.Min(grams, p.Ports[0].Net.Grams)); WaterDrunk += grams;
        }
    }

    internal sealed record WaterData(int[][] Pumps, int[][] Boosters);
    WaterData? SaveWater() => _waterPumps.Count + _boosters.Count == 0 ? null : new(
        _waterPumps.Select(p => new[] { (int)p.Kind, p.X, p.Y, (int)p.Dir, p.Power }).ToArray(), _boosters.Select(b => new[] { b.X, b.Y, (int)b.Dir, b.Power, b.Allowed }).ToArray());
    void LoadWater(WaterData? d)
    {
        if (d == null) return;
        foreach (var p in d.Pumps) Add(new WaterPump(p[1], p[2], (Dir)p[3], (EntityKind)p[0]) { Power = Math.Clamp(p[4], 0, 100) });
        foreach (var b in d.Boosters) Add(new Booster(b[0], b[1], (Dir)b[2]) { Power = Math.Clamp(b[3], 0, 100), Allowed = Math.Clamp(b[4], 0, WaterRules.PipeGrams) });
    }
}
