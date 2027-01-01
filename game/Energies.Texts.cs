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
        add(plan.Count(EntityKind.Module), T("Solarmodul"), T("Solarmodule")); add(plan.Count(EntityKind.CrystalModule), T("Kristallmodul"), T("Kristallmodule"));
        add(plan.Count(EntityKind.Inverter), T("Wechselrichter"), T("Wechselrichter", "viele")); add(plan.Count(EntityKind.SunTower), T("Sonnenturm"), T("Sonnentürme"));
        add(plan.Count(EntityKind.Mirror), T("Spiegel"), T("Spiegel", "viele")); add(plan.Count(EntityKind.SandStore), T("Sandspeicher"), T("Sandspeicher", "viele"));
    }

    static List<(string word, string value)> SunFacts(World w, EntityKind k) => k switch
    {
        EntityKind.Module or EntityKind.CrystalModule => new() { (T("liefert"), T($"am Mittag {Units.Power(w.ModuleKwOf(k))}")), (T("im Schnitt"), Units.Power(w.ModuleKwOf(k) * SunRules.MeanPercent / 100)), (T("braucht"), Low(T("Wechselrichter", "viele"))) },
        EntityKind.Inverter => new() { (T("liefert"), T($"bis {Units.Power(w.InverterMaxKw)}")), (T("braucht"), T($"etwa {Math.Ceiling(w.InverterMaxKw / (0.95 * w.ModuleKwOf(EntityKind.Module))):0} Solarmodule")) },
        EntityKind.SandStore => new() { (T("speichert"), Units.Energy(w.SandCapacity / (3600.0 * World.TicksPerSecond))), (T("liefert"), T($"bis {Units.Power(w.SandMaxKw)}")), (T("lädt mit", "Quelle"), w.Turbines.Count > 0 ? T("Sonne oder Wind") : T("übriger Sonne")), (T("zurück kommen"), T($"{SandRules.EfficiencyPercent} %")) },
        EntityKind.Mirror => new() { (T("liefert"), T("Licht")), (T("braucht"), Low(T("Sonnenturm"))), (T("reicht"), T($"{Units.Length(SunRules.TowerReach)} weit")), (T("am besten"), T("nördlich davon")) },
        _ => new() { (T("heizt"), T("Sandspeicher daneben")), (T("braucht"), T($"Spiegel bis {Units.Length(SunRules.TowerReach)} weit")), (T("und"), Units.Power(TowerRules.Kw)) },
    };
}

public partial class Hud
{
    static int SunNow(World w) => w.SunArc * 100 / SunRules.Full;

    // ---- Beim Hinstellen ----

    string Left(EntityKind k) => Main.Sim.PiecesOf(k) is > 0 and var n ? T($"noch {n:N0} fertig") : T($"noch {Catalog.Words(k).none} fertig, nur geplant");

    string SunPreview(EntityKind kind, Vector2I at)
    {
        var sim = Main.Sim;
        switch (kind)
        {
            case EntityKind.Module or EntityKind.CrystalModule:
                int yield = sim.ModuleYieldAt(at.X, at.Y);
                return T($"am Mittag {Units.Power(sim.ModuleKwOf(kind) * yield / 100)}, {Left(kind)}") + (sim.SootyAt(at.X, at.Y, World.SizeOf(kind)) ? T("\nRuß vom Schornstein nimmt ihm Licht") : "");
            case EntityKind.Inverter:
                var fields = sim.Around(at.X, at.Y, 3).OfType<SunModule>().Select(m => m.Field).Where(f => f != null).Distinct().ToList();
                return fields.Count == 0 ? T($"bis {Units.Power(sim.InverterMaxKw)}\nnoch kein Solarmodul daneben")
                    : T($"am Mittag {Units.Power(Math.Min(sim.InverterMaxKw, fields.Sum(f => NoonOf(f) / (f.Inverters.Count + 1.0))))} von {fields.Sum(f => f.Modules.Count)} Modulen");
            case EntityKind.SandStore:
                return T($"speichert {Units.Energy(sim.SandCapacity / KwhTicks)}") + (sim.Around(at.X, at.Y, 3).Any(e => e is SunTower) ? T("\nder Turm füllt ihn") : "");
            case EntityKind.Mirror:
                return sim.TowerFor(at.X, at.Y) is not { } tower ? T($"kein Sonnenturm im Umkreis von {Units.Length(SunRules.TowerReach)}") : T($"{sim.MirrorYieldAt(at.X, at.Y, tower)} % vom Licht kommen an, {Left(kind)}");
            default:
                int beside = sim.Around(at.X, at.Y, World.SizeOf(kind)).OfType<SandStore>().Distinct().Count();
                return beside == 0 ? T("kein Sandspeicher daneben") : beside == 1 ? T("heizt einen Sandspeicher") : T($"heizt {beside} Sandspeicher");
        }
    }

    /// <summary>Alle Module einer Fläche am Mittag, mit Upgrades und Klima.</summary>
    double NoonOf(SunField f) => f.Modules.Sum(m => (double)Main.Sim.ModuleKwOf(m.Kind) * m.YieldPercent / 100);
    /// <summary>Strom, der aus dem Licht von Spiegeln wird. Percent zählt alle zusammen.</summary>
    double HeatOf(int percent) => (double)percent / 100 * SunRules.MirrorKw * Main.Sim.PowerPercentOf(Upgrade.Sun) / 100 * Main.Sim.SunPercent / 100 * SandRules.EfficiencyPercent / 100;

    /// <summary>Beim Ziehen: wie viele es würden und was sie zusammen bringen.</summary>
    string AreaPreview(EntityKind kind)
    {
        var sim = Main.Sim; var spots = Main.AreaSpots;
        if (spots.Count == 0) return kind == EntityKind.Mirror && sim.TowerFor(Main.AreaCorners.from.X, Main.AreaCorners.from.Y) == null ? T("kein Sonnenturm in der Nähe") : "";
        string first = T($"{spots.Count} {Catalog.Piece(kind, spots.Count)}, am Mittag "), left = $"\n{Left(kind)}";
        if (kind == EntityKind.Mirror) return first + T($"{Units.Power(HeatOf(spots.Sum(s => sim.TowerFor(s.x, s.y) is { } t ? sim.MirrorYieldAt(s.x, s.y, t) : 0)))} für die Nacht") + left;
        var set = spots.ToHashSet(); double kw = 0; bool soot = false;
        foreach (var (x, y) in spots)
        {
            bool sooty = sim.SootyAt(x, y, 3); soot |= sooty;
            int beside = (set.Contains((x + 3, y)) ? 1 : 0) + (set.Contains((x - 3, y)) ? 1 : 0) + (set.Contains((x, y + 3)) ? 1 : 0) + (set.Contains((x, y - 3)) ? 1 : 0);
            kw += sim.ModuleKwOf(kind) * Math.Min(100, sim.ModuleYieldAt(x, y) + beside * SunRules.SidePercent * (sooty ? 0.7 : 1)) / 100;
        }
        return first + Units.Power(kw) + left + (soot ? T("\nRuß vom Schornstein nimmt manchen Licht") : "");
    }

    // ---- Kurz ----

    string? SunProblem(Entity e) => e switch
    {
        SunModule { Field.Inverters.Count: 0 } => T("kein Wechselrichter daneben"),
        SunModule { Sooty: true } => T("Ruß vom Schornstein"),
        Mirror { Tower: null } => T("kein Sonnenturm in der Nähe"),
        Mirror { YieldPercent: < 60 } => T("steht im Schatten"),
        SunTower { Stores.Count: 0 } => T("kein Sandspeicher daneben"),
        SunTower { Mirrors.Count: 0 } => T("noch keine Spiegel"),
        SunTower t => PowerProblem(t, t.Power),
        _ => null,
    };

    (string, string) SunTip(Entity e)
    {
        var sim = Main.Sim;
        switch (e)
        {
            case SunModule m: double noon = sim.ModuleKwOf(m.Kind) * m.YieldPercent / 100.0; return (Units.Power(noon * sim.SunArc / SunRules.Full, noon), "");
            case Inverter v: return (Units.Power(v.LoadKw, v.MaxKw), sim.SunArc == 0 ? T("Nacht") : T($"Sonne {SunNow(sim)} %"));
            case SandStore s: return (Stored(s), SandDoes(s));
            case Mirror m: return (T($"{m.YieldPercent} % vom Licht kommen an"), "");
            case SunTower t: return (T($"füllt mit {Units.Power(t.HeatKw)}"), T($"{t.Mirrors.Count} Spiegel"));
            default: return ("", "");
        }
    }

    internal string SandDoes(SandStore s) => s.LoadKw > 0 ? T($"liefert {Units.Power(s.LoadKw)}") : s.ChargeKw > 0 ? T($"lädt mit {Units.Power(s.ChargeKw)}")
        : s.Level > 0.96 ? T("voll") : s is { Keeps: true, AvailableKw: > 0 } ? T("hebt den Rest für Verträge auf") : s.Heated && Main.Sim.SunTowers.Any(t => t.HeatKw > 0 && t.Stores.Contains(s)) ? T("der Turm füllt ihn") : s.Level < 0.01 ? T($"leer, wartet auf {(s.Heated || s.Late || Main.Sim.Turbines.Count == 0 ? T("Sonne") : T("Wind"))}") : T("hält die Hitze");

    /// <summary>Was ein Speicher für Verträge zurückhält, als Satz.</summary>
    internal static string KeepsFor(Store s) => s.Keep >= s.Capacity / 100 * ReserveRules.MostPercent ? T("Die untere Hälfte ist für Verträge, die Städte bekommen nur die obere.") : T("Was Verträge brauchen, bis wieder genug Sonne oder Wind kommt, bekommen die Städte nicht.");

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
                Head(night ? T("Nacht") : T("macht Strom aus Licht"));
                Bar(now, sim.ModuleKwOf(m.Kind));
                Pair(T("bei dieser Sonne"), Units.Power(now)); Pair(T("am Mittag"), Units.Power(noon)); Pair(T("Ertrag"), T($"{m.YieldPercent} %"));
                if (m.Field is { } f) { Line(); Title(T("Ganze Fläche")); Pair(T("Module"), $"{f.Modules.Count}"); Pair(T("Wechselrichter", "viele"), $"{f.Inverters.Count}"); Pair(T("zusammen am Mittag"), Units.Power(NoonOf(f))); }
                if (m.Sooty) Text(T($"Der Ruß eines Schornsteins macht es grau. Ab {Units.Length(SunRules.SootReach)} Abstand bleibt es sauber."));
                else if (m.Covered < 4) Text(T("An freien Seiten setzt sich Staub ab. Jedes Modul daneben hält ihn fern."));
                break;
            case Inverter v:
                Head(night ? T("Nacht") : v.LoadKw > 0 ? T("macht Netzstrom aus Sonne") : T("niemand braucht gerade Strom"));
                Bar(v.LoadKw, v.MaxKw, v.AvailableKw);
                Pair(T("liefert"), Units.Filled(v.LoadKw, v.MaxKw, power: true));
                Pair(T("möglich bei dieser Sonne"), Units.Power(v.AvailableKw)); Pair(T("am Mittag"), Units.Power(v.NoonKw)); Pair(T("im Schnitt, Tag und Nacht"), Units.Power(MeanOf(v)));
                if (v.FactoryKw > 0) Pair(T("an die eigene Fabrik"), Units.Power(v.FactoryKw));
                if (v.SurplusKw >= PowerRules.HouseKw) Pair(T("übrig, ins Netz"), Units.Power(v.SurplusKw));
                if (v.Fields.Count > 0)
                {
                    Line();
                    Pair(T("Module daneben"), $"{v.Fields.Sum(q => q.Modules.Count)}"); int others = v.Fields.SelectMany(q => q.Inverters).Distinct().Count() - 1;
                    if (others > 0) Pair(T("teilt sie mit"), others == 1 ? T("einem anderen") : T($"{others} anderen"));
                    if (v.ModulesKw > v.MaxKw * 21L / 20) Text(T("Am Mittag kommt mehr an, als hindurchpasst. Dafür läuft er morgens und abends länger voll."));
                    else if (v.ModulesKw < v.MaxKw * 4L / 5) Text(T("Er kann noch mehr Module vertragen."));
                }
                break;
            case SandStore s:
                Head(SandDoes(s));
                Bar(s.Level, 1);
                Pair(T("Vorrat"), Stored(s));
                if (s.Keep > 0) Pair(T("davon für Verträge"), Units.Energy(Math.Min(s.Stored, s.Keep) / KwhTicks));
                if (s.ChargeKw > 0) Pair(T("lädt mit"), Units.Filled(s.ChargeKw, s.TakeKw, power: true)); else Pair(T("liefert"), Units.Filled(s.LoadKw, s.MaxKw, power: true));
                Pair(T("vom Strom kommt zurück"), T($"{s.EfficiencyPercent} %"));
                if (sim.SandStores.Count > 1) Pair(T($"alle {sim.SandStores.Count} Sandspeicher"), AllStored(sim.SandStores));
                Text(s.Heated ? T("Der Turm füllt ihn mit glühendem Sand. Dazu lädt er mit Strom aus Wind und Sonne, den gerade niemand braucht.") : T("Er lädt nur mit Strom aus Wind und Sonne, den gerade niemand braucht. Heißer Sand hält die Wärme bis in die Nacht."));
                if (s.Keep > 0) Text(KeepsFor(s));
                break;
            case Mirror m:
                Head(night ? T("Nacht") : T("wirft Licht auf den Turm"));
                Bar(m.YieldPercent, 100);
                Pair(T("Licht, das ankommt"), T($"{m.YieldPercent} %"));
                if (m.Tower is { } to) { Pair(T("bis zum Turm"), Units.Length(Math.Sqrt(Math.Pow(to.X + to.Size / 2.0 - m.X - 1, 2) + Math.Pow(to.Y + to.Size / 2.0 - m.Y - 1, 2)))); Pair(T("bringt am Mittag"), Units.Power(HeatOf(m.YieldPercent))); }
                Text(T("Die Sonne steht im Süden. Am besten stehen Spiegel deshalb nördlich vom Turm und nicht dicht hintereinander."));
                break;
            case SunTower t:
                Head(t.Wasting ? T("die Speicher sind voll") : night ? T("Nacht") : T("bringt Sand zum Glühen"));
                Bar(t.HeatKw, t.NoonKw);
                Pair(T("füllt die Speicher mit"), Units.Filled(t.HeatKw, t.NoonKw, power: true));
                Pair(T("Spiegel", "viele"), $"{t.Mirrors.Count}"); Pair(T("Sandspeicher", "viele"), $"{t.Stores.Count}");
                if (sim.NeedKw(t) is > 0 and var need) { Line(); Pair(T("bekommt Strom"), Units.Filled(need * t.Power / 100, need, power: true)); }
                Text(T("Gezählt ist der Strom, der später aus dem heißen Sand wird. Ohne Strom für das Hebewerk schafft er nur ein Viertel."));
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
