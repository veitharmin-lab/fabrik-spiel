// Prüfungen für den Rechenkern des zweiten Versuchs: selbst bauen von unten nach oben. Aufruf:
//   dotnet run -c Release --project tools/entwurf-pruefung            alle Prüfungen
//   dotnet run -c Release --project tools/entwurf-pruefung -- messen  Laufzeit und Speicher
using System.Diagnostics;
using Fabrik.Ebenen;
using Fabrik.Entwurf;
using Fabrik.Sim;
using Act = Fabrik.Entwurf.Act;
using Side = Fabrik.Entwurf.Side;

int failed = 0, done = 0;
void Check(string what, bool ok, string more = "") { done++; if (!ok) failed++; Console.WriteLine($"{(ok ? "OK    " : "FEHLER")} {what}{(more == "" ? "" : $"  [{more}]")}"); }
static PartPath At(string s) => PartPath.Parse(s);
const int Second = BuildWorld.TicksPerSecond, Day = BuildWorld.DayTicks;

if (args is ["messen", ..]) { Measure.Run(); return 0; }

static BuildWorld WithStore(int copies = 0, long coins = long.MaxValue / 4)
{
    var w = new BuildWorld(); w.Do(new(0, Act.Found, X: 22, Y: 22)); foreach (var o in Sample.Store(1)) if (!w.Do(o)) throw new InvalidOperationException(o.ToString());
    for (int i = 0; i < copies; i++) { w.Coins += 40_000L * BuildWorld.Coin; if (!w.Do(new(0, Act.Copy, X: 5 + i * 3, Y: 5, From: 1))) throw new InvalidOperationException("Kopie"); }
    return w;
}

// ---- Veiths Regel ----
{
    var w = WithStore(); var store = w.Plants[0].Design; var spec = StationKind.HeatStore.Spec();
    Check("Selbst gebaut kostet und leistet er genau so viel wie der Wärmespeicher im Spiel", store.Cost == spec.Cost && store.Own is var a && a.Charge == spec.Mw && a.Discharge == spec.Mw && a.Room == (long)spec.Mw * spec.StoreSeconds, $"{store.Cost} $, {store.Own}");
    Check("Bezahlt ist genau das", (long)BuildWorld.StartMoney * BuildWorld.Coin - w.Coins == (long)spec.Cost * BuildWorld.Coin);
    var continent = Union.Of(Enumerable.Repeat<Element?>(store, 8).ToList()); var planet = Union.Of(Enumerable.Repeat<Element?>(continent, 12).ToList());
    static bool Steps(Element e) => e is Engine ? e.Level == Level.Factory : e.Parts.All(p => p == null || p.Level == e.Level + 1 && Steps(p));
    Check("Was unten gebaut ist, bildet oben das Element, von der Maschine bis zum Planeten", Steps(planet) && planet.Level == Level.Planet && planet.Machines == 96 * 28 && planet.Own.Charge == 96_000, $"{planet.Machines} Maschinen, {planet.Own.Charge} MW");
    bool refused = false; try { Union.Of([continent, store]); } catch (ArgumentException) { refused = true; }
    Check("Eine Ebene zu überspringen geht nicht", refused);
}

// ---- Bauen auf dem Hof ----
{
    var w = new BuildWorld(); w.Do(new(0, Act.Found, X: 1, Y: 1)); var p = w.Plants[0];
    bool Build(Machine m, int x, int y, int yard = 0) => w.Do(new(0, Act.Build, 1, Yard: yard, X: x, Y: y, Kind: m));
    bool Pipe(int x, int y, int tx, int ty) => w.Do(new(0, Act.Pipe, 1, X: x, Y: y, ToX: tx, ToY: ty, On: true));
    Check("Ein neues Gelände ist leer und kostet nichts", p.Design == Site.Empty && p.Ability == default && w.Money == BuildWorld.StartMoney);
    Check("Ein Erhitzer allein nützt nichts", Build(Machine.Heater, 4, 2) && p.Ability == default);
    Check("Mit Pumpe, aber ohne Rohr auch nicht", Build(Machine.Pump, 10, 3) && p.Site.YardAt(0)!.Own == default && !p.Site.YardAt(0)!.Joined(0));
    Check("Mit Rohr bis zum Anschluss lädt der Hof mit 250 MW", Pipe(7, 3, 9, 3) && Pipe(12, 3, 16, 24) && p.Site.YardAt(0)!.Own.Charge == 250 && p.Site.YardAt(0)!.Joined(0), p.Site.YardAt(0)!.Text);
    Check("Ohne Tanks lädt die Anlage trotzdem nicht", p.Ability.Charge == 0);
    Build(Machine.Tank, 15, 20, 1); w.Do(new(0, Act.Pipe, 1, Yard: 1, X: 16, Y: 23, ToX: 16, ToY: 23));
    Check("Ein Tank schluckt 100 MW, mehr lädt die Anlage nicht", p.Ability == new Fabrik.Entwurf.Ability(100, 0, 35_000, 100), $"{p.Ability}");
    Check("Wand an Wand zählt als verbunden", Build(Machine.Tank, 18, 20, 1) && p.Ability.Through == 200);
    Check("Übereinander, über den Rand und auf den Anschluss geht nicht", !Build(Machine.Pump, 5, 3) && !Build(Machine.Pump, 32, 0) && !Build(Machine.Tank, -1, 0) && !Build(Machine.Pump, 15, 23, 2));
    Check("Der Grund wird genannt", w.Check(new(0, Act.Build, 1, X: 5, Y: 3, Kind: Machine.Pump)) == Hindrance.Taken && w.Check(new(0, Act.Build, 1, X: 32, Y: 0, Kind: Machine.Pump)) == Hindrance.Outside && w.Check(new(0, Act.Build, 9, Kind: Machine.Pump)) == Hindrance.Nothing);
    long money = w.Coins; w.Do(new(0, Act.Switch, 1, At("1.2")));
    Check("Abgerissen kommt alles Geld zurück, und vergessen ist, was aus war", p.Off.Count == 1 && w.Do(new(0, Act.Clear, 1, X: 10, Y: 3, ToX: 10, ToY: 3)) && w.Coins - money == 800L * BuildWorld.Coin && p.Off.Count == 0 && p.Site.YardAt(0)!.Own == default);
    Check("Die anderen Maschinen behalten ihren Platz und ihre Nummer", p.Site.YardAt(0)![0] is { Kind: Machine.Heater, X: 4, Y: 2 } && p.Site.YardAt(0)![1] == null);
    Build(Machine.Pump, 10, 3); Check("Wieder hingestellt ist es dasselbe wie vorher", p.Site.YardAt(0)!.Own.Charge == 250);
    Check("Ein Rohr quer über Maschinen schließt sie an", w.Do(new(0, Act.ClearYard, 1, Yard: 0)) && Build(Machine.Heater, 4, 10) && Build(Machine.Pump, 9, 10) && Pipe(4, 11, 16, 24) && p.Site.YardAt(0)!.Own.Charge == 250 && !p.Site.YardAt(0)!.PipeAt(5, 11));
    w.Coins = 500L * BuildWorld.Coin; Check("Ohne Geld wird nichts gebaut", !Build(Machine.Pump, 20, 20) && w.Check(new(0, Act.Build, 1, X: 20, Y: 20, Kind: Machine.Pump)) == Hindrance.Money);
}

// ---- Oben noch einmal setzen ----
{
    var w = WithStore(); long before = w.Coins; w.Coins += 200_000L * BuildWorld.Coin; before = w.Coins;
    Check("Die eigene Anlage lässt sich noch einmal setzen, sie ist sofort fertig", w.Do(new(0, Act.Copy, X: 10, Y: 5, From: 1)) && before - w.Coins == 40_000L * BuildWorld.Coin && w.Plants[1].Ability == w.Plants[0].Ability && w.Plants[1].Id == 2 && ReferenceEquals(w.Plants[0].Design, w.Plants[1].Design));
    Check("Zur Auswahl steht jede Bauart nur einmal", w.Designs().Count() == 1 && w.YardDesigns().Count() == 3);
    Check("Ein Hof lässt sich auf einen freien Hof setzen", w.Do(new(0, Act.CopyYard, 2, Yard: 3, From: 1, FromYard: 1)) && w.Plants[1].Ability.Room == 840_000 && w.Plants[0].Ability.Room == 420_000);
    Check("Auf einen bebauten nicht", !w.Do(new(0, Act.CopyYard, 2, Yard: 3, From: 1, FromYard: 0)));
    Check("Der Umbau der Kopie trifft das Vorbild nicht, jetzt gibt es zwei Bauarten", w.Designs().Count() == 2 && w.Plants[0].Design != w.Plants[1].Design);
    before = w.Coins; Check("Nachrüsten kostet nur den Unterschied", w.Do(new(0, Act.Refit, 1, From: 2)) && before - w.Coins == 12 * 1_400L * BuildWorld.Coin && w.Plants[0].Design == w.Plants[1].Design && !w.Do(new(0, Act.Refit, 1, From: 2)));
    Check("Dieselbe Stelle der Karte geht nur einmal", !w.Do(new(0, Act.Copy, X: 10, Y: 5, From: 1)) && w.Check(new(0, Act.Copy, X: 10, Y: 5, From: 1)) == Hindrance.Taken);
    w.Do(new(0, Act.Demolish, 2)); w.Do(new(0, Act.Copy, X: 10, Y: 5, From: 1)); Check("Die Nummer einer abgerissenen Anlage wird nie neu vergeben", w.Plants[1].Id == 3);
    w.Ground = (x, _) => x > 3; Check("Im Wasser wird nicht gebaut", w.Check(new(0, Act.Found, X: 2, Y: 9)) == Hindrance.Outside);
}

// ---- Der alte Versuch gilt weiter: eine Pumpe aus ----
{
    var (a, b) = (WithStore(1), WithStore(1)); var pump = At("1.6"); a.Run(3 * 1000); b.Run(3 * 1000);
    Check("Vormittags laden beide voll", a.Plants[0].Taken == 1_000 && a.Plants[1].Taken == 1_000, $"{a.Plants[0].Taken} und {a.Plants[1].Taken} MW");
    Check("Platz 6 ist die dritte Pumpe", a.Plants[0].At(pump) is Engine { Spec.Kind: Machine.Pump });
    Check("Abschalten geht, zweimal geht nicht", a.Do(new(0, Act.Switch, 1, pump)) && !a.Do(new(0, Act.Switch, 1, pump)));
    a.Run(Second); b.Run(Second);
    Check("Nur diese Anlage lädt langsamer, ihre Kopie nicht", a.Plants[0].Taken == 750 && a.Plants[1].Taken == 1_000 && a.Plants[1].Stock == b.Plants[1].Stock);
    Check("Die Ursache heißt genau diese Pumpe", a.Plants[0].Causes(Side.Charge) is [var c] && c == pump && a.Plants[0].Causes(Side.Discharge).Count == 0 && a.Plants[1].Causes(Side.Charge).Count == 0);
    Check("Durch die Maschinen fließt zusammen, was die Anlage lädt", Enumerable.Range(0, 8).Where(i => a.Plants[0].Site.YardAt(0)![i]!.Value.Kind == Machine.Pump).Sum(i => Inner.Flow(a.Plants[0], 0, i)) == 750 && Inner.Flow(a.Plants[0], 0) == (750, 0) && Inner.Flow(a.Plants[0], 0, 5) == 0);
    a.Do(new(0, Act.Switch, 1, pump, true)); a.Run(Second); Check("Nach dem Einschalten ist alles wie vorher", a.Plants[0].Taken == 1_000 && a.Plants[0].Off.Count == 0);
}

// ---- Nacht ----
for (int copies = 0; copies < 4; copies++)
{
    var w = WithStore(copies); w.Run(Day * 3L); int night = w.QuietNights; long missed = w.Missed; w.Run(Day);
    Console.WriteLine($"       {copies + 1} Speicher: nach 3 Tagen {night} ruhige Nächte, am vierten Tag fehlten {(w.Missed - missed) / 3600.0:n0} MWh, Geld {w.Money - 40_000 * 0:n0} $");
    if (copies == 1) Check("Mit zwei Speichern kommen die Städte durch die Nacht", night >= 2 && w.QuietNights > night);
    if (copies == 0) Check("Mit einem Speicher noch nicht", night == 0);
}

// ---- Zufällig gebaut: Bilanz, kurzer und langer Weg, Speichern, Nachspielen ----
{
    int seeds = 24, states = 0, biggest = 0; string wrong = "", apart = "";
    var results = new System.Collections.Concurrent.ConcurrentBag<(string wrong, string apart, int states, int biggest)>();
    Parallel.For(0, seeds, seed =>
    {
        var r = new Random(seed); var look = new Random(seed + 500); string bad = "", off = ""; int n = 0, big = 0;
        var still = WithStore(1); var moved = WithStore(1); still.Log = new();
        for (int s = 0; s < 2 * 1_200; s++)
        {
            if (r.Next(6) == 0)
            {
                var o = Fuzz.Any(still, r); long had = still.Coins, worth = still.Plants.Sum(p => (long)p.Design.Cost); var why = still.Check(o); string was = BuildSave.Write(still); bool did = still.Do(o); moved.Do(o); n++;
                if (did != (why == Hindrance.None)) bad = $"Check und Do verschieden bei {o}";
                if (!did && BuildSave.Write(still) != was) bad = $"abgelehnter Befehl ändert etwas: {o}";
                if (had - still.Coins != (still.Plants.Sum(p => (long)p.Design.Cost) - worth) * BuildWorld.Coin) bad = $"Geld und Wert passen nicht: {o}";
                foreach (var p in still.Plants)
                {
                    if (p.Ability != Fuzz.Everything(p)) bad = $"kurzer Weg falsch nach {o}";
                    if (!ReferenceEquals(Site.Parse(p.Design.Text), p.Design)) bad = $"Text ergibt etwas anderes nach {o}";
                }
            }
            var stock = still.Plants.ToDictionary(p => p.Id, p => p.Stock); long coins = still.Coins; still.Run(Second);
            if (still.Sun < still.Direct + still.Charged || still.Short < 0 || still.Charged != still.Plants.Sum(p => p.Taken) || still.Discharged != still.Plants.Sum(p => p.Load)) bad = $"Strom in Sekunde {s}";
            if (still.Coins - coins != (long)(still.Direct + still.Discharged) * 90 - still.Discharged * 4L) bad = $"Geld in Sekunde {s}";
            foreach (var p in still.Plants)
            {
                if (p.Stock != stock[p.Id] + p.Taken * 70L / 100 - p.Load || p.Stock < 0 || p.Taken > p.Ability.Charge || p.Load > p.Ability.Discharge) bad = $"Inhalt in Sekunde {s}";
                for (int y = 0; y < Site.Yards; y++) if (p.Site.YardAt(y) is { } yard) for (int i = 0; i < yard.Places; i++) if (yard[i] is { } m && Inner.Flow(p, y, i) is var flow && Math.Abs(flow) > (m.Kind == Machine.Tank ? 100 : 250)) bad = $"durch {m} fließen {flow} MW";
            }
            // Die zweite Welt wird ständig angeschaut, gespeichert und neu geladen
            for (int t = 0; t < Second; t++) { moved.Step(); if (look.Next(900) == 0) { string json = BuildSave.Write(moved, new Gaze(1, "2", 0, 0, 1)); big = Math.Max(big, json.Length); moved = BuildSave.Read(json).World; } }
            if (s % 60 == 0 && BuildSave.Checksum(still) != BuildSave.Checksum(moved)) { off = $"Welt {seed}, Sekunde {s}"; break; }
        }
        var again = WithStore(1); foreach (var o in still.Log) { again.Run(o.Tick - again.Tick); again.Do(o); } again.Run(still.Tick - again.Tick);
        if (off == "" && BuildSave.Checksum(again) != BuildSave.Checksum(still)) off = $"Nachspielen in Welt {seed}";
        results.Add((bad, off, n, big));
    });
    foreach (var x in results) { if (x.wrong != "") wrong = x.wrong; if (x.apart != "") apart = x.apart; states += x.states; biggest = Math.Max(biggest, x.biggest); }
    Check($"{seeds} Welten wild bebaut: Strom, Inhalt und Geld gehen in jeder Sekunde auf, der kurze Weg rechnet wie der lange", wrong == "", wrong == "" ? $"{states:n0} Befehle" : wrong);
    Check("Hinschauen, Speichern, Laden und Nachspielen ändern nichts", apart == "", apart == "" ? $"größter Stand {biggest:n0} Zeichen" : apart);

    string good = BuildSave.Write(WithStore(2), new Gaze(2, "1.6", 1.5, -3, 0.25));
    Check("Der Blick kommt zurück", BuildSave.Read(good).Gaze == new Gaze(2, "1.6", 1.5, -3, 0.25));
    Check("Die Bauart steht nur einmal im Stand", good.Split("E4.2").Length == 2, $"{good.Length:n0} Zeichen für drei Speicher");
    bool Refused(string json) { try { BuildSave.Read(json); return json == good; } catch (InvalidDataException) { return true; } }
    string[] broken = ["", "{", "{}", "null", good.Replace("entwurf", "x"), good.Replace("\"Version\":1", "\"Version\":2"), good[..^20], good.Replace("E4.2", "E4.99"), good.Replace("E4.2", "X4.2"), good.Replace("P10.3", "E4.2"), good.Replace("\"Design\":0", "\"Design\":7"), good.Replace("\"Id\":2", "\"Id\":1"), good.Replace("24:10000", "99:1"), good.Replace("|||", "||")];
    Check("Kaputte, fremde und andere Stände werden abgelehnt", broken.All(Refused), string.Join(' ', broken.Select((b, i) => Refused(b) ? "" : $"Nr. {i}")).Trim());
}

// ---- Gegen den ersten Versuch: gleich gebaut, gleich gerechnet ----
{
    var w = WithStore(1); var old = Templates.TwoStores((10, 10), (20, 10)); int same = 0, seconds = 3 * 1_200;
    foreach (var p in w.Plants) p.Stock = 60_000;
    for (int i = 0; i < seconds; i++) { w.Run(Second); old.Run(Second); if (w.Plants[0].Stock == old.Facilities[0].Stock && w.Plants[1].Load == old.Facilities[1].Load && w.Sold == old.Countries[0].Sold) same++; }
    Check("Selbst gebaut rechnet er in jeder Sekunde wie der fertige Speicher des ersten Versuchs", same == seconds, $"{same} von {seconds} Sekunden");
}

Console.WriteLine($"{done - failed} von {done} Prüfungen bestanden");
return failed == 0 ? 0 : 1;

static class Fuzz
{
    /// <summary>Ein Spieler ohne Plan. Meist sinnvolle Felder, manchmal völlig falsche.</summary>
    public static Deed Any(BuildWorld w, Random r)
    {
        int plant = w.Plants.Count == 0 || r.Next(20) == 0 ? r.Next(-1, 6) : w.Plants[r.Next(w.Plants.Count)].Id, yard = r.Next(30) == 0 ? r.Next(-2, 9) : r.Next(Site.Yards), x = r.Next(-2, 35), y = r.Next(-2, 27);
        switch (r.Next(20))
        {
            case 0: return new(0, Act.Found, X: r.Next(44), Y: r.Next(28));
            case 1: return new(0, Act.Copy, X: r.Next(44), Y: r.Next(28), From: plant);
            case 2: return r.Next(4) == 0 ? new(0, Act.Demolish, plant) : new(0, Act.Refit, plant, From: r.Next(1, 6));
            case 3: return new(0, Act.CopyYard, plant, Yard: yard, From: r.Next(1, 6), FromYard: r.Next(Site.Yards));
            case 4: return r.Next(3) == 0 ? new(0, Act.ClearYard, plant, Yard: yard) : new(0, Act.Clear, plant, Yard: yard, X: x, Y: y, ToX: x + r.Next(-3, 4), ToY: y + r.Next(-3, 4));
            case < 9: return new(0, Act.Pipe, plant, On: r.Next(2) == 0, Yard: yard, X: x, Y: y, ToX: r.Next(3) == 0 ? Yard.PortX : r.Next(33), ToY: r.Next(3) == 0 ? Yard.PortY : r.Next(25));
            case < 14: return new(0, Act.Build, plant, Yard: yard, X: x, Y: y, Kind: (Machine)r.Next(r.Next(20) == 0 ? 7 : 5));
            default:
                var path = PartPath.Whole.Child(Math.Max(0, yard)); if (r.Next(3) > 0) path = path.Child(r.Next(12)); if (r.Next(8) == 0) path = PartPath.Whole;
                return new(0, Act.Switch, plant, path, r.Next(2) == 0);
        }
    }

    /// <summary>Sieht jede Maschine einzeln an und sucht die Verbindungen auf einem anderen Weg noch einmal.</summary>
    public static Fabrik.Entwurf.Ability Everything(Estate p)
    {
        if (!p.Runs(PartPath.Whole)) return default;
        long charge = 0, discharge = 0, room = 0, through = 0;
        for (int y = 0; y < Site.Yards; y++)
        {
            if (p.Site.YardAt(y) is not { } yard || !p.Runs(PartPath.Whole.Child(y))) continue;
            var on = new bool[Yard.Width, Yard.Height]; on[Yard.PortX, Yard.PortY] = true; bool Solid(int u, int v) => yard.PipeAt(u, v) || yard.MachineAt(u, v) >= 0;
            for (bool more = true; more;) { more = false; for (int v = 0; v < Yard.Height; v++) for (int u = 0; u < Yard.Width; u++) if (!on[u, v] && Solid(u, v) && Yard.Around.Any(d => Yard.Inside(u + d.X, v + d.Y) && on[u + d.X, v + d.Y])) { on[u, v] = true; more = true; } }
            var mw = new int[5];
            for (int i = 0; i < yard.Places; i++) if (yard[i] is { } m && on[m.X, m.Y] && p.Runs(PartPath.Whole.Child(y).Child(i))) { mw[(int)m.Kind] += m.Kind == Machine.Tank ? 100 : 250; if (m.Kind == Machine.Tank) room += 35_000; }
            charge += Math.Min(mw[0], mw[1]); discharge += Math.Min(mw[3], mw[4]); through += mw[2];
        }
        return new((int)Math.Min(charge, through), (int)Math.Min(discharge, through), room, (int)through);
    }
}

static class Measure
{
    public static void Run()
    {
        var w = new BuildWorld { Coins = long.MaxValue / 4 }; w.Do(new(0, Act.Found, X: 0, Y: 0)); foreach (var o in Sample.Store(1)) w.Do(o);
        for (int i = 1; i < BuildWorld.MostPlants; i++) w.Do(new(0, Act.Copy, X: i, Y: 0, From: 1));
        double Best(int times, Action run) { double best = double.MaxValue; for (int k = 0; k < 5; k++) { var t = Stopwatch.StartNew(); for (int i = 0; i < times; i++) run(); best = Math.Min(best, t.Elapsed.TotalMicroseconds / times); } return best; }
        w.Run(20_000);
        Console.WriteLine($"{w.Plants.Count} eigene Speicher, {w.Plants.Sum(p => p.Design.Machines)} Maschinen");
        Console.WriteLine($"  eine Sekunde rechnen          {Best(1_000, () => w.Run(BuildWorld.TicksPerSecond)),8:n2} µs");
        int n = 0; Console.WriteLine($"  eine Maschine bauen, abreißen {Best(500, () => { w.Do(new(0, Act.Build, 1, Yard: 3, X: n % 10, Y: 3, Kind: Machine.Tank)); w.Do(new(0, Act.ClearYard, 1, Yard: 3)); n++; }),8:n2} µs");
        Console.WriteLine($"  eine Pumpe schalten           {Best(1_000, () => { w.Do(new(0, Act.Switch, 1, PartPath.Parse("1.2"), w.Plants[0].IsOff(PartPath.Parse("1.2")))); }),8:n2} µs");
        string json = BuildSave.Write(w); Console.WriteLine($"  Spielstand {json.Length:n0} Zeichen, laden {Best(100, () => BuildSave.Read(json)),8:n0} µs");
    }
}
