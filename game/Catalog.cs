using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Was man bauen kann: Name, Bild, Kategorie und Werte. Bauleiste, Baukatalog und Hinweise lesen alles von hier.</summary>
public static partial class Catalog
{
    public sealed record Item(EntityKind Kind, string Name, string Icon, int Group) { public string Name { get => T(field); init; } = Name; }
    public static readonly TextList Groups = ["Rohstoffe", "Kraftwerke", "Fabriken", "Verbindungen", "Forschung", "Baupläne"];
    /// <summary>Die gibt es erst später, und statt Gebäuden stehen dort die gemerkten.</summary>
    public const int Blueprints = 5;
    public static readonly Item[] Items =
    {
        new(EntityKind.Miner, "Mine", "symbol_mine", 0), new(EntityKind.Mill, "Kohlemühle", "symbol_kohlemuehle", 0), new(EntityKind.Pump, "Tiefpumpe", "symbol_tiefpumpe", 0), new(EntityKind.Injector, "Einpresssonde", "symbol_einpresssonde", 0),
        new(EntityKind.WellPump, "Grundwasserpumpe", "symbol_grundwasserpumpe", 0), new(EntityKind.ShorePump, "Uferpumpe", "symbol_uferpumpe", 0),
        new(EntityKind.Plant, "Kraftwerk 1", "symbol_kraftwerk", 1), new(EntityKind.Plant2, "Kraftwerk 2", "symbol_kraftwerk2", 1), new(EntityKind.Plant3, "Kraftwerk 3", "symbol_kraftwerk3", 1),
        new(EntityKind.Turbine, "Windrad", "symbol_windrad", 1), new(EntityKind.Turbine2, "Großes Windrad", "symbol_windrad2", 1), new(EntityKind.Battery, "Batterie", "symbol_batterie", 1),
        new(EntityKind.Module, "Solarmodul", "symbol_modul", 1), new(EntityKind.CrystalModule, "Kristallmodul", "symbol_kristallmodul", 1), new(EntityKind.Inverter, "Wechselrichter", "symbol_wechselrichter", 1),
        new(EntityKind.SandStore, "Sandspeicher", "symbol_sandspeicher", 1), new(EntityKind.Mirror, "Spiegel", "symbol_spiegel", 1), new(EntityKind.SunTower, "Sonnenturm", "symbol_sonnenturm", 1),
        new(EntityKind.OilPlant, "Ölkraftwerk", "symbol_oelkraftwerk", 1), new(EntityKind.MotorHall, "Dieselgeneratorfarm", "symbol_motorenhalle", 1),
        new(EntityKind.Furnace, "Schmelzofen", "symbol_schmelzofen", 2), new(EntityKind.Hall, "Montagehalle", "symbol_montagehalle", 2),
        new(EntityKind.GeneratorWorks, "Generatorwerk", "symbol_generatorwerk", 2), new(EntityKind.RotorWorks, "Rotorwerk", "symbol_rotorwerk", 2), new(EntityKind.ElectricFurnace, "Elektro-Ofen", "symbol_elektroofen", 2),
        new(EntityKind.CellWorks, "Zellenwerk", "symbol_zellenwerk", 2), new(EntityKind.BatteryWorks, "Batteriewerk", "symbol_batteriewerk", 2),
        new(EntityKind.GlassFurnace, "Glasofen", "symbol_glasofen", 2), new(EntityKind.ModuleWorks, "Modulwerk", "symbol_modulwerk", 2), new(EntityKind.MirrorWorks, "Spiegelwerk", "symbol_spiegelwerk", 2),
        new(EntityKind.SiliconFurnace, "Siliziumofen", "symbol_siliziumofen", 2), new(EntityKind.CrystalPuller, "Kristallzieher", "symbol_kristallzieher", 2),
        new(EntityKind.Column, "Raffinerie", "symbol_kolonne", 2), new(EntityKind.Coker, "Koker", "symbol_koker", 2),
        new(EntityKind.Belt, "Förderband", "symbol_band", 3), new(EntityKind.Splitter, "Splitter", "symbol_splitter", 3), new(EntityKind.Crossing, "Bandbrücke", "symbol_bandbruecke", 3), new(EntityKind.Cable, "Kabel", "symbol_kabel", 3), new(EntityKind.Pole, "Strommast", "symbol_mast", 3),
        new(EntityKind.Pipe, "Rohr", "symbol_rohr", 3), new(EntityKind.Booster, "Druckstation", "symbol_druckstation", 3), new(EntityKind.Purifier, "Wasseraufbereitung", "symbol_wasseraufbereitung", 3), new(EntityKind.Tank, "Tank", "symbol_tank", 3),
        new(EntityKind.GridStation, "Umspannwerk", "symbol_umspannwerk", 3), new(EntityKind.GridTower, "Fernmast", "symbol_fernmast", 3), new(EntityKind.Freight, "Güterbahnhof", "symbol_gueterbahnhof", 3),
        new(EntityKind.Lab, "Labor", "symbol_labor", 4),
    };
    public static Item Of(EntityKind k) => Array.Find(Items, i => i.Kind == k)!;

    // ---- Rohstoffe und Teile ----

    /// <param name="Name">wie es heißt, auch als Menge: „1 kg/s Stahl“</param>
    /// <param name="None">„keine Kohle“</param>
    /// <param name="One">zählt in Stück statt in Kilogramm, und so heißt ein einzelnes</param>
    public sealed record Good(string Name, string None, string? One = null) { public bool Pieces => One != null; }
    public static Good Of(ItemType t) => t switch
    {
        ItemType.Dust => new(T("Kohlenstaub"), T("kein Kohlenstaub")),
        ItemType.IronOre => new(T("Eisenerz"), T("kein Eisenerz")),
        ItemType.CopperOre => new(T("Kupfererz"), T("kein Kupfererz")),
        ItemType.Steel => new(T("Stahl"), T("kein Stahl")),
        ItemType.Generator => new(T("Generatoren"), T("keine Generatoren"), T("Generator")),
        ItemType.Blade => new(T("Rotorblätter"), T("keine Rotorblätter"), T("Rotorblatt")),
        ItemType.Lithium => new(T("Lithium"), T("kein Lithium")),
        ItemType.Cell => new(T("Zellen"), T("keine Zellen")),
        ItemType.Quartz => new(T("Quarzsand"), T("kein Quarzsand")),
        ItemType.Glass => new(T("Glas"), T("kein Glas")),
        ItemType.Silicon => new(T("Silizium"), T("kein Silizium")),
        ItemType.Crystal => new(T("Kristalle"), T("keine Kristalle"), T("Kristall")),
        ItemType.Oil => new(T("Rohöl"), T("kein Rohöl")),
        ItemType.Coke => new(T("Koks"), T("kein Koks")),
        _ => new(T("Kohle"), T("keine Kohle")),
    };

    /// <summary>„1,5 kg/s Eisenerz“ oder „3 Rotorblätter/min“.</summary>
    public static string Flow(ItemType t, double perSecond) => Of(t) is { Pieces: true } g ? T($"{perSecond * 60:0.#} {(Math.Abs(perSecond * 60 - 1) < 0.05 ? Low(g.One!) : Low(g.Name))}/min") : $"{Units.Rate(perSecond)} {Low(Of(t).Name)}";
    public static string Flow(ItemType t, double perSecond, double of) => Of(t) is { Pieces: true } g ? T($"{Units.PerMinute(perSecond, of)} {(Math.Abs(of * 60 - 1) < 0.05 ? Low(g.One!) : Low(g.Name))}/min") : $"{Units.Rate(perSecond, of)} {Low(Of(t).Name)}";

    /// <summary>Was eine Fabrik nach und nach bekommen kann, ohne was es noch gar nicht gibt. Das letzte Rezept ist immer das erste, das man bauen kann.</summary>
    public static Recipe FirstOf(EntityKind k) => WorksSpec.Of(k)!.Recipes[^1];

    /// <summary>Große Stücke mitten im Satz: „1 großes Windrad“, „3 Batterien“.</summary>
    public static string Piece(EntityKind k, int n = 1) => Low(k switch
    {
        EntityKind.Turbine2 => n == 1 ? T("großes Windrad") : T("große Windräder"),
        EntityKind.Battery => n == 1 ? T("Batterie") : T("Batterien"),
        EntityKind.Module => n == 1 ? T("Solarmodul") : T("Solarmodule"),
        EntityKind.CrystalModule => n == 1 ? T("Kristallmodul") : T("Kristallmodule"),
        EntityKind.Mirror => n == 1 ? T("Spiegel") : T("Spiegel", "viele"),
        _ => n == 1 ? T("Windrad") : T("Windräder"),
    });
    /// <summary>„ein Windrad“, „eine Batterie“, „ein Spiegel“, dazu passend „nächstes“ und „keins“.</summary>
    public static (string one, string next, string none) Words(EntityKind k) => k switch { EntityKind.Battery => (T("eine"), T("nächste"), T("keine")), EntityKind.Mirror => (T("ein"), T("nächster"), T("keiner")), _ => (T("ein"), T("nächstes"), T("keins")) };
    /// <summary>Alles, was man fertig vom Hof einer Fabrik holt, statt es mit Geld zu bezahlen.</summary>
    public static readonly EntityKind[] Pieces = Items.Select(i => i.Kind).Where(World.NeedsPiece).ToArray();
    /// <summary>Die Fabrik, aus der es kommt.</summary>
    public static Item MakerOf(EntityKind k) => Of(WorksSpec.All.First(s => s.Recipes.Any(r => r.Builds == k)).Kind);

    /// <summary>Forschungspunkte pro Minute aus einem Labor, das so viel Prozent seines Stroms bekommt.</summary>
    public static string Points(World w, int percent) => (w.LabPoints * percent / 100).ToString("0.#");

    /// <summary>Was ein Bauplan kann und was darin steht.</summary>
    public static (string gives, string holds) About(World w, Blueprint plan)
    {
        int Count(params EntityKind[] kinds) { int n = 0; foreach (var k in kinds) n += plan.Count(k); return n; }
        int kw = 0;
        foreach (var k in new[] { EntityKind.Plant, EntityKind.Plant2, EntityKind.Plant3 }) kw += plan.Count(k) * w.MaxKwOf(k);
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Turbine2 }) kw += plan.Count(k) * w.TurbineKwOf(k);
        kw += SunKwOf(w, plan);
        foreach (var k in new[] { EntityKind.OilPlant, EntityKind.MotorHall }) kw += plan.Count(k) * w.BurnerKwOf(k);
        int plants = Count(EntityKind.Plant, EntityKind.Plant2, EntityKind.Plant3, EntityKind.OilPlant, EntityKind.MotorHall), turbines = Count(EntityKind.Turbine, EntityKind.Turbine2), mines = Count(EntityKind.Miner), mills = Count(EntityKind.Mill), works = 0;
        // Was herauskommt, zeigt die letzte Fabrik in der Kette: die, deren Teile hier keine andere mehr braucht
        var chain = WorksSpec.All.Where(s => plan.Count(s.Kind) > 0).ToList();
        foreach (var s in chain) works += plan.Count(s.Kind);
        EntityKind? main = chain.OrderBy(s => s.HasChute && chain.Any(q => q != s && q.Inputs.Contains(FirstOf(s.Kind).Out)) ? 1 : 0).ThenBy(s => s.HasChute ? 1 : 0).FirstOrDefault()?.Kind;
        bool large = main == EntityKind.Hall && plan.Count(EntityKind.GeneratorWorks) > 0 && plan.Count(EntityKind.RotorWorks) > 0;
        string gives = kw > 0 ? (plants == 0 ? T("bis ") : "") + Units.Power(kw)
            : main is { } k0 ? (large ? Of(EntityKind.Turbine2).Name : FirstOf(k0) is { Builds: { } big } ? Of(big).Name : Flow(FirstOf(k0).Out, plan.Count(k0) * World.MaxRateOf(FirstOf(k0))))
            : plan.Count(EntityKind.SunTower) > 0 ? T("Hitze für Sandspeicher") : OilGives(plan) is { } oil ? oil : WaterGives(plan) is { } water && mines + mills == 0 ? water : mines > 0 ? $"{Units.Rate(mines * w.MinerRate(4))} {Low(w.Digs(ItemType.CopperOre) ? T("Rohstoffe") : T("Kohle"))}" : mills > 0 ? T($"{Units.Rate(mills * w.MillRate)} Staub") : plan.Count(EntityKind.Lab) > 0 ? T("Forschung") : Count(EntityKind.Battery, EntityKind.SandStore) > 0 ? T("Speicher") : plan.Count(EntityKind.Freight) > 0 ? T("Teile aufs Land") : Count(EntityKind.Module, EntityKind.CrystalModule) > 0 ? T("Solarmodule") : plan.Count(EntityKind.Mirror) > 0 ? T("Spiegel", "viele") : T("Verbindungen");
        var holds = new List<string>();
        void Add(int n, string one, string many) { if (n > 0) holds.Add($"{n} {Low(n == 1 ? one : many)}"); }
        Add(plants, T("Kraftwerk"), T("Kraftwerke")); Add(turbines, T("Windrad"), T("Windräder")); Add(plan.Count(EntityKind.Battery), T("Batterie"), T("Batterien")); AddSun(plan, Add); AddOil(plan, Add); AddWater(plan, Add); Add(works, T("Fabrik"), T("Fabriken"));
        Add(mines, T("Mine"), T("Minen")); Add(mills, T("Mühle"), T("Mühlen")); Add(plan.Count(EntityKind.Lab), T("Labor"), T("Labore")); Add(plan.Count(EntityKind.Freight), T("Bahnhof"), T("Bahnhöfe"));
        if (holds.Count == 0) { Add(plan.Count(EntityKind.Belt), T("Band"), T("Bänder")); Add(plan.Count(EntityKind.Splitter), T("Splitter"), T("Splitter", "viele")); Add(plan.Count(EntityKind.Crossing), T("Brücke"), T("Brücken")); Add(plan.Count(EntityKind.Cable), T("Kabel"), T("Kabel", "viele")); Add(plan.Count(EntityKind.Pipe), T("Rohr"), T("Rohre")); Add(plan.Count(EntityKind.Pole), T("Mast"), T("Masten")); }
        return (gives, string.Join(", ", holds));
    }

    /// <summary>Preis für diese Teile eines Bauplans: „14 $“, „3 Windräder“ oder beides. Windräder, Batterien und Module braucht man fertig aus der Halle.</summary>
    public static string PriceOf(IReadOnlyCollection<EntityKind> parts, long cost)
    {
        var words = new List<string>();
        foreach (var k in Pieces) if (parts.Count(p => p == k) is > 0 and var n) words.Add($"{n} {Piece(k, n)}");
        if (cost > 0 || words.Count == 0) words.Insert(0, T($"{cost:N0} $"));
        return string.Join(" + ", words);
    }

    /// <summary>
    /// Werte mit allen gekauften Upgrades, immer mit denselben Wörtern: liefert, braucht, und (zusätzlich), steht auf, oder (stattdessen).
    /// Die Verhältnisse rechnet man selbst aus.
    /// </summary>
    public static List<(string word, string value)> Facts(World w, EntityKind k)
    {
        if (WorksSpec.Of(k) is { } spec) return Factory(spec, spec.Recipes[0] is { Builds: { } best } && w.StateOf(best) == BuildState.Free ? spec.Recipes[0] : FirstOf(k));
        return k switch
        {
            EntityKind.Miner => new() { (T("liefert"), $"{Units.Rate(w.MinerRate(4))} {Low(w.Digs(ItemType.CopperOre) ? T("Kohle, Erz") : T("Kohle"))}"), (T("braucht"), Units.Power(w.MinerKw)), (T("steht auf"), T($"{(w.Digs(ItemType.CopperOre) ? T("Kohle, Erz") : T("Kohle"))}, {2 * Units.MetersPerCell:0} × {2 * Units.MetersPerCell:0} m")) },
            EntityKind.Mill => new() { (T("liefert"), T($"{Units.Rate(w.MillRate)} Kohlenstaub")), (T("braucht"), T($"{Units.Rate(w.MillRate)} Kohle")), (T("und"), Units.Power(w.MillKw)) },
            EntityKind.Plant => [(T("liefert"), Units.Power(w.MaxKwOf(k))), (T("braucht"), T($"{Units.Rate(w.MaxRateOf(k, ItemType.Coal))} Kohle")), .. w.Wet ? new[] { (T("und"), Thirst(w, k)) } : []],
            EntityKind.Plant2 or EntityKind.Plant3 => [(T("liefert"), Units.Power(w.MaxKwOf(k))), (T("braucht"), T($"{Units.Rate(w.MaxRateOf(k, ItemType.Coal))} Kohle")), (T("oder"), T($"{Units.Rate(w.MaxRateOf(k, ItemType.Dust))} Kohlenstaub")), .. w.Wet ? new[] { (T("und"), Thirst(w, k)) } : []],
            EntityKind.Turbine or EntityKind.Turbine2 => new() { (T("liefert"), T($"bis {Units.Power(w.TurbineKwOf(k))}")), (T("im Schnitt"), Units.Power(w.TurbineKwOf(k) * WindRules.MeanPercent / 100)), (T("voller Wind ab"), T($"{Units.Length(k == EntityKind.Turbine2 ? WindRules.BigSpacing : WindRules.Spacing)} Abstand")) },
            EntityKind.Battery => new() { (T("speichert"), Units.Energy(BatteryRules.Capacity / (3600.0 * World.TicksPerSecond))), (T("liefert"), T($"bis {Units.Power(BatteryRules.Kw)}")), (T("lädt mit", "Quelle"), w.Inverters.Count > 0 ? T("Wind oder Sonne") : T("übrigem Wind")) },
            EntityKind.Module or EntityKind.CrystalModule or EntityKind.Inverter or EntityKind.SandStore or EntityKind.Mirror or EntityKind.SunTower => SunFacts(w, k),
            EntityKind.Pipe or EntityKind.Pump or EntityKind.Tank or EntityKind.OilPlant or EntityKind.Column or EntityKind.MotorHall or EntityKind.Coker or EntityKind.Injector => OilFacts(w, k),
            EntityKind.WellPump or EntityKind.ShorePump or EntityKind.Booster or EntityKind.Purifier => WaterFacts(w, k),
            EntityKind.Lab => new() { (T("liefert"), T($"{Points(w, 100)} Punkte pro Minute")), (T("braucht"), Units.Power(ResearchRules.LabKw)) },
            EntityKind.Freight => new() { (T("bringt", "Zug"), T("Teile aufs Land")), (T("ein Zug fasst"), Units.Mass(FreightRules.WagonRoom)), (T("braucht"), Units.Power(FreightRules.Kw)) },
            EntityKind.Belt => new() { (T("trägt"), Units.Rate(w.BeltMaxRate)) },
            EntityKind.Splitter => new() { (T("verteilt"), T("ein Band auf bis zu drei")), (T("trägt"), Units.Rate(w.BeltMaxRate)) },
            EntityKind.Crossing => new() { (T("kreuzt"), T("zwei Bänder")), (T("trägt"), T($"je {Units.Rate(w.BeltMaxRate)}")) },
            EntityKind.Cable => new() { (T("trägt"), Units.Power(w.CableMaxKw)), (T($"verliert ab {Units.Length(PowerRules.CableFreeCells)}"), Units.LossPerKm(w.CableLossPpm)) },
            EntityKind.Pole => new() { (T("reicht"), T($"{Units.Length(w.PoleReach)} rundum")), (T("bis zum nächsten"), Units.Length(w.PoleLink)) },
            EntityKind.GridStation => new() { (T("Strom", "Umspannwerk"), T("in andere Regionen")), (T("dazu"), T("Kabel, Fernmasten")) },
            EntityKind.GridTower => new() { (T("bis zum nächsten"), Units.Length(ExportRules.Span)), (T("bis zum Kartenrand"), Units.Length(ExportRules.EdgeReach)) },
            _ => new(),
        };
    }

    static List<(string, string)> Factory(WorksSpec spec, Recipe r)
    {
        var facts = new List<(string, string)> { (T("liefert"), r.Builds is { } big ? T($"{60 / r.Seconds:0.#} {Piece(big, (int)Math.Round(60 / r.Seconds))}/min") : Flow(r.Out, World.MaxRateOf(r))) };
        foreach (var p in r.In) facts.Add((facts.Count == 1 ? T("braucht") : T("und"), Flow(p.Item, p.Count / r.Seconds)));
        facts.Add((T("und"), Units.Power(spec.Kw) + (spec.LeastPower > 0 ? T(", nie weniger") : "")));
        return facts;
    }
}
