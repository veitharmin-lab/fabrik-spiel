using Godot;

namespace Fabrik;

/// <summary>
/// Erst fragen, dann tun: Der erste Klick merkt sich, worum es geht, erst der zweite auf dasselbe gilt. Nach ein paar Sekunden ist die Frage vorbei.
/// Ein schneller Doppelklick ist keine Antwort, die Frage bleibt dann stehen.
/// </summary>
public sealed class BoardSure
{
    const ulong Lasts = 4000, Apart = 350; // Millisekunden
    object? _what; ulong _since;

    /// <summary>Wird gerade gefragt, ob das weg soll?</summary>
    public bool Asks(object? what) => what != null && ReferenceEquals(_what, what) && Time.GetTicksMsec() - _since < Lasts;

    /// <summary>Wahr, wenn dieser Klick die Antwort ist.</summary>
    public bool Click(object what)
    {
        ulong now = Time.GetTicksMsec();
        if (!Asks(what)) { (_what, _since) = (what, now); return false; }
        if (now - _since < Apart) return false;
        _what = null;
        return true;
    }

    public void Drop() => _what = null;
}
