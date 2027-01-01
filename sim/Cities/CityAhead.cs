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
/// <param name="MoreCoal">So viel mehr Kohle will sie dann, in Stück pro Sekunde</param>
/// <param name="Once">Einmal beim Aufstieg, in $</param>
/// <param name="MorePerMinute">Höchstens so viel zahlt sie danach am Tag mehr, in $ pro Minute. Wurde der Strom vorher schon billig verkauft, ist es weniger.</param>
/// <param name="LacksKw">So viel Strom muss dafür noch her, null, wenn er reicht</param>
public readonly record struct LevelAhead(int Level, int AtKw, int ReserveKw, int MoreKw, int MoreEveningKw, double MoreCoal, long Once, long MorePerMinute, int LacksKw, LevelNeed Need);

public sealed partial class City
{
    /// <summary>
    /// Ohne Kabel und solange der Bau aus einem anderen Grund ruht, kennt ReachKw nur, was sie schon hat. Dann zählt, was im Netz übrig ist:
    /// Sonst hieße es, es fehle Strom, obwohl nur ein Kabel, Kohle oder saubere Luft fehlt.
    /// </summary>
    int CouldReachKw => !Connected ? NetSpareKw : Held && Lit ? Math.Max(ReachKw, DayKw + NetSpareKw) : ReachKw;

    /// <summary>So viel bekommt sie am Tag. Im Dunkeln zählt nur, was ankommt: Was abends nicht für alles reicht, ist am Tag trotzdem ganz da.</summary>
    int HasByDayKw => !Connected ? 0 : Lit ? DayKw : Math.Min(DayKw, LoadPercent > 100 ? SuppliedKw : ReachKw);

    /// <summary>Das nächste Level. Null, wenn sie fertig gebaut ist.</summary>
    public LevelAhead? Ahead
    {
        get
        {
            if (Built) return null;
            int then = ToNextLevel().Then, at = KwOf(then, 100), now = HasByDayKw, lacks = Math.Max(0, NextLevelNeedsKw - CouldReachKw);
            int atEvening = KwOf(then, Math.Max(100, Type.EveningPercent)), evening = Lit && Connected ? EveningKw : Math.Min(EveningKw, LoadPercent > 100 ? SuppliedKw : now);
            double coal = (long)(at - now) * Type.CoalGramsPerMw / 1e6;
            return new(LevelAt(then), at, NextLevelNeedsKw - at, at - now, atEvening - evening, coal, LevelBonusAt(at), World.IncomeAt(at, Plan.DollarsPerMwh) - World.IncomeAt(now, Plan.DollarsPerMwh), lacks, NeedFor(lacks));
        }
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

    /// <summary>So weit käme sie mit so viel Strom am Tag, ihre Reserve mitgezählt. Mindestens Level 1.</summary>
    public int LevelWith(int kw)
    {
        int level = 1;
        while (level < MaxLevel && WithReserve(KwAtLevel(level + 1)) <= kw) level++;
        return level;
    }
}
