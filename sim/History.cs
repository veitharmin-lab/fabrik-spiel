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
}

public sealed class History
{
    /// <summary>Eine Auflösung: Abstand der Messpunkte in Sekunden und wie viele es gibt.</summary>
    public readonly record struct Level(int Seconds, int Capacity) { public int Span => Seconds * Capacity; }
    /// <summary>5 Minuten, 1 Stunde, 10 Stunden und 100 Stunden. Jede Stufe fasst zehn Punkte der vorigen zusammen.</summary>
    public static readonly Level[] Levels = [new(1, 300), new(10, 360), new(100, 360), new(1000, 360)];
    const int Merge = 10;

    static readonly SeriesType[] Fixed =
    [
        new("strom.erzeugt", Measure.Mean, w => w.PlantsKw),
        new("strom.moeglich", Measure.Mean, w => w.Plants.Sum(p => (long)p.AvailableKw)),
        new("strom.staedte", Measure.Mean, w => w.SuppliedKw),
        new("strom.bedarf", Measure.Mean, w => w.DemandKw),
        new("strom.fabrik", Measure.Mean, w => w.FactoryKw),
        new("strom.fabrikbedarf", Measure.Mean, w => w.FactoryNeedKw),
        new("strom.verlust", Measure.Mean, w => w.LossKw),
        new("strom.kraftwerk1", Measure.Mean, w => w.Plants.Where(p => p.Kind == EntityKind.Plant).Sum(p => (long)p.LoadKw)),
        new("strom.kraftwerk2", Measure.Mean, w => w.Plants.Where(p => p.Kind == EntityKind.Plant2).Sum(p => (long)p.LoadKw)),
        new("kohle.minen", Measure.Count, w => w.CoalMined - w.Player.CoalByHand),
        new("kohle.hand", Measure.Count, w => w.Player.CoalByHand),
        new("kohle.verbrannt", Measure.Count, w => w.CoalBurned - w.DustBurned),
        new("kohle.gemahlen", Measure.Count, w => w.CoalMilled),
        new("staub.verbrannt", Measure.Count, w => w.DustBurned),
        new("kohle.bunker", Measure.Mean, w => w.Plants.Sum(p => (long)p.Coal)),
        new("staub.bunker", Measure.Mean, w => w.Plants.Sum(p => (long)p.Dust)),
        new("geld.stand", Measure.Last, w => w.Money),
        new("geld.verdient", Measure.Count, w => w.Earned),
        new("geld.ausgegeben", Measure.Count, w => w.Earned - w.Money), // Erstattungen beim Abriss zählen als weniger ausgegeben
    ];

    static IEnumerable<SeriesType> PerCity(int i) =>
    [
        new($"stadt{i + 1}.bekommt", Measure.Mean, w => w.Cities[i].SuppliedKw),
        new($"stadt{i + 1}.braucht", Measure.Mean, w => w.Cities[i].DemandKw),
        new($"stadt{i + 1}.gebaut", Measure.Last, w => 1000L * w.Cities[i].Steps / w.Cities[i].MaxSteps), // Tausendstel
        new($"stadt{i + 1}.verdient", Measure.Count, w => w.Cities[i].Revenue / World.RevenuePerDollar),
    ];

    readonly Series[] _series;
    readonly Dictionary<string, Series> _byId;
    /// <summary>Seit dieser Spielsekunde wird aufgezeichnet.</summary>
    public long Since { get; private set; }
    /// <summary>So viele Spielsekunden sind gemessen, die letzte ist Seconds - 1.</summary>
    public long Seconds { get; private set; }
    public IReadOnlyList<Series> All => _series;
    public Series this[string id] => _byId[id];

    internal History(World w)
    {
        _series = [.. Fixed.Concat(Enumerable.Range(0, w.Cities.Count).SelectMany(PerCity)).Select(t => new Series(t))];
        _byId = _series.ToDictionary(s => s.Type.Id);
        Start(w);
    }

    /// <summary>Ab jetzt aufzeichnen, was vorher war, ist unbekannt.</summary>
    void Start(World w)
    {
        Since = Seconds = w.Tick / World.TicksPerSecond;
        foreach (var s in _series) if (s.Type.Measure == Measure.Count) s.Total = s.Type.Read(w);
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
        long done = Seconds;
        for (int l = 1; l < Levels.Length && done % Merge == 0; l++)
        {
            done /= Merge;
            foreach (var s in _series) s.Values[l][(done - 1) % Levels[l].Capacity] = Join(s, l - 1, (done - 1) * Merge, Merge);
        }
    }

    /// <summary>Fasst n Punkte einer Auflösung zusammen. Punkte vor Beginn der Aufzeichnung zählen nicht.</summary>
    long Join(Series s, int level, long first, int n)
    {
        long from = Math.Max(first, FirstOf(level)), to = first + n, sum = 0;
        if (from >= to) return 0;
        var values = s.Values[level];
        if (s.Type.Measure == Measure.Last) return values[(to - 1) % values.Length];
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

    // ---- Spielstand: je Kurve alle Punkte als Abstände zum vorigen, zusammen gepackt ----

    internal SaveGame.HistoryData Save()
    {
        using var packed = new MemoryStream();
        using (var zip = new DeflateStream(packed, CompressionLevel.Fastest, true))
        using (var to = new BinaryWriter(zip))
            foreach (var s in _series)
            {
                to.Write7BitEncodedInt64(s.Total);
                for (int l = 0; l < Levels.Length; l++)
                {
                    long last = 0;
                    foreach (long v in Read(s.Type.Id, l)) { to.Write7BitEncodedInt64(Fold(v - last)); last = v; }
                }
            }
        return new(Since, Seconds, Levels.Select(l => l.Seconds).ToArray(), Levels.Select(l => l.Capacity).ToArray(), _series.Select(s => s.Type.Id).ToArray(), Convert.ToBase64String(packed.ToArray()));
    }

    /// <summary>Kleine Zahlen beider Vorzeichen brauchen so nur ein Byte.</summary>
    static long Fold(long v) => v << 1 ^ v >> 63;
    static long Unfold(long v) => (long)((ulong)v >> 1) ^ -(v & 1);

    internal void Load(World w, SaveGame.HistoryData? d)
    {
        Start(w);
        // Andere Auflösung als früher: Die Kurven fangen neu an, das Spiel geht normal weiter
        if (d == null || !d.Steps.SequenceEqual(Levels.Select(l => l.Seconds)) || !d.Sizes.SequenceEqual(Levels.Select(l => l.Capacity))) return;
        (Since, Seconds) = (d.Since, d.Seconds);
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
    }
}
