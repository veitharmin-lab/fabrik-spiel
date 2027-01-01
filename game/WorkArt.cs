using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Welche Ausbaustufe man einer Anlage ansieht. Nur Anzeige: Die Simulation kennt nur ihre Verbesserungen,
/// hier wird daraus abgelesen, welches Bild dazu passt.
/// </summary>
public static class Looks
{
    public const int Stages = 6, Types = 3;
    // Die letzten beiden Stufen sehen deutlich anders aus und gehören deshalb ans Ende des Ausbaus
    static readonly int[] StageOf = [0, 1, 1, 2, 2, 3, 3, 4, 5], TypeOf = [0, 0, 0, 1, 1, 1, 2, 2, 2];

    static int At(int[] table, World? w, Upgrade u) => w == null ? 0 : table[Math.Clamp(w.LevelOf(u), 0, table.Length - 1)];
    /// <summary>0 bis 5.</summary>
    public static int Mine(World? w) => At(StageOf, w, Upgrade.MinerSpeed);
    /// <summary>Kraftwerke haben genau sechs Ausbaustufen, jede sieht anders aus.</summary>
    public static int Plant(World? w, EntityKind k = EntityKind.Plant) => w?.LevelOf(UpgradeRules.Of(k)) ?? 0;
    /// <summary>0 bis 2.</summary>
    public static int Belt(World? w) => At(TypeOf, w, Upgrade.BeltSpeed);
    public static int Cable(World? w) => At(TypeOf, w, Upgrade.CableCapacity);
}

public static partial class Atlas
{
    /// <summary>Maße zu den Bildern aus tools/bilder/werk: Naben, Mündungen, Kranspitzen. Ab der linken oberen Ecke des Gebäudes.</summary>
    static readonly JsonElement WorkPoints = JsonDocument.Parse(FileAccess.GetFileAsString(Folder + "werk.json")).RootElement;
    static Vector2 PointOf(JsonElement e) => new Vector2(e[0].GetSingle(), e[1].GetSingle()) * Scale;
    static Vector2[] PointsOf(JsonElement e) => e.EnumerateArray().Select(PointOf).ToArray();

    /// <summary>Mine mit Schaufelrad. Erster Index ist die Stufe (Looks.Mine), zweiter die Richtung.</summary>
    public static class Mine
    {
        static readonly JsonElement Points = WorkPoints.GetProperty("mine");
        static T[][] PerStage<T>(Func<int, string, T> make) => Many(Looks.Stages, s => PerDir(d => make(s + 1, d)));
        public static readonly Sprite[][] Body = PerStage((s, d) => All[$"mine_{d}_{s}"]), Shadow = PerStage((s, d) => All[$"mine_{d}_{s}_schatten"]);
        /// <summary>Helle Fenster, wenn sie Strom hat.</summary>
        public static readonly Sprite[] Light = PerDir(d => All[$"mine_{d}_licht"]);
        /// <summary>Bilder, bis die nächste Schaufel an der Stelle der letzten steht.</summary>
        public static readonly int Turns = Points.GetProperty("bilder").GetInt32();
        public static readonly Sprite[][][] Wheel = PerStage((s, d) => Frames($"rad_{d}_{s}", Turns));
        public static readonly int[] Buckets = Points.GetProperty("schaufeln").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        /// <summary>Mitte des Rads und wie weit außen die Ware in den Schaufeln liegt.</summary>
        public static readonly Vector2[][] Hub = PerStage((s, d) => PointOf(Points.GetProperty("nabe").GetProperty(d)[s - 1]));
        public static readonly float[][] Reach = PerStage((s, d) => Points.GetProperty("radius").GetProperty(d)[s - 1].GetSingle() * Scale);

        static readonly Dictionary<ItemType, string> Found = Ores.Where(o => Find($"halde_{o.Name}_E") != null).ToDictionary(o => o.Item, o => o.Name);
        static Dictionary<ItemType, T> PerOre<T>(Func<string, T> make) => Found.ToDictionary(o => o.Key, o => make(o.Value));
        static readonly Dictionary<ItemType, Sprite[]> Heaps = PerOre(n => PerDir(d => All[$"halde_{n}_{d}"]));
        static readonly Dictionary<ItemType, Sprite[][]> Hoppers = PerOre(n => PerDir(d => Many(3, i => All[$"trichter_{n}_{d}_{i + 1}"])));
        static readonly Dictionary<ItemType, Sprite> Lumps = PerOre(n => All[$"brocken_{n}"]);
        static T Of<T>(Dictionary<ItemType, T> all, ItemType ore) => all.TryGetValue(ore, out var a) ? a : all[ItemType.Coal];
        /// <summary>Was im Boden liegt, hinter dem Rad.</summary>
        public static Sprite[] Heap(ItemType ore) => Of(Heaps, ore);
        /// <summary>[Richtung][wenig, halb, voll]</summary>
        public static Sprite[][] Hopper(ItemType ore) => Of(Hoppers, ore);
        /// <summary>Ein Brocken in einer Schaufel, Ursprung ist seine Mitte.</summary>
        public static Sprite Lump(ItemType ore) => Of(Lumps, ore);
    }

    /// <summary>Kohlekraftwerk. Erster Index ist die Stufe (Looks.Plant), zweiter die Richtung.</summary>
    public static class Plant
    {
        static readonly JsonElement Points = WorkPoints.GetProperty("kraftwerk");
        static T[][] PerStage<T>(Func<int, string, T> make) => Many(Looks.Stages, s => PerDir(d => make(s + 1, d)));
        public static readonly Sprite[][] Body = PerStage((s, d) => All[$"kraftwerk_{d}_{s}"]), Shadow = PerStage((s, d) => All[$"kraftwerk_{d}_{s}_schatten"]);
        /// <summary>[Richtung][ein bis vier Viertel]</summary>
        public static readonly Sprite[][] Stock = PerDir(d => Many(4, i => All[$"kraftwerk_{d}_vorrat_{i + 1}"]));
        /// <summary>Feuer, Fenster und Stromschiene: 0 = Feuer gehalten, niemand nimmt Strom ab, 1 bis 3 = wenig bis volle Last.</summary>
        public static readonly Sprite[][][] Load = PerStage((s, d) => Frames($"kraftwerk_{d}_{s}_last", 4));
        /// <summary>Mündung des Schornsteins.</summary>
        public static readonly Vector2[] Chimney = PerDir(d => PointOf(Points.GetProperty("rauch").GetProperty(d)));
        /// <summary>Öffnungen der Kühltürme, leer, wo es noch keine gibt.</summary>
        public static readonly Vector2[][][] Towers = PerStage((s, d) => Points.GetProperty("dampf").TryGetProperty($"{s}", out var at) ? PointsOf(at.GetProperty(d)) : []);
    }

    /// <summary>Kraftwerk 2 und 3, beide mit zwei Kammern: unten der Rost für Kohle, oben die Brenner für Staub. Erster Index ist die Stufe (Looks.Plant), zweiter die Richtung.</summary>
    public sealed class DustPlant(string name)
    {
        static readonly DustPlant Second = new("kraftwerk2"), Third = new("kraftwerk3");
        public static DustPlant Of(EntityKind k) => k == EntityKind.Plant3 ? Third : Second;
        static T[][] PerStage<T>(string name, Func<string, T> make) => Many(Looks.Stages, s => PerDir(d => make($"{name}_{d}_{s + 1}")));
        readonly JsonElement _points = WorkPoints.GetProperty(name);
        public readonly Sprite[][] Body = PerStage(name, n => All[n]), Shadow = PerStage(name, n => All[n + "_schatten"]);
        /// <summary>[Stufe][Richtung][Last]: Rost oder Brenner, dazu Fenster, Rohre und Stromschiene.</summary>
        public readonly Sprite[][][] Glow = PerStage(name, n => Many(3, i => All[$"{n}_glut_{i + 1}"])), Burner = PerStage(name, n => Many(3, i => All[$"{n}_brenner_{i + 1}"]));
        /// <summary>[Richtung][Füllstand] der beiden Kammern, für alle Stufen gleich.</summary>
        public readonly Sprite[][] Coal = PerDir(d => Many(4, i => All[$"{name}_{d}_kohle_{i + 1}"])), Dust = PerDir(d => Many(4, i => All[$"{name}_{d}_staub_{i + 1}"]));
        /// <summary>Die Schornsteine je Richtung.</summary>
        public Vector2[][] Chimneys => _chimneys ??= PerDir(d => PointsOf(_points.GetProperty("rauch").GetProperty(d)));
        /// <summary>Öffnungen der Kühltürme [Stufe][Richtung], leer, wo es noch keine gibt.</summary>
        public Vector2[][][] Towers => _towers ??= Many(Looks.Stages, s => PerDir(d => _points.GetProperty("dampf").TryGetProperty($"{s + 1}", out var at) ? PointsOf(at.GetProperty(d)) : []));
        Vector2[][]? _chimneys;
        Vector2[][][]? _towers;
    }

    /// <summary>Förderband in einem der drei Typen (Looks.Belt).</summary>
    public sealed class BeltArt(string type)
    {
        public static readonly BeltArt[] Of = [new(""), new("2"), new("3")];
        readonly string _name = "band" + type;
        /// <summary>[Richtung][offene Seiten: 1 = links, 2 = rechts][Bild]</summary>
        public Sprite[][][] Straight => _straight ??= PerDir(d => new[] { Frames($"{_name}_{d}", 8), Frames($"{_name}_{d}_offen_l", 8), Frames($"{_name}_{d}_offen_r", 8), Frames($"{_name}_{d}_offen_lr", 8) });
        /// <summary>[Eintrittsseite][Richtung][Bild], nur für echte Kurven gefüllt.</summary>
        public Sprite[][][] Curve => _curve ??= PerDir(from => PerDir(to => All.ContainsKey($"{_name}_{from}_nach_{to}_0") ? Frames($"{_name}_{from}_nach_{to}", 8) : Array.Empty<Sprite>()));
        /// <summary>Abschluss ohne Zulauf von hinten und Rolle am freien Ende, für alle Typen gleich.</summary>
        public static readonly Sprite[] Start = PerDir(d => All[$"band_anfang_{d}"]), End = PerDir(d => All[$"band_ende_{d}"]);
        Sprite[][][]? _straight, _curve;

        /// <summary>[Richtung][offene Ausgänge: 1 geradeaus, 2 rechts, 4 links]. Hinten die dunkle Öffnung mit Backen, offene Seiten hell, geschlossene mit Klappe.</summary>
        public Sprite[][] Splitter => _splitter ??= PerDir(d => Many(8, i => All[$"splitter{type}_{d}_{i}"]));
        /// <summary>Die obere Bahn einer Brücke, acht Bilder.</summary>
        /// <param name="ends">wo es auf gleicher Höhe weitergeht: 1 im Westen, 2 im Osten</param>
        public Sprite[] Deck(Dir over, int ends) => (_decks ??= Many(2, d => Many(4, i => Frames($"bandbruecke{type}_{(d == 0 ? "E" : "W")}_{Junction.Ends[i]}", 8))))[over == Dir.East ? 0 : 1][ends];
        Sprite[][]? _splitter;
        Sprite[][][]? _decks;
    }

    /// <summary>Stromkabel in einem der drei Typen (Looks.Cable).</summary>
    public sealed class CableArt(string type)
    {
        static readonly string[] Strength = ["tot", "spannung", "wenig", "mittel", "viel", "grenze"];
        public static readonly CableArt[] Of = [new(""), new("2"), new("3")]; // nach Strength, das braucht es schon
        /// <summary>[Stärke][Seite][Bild]. Stärke 0 = tot, 1 = unter Spannung, 2 bis 4 = wenig bis viel, 5 = an der Grenze. Bei fließendem Strom 0 bis 7 hinaus und 8 bis 15 herein.</summary>
        public readonly Sprite[][][] Arm = Many(6, s => PerDir(d => s < 2
            ? new[] { All[$"kabel{type}_{Strength[s]}_{d}"] }
            : Many(16, i => All[$"kabel{type}_{Strength[s]}_{d}_{(i < 8 ? "raus" : "rein")}_{i % 8}"])));
        public readonly Sprite[][] ArmShadow = Many(6, s => PerDir(d => All[$"kabel{type}_{Strength[s]}_{d}_schatten"]));
        public readonly Sprite Foot = All[$"kabel{type}_bock"], FootShadow = All[$"kabel{type}_bock_schatten"];
        /// <summary>Bügel über einem Band, das nach Ost oder West (0) oder nach Nord oder Süd (1) läuft.</summary>
        public readonly Sprite[] Portal = [All[$"kabel{type}_buegel_EW"], All[$"kabel{type}_buegel_NS"]], PortalShadow = [All[$"kabel{type}_buegel_EW_schatten"], All[$"kabel{type}_buegel_NS_schatten"]];
        public readonly Sprite Joint = All[$"kabel{type}_klemme"], JointShadow = All[$"kabel{type}_klemme_schatten"];
        public readonly Sprite Plug = All[$"kabel{type}_stecker"], PlugShadow = All[$"kabel{type}_stecker_schatten"];
        /// <summary>Vom Gebäude zum Kabel davor.</summary>
        public readonly Sprite[] Lead = PerDir(d => All[$"anschluss{type}_{d}"]);
    }

    /// <summary>Turmdrehkran auf einer Baustelle der Stadt.</summary>
    public static class Crane
    {
        static readonly JsonElement Points = WorkPoints.GetProperty("kran");
        public const int Turns = 16;
        /// <summary>Für ein bis fünf Stockwerke.</summary>
        public static readonly Sprite[] Mast = Many(5, i => All[$"kran_mast_{i + 1}"]), MastShadow = Many(5, i => All[$"kran_mast_{i + 1}_schatten"]);
        /// <summary>Drehstellungen gegen den Uhrzeigersinn ab Osten, Ursprung ist der Drehpunkt.</summary>
        public static readonly Sprite[] Jib = Frames("kran_arm", Turns), Load = Frames("kran_last", 3);
        public static readonly Vector2[] Head = Many(5, i => PointOf(Points.GetProperty("kopf").GetProperty($"{i + 1}")));
        /// <summary>Ende des Auslegers, ab dem Drehpunkt.</summary>
        public static readonly Vector2[] Tip = PointsOf(Points.GetProperty("spitze"));
    }
}
