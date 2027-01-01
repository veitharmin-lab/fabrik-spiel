namespace Fabrik.Sim;

// Wasser für Kohlekraftwerke, ENTWURF, siehe docs/wasser.md. Es fließt durch dieselben Rohre wie Öl. Eine Uferpumpe steht halb im Fluss oder See,
// eine Grundwasserpumpe überall, auch mehrere hintereinander. Ohne Strom schaffen beide ein Viertel, deshalb kommt jede Anlage von selbst wieder hoch.
// Pumpen bekommen ihren Strom vor der übrigen Fabrik (FeedFactory), sonst bliebe eine große Anlage nach einem Ausfall im Anfahren stecken.
// Anders als Öl reicht ein Rohr hier nicht beliebig weit: Jedes Kraftwerk holt sein Wasser auf dem kürzesten Weg von der nächsten Pumpe und den Rest von der
// nächstweiteren. Hinter 60 Feldern lässt der Druck nach, und ein Rohr trägt höchstens so viel wie eine Uferpumpe. Eine Druckstation fängt wieder bei voll an.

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

/// <summary>Warum an einem Kraftwerk oder einer Druckstation zu wenig Wasser ankommt.</summary>
public enum WaterLack : byte
{
    None,
    NoPump,         // in dieser Leitung ist keine Pumpe
    Pumps,          // alle Pumpen davor geben, was sie können
    PipeFull,       // die Pumpen könnten mehr, aber es passt nicht durch das Rohr
    Pressure,       // zu weit weg
    Booster,        // der Druckstation davor fehlt Strom
    PressureBefore, // schon bis zur Druckstation ist es zu weit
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
    /// <summary>So viel Gramm je Tick holt man gerade von dieser Pumpe. Stehen mehrere an einer Leitung, füllt jede zuerst ihren Teil nach, dann irgendeine den Rest.</summary>
    internal int Asked;
    internal void Step(bool first) => Grams = (first ? 0 : Grams) + (int)Ports[0].Net.Put(Fluid.Water, first ? Math.Min(Asked, Now) : Now - Grams);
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

    /// <summary>Hier wird Wasser gebraucht, von einem Kraftwerk oder von einer Druckstation für alles dahinter. Mengen in Gramm je Tick.</summary>
    sealed class Tap(Port at)
    {
        public readonly Port At = at; public Plant? Plant; public Booster? Booster;
        /// <summary>Voller Bedarf, und was davon gerade gebraucht wird.</summary>
        public long Want, Claim;
        /// <summary>Weg von der nächsten Pumpe in Feldern, -1 = keine in Reichweite. Und der längste, über den es etwas holte.</summary>
        public int Cells = -1, Far;
        /// <summary>Nur beim Austeilen, in Tropfen: bekommen, und was der Druck noch zulässt.</summary>
        public long Got, Reach;
        public bool Short => Got + Drops < Want * Drops;
        /// <summary>Es käme mehr, wäre der Weg nicht so weit.</summary>
        public bool TooFar => Short && Reach < Want;
    }

    /// <summary>Hier kommt Wasser in die Leitung: aus einer Pumpe oder aus einer Druckstation, für die davor in Front geholt wird.</summary>
    sealed record Spring(int Node, WaterPump? Pump, Booster? Booster, Tap? Front)
    {
        /// <summary>Eine Druckstation ohne Pumpe davor hat nichts.</summary>
        public bool Dry => Front is { Cells: < 0 };
    }

    /// <summary>Eine Leitung mit Wasser, in der jemand etwas braucht. Alle Stücke darin haben Nummern, so geht das Suchen schnell.</summary>
    sealed class WaterNet(PipeNet net)
    {
        public readonly PipeNet Net = net;
        public readonly List<Tap> Taps = new();
        public readonly List<Spring> Springs = new();
        /// <summary>Die Nachbarn jedes Stücks, und der wievielte Nachbar man selbst bei ihnen ist.</summary>
        public int[][] Beside = [], Back = [];
        /// <summary>In welche Richtungen ein Rohr dazwischen ist. Nur das bremst, Anschlüsse untereinander nicht.</summary>
        public bool[][] Narrow = [];
        /// <summary>Beim Austeilen, in Tropfen: was jede Pumpe noch hat, und was von jedem Stück zu jedem Nachbarn fließt. Dort steht dasselbe mit Minus, denn Hin und Her hebt sich auf.</summary>
        public long[] Left = []; public long[][] Flow = [];
        // Zettel für die Suche: woher man zu einem Stück kommt (und der wievielte Nachbar man dort ist), wie weit, in welcher Reihenfolge
        public int[] From = [], Via = [], Way = [], Order = []; public long[] Rate = []; public int Found;
    }
    /// <summary>So viele Tropfen hat ein Gramm, damit beim Teilen nichts verloren geht.</summary>
    const long Drops = 1_000_000;
    const long Carries = WaterRules.PipeGrams * Drops;
    readonly List<WaterNet> _water = new();
    bool _waterDirty = true;
    /// <summary>Verbrauchte Gramm seit dem Laden. Nur für Prüfungen.</summary>
    internal long WaterDrunk;

    /// <summary>Gramm je Tick, die dieses Kraftwerk bei voller Leistung braucht. Ein Upgrade ändert daran nichts, sonst fehlte danach überall Wasser.</summary>
    public static int ThirstOf(EntityKind plant) => PlantSpec.Of(plant).BaseKw / WaterRules.PerGram;
    /// <summary>So viel trinkt es gerade, in Gramm je Sekunde.</summary>
    public double ThirstPerSecond(Plant p) => p.NeedsWater ? (double)BurntKw(p) * TicksPerSecond / PerGramOf(p) : 0;
    /// <summary>Weg von der nächsten Pumpe oder Druckstation bis hierher in Feldern. Fehlt Druck, der Weg, auf dem er fehlt. Null ohne Pumpe in Reichweite, oder solange noch gerechnet wird.</summary>
    public int? WaterWay(Entity e) => TapOf(e) is var (_, t) && t.Cells >= 0 ? t.TooFar ? t.Far : t.Cells : null;
    (WaterNet Net, Tap Tap)? TapOf(Entity e)
    {
        if (!_waterDirty) foreach (var n in _water) foreach (var t in n.Taps) if (((Entity?)t.Plant ?? t.Booster) == e) return (n, t);
        return null;
    }
    /// <summary>Warum bei diesem Kraftwerk oder dieser Druckstation nicht alles ankommt, was sie brauchen könnte.</summary>
    public WaterLack WaterLackOf(Entity e)
    {
        if (TapOf(e) is not var (net, t) || !t.Short) return WaterLack.None;
        if (net.Springs.TrueForAll(s => s.Dry)) return WaterLack.NoPump;
        if (t.Cells < 0 || t.TooFar) return WaterLack.Pressure;
        Search(net, ignoreFull: true);
        if (net.Way[t.At.Nr] >= 0) return WaterLack.PipeFull; // irgendwo ist noch etwas übrig
        if (net.Springs.Find(s => s is { Booster: not null, Dry: false }) is not { Booster: { } b }) return WaterLack.Pumps;
        if (b.Power < 100 && b.Allowed >= b.Now) return WaterLack.Booster;
        return WaterLackOf(b) switch { WaterLack.Pressure => WaterLack.PressureBefore, WaterLack.None => WaterLack.Pumps, var before => before };
    }
    /// <summary>Vor dieser Druckstation ist keine Pumpe. Nach einem Umbau erst bekannt, wenn neu gerechnet ist.</summary>
    public bool NoPumpBefore(Booster b) => TapOf(b) is var (net, _) && net.Springs.TrueForAll(s => s.Dry);
    /// <summary>Irgendwer an dieser Leitung bekommt nicht alles, was er brauchen könnte.</summary>
    public bool WaterShort(PipeNet net) => !_waterDirty && _water.Find(n => n.Net == net) is { } known && known.Taps.Exists(t => t.Short);
    /// <summary>Der Auslass zeigt ins Wasser, dort liegt nie ein Rohr.</summary>
    public bool OutletInWater(EntityKind kind, int x, int y, Dir dir) => OilRules.PortsAt(kind, x, y, dir)[0] is var p && TerrainAt(p.X + p.Side.Dx(), p.Y + p.Side.Dy()) == Terrain.Water;
    /// <summary>Hängt an genau diesem Anschluss etwas?</summary>
    public bool Hangs(Port p) { foreach (var n in Beside(p)) if (n != p.Twin) return true; return false; }
    /// <summary>Energie in kW mal Tick aus einem Gramm.</summary>
    int PerGramOf(Plant p) => MaxKwOf(p.Kind) / ThirstOf(p.Kind);

    /// <summary>Nach einem Umbau: wer wo Wasser braucht, und wie weit es bis dorthin ist.</summary>
    void FindWaterWays()
    {
        _waterDirty = false; _water.Clear();
        WaterNet Of(Port p)
        {
            if (_water.Find(n => n.Net == p.Net) is { } known) return known;
            var net = new WaterNet(p.Net); _water.Add(net); return net;
        }
        foreach (var p in _plants) if (p.NeedsWater) Of(p.Ports[0]).Taps.Add(new Tap(p.Ports[0]) { Plant = p, Want = ThirstOf(p.Kind) });
        foreach (var b in _boosters) if (!b.Idle) Of(b.In).Taps.Add(new Tap(b.In) { Booster = b });
        foreach (var n in _water)
        {
            var nodes = n.Net.Nodes; int count = nodes.Count;
            for (int i = 0; i < count; i++) nodes[i].Nr = i;
            n.Beside = [.. nodes.Select(o => Beside(o).Select(x => x.Nr).ToArray())];
            bool IsPipe(int i) => nodes[i].Room == PipeRules.Room && nodes[i] is not Port;
            n.Back = [.. n.Beside.Select((to, i) => to.Select(x => Array.IndexOf(n.Beside[x], i)).ToArray())];
            n.Narrow = [.. n.Beside.Select((to, i) => to.Select(x => IsPipe(i) || IsPipe(x)).ToArray())];
            n.Flow = [.. n.Beside.Select(to => new long[to.Length])];
            (n.From, n.Via, n.Way, n.Order, n.Rate) = (new int[count], new int[count], new int[count], new int[count], new long[count]);
            foreach (var b in _boosters) if (!b.Idle && b.Out.Net == n.Net) n.Springs.Add(new(b.Out.Nr, null, b, TapOf(b)!.Value.Tap));
            foreach (var p in _waterPumps) if (p.Ports[0].Net == n.Net) n.Springs.Add(new(p.Ports[0].Nr, p, null, null));
            n.Left = new long[n.Springs.Count];
        }
        // Eine Druckstation gibt erst etwas, wenn vor ihr eine Pumpe steht, und will, was dahinter gebraucht wird. Beides steht erst fest, wenn die Leitung davor oder dahinter gerechnet ist
        for (bool again = true; again;)
        {
            again = false;
            foreach (var n in _water)
            {
                for (int i = 0; i < n.Springs.Count; i++) n.Left[i] = n.Springs[i].Dry ? 0 : 1;
                Search(n, ignoreFull: true);
                foreach (var t in n.Taps)
                {
                    int cells = n.Way[t.At.Nr] < 0 ? -1 : Math.Max(0, n.Way[t.At.Nr] - 1); // der Anschluss selbst zählt nicht
                    if (cells >= 0 && t.Cells < 0) again = true;
                    t.Cells = cells;
                }
            }
        }
        for (int round = 0; round < Math.Min(_boosters.Count, 40); round++)
            foreach (var n in _water) foreach (var t in n.Taps) if (t.Booster is { } b) t.Want = Math.Min(WaterRules.PipeGrams, _water.Find(o => o.Net == b.Out.Net)?.Taps.Sum(o => o.Want) ?? 0);
    }

    /// <summary>Von allen Pumpen, die noch etwas haben, gleichzeitig los: Zu jedem Stück der kürzeste Weg, auf dem noch Platz ist. So weit der Druck reicht.</summary>
    static void Search(WaterNet n, bool ignoreFull = false)
    {
        Array.Fill(n.Way, -1); int last = 0;
        for (int i = 0; i < n.Springs.Count; i++) if (n.Left[i] > 0) { int at = n.Springs[i].Node; n.Way[at] = 0; n.From[at] = -1; n.Order[last++] = at; }
        for (int i = 0; i < last; i++)
        {
            int at = n.Order[i], way = n.Way[at] + 1;
            if (WaterRules.PercentAfter(way - 1) == 0) break;
            for (int k = 0; k < n.Beside[at].Length; k++)
            {
                int next = n.Beside[at][k];
                if (n.Way[next] >= 0 || !ignoreFull && n.Narrow[at][k] && n.Flow[at][k] >= Carries) continue;
                (n.Way[next], n.From[next], n.Via[next]) = (way, at, k); n.Order[last++] = next;
            }
        }
        n.Found = last;
    }

    /// <summary>
    /// Teilt aus, was die Pumpen einer Leitung geben (steht in Left). Alle holen gleichzeitig, jeder nach seinem Bedarf, von der nächsten Pumpe, die noch
    /// etwas hat, und auf dem kürzesten Weg mit Platz. Ist eine Pumpe erschöpft oder ein Rohr voll, holt man den Rest von der nächsten oder auf einem Umweg.
    /// Fließt dabei durch ein Rohr etwas in die Gegenrichtung, hebt es sich auf: In Wahrheit nimmt dann der eine von hier und der andere von dort.
    /// Wer wenig braucht, ist früher satt, und was er nicht nimmt, bleibt den anderen. Über einen langen Weg kommt höchstens der Teil, den der Druck zulässt.
    /// </summary>
    /// <param name="rest">danach bekommt jeder noch so viel, wie er bei voller Leistung bräuchte</param>
    static void Deal(WaterNet n, bool rest)
    {
        foreach (var t in n.Taps) (t.Got, t.Reach, t.Far) = (0, t.Want * Drops, t.Cells);
        foreach (var flow in n.Flow) Array.Clear(flow);
        bool changed = true; int most = 1_000; // so oft kommt es nie vor, aber hängen darf das Spiel hier auf keinen Fall
        for (int turn = 0; turn < (rest ? 2 : 1); turn++)
            while (most-- > 0)
            {
                if (changed) Search(n);
                changed = false; long step = long.MaxValue;
                long Open(Tap t) => Math.Min(t.Reach, (turn == 0 ? t.Claim : t.Want) * Drops - t.Got);
                for (int i = 0; i < n.Found; i++) n.Rate[n.Order[i]] = 0;
                foreach (var t in n.Taps)
                {
                    int way = n.Way[t.At.Nr] - 1;
                    if (way < -1 || t.Want == 0 || Open(t) < t.Want) continue;
                    t.Reach = Math.Min(t.Reach, t.Want * Drops / 100 * WaterRules.PercentAfter(way)); t.Far = Math.Max(t.Far, way);
                    if (Open(t) < t.Want) continue;
                    n.Rate[t.At.Nr] += t.Want; step = Math.Min(step, Open(t) / t.Want);
                }
                if (step == long.MaxValue) break; // alle satt, oder es kommt niemand mehr an etwas heran
                for (int i = n.Found - 1; i >= 0; i--)
                {
                    int at = n.Order[i]; long rate = n.Rate[at];
                    if (rate == 0) continue;
                    if (n.From[at] is >= 0 and var from) { n.Rate[from] += rate; if (n.Narrow[from][n.Via[at]]) step = Math.Min(step, (Carries - n.Flow[from][n.Via[at]]) / rate); }
                }
                for (int i = 0; i < n.Springs.Count; i++) if (n.Left[i] > 0 && n.Rate[n.Springs[i].Node] is > 0 and var rate) step = Math.Min(step, n.Left[i] / rate);
                foreach (var t in n.Taps) if (n.Way[t.At.Nr] >= 0 && Open(t) >= t.Want && t.Want > 0) { t.Got += step * t.Want; t.Reach -= step * t.Want; }
                // Reicht es nicht mehr für einen Schritt von allen, ist es voll oder leer
                for (int i = 0; i < n.Found; i++)
                {
                    int at = n.Order[i], from = n.From[at], via = n.Via[at]; long rate = n.Rate[at];
                    if (rate == 0 || from < 0) continue;
                    long flow = n.Flow[from][via] + step * rate; if (n.Narrow[from][via] && Carries - flow < rate) { flow = Carries; changed = true; }
                    n.Flow[from][via] = flow; n.Flow[at][n.Back[from][via]] = -flow;
                }
                for (int i = 0; i < n.Springs.Count; i++) if (n.Left[i] > 0 && n.Rate[n.Springs[i].Node] is > 0 and var rate && (n.Left[i] -= step * rate) < rate) { n.Left[i] = 0; changed = true; }
            }
    }

    /// <summary>
    /// Teilt alle zwei Sekunden ein, was die Pumpen schaffen. Was in den Rohren steht, zählt nicht mit: Sonst ginge das Licht jedes Mal kurz an, sobald sich
    /// etwas angesammelt hat. Kommt nach der Verteilung des Stroms dran, dann stimmt es auch im ersten Schritt nach dem Laden.
    /// </summary>
    void StepWater()
    {
        if (Tick % WaterRules.Hold != 0) return;
        if (_waterDirty) FindWaterWays();
        ShareWater(steady: false);
    }

    /// <summary>Für die Rechnung beim Weggehen: was die Pumpen auf Dauer schaffen, nicht was gerade fließt.</summary>
    void SettleWater()
    {
        FindWaterWays();
        foreach (var b in _boosters) b.Allowed = 0;
        for (int round = 0; round <= Math.Min(_boosters.Count, 40); round++) ShareWater(steady: true);
    }

    void ShareWater(bool steady)
    {
        long Gives(Spring s)
        {
            var (e, most, now) = s.Pump is { } p ? ((Entity)p, p.Most, p.Now) : (s.Booster!, WaterRules.PipeGrams, s.Booster!.Now);
            return Drops * (!steady ? now : e.Feeder != null ? most : most * WaterRules.IdlePercent / 100);
        }
        foreach (var n in _water) foreach (var t in n.Taps) t.Claim = t.Plant is not { } p ? 0 : steady ? t.Want : Math.Min(t.Want, ClaimOf(p));
        bool again = _boosters.Count > 0;
        for (int round = 0; again && round < 40; round++) // eine Druckstation will so viel, wie dahinter über sie geholt wird
        {
            again = false;
            foreach (var n in _water)
            {
                if (!n.Springs.Exists(s => s.Booster != null)) continue;
                for (int i = 0; i < n.Springs.Count; i++) n.Left[i] = n.Springs[i].Dry ? 0 : Gives(n.Springs[i]);
                Deal(n, rest: false);
                for (int i = 0; i < n.Springs.Count; i++)
                    if (n.Springs[i] is { Dry: false, Front: { } t } s && Math.Min(t.Want, (Gives(s) - n.Left[i] + Drops - 1) / Drops) is var claim && claim > t.Claim) { t.Claim = claim; again = true; }
            }
        }
        foreach (var n in _water)
        {
            for (int i = 0; i < n.Springs.Count; i++) n.Left[i] = n.Springs[i].Booster is { } b ? Math.Min(b.Allowed * Drops, Gives(n.Springs[i])) : Gives(n.Springs[i]);
            Deal(n, rest: true);
            for (int i = 0; i < n.Springs.Count; i++) if (n.Springs[i].Pump is { } u) u.Asked = (int)((Gives(n.Springs[i]) - n.Left[i] + Drops - 1) / Drops);
            foreach (var t in n.Taps)
            {
                if (t.Booster is { } b) { b.Allowed = (int)((t.Got + Drops - 1) / Drops); continue; }
                var p = t.Plant!; long most = (t.Got + Drops / 10) / Drops;
                int full = MaxKwOf(p.Kind), kw = most >= ThirstOf(p.Kind) ? full : (int)(most * PerGramOf(p)) / WaterRules.KwStep * WaterRules.KwStep;
                if (!steady && p.WaterKw > 0 && kw > p.WaterKw && kw < full && kw < p.WaterKw + full / 20) continue; // nach oben erst in einem größeren Schritt, sonst ginge es dauernd hin und her
                if (kw != p.WaterKw) { p.WaterKw = kw; _gridDirty = true; }
            }
        }
    }

    /// <summary>So viel verfeuert es in diesem Tick, samt dem, was es verkauft.</summary>
    static int BurntKw(Plant p) => p.LoadKw + (p.Selling ? p.OutletKw : 0);

    /// <summary>So viel Wasser will es: alles, wenn es gern mehr liefern würde, sonst etwas mehr als jetzt. Für das, was es nur billig verkauft, soll niemand anderem Wasser fehlen.</summary>
    long ClaimOf(Plant p)
    {
        if (p.Limit == PlantLimit.NoCoal) return ThirstOf(p.Kind) / 10;
        if (p.Limit is not (PlantLimit.CityFull or PlantLimit.Enough or PlantLimit.NoCity or PlantLimit.NoCable or PlantLimit.LittleCoal or PlantLimit.CableFull) || p.LoadKw * 100L >= p.WaterKw * 85L) return ThirstOf(p.Kind);
        return Math.Max(ThirstOf(p.Kind) / 10, p.LoadKw * 5L / 4 / PerGramOf(p));
    }

    /// <summary>Nach dem Strom: Pumpen füllen ihre Leitungen, Druckstationen schieben weiter.</summary>
    void PumpWater()
    {
        foreach (var p in _waterPumps) p.Step(first: true);
        foreach (var p in _waterPumps) { p.Step(first: false); p.Meter.Add(p.Grams, Tick); }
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
