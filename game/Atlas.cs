using System;
using System.Collections.Generic;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Einzelbild im Atlas. Offset zählt in Spieleinheiten ab der linken oberen Ecke von Feld oder Gebäude, bei Figuren und Bäumen ab dem Fußpunkt.</summary>
public readonly record struct Sprite(Rect2 Source, Vector2 Offset);

/// <summary>
/// Alle Bilder des Pixel-Stils, einmal nach Namen aufgelöst. Namen, Reihenfolge und Regeln stehen in pixel/pixelstil.md.
/// </summary>
public static class Atlas
{
    public const float Scale = 2; // ein Bildpixel = 2 x 2 Einheiten
    const string Folder = "res://game/pixel/";

    public static readonly Texture2D Texture = LoadTexture();
    static readonly Dictionary<string, Sprite> All = LoadIndex();

    /// <summary>Material für jeden Knoten, der den Atlas zeichnet. Hält die Pixel bei jeder Zoomstufe gleich groß.</summary>
    public static ShaderMaterial PixelMaterial() => new() { Shader = GD.Load<Shader>(Folder + "pixel.gdshader") };
    public static Shader GroundShader() => GD.Load<Shader>(Folder + "gelaende.gdshader");
    /// <summary>Muster für den Bodenshader.</summary>
    public static Texture2D Noise() => ImageTexture.CreateFromImage(ReadImage("rauschen.png"));
    public static Sprite Named(string name) => All[name];
    public static Sprite? Find(string name) => All.TryGetValue(name, out var s) ? s : null;

    static readonly string[] Side = { "E", "S", "W", "N" };
    static readonly Dir[] Dirs = { Dir.East, Dir.South, Dir.West, Dir.North };

    static T[] Many<T>(int n, Func<int, T> make) { var a = new T[n]; for (int i = 0; i < n; i++) a[i] = make(i); return a; }
    /// <summary>Ein Eintrag je Richtung, Index ist (int)Dir.</summary>
    static T[] PerDir<T>(Func<string, T> make)
    {
        var a = new T[4];
        for (int i = 0; i < 4; i++) a[(int)Dirs[i]] = make(Side[i]);
        return a;
    }
    static Sprite[] Frames(string name, int n) => Many(n, i => All[$"{name}_{i}"]);

    // Band: [Richtung][offene Seiten: 1 = links, 2 = rechts][Bild]
    public static readonly Sprite[][][] Belt = PerDir(d => new[] { Frames($"band_{d}", 8), Frames($"band_{d}_offen_l", 8), Frames($"band_{d}_offen_r", 8), Frames($"band_{d}_offen_lr", 8) });
    /// <summary>[Eintrittsseite][Richtung][Bild], nur für echte Kurven gefüllt.</summary>
    public static readonly Sprite[][][] Curve = PerDir(from => PerDir(to => All.ContainsKey($"band_{from}_nach_{to}_0") ? Frames($"band_{from}_nach_{to}", 8) : Array.Empty<Sprite>()));
    public static readonly Sprite[] BeltStart = PerDir(d => All[$"band_anfang_{d}"]), BeltEnd = PerDir(d => All[$"band_ende_{d}"]);
    public static readonly Sprite Coal = All["kohle_3"], CoalShadow = All["kohle_3_schatten"];

    public static readonly Sprite[][] Mine = PerDir(d => Frames($"mine_{d}", 6));
    public static readonly Sprite[] MineShadow = PerDir(d => All[$"mine_{d}_schatten"]);

    public static readonly Sprite[] Plant = PerDir(d => All[$"kraftwerk_{d}"]), PlantShadow = PerDir(d => All[$"kraftwerk_{d}_schatten"]);
    public static readonly Sprite[][] PlantStock = PerDir(d => Many(4, i => All[$"kraftwerk_{d}_vorrat_{i + 1}"]));
    public static readonly Sprite[][] PlantGlow = PerDir(d => Many(3, i => All[$"kraftwerk_{d}_glut_{i + 1}"]));
    public static readonly Sprite[] Plant2 = PerDir(d => All[$"kraftwerk2_{d}"]), Plant2Shadow = PerDir(d => All[$"kraftwerk2_{d}_schatten"]);
    static Sprite[][] Plant2Layer(string name, int n) => PerDir(d => Many(n, i => All[$"kraftwerk2_{d}_{name}_{i + 1}"]));
    public static readonly Sprite[][] Plant2Coal = Plant2Layer("kohle", 4), Plant2Dust = Plant2Layer("staub", 4), Plant2Glow = Plant2Layer("glut", 3), Plant2Burner = Plant2Layer("brenner", 3);
    public static readonly Sprite[][] Mill = PerDir(d => Frames($"kohlemuehle_{d}", 6)), MillStock = PerDir(d => Many(3, i => All[$"kohlemuehle_{d}_vorrat_{i + 1}"]));
    public static readonly Sprite[] MillShadow = PerDir(d => All[$"kohlemuehle_{d}_schatten"]);
    public static readonly Sprite Dust = All["kohlenstaub_3"], DustShadow = All["kohlenstaub_3_schatten"];
    public static readonly Sprite LightPool = All["lichtschein_klein"];
    public static readonly Sprite[] Smoke = Frames("rauch", 6);
    public static readonly Sprite[] Lead = PerDir(d => All[$"anschluss_{d}"]);

    // Kabel: Stärke 0 = tot, 1 = unter Spannung, 2 bis 4 = wenig bis viel, 5 = an der Grenze
    static readonly string[] Strength = { "tot", "spannung", "wenig", "mittel", "viel", "grenze" };
    /// <summary>[Stärke][Seite][Bild], bei fließendem Strom 0 bis 7 hinaus und 8 bis 15 herein.</summary>
    public static readonly Sprite[][][] Cable = Many(6, s => PerDir(d => s < 2
        ? new[] { All[$"kabel_{Strength[s]}_{d}"] }
        : Many(16, i => All[$"kabel_{Strength[s]}_{d}_{(i < 8 ? "raus" : "rein")}_{i % 8}"])));
    public static readonly Sprite[][] CableShadow = Many(6, s => PerDir(d => All[$"kabel_{Strength[s]}_{d}_schatten"]));
    public static readonly Sprite CableFoot = All["kabel_bock"], CableFootShadow = All["kabel_bock_schatten"];
    public static readonly Sprite CableJoint = All["kabel_klemme"], CableJointShadow = All["kabel_klemme_schatten"];
    public static readonly Sprite CablePlug = All["kabel_stecker"], CablePlugShadow = All["kabel_stecker_schatten"];

    public static readonly Sprite Pole = All["strommast"], PoleShadow = All["strommast_schatten"], RoofInsulator = All["dachisolator"];
    /// <summary>In der Hand trägt man die Spitze des Masts.</summary>
    static readonly Sprite CargoPole = new(new Rect2(Pole.Source.Position + new Vector2(11, 0), new Vector2(14, 17)), new Vector2(9, 2) * Scale);

    public static readonly Sprite CityGround = All["stadt_boden"], CityGroundDone = All["stadt_boden_fertig"];
    public static readonly Sprite CityDone = All["stadt_fertig"], CityDoneShadow = All["stadt_fertig_schatten"];
    /// <summary>[Haustyp][Stockwerk, das entsteht - 1][Baustufe]</summary>
    public static readonly Sprite[][][] Scaffold = Many(4, t => Many(4, f => Frames($"geruest_{t}_{f + 1}", 4)));
    public static readonly Sprite[][] ScaffoldShadow = Many(4, t => Many(4, s => All[$"geruest_{t}_1_{s}_schatten"]));
    public static readonly Sprite[] CitySocket = PerDir(d => All[$"stadt_anschluss_{d}"]), CitySocketShadow = PerDir(d => All[$"stadt_anschluss_{d}_schatten"]);
    /// <summary>[Haustyp][Stockwerke - 1]</summary>
    public static readonly Sprite[][] House = Many(4, t => Many(4, f => All[$"haus_{t}_{f + 1}"]));
    public static readonly Sprite[][] HouseShadow = Many(4, t => Many(4, f => All[$"haus_{t}_{f + 1}_schatten"]));
    public static readonly Sprite[][] HouseLight = Many(4, t => Many(4, f => All[$"haus_{t}_{f + 1}_licht"]));
    public static readonly Sprite Lot = All["grundstueck"], LotShadow = All["grundstueck_schatten"];

    /// <summary>[Füllstand 0 bis 2][Blickrichtung 0 bis 7, im Uhrzeigersinn ab Osten]</summary>
    public static readonly Figure[][] Player = Many(3, fill => Many(8, side => new Figure(new[] { "leer", "halb", "voll" }[fill], new[] { "E", "SE", "S", "SW", "W", "NW", "N", "NE" }[side])));
    public sealed class Figure(string fill, string side)
    {
        public readonly Sprite[] Stand = { All[$"figur_steht_{fill}_{side}"] }, Walk = Frames($"figur_geht_{fill}_{side}", 6), Mine = Frames($"figur_hackt_{fill}_{side}", 4);
        public readonly Sprite StandShadow = All[$"figur_steht_{fill}_{side}_schatten"], WalkShadow = All[$"figur_geht_{fill}_{side}_schatten"], MineShadow = All[$"figur_hackt_{fill}_{side}_schatten"];
    }
    public static readonly Sprite[][] Helper = Many(3, l => Frames($"gehilfe_{l + 1}", 4));
    public static readonly Sprite HelperShadow = All["gehilfe_schatten"];
    static readonly Sprite CargoBelt = All["last_band"], CargoCable = All["last_kabel"], CargoMine = All["last_mine"], CargoPlant = All["last_kraftwerk"], CargoMill = All["last_kohlemuehle"], CargoPlant2 = All["last_kraftwerk2"];
    public static Sprite Cargo(EntityKind kind) => kind switch { EntityKind.Belt => CargoBelt, EntityKind.Cable => CargoCable, EntityKind.Miner => CargoMine, EntityKind.Pole => CargoPole, EntityKind.Mill => CargoMill, EntityKind.Plant2 => CargoPlant2, _ => CargoPlant };

    public static readonly Sprite[] Ore = Frames("kohlefeld", 8), OreShadow = Many(8, i => All[$"kohlefeld_{i}_schatten"]);

    /// <summary>Direkt aus der Datei, damit das Spiel ohne Import durch den Godot-Editor startet.</summary>
    static ImageTexture LoadTexture() => ImageTexture.CreateFromImage(ReadImage("atlas.png"));
    static Image ReadImage(string name)
    {
        var img = new Image();
        var err = img.LoadPngFromBuffer(FileAccess.GetFileAsBytes(Folder + name));
        return err == Error.Ok ? img : throw new InvalidOperationException($"{name} lässt sich nicht laden: {err}");
    }

    static Dictionary<string, Sprite> LoadIndex()
    {
        var all = new Dictionary<string, Sprite>();
        foreach (var (name, r) in JsonSerializer.Deserialize<Dictionary<string, float[]>>(FileAccess.GetFileAsString(Folder + "atlas.json"))!)
            all[name] = new Sprite(new Rect2(r[0], r[1], r[2], r[3]), new Vector2(r[4], r[5]) * Scale);
        return all;
    }

    public static void Draw(CanvasItem on, in Sprite s, Vector2 origin, Color tint) =>
        on.DrawTextureRectRegion(Texture, new Rect2(origin + s.Offset, s.Source.Size * Scale), s.Source, tint);
}
