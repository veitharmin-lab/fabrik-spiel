using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kabel und Stadt. Ob etwas läuft, zeigen Bewegung, Dicke und Farbe des Materials, keine Symbole.
public partial class WorldView
{
    const int Dead = 0, Idle = 1, Strained = 5;

    const double FlickerFrom = 5; // Prozent Verlust

    /// <summary>Alle Kabel haben den Typ, auf den sie ausgebaut sind: Kupfer, Gold, Rot.</summary>
    Atlas.CableArt CableLook => Atlas.CableArt.Of[Looks.Cable(Sim)];

    /// <summary>Kabel liegen auf Böcken über den Bändern und ihrer Ware. Nur unter Solarmodulen und Spiegeln laufen sie unten durch.</summary>
    void DrawCables(int x0, int y0, int x1, int y1, bool under)
    {
        for (int pass = 0; pass < 2; pass++) // erst alle Schatten, sonst fallen sie auf das Kabel im Feld daneben
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var on = Sim.At(x, y);
                    if ((on is SunModule or Mirror) != under) continue;
                    if (Sim.CableAt(x, y) is not { } cable) { if (pass == 1 && on is Pole) DrawPoleArms(x, y); }
                    else if (pass == 0) DrawCableShadow(x, y, cable);
                    else DrawCable(x, y, cable);
                }
    }

    /// <summary>
    /// Tot: grau und matt. Unter Spannung ohne Abnehmer: farbig, still. Läuft: ein bis drei helle Impulse je Feld wandern in
    /// Stromrichtung, mehr Strom macht mehr daraus. An der Grenze glüht das Kabel, und es zittert.
    /// Jede Seite zeigt ihren eigenen Strom: Wo Leitungen zusammenlaufen, kommen schwache an und eine starke geht weg.
    /// </summary>
    /// <summary>Durchscheinend, wo es sonst verdeckt wäre: unter Modulen, unter dem Deck einer Brücke, beim Platzieren.</summary>
    void DrawCable(int x, int y, Cable? c, float alpha) { float old = _alpha; _alpha = alpha; DrawCableShadow(x, y, c); DrawCable(x, y, c); _alpha = old; }

    /// <summary>Über einem Band steht statt des Bocks ein Bügel mit den Beinen links und rechts davon: 0 für ein Band nach Ost oder West, 1 für Nord oder Süd.</summary>
    int? PortalOver(int x, int y) => Sim.At(x, y) is { } on && World.IsBelting(on.Kind) ? (int)on.Dir % 2 : null;
    int LinksAt(int x, int y) { int n = 0; for (int d = 0; d < 4; d++) if (Sim.Links(x, y, (Dir)d)) n++; return n; }

    void DrawCableShadow(int x, int y, Cable? c)
    {
        var art = CableLook; var o = new Vector2(x * TileW, y * TileH);
        Pic(PortalOver(x, y) is { } w ? art.PortalShadow[w] : art.FootShadow, o);
        for (int d = 0; d < 4; d++) if (Sim.Links(x, y, (Dir)d)) Pic(art.ArmShadow[StrengthOf(c, c?.FlowTo((Dir)d) ?? 0)][d], o);
        int links = LinksAt(x, y);
        if (links >= 3) Pic(art.JointShadow, o); else if (links <= 1) Pic(art.PlugShadow, o);
    }

    void DrawCable(int x, int y, Cable? c)
    {
        var art = CableLook; var o = new Vector2(x * TileW, y * TileH);
        Pic(PortalOver(x, y) is { } v ? art.Portal[v] : art.Foot, o);
        foreach (var side in BackToFront) if (Sim.Links(x, y, side)) DrawArm(x, y, c, side);
        int links = LinksAt(x, y);
        if (links >= 3) Pic(art.Joint, o); // Abzweigklemme hält die Leitungen zusammen
        else if (links <= 1) Pic(art.Plug, o); // loses Ende: blanker Stecker
    }

    static readonly Dir[] BackToFront = [Dir.North, Dir.West, Dir.East, Dir.South];

    /// <summary>
    /// Windräder, Speicher, Umspannwerke und Ölkraftwerke haben ihre Leitung unten am Rand der Platte, das Kabel kommt weiter oben an.
    /// Ein kurzes senkrechtes Stück in der Farbe des Kabels verbindet beide. x, y ist das Randfeld des Bauwerks.
    /// </summary>
    void DrawDrop(int x, int y, Dir side)
    {
        int type = Looks.Cable(Sim), wide = 2 + type;
        var c = Sim.CableAt(x + side.Dx(), y + side.Dy());
        var colors = DropColors[type][c is null or { State: CableState.Dead } ? 1 : 0];
        int left = side switch { Dir.East => 32 - wide / 2, Dir.West => -(wide + 1) / 2, _ => type == 2 ? 14 : 15 };
        var (top, bottom) = side switch { Dir.North => (-10, -3), Dir.South => (15, 23), _ => (2, 10) };
        var at = new Vector2(x * TileW, y * TileH);
        void Bar(int from, int width, Color color) => DrawRect(new Rect2(at + new Vector2(from, top) * 2, new Vector2(width, bottom - top) * 2), color);
        Bar(left - 1, wide + 2, colors[0]); Bar(left, wide, colors[1]); Bar(left, 1, colors[2]);
    }
    /// <summary>[Typ][unter Spannung, tot][Kante, Fläche, Glanz], wie in tools/bilder/werk/kabel.js.</summary>
    static readonly Color[][][] DropColors =
    [
        [[new("10191c"), new("be602f"), new("f8b551")], [new("10191c"), new("4f423d"), new("6b564c")]],
        [[new("10191c"), new("d7ad35"), new("fff797")], [new("10191c"), new("58533f"), new("746d50")]],
        [[new("10191c"), new("ae454c"), new("ff9982")], [new("10191c"), new("524148"), new("6d545a")]],
    ];

    /// <summary>Kabel von der Feldmitte bis zu einem Rand.</summary>
    void DrawArm(int x, int y, Cable? c, Dir side)
    {
        int flow = c?.FlowTo(side) ?? 0, s = StrengthOf(c, flow);
        // Viel Verlust sieht man: Die ganze Leitung flimmert leicht
        float glow = c is { State: CableState.Flowing or CableState.Strained } && c.Line.LossPercent >= FlickerFrom && !Main.Paused
            ? 1 + 0.16f * Mathf.Min(1, (float)c.Line.LossPercent / 25) * Mathf.Sin(_time * 31 + (x + y) * 1.7f) * Mathf.Sin(_time * 7.3f + x * 0.6f) : 1;
        var shake = s == Strained && !Main.Paused ? new Vector2(Mathf.Sin(_time * 47 + x * 3), Mathf.Cos(_time * 53 + y * 5)) * 1.3f : Vector2.Zero;
        // Alle Kabel nutzen dieselbe Bildnummer, dann laufen die Impulse nahtlos über die Felder
        Pic(CableLook.Arm[s][(int)side][s <= Idle ? 0 : flow > 0 ? _cableFrame : 8 + _cableFrame], new Vector2(x * TileW, y * TileH) + shake, new Color(glow, glow, glow));
    }

    /// <summary>Ein Kabel, das von Süden an ein Gebäude stößt, liegt vor dessen Wand.</summary>
    void DrawArmsBefore(int x, int y, int width)
    {
        for (int i = 0; i < width; i++)
            if (Sim.CableAt(x + i, y) is { } c && Sim.Links(x + i, y, Dir.North)) DrawArm(x + i, y, c, Dir.North);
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
