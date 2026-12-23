using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kabel und Stadt. Ob etwas läuft, zeigen Bewegung, Dicke und Farbe des Materials, keine Symbole.
public partial class WorldView
{
    const int Dead = 0, Idle = 1, Strained = 5;

    /// <summary>
    /// Tot: grau, dünn und schlaff. Unter Spannung ohne Abnehmer: mattes Kupfer, still.
    /// Läuft: helle Abschnitte wandern in Stromrichtung, mehr Strom macht sie länger und das Kabel dicker.
    /// An der Grenze: rötlich, straff gespannt, und es zittert.
    /// Jede Seite zeigt ihren eigenen Strom: Wo Leitungen zusammenlaufen, kommen dünne an und eine dicke geht weg.
    /// </summary>
    const double FlickerFrom = 5; // Prozent Verlust

    void DrawCable(int x, int y, Cable? c, float alpha)
    {
        float old = _alpha; _alpha = alpha;
        // Viel Verlust sieht man: Die ganze Leitung flimmert leicht
        float glow = c is { State: CableState.Flowing or CableState.Strained } && c.Line.LossPercent >= FlickerFrom && !Main.Paused
            ? 1 + 0.16f * Mathf.Min(1, (float)c.Line.LossPercent / 25) * Mathf.Sin(_time * 31 + (x + y) * 1.7f) * Mathf.Sin(_time * 7.3f + x * 0.6f) : 1;
        var light = new Color(glow, glow, glow);
        var o = new Vector2(x * TileW, y * TileH);
        Pic(Atlas.CableFootShadow, o);
        Pic(Atlas.CableFoot, o);
        var shake = c?.State == CableState.Strained && !Main.Paused ? new Vector2(Mathf.Sin(_time * 47 + x * 3), Mathf.Cos(_time * 53 + y * 5)) * 1.3f : Vector2.Zero;
        int links = 0;
        for (int d = 0; d < 4; d++)
        {
            if (!Sim.Links(x, y, (Dir)d)) continue;
            links++;
            int flow = c?.FlowTo((Dir)d) ?? 0;
            int s = StrengthOf(c, flow);
            Pic(Atlas.CableShadow[s][d], o);
            // Alle Kabel nutzen dieselbe Bildnummer, dann läuft das Muster nahtlos über die Felder
            Pic(Atlas.Cable[s][d][s <= Idle ? 0 : flow > 0 ? _cableFrame : 8 + _cableFrame], s == Strained ? o + shake : o, light);
        }
        if (links >= 3) // Abzweigklemme hält die Leitungen zusammen
        {
            Pic(Atlas.CableJointShadow, o);
            Pic(Atlas.CableJoint, o);
        }
        if (links <= 1) // loses Ende: blanker Stecker
        {
            Pic(Atlas.CablePlugShadow, o);
            Pic(Atlas.CablePlug, o);
        }
        _alpha = old;
    }

    /// <summary>Aussehen eines Kabelarms mit diesem Strom.</summary>
    int StrengthOf(Cable? c, int flow) => c?.State switch
    {
        null or CableState.Dead => Dead,
        CableState.Idle => Idle,
        _ when flow == 0 => Idle,
        CableState.Strained when Math.Abs(flow) >= Sim.CableMaxKw - PowerRules.HouseKw => Strained,
        _ => 2 + Math.Clamp((int)(Math.Abs(flow) * 3L / Math.Max(1, Sim.CableMaxKw)), 0, 2),
    };

    int _cableFrame;
    void StepCables() => _cableFrame = (int)((Sim.Tick + Main.Alpha) / World.TicksPerSecond * 10 % 8);
}
