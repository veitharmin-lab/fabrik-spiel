using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>Ein Bild, das bei jedem Zoom taugt: nah mit scharfen Pixeln, weit weg mit kleineren Fassungen. Maße in Einheiten, ein Feld ist 64 x 50 groß.</summary>
public sealed record Picture(Texture2D Texture, Vector2 Offset, Vector2 Size)
{
    public void Draw(CanvasItem on, Vector2 at, Color? tint = null) => on.DrawTextureRect(Texture, new Rect2(at + Offset, Size), false, tint);
}

/// <summary>Bilder aus dem Atlas des Spiels und die vier neuen Maschinen, jedes mit eigener Textur.</summary>
public static class Pictures
{
    const int Edge = 2; // leerer Rand, damit beim Verkleinern nichts abgeschnitten aussieht
    static readonly Dictionary<string, Picture> Known = new();
    static readonly Image Atlases = Rgba(Atlas.ReadImage("atlas.png")), Realm = Rgba(Atlas.ReadImage("ebenen/ebenen.png")), Own = Rgba(ReadOwn());
    static readonly Dictionary<string, float[]> OwnIndex = JsonSerializer.Deserialize<Dictionary<string, float[]>>(FileAccess.GetFileAsString("res://prototyp/ebenen/bilder/teile.json"))!;

    static Image Rgba(Image i) { i.Convert(Image.Format.Rgba8); return i; }
    static Image ReadOwn()
    {
        var img = new Image();
        if (img.LoadPngFromBuffer(FileAccess.GetFileAsBytes("res://prototyp/ebenen/bilder/teile.png")) is var err && err != Error.Ok) throw new InvalidOperationException($"teile.png lässt sich nicht laden: {err}");
        return img;
    }

    public static ShaderMaterial Material() => new() { Shader = GD.Load<Shader>("res://game/pixel/region.gdshader") };

    /// <summary>Bild des Atlas oder eine der neuen Maschinen.</summary>
    public static Picture Named(string name)
    {
        if (Known.TryGetValue(name, out var p)) return p;
        if (OwnIndex.TryGetValue(name, out var r)) return Known[name] = Cut(Own, new Rect2(r[0], r[1], r[2], r[3]), new Vector2(r[4], r[5]) * Atlas.Scale, Atlas.Scale);
        var s = Atlas.Named(name);
        return Known[name] = Cut(Atlases, s.Source, s.Offset, Atlas.Scale);
    }
    public static bool Exists(string name) => OwnIndex.ContainsKey(name) || Atlas.Find(name) != null;

    /// <summary>Bild von der Landkarte. Ein Bildpunkt dort sind 6,25 Felder.</summary>
    public static Picture OfMap(Sprite s, string key) => Known.TryGetValue(key, out var p) ? p : Known[key] = Cut(Realm, s.Source, s.Offset * MapDot, MapDot);
    public const float MapDot = Probe.CellTiles * WorldView.TileW / RealmArt.CellW;

    static Picture Cut(Image from, Rect2 part, Vector2 offset, float scale)
    {
        var (w, h) = ((int)part.Size.X, (int)part.Size.Y);
        var img = Image.CreateEmpty(w + 2 * Edge, h + 2 * Edge, false, Image.Format.Rgba8);
        img.BlitRect(from, new Rect2I((int)part.Position.X, (int)part.Position.Y, w, h), new Vector2I(Edge, Edge));
        img.FixAlphaEdges();
        img.GenerateMipmaps();
        return new(ImageTexture.CreateFromImage(img), offset - Vector2.One * Edge * scale, new Vector2(w + 2 * Edge, h + 2 * Edge) * scale);
    }
}
