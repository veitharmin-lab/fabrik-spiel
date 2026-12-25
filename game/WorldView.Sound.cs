using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Einzelne Klänge genau zu dem Bild, das man sieht: Hacke, Schritte, Förderrad, Kohle, Flügel. Nur die nächsten klingen einzeln,
// der Rest steckt in den Schleifen von Soundscape.
public partial class WorldView
{
    const int Nearest = 3;

    sealed class Ear<T> where T : Entity { public required T Of; public int Step = -1, Count; public bool Poured; public double Next; public float Power; }
    readonly List<Ear<Miner>> _nearMines = new();
    readonly List<Ear<Turbine>> _nearRotors = new();
    double _nextNear;
    int _dig, _foot = -1;

    /// <summary>Was klein ist (Band, Kabel, Mast, Rohr) und was ein Gebäude ist. Wächst eins davon, hört man es.</summary>
    internal (int small, int big) PartCount => (Sim.Belts.Count + Sim.Cables.Count + Sim.Poles.Count + Sim.Pipes.Count + Sim.Mirrors.Count + Sim.Splitters.Count + Sim.Crossings.Count,
        Sim.Miners.Count + Sim.Plants.Count + Sim.Mills.Count + Sim.Labs.Count + Sim.Factories.Count + Sim.Turbines.Count + Sim.Batteries.Count + Sim.Modules.Count + Sim.Inverters.Count + Sim.SandStores.Count + Sim.SunTowers.Count
        + Sim.Pumps.Count + Sim.Tanks.Count + Sim.Burners.Count + Sim.Refiners.Count + Sim.Injectors.Count + Sim.FreightYards.Count + Sim.Towers.Count + (Sim.Station == null ? 0 : 1));

    /// <summary>Fährt der Zug gerade ein oder aus? 0 = steht oder ist weg.</summary>
    internal float TrainSpeed(FreightYard f)
    {
        if (!f.Away) return 0;
        float way = FreightArt.WayOf(f.Trip - 1), next = FreightArt.WayOf(f.Trip);
        return Mathf.Clamp(Mathf.Abs(next - way) * 60, 0, 1);
    }

    static Vector2 MiddleOf(Entity e) => new((e.X + e.Size / 2f) * TileW, (e.Y + e.Size / 2f) * TileH);

    /// <summary>Die nächsten ihrer Art behalten, neue dazunehmen. Wer bleibt, behält seinen Takt.</summary>
    static void Keep<T>(List<Ear<T>> near, IEnumerable<T> all, Func<T, bool> on, Soundscape ear) where T : Entity
    {
        var best = new List<(float power, T of)>();
        foreach (var e in all)
        {
            float p = on(e) ? ear.Reach(e.X + e.Size / 2.0, e.Y + e.Size / 2.0) : 0;
            if (p < 0.02f || best.Count == Nearest && p <= best[^1].power) continue;
            int i = best.FindIndex(b => b.power < p);
            best.Insert(i < 0 ? best.Count : i, (p, e));
            if (best.Count > Nearest) best.RemoveAt(Nearest);
        }
        near.RemoveAll(n => !best.Exists(b => b.of == n.Of));
        foreach (var (power, of) in best)
        {
            if (near.Find(n => n.Of == of) is not { } known) near.Add(known = new Ear<T> { Of = of });
            known.Power = power;
        }
    }

    /// <summary>Einmal je Bild, solange die Welt läuft.</summary>
    internal void StepSound(Soundscape ear)
    {
        if (_time >= _nextNear)
        {
            _nextNear = _time + 0.25;
            Keep(_nearMines, Sim.Miners, m => m.Working, ear);
            Keep(_nearRotors, Sim.Turbines, Connected, ear);
        }
        StepFigure(ear);
        foreach (var n in _nearMines) StepMine(n);
        foreach (var n in _nearRotors) StepRotor(n);
    }

    void StepFigure(Soundscape ear)
    {
        var p = Sim.Player; var at = PositionOf(p);
        float gain = Soundscape.Db(ear.Reach(at.X / TileW, at.Y / TileH));
        // Die Hacke trifft auf dem zweiten der vier Bilder, jeder zweite Schlag ist kräftiger
        int swing = p.Mining ? (int)(_time * 10) : 0;
        if (p.Mining && swing / 4 != _dig / 4 && swing % 4 >= 1) { _dig = swing; Sounds.PlayAt(this, swing / 4 % 2 == 0 ? "hacke_leicht" : "hacke_fest", at, gain); }
        // Zwei Schritte je Durchlauf der sechs Bilder
        int foot = _walk > 0 ? (int)(_walk * 1.1) / 3 : -1;
        if (foot >= 0 && foot != _foot) Sounds.PlayAt(this, "schritt", at, gain + (foot % 2 == 0 ? 0 : -1.5f));
        _foot = foot;
    }

    void StepMine(Ear<Miner> n)
    {
        var m = n.Of;
        if (!m.Working) return;
        float progress = SmoothProgress(m, Sim.MinerStep(m)), gain = Soundscape.Db(n.Power);
        // Das Rad hat sechs Bilder und dreht sich zweimal je Stück: eine Raste je halbe Drehung, bei schnellen Minen weniger
        int step = (int)(progress * 12) / 3;
        if (step != n.Step && _time >= n.Next)
        {
            if (n.Step >= 0) { Sounds.PlayAt(this, "mine_rad", MiddleOf(m), gain, take: n.Count++ % 8); n.Next = _time + 0.24; }
            n.Step = step;
        }
        bool pours = progress > 0.6f; // ab hier rutscht die Ladung
        if (pours && !n.Poured) Sounds.PlayAt(this, "mine_kohle", MiddleOf(m) + new Vector2(m.Dir.Dx(), m.Dir.Dy()) * TileW, gain - 2);
        n.Poured = pours;
    }

    /// <summary>Der Flügel ist am lautesten, wenn er unten am Turm vorbeizieht. Der Klang fängt so viel früher an, wie er zum Anschwellen braucht.</summary>
    void StepRotor(Ear<Turbine> n)
    {
        const float peak = 0.55f, below = 42; // Sekunden bis zum lautesten Punkt; Winkel, bei dem ein Flügel nach unten zeigt (Bild 3 und 4 des Rotors)
        float speed = 1.1f * _wind; // Grad je Sekunde
        if (speed < 8) return; // Flaute: Er dreht sich kaum
        float pitch = Mathf.Clamp(0.86f + 0.24f * _wind / 100, 0.8f, 1.1f);
        int step = Mathf.FloorToInt((Shapes.Hash(n.Of.X, n.Of.Y) % 120 + _rotorWay - below + speed * peak / pitch) / 120);
        if (step == n.Step || _time < n.Next) return;
        if (n.Step != -1) { Sounds.PlayAt(this, "fluegel", MiddleOf(n.Of) - new Vector2(0, TileH), Soundscape.Db(n.Power * (n.Of.Size > 2 ? 1.3f : 0.8f)) - 6 * (1 - Mathf.Clamp(_wind / 60, 0, 1)), pitch); n.Next = _time + 60 / speed; }
        n.Step = step;
    }
}
