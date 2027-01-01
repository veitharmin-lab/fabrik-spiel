using System;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Liest für die Ansicht ab, was gerade durch ein Teil fließt. Es ist immer der Anteil an dem, was die Anlage ohnehin schon geladen oder abgegeben hat, gerechnet wird hier nichts Neues.</summary>
public static class Inner
{
    /// <summary>Durch diesen Hof, MW. Laden und Abgeben getrennt.</summary>
    public static (int Charge, int Discharge) Flow(Estate p, int yard)
    {
        // Gerade erst Abgeschaltetes zählt sofort nicht mehr mit, auch in der Pause
        int charge = Math.Min(p.Taken, p.Ability.Charge), discharge = Math.Min(p.Load, p.Ability.Discharge); Ability all = default, own = p.AbilityOf(PartPath.Whole.Child(yard));
        for (int i = 0; i < Site.Yards; i++) all += p.AbilityOf(PartPath.Whole.Child(i));
        return (Part(charge, own.Charge, all.Charge), Part(discharge, own.Discharge, all.Discharge));
    }
    /// <summary>Durch diese Maschine, MW. Tanks: was hineingeht, minus was herauskommt.</summary>
    public static int Flow(Estate p, int yard, int slot)
    {
        var path = PartPath.Whole.Child(yard); if (p.Site.YardAt(yard) is not { } y || y[slot] is not { } m || !y.Joined(slot) || !p.Runs(path.Child(slot))) return 0;
        if (m.Kind == Machine.Tank)
        {
            int all = 0; for (int i = 0; i < Site.Yards; i++) all += p.AbilityOf(PartPath.Whole.Child(i)).Through;
            return Part(Math.Min(p.Taken, p.Ability.Charge) - Math.Min(p.Load, p.Ability.Discharge), MachineSpec.Of(m.Kind).Own.Through, all);
        }
        int same = 0; for (int i = 0; i < y.Places; i++) if (y[i]?.Kind == m.Kind && y.Joined(i) && p.Runs(path.Child(i))) same++;
        var (charge, discharge) = Flow(p, yard); return Part(m.Kind is Machine.Heater or Machine.Pump ? charge : discharge, 1, same);
    }
    static int Part(int flow, int can, int all) => all == 0 ? 0 : (int)((long)flow * can / all);

    /// <summary>Füllstand in Tausendsteln.</summary>
    public static int Fill(Estate p) => p.Ability.Room == 0 ? 0 : (int)Math.Clamp(p.Stock * 1000 / p.Ability.Room, 0, 1000);
}
