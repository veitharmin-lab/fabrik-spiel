using System;
using System.Linq;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Wie das heißt, was man gebaut hat. Ein Hof bekommt seinen Namen nach dem, was darauf steht, eine Anlage erst dann einen, wenn sie etwas leistet.</summary>
static class Names
{
    public static string Mw(long mw) => T($"{mw:#,0} MW");
    public static string Mwh(long mwSeconds) => T($"{mwSeconds / 3600.0:#,0} MWh");
    public static string Dollars(long d) => (d < 0 ? "-" : "") + '$' + Math.Abs(d).ToString("#,0");

    /// <summary>Uhrzeit in Minuten. Die Sonne scheint 72 % des Tages, das sind hier die Stunden von sechs bis einundzwanzig Uhr, damit nie nachts um elf noch Sonnenstrom kommt.</summary>
    public static int Clock(int dayTick)
    {
        const int light = BuildWorld.DayTicks * 72 / 100;
        return dayTick < light ? 360 + dayTick * 900 / light : (1260 + (dayTick - light) * 540 / (BuildWorld.DayTicks - light)) % 1440;
    }

    public static string Of(Machine m) => m switch { Machine.Heater => T("Erhitzer"), Machine.Pump => T("Pumpe"), Machine.Tank => T("Tank"), Machine.Boiler => T("Dampfkessel"), _ => T("Turbine") };
    public static string Many(Machine m) => m switch { Machine.Heater => T("Erhitzer", "Mehrzahl"), Machine.Pump => T("Pumpen"), Machine.Tank => T("Tanks"), Machine.Boiler => T("Dampfkessel", "Mehrzahl"), _ => T("Turbinen") };
    public static string Does(Machine m) => m switch
    {
        Machine.Heater => T("Macht mit Strom Luft glühend heiß. Braucht eine Pumpe."), Machine.Pump => T("Drückt die heiße Luft durch die Rohre."), Machine.Tank => T("Sand in einem dicken Mantel. Er hält die Hitze tagelang."),
        Machine.Boiler => T("Heiße Luft bringt hier Wasser zum Kochen. Braucht eine Turbine."), _ => T("Der Dampf dreht sie, sie macht Strom."),
    };

    /// <summary>Name nach dem, was auf dem Hof steht, auch wenn noch etwas fehlt.</summary>
    public static string Of(Yard? y)
    {
        if (y == null || y.Machines == 0) return T("Freier Hof");
        bool charges = y.Count(Machine.Heater) + y.Count(Machine.Pump) > 0, stores = y.Count(Machine.Tank) > 0, gives = y.Count(Machine.Boiler) + y.Count(Machine.Turbine) > 0;
        return (charges, stores, gives) switch { (true, false, false) => T("Ladestation"), (false, true, false) => T("Speicherfeld"), (false, false, true) => T("Wärmeübergabe"), _ => T("Gemischter Hof") };
    }
    /// <summary>Was ein Hof leistet, in einer Zeile.</summary>
    public static string Worth(Yard y) => y.Own is var a && a == default ? T("leistet noch nichts") : string.Join(", ", new[] { a.Charge > 0 ? T($"lädt {a.Charge:#,0} MW") : "", a.Room > 0 ? T($"fasst {Mwh(a.Room)}") : "", a.Discharge > 0 ? T($"gibt {a.Discharge:#,0} MW ab") : "" }.Where(s => s != ""));

    public static string Of(Estate e) => e.Design.Own.Complete ? T($"Wärmespeicher {e.Id}") : T($"Gelände {e.Id}");
    public static string Of(Estate e, PartPath path)
    {
        if (path.Depth == 0) return Of(e);
        var yard = e.Site.YardAt(path.Slot(0)); string name = Of(yard);
        if (path.Depth == 1)
        {
            var same = Enumerable.Range(0, Site.Yards).Where(i => e.Site.YardAt(i) is { Machines: > 0 } y && Of(y) == name).ToList();
            return same.Count < 2 || yard is not { Machines: > 0 } ? name : $"{name} {same.IndexOf(path.Slot(0)) + 1}";
        }
        if (yard?[path.Slot(1)] is not { } m) return name;
        int n = Enumerable.Range(0, yard.Places).Count(i => i <= path.Slot(1) && yard[i]?.Kind == m.Kind);
        return $"{Of(m.Kind)} {n}";
    }
}
