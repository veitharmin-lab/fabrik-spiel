using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

/// <summary>
/// Was die obere Leiste zeigen kann. Eine neue Anzeige ist ein weiterer Eintrag in All: Zeichen, eine Zahl, und was beim Draufzeigen dazukommt.
/// Gezeichnet wird in Hud.Top.cs.
/// </summary>
public static class Readouts
{
    /// <summary>Head: kleine Überschrift. Pair: Wort links, Wert rechts, dahinter vielleicht noch eine zweite Spalte. Note: ein Satz.</summary>
    public enum Kind { Pair, Head, Note }
    public readonly record struct Line(string Word, string Value = "", string Second = "", bool Warn = false, Kind Kind = Kind.Pair);

    /// <param name="Id">steht in ansichten.cfg, nie ändern</param>
    /// <param name="Number">die eine Zahl, kurz</param>
    /// <param name="More">aufgeklappt</param>
    public sealed record Readout(string Id, string Name, string Sign, Func<World, string> Number, Func<World, IEnumerable<Line>> More)
    {
        public string Name { get => T(field); init; } = Name;
        /// <summary>Gibt es das im Spiel schon? Vorher steht es weder oben noch in der Auswahl.</summary>
        public Func<World, bool> Exists { get; init; } = _ => true;
        /// <summary>Wie voll, 0 bis 1. Ohne Angabe gibt es keinen Balken.</summary>
        public Func<World, double>? Filled { get; init; }
        /// <summary>Kupferner Balken, der läuft, solange Strom fließt.</summary>
        public bool Current { get; init; }
    }

    static readonly ItemType[] Raw = [ItemType.Coal, ItemType.IronOre, ItemType.CopperOre, ItemType.Lithium, ItemType.Quartz, ItemType.Oil];
    static readonly ItemType[] Counted = [.. Raw, ItemType.Coke]; // Koks brennt wie Kohle, gegraben wird er nicht
    public static readonly Readout[] All =
    [
        new("geld", "Geld", "zeichen_geld", w => Dollars(w.Money), Money),
        new("rohstoffe", "Rohstoffe", "zeichen_rohstoffe", w => Units.Rate(Raw.Sum(t => Made(w, t))), Materials),
        new("strom", "Strom", "zeichen_strom", w => Units.Power(w.PlantsKw), Power) { Filled = w => w.PlantsKw == 0 ? 0 : (double)w.PlantsKw / (w.PlantsKw + w.FreeKw), Current = true },
        new("frei", "Freier Strom", "zeichen_frei", w => Units.Power(w.FreeKw), Spare) { Exists = w => w.EnergySold > 0 },
        new("speicher", "Speicher", "zeichen_speicher", w => Units.Energy(w.Stores.Sum(b => b.Stored) / Kwh), Stored) { Exists = w => w.Stores.Count > 0, Filled = w => w.Stores.Sum(b => (double)b.Stored) / Math.Max(1, w.Stores.Sum(b => (double)b.Capacity)) },
        new("staedte", "Städte", "zeichen_stadt", w => T($"{Lit(w)} %"), Cities) { Exists = w => w.Cities.Any(c => c.Connected), Filled = w => Lit(w) / 100.0 },
        new("vertraege", "Verträge", "zeichen_vertrag", w => T($"{w.Cities.Count(c => c.Contract != null)}"), Contracts) { Exists = w => w.Cities.Any(c => c.Contract != null) },
        new("forschung", "Forschung", "zeichen_forschung", w => $"{w.Points:N0}", Research) { Exists = w => w.Labs.Count > 0 || w.Points > 0 },
        new("rucksack", "Rucksack", "zeichen_rucksack", w => Units.Mass(w.Player.Pocket), w => [new(T("Kohle"), Units.Filled(w.Player.Pocket, CrewRules.PocketSize))]) { Filled = w => (double)w.Player.Pocket / CrewRules.PocketSize },
    ];
    public static Readout? Of(string id) => Array.Find(All, r => r.Id == id);

    /// <summary>So viele Ansichten gibt es, und so sind sie am Anfang.</summary>
    public const int Views = 3;
    static readonly string[][] First = [["geld", "rohstoffe", "strom", "staedte", "rucksack"], ["geld", "strom", "frei", "speicher", "staedte", "vertraege"], ["geld", "rohstoffe", "rucksack", "strom", "forschung"]];
    const string Board = "leiste.oben";
    public static int View { get => Layouts.Chosen(Board, Views); set => Layouts.Choose(Board, value); }
    public static string ViewName(int view) => $"{(char)('A' + view)}";
    public static List<string> Chosen(int view) => (Layouts.Of($"{Board}.{view}") ?? First[view]).Where(id => Of(id) != null).Distinct().ToList();
    public static void Choose(int view, IEnumerable<string>? ids) => Layouts.Set($"{Board}.{view}", ids);

    // ---- Was beim Draufzeigen steht ----

    const double Kwh = 3600.0 * World.TicksPerSecond;
    static int Percent(long part, long of) => of == 0 ? 0 : (int)Math.Min(100, part * 100 / of);
    /// <summary>Wie viel von ihrem Bedarf die Städte bekommen. Verträge haben ihre eigene Anzeige und zählen hier nicht.</summary>
    static (long came, long need) Towns(World w) => (w.Cities.Where(c => c.Connected).Sum(c => (long)c.SuppliedKw), w.Cities.Where(c => c.Connected).Sum(c => (long)c.DemandKw));
    static int Lit(World w) => Towns(w) is var (came, need) ? Percent(came, need) : 0;
    /// <summary>Ausgeschrieben bis knapp eine Milliarde, man will es steigen sehen.</summary>
    public static string Dollars(long d) => Math.Abs(d) < 1_000_000_000 ? T($"{d:N0} $") : BoardText.Money(d);
    static Line Head(string text) => new(text, Kind: Kind.Head);
    static Line Note(string text) => new(text, Kind: Kind.Note);

    static IEnumerable<Line> Money(World w)
    {
        if (Math.Abs(w.Money) >= 1_000_000_000) yield return new(T("genau"), T($"{w.Money:N0} $"));
        yield return new(T("pro Minute"), T($"{w.IncomePerMinute:N0} $"));
        if (World.IncomeAt(w.SurplusKw, PowerRules.SurplusPrice) is >= 5 and var rest) yield return new(T("davon übriger Strom"), T($"{rest:N0} $"));
        if (w.Regions.IncomePerMinute > 0) yield return new(w.Regions.Idle.Count == 1 ? T("dazu die andere Region") : T("dazu andere Regionen"), T($"{w.Regions.IncomePerMinute:N0} $"));
        if (BoardMoney.FromMaps(w) is > 0 and var maps) yield return new(T("dazu Landkarten"), T($"{maps:N0} $"));
    }

    static IEnumerable<Line> Materials(World w)
    {
        yield return new("", T("gefördert"), T("verbraucht", "Menge"), Kind: Kind.Head);
        foreach (var t in Raw)
            if (t == ItemType.Coal && w.MadeOf(ItemType.Coke) > 0) yield return new(T("Kohle und Koks"), Units.Rate(Made(w, t) + Made(w, ItemType.Coke)), Units.Rate(Used(w, t))); // im Kraftwerk zählt beides zusammen
            else if (w.MadeOf(t) > 0) yield return new(Catalog.Of(t).Name, Units.Rate(Made(w, t)), Units.Rate(Used(w, t)));
        if (w.WaterPumps.Count > 0) yield return new(T("Wasser"), Units.Rate(w.WaterPumps.Sum(p => p.GramsPerSecond) / 1000), Units.Rate(w.Plants.Sum(w.ThirstPerSecond) / 1000));
        if (w.MadeOf(ItemType.Coal) == 0) yield return Note(T("Noch gräbt keine Mine"));
    }

    static IEnumerable<Line> Power(World w)
    {
        int coal = w.Plants.Sum(p => p.LoadKw);
        yield return Head(T("kommt aus"));
        if (w.Plants.Count > 0) yield return new(T("Kohlekraftwerke"), Units.Power(coal));
        if (w.Turbines.Count > 0) yield return new(T("Windräder"), Units.Power(w.WindKw), WindRules.IsCalm(w.WindPercent) ? T("Flaute") : T($"{w.WindPercent} % Wind"));
        if (w.Inverters.Count > 0) yield return new(T("Solarmodule"), Units.Power(w.SunKw), w.SunArc == 0 ? T("Nacht") : T($"{w.SunArc * 100 / SunRules.Full} % Sonne"));
        if (w.Burners.Count > 0) yield return new(w.Burners.All(b => b.Kind == EntityKind.OilPlant) ? T("Ölkraftwerke") : T("Öl und Diesel"), Units.Power(w.OilKw + w.DieselKw));
        if (w.Stores.Count > 0) yield return new(StoreName(w), Units.Power(w.BatteryKw + w.SandKw));
        if (w.PlantsKw == 0 && w.Plants.Count + w.Turbines.Count + w.Inverters.Count + w.Burners.Count == 0) yield return Note(T("Noch kein Kraftwerk"));
        yield return Head(T("geht an"));
        var (came, need) = Towns(w);
        yield return new(w.Cities.Count(c => c.Connected) > 1 ? T("Städte") : T("Stadt"), Units.Power(came, need));
        if (w.Cities.Any(c => c.Contract != null)) yield return new(T("Verträge"), Units.Power(w.SuppliedKw - came, w.DemandKw - need));
        if (w.FactoryNeedKw > 0) yield return new(T("eigene Fabrik"), Units.Power(w.FactoryKw, w.FactoryNeedKw), Warn: w.FactoryKw * 10 < w.FactoryNeedKw * 9);
        if (w.LabKw > 0) yield return new(T("Labore"), Units.Power(w.LabKw));
        if (w.ChargeKw > 0) yield return new(T("Speicher laden"), Units.Power(w.ChargeKw));
        if (w.ExportKw > 0) yield return new(T("Fernleitung"), Units.Power(w.ExportKw));
        if (w.LossKw > 0) yield return new(T("Verlust in Kabeln"), Units.Power(w.LossKw));
        if (w.EnergySold > 0) yield return new(T("noch frei"), Units.Power(w.FreeKw));
    }

    /// <summary>Unfertige Städte am Netz, davon hinter vollen Kabeln, davon ohne freien Strom.</summary>
    static (int open, int stuck, int waiting) Waiting(World w)
    {
        int open = 0, stuck = 0, waiting = 0;
        foreach (var c in w.Cities)
            if (c is { Connected: true, Complete: false }) { open++; if (WorldView.StuckOnCables(c)) stuck++; else if (c.Limit == CityLimit.NoSpare && !c.WaitsForBunker) waiting++; }
        return (open, stuck, waiting);
    }

    /// <summary>Was die Kraftwerke noch übrig haben. Steht eine Stadt deshalb still, sagt ein Satz, woran es liegt: an zu wenig Strom oder an zu schwachen Kabeln.</summary>
    static IEnumerable<Line> Spare(World w)
    {
        var (open, stuck, waiting) = Waiting(w);
        yield return new(T("könnten Kraftwerke noch liefern"), Units.Power(w.FreeKw));
        if (w.FreeKw < PowerRules.HouseKw) { if (waiting > 0) yield return Note(T("Den Städten fehlt Strom zum Wachsen")); }
        else if (open > 0 && stuck == open) yield return Note(T("Er passt nicht durch die Kabel"));
        if (World.IncomeAt(w.SurplusKw, PowerRules.SurplusPrice) is >= 5 and var rest) yield return new(T("übriger Strom bringt"), T($"{rest:N0} $ pro Minute"));
    }

    static string StoreName(World w) => w.SandStores.Count == 0 ? T("Batterien") : w.Batteries.Count == 0 ? T("Sandspeicher", "viele") : T("Speicher");

    static IEnumerable<Line> Stored(World w)
    {
        if (w.Batteries.Count > 0) yield return new(T("Batterien"), Units.Energy(w.Batteries.Sum(b => b.Stored) / Kwh, w.Batteries.Sum(b => b.Capacity) / Kwh));
        if (w.SandStores.Count > 0) yield return new(T("Sandspeicher", "viele"), Units.Energy(w.SandStores.Sum(b => b.Stored) / Kwh, w.SandStores.Sum(b => b.Capacity) / Kwh));
        if (w.ChargeKw > 0) yield return new(T("lädt mit"), Units.Power(w.ChargeKw));
        if (w.BatteryKw + w.SandKw > 0) yield return new(T("liefert"), Units.Power(w.BatteryKw + w.SandKw));
    }

    static IEnumerable<Line> Cities(World w)
    {
        foreach (var c in w.Cities) if (c.Connected) yield return new(c.Name, Units.Power(c.SuppliedKw, c.DemandKw), Warn: c.SuppliedKw * 100L < c.DemandKw * 95L);
        int done = w.Cities.Count(c => c.Built);
        if (done > 0) yield return new(T("fertig gebaut"), T($"{done} von {w.Cities.Count}"));
    }

    static IEnumerable<Line> Contracts(World w)
    {
        foreach (var c in w.Cities)
            if (c.Contract is { } v) yield return new(c.Name, Units.Filled(v.SuppliedKw, v.Kw, power: true), T($"{World.IncomeAt(v.SuppliedKw, v.Price):N0} $ pro Minute"), v.Lacking);
    }

    static IEnumerable<Line> Research(World w)
    {
        yield return new(T("Punkte"), $"{w.Points:N0}");
        yield return new(T("pro Minute"), $"+{w.Labs.Sum(l => w.LabPoints * l.Power / 100):0.#}");
        yield return new(T("Labore"), $"{w.Labs.Count:N0}");
    }

    // ---- Gefördert und verbraucht je Sekunde, gemessen über die letzten zehn Spielsekunden ----

    static World? _world;
    static readonly Queue<(long second, long[] made, long[] used)> Seen = new();

    /// <summary>In jedem Bild aufgerufen, zählt einmal je Spielsekunde.</summary>
    internal static void Measure(World w)
    {
        if (_world != w) { _world = w; Seen.Clear(); }
        long second = w.Tick / World.TicksPerSecond;
        if (Seen.Count > 0 && Seen.Last().second == second) return;
        // Bei Kohle ist Used nur, was Öfen nehmen. Der Rest steht an den Stellen, wo sie verschwindet
        Seen.Enqueue((second, [.. Counted.Select(w.MadeOf)], [.. Counted.Select(t => t switch { ItemType.Coal => w.CoalBurned - w.DustBurned + w.CoalMilled + w.CoalToCities + w.UsedOf(t), _ => w.UsedOf(t) })]));
        while (Seen.Peek().second < second - 10) Seen.Dequeue();
    }

    static double Made(World w, ItemType t) { Measure(w); return Speed(s => s.made, t); }
    static double Used(World w, ItemType t) { Measure(w); return Speed(s => s.used, t); }
    static double Speed(Func<(long second, long[] made, long[] used), long[]> of, ItemType t)
    {
        var (first, last) = (Seen.Peek(), Seen.Last());
        int i = Array.IndexOf(Counted, t);
        return last.second == first.second ? 0 : (double)(of(last)[i] - of(first)[i]) / (last.second - first.second);
    }
}
