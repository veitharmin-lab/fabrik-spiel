using System;
using System.Collections.Generic;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Zeichen und Farben der Firmen, Bilder der Gruppen. Bilder: game/ui/ansehen, Farben: game/pixel/firmen.json.</summary>
public static class RivalsArt
{
    /// <summary>Deine eigene Farbe in allen Balken.</summary>
    public static readonly Color You = new("d5d3c8");
    static readonly Dictionary<string, Texture2D?> _pictures = new();
    static Dictionary<string, Color>? _colors;

    public static Color ColorOf(RivalInfo r)
    {
        if (_colors == null)
        {
            _colors = new();
            foreach (var (id, hex) in JsonSerializer.Deserialize<Dictionary<string, string>>(FileAccess.GetFileAsString("res://game/pixel/firmen.json"))!) _colors[id] = new Color(hex);
        }
        return _colors.GetValueOrDefault(r.Id, new Color("6d7b86"));
    }

    /// <summary>Firmenzeichen, 32 x 32 Bildpunkte. Null = du selbst.</summary>
    public static Texture2D? Sign(RivalInfo? r) => Load($"firma_{r?.Id ?? "du"}");
    /// <summary>Dasselbe in 16 x 16, für Schilder auf der Karte.</summary>
    public static Texture2D? SmallSign(RivalInfo r) => Load($"firma_{r.Id}", 16);
    /// <summary>Firmensitz.</summary>
    public static Texture2D? House(RivalInfo r) => Load($"firma_{r.Id}_gross");
    public static Texture2D? Picture(FactionInfo f, bool big) => Load($"gruppe_{f.Id}{(big ? "_gross" : "")}");

    /// <summary>Halb so groß, für die Meldungen.</summary>
    public static Texture2D? Tiny(FactionInfo f) => Load($"gruppe_{f.Id}", 40);

    static Texture2D? Load(string name, int shrink = 0)
    {
        string key = $"{name}/{shrink}";
        if (_pictures.TryGetValue(key, out var known)) return known;
        var bytes = FileAccess.GetFileAsBytes($"res://game/ui/ansehen/{name}.png");
        Texture2D? made = null;
        var img = new Image();
        if (bytes.Length > 0 && img.LoadPngFromBuffer(bytes) == Error.Ok)
        {
            img.Convert(Image.Format.Rgba8);
            if (shrink > 0) while (img.GetWidth() > shrink) img = Halved(img); // Mittelwert, sonst fallen dünne Linien weg
            made = ImageTexture.CreateFromImage(img);
        }
        return _pictures[key] = made;
    }

    static Image Halved(Image from)
    {
        var to = Image.CreateEmpty(from.GetWidth() / 2, from.GetHeight() / 2, false, Image.Format.Rgba8);
        for (int y = 0; y < to.GetHeight(); y++)
            for (int x = 0; x < to.GetWidth(); x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int k = 0; k < 4; k++) { var c = from.GetPixel(x * 2 + k % 2, y * 2 + k / 2); r += c.R * c.A; g += c.G * c.A; b += c.B * c.A; a += c.A; }
                to.SetPixel(x, y, a == 0 ? new Color(0, 0, 0, 0) : new Color(r / a, g / a, b / a, a / 4));
            }
        return to;
    }

    public static string PowerText(RivalInfo r)
    {
        var kinds = new List<string>();
        foreach (var c in r.Power) kinds.Add(Low(c switch { PowerClass.Coal => T("Kohle"), PowerClass.OilGas => T("Öl und Gas"), PowerClass.Green => T("Wind und Sonne"), PowerClass.Nuclear => T("Atomkraft", "Quelle"), _ => T("neuer Technik") }));
        int more = r.PricePercent - 100;
        string price = more == 0 ? T("Preis wie üblich") : more > 0 ? T($"{more} % teurer als üblich") : T($"{-more} % billiger als üblich");
        string all = kinds.Count == 2 && r.Power[0] == PowerClass.OilGas ? T($"Öl, Gas und {kinds[1]}") : string.Join(T(" und "), kinds);
        return T($"Strom aus {all}, {price}");
    }
}
