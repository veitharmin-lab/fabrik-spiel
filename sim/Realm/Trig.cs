namespace Fabrik.Sim;

/// <summary>Sinus und Rauschen nur mit ganzen Zahlen, damit Wetter und Sonne auf jedem Rechner gleich sind.</summary>
internal static class Fixed
{
    public const int One = 1024;
    static readonly short[] Quarter = MakeQuarter();
    static short[] MakeQuarter()
    {
        var t = new short[257];
        for (int i = 0; i <= 256; i++) t[i] = (short)Math.Round(Math.Sin(i * Math.PI / 512) * One); // auf ganze Tausendstel gerundet, Unterschiede in der 15. Stelle fallen weg
        return t;
    }

    /// <summary>Sinus, eine volle Runde sind 1000, Ergebnis -1024 bis 1024.</summary>
    public static int Sin(int permille)
    {
        int a = (int)(((long)permille % 1000 + 1000) % 1000 * One / 1000);
        return a < 256 ? Quarter[a] : a < 512 ? Quarter[512 - a] : a < 768 ? -Quarter[a - 512] : -Quarter[1024 - a];
    }
    public static int Cos(int permille) => Sin(permille + 250);

    static int At(ulong seed, int x, int y, int z) => (int)(Rng.Mix(seed ^ Rng.Mix((ulong)(uint)x << 32 | (uint)y) ^ (ulong)(uint)z * 0x9E3779B97F4A7C15) >> 54);

    static int Smooth(int f) => (int)((long)f * f * (3 * One - 2 * f) >> 20);

    /// <summary>Weiches Rauschen von 0 bis 1023. Orte in Tausendvierundzwanzigsteln. Mit period schließt sich x zum Ring.</summary>
    public static int Noise(ulong seed, long x, long y, long z, int period = 0)
    {
        int ix = (int)(x >> 10), iy = (int)(y >> 10), iz = (int)(z >> 10);
        int fx = Smooth((int)(x & 1023)), fy = Smooth((int)(y & 1023)), fz = Smooth((int)(z & 1023));
        int X(int i) => period == 0 ? i : ((i % period) + period) % period;
        int x0 = X(ix), x1 = X(ix + 1);
        int Plane(int k)
        {
            int a = At(seed, x0, iy, k), b = At(seed, x1, iy, k), c = At(seed, x0, iy + 1, k), d = At(seed, x1, iy + 1, k);
            int top = a + ((b - a) * fx >> 10), low = c + ((d - c) * fx >> 10);
            return top + ((low - top) * fy >> 10);
        }
        int p = Plane(iz), q = Plane(iz + 1);
        return p + ((q - p) * fz >> 10);
    }
}
