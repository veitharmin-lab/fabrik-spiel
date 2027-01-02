namespace Fabrik.Sim;

// Öl: Alle Pumpen auf einem Feld teilen sich dessen Druck. Aus dem Gestein drückt ständig neues Öl nach, am schnellsten, wenn das Feld halb leer
// ist. Wer zu viele Pumpen hinstellt, bekommt deshalb weniger. Ganz leer wird ein Feld nie. Verbrannt wird, was in der Leitung steht.

public static class OilRules
{
    /// <summary>Stärke eines Felds je Ölfeld-Kachel in Gramm je Sekunde: So viel gibt es im besten Fall auf Dauer her.</summary>
    public const int CellGrams = 150;
    /// <summary>So viele Sekunden könnte das volle Feld diese Menge ohne Nachschub hergeben.</summary>
    public const int FieldSeconds = 120;
    /// <summary>Einzelne Kacheln am ausgefransten Rand gehören bis zu diesem Abstand noch dazu.</summary>
    public const int Apart = 3;
    public const int PumpGrams = 150;           // je Tick bei vollem Druck auf vier Kacheln, 3 kg/s
    public const int PumpKw = 500;
    /// <summary>Darunter setzen die Pumpen aus.</summary>
    public const int LeastPercent = 25;
    /// <summary>
    /// So viel hebt der Druck auch ohne Strom, und so viel schaffen Kolonne und Koker, die sich dann mit ihrem eigenen Gas heizen. Damit hilft sich ein
    /// Netz, das nur von Öl lebt, selbst wieder hoch.
    /// </summary>
    public const int IdlePercent = 25;
    /// <summary>So viel Rohöl muss verbrannt sein, dann gibt es Kolonne und Dieselgeneratorfarm.</summary>
    public const int BurnedToUnlock = 30_000;   // kg
    public const int CokeGrams = 1_000;

    /// <summary>In diesem Takt teilen die Kraftwerke ein, was in der Leitung steht. Dazwischen ändert sich nichts, sonst rechnete das Netz dauernd neu.</summary>
    public const int Hold = 100;
    /// <summary>Kraftwerke ändern ihre Leistung nur in solchen Schritten.</summary>
    public const int KwStep = 100;
    /// <summary>Volle Leitung: Ab so viel Prozent wird zuerst daraus Strom gemacht, bis es wieder so weit unten ist.</summary>
    public const int OverFrom = 90, OverTo = 70;
    public const int LabsFrom = 75, LabsTo = 50;

    static readonly PortSpec[] None = [];
    static readonly Dictionary<EntityKind, PortSpec[]> Ports = new()
    {
        [EntityKind.Pump] = [new(1, 1, Dir.East, true, 1)],
        [EntityKind.OilPlant] = [new(0, 1, Dir.West, false, 3)],
        [EntityKind.MotorHall] = [new(0, 1, Dir.West, false, 4)],
        [EntityKind.Column] = [new(0, 1, Dir.West, false, 1), new(2, 2, Dir.East, true, 2), new(2, 0, Dir.East, true, 4), new(1, 2, Dir.South, true, 8)],
        [EntityKind.Coker] = [new(0, 1, Dir.West, false, 2), new(3, 1, Dir.East, true, 4), new(1, 3, Dir.South, true, 8)],
        [EntityKind.Injector] = [new(0, 1, Dir.West, false, 8)],
        // Wasser, siehe Water.cs. Kraftwerke haben auf beiden Seiten einen Anschluss, aber nur, wo sie Wasser brauchen. Einen davon sieht man immer, und eine Reihe reicht es weiter
        [EntityKind.WellPump] = [new(1, 1, Dir.East, true, WaterRules.Bit), new(0, 1, Dir.West, true, WaterRules.Bit)], // vorn und hinten dasselbe Wasser
        [EntityKind.ShorePump] = [new(1, 1, Dir.East, true, WaterRules.Bit)],
        [EntityKind.Booster] = [new(0, 1, Dir.West, false, WaterRules.Any), new(1, 1, Dir.East, true, WaterRules.Any)], // was hinten hineingeht, geht vorn hinaus
        [EntityKind.Purifier] = [new(0, 1, Dir.West, false, WaterRules.Bit), new(2, 1, Dir.East, true, WaterRules.PureBit)],
        [EntityKind.Plant] = [new(1, 2, Dir.South, false, WaterRules.Any), new(1, 0, Dir.North, false, WaterRules.Any)],
        [EntityKind.Plant2] = [new(2, 3, Dir.South, false, WaterRules.Any), new(2, 0, Dir.North, false, WaterRules.Any)],
        [EntityKind.Plant3] = [new(2, 3, Dir.South, false, WaterRules.PureBit), new(2, 0, Dir.North, false, WaterRules.PureBit)],
    };
    public static PortSpec[] PortsOf(EntityKind k) => Ports.GetValueOrDefault(k) ?? None;
    /// <summary>Seine Anschlüsse, wenn es hier stünde. Für Vorschau und Bilder.</summary>
    public static Port[] PortsAt(EntityKind k, int x, int y, Dir dir) => PortSpec.Build(PortsOf(k), x, y, World.SizeOf(k), dir);

    /// <summary>Alles, was es mit Öl neu gibt, ohne Rohre.</summary>
    public static readonly EntityKind[] Machines = [EntityKind.Pump, EntityKind.Tank, EntityKind.OilPlant, EntityKind.Column, EntityKind.MotorHall, EntityKind.Coker, EntityKind.Injector];
    internal static (double Price, double Growth, int Calm)? PriceOf(EntityKind k) => k switch
    {
        EntityKind.Pump => (7_000, 1.12, 10),
        EntityKind.Tank => (PipeRules.TankPrice, PipeRules.TankGrowth, PipeRules.TankCalm),
        EntityKind.OilPlant => (9_000, 1.2, 6),
        EntityKind.Column => (18_000, 1.25, 5),
        EntityKind.MotorHall => (14_000, 1.2, 6),
        EntityKind.Coker => (40_000, 1.25, 5),
        EntityKind.Injector => (15_000, 1.2, 6),
        _ => null,
    };
    public static bool NeedsField(EntityKind k) => k is EntityKind.Pump or EntityKind.Injector;

    /// <summary>
    /// Wohin sich ein Feld auf Dauer einpendelt: Es fließt 4 Z P (1 - P) nach und dazu, was das Gas herausdrückt, und die Pumpen holen R P.
    /// Alle Mengen in derselben Einheit. Unter einem Viertel Druck setzen sie aus, dann kommt nur, was dort nachfließt.
    /// </summary>
    /// <param name="strength">Z</param>
    /// <param name="pumps">R, so viel holten alle Pumpen bei vollem Druck</param>
    /// <param name="gas">so viel Öl drückt das eingepresste Gas heraus</param>
    /// <returns>Druck in Zehntausendsteln und die Menge</returns>
    public static (int Pressure, long Flow) Settle(long strength, long pumps, long gas = 0)
    {
        if (strength == 0 || pumps == 0) return (10_000, 0);
        int low = 0, high = 10_000; // je leerer, desto mehr fließt im Vergleich nach
        while (high - low > 1)
        {
            int mid = (low + high) / 2;
            if (4 * strength * mid / 10_000 * (10_000 - mid) / 10_000 + gas >= pumps * mid / 10_000) low = mid; else high = mid;
        }
        const int least = LeastPercent * 100;
        return low >= least ? (low, pumps * low / 10_000) : (least, 4 * strength * least / 10_000 * (10_000 - least) / 10_000 + gas);
    }
}

/// <summary>Ölkacheln dicht beieinander mit einem gemeinsamen Druck.</summary>
public sealed class OilField(int cells)
{
    public readonly int Cells = cells;
    /// <summary>Gramm je Sekunde, die es höchstens auf Dauer hergibt.</summary>
    public long Strength => (long)Cells * OilRules.CellGrams;
    public long Room => Strength * OilRules.FieldSeconds;
    /// <summary>Was gerade in Reichweite der Pumpen steht, in Gramm.</summary>
    public long Held { get; internal set; }
    public double Pressure => (double)Held / Room;
    internal bool Weak => Held * 100 < Room * OilRules.LeastPercent;
    /// <summary>Gramm je Tick, die gerade nachfließen.</summary>
    internal long Inflow => 4 * Strength * Held / Room * (Room - Held) / (Room * World.TicksPerSecond);
    /// <summary>So pendelt es sich ein: Druck in Zehntausendsteln und Gramm je Sekunde. Folgt aus dem, was darauf steht.</summary>
    public int SteadyPressure { get; internal set; } = 10_000;
    public long SteadyGrams { get; internal set; }
    internal long Pumps, Gas; // für PlanOil
}

/// <summary>Holt Öl aus dem Boden in das Rohr am Flansch.</summary>
public sealed class Pump(int x, int y, Dir dir, OilField? field, int cells) : Entity(EntityKind.Pump, x, y, dir), IPiped
{
    public readonly OilField? Field = field;
    public readonly int Cells = cells;
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(EntityKind.Pump), x, y, World.SizeOf(EntityKind.Pump), dir);
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    internal int Carry; // Vierhundertstel Gramm
    /// <summary>Förderte im letzten Tick so viel Gramm.</summary>
    public int Grams { get; private set; }
    /// <summary>Die Leitung ist voll.</summary>
    public bool Full { get; private set; }
    internal FlowMeter Meter;
    public double GramsPerSecond => Meter.PerSecond;
    /// <summary>Das meiste, was hier bei vollem Druck herauskäme.</summary>
    public double MostPerSecond => OilRules.PumpGrams * World.TicksPerSecond * Cells / 4.0;

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;

    internal void Step(World w)
    {
        Grams = 0; Full = Ports[0].Net.Free == 0;
        if (Field is { Weak: false } f && !Full)
        {
            long most = (long)OilRules.PumpGrams * Cells * f.Held / f.Room * Math.Max(OilRules.IdlePercent, Power) + Carry;
            Grams = (int)Ports[0].Net.Put(Fluid.Crude, Math.Min(most / 400, f.Held)); Carry = (int)(most % 400);
            f.Held -= Grams;
            w.CountOil(Grams);
        }
        Meter.Add(Grams, w.Tick);
    }
}

/// <summary>Mittelwert der letzten fünf Sekunden in Gramm je Sekunde. Reine Anzeige, steht nicht im Spielstand.</summary>
public struct FlowMeter
{
    const int Span = 5 * World.TicksPerSecond;
    long _sum; int _ticks;
    public double PerSecond { get; private set; }
    internal void Add(long grams, long tick)
    {
        _sum += grams; _ticks++;
        if (tick % Span != 0) return;
        PerSecond = (double)_sum * World.TicksPerSecond / _ticks; _sum = 0; _ticks = 0;
    }
}

/// <param name="Grams">Gramm je Tick bei voller Leistung. Upgrades machen mehr Strom daraus</param>
public sealed record BurnerSpec(int BaseKw, int Grams, int Rank)
{
    public static readonly BurnerSpec OilPlant = new(30_000, 150, 4), MotorHall = new(30_000, 75, 5);
    public static BurnerSpec Of(EntityKind k) => k == EntityKind.MotorHall ? MotorHall : OilPlant;
}

/// <summary>
/// Ölkraftwerk und Dieselgeneratorfarm: Brennstoff kommt durch ein Rohr hinten herein, Strom geht vorn hinaus. Alle an einer Leitung teilen sich im festen
/// Takt ein, was darin steht, und legen es für die nächsten fünf Sekunden zurück. So wackelt das Licht nicht.
/// </summary>
public sealed class Burner(int x, int y, Dir dir, EntityKind kind) : Source(kind, x, y, dir), IPiped
{
    public readonly BurnerSpec Spec = BurnerSpec.Of(kind);
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(kind), x, y, World.SizeOf(kind), dir);
    public PipeNet Net => Ports[0].Net;
    /// <summary>Mit Upgrades.</summary>
    public int MaxKw { get; internal set; }
    /// <summary>So viel kommt auf Dauer zusammen, wenn alles läuft, wie es gebaut ist.</summary>
    public int SteadyKw { get; internal set; }
    /// <summary>Energie, die schon im Kessel ist, in kW mal Tick.</summary>
    internal int Fire;
    /// <summary>Seine Leitung läuft über.</summary>
    public bool Over { get; internal set; }

    /// <summary>Energie aus einem Gramm.</summary>
    internal int PerGram => MaxKw / Spec.Grams;
    /// <summary>So viel Gramm verbrennt es gerade je Sekunde.</summary>
    public double GramsPerSecond => (double)Math.Min(LoadKw + SurplusKw, MaxKw) * World.TicksPerSecond / PerGram;
    /// <summary>So viel Gramm fehlen für diese Leistung so viele Ticks lang.</summary>
    internal long GramsFor(int kw, int ticks) => Math.Max(0, ((long)kw * ticks - Fire + PerGram - 1) / PerGram);

    // Läuft Schweröl oder Diesel über, steht bald die Kolonne, dann ist es zuerst dran. Rohöl wartet im Boden
    internal override int Rank => Over && Net.Fluid is Fluid.Heavy or Fluid.Diesel ? 2 : Spec.Rank;
    internal override int CalmKw => Math.Min(AvailableKw, SteadyKw);
    internal override int ReserveKw => SteadyKw - LoadKw;
    internal override int DayKw(World w) => SteadyKw;
    internal override bool MaySell => Over;
    internal override void Decide() => Selling = OutletKw > 0 && Over;
    internal override void Spend(int kw) => Fire -= kw;
}

public sealed partial class World
{
    readonly List<Pump> _pumps = new();
    readonly List<Burner> _burners = new();
    public IReadOnlyList<Pump> Pumps => _pumps;
    public IReadOnlyList<Burner> Burners => _burners;
    public int OilKw => _burners.Sum(b => b.Kind == EntityKind.OilPlant ? b.LoadKw : 0);
    public int DieselKw => _burners.Sum(b => b.Kind == EntityKind.MotorHall ? b.LoadKw : 0);

    // ---- Zähler: ganze Kilo stehen bei den Teilen, dort bleiben sie der Firma auch in der nächsten Region ----

    long _oilPumped, _oilBurned; // Gramm unter einem Kilo
    /// <summary>Alles Verbrannte und alles Eingepresste in Gramm. Nur für Prüfungen.</summary>
    internal long Burnt, Pressed;
    internal long PumpedGrams => Made[(int)ItemType.Oil] * 1000 + _oilPumped;
    public int BurnerKwOf(EntityKind k) => BurnerSpec.Of(k).BaseKw / 100 * PowerPercentOf(Upgrade.Oil);
    void Scale(Burner b) => b.MaxKw = BurnerKwOf(b.Kind);
    internal void CountOil(long grams) { _oilPumped += grams; Made[(int)ItemType.Oil] += _oilPumped / 1000; _oilPumped %= 1000; }
    void CountBurned(long grams) { _oilBurned += grams; Used[(int)ItemType.Oil] += _oilBurned / 1000; _oilBurned %= 1000; }
    /// <summary>Verbranntes Rohöl in kg.</summary>
    public long OilBurned => Used[(int)ItemType.Oil];

    // ---- Felder ----

    List<OilField>? _oilFields;
    int[] _fieldAt = []; // je Kachel die Nummer des Felds ab 1
    /// <summary>In der Reihenfolge ihrer ersten Kachel, zeilenweise von oben.</summary>
    public IReadOnlyList<OilField> OilFields => _oilFields ??= FindOilFields();
    public OilField? FieldAt(int x, int y) => InBounds(x, y) && OilFields.Count > 0 && _fieldAt[y * Width + x] is > 0 and var n ? OilFields[n - 1] : null;

    List<OilField> FindOilFields()
    {
        var all = new List<OilField>();
        if (Array.IndexOf(_ore, ItemType.Oil) < 0) return all;
        _fieldAt = new int[_ore.Length];
        var queue = new Queue<int>();
        for (int start = 0; start < _ore.Length; start++)
        {
            if (_ore[start] != ItemType.Oil || _fieldAt[start] > 0) continue;
            int cells = 0; _fieldAt[start] = all.Count + 1; queue.Enqueue(start);
            while (queue.TryDequeue(out int at))
            {
                cells++; int x = at % Width, y = at / Width;
                for (int ny = Math.Max(0, y - OilRules.Apart); ny <= Math.Min(Height - 1, y + OilRules.Apart); ny++)
                    for (int nx = Math.Max(0, x - OilRules.Apart); nx <= Math.Min(Width - 1, x + OilRules.Apart); nx++)
                        if (ny * Width + nx is var to && _ore[to] == ItemType.Oil && _fieldAt[to] == 0) { _fieldAt[to] = all.Count + 1; queue.Enqueue(to); }
            }
            var f = new OilField(cells); f.Held = f.Room;
            all.Add(f);
        }
        return all;
    }

    /// <summary>Feld unter einem Gebäude von zwei mal zwei Kacheln und wie viele davon darauf liegen. Berührt es zwei Felder, zählt das mit mehr Kacheln.</summary>
    public (OilField? Field, int Cells) OilUnder(int x, int y)
    {
        OilField? best = null; int most = 0;
        for (int i = 0; i < 4; i++)
        {
            if (FieldAt(x + i % 2, y + i / 2) is not { } f || f == best) continue;
            int n = 0;
            for (int j = 0; j < 4; j++) if (FieldAt(x + j % 2, y + j / 2) == f) n++;
            if (n > most) (best, most) = (f, n);
        }
        return (best, most);
    }

    /// <summary>Vorschau für eine weitere Pumpe hier: Was gibt das Feld auf Dauer her, vorher und nachher? Geplante zählen mit. In Gramm je Sekunde.</summary>
    public (long Before, long After, OilField Field)? PumpPreview(int x, int y)
    {
        var (field, cells) = OilUnder(x, y);
        if (field == null) return null;
        int now = 0;
        foreach (var p in _pumps) if (p.Field == field) now += p.Cells;
        foreach (var o in _orders) if (o is { Type: OrderType.Build, Kind: EntityKind.Pump } && OilUnder(o.X, o.Y) is var (f, n) && f == field) now += n;
        long Flow(int c) => OilRules.Settle(field.Strength, (long)OilRules.PumpGrams * TicksPerSecond * c / 4, field.Gas * TicksPerSecond / OilRules.Hold).Flow;
        return (Flow(now), Flow(now + cells), field);
    }

    // ---- Ablauf ----

    /// <summary>Nach den Bändern und dem Strom: Felder füllen sich, Pumpen fördern, Kolonnen und Koker zerlegen, Sonden pressen Gas zurück.</summary>
    void StepOil()
    {
        if (_pumps.Count + _refiners.Count + _injectors.Count == 0 && _oilFields == null) return;
        foreach (var f in OilFields) f.Held = Math.Min(f.Room, f.Held + f.Inflow);
        foreach (var p in _pumps) p.Step(this);
        foreach (var r in _refiners) r.Step(this);
        foreach (var i in _injectors) i.Step(this);
    }

    /// <summary>So viele Ticks müssen die Vorräte nach diesem noch reichen, bis wieder eingeteilt wird.</summary>
    int HoldLeft => OilRules.Hold - 1 - (int)(Tick % OilRules.Hold);
    /// <summary>So viel Gramm sind für die Kraftwerke dieser Leitung zurückgelegt.</summary>
    internal long Reserved(PipeNet net) { long sum = 0; foreach (var b in net.Burners) sum += b.GramsFor(b.AvailableKw, HoldLeft); return sum; }

    /// <summary>Teilt ein, was in den Leitungen steht, und füllt die Kessel. Vor der Verteilung des Stroms.</summary>
    bool StepBurners()
    {
        if (_burners.Count == 0) return false;
        bool changed = false;
        if (Tick % OilRules.Hold == 0)
            foreach (var net in _pipeNets)
            {
                if (net.Burners.Count == 0) continue;
                long claim = 0;
                foreach (var r in net.Refiners) claim += r.Claim;
                changed |= SetOffers(net, Math.Max(0, net.Grams - claim), OilRules.Hold, false);
                foreach (var b in net.Burners)
                {
                    bool over = net.Grams * 100 >= net.Room * (b.Over ? OilRules.OverTo : OilRules.OverFrom), labs = net.Grams * 100 >= net.Room * (b.FeedsLabs ? OilRules.LabsTo : OilRules.LabsFrom);
                    changed |= over != b.Over || labs != b.FeedsLabs && LabNeedKw > 0;
                    (b.Over, b.FeedsLabs) = (over, labs);
                }
            }
        foreach (var b in _burners)
        {
            if (b.Fire >= b.AvailableKw) continue;
            long grams = Math.Min(b.Net.Grams, b.GramsFor(b.AvailableKw, 1));
            if (b.Net.Fluid == Fluid.Crude) CountBurned(grams);
            b.Net.Take(grams); Burnt += grams; b.Fire += (int)grams * b.PerGram;
            if (b.Fire < b.AvailableKw) { b.AvailableKw = b.Fire; changed = true; } // kommt nicht vor, solange richtig zurückgelegt wird
        }
        return changed;
    }

    /// <summary>Jeder bekommt volle Leistung, oder alle gleich viel weniger.</summary>
    /// <param name="ticks">so lange soll es reichen</param>
    /// <param name="onlyLess">niemand bekommt mehr als bisher</param>
    static bool SetOffers(PipeNet net, long grams, int ticks, bool onlyLess)
    {
        long need = 0;
        foreach (var b in net.Burners) need += b.GramsFor(Most(b), ticks);
        bool changed = false; long left = grams;
        foreach (var b in net.Burners)
        {
            int kw = Most(b);
            if (need > grams) kw = (int)((long)kw * grams / need) / OilRules.KwStep * OilRules.KwStep;
            while (kw > 0 && b.GramsFor(kw, ticks) > left) kw = Math.Max(0, kw - OilRules.KwStep);
            left -= b.GramsFor(kw, ticks);
            changed |= kw != b.AvailableKw;
            b.AvailableKw = kw;
        }
        return changed;
        int Most(Burner b) => onlyLess ? b.AvailableKw : b.MaxKw;
    }

    /// <summary>Nach einem Umbau kann weniger da sein, als zurückgelegt war.</summary>
    void TrimOffers(PipeNet net)
    {
        if (net.Burners.Count > 0) _gridDirty |= SetOffers(net, net.Grams, HoldLeft, true);
    }

    // ---- Was kommt auf Dauer zusammen? ----

    /// <summary>
    /// Nach jedem Umbau, nur aus dem, was dasteht: Vom Verbrauch rückwärts, wie viel jede Kolonne loswird, dann von den Feldern vorwärts bis zu den
    /// Kraftwerken. Gas, das zurück ins Feld geht, holt mehr Öl heraus, und Koker machen nur Diesel, für den nach den Kolonnen noch Platz ist. Deshalb
    /// läuft das ein paar Mal, bis es sich eingependelt hat. Mengen in Gramm je hundert Ticks. Der Koker geht dabei jedes Mal nur den halben Weg: Nimmt
    /// nur er das Schweröl, hängt auch die Kolonne an ihm, und beide schaukelten sich sonst auf.
    /// </summary>
    void PlanOil()
    {
        if (_burners.Count + _pumps.Count + _refiners.Count == 0) return;
        const int hold = OilRules.Hold;
        foreach (var f in OilFields) f.Gas = f.Pumps = 0;
        foreach (var p in _pumps) if (p.Field != null) p.Field.Pumps += PumpMost(p);
        foreach (var net in _pipeNets) net.Column = 0;
        for (int round = 0; round < 12; round++)
        {
            foreach (var net in _pipeNets) { net.Want = net.Makes = net.Comes = 0; foreach (var b in net.Burners) if (b.HasUse) net.Want += b.Spec.Grams * hold; } // ohne Kabel verbrennt keins etwas, und dann steht bald auch die Kolonne
            foreach (bool coker in new[] { true, false }) // erst die Koker, ihr Schweröl kommt von den Kolonnen
            {
                foreach (var net in _pipeNets) net.Makes = 0;
                foreach (var r in _refiners) if (r.Kind == EntityKind.Coker == coker) for (int i = 1; i < r.Ports.Length; i++) r.Ports[i].Net.Makes += r.Lasting * r.Spec.Out[i - 1].Grams;
                foreach (var r in _refiners)
                {
                    if (r.Kind == EntityKind.Coker != coker) continue;
                    long plan = r.Lasting;
                    for (int i = 1; i < r.Ports.Length; i++)
                        if (r.Spec.Out[i - 1].Fluid != Fluid.Gas && r.Ports[i].Net is { Makes: > 0 } net)
                            plan = Math.Min(plan, (r.Lasting * Math.Clamp(net.Want - (coker ? net.Column : 0), 0, net.Makes) + net.Makes - 1) / net.Makes);
                    r.Plan = coker && round > 0 ? (r.Plan + plan + 1) / 2 : plan;
                    r.Ports[0].Net.Want += r.Plan * r.Spec.In;
                }
            }
            foreach (var net in _pipeNets) net.Column = 0;
            foreach (var r in _refiners) r.Runs = 0;
            foreach (var f in OilFields) (f.SteadyPressure, f.SteadyGrams) = OilRules.Settle(f.Strength * hold / TicksPerSecond, f.Pumps, f.Gas);
            foreach (var p in _pumps) if (p.Field is { Pumps: > 0 } f) p.Ports[0].Net.Comes += f.SteadyGrams * PumpMost(p) / f.Pumps;
            foreach (var column in new[] { true, false })
                foreach (var net in _pipeNets)
                {
                    long all = 0;
                    foreach (var r in net.Refiners) if (r.Kind == EntityKind.Column == column) all += r.Plan * r.Spec.In;
                    if (all == 0) continue;
                    long got = Math.Min(all, net.Comes); net.Comes -= got; // Kolonnen und Koker gehen vor, die Kraftwerke bekommen den Rest
                    foreach (var r in net.Refiners)
                        if (r.Kind == EntityKind.Column == column)
                        {
                            r.Runs = got * r.Plan / all;
                            for (int i = 1; i < r.Ports.Length; i++)
                            {
                                long grams = r.Runs * r.Spec.Out[i - 1].Grams; r.Ports[i].Net.Comes += grams;
                                if (column) r.Ports[i].Net.Column += grams;
                            }
                        }
                }
            foreach (var f in OilFields) f.Gas = 0;
            foreach (var i in _injectors)
                if (i.Feeder != null && i.Field != null) i.Field.Gas += Math.Min(InjectorRules.Grams * hold, i.Ports[0].Net.Comes / i.Ports[0].Net.Nodes.Count(n => n is Port { Gives: false })) * InjectorRules.Lift;
        }
        foreach (var f in OilFields) f.SteadyGrams = f.SteadyGrams * TicksPerSecond / hold;
        foreach (var b in _burners)
        {
            bool used = b.Net.Burners.Exists(o => o.HasUse); // noch keins angeschlossen: Dann zeigen alle, was möglich wäre
            long need = b.Net.Burners.Sum(o => o.HasUse || !used ? (long)o.Spec.Grams : 0) * hold;
            b.SteadyKw = used && !b.HasUse ? 0 : (int)(b.Net.Comes >= need ? b.MaxKw : b.MaxKw * b.Net.Comes / need);
        }
    }
    static long PumpMost(Pump p) => (long)OilRules.PumpGrams * OilRules.Hold * p.Cells / 4 * (p.Feeder != null ? 100 : OilRules.IdlePercent) / 100;

    /// <summary>
    /// So viel von SteadyKw kommt ganz sicher schon jetzt und auch in der Flaute. Solange sich hinter einer neuen Kolonne noch Tanks füllen, nimmt sie den
    /// Kraftwerken mehr weg als später, und Pumpen an Masten, die nur Wind oder Sonne haben, fördern ohne Strom viel weniger.
    /// </summary>
    /// <param name="fed">je Gruppe: Ihre Masten haben auch in der Flaute Strom</param>
    int SureKw(Burner b, bool[] fed)
    {
        long less = 0;
        foreach (var r in b.Net.Refiners) if (r.Fills) less += (r.Most - r.Runs) * r.Spec.In;
        foreach (var p in _pumps) if (p.Ports[0].Net == b.Net && p.Field is { Pumps: > 0 } f && p.Feeder?.Net is { } net && !fed[GroupOfPoles(_poleNets.IndexOf(net))]) less += f.SteadyGrams * OilRules.Hold / TicksPerSecond * PumpMost(p) / f.Pumps * (100 - OilRules.IdlePercent) / 100;
        long need = b.Net.Burners.Sum(o => o.HasUse ? (long)o.Spec.Grams : 0) * OilRules.Hold;
        return less <= 0 || need == 0 ? b.SteadyKw : (int)Math.Min(b.SteadyKw, b.MaxKw * Math.Max(0, b.Net.Comes - less) / need);
    }
}
