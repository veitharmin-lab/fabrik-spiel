using System;
using System.Collections.Generic;

namespace Fabrik.Ebenen;

/// <summary>Ein Teil, wie man es gerade vor sich sieht. Lage in Feldern ab der Ecke der Anlage.</summary>
/// <param name="Flow">Davon fließt gerade so viel hindurch, MW</param>
/// <param name="Fill">Füllstand in Tausendsteln, nur bei Tanks</param>
public readonly record struct PartView(PartPath Path, Plan Plan, int X, int Y, PartState State, int Flow, int Fill);

/// <summary>
/// Das ausgeklappte Innere einer Anlage. Entsteht beim Hineinzoomen aus Plan und Abweichungen und wird danach einfach weggeworfen.
/// Es liest nur: Was hier durch eine Pumpe fließt, ist der Anteil an dem, was die Anlage ohnehin schon geladen hat.
/// </summary>
public static class Inside
{
    public static List<PartView> Of(Facility p, PartPath from = default)
    {
        var all = new List<PartView>();
        int x = 0, y = 0; var plan = p.Plan;
        for (int d = 0; d < from.Depth; d++) { var (ax, ay) = plan.At[from.Slot(d)]; x += ax; y += ay; plan = plan.Children[from.Slot(d)]; }
        int fill = p.Ability.Room == 0 ? 0 : (int)Math.Clamp(p.Stock * 1000 / p.Ability.Room, 0, 1000);
        // Gerade erst Abgeschaltetes zählt sofort nicht mehr mit, auch in der Pause, wenn die nächste Sekunde auf sich warten lässt
        Add(plan, from, x, y, p.Effective(from), Math.Min(p.Taken, p.Ability.Charge), Math.Min(p.Load, p.Ability.Discharge));
        return all;

        void Add(Plan plan, PartPath path, int x, int y, PartState state, int charge, int discharge)
        {
            all.Add(new(path, plan, x, y, state, state == PartState.Running ? plan.Stores ? charge - discharge : plan.Charges ? charge : discharge : 0, plan.Stores && state == PartState.Running ? fill : 0));
            if (plan.Rule == Rule.Machine) return;
            // Nebeneinander teilen sie sich die Last nach dem, was jedes kann. In einer Kette fließt alles durch jedes
            var whole = state == PartState.Running ? p.AbilityOf(path) : default;
            for (int i = 0; i < plan.Children.Length; i++)
            {
                var c = path.Child(i);
                var own = p.StateOf(c); var s = state > own ? state : own;
                int part = charge, give = discharge;
                if (plan.Rule == Rule.Sum) { var can = p.AbilityOf(c); part = Portion(charge, can.Charge, whole.Charge); give = Portion(discharge, can.Discharge, whole.Discharge); }
                Add(plan.Children[i], c, x + plan.At[i].X, y + plan.At[i].Y, s, part, give);
            }
        }
        static int Portion(int flow, int can, int all) => all == 0 ? 0 : (int)((long)flow * can / all);
    }
}
