using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik.Ebenen;

/// <summary>
/// Die Baupläne des Prototyps. Zahlen des Wärmespeichers kommen aus dem Spiel (StationSpec), seine Aufteilung ist ein Vorschlag.
/// Ein Plan, der in Spielständen steht, ändert sich nie mehr. Eine neue Aufteilung bekommt eine neue Fassung, alte Anlagen behalten ihre.
/// </summary>
public static class PlanBook
{
    public const string HeatStore = "waermespeicher/1", Field = "speicherfeld/1", Charger = "ladestation/1", Exchanger = "waermeuebergabe/1",
        Tank = "tank/1", Heater = "erhitzer/1", Pump = "pumpe/1", Boiler = "dampfkessel/1", Turbine = "turbine/1", ChargeLine = "ladestrang/1", SteamLine = "dampfstrang/1",
        HeatStoreContinent = "waermespeicher-kontinent/1", HeatStorePlanet = "waermespeicher-planet/1";

    public static readonly StationSpec Spec = StationKind.HeatStore.Spec();
    public static readonly IReadOnlyDictionary<string, Plan> All = Make();

    static IReadOnlyDictionary<string, Plan> Make()
    {
        var all = new Dictionary<string, Plan>();
        Plan Add(Plan p) { all.Add(p.Id, p); return p; }
        const int lines = 4, tanks = 12;
        int mw = Spec.Mw / lines;
        long room = (long)Spec.Mw * Spec.StoreSeconds / tanks;

        // Preise: zusammen genau der Preis des Spiels, 40.000 $
        var tank = Add(new Plan(Tank, 1_400, new Ability(100, 100, room), 3, 3));       // 12 x 1.400 = 16.800
        var heater = Add(new Plan(Heater, 2_000, new Ability(mw, 0, 0), 3, 3));         // 4 x 2.000 = 8.000
        var pump = Add(new Plan(Pump, 800, new Ability(mw, 0, 0), 2, 2));               // 4 x 800 = 3.200
        var boiler = Add(new Plan(Boiler, 1_600, new Ability(0, mw, 0), 3, 3));         // 4 x 1.600 = 6.400
        var turbine = Add(new Plan(Turbine, 1_400, new Ability(0, mw, 0), 3, 3));       // 4 x 1.400 = 5.600
        var charge = Add(new Plan(ChargeLine, Level.Factory, Rule.Chain, [(heater, 0, 0), (pump, 7, 1)], 11, 3));
        var steam = Add(new Plan(SteamLine, Level.Factory, Rule.Chain, [(boiler, 0, 0), (turbine, 7, 0)], 11, 3));

        // Der letzte Platz der Ladestation und der Wärmeübergabe ist frei, dort kann man anbauen
        var field = Add(new Plan(Field, Level.Region, Rule.Sum, Enumerable.Range(0, tanks).Select(i => (tank, 4 + i % 4 * 7, 5 + i / 4 * 7)).ToArray(), 33, 25));
        var charger = Add(new Plan(Charger, Level.Region, Rule.Sum, Enumerable.Range(0, lines + 1).Select(i => (charge, 9, 3 + i * 5)).ToArray(), 26, 29, 1));
        var exchanger = Add(new Plan(Exchanger, Level.Region, Rule.Sum, Enumerable.Range(0, lines + 1).Select(i => (steam, 6, 3 + i * 5)).ToArray(), 26, 29, 1));
        var store = Add(new Plan(HeatStore, Level.Country, Rule.Chain, [(field, 39, 6), (charger, 4, 4), (exchanger, 81, 4)], 111, 37));

        // Nur zum Messen: dieselbe Regel auf den Ebenen darüber. Ein Werk des Kontinents ist acht des Landes (Layers.Scale), eins des Planeten zwölf des Kontinents
        var continent = Add(new Plan(HeatStoreContinent, Level.Continent, Rule.Sum, Enumerable.Range(0, 8).Select(i => (store, i % 4 * 200, i / 4 * 200)).ToArray(), 800, 400));
        Add(new Plan(HeatStorePlanet, Level.Planet, Rule.Sum, Enumerable.Range(0, 12).Select(i => (continent, i % 4 * 2000, i / 4 * 2000)).ToArray(), 8000, 6000));
        return all;
    }

    public static Plan Get(string id) => All.TryGetValue(id, out var p) ? p : throw new System.IO.InvalidDataException($"Diesen Bauplan kennt das Programm nicht: {id}");
}
