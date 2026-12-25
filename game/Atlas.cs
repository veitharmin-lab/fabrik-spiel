using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Einzelbild im Atlas. Offset zählt in Spieleinheiten ab der linken oberen Ecke von Feld oder Gebäude, bei Figuren und Bäumen ab dem Fußpunkt.</summary>
public readonly record struct Sprite(Rect2 Source, Vector2 Offset);

/// <summary>
/// Alle Bilder des Pixel-Stils, einmal nach Namen aufgelöst. Namen, Reihenfolge und Regeln stehen in pixel/pixelstil.md.
/// </summary>
public static partial class Atlas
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

    // ---- Rohstoffe und Teile: der Name im Atlas und die Nummer, die auf dem Band liegt ----

    static readonly (ItemType Item, string Name, int Pick)[] ItemNames = [(ItemType.Coal, "kohle", 3), (ItemType.Dust, "kohlenstaub", 3), (ItemType.IronOre, "eisenerz", 3), (ItemType.CopperOre, "kupfererz", 3), (ItemType.Steel, "stahl", 1),
        (ItemType.Generator, "generator", 0), (ItemType.Blade, "blatt", 0), (ItemType.Lithium, "lithium", 3), (ItemType.Cell, "zelle", 0),
        (ItemType.Quartz, "quarz", 3), (ItemType.Glass, "glas", 0), (ItemType.Silicon, "silizium", 3), (ItemType.Crystal, "kristall", 0), (ItemType.Coke, "koks", 3)];
    /// <summary>Index ist (int)ItemType. Was noch kein Bild hat, sieht aus wie Kohle.</summary>
    public static readonly Sprite[] Item = PerItem(""), ItemShadow = PerItem("_schatten");
    static Sprite[] PerItem(string end)
    {
        var a = new Sprite[Enum.GetValues<ItemType>().Length];
        Array.Fill(a, All["kohle_3" + end]);
        foreach (var (item, name, pick) in ItemNames) if (Find($"{name}_{pick}{end}") is { } s) a[(int)item] = s;
        return a;
    }

    /// <summary>Alle Bilder, die es zu einem Namen mit fortlaufender Nummer gibt.</summary>
    static Sprite[] Numbered(string name, int from = 0)
    {
        var all = new List<Sprite>();
        while (Find($"{name}_{from + all.Count}") is { } s) all.Add(s);
        return all.ToArray();
    }

    // ---- Was im Boden liegt, und die Mine dazu ----

    static readonly (ItemType Item, string Name)[] Ores = [(ItemType.Coal, "kohle"), (ItemType.IronOre, "eisen"), (ItemType.CopperOre, "kupfer"), (ItemType.Lithium, "lithium"), (ItemType.Quartz, "quarz"), (ItemType.Oil, "oel")];
    /// <summary>Brocken auf dem Boden, acht Bilder je Rohstoff.</summary>
    public static readonly Dictionary<ItemType, (Sprite[] Lumps, Sprite[] Shadows)> Fields = MakeFields();
    static Dictionary<ItemType, (Sprite[], Sprite[])> MakeFields()
    {
        var all = new Dictionary<ItemType, (Sprite[], Sprite[])>();
        foreach (var (item, name) in Ores) { string n = Find(name + "feld_0") != null ? name : "kohle"; all[item] = (Frames(n + "feld", 8), Many(8, i => All[$"{n}feld_{i}_schatten"])); }
        return all;
    }

    /// <summary>[Richtung][Bild]</summary>
    static readonly Sprite[][] Mine = PerDir(d => Frames($"mine_{d}", 6));
    static readonly Dictionary<ItemType, Sprite[][]> Mines = MakeMines();
    static Dictionary<ItemType, Sprite[][]> MakeMines()
    {
        var all = new Dictionary<ItemType, Sprite[][]>();
        foreach (var (item, name) in Ores) all[item] = Find($"mine_{name}_E_0") == null ? Mine : PerDir(d => Frames($"mine_{name}_{d}", 6));
        return all;
    }
    /// <summary>Im Schacht sieht man, was sie fördert.</summary>
    public static Sprite[][] MineOf(ItemType ore) => Mines.TryGetValue(ore, out var m) ? m : Mine;
    public static readonly Sprite[] MineShadow = PerDir(d => All[$"mine_{d}_schatten"]);

    public static readonly Sprite[] Plant = PerDir(d => All[$"kraftwerk_{d}"]), PlantShadow = PerDir(d => All[$"kraftwerk_{d}_schatten"]);
    public static readonly Sprite[][] PlantStock = PerDir(d => Many(4, i => All[$"kraftwerk_{d}_vorrat_{i + 1}"]));
    public static readonly Sprite[][] PlantGlow = PerDir(d => Many(3, i => All[$"kraftwerk_{d}_glut_{i + 1}"]));
    public static readonly Sprite[] Plant2 = PerDir(d => All[$"kraftwerk2_{d}"]), Plant2Shadow = PerDir(d => All[$"kraftwerk2_{d}_schatten"]);
    static Sprite[][] Plant2Layer(string name, int n) => PerDir(d => Many(n, i => All[$"kraftwerk2_{d}_{name}_{i + 1}"]));
    public static readonly Sprite[][] Plant2Coal = Plant2Layer("kohle", 4), Plant2Dust = Plant2Layer("staub", 4), Plant2Glow = Plant2Layer("glut", 3), Plant2Burner = Plant2Layer("brenner", 3);
    public static readonly Sprite[][] Mill = PerDir(d => Frames($"kohlemuehle_{d}", 6)), MillStock = PerDir(d => Many(3, i => All[$"kohlemuehle_{d}_vorrat_{i + 1}"]));
    public static readonly Sprite[] MillShadow = PerDir(d => All[$"kohlemuehle_{d}_schatten"]);
    public static readonly Sprite Lab = All["labor"], LabShadow = All["labor_schatten"], LabLight = All["labor_licht"];

    // ---- Fabriken, Windräder und Batterien (Namen und Lagen in pixel/pixelstil.md) ----

    /// <summary>Anfang der Bildnamen.</summary>
    public static readonly Dictionary<EntityKind, string> Names = new()
    {
        [EntityKind.Miner] = "mine", [EntityKind.Mill] = "kohlemuehle", [EntityKind.Furnace] = "schmelzofen", [EntityKind.Hall] = "montagehalle", [EntityKind.GeneratorWorks] = "generatorwerk", [EntityKind.RotorWorks] = "rotorwerk",
        [EntityKind.ElectricFurnace] = "elektroofen", [EntityKind.CellWorks] = "zellenwerk", [EntityKind.BatteryWorks] = "batteriewerk", [EntityKind.Turbine] = "windrad", [EntityKind.Turbine2] = "windrad2", [EntityKind.Battery] = "batterie",
        [EntityKind.GlassFurnace] = "glasofen", [EntityKind.ModuleWorks] = "modulwerk", [EntityKind.Module] = "modul", [EntityKind.Inverter] = "wechselrichter", [EntityKind.SandStore] = "sandspeicher", [EntityKind.MirrorWorks] = "spiegelwerk",
        [EntityKind.Mirror] = "spiegel", [EntityKind.SunTower] = "sonnenturm", [EntityKind.SiliconFurnace] = "siliziumofen", [EntityKind.CrystalPuller] = "kristallzieher", [EntityKind.CrystalModule] = "kristallmodul",
        [EntityKind.GridStation] = "umspannwerk", [EntityKind.GridTower] = "fernmast", [EntityKind.Freight] = "gueterbahnhof", [EntityKind.Splitter] = "splitter", [EntityKind.Crossing] = "bandbruecke",
        [EntityKind.Pipe] = "rohr", [EntityKind.Pump] = "tiefpumpe", [EntityKind.Tank] = "tank", [EntityKind.OilPlant] = "oelkraftwerk", [EntityKind.Column] = "kolonne", [EntityKind.MotorHall] = "motorenhalle", [EntityKind.Coker] = "koker", [EntityKind.Injector] = "einpresssonde",
    };

    /// <summary>Eine Fabrik mit allen Lagen, die es für sie gibt. Was fehlt, ist leer.</summary>
    public sealed class WorksArt(string name)
    {
        static Sprite[][] Layer(string name, string layer, int from) => PerDir(d => Numbered($"{name}_{d}_{layer}", from));
        public readonly Sprite[] Body = PerDir(d => All[$"{name}_{d}"]), Shadow = PerDir(d => All[$"{name}_{d}_schatten"]);
        /// <summary>Feuer, flackert.</summary>
        public readonly Sprite[][] Glow = Layer(name, "glut", 1);
        /// <summary>Was sich beim Arbeiten bewegt.</summary>
        public readonly Sprite[][] Run = Layer(name, "lauf", 0);
        /// <summary>Teile in den Trögen, alle zusammen oder Erz und Kohle einzeln.</summary>
        public readonly Sprite[][] Stock = Layer(name, "vorrat", 1), Ore = Layer(name, Find($"{name}_E_quarz_1") != null ? "quarz" : "erz", 1), Fuel = Layer(name, "kohle", 1);
        /// <summary>Das Werkstück, vom leeren Gestell bis fast fertig.</summary>
        public readonly Sprite[][] Making = Layer(name, "bau", 0);
        /// <summary>Fertiges auf dem Hof, eins bis drei. Yard2 zeigt das Große der Montagehalle.</summary>
        public readonly Sprite[][] Yard = Layer(name, "hof", 1), Yard2 = Layer(name, "hofgross", 1);
        public readonly Sprite[][] Crane = Layer(name, "kran", 0);
        /// <summary>Greifarm über dem Tisch, vier Stellungen. Steht das Werk, bleibt er, wo er ist.</summary>
        public readonly Sprite[][] Arm = Layer(name, "arm", 0);
        /// <summary>Der wachsende Kristall im Fenster und, was bleibt, wenn er reißt.</summary>
        public readonly Sprite[][] Rod = Layer(name, "stab", 0);
        public readonly Sprite?[] TornRod = PerDir(d => Find($"{name}_{d}_stab_ab"));
    }

    /// <summary>Turm oder Batterie: überall gleich, mit Anschlüssen auf allen vier Seiten.</summary>
    public sealed class HubArt(string name)
    {
        public readonly Sprite Body = All[name], Shadow = All[name + "_schatten"];
        public readonly Sprite[] Rotor = Numbered(name + "_rotor"), RotorShadow = Many(12, i => Find($"{name}_rotor_{i}_schatten")).Where(s => s != null).Select(s => s!.Value).ToArray();
        /// <summary>[Seite][Feld von links oder oben], Ursprung ist das Gebäude.</summary>
        public readonly Sprite[][] Lead = PerDir(d => Numbered($"{name}_anschluss_{d}"));
        /// <summary>Füllstand eines Speichers, eins bis sechs.</summary>
        public readonly Sprite[] Level = Numbered(name + "_stand", 1);
    }

    public static readonly Dictionary<EntityKind, WorksArt> Works = WorksSpec.All.Where(w => Find(Names[w.Kind] + "_E") != null).ToDictionary(w => w.Kind, w => new WorksArt(Names[w.Kind]));
    public static readonly Dictionary<EntityKind, HubArt> Hubs = new[] { EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery, EntityKind.Inverter, EntityKind.SandStore }.Where(k => Find(Names[k]) != null).ToDictionary(k => k, k => new HubArt(Names[k]));

    public static readonly Sprite LightPool = All["lichtschein_klein"], LightPoolWide = All["lichtschein_gross"];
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

    /// <summary>[Füllstand 0 bis 2][Blickrichtung 0 bis 7, im Uhrzeigersinn ab Osten]</summary>
    public static readonly Figure[][] Player = Many(3, fill => Many(8, side => new Figure(new[] { "leer", "halb", "voll" }[fill], new[] { "E", "SE", "S", "SW", "W", "NW", "N", "NE" }[side])));
    public sealed class Figure(string fill, string side)
    {
        public readonly Sprite[] Stand = { All[$"figur_steht_{fill}_{side}"] }, Walk = Frames($"figur_geht_{fill}_{side}", 6), Mine = Frames($"figur_hackt_{fill}_{side}", 4);
        public readonly Sprite StandShadow = All[$"figur_steht_{fill}_{side}_schatten"], WalkShadow = All[$"figur_geht_{fill}_{side}_schatten"], MineShadow = All[$"figur_hackt_{fill}_{side}_schatten"];
    }
    public static readonly Sprite[][] Helper = Many(3, l => Frames($"gehilfe_{l + 1}", 4));
    public static readonly Sprite HelperShadow = All["gehilfe_schatten"];
    static readonly Sprite CargoBelt = All["last_band"], CargoCable = All["last_kabel"], CargoMine = All["last_mine"], CargoPlant = All["last_kraftwerk"], CargoMill = All["last_kohlemuehle"], CargoPlant2 = All["last_kraftwerk2"], CargoLab = All["last_labor"];
    public static Sprite Cargo(EntityKind kind) => kind switch { EntityKind.Belt => CargoBelt, EntityKind.Cable => CargoCable, EntityKind.Miner => CargoMine, EntityKind.Pole => CargoPole, EntityKind.Mill => CargoMill, EntityKind.Plant2 => CargoPlant2, EntityKind.Lab => CargoLab, _ when Names.TryGetValue(kind, out var n) && Find("last_" + n) is { } s => s, _ => CargoPlant };

    /// <summary>Direkt aus der Datei, damit das Spiel ohne Import durch den Godot-Editor startet.</summary>
    static ImageTexture LoadTexture() => ImageTexture.CreateFromImage(ReadImage("atlas.png"));
    internal static Image ReadImage(string name)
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
