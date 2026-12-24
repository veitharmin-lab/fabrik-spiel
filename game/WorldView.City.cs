using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Ein stehendes Stück Stadt: Haus, Umspannhaus, Schmuck oder Auto. Bilder sind schon aufgelöst.</summary>
public sealed class CityPart
{
    public required City City;
    public int Lot = -1;          // Nummer des Baufelds
    public Dir? Socket;           // Umspannhaus, offen zu dieser Seite
    public required int X, Y;     // Kartenfeld
    public int W = 1, H = 1;
    public float Dy;              // Autos stehen etwas versetzt auf der Straße
    public required float Front;  // vordere Kante in Feldern
    /// <summary>Baufelder: Index 0 ist der leere Platz, dann eine Stufe je Eintrag. Alles andere hat nur Index 0.</summary>
    public required Sprite[] Body;
    public required Sprite?[] Shadow;
    public Sprite[] Light = [];
    /// <summary>Gewöhnliche Häuser haben ein Lichtbild für alle Stockwerke, davon zeigt man den unteren Teil. Andere haben eins je Stufe.</summary>
    public bool OneLight;
    public Sprite[][] Scaffold = [];
    public Vector2 Origin => new(X * WorldView.TileW, (Y + Dy) * WorldView.TileH);

    public static IEnumerable<CityPart> Of(World w, City c)
    {
        var l = c.Layout;
        var look = CityLook.Of(w.BiomeId);
        for (int i = 0; i < l.Lots.Count; i++) yield return House(c, i, look);
        foreach (var s in l.Sockets)
            yield return Single(c, "umspann_" + LandStyle.Letter(s.Dir), s.X, s.Y, 0.9f, s.Dir);
        foreach (var d in l.Decor)
        {
            string name = look.Decor(d.Kind, LandStyle.Hash(c.X + d.X, c.Y + d.Y));
            var part = Single(c, name, d.X, d.Y, 0.6f);
            if (Atlas.Find(name + "_licht") is { } light) part.Light = [light];
            yield return part;
        }
        for (int y = 0; y < l.Height; y++)
            for (int x = 0; x < l.Width; x++)
                if (l.Ground[y * l.Width + x] == CityGround.Street && CityGrounds.StreetShape(w, c, c.X + x, c.Y + y) == 5 && LandStyle.Hash(c.X + x + 7, c.Y + y) is var r && r % 8 == 0)
                {
                    var car = Single(c, look.Cars[(r >> 4) % look.Cars.Length], x, y, 0.5f);
                    car.Dy = (r >> 8) % 2 == 0 ? 0.2f : -0.12f;
                    yield return car;
                }
    }

    static CityPart Single(City c, string name, int x, int y, float front, Dir? socket = null) => new()
    {
        City = c, X = c.X + x, Y = c.Y + y, Front = c.Y + y + front, Socket = socket, Body = [Atlas.Named(name)], Shadow = [Atlas.Find(name + "_schatten")],
    };

    static CityPart House(City c, int lot, CityLook look)
    {
        var l = c.Layout.Lots[lot];
        bool house = l.Kind == "haus";
        string kind = look.HasBuilding(l.Kind) ? l.Kind : l.Kind + (l.W > l.H ? "_quer" : "_hoch");
        var pictures = look.Building(kind);
        string pic = pictures[l.Variant % pictures.Length];
        // Gewöhnliche Häuser haben ein Gerüst je Variante, alle anderen eins je Bauart
        string scaffold = Atlas.Find($"geruest_{kind}_1_0") != null ? kind : pic[(pic.LastIndexOf('_') + 1)..];
        string empty = house ? "grundstueck" : $"bauplatz_{l.W}x{l.H}";
        string[] names = [empty, .. Enumerable.Range(1, City.MaxFloors).Select(f => $"{pic}_{f}")];
        return new CityPart
        {
            City = c, Lot = lot, X = c.X + l.X, Y = c.Y + l.Y, W = l.W, H = l.H, Front = c.Y + l.Y + (house ? 0.85f : l.H - 0.1f),
            Body = names.Select(Atlas.Named).ToArray(), Shadow = names.Select(n => Atlas.Find(n + "_schatten")).ToArray(), OneLight = house,
            Light = Enumerable.Range(1, City.MaxFloors).Select(f => Atlas.Named(house ? $"{pic}_{f}_licht" : $"{pic}_licht_{f}")).ToArray(),
            Scaffold = Enumerable.Range(1, City.MaxFloors).Select(f => Enumerable.Range(0, 4).Select(s => Atlas.Named($"geruest_{scaffold}_{f}_{s}")).ToArray()).ToArray(),
        };
    }
}

/// <summary>Straßen, Plätze, Höfe und Gärten. Ändern sich nie und gehören deshalb zu den Bodenstücken.</summary>
public static class CityGrounds
{
    static readonly Dir[] Sides = [Dir.East, Dir.South, Dir.West, Dir.North];

    static bool IsStreet(City c, int x, int y) => c.Layout.GroundAt(x, y) == CityGround.Street;

    /// <summary>Summe der Seiten, an denen es weitergeht: Osten 1, Süden 2, Westen 4, Norden 8. Wege der Karte zählen mit.</summary>
    public static int StreetShape(World w, City c, int x, int y)
    {
        int shape = 0;
        foreach (var d in Sides) if (IsStreet(c, x + d.Dx(), y + d.Dy()) || LeadsOut(w, c, x, y, d)) shape |= 1 << (int)d;
        return shape;
    }

    static bool LeadsOut(World w, City c, int x, int y, Dir d) =>
        !c.Layout.Occupies(x + d.Dx(), y + d.Dy()) && w.TerrainAt(x + d.Dx(), y + d.Dy()) is Terrain.Road or Terrain.Bridge && w.InBounds(x + d.Dx(), y + d.Dy());

    /// <summary>Hier geht ein Weg der Karte in eine Stadtstraße über.</summary>
    public static bool MeetsRoad(World w, City c, int x, int y)
    {
        if (IsStreet(c, x, y)) foreach (var d in Sides) if (LeadsOut(w, c, x, y, d)) return true;
        return false;
    }

    /// <summary>Fester Boden auf diesem Feld als Anfang des Bildnamens, null = das Gelände bleibt sichtbar.</summary>
    static string? Paving(CityLook look, City c, int x, int y)
    {
        var l = c.Layout;
        if (!l.Occupies(x, y)) return null;
        switch (l.GroundAt(x, y))
        {
            case CityGround.Street: return "strasse";
            case CityGround.Square: return "platz";
            case CityGround.Yard: return "hof";
            case CityGround.Garden: return null;
        }
        foreach (var s in l.Sockets) if (s.X == x - l.X && s.Y == y - l.Y) return "hof";
        return look.UnderLots(l.Type);
    }

    public static void Draw(CanvasItem on, World w, City c, int x, int y, Vector2 o)
    {
        foreach (var s in Pictures(w, c, x, y)) Atlas.Draw(on, s, o, Colors.White);
    }

    /// <summary>Alle Bilder für den Boden dieses Felds, von unten nach oben.</summary>
    public static List<Sprite> Pictures(World w, City c, int x, int y)
    {
        var all = new List<Sprite>();
        void Pic(string name) { if (Atlas.Find(name) is { } s) all.Add(s); }
        var look = CityLook.Of(w.BiomeId);
        if (c.Layout.GroundAt(x, y) == CityGround.Garden)
        {
            string garden = $"{look.Ground("garten")}_{LandStyle.Hash(x, y) % 6}";
            Pic(garden + "_schatten"); Pic(garden);
            return all;
        }
        if (Paving(look, c, x, y) is not { } paving) return all;
        if (paving == "strasse") { Pic($"{look.Ground("strasse")}_{StreetShape(w, c, x, y)}"); return all; }
        Pic($"{look.Ground(paving)}_{LandStyle.Hash(x, y) % 3}");
        foreach (var d in Sides) if (Paving(look, c, x + d.Dx(), y + d.Dy()) == null) Pic($"{look.Ground("bordstein")}_{LandStyle.Letter(d)}");
        return all;
    }
}

public partial class WorldView
{
    CityPart[][] _cityParts = [];
    internal CityPart[][] CityParts => _cityParts;

    void StandCities(int x0, int y0, int x1, int y1)
    {
        foreach (var parts in _cityParts)
        {
            var l = parts[0].City.Layout;
            if (l.X > x1 || l.Y > y1 || l.X + l.Width < x0 || l.Y + l.Height < y0) continue;
            foreach (var p in parts)
                if (p.X <= x1 && p.Y <= y1 && p.X + p.W >= x0 && p.Y + p.H >= y0) _standing.Add(new(p.Front, null, -1, p.Origin, p));
        }
    }

    static int StageOf(CityPart p) => p.Lot < 0 ? 0 : p.City.Floors(p.Lot);

    void DrawPartShadow(CityPart p) { if (p.Shadow[StageOf(p)] is { } s) Pic(s, p.Origin); }

    /// <summary>Lichtschein vor hellen Häusern und unter Laternen, nur im Dunkeln.</summary>
    void DrawPartPool(CityPart p)
    {
        bool lit = p.Lot >= 0 ? p.City.LitFloors(p.Lot) > 0 : p.Light.Length > 0 && p.City.SuppliedKw > 0;
        if (lit) Pic(p.W > 1 ? Atlas.LightPoolWide : Atlas.LightPool, p.Origin + new Vector2(p.W * TileW / 2, (p.Lot >= 0 ? p.H + 0.05f : 0.55f) * TileH), _daylight.Pool);
    }

    void DrawPart(CityPart p)
    {
        var o = p.Origin;
        int stage = StageOf(p), lit = p.Lot >= 0 ? p.City.LitFloors(p.Lot) : 0;
        bool house = p.Lot >= 0 && stage > 0;
        Pic(p.Body[stage], o, house && lit == 0 ? CityLook.Of(Sim.BiomeId).Unlit : Colors.White);
        if (p.Socket is { } side && Sim.Wired(p.X, p.Y, side)) Pic(Atlas.Lead[(int)side], o);
        if (p.Lot < 0) { if (p.Light.Length > 0 && p.City.SuppliedKw > 0 && _daylight.Pool.A > 0) Pic(p.Light[0], o, _daylight.Bright); return; }
        if (p.OneLight) { if (lit > 0) DrawLight(p.Light[stage - 1], stage - lit, o); }
        else for (int i = 0; i < lit; i++) Pic(p.Light[i], o, _daylight.Bright);
        // Baugerüst vor den Fenstern: Bretter kommen von unten nach oben dazu. Mehr Gerüste heißen: Strom in Reserve
        if (p.City.BuildingProgress(p.Lot) is >= 0 and var done) Pic(p.Scaffold[stage][Math.Min(3, (int)(done * 4))], o);
    }

    /// <summary>Reicht der Strom nicht für alle Stockwerke, leuchten nur die unteren. Ein Stockwerk ist 6 Bildpixel hoch.</summary>
    void DrawLight(in Sprite light, int dark, Vector2 o)
    {
        Pic(LowerFloors(light, dark), o, _daylight.Bright);
    }

    internal static Sprite LowerFloors(in Sprite light, int dark)
    {
        float cut = dark * 6;
        var src = light.Source;
        return new(new Rect2(src.Position + new Vector2(0, cut), src.Size - new Vector2(0, cut)), light.Offset + new Vector2(0, cut * Atlas.Scale));
    }
}
