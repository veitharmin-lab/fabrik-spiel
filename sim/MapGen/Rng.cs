namespace Fabrik.Sim;

/// <summary>
/// Eigener Zufall statt System.Random, damit ein Seed auf jedem Rechner und nach jedem .NET-Update dieselbe Karte ergibt.
/// Aus demselben Grund rechnet der Generator nur mit + - * / und Wurzel, nie mit Sinus oder Potenzen.
/// </summary>
internal sealed class Rng(ulong state)
{
    ulong _s = state;

    public static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15;
        z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9;
        z = (z ^ z >> 27) * 0x94D049BB133111EB;
        return z ^ z >> 31;
    }

    public ulong Next() { ulong r = Mix(_s); _s += 0x9E3779B97F4A7C15; return r; }
    public double Unit() => (Next() >> 11) * (1.0 / (1UL << 53));
    /// <summary>Beide Grenzen eingeschlossen.</summary>
    public int Int(int min, int max) => min + (int)(Next() % (ulong)(max - min + 1));
    public int Int(Span r) => Int((int)r.Min, (int)r.Max);
    public double Range(double min, double max) => min + Unit() * (max - min);

    /// <summary>Zufällige Richtung mit Länge 1.</summary>
    public (double X, double Y) Direction()
    {
        while (true)
        {
            double x = Unit() * 2 - 1, y = Unit() * 2 - 1, l = x * x + y * y;
            if (l is > 1 or < 0.01) continue;
            l = Math.Sqrt(l);
            return (x / l, y / l);
        }
    }
}

/// <summary>Weiches Rauschen von 0 bis 1.</summary>
internal sealed class Noise(ulong seed)
{
    double At(int x, int y) => (Rng.Mix(seed ^ Rng.Mix((ulong)(uint)x << 32 | (uint)y)) >> 11) * (1.0 / (1UL << 53));

    double Value(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y);
        int ix = (int)fx, iy = (int)fy;
        double u = x - fx, v = y - fy;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        double a = At(ix, iy), b = At(ix + 1, iy), c = At(ix, iy + 1), d = At(ix + 1, iy + 1);
        double top = a + (b - a) * u, low = c + (d - c) * u;
        return top + (low - top) * v;
    }

    /// <param name="scale">Größe der gröbsten Formen in Feldern</param>
    public double Fbm(double x, double y, double scale, int octaves)
    {
        x /= scale; y /= scale;
        double sum = 0, amp = 0.5, total = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Value(x, y); total += amp; amp *= 0.5;
            (x, y) = (1.6 * x + 1.2 * y + 13.7, 1.6 * y - 1.2 * x + 5.3); // gedreht, damit kein Raster sichtbar wird
        }
        return sum / total;
    }
}
