using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Welche Zahl einer Anlage gemeint ist.</summary>
public enum Side : byte { Charge, Discharge, Room }

/// <summary>
/// Eine Anlage, die irgendwo steht: feste Nummer, gebaut nach einem Element, dazu nur das, was ihr allein gehört: was abgeschaltet ist und wie viel Wärme darin steckt.
/// </summary>
public sealed class Estate
{
    /// <summary>Bleibt für immer dieselbe, auch nach Abriss wird sie nicht neu vergeben.</summary>
    public readonly int Id;
    public readonly int X, Y;
    public Element Design { get; private set; }
    /// <summary>Wärme in MW mal Sekunde. Der einzige Ort, an dem sie steht.</summary>
    public long Stock { get; internal set; }
    /// <summary>In der letzten Sekunde geladen und abgegeben, MW.</summary>
    public int Taken { get; internal set; }
    public int Load { get; internal set; }
    /// <summary>Was die Anlage gerade kann. Wird nur nach einer Änderung neu bestimmt.</summary>
    public Ability Ability { get; private set; }
    /// <summary>Zählt jede Änderung mit, damit die Ansicht weiß, wann sie neu lesen muss.</summary>
    public int Version { get; private set; }
    readonly SortedSet<PartPath> _off = new();
    public IReadOnlyCollection<PartPath> Off => _off;

    public Estate(int id, Element design, int x, int y) { (Id, Design, X, Y) = (id, design, x, y); Ability = design.Own; }

    public Site Site => (Site)Design;
    public Element? At(PartPath path)
    {
        Element? e = Design;
        for (int d = 0, n = path.Depth; d < n && e != null; d++) e = path.Slot(d) is var s && s < e.Parts.Length ? e.Parts[s] : null;
        return e;
    }

    public bool IsOff(PartPath path) => _off.Contains(path);
    /// <summary>Läuft es, samt allem, worin es steckt?</summary>
    public bool Runs(PartPath path) { if (_off.Count > 0) for (int d = 0, n = path.Depth; d <= n; d++) if (_off.Contains(path.Up(d))) return false; return true; }

    bool Touched(PartPath path) => _off.Count > 0 && _off.GetViewBetween(path, new PartPath(path.LastInside)).Count > 0;

    /// <summary>Was dieses Teil gerade kann.</summary>
    public Ability AbilityOf(PartPath path) => At(path) is { } e && Runs(path) ? Inner(e, path) : default;
    /// <summary>Steigt nur dort hinab, wo etwas abgeschaltet ist. Alles andere steht schon fertig im Element.</summary>
    Ability Inner(Element e, PartPath path) => e is Engine || !Touched(path) ? e.Own : e.Combine(i => path.Child(i) is var c && !_off.Contains(c) ? Inner(e.Parts[i]!, c) : default);

    internal void Switch(PartPath path, bool on) { if (on) _off.Remove(path); else _off.Add(path); Refresh(); }

    /// <summary>Ab jetzt ist sie anders gebaut. Abgeschaltet bleibt nur, was es noch genauso gibt.</summary>
    internal void Rebuild(Element design)
    {
        var was = Design; Design = design;
        _off.RemoveWhere(p => At(p) is not { } now || p.Depth > 0 && !Same(was, p, now));
        Refresh();
    }
    bool Same(Element was, PartPath path, Element now)
    {
        if (now is not Engine) return true;
        // Eine Maschine ist dieselbe, wenn auf demselben Platz dieselbe Art an derselben Stelle steht
        var old = new Estate(0, was, 0, 0); int slot = path.Slot(path.Depth - 1);
        return old.At(path.Parent) is Yard a && At(path.Parent) is Yard b && a[slot] == b[slot];
    }
    void Refresh() { Ability = AbilityOf(PartPath.Whole); Version++; }

    public static long Of(Ability a, Side s) => s switch { Side.Charge => a.Charge, Side.Discharge => a.Discharge, _ => a.Room };

    /// <summary>Was abgeschaltet ist und diese Zahl gerade drückt, das Größte zuerst. Leer, wenn alles läuft, wie es gebaut ist.</summary>
    public List<PartPath> Causes(Side side)
    {
        var all = new List<PartPath>(); long now = Of(Ability, side); if (now >= Of(Design.Own, side)) return all;
        foreach (var p in _off) if (At(p) is { } e && (Of(e.Own, side) > 0 || side != Side.Room && e.Own.Through > 0)) all.Add(p);
        return all.OrderByDescending(p => Of(At(p)!.Own, side)).ThenBy(p => p).ToList();
    }
}
