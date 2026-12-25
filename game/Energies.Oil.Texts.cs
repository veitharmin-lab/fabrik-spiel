using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Alles, was über Öl zu lesen ist: Werte im Katalog, Zeilen an der Maus und im Fenster nach dem Anklicken.

public static partial class Catalog
{
    /// <summary>None steht hier hinter „nimmt“.</summary>
    public static Good Of(Fluid f) => f switch { Fluid.Heavy => new("Schweröl", "kein Schweröl"), Fluid.Diesel => new("Diesel", "keinen Diesel"), Fluid.Gas => new("Gas", "kein Gas"), _ => new("Rohöl", "kein Rohöl") };
    /// <summary>Was durch einen Anschluss geht.</summary>
    public static string Of(Port p) => PipeRules.Only(p.Accepts) is var f and not Fluid.None ? Of(f).Name : "Rohöl, Schweröl";

    static string Kilos(double grams) => Units.Rate(grams / 1000);

    static void AddOil(Blueprint plan, Action<int, string, string> add)
    {
        add(plan.Count(EntityKind.Pump), "Tiefpumpe", "Tiefpumpen"); add(plan.Count(EntityKind.Column), "Kolonne", "Kolonnen"); add(plan.Count(EntityKind.Coker), "Koker", "Koker");
        add(plan.Count(EntityKind.Injector), "Einpresssonde", "Einpresssonden"); add(plan.Count(EntityKind.Tank), "Tank", "Tanks");
    }

    /// <summary>Was ein Bauplan ohne eigenes Kraftwerk mit Öl macht.</summary>
    static string? OilGives(Blueprint plan) => plan.Count(EntityKind.Coker) > 0 ? "Diesel und Koks" : plan.Count(EntityKind.Column) > 0 ? "Diesel und Schweröl"
        : plan.Count(EntityKind.Pump) is > 0 and var n ? $"bis {Kilos(n * OilRules.PumpGrams * World.TicksPerSecond)} Rohöl" : plan.Count(EntityKind.Injector) > 0 ? "Gas zurück ins Ölfeld"
        : plan.Count(EntityKind.Tank) is > 0 and var t ? $"Platz für {Units.Mass(t * PipeRules.TankRoom / 1000)}" : null;

    static List<(string word, string value)> OilFacts(World w, EntityKind k)
    {
        const int ticks = World.TicksPerSecond;
        string field = $"Ölfeld, {2 * Units.MetersPerCell:0} × {2 * Units.MetersPerCell:0} m";
        string Rate(RefinerSpec s, double part) => Kilos(part * s.Halves * ticks / 2);
        switch (k)
        {
            case EntityKind.Pump: return new() { ("liefert", $"bis {Kilos(OilRules.PumpGrams * ticks)} Rohöl"), ("braucht", Units.Power(OilRules.PumpKw)), ("steht auf", field) };
            case EntityKind.Tank: return new() { ("fasst", Units.Mass(PipeRules.TankRoom / 1000)), ("darin", "nur ein Stoff") };
            case EntityKind.Pipe: return new() { ("trägt", "nur einen Stoff"), ("quer darüber", "eine Brücke") };
            case EntityKind.OilPlant or EntityKind.MotorHall:
                string fuel = Kilos(BurnerSpec.Of(k).Grams * ticks);
                return k == EntityKind.MotorHall ? new() { ("liefert", Units.Power(w.BurnerKwOf(k))), ("braucht", $"{fuel} Diesel") } : new() { ("liefert", Units.Power(w.BurnerKwOf(k))), ("braucht", $"{fuel} Rohöl"), ("oder", $"{fuel} Schweröl") };
            case EntityKind.Column:
                var c = RefinerSpec.Column;
                return new() { ("liefert", $"{Rate(c, c.Out[1].Grams)} Diesel"), ("und", $"{Rate(c, c.Out[0].Grams)} Schweröl"), ("braucht", $"{Rate(c, c.In)} Rohöl"), ("und", Units.Power(c.Kw)) };
            case EntityKind.Coker:
                var o = RefinerSpec.Coker;
                return new() { ("liefert", $"{Rate(o, o.Out[0].Grams)} Diesel"), ("und", $"{Rate(o, o.Coke)} Koks"), ("braucht", $"{Rate(o, o.In)} Schweröl"), ("und", Units.Power(o.Kw)) };
            default: return new() { ("holt heraus", $"bis {Kilos(InjectorRules.Grams * InjectorRules.Lift * ticks)} Rohöl"), ("braucht", $"{Kilos(InjectorRules.Grams * ticks)} Gas"), ("und", Units.Power(InjectorRules.Kw)), ("steht auf", field) };
        }
    }
}

public partial class Hud
{
    static string Kilos(double grams) => Units.Rate(grams / 1000);
    static string Kilos(double grams, double of) => Units.Rate(grams / 1000, of / 1000);
    static string Tons(double grams, double of) => Units.Filled(grams / 1000, of / 1000);

    // ---- Beim Hinstellen ----

    string OilPreview(EntityKind kind, Vector2I at)
    {
        var sim = Main.Sim;
        switch (kind)
        {
            case EntityKind.Pipe:
                if (Main.Across is { } into) return sim.PipeClash(at.X, at.Y, into, PipeRules.Drawn) == null ? "loslassen verbindet\nweiter wird es eine Brücke" : "weiter wird es eine Brücke";
                return sim.PipeAt(at.X, at.Y) is { } p ? Holds(p.Main.Net) : "ziehen, um zu verbinden";
            case EntityKind.Tank: return $"fasst {Units.Mass(PipeRules.TankRoom / 1000)}";
            case EntityKind.OilPlant or EntityKind.MotorHall: return $"bis {Kilos(BurnerSpec.Of(kind).Grams * World.TicksPerSecond)} {(kind == EntityKind.MotorHall ? "Diesel" : "Öl")}";
            case EntityKind.Column: return $"bis {Kilos(RefinerSpec.Column.In * RefinerSpec.Column.Halves * World.TicksPerSecond / 2.0)} Rohöl";
            case EntityKind.Coker: return $"bis {Kilos(RefinerSpec.Coker.In * RefinerSpec.Coker.Halves * World.TicksPerSecond / 2.0)} Schweröl";
            case EntityKind.Injector: return $"holt mit Gas bis {Kilos(InjectorRules.Grams * InjectorRules.Lift * World.TicksPerSecond)} mehr aus dem Feld";
        }
        if (sim.PumpPreview(at.X, at.Y) is not var (before, after, field)) return "";
        if (before == 0) return $"auf Dauer {Kilos(after)} Rohöl";
        return (after > before ? $"auf Dauer {Kilos(after - before)} mehr" : "das Feld gibt nicht mehr her") + $"\nalle Pumpen darauf zusammen {Kilos(after)}";
    }

    /// <summary>Wer auf den Boden zeigt, will wissen, ob sich das Feld lohnt.</summary>
    string OilHere(Vector2I at) => Main.Sim.FieldAt(at.X, at.Y) is not { } f ? "" : Main.Sim.Pumps.Any(p => p.Field == f) ? $"Druck im Feld {f.Pressure * 100:0} %" : $"auf Dauer bis {Kilos(f.Strength)}";

    // ---- Kurz ----

    /// <summary>Was in einer Leitung steht. Nimmt am anderen Ende jemand alles sofort ab, steht nichts darin, und trotzdem fließt es.</summary>
    string Holds(PipeNet net) => net.Fluid == Fluid.None ? "leeres Rohr" : $"{Catalog.Of(net.Fluid).Name}, {(net.Grams > 0 ? $"{Math.Clamp(Math.Round(net.Level * 100), 1, 100):0} % voll" : FlowOf(net).In is > 0 and var flow ? Kilos(flow) : "gerade leer")}";

    string? OilProblem(Entity e)
    {
        switch (e)
        {
            case Pump p: return !p.Ports[0].Used ? "kein Rohr am Auslass" : p.Field is { SteadyPressure: <= OilRules.LeastPercent * 100 } ? "zu viele Pumpen auf dem Feld" : PowerProblem(p, p.Power);
            case Burner b:
                string fuel = b.Kind == EntityKind.MotorHall ? "Diesel" : "Öl";
                return !b.Ports[0].Used ? "kein Rohr am Einlass" : !Main.View.Connected(b) ? "kein Kabel" : !b.HasUse ? "keine Stadt am Kabel" : b.AvailableKw == 0 ? $"kein {fuel}" : b.LoadKw >= b.AvailableKw && b.AvailableKw < b.MaxKw * 9 / 10 ? $"zu wenig {fuel}" : null;
            case Refiner r:
                if (!r.Ports[0].Used) return "kein Rohr am Einlass";
                for (int i = 0; i < r.Spec.Out.Length; i++) if (r.Spec.Out[i].Fluid != Fluid.Gas && !r.Ports[i + 1].Used) return $"kein Rohr für {Catalog.Of(r.Spec.Out[i].Fluid).Name}";
                return PowerProblem(r, r.Power) ?? (r.Halt == RefinerHalt.Hungry ? $"{(r.GramsPerSecond == 0 ? "kein" : "zu wenig")} {InputOf(r)}" : null);
            case Injector i: return !i.Ports[0].Used ? "kein Rohr am Einlass" : PowerProblem(i, i.Power) ?? (i.GramsPerSecond == 0 && !i.Full ? "kein Gas" : null);
            default: return null;
        }
    }

    static string InputOf(Refiner r) => r.Kind == EntityKind.Coker ? "Schweröl" : "Rohöl";

    /// <summary>Warum eine Anlage gerade wartet. Das ist kein Fehler, sie macht weiter, sobald wieder Platz ist.</summary>
    static string? Waits(Refiner r) => r.Halt switch { RefinerHalt.HeavyFull => "wartet, niemand nimmt Schweröl", RefinerHalt.DieselFull => "wartet, niemand nimmt Diesel", RefinerHalt.CokeFull => "wartet, das Band ist voll", _ => null };

    (string, string) OilTip(Entity e) => e switch
    {
        Pipe p => (Holds(p.Main.Net), p.Over is { } over && over.Net != p.Main.Net ? $"darüber {Holds(over.Net)}" : ""),
        OilTank t => (t.Node.Net.Grams == 0 ? "leer" : $"{Tons(t.Node.Net.Level * PipeRules.TankRoom, PipeRules.TankRoom)} {Catalog.Of(t.Node.Net.Fluid).Name}", ""),
        Pump p => ($"{Kilos(p.GramsPerSecond, p.MostPerSecond)} Rohöl", p.Full ? "wartet, die Leitung ist voll" : p.Field is { } f ? $"Druck im Feld {f.Pressure * 100:0} %" : ""),
        Burner b => (Units.Power(b.LoadKw, b.MaxKw), ""),
        Refiner r => ($"{Kilos(r.GramsPerSecond, r.MaxPerSecond)} {InputOf(r)}", Waits(r) ?? OwnPower(r, r.Power)),
        Injector i => i.Full ? ("das Feld ist voll", "") : ($"{Kilos(i.GramsPerSecond, InjectorRules.Grams * World.TicksPerSecond)} Gas", OwnPower(i, i.Power)),
        _ => ("", ""),
    };

    // ---- Ausführlich ----

    /// <summary>Was in eine Leitung hineinkommt und was hinausgeht, in Gramm je Sekunde.</summary>
    (double In, double Out) FlowOf(PipeNet net)
    {
        var sim = Main.Sim; double come = 0, go = 0;
        foreach (var p in sim.Pumps) if (p.Ports[0].Net == net) come += p.GramsPerSecond;
        foreach (var b in sim.Burners) if (b.Net == net) go += b.GramsPerSecond;
        foreach (var i in sim.Injectors) if (i.Ports[0].Net == net) go += i.GramsPerSecond;
        foreach (var r in sim.Refiners)
        {
            if (r.Ports[0].Net == net) go += r.GramsPerSecond;
            for (int i = 0; i < r.Spec.Out.Length; i++) if (r.Ports[i + 1].Net == net) come += MadeBy(r, i);
        }
        return (come, go);
    }

    /// <summary>So viel geht an diesem Ausgang in die Leitung.</summary>
    static double MadeBy(Refiner r, int i) => r.GramsPerSecond * r.Spec.Out[i].Grams / r.Spec.In - (r.Spec.Out[i].Fluid == Fluid.Gas ? r.FlarePerSecond : 0);

    void OilRows(Entity e, List<DetailPanel.Row> rows, string icon, string name, string about)
    {
        var sim = Main.Sim;
        void Head(string sub) { rows.Add(new(DetailPanel.Kind.Head, name, about != "" ? about : sub, about != "", Icon: icon)); Line(); }
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Title(string text) => rows.Add(new(DetailPanel.Kind.Title, text));
        void Text(string text) => rows.Add(new(DetailPanel.Kind.Text, "", text));
        void Bar(double value, double most, double mark = -1, bool power = false) => rows.Add(new(DetailPanel.Kind.Bar, "", "", power, value / Math.Max(1e-9, most), mark < 0 ? -1 : mark / Math.Max(1e-9, most)));
        void OwnUse(int percent) { if (sim.NeedKw(e) is > 0 and var need) { Line(); Pair("bekommt Strom", Units.Filled(need * percent / 100, need, power: true)); } }
        void Net(PipeNet net)
        {
            var (come, go) = FlowOf(net);
            Pair(net.Fluid == Fluid.None ? "darin" : Catalog.Of(net.Fluid).Name, net.Grams > 0 ? Tons(net.Grams, net.Room) : come > 0 ? "fließt gleich weiter" : "nichts");
            Bar(net.Level, 1);
            if (net.Tanks > 0) Pair("Tanks daran", $"{net.Tanks}");
            Pair("kommt hinein", Kilos(come)); Pair("geht hinaus", Kilos(go));
            if (go - come > 100 && net.Grams / (go - come) is var left and > 5) Pair("reicht so noch", Time(left));
            else if (come - go > 100 && net.Free / (come - go) is var fill and > 5) Pair("voll in", Time(fill));
        }
        static string Time(double seconds) => seconds < 90 ? $"{seconds:0} s" : seconds < 5400 ? $"{seconds / 60:0} min" : $"{seconds / 3600:0.#} Std";
        switch (e)
        {
            case Pipe p:
                Head(p.IsBridge ? "zwei Rohre kreuzen sich, ohne sich zu verbinden" : "verbindet nur, wohin man es gezogen hat");
                if (p.Over is { } over && over.Net != p.Main.Net) { Title("Unten"); Net(p.Main.Net); Line(); Title("Darüber"); Net(over.Net); } else Net(p.Main.Net);
                break;
            case OilTank t:
                Head(t.Node.Net.Grams == 0 ? "leer" : "steht zusammen mit seiner Leitung gleich hoch");
                Net(t.Node.Net);
                Text("Ein Tank macht seine Leitung größer. Er füllt sich mit dem, was gerade niemand braucht.");
                break;
            case Pump p:
                Head(p.Full ? "wartet, die Leitung ist voll" : p.Grams > 0 ? "fördert" : "wartet auf Druck");
                Bar(p.GramsPerSecond, p.MostPerSecond);
                Pair("fördert Rohöl", Kilos(p.GramsPerSecond, p.MostPerSecond)); Pair("Öl unter der Pumpe", $"{p.Cells * 25} %");
                OwnUse(p.Power);
                if (p.Field is { } f)
                {
                    Line(); Title("Das Ölfeld");
                    Pair("Druck", $"{f.Pressure * 100:0} %"); Bar(f.Pressure, 1);
                    Pair("Pumpen darauf", $"{sim.Pumps.Count(o => o.Field == f)}");
                    Pair("zusammen auf Dauer", Kilos(f.SteadyGrams, Math.Max(f.Strength, f.SteadyGrams)));
                    Text(f.SteadyPressure < 4_500 ? "Es sind zu viele Pumpen. Mit weniger käme mehr heraus, denn am meisten fließt nach, wenn das Feld halb voll ist."
                        : f.SteadyPressure > 6_000 ? "Das Feld verträgt noch mehr Pumpen. Ganz leer wird es nie." : "Mehr gibt das Feld kaum her. Ganz leer wird es nie.");
                }
                break;
            case Burner b:
                bool motor = b.Kind == EntityKind.MotorHall;
                Head(b.LoadKw >= b.MaxKw ? "läuft voll" : b.LoadKw > 0 ? "liefert, was das Netz braucht" : "niemand braucht gerade Strom");
                Bar(b.LoadKw, b.MaxKw, b.AvailableKw, power: true);
                Pair("liefert", Units.Filled(b.LoadKw, b.MaxKw, power: true)); Pair("auf Dauer möglich", Units.Power(b.SteadyKw));
                if (b.FactoryKw > 0) Pair("an die eigene Fabrik", Units.Power(b.FactoryKw));
                if (b.SurplusKw >= PowerRules.HouseKw) Pair("übrig, ins Netz", Units.Power(b.SurplusKw));
                Pair($"verbrennt {Catalog.Of(b.Net.Fluid == Fluid.None ? motor ? Fluid.Diesel : Fluid.Crude : b.Net.Fluid).Name}", Kilos(b.GramsPerSecond, b.Spec.Grams * World.TicksPerSecond));
                Line(); Title("In der Leitung"); Net(b.Net);
                Text(b.Over && b.Net.Fluid is Fluid.Heavy or Fluid.Diesel ? "Die Leitung läuft fast über. Bis wieder Platz ist, liefert es noch vor der Kohle."
                    : motor ? "Motoren holen aus jedem Kilo doppelt so viel Strom. Sie springen ein, wenn sonst nichts mehr reicht." : "Öl kann warten. Deshalb gehen Wind, Sonne und Kohle vor.");
                break;
            case Refiner r:
                Head(Waits(r) ?? (r.GramsPerSecond > 0 ? "arbeitet" : "fährt hoch"));
                Bar(r.GramsPerSecond, r.MaxPerSecond);
                Pair($"zerlegt {InputOf(r)}", Kilos(r.GramsPerSecond, r.MaxPerSecond));
                Line(); Title("Daraus wird");
                for (int i = 0; i < r.Spec.Out.Length; i++) Pair(Catalog.Of(r.Spec.Out[i].Fluid).Name, Kilos(r.GramsPerSecond * r.Spec.Out[i].Grams / r.Spec.In));
                if (r.Spec.Coke > 0) Pair("Koks", Kilos(r.GramsPerSecond * r.Spec.Coke / r.Spec.In));
                if (r.FlarePerSecond > 0) Pair("Gas, das oben verbrennt", Kilos(r.FlarePerSecond));
                OwnUse(r.Power);
                Text(r.Kind == EntityKind.Coker ? "Im Koker wird aus dem zähen Rest noch einmal Diesel. Übrig bleibt Koks, der in Kraftwerken so gut brennt wie Kohle."
                    : "Diesel und Schweröl müssen beide abfließen, sonst steht sie still. Nur das Gas kann als Flamme in die Luft.");
                break;
            case Injector i:
                Head(i.Full ? "wartet, das Feld ist voll" : "drückt Gas ins Feld");
                Bar(i.GramsPerSecond, InjectorRules.Grams * World.TicksPerSecond);
                Pair("presst Gas ein", Kilos(i.GramsPerSecond, InjectorRules.Grams * World.TicksPerSecond)); Pair("bringt Rohöl", Kilos(i.GramsPerSecond * InjectorRules.Lift));
                if (i.Field is { } under) Pair("Druck im Feld", $"{under.Pressure * 100:0} %");
                OwnUse(i.Power);
                Text($"Jedes Kilo Gas drückt {InjectorRules.Lift} kg Öl aus dem Gestein zu den Pumpen.");
                break;
        }
    }

    /// <summary>Städte ruhen, wenn der Strom auf Dauer nicht reicht. Woran es liegt, hängt an den Quellen.</summary>
    internal static string LastingLack(World w) => w.Burners.Count == 0 ? "zu wenig Wind im Schnitt" : w.Turbines.Count == 0 ? "auf Dauer zu wenig Öl" : "auf Dauer zu wenig Strom";
}
