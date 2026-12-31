namespace Fabrik.Sim;

/// <summary>
/// Wetter und Sonne über einem Brett. Beides hängt nur an Seed, Ort und Tick, steht also in keinem Spielstand und lässt sich vorhersagen.
/// Alles in Tausendsteln. Fronten ziehen von links nach rechts, jede Gegend ist also zu einer anderen Zeit dran.
/// </summary>
public sealed class Weather(int seed, BoardMap map)
{
    readonly ulong _seed = Rng.Mix((uint)seed ^ 0x57494E44UL << 16 ^ (ulong)map.Spec.Layer);
    readonly LayerSpec _spec = map.Spec;
    /// <summary>So lange braucht eine Front über die ganze Karte.</summary>
    int Crossing => _spec.Layer switch { Layer.Country => World.DayTicks * 3 / 5, Layer.Continent => World.DayTicks * 6 / 5, _ => World.DayTicks * 3 };
    /// <summary>So viele Fronten passen nebeneinander.</summary>
    int Waves => _spec.Layer == Layer.Planet ? 7 : 4;

    int Moving(int part, int x, int y, long tick, int waves, int slow)
    {
        long u = (long)x * 1024 * waves / _spec.Width - tick * 1024 * waves / Crossing;
        return Fixed.Noise(_seed + (ulong)part, u, (long)y * 1024 * waves / _spec.Height * 2 / 3 + part * 4096, tick * 128 / slow, _spec.Wraps ? waves : 0);
    }

    /// <summary>Wind von 0 bis 1000, im Schnitt etwa die Hälfte.</summary>
    public int Wind(int x, int y, long tick)
    {
        int n = (Moving(1, x, y, tick, Waves, 3000) * 3 + Moving(2, x, y, tick, Waves * 2, 2000)) / 4;
        return Math.Clamp((n - 512) * 235 / 100 + 500, 0, 1000);
    }

    /// <summary>Wolken von 0 bis 1000.</summary>
    public int Cloud(int x, int y, long tick)
    {
        int n = (Moving(3, x, y, tick, Waves, 4000) * 2 + Moving(4, x, y, tick, Waves * 2, 2500)) / 3;
        return Math.Clamp((n - 470) * 3, 0, 1000);
    }

    /// <summary>Gewitter gibt es nur in den dicksten Wolken.</summary>
    public bool Storm(int x, int y, long tick) => Cloud(x, y, tick) >= 640;

    /// <summary>Uhrzeit an diesem Ort. Weiter rechts geht die Sonne früher auf. Die Heimat hat dieselbe Zeit wie die Fabrik.</summary>
    public int LocalDayTick(int x, int dayTick) => (int)((((long)(x - HomeX) * _spec.ZoneTicks / _spec.Width + dayTick) % World.DayTicks + World.DayTicks) % World.DayTicks);

    int HomeX => map.Places.Count > 0 ? map.Places[0].X : _spec.Width / 2;

    const int Noon = 360; // Tausendstel des Tages, passend zum Licht im Spiel: Sonnenaufgang bei 0, Untergang bei 720
    public const int YearDays = 12;

    /// <summary>Wie weit die Sonne nach Norden (plus) oder Süden gewandert ist, in Grad mal 10. Nur auf dem Planeten gibt es Jahreszeiten.</summary>
    public int Season(long tick) => _spec.Layer != Layer.Planet ? 0 : 230 * Fixed.Sin((int)(tick % (YearDays * (long)World.DayTicks) * 1000 / (YearDays * (long)World.DayTicks))) / Fixed.One;

    /// <summary>Sonne ohne Wolken, 0 bis 1000.</summary>
    public int Sun(int x, int y, long tick, int dayTick)
    {
        int t = (int)((long)LocalDayTick(x, dayTick) * 1000 / World.DayTicks);
        int off = Math.Abs(t - Noon); off = Math.Min(off, 1000 - off); // Abstand zum Mittag
        int half = Noon, strong = 1000;
        if (_spec.Layer == Layer.Planet)
        {
            int lat = (int)(map.LatOf(y) * 10), sun = Season(tick);
            half = Math.Clamp(300 + (int)((long)lat * sun / 1200), 0, 620); // im Sommer länger, am Pol geht sie gar nicht unter
            strong = Math.Max(120, Fixed.Cos(Math.Abs(lat - sun) * 1000 / 3600) * 1000 / Fixed.One);
        }
        if (off >= half) return 0;
        return strong * Fixed.Cos(off * 250 / half) / Fixed.One;
    }

    /// <summary>Nacht ist, solange Sun nichts gibt. Eine zweite Rechnung für die Tageslänge gibt es nicht, danach malt auch die Vorschau.</summary>
    public bool IsNight(int x, int y, long tick, int dayTick) => Sun(x, y, tick, dayTick) == 0;

    /// <summary>Mitte des Starkwinds weit oben, als Zeile mal 1000. Sie wandert langsam hin und her.</summary>
    public int Jet(long tick) => _spec.Height * (180 + 640 * Fixed.Noise(_seed + 9, tick * 1024 / (World.DayTicks * 3 / 4), 0, 0) / 1023);

    /// <summary>Flut und Ebbe, 0 bis 1000. Die Welle läuft die Küste entlang, gegenüber ist es genau andersherum.</summary>
    public int Tide(int x, int y, long tick)
    {
        const int period = World.DayTicks * 517 / 1000;
        int phase = (int)(tick % period * 1000 / period) + x * 1000 / (_spec.Wraps ? _spec.Width : _spec.Width * 2 / 3) + y * 1000 / _spec.Height;
        return Math.Max(0, Fixed.Sin(phase)) * 1000 / Fixed.One;
    }

    // ---- Sonnensturm: nur auf dem Planeten, trifft lange Leitungen und füttert das Polarlicht ----

    const int StormLength = 200 * World.TicksPerSecond, StormEvery = World.DayTicks * 7 / 5;
    /// <summary>Stärke von 0 bis 1000.</summary>
    public int SolarStorm(long tick)
    {
        if (_spec.Layer != Layer.Planet) return 0;
        long part = tick / StormEvery, at = tick % StormEvery;
        int start = (int)(Rng.Mix(_seed + 77 + (ulong)part) % (StormEvery - StormLength));
        if (at < start || at >= start + StormLength) return 0;
        int edge = 20 * World.TicksPerSecond, inside = (int)Math.Min(at - start, start + StormLength - at);
        return Math.Min(1000, inside * 1000 / edge);
    }
    /// <summary>So viele Ticks bis zum nächsten Sturm, 0 = er tobt gerade.</summary>
    public long UntilStorm(long tick)
    {
        if (_spec.Layer != Layer.Planet) return long.MaxValue;
        for (long part = tick / StormEvery; ; part++)
        {
            long start = part * StormEvery + (long)(Rng.Mix(_seed + 77 + (ulong)part) % (StormEvery - StormLength));
            if (tick < start) return start - tick;
            if (tick < start + StormLength) return 0;
        }
    }
}
