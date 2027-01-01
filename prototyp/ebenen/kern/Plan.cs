using System;
using System.Collections.Generic;
using System.Linq;

namespace Fabrik.Ebenen;

// Prototyp „eine Welt“: Eine Anlage jeder Ebene besteht aus Teilen der Ebene direkt darunter. Dieser Ordner rechnet nur, ohne Godot.
// Ein Plan beschreibt, woraus etwas besteht. Alle Anlagen mit demselben Plan teilen ihn sich, deshalb kostet ein unveränderter Bestandteil weder Speicher noch Rechenzeit.

/// <summary>Auf welcher Ebene man ein Teil sieht. Group ist keine eigene Ebene, nur eine Reihe von Maschinen.</summary>
public enum Level : byte { Planet, Continent, Country, Region, Factory }

/// <summary>Chain: alle Teile werden gebraucht, das schwächste bestimmt. Sum: gleiche Teile nebeneinander, ihre Leistung zählt zusammen.</summary>
public enum Rule : byte { Machine, Chain, Sum }

/// <summary>Was eine Anlage oder ein Teil kann. MW beim Laden und Abgeben, Platz in MW mal Sekunde.</summary>
public readonly record struct Ability(int Charge, int Discharge, long Room)
{
    public static Ability operator +(Ability a, Ability b) => new(a.Charge + b.Charge, a.Discharge + b.Discharge, a.Room + b.Room);
}

/// <summary>Ein Knoten im Bauplan. Unveränderlich. Plätze (Nummern der Kinder) werden nie neu vergeben, sie sind Teil der Adresse.</summary>
public sealed class Plan
{
    public readonly string Id;      // Name im Spielstand, samt Fassung
    public readonly Level Level;
    public readonly Rule Rule;
    public readonly Plan[] Children;
    /// <summary>So viele der letzten Plätze sind noch unbebaut.</summary>
    public readonly int Free;
    /// <summary>Lage jedes Kinds in Feldern ab der linken oberen Ecke dieses Teils.</summary>
    public readonly (int X, int Y)[] At;
    public readonly int Width, Height;
    public readonly int Cost;       // alle gebauten Teile zusammen
    public readonly Ability Own;    // Höchstwert, wenn alles läuft
    public readonly int Machines;   // so viele Maschinen stecken darin
    /// <summary>Wozu dieser Zweig beiträgt. Eine Ladestation begrenzt das Laden, nicht das Abgeben.</summary>
    public readonly bool Charges, Discharges, Stores;

    /// <summary>Eine einzelne Maschine.</summary>
    public Plan(string id, int cost, Ability own, int width, int height)
    {
        (Id, Level, Rule, Children, At, Cost, Own, Width, Height, Machines) = (id, Level.Factory, Rule.Machine, [], [], cost, own, width, height, 1);
        (Charges, Discharges, Stores) = (own.Charge > 0, own.Discharge > 0, own.Room > 0);
    }

    public Plan(string id, Level level, Rule rule, (Plan Part, int X, int Y)[] parts, int width, int height, int free = 0)
    {
        (Id, Level, Rule, Free, Width, Height) = (id, level, rule, free, width, height);
        Children = parts.Select(p => p.Part).ToArray();
        At = parts.Select(p => (p.X, p.Y)).ToArray();
        if (Children.Length is 0 or > PartPath.MostChildren) throw new ArgumentException($"{id}: {Children.Length} Teile passen nicht in eine Adresse");
        int built = Children.Length - free;
        (Charges, Discharges, Stores) = (Children.Any(c => c.Charges), Children.Any(c => c.Discharges), Children.Any(c => c.Stores));
        Cost = Children.Take(built).Sum(c => c.Cost);
        Machines = Children.Take(built).Sum(c => c.Machines);
        Own = Combine(i => i < built ? Children[i].Own : default);
    }

    public bool BuiltAtStart(int child) => child < Children.Length - Free;

    /// <summary>Die eine Regel, nach der aus Teilen ein Ganzes wird.</summary>
    public Ability Combine(Func<int, Ability> of)
    {
        if (Rule == Rule.Sum) { Ability all = default; for (int i = 0; i < Children.Length; i++) all += of(i); return all; }
        (int charge, int discharge, long room) = (int.MaxValue, int.MaxValue, long.MaxValue);
        for (int i = 0; i < Children.Length; i++)
        {
            var (part, a) = (Children[i], of(i));
            if (part.Charges) charge = Math.Min(charge, a.Charge);
            if (part.Discharges) discharge = Math.Min(discharge, a.Discharge);
            if (part.Stores) room = Math.Min(room, a.Room);
        }
        return new(Charges ? charge : 0, Discharges ? discharge : 0, Stores ? room : 0);
    }
}

/// <summary>
/// Adresse eines Teils in seiner Anlage: die Plätze von oben nach unten, je Ebene acht Bit. Unterscheidet sich nie danach, was gerade angezeigt oder geladen ist.
/// Alles unterhalb eines Teils liegt in einem zusammenhängenden Zahlenbereich.
/// </summary>
public readonly record struct PartPath(ulong Bits) : IComparable<PartPath>
{
    public const int MostChildren = 255, Deepest = 8;
    public static readonly PartPath Whole = new(0);

    public int Depth { get { int d = 0; for (ulong b = Bits; b != 0; b <<= 8) d++; return d; } }
    public int Slot(int depth) => (int)(Bits >> 56 - 8 * depth & 255) - 1;
    public PartPath Child(int slot)
    {
        int d = Depth;
        if (d >= Deepest || slot is < 0 or >= MostChildren) throw new ArgumentOutOfRangeException(nameof(slot));
        return new(Bits | (ulong)(slot + 1) << 56 - 8 * d);
    }
    public PartPath Parent => Depth is 0 ? this : Up(Depth - 1);
    /// <summary>Der Anfang dieser Adresse mit so vielen Stellen.</summary>
    public PartPath Up(int depth) => depth == 0 ? Whole : new(Bits & ulong.MaxValue << 64 - 8 * depth);
    public ulong LastInside => Depth is var d && d == 0 ? ulong.MaxValue : d == 8 ? Bits : Bits | ulong.MaxValue >> 8 * d;
    public bool Contains(PartPath other) => other.Bits >= Bits && other.Bits <= LastInside;
    public int CompareTo(PartPath other) => Bits.CompareTo(other.Bits);

    public override string ToString()
    {
        string s = "";
        for (int i = 0, n = Depth; i < n; i++) s += i == 0 ? $"{Slot(i) + 1}" : $".{Slot(i) + 1}";
        return s;
    }
    public static PartPath Parse(string s)
    {
        var p = Whole;
        foreach (var t in s.Split('.', StringSplitOptions.RemoveEmptyEntries)) p = p.Child(int.Parse(t, System.Globalization.CultureInfo.InvariantCulture) - 1);
        return p;
    }
}
