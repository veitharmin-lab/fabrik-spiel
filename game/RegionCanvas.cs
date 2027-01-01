using System;
using System.Collections.Generic;
using Godot;

namespace Fabrik;

/// <summary>
/// Verkleinerte Bilder für die Regionsansicht, auf dem Prozessor gemalt und ohne Szene, darf also im Hintergrund laufen.
/// Ein Bildpunkt hier sind 12,5 x 12,5 Einheiten, ein Feld ist damit 5,12 x 4 Bildpunkte groß.
/// </summary>
public sealed class RegionCanvas(int width, int height)
{
    public const float Dot = 12.5f;
    public readonly int Width = width, Height = height;
    public readonly byte[] Rgba = new byte[width * height * 4];

    /// <summary>Verkleinertes Atlasbild, Farbe schon mit der Deckung malgenommen. Offset in Einheiten wie bei Sprite.</summary>
    public sealed record Small(int Width, int Height, Vector2 Offset, Color[] Dots);

    public void Clear() => Array.Clear(Rgba);

    /// <summary>Legt ein Bild darüber. origin in Einheiten ab der linken oberen Ecke dieser Leinwand.</summary>
    public void Put(Small s, Vector2 origin, Color? tint = null)
    {
        var at = (origin + s.Offset) / Dot;
        int left = Mathf.RoundToInt(at.X), top = Mathf.RoundToInt(at.Y);
        var paint = tint ?? Colors.White;
        for (int y = Math.Max(0, -top); y < s.Height && top + y < Height; y++)
            for (int x = Math.Max(0, -left); x < s.Width && left + x < Width; x++)
            {
                var c = s.Dots[y * s.Width + x];
                if (c.A <= 0.004f) continue;
                int i = ((top + y) * Width + left + x) * 4;
                float under = Rgba[i + 3] / 255f * (1 - c.A), all = c.A + under;
                Rgba[i] = Mix(c.R * paint.R, Rgba[i]); Rgba[i + 1] = Mix(c.G * paint.G, Rgba[i + 1]); Rgba[i + 2] = Mix(c.B * paint.B, Rgba[i + 2]);
                Rgba[i + 3] = (byte)(all * 255 + 0.5f);
                byte Mix(float over, byte old) => (byte)(Math.Clamp((over + old / 255f * under) / all, 0, 1) * 255 + 0.5f);
            }
    }

    /// <summary>Mit kleineren Fassungen für das ganz weite Herauszoomen, sonst flimmert es.</summary>
    public Image ToImage()
    {
        var img = Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, Rgba);
        img.GenerateMipmaps();
        return img;
    }

    /// <summary>Verkleinert Atlasbilder und merkt sie sich. Nie aus zwei Threads zugleich benutzen.</summary>
    public sealed class Shrinker
    {
        const float Step = Dot / Atlas.Scale; // so viele Bildpixel des Atlas werden einer
        readonly byte[] _atlas;
        readonly int _width;
        readonly Dictionary<Sprite, Small> _known = new();

        public Shrinker()
        {
            var img = Atlas.ReadImage("atlas.png");
            img.Convert(Image.Format.Rgba8);
            (_atlas, _width) = (img.GetData(), img.GetWidth());
        }

        public Small Of(in Sprite s)
        {
            if (_known.TryGetValue(s, out var known)) return known;
            int sx = (int)s.Source.Position.X, sy = (int)s.Source.Position.Y, sw = (int)s.Source.Size.X, sh = (int)s.Source.Size.Y;
            int w = Mathf.CeilToInt(sw / Step), h = Mathf.CeilToInt(sh / Step);
            var dots = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int x0 = (int)(x * Step), x1 = (int)((x + 1) * Step), y0 = (int)(y * Step), y1 = (int)((y + 1) * Step);
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int py = y0; py < Math.Min(y1, sh); py++)
                        for (int px = x0; px < Math.Min(x1, sw); px++)
                        {
                            int i = ((sy + py) * _width + sx + px) * 4;
                            float alpha = _atlas[i + 3] / 255f;
                            r += _atlas[i] * alpha; g += _atlas[i + 1] * alpha; b += _atlas[i + 2] * alpha; a += alpha;
                        }
                    float n = (x1 - x0) * (y1 - y0);
                    dots[y * w + x] = new Color(r / n / 255, g / n / 255, b / n / 255, a / n);
                }
            return _known[s] = new Small(w, h, s.Offset, dots);
        }

        /// <summary>Ein einzelnes Bild als Textur, etwa für Kraftwerke.</summary>
        public ImageTexture Texture(in Sprite s)
        {
            var small = Of(s);
            var c = new RegionCanvas(small.Width, small.Height);
            c.Put(small, -s.Offset);
            return ImageTexture.CreateFromImage(c.ToImage());
        }

        /// <summary>Mehrere Lagen als eine Textur, etwa Gehäuse, Halde und Schaufelrad einer Mine. Dazu, wo ihre linke obere Ecke liegt.</summary>
        public (ImageTexture Picture, Vector2 Offset) Texture(params Sprite[] layers)
        {
            Vector2 from = layers[0].Offset, to = from;
            foreach (var s in layers) { var small = Of(s); from = from.Min(s.Offset); to = to.Max(s.Offset + new Vector2(small.Width, small.Height) * Dot); }
            var c = new RegionCanvas(Mathf.CeilToInt((to.X - from.X) / Dot), Mathf.CeilToInt((to.Y - from.Y) / Dot));
            foreach (var s in layers) c.Put(Of(s), -from);
            return (ImageTexture.CreateFromImage(c.ToImage()), from);
        }
    }
}
