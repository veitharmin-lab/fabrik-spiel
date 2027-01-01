namespace Fabrik.Sim;

// Raffinerie: Die Kolonne trennt Rohöl in Schweröl, Diesel und etwas Gas, der Koker macht aus Schweröl noch mehr Diesel und Koks, die Einpresssonde
// drückt das Gas zurück ins Feld. Ein voller Ausgang für Schweröl oder Diesel hält alles an, Gas geht zur Not als Flamme in die Luft.

/// <summary>Arbeitet in Stücken von je 12 Gramm.</summary>
/// <param name="In">Gramm je Stück</param>
/// <param name="Out">in der Reihenfolge der Ausgänge</param>
/// <param name="Coke">Gramm Koks je Stück, geht vorn über die Rutsche auf das Band</param>
/// <param name="Halves">halbe Stücke je Tick bei vollem Strom</param>
public sealed record RefinerSpec(int Kw, int In, (Fluid Fluid, int Grams)[] Out, int Coke, int Halves)
{
    public static readonly RefinerSpec Column = new(1_000, 12, [(Fluid.Heavy, 6), (Fluid.Diesel, 5), (Fluid.Gas, 1)], 0, 50), // 6 kg/s
        Coker = new(2_000, 12, [(Fluid.Diesel, 8), (Fluid.Gas, 1)], 3, 25);                                                    // 3 kg/s
    public static RefinerSpec Of(EntityKind k) => k == EntityKind.Coker ? Coker : Column;
}

/// <summary>Warum eine Anlage gerade nicht voll arbeitet.</summary>
public enum RefinerHalt : byte { None, Hungry, HeavyFull, DieselFull, CokeFull }

public sealed class Refiner(int x, int y, Dir dir, EntityKind kind) : Entity(kind, x, y, dir), IPiped
{
    public const int CokeRoom = 6;
    public readonly RefinerSpec Spec = RefinerSpec.Of(kind);
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(kind), x, y, World.SizeOf(kind), dir);
    public int Power { get; internal set; }
    internal int Progress;
    /// <summary>Koks in der Rutsche und was noch kein ganzes Stück ist.</summary>
    public int Coke { get; internal set; }
    internal int CokeGrams;
    /// <summary>So weit ist das nächste Stück Koks, 0 bis 1.</summary>
    public double CokePart => CokeGrams / (double)OilRules.CokeGrams;
    public RefinerHalt Halt { get; private set; }
    /// <summary>Durchsatz und abgefackeltes Gas, gemittelt.</summary>
    internal FlowMeter Meter, Flare;
    public double GramsPerSecond => Meter.PerSecond;
    public double FlarePerSecond => Flare.PerSecond;
    public double MaxPerSecond => Spec.In * Spec.Halves * World.TicksPerSecond / 2.0;

    /// <summary>Stücke in hundert Ticks bei vollem Strom, ohne Mast nur ein Viertel.</summary>
    internal long Most => Spec.Halves * OilRules.Hold / 2 * (Feeder == null ? OilRules.IdlePercent : 100) / 100;
    /// <summary>Dasselbe auf Dauer: Ein Koker, dessen Koks nirgends hinkann, steht nach sechs Stücken.</summary>
    internal long Lasting => Spec.Coke > 0 && !(Target is Belt b ? b.Dir != Dir.Opposite() : Target is Plant or Mill or Works or City or Splitter) ? 0 : Most;
    internal long Plan, Runs; // davon wird es auf Dauer los, und so viele werden es, siehe World.PlanOil

    /// <summary>
    /// So viel darf sie sich in den nächsten hundert Ticks vor den Kraftwerken nehmen. Hängt nur an dem, was im Spielstand steht, nicht am Strom,
    /// der nach dem Laden erst wieder ausgerechnet wird.
    /// </summary>
    internal long Claim => Blocked() == RefinerHalt.None ? Most * Spec.In : 0;

    /// <summary>
    /// Hinter ihr ist noch überall Platz. Dann läuft sie mit allem, was kommt, auch wenn auf Dauer niemand so viel abnimmt. Steht sie danach meist still,
    /// bleibt immer nur ein kleiner Rest frei, und der zählt hier nicht.
    /// </summary>
    internal bool Fills => Claim > 0 && !Enumerable.Range(0, Spec.Out.Length).Any(i => Spec.Out[i].Fluid != Fluid.Gas && Ports[i + 1].Net is var net && net.Free * 100 < net.Room * LeavePercent);

    /// <summary>Der Koker lässt in der Dieselleitung so viel Platz frei, sonst stünde wegen ihm die Kolonne still.</summary>
    const int LeavePercent = 5;

    RefinerHalt Blocked()
    {
        if (Kind == EntityKind.Coker && Ports[1].Net is var diesel && diesel.Free * 100 < diesel.Room * LeavePercent) return RefinerHalt.DieselFull;
        for (int i = 0; i < Spec.Out.Length; i++)
            if (Spec.Out[i].Fluid != Fluid.Gas && Ports[i + 1].Net.Free < Spec.Out[i].Grams) return Spec.Out[i].Fluid == Fluid.Heavy ? RefinerHalt.HeavyFull : RefinerHalt.DieselFull;
        return Spec.Coke > 0 && Coke >= CokeRoom ? RefinerHalt.CokeFull : RefinerHalt.None;
    }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;

    internal void Step(World w)
    {
        var from = Ports[0].Net;
        long done = 0, flared = 0;
        Halt = Blocked();
        if (Halt == RefinerHalt.None)
        {
            Progress += Spec.Halves * Math.Max(OilRules.IdlePercent, Power);
            long units = Progress / 200;
            done = Math.Min(units, Math.Max(0, from.Grams - w.Reserved(from)) / Spec.In);
            if (done < units) Halt = RefinerHalt.Hungry;
            for (int i = 0; i < Spec.Out.Length; i++) if (Spec.Out[i].Fluid != Fluid.Gas) done = Math.Min(done, Ports[i + 1].Net.Free / Spec.Out[i].Grams);
            Progress -= (int)done * 200;
            if (done < units) Progress %= 200; // Verpasstes holt sie nicht nach
        }
        if (done > 0)
        {
            from.Take(done * Spec.In);
            for (int i = 0; i < Spec.Out.Length; i++)
            {
                long grams = done * Spec.Out[i].Grams, went = Ports[i + 1].Net.Put(Spec.Out[i].Fluid, grams);
                flared += grams - went;
            }
            CokeGrams += (int)done * Spec.Coke;
            if (CokeGrams >= OilRules.CokeGrams) { CokeGrams -= OilRules.CokeGrams; Coke++; w.Made[(int)ItemType.Coke]++; }
            w.CountFlared(flared);
        }
        if (Coke > 0 && Target != null && Target.TryInsert(w, ItemType.Coke, Dir.Opposite(), 0, w.BeltSpeed)) Coke--;
        Meter.Add(done * Spec.In, w.Tick); Flare.Add(flared, w.Tick);
    }
}

public static class InjectorRules
{
    public const int Kw = 1_000, Grams = 50; // je Tick, 1 kg/s
    /// <summary>So viel Öl drückt ein Gramm Gas nach.</summary>
    public const int Lift = 4;
}

/// <summary>Drückt Gas in das Feld, auf dem sie steht.</summary>
public sealed class Injector(int x, int y, Dir dir, OilField? field) : Entity(EntityKind.Injector, x, y, dir), IPiped
{
    public readonly OilField? Field = field;
    public Port[] Ports { get; } = PortSpec.Build(OilRules.PortsOf(EntityKind.Injector), x, y, World.SizeOf(EntityKind.Injector), dir);
    public int Power { get; internal set; }
    internal FlowMeter Meter;
    public double GramsPerSecond => Meter.PerSecond;
    /// <summary>Das Feld steht schon unter vollem Druck.</summary>
    public bool Full => Field == null || Field.Held >= Field.Room;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;

    internal void Step(World w)
    {
        long grams = 0;
        if (!Full)
        {
            grams = Math.Min(Ports[0].Net.Grams, InjectorRules.Grams * Power / 100);
            Ports[0].Net.Take(grams); w.Pressed += grams;
            Field!.Held = Math.Min(Field.Room, Field.Held + grams * InjectorRules.Lift);
        }
        Meter.Add(grams, w.Tick);
    }
}

public sealed partial class World
{
    readonly List<Refiner> _refiners = new();
    readonly List<Injector> _injectors = new();
    public IReadOnlyList<Refiner> Refiners => _refiners;
    public IReadOnlyList<Injector> Injectors => _injectors;
    /// <summary>Abgefackeltes Gas in Gramm.</summary>
    public long GasFlared { get; private set; }
    internal void CountFlared(long grams) => GasFlared += grams;

    /// <summary>Alles rund ums Öl, was Strom braucht.</summary>
    IEnumerable<Entity> OilUsers() => _pumps.Concat<Entity>(_refiners).Concat(_injectors);

    // ---- Spielstand ----

    /// <param name="Pipes">x, y, Seiten</param>
    /// <param name="Tanks">x, y</param>
    /// <param name="Pumps">x, y, Richtung, Rest</param>
    /// <param name="Burners">Art, x, y, Richtung, Feuer, Angebot, 1 = Leitung läuft über, 2 = versorgt Labore, 4 = verkauft</param>
    /// <param name="Refiners">Art, x, y, Richtung, Fortschritt, Koks, Koks in Gramm</param>
    /// <param name="Injectors">x, y, Richtung</param>
    /// <param name="Nets">je Leitung Stoff und Gramm, in der Reihenfolge von PipeNodes</param>
    /// <param name="Fields">je Feld Gramm in Reichweite, null, solange alle voll sind</param>
    /// <param name="Rest">gefördert, verbrannt, abgefackelt</param>
    internal sealed record OilData(int[][] Pipes, int[][] Tanks, int[][] Pumps, int[][] Burners, int[][] Refiners, int[][] Injectors, long[][] Nets, long[]? Fields, long[] Rest, WaterData? Water = null);

    OilData? SaveOil() => !Knows(Tech.Oil) && _pipes.Count + _tanks.Count + _pumps.Count + _burners.Count + _refiners.Count + _injectors.Count + _waterPumps.Count + _boosters.Count == 0 && !_plants.Exists(p => p.NeedsWater) ? null : new(
        _pipes.Select(p => new[] { p.X, p.Y, p.Links }).ToArray(), _tanks.Select(t => new[] { t.X, t.Y }).ToArray(),
        _pumps.Select(p => new[] { p.X, p.Y, (int)p.Dir, p.Carry }).ToArray(),
        _burners.Select(b => new[] { (int)b.Kind, b.X, b.Y, (int)b.Dir, b.Fire, b.AvailableKw, (b.Over ? 1 : 0) | (b.FeedsLabs ? 2 : 0) | (b.Selling ? 4 : 0) }).ToArray(),
        _refiners.Select(r => new[] { (int)r.Kind, r.X, r.Y, (int)r.Dir, r.Progress, r.Coke, r.CokeGrams }).ToArray(),
        _injectors.Select(i => new[] { i.X, i.Y, (int)i.Dir }).ToArray(),
        _pipeNets.Select(n => new[] { (long)n.Fluid, n.Grams }).ToArray(), _oilFields != null && _oilFields.Exists(f => f.Held < f.Room) ? _oilFields.ConvertAll(f => f.Held).ToArray() : null, [_oilPumped, _oilBurned, GasFlared], SaveWater());

    void LoadOil(OilData? d)
    {
        if (d == null) { _pipesHeld = false; RebuildPipes(); return; }
        _pipesHeld = true; // erst wenn alles steht, wird einmal gerechnet
        foreach (var p in d.Pipes) Add(new Pipe(p[0], p[1], (Dir)(p[2] == PipeRules.Bridge ? p[2] : p[2] & PipeRules.Any)));
        foreach (var t in d.Tanks) Add(new OilTank(t[0], t[1]));
        if (d.Fields is { } held && held.Length == OilFields.Count) for (int i = 0; i < held.Length; i++) OilFields[i].Held = Math.Clamp(held[i], OilFields[i].Room / 100, OilFields[i].Room); // aus dem Nichts käme nichts nach
        foreach (var p in d.Pumps) { var pump = (Pump)Create(EntityKind.Pump, p[0], p[1], (Dir)p[2]); pump.Carry = p[3]; Add(pump); }
        foreach (var b in d.Burners) Add(new Burner(b[1], b[2], (Dir)b[3], (EntityKind)b[0]) { Fire = b[4], AvailableKw = b[5], Over = (b[6] & 1) != 0, FeedsLabs = (b[6] & 2) != 0, Selling = (b[6] & 4) != 0 });
        foreach (var r in d.Refiners) Add(new Refiner(r[1], r[2], (Dir)r[3], (EntityKind)r[0]) { Progress = Math.Clamp(r[4], 0, 199), Coke = Math.Clamp(r[5], 0, Refiner.CokeRoom), CokeGrams = Math.Clamp(r[6], 0, OilRules.CokeGrams - 1) });
        foreach (var i in d.Injectors) Add(Create(EntityKind.Injector, i[0], i[1], (Dir)i[2]));
        LoadWater(d.Water);
        _pipesHeld = false;
        // Erst einmal leer rechnen, damit feststeht, welches Netz welche Nummer hat, dann füllen
        var offers = _burners.ConvertAll(b => b.AvailableKw);
        RebuildPipes();
        if (d.Nets.Length != _pipeNets.Count) throw new InvalidDataException($"{d.Nets.Length} Leitungen im Spielstand, {_pipeNets.Count} auf der Karte");
        for (int i = 0; i < d.Nets.Length; i++)
        {
            var net = _pipeNets[i]; long fluid = d.Nets[i][0], grams = Math.Min(d.Nets[i][1], net.Room);
            if (net.Mask == 0) throw new InvalidDataException($"Zwei Stoffe in einer Leitung bei {net.Nodes[0].X}, {net.Nodes[0].Y}");
            if (grams <= 0) continue;
            if (fluid is < 1 or > (int)Fluid.Water || (net.Mask & PipeRules.Bit((Fluid)fluid)) == 0) throw new InvalidDataException($"Falscher Stoff {fluid} in der Leitung bei {net.Nodes[0].X}, {net.Nodes[0].Y}");
            (net.Fluid, net.Grams) = ((Fluid)fluid, grams);
        }
        for (int i = 0; i < offers.Count; i++) _burners[i].AvailableKw = offers[i];
        if (d.Rest.Length == 3) (_oilPumped, _oilBurned, GasFlared) = (d.Rest[0], d.Rest[1], d.Rest[2]);
    }
}
