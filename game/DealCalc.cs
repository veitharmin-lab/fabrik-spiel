using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Lässt DealTwin neben dem Spiel her rechnen, solange das Vertragsfenster offen ist, und hält das letzte Ergebnis bereit.
/// Gerechnet wird neu, wenn sich am Vertrag etwas ändert, sonst höchstens alle 30 Spielsekunden, und nie öfter als ein Fünftel der Zeit.
/// </summary>
public sealed class DealCalc
{
    const int Fresh = 30 * World.TicksPerSecond;
    /// <summary>Worum es beim letzten Mal ging. Ist es etwas anderes, darf das Ergebnis nicht stehen bleiben.</summary>
    readonly record struct Ask(World World, int City, TwinCase Case, int Kw);
    /// <summary>Was sich unterwegs ändern darf. Dann wird neu gerechnet, sobald es wieder an der Reihe ist: Bei zu wenig Kohle flackert ein Vertrag alle paar Sekunden.</summary>
    readonly record struct Look(int Price, DealStand Stand);

    Ask _asked, _failed;
    Look _looked;
    long _tick;
    Task<TwinResult?>? _running;
    CancellationTokenSource _stop = new();
    readonly Stopwatch _since = new(); // seit das letzte Ergebnis da ist
    double _took;

    /// <summary>Null, solange noch nichts fertig ist oder es nichts zu vergleichen gibt.</summary>
    public TwinResult? Result { get; private set; }
    public bool Busy => _running != null;
    /// <summary>Zählt hoch, sobald es etwas Neues zu zeigen gibt.</summary>
    public int Version { get; private set; }

    /// <summary>Jedes Bild aufrufen. Ohne Fall gibt es nichts zu rechnen.</summary>
    public void Want(World w, int city, TwinCase? kind)
    {
        if (kind is not { } k) { Drop(); return; }
        var c = w.Cities[city]; var (kw, price) = k == TwinCase.Runs ? (c.Contract!.Kw, c.Contract.Price) : (c.Offer!.Value.Kw, c.Offer.Value.Price);
        var stand = w.StandOf(c);
        // Schonfrist und Ausfall gehen ineinander über, das rechnet DealTwin schon mit. Nur ob überhaupt etwas fehlt, ändert das Bild
        var ask = new Ask(w, city, k, kw);
        var look = new Look(price, stand is DealStand.Fails ? DealStand.Slips : stand is DealStand.Recovers ? DealStand.Runs : stand);
        if (_running is { IsCompleted: true } done)
        {
            _running = null;
            if (done.IsFaulted)
            {
                if (_failed != _asked) GD.PushWarning($"Vergleich mit und ohne Vertrag: {done.Exception!.InnerException}"); // einmal reicht
                (_failed, _took) = (_asked, Math.Max(_took, 1));
            }
            if (done.IsCompletedSuccessfully && ask == _asked) { Result = done.Result; Version++; }
            _since.Restart();
        }
        if (ask != _asked) { Stop(); (Result, _asked) = (null, ask); Version++; }
        else if (_running != null || Result != null && look == _looked && w.Tick - _tick < Fresh || _since.IsRunning && _since.Elapsed.TotalSeconds < Math.Max(Result == null ? 1 : 0, 4 * _took)) return;
        (_tick, _looked) = (w.Tick, look);
        string copy = DealTwin.Copy(w); var stop = _stop.Token;
        _running = Task.Run(() => { var clock = Stopwatch.StartNew(); var r = DealTwin.Run(copy, city, k, stop: stop); _took = clock.Elapsed.TotalSeconds; return r; }, stop);
        Version++;
    }

    void Stop() { _stop.Cancel(); _stop = new(); _running = null; _since.Reset(); }
    /// <summary>Alles vergessen, auch was gerade läuft.</summary>
    public void Drop() { if (_running == null && Result == null && _asked == default) return; Stop(); Result = null; _asked = default; Version++; }
}
