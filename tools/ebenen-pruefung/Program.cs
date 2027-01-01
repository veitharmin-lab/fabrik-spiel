// Prüfungen für den Rechenkern des Ebenen-Prototyps. Aufruf:
//   dotnet run -c Release --project tools/ebenen-pruefung            alle Prüfungen
//   dotnet run -c Release --project tools/ebenen-pruefung -- messen  Laufzeit und Speicher, mit einem Spielstand dahinter auch die echte Fabrik
using Fabrik.Ebenen;
using Fabrik.Sim;

if (args is ["messen", ..]) { Measure.Run(args.Length > 1 ? args[1] : null); return 0; }
int failed = 0, done = 0;
void Check(string what, bool ok, string more = "") { done++; if (!ok) failed++; Console.WriteLine($"{(ok ? "OK    " : "FEHLER")} {what}{(more == "" ? "" : $"  [{more}]")}"); }

static LevelWorld Two() => Templates.TwoStores((10, 10), (20, 10));
static PartPath At(string s) => PartPath.Parse(s);
const int Hour = 1000; // Ticks einer Spielstunde
const int TwoDays = 36 * Hour; // zwei Tage Sonne, lange genug zum Vollwerden
var pump = At("2.3.2"); // Ladestation, dritter Strang, Pumpe

// ---- Bauplan ----
{
    var store = PlanBook.Get(PlanBook.HeatStore); var spec = PlanBook.Spec;
    Check("Die Teile kosten zusammen genau den Preis des Spiels", store.Cost == spec.Cost, $"{store.Cost} $");
    Check("Die Teile leisten zusammen genau, was der Wärmespeicher im Spiel leistet", store.Own == new Ability(spec.Mw, spec.Mw, (long)spec.Mw * spec.StoreSeconds), $"{store.Own}");
    var all = new HashSet<ulong>(); int n = 0;
    void Walk(Plan p, PartPath at) { n++; all.Add(at.Bits); if (PartPath.Parse(at.ToString()) != at) n = -1_000_000; for (int i = 0; i < p.Children.Length; i++) { var c = at.Child(i); if (!at.Contains(c) || c.Parent != at || c.Slot(c.Depth - 1) != i) n = -1_000_000; Walk(p.Children[i], c); } }
    Walk(PlanBook.Get(PlanBook.HeatStorePlanet), PartPath.Whole);
    Check("Jedes Teil eines Planetenwerks hat seine eigene Adresse", n == all.Count, $"{n} Adressen");
    bool inside = true;
    foreach (var p in PlanBook.All.Values) for (int i = 0; i < p.Children.Length; i++) inside &= p.At[i].X >= 0 && p.At[i].Y >= 0 && p.At[i].X + p.Children[i].Width <= p.Width && p.At[i].Y + p.Children[i].Height <= p.Height;
    Check("Jedes Teil liegt in der Fläche des Teils darüber", inside);
    // Veiths feste Regel (1.1.2027): Die Ebene darunter bildet die Elemente der Ebene darüber. Keine Ebene wird übersprungen, und jede endet bei Maschinen.
    // Ein Strang ist nur eine Reihe von Maschinen und liegt deshalb wie sie in der Fabrik.
    static bool Steps(Plan p) => p.Rule == Rule.Machine ? p.Level == Level.Factory : p.Children.All(c => c.Level == (p.Level == Level.Factory ? Level.Factory : p.Level + 1) && Steps(c));
    Check("Jede Anlage besteht auf jeder Ebene nur aus Teilen der Ebene direkt darunter, bis zur Maschine", PlanBook.All.Values.All(Steps), $"{PlanBook.All.Count} Baupläne");
}

// ---- Der verlangte Versuch: eine Pumpe aus ----
{
    var (a, b) = (Two(), Two());
    a.Run(3 * Hour); b.Run(3 * Hour);
    int full = a.Facilities[0].Taken;
    Check("Vormittags laden beide Speicher voll", full == 1_000 && a.Facilities[1].Taken == 1_000, $"{full} und {a.Facilities[1].Taken} MW");
    Check("Abschalten geht, zweimal geht nicht", a.Do(Act.Switch, 1, pump) && !a.Do(Act.Switch, 1, pump));
    a.Run(LevelWorld.TicksPerSecond); b.Run(LevelWorld.TicksPerSecond);
    Check("Der Ladestrom des ersten sinkt um genau einen Strang", a.Facilities[0].Taken == 750, $"{a.Facilities[0].Taken} MW");
    Check("Der zweite lädt unverändert weiter", a.Facilities[1].Taken == b.Facilities[1].Taken && a.Facilities[1].Stock == b.Facilities[1].Stock && a.Facilities[1].Ability == b.Facilities[1].Ability, $"{a.Facilities[1].Taken} MW");
    Check("Die Ursache heißt genau diese Pumpe", a.Facilities[0].Cause(Side.Charge) == pump && a.Facilities[0].Cause(Side.Discharge) == null && a.Facilities[1].Cause(Side.Charge) == null, $"{a.Facilities[0].Cause(Side.Charge)}");
    Check("Was der erste nicht nimmt, bleibt übrig", a.Countries[0].Unused == b.Countries[0].Unused + 250);
    a.Do(Act.Switch, 1, pump, true); a.Run(LevelWorld.TicksPerSecond);
    Check("Nach dem Einschalten ist alles wie vorher, im Stand steht keine Spur davon", a.Facilities[0].Taken == 1_000 && a.Facilities[0].Changes.Count == 0 && a.Facilities[0].Cause(Side.Charge) == null);
}
{
    // Einen ganzen Tag lang verglichen: genug Überschuss, also darf der zweite Speicher in keiner Sekunde anders sein
    var (a, b) = (Two(), Two()); a.Do(Act.Switch, 1, pump);
    int other = 0, scarce = 0, seconds = 0; long least = long.MaxValue;
    for (int i = 0; i < 1_200; i++)
    {
        a.Run(LevelWorld.TicksPerSecond); b.Run(LevelWorld.TicksPerSecond); seconds++;
        var (pa, pb) = (a.Facilities[1], b.Facilities[1]);
        bool tight = a.Countries[0].Unused == 0 && a.Countries[0].Sun > a.Countries[0].Need || a.Countries[0].Short > 0 || b.Countries[0].Short > 0 || b.Countries[0].Unused == 0 && b.Countries[0].Sun > b.Countries[0].Need;
        if (tight) scarce++;
        if (pa.Ability != pb.Ability) other++;
        least = Math.Min(least, pa.Stock - pb.Stock);
    }
    Check("Die Fähigkeit des zweiten ändert sich den ganzen Tag nicht", other == 0, $"{seconds} Sekunden, davon {scarce} mit knappem Strom");
    Console.WriteLine($"       Nach einem Tag: erster {a.Facilities[0].Stock:n0} statt {b.Facilities[0].Stock:n0}, zweiter {a.Facilities[1].Stock:n0} statt {b.Facilities[1].Stock:n0} MWs, verkauft {a.Countries[0].Sold:n0} statt {b.Countries[0].Sold:n0}, Geld {a.Money:n0} statt {b.Money:n0} $");
}

// ---- Jedes Teil wirkt dort, wo es hingehört ----
{
    var p = Two().Facilities[0]; var w = Two();
    Ability With(params string[] off) { var x = Two(); foreach (var o in off) x.Do(Act.Switch, 1, At(o)); return x.Facilities[0].Ability; }
    Check("Erhitzer aus: ein Strang weniger Laden", With("2.1.1") == new Ability(750, 1_000, 420_000));
    Check("Erhitzer und Pumpe im selben Strang zählen nur einmal", With("2.1.1", "2.1.2") == new Ability(750, 1_000, 420_000));
    Check("Turbine aus: ein Strang weniger Abgeben, Laden bleibt", With("3.4.2") == new Ability(1_000, 750, 420_000));
    Check("Ein Tank zu: weniger Platz, die Leistung reicht noch", With("1.5") == new Ability(1_000, 1_000, 385_000));
    Check("Drei Tanks zu: jetzt bremst das Speicherfeld beides", With("1.5", "1.6", "1.7") == new Ability(900, 900, 315_000));
    Check("Ganze Ladestation aus: kein Laden, Abgeben läuft", With("2") == new Ability(0, 1_000, 420_000));
    Check("Ganzer Speicher aus", With("") == default);
    w.Do(Act.Switch, 1, At("1.5")); w.Do(Act.Switch, 1, At("1.6")); w.Do(Act.Switch, 1, At("1.7")); w.Do(Act.Switch, 1, pump);
    Check("Bei zwei Störungen nennt die Ursache die, die gerade bremst", w.Facilities[0].Cause(Side.Charge) == pump && w.Facilities[0].Cause(Side.Discharge) == At("1.5"));
}

// ---- Kosten ----
{
    var w = Two(); long start = w.Coins; var p = w.Facilities[0];
    Check("Anbauen kostet genau den Strang", w.Do(Act.Build, 1, At("2.5")) && start - w.Coins == 2_800L * LevelWorld.Coin && p.Worth() == 42_800);
    Check("Die Ladestation kann jetzt mehr, der Speicher nennt das Speicherfeld als Grenze", p.AbilityOf(At("2")).Charge == 1_250 && p.Ability.Charge == 1_200 && p.Plan.Own.Charge == 1_000, $"{p.Ability.Charge} MW");
    Check("Zweimal bauen geht nicht", !w.Do(Act.Build, 1, At("2.5")));
    w.Do(Act.Switch, 1, At("2.5.2"));
    Check("Abreißen gibt die Hälfte zurück und vergisst, was darin aus war", w.Do(Act.Remove, 1, At("2.5")) && start - w.Coins == 1_400L * LevelWorld.Coin && p.Changes.Count == 0 && p.Worth() == 40_000);
    long before = w.Coins;
    Check("Ein neuer Speicher kostet so viel wie im Spiel, sein Inneres ist gleich da", w.Do(Act.Found, 0, x: 30, y: 5) && before - w.Coins == 40_000L * LevelWorld.Coin && w.Facilities[2].Id == 3 && Inside.Of(w.Facilities[2]).Count == 1 + 3 + 12 + 5 * 3 + 5 * 3);
    Check("Ohne Geld wird nichts gebaut", !w.Do(Act.Found, 0, x: 35, y: 5) && w.Facilities.Count == 3);
    w.Do(Act.Demolish, 3); w.Coins += 90_000L * LevelWorld.Coin; w.Do(Act.Found, 0, x: 30, y: 5);
    Check("Die Nummer einer abgerissenen Anlage wird nie neu vergeben", w.Facilities[2].Id == 4);
    Check("Unbekannte Adressen und Anlagen ändern nichts", !w.Do(Act.Switch, 1, At("9.9")) && !w.Do(Act.Switch, 99, pump) && !w.Do(Act.Switch, 1, At("2.5")) && !w.Do(Act.Remove, 1, At("2.5")));
}

// ---- Bilanz ----
{
    var w = Two(); var r = new Random(5); string wrong = ""; long coins = w.Coins, spent = 0;
    for (int s = 0; s < 3 * 1_200; s++)
    {
        if (r.Next(40) == 0) { long b = w.Coins; Fuzz.Play(w, r); spent += b - w.Coins; }
        var stock = w.Facilities.ToDictionary(p => p.Id, p => p.Stock); long before = w.Coins;
        w.Run(LevelWorld.TicksPerSecond);
        var c = w.Countries[0];
        if (c.Sun != c.Direct + c.Charged + c.Unused || c.Unused < 0 || c.Short < 0) wrong = $"Strom in Sekunde {s}";
        if (c.Charged != w.Facilities.Sum(p => p.Taken) || c.Discharged != w.Facilities.Sum(p => p.Load)) wrong = $"Summe der Speicher in Sekunde {s}: {c.Charged} {c.Discharged} gegen {string.Join(' ', w.Facilities.Select(p => $"{p.Id}:{p.Taken}/{p.Load}/{p.Stock}"))}";
        foreach (var p in w.Facilities)
        {
            if (p.Stock != stock[p.Id] + (long)p.Taken * 70 / 100 - p.Load || p.Stock < 0) wrong = $"Inhalt in Sekunde {s}";
            if (p.Taken > p.Ability.Charge || p.Load > p.Ability.Discharge || p.Taken > 0 && p.Load > 0) wrong = $"Leistung in Sekunde {s}";
        }
        if (w.Coins - before != (long)(c.Direct + c.Discharged) * 90 - (long)c.Discharged * 4) wrong = $"Geld in Sekunde {s}";
    }
    Check("Drei Tage mit wildem Schalten: Strom, Inhalt und Geld gehen in jeder Sekunde auf", wrong == "", wrong);
}

// ---- Kamera, Speichern, Laden, Nachspielen ----
{
    int seeds = 20, bad = 0; string first = ""; long biggest = 0;
    for (int seed = 0; seed < seeds; seed++)
    {
        var (a, b) = (new Random(seed), new Random(seed)); var look = new Random(seed + 1000);
        var still = Two(); var moved = Two(); still.Log = new();
        for (int hour = 0; hour < 48; hour++)
        {
            for (int k = 0; k < 5; k++)
            {
                Fuzz.Play(still, a); Fuzz.Play(moved, b);
                still.Run(Hour / 5);
                // Die zweite Welt wird ständig angeschaut, gespeichert und neu geladen, mitten in der Sekunde
                for (int t = 0; t < Hour / 5; t++)
                {
                    moved.Step();
                    if (look.Next(60) == 0 && moved.Facilities.Count > 0) { var p = moved.Facilities[look.Next(moved.Facilities.Count)]; Inside.Of(p, look.Next(2) == 0 ? default : At("2")); foreach (var s in Enum.GetValues<Side>()) p.Cause(s); }
                    if (look.Next(400) == 0) { string json = LevelSave.Write(moved, new Gaze(1, "2", 0, 0, 1)); biggest = Math.Max(biggest, json.Length); moved = LevelSave.Read(json).World; }
                }
            }
            if (LevelSave.Checksum(still) != LevelSave.Checksum(moved)) { bad++; if (first == "") first = $"Welt {seed}, Stunde {hour}"; break; }
        }
        var again = Two(); int next = 0;
        while (again.Tick < still.Tick || next < still.Log.Count && still.Log[next].Tick == again.Tick) { while (next < still.Log.Count && still.Log[next].Tick == again.Tick) again.Do(still.Log[next++]); if (again.Tick < still.Tick) again.Step(); }
        if (LevelSave.Checksum(again) != LevelSave.Checksum(still)) { bad++; if (first == "") first = $"Nachspielen in Welt {seed}"; }
    }
    Check($"{seeds} Welten über zwei Tage: Hinschauen, Speichern, Laden und Nachspielen ändern nichts", bad == 0, first == "" ? $"größter Stand {biggest:n0} Zeichen" : first);

    var g = LevelSave.Read(LevelSave.Write(Two(), new Gaze(2, "2.3.2", 1.5, -3, 0.25))).Gaze;
    Check("Der Blick kommt an derselben Maschine zurück", g == new Gaze(2, "2.3.2", 1.5, -3, 0.25));
    string good = LevelSave.Write(Two());
    bool Refused(string json) { try { LevelSave.Read(json); return false; } catch (InvalidDataException) { return true; } }
    Check("Kaputte, fremde und neuere Stände werden abgelehnt", Refused("") && Refused("{") && Refused("{}") && Refused("null") && Refused(good.Replace("ebenenprobe", "x")) && Refused(good.Replace("\"Version\":1", "\"Version\":2")) && Refused(good.Replace("waermespeicher/1", "waermespeicher/9")) && Refused(good[..^20]));
}

// ---- Der kurze Weg rechnet dasselbe wie der lange ----
{
    var r = new Random(7); int wrong = 0, n = 0;
    foreach (var id in new[] { PlanBook.HeatStore, PlanBook.HeatStoreContinent, PlanBook.HeatStorePlanet })
    {
        var w = new LevelWorld { Coins = long.MaxValue / 4 }; w.Countries.Add(new Country(0, 1, 1)); var p = w.Place(id, 0, 0, 0);
        for (int i = 0; i < 400; i++)
        {
            Fuzz.Poke(w, p, r);
            n++; if (p.Ability != Fuzz.Everything(p, p.Plan, PartPath.Whole) || p.Worth() != Fuzz.Price(p, p.Plan, PartPath.Whole)) wrong++;
        }
    }
    Check("Nur Abweichungen zu rechnen ergibt dasselbe, wie jede Maschine anzusehen", wrong == 0, $"{n} Zustände auf Land, Kontinent und Planet");
}

// ---- Wo die Verdichtung heute noch falsch liegt: ein Werk des Kontinents ist acht des Landes mit acht getrennten Vorräten ----
{
    LevelWorld World(bool one)
    {
        var w = new LevelWorld { Coins = long.MaxValue / 4, Tick = LevelWorld.DayTicks * 17 / 100 }; w.Countries.Add(new Country(0, 8 * 2_300, 0));
        for (int i = 0; i < (one ? 1 : 8); i++) w.Place(one ? PlanBook.HeatStoreContinent : PlanBook.HeatStore, 0, i * 3, 0);
        return w;
    }
    var (one, eight) = (World(true), World(false));
    one.Run(TwoDays); eight.Run(TwoDays); long whole = one.Facilities[0].Stock, parts = eight.Facilities.Sum(p => p.Stock);
    Check("Kontinentwerk, alles läuft: so voll wie acht einzelne Landwerke, bis auf Rundung", Math.Abs(whole - parts) < 100, $"{whole:n0} und {parts:n0} MWs");
    (one, eight) = (World(true), World(false)); one.Do(Act.Switch, 1, At("1.2")); eight.Do(Act.Switch, 1, At("2"));
    one.Run(TwoDays); eight.Run(TwoDays); (whole, parts) = (one.Facilities[0].Stock, eight.Facilities.Sum(p => p.Stock));
    Console.WriteLine($"       Kontinentwerk, in einem Landteil ist die Ladestation aus: {whole:n0} MWs verdichtet, {parts:n0} einzeln, also {(whole - parts) * 100.0 / parts:0.0} % zu viel. Vor dem Kontinent braucht es eine Regel dafür");
}

// ---- Gegen das echte Brett des Spiels ----
{
    var (same, seconds, moved) = RealBoard.Compare();
    Check("Ein voller Wärmespeicher verhält sich in jeder Sekunde wie der auf der Landkarte des Spiels", same == seconds, $"{seconds} Sekunden, {moved:n0} MWs bewegt");
}

// ---- Gegen eine Rechnung, in der jede Maschine einzeln läuft ----
Reference.Report(Check);

Console.WriteLine($"{done - failed} von {done} Prüfungen bestanden");
return failed == 0 ? 0 : 1;
