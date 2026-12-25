using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Bilder der Werke und Orte über der Region, aus pixel/ebenen/. Maße in Bildpunkten: ein Feld ist 32 x 25 groß, Offset zählt ab seiner linken oberen Ecke.</summary>
public static class RealmArt
{
    public const int CellW = 32, CellH = 25;
    const string Folder = "ebenen/";

    /// <summary>Alles zu einem Werk in einer Stufe. Body hat mehrere Bilder, wo sich etwas dreht.</summary>
    public sealed record Look(Sprite[] Body, Sprite? Shadow, Sprite? Light, (Vector2 at, bool steam)[] Smoke);

    public static readonly Texture2D Texture = ImageTexture.CreateFromImage(Atlas.ReadImage(Folder + "ebenen.png"));
    static readonly Dictionary<string, Sprite> All = JsonSerializer.Deserialize<Dictionary<string, float[]>>(FileAccess.GetFileAsString("res://game/pixel/" + Folder + "ebenen.json"))!
        .ToDictionary(p => p.Key, p => new Sprite(new Rect2(p.Value[0], p.Value[1], p.Value[2], p.Value[3]), new Vector2(p.Value[4], p.Value[5])));
    static readonly Dictionary<string, (Vector2, bool)[]> Smokes = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/" + Folder + "rauch.json")).RootElement.EnumerateObject()
        .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(e => (new Vector2(e[0].GetSingle(), e[1].GetSingle()), e[2].GetString() == "dampf")).ToArray());
    static readonly Dictionary<string, Look> Looks = new();

    static Sprite? Find(string name) => All.TryGetValue(name, out var s) ? s : null;

    static Look Of(string name)
    {
        if (Looks.TryGetValue(name, out var l)) return l;
        var body = new List<Sprite>();
        if (Find(name) is { } one) body.Add(one);
        else while (Find($"{name}_{body.Count}") is { } s) body.Add(s);
        if (body.Count == 0) throw new KeyNotFoundException($"Kein Bild für {name}");
        return Looks[name] = new Look([.. body], Find(name + "_schatten"), Find(name + "_licht"), Smokes.GetValueOrDefault(name, []));
    }

    public static Look Station(StationKind k, int level) => Of($"{k.Spec().Id}_{Math.Clamp(level, 1, k == StationKind.Copy ? 2 : k.Spec().Levels)}");
    /// <summary>Staudamm an einem Fluss, der zur Seite fließt.</summary>
    public static Look SideDam(int level) => Of($"wasser_quer_{level}");
    public static readonly Look Mast = Of("land_mast"), Home = Of("heimat");
    /// <summary>Grube am Vorkommen: halb leer, leer, voll Wasser.</summary>
    public static readonly Look[] Pit = [Of("grube_1"), Of("grube_2"), Of("grube_3")];
    public static readonly Sprite[] Rocket = Of("rakete").Body;
    public static readonly Sprite RocketWaiting = All["rakete_steht"], Satellite = All["satellit"];

    static readonly string[] ClimateNames = ["wiese", "wueste", "bergland", "kueste", "wiese", "eis"];
    /// <summary>Ein Ort belegt 3 x 3 Felder, Offset zählt ab der Ecke dieses Blocks. Level 1 bis 10 in fünf Bildern.</summary>
    public static Look Place(Climate c, int level) => Of($"ort_{ClimateNames[(int)c]}_{Math.Clamp((level + 1) / 2, 1, 5)}");
}

/// <summary>Licht über den Karten nach der Uhr des Spiels, dieselben Farben wie über der Fabrik (pixel/nacht.json).</summary>
public static class RealmSky
{
    static readonly (float at, Color color, float glow)[] Course = Load();

    static (float, Color, float)[] Load() => JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/nacht.json")).RootElement.GetProperty("verlauf").EnumerateArray()
        .Select(e => (e[0].GetSingle(), new Color(e[1][0].GetSingle(), e[1][1].GetSingle(), e[1][2].GetSingle()), e[2].GetSingle())).ToArray();

    /// <param name="t">Anteil am Tag, 0 = Sonnenaufgang</param>
    public static (Color color, float glow) At(float t)
    {
        t = Mathf.PosMod(t, 1);
        int i = Course.Length - 1;
        while (i > 0 && Course[i].at > t) i--;
        var a = Course[i]; var b = Course[(i + 1) % Course.Length];
        float end = i == Course.Length - 1 ? 1 : b.at, f = Mathf.Clamp((t - a.at) / Math.Max(end - a.at, 0.0001f), 0, 1);
        return (a.color.Lerp(b.color, f), Mathf.Lerp(a.glow, b.glow, f));
    }

    /// <summary>Licht an einer Stelle des Planeten. Hier zählt auch die Breite: im Sommer wird es am Pol nie dunkel. Dieselbe Rechnung wie in realm_kugel.gdshader.</summary>
    public static (Color color, float glow) OnGlobe(float localTime, float latitude, float season, float round, float home)
    {
        float off = Mathf.PosMod(localTime - 0.36f + 0.5f, 1) - 0.5f, half = Math.Clamp(0.3f + (latitude - home) * season / 12000, 0, 0.62f);
        float late = 0.5f - Math.Abs(off), smooth = 0.5f - (MathF.Sqrt(late * late + 0.0036f) - 0.06f * (1 - late * 2)); // um Mitternacht rund statt spitz
        float x = half < 0.004f ? 9 : smooth / half, lat = Mathf.DegToRad(latitude), tilt = Mathf.DegToRad(season);
        float high = MathF.Sin(lat) * MathF.Sin(tilt) + MathF.Cos(lat) * MathF.Cos(tilt) * MathF.Cos(off * Mathf.Tau);
        x = Mathf.Lerp(x, 0.8f + 0.567f * (0.12f - high) / 0.34f, round * RealmPaint.Smooth(50, 72, Math.Abs(latitude)));
        if (x < 0.8f) return (Colors.White, 0);
        float w = Math.Clamp((x - 0.8f) / 0.567f, 0, 1), early = Math.Clamp(0.5f - 1.6f * MathF.Sin(off * Mathf.Tau) * Math.Max(MathF.Cos(lat), 1 - round), 0, 1);
        var (dusk, glowA) = At(0.58f + w * 0.19f); var (dawn, glowB) = At(1.10f - w * 0.15f);
        var c = dusk.Lerp(dawn, early);
        float night = Mathf.Lerp(glowA, glowB, early), dim = Mathf.Lerp(1, 0.70f, night * round);
        return (new Color(c.R * dim * Mathf.Lerp(1, 0.90f, night * round), c.G * dim, c.B * dim * Mathf.Lerp(1, 0.93f, night * round)), night); // nicht c * dim, das machte die Werke auch durchsichtig
    }

    /// <summary>Der ganze Tag als Streifen für die Shader, Alpha ist die Stärke der Lichter.</summary>
    public static Texture2D Strip()
    {
        var img = Image.CreateEmpty(256, 1, false, Image.Format.Rgba8);
        for (int i = 0; i < 256; i++) { var (c, g) = At((i + 0.5f) / 256); img.SetPixel(i, 0, new Color(c, g)); }
        return ImageTexture.CreateFromImage(img);
    }
}
