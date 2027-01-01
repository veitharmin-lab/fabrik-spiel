using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

// Versuch „Eine Welt 2“: Was man unten baut, wird oben zum Element. Dieser Ordner rechnet nur, ohne Godot.
// Ein Element ist unveränderlich und beschreibt sich selbst als Text. Gleich gebaut heißt gleicher Text, deshalb teilen sich alle Kopien ein Element, und ein Umbau trifft nie eine andere Anlage.

/// <summary>Was ein Teil beiträgt: laden und abgeben in MW, Platz in MW mal Sekunde, und wie viel die Tanks zugleich schlucken oder hergeben.</summary>
public readonly record struct Ability(int Charge, int Discharge, long Room, int Through)
{
    public static Ability operator +(Ability a, Ability b) => new(a.Charge + b.Charge, a.Discharge + b.Discharge, a.Room + b.Room, a.Through + b.Through);
    public bool Complete => Room > 0 && Charge > 0 && Discharge > 0;
}

public enum Machine : byte { Heater, Pump, Tank, Boiler, Turbine }

/// <summary>Maschinen der Fabrik. Vier Reihen und zwölf Tanks kosten und leisten zusammen genau so viel wie der Wärmespeicher im Spiel.</summary>
public sealed record MachineSpec(Machine Kind, char Sign, int Size, int Cost, Ability Own)
{
    public static readonly MachineSpec[] All =
    [
        new(Machine.Heater, 'E', 3, 2_000, new(250, 0, 0, 0)), new(Machine.Pump, 'P', 2, 800, new(250, 0, 0, 0)),
        new(Machine.Tank, 'T', 3, 1_400, new(0, 0, 35_000, 100)),
        new(Machine.Boiler, 'K', 3, 1_600, new(0, 250, 0, 0)), new(Machine.Turbine, 'G', 3, 1_400, new(0, 250, 0, 0)),
    ];
    public static MachineSpec Of(Machine m) => All[(int)m];
}

/// <summary>
/// Etwas, das auf einer Ebene als ein Ding dasteht. Es besteht immer aus Elementen der Ebene direkt darunter, bis hinab zur Maschine: Das ist Veiths feste Regel, geprüft im Konstruktor.
/// </summary>
public abstract class Element
{
    public readonly Level Level;
    public readonly string Text;
    /// <summary>Plätze für die Teile darunter. Ein Platz kann leer sein, seine Nummer ist die Adresse und bleibt.</summary>
    public readonly Element?[] Parts;
    public readonly int Cost, Machines;
    /// <summary>Was es kann, wenn alles läuft.</summary>
    public Ability Own { get; private protected set; }

    private protected Element(Level level, string text, Element?[] parts, int cost = 0)
    {
        (Level, Text, Parts) = (level, text, parts);
        if (parts.Length > PartPath.MostChildren) throw new ArgumentException("So viele Teile passen nicht in eine Adresse");
        if (parts.Any(p => p != null && p.Level != level + 1)) throw new ArgumentException($"Auf der Ebene {level} zählen nur Elemente der Ebene direkt darunter");
        Cost = cost + parts.Sum(p => p?.Cost ?? 0);
        Machines = this is Engine ? 1 : parts.Sum(p => p?.Machines ?? 0);
    }

    /// <summary>Die Regel, nach der aus den Teilen dieses Ganze wird.</summary>
    /// <param name="of">was der Teil auf diesem Platz gerade beiträgt</param>
    public abstract Ability Combine(Func<int, Ability> of);
}

/// <summary>Eine Maschine, das kleinste Element. Sie steht in der Fabrik, also eine Ebene unter dem Hof.</summary>
public sealed class Engine : Element
{
    public readonly MachineSpec Spec;
    Engine(MachineSpec s) : base(Level.Factory, s.Sign.ToString(), [], s.Cost) { Spec = s; Own = s.Own; }
    public override Ability Combine(Func<int, Ability> of) => Own;
    static readonly Engine[] Each = MachineSpec.All.Select(s => new Engine(s)).ToArray();
    public static Engine Of(Machine m) => Each[(int)m];
}

/// <summary>Eine Anlage auf der Landkarte: ein Gelände mit sechs Höfen an gemeinsamen Sammelrohren.</summary>
public sealed class Site : Element
{
    // Maße in Feldern. Zwei Reihen mit je drei Höfen, unter jeder Reihe läuft das Sammelrohr, über jeder die Stromschiene
    public const int Yards = 6, Width = 127, Height = 66;
    public static (int X, int Y) Corner(int yard) => (10 + yard % 3 * 37, 3 + yard / 3 * 32);

    Site(string text, Yard?[] yards) : base(Level.Country, text, yards) => Own = Combine(i => yards[i]!.Own);
    public static readonly Site Empty = Of(new Yard?[Yards]);
    public static Site Of(IReadOnlyList<Yard?> yards) => Shelf<Site>.Get(string.Join('|', yards.Select(y => y?.Text ?? "")), text => new Site(text, yards.ToArray()));
    public Yard? YardAt(int i) => (Yard?)Parts[i];
    public Site With(int i, Yard? y) { var all = Parts.Cast<Yard?>().ToArray(); all[i] = y is { IsEmpty: true } ? null : y; return Of(all); }

    /// <summary>Alle Höfe hängen am selben Sammelrohr: Gleiches zählt zusammen. Durch die Tanks muss aber alles hindurch.</summary>
    public override Ability Combine(Func<int, Ability> of)
    {
        Ability sum = default;
        for (int i = 0; i < Parts.Length; i++) if (Parts[i] != null) sum += of(i);
        return sum with { Charge = Math.Min(sum.Charge, sum.Through), Discharge = Math.Min(sum.Discharge, sum.Through) };
    }

    public static Site Parse(string text)
    {
        var yards = text.Split('|');
        if (yards.Length != Yards) throw new System.IO.InvalidDataException("Ein Gelände hat sechs Höfe");
        return Of(yards.Select(t => t == "" ? null : Yard.Parse(t)).ToArray());
    }
}

/// <summary>Ein Werk des Kontinents aus Anlagen des Landes, eins des Planeten aus Werken des Kontinents. Im Versuch nur gerechnet, damit die Regel nachweislich bis oben reicht.</summary>
public sealed class Union : Element
{
    Union(Level level, string text, Element?[] parts) : base(level, text, parts) => Own = Combine(i => parts[i]!.Own);
    public static Union Of(IReadOnlyList<Element?> parts)
    {
        var level = parts.First(p => p != null)!.Level - 1;
        return Shelf<Union>.Get($"{level}({string.Join(';', parts.Select(p => p?.Text ?? ""))})", text => new Union(level, text, parts.ToArray()));
    }
    public override Ability Combine(Func<int, Ability> of) { Ability sum = default; for (int i = 0; i < Parts.Length; i++) if (Parts[i] != null) sum += of(i); return sum; }
}

/// <summary>Gleicher Text, gleiches Element. Was niemand mehr benutzt, räumt die Laufzeit weg.</summary>
static class Shelf<T> where T : class
{
    static readonly Dictionary<string, WeakReference<T>> Known = new();
    static int _next = 1_024;
    public static T Get(string text, Func<string, T> make)
    {
        lock (Known)
        {
            if (Known.TryGetValue(text, out var r) && r.TryGetTarget(out var t)) return t;
            if (Known.Count >= _next) { foreach (var k in Known.Where(k => !k.Value.TryGetTarget(out _)).Select(k => k.Key).ToList()) Known.Remove(k); _next = Math.Max(1_024, Known.Count * 2); }
            t = make(text); Known[text] = new(t);
            return t;
        }
    }
}
