using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Eine Maschine auf ihrem Platz, linke obere Ecke in Feldern des Hofs.</summary>
public readonly record struct Placed(Machine Kind, int X, int Y)
{
    public int Size => MachineSpec.Of(Kind).Size;
    public bool Covers(int x, int y) => x >= X && y >= Y && x < X + Size && y < Y + Size;
}

/// <summary>
/// Ein Hof, frei bebaut mit Maschinen und Rohren. Er ist ein Element der Region.
/// Es zählt alles, was über Rohre oder Wand an Wand mit dem Anschluss am unteren Rand verbunden ist. Das schwächere Glied bestimmt: Ohne Pumpe nützt kein Erhitzer.
/// </summary>
public sealed class Yard : Element
{
    public const int Width = 33, Height = 25, MostMachines = PartPath.MostChildren;
    /// <summary>Hier geht das Rohr hinaus zum Sammelrohr. Das Feld bleibt frei.</summary>
    public const int PortX = 16, PortY = Height - 1;

    readonly Placed?[] _placed;
    readonly ulong[] _pipes; // je Zeile ein Bit pro Feld
    readonly bool[] _joined;
    readonly bool[] _wet;    // Rohrfelder, die mit dem Anschluss verbunden sind

    Yard(string text, Placed?[] placed, ulong[] pipes) : base(Level.Region, text, placed.Select(p => p is { } m ? (Element?)Engine.Of(m.Kind) : null).ToArray())
    {
        (_placed, _pipes) = (placed, pipes);
        (_joined, _wet) = Flood();
        Own = Combine(i => Parts[i]!.Own);
    }

    public static readonly (int X, int Y)[] Around = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    public static readonly Yard Empty = Make(new Placed?[0], new ulong[Height]);
    static Yard Make(Placed?[] placed, ulong[] pipes)
    {
        int n = placed.Length; while (n > 0 && placed[n - 1] == null) n--;
        placed = placed[..n];
        return Shelf<Yard>.Get(Write(placed, pipes), text => new Yard(text, placed, pipes));
    }

    public bool IsEmpty => Machines == 0 && _pipes.All(r => r == 0);
    public int Places => _placed.Length;
    public Placed? this[int i] => i >= 0 && i < _placed.Length ? _placed[i] : null;
    /// <summary>Hat diese Maschine Verbindung zum Anschluss?</summary>
    public bool Joined(int i) => _joined[i];
    public bool PipeAt(int x, int y) => Inside(x, y) && ((_pipes[y] >> x & 1) != 0 || x == PortX && y == PortY);
    public bool WetAt(int x, int y) => Inside(x, y) && _wet[y * Width + x];
    public static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public int MachineAt(int x, int y) { for (int i = 0; i < _placed.Length; i++) if (_placed[i] is { } m && m.Covers(x, y)) return i; return -1; }
    public int Count(Machine kind, bool joined = false) { int n = 0; for (int i = 0; i < _placed.Length; i++) if (_placed[i]?.Kind == kind && (!joined || _joined[i])) n++; return n; }

    // ---- Was er kann ----

    public override Ability Combine(Func<int, Ability> of)
    {
        Span<int> mw = stackalloc int[MachineSpec.All.Length]; long room = 0;
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] is not { } m || !_joined[i]) continue;
            var a = of(i); mw[(int)m.Kind] += a.Charge + a.Discharge + a.Through; room += a.Room;
        }
        return new(Math.Min(mw[(int)Machine.Heater], mw[(int)Machine.Pump]), Math.Min(mw[(int)Machine.Boiler], mw[(int)Machine.Turbine]), room, mw[(int)Machine.Tank]);
    }

    /// <summary>Vom Anschluss aus alles, was über Rohre oder Wand an Wand erreichbar ist.</summary>
    (bool[] joined, bool[] wet) Flood()
    {
        var grid = new int[Width * Height]; // 0 leer, -1 Rohr, sonst Platz der Maschine + 1
        for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) if (PipeAt(x, y)) grid[y * Width + x] = -1;
        for (int i = 0; i < _placed.Length; i++) if (_placed[i] is { } m) for (int y = 0; y < m.Size; y++) for (int x = 0; x < m.Size; x++) grid[(m.Y + y) * Width + m.X + x] = i + 1;
        var seen = new bool[grid.Length]; var joined = new bool[_placed.Length]; var next = new Stack<int>(); next.Push(PortY * Width + PortX); seen[PortY * Width + PortX] = true;
        while (next.TryPop(out int at))
        {
            if (grid[at] > 0) joined[grid[at] - 1] = true;
            int x = at % Width, y = at / Width;
            foreach (var (u, v) in Around) if (Inside(x + u, y + v) && (y + v) * Width + x + u is var to && grid[to] != 0 && !seen[to]) { seen[to] = true; next.Push(to); }
        }
        for (int i = 0; i < seen.Length; i++) seen[i] &= grid[i] == -1;
        return (joined, seen);
    }

    // ---- Umbauen: immer ein neuer Hof, der alte bleibt, wie er ist ----

    public bool Fits(Machine kind, int x, int y)
    {
        int size = MachineSpec.Of(kind).Size;
        if (!Inside(x, y) || !Inside(x + size - 1, y + size - 1)) return false;
        for (int v = y; v < y + size; v++) for (int u = x; u < x + size; u++) if (u == PortX && v == PortY || MachineAt(u, v) >= 0) return false;
        return true;
    }

    /// <summary>Stellt eine Maschine auf den ersten freien Platz der Liste. Rohre darunter weichen. Null = geht nicht.</summary>
    public Yard? Add(Machine kind, int x, int y)
    {
        if (!Fits(kind, x, y)) return null;
        int at = Array.IndexOf(_placed, null); if (at < 0) at = _placed.Length;
        if (at >= MostMachines) return null;
        var placed = new Placed?[Math.Max(at + 1, _placed.Length)]; _placed.CopyTo(placed, 0); placed[at] = new(kind, x, y);
        var pipes = (ulong[])_pipes.Clone(); int size = MachineSpec.Of(kind).Size;
        for (int v = y; v < y + size; v++) pipes[v] &= ~(((1UL << size) - 1) << x);
        return Make(placed, pipes);
    }

    /// <summary>Der Weg eines Rohrs: erst in die eine, dann in die andere Richtung, mit einem Knick.</summary>
    public static IEnumerable<(int X, int Y)> Way(int x, int y, int toX, int toY, bool flatFirst)
    {
        var (bx, by) = flatFirst ? (toX, y) : (x, toY);
        for (int u = x, v = y; ;) { yield return (u, v); if (u == bx && v == by) break; u += Math.Sign(bx - u); v += Math.Sign(by - v); }
        for (int u = bx, v = by; u != toX || v != toY;) { u += Math.Sign(toX - u); v += Math.Sign(toY - v); yield return (u, v); }
    }

    /// <summary>Legt ein Rohr. Wo eine Maschine steht, geht es durch sie hindurch, sie ist dann angeschlossen. Null = es kam nichts dazu.</summary>
    public Yard? Pipe(int x, int y, int toX, int toY, bool flatFirst)
    {
        if (!Inside(x, y) || !Inside(toX, toY)) return null;
        var pipes = (ulong[])_pipes.Clone(); bool some = false;
        foreach (var (u, v) in Way(x, y, toX, toY, flatFirst)) if (!PipeAt(u, v) && MachineAt(u, v) < 0) { pipes[v] |= 1UL << u; some = true; }
        return some ? Make(_placed, pipes) : null;
    }

    /// <summary>Räumt alles, was in dieses Rechteck ragt. Null = da war nichts.</summary>
    public Yard? Clear(int x, int y, int toX, int toY)
    {
        (x, toX, y, toY) = (Math.Max(0, Math.Min(x, toX)), Math.Min(Width - 1, Math.Max(x, toX)), Math.Max(0, Math.Min(y, toY)), Math.Min(Height - 1, Math.Max(y, toY)));
        if (x > toX || y > toY) return null;
        var placed = (Placed?[])_placed.Clone(); var pipes = (ulong[])_pipes.Clone(); bool some = false;
        for (int i = 0; i < placed.Length; i++) if (placed[i] is { } m && m.X <= toX && m.Y <= toY && m.X + m.Size > x && m.Y + m.Size > y) { placed[i] = null; some = true; }
        ulong mask = (1UL << toX - x + 1) - 1 << x;
        for (int v = y; v <= toY; v++) { some |= (pipes[v] & mask) != 0; pipes[v] &= ~mask; }
        return some ? Make(placed, pipes) : null;
    }

    // ---- Als Text, zum Speichern und Vergleichen ----

    // „E3.2 P9.3 - T4.2/3:1f80 24:10000“: Maschinen mit Lage in der Reihenfolge ihrer Plätze, ein Strich ist ein leerer Platz, dahinter die Rohre je Zeile
    static string Write(Placed?[] placed, ulong[] pipes)
    {
        var s = new StringBuilder(string.Join(' ', placed.Select(p => p is { } m ? $"{MachineSpec.Of(m.Kind).Sign}{m.X}.{m.Y}" : "-")));
        s.Append('/');
        s.AppendJoin(' ', Enumerable.Range(0, Height).Where(y => pipes[y] != 0).Select(y => $"{y}:{pipes[y]:x}"));
        return s.ToString();
    }

    public static Yard Parse(string text)
    {
        var half = text.Split('/'); if (half.Length != 2) throw new InvalidDataException("Hof im Spielstand: Trennstrich");
        var placed = new List<Placed?>(); var pipes = new ulong[Height]; var taken = new bool[Width * Height]; taken[PortY * Width + PortX] = true;
        foreach (string t in half[0].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (t == "-") { placed.Add(null); continue; }
            var spec = MachineSpec.All.FirstOrDefault(s => s.Sign == t[0]) ?? throw new InvalidDataException($"Hof im Spielstand: Maschine {t}"); var at = t[1..].Split('.');
            if (at.Length != 2 || !Number(at[0], out int x) || !Number(at[1], out int y)) throw new InvalidDataException($"Hof im Spielstand: Lage {t}");
            for (int v = y; v < y + spec.Size; v++) for (int u = x; u < x + spec.Size; u++) { if (!Inside(u, v) || taken[v * Width + u]) throw new InvalidDataException($"Hof im Spielstand: kein Platz für {t}"); taken[v * Width + u] = true; }
            placed.Add(new(spec.Kind, x, y));
        }
        if (placed.Count > MostMachines) throw new InvalidDataException("Hof im Spielstand: zu viele Maschinen");
        taken[PortY * Width + PortX] = false;
        foreach (string t in half[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = t.Split(':'); if (at.Length != 2 || !Number(at[0], out int y) || y >= Height || !ulong.TryParse(at[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong row) || row >> Width != 0) throw new InvalidDataException($"Hof im Spielstand: Rohr {t}");
            for (int x = 0; x < Width; x++) if ((row >> x & 1) != 0 && taken[y * Width + x]) throw new InvalidDataException($"Hof im Spielstand: Rohr unter einer Maschine in Zeile {y}");
            pipes[y] = row;
        }
        return Make([.. placed], pipes);
        static bool Number(string s, out int n) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n < 100;
    }
}
