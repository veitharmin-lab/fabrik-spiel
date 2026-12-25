using System.Reflection;
using Fabrik.Sim;

/// <summary>
/// Teil "ebenen": der Rechenkern von Land, Kontinent und Planet. Spielstand, Wiederholung, Netz, Speicher, Vorkommen, Orte, Prüfungen, Karten,
/// unsinnige Befehle und Geld. "ebenen" [Karten je Klima] [nur dieser Abschnitt, etwa Flows].
/// </summary>
static partial class RealmLogicTests
{
    static int _maps;
    public static void Run(Action<string, bool, string> check, int maps, string? only = null)
    {
        _maps = maps;
        Action<Checker>[] parts = [Saves, Old, Replays, Flows, Jams, Islands, Stores, Riches, Fusion, Sky, Limits, Growth, Rules, Exams, Outages, Tricks, Maps, Edges, Nonsense, Money, Preview];
        TestParts.Run(check, parts.Where(p => only == null || p.Method.Name == only).ToArray());
        if (only is null or nameof(Speed)) TestParts.Run(check, Speed); // misst Zeiten, deshalb allein
    }

    // ---- Werkzeug ----

    /// <summary>Welt ohne laufende Fabrik, alle Ebenen bis hierhin sind offen.</summary>
    static World Open(int seed, Layer top = Layer.Planet, long money = 1_000_000_000_000, int factoryMw = 3_000)
    {
        var w = new World(16, 16, seed) { Money = money };
        w.Realm.RegionDone = true; w.Realm.FactoryMw = factoryMw; w.Realm.Research.Off = true;
        foreach (var l in Layers.All.Take((int)top + 1)) w.Realm.Start(l.Layer);
        return w;
    }
    static void Go(World w, int seconds, Action? each = null) { for (int i = 0; i < seconds; i++) { for (int t = 0; t < World.TicksPerSecond; t++) w.Step(); each?.Invoke(); } }
    static bool Do(World w, Layer l, CommandType t, int a = 0, int b = 0, LineKind kind = LineKind.Power) => w.Do(t, a, b, c: (int)l | (int)kind << 3) > 0;

    /// <summary>Alle Konkurrenten weg, damit nur der Rechenkern zählt.</summary>
    static void Alone(World w)
    {
        Go(w, 1);
        foreach (var r in w.Realm.Rivals.All) { foreach (var s in r.Shares) if (s != null) Array.Clear(s); (r.NextMove, r.Target) = (long.MaxValue / 4, -1); }
    }

    /// <summary>Welt, in der alle Orte fertig sind und jeder über dicke Leitungen genug von der Heimat bekommt.</summary>
    static World Finished(int seed, Layer top = Layer.Planet)
    {
        var w = Open(seed, top, factoryMw: 100_000_000);
        Alone(w);
        foreach (var b in w.Realm.Boards) Finish(b);
        return w;
    }
    static void Finish(Board b)
    {
        foreach (var p in b.Places.Skip(1))
        {
            (p.Size, p.PaidLevel) = (Place.Full, Place.MaxLevel);
            for (int i = 0; i < 8; i++) Link(b, b.Places[0].Cell, p.Cell);
            if (b.Spec.Layer == Layer.Continent) for (int i = 0; i < 8; i++) Link(b, b.Places[p.Index % (b.Places.Count - 1) + 1].Cell, p.Cell); // zweiter Weg, die Prüfung nimmt den ersten weg
        }
    }
    static void Cut(Board b, Place p) { foreach (var l in b.Lines.Where(l => l.A == p.Cell || l.B == p.Cell).ToList()) b.RemoveLine(l.Kind, l.A, l.B); }

    /// <summary>Karte ohne Zufall: links Wiese, in der Mitte Hügel und ein Berg, rechts Meer. Der Fluss läuft oben entlang. Orte stehen alle neun Felder auf Zeile 14.</summary>
    static Board Flat(Layer layer, PlaceType[] types, int startMw = 1_000, int goalMw = 10_000, Action<BoardMap>? more = null)
    {
        var m = new BoardMap(Layers.Of(layer));
        for (int c = 0; c < m.Count; c++)
        {
            int x = m.X(c), y = m.Y(c);
            m.Ground[c] = x >= 38 ? Ground.Sea : x is >= 34 and < 37 ? Ground.Hills : x == 37 ? Ground.Mountain : Ground.Plain;
            m.Owner[c] = 0;
            if (y == 2 && x < 38) { m.River[c] = 3; m.RiverTo[c] = (short)(c + 1); m.Dam[c] = 80; }
        }
        m.Places.Add(new PlaceSite(4, 14, "Heimat", PlaceTypes.Homes, Climate.Meadow, startMw, goalMw, 80, Law.None));
        for (int i = 0; i < types.Length; i++) m.Places.Add(new PlaceSite(13 + 9 * i, 14, "Ort " + (i + 1), types[i], i % 2 == 0 ? Climate.Meadow : Climate.Coast, startMw, goalMw, 80, Law.None));
        more?.Invoke(m);
        return new Board(1, m);
    }
    /// <summary>Rechnet ein Brett ohne Welt weiter. Die Uhr steht dabei mitten am Tag, wenn nichts anderes gesagt ist.</summary>
    static long Run(Board b, int seconds, Action? each = null, int? dayTick = 8_000)
    {
        long money = 0;
        for (int i = 0; i < seconds; i++) { long tick = b.Now + World.TicksPerSecond; money += b.Step(tick, dayTick ?? (int)(tick % World.DayTicks)); each?.Invoke(); }
        return money;
    }
    static Station Put(Board b, StationKind k, int x, int y, int level = 1, bool join = true)
    {
        int cell = b.Map.Cell(x, y);
        if (!b.Build(k, cell, join)) throw new Exception($"{k} passt nicht auf {x},{y}: {b.Why(k, cell)}");
        var s = b.StationAt(cell)!; s.Level = level;
        return s;
    }
    static void Link(Board b, int from, int to, int level = 3) => b.AddLine(new Line(LineKind.Power, from, to, b.Map.Distance(from, to)) { Level = level });

    static string Differ(string a, string b)
    {
        int i = 0; while (i < Math.Min(a.Length, b.Length) && a[i] == b[i]) i++;
        return a == b ? "" : $"bei {i}: {a[Math.Max(0, i - 70)..Math.Min(a.Length, i + 50)]} | {b[Math.Max(0, i - 20)..Math.Min(b.Length, i + 50)]}";
    }

    /// <summary>Ein Spieler ohne Plan. Er baut, verbindet, reißt ab, baut aus und um, alles nur über Befehle.</summary>
    internal static bool Act(World w, Random r, Layer l)
    {
        if (w.Realm[l] is not { } b) return Do(w, l, CommandType.BoardExam);
        int Any() => b.Stations.Count > 0 && r.Next(4) > 0 ? b.Stations[r.Next(b.Stations.Count)].Cell : b.Places[r.Next(b.Places.Count)].Cell;
        int Of(params StationKind[] k) => b.Stations.Where(s => k.Contains(s.Kind)).ToList() is { Count: > 0 } all ? all[r.Next(all.Count)].Cell : -1;
        Line? Line() => b.Lines.Count == 0 ? null : b.Lines[r.Next(b.Lines.Count)];
        switch (r.Next(24))
        {
            case 0: return Do(w, l, CommandType.BoardRemove, Any());
            case 1: return Line() is { } cut && r.Next(2) == 0 && Do(w, l, CommandType.BoardCut, cut.A, cut.B, cut.Kind);
            case 2: case 3: case 4: return Do(w, l, CommandType.BoardJoin, Any(), Any());
            case 5: case 6: return Do(w, l, CommandType.BoardJoin, Of(StationKind.Gas, StationKind.GasWell), Of(StationKind.Gas, StationKind.GasWell), LineKind.Pipe);
            case 7: return Line() is { } line && Do(w, l, CommandType.BoardUpgradeLine, line.A, line.B, line.Kind);
            case 8: case 9: return Do(w, l, CommandType.BoardUpgrade, Any());
            case 10: return Do(w, l, CommandType.BoardCopy, r.Next(b.Places.Count));
            case 11: return Do(w, l, CommandType.BoardAct, Of(StationKind.Fusion), (int)Realm.Act.Ignite);
            case 12: return Do(w, l, CommandType.BoardAct, Of(StationKind.SpacePort), (int)Realm.Act.Launch);
            case 13: return Do(w, l, CommandType.BoardAct, Of(StationKind.Coal), (int)Realm.Act.Convert);
            case 14: return Do(w, l, CommandType.BoardExam);
            default:
                var k = (StationKind)r.Next(Stations.All.Count);
                int from = r.Next(b.Map.Count);
                for (int i = 0; i < b.Map.Count; i++) if (b.Why(k, (from + i * 37) % b.Map.Count) == BuildLimit.None) return Do(w, l, CommandType.BoardBuild, (from + i * 37) % b.Map.Count, (int)k);
                return false;
        }
    }

    /// <summary>Bretter in ganz verschiedenen Zuständen: Orte halb gewachsen, Vorkommen fast leer, Speicher gefüllt.</summary>
    static World Wild(int seed, Random r, int acts, Layer top = Layer.Planet)
    {
        var w = Open(seed, top, factoryMw: r.Next(20_000));
        if (r.Next(2) == 0) Alone(w);
        foreach (var b in w.Realm.Boards)
        {
            foreach (var p in b.Places) if (!p.IsHome && r.Next(3) > 0) { p.Size = r.Next(Place.Full + 1); p.PaidLevel = p.Level; }
            foreach (var f in b.Map.Fields) if (r.Next(3) == 0) f.Left = r.Next(4) == 0 ? 0 : f.Left / r.Next(20, 400);
            if (b.Spec.Layer == Layer.Planet && (b.Satellites = r.Next(12)) > 0) b.Build(StationKind.SpacePort, Enumerable.Range(0, b.Map.Count).First(c => b.Why(StationKind.SpacePort, c) == BuildLimit.None));
            for (int i = 0; i < acts; i++)
            {
                Act(w, r, b.Spec.Layer);
                if (i == acts / 2) foreach (var f in b.Map.Fields) if (r.Next(3) == 0) f.Left = 0; // danach ist Umbauen möglich
            }
            foreach (var s in b.Stations) if (s.Spec.IsStore && r.Next(2) == 0) s.Stock = b.StoreRoom(s) * r.Next(101) / 100;
        }
        return w;
    }

    // ---- Netz ----

    /// <summary>Was vor der Sekunde da war, damit man danach nachrechnen kann.</summary>
    internal sealed record Before(Dictionary<Station, long> Stock, long Oil, Dictionary<Field, long> Left, long Earned, long PlaceMoney)
    {
        public static Before Of(Board b) => new(b.Stations.ToDictionary(s => s, s => s.Stock), b.OilStock, b.Map.Fields.ToDictionary(f => f, f => f.Left), b.Earned, b.Places.Sum(p => p.Earned));
    }

    /// <summary>Rechnet nach, ob in dieser Sekunde Strom verschwunden oder aus dem Nichts entstanden ist. Leer heißt, alles geht auf.</summary>
    internal static string Audit(Board b, Before was, bool deficit = true)
    {
        long made = b.Stations.Where(s => s.Spec.MakesPower).Sum(s => (long)s.Load) + b.Places.Sum(p => (long)p.TakenMw + p.CopyLoad);
        long used = b.Places.Sum(p => (long)p.SuppliedMw - p.BoughtMw) + b.Stations.Sum(s => (long)s.Taken) + b.ExportMw + b.LostMw;
        if (made != used) return $"erzeugt {made}, verbraucht {used}";
        if (made != b.MwOf.Sum(m => (long)m)) return $"erzeugt {made}, gezählt {b.MwOf.Sum(m => (long)m)}";
        if (b.LostMw < 0) return $"Verlust {b.LostMw}";
        // Je Knoten: was hineinfließt, ist abgegeben, verbraucht oder verloren
        var into = new long[b.Map.Count];
        foreach (var l in b.Lines)
        {
            if (l.Kind == LineKind.Pipe) { if (l.Flow != 0) return "Strom im Rohr"; continue; }
            if (Math.Abs((long)l.Flow) > l.Limit) return $"Leitung {l.Flow} über {l.Limit}";
            if (l.OutUntil > b.Now && l.Flow != 0) return "Strom in ausgefallener Leitung";
            into[l.A] -= l.Flow; into[l.B] += l.Flow;
        }
        long lost = 0;
        foreach (var s in b.Stations)
        {
            if (s.Load < 0 || s.Taken < 0 || s.Can < 0) return $"{s.Kind} mit {s.Load}/{s.Taken}/{s.Can}";
            if (s.Load > s.Can) return $"{s.Kind} gibt {s.Load} und kann nur {s.Can}";
            if (s.Load > b.PeakMw(s)) return $"{s.Kind} gibt {s.Load} über {b.PeakMw(s)}";
            long gone = into[s.Cell] + s.Load - s.Taken;
            if (gone < 0 || gone > 0 && s.Taken == 0 && !s.Spec.IsStore && s.Kind is not (StationKind.Fusion or StationKind.Institute)) return $"Knoten {s.Kind}: {into[s.Cell]} hinein, {s.Load} erzeugt, {s.Taken} genommen";
            lost += gone;
            if (s.Spec.IsStore)
            {
                if (s.Stock < 0 || s.Stock > b.StoreRoom(s)) return $"{s.Kind} hat {s.Stock} von {b.StoreRoom(s)}";
                if (s.Load > 0 && s.Taken > 0) return $"{s.Kind} lädt und gibt zugleich";
                if (was.Stock.TryGetValue(s, out long had) && had <= b.StoreRoom(s) && s.Stock != had - s.Load + (long)s.Taken * s.Spec.Efficiency / 100) return $"{s.Kind} hatte {had}, jetzt {s.Stock}, gab {s.Load}, bekam {s.Taken}";
            }
            if (s.Kind == StationKind.Hydro && (s.Stock < 0 || s.Stock > b.LakeRoom(s))) return $"Stausee {s.Stock} von {b.LakeRoom(s)}";
        }
        foreach (var p in b.Places)
        {
            if (p.SuppliedMw < 0 || p.SuppliedMw > p.DemandMw || p.CleanMw < 0 || p.CleanMw > p.SuppliedMw || p.BoughtMw < 0) return $"Ort bekommt {p.SuppliedMw} von {p.DemandMw}, sauber {p.CleanMw}";
            if (p.TakenMw < 0 || p.TakenMw > p.OfferMw) return $"Ort gibt {p.TakenMw} und hat {p.OfferMw}";
            if (p.CopyLoad < 0 || p.CopyLoad > b.CopyMw(p)) return $"Bauplan gibt {p.CopyLoad} von {b.CopyMw(p)}";
            long gone = into[p.Cell] + p.TakenMw + p.CopyLoad - (p.SuppliedMw - p.BoughtMw) - (p.IsHome ? b.ExportMw : 0);
            if (gone < 0) return $"Knoten {p.Name}: {gone}";
            lost += gone;
        }
        if (lost != b.LostMw) return $"Verlust an den Knoten {lost}, gemeldet {b.LostMw}";
        // Brennstoff: niemand verbrennt mehr, als da war
        long oil = b.Stations.Where(s => s.Kind == StationKind.Oil).Sum(s => (long)s.Load), gas = b.MwOf[(int)StationKind.Gas], sky = b.MwOf[(int)StationKind.Receiver];
        if (oil > was.Oil) return $"Öl: {oil} verbrannt, {was.Oil} im Tank";
        if (gas > b.Stations.Where(s => s.Kind == StationKind.GasWell && b.Map.FieldOn(s.Cell) is { } f && was.Left[f] > 0).Sum(s => (long)b.PeakMw(s))) return $"Gas: {gas}";
        long burned = was.Left.Where(f => f.Key.Kind == Deposit.Gas).Sum(f => f.Value - f.Key.Left);
        if (burned < gas && b.Map.Fields.All(f => f.Kind != Deposit.Gas || !f.Empty)) return $"Gas: {gas} Strom aus {burned}";
        if (sky > b.SkyAt(b.Now)) return $"Aus dem All {sky} von {b.SkyAt(b.Now)}";
        if (b.OilStock < 0 || b.OilStock > b.OilRoom) return $"Tank {b.OilStock} von {b.OilRoom}";
        if (b.ExportMw < 0 || b.ExportMw > b.ExportWish) return $"nach oben {b.ExportMw} von {b.ExportWish}";
        return "";
    }

    static void Flows(Checker Check)
    {
        int boards = 0, seconds = 0, stations = 0, lines = 0, loops = 0, split = 0, acts = 0, changed = 0; var bad = new Dictionary<string, int>(); string first = "";
        var seen = new HashSet<StationKind>();
        for (int seed = 1; seed <= 70; seed++)
        {
            var r = new Random(seed);
            var w = Wild(seed, r, 100 + r.Next(140));
            for (int s = 0; s < 40; s++)
            {
                if (s % 3 == 0) foreach (var l in Layers.All) { acts++; if (Act(w, r, l.Layer)) changed++; }
                var was = w.Realm.Boards.Select(Before.Of).ToList();
                Go(w, 1); seconds++;
                foreach (var (b, before) in w.Realm.Boards.Zip(was))
                {
                    if (Audit(b, before) is not { Length: > 0 } wrong) continue;
                    string kind = $"{b.Spec.Id}: {string.Concat(wrong.Where(c => !char.IsDigit(c)))}";
                    bad[kind] = bad.GetValueOrDefault(kind) + 1;
                    if (first == "") first = $"Karte {seed}, {b.Spec.Id}, Sekunde {s}: {wrong}";
                }
            }
            foreach (var b in w.Realm.Boards)
            {
                boards++; stations += b.Stations.Count; lines += b.Lines.Count;
                foreach (var s in b.Stations) if (s.Load > 0 || s.Taken > 0) seen.Add(s.Kind);
                // Kreise und getrennte Netze sollen wirklich vorkommen
                var root = Enumerable.Range(0, b.Map.Count).ToArray(); int Root(int x) { while (root[x] != x) x = root[x]; return x; }
                bool loop = false;
                foreach (var l in b.Lines.Where(l => l.Kind == LineKind.Power)) if (Root(l.A) == Root(l.B)) loop = true; else root[Root(l.A)] = Root(l.B);
                if (loop) loops++;
                if (b.Stations.Where(s => s.Spec.MakesPower).Select(s => Root(s.Cell)).Distinct().Count() > 1) split++;
            }
        }
        Check("In keiner Sekunde entsteht oder verschwindet Strom", bad.Count == 0, bad.Count == 0 ? $"{boards} Bretter, {seconds * 3} Sekunden, im Schnitt {stations / boards} Werke und {lines / boards} Leitungen, {loops} mit Kreisen, {split} mit getrennten Netzen, {changed} von {acts} Eingriffen dabei"
            : $"{first}; insgesamt: {string.Join("; ", bad.OrderByDescending(x => x.Value).Take(8).Select(x => $"{x.Value} mal {x.Key}"))}");
        var never = Stations.All.Where(s => (s.MakesPower || s.Kind == StationKind.Institute) && !seen.Contains(s.Kind)).Select(s => s.Name).ToList();
        Check("Dabei lief jede Art von Werk", never.Count == 0, string.Join(", ", never));
        Check("Es waren genug verschiedene Bretter", boards >= 200 && loops > boards / 4 && split > boards / 10 && lines > boards * 15);
    }

    /// <summary>Fehlt an einem Ort Strom, den ein anderes, nicht verbundenes Netz übrig hat, dann heißt der Grund nicht „volle Leitung“.</summary>
    static void Islands(Checker Check)
    {
        (Board b, Place poor, Place rich) Two(int copies)
        {
            var b = Flat(Layer.Country, [PlaceTypes.Homes, PlaceTypes.Homes], goalMw: 6_000); var (poor, rich) = (b.Places[1], b.Places[2]);
            (poor.Size, poor.Copy, rich.Copy) = (Place.Full, 1, copies);
            Run(b, 5); return (b, poor, rich);
        }
        string Say(Board b, Place p) { var a = b.Outlook(12)[0]; return $"will {p.DemandMw}, bekommt {p.SuppliedMw}; Vorschau: fehlt {a.Missing}, Jam {a.Jam}, anderes Netz {a.Apart}, übrig {a.Spare}"; }
        // Das andere Netz hat reichlich
        var (b, poor, rich) = Two(20); var ahead = b.Outlook(12);
        Check("Ein anderes Netz hätte genug: Die Vorschau sagt es", ahead.All(a => a.Missing > 1_000 && a.Apart * 10L >= a.Missing * 9L && a.Jam == 0), Say(b, poor));
        Check("  und der Ort auch", b.OtherNetHelps(poor) && !b.OtherNetHelps(rich) && !b.OtherNetHelps(b.Places[0]), Say(b, poor));
        // Volle Speicher hinter einer dünnen Leitung ändern daran nichts, die sind bald leer
        var store = Put(b, StationKind.Battery, 13, 18, 3, join: false); Link(b, store.Cell, poor.Cell, 1); store.Stock = b.StoreRoom(store) / 10; Run(b, 2);
        Check("  auch mit einem Speicher im eigenen Netz", b.OtherNetHelps(poor) || poor.FullyLit, Say(b, poor));
        for (int i = 0; i < 4; i++) Link(b, poor.Cell, rich.Cell);
        Run(b, 5); ahead = b.Outlook(12);
        Check("  verbunden ist alles gut", poor.FullyLit && !b.OtherNetHelps(poor) && ahead[0].Missing == 0 && ahead[0].Apart == 0, Say(b, poor));
        // Dasselbe Netz, aber die Leitung ist zu dünn: Dann liegt es an der Leitung
        (b, poor, rich) = Two(20); Link(b, poor.Cell, rich.Cell, 1); Run(b, 5); ahead = b.Outlook(12);
        Check("Im selben Netz liegt es an der Leitung", !poor.FullyLit && !b.OtherNetHelps(poor) && ahead[0].Jam > 0 && ahead[0].Apart == 0, Say(b, poor));
        // Das andere Netz hat selbst nichts übrig
        (b, poor, rich) = Two(2); ahead = b.Outlook(12);
        Check("Hat das andere Netz nichts übrig, hilft es auch nicht", !b.OtherNetHelps(poor) && ahead[0].Apart * 10L < ahead[0].Missing * 9L, Say(b, poor));
        // Ort und Vorschau sagen immer dasselbe, auch wenn der Schein trügt
        void Same(string name, Board b, Place p, bool helps)
        {
            Run(b, 5); var a = b.Outlook(12)[0]; bool said = a.Missing > 0 && a.Apart * 10L >= a.Missing * 9L;
            Check(name, !p.FullyLit && b.OtherNetHelps(p) == helps && said == helps, $"Ort sagt {b.OtherNetHelps(p)}, Vorschau {said}: {Say(b, p)}");
        }
        (Board b, Place poor, Place rich) Three(int copies) // wie Two, dazu ein Gasfeld
        {
            var b = Flat(Layer.Country, [PlaceTypes.Homes, PlaceTypes.Homes], goalMw: 6_000, more: m => m.AddField(new Field(Deposit.Gas, [m.Cell(20, 8), m.Cell(21, 8)], 900_000_000)));
            var (poor, rich) = (b.Places[1], b.Places[2]); (poor.Size, poor.Copy, rich.Copy) = (Place.Full, 1, copies); return (b, poor, rich);
        }
        void Burners(Board b, Place at) // vier Gaskraftwerke an einer einzigen Bohrung
        {
            var well = Put(b, StationKind.GasWell, 20, 8, join: false);
            for (int i = 0; i < 4; i++) { var gas = Put(b, StationKind.Gas, 17 + i, 11, 3, join: false); b.AddLine(new Line(LineKind.Pipe, well.Cell, gas.Cell, 500)); Link(b, gas.Cell, at.Cell); }
        }
        (b, poor, rich) = Three(0); Burners(b, rich);
        Same("Gaskraftwerke ohne genug Gas sind keine Hilfe", b, poor, false);
        (b, poor, rich) = Three(20); Burners(b, poor);
        Same("  und verdecken sie auch nicht", b, poor, true);
        // Im eigenen Netz steckt Strom hinter einer dünnen Leitung und lädt nebenbei Speicher: Dann liegt es an der Leitung, auch wenn ein drittes Netz genug hätte
        foreach (bool stores in new[] { false, true })
        {
            b = Flat(Layer.Country, [PlaceTypes.Homes, PlaceTypes.Homes, PlaceTypes.Homes], goalMw: 6_000); poor = b.Places[1]; var near = b.Places[2]; (poor.Size, near.Copy, b.Places[3].Copy) = (Place.Full, 10, 20);
            var hub = Put(b, StationKind.Hub, 18, 11, join: false); Link(b, near.Cell, hub.Cell, 1); Link(b, hub.Cell, poor.Cell); near.Copy = 0;
            foreach (int c in Enumerable.Range(0, b.Map.Count).Where(c => b.Why(StationKind.Nuclear, c) == BuildLimit.None).OrderBy(c => b.Map.Distance(c, near.Cell)).Take(1).ToList()) { b.Build(StationKind.Nuclear, c, false); b.StationAt(c)!.Level = 3; Link(b, c, near.Cell); }
            if (stores) for (int i = 0; i < 6; i++) { var s = Put(b, StationKind.Battery, 19 + i, 18, 3, join: false); Link(b, s.Cell, near.Cell); }
            Same($"Volle Leitung im eigenen Netz geht vor{(stores ? ", auch wenn der Rest Speicher lädt" : "")}", b, poor, false);
        }
        // Umgekehrt hilft ein anderes Netz auch, wenn es seinen Rest gerade in Speicher lädt
        (b, poor, rich) = Two(8); for (int i = 0; i < 12; i++) { var s = Put(b, StationKind.Battery, 17 + i, 18, 3, join: false); Link(b, s.Cell, rich.Cell); }
        Same("Was ein anderes Netz in Speicher lädt, wäre für den Ort da", b, poor, true);
        // Zwei andere Netze haben zusammen genug, keines allein
        b = Flat(Layer.Country, [PlaceTypes.Homes, PlaceTypes.Homes, PlaceTypes.Homes], goalMw: 6_000); poor = b.Places[1]; (poor.Size, poor.Copy, b.Places[2].Copy, b.Places[3].Copy) = (Place.Full, 1, 2, 2);
        Same("Zwei halbe Netze sind kein ganzes", b, poor, false);
        b.Places[3].Copy = 4; Same("  eines, das allein genügt, schon", b, poor, true);
        // Ein Werk allein hinter einer dünnen Leitung
        (b, poor, rich) = Two(20); { int c = Enumerable.Range(0, b.Map.Count).Where(c => b.Why(StationKind.Nuclear, c) == BuildLimit.None).MinBy(c => b.Map.Distance(c, poor.Cell)); b.Build(StationKind.Nuclear, c, false); b.StationAt(c)!.Level = 3; Link(b, c, poor.Cell, 1); }
        Same("Ein Werk hinter einer dünnen Leitung geht vor", b, poor, false);
        // Zwei Orte teilen sich, was ein drittes Netz übrig hat: Zusammen bekommen sie nie mehr als das
        int odd = 0; for (int seed = 1; seed <= 40; seed++) { var w = Wild(seed, new Random(seed), 60); Go(w, 20); foreach (var x in w.Realm.Boards) foreach (bool exam in new[] { false, true }) odd += x.Outlook(40, exam).Count(a => a.Apart < 0 || a.Apart > a.Missing || a.Apart > a.Spare + a.Missing); }
        Check("Auf wilden Karten ist es nie mehr, als fehlt", odd == 0, $"{odd}");
        int asked = 0, agreed = 0; string apart = "";
        for (int seed = 1; seed <= 150; seed++)
        {
            var w = Wild(seed, new Random(seed), 60); Go(w, 20);
            foreach (var x in w.Realm.Boards)
            {
                if (x.Places.Where(p => !p.Own && p.Connected && p.SuppliedMw * 100L < p.DemandMw * 98L).ToList() is not [var dark]) continue;
                var a = x.Outlook(120)[0]; int none = x.Places.Where(p => !p.Own && !p.Connected).Sum(p => p.DemandMw); bool says = a.Missing - none > 0 && a.Apart * 10L >= (a.Missing - none) * 9L; asked++;
                if (says == x.OtherNetHelps(dark)) agreed++; else apart += $" {seed}/{x.Spec.Name}";
            }
        }
        Check("Auf wilden Karten sagen Ort und Vorschau dasselbe", asked > 30 && agreed * 100 >= asked * 95, $"{agreed} von {asked}, anders:{apart}");
    }

    static void Jams(Checker Check)
    {
        // Drei Atomkraftwerke hinter einer dünnen Leitung: Nach oben kommt nur, was durch die Leitung passt
        var w = Open(3); Alone(w);
        var land = w.Realm[Layer.Country]!; var above = w.Realm[Layer.Continent]!;
        w.Realm.FactoryMw = 0;
        foreach (var p in above.Places.Skip(1)) { p.Size = Place.Full; Link(above, above.Places[0].Cell, p.Cell); }
        int hub = Enumerable.Range(0, land.Map.Count).Where(c => land.Why(StationKind.Hub, c) == BuildLimit.None).MinBy(c => Math.Abs(land.Map.Distance(c, land.Places[0].Cell) - 800));
        land.Add(new Station(StationKind.Hub, hub)); Link(land, land.Places[0].Cell, hub, 1);
        foreach (int c in Enumerable.Range(0, land.Map.Count).Where(c => land.Why(StationKind.Nuclear, c) == BuildLimit.None).ToList())
            if (land.Stations.Count < 4 && land.Why(StationKind.Nuclear, c) == BuildLimit.None) { land.Add(new Station(StationKind.Nuclear, c) { Level = 3 }); Link(land, c, hub); }
        Go(w, 30);
        long took = 0, came = 0;
        Go(w, 60, () => { foreach (var s in land.Stations) s.Unsold = 0; took += above.HomeTaken; came += land.ExportMw; });
        Check("Nach oben geht nur, was durch die Leitung passt", came > 0 && Math.Abs(took - came) <= came / 50 && land.ExportMw <= 3_000 && land.ExportOffer <= 3_000, $"oben genommen {took / 60} MW, unten abgegeben {came / 60} MW, Angebot {land.ExportOffer}");

        // Dasselbe auf wilden Brettern, wenn niemand etwas ändert
        double worst = 0; string where = ""; int compared = 0;
        for (int seed = 101; seed <= 140; seed++)
        {
            w = Wild(seed, new Random(seed), 90);
            Go(w, 20);
            for (int i = 0; i < 2; i++)
            {
                Board low = w.Realm[(Layer)i]!, up = w.Realm[(Layer)(i + 1)]!;
                long took2 = 0, came2 = 0, last = up.HomeTaken;
                for (int s = 0; s < 60; s++) { Go(w, 1); took2 += last; came2 += low.ExportMw; last = up.HomeTaken; }
                if (took2 < 1_000) continue;
                compared++;
                double off = (double)(took2 - came2) / took2;
                if (off > worst) (worst, where) = (off, $"Karte {seed}, {low.Spec.Name}: oben {took2 / 60}, unten {came2 / 60} MW");
            }
        }
        Check("Zwischen den Ebenen entsteht kein Strom", worst < 0.02 && compared > 20, $"{compared} Vergleiche, am schlimmsten {worst:P1} {where}");

        // Kohle hält nach, wenn der Bedarf wegfällt, aber nie mehr, als sie kann
        var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 900, startMw: 900, more: m => m.AddField(new Field(Deposit.Coal, [m.Cell(8, 8), m.Cell(9, 8)], 90_000_000)));
        var coal = Put(b, StationKind.Coal, 8, 10); Link(b, coal.Cell, b.Places[1].Cell);
        var store = Put(b, StationKind.Battery, 10, 10, 3); Put(b, StationKind.Institute, 6, 10, 3);
        store.Stock = 0; string wrong = "";
        Run(b, 400);
        var was = Before.Of(b);
        Run(b, 60, () => { b.Places[1].RivalPermille = b.Now / 200 % 2 == 0 ? 0 : 1000; if (wrong == "") wrong = Audit(b, was); was = Before.Of(b); });
        Check("Kohle verkauft ihren Strom nicht zweimal", wrong == "" && coal.Load > 0, wrong);

        // Öl reicht für alle Kraftwerke zusammen, nicht für jedes einzeln
        b = Flat(Layer.Continent, [PlaceTypes.Industry], goalMw: 200_000, startMw: 200_000, more: m => m.AddField(new Field(Deposit.Oil, [m.Cell(39, 8), m.Cell(40, 8)], 900_000_000)));
        for (int i = 0; i < 6; i++) b.Add(new Station(StationKind.Oil, b.Map.Cell(37, 6 + i)));
        foreach (var s in b.Stations.ToList()) Link(b, s.Cell, b.Places[1].Cell);
        var rig = Put(b, StationKind.OilRig, 39, 8);
        long burnt = 0, before = b.Map.Fields[0].Left; Run(b, 120, () => burnt += b.MwOf[(int)StationKind.Oil]);
        long pumped = before - b.Map.Fields[0].Left;
        Check("Aus einem Fass Öl wird nur einmal Strom", burnt + b.OilStock == pumped && burnt > pumped * 9 / 10, $"gefördert {pumped}, verbrannt {burnt}, im Tank {b.OilStock}");
        int[] each = b.Stations.Where(s => s.Kind == StationKind.Oil).Select(s => s.Load).ToArray();
        Check("Knappes Öl teilen sich alle", each.Min() > 0 && each.Max() - each.Min() <= 1, string.Join(" ", each));
        b.Map.Fields[0].Left = 0;
        Check("Ein leeres Ölfeld gibt nichts mehr", b.RigMw(rig) == 0 && b.MeanMw(b.Stations[0]) == 0, $"{b.RigMw(rig)}");
    }

    // ---- Speicher ----

    static void Stores(Checker Check)
    {
        foreach (var k in new[] { StationKind.Battery, StationKind.Pumped, StationKind.Hydrogen, StationKind.HeatStore })
        {
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 400, startMw: 400);
            var s = new Station(k, b.Map.Cell(20, 10)); b.Add(s); Link(b, s.Cell, b.Places[1].Cell);
            // Den Ort versorgt ein eigenes Atomkraftwerk, es darf nicht abschalten
            var plant = Put(b, StationKind.Nuclear, 14, 3, join: false); Link(b, plant.Cell, s.Cell);
            long taken = 0; bool inside = true; string wrong = ""; var was = Before.Of(b);
            Run(b, 6_000, () => { plant.Unsold = 0; if (s.Taken > 1) taken += s.Taken; inside &= s.Stock >= 0 && s.Stock <= b.StoreRoom(s); if (wrong == "") wrong = Audit(b, was); was = Before.Of(b); });
            long full = s.Stock, room = b.StoreRoom(s);
            b.Remove(plant.Cell);
            long given = 0; int lit = 0;
            Run(b, 9_000, () => { given += s.Load; inside &= s.Stock >= 0; if (b.Places[1].FullyLit) lit++; });
            int percent = (int)(given * 1000 / taken);
            Check($"{k.Spec().Name}: voll, leer und nie darüber hinaus", inside && wrong == "" && full >= room - 2 && s.Stock == 0 && lit > 100, $"{full} von {room}, {wrong}");
            Check($"{k.Spec().Name}: {k.Spec().Efficiency} % kommen wieder heraus", Math.Abs(percent - k.Spec().Efficiency * 10) <= 5, $"{percent / 10.0:0.0} %");
        }
        {
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 100, startMw: 100);
            var full = Put(b, StationKind.Battery, 10, 10); var empty = Put(b, StationKind.Battery, 12, 10);
            full.Stock = b.StoreRoom(full);
            b.CutPlaces(); Run(b, 200);
            Check("Speicher laden sich nicht gegenseitig", empty.Stock == 0 && full.Stock == b.StoreRoom(full), $"{full.Stock} und {empty.Stock}");
        }
        {   // Was die Heimat übrig hat, füllt Speicher nur zur Hälfte, sauberer Überschuss ganz
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 100, startMw: 100);
            var s = Put(b, StationKind.Battery, 6, 10); b.Places[0].OfferMw = 5_000;
            Run(b, 1_000);
            Check("Mit Kohle lädt er nur bis zur Hälfte", Math.Abs(s.Stock - b.StoreRoom(s) / 2) <= b.PeakMw(s), $"{s.Stock} von {b.StoreRoom(s)}");
        }
        {
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 2_000, startMw: 2_000);
            var dam = Put(b, StationKind.Hydro, 13, 2); Link(b, dam.Cell, b.Places[1].Cell);
            var was = Before.Of(b); string wrong = ""; long given = 0; const int seconds = 4_000;
            Run(b, seconds, () => { given += dam.Load; if (wrong == "") wrong = Audit(b, was); was = Before.Of(b); });
            Check("Der Stausee gibt so viel, wie der Fluss bringt", wrong == "" && Math.Abs(given + dam.Stock - (long)b.Inflow(dam) * seconds) <= b.Inflow(dam) && dam.Stock <= b.LakeRoom(dam), $"{given} von {(long)b.Inflow(dam) * seconds} {wrong}");
            long before = b.LakeRoom(dam); dam.Level = 3;
            Check("Mehr Turbinen bringen nicht mehr Wasser", b.LakeRoom(dam) == before && b.PeakMw(dam) > 2_400);
            b.RemoveLine(LineKind.Power, dam.Cell, b.Places[1].Cell); Run(b, 2_000);
            Check("Ohne Abnehmer läuft er voll, nicht über", dam.Stock == b.LakeRoom(dam));
        }
    }
    static void CutPlaces(this Board b) { foreach (var l in b.Lines.Where(l => b.PlaceAt(l.A) != null || b.PlaceAt(l.B) != null).ToList()) b.RemoveLine(l.Kind, l.A, l.B); }

    // ---- Vorkommen und Kraftwerke mit eigenem Kopf ----

    static void Riches(Checker Check)
    {
        {   // Kohle: baut ab, wird leer, aus dem Kraftwerk wird ein Speicher, aus der Grube ein See
            Field f = null!;
            var b = Flat(Layer.Continent, [PlaceTypes.Industry], goalMw: 40_000, startMw: 40_000, more: m => m.AddField(f = new Field(Deposit.Coal, [m.Cell(12, 8), m.Cell(13, 8), m.Cell(14, 8), m.Cell(33, 12)], 4_000_000)));
            var coal = Put(b, StationKind.Coal, 13, 10); Link(b, coal.Cell, b.Places[1].Cell);
            Check("Kohle gibt es nur am Revier", b.Why(StationKind.Coal, b.Map.Cell(22, 8)) == BuildLimit.NoCoal && b.Why(StationKind.Coal, b.Map.Cell(12, 8)) == BuildLimit.Ground);
            Check("Vorher wird nichts umgebaut", !b.CanConvert(coal) && !b.Convert(coal) && !b.IsPitLake(b.Map.Cell(12, 8)));
            long made = 0; int first = 0; bool slow = true; int last = 0;
            Run(b, 100, () => { made += coal.Load; if (first == 0) first = coal.Load; slow &= coal.Load - last <= b.PeakMw(coal) / 150 + 1; last = coal.Load; });
            Check("Kohle fährt langsam hoch", first is > 0 and < 100 && slow && coal.Load * 100L / b.PeakMw(coal) is > 56 and < 75, $"{first} bis {coal.Load} MW");
            Run(b, 1_200, () => made += coal.Load);
            Check("Aus der Kohle wird genau so viel Strom, wie da war", f.Empty && coal.Can == 0 && made - f.Max is >= 0 and <= 8_000, $"{made} aus {f.Max}");
            Check("Die Grube ist ein See", b.IsPitLake(b.Map.Cell(12, 8)) && b.Why(StationKind.Algae, b.Map.Cell(12, 8)) == BuildLimit.None && b.Why(StationKind.Pumped, b.Map.Cell(34, 12)) == BuildLimit.None && b.Why(StationKind.Pumped, b.Map.Cell(34, 20)) == BuildLimit.NoWater);
            int lines = b.Lines.Count; coal.Level = 2;
            Check("Aus dem Kraftwerk wird ein Wärmespeicher", b.CanConvert(coal) && b.Convert(coal) && b.StationAt(coal.Cell) is { Kind: StationKind.HeatStore, Level: 2, Stock: 0 } && b.Lines.Count == lines && b.Stations.Count == 1);
        }
        {   // Gas: ohne Rohr nichts, leer passt Wasserstoff hinein
            Field f = null!;
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 3_000, startMw: 3_000, more: m => m.AddField(f = new Field(Deposit.Gas, [m.Cell(20, 8), m.Cell(21, 8), m.Cell(22, 8)], 600_000)));
            var gas = Put(b, StationKind.Gas, 14, 10); var other = Put(b, StationKind.Gas, 16, 10); Link(b, gas.Cell, b.Places[1].Cell); Link(b, other.Cell, b.Places[1].Cell);
            var well = Put(b, StationKind.GasWell, 20, 8); Run(b, 5);
            Check("Ohne Rohr kein Gas", gas.Can == 0 && gas.Load == 0 && b.MwOf[(int)StationKind.Gas] == 0);
            Check("Rohre nur zwischen Bohrung und Kraftwerk", !b.CanJoin(LineKind.Pipe, well.Cell, b.Places[1].Cell) && !b.CanJoin(LineKind.Power, well.Cell, gas.Cell) && b.Join(LineKind.Pipe, well.Cell, other.Cell) && b.Join(LineKind.Pipe, other.Cell, gas.Cell) && !b.Join(LineKind.Pipe, gas.Cell, other.Cell));
            Run(b, 5);
            Check("Eine Bohrung reicht über Rohre für zwei Kraftwerke", gas.Load + other.Load == 1_800 && b.PeakMw(well) == 1_800, $"{gas.Load} und {other.Load} MW");
            Check("Solange Gas da ist, passt kein Wasserstoff hinein", b.Why(StationKind.Hydrogen, b.Map.Cell(21, 8)) == BuildLimit.NeedsEmptyField && b.Why(StationKind.Hydrogen, b.Map.Cell(25, 8)) == BuildLimit.NoGas);
            long made = 5 * 1_800; Run(b, 600, () => made += b.MwOf[(int)StationKind.Gas]);
            Check("Das Feld wird leer", f.Empty && gas.Load == 0 && Math.Abs(made - 600_000) <= 1_800, $"{made} aus {f.Max}");
            Check("Im leeren Feld ist Platz für Wasserstoff, für Bohrungen nicht mehr", b.Why(StationKind.Hydrogen, b.Map.Cell(21, 8)) == BuildLimit.None && b.Why(StationKind.GasWell, b.Map.Cell(21, 8)) == BuildLimit.NoGas);
        }
        {   // Erdwärme kühlt aus und erholt sich
            Field f = null!;
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 9_000, startMw: 9_000, more: m => m.AddField(f = new Field(Deposit.Heat, [m.Cell(10, 8), m.Cell(11, 8), m.Cell(12, 8)], 540_000)));
            var one = Put(b, StationKind.Geo, 10, 8); Run(b, 3_000);
            Check("Eine Bohrung hält der Boden aus", f.Percent > 85 && one.Can > 420, $"{f.Percent} %, {one.Can} MW");
            var two = Put(b, StationKind.Geo, 11, 8, 3); var three = Put(b, StationKind.Geo, 12, 8, 3); one.Level = 3; Run(b, 3_000);
            int hot = one.Can + two.Can + three.Can;
            Check("Drei große kühlen ihn aus", f.Percent < 15 && hot < 700, $"{f.Percent} %, zusammen {hot} MW");
            foreach (var s in new[] { one, two, three }) b.Remove(s.Cell); Run(b, 1_300);
            Check("Danach wird er wieder warm", f.Percent == 100);
        }
        {   // Atomkraft ohne Abnehmer
            var b = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 1_000, startMw: 1_000);
            var s = Put(b, StationKind.Nuclear, 13, 3); Link(b, s.Cell, b.Places[1].Cell);
            Run(b, 59); bool on = s.Can == 3_000; Run(b, 1); int rest = s.Rest; Run(b, 1); bool off = s.Can == 0;
            Run(b, 239); bool still = s.Can == 0; Run(b, 1);
            Check("Nimmt keiner den Strom, schaltet das Atomkraftwerk eine Zeit lang ab", on && off && rest == 240 && still && s.Can == 3_000, $"{on} {off} {rest} {still} {s.Can}");
            var c = Flat(Layer.Country, [PlaceTypes.Industry], goalMw: 2_400, startMw: 2_400);
            var t = Put(c, StationKind.Nuclear, 13, 3); Link(c, t.Cell, c.Places[1].Cell); Run(c, 600, () => on &= t.Can > 0);
            Check("Mit genug Abnehmern läuft es durch", on);
            Check("Es braucht Wasser und Abstand", c.Why(StationKind.Nuclear, c.Map.Cell(13, 6)) == BuildLimit.TooClose && c.Why(StationKind.Nuclear, c.Map.Cell(20, 20)) == BuildLimit.NoWater);
        }
        {   // Algen wachsen heran und lieben Schornsteine
            var b = Flat(Layer.Continent, [PlaceTypes.Industry], goalMw: 90_000, startMw: 90_000, more: m => m.AddField(new Field(Deposit.Coal, [m.Cell(36, 8)], 900_000_000)));
            var alone = Put(b, StationKind.Algae, 40, 20); var near = Put(b, StationKind.Algae, 38, 10); Link(b, Put(b, StationKind.Coal, 36, 10).Cell, b.Places[1].Cell);
            Run(b, 5); int young = alone.Can; Run(b, 1_800);
            Check("Algen brauchen Zeit und nehmen dann die Abgase", young < 400 && alone.Can is > 1_500 and <= 1_600 && near.Can is > 3_000 and <= 3_200, $"{young}, {alone.Can} und {near.Can} MW");
            // Es zählt, was gerade raucht: Ein Kraftwerk, das keiner braucht, hilft den Algen nicht
            int full = near.Can, last = near.Can, jump = 0;
            foreach (var l in b.Lines.Where(l => b.StationAt(l.A)?.Kind == StationKind.Coal || b.StationAt(l.B)?.Kind == StationKind.Coal).ToList()) b.RemoveLine(l.Kind, l.A, l.B);
            Run(b, 1_800, () => { jump = Math.Max(jump, Math.Abs(near.Can - last)); last = near.Can; });
            Check("Steht das Kohlekraftwerk still, bekommen die Algen nichts mehr", near.Can == alone.Can && b.NeighbourPercent(StationKind.Algae, near.Cell) == 100, $"{near.Can} und {alone.Can} MW");
            Check("Dabei flackert nichts", jump < full / 100, $"höchstens {jump} MW in einer Sekunde");
        }
    }

    static void Fusion(Checker Check)
    {
        var b = Flat(Layer.Planet, [PlaceTypes.Industry], goalMw: 900_000, startMw: 900_000);
        var s = Put(b, StationKind.Fusion, 13, 3, join: false); Link(b, s.Cell, b.Places[1].Cell); Link(b, b.Places[0].Cell, b.Places[1].Cell);
        int need = b.IgnitionMw(s);
        b.Places[0].OfferMw = 900_000 + need / 2; Run(b, 100);
        Check("Kalt gibt die Fusion nichts", !s.Lit && s.Load == 0 && s.Taken == 0 && need == b.PeakMw(s) * 40 / 100);
        b.Ignite(s); Run(b, 100);
        Check("Mit zu wenig Strom zündet sie nie", !s.Lit && s.Heat == 0 && s.Taken > 0 && b.Places[1].FullyLit, $"{s.Heat}, {s.Taken} von {need}");
        b.Places[0].OfferMw = 1_500_000; Run(b, 30); int half = s.Heat;
        b.Places[0].OfferMw = 900_000; Run(b, 10);
        Check("Reißt der Strom ab, kühlt sie wieder aus", half == 30 && s.Heat == 10, $"{half} dann {s.Heat}");
        b.Ignite(s); Run(b, 5);
        Check("Noch einmal drücken bricht ab", s.Heat == -1 && s.Taken == 0);
        b.Places[0].OfferMw = 1_500_000; b.Ignite(s); Run(b, 59); bool before = s.Lit; Run(b, 2);
        Check("Nach einer Minute mit vollem Strom brennt sie", !before && s.Lit && s.Heat == -1 && s.Load == b.PeakMw(s) && !b.Ignite(s), $"{s.Load} MW");
        Run(b, 300); bool on = s.Lit;
        b.RemoveLine(LineKind.Power, s.Cell, b.Places[1].Cell); Run(b, 59); bool still = s.Lit; Run(b, 2);
        Check("Ohne Abnehmer geht sie nach einer Minute wieder aus", on && still && !s.Lit && s.Heat == -1);
        // Zünden aus Batterien
        var c = Flat(Layer.Planet, [PlaceTypes.Industry], goalMw: 10_000, startMw: 10_000);
        var cold = Put(c, StationKind.Fusion, 13, 3, join: false); long had = 0;
        for (int i = 0; i < 6; i++) { var t = new Station(StationKind.Battery, c.Map.Cell(16 + i, 5)); c.Add(t); t.Stock = c.StoreRoom(t); had += t.Stock; Link(c, t.Cell, cold.Cell); }
        c.Ignite(cold); Run(c, 61);
        Check("Volle Batterien reichen zum Zünden", cold.Lit && had - c.Stations.Sum(t => t.Stock) >= 60L * c.IgnitionMw(cold) * 98 / 100);
    }

    static void Sky(Checker Check)
    {
        var w = Open(4); Alone(w); var b = w.Realm[Layer.Planet]!;
        int Cell(StationKind k) => Enumerable.Range(0, b.Map.Count).First(c => b.Why(k, c) == BuildLimit.None);
        Check("Ohne Bahnhof kein Start", !b.CanLaunch);
        int port = Cell(StationKind.SpacePort); Do(w, Layer.Planet, CommandType.BoardBuild, port, (int)StationKind.SpacePort);
        int dish = Cell(StationKind.Receiver); Do(w, Layer.Planet, CommandType.BoardBuild, dish, (int)StationKind.Receiver);
        var s = b.StationAt(dish)!; var p = b.Places.MinBy(q => b.Map.Distance(q.Cell, dish))!; p.Size = Place.Full; Link(b, dish, p.Cell);
        Go(w, 5); int none = s.Load; long money = w.Money, balance = w.Realm.Balance;
        bool up = Do(w, Layer.Planet, CommandType.BoardAct, port, (int)Realm.Act.Launch); long paid = money - w.Money;
        Check("Ein Start kostet und dauert, zwei zugleich gehen nicht", none == 0 && up && paid == b.LaunchCost && !Do(w, Layer.Planet, CommandType.BoardAct, port, (int)Realm.Act.Launch) && w.Money == money - paid && b.LaunchDone > b.Now);
        Go(w, Board.LaunchSeconds - 1); int soon = b.Satellites; Go(w, 1);
        Check("Nach der Startzeit ist der Satellit oben", soon == 0 && b.Satellites == 1 && b.LaunchDone == 0 && b.SkyMw == 250_000);
        int starts = 1; for (int i = 0; i < 20; i++) { if (Do(w, Layer.Planet, CommandType.BoardAct, port, (int)Realm.Act.Launch)) starts++; Go(w, Board.LaunchSeconds); }
        Check("Je Bahnhof nur eine feste Zahl", starts == Board.SatellitesPerPort && b.Satellites == starts);
        int most = 0; long over = 0; Go(w, 1_800, () => { most = Math.Max(most, s.Load); over = Math.Max(over, s.Load - Math.Min((long)b.SkyAt(b.Now), b.PeakMw(s))); });
        Check("Der Empfänger gibt, was oben ankommt, höchstens so viel er kann", most > 100_000 && over <= 0, $"{most} MW");
        long storm = Enumerable.Range(0, 24_000).Select(i => i * 10L).First(t => b.Weather.SolarStorm(t) == 1000);
        Check("Im Sonnensturm kommt fast nichts", b.SkyAt(storm) == b.SkyMw / 10);
    }

    // ---- Orte ----

    static void Limits(Checker Check)
    {
        void Case(string name, Board b, PlaceLimit want, Action fix, int seconds = 10, int? dayTick = 8_000, Place? at = null)
        {
            var p = at ?? b.Places[1];
            Run(b, seconds, dayTick: dayTick); var was = p.Limit; int size = p.Size;
            Run(b, 20, dayTick: dayTick); bool still = p.Size == size || want == PlaceLimit.None;
            fix(); Run(b, seconds + 10, dayTick: dayTick); var then = p.Limit; size = p.Size; Run(b, 20, dayTick: dayTick);
            Check($"{name}: hält ihn auf, bis man das Richtige baut", was == want && still && then == PlaceLimit.None && p.Size > size, $"{was}, danach {then}, {p.SuppliedMw} von {p.DemandMw} MW");
        }
        Board Fed(PlaceType type, int offer, int start = 1_000, int level = 3)
        {
            var b = Flat(Layer.Country, [type], startMw: start); b.Places[0].OfferMw = offer; Link(b, b.Places[0].Cell, b.Places[1].Cell, level);
            return b;
        }
        var b = Flat(Layer.Country, [PlaceTypes.Computing]); b.Places[0].OfferMw = 9_000;
        Case("Keine Leitung", b, PlaceLimit.NoLine, () => Link(b, b.Places[0].Cell, b.Places[1].Cell));
        b = Fed(PlaceTypes.Computing, 500);
        Case("Zu wenig Strom", b, PlaceLimit.NoPower, () => b.Places[0].OfferMw = 5_000);
        b = Fed(PlaceTypes.Homes, 1_200);
        Case("Abends zu wenig", b, PlaceLimit.Evening, () => b.Places[0].OfferMw = 5_000);
        b = Fed(PlaceTypes.Computing, 1_200);
        Case("Zu wenig Reserve", b, PlaceLimit.Evening, () => { foreach (int x in new[] { 9, 11 }) Put(b, StationKind.Battery, x, 11).Stock = 100_000; });
        // Speicher retten den Abend, aber nicht den ganzen Tag
        b = Fed(PlaceTypes.Homes, 0);
        for (int i = 0; i < 6; i++) { var s = Put(b, StationKind.Battery, 9 + i, 11); s.Stock = b.StoreRoom(s); }
        Case("Im Schnitt zu wenig", b, PlaceLimit.Average, () => b.Places[0].OfferMw = 2_000);
        b = Fed(PlaceTypes.Holiday, 0);
        b.Places[1].Copy = 2;
        Case("Zu schmutzig", b, PlaceLimit.Dirty, () => { var s = Put(b, StationKind.Nuclear, 13, 3); Link(b, s.Cell, b.Places[1].Cell); Run(b, 900, () => s.Unsold = 0); s.Unsold = -9_999; });
        b = Fed(PlaceTypes.Industry, 9_000);
        Case("Nur eine Leitung", b, PlaceLimit.SecondLine, () => { Put(b, StationKind.Hub, 9, 20, join: false); Link(b, b.Places[0].Cell, b.Map.Cell(9, 20)); Link(b, b.Map.Cell(9, 20), b.Places[1].Cell); });
        b = Fed(PlaceTypes.Industry, 9_000);
        int blind = b.Map.Cell(9, 20); Put(b, StationKind.Hub, 9, 20, join: false); Link(b, blind, b.Places[1].Cell); { var s = Put(b, StationKind.Battery, 9, 22, join: false); s.Stock = b.StoreRoom(s); Link(b, s.Cell, blind); }
        Case("Zweite Leitung ins Leere", b, PlaceLimit.SecondLine, () => Link(b, b.Places[0].Cell, blind));
        // Eigener Strom am Ort genügt allen außer dem Industriegebiet, auch ganz ohne Fernleitung
        foreach (var type in new[] { PlaceTypes.Homes, PlaceTypes.Computing, PlaceTypes.Industry })
        {
            b = Flat(Layer.Country, [type]); var town = b.Places[1]; town.Copy = 8;
            Run(b, 60, dayTick: 8_000); int size = town.Size; Run(b, 60, dayTick: 8_000);
            Check($"{type.Name} nur mit Bauplan, ohne Fernleitung", b.LinesTo(town) == 0 && (type.Lines > 1 ? town.Limit == PlaceLimit.SecondLine && town.Size == size : town.Limit == PlaceLimit.None && town.Size > size), $"{town.Limit}, {town.SuppliedMw} von {town.DemandMw} MW");
        }
        b = Fed(PlaceTypes.Computing, 30_000, 2_900, 1);
        Case("Leitung zu voll", b, PlaceLimit.FullLine, () => b.Upgrade(b.Lines[0]));
        // Fehlt das Gas, ist nicht die Leitung schuld
        b = Flat(Layer.Country, [PlaceTypes.Computing], startMw: 1_900, more: m => m.AddField(new Field(Deposit.Gas, [m.Cell(20, 8), m.Cell(21, 8)], 900_000_000)));
        for (int i = 0; i < 3; i++) { var s = Put(b, StationKind.Gas, 14 + 2 * i, 10); Link(b, s.Cell, b.Places[1].Cell); b.AddLine(new Line(LineKind.Pipe, s.Cell, b.Map.Cell(20, 8), 500)); }
        Put(b, StationKind.GasWell, 20, 8);
        Case("Zu wenig Gas", b, PlaceLimit.NoPower, () => { Put(b, StationKind.GasWell, 21, 8); b.Join(LineKind.Pipe, b.Map.Cell(21, 8), b.Map.Cell(18, 10)); });
        // Zwei Netze, die nur ein Rohr oder derselbe Satellit verbindet, helfen einander nicht
        b = Flat(Layer.Planet, [PlaceTypes.Computing, PlaceTypes.Computing], startMw: 400_000, goalMw: 900_000);
        b.Satellites = 1; b.Add(new Station(StationKind.SpacePort, b.Map.Cell(4, 10))); int near = b.Map.Cell(12, 10), far = b.Map.Cell(23, 10);
        foreach (int c in new[] { near, far }) b.Add(new Station(StationKind.Receiver, c));
        Link(b, near, b.Places[1].Cell); Link(b, far, b.Places[2].Cell); Link(b, b.Places[0].Cell, b.Places[1].Cell); b.Places[0].OfferMw = 5_000_000;
        var poor = b.Places[2]; for (int i = 0; i < 12; i++) { var s = new Station(StationKind.Battery, b.Map.Cell(18 + i, 17)) { Level = 3 }; b.Add(s); s.Stock = b.StoreRoom(s); Link(b, s.Cell, poor.Cell); }
        Case("Der Überfluss liegt im falschen Netz", b, PlaceLimit.Average, () => Link(b, b.Places[1].Cell, poor.Cell), at: poor);
        b = Fed(PlaceTypes.Homes, 30_000); b.Places[1].Size = Place.Full; Run(b, 10);
        Check("Fertig ist fertig", b.Places[1].Limit == PlaceLimit.Done && b.Places[0].Limit == PlaceLimit.Done && b.Places[1].Level == Place.MaxLevel);
        // Zugekaufter Strom zählt nicht als eigener
        b = Fed(PlaceTypes.Computing, 500); b.Places[1].TradePercent = 100; int before = b.Places[1].Size; long money = Run(b, 60);
        Check("Mit zugekauftem Strom ist es hell, aber er wächst nicht", b.Places[1].FullyLit && b.Places[1].BoughtMw > 400 && b.Places[1].Limit == PlaceLimit.NoPower && b.Places[1].Size == before);
    }

    static void Growth(Checker Check)
    {
        foreach (var l in Layers.All)
        {
            var b = Flat(l.Layer, [PlaceTypes.Homes], startMw: 1_000 * l.Scale, goalMw: 10_000 * l.Scale); var p = b.Places[1];
            b.Places[0].OfferMw = 20_000 * l.Scale; Link(b, b.Places[0].Cell, p.Cell); Link(b, b.Places[0].Cell, p.Cell);
            Run(b, 5); long before = p.Earned, money = 0, bonus = 0; int seconds = 0, news = 0, level = 1; bool steps = true;
            while (!p.Built && seconds < 9_999)
            {
                money += Run(b, 1); seconds++;
                if (p.Level != level) { steps &= p.Level == level + 1; level = p.Level; bonus += (long)p.DayMw * p.Site.Price / 60 * 2; }
            }
            while (b.News.TryDequeue(out var n)) { news++; steps &= n.place == p && n.level == news + 1; }
            Check($"{l.Name}: ein Ort wächst in {l.Minutes} Minuten ganz heran", Math.Abs(seconds - l.Minutes * 60) <= l.Minutes && steps && news == 9, $"{seconds / 60.0:0.0} min, {news} Level");
            long sold = p.Earned - before; int cents = (int)(money - bonus - sold);
            Check($"{l.Name}: jedes Level gibt genau einmal Bonus", Math.Abs(cents) <= 2 && p.PaidLevel == 10, $"{money} $ zusammen, {sold} $ für Strom, {bonus} $ Bonus");
            // Weg und wieder da: kein zweiter Bonus
            p.Size = Place.Full / 2; int again = 0; Run(b, l.Minutes * 40, () => { while (b.News.TryDequeue(out _)) again++; });
            Check($"{l.Name}: auch nicht, wenn er noch einmal wächst", p.Built && again == 0);
            Check($"{l.Name}: danach kennt man sein Klima", b.Learned.Contains(p.Site.Climate));
        }
        // Tempo durch Konkurrenten und Ansehen
        var c = Flat(Layer.Country, [PlaceTypes.Homes, PlaceTypes.Homes, PlaceTypes.Homes]); c.Places[0].OfferMw = 20_000;
        foreach (var p in c.Places.Skip(1)) Link(c, c.Places[0].Cell, p.Cell);
        (c.Places[1].GrowthPercent, c.Places[2].GrowthPercent, c.Places[2].RivalPermille) = (0, 50, 400); c.Places[3].RivalPermille = 1000; Run(c, 600);
        Check("Tempo und Anteil gelten je Ort", c.Places[1].Size == 0 && Math.Abs(c.Places[2].Size - (long)Place.Full * 300 / (c.Spec.Minutes * 60)) <= 1500 && Math.Abs(c.Places[2].DemandMw - c.Places[2].DayMw * 6 / 10) <= 3 && c.Places[3] is { DemandMw: 0, SuppliedMw: 0 }, $"{c.Places[2].Size}, {c.Places[2].DemandMw} von {c.Places[2].DayMw}");
    }

    static void Rules(Checker Check)
    {
        var w = Open(6); Alone(w); var b = w.Realm[Layer.Country]!;
        var same = b.Places.Skip(1).FirstOrDefault(p => b.Learned.Contains(p.Site.Climate)); var other = b.Places.Skip(1).First(p => !b.Learned.Contains(p.Site.Climate));
        long money = w.Money;
        Check("Ein Bauplan passt nur zum gleichen Klima", !Do(w, Layer.Country, CommandType.BoardCopy, other.Index) && !Do(w, Layer.Country, CommandType.BoardCopy, 0) && w.Money == money);
        b.Learned.Add(other.Site.Climate); long price = b.CopyCost(other);
        bool one = Do(w, Layer.Country, CommandType.BoardCopy, other.Index), two = Do(w, Layer.Country, CommandType.BoardCopy, other.Index), three = Do(w, Layer.Country, CommandType.BoardCopy, other.Index);
        Check("Er hat zwei Stufen, jede kostet gleich", one && two && !three && other.Copy == b.CopyLevels && w.Money == money - 2 * price && price == (long)other.Site.GoalMw * 30 / 100 * 140 * b.CostPercent / 100, $"{price:N0} $");
        Go(w, 10);
        Check("Damit hat der Ort ohne Leitung Strom", other.Connected && other.FullyLit && other.CopyLoad >= other.DemandMw && other.CleanMw == 0 && b.CopyMw(other) == other.Site.GoalMw * 6 / 10);
        // Gesetze
        foreach (var (law, bad, good) in new[] { (Law.NoCoal, StationKind.Coal, StationKind.Nuclear), (Law.NoNuclear, StationKind.Nuclear, StationKind.Coal), (Law.NoFossil, StationKind.Coal, StationKind.Nuclear), (Law.NoFossil, StationKind.Oil, StationKind.Nuclear), (Law.NoFossil, StationKind.Gas, StationKind.Battery) })
        {
            BoardMap map = null!;
            var c = Flat(Layer.Continent, [PlaceTypes.Homes], more: m =>
            {
                map = m; m.Places[1] = m.Places[1] with { Law = law };
                foreach (int cell in Enumerable.Range(0, m.Count)) if (m.X(cell) >= 9) m.Owner[cell] = 1;
                m.AddField(new Field(Deposit.Coal, [m.Cell(8, 5), m.Cell(9, 5), m.Cell(37, 5)], 1_000_000));
            });
            int here = bad == StationKind.Oil ? map.Cell(37, 8) : bad == StationKind.Gas ? map.Cell(12, 6) : map.Cell(10, 3), there = map.Cell(7, 3), free = bad is StationKind.Oil or StationKind.Gas ? here : map.Cell(10, 3);
            Check($"{law.Text()}: {bad.Spec().Name}", c.Why(bad, here) == BuildLimit.Law && c.Why(good, map.Cell(10, 3)) == BuildLimit.None && (bad == StationKind.Oil || c.Why(bad, there) == BuildLimit.None), $"{c.Why(bad, here)}, {good} {c.Why(good, map.Cell(10, 3))}, nebenan {c.Why(bad, there)}");
        }
        // Abstände und Nachbarn
        var d = Flat(Layer.Country, [PlaceTypes.Homes]);
        Put(d, StationKind.Hydro, 10, 2);
        Check("Staudämme brauchen Abstand und Gefälle", d.Why(StationKind.Hydro, d.Map.Cell(12, 2)) == BuildLimit.TooClose && d.Why(StationKind.Hydro, d.Map.Cell(13, 2)) == BuildLimit.None && d.Why(StationKind.Hydro, d.Map.Cell(20, 3)) == BuildLimit.NoRiver);
        Put(d, StationKind.Waste, 11, 14);
        Check("Müll gibt es nur einmal je Ort", d.Why(StationKind.Waste, d.Map.Cell(15, 14)) == BuildLimit.TooClose && d.Why(StationKind.Waste, d.Map.Cell(6, 14)) == BuildLimit.None && d.Why(StationKind.Waste, d.Map.Cell(20, 20)) == BuildLimit.NoTown);
        Check("Auf Orten wird nicht gebaut", Enumerable.Range(0, d.Map.Count).Where(c => d.PlaceAt(c) != null).All(c => d.Why(StationKind.Hub, c) == BuildLimit.Occupied) && Enumerable.Range(0, d.Map.Count).Count(c => d.PlaceAt(c) != null) == 18);
    }

    // ---- Prüfungen ----

    static void Exams(Checker Check)
    {
        const int notice = Board.ExamNotice / World.TicksPerSecond, length = Board.ExamLength / World.TicksPerSecond;
        var w = new World(16, 16, 2) { Money = 1_000_000_000 };
        Check("Das Land geht erst nach der Region auf", w.Do(CommandType.RealmOpen, 0) == 0 && w.Realm.Top == null && (w.Realm.RegionDone = true) && w.Do(CommandType.RealmOpen, 1) == 0 && w.Do(CommandType.RealmOpen, 0) == 1 && w.Do(CommandType.RealmOpen, 0) == 0);
        w.Realm.FactoryMw = 100_000_000;
        foreach (var l in Layers.All)
        {
            var b = w.Realm[l.Layer]!; bool last = l.Layer == Layer.Planet;
            Alone(w);
            Check($"{l.Name}: vorher keine Prüfung", b.Exam == ExamState.Locked && !b.ExamKnown && !Do(w, l.Layer, CommandType.BoardExam));
            Finish(b); foreach (var p in b.Places.Skip(2)) Do(w, l.Layer, CommandType.PlacePrice, p.Index, 0);
            var wind = l.Layer == Layer.Country ? new Station(StationKind.Wind, Enumerable.Range(0, b.Map.Count).First(c => b.Why(StationKind.Wind, c) == BuildLimit.None)) : null; if (wind != null) b.Add(wind);
            Go(w, 10);
            Check($"{l.Name}: bereit, sobald alle fertig sind", b.Exam == ExamState.Ready && b.AllBuilt && b.Places.All(p => p.FullyLit), $"{b.Exam}, {string.Join(" ", b.Places.Where(p => !p.FullyLit).Select(p => p.Name))}");
            Check($"{l.Name}: die nächste Ebene bleibt zu", last || w.Do(CommandType.RealmOpen, (int)l.Layer + 1) == 0);
            bool started = Do(w, l.Layer, CommandType.BoardExam), twice = Do(w, l.Layer, CommandType.BoardExam);
            Go(w, notice - 1); bool coming = b.Exam == ExamState.Coming; Go(w, 1);
            Check($"{l.Name}: angekündigt, dann läuft sie", started && !twice && coming && b.Exam == ExamState.Running && !Do(w, l.Layer, CommandType.BoardExam));
            // Einem Ort die Leitungen kappen
            Go(w, 100); var victim = b.Places[2]; var lines = b.Lines.Where(x => x.A == victim.Cell || x.B == victim.Cell).ToList();
            Check($"{l.Name}: gut versorgt bleibt es hell", b.ExamDark == 0 && b.ExamWorst == null);
            Cut(b, victim); Go(w, Board.ExamSlack + 1); bool stillOn = b.Exam == ExamState.Running; Go(w, 1);
            Check($"{l.Name}: zu lange dunkel, und sie ist vorbei", stillOn && b.Exam == ExamState.Failed && b.ExamWorst == victim && b.ExamWorstSeconds == Board.ExamSlack + 1 && b.ExamGapMw >= victim.Site.GoalMw / 2, $"{b.Exam}, {b.ExamDark} s, {b.ExamWorst?.Name} {b.ExamWorstSeconds} s, {b.ExamGapMw} MW");
            var again = SaveGame.Read(SaveGame.Write(w)).Realm[l.Layer]!;
            Check($"{l.Name}: nach dem Laden weiß man noch, woran es lag", again.Exam == ExamState.Failed && again.ExamWorst?.Index == victim.Index && again.ExamWorstSeconds == b.ExamWorstSeconds && again.ExamGapMw == b.ExamGapMw);
            foreach (var x in lines) Link(b, x.A, x.B);
            Go(w, 10);
            bool retry = Do(w, l.Layer, CommandType.BoardExam);
            Check($"{l.Name}: sie lässt sich wiederholen", retry && b.Exam == ExamState.Coming && b.ExamDark == 0 && b.ExamWorst == null && b.ExamGapMw == 0);
            int out_ = 0, longest = 0, calm = 0, windy = 0, storm = 0, together = 0; var broken = new HashSet<Line>(); var since = new Dictionary<Line, int>();
            Go(w, notice + length - 1, () =>
            {
                if (b.Exam != ExamState.Running) return;
                if (wind != null) { calm = Math.Max(calm, wind.Can); windy = Math.Max(windy, b.PeakMw(wind)); }
                storm = Math.Max(storm, b.SolarStorm(b.Now));
                var off = b.Lines.Where(x => x.OutUntil > b.Now).ToList();
                off = off.DistinctBy(x => x.Ends).ToList(); together = Math.Max(together, off.Count);
                foreach (var x in off) { broken.Add(x); out_++; since[x] = since.GetValueOrDefault(x) + 1; longest = Math.Max(longest, since[x]); }
            });
            bool nearly = b.Exam == ExamState.Running; Go(w, 1);
            Check($"{l.Name}: einen Tag durchgehalten, geschafft", nearly && b.Exam == ExamState.Passed && b.ExamDark == 0 && !Do(w, l.Layer, CommandType.BoardExam), $"{b.Exam}, {b.ExamDark} s dunkel");
            if (l.Layer == Layer.Country) Check("Dunkelflaute: der Wind ist fast weg", calm <= windy * 8 / 100 && b.Weather.Wind(b.Map.X(wind!.Cell), b.Map.Y(wind.Cell), b.Now) >= 0, $"höchstens {calm} von {windy} MW");
            if (l.Layer == Layer.Continent) Check("Belastungsprobe: eine Fernleitung nach der anderen fällt aus, reihum jede", together == 1 && broken.Count == 7 && longest == 5 * 25 && broken.All(x => x.Far), $"{broken.Count} Leitungen, höchstens {longest} s, {together} zugleich");
            if (last) Check("Ein Tag für alle: mittendrin tobt der Sonnensturm", storm == 1000);
            else Check($"{l.Name}: jetzt geht die nächste Ebene auf", w.Do(CommandType.RealmOpen, (int)l.Layer + 1) == 1 && w.Do(CommandType.RealmOpen, (int)l.Layer + 1) == 0);
        }
    }

    /// <summary>Kontinent mitten in der Prüfung, alle Orte fertig, die Heimat hat Strom im Überfluss.</summary>
    static Board Tested(int places, Action<Board> build, int goalMw = 40_000)
    {
        var b = Flat(Layer.Continent, Enumerable.Repeat(PlaceTypes.Homes, places).ToArray(), goalMw, goalMw, m => { for (int c = 0; c < m.Count; c++) m.Owner[c] = (byte)Math.Clamp((m.X(c) + 0) / 9, 0, places); });
        b.Places[0].OfferMw = 4_000_000; foreach (var p in b.Places) p.Size = Place.Full;
        build(b); Run(b, 5); if (!b.StartExam()) throw new Exception("Prüfung startet nicht");
        Run(b, Board.ExamNotice / World.TicksPerSecond);
        return b;
    }

    /// <summary>Kontinent und Planet: was bei Ausfall und Sturm mit den Leitungen geschieht, und dass man sich nicht darum herummogeln kann.</summary>
    static void Outages(Checker Check)
    {
        int Hub(Board b, int x, int y) { int c = b.Map.Cell(x, y); b.Add(new Station(StationKind.Hub, c)); return c; }
        {   // Immer die vollste, die noch nicht dran war. 45 Fernleitungen, die wichtigen zuletzt gebaut
            var b = Tested(3, b =>
            {
                for (int i = 0; i < 40; i++) { int x = i % 20, y = 20 + 2 * (i / 20) + 1; b.Add(new Station(StationKind.Institute, b.Map.Cell(x, y)) { Level = 1 + i % 3 }); Link(b, b.Places[0].Cell, b.Map.Cell(x, y)); }
                foreach (var p in b.Places.Skip(1)) Link(b, b.Places[0].Cell, p.Cell); Link(b, b.Places[1].Cell, b.Places[2].Cell); Link(b, b.Places[2].Cell, b.Places[3].Cell);
            });
            var order = new List<Line>(); bool fullest = true; Dictionary<Line, int> flows = b.Lines.ToDictionary(l => l, l => Math.Abs(l.Flow));
            Run(b, 1_199, () => { if (b.Broken is { } l && (order.Count == 0 || order[^1] != l)) { fullest &= flows.Where(f => f.Key.Far && !order.Contains(f.Key)).All(f => f.Value <= flows[l]); order.Add(l); } flows = b.Lines.ToDictionary(l => l, l => Math.Abs(l.Flow)); });
            Check("Es fällt immer die Leitung aus, durch die am meisten fließt, jede nur einmal", fullest && order.Count == 30 && order.Distinct().Count() == 30 && order.Take(3).All(l => b.PlaceAt(l.A) != null && b.PlaceAt(l.B) != null), $"{order.Count} Ausfälle, zuerst {string.Join(", ", order.Take(3).Select(l => $"{b.PlaceAt(l.A)?.Name} nach {b.PlaceAt(l.B)?.Name}"))}");
        }
        {   // Abreißen und neu bauen ändert am Ausfall nichts, auch nicht mit Laden dazwischen
            var w = Finished(3, Layer.Continent); var b = w.Realm.Top!; var l = Layer.Continent; Go(w, 5); Do(w, l, CommandType.BoardExam);
            while (b.Broken == null) Go(w, 1); Go(w, 3);
            var (x, y) = (b.Broken.A, b.Broken.B); long until = b.Broken.OutUntil;
            Do(w, l, CommandType.BoardCut, x, y); Go(w, 1); w = SaveGame.Read(SaveGame.Write(w)); w.Realm.Research.Off = true; w.Realm.Refit(); b = w.Realm.Top!;
            Link(b, x, y); var again = b.Lines[^1]; Go(w, 1); bool still = again.OutUntil >= until && again.Flow == 0 && again.Limit == 0 && b.Broken == again;
            Go(w, 25); Check("Eine ausgefallene Leitung bleibt es, auch frisch gebaut", still && again.Limit > 0, $"{(again.OutUntil - until) / World.TicksPerSecond} s länger als ohne Abriss");
            var whole = b.Lines.Where(o => o.Far && o.Flow != 0 && o.OutUntil <= b.Now).MaxBy(o => Math.Abs(o.Flow))!; (x, y) = (whole.A, whole.B); int dark = b.ExamDark;
            Do(w, l, CommandType.BoardCut, x, y); Link(b, x, y); again = b.Lines[^1]; Go(w, 1); bool off = again.Limit == 0; Go(w, 25);
            Check("Wer eine Leitung mitten in der Prüfung austauscht, hat sie so lange nicht", off && again.Limit > 0);
            // Auch das kurze Kabel dahinter abzuklemmen, wenn gleich etwas ausfällt, hilft nicht
            int Dodge(bool dodge)
            {
                var c = Tested(1, b => { int one = Hub(b, 11, 14); Link(b, b.Places[0].Cell, one); Link(b, one, b.Places[1].Cell); }, 40_000); int hub = c.Map.Cell(11, 14), home = c.Places[1].Cell;
                Run(c, 400, () =>
                {
                    int s = (int)((c.Now - c.ExamStart) / World.TicksPerSecond % 40);
                    if (dodge && s == 8) c.RemoveLine(LineKind.Power, hub, home);
                    if (dodge && s == 10) Link(c, hub, home);
                });
                return c.ExamDark;
            }
            Check("Wer das Kabel dahinter kurz abklemmt, entgeht dem Ausfall nicht", Dodge(true) == Dodge(false) && Dodge(false) == Board.ExamSlack + 1, $"{Dodge(true)} s und {Dodge(false)} s dunkel");
            // Vor der Prüfung ist das natürlich egal
            var n = Finished(3, Layer.Continent); var c = n.Realm.Top!; Go(n, 5); Do(n, l, CommandType.BoardCut, x, y); Link(c, x, y); Go(n, 1);
            Check("Außerhalb der Prüfung trägt eine neue Leitung sofort", c.Lines[^1].Limit > 0);
        }
        {   // Eine Kette aus kurzen Stücken fällt aus wie eine lange Leitung
            int Dark(Action<Board> build, out int breaks, int goalMw = 40_000) { var b = Tested(1, build, goalMw); int n = 0; Line? was = null; Run(b, 200, () => { if (b.Broken != null && b.Broken != was) n++; was = b.Broken; }); breaks = n; return b.ExamDark; }
            int direct = Dark(b => Link(b, b.Places[0].Cell, b.Places[1].Cell), out _);
            int chain = Dark(b => { int one = Hub(b, 7, 14), two = Hub(b, 10, 14); Link(b, b.Places[0].Cell, one); Link(b, one, two); Link(b, two, b.Places[1].Cell); }, out _);
            int batteries = Dark(b => { int[] at = [b.Places[0].Cell, b.Map.Cell(6, 14), b.Map.Cell(7, 14), b.Map.Cell(9, 14), b.Map.Cell(11, 14), b.Places[1].Cell]; foreach (int c in at[1..^1]) b.Add(new Station(StationKind.Institute, c)); for (int i = 1; i < at.Length; i++) Link(b, at[i - 1], at[i]); }, out _);
            int two = Dark(b => { int one = Hub(b, 9, 18); Link(b, b.Places[0].Cell, b.Places[1].Cell); Link(b, b.Places[0].Cell, one); Link(b, one, b.Places[1].Cell); }, out int tested);
            Check("Eine Kette aus kurzen Leitungen fällt aus wie eine lange", direct == Board.ExamSlack + 1 && chain == direct && batteries == direct, $"{direct} s, {chain} s und {batteries} s dunkel");
            Check("Mit einem zweiten Weg bleibt es hell", two == 0 && tested >= 4, $"{two} s dunkel bei {tested} Ausfällen");
            int near = Dark(b => { b.Places[0].OfferMw = 0; foreach (int x in new[] { 11, 15 }) { var s = new Station(StationKind.Nuclear, b.Map.Cell(x, 16)); b.Add(s); Link(b, s.Cell, b.Places[1].Cell); } }, out int none, 45_000);
            Check("Ein Kraftwerk direkt am Ort hängt an keiner Fernleitung", near == 0 && none == 0, $"{near} s dunkel, {none} Ausfälle");
        }
        {   // Der Sonnensturm drückt auf die ganze Strecke, egal wie viele Umspannwerke darin stehen
            long Storm(bool chain)
            {
                var b = Flat(Layer.Planet, [PlaceTypes.Computing], 4_000_000, 4_000_000, m => { for (int c = 0; c < m.Count; c++) m.Owner[c] = (byte)(m.X(c) < 10 ? 0 : 1); m.Places[1] = m.Places[1] with { X = 16 }; });
                b.Places[0].OfferMw = 90_000_000; int[] at = chain ? [b.Places[0].Cell, Hub(b, 8, 14), Hub(b, 12, 14), b.Places[1].Cell] : [b.Places[0].Cell, b.Places[1].Cell];
                for (int i = 1; i < at.Length; i++) Link(b, at[i - 1], at[i]);
                long calm = 0, least = long.MaxValue; for (int s = 0; s < 3_000; s++) { Run(b, 1); calm = Math.Max(calm, b.SuppliedMw); least = Math.Min(least, b.SuppliedMw); }
                return calm == 0 ? -1 : least * 100 / calm;
            }
            Check("Der Sonnensturm trifft auch eine Kette aus kurzen Leitungen", Storm(false) is 55 or 54 && Storm(true) == Storm(false), $"{Storm(false)} % und {Storm(true)} % kommen durch");
        }
    }

    // ---- Tricks, die nichts bringen sollen ----

    static void Tricks(Checker Check)
    {
        {   // Fertigen Ort als Region übernehmen: Anzeige und Start sagen dasselbe
            var w = Finished(4, Layer.Country); var b = w.Realm[Layer.Country]!; Go(w, 5);
            bool ready = b.Exam == ExamState.Ready && b.CanStartExam; var alone = b.Places[3];
            b.RemoveLine(LineKind.Power, b.Places[0].Cell, alone.Cell); b.TakeOver(alone); bool now = b.CanStartExam; Go(w, 3);
            Check("Dass es die Prüfung gibt, weiß man danach noch, auch nach dem Laden", b.ExamKnown && SaveGame.Read(SaveGame.Write(w)).Realm[Layer.Country]!.ExamKnown);
            Check("Wer einen fertigen Ort neu anfängt, ist nicht mehr bereit", ready && !now && b.Exam == ExamState.Locked && !Do(w, Layer.Country, CommandType.BoardExam), $"{b.Exam}");
            {   // Stände von früher haben dieses Feld nicht. Lief die Prüfung schon einmal, weiß man es trotzdem
                var d = b.Save(); (long known, d.Exam[1]) = (d.Exam[8], 0);
                Check("Alte Stände: Nur eine Prüfung, die schon lief, ist bekannt", known == 1 && !Board.Load(4, Layer.Country, d with { Exam = d.Exam[..8] }).ExamKnown && Board.Load(4, Layer.Country, d with { Exam = [d.Exam[0], 5_000, .. d.Exam[2..8]] }).ExamKnown);
            }
            {   // „Wächst noch“ heißt: Man muss nur warten
                var m = w.Realm.Rivals; bool own = m.Grows(b, alone); var p = b.Places[4]; p.Size = Place.Full / 2;
                b.RemoveLine(LineKind.Power, b.Places[0].Cell, p.Cell); Go(w, 3); int size = p.Size; Go(w, 5); bool still = p.Size == size && !m.Grows(b, p);
                Link(b, b.Places[0].Cell, p.Cell); if (p.Type.Lines > 1) Link(b, b.Places[0].Cell, p.Cell); Go(w, 3); size = p.Size; Go(w, 5);
                Check("Ohne Leitung wächst ein Ort nicht, mit ihr schon, und so steht es da", !own && still && p.Size > size == m.Grows(b, p), $"{p.Name}: {p.Limit}, {size} auf {p.Size}"); p.Size = Place.Full;
            }
            alone.Size = Place.Full; Go(w, 2);
            Check("Ist er wieder fertig, geht es weiter", b.Exam == ExamState.Ready && b.CanStartExam && Do(w, Layer.Country, CommandType.BoardExam) && b.Exam == ExamState.Coming, $"{b.Exam}");
            // Auch in der Pause stimmt die Anzeige: Wer allen die Leitung kappt, hat keine Kunden mehr
            w = Finished(5, Layer.Country); b = w.Realm[Layer.Country]!; Go(w, 5); int agreed = 0, asked = 0, yes = 0;
            for (int i = 1; i < b.Places.Count; i++)
            {
                Do(w, Layer.Country, CommandType.BoardCut, b.Places[0].Cell, b.Places[i].Cell);
                bool shown = b.CanStartExam, went = SaveGame.Read(SaveGame.Write(w)) is var twin && Do(twin, Layer.Country, CommandType.BoardExam);
                asked++; if (shown == went) agreed++; if (went) yes++;
            }
            Check("Angezeigt wird genau das, was beim Start gilt, auch ohne dass die Zeit läuft", agreed == asked && yes > 0 && yes < asked, $"{agreed} von {asked}, {yes} mal ja");
        }
        {   // Ohne Geld laufen die Kosten weiter
            World Costly(long money)
            {
                var w = Open(8, Layer.Country, money, 0); Alone(w); var b = w.Realm[Layer.Country]!; w.Realm.Research.Off = false;
                // Ein Institut mit Vorrang, das ein Gaskraftwerk für sich allein hat, kostet nur
                int well = b.Map.Fields.First(f => f.Kind == Deposit.Gas).Cells[0]; var dry = Enumerable.Range(0, b.Map.Count).Where(c => c != well && b.PlaceAt(c) == null && b.StationAt(c) == null).Take(2).ToList();
                foreach (var (k, c) in new[] { (StationKind.GasWell, well), (StationKind.Gas, dry[0]), (StationKind.Institute, dry[1]) }) b.Add(new Station(k, c) { Level = 3 });
                b.AddLine(new Line(LineKind.Pipe, well, dry[0], 500)); b.AddLine(new Line(LineKind.Power, dry[0], dry[1], 500)); b.AddLine(new Line(LineKind.Power, b.Places[0].Cell, b.Places[1].Cell, 500));
                Do(w, Layer.Country, CommandType.BoardResearch, (int)LabMode.First, 1);
                return w;
            }
            var (rich, poor) = (Costly(1_000_000), Costly(0)); long most = 0;
            Go(rich, 300); Go(poor, 300, () => most = Math.Max(most, poor.Money));
            long cost = 1_000_000 - rich.Money;
            Check("Ohne Geld bleiben die laufenden Kosten offen", cost > 1_000 && poor.Money == 0 && most == 0 && poor.Realm.Owed == cost, $"{cost} $ Kosten, {poor.Realm.Owed} $ offen");
            Check("Offene Kosten stehen im Spielstand", SaveGame.Read(SaveGame.Write(poor)).Realm.Owed == cost);
            foreach (var w in new[] { rich, poor }) w.Realm.FactoryMw = 50_000; // ab jetzt gibt es billigen Strom
            bool slower = true; int paying = 0; long before = 0;
            Go(poor, 1_200, () => { if (poor.Realm.Owed > 0) { paying++; slower &= poor.Money >= before; before = poor.Money; } }); Go(rich, 1_200);
            Check("Sie gehen von den nächsten Einnahmen ab, dann ist alles bezahlt", poor.Realm.Owed == 0 && paying > 5 && slower && rich.Money - 1_000_000 == poor.Money, $"nach {paying} s, mit Geld {rich.Money - 1_000_000:N0} $, ohne {poor.Money:N0} $");
            // Wer lange nichts tut, steht nicht ewig in der Kreide
            var idle = Costly(0); Go(idle, 3_000); long owed = idle.Realm.Owed; Go(idle, 300);
            Check("Mehr als einen Tag Kosten sammelt sich nicht an", owed <= cost * 5 && idle.Realm.Owed <= cost * 5, $"{owed} dann {idle.Realm.Owed} $ bei {cost / 5} $ je Minute");
        }
        {   // Bonus und Einkommen beim Wachsen
            var b = Flat(Layer.Country, [PlaceTypes.Homes]); var p = b.Places[1]; b.Places[0].OfferMw = 30_000; Link(b, b.Places[0].Cell, p.Cell); Link(b, b.Places[0].Cell, p.Cell); p.RivalPermille = 600;
            Run(b, 30); long money = 0, sold = p.Earned, worst = 0; int level = 1, news = 0; long bonus = 0;
            for (int i = 0; i < 4_300; i++)
            {
                money += Run(b, 1);
                if (p.Level != level) { level = p.Level; news++; bonus += (long)p.DayMw * 4 / 10 * p.Site.Price / 30; }
                worst = Math.Max(worst, b.IncomePerMinute - (long)p.YourDayMw * p.Site.Price / 60);
            }
            Check("Der Bonus zählt nur deine Kunden", p.Built && news == 9 && Math.Abs(money - bonus - (p.Earned - sold)) <= 12, $"{money} $ zusammen, {p.Earned - sold} $ für Strom, {bonus} $ Bonus");
            Check("Er steht nicht im laufenden Einkommen", worst <= (long)p.YourDayMw * p.Site.Price / 60 / 50, $"höchstens {worst} $ zu viel");
        }
        {   // In der Pause ganz wild bauen, umbauen, abreißen und neu starten: Davon wird niemand reicher, kein Vorkommen voller und nichts wächst
            int went = 0; string wrong = "";
            for (int seed = 1; seed <= 16 && wrong == ""; seed++)
            {
                var r = new Random(seed); var w = Wild(seed + 100, r, 40, (Layer)(seed % 3));
                for (int i = 0; i < 6; i++) w.Realm.Depot.Put(FreightRules.Parts.ElementAt(r.Next(FreightRules.Parts.Count())).Item, r.Next(20_000), 0);
                Go(w, 2 + r.Next(200)); w.Money = 1_000_000_000_000;
                long[] Now() => [w.Money + w.Realm.Depot.Value + w.Realm.Boards.Sum(b => b.Stations.Sum(b.RefundOf)), w.Realm.Boards.Sum(b => b.Map.Fields.Sum(f => f.Left)), w.Realm.Boards.Sum(b => b.OilStock + b.Stations.Where(s => s.Spec.IsStore || s.Kind == StationKind.Hydro).Sum(s => s.Stock)),
                    w.Realm.Boards.Sum(b => b.Places.Sum(p => (long)p.Size)), w.Realm.Boards.Sum(b => (long)b.Satellites), w.Realm.Boards.Sum(b => b.Study)];
                var was = Now();
                for (int i = 0; i < 600 && wrong == ""; i++)
                {
                    if (!Act(w, r, (Layer)r.Next(3))) continue;
                    went++; var now = Now(); for (int k = 0; k < now.Length; k++) if (now[k] > was[k]) wrong = $"Seed {seed}, Schritt {i}, Wert {k}: {was[k]} zu {now[k]}";
                    was = now;
                    if (r.Next(60) == 0) w = SaveGame.Read(SaveGame.Write(w));
                }
            }
            Check("In der Pause gibt es nichts umsonst", wrong == "", $"{went} Befehle; {wrong}");
        }
        {   // Satelliten brauchen einen Bahnhof
            var w = Open(4); Alone(w); var b = w.Realm[Layer.Planet]!; var l = Layer.Planet;
            int Cell(StationKind k) => Enumerable.Range(0, b.Map.Count).First(c => b.Why(k, c) == BuildLimit.None);
            int port = Cell(StationKind.SpacePort); Do(w, l, CommandType.BoardBuild, port, (int)StationKind.SpacePort); int other = Cell(StationKind.SpacePort); Do(w, l, CommandType.BoardBuild, other, (int)StationKind.SpacePort);
            for (int i = 0; i < 30; i++) { Do(w, l, CommandType.BoardAct, port, (int)Realm.Act.Launch); Go(w, Board.LaunchSeconds + 1); }
            int up = b.Satellites, both = b.SkyMw; Do(w, l, CommandType.BoardRemove, other); int one = b.SkyMw; Do(w, l, CommandType.BoardRemove, port);
            Check("Abgerissene Bahnhöfe steuern nichts, die Satelliten bleiben oben", up == 24 && b.Satellites == 24 && one == both / 2 && b.SkyMw == 0 && !b.CanLaunch, $"{up}, {both} dann {one} dann {b.SkyMw} MW");
            Do(w, l, CommandType.BoardBuild, port, (int)StationKind.SpacePort); bool more = b.CanLaunch; int again = b.SkyMw; Do(w, l, CommandType.BoardBuild, other, (int)StationKind.SpacePort);
            Check("Neu gebaut liefern sie wieder, mehr werden es so nicht", !more && again == one && b.SkyMw == both && !b.CanLaunch, $"{again} dann {b.SkyMw} MW");
        }
    }

    // ---- Karten ----

    static void Maps(Checker Check)
    {
        var missing = new SortedDictionary<string, int>(); var wrong = new SortedDictionary<string, int>(); string first = ""; int maps = 0;
        var gate = new object();
        Climate[] homes = [Climate.Meadow, Climate.Desert, Climate.Mountains];
        Parallel.For(0, _maps * homes.Length, n =>
        {
            int seed = n / homes.Length + 1; var home = homes[n % homes.Length]; int mw = 60_000 / 7;
            foreach (var l in Layers.All)
            {
                var m = BoardGenerator.Generate(seed, l.Layer, home, mw);
                var b = new Board(seed, m); mw = m.Places.Sum(p => p.GoalMw);
                var bad = new List<string>();
                if (m.Places.Count != l.Places) bad.Add($"{m.Places.Count} Orte");
                if (b.Places.Any(p => m.IsWater(p.Cell) || m.Ground[p.Cell] == Ground.Mountain || m.River[p.Cell] > 0)) bad.Add("Ort im Wasser oder am Berg");
                if (b.Places.Any(p => b.PlaceAt(p.Cell) != p || m.Around(p.Cell).Any(c => b.PlaceAt(c) != p))) bad.Add("Orte überdecken sich");
                if (b.Places.Any(p => m.Owner[p.Cell] != p.Index)) bad.Add("Ort gehört sich nicht selbst");
                if (b.Places.Any(p => p.Site.GoalMw <= 0 || p.Site.StartMw <= 0 || p.Site.Price < 40)) bad.Add("Ort ohne Bedarf oder Preis");
                if (m.Places.Select(p => p.Name).Distinct().Count() != m.Places.Count) bad.Add("Name doppelt");
                if (m.Places[0].Climate != home && l.Layer != Layer.Planet) bad.Add("Heimat hat ein anderes Klima");
                int far = Unreachable(b); if (far > 0) bad.Add("Ort nicht erreichbar");
                // Was die Startregion hergibt: mindestens drei Arten, die nicht mehr kosten als das erste Kraftwerk dieser Ebene
                int near = Stations.All.Count(s => s.Buildable && s.MakesPower && !s.IsStore && s.On.Contains(l.Layer) && m.Around(b.Places[0].Cell, LineRules.MaxCells).Any(c => m.Distance(c, b.Places[0].Cell) <= LineRules.MaxCells * 100 && b.Why(s.Kind, c) == BuildLimit.None && b.Quote(s.Kind, c).Cost <= 160_000L * l.Scale));
                if (near < 3) bad.Add($"nur {near} bezahlbare Arten bei der Heimat");
                var none = new List<string>();
                if (l.Layer != Layer.Planet) foreach (var f in m.Fields) if (f.Kind == Deposit.Gas) { f.Left = 0; break; } // für den Wasserstoff
                foreach (var s in Stations.All) if (s.Buildable && s.On.Contains(l.Layer) && !Enumerable.Range(0, m.Count).Any(c => b.Why(s.Kind, c) == BuildLimit.None)) none.Add($"{l.Name}: {s.Name}");
                lock (gate)
                {
                    maps++;
                    foreach (string x in none) missing[x] = missing.GetValueOrDefault(x) + 1;
                    foreach (string x in bad) { wrong[$"{l.Name}: {x}"] = wrong.GetValueOrDefault($"{l.Name}: {x}") + 1; if (first == "") first = $"zuerst Karte {seed} {home}"; }
                }
            }
        });
        Check("Jede Karte hat alle Orte, erreichbar und mit bezahlbarem Anfang", wrong.Count == 0, wrong.Count == 0 ? $"{maps} Karten" : $"{maps} Karten, {first}: {string.Join("; ", wrong.Select(x => $"{x.Value} mal {x.Key}"))}");
        Check("Fast jedes Werk passt irgendwo hin", missing.Values.All(n => n <= maps / 3 / 10), missing.Count == 0 ? "überall alle" : string.Join("; ", missing.Select(x => $"{x.Key} fehlt auf {x.Value} von {maps / 3}")));
        // Der Heimatkontinent sieht auf der Kugel aus wie auf seiner eigenen Karte
        int fields = 0, coast = 0, ground = 0;
        for (int n = 0; n < _maps * homes.Length; n++)
        {
            var (k, p) = (BoardGenerator.Generate(n / homes.Length + 1, Layer.Continent, homes[n % homes.Length], 60_000), BoardGenerator.Generate(n / homes.Length + 1, Layer.Planet, homes[n % homes.Length], 400_000));
            foreach (var g in Enumerable.Range(0, k.Count).GroupBy(c => p.Cell((int)Math.Floor((k.LonOf(k.X(c)) - p.Lon + 180) * p.Width / 360), (int)Math.Floor((90 - k.LatOf(k.Y(c))) * p.Height / 180))))
            {
                if (g.Count() < 51 * PlanetShape.SinCos(p.LatOf(p.Y(g.Key))).Cos * 0.6) continue;
                fields++; bool wet = g.Count(k.IsWater) * 2 >= g.Count();
                if (wet == p.IsWater(g.Key)) coast++;
                var most = g.Where(c => k.IsWater(c) == wet).GroupBy(c => k.Ground[c]).Max(x => x.Count());
                if (g.Count(c => k.Ground[c] == p.Ground[g.Key]) == most || p.Ground[g.Key] == Ground.Hills && g.Count(c => k.Ground[c] == Ground.Mountain) == most) ground++;
            }
        }
        Check("Der Heimatkontinent hat auf der Kugel dasselbe Gelände wie auf seiner Karte", fields > 20 * _maps && coast == fields && ground == fields, $"{fields} Felder, Küste stimmt bei {coast * 100 / fields} %, Gelände bei {ground * 100 / fields} %");
        bool same = true;
        foreach (var l in Layers.All) for (int seed = 1; seed <= 5; seed++) { var (a, c) = (BoardGenerator.Generate(seed, l.Layer, Climate.Desert, 9_000), BoardGenerator.Generate(seed, l.Layer, Climate.Desert, 9_000)); same &= a.Pack().SequenceEqual(c.Pack()) && a.Places.SequenceEqual(c.Places) && a.Fields.Select(f => f.Max).SequenceEqual(c.Fields.Select(f => f.Max)); }
        Check("Dieselbe Welt, dieselbe Karte", same);
    }

    /// <summary>So viele Orte lassen sich auch mit Umspannwerken nicht an die Heimat anschließen.</summary>
    static int Unreachable(Board b)
    {
        var left = Enumerable.Range(0, b.Map.Count).Where(c => b.PlaceAt(c) is { } p ? p.Cell == c : b.Why(StationKind.Hub, c) == BuildLimit.None).ToList();
        var queue = new Queue<int>([b.Places[0].Cell]); left.Remove(b.Places[0].Cell);
        while (queue.TryDequeue(out int at)) left.RemoveAll(c => { if (b.Map.Distance(at, c) > LineRules.MaxCells * 100) return false; queue.Enqueue(c); return true; });
        return left.Count(c => b.PlaceAt(c) != null);
    }

    // ---- Befehle und Geld ----

    static void Nonsense(Checker Check)
    {
        int tried = 0, went = 0; string wrong = "";
        for (int seed = 1; seed <= 12 && wrong == ""; seed++)
        {
            var r = new Random(seed); var w = Wild(seed, r, 40, (Layer)(seed % 3)); Go(w, 2);
            int[] odd = [int.MinValue, -1, 0, 1, 7, 28, 29, 255, 1231, 1232, 1568, 65_536, int.MaxValue];
            CommandType[] types = [.. Enum.GetValues<CommandType>().Where(t => t is >= CommandType.RealmOpen and <= CommandType.BoardResearch or >= CommandType.PlacePrice and <= CommandType.Partner)];
            int One() => r.Next(3) == 0 ? odd[r.Next(odd.Length)] : r.Next(4) == 0 ? r.Next(int.MinValue, int.MaxValue) : r.Next(1_600);
            ulong sum = w.Checksum();
            for (int i = 0; i < 400; i++)
            {
                if (r.Next(12) == 0) { w.Money = r.Next(3) == 0 ? 1_000_000_000_000 : r.Next(60_000); sum = w.Checksum(); }
                var type = types[r.Next(types.Length)]; int a = One(), b = One(), c = r.Next(3) == 0 ? One() : r.Next(16);
                tried++; long money = w.Money, balance = w.Realm.Balance;
                try
                {
                    bool ok = r.Next(4) == 0 ? Act(w, r, (Layer)r.Next(3)) : w.Do(type, a, b, c: c) > 0; ulong now = w.Checksum(); // dazwischen auch Vernünftiges
                    if (!ok && now != sum) wrong = $"{type} {a} {b} {c} sagt nein und ändert trotzdem etwas";
                    if (ok) went++;
                    if (w.Money < 0 || w.Money - money != w.Realm.Balance - balance) wrong = $"{type} {a} {b} {c}: Geld {money} zu {w.Money}, Bilanz {balance} zu {w.Realm.Balance}";
                    sum = now;
                }
                catch (Exception e) { wrong = $"{type} {a} {b} {c}: {e}"; }
                if (wrong != "") break;
            }
            Go(w, 5);
        }
        Check("Unsinnige Befehle ändern nichts und stürzen nicht ab", wrong == "", $"{tried} Befehle, {went} gingen; {wrong}");
        // Gezielt daneben
        var v = Open(1, Layer.Country); Go(v, 1); var land = v.Realm[Layer.Country]!; int coal = (int)StationKind.Coal;
        int dry = Enumerable.Range(0, land.Map.Count).First(c => land.Why(StationKind.Wind, c) == BuildLimit.None), sea = Enumerable.Range(0, land.Map.Count).First(c => land.Map.Ground[c] == Ground.Sea);
        ulong before = v.Checksum(); int home = land.Places[0].Cell;
        (CommandType, int, int, int)[] all =
        [
            (CommandType.BoardBuild, dry, (int)StationKind.Wind, 1), (CommandType.BoardBuild, dry, (int)StationKind.Wind, 3), (CommandType.BoardBuild, dry, (int)StationKind.Wind, 16), (CommandType.BoardBuild, dry, (int)StationKind.Wind, -8), (CommandType.BoardBuild, dry, (int)StationKind.Fusion, 0),
            (CommandType.BoardBuild, dry, (int)StationKind.Home, 0), (CommandType.BoardBuild, dry, (int)StationKind.Copy, 0), (CommandType.BoardBuild, dry, (int)StationKind.HeatStore, 0), (CommandType.BoardBuild, sea, coal, 0), (CommandType.BoardBuild, home, (int)StationKind.Hub, 0),
            (CommandType.BoardRemove, dry, 0, 0), (CommandType.BoardRemove, home, 0, 0), (CommandType.BoardUpgrade, home, 0, 0), (CommandType.BoardJoin, home, home, 0), (CommandType.BoardJoin, home, dry, 0), (CommandType.BoardJoin, home, land.Places[^1].Cell, 0), (CommandType.BoardJoin, home, land.Places[1].Cell, 8),
            (CommandType.BoardCut, home, land.Places[1].Cell, 0), (CommandType.BoardUpgradeLine, home, land.Places[1].Cell, 0), (CommandType.BoardCopy, 0, 0, 0), (CommandType.BoardCopy, 99, 0, 0), (CommandType.BoardAct, home, 0, 0), (CommandType.BoardAct, dry, 99, 0), (CommandType.BoardExam, 0, 0, 0), (CommandType.RealmOpen, 0, 0, 0), (CommandType.RealmOpen, 2, 0, 0), (CommandType.RealmOpen, 7, 0, 0),
        ];
        var passed = all.Where(c => v.Do(c.Item1, c.Item2, c.Item3, c: c.Item4) != 0).ToList();
        Check("Was nicht geht, geht nicht", passed.Count == 0 && v.Checksum() == before, string.Join("; ", passed));
        v.Money = 0; before = v.Checksum();
        Check("Ohne Geld geht nichts", Stations.All.All(s => Enumerable.Range(0, land.Map.Count).Where(c => land.Why(s.Kind, c) == BuildLimit.None).Take(3).All(c => !Do(v, Layer.Country, CommandType.BoardBuild, c, (int)s.Kind))) && v.Checksum() == before);
    }

    static void Money(Checker Check)
    {
        // Was man hat plus was man beim Abreißen bekäme, darf durch Bauen allein nie mehr werden
        int acts = 0; string wrong = ""; long spent = 0;
        for (int seed = 1; seed <= 40 && wrong == ""; seed++)
        {
            var r = new Random(seed); var w = Open(seed, (Layer)(seed % 3)); Alone(w);
            var b = w.Realm.Top!; var l = b.Spec.Layer; if (seed % 4 == 0) foreach (var f in b.Map.Fields) f.Left = 0;
            long start = w.Money, worth = w.Money + b.Stations.Sum(b.RefundOf);
            for (int i = 0; i < 150; i++)
            {
                if (i == 75) foreach (var f in b.Map.Fields) f.Left = 0;
                bool ok = Act(w, r, l); long now = w.Money + b.Stations.Sum(b.RefundOf);
                if (ok) acts++;
                if (now > worth) wrong = $"Karte {seed}, Zug {i}: aus {worth} wird {now}";
                if (w.Money - start != w.Realm.Balance) wrong = $"Karte {seed}: Kasse {w.Money - start}, Bilanz {w.Realm.Balance}";
                worth = now;
            }
            foreach (var s in b.Stations.ToList()) Do(w, l, CommandType.BoardRemove, s.Cell);
            spent += start - w.Money; if (w.Money > start || b.Stations.Count > 0) wrong = $"Karte {seed}: am Ende {w.Money - start} mehr";
        }
        Check("Bauen, umbauen und abreißen bringt nie Gewinn", wrong == "" && acts > 1_500 && spent > 0, $"{acts} Züge, {wrong}");
        // Mit der Zeit: Kasse und Bilanz laufen gleich, auch ohne Geld
        for (int seed = 1; seed <= 8 && wrong == ""; seed++)
        {
            var r = new Random(seed); var w = Wild(seed, r, 60); w.Money = seed % 2 == 0 ? 0 : 5_000_000; long gap = w.Money - w.Realm.Balance;
            Go(w, 200, () => { if (r.Next(5) == 0) Act(w, r, (Layer)r.Next(3)); if (w.Money < 0 || w.Money - w.Realm.Balance != gap) wrong = $"Karte {seed}: Kasse {w.Money}, Bilanz {w.Realm.Balance}"; });
        }
        Check("Die Bilanz stimmt mit der Kasse überein", wrong == "", wrong);
        // Leitungen: von beiden Seiten gleich teuer, über Wasser teurer, im Ort frei
        var m = Open(5, Layer.Planet); int uneven = 0, pairs = 0; var rnd = new Random(5);
        foreach (var b in m.Realm.Boards)
            for (int i = 0; i < 4_000; i++) { int x = rnd.Next(b.Map.Count), y = rnd.Next(b.Map.Count); if (x == y || b.Map.Distance(x, y) > 1_200) continue; pairs++; if (b.LineCost(LineKind.Power, x, y) != b.LineCost(LineKind.Power, y, x)) uneven++; }
        Check("Eine Leitung kostet hin so viel wie zurück", uneven == 0, $"{uneven} von {pairs} verschieden");
    }

    // ---- Zeit ----

    /// <summary>Rechenzeit dieses Programms in ms. Andere Programme auf dem Rechner zählen nicht mit, anders als bei der Uhr.</summary>
    static double Cpu() => Environment.CpuUsage.TotalTime.TotalMilliseconds;

    static void Speed(Checker Check)
    {
        {
            var w = SaveGame.Read(Embedded()); Go(w, 30); var one = new double[3];
            foreach (var b in w.Realm.Boards)
            {
                double best = double.MaxValue;
                for (int round = 0; round < 8; round++) { double t = Cpu(); Run(b, 100, dayTick: null); best = Math.Min(best, (Cpu() - t) / 100); }
                one[(int)b.Spec.Layer] = best;
            }
            Check("Ein gespielter Spielstand mit drei Ebenen rechnet schnell genug", one.Sum() < 1.5, $"{string.Join("/", w.Realm.Boards.Select(b => b.Stations.Count))} Werke, {string.Join(" + ", one.Select(x => $"{x:0.00}"))} ms je Sekunde");
        }
        foreach (var l in Layers.All)
        {
            var w = Open(9, l.Layer); Alone(w); var b = w.Realm.Top!; var r = new Random(9);
            foreach (var p in b.Places.Skip(1)) p.Size = Place.Full / 2;
            for (int i = 0; i < 6_000 && b.Stations.Count < 300; i++) if (Act(w, r, l.Layer) && b.Stations.Count % 7 == 0) Act(w, r, l.Layer);
            Run(b, 100, dayTick: null);
            double best = double.MaxValue;
            for (int round = 0; round < 8; round++) { double t = Cpu(); Run(b, 50, dayTick: null); best = Math.Min(best, (Cpu() - t) / 50); }
            double ahead = double.MaxValue, exam = double.MaxValue; b.Outlook(); b.Outlook(120, true);
            for (int round = 0; round < 12; round++) { double t = Cpu(); b.Outlook(); ahead = Math.Min(ahead, Cpu() - t); t = Cpu(); b.Outlook(120, true); exam = Math.Min(exam, Cpu() - t); }
            Check($"{l.Name}: ein volles Brett rechnet schnell genug", best < 1 && ahead < 20 && exam < 20, $"{b.Stations.Count} Werke, {b.Lines.Count} Leitungen, {best:0.00} ms je Sekunde, Vorschau {ahead:0.0} ms, auf die Prüfung {exam:0.0} ms");
        }
        double start = Cpu(), worst = 0;
        for (int n = 0; n < 30; n++) { double t = Cpu(); BoardGenerator.Generate(n / 3 + 1, (Layer)(n % 3), Climate.Meadow, 9_000); worst = Math.Max(worst, Cpu() - t); }
        double mean = (Cpu() - start) / 30;
        Check("Karten entstehen schnell", mean < 150, $"im Schnitt {mean:0} ms, längste {worst:0} ms");
    }

    // ---- Rand der Karte und Datumsgrenze ----

    static void Edges(Checker Check)
    {
        foreach (var l in Layers.All)
        {
            var m = new BoardMap(l); string wrong = "";
            for (int c = 0; c < m.Count && wrong == ""; c++)
            {
                var near = m.Around(c, 2).ToList();
                if (near.Contains(c) || near.Distinct().Count() != near.Count || near.Any(o => !m.Around(o, 2).Contains(c))) wrong = $"Nachbarn von {m.X(c)},{m.Y(c)}";
                foreach (int o in near) if (m.Distance(c, o) is var d && (d <= 0 || d != m.Distance(o, c) || d > 283)) wrong = $"{m.X(c)},{m.Y(c)} bis {m.X(o)},{m.Y(o)} sind {d}";
                if (m.Cell(m.X(c) + 1, m.Y(c)) is >= 0 and var right && m.Cell(m.X(c) + 2, m.Y(c)) is >= 0 and var far && Math.Abs(m.Distance(c, far) - 2 * m.Distance(c, right)) > 2) wrong = $"zwei Felder ab {m.X(c)},{m.Y(c)} sind {m.Distance(c, far)}, eines {m.Distance(c, right)}";
            }
            Check($"{l.Name}: Nachbarn und Abstände passen auch am Rand", wrong == "" && m.Cell(-1, 0) >= 0 == l.Wraps && m.Cell(0, -1) < 0 && m.Cell(0, m.Height) < 0, wrong);

            // In jede Ecke ein Werk, dazu eine Leitung am Rand entlang. Nichts davon darf den Rechenkern stören.
            var b = Flat(l.Layer, [PlaceTypes.Homes], more: x => { Array.Fill(x.Ground, Ground.Plain); Array.Clear(x.River); });
            int built = 0;
            foreach (int x in new[] { 0, m.Width - 1 }) foreach (int y in new[] { 0, m.Height - 1 }) foreach (var k in new[] { StationKind.Wind, StationKind.Hub }) if (b.Build(k, b.Map.Cell(k == StationKind.Hub ? x == 0 ? 2 : m.Width - 3 : x, y), true)) built++;
            Run(b, 20); b.Outlook();
            Check($"{l.Name}: in den Ecken lässt sich bauen", built == 8 && b.Stations.Where(s => s.Kind == StationKind.Wind).All(s => b.Lines.Any(x => x.A == s.Cell || x.B == s.Cell)), $"{built} Werke, {b.Lines.Count} Leitungen");
        }

        // Über die Datumsgrenze geht alles genauso wie mitten auf dem Planeten.
        (long Cost, int Length, int Out, int Town) Across(int shift)
        {
            var b = Flat(Layer.Planet, [PlaceTypes.Homes], 5_000_000, 5_000_000, x => { Array.Fill(x.Ground, Ground.Plain); Array.Clear(x.River); x.Places[0] = x.Places[0] with { X = shift + 20 }; x.Places[1] = x.Places[1] with { X = shift + 4 }; x.River[x.Cell(shift - 5, 15)] = 3; });
            int from = b.Map.Cell(shift - 5, 14); if (!b.Build(StationKind.Nuclear, from, false)) return default;
            long cost = b.LineCost(LineKind.Power, from, b.Places[1].Cell); Link(b, from, b.Places[1].Cell); Run(b, 30);
            return (cost, b.Lines[0].Length, b.StationAt(from)!.Load, b.Places[1].SuppliedMw);
        }
        var (seam, middle) = (Across(0), Across(25));
        Check("Eine Leitung über die Datumsgrenze ist eine Leitung wie jede andere", seam == middle && seam.Cost > 0 && seam.Town > 0, $"{seam} statt {middle}");
        var g = new Weather(5, new BoardMap(Layers.Of(Layer.Planet))); int w = Layers.Of(Layer.Planet).Width;
        foreach (var (name, at) in new (string, Func<int, int, long, int>)[] { ("Wind", g.Wind), ("Wolken", g.Cloud), ("Sonne", (x, y, t) => g.Sun(x, y, t, (int)(t % World.DayTicks))), ("Flut", g.Tide) })
        {
            int jump = 0, usual = 0;
            for (long t = 0; t < 10 * World.DayTicks; t += 997) for (int y = 2; y < 28; y += 6)
            {
                jump = Math.Max(jump, Math.Abs(at(0, y, t) - at(w - 1, y, t)));
                for (int x = 5; x < w - 1; x += 9) usual = Math.Max(usual, Math.Abs(at(x, y, t) - at(x + 1, y, t)));
            }
            Check($"{name} hat an der Datumsgrenze keinen Sprung", jump <= usual * 5 / 4, $"{jump}, sonst höchstens {usual}");
        }
    }

    // ---- Spielstand und Wiederholung ----

    /// <summary>Beide laufen gleich weiter? Leer heißt ja.</summary>
    static string Continue(World w, int seconds)
    {
        var l = SaveGame.Read(SaveGame.Write(w));
        if (SaveGame.Write(w) is var full && full != SaveGame.Write(l)) return $"schon beim Laden: {Differ(full, SaveGame.Write(l))}";
        for (int s = 0; s < seconds; s++)
        {
            Go(w, 1); Go(l, 1);
            if (s % 20 > 1 && s != seconds - 1) continue;
            string a = SaveGame.Write(w, s != seconds - 1), b = SaveGame.Write(l, s != seconds - 1);
            if (a != b) return $"nach {s + 1} s {Differ(a, b)}";
        }
        return "";
    }

    static void Saves(Checker Check)
    {
        int many = 0, apart = 0; string first = "";
        void Compare(string what, World w, int seconds = 600)
        {
            many++;
            if (Continue(w, seconds) is not { Length: > 0 } wrong) return;
            apart++; if (first == "") first = $"{what}: {wrong}";
        }
        for (int seed = 1; seed <= 12; seed++)
        {
            var r = new Random(seed); var w = Wild(seed, r, 60);
            for (int i = 0; i < 4; i++) { Go(w, 20 + r.Next(60), () => { if (r.Next(4) == 0) Act(w, r, (Layer)r.Next(3)); }); for (int l = 0; l < 3; l++) Act(w, r, (Layer)l); Compare($"wildes Brett {seed}, Runde {i}", w, i == 3 ? 600 : 60); }
        }
        Check("Nach dem Laden geht es Byte für Byte gleich weiter", apart == 0, $"{many} Vergleiche, {apart} auseinander; {first}");

        (many, apart, first) = (0, 0, "");
        foreach (var l in Layers.All)
        {
            var w = Finished(3, l.Layer); var b = w.Realm.Top!; Go(w, 6); Do(w, l.Layer, CommandType.BoardExam);
            Go(w, 150); Compare($"{l.Name}, Prüfung kommt", w, 200);
            while (b.Exam != ExamState.Running) Go(w, 1);
            Go(w, 3); var cut = b.Places[2];
            var lines = b.Lines.Where(x => x.A == cut.Cell || x.B == cut.Cell).ToList(); Cut(b, cut); // ein paar Sekunden dunkel
            Go(w, 12); if (l.Layer == Layer.Continent) { while (b.Broken == null) Go(w, 1); Go(w, 5); }
            Compare($"{l.Name}, mitten in der Prüfung, dunkel, {(b.Broken != null ? "eine Leitung fehlt" : "")}", w, 10);
            foreach (var x in lines) Link(b, x.A, x.B);
            Compare($"{l.Name}, bis nach der Prüfung", w, 1_300);
            Check($"{l.Name}: die Prüfung wurde dabei geschafft", b.Exam == ExamState.Passed && b.ExamDark > 5, $"{b.Exam}, {b.ExamDark} s dunkel");
        }
        Check("Auch mitten in jeder Prüfung", apart == 0, $"{many} Vergleiche; {first}");

        (many, apart, first) = (0, 0, "");
        {
            var w = Finished(7); var b = w.Realm[Layer.Planet]!; Go(w, 5);
            int Cell(StationKind k) => Enumerable.Range(0, b.Map.Count).First(c => b.Why(k, c) == BuildLimit.None);
            int fusion = Cell(StationKind.Fusion); Do(w, Layer.Planet, CommandType.BoardBuild, fusion, (int)StationKind.Fusion); Link(b, fusion, b.Places[0].Cell);
            int port = Cell(StationKind.SpacePort); Do(w, Layer.Planet, CommandType.BoardBuild, port, (int)StationKind.SpacePort);
            int dish = Cell(StationKind.Receiver); Do(w, Layer.Planet, CommandType.BoardBuild, dish, (int)StationKind.Receiver);
            Go(w, 3); Do(w, Layer.Planet, CommandType.BoardAct, fusion, (int)Realm.Act.Ignite); Go(w, 25);
            bool hot = b.StationAt(fusion)!.Heat is > 10 and < 60;
            Compare("Fusion zündet", w, 20); Do(w, Layer.Planet, CommandType.BoardAct, port, (int)Realm.Act.Launch); Go(w, 20);
            bool flying = b.LaunchDone > b.Now; Compare("Rakete fliegt", w, 60);
            Check("Fusion und Satellit waren dabei wirklich unterwegs", hot && flying && b.StationAt(fusion)!.Lit && b.Satellites == 1, $"{hot} {flying} {b.StationAt(fusion)!.Lit} {b.Satellites}");
        }
        Check("Auch beim Zünden und beim Satellitenstart", apart == 0, $"{many} Vergleiche; {first}");
        // Was in keinem Spielstand steht, darf auch keinen Unterschied machen
        {
            var (a, c) = (Wild(21, new Random(21), 80), Wild(21, new Random(21), 80)); var (ra, rc) = (new Random(5), new Random(5));
            void Look(World w) { foreach (var b in w.Realm.Boards) { b.Outlook(30); b.Outlook(30, true); foreach (var s in b.Stations) { b.MeanMw(s); b.FirmMw(s); b.WeatherAt(s, w.Tick + 5_000, 100); } b.MeanPercent(StationKind.Aurora, 30); b.Quote(StationKind.Wind, 30); } w.Realm.MapOf(Layer.Planet); }
            bool same = true;
            for (int s = 0; s < 300 && same; s++) { if (s % 4 == 0) { var l = (Layer)(s / 4 % 3); Act(a, ra, l); Look(a); Act(c, rc, l); } Go(a, 1); Go(c, 1); if (s % 10 == 0) same = SaveGame.Write(a, false) == SaveGame.Write(c, false); }
            Check("Zuschauen und Vorausschauen ändert nichts", same);
        }
    }

    static string Embedded() { using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ebenen.json")!; return new StreamReader(stream).ReadToEnd(); }

    static void Old(Checker Check)
    {
        void Load(string name, string json)
        {
            var w = SaveGame.Read(json); var sizes = w.Realm.Boards.SelectMany(b => b.Places).Select(p => p.Size).ToList();
            Go(w, 30); string wrong = Continue(w, 60);
            bool kept = w.Realm.Boards.SelectMany(b => b.Places).Select(p => p.Size).Zip(sizes).All(x => x.First >= x.Second);
            Check($"Älterer Spielstand {name} läuft weiter", wrong == "" && kept && w.Money >= 0, $"{string.Join("/", w.Realm.Boards.Select(b => b.Stations.Count))} Werke {wrong}");
        }
        Load("mit Planet", Embedded());
        const string folder = "/mnt/project-files/ebenen/staende";
        if (Directory.Exists(folder)) foreach (string file in Directory.GetFiles(folder, "*.json").Order()) Load(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
    }

    static void Replays(Checker Check)
    {
        World Start(int seed) => Wild(seed, new Random(seed), 0);
        for (int seed = 1; seed <= 6; seed++)
        {
            var w = Start(seed); w.Log = new(); var log = w.Log; var r = new Random(seed); var sums = new List<ulong>(); int loads = 0;
            const int ticks = 20 * 240;
            for (int t = 0; t < ticks; t++)
            {
                if (t < 60 || r.Next(12) == 0) Act(w, r, (Layer)r.Next(3));
                w.Step();
                if (t % 100 == 0) sums.Add(w.Checksum());
                if (r.Next(1_500) == 0) { w = SaveGame.Read(SaveGame.Write(w)); w.Log = log; loads++; w.Realm.Research.Off = true; w.Realm.Refit(); }
            }
            var again = Start(seed); int next = 0, apart = -1;
            for (int t = 0; t < ticks && apart < 0; t++)
            {
                while (next < log.Count && log[next].Tick == again.Tick) again.Do(log[next++]);
                again.Step();
                if (t % 100 == 0 && again.Checksum() != sums[t / 100]) apart = t;
            }
            Check($"Dieselben Befehle ergeben dieselbe Welt, auch über Laden hinweg (Karte {seed})", apart < 0 && next == log.Count && w.Realm.Boards.Sum(b => b.Stations.Count) > 20, $"{log.Count} Befehle, {loads} mal geladen, {string.Join("/", w.Realm.Boards.Select(b => b.Stations.Count))} Werke, auseinander ab {apart}");
        }
    }
}
