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

    // ---- Stadt ----

    static readonly Color Unlit = new(0.72f, 0.76f, 0.86f);
    /// <summary>Nachbarn in Zeile und Spalte sehen immer verschieden aus.</summary>
    static int HouseType(int lot)
    {
        int column = lot % City.LotsPerSide, row = lot / City.LotsPerSide;
        return (column + row * 2 + row / 2) % 4;
    }
    /// <summary>Alle Stockwerke stehen. Bleibt auch bei Stromausfall so, dann wird es nur dunkel.</summary>
    static bool Finished(City city) => city.Steps == City.MaxSteps;
    static Vector2 LotOrigin(City city, int lot) => new((city.X + 1 + lot % City.LotsPerSide) * TileW, (city.Y + 1 + lot / City.LotsPerSide) * TileH);

    void DrawCityShadows(City city)
    {
        var o = new Vector2(city.X * TileW, city.Y * TileH);
        Pic(Finished(city) ? Atlas.CityGroundDone : Atlas.CityGround, o); // liegt flach und damit unter allen Schatten
        foreach (var s in Atlas.CitySocketShadow) Pic(s, o);
        for (int lot = 0; lot < City.LotCount; lot++)
            Pic(city.Floors(lot) is > 0 and var f ? Atlas.HouseShadow[HouseType(lot)][f - 1] : Atlas.LotShadow, LotOrigin(city, lot));
        for (int lot = 0; lot < City.LotCount; lot++)
            if (city.Floors(lot) == 0 && city.BuildingProgress(lot) is >= 0 and var p) Pic(Atlas.ScaffoldShadow[HouseType(lot)][ScaffoldStage(p)], LotOrigin(city, lot));
        if (Finished(city)) Pic(Atlas.CityDoneShadow, o);
        if (_daylight.Pool.A > 0)
            for (int lot = 0; lot < City.LotCount; lot++)
                if (city.LitFloors(lot) > 0) Pic(Atlas.LightPool, LotOrigin(city, lot) + new Vector2(TileW / 2, TileH), _daylight.Pool);
    }

    void DrawCity(City city)
    {
        var o = new Vector2(city.X * TileW, city.Y * TileH);
        void Socket(Dir side)
        {
            Pic(Atlas.CitySocket[(int)side], o);
            DrawLeads(city.X, city.Y, City.Cells, side, 2);
        }
        Socket(Dir.North); Socket(Dir.West); Socket(Dir.East);
        for (int lot = 0; lot < City.LotCount; lot++) DrawHouse(city, lot);
        Socket(Dir.South);
        if (Finished(city)) Pic(Atlas.CityDone, o, city.FullyLit ? Colors.White : Unlit); // Bäume, Hecken und Laternen am Rand
    }

    static int ScaffoldStage(float progress) => Math.Min(3, (int)(progress * 4));

    /// <summary>
    /// Baugerüst an jedem Haus, das gerade wächst: Bretter kommen von unten nach oben dazu. Mehr Gerüste heißen: Strom in Reserve. Kein Gerüst heißt:
    /// Es fehlt Strom oder die Stadt ist fertig.
    /// </summary>
    void DrawScaffold(City city, int lot, Vector2 o)
    {
        if (city.BuildingProgress(lot) is >= 0 and var p) Pic(Atlas.Scaffold[HouseType(lot)][city.Floors(lot)][ScaffoldStage(p)], o);
    }

    void DrawHouse(City city, int lot)
    {
        var o = LotOrigin(city, lot);
        int floors = city.Floors(lot), lit = city.LitFloors(lot);
        if (floors == 0) { Pic(Atlas.Lot, o); DrawScaffold(city, lot, o); return; }
        int type = HouseType(lot);
        Pic(Atlas.House[type][floors - 1], o, lit > 0 ? Colors.White : Unlit);
        if (lit > 0) DrawLight(type, floors, lit, o);
        DrawScaffold(city, lot, o); // vor den Fenstern, sonst leuchten sie durch die Bretter
    }

    void DrawLight(int type, int floors, int lit, Vector2 o)
    {
        // Reicht der Strom nicht für alle Stockwerke, leuchten nur die unteren. Ein Stockwerk ist 6 Bildpixel hoch.
        var light = Atlas.HouseLight[type][floors - 1];
        float cut = Math.Max(0, floors - lit) * 6;
        var src = light.Source;
        Pic(new Sprite(new Rect2(src.Position + new Vector2(0, cut), src.Size - new Vector2(0, cut)), light.Offset + new Vector2(0, cut * Atlas.Scale)), o, _daylight.Bright);
    }
}
