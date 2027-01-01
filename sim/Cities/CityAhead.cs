namespace Fabrik.Sim;

// Vorschau: Was ändert das nächste Level, und woran hängt es gerade? Liest nur, am Spiel ändert es nichts.

/// <summary>Was zuerst behoben werden muss, damit die Stadt ihr nächstes Level erreicht.</summary>
public enum LevelNeed : byte
{
    None,   // nichts, sie ist auf dem Weg oder fertig
    Cable,  // es kommt noch kein Kabel an
    Light,  // ihr fehlt schon jetzt Strom
    Coal,   // die Industriestadt bekommt keine Kohle
    Air,    // beim Kurort steht ein Schornstein zu nah
    Wire,   // Strom wäre da, aber die Kabel zu ihr sind voll
    Power,  // dafür muss mehr Strom her, siehe LacksKw
    Calm,   // Wind und Öl reichen auf Dauer nicht für mehr
    Night,  // mit Sonne: durch die Nacht reicht es nicht
    Wait,   // auf Dauer ist genug da, nur gerade nicht
}

/// <summary>Was sich bis zum nächsten Level ändert, gerechnet von dem Strom aus, den sie am Tag jetzt hat.</summary>
/// <param name="Level">Das nächste Level, mit seinem Haus an der Schwelle</param>
/// <param name="AtKw">Dort beginnt es: so viel braucht sie dann am Tag</param>
/// <param name="ReserveKw">So viel muss dafür zusätzlich frei sein, nur bei Städten, die Reserve wollen</param>
/// <param name="MoreKw">So viel mehr Strom nimmt sie dann am Tag</param>
/// <param name="MoreEveningKw">und so viel mehr am Abend</param>
/// <param name="MoreCoal">So viel mehr Kohle will sie dann, in Stück pro Sekunde. Mit dem letzten Haus braucht sie gar keine mehr, dann steht hier null</param>
/// <param name="Once">Einmal beim Aufstieg, in $</param>
/// <param name="MorePerMinute">Höchstens so viel zahlt sie danach am Tag mehr, in $ pro Minute. Wurde der Strom vorher schon billig verkauft, ist es weniger.</param>
/// <param name="LacksKw">So viel Strom muss dafür noch her, null, wenn er reicht</param>
public readonly record struct LevelAhead(int Level, int AtKw, int ReserveKw, int MoreKw, int MoreEveningKw, double MoreCoal, long Once, long MorePerMinute, int LacksKw, LevelNeed Need);

public sealed partial class City
{
    /// <summary>
    /// Ohne Kabel und solange der Bau aus einem anderen Grund ruht, kennt ReachKw nur, was sie schon hat. Dann zählt, was im Netz am Tag übrig ist:
    /// Sonst hieße es, es fehle Strom, obwohl nur ein Kabel, Kohle oder saubere Luft fehlt.
    /// </summary>
    int CouldReachKw(World w) => !Connected ? w.SpareByDayKw(this) : !Lit ? Gets(DayKw) : Held ? Math.Max(ReachKw, DayKw + w.SpareByDayKw(this)) : ReachKw;

    /// <summary>So viel von diesem Bedarf bekommt sie. Im Dunkeln zählt nur, was ankommt, auch nachts: Mehr geben die Kraftwerke am Tag nicht her.</summary>
    int Gets(int kw) => !Connected ? 0 : Lit ? kw : Math.Min(kw, SuppliedKw);

    /// <summary>Das nächste Level. Null, wenn sie fertig gebaut ist.</summary>
    public LevelAhead? Ahead(World w)
    {
        if (Built) return null;
        int then = ToNextLevel().Then, at = KwOf(then, 100), now = Gets(DayKw), lacks = Math.Max(0, NextLevelNeedsKw - CouldReachKw(w));
        int atEvening = KwOf(then, Math.Max(100, Type.EveningPercent));
        double coal = then == MaxSteps ? 0 : (long)(at - now) * Type.CoalGramsPerMw / 1e6;
        return new(LevelAt(then), at, NextLevelNeedsKw - at, at - now, atEvening - Gets(EveningKw), coal, LevelBonusAt(at), World.IncomeAt(at, Plan.DollarsPerMwh) - World.IncomeAt(now, Plan.DollarsPerMwh), lacks, NeedFor(lacks));
    }

    LevelNeed NeedFor(int lacks) => Limit switch
    {
        CityLimit.Done => LevelNeed.None,
        CityLimit.NoCable => LevelNeed.Cable,
        CityLimit.NoPower => LevelNeed.Light,
        CityLimit.NoCoal => LevelNeed.Coal,
        CityLimit.Soot => LevelNeed.Air,
        CityLimit.NoWind => LevelNeed.Calm,
        CityLimit.NoNight => LevelNeed.Night,
        _ when lacks > 0 => CableShort ? LevelNeed.Wire : LevelNeed.Power,
        CityLimit.None => LevelNeed.None,
        _ => LevelNeed.Wait,
    };

    /// <summary>So weit käme sie mit so viel Strom am Tag, Haus für Haus wie in GrowsToKw und mit ihrer Reserve. Ist es weniger, als sie schon braucht: So viel davon bliebe hell.</summary>
    public int LevelWith(int kw)
    {
        int level = 1, steps = Steps;
        if (kw < DayKw) { while (KwAtLevel(level + 1) <= kw) level++; return level; }
        foreach (int area in Coming()) { if (WithReserve(KwOf(steps, 100)) > kw || KwOf(steps + area, 100) > kw) break; steps += area; }
        return LevelAt(steps);
    }
}

public sealed partial class World
{
    /// <summary>Im Netz dieser Stadt am Tag noch frei. Nachts ist es mehr, aber das holen sich die Städte morgens zurück. Ohne Kabel zählt, was es überhaupt gibt. Mit Sonne steckt der ganze Tag schon in NetSpareKw.</summary>
    public int SpareByDayKw(City c)
    {
        int Later(City one) { int kw = 0; foreach (var o in _cities) if (!o.OnSun && o.Connected && SameNet(o, one)) kw += o.NeedKw - o.DemandKw; return kw; }
        if (c.Connected) return Math.Max(0, c.NetSpareKw - Later(c));
        int spare = c.NetSpareKw;
        foreach (var o in _cities) if (o.Connected && _cities.Find(first => SameNet(first, o)) == o) spare -= Math.Min(o.NetSpareKw, Later(o)); // jedes Netz einmal
        return Math.Max(0, spare);
    }
}
