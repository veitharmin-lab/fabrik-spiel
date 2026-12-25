namespace Fabrik.Sim;

// Ein ganzer Tag im Voraus: Reicht der Strom eines Netzes auch durch die Nacht? Danach richtet sich, ob Städte weiterwachsen und ob
// ein Vertrag passt. Reine Rechnung mit ganzen Zahlen, alles, was sie wissen muss, steht in den Feldern.

/// <summary>Gleiche Speicher eines Netzes zusammen, Energie in kW mal Tick.</summary>
internal struct Tank
{
    public long Room;
    public int GiveKw, TakeKw;
    /// <summary>So viel vom Geladenen kommt wieder heraus.</summary>
    public int Percent;
    /// <summary>Wärme vom Turm zur Mittagszeit, schon als Strom gerechnet.</summary>
    public int HeatKw;
    /// <summary>Was gerade darin ist.</summary>
    public long Now;
}

internal sealed class DayPlan
{
    public const int Steps = 60, StepTicks = World.DayTicks / Steps; // je 20 Sekunden
    /// <summary>Speicher zählen nicht ganz: Voll laden sie erst nach, wenn etwas fehlt, und leer bleiben sie bis zu einem Polster leer.</summary>
    const int TrustPercent = 93;

    static readonly int[] Arc = Enumerable.Range(0, Steps).Select(i => SunRules.ArcAt(TickOf(i))).ToArray();
    /// <summary>Uhrzeit in der Mitte des Schritts.</summary>
    public static int TickOf(int step) => step * StepTicks + StepTicks / 2;

    /// <summary>Alles, was gebraucht wird, samt Verlust in den Kabeln.</summary>
    public readonly long[] LoadKw = new long[Steps];
    /// <summary>Was die Module bringen, an jedem Wechselrichter gedeckelt.</summary>
    public readonly long[] SunKw = new long[Steps];
    /// <summary>Wie ein wachsender Bedarf über den Tag aussieht, in Prozent vom Tagesbedarf.</summary>
    public readonly int[] Shape = new int[Steps];
    /// <summary>Kohle und anderes, was auf Dauer jederzeit da ist. Es springt vor den Speichern ein und lädt sie nicht.</summary>
    public long SteadyKw;
    /// <summary>Wind im Schnitt.</summary>
    public long WindKw;
    public readonly List<Tank> Tanks = new();

    readonly List<long> _level = new();
    readonly List<SunTower?> _towers = new();
    /// <summary>Ergebnis von Spare, einmal gerechnet.</summary>
    public long Free { get; private set; }

    public void AddInverter(int modulesKw, int maxKw)
    {
        if (modulesKw > 0) for (int i = 0; i < Steps; i++) SunKw[i] += Math.Min(maxKw, (long)modulesKw * Arc[i] / SunRules.Full);
    }

    /// <summary>So viel bringt ein Wechselrichter im Tagesmittel.</summary>
    public static int MeanSunKw(int modulesKw, int maxKw) { long sum = 0; for (int i = 0; i < Steps; i++) sum += Math.Min(maxKw, (long)modulesKw * Arc[i] / SunRules.Full); return (int)(sum / Steps); }

    public int MeanLoadKw { get { long sum = 0; foreach (long l in LoadKw) sum += l; return (int)(sum / Steps); } }

    public void AddLoad(int kw) { for (int i = 0; i < Steps; i++) LoadKw[i] += kw; }

    /// <summary>Gleiche kommen in denselben Topf: alle Batterien, alle Sandspeicher ohne Turm, sonst je Turm ein Block. Nur der bekommt seine Hitze.</summary>
    public void AddStore(Store s, SunTower? tower)
    {
        int at = -1;
        for (int i = 0; i < Tanks.Count && at < 0; i++) if (Tanks[i].Percent == s.EfficiencyPercent && _towers[i] == tower) at = i;
        if (at < 0)
        {
            at = Tanks.Count;
            Tanks.Add(new Tank { Percent = s.EfficiencyPercent });
            _towers.Add(tower);
        }
        var t = Tanks[at];
        t.Room += s.Capacity; t.GiveKw += s.MaxKw; t.TakeKw += s.TakeKw; t.Now += s.Planned;
        Tanks[at] = t;
    }

    /// <param name="block">Turm, unter dem der Block eingetragen ist</param>
    public void AddHeat(SunTower block, int kw)
    {
        int at = _towers.IndexOf(block);
        if (at < 0) return;
        var t = Tanks[at]; t.HeatKw += kw; Tanks[at] = t;
    }

    /// <summary>Alles ist eingetragen.</summary>
    public void Close()
    {
        for (int i = 0; i < Steps; i++) if (Shape[i] == 0) Shape[i] = 100;
        Free = Spare();
    }

    /// <summary>Rechnet so viele Schritte weiter. Falsch, sobald etwas fehlt.</summary>
    /// <param name="grow">zusätzlicher Bedarf mit dem Tagesverlauf aus Shape</param>
    /// <param name="flat">zusätzlicher Bedarf rund um die Uhr</param>
    bool Run(long grow, long flat, int from, int steps)
    {
        for (int n = 0; n < steps; n++)
        {
            int i = (from + n) % Steps;
            long open = LoadKw[i] + grow * Shape[i] / 100 + flat - SunKw[i] - WindKw;
            for (int t = 0; t < Tanks.Count; t++) if (Tanks[t].HeatKw > 0) _level[t] = Math.Max(_level[t], Math.Min(RoomOf(t), _level[t] + (long)Tanks[t].HeatKw * Arc[i] / SunRules.Full * StepTicks));
            if (open > 0)
            {
                open -= Math.Min(open, SteadyKw);
                if (open == 0) continue;
                long could = 0;
                for (int t = 0; t < Tanks.Count; t++) could += Could(t);
                if (could < open) return false;
                for (int t = 0; t < Tanks.Count; t++)
                {
                    long can = Could(t), part = could == 0 ? 0 : (open * can + could - 1) / could;
                    part = Math.Min(part, open);
                    _level[t] -= part * StepTicks; open -= part; could -= can;
                }
                continue;
            }
            long left = -open;
            for (int t = 0; t < Tanks.Count && left > 0; t++) // die mit dem kleinsten Verlust stehen vorn
            {
                long room = RoomOf(t) - _level[t];
                if (room <= 0) continue;
                long take = Math.Min(Math.Min(left, Tanks[t].TakeKw), (room * 100 / Tanks[t].Percent + StepTicks - 1) / StepTicks);
                _level[t] = Math.Min(RoomOf(t), _level[t] + take * StepTicks * Tanks[t].Percent / 100);
                left -= take;
            }
        }
        return true;
        long Could(int t) => Math.Min(Tanks[t].GiveKw, _level[t] / StepTicks);
    }

    long RoomOf(int t) => Tanks[t].Room * TrustPercent / 100;

    /// <summary>
    /// Trägt das Netz das auf Dauer? Es beginnt mit vollen Speichern und rechnet zwei Tage. Sind sie nach dem zweiten Tag leerer als
    /// nach dem ersten, ginge es irgendwann aus: Dieselbe Lücke käme jeden Tag wieder.
    /// </summary>
    public bool Lasts(long grow = 0, long flat = 0)
    {
        _level.Clear();
        long room = 0, before = 0, after = 0;
        for (int t = 0; t < Tanks.Count; t++) { _level.Add(RoomOf(t)); room += RoomOf(t); }
        if (!Run(grow, flat, 0, Steps)) return false;
        foreach (long l in _level) before += l;
        if (!Run(grow, flat, 0, Steps)) return false;
        foreach (long l in _level) after += l;
        return after >= before - room / 500; // Rundung
    }

    /// <summary>Reicht auch das, was jetzt in den Speichern ist, bis sie sich wieder gefüllt haben?</summary>
    /// <param name="calm">rechnet, als wehte bis dahin gar kein Wind</param>
    public bool LastsFromNow(int dayTick, long grow, long flat, bool calm = false)
    {
        _level.Clear();
        foreach (var t in Tanks) _level.Add(t.Now * 97 / 100);
        long wind = WindKw;
        if (calm) WindKw = 0;
        bool ok = Run(grow, flat, dayTick / StepTicks, Steps);
        WindKw = wind;
        return ok;
    }

    /// <summary>So viel Tagesbedarf kann noch dazukommen, geformt wie Shape. Negativ, so viel müsste weg.</summary>
    public long Spare(long step = 100)
    {
        long low, high;
        if (Lasts())
        {
            low = 0; high = SteadyKw + WindKw;
            foreach (long s in SunKw) high = Math.Max(high, s + SteadyKw + WindKw);
            foreach (var t in Tanks) high += t.GiveKw;
            high = high * 2 + step; // nachts kann der Verlauf unter 100 Prozent liegen
        }
        else
        {
            high = 0; low = 0;
            for (int i = 0; i < Steps; i++) low = Math.Min(low, -LoadKw[i] * 100 / Math.Max(1, Shape[i]) - step);
            if (!Lasts(low)) return low;
        }
        while (high - low > step)
        {
            long mid = (low + high) / 2;
            if (Lasts(mid)) low = mid; else high = mid;
        }
        return low;
    }

    /// <summary>So viel kann rund um die Uhr noch dazukommen. Null, wenn es jetzt schon nicht reicht.</summary>
    public long SpareFlat(long step = 100)
    {
        if (!Lasts()) return 0;
        long low = 0, high = SteadyKw + WindKw + step;
        foreach (var t in Tanks) high += t.GiveKw;
        for (int i = 0; i < Steps; i++) high = Math.Max(high, SunKw[i] + SteadyKw + WindKw);
        while (high - low > step)
        {
            long mid = (low + high) / 2;
            if (Lasts(0, mid)) low = mid; else high = mid;
        }
        return low;
    }

    /// <summary>So viel fehlt rund um die Uhr, damit es mit diesem zusätzlichen Bedarf aufgeht.</summary>
    public long Lacks(long flat, long step = 100)
    {
        if (Lasts(0, flat)) return 0;
        long keep = SteadyKw, low = 0, high = flat;
        foreach (long l in LoadKw) high = Math.Max(high, l + flat);
        while (high - low > step)
        {
            long mid = (low + high) / 2;
            SteadyKw = keep + mid;
            if (Lasts(0, flat)) high = mid; else low = mid;
        }
        SteadyKw = keep;
        return high;
    }
}
