using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Alles, was über Solar zu lesen ist: Werte im Katalog, Zeilen an der Maus und im Fenster nach dem Anklicken.

public static partial class Catalog
{
    /// <summary>Was die Module in einem Bauplan am Mittag durch seine Wechselrichter bringen.</summary>
    static int SunKwOf(World w, Blueprint plan)
    {
        long modules = 0;
        foreach (var k in new[] { EntityKind.Module, EntityKind.CrystalModule }) modules += (long)plan.Count(k) * w.ModuleKwOf(k) * 95 / 100; // eine Seite liegt meist frei
        return (int)Math.Min(modules, (long)plan.Count(EntityKind.Inverter) * w.InverterMaxKw);
    }

    static void AddSun(Blueprint plan, Action<int, string, string> add)
    {
        add(plan.Count(EntityKind.Module), "Solarmodul", "Solarmodule"); add(plan.Count(EntityKind.CrystalModule), "Kristallmodul", "Kristallmodule");
        add(plan.Count(EntityKind.Inverter), "Wechselrichter", T("Wechselrichter", "viele")); add(plan.Count(EntityKind.SunTower), "Sonnenturm", "Sonnentürme");
        add(plan.Count(EntityKind.Mirror), "Spiegel", T("Spiegel", "viele")); add(plan.Count(EntityKind.SandStore), "Sandspeicher", T("Sandspeicher", "viele"));
    }

    static List<(string word, string value)> SunFacts(World w, EntityKind k) => k switch
    {
        EntityKind.Module or EntityKind.CrystalModule => new() { ("liefert", $"am Mittag {Units.Power(w.ModuleKwOf(k))}"), ("im Schnitt", Units.Power(w.ModuleKwOf(k) * SunRules.MeanPercent / 100)), ("braucht", Low(T("Wechselrichter", "viele"))) },
        EntityKind.Inverter => new() { ("liefert", $"bis {Units.Power(w.InverterMaxKw)}"), ("braucht", $"etwa {Math.Ceiling(w.InverterMaxKw / (0.95 * w.ModuleKwOf(EntityKind.Module))):0} Solarmodule") },
        EntityKind.SandStore => new() { ("speichert", Units.Energy(w.SandCapacity / (3600.0 * World.TicksPerSecond))), ("liefert", $"bis {Units.Power(w.SandMaxKw)}"), (T("lädt mit", "Quelle"), w.Turbines.Count > 0 ? "Sonne oder Wind" : "übriger Sonne"), ("zurück kommen", $"{SandRules.EfficiencyPercent} %") },
        EntityKind.Mirror => new() { ("liefert", "Licht"), ("braucht", Low("Sonnenturm")), ("reicht", $"{Units.Length(SunRules.TowerReach)} weit"), ("am besten", "nördlich davon") },
        _ => new() { ("heizt", "Sandspeicher daneben"), ("braucht", $"Spiegel bis {Units.Length(SunRules.TowerReach)} weit"), ("und", Units.Power(TowerRules.Kw)) },
    };
}

public partial class Hud
{
    static int SunNow(World w) => w.SunArc * 100 / SunRules.Full;

    // ---- Beim Hinstellen ----

    string Left(EntityKind k) => Main.Sim.PiecesOf(k) is > 0 and var n ? $"noch {n:N0} fertig" : $"noch {Catalog.Words(k).none} fertig, nur geplant";

    string SunPreview(EntityKind kind, Vector2I at)
    {
        var sim = Main.Sim;
        switch (kind)
        {
            case EntityKind.Module or EntityKind.CrystalModule:
                int yield = sim.ModuleYieldAt(at.X, at.Y);
                return $"am Mittag {Units.Power(sim.ModuleKwOf(kind) * yield / 100)}, {Left(kind)}" + (sim.SootyAt(at.X, at.Y, World.SizeOf(kind)) ? "\nRuß vom Schornstein nimmt ihm Licht" : "");
            case EntityKind.Inverter:
                var fields = sim.Around(at.X, at.Y, 3).OfType<SunModule>().Select(m => m.Field).Where(f => f != null).Distinct().ToList();
                return fields.Count == 0 ? $"bis {Units.Power(sim.InverterMaxKw)}\nnoch kein Solarmodul daneben"
                    : $"am Mittag {Units.Power(Math.Min(sim.InverterMaxKw, fields.Sum(f => NoonOf(f) / (f.Inverters.Count + 1.0))))} von {fields.Sum(f => f.Modules.Count)} Modulen";
            case EntityKind.SandStore:
                return $"speichert {Units.Energy(sim.SandCapacity / KwhTicks)}" + (sim.Around(at.X, at.Y, 3).Any(e => e is SunTower) ? "\nder Turm füllt ihn" : "");
            case EntityKind.Mirror:
                return sim.TowerFor(at.X, at.Y) is not { } tower ? $"kein Sonnenturm im Umkreis von {Units.Length(SunRules.TowerReach)}" : $"{sim.MirrorYieldAt(at.X, at.Y, tower)} % vom Licht kommen an, {Left(kind)}";
            default:
                return "heizt Sandspeicher, die an ihm stehen";
        }
    }

    /// <summary>Alle Module einer Fläche am Mittag, mit Upgrades und Klima.</summary>
    double NoonOf(SunField f) => f.Modules.Sum(m => (double)Main.Sim.ModuleKwOf(m.Kind) * m.YieldPercent / 100);
    /// <summary>Strom, der aus dem Licht von Spiegeln wird. Percent zählt alle zusammen.</summary>
    double HeatOf(int percent) => (double)percent / 100 * SunRules.MirrorKw * (4 + Main.Sim.LevelOf(Upgrade.PlantPower)) / 4 * Main.Sim.SunPercent / 100 * SandRules.EfficiencyPercent / 100;

    /// <summary>Beim Ziehen: wie viele es würden und was sie zusammen bringen.</summary>
    string AreaPreview(EntityKind kind)
    {
        var sim = Main.Sim; var spots = Main.AreaSpots;
        if (spots.Count == 0) return kind == EntityKind.Mirror && sim.TowerFor(Main.AreaCorners.from.X, Main.AreaCorners.from.Y) == null ? "kein Sonnenturm in der Nähe" : "";
        string first = $"{spots.Count} {Catalog.Piece(kind, spots.Count)}, am Mittag ", left = $"\n{Left(kind)}";
        if (kind == EntityKind.Mirror) return first + $"{Units.Power(HeatOf(spots.Sum(s => sim.TowerFor(s.x, s.y) is { } t ? sim.MirrorYieldAt(s.x, s.y, t) : 0)))} für die Nacht" + left;
        var set = spots.ToHashSet(); double kw = 0; bool soot = false;
        foreach (var (x, y) in spots)
        {
            bool sooty = sim.SootyAt(x, y, 3); soot |= sooty;
            int beside = (set.Contains((x + 3, y)) ? 1 : 0) + (set.Contains((x - 3, y)) ? 1 : 0) + (set.Contains((x, y + 3)) ? 1 : 0) + (set.Contains((x, y - 3)) ? 1 : 0);
            kw += sim.ModuleKwOf(kind) * Math.Min(100, sim.ModuleYieldAt(x, y) + beside * SunRules.SidePercent * (sooty ? 0.7 : 1)) / 100;
        }
        return first + Units.Power(kw) + left + (soot ? "\nRuß vom Schornstein nimmt manchen Licht" : "");
    }

    // ---- Kurz ----

    string? SunProblem(Entity e) => e switch
    {
        SunModule { Field.Inverters.Count: 0 } => "kein Wechselrichter daneben",
        SunModule { Sooty: true } => "Ruß vom Schornstein",
        Mirror { Tower: null } => "kein Sonnenturm in der Nähe",
        Mirror { YieldPercent: < 60 } => "steht im Schatten",
        SunTower { Stores.Count: 0 } => "kein Sandspeicher daneben",
        SunTower { Mirrors.Count: 0 } => "noch keine Spiegel",
        SunTower t => PowerProblem(t, t.Power),
        _ => null,
    };

    (string, string) SunTip(Entity e)
    {
        var sim = Main.Sim;
        switch (e)
        {
            case SunModule m: double noon = sim.ModuleKwOf(m.Kind) * m.YieldPercent / 100.0; return (Units.Power(noon * sim.SunArc / SunRules.Full, noon), "");
            case Inverter v: return (Units.Power(v.LoadKw, v.MaxKw), sim.SunArc == 0 ? "Nacht" : $"Sonne {SunNow(sim)} %");
            case SandStore s: return (Stored(s), SandDoes(s));
            case Mirror m: return ($"{m.YieldPercent} % vom Licht kommen an", "");
            case SunTower t: return ($"füllt mit {Units.Power(t.HeatKw)}", $"{t.Mirrors.Count} Spiegel");
            default: return ("", "");
        }
    }

    string SandDoes(SandStore s) => s.LoadKw > 0 ? $"liefert {Units.Power(s.LoadKw)}" : s.ChargeKw > 0 ? $"lädt mit {Units.Power(s.ChargeKw)}"
        : s.Level > 0.96 ? "voll" : s.Heated && Main.Sim.SunTowers.Any(t => t.HeatKw > 0 && t.Stores.Contains(s)) ? "der Turm füllt ihn" : s.Level < 0.01 ? "leer, wartet auf Sonne" : "hält die Hitze";

    // ---- Ausführlich ----

    void SunRows(Entity e, List<DetailPanel.Row> rows, string icon, string name, string about)
    {
        var sim = Main.Sim; bool night = sim.SunArc == 0;
        void Head(string sub) { rows.Add(new(DetailPanel.Kind.Head, name, about != "" ? about : sub, about != "", Icon: icon)); Line(); }
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Title(string text) => rows.Add(new(DetailPanel.Kind.Title, text));
        void Text(string text) => rows.Add(new(DetailPanel.Kind.Text, "", text));
        void Bar(double value, double most, double mark = -1) => rows.Add(new(DetailPanel.Kind.Bar, "", "", true, value / Math.Max(1e-9, most), mark < 0 ? -1 : mark / Math.Max(1e-9, most)));
        switch (e)
        {
            case SunModule m:
                double noon = sim.ModuleKwOf(m.Kind) * m.YieldPercent / 100.0, now = noon * sim.SunArc / SunRules.Full;
                Head(night ? "Nacht" : "macht Strom aus Licht");
                Bar(now, sim.ModuleKwOf(m.Kind));
                Pair("bei dieser Sonne", Units.Power(now)); Pair("am Mittag", Units.Power(noon)); Pair("Ertrag", $"{m.YieldPercent} %");
                if (m.Field is { } f) { Line(); Title("Ganze Fläche"); Pair("Module", $"{f.Modules.Count}"); Pair(T("Wechselrichter", "viele"), $"{f.Inverters.Count}"); Pair("zusammen am Mittag", Units.Power(NoonOf(f))); }
                if (m.Sooty) Text($"Der Ruß eines Schornsteins macht es grau. Ab {Units.Length(SunRules.SootReach)} Abstand bleibt es sauber.");
                else if (m.Covered < 4) Text("An freien Seiten setzt sich Staub ab. Jedes Modul daneben hält ihn fern.");
                break;
            case Inverter v:
                Head(night ? "Nacht" : v.LoadKw > 0 ? "macht Netzstrom aus Sonne" : "niemand braucht gerade Strom");
                Bar(v.LoadKw, v.MaxKw, v.AvailableKw);
                Pair("liefert", Units.Filled(v.LoadKw, v.MaxKw, power: true));
                Pair("möglich bei dieser Sonne", Units.Power(v.AvailableKw)); Pair("am Mittag", Units.Power(v.NoonKw)); Pair("im Schnitt, Tag und Nacht", Units.Power(MeanOf(v)));
                if (v.FactoryKw > 0) Pair("an die eigene Fabrik", Units.Power(v.FactoryKw));
                if (v.SurplusKw >= PowerRules.HouseKw) Pair("übrig, ins Netz", Units.Power(v.SurplusKw));
                if (v.Fields.Count > 0)
                {
                    Line();
                    Pair("Module daneben", $"{v.Fields.Sum(q => q.Modules.Count)}"); int others = v.Fields.SelectMany(q => q.Inverters).Distinct().Count() - 1;
                    if (others > 0) Pair("teilt sie mit", others == 1 ? "einem anderen" : $"{others} anderen");
                    if (v.ModulesKw > v.MaxKw * 21L / 20) Text("Am Mittag kommt mehr an, als hindurchpasst. Dafür läuft er morgens und abends länger voll.");
                    else if (v.ModulesKw < v.MaxKw * 4L / 5) Text("Er kann noch mehr Module vertragen.");
                }
                break;
            case SandStore s:
                Head(SandDoes(s));
                Bar(s.Level, 1);
                Pair("Vorrat", Stored(s));
                if (s.ChargeKw > 0) Pair("lädt mit", Units.Filled(s.ChargeKw, s.TakeKw, power: true)); else Pair("liefert", Units.Filled(s.LoadKw, s.MaxKw, power: true));
                Pair("vom Strom kommt zurück", $"{s.EfficiencyPercent} %");
                if (sim.SandStores.Count > 1) Pair($"alle {sim.SandStores.Count} Sandspeicher", AllStored(sim.SandStores));
                Text(s.Heated ? "Der Turm füllt ihn mit glühendem Sand. Dazu lädt er mit Strom aus Wind und Sonne, den gerade niemand braucht." : "Er lädt nur mit Strom aus Wind und Sonne, den gerade niemand braucht. Heißer Sand hält die Wärme bis in die Nacht.");
                break;
            case Mirror m:
                Head(night ? "Nacht" : "wirft Licht auf den Turm");
                Bar(m.YieldPercent, 100);
                Pair("Licht, das ankommt", $"{m.YieldPercent} %");
                if (m.Tower is { } to) { Pair("bis zum Turm", Units.Length(Math.Sqrt(Math.Pow(to.X + to.Size / 2.0 - m.X - 1, 2) + Math.Pow(to.Y + to.Size / 2.0 - m.Y - 1, 2)))); Pair("bringt am Mittag", Units.Power(HeatOf(m.YieldPercent))); }
                Text("Die Sonne steht im Süden. Am besten stehen Spiegel deshalb nördlich vom Turm und nicht dicht hintereinander.");
                break;
            case SunTower t:
                Head(t.Wasting ? "die Speicher sind voll" : night ? "Nacht" : "bringt Sand zum Glühen");
                Bar(t.HeatKw, t.NoonKw);
                Pair("füllt die Speicher mit", Units.Filled(t.HeatKw, t.NoonKw, power: true));
                Pair(T("Spiegel", "viele"), $"{t.Mirrors.Count}"); Pair(T("Sandspeicher", "viele"), $"{t.Stores.Count}");
                if (sim.NeedKw(t) is > 0 and var need) { Line(); Pair("bekommt Strom", Units.Filled(need * t.Power / 100, need, power: true)); }
                Text("Gezählt ist der Strom, der später aus dem heißen Sand wird. Ohne Strom für das Hebewerk schafft er nur ein Viertel.");
                break;
        }
    }

    /// <summary>Im Schnitt über einen ganzen Tag, mit gekappter Mittagsspitze.</summary>
    static double MeanOf(Inverter v)
    {
        long sum = 0; const int step = 4 * SunRules.Hold;
        for (int t = 0; t < World.DayTicks; t += step) sum += v.At(SunRules.ArcAt(t));
        return (double)sum / (World.DayTicks / step);
    }
}
