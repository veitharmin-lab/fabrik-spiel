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
    void DrawCable(int x, int y, Cable? c, float alpha)
    {
        float old = _alpha; _alpha = alpha;
        var o = new Vector2(x * TileW, y * TileH);
        int strength = c?.State switch
        {
            null or CableState.Dead => Dead,
            CableState.Idle => Idle,
            CableState.Strained => Strained,
            _ => 2,
        };
        Pic(Atlas.CableFootShadow, o);
        Pic(Atlas.CableFoot, o);
        var shake = strength == Strained && !Main.Paused ? new Vector2(Mathf.Sin(_time * 47 + x * 3), Mathf.Cos(_time * 53 + y * 5)) * 1.3f : Vector2.Zero;
        int links = 0;
        for (int d = 0; d < 4; d++)
        {
            if (!Sim.Links(x, y, (Dir)d)) continue;
            links++;
            int flow = c?.FlowTo((Dir)d) ?? 0;
            int s = strength <= Idle ? strength : flow == 0 ? Idle
                : strength == Strained && Math.Abs(flow) >= Sim.CableMaxKw - PowerRules.HouseKw ? Strained
                : 2 + Math.Clamp((int)(Math.Abs(flow) * 3L / Math.Max(1, Sim.CableMaxKw)), 0, 2);
            Pic(Atlas.CableShadow[s][d], o);
            // Alle Kabel nutzen dieselbe Bildnummer, dann läuft das Muster nahtlos über die Felder
            Pic(Atlas.Cable[s][d][s <= Idle ? 0 : flow > 0 ? _cableFrame : 8 + _cableFrame], s == Strained ? o + shake : o);
        }
        if (links >= 3) DrawJoint(o);
        if (links <= 1) // loses Ende: blanker Stecker
        {
            Pic(Atlas.CablePlugShadow, o);
            Pic(Atlas.CablePlug, o);
        }
        _alpha = old;
    }

    /// <summary>Abzweigklemme: Ein kleiner Stahlblock mit vier Schrauben hält die Leitungen zusammen.</summary>
    void DrawJoint(Vector2 o)
    {
        var at = o + JointCenter;
        void Px(float x, float y, float w, float h, Color c) => DrawRect(new Rect2(at + new Vector2(x, y) * Atlas.Scale, new Vector2(w, h) * Atlas.Scale), c with { A = c.A * _alpha });
        Px(-5, -4, 10, 8, JointDark);
        Px(-4, -3, 8, 5, JointSteel);
        Px(-4, -3, 8, 1, JointLight);
        Px(-3, -2, 1, 1, JointDark); Px(2, -2, 1, 1, JointDark);
        Px(-3, 0, 1, 1, JointDark); Px(2, 0, 1, 1, JointDark);
        Px(-1, -2, 2, 4, JointCopper);
    }
    static readonly Vector2 JointCenter = new(TileW / 2f, TileH / 2f);
    static readonly Color JointDark = new("1b1f25"), JointSteel = new("5d6a75"), JointLight = new("9aa6ad"), JointCopper = new("a66a47");

    int _cableFrame;
    void StepCables() => _cableFrame = (int)((Sim.Tick + Main.Alpha) / World.TicksPerSecond * 10 % 8);

    // ---- Stadt ----

    static readonly Color Unlit = new(0.72f, 0.76f, 0.86f);
    static int HouseType(int lot) => (lot * 7 + lot % City.LotsPerSide) % 4;
    static Vector2 LotOrigin(City city, int lot) => new((city.X + 1 + lot % City.LotsPerSide) * TileW, (city.Y + 1 + lot / City.LotsPerSide) * TileH);

    void DrawCityShadows(City city)
    {
        var o = new Vector2(city.X * TileW, city.Y * TileH);
        Pic(Atlas.CityGround, o); // liegt flach und damit unter allen Schatten
        foreach (var s in Atlas.CitySocketShadow) Pic(s, o);
        for (int lot = 0; lot < City.LotCount; lot++)
            Pic(city.Floors(lot) is > 0 and var f ? Atlas.HouseShadow[HouseType(lot)][f - 1] : Atlas.LotShadow, LotOrigin(city, lot));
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
    }

    /// <summary>
    /// Baugerüst am Haus, das gerade wächst: Bretter kommen von unten nach oben dazu. Kein Gerüst heißt:
    /// Es fehlt Strom oder die Stadt ist fertig. Platzhalter, bis es dafür Bilder gibt.
    /// </summary>
    void DrawScaffold(City city, int lot, Vector2 o)
    {
        if (lot != city.BuildingLot) return;
        int floor = city.Floors(lot); // dieses Stockwerk entsteht
        var next = Atlas.House[HouseType(lot)][floor];
        var size = next.Source.Size;
        void Px(float x, float y, float w, float h, Color c) => DrawRect(new Rect2(o + next.Offset + new Vector2(x, y) * Atlas.Scale, new Vector2(w, h) * Atlas.Scale), c with { A = c.A * _alpha });
        float left = 0, right = size.X - 2, bottom = size.Y - 1, height = size.Y - 3;
        foreach (float x in new[] { left, Mathf.Floor((left + right) / 2), right }) { Px(x, 2, 2, height, WoodDark); Px(x, 2, 1, height, Wood); }
        int boards = 1 + (int)(city.BuildingProgress * (height / 5 - 1));
        for (int i = 0; i < boards; i++) { float y = bottom - 4 - i * 5; Px(left, y, size.X, 1, Wood); Px(left, y + 1, size.X, 1, WoodDark); }
    }
    static readonly Color Wood = new("b08a55"), WoodDark = new("4a3a28");

    void DrawHouse(City city, int lot)
    {
        var o = LotOrigin(city, lot);
        int floors = city.Floors(lot), lit = city.LitFloors(lot);
        if (floors == 0) { Pic(Atlas.Lot, o); DrawScaffold(city, lot, o); return; }
        int type = HouseType(lot);
        Pic(Atlas.House[type][floors - 1], o, lit > 0 ? Colors.White : Unlit);
        DrawScaffold(city, lot, o);
        if (lit == 0) return;
        // Reicht der Strom nicht für alle Stockwerke, leuchten nur die unteren. Ein Stockwerk ist 6 Bildpixel hoch.
        var light = Atlas.HouseLight[type][floors - 1];
        float cut = Math.Max(0, floors - lit) * 6;
        var src = light.Source;
        Pic(new Sprite(new Rect2(src.Position + new Vector2(0, cut), src.Size - new Vector2(0, cut)), light.Offset + new Vector2(0, cut * Atlas.Scale)), o);
    }
}
