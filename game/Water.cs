using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Alles, was man von Wasser sieht und liest: Pumpen, Druckstation und der Anschluss am Kraftwerk. Rohre zeichnet Energies.Oil.View.cs, hier blau.

public static partial class Catalog
{
    static void AddWater(Blueprint plan, Action<int, string, string> add)
    {
        add(plan.Count(EntityKind.WellPump) + plan.Count(EntityKind.ShorePump), T("Wasserpumpe"), T("Wasserpumpen")); add(plan.Count(EntityKind.Booster), T("Druckstation"), T("Druckstationen")); add(plan.Count(EntityKind.Purifier), T("Wasseraufbereitung"), T("Wasseraufbereitungen"));
    }

    static string? WaterGives(Blueprint plan)
    {
        int grams = plan.Count(EntityKind.WellPump) * WaterRules.WellGrams + plan.Count(EntityKind.ShorePump) * WaterRules.ShoreGrams;
        return grams > 0 ? T($"bis {Kilos(grams * World.TicksPerSecond)} Wasser") : plan.Count(EntityKind.Purifier) > 0 ? T("aufbereitetes Wasser") : plan.Count(EntityKind.Booster) > 0 ? T("Druck für lange Rohre") : null;
    }

    /// <summary>Wasser für volle Leistung: „5 kg/s Wasser“.</summary>
    internal static string Thirst(World w, EntityKind plant) => Kilos(w.ThirstOf(plant) * World.TicksPerSecond) is var much && plant == EntityKind.Plant3 ? T($"{much} aufbereitetes Wasser") : T($"{much} Wasser");

    /// <summary>Die Zeile über Wasser auf der Karte eines Kohlekraftwerks. Auf Karten ohne Wasserregel gibt es sie nicht.</summary>
    static (string, string)[] WaterFact(World w, EntityKind plant) => !w.Wet ? [] : plant == EntityKind.Plant3
        ? [(T("Wasser"), T($"{Kilos(w.ThirstOf(plant) * World.TicksPerSecond)} aufbereitet"))] : [(T("und"), Thirst(w, plant))];

    static List<(string word, string value)> WaterFacts(World w, EntityKind k) => k == EntityKind.Purifier
        ? new() { (T("reinigt"), T($"bis {Kilos(WaterRules.PurifierGrams * World.TicksPerSecond)} Wasser")), (T("braucht"), Units.Power(WaterRules.PurifierKw)), (T("für"), Catalog.Of(EntityKind.Plant3).Name) }
        : k == EntityKind.Booster
        ? new() { (T("schiebt"), T($"bis {Kilos(WaterRules.PipeGrams * World.TicksPerSecond)} Wasser")), (T("braucht"), Units.Power(WaterRules.BoosterKw)), (T("hilft ab"), T($"{Units.Length(WaterRules.FreeCells)} Rohr")) }
        : new() { (T("liefert"), T($"bis {Kilos((k == EntityKind.ShorePump ? WaterRules.ShoreGrams : WaterRules.WellGrams) * World.TicksPerSecond)} Wasser")), (T("braucht"), Units.Power(k == EntityKind.ShorePump ? WaterRules.ShoreKw : WaterRules.WellKw)), (T("Platz"), k == EntityKind.ShorePump ? T("halb im Wasser") : T("überall")) };
}

public partial class Hud
{
    string WaterPreview(EntityKind kind, Vector2I at)
    {
        string weak = kind == EntityKind.ShorePump && Main.Sim.OutletInWater(kind, at.X, at.Y, Main.BuildDir) ? T("\nder Auslass zeigt ins Wasser")
            : Main.Sim.PoleFor(at.X, at.Y, World.SizeOf(kind)) == null ? T("\nohne Strommast nur ein Viertel") : "";
        if (kind == EntityKind.Purifier) return T($"bis {Kilos(WaterRules.PurifierGrams * World.TicksPerSecond)} aufbereitetes Wasser") + weak;
        return T($"bis {Kilos((kind switch { EntityKind.ShorePump => WaterRules.ShoreGrams, EntityKind.WellPump => WaterRules.WellGrams, _ => WaterRules.PipeGrams }) * World.TicksPerSecond)} Wasser") + weak;
    }

    /// <summary>Ohne Strom steht eine Pumpe nicht still, sie schafft nur weniger.</summary>
    string? WeakPump(Entity e, int percent) => PowerProblem(e, percent) is { } why ? percent <= WaterRules.IdlePercent ? T($"{why}, nur ein Viertel") : why : null;

    string? WaterProblem(Entity e) => e switch
    {
        WaterPump { Kind: EntityKind.ShorePump } p when Main.Sim.OutletInWater(p.Kind, p.X, p.Y, p.Dir) => T("der Auslass zeigt ins Wasser"),
        WaterPump p => !p.Ports[0].Used ? T("kein Rohr am Auslass") : WeakPump(p, p.Power),
        Booster b => !b.In.Used ? T("kein Rohr am Einlass") : !b.Out.Used ? T("kein Rohr am Auslass") : b.Idle ? T("ein Rohr führt außen herum")
            : Main.Sim.Reversed(b) ? T("steht falsch herum") : Main.Sim.NoPumpBefore(b) ? T("davor ist keine Pumpe") : WeakPump(b, b.Power),
        _ => null,
    };

    (string, string) WaterTip(Entity e) => e switch
    {
        WaterPump p => (T($"{Kilos(p.GramsPerSecond, p.Most * World.TicksPerSecond)} Wasser"), Resting(p) ?? OwnPower(p, p.Power)),
        Booster { Cleans: true } c => (T($"{Kilos(c.GramsPerSecond, c.Most * World.TicksPerSecond)} aufbereitetes Wasser"), OwnPower(c, c.Power)),
        Booster b => (T($"{Kilos(b.GramsPerSecond, WaterRules.PipeGrams * World.TicksPerSecond)} Wasser"), OwnPower(b, b.Power)),
        _ => ("", ""),
    };

    /// <summary>Die Leitung ist voll, und die Pumpe könnte noch mehr: Entweder reicht es allen, oder unterwegs ist es zu eng oder zu weit.</summary>
    string? Resting(WaterPump p) => !p.Ports[0].Used || p.Ports[0].Net.Free > 0 || p.GramsPerSecond > p.Now * World.TicksPerSecond * 0.95 ? null
        : Main.Sim.WaterShort(p.Ports[0].Net) ? T("mehr kommt nicht durch") : T("mehr braucht gerade niemand");

    /// <summary>Was Pumpen, Druckstationen und Kraftwerke in einer Leitung bewegen.</summary>
    (double In, double Out) WaterFlow(PipeNet net)
    {
        var sim = Main.Sim; double come = 0, go = 0;
        foreach (var p in sim.WaterPumps) if (p.Ports[0].Net == net) come += p.GramsPerSecond;
        foreach (var b in sim.Boosters) { if (b.Out.Net == net) come += b.GramsPerSecond; if (b.In.Net == net) go += b.GramsPerSecond; }
        foreach (var p in sim.Plants) if (p.NeedsWater && p.Ports[0].Net == net) go += sim.ThirstPerSecond(p);
        return (come, go);
    }

    void WaterRows(Entity e, List<DetailPanel.Row> rows, string icon, string name, string about)
    {
        var sim = Main.Sim;
        void Head(string sub) { rows.Add(new(DetailPanel.Kind.Head, name, about != "" ? about : sub, about != "", Icon: icon)); rows.Add(new(DetailPanel.Kind.Line)); }
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Bar(double value, double most) => rows.Add(new(DetailPanel.Kind.Bar, "", "", false, value / Math.Max(1e-9, most), -1));
        void OwnUse(int percent) { if (sim.NeedKw(e) is > 0 and var need) { rows.Add(new(DetailPanel.Kind.Line)); Pair(T("bekommt Strom"), Units.Filled(need * percent / 100, need, power: true)); } }
        if (e is WaterPump p)
        {
            double most = p.Most * World.TicksPerSecond;
            Head(Resting(p) ?? (p.GramsPerSecond > 0 ? T("fördert") : T("wartet")));
            Bar(p.GramsPerSecond, most); Pair(T("fördert Wasser"), Kilos(p.GramsPerSecond, most));
            OwnUse(p.Power);
        }
        else if (e is Booster b)
        {
            double most = b.Most * World.TicksPerSecond;
            Head(b.GramsPerSecond > 0 ? b.Cleans ? T("bereitet Wasser auf") : T("schiebt Wasser weiter") : T("wartet"));
            Bar(b.GramsPerSecond, most); Pair(b.Cleans ? T("bereitet auf") : T("schiebt weiter"), Kilos(b.GramsPerSecond, most));
            if (sim.WaterWay(b) is { } far && WaterRules.PercentAfter(far) is < 100 and var pressure) { Pair(T("Rohr davor"), Units.Length(far)); Pair(T("Druck davor"), T($"{pressure} %")); }
            OwnUse(b.Power);
        }
    }

    /// <summary>Im Fenster eines Kraftwerks: wie viel Wasser es braucht, und woran es liegt, wenn es nicht reicht.</summary>
    void PlantWater(Plant p, Action<string> title, Action<string, string> pair, Action<double, double> bar, Action<string> text)
    {
        var sim = Main.Sim;
        if (!p.NeedsWater) return;
        bool pure = p.Kind == EntityKind.Plant3;
        double most = sim.ThirstOf(p.Kind) * World.TicksPerSecond, full = sim.MaxKwOf(p.Kind), comes = most * Math.Min(1, p.WaterKw / full);
        title(pure ? T("Aufbereitetes Wasser") : T("Wasser"));
        if (comes < most) pair(T("kann bekommen"), Kilos(comes, most)); else pair(T("verbraucht"), Kilos(sim.ThirstPerSecond(p), most));
        bar(comes < most ? comes : sim.ThirstPerSecond(p), most);
        if (!p.Ports[0].Used) { text(T("Es ist kein Wasser angeschlossen.")); return; }
        if (sim.WaterWay(p) is { } far && WaterRules.PercentAfter(far) is < 100 and var pressure) { pair(T("Rohr bis hierher"), Units.Length(far)); pair(T("Druck"), T($"{pressure} %")); }
        string throughput = Kilos(WaterRules.PipeGrams * World.TicksPerSecond);
        string? why = comes >= most ? null : sim.WaterLackOf(p) switch
        {
            WaterLack.NoPump => pure ? T("Vor der Wasseraufbereitung ist keine Pumpe.") : T("In dieser Leitung ist keine Pumpe."),
            WaterLack.NoPurifier => T("In dieser Leitung ist keine Wasseraufbereitung."),
            WaterLack.Reversed => T("Die Druckstation in dieser Leitung steht falsch herum. Das Wasser kommt auf der anderen Seite an."),
            WaterLack.Pumps => T("Mehr schaffen die Pumpen nicht."),
            WaterLack.PumpPower => T("Den Pumpen fehlt Strom."),
            WaterLack.PipeFull => T($"Das Rohr ist voll, mehr als {throughput} passen nicht hindurch."),
            WaterLack.OnePipe => T($"Durch ein Rohr passen höchstens {throughput}. Der zweite Anschluss ist noch frei."),
            WaterLack.Pressure => T("Auf dem langen Weg geht Druck verloren."),
            WaterLack.Booster => T("Der Druckstation davor fehlt Strom."),
            WaterLack.Purifier => T("Mehr schafft die Wasseraufbereitung nicht."),
            WaterLack.PurifierPower => T("Der Wasseraufbereitung fehlt Strom."),
            WaterLack.PressureBefore => T("Schon vor der Druckstation geht Druck verloren."),
            _ => null,
        };
        if (why != null) text(why);
    }
}

public partial class WorldView
{
    void FindWaterFlowing()
    {
        foreach (var p in Sim.WaterPumps) if (p.GramsPerSecond > 0) _flowing.Add(p.Ports[0].Net);
        foreach (var b in Sim.Boosters) if (b.GramsPerSecond > 0) _flowing.Add(b.Out.Net);
    }

    /// <summary>Hängt das Rohr in der Hand an etwas mit Wasser? Dann hat es gleich dessen Farbe.</summary>
    Fluid WaterNext(int x, int y, int joined)
    {
        for (var d = Dir.East; d <= Dir.North; d++)
        {
            if ((joined & 1 << (int)d) == 0) continue;
            int nx = x + d.Dx(), ny = y + d.Dy();
            if (Sim.PipeAt(nx, ny) is { } p) { if (p.On(d.Opposite()).Net.Fluid is (Fluid.Water or Fluid.Pure) and var f) return f; }
            else if (Sim.At(nx, ny) is IPiped m) foreach (var port in m.Ports) if (port.X == nx && port.Y == ny && port.Side == d.Opposite() && port.Net.Fluid is (Fluid.Water or Fluid.Pure) and var g) return g;
        }
        return Fluid.None;
    }

    void DrawWaterPump(EntityKind kind, Vector2 o, Dir dir, WaterPump? p)
    {
        var art = Atlas.Oil.Machines[kind]; int d = (int)dir;
        Pic(art.Body[d], o);
        float share = p == null ? 0 : Mathf.Clamp((float)(p.GramsPerSecond / (p.Most * World.TicksPerSecond)), 0, 1);
        Pic(art.Run[d][p == null ? 0 : (int)(Move(p, share == 0 ? 0 : 0.25f + 1.3f * share).Fast * art.Run[d].Length)], o); // ohne Strom dreht es sich nur müde
        if (p == null) return;
        if (OnPole(p)) Pic(Atlas.RoofInsulator, o + Roof(kind, dir));
        DrawJoints(p.Ports);
    }

    /// <summary>Druckstation und Wasseraufbereitung.</summary>
    void DrawBooster(EntityKind kind, Vector2 o, Dir dir, Booster? b)
    {
        var art = Atlas.Oil.Machines[kind]; int d = (int)dir;
        Pic(art.Body[d], o);
        Pic(art.Run[d][b == null ? 0 : (int)(Move(b, b.GramsPerSecond > 0 ? 1.6f : 0).Fast * art.Run[d].Length)], o);
        var needle = Atlas.Oil.Needle[d]; // zeigt, wie voll die Leitung dahinter steht
        if (kind == EntityKind.Booster) Pic(b == null || b.Idle || b.Out.Net.Grams == 0 ? needle[0] : Step(needle, b.Out.Net.Level), o);
        if (b == null) return;
        if (OnPole(b)) Pic(Atlas.RoofInsulator, o + Roof(kind, dir));
        DrawJoints(b.Ports);
    }

    /// <summary>Flansche für Wasser an beiden Seiten eines Kraftwerks. Den hinten muss man vor dem Gebäude zeichnen.</summary>
    void DrawInlets(EntityKind kind, Vector2 o, Dir dir, Plant? p, bool behind)
    {
        if (p == null ? !Sim.Wet : !p.NeedsWater) return;
        foreach (var port in OilRules.PortsAt(kind, 0, 0, dir)) if (port.Side == Dir.North == behind) Pic(Atlas.Oil.InletOf(kind)[(int)port.Side], o + new Vector2(port.X * TileW, port.Y * TileH));
        if (p != null && !behind) DrawJoints(p.Ports);
    }
}
