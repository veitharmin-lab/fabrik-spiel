namespace Fabrik.Sim;

// Was das Forschungsfenster über eine Stufe wissen will: was vorher kommt, was sie öffnet, was sich in Zahlen ändert und wie lange es noch dauert.

public static class ResearchLinks
{
    /// <summary>Davon hängt sie ab, null = von nichts. Auch die Sonne beginnt bei einer anderen Forschung, siehe World.IsVisible.</summary>
    public static Tech? Before(Tech t) => ResearchTree.Of(t) is { Step: > 0 } i ? ResearchTree.In(i.Branch).ElementAt(i.Step - 1).Tech : ResearchTree.Of(t).Branch == Branch.Sun ? Tech.SmokeFilters : null;
    /// <summary>Das wird mit ihr möglich, auch was noch verborgen ist.</summary>
    public static IEnumerable<Tech> After(Tech t) => ResearchTree.All.Select(o => o.Tech).Where(o => Before(o) == t);
    /// <summary>Alles bis zu ihr, von innen nach außen, sie selbst zuletzt.</summary>
    public static IReadOnlyList<Tech> WayTo(Tech t) => Before(t) is { } b ? [.. WayTo(b), t] : [t];
    /// <summary>Diese Gebäude hängen an ihr. Was davon in einem Spiel wirklich neu ist, sagt World.NewWith.</summary>
    public static IEnumerable<EntityKind> Buildings(Tech t) => Enum.GetValues<EntityKind>().Where(k => World.NeededFor(k) == t && k is not (EntityKind.Column or EntityKind.MotorHall)); // die beiden kommen erst mit dem ersten Öl
}

public sealed partial class World
{
    /// <summary>
    /// Ein Wert, wie er mit oder ohne diese Forschung wäre. Gefragt wird dieselbe Stelle, nach der sich auch das Spiel richtet, so zeigt das Fenster nie etwas anderes, als man bekommt.
    /// Nur für Werte, die sich beim Ablesen aus dem ergeben, was man weiß.
    /// </summary>
    public T With<T>(Tech t, bool known, Func<World, T> read)
    {
        bool was = _known[(int)t];
        _known[(int)t] = known;
        try { return read(this); } finally { _known[(int)t] = was; }
    }

    /// <summary>Diese Gebäude kann man erst mit ihr bauen. Was ohnehin schon frei ist, fehlt hier, etwa Rohre in einem Spiel mit Wasser.</summary>
    public IEnumerable<EntityKind> NewWith(Tech t) => ResearchLinks.Buildings(t).Where(k => With(t, false, w => w.StateOf(k)) != BuildState.Free);

    /// <summary>So weit müssen Schornsteine von Kurorten weg sein, in Feldern.</summary>
    public int CleanAirCells => CleanAirOf(CityTypes.Drawn.First(t => t.CleanAirRadius > 0));
    int CleanAirOf(CityType t) => t.CleanAirRadius * (Knows(Tech.SmokeFilters) ? ResearchRules.CleanAirPercent : 100) / 100;

    /// <summary>Forschungspunkte pro Minute, auch aus Regionen, in denen man gerade nicht ist.</summary>
    public double StudyPerMinute => PointsPerMinute + Regions.Idle.Sum(r => (double)r.DayStudy) * 60 * TicksPerSecond / DayTicks / ResearchRules.EnergyPerPoint;
    /// <summary>Proben dieser Sorte pro Minute, auch von dort.</summary>
    public double ProbesPerMinute(Probe p) => (_cities.Where(c => ResearchTree.ProbeOf(c.Type) == p).Sum(ProbeSpeed) + Regions.Idle.Sum(r => r.Probes.Length > (int)p ? r.Probes[(int)p] : 0)) * 60.0 * TicksPerSecond / ResearchRules.ProbeTicks;

    internal static double Wait(long missing, double rate) => missing <= 0 ? 0 : rate > 0 ? missing / rate : double.PositiveInfinity;
    /// <summary>So viele Minuten dauert es beim jetzigen Tempo noch, bis man sie bezahlen kann. Unendlich, wenn gerade nichts dazukommt.</summary>
    public double MinutesUntil(Tech tech)
    {
        var t = ResearchTree.Of(tech);
        return Math.Max(Wait(t.Points - Points, StudyPerMinute), Wait(t.Probes - ProbesOf(t.Kind), ProbesPerMinute(t.Kind)));
    }
}

public sealed partial class RealmResearch
{
    /// <summary>Dasselbe für ein Brett: ein Wert, wie er mit oder ohne diese Forschung wäre. Setzt nur, was Equip setzt, und danach alles wieder zurück. Was erst das Verdrahten ergibt, lässt sich so nicht ablesen.</summary>
    public T With<T>(Board b, RealmTech t, bool known, Func<Board, T> read)
    {
        bool was = _known[(int)t];
        if (was == known) return read(b);
        var wires = b.Wires;
        _known[(int)t] = known; _realm.Equip(b);
        try { return read(b); } finally { _known[(int)t] = was; _realm.Equip(b); b.Wires = wires; }
    }
    /// <summary>So viele Minuten dauert es beim jetzigen Tempo noch, bis man sie bezahlen kann. Unendlich, wenn gerade nichts dazukommt.</summary>
    public double MinutesUntil(RealmTech tech)
    {
        var t = RealmTree.Of(tech); var (points, probes) = Cost(tech);
        return Math.Max(World.Wait(points - Points(t.Layer), PointsPerMinute(t.Layer)), World.Wait(probes - ProbesOf(t.Layer, t.Kind), ProbesPerMinute(t.Layer, t.Kind)));
    }
}
