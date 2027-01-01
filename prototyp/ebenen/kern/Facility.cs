using System;
using System.Collections.Generic;
using System.Linq;

namespace Fabrik.Ebenen;

public enum PartState : byte { Running, Off, Missing }

/// <summary>Welche Zahl einer Anlage gemeint ist.</summary>
public enum Side : byte { Charge, Discharge, Room }

/// <summary>
/// Eine Anlage auf der Karte, samt allem darin. Gespeichert wird nur, was vom Plan abweicht, und der Inhalt, den es genau einmal gibt: hier, nicht in den Tanks.
/// </summary>
public sealed class Facility
{
    /// <summary>Bleibt für immer dieselbe, auch nach Abriss wird sie nicht neu vergeben.</summary>
    public readonly int Id;
    public readonly Plan Plan;
    public readonly int Country, X, Y;
    /// <summary>Wärme im Speicher in MW mal Sekunde. Der einzige Ort, an dem sie steht.</summary>
    public long Stock { get; internal set; }
    /// <summary>In der letzten Sekunde geladen und abgegeben, MW.</summary>
    public int Taken { get; internal set; }
    public int Load { get; internal set; }

    readonly SortedList<PartPath, PartState> _changes = new();
    public IReadOnlyList<KeyValuePair<PartPath, PartState>> Changes => _changes.ToList();
    /// <summary>Zählt jede Änderung am Innenleben mit, damit die Ansicht weiß, wann sie neu lesen muss.</summary>
    public int Version { get; private set; }

    /// <summary>Was die Anlage gerade kann. Wird nur nach einer Änderung neu bestimmt.</summary>
    public Ability Ability { get; private set; }

    internal Facility(int id, Plan plan, int country, int x, int y) { (Id, Plan, Country, X, Y) = (id, plan, country, x, y); Ability = plan.Own; }

    // ---- Teile finden ----

    public Plan PlanAt(PartPath path)
    {
        var p = Plan;
        for (int d = 0, n = path.Depth; d < n; d++) p = path.Slot(d) < p.Children.Length ? p.Children[path.Slot(d)] : throw new ArgumentException($"{path} gibt es in {Plan.Id} nicht");
        return p;
    }
    public bool Has(PartPath path)
    {
        var p = Plan;
        for (int d = 0, n = path.Depth; d < n; d++) { int s = path.Slot(d); if (s < 0 || s >= p.Children.Length) return false; p = p.Children[s]; }
        return true;
    }
    PartState AtStart(PartPath path) => path.Depth is var d && d > 0 && !PlanAt(path.Parent).BuiltAtStart(path.Slot(d - 1)) ? PartState.Missing : PartState.Running;
    /// <summary>Zustand des Teils selbst.</summary>
    public PartState StateOf(PartPath path) => _changes.TryGetValue(path, out var s) ? s : AtStart(path);
    /// <summary>Läuft es, samt allem, worin es steckt?</summary>
    public PartState Effective(PartPath path)
    {
        var worst = PartState.Running;
        for (int d = 0, n = path.Depth; d <= n; d++) if (StateOf(path.Up(d)) is var s && s > worst) worst = s;
        return worst;
    }

    // ---- Was es kann ----

    /// <summary>Ist unterhalb dieser Adresse irgendetwas anders als im Plan?</summary>
    bool Touched(PartPath path)
    {
        var keys = _changes.Keys;
        int lo = 0, hi = keys.Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (keys[mid].Bits < path.Bits) lo = mid + 1; else hi = mid; }
        return lo < keys.Count && keys[lo].Bits <= path.LastInside;
    }

    public Ability AbilityOf(PartPath path) => Effective(path) != PartState.Running ? default : Inner(PlanAt(path), path);

    /// <summary>Steigt nur dort hinab, wo etwas vom Plan abweicht. Alles andere steht schon fertig im Plan.</summary>
    Ability Inner(Plan plan, PartPath path)
    {
        if (plan.Rule == Rule.Machine || !Touched(path)) return plan.Own;
        return plan.Combine(i => path.Child(i) is var c && StateOf(c) == PartState.Running ? Inner(plan.Children[i], c) : default);
    }

    internal void Set(PartPath path, PartState state)
    {
        if (state == AtStart(path)) _changes.Remove(path); else _changes[path] = state;
        // Wird ein Teil abgerissen, ist auch vergessen, was darin abgeschaltet war
        if (state == PartState.Missing) foreach (var inside in _changes.Keys.Where(k => k != path && path.Contains(k)).ToList()) _changes.Remove(inside);
        Ability = AbilityOf(PartPath.Whole);
        Version++;
    }

    /// <summary>Das tiefste Teil, das diese Zahl der Anlage gerade drückt, oder null, wenn alles wie im Plan ist. Dorthin führt „Zur Ursache“.</summary>
    public PartPath? Cause(Side side)
    {
        if (Of(Ability, side) >= Of(Plan.Own, side)) return null;
        var (plan, path) = (Plan, PartPath.Whole);
        while (plan.Rule != Rule.Machine && StateOf(path) == PartState.Running)
        {
            int worst = -1; double least = double.MaxValue;
            for (int i = 0; i < plan.Children.Length; i++)
            {
                var child = plan.Children[i];
                long full = Of(child.Own, side);
                if (full == 0 || !plan.BuiltAtStart(i)) continue;
                long now = Of(AbilityOf(path.Child(i)), side);
                // In einer Kette zählt die kleinste Zahl, nebeneinander das Teil, dem am meisten fehlt
                double rank = plan.Rule == Rule.Chain ? now : (double)now / full;
                if (now < full && rank < least) (worst, least) = (i, rank);
            }
            if (worst < 0) return path;
            (plan, path) = (plan.Children[worst], path.Child(worst));
        }
        return path;
    }
    public static long Of(Ability a, Side s) => s switch { Side.Charge => a.Charge, Side.Discharge => a.Discharge, _ => a.Room };

    /// <summary>Bezahlt für alles, was gerade steht.</summary>
    public int Worth() => Worth(Plan, PartPath.Whole);
    int Worth(Plan plan, PartPath path)
    {
        if (plan.Rule == Rule.Machine || !Touched(path)) return plan.Cost;
        int sum = 0;
        for (int i = 0; i < plan.Children.Length; i++) if (path.Child(i) is var c && StateOf(c) != PartState.Missing) sum += Worth(plan.Children[i], c);
        return sum;
    }
}
