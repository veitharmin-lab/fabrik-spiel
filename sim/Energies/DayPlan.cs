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
    /// <summary>Was gerade darin ist.</summary>
    public long Now;
    /// <summary>Aus Store.Pot: Diese Türme heizen ihn. 0 = keiner.</summary>
    public int Pot;
}

internal sealed class DayPlan
{
    public const int Steps = 60, StepTicks = World.DayTicks / Steps; // je 20 Sekunden
    /// <summary>Speicher zählen nicht ganz: Voll laden sie erst nach, wenn etwas fehlt, und leer bleiben sie bis zu einem Polster leer.</summary>
    const int TrustPercent = 93;

    /// <summary>So viel Prozent lässt die Fernleitung den Städten bis zum Morgen übrig. Innerhalb eines Schritts geht die Sonne erst auf, ganz auf Kante wäre es dann kurz dunkel.</summary>
    public const int ExportKeep = 2;
    /// <summary>Und so viel müsste bis zum Morgen übrig bleiben, damit eine Stadt noch wächst oder einen Vertrag bekommt.</summary>
    public const int GrowKeep = 4;
    /// <summary>In so vielen Portionen fällt die Hitze eines Schritts, jede in den leersten Topf.</summary>
    const int Pours = 6;

    static readonly int[] Arc = Enumerable.Range(0, Steps).Select(i => SunRules.ArcAt(TickOf(i))).ToArray();
    /// <summary>Und so viel Sonne ist in einem Schritt mindestens da. Morgens bringt schon die Mitte viel mehr als der Anfang.</summary>
    public static readonly int[] LowArc = [.. Enumerable.Range(0, Steps).Select(i => Math.Min(SunRules.ArcAt(i * StepTicks), SunRules.ArcAt((i + 1) * StepTicks - 1)))];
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
    /// <summary>
    /// So viel davon bringen die Minen an den eigenen Kraftwerken nicht: SteadyKw zählt den Schnitt der ganzen Region. Eine Stadt wächst danach und bremst
    /// sich selbst, ein Vertrag kostete Strafe.
    /// </summary>
    public long ThinKw;
    /// <summary>Wind im Schnitt.</summary>
    public long WindKw;
    public readonly List<Tank> Tanks = new();

    readonly List<long> _level = new();
    long[] _gave = [];
    readonly List<(int NoonKw, int[] Tanks)> _heat = new();
    /// <summary>Ergebnis von Spare, einmal gerechnet.</summary>
    public long Free { get; private set; }
    /// <summary>
    /// So weit wachsen Städte: Was auf die Speicher baut, soll auch in jeder Flaute hell bleiben. Nie aber weniger als ganz ohne Speicher, dort zählt der
    /// Wind einfach mit. Sonst hielte der erste Speicher eine Stadt an, die ohne ihn weiterwüchse.
    /// </summary>
    public long FreeInCalm { get; private set; }
    /// <summary>
    /// So viele Ticks lang müssen die Speicher ersetzen können, womit der Wind gezählt ist. Eine Flaute dauert höchstens drei Minuten, davor und danach
    /// weht aber auch weniger als gezählt. Ein Test rechnet nach.
    /// </summary>
    public const int CalmTicks = 4_200;
    bool _calm;

    public void AddInverter(int modulesKw, int maxKw)
    {
        if (modulesKw > 0) for (int i = 0; i < Steps; i++) SunKw[i] += Math.Min(maxKw, (long)modulesKw * Arc[i] / SunRules.Full);
    }

    /// <summary>So viel bringt ein Wechselrichter im Tagesmittel.</summary>
    public static int MeanSunKw(int modulesKw, int maxKw) { long sum = 0; for (int i = 0; i < Steps; i++) sum += Math.Min(maxKw, (long)modulesKw * Arc[i] / SunRules.Full); return (int)(sum / Steps); }

    public int MeanLoadKw { get { long sum = 0; foreach (long l in LoadKw) sum += l; return (int)(sum / Steps); } }

    public void AddLoad(int kw) { for (int i = 0; i < Steps; i++) LoadKw[i] += kw; }

    /// <summary>Gleiche kommen in denselben Topf: alle Batterien, alle Sandspeicher ohne Turm und immer die, denen dieselben Türme einheizen.</summary>
    public void AddStore(Store s)
    {
        int at = TankOf(s);
        if (at < 0) { at = Tanks.Count; Tanks.Add(new Tank { Percent = s.EfficiencyPercent, Pot = s.Pot }); }
        var t = Tanks[at];
        t.Room += s.Capacity; t.GiveKw += s.MaxKw; t.TakeKw += s.TakeKw; t.Now += s.Planned;
        Tanks[at] = t;
    }

    int TankOf(Store s)
    {
        for (int i = 0; i < Tanks.Count; i++) if (Tanks[i].Percent == s.EfficiencyPercent && Tanks[i].Pot == s.Pot) return i;
        return -1;
    }

    /// <summary>Hitze eines Turms. Sie fällt immer dorthin, wo am wenigsten drin ist, genau wie in World.HeatStores.</summary>
    /// <param name="noonKw">zur Mittagszeit, schon als Strom gerechnet</param>
    /// <param name="tanks">in diese Töpfe</param>
    public void AddHeat(int noonKw, params int[] tanks) { if (noonKw > 0 && tanks.Length > 0) _heat.Add((noonKw, tanks)); }
    public void AddHeat(int noonKw, IEnumerable<Store> stores) => AddHeat(noonKw, [.. stores.Select(TankOf).Where(t => t >= 0).Distinct()]);
    /// <summary>So viel Hitze am Mittag bräuchte es, damit es ohne jeden Überschuss durch den Tag reicht, mit etwas Luft.</summary>
    public long HeatNeedKw => Math.Max(0, MeanLoadKw - SteadyKw - WindKw - SunKw.Sum() / Steps) * 110 / SunRules.MeanPercent;

    /// <summary>Alles ist eingetragen.</summary>
    public void Close()
    {
        for (int i = 0; i < Steps; i++) if (Shape[i] == 0) Shape[i] = 100;
        Free = FreeInCalm = Spare();
        if (WindKw == 0 || Tanks.Count == 0) return;
        _calm = true; long most = Spare(), bare = long.MaxValue; _calm = false;
        for (int i = 0; i < Steps; i++) bare = Math.Min(bare, (SunKw[i] + WindKw + SteadyKw - LoadKw[i]) * 100 / Shape[i]);
        FreeInCalm = Math.Min(Free, Math.Max(most, bare));
    }

    /// <summary>Rechnet so viele Schritte weiter. Falsch, sobald etwas fehlt.</summary>
    /// <param name="grow">zusätzlicher Bedarf mit dem Tagesverlauf aus Shape</param>
    /// <param name="flat">zusätzlicher Bedarf rund um die Uhr</param>
    /// <param name="dark">Fehlt etwas, bleibt es eben dunkel, und es geht weiter</param>
    /// <param name="gone">so viele Ticks des ersten Schritts sind schon vorbei</param>
    bool Run(long grow, long flat, int from, int steps, bool dark = false, int gone = 0)
    {
        int ticks = StepTicks - gone;
        if (_gave.Length != Tanks.Count) _gave = new long[Tanks.Count];
        for (int n = 0; n < steps; n++, ticks = StepTicks)
        {
            int i = (from + n) % Steps;
            long open = LoadKw[i] + grow * Shape[i] / 100 + flat - SunKw[i] - WindKw;
            foreach (var (noon, tanks) in _heat)
            {
                int pours = tanks.Length > 1 ? Pours : 1;
                for (int k = 0; k < pours; k++)
                {
                    int t = tanks[0];
                    foreach (int o in tanks) if ((Int128)_level[o] * Tanks[t].Room < (Int128)_level[t] * Tanks[o].Room) t = o;
                    _level[t] = Math.Max(_level[t], Math.Min(RoomOf(t), _level[t] + (long)noon * Arc[i] / SunRules.Full * ticks / pours));
                }
            }
            if (_calm && !Bridges(open + WindKw - SteadyKw)) return false;
            if (open > 0)
            {
                open -= Math.Min(open, SteadyKw);
                for (int t = 0; t < Tanks.Count; t++) // volle mit Turm geben zuerst ab, siehe Store.Over
                {
                    _gave[t] = 0;
                    if (Tanks[t].Pot == 0 || _level[t] < RoomOf(t) / 100 * 97) continue;
                    long first = Math.Min(open, Could(t));
                    _level[t] -= first * ticks; open -= first; _gave[t] = first;
                }
                if (open == 0) continue;
                long could = 0;
                for (int t = 0; t < Tanks.Count; t++) could += Could(t);
                if (could < open) { if (!dark) return false; open = could; }
                for (int t = 0; t < Tanks.Count; t++)
                {
                    long can = Could(t), part = could == 0 ? 0 : (open * can + could - 1) / could;
                    part = Math.Min(part, open);
                    _level[t] -= part * ticks; open -= part; could -= can;
                }
                continue;
            }
            long left = -open;
            for (int t = 0; t < Tanks.Count && left > 0; t++) // die mit dem kleinsten Verlust stehen vorn
            {
                long room = RoomOf(t) - _level[t];
                if (room <= 0) continue;
                long take = Math.Min(Math.Min(left, Tanks[t].TakeKw), (room * 100 / Tanks[t].Percent + ticks - 1) / ticks);
                _level[t] = Math.Min(RoomOf(t), _level[t] + take * ticks * Tanks[t].Percent / 100);
                left -= take;
            }
        }
        return true;
        long Could(int t) => Math.Min(Tanks[t].GiveKw - _gave[t], _level[t] / ticks);
        bool Bridges(long kw) // Finge jetzt eine Flaute an: Geben die Speicher genug auf einmal, und reicht ihr Vorrat, bis wieder Wind weht?
        {
            if (kw <= 0) return true;
            long give = 0, level = 0;
            for (int t = 0; t < Tanks.Count; t++) { give += Tanks[t].GiveKw; level += _level[t]; }
            return give >= kw && level >= Math.Min(kw, WindKw) * CalmTicks;
        }
    }

    /// <summary>Lässt so viele Schritte vergehen, vom jetzigen Vorrat an. Danach sagt FillOf, wie voll alles ist.</summary>
    /// <param name="flat">zusätzlicher Bedarf rund um die Uhr</param>
    public void Pass(int from, int steps, long flat)
    {
        _level.Clear();
        foreach (var t in Tanks) _level.Add(t.Now);
        _trust = 99; // hier geht es nicht um Vorsicht, sondern darum, was wirklich darin wäre
        Run(0, flat, from, steps, dark: true);
        _trust = TrustPercent;
    }
    int _trust = TrustPercent;
    /// <summary>Vorrat eines Speichers nach Pass. In einem Topf sind alle gleich voll.</summary>
    public long FillOf(Store s) => TankOf(s) is >= 0 and var t ? Math.Min(s.Capacity, (long)((Int128)_level[t] * s.Capacity / Tanks[t].Room)) : s.Stored;

    long RoomOf(int t) => Tanks[t].Room * _trust / 100;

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
    /// <param name="keep">so viel Prozent des Platzes sollen übrig bleiben</param>
    /// <param name="full">als wären sie gerade voll</param>
    public bool LastsFromNow(int dayTick, long grow, long flat, bool calm = false, int keep = 0, bool full = false)
    {
        _level.Clear();
        foreach (var t in Tanks) _level.Add(Math.Max(0, (full ? t.Room : t.Now) * 97 / 100 - t.Room * keep / 100));
        long wind = WindKw;
        if (calm) WindKw = 0;
        bool ok = Run(grow, flat, dayTick / StepTicks, Steps, gone: dayTick % StepTicks / SunRules.Hold * SunRules.Hold); // so alt ist der Vorrat, der hier steht
        WindKw = wind;
        return ok;
    }

    /// <summary>Trägt es diesen Vertrag, auf Dauer und auch schon in dieser Nacht, selbst wenn kein Wind weht?</summary>
    /// <param name="full">als wären die Speicher gerade voll</param>
    public bool Carries(int dayTick, long flat, bool full = false)
    {
        SteadyKw -= ThinKw;
        bool ok = Lasts(0, flat) && LastsFromNow(dayTick, 0, flat, calm: true, keep: GrowKeep, full);
        SteadyKw += ThinKw;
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
    public long SpareFlat() => _spareFlat ??= FindFlat();
    long? _spareFlat;
    long FindFlat()
    {
        const long step = 100;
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

    /// <summary>Dasselbe, aber auch nicht mehr, als die Speicher so, wie sie jetzt gefüllt sind, bis morgen durchhalten.</summary>
    public long SpareFlatNow(int dayTick)
    {
        const long step = 100;
        long low = 0, high = SpareFlat();
        if (LastsFromNow(dayTick, 0, high, keep: ExportKeep)) return high;
        while (high - low > step)
        {
            long mid = (low + high) / 2;
            if (LastsFromNow(dayTick, 0, mid, keep: ExportKeep)) low = mid; else high = mid;
        }
        return low;
    }

    /// <summary>So viel fehlt rund um die Uhr, damit es mit diesem zusätzlichen Bedarf aufgeht.</summary>
    /// <param name="thin">zählt nur die Kohle der eigenen Minen, wie bei Verträgen</param>
    public long Lacks(long flat, long step = 100, bool thin = false)
    {
        long all = SteadyKw; if (thin) SteadyKw -= ThinKw;
        if (Lasts(0, flat)) { SteadyKw = all; return 0; }
        long keep = SteadyKw, low = 0, high = flat;
        foreach (long l in LoadKw) high = Math.Max(high, l + flat);
        while (high - low > step)
        {
            long mid = (low + high) / 2;
            SteadyKw = keep + mid;
            if (Lasts(0, flat)) high = mid; else low = mid;
        }
        SteadyKw = all;
        return high;
    }
}
