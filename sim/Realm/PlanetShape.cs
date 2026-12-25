namespace Fabrik.Sim;

/// <summary>
/// Die ganze Welt als eine Funktion: Zu jedem Ort auf der Kugel gibt sie Höhe, Gebirge und Feuchtigkeit. Land, Kontinent und Planet sind nur
/// verschieden große Ausschnitte daraus, deshalb passt die Küste des Landes in den Kontinent und dessen Umriss auf die Kugel.
/// Rechnet wie der Kartengenerator nur mit + - * / und Wurzel.
/// </summary>
public sealed class PlanetShape
{
    public const double Radius = 6371, KmPerDegree = 111.2;
    readonly ulong _seed;

    public readonly record struct Spot(double X, double Y, double Z);
    /// <summary>Mitte und Größe eines Kontinents. Der erste ist der, auf dem alles anfängt.</summary>
    public readonly record struct Mass(double Lon, double Lat, double RadiusKm, Spot At);
    public readonly IReadOnlyList<Mass> Masses;

    public PlanetShape(int seed, Climate home)
    {
        _seed = Rng.Mix((uint)seed ^ 0x504C414E4554UL << 8);
        Masses = Spread(new Rng(_seed), home);
    }

    /// <summary>Kontinente mit genug Meer dazwischen, einer davon im Eis.</summary>
    static List<Mass> Spread(Rng rng, Climate home)
    {
        int count = Layers.Planet.Places;
        for (double gap = 1.0; ; gap *= 0.97)
        {
            var all = new List<Mass>();
            // Die Heimat liegt dort, wo es ihr Klima gibt
            double lat = (home == Climate.Desert ? rng.Range(22, 30) : rng.Range(38, 48)) * (rng.Unit() < 0.7 ? 1 : -1);
            all.Add(Make(rng.Range(-30, 30), lat, 1650));
            for (int i = 0; i < 400 && all.Count < count; i++)
            {
                bool ice = all.Count == 1;
                double north = lat > 0 ? -1 : 1;
                var m = Make(rng.Range(-180, 180), ice ? north * rng.Range(66, 74) : rng.Range(-48, 58), ice ? 1700 : rng.Range(2000, 2900));
                if (all.All(o => Between(o.At, m.At) > (o.RadiusKm + m.RadiusKm) * gap + 600)) all.Add(m);
            }
            if (all.Count == count) return all;
        }
        static Mass Make(double lon, double lat, double r) => new(lon, lat, r, On(lon, lat));
    }

    /// <summary>Punkt auf der Einheitskugel.</summary>
    public static Spot On(double lon, double lat)
    {
        var (sy, cy) = SinCos(lat); var (sx, cx) = SinCos(lon);
        return new(cy * sx, sy, cy * cx);
    }

    /// <summary>Sinus und Kosinus von Grad als Reihe, auf jedem Rechner gleich.</summary>
    public static (double Sin, double Cos) SinCos(double degrees)
    {
        double turns = Math.Floor(degrees / 360 + 0.5), d = (degrees - turns * 360) * (Math.PI / 180);
        bool flip = false;
        if (d > Math.PI / 2) { d = Math.PI - d; flip = true; } else if (d < -Math.PI / 2) { d = -Math.PI - d; flip = true; }
        double q = d * d;
        double s = d * (1 - q / 6 * (1 - q / 20 * (1 - q / 42 * (1 - q / 72 * (1 - q / 110)))));
        double c = Math.Sqrt(Math.Max(0, 1 - s * s));
        return (s, flip ? -c : c);
    }

    /// <summary>Entfernung in km, gerade durch die Kugel gemessen und wieder auf den Bogen gebracht. Genau genug bis etwa ein Viertel der Welt.</summary>
    static double Between(Spot a, Spot b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z, half = Math.Sqrt(dx * dx + dy * dy + dz * dz) / 2, h2 = half * half;
        return 2 * Radius * half * (1 + h2 / 6 * (1 + h2 * 9 / 20 * (1 + h2 * 25 / 42 * (1 + h2 * 49 / 72))));
    }

    double Lattice(int x, int y, int z, ulong part) => (Rng.Mix(part ^ Rng.Mix((ulong)(uint)x << 32 | (uint)y) + (ulong)(uint)z * 0x9E3779B97F4A7C15) >> 11) * (1.0 / (1UL << 53));

    double Value(Spot p, double km, ulong part)
    {
        double k = Radius / km, x = p.X * k + 91.7, y = p.Y * k + 47.3, z = p.Z * k + 13.1;
        double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z);
        int ix = (int)fx, iy = (int)fy, iz = (int)fz;
        double u = x - fx, v = y - fy, w = z - fz;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w);
        ulong s = Rng.Mix(_seed + part);
        double Plane(int k2)
        {
            double a = Lattice(ix, iy, k2, s), b = Lattice(ix + 1, iy, k2, s), c = Lattice(ix, iy + 1, k2, s), d = Lattice(ix + 1, iy + 1, k2, s);
            double top = a + (b - a) * u, low = c + (d - c) * u;
            return top + (low - top) * v;
        }
        double n = Plane(iz), f = Plane(iz + 1);
        return n + (f - n) * w;
    }

    /// <summary>Über 0 ist Land. fine ist die kleinste Form in km, die noch zählt.</summary>
    public double Height(Spot p, double fine)
    {
        double mask = -1;
        foreach (var m in Masses) mask = Math.Max(mask, 1 - Between(p, m.At) / m.RadiusKm);
        double h = Math.Min(mask * 1.15, 0.6) - 0.02, amp = 0.78;
        ulong part = 1;
        for (double km = 3400; km > fine; km *= 0.5, amp *= 0.6) h += amp * (Value(p, km, part++) - 0.5);
        return h;
    }

    /// <summary>0 bis 1, hohe Werte bilden Gebirgsketten.</summary>
    public double Ridge(Spot p, double coarse, double fine)
    {
        double sum = 0, amp = 1, total = 0;
        ulong part = 100;
        for (double km = coarse; km > fine; km *= 0.5, amp *= 0.62)
        {
            double r = 1 - Math.Abs(Value(p, km, part++) * 2 - 1);
            sum += amp * r * r; total += amp;
        }
        return total == 0 ? 0 : sum / total;
    }

    /// <summary>0 trocken bis 1 feucht.</summary>
    public double Wet(Spot p, double coarse, double fine)
    {
        double sum = 0, amp = 1, total = 0;
        ulong part = 200;
        for (double km = coarse; km > fine; km *= 0.5, amp *= 0.55) { sum += amp * Value(p, km, part++); total += amp; }
        return total == 0 ? 0.5 : sum / total;
    }
}
