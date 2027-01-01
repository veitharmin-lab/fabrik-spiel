namespace Fabrik.Sim;

// Verträge gehen vor: Wird ein Speicher knapp, hebt er den Rest für sie auf, und die Städte werden zuerst dunkel. Sonst zehrte eine Stadt, die nach dem
// Unterschreiben weiterwächst, am selben Vorrat, und der Vertrag kostete in der nächsten Flaute Strafe. Ohne Vertrag im Netz, und wo die Kohle ihn allein
// trägt, gibt jeder Speicher alles her.

public static class ReserveRules
{
    /// <summary>Mehr als so viel von seinem Platz hält kein Speicher zurück.</summary>
    public const int MostPercent = 50;
    /// <summary>So viel Prozent vom Platz müssen wieder dazukommen, bis auch die Städte wieder daraus leben. Sonst ginge ihr Licht dauernd an und aus.</summary>
    public const int ReleasePercent = 5;
    /// <summary>So viel Prozent kommen auf einen Vertrag obendrauf, für den Verlust in den Kabeln.</summary>
    public const int LossPercent = 10;
}

public abstract partial class Store
{
    /// <summary>So viel hebt er für Verträge auf, in kW mal Tick. Darunter ist er Holding, dann bekommen nur noch Fabrik und Verträge etwas.</summary>
    public long Keep { get; internal set; }
    /// <summary>Gibt gerade nur noch Fabrik und Verträgen etwas, die Städte müssen warten.</summary>
    public bool Keeps => Holding;
}

public sealed partial class World
{
    /// <summary>Wird nur im festen Takt gerechnet und steht im Spielstand, sonst hinge das Ergebnis daran, wann gespeichert wurde.</summary>
    void KeepForDeals()
    {
        foreach (var s in _stores) s.Keep = 0;
        if (_stores.Count == 0 || _islandOf.Length != _sources.Count + _cities.Count || !_cities.Exists(c => c is { Connected: true, Contract: not null })) return;
        int nets = _islandOf.Max() + 1; var deals = new long[nets]; var room = new long[nets];
        for (int i = 0; i < _cities.Count; i++) if (_cities[i] is { Connected: true, Contract: { } v }) deals[IslandOf(i)] += v.Kw * (100L + ReserveRules.LossPercent) / 100;
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is Store s) room[_islandOf[i]] += s.Capacity;
        for (int net = 0; net < nets; net++)
        {
            if (deals[net] == 0 || room[net] == 0) continue;
            long need = NeedForDeals(net, deals[net]);
            if (need > 0 && !_sunny[net]) need = room[net]; // ohne Sonne füllt nur der Wind sie wieder, und die nächste Flaute kann gleich kommen: Dort bleibt immer die Hälfte
            for (int i = 0; i < _sources.Count; i++)
                if (_sources[i] is Store s && _islandOf[i] == net) s.Keep = (long)Int128.Min(s.Capacity / 100 * ReserveRules.MostPercent, (Int128)need * s.Capacity / room[net]);
        }
    }

    /// <summary>Ist es in dieser Stadt dunkel, weil ein Speicher in ihrem Netz seinen Rest für Verträge aufhebt?</summary>
    public bool WaitsForDeals(City c)
    {
        int at = _cities.IndexOf(c); if (at < 0 || !c.Connected || c.FullyLit || _islandOf.Length != _sources.Count + _cities.Count) return false;
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is Store { Keeps: true, AvailableKw: > 0 } && _islandOf[i] == IslandOf(at)) return true;
        return false;
    }

    /// <summary>
    /// So viel müssen die Speicher eines Netzes seinen Verträgen noch geben, bis die Sonne sie wieder füllt, als wehte bis dahin kein Wind, mindestens
    /// aber durch eine Flaute. In kW mal Tick. Was Kohle, Öl und Sonne sicher bringen, muss nicht im Speicher liegen. Gegen Morgen wird es immer
    /// weniger, deshalb bleibt ein Netz, dessen Speicher für die ganze Nacht reichen, auch mit Vertrag hell.
    /// </summary>
    /// <param name="firm">was die Verträge zusammen brauchen, mit Verlust</param>
    long NeedForDeals(int net, long firm)
    {
        long steady = 0, wind = 0; long[] sun = new long[DayPlan.Steps], towns = new long[DayPlan.Steps];
        for (int i = 0; i < _sources.Count; i++)
        {
            if (_islandOf[i] != net) continue;
            switch (_sources[i])
            {
                case Plant: steady += OwnCoalKw(i); break;
                case Burner b: steady += b.SteadyKw; break;
                case Turbine t: wind += (long)t.MaxKw * WindRules.CountPercent / 100; break;
                case Inverter v: for (int k = 0; k < sun.Length; k++) sun[k] += v.At(SunRules.ArcAt(DayPlan.TickOf(k))); break;
            }
        }
        foreach (var t in _sunTowers)
        {
            long all = 0, here = 0; foreach (var s in t.Stores) { all += s.Capacity; if (s.ReachesCity && _islandOf[_sources.IndexOf(s)] == net) here += s.Capacity; }
            if (here > 0) for (int k = 0; k < sun.Length; k++) sun[k] += (long)t.SteadyNoonKw * SunRules.ArcAt(DayPlan.TickOf(k)) / SunRules.Full * here / all;
        }
        for (int i = 0; i < _poleNets.Count; i++) if (_poleIslands[i].Contains(net)) firm += _poleNets[i].NeedKw / _poleIslands[i].Length; // die eigene Fabrik geht allem vor
        for (int i = 0; i < _cities.Count; i++) if (_cities[i].Connected && IslandOf(i) == net) for (int k = 0; k < towns.Length; k++) towns[k] += _cities[i].KwLater(DayPlan.TickOf(k));

        long need = 0, calm = 0;
        for (int n = 0; n < DayPlan.Steps; n++)
        {
            int at = (DayTick / DayPlan.StepTicks + n) % DayPlan.Steps, ticks = DayPlan.StepTicks - (n > 0 ? 0 : DayTick % DayPlan.StepTicks);
            long lacks = Math.Max(0, firm - steady - sun[at]);
            calm = Math.Max(calm, Math.Min(lacks, wind) * DayPlan.CalmTicks);
            if (steady + sun[at] + wind >= firm + towns[at]) break; // ab hier füllen sie sich wieder
            need += lacks * ticks;
        }
        return Math.Max(need, calm);
    }
}
