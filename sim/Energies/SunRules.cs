namespace Fabrik.Sim;

// Solar: alles aus Sand. Das Rätsel ist die Uhrzeit: Tagsüber ist viel da, nachts nichts. Alle Stellschrauben stehen hier.

/// <summary>
/// Die Sonne hängt nur an der Uhrzeit und am Biom. In der Region gibt es keine Wolken: Anders als der Wind ist sie auf die Minute
/// berechenbar. Anteile stehen in Zehntausendsteln vom Mittag, damit alles bei ganzen Zahlen bleibt.
/// </summary>
public static class SunRules
{
    public const int Full = 10_000;
    /// <summary>So lange bleibt sie gleich, im selben Takt wie der Wind. Sonst rechnete das Netz dauernd neu.</summary>
    public const int Hold = WindRules.Hold;
    /// <summary>Sonnenuntergang, in Ticks nach Sonnenaufgang. Dieselbe Uhr wie Licht und Städte (720 Tausendstel vom Tag), auf den Takt gerundet.</summary>
    public const int Sunset = (World.DayTicks / 1000 * 720 + Hold - 1) / Hold * Hold;
    /// <summary>So viel Prozent vom Mittag sind es im Schnitt über Tag und Nacht. Folgt aus dem Bogen, ein Test rechnet nach.</summary>
    public const int MeanPercent = 46;

    public const int ModuleKw = 3_000, CrystalKw = 6_000;
    /// <summary>Genau ein Kabel voll.</summary>
    public const int InverterKw = 20_000;
    /// <summary>Allein weht von allen Seiten Staub auf ein Modul. Jede Seite, an der ein anderes liegt, hält ihn ab.</summary>
    public const int AlonePercent = 80, SidePercent = 5;
    /// <summary>Ruß: So nah an einem Schornstein kommt so viel weniger an. Felder von Rand zu Rand.</summary>
    public const int SootReach = 12, SootPercent = 30;
    public const int DesertPercent = 100, ElsewherePercent = 90;

    public const double InverterPrice = 800, InverterGrowth = 1.1; public const int InverterCalm = 10;

    public const int MirrorKw = 4_000;          // Licht zur Mittagszeit
    public const int TowerReach = 24;           // Felder, Mitte zu Mitte
    public const int TowerGap = 3;              // so viele Felder um den Turm bleiben für Speicher und Wege frei
    public const int SeesWell = 85;             // Prozent. Beim Ziehen entstehen nur Spiegel, die mindestens so gut sehen
    /// <summary>Höhe des Turms gemessen am Spiegel: Je weiter weg, desto flacher das Licht und desto mehr Abstand braucht es.</summary>
    const int TowerHeights = 6;

    /// <summary>Höhe der Sonne als Anteil: null bei Auf- und Untergang, Full am Mittag, dazwischen ein Bogen (Näherung für den Sinus).</summary>
    public static int ArcAt(int dayTick)
    {
        dayTick = dayTick / Hold * Hold + Hold / 2;
        if (dayTick >= Sunset) return 0;
        long p = (long)dayTick * (Sunset - dayTick);
        return (int)(16 * p * Full / (5L * Sunset * Sunset - 4 * p));
    }

    /// <summary>Wie viel vom Licht eines Spiegels im Turm ankommt, je nach Himmelsrichtung vom Turm aus. Die Sonne steht im Süden, deshalb sind Spiegel im Norden am besten.</summary>
    /// <param name="dx">vom Turm zum Spiegel</param>
    public static int DirectionPercent(double dx, double dy)
    {
        double far = Math.Sqrt(dx * dx + dy * dy);
        if (far == 0) return 100;
        double south = dy / far; // -1 = genau im Norden, 0 = Osten oder Westen, 1 = genau im Süden
        return (int)Math.Round(south <= 0 ? 85 - 15 * south : 85 - 25 * south);
    }

    /// <summary>So viel Licht nimmt ein Spiegel davor weg, in Prozent.</summary>
    /// <param name="far">Abstand des hinteren Spiegels zum Turm</param>
    /// <param name="ahead">so weit steht der andere davor</param>
    /// <param name="aside">und so weit neben der Linie</param>
    public static double ShadePercent(double far, double ahead, double aside)
    {
        double need = far / TowerHeights; // bis zu diesem Abstand streift das Licht den vorderen
        if (ahead <= 0 || ahead >= need || aside >= 2) return 0;
        return 60 * (1 - aside / 2) * Math.Min(1, 2 * (1 - ahead / need));
    }
}
