using System;
using Fabrik.Sim;

namespace Fabrik.Ebenen;

/// <summary>Wie die Teile heißen und was sie tun. Maschinen tragen die Nummer ihres Strangs.</summary>
static class Names
{
    public static string Of(Facility f, PartPath path)
    {
        int d = path.Depth;
        if (d == 0) return T($"Wärmespeicher {f.Id}");
        int line = d > 1 ? path.Slot(1) + 1 : 0;
        return f.PlanAt(path).Id switch
        {
            PlanBook.Field => T("Speicherfeld"), PlanBook.Charger => T("Ladestation"), PlanBook.Exchanger => T("Wärmeübergabe"),
            PlanBook.Tank => T($"Tank {line}"), PlanBook.ChargeLine or PlanBook.SteamLine => T($"Strang {line}"),
            PlanBook.Heater => T($"Erhitzer {line}"), PlanBook.Pump => T($"Pumpe {line}"), PlanBook.Boiler => T($"Dampfkessel {line}"), PlanBook.Turbine => T($"Turbine {line}"),
            var id => id,
        };
    }

    public static string Does(Plan plan) => plan.Id switch
    {
        PlanBook.HeatStore => T("Macht aus übrigem Strom Wärme, hält sie in Sand und macht abends wieder Strom daraus."),
        PlanBook.Field => T("Zwölf Tanks voll heißem Sand. Hier liegt die Wärme."),
        PlanBook.Charger => T("Erhitzt Luft mit Strom und pumpt sie in die Tanks. Alle Stränge zusammen bestimmen, wie schnell der Speicher lädt."),
        PlanBook.Exchanger => T("Macht aus heißer Luft Dampf und aus Dampf Strom. Alle Stränge zusammen bestimmen, wie viel der Speicher abgibt."),
        PlanBook.Tank => T("Sand in einem dicken Mantel. Er hält die Hitze tagelang."),
        PlanBook.ChargeLine => T("Ein Erhitzer und eine Pumpe hintereinander. Fällt eins aus, steht der ganze Strang."),
        PlanBook.SteamLine => T("Ein Dampfkessel und eine Turbine hintereinander. Fällt eins aus, steht der ganze Strang."),
        PlanBook.Heater => T("Macht mit Strom Luft glühend heiß."),
        PlanBook.Pump => T("Drückt die heiße Luft in die Tanks."),
        PlanBook.Boiler => T("Heiße Luft bringt hier Wasser zum Kochen."),
        PlanBook.Turbine => T("Der Dampf dreht sie, sie macht Strom."),
        _ => "",
    };

    public static string Mw(long mw) => T($"{mw:#,0} MW");
    /// <summary>Wärme wird im Spiel wie Strom in MWh gezählt.</summary>
    public static string Mwh(long mwSeconds) => T($"{mwSeconds / 3600.0:#,0} MWh");
    public static string Dollars(long d) => (d < 0 ? "-" : "") + '$' + Math.Abs(d).ToString("#,0");
}
