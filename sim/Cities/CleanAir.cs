namespace Fabrik.Sim;

// Reine Luft um einen Kurort. Prüfung und Anzeige nehmen dieselbe Zone, damit man genau den Abstand sieht, den die Stadt verlangt.

/// <summary>Rechteck um den Grundriss einer Stadt, in dem kein Schornstein stehen darf. In Feldern, gemessen von Rand zu Rand.</summary>
public readonly record struct CleanZone(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    /// <summary>Ragt etwas mit dieser Ecke und Kantenlänge hinein? Wer nur mit der Kante anliegt, steht draußen.</summary>
    public bool Touches(int x, int y, int size) => x < Right && x + size > X && y < Bottom && y + size > Y;
}

public static class CleanAir
{
    /// <summary>Hat einen Schornstein, der rußt: Kohle- und Ölkraftwerke. Dieselgeneratorfarm und Schmelzofen stören niemanden.</summary>
    public static bool HasChimney(EntityKind k) => k is EntityKind.Plant or EntityKind.Plant2 or EntityKind.OilPlant;
}

public sealed partial class City
{
    /// <summary>Hier duldet sie kein Kraftwerk mit Schornstein. Nichts bei Städten, denen Rauch egal ist.</summary>
    public CleanZone? CleanZone => SmokeRadius is > 0 and var r ? new(Layout.X - r, Layout.Y - r, Layout.Width + 2 * r, Layout.Height + 2 * r) : null;

    /// <summary>Stünde ein Schornstein mit dieser Ecke und Kantenlänge näher am Grundriss, als sie es duldet?</summary>
    public bool IsNear(int x, int y, int size) => CleanZone is { } zone && zone.Touches(x, y, size);
    internal bool IsNear(Source p) => IsNear(p.X, p.Y, p.Size);
}
