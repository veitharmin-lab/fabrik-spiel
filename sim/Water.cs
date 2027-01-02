namespace Fabrik.Sim;

// Wasser für Kohlekraftwerke, siehe docs/wasser.md. Es fließt durch dieselben Rohre wie Öl. Eine Uferpumpe steht halb im Fluss oder See,
// eine Grundwasserpumpe überall, auch mehrere hintereinander. Ohne Strom schaffen beide ein Viertel, deshalb kommt jede Anlage von selbst wieder hoch.
// Pumpen bekommen ihren Strom vor der übrigen Fabrik (FeedFactory), sonst bliebe eine große Anlage nach einem Ausfall im Anfahren stecken.
// Anders als Öl reicht ein Rohr hier nicht beliebig weit: Jedes Kraftwerk holt sein Wasser auf dem kürzesten Weg von der nächsten Pumpe und den Rest von der
// nächstweiteren. Hinter 60 Feldern lässt der Druck nach, und ein Rohr trägt höchstens so viel wie eine Uferpumpe. Eine Druckstation fängt wieder bei voll an.

public static class WaterRules
{
    /// <summary>Energie in kW mal Tick, für die ein Gramm reicht: 10 MW brauchen 5 kg/s, in jedem Kraftwerk und mit jedem Upgrade.</summary>
    public const int PerGram = 40;
    /// <summary>Je Tick, mal 20 sind 10, 50 und 50 kg/s. So reicht ein Rohr mit einer Uferpumpe für ein ganz ausgebautes Kraftwerk 2 (90 MW).</summary>
    public const int WellGrams = 500, ShoreGrams = 2_500, PipeGrams = 2_500;
    /// <summary>2 kW je kg/s, überall gleich. Klein mit Absicht: Eine einzige Mine trägt sich selbst, ihre Pumpe und die 3 MW der Startstadt.</summary>
    public const int WellKw = 20, ShoreKw = 100, BoosterKw = 100;
    /// <summary>So viel schaffen Pumpen und Druckstationen ohne Strom.</summary>
    public const int IdlePercent = 25;
    /// <summary>So weit kommt das Wasser mit vollem Druck, danach fehlt je Schritt ein Zehntel.</summary>
    public const int FreeCells = 60, LossCells = 10;
    /// <summary>So viel je Tick meldet ein Kraftwerk mit Kohle und Kabel immer an, genug für 1 MW. Daran merkt es, ob jemand mehr Strom will.</summary>
    public const int LeastGrams = 25;
    /// <summary>In diesem Takt (2 Sekunden) wird eingeteilt, was in den Leitungen steht.</summary>
    public const int Hold = 40;
    /// <summary>So lange hält ein Kraftwerk das Wasser noch fest, das es eben gebraucht hat.</summary>
    public const int KeepTicks = 800;
    /// <summary>Kraftwerke ändern ihre Grenze nur in solchen Schritten.</summary>
    public const int KwStep = 100;
    public const double WellPrice = 20, WellGrowth = 1.2, ShorePrice = 60, ShoreGrowth = 1.15, BoosterPrice = 80, BoosterGrowth = 1.1;
    public const int Calm = 10;
    /// <summary>Wasseraufbereitung: so viel, wie durch ein Rohr passt, und 10 kW je kg/s.</summary>
    public const int PurifierGrams = PipeGrams, PurifierKw = 500;
    public const double PurifierPrice = 400, PurifierGrowth = 1.15;
    /// <summary>Wasser, aufbereitetes Wasser, und beides zusammen.</summary>
    internal const int Bit = 16, PureBit = 32, Any = Bit | PureBit;

    /// <summary>Gramm je Tick für diese Leistung.</summary>
    public static int ThirstOf(int kw) => (kw + PerGram - 1) / PerGram;
    public static bool IsPump(EntityKind k) => k is EntityKind.WellPump or EntityKind.ShorePump;
    public static bool Is(EntityKind k) => IsPump(k) || k is EntityKind.Booster or EntityKind.Purifier;
    public static readonly EntityKind[] Machines = [EntityKind.WellPump, EntityKind.ShorePump, EntityKind.Booster, EntityKind.Purifier];
    /// <summary>Nach so vielen Rohren kommen noch so viele Prozent an.</summary>
    public static int PercentAfter(int cells) => Math.Clamp(100 - 100 * Math.Max(0, cells - FreeCells) / (10 * LossCells), 0, 100);
}

/// <summary>Warum an einem Kraftwerk zu wenig Wasser ankommt.</summary>
public enum WaterLack : byte
{
    None,
    NoPump,         // in dieser Leitung ist keine Pumpe
    NoPurifier,     // Kraftwerk 3 hängt an keiner Wasseraufbereitung
    Pumps,          // alle Pumpen davor geben, was sie können
    PumpPower,      // und einer davon fehlt Strom
    PipeFull,       // die Pumpen könnten mehr, aber es passt nicht durch das Rohr
    OnePipe,        // es braucht mehr, als ein Rohr trägt, und nur an einem Anschluss hängt eins
    Pressure,       // zu weit weg
    Booster,        // der Druckstation davor fehlt Strom
    PressureBefore, // schon bis zur Druckstation ist es zu weit
    Reversed,       // Wasser gibt es nur auf der falschen Seite einer Druckstation
    Purifier,       // mehr schafft die Wasseraufbereitung davor nicht
    PurifierPower,  // der Wasseraufbereitung davor fehlt Strom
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
    /// <summary>So viel Gramm je Tick holt man gerade von dieser Pumpe. Stehen mehrere an einer Leitung, füllt jede zuerst ihren Teil nach, dann irgendeine den Rest. Steht im Spielstand, sonst schöben die Druckstationen gleich nach dem Laden anders.</summary>
    internal int Asked;
    internal void Step(bool first) => Grams = (first ? 0 : Grams) + (int)Ports[0].Net.Put(Fluid.Water, first ? Math.Min(Asked, Now) : Now - Grams);
}

/// <summary>
/// Druckstation: Hinten herein, vorn mit vollem Druck wieder hinaus. Davor und dahinter sind zwei getrennte Leitungen.
/// Die Wasseraufbereitung arbeitet genauso, macht aber aufbereitetes Wasser daraus und gibt keinen neuen Druck: Für den zählt der Weg durch sie hindurch weiter.
/// </summary>
public sealed class Booster(int x, int y, Dir dir, EntityKind kind = EntityKind.Booster) : Entity(kind, x, y, dir), IPiped
{
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(kind), x, y, World.SizeOf(kind), dir);
    /// <summary>Ist es eine Wasseraufbereitung?</summary>
    public bool Cleans => Kind == EntityKind.Purifier;
    /// <summary>Gramm je Tick mit Strom.</summary>
    public int Most => Cleans ? WaterRules.PurifierGrams : WaterRules.PipeGrams;
    public int Kw => Cleans ? WaterRules.PurifierKw : WaterRules.BoosterKw;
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
    internal int Now => Most * Math.Max(WaterRules.IdlePercent, Power) / 100;
    /// <summary>Über sie geht nichts: Sie schöbe nur im Kreis, oder dahinter darf nur anderes Wasser stehen.</summary>
    internal bool Dead => Idle || !Cleans && (In.Net.Mask & Out.Net.Mask) == 0;
    internal void Step(World w)
    {
        Grams = 0;
        if (!Dead) { Grams = (int)Out.Net.Put(Cleans ? Fluid.Pure : In.Net.Fluid, Math.Min(Math.Min(Allowed, Now), In.Net.Grams)); In.Net.Take(Grams); }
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

    /// <summary>Hier braucht ein Kraftwerk Wasser. Mengen in Gramm je Tick.</summary>
    sealed class Tap(Plant plant, int node)
    {
        public readonly Plant Plant = plant; public readonly int Node = node;
        /// <summary>Voller Bedarf, und was davon gerade gebraucht wird. Steht erst nach ShareWater fest, denn mit jedem Upgrade wird es mehr.</summary>
        public long Want, Claim;
        /// <summary>Weg von der nächsten Pumpe oder Druckstation in Feldern, -1 = so weit reicht keine. Und der längste, über den es etwas holte.</summary>
        public int Cells = -1, Far;
        /// <summary>In Tropfen: bekommen, und was der Druck noch zulässt.</summary>
        public long Got, Reach;
        public bool Short => Got + Drops < Want * Drops;
        /// <summary>Es käme mehr, wäre der Weg nicht so weit.</summary>
        public bool TooFar => Short && Reach < Want;
    }

    /// <summary>Eine Druckstation verbindet zwei Leitungen, aber nur in eine Richtung.</summary>
    /// <param name="Way">der wievielte Nachbar der Auslass beim Einlass ist</param>
    sealed record Lift(Booster Booster, int In, int Out, int Way)
    {
        public int Cells = -1, Far;
        /// <summary>So viele Tropfen schiebt sie höchstens weiter. Fehlt schon vor ihr Druck, sind es weniger, als sie könnte.</summary>
        public long Cap;
        /// <summary>Nur beim Suchen: Ihr Einlass ist erreicht, sie ist vorgemerkt.</summary>
        public bool Turned;
        /// <summary>Eine Wasseraufbereitung. Für die Wege ist sie ein Stück Rohr, das nur in eine Richtung geht.</summary>
        public bool Cleans => Booster.Cleans;
    }

    /// <summary>
    /// Alle Leitungen, die über Druckstationen zusammenhängen, als ein einziges Netz. Nur so teilen sich alle davor und dahinter das Wasser gerecht.
    /// Alle Stücke darin haben Nummern, so geht das Suchen schnell.
    /// </summary>
    sealed class WaterGrid
    {
        public readonly List<PipeNet> Nets = new();
        /// <summary>In diese Leitungen kommt Wasser, aus einer eigenen Pumpe oder über Druckstationen.</summary>
        public readonly HashSet<PipeNet> Fed = new();
        public readonly List<Tap> Taps = new();
        public readonly List<Lift> Lifts = new();
        public readonly List<(int Node, WaterPump Pump)> Pumps = new();
        /// <summary>Die Nachbarn jedes Stücks, und der wievielte Nachbar man selbst bei ihnen ist.</summary>
        public int[][] Beside = [], Back = [];
        /// <summary>In Tropfen: was von jedem Stück zu jedem Nachbarn höchstens passt und was gerade fließt. Dort steht der Fluss mit Minus, denn Hin und Her hebt sich auf.</summary>
        public long[][] Most = [], Flow = [];
        /// <summary>Was jede Pumpe noch hat.</summary>
        public long[] Left = [];
        /// <summary>Bei jedem Einlass seine Druckstation, und bei jedem Einlass seine Wasseraufbereitung.</summary>
        public Lift?[] Inlet = [], Cleaner = [];
        // Zettel für die Suche: woher man zu einem Stück kommt (und der wievielte Nachbar es dort ist), wie weit es seit der letzten Pumpe oder Druckstation ist
        public int[] From = [], Via = [], Way = [], Mark = [], Kids = [], Order = [];
        public long[] Rate = []; public int Found;
        public readonly Queue<int> Next = new(); public readonly Queue<Lift> Waves = new();
    }
    /// <summary>So viele Tropfen hat ein Gramm, damit beim Teilen nichts verloren geht.</summary>
    const long Drops = 1_000_000;
    const long Carries = WaterRules.PipeGrams * Drops;
    const long Endless = long.MaxValue / 4;
    readonly List<WaterGrid> _water = new();
    bool _waterDirty = true;
    /// <summary>Verbrauchte Gramm seit dem Laden. Nur für Prüfungen.</summary>
    internal long WaterDrunk;

    /// <summary>Gramm je Tick, die so ein Kraftwerk bei voller Leistung braucht, mit allen Upgrades.</summary>
    public int ThirstOf(EntityKind plant) => WaterRules.ThirstOf(MaxKwOf(plant));
    /// <summary>So viel trinkt es gerade, in Gramm je Sekunde. Was es nur verkauft, zählt wie bei der Kohle im Schnitt der letzten Sekunden, sonst spränge die Zahl hin und her.</summary>
    public double ThirstPerSecond(Plant p) => p.NeedsWater ? (double)(p.LoadKw + p.SurplusKw) * TicksPerSecond / WaterRules.PerGram : 0;
    /// <summary>Weg von der nächsten Pumpe oder Druckstation bis hierher in Feldern. Fehlt auf diesem Stück Druck, der Weg, auf dem er fehlt. Null ohne Pumpe in Reichweite, oder solange noch gerechnet wird.</summary>
    public int? WaterWay(Entity e)
    {
        if (_waterDirty) return null;
        foreach (var g in _water)
        {
            foreach (var t in g.Taps) if (t.Plant == e) return t.Cells < 0 ? null : t.TooFar ? t.Far : t.Cells;
            foreach (var s in g.Lifts) if (s.Booster == e) return s.Cells < 0 ? null : WaterRules.PercentAfter(s.Far) < 100 ? s.Far : s.Cells;
        }
        return null;
    }
    /// <summary>Warum bei diesem Kraftwerk nicht alles ankommt, was es brauchen könnte.</summary>
    public WaterLack WaterLackOf(Plant p)
    {
        if (_waterDirty || _water.Find(g => g.Taps.Exists(t => t.Plant == p)) is not { } g || g.Taps.Find(t => t.Plant == p) is not { Short: true } tap) return WaterLack.None;
        var net = p.Ports[0].Net;
        if (!g.Fed.Contains(net))
        {
            if (g.Lifts.Exists(s => DryBehind(g, s)?.Contains(net) == true)) return WaterLack.Reversed;
            return p.Kind == EntityKind.Plant3 && Before(g, net) is var dry && !g.Lifts.Exists(s => s.Cleans && dry.Contains(s.Booster.Out.Net)) ? WaterLack.NoPurifier : WaterLack.NoPump;
        }
        if (tap.Got >= Carries - Drops && !Array.TrueForAll(p.Ports, Hangs)) return WaterLack.OnePipe;
        if (tap.Cells < 0) return g.Pumps.Exists(u => u.Pump.Ports[0].Net == net) || g.Lifts.Exists(s => s.Booster.Out.Net == net && (s.Cleans || s.Cells >= 0)) ? WaterLack.Pressure : WaterLack.PressureBefore;
        if (tap.TooFar) return WaterLack.Pressure;
        Search(g, wide: true);
        if (g.Way[tap.Node] < 0) return Before(g, net) is var all && g.Pumps.Exists(u => u.Pump.Power < 100 && all.Contains(u.Pump.Ports[0].Net)) ? WaterLack.PumpPower : WaterLack.Pumps;
        // Irgendwo ist noch etwas übrig, es kommt nur nicht durch. Liegt es an einer Aufbereitung, oder an einer Druckstation, der Strom fehlt oder Druck davor?
        for (int at = tap.Node; g.From[at] is >= 0 and var from; at = from)
        {
            if (g.Cleaner[from] is { } c && c.Way == g.Via[at] && g.Flow[from][c.Way] >= g.Most[from][c.Way]) return c.Booster.Power < 100 ? WaterLack.PurifierPower : WaterLack.Purifier;
            if (g.Inlet[from] is { } s && s.Way == g.Via[at] && g.Flow[from][s.Way] >= s.Cap && (s.Booster.Power < 100 || s.Cap < Carries)) return s.Booster.Power < 100 ? WaterLack.Booster : WaterLack.PressureBefore;
        }
        return WaterLack.PipeFull;
    }
    /// <summary>Diese Leitung und alle, aus denen über Druckstationen und Aufbereitungen Wasser in sie fließen kann.</summary>
    static HashSet<PipeNet> Before(WaterGrid g, PipeNet net)
    {
        var all = new HashSet<PipeNet> { net };
        for (bool again = true; again;) { again = false; foreach (var s in g.Lifts) if (all.Contains(s.Booster.Out.Net)) again |= all.Add(s.Booster.In.Net); }
        return all;
    }
    /// <summary>Vor dieser Druckstation ist keine Pumpe. Nach einem Umbau erst bekannt, wenn neu gerechnet ist.</summary>
    public bool NoPumpBefore(Booster b) => !_waterDirty && _water.Exists(g => g.Lifts.Exists(s => s.Booster == b) && !g.Fed.Contains(b.In.Net));
    /// <summary>Sie steht falsch herum: Wasser gibt es nur an ihrem Auslass, und an ihrem Einlass wartet ein Kraftwerk darauf. Wartet dort niemand, fehlt ihr wohl nur noch die Pumpe.</summary>
    public bool Reversed(Booster b) => !_waterDirty && _water.Exists(g => g.Lifts.Find(s => s.Booster == b) is { } s && DryBehind(g, s) is { } dry && g.Taps.Exists(t => dry.Contains(t.Plant.Ports[0].Net)));
    /// <summary>Die Leitungen ohne Pumpe, die Wasser bekämen, stünde diese Druckstation andersherum. Null, wenn das nichts brächte.</summary>
    static HashSet<PipeNet>? DryBehind(WaterGrid g, Lift s)
    {
        if (s.Cleans || g.Fed.Contains(s.Booster.In.Net) || !g.Fed.Contains(s.Booster.Out.Net)) return null;
        var dry = new HashSet<PipeNet> { s.Booster.In.Net };
        for (bool again = true; again;)
        {
            again = false;
            foreach (var o in g.Lifts) if (o != s && (dry.Contains(o.Booster.In.Net) || !o.Cleans && dry.Contains(o.Booster.Out.Net))) foreach (var net in new[] { o.Booster.In.Net, o.Booster.Out.Net }) again |= !g.Fed.Contains(net) && dry.Add(net);
        }
        return dry;
    }
    /// <summary>An dieser Leitung oder hinter ihren Druckstationen fehlt einem Kraftwerk Wasser. Wem es nur für mehr Leistung fehlte, die gerade niemand braucht, der zählt nicht.</summary>
    public bool WaterShort(PipeNet net)
    {
        if (_waterDirty || _water.Find(g => g.Nets.Contains(net)) is not { } g) return false;
        var far = new HashSet<PipeNet> { net };
        for (bool again = true; again;) { again = false; foreach (var s in g.Lifts) if (far.Contains(s.Booster.In.Net)) again |= far.Add(s.Booster.Out.Net); }
        return g.Taps.Exists(t => t.Short && t.Plant.Limit is PlantLimit.LittleWater or PlantLimit.NoWater && far.Contains(t.Plant.Ports[0].Net));
    }
    /// <summary>Der Auslass zeigt ins Wasser, dort liegt nie ein Rohr.</summary>
    public bool OutletInWater(EntityKind kind, int x, int y, Dir dir) => OilRules.PortsAt(kind, x, y, dir)[0] is var p && TerrainAt(p.X + p.Side.Dx(), p.Y + p.Side.Dy()) == Terrain.Water;
    /// <summary>Hängt an genau diesem Anschluss etwas?</summary>
    public bool Hangs(Port p) { foreach (var n in Beside(p)) if (n != p.Twin) return true; return false; }

    /// <summary>Nach einem Umbau: wer wo Wasser braucht, und wie weit es bis dorthin ist.</summary>
    void FindWaterWays()
    {
        _waterDirty = false; _water.Clear();
        foreach (var p in _waterPumps) p.Asked = 0;
        var of = new Dictionary<PipeNet, WaterGrid>();
        WaterGrid Of(PipeNet net)
        {
            if (of.TryGetValue(net, out var known)) return known;
            var g = of[net] = new WaterGrid(); _water.Add(g); g.Nets.Add(net); return g;
        }
        foreach (var p in _plants) if (p.NeedsWater) Of(p.Ports[0].Net);
        foreach (var b in _boosters)
        {
            if (b.Dead) { b.Allowed = 0; continue; }
            var (one, two) = (Of(b.In.Net), Of(b.Out.Net));
            if (one == two) continue;
            foreach (var net in two.Nets) { of[net] = one; one.Nets.Add(net); }
            _water.Remove(two);
        }
        foreach (var g in _water)
        {
            var nodes = g.Nets.SelectMany(n => n.Nodes).ToList(); int count = nodes.Count;
            for (int i = 0; i < count; i++) nodes[i].Nr = i;
            var beside = nodes.Select(o => Beside(o).Select(x => x.Nr).Distinct().ToList()).ToArray();
            (g.Inlet, g.Cleaner) = (new Lift?[count], new Lift?[count]);
            foreach (var b in _boosters)
            {
                if (b.Dead || of[b.In.Net] != g) continue;
                var s = new Lift(b, b.In.Nr, b.Out.Nr, beside[b.In.Nr].Count); g.Lifts.Add(s); (b.Cleans ? g.Cleaner : g.Inlet)[s.In] = s; beside[s.In].Add(s.Out); beside[s.Out].Add(s.In);
            }
            bool IsPipe(int i) => nodes[i].Room == PipeRules.Room && nodes[i] is not Port; // nur Rohre bremsen, Anschlüsse untereinander nicht
            g.Beside = [.. beside.Select(to => to.ToArray())];
            g.Back = [.. g.Beside.Select((to, i) => to.Select(x => Array.IndexOf(g.Beside[x], i)).ToArray())];
            g.Most = [.. g.Beside.Select((to, i) => to.Select(x => IsPipe(i) || IsPipe(x) ? Carries : Endless).ToArray())];
            g.Flow = [.. g.Beside.Select(to => new long[to.Length])];
            (g.From, g.Via, g.Way, g.Mark, g.Kids, g.Order, g.Rate) = (new int[count], new int[count], new int[count], new int[count], new int[count], new int[count], new long[count]);
            foreach (var s in g.Lifts) (g.Most[s.In][s.Way], g.Most[s.Out][g.Back[s.In][s.Way]]) = (Carries, 0);
            foreach (var p in _waterPumps) if (of.GetValueOrDefault(p.Ports[0].Net) == g) { g.Pumps.Add((p.Ports[0].Nr, p)); g.Fed.Add(p.Ports[0].Net); }
            foreach (var p in _plants) if (p.NeedsWater && of[p.Ports[0].Net] == g) g.Taps.Add(new(p, p.Ports[0].Nr));
            for (bool again = true; again;) { again = false; foreach (var s in g.Lifts) if (g.Fed.Contains(s.Booster.In.Net)) again |= g.Fed.Add(s.Booster.Out.Net); }
            g.Left = new long[g.Pumps.Count]; Array.Fill(g.Left, 1);
            Search(g);
            foreach (var t in g.Taps) t.Cells = CellsTo(g, t.Node);
            foreach (var s in g.Lifts) s.Cells = CellsTo(g, s.In);
        }
    }
    /// <summary>In diese Leitungen gibt eine Pumpe, auch über Druckstationen und Aufbereitungen hinweg. Wie viel ankommt, steht hier nicht.</summary>
    HashSet<PipeNet> Fed()
    {
        var fed = _waterPumps.Select(p => p.Ports[0].Net).ToHashSet();
        for (bool again = fed.Count > 0; again;) { again = false; foreach (var b in _boosters) if (!b.Dead && fed.Contains(b.In.Net)) again |= fed.Add(b.Out.Net); }
        return fed;
    }

    /// <summary>So viele Rohre liegen nach der letzten Suche davor. Der Anschluss selbst zählt nicht.</summary>
    static int CellsTo(WaterGrid g, int node) => g.Way[node] < 0 ? -1 : Math.Max(0, g.Way[node] - 1);

    /// <summary>
    /// Von allen Pumpen, die noch etwas haben, gleichzeitig los: Zu jedem Stück der kürzeste Weg, auf dem noch Platz ist. So weit der Druck reicht.
    /// Hinter jeder Druckstation beginnt der Weg von vorn. Wo er dadurch kürzer wird, geht es ab da über sie, außer für die Rohre, durch die sie selbst ihr Wasser holt.
    /// </summary>
    /// <param name="wide">als wären alle Rohre leer, und als schöben die Druckstationen noch nichts</param>
    static void Search(WaterGrid g, bool wide = false)
    {
        Array.Fill(g.Way, -1); foreach (var s in g.Lifts) s.Turned = false;
        if (g.Lifts.Count > 0) Array.Clear(g.Mark);
        for (int i = 0; i < g.Pumps.Count; i++) if (g.Left[i] > 0) Go(g.Pumps[i].Node, -1, -1, 0);
        Spread(-1);
        for (int wave = 1; g.Waves.TryDequeue(out var s); wave++)
        {
            if (!wide && g.Flow[s.In][s.Way] >= Cap(s)) { s.Turned = false; continue; } // findet sich noch ein kürzerer Weg zu ihr, schafft sie mehr
            for (int at = s.In; at >= 0; at = g.From[at]) g.Mark[at] = wave;
            if (g.Mark[s.Out] == wave || g.Way[s.Out] == 0) continue;
            Go(s.Out, s.In, s.Way, 0); Spread(wave);
        }
        // Wer hinten liegt, kommt zuerst: So lässt sich vom Kraftwerk zur Pumpe zusammenzählen
        g.Found = 0; Array.Clear(g.Kids);
        for (int i = 0; i < g.Way.Length; i++) if (g.Way[i] >= 0 && g.From[i] >= 0) g.Kids[g.From[i]]++;
        for (int i = 0; i < g.Way.Length; i++) if (g.Way[i] >= 0 && g.Kids[i] == 0) g.Order[g.Found++] = i;
        for (int i = 0; i < g.Found; i++) if (g.From[g.Order[i]] is >= 0 and var from && --g.Kids[from] == 0) g.Order[g.Found++] = from;
        if (!wide) foreach (var s in g.Lifts) if (g.Way[s.In] >= 0) s.Cap = Cap(s);

        long Cap(Lift s) => g.Most[s.In][s.Way] / 100 * WaterRules.PercentAfter(CellsTo(g, s.In));
        void Go(int at, int from, int via, int way)
        {
            (g.Way[at], g.From[at], g.Via[at]) = (way, from, via); g.Next.Enqueue(at);
            if (g.Inlet[at] is { Turned: false } s) { s.Turned = true; g.Waves.Enqueue(s); }
        }
        void Spread(int wave)
        {
            while (g.Next.TryDequeue(out int at))
            {
                int way = g.Way[at] + 1, through = g.Inlet[at]?.Way ?? -1;
                if (WaterRules.PercentAfter(way - 1) == 0) continue;
                for (int k = 0; k < g.Beside[at].Length; k++)
                {
                    int next = g.Beside[at][k];
                    if (k == through || g.Way[next] >= 0 && g.Way[next] <= way || g.Mark[next] == wave) continue;
                    if (!(wide && (g.Most[at][k] == Carries || g.Cleaner[at]?.Way == k)) && g.Flow[at][k] >= g.Most[at][k]) continue;
                    Go(next, at, k, way);
                }
            }
        }
    }

    /// <summary>
    /// Teilt aus, was die Pumpen geben (steht in Left). Alle holen gleichzeitig, jeder nach seinem Bedarf, von der nächsten Pumpe, die noch
    /// etwas hat, und auf dem kürzesten Weg mit Platz. Ist eine Pumpe erschöpft oder ein Rohr voll, holt man den Rest von der nächsten oder auf einem Umweg.
    /// Fließt dabei durch ein Rohr etwas in die Gegenrichtung, hebt es sich auf: In Wahrheit nimmt dann der eine von hier und der andere von dort.
    /// Wer wenig braucht, ist früher satt, und was er nicht nimmt, bleibt den anderen. Über einen langen Weg kommt höchstens der Teil, den der Druck zulässt,
    /// zu einem Kraftwerk von seinem Bedarf und zu einer Druckstation von dem, was sie schaffen könnte. Hinter ihr ist der Druck wieder voll.
    /// Zuerst bekommt jeder, was er gerade braucht, danach noch so viel, wie er bei voller Leistung bräuchte.
    /// </summary>
    static void Deal(WaterGrid g)
    {
        foreach (var t in g.Taps) (t.Got, t.Reach, t.Far) = (0, t.Want * Drops, t.Cells);
        foreach (var s in g.Lifts) s.Far = s.Cells;
        foreach (var flow in g.Flow) Array.Clear(flow);
        bool changed = true; int rounds = 1_000; // so oft kommt es nie vor, aber hängen darf das Spiel hier auf keinen Fall
        for (int turn = 0; turn < 2; turn++)
            while (rounds-- > 0)
            {
                if (changed) Search(g);
                changed = false; long step = long.MaxValue;
                long Open(Tap t) => Math.Min(t.Reach, (turn == 0 ? t.Claim : t.Want) * Drops - t.Got);
                Array.Clear(g.Rate);
                foreach (var t in g.Taps)
                {
                    if (g.Way[t.Node] < 0 || Open(t) < t.Want) continue;
                    int way = CellsTo(g, t.Node);
                    t.Reach = Math.Min(t.Reach, t.Want * Drops / 100 * WaterRules.PercentAfter(way)); t.Far = Math.Max(t.Far, way);
                    if (Open(t) < t.Want) continue;
                    g.Rate[t.Node] += t.Want; step = Math.Min(step, Open(t) / t.Want);
                }
                if (step == long.MaxValue) break; // alle satt, oder es kommt niemand mehr an etwas heran
                for (int i = 0; i < g.Found; i++)
                {
                    int at = g.Order[i], from = g.From[at], via = g.Via[at]; long rate = g.Rate[at];
                    if (rate == 0 || from < 0) continue;
                    g.Rate[from] += rate; step = Math.Min(step, (Limit(from, via) - g.Flow[from][via]) / rate);
                }
                for (int i = 0; i < g.Pumps.Count; i++) if (g.Left[i] > 0 && g.Rate[g.Pumps[i].Node] is > 0 and var rate) step = Math.Min(step, g.Left[i] / rate);
                foreach (var t in g.Taps) if (g.Way[t.Node] >= 0 && Open(t) >= t.Want) { t.Got += step * t.Want; t.Reach -= step * t.Want; }
                // Reicht es nicht mehr für einen Schritt von allen, ist es voll oder leer
                for (int i = 0; i < g.Found; i++)
                {
                    int at = g.Order[i], from = g.From[at], via = g.Via[at]; long rate = g.Rate[at];
                    if (rate == 0 || from < 0) continue;
                    long flow = g.Flow[from][via] + step * rate, limit = Limit(from, via); if (limit - flow < rate) { flow = limit; changed = true; }
                    g.Flow[from][via] = flow; g.Flow[at][g.Back[from][via]] = -flow;
                    if (g.Inlet[from] is { } s && s.Way == via) s.Far = Math.Max(s.Far, CellsTo(g, from));
                }
                for (int i = 0; i < g.Pumps.Count; i++) if (g.Left[i] > 0 && g.Rate[g.Pumps[i].Node] is > 0 and var rate && (g.Left[i] -= step * rate) < rate) { g.Left[i] = 0; changed = true; }
            }
        long Limit(int from, int via) => g.Inlet[from] is { } s && s.Way == via ? s.Cap : g.Most[from][via];
    }

    /// <summary>
    /// Teilt alle zwei Sekunden ein, was die Pumpen schaffen. Was in den Rohren steht, zählt nicht mit: Sonst ginge das Licht jedes Mal kurz an, sobald sich
    /// etwas angesammelt hat. Kommt nach der Verteilung des Stroms dran, dann stimmt es auch im ersten Schritt nach dem Laden.
    /// </summary>
    void StepWater()
    {
        if (Tick % WaterRules.Hold != 0) return;
        if (_waterDirty) FindWaterWays();
        if (Tick % WaterRules.KeepTicks == 0) foreach (var p in _plants) (p.Before, p.Lately) = (p.Lately, 0);
        ShareWater(steady: false);
    }

    /// <summary>Für die Rechnung beim Weggehen: was die Pumpen auf Dauer schaffen, nicht was gerade fließt.</summary>
    internal void SettleWater() { FindWaterWays(); ShareWater(steady: true); }

    void ShareWater(bool steady)
    {
        long Gives(Entity e, int most, int now) => Drops * (!steady ? now : e.Feeder != null ? most : most * WaterRules.IdlePercent / 100);
        static int Grams(long drops) => (int)((drops + Drops - 1) / Drops);
        foreach (var g in _water)
        {
            for (int i = 0; i < g.Pumps.Count; i++) { var p = g.Pumps[i].Pump; g.Left[i] = Gives(p, p.Most, p.Now); p.Asked = Grams(g.Left[i]); }
            foreach (var s in g.Lifts) g.Most[s.In][s.Way] = Gives(s.Booster, s.Booster.Most, s.Booster.Now);
            foreach (var t in g.Taps) { t.Want = ThirstOf(t.Plant.Kind); t.Claim = steady && Idle(t.Plant) ? 0 : Math.Min(t.Want, Kept(t.Plant)); } // beim Weggehen zählt die letzte Minute nicht mehr
            Deal(g);
            for (int i = 0; i < g.Pumps.Count; i++) g.Pumps[i].Pump.Asked -= (int)(g.Left[i] / Drops);
            foreach (var s in g.Lifts) s.Booster.Allowed = Grams(g.Flow[s.In][s.Way]);
            foreach (var t in g.Taps)
            {
                var p = t.Plant; long most = (t.Got + Drops / 10) / Drops;
                int full = MaxKwOf(p.Kind), kw = most >= t.Want ? full : (int)(most * WaterRules.PerGram) / WaterRules.KwStep * WaterRules.KwStep;
                if (!steady && p.WaterKw > 0 && kw > p.WaterKw && kw < full && kw < p.WaterKw + p.WaterKw / 20) continue; // winzige Schritte nach oben lohnen nicht, sonst ginge es dauernd hin und her
                if (kw != p.WaterKw) { p.WaterKw = kw; _gridDirty = true; }
            }
        }
    }

    /// <summary>Ohne Kohle oder ohne jeden Abnehmer steht es still. Dann bekommt es nur, was die anderen an der Leitung nicht brauchen.</summary>
    static bool Idle(Plant p) => BurntKw(p) == 0 && (!p.HasUse || p.Stock == 0 && p.AvailableKw == 0);

    /// <summary>So viel verfeuert es in diesem Tick, samt dem, was es verkauft.</summary>
    static int BurntKw(Plant p) => p.LoadKw + (p.Selling ? p.OutletKw : 0);

    /// <summary>
    /// Das meiste, was es in der letzten Minute wollte. Mit wenig Kohle geht ein Kraftwerk ständig rauf und runter.
    /// Gäbe es sein Wasser jedes Mal ab, ginge bei den Nachbarn das Licht an und aus.
    /// </summary>
    long Kept(Plant p)
    {
        p.Lately = Math.Max(p.Lately, (int)ClaimOf(p));
        return Math.Max(p.Before, p.Lately);
    }

    /// <summary>
    /// So viel Wasser will es: alles, wenn es gern mehr liefern würde, sonst etwas mehr als jetzt. Für das, was es nur billig verkauft, soll niemand anderem Wasser fehlen.
    /// Das Mehr muss auch nach dem Abrunden über den 85 Prozent liegen, ab denen es wieder alles will. Sonst ginge es alle zwei Sekunden hin und her.
    /// </summary>
    long ClaimOf(Plant p)
    {
        if (Idle(p)) return 0;
        int all = ThirstOf(p.Kind), per = WaterRules.PerGram;
        if (p.Limit is not (PlantLimit.CityFull or PlantLimit.Enough or PlantLimit.NoCity or PlantLimit.NoCable or PlantLimit.LittleCoal or PlantLimit.CableFull or PlantLimit.Remainder or PlantLimit.Filling) || p.LoadKw > 0 && p.LoadKw * 100L >= p.WaterKw * 85L) return all;
        return Math.Max(WaterRules.LeastGrams, (p.LoadKw * 5L / 4 + WaterRules.KwStep + per - 1) / per);
    }

    /// <summary>Nach dem Strom: Erst gibt jede Pumpe und jede Druckstation ihren Teil, dann füllen die Pumpen nach.</summary>
    void PumpWater()
    {
        foreach (var p in _waterPumps) p.Step(first: true);
        foreach (var b in _boosters) b.Step(this);
        foreach (var p in _waterPumps) { p.Step(first: false); p.Meter.Add(p.Grams, Tick); }
    }

    /// <summary>Was das Kraftwerk in diesem Tick verbraucht, geht aus der Leitung.</summary>
    void DrinkWater()
    {
        foreach (var p in _plants)
        {
            if (p.Ports.Length == 0) continue;
            p.Thirst += BurntKw(p);
            int per = WaterRules.PerGram; long grams = p.Thirst / per; p.Thirst %= per;
            p.Ports[0].Net.Take(grams = Math.Min(grams, p.Ports[0].Net.Grams)); WaterDrunk += grams;
        }
    }

    internal sealed record WaterData(int[][] Pumps, int[][] Boosters);
    WaterData? SaveWater() => _waterPumps.Count + _boosters.Count == 0 ? null : new(
        _waterPumps.Select(p => new[] { (int)p.Kind, p.X, p.Y, (int)p.Dir, p.Power, p.Asked }).ToArray(), _boosters.Select(b => new[] { b.X, b.Y, (int)b.Dir, b.Power, b.Allowed, (int)b.Kind }).ToArray());
    void LoadWater(WaterData? d)
    {
        if (d == null) return;
        foreach (var p in d.Pumps) Add(new WaterPump(p[1], p[2], (Dir)p[3], (EntityKind)p[0]) { Power = Math.Clamp(p[4], 0, 100), Asked = Math.Clamp(p[5], 0, WaterRules.ShoreGrams) });
        foreach (var b in d.Boosters) Add(new Booster(b[0], b[1], (Dir)b[2], (EntityKind)b[5]) { Power = Math.Clamp(b[3], 0, 100), Allowed = Math.Clamp(b[4], 0, WaterRules.PipeGrams) });
    }
}
