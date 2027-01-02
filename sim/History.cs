using System.IO.Compression;

namespace Fabrik.Sim;

// Verläufe für die Übersicht. Reine Anzeige: Nichts im Spiel hängt davon ab.
// Eine neue Kurve ist ein weiterer Eintrag in History.Fixed oder PerCity, Spielstände ohne sie laufen weiter.

/// <summary>Was ein Messwert bedeutet und wie viele zu einem zusammengefasst werden.</summary>
public enum Measure : byte
{
    Mean,  // Stand wie Leistung in kW, zusammengefasst als Durchschnitt
    Count, // Menge im Zeitraum wie geförderte Kohle, zusammengefasst als Summe
    Last,  // Stand am Ende wie Geld
    Peak,  // Stand, zusammengefasst als Höchstwert
}

/// <summary>Beschreibung einer Kurve. Read liest bei Count den Zähler seit Spielbeginn, sonst den jetzigen Stand.</summary>
/// <param name="Id">Steht im Spielstand, nie ändern</param>
public sealed record SeriesType(string Id, Measure Measure, Func<World, long> Read);

/// <summary>Eine Kurve in vier Auflösungen. Der Speicher ist fest, egal wie lange man spielt.</summary>
public sealed class Series(SeriesType type)
{
    public readonly SeriesType Type = type;
    internal readonly long[][] Values = History.Levels.Select(l => new long[l.Capacity]).ToArray();
    internal long Total; // Zählerstand beim letzten Messen
    /// <summary>Erst ab dieser Spielsekunde ist sie gemessen. Später als History.Since, wenn es sie in einem alten Spielstand noch nicht gab.</summary>
    public long From { get; internal set; }
    /// <summary>Gehört zu einer Stadt dieser Region, sonst zur ganzen Firma.</summary>
    internal bool OfCity { get; init; }
}

public sealed partial class History
{
    /// <summary>Eine Auflösung: Abstand der Messpunkte in Sekunden und wie viele es gibt.</summary>
    public readonly record struct Level(int Seconds, int Capacity) { public int Span => Seconds * Capacity; }
    /// <summary>10 Minuten und etwas mehr, 1 Stunde, 10, 100 und 1000 Stunden. Jeder Abstand ist ein Vielfaches des vorigen.</summary>
    public static readonly Level[] Levels = [new(1, 660), new(10, 360), new(60, 600), new(600, 600), new(3600, 1000)];

    static readonly SeriesType[] Fixed =
    [
        .. Power("moeglich", w => w.PossibleKw), // so viel käme mit den vorhandenen Kabeln an, wenn es jemand brauchte
        .. Power("staedte", w => w.SuppliedKw),
        .. Power("fabrik", w => w.FactoryKw),
        .. Power("labore", w => w.LabKw),
        .. Power("verlust", w => w.LossKw),
        .. Power("frei", w => w.FreeKw),
        new("strom.erzeugt", Measure.Mean, w => w.PlantsKw),
        new("strom.bedarf", Measure.Mean, w => w.DemandKw),
        new("strom.fabrikbedarf", Measure.Mean, w => w.FactoryNeedKw),
        new("strom.fehlt", Measure.Count, w => w.ShortSeconds),
        new("strom.kraftwerk1", Measure.Mean, w => w.Plants.Where(p => p.Kind == EntityKind.Plant).Sum(p => (long)p.LoadKw)),
        new("strom.kraftwerk2", Measure.Mean, w => w.Plants.Where(p => p.Kind == EntityKind.Plant2).Sum(p => (long)p.LoadKw)),
        new("kohle.abgebaut", Measure.Count, w => w.CoalMined),
        new("kohle.hand", Measure.Count, w => w.Player.CoalByHand),
        new("kohle.verbrannt", Measure.Count, w => w.CoalBurned - w.DustBurned),
        new("kohle.gemahlen", Measure.Count, w => w.CoalMilled),
        new("staub.verbrannt", Measure.Count, w => w.DustBurned),
        new("kohle.staedte", Measure.Count, w => w.CoalToCities),
        new("kohle.bunker", Measure.Mean, w => w.Plants.Sum(p => (long)p.Coal)),
        new("staub.bunker", Measure.Mean, w => w.Plants.Sum(p => (long)p.Dust)),
        new("geld.stand", Measure.Last, w => w.Money),
        new("geld.verdient", Measure.Count, w => w.Earned),
        new("geld.vertraege", Measure.Count, w => w.ContractIncome), // steckt auch in geld.verdient
        new("geld.netz", Measure.Count, w => w.SurplusIncome),       // beides auch
        new("geld.level", Measure.Count, w => w.LevelBonus),
        new("geld.strafen", Measure.Count, w => w.Fines),
        new("geld.gebaeude", Measure.Count, w => w.SpentOnBuildings),
        new("geld.upgrades", Measure.Count, w => w.SpentOnUpgrades),
        new("geld.gehilfen", Measure.Count, w => w.SpentOnHelpers),
        new("forschung.punkte", Measure.Count, w => w.PointsMade),
        .. Power("wind", w => w.WindKw),
        .. Power("batterie", w => w.BatteryKw),
        new("strom.kohle.hoch", Measure.Peak, w => w.Plants.Sum(p => (long)p.LoadKw)), // im Durchschnitt die Summe beider Kraftwerke
        .. Power("laden", w => w.ChargeKw),
        new("batterie.vorrat", Measure.Mean, w => w.Batteries.Sum(b => b.Stored) / (3600L * World.TicksPerSecond)), // kWh
        new("wind.staerke", Measure.Mean, w => w.WindPercent),
        new("wind.staerke.hoch", Measure.Peak, w => w.WindPercent),
        new("eisen.abgebaut", Measure.Count, w => w.MadeOf(ItemType.IronOre)),
        new("kupfer.abgebaut", Measure.Count, w => w.MadeOf(ItemType.CopperOre)),
        new("lithium.abgebaut", Measure.Count, w => w.MadeOf(ItemType.Lithium)),
        new("stahl.gemacht", Measure.Count, w => w.MadeOf(ItemType.Steel)),
        new("kohle.stahl", Measure.Count, w => w.UsedOf(ItemType.Coal)),
        .. Power("fernleitung", w => w.ExportKw),
        new("geld.regionen", Measure.Count, w => w.Regions.Earned), // steckt nicht in geld.verdient
        .. Power("sonne", w => w.SunKw),
        .. Power("sand", w => w.SandKw),
        .. Power("turm", w => w.HeatKw), // Hitze vom Sonnenturm, gezählt als Strom, der daraus wird
        new("sand.vorrat", Measure.Mean, w => w.SandStores.Sum(b => b.Stored) / (3600L * World.TicksPerSecond)), // kWh
        new("quarz.abgebaut", Measure.Count, w => w.MadeOf(ItemType.Quartz)),
        new("glas.gemacht", Measure.Count, w => w.MadeOf(ItemType.Glass)),
        new("silizium.gemacht", Measure.Count, w => w.MadeOf(ItemType.Silicon)),
        new("module.gebaut", Measure.Count, w => w.BuiltOf(EntityKind.Module) + w.BuiltOf(EntityKind.CrystalModule)),
        .. Power("oel", w => w.OilKw),
        .. Power("diesel", w => w.DieselKw),
        new("oel.gefoerdert", Measure.Count, w => w.MadeOf(ItemType.Oil)), // kg
        new("oel.verbrannt", Measure.Count, w => w.OilBurned),
        new("koks.gemacht", Measure.Count, w => w.MadeOf(ItemType.Coke)),
        new("windrad.gebaut", Measure.Count, w => w.BuiltOf(EntityKind.Turbine) + w.BuiltOf(EntityKind.Turbine2)),
        new("teile.geliefert", Measure.Count, w => w.Realm.Depot.CameValue), // alles in Dollar
        new("teile.verbaut", Measure.Count, w => w.Realm.Depot.UsedValue),
        new("teile.lager", Measure.Last, w => w.Realm.Depot.Value),
        new("geld.landkarten", Measure.Count, w => w.Realm.Balance), // was dort gebaut und gekauft wurde, ist schon abgezogen
        new("strom.zugesagt", Measure.Mean, w => w.Cities.Sum(c => (long)(c.Contract?.Kw ?? 0))),
        new("strom.vertraege", Measure.Mean, w => w.Cities.Sum(c => (long)(c.Contract?.SuppliedKw ?? 0))), // steckt auch in strom.staedte
        new("strom.netz", Measure.Count, w => w._surplusRevenue / (PowerRules.SurplusPrice * World.TicksPerSecond)), // kW mal Sekunde, geteilt durch die Sekunden also Leistung. SurplusKw steht nicht im Spielstand
        new("geld.bonus", Measure.Count, w => w.ContractBonus), // steckt auch in geld.vertraege
        new("stufe.minen", Measure.Last, w => w.LevelOf(Upgrade.MinerSpeed)), // hier sieht man, wann ein Upgrade gekauft wurde
        new("stufe.baender", Measure.Last, w => w.LevelOf(Upgrade.BeltSpeed)),
        new("stufe.kohle1", Measure.Last, w => w.LevelOf(Upgrade.Plant1)),
        new("stufe.kohle2", Measure.Last, w => w.LevelOf(Upgrade.Plant2)),
        new("stufe.wind", Measure.Last, w => w.LevelOf(Upgrade.Wind)),
        new("stufe.sonne", Measure.Last, w => w.LevelOf(Upgrade.Sun)),
        new("stufe.oel", Measure.Last, w => w.LevelOf(Upgrade.Oil)),
        new("stufe.kabel", Measure.Last, w => w.LevelOf(Upgrade.CableCapacity)),
        new("strom.land", Measure.Mean, w => w.FinaleDone ? w.ExportKw : 0), // vorher steckt die Fernleitung in strom.netz
        new("strom.vertraege.hoch", Measure.Peak, w => w.Cities.Sum(c => (long)(c.Contract?.SuppliedKw ?? 0))),
        new("strom.haeuser.hoch", Measure.Peak, w => w.Cities.Sum(c => (long)c.SuppliedKw)), // der Durchschnitt ist strom.staedte ohne strom.vertraege
    ];

    /// <summary>Leistung als Durchschnitt und dazu als Höchstwert.</summary>
    static SeriesType[] Power(string name, Func<World, long> read) => [new("strom." + name, Measure.Mean, read), new($"strom.{name}.hoch", Measure.Peak, read)];

    static IEnumerable<SeriesType> PerCity(int i) =>
    [
        new($"stadt{i + 1}.bekommt", Measure.Mean, w => w.Cities[i].SuppliedKw + (w.Cities[i].Contract?.SuppliedKw ?? 0)),
        new($"stadt{i + 1}.braucht", Measure.Mean, w => w.Cities[i].DemandKw + (w.Cities[i].Contract?.Kw ?? 0)),
        new($"stadt{i + 1}.gebaut", Measure.Last, w => 1000L * w.Cities[i].Steps / w.Cities[i].MaxSteps), // Tausendstel
        new($"stadt{i + 1}.verdient", Measure.Count, w => w.Cities[i].Revenue / World.RevenuePerDollar),
        new($"stadt{i + 1}.zugesagt", Measure.Mean, w => w.Cities[i].Contract?.Kw ?? 0), // nur der Vertrag, ohne den eigenen Verbrauch
        new($"stadt{i + 1}.geliefert", Measure.Mean, w => w.Cities[i].Contract?.SuppliedKw ?? 0),
        new($"stadt{i + 1}.vertragsgeld", Measure.Count, w => w.Cities[i].DealPaid), // ohne Bonus
        new($"stadt{i + 1}.bonus", Measure.Count, w => w.Cities[i].DealBonus),
        new($"stadt{i + 1}.strafe", Measure.Count, w => w.Cities[i].DealFines),
    ];

    readonly Series[] _series;
    readonly Dictionary<string, Series> _byId;
    /// <summary>Seit dieser Spielsekunde wird aufgezeichnet.</summary>
    public long Since { get; private set; }
    /// <summary>So viele Spielsekunden sind gemessen, die letzte ist Seconds - 1.</summary>
    public long Seconds { get; private set; }
    public IReadOnlyList<Series> All => _series;
    public Series this[string id] => _byId[id];
    /// <summary>In diesen Sekunden war niemand in der Region, ihre Städte hat keiner gemessen.</summary>
    readonly List<(long From, long To)> _away = [];

    internal History(World w)
    {
        _series = [.. Fixed.Select(t => new Series(t)), .. Enumerable.Range(0, w.Cities.Count).SelectMany(PerCity).Select(t => new Series(t) { OfCity = true })];
        _byId = _series.ToDictionary(s => s.Type.Id);
        Start(w);
    }

    /// <summary>Ab jetzt aufzeichnen, was vorher war, ist unbekannt.</summary>
    void Start(World w)
    {
        Since = Seconds = w.Tick / World.TicksPerSecond;
        _away.Clear();
        foreach (var s in _series) { s.From = Since; if (s.Type.Measure == Measure.Count) s.Total = s.Type.Read(w); }
    }

    /// <summary>Einmal je Spielsekunde.</summary>
    internal void Record(World w)
    {
        foreach (var s in _series)
        {
            long now = s.Type.Read(w), value = now;
            if (s.Type.Measure == Measure.Count) { value = now - s.Total; s.Total = now; }
            s.Values[0][Seconds % Levels[0].Capacity] = value;
        }
        Seconds++;
        for (int l = 1; l < Levels.Length && Seconds % Levels[l].Seconds == 0; l++)
        {
            int merge = Levels[l].Seconds / Levels[l - 1].Seconds;
            long at = Seconds / Levels[l].Seconds - 1;
            foreach (var s in _series) s.Values[l][at % Levels[l].Capacity] = Join(s, l - 1, at * merge, merge);
        }
    }

    /// <summary>Fasst n Punkte einer Auflösung zusammen. Punkte vor Beginn der Aufzeichnung zählen nicht.</summary>
    long Join(Series s, int level, long first, int n)
    {
        long from = Math.Max(Math.Max(first, FirstOf(level)), s.From / Levels[level].Seconds), to = first + n, sum = 0;
        if (from >= to) return 0;
        var values = s.Values[level];
        if (s.Type.Measure == Measure.Last) return values[(to - 1) % values.Length];
        if (s.Type.Measure == Measure.Peak) { for (long i = from; i < to; i++) sum = Math.Max(sum, values[i % values.Length]); return sum; }
        for (long i = from; i < to; i++) sum += values[i % values.Length];
        return s.Type.Measure == Measure.Count ? sum : sum / (to - from);
    }

    /// <summary>Nummer des ältesten und des nächsten Punkts einer Auflösung. Punkt k beginnt bei Sekunde k * Abstand.</summary>
    public long FirstOf(int level) => Math.Max(Since / Levels[level].Seconds, EndOf(level) - Levels[level].Capacity);
    public long EndOf(int level) => Seconds / Levels[level].Seconds;

    /// <summary>
    /// Punkte einer Auflösung, die ältesten zuerst. Bei Mengen steht jeder Punkt für alles in seinem Abschnitt,
    /// geteilt durch Levels[level].Seconds ergibt das je Sekunde.
    /// </summary>
    public long[] Read(string id, int level)
    {
        long first = FirstOf(level), end = EndOf(level);
        var values = _byId[id].Values[level];
        var all = new long[end - first];
        for (long i = first; i < end; i++) all[i - first] = values[i % values.Length];
        return all;
    }

    // ---- Lesen für die Anzeige ----

    /// <summary>Ein Messpunkt in Spielsekunden, To gehört nicht mehr dazu.</summary>
    public readonly record struct Span(long From, long To, int Level, long Index) { public long Seconds => To - From; }

    /// <summary>Feinste Auflösung, die bis zu dieser Spielsekunde zurückreicht.</summary>
    public int LevelFor(long from)
    {
        for (int l = 0; l < Levels.Length; l++) if (FirstOf(l) * Levels[l].Seconds <= Math.Max(from, Since)) return l;
        return Levels.Length - 1;
    }

    /// <summary>Lückenlos von dort bis jetzt. Was für die Auflösung noch nicht voll ist, kommt aus den feineren.</summary>
    public List<Span> Spans(long from, int? level = null)
    {
        var all = new List<Span>();
        long at = Math.Max(from, Since);
        for (int l = level ?? LevelFor(from); l >= 0; l--)
        {
            int step = Levels[l].Seconds;
            for (long i = Math.Max(at / step, FirstOf(l)); i < EndOf(l); i++) all.Add(new(Math.Max(Since, i * step), (i + 1) * step, l, i));
            at = Math.Max(at, EndOf(l) * step);
        }
        return all;
    }

    /// <summary>Zählerstand einer Menge beim letzten Messen, also alles seit Spielbeginn.</summary>
    public long TotalOf(string id) => _byId[id].Total;
    public long Value(string id, Span s) => _byId[id].Values[s.Level][s.Index % Levels[s.Level].Capacity];
    /// <summary>Ist diese Kurve im ganzen Abschnitt gemessen? Sonst steht dort null, weil niemand es weiß, und die Anzeige lässt eine Lücke.</summary>
    public bool Knows(string id, Span s) => s.From >= _byId[id].From && !(_byId[id].OfCity && _away.Exists(a => s.From < a.To && s.To > a.From));

    // ---- Geld ----

    /// <summary>Eine Zeile aus dem Reiter Geld, im Zeitraum und seit Spielbeginn. Ausgaben sind negativ.</summary>
    public readonly record struct MoneyLine(string Id, bool Cost, long InRange, long Total);

    /// <summary>
    /// Woher das Geld kam und wohin es ging, alle Zeilen zusammen ergeben MoneyChange. Was es noch nie gab, steht nicht da.
    /// Strafen gehen von den Verträgen ab. Geld der Landkarten kann auch negativ sein: Bauen, Betrieb und Käufe dort sind schon abgezogen.
    /// </summary>
    public List<MoneyLine> MoneyLines(World w, List<Span> spans)
    {
        long Sum(string id) => spans.Sum(s => Value(id, s));
        var all = new List<MoneyLine>();
        if (w.ContractsKnown) all.Add(new("geld.vertraege", false, Sum("geld.vertraege") - Sum("geld.strafen"), w.ContractIncome - w.Fines));
        if (w.SurplusIncome > 0) all.Add(new("geld.netz", false, Sum("geld.netz"), w.SurplusIncome));
        if (w.LevelBonus > 0) all.Add(new("geld.level", false, Sum("geld.level"), w.LevelBonus));
        // geld.verdient ist alles aus den eigenen Städten zusammen, der Rest davon ist der normale Verkauf
        all.Insert(0, new("geld.verdient", false, Sum("geld.verdient") - Sum("geld.strafen") - all.Sum(l => l.InRange), w.Earned - w.Fines - all.Sum(l => l.Total)));
        if (w.Realm.Balance != 0) all.Add(new("geld.landkarten", false, Sum("geld.landkarten"), w.Realm.Balance));
        if (w.Regions.Earned != 0) all.Add(new("geld.regionen", false, Sum("geld.regionen"), w.Regions.Earned));
        all.Add(new("geld.gebaeude", true, -Sum("geld.gebaeude"), -w.SpentOnBuildings));
        all.Add(new("geld.upgrades", true, -Sum("geld.upgrades"), -w.SpentOnUpgrades));
        all.Add(new("geld.gehilfen", true, -Sum("geld.gehilfen"), -w.SpentOnHelpers));
        return all;
    }

    /// <summary>So viel hat sich der Kontostand in diesen Abschnitten geändert, abgelesen am Stand selbst.</summary>
    public long MoneyChange(List<Span> spans)
    {
        if (spans.Count == 0) return 0;
        // Der Stand gilt am Ende eines Abschnitts. Was im ersten geschah, steht nur in den Mengen.
        long In(string id) => Value(id, spans[0]);
        return Value("geld.stand", spans[^1]) - In("geld.stand") + ButMaps(In) + In("geld.landkarten");
    }

    /// <summary>Was die Firma eingenommen und ausgegeben hat, alles außer dem Geld der Landkarten.</summary>
    static long ButMaps(Func<string, long> of) => of("geld.verdient") + of("geld.regionen") - of("geld.gebaeude") - of("geld.upgrades") - of("geld.gehilfen") - of("geld.strafen");

    /// <summary>
    /// Stände bis Version 0.12 kennen geld.landkarten nicht, aber alles andere ist aufgezeichnet, und der Rest vom Kontostand kam von dort.
    /// Nur der älteste Punkt jeder Auflösung bleibt null, denn wie viel Geld davor da war, steht nirgends.
    /// </summary>
    void FillMaps()
    {
        long[][] maps = _byId["geld.landkarten"].Values, stand = _byId["geld.stand"].Values;
        for (int l = 0; l < Levels.Length; l++)
            for (long i = FirstOf(l) + 1, n = Levels[l].Capacity; i < EndOf(l); i++)
                maps[l][i % n] = stand[l][i % n] - stand[l][(i - 1) % n] - ButMaps(id => _byId[id].Values[l][i % n]);
        // Der Zähler steht beim letzten Messen. Was danach in der Pause gebaut wurde, zählt erst in der nächsten Sekunde
        if (Seconds > Since) _byId["geld.landkarten"].Total = stand[0][(Seconds - 1) % Levels[0].Capacity] - World.StartMoney - ButMaps(TotalOf);
    }

    /// <summary>
    /// Beim Wechsel der Region läuft alles, was die ganze Firma betrifft, aus der alten Welt weiter. Die Kurven der Städte gehören zu dieser hier,
    /// solange niemand da war, steht dort null.
    /// </summary>
    internal void Follow(History before)
    {
        var known = Levels.Select((_, l) => (From: FirstOf(l), To: EndOf(l))).ToArray();
        if (Seconds < before.Seconds) _away.Add((Seconds, before.Seconds));
        (Since, Seconds) = (before.Since, before.Seconds);
        foreach (var s in _series)
        {
            bool shared = !s.OfCity;
            if (shared) (s.Total, s.From) = (before._byId[s.Type.Id].Total, before._byId[s.Type.Id].From);
            for (int l = 0; l < Levels.Length; l++)
            {
                if (shared) { before._byId[s.Type.Id].Values[l].CopyTo(s.Values[l], 0); continue; }
                int n = Levels[l].Capacity; var (from, to) = known[l];
                long rest = s.Type.Measure == Measure.Last && to > from ? s.Values[l][(to - 1) % n] : 0; // gebaut bleibt gebaut
                for (long i = FirstOf(l); i < EndOf(l); i++) if (i < from) s.Values[l][i % n] = 0; else if (i >= to) s.Values[l][i % n] = rest;
            }
        }
    }

    // ---- Spielstand: je Kurve alle Punkte als Abstände zum vorigen, zusammen gepackt ----

    /// <param name="cities">nur die Kurven der Städte</param>
    internal SaveGame.HistoryData Save(bool cities = false)
    {
        var series = cities ? _series.Where(s => s.OfCity).ToArray() : _series;
        using var plain = new MemoryStream(); // erst sammeln, dann packen: Byte für Byte in den Packer ist viel langsamer
        using (var to = new BinaryWriter(plain, System.Text.Encoding.UTF8, true))
            foreach (var s in series)
            {
                to.Write7BitEncodedInt64(s.Total);
                for (int l = 0; l < Levels.Length; l++)
                {
                    long last = 0;
                    foreach (long v in Read(s.Type.Id, l)) { to.Write7BitEncodedInt64(Fold(v - last)); last = v; }
                }
            }
        using var packed = new MemoryStream();
        using (var zip = new DeflateStream(packed, CompressionLevel.Fastest, true)) zip.Write(plain.GetBuffer(), 0, (int)plain.Length);
        return new(Since, Seconds, Levels.Select(l => l.Seconds).ToArray(), Levels.Select(l => l.Capacity).ToArray(), series.Select(s => s.Type.Id).ToArray(), Convert.ToBase64String(packed.ToArray()),
            series.All(s => s.From <= Since) ? null : series.Select(s => s.From).ToArray(), _away.Count == 0 ? null : _away.SelectMany(a => new[] { a.From, a.To }).ToArray());
    }

    /// <summary>Kleine Zahlen beider Vorzeichen brauchen so nur ein Byte.</summary>
    static long Fold(long v) => v << 1 ^ v >> 63;
    static long Unfold(long v) => (long)((ulong)v >> 1) ^ -(v & 1);

    internal void Load(World w, SaveGame.HistoryData? d)
    {
        Start(w);
        // Andere Auflösung als früher: Die Kurven fangen neu an, das Spiel geht normal weiter
        if (d == null || !d.Steps.SequenceEqual(Levels.Select(l => l.Seconds)) || !d.Sizes.SequenceEqual(Levels.Select(l => l.Capacity))) return;
        try { Unpack(d); }
        catch (Exception e) when (e is not OutOfMemoryException) // Kurven sind nur Anzeige, daran soll kein Spiel scheitern
        {
            foreach (var s in _series) foreach (var v in s.Values) Array.Clear(v);
            Start(w);
        }
    }

    void Unpack(SaveGame.HistoryData d)
    {
        if (d.Since < 0 || d.Seconds < d.Since || d.Seconds > long.MaxValue / 1000) throw new InvalidDataException("Verlauf");
        (Since, Seconds) = (d.Since, d.Seconds);
        foreach (var s in _series) s.From = Seconds; // was nicht im Spielstand steht, wird ab jetzt gemessen
        for (int i = 0; i < d.Ids.Length; i++) if (_byId.GetValueOrDefault(d.Ids[i]) is { } s) s.From = Math.Clamp(d.From is { } f && f.Length == d.Ids.Length ? f[i] : Since, Since, Seconds);
        if (d.Away is { } away) for (int i = 0; i + 1 < away.Length; i += 2) _away.Add((away[i], away[i + 1]));
        using var from = new BinaryReader(new DeflateStream(new MemoryStream(Convert.FromBase64String(d.Values)), CompressionMode.Decompress));
        foreach (string id in d.Ids)
        {
            var s = _byId.GetValueOrDefault(id); // eine Kurve, die es nicht mehr gibt, wird überlesen
            long total = from.Read7BitEncodedInt64();
            if (s != null) s.Total = total;
            for (int l = 0; l < Levels.Length; l++)
            {
                long v = 0;
                for (long i = FirstOf(l); i < EndOf(l); i++)
                {
                    v += Unfold(from.Read7BitEncodedInt64());
                    if (s != null) s.Values[l][i % Levels[l].Capacity] = v;
                }
            }
        }
        if (d.Ids.Contains("geld.gebaeude") && !d.Ids.Contains("geld.landkarten")) { FillMaps(); _byId["geld.landkarten"].From = Since; } // ruhende Regionen haben nur die Kurven ihrer Städte
    }
}
