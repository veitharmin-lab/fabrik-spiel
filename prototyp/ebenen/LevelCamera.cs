using System;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>
/// Eine Kamera für alle Ebenen. Sie kennt nur eine Welt in Feldern der Fabrik, vom ganzen Land bis zur einzelnen Pumpe, und keine Ebene, zu der sie zurückspringen müsste.
/// </summary>
public sealed class LevelCamera
{
    public const double Slant = (double)WorldView.TileW / WorldView.TileH; // ein Feld ist breiter als hoch
    /// <summary>Ab hier (Bildschirmpunkte je Feld) sieht man die Region und die Fabrik.</summary>
    public const double RegionFrom = 1.6, FactoryFrom = 17;
    public const double Closest = 110;

    public double X, Y, Scale = 0.2;
    public Vector2 Screen = new(1600, 900);
    (double x, double y, double scale, double time, double fromX, double fromY, double fromScale)? _flight;
    double _flown;

    public bool Flying => _flight != null;
    public Level Level => Scale < RegionFrom ? Level.Country : Scale < FactoryFrom ? Level.Region : Level.Factory;
    public double Widest => Math.Min(Screen.X / Probe.MapTiles.X, Screen.Y * Slant / Probe.MapTiles.Y);

    public Vector2 ToScreen(double x, double y) => new((float)((x - X) * Scale + Screen.X / 2), (float)((y - Y) * Scale / Slant + Screen.Y / 2));
    public (double x, double y) ToWorld(Vector2 p) => (X + (p.X - Screen.X / 2) / Scale, Y + (p.Y - Screen.Y / 2) * Slant / Scale);

    public void Drag(Vector2 by) { _flight = null; X -= by.X / Scale; Y -= by.Y * Slant / Scale; Bound(); }

    /// <param name="hold">Diese Stelle der Welt soll im Bild bleiben. Beim Hineinzoomen rückt sie zur Mitte, damit man bei seinem Objekt ankommt.</param>
    public void Zoom(double factor, Vector2 mouse, (double x, double y)? hold = null)
    {
        double next = Math.Clamp(Scale * factor, Widest, Closest);
        if (hold is var (hx, hy) && factor > 1)
        {
            var at = ToScreen(hx, hy);
            double pull = Math.Pow(next / Scale, -0.9), ox = (at.X - Screen.X / 2) * pull, oy = (at.Y - Screen.Y / 2) * pull;
            (_flight, Scale) = (null, next);
            (X, Y) = (hx - ox / Scale, hy - oy * Slant / Scale);
        }
        else
        {
            var (wx, wy) = ToWorld(mouse);
            (_flight, Scale) = (null, next);
            X = wx - (mouse.X - Screen.X / 2) / Scale; Y = wy - (mouse.Y - Screen.Y / 2) * Slant / Scale;
        }
        Bound();
    }

    public void JumpTo(double x, double y, double scale) { _flight = null; (X, Y, Scale) = (x, y, Math.Clamp(scale, Widest, Closest)); Bound(); }

    /// <summary>Fliegt hin, je weiter der Weg, desto länger, und dazwischen weit genug hinaus, dass man sieht, wohin es geht.</summary>
    public void FlyTo(double x, double y, double scale)
    {
        scale = Math.Clamp(scale, Widest, Closest);
        double way = Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y)) * Math.Min(Scale, scale) / Screen.X, zoom = Math.Abs(Math.Log2(scale / Scale));
        _flight = (x, y, scale, Math.Clamp(0.35 + zoom * 0.16 + Math.Log2(1 + way) * 0.35, 0.35, 2.6), X, Y, Scale);
        _flown = 0;
    }

    public void Step(double delta)
    {
        if (_flight is not { } f) return;
        _flown = Math.Min(1, _flown + delta / f.time);
        double t = _flown * _flown * (3 - 2 * _flown);
        double dx = f.x - f.fromX, dy = f.y - f.fromY, far = Math.Sqrt(dx * dx + dy * dy);
        // Bogen: In der Mitte so weit draußen, dass Anfang und Ziel zugleich ins Bild passen
        double both = Screen.X * 0.6 / Math.Max(1, far), low = Math.Min(f.scale, f.fromScale), dip = both < low ? Math.Log(both / low) * 4 * t * (1 - t) : 0;
        Scale = Math.Max(Widest, Math.Exp(Math.Log(f.fromScale) * (1 - t) + Math.Log(f.scale) * t + dip));
        // Beim Hineinzoomen zuerst hin, beim Hinauszoomen zuerst hoch, sonst rast der Boden vorbei
        double go = Weight(t, f.scale / f.fromScale);
        (X, Y) = (f.fromX + dx * go, f.fromY + dy * go);
        if (_flown >= 1) { _flight = null; (X, Y, Scale) = (f.x, f.y, f.scale); }
        Bound();
    }
    static double Weight(double t, double k) => Math.Abs(k - 1) < 0.01 ? t : Math.Clamp((1 - Math.Pow(k, -t)) / (1 - 1 / k), 0, 1);

    void Bound()
    {
        // Die Mitte bleibt auf der Karte. Ganz draußen liegt das Land genau in der Mitte
        double w = Math.Max(0, Probe.MapTiles.X / 2 - Screen.X / 2 / Scale), h = Math.Max(0, Probe.MapTiles.Y / 2 - Screen.Y * Slant / 2 / Scale);
        X = Math.Clamp(X, Probe.MapTiles.X / 2 - w, Probe.MapTiles.X / 2 + w); Y = Math.Clamp(Y, Probe.MapTiles.Y / 2 - h, Probe.MapTiles.Y / 2 + h);
    }
}
