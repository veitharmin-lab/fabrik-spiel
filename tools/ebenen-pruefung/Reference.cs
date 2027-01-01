using Fabrik.Ebenen;
using Fabrik.Sim;

/// <summary>
/// Die lange Rechnung: Jede Maschine ist ein eigenes Ding, jeder Tank hat seinen eigenen Füllstand, und es läuft zwanzigmal je Sekunde statt einmal.
/// Benutzt vom Prototyp nur die Zahlen der Baupläne, nicht seine Rechnung.
/// </summary>
sealed class Reference
{
    const double Tick = 1.0 / World.TicksPerSecond;
    sealed class Tank { public double Heat; public bool Open = true; }
    sealed class Store
    {
        public readonly Tank[] Tanks = Enumerable.Range(0, 12).Select(_ => new Tank()).ToArray();
        public readonly bool[] Heater = [true, true, true, true], Pump = [true, true, true, true], Boiler = [true, true, true, true], Turbine = [true, true, true, true];
        public double Heat => Tanks.Sum(t => t.Heat);
    }
    const double Mw = 250, TankMw = 100, TankRoom = 35_000, Efficiency = 0.70;
    readonly Store[] _stores = [new(), new()];
    readonly bool _fixed; // jeder Strang hat seine eigenen drei Tanks, ohne Sammelleitung
    double _sold, _money;
    public Reference(bool tied) { _fixed = tied; foreach (var s in _stores) foreach (var t in s.Tanks) t.Heat = 60_000 / 12.0; }

    /// <summary>Was jeder Tank in diesem Tick aufnehmen (MW Strom) oder abgeben (MW Wärme) kann.</summary>
    static double In(Tank t) => t.Open ? Math.Min(TankMw, (TankRoom - t.Heat) / Efficiency / Tick) : 0;
    static double Out(Tank t) => t.Open ? Math.Min(TankMw, t.Heat / Tick) : 0;

    /// <summary>Verteilt eine Menge auf Tanks: zuerst dorthin, wo am meisten Platz ist (oder Wärme), wie an einer Sammelleitung.</summary>
    static void Spread(IEnumerable<Tank> tanks, double mw, Func<Tank, double> can, Func<Tank, double> order, Action<Tank, double> put)
    {
        var list = tanks.Where(t => can(t) > 0).ToList();
        double left = mw, sum = list.Sum(order);
        if (sum <= 0) return;
        var part = list.ToDictionary(t => t, _ => 0.0);
        for (int round = 0; round < 12 && left > 1e-9; round++)
        {
            var open = list.Where(t => part[t] < can(t) - 1e-9).ToList(); sum = open.Sum(order); if (open.Count == 0 || sum <= 0) break;
            double now = left;
            foreach (var t in open) { double d = Math.Min(now * order(t) / sum, can(t) - part[t]); part[t] += d; left -= d; }
        }
        foreach (var t in list) put(t, part[t]);
    }

    double CanCharge(Store s) => _fixed ? Enumerable.Range(0, 4).Sum(i => s.Heater[i] && s.Pump[i] ? Math.Min(Mw, s.Tanks.Skip(i * 3).Take(3).Sum(In)) : 0) : Math.Min(Enumerable.Range(0, 4).Sum(i => s.Heater[i] && s.Pump[i] ? Mw : 0), s.Tanks.Sum(In));
    double CanGive(Store s) => _fixed ? Enumerable.Range(0, 4).Sum(i => s.Boiler[i] && s.Turbine[i] ? Math.Min(Mw, s.Tanks.Skip(i * 3).Take(3).Sum(Out)) : 0) : Math.Min(Enumerable.Range(0, 4).Sum(i => s.Boiler[i] && s.Turbine[i] ? Mw : 0), s.Tanks.Sum(Out));

    void Move(Store s, double mw, bool charge)
    {
        if (mw <= 0) return;
        void Into(IEnumerable<Tank> t, double x) { if (charge) Spread(t, x, In, k => TankRoom - k.Heat, (k, v) => k.Heat += v * Efficiency * Tick); else Spread(t, x, Out, k => k.Heat, (k, v) => k.Heat -= v * Tick); }
        if (!_fixed) { Into(s.Tanks, mw); return; }
        double all = charge ? CanCharge(s) : CanGive(s);
        for (int i = 0; i < 4; i++)
        {
            bool on = charge ? s.Heater[i] && s.Pump[i] : s.Boiler[i] && s.Turbine[i];
            if (on) { var mine = s.Tanks.Skip(i * 3).Take(3).ToList(); Into(mine, mw * Math.Min(Mw, mine.Sum(charge ? In : Out)) / all); }
        }
    }

    void Step(int sun, int need)
    {
        double direct = Math.Min(sun, need), over = sun - direct, lack = need - direct;
        var can = _stores.Select(CanCharge).ToArray(); double sum = can.Sum(), take = Math.Min(over, sum);
        for (int i = 0; i < 2; i++) if (sum > 0) Move(_stores[i], can[i] * take / sum, true);
        can = _stores.Select(CanGive).ToArray(); sum = can.Sum(); double give = Math.Min(lack, sum);
        for (int i = 0; i < 2; i++) if (sum > 0) Move(_stores[i], can[i] * give / sum, false);
        _sold += (direct + give) * Tick; _money += ((direct + give) * LevelWorld.PricePerMwh - give * 4) * Tick / LevelWorld.Coin;
    }

    /// <param name="switches">Tick, Teil und an oder aus, in beiden Rechnungen gleich</param>
    static (double stock, double sold, double money, string text) Compare(bool tied, int days, params (int tick, string part, bool on)[] switches)
    {
        var w = Templates.TwoStores((10, 10), (20, 10)); long sold0 = w.Countries[0].Sold, coins0 = w.Coins;
        var r = new Reference(tied); double worst = 0;
        for (int t = 0; t < days * World.DayTicks; t++)
        {
            foreach (var (tick, part, on) in switches) if (tick == t)
            {
                w.Do(Act.Switch, 1, PartPath.Parse(part), on);
                var p = PartPath.Parse(part); var s = r._stores[0];
                if (p.Slot(0) == 0) s.Tanks[p.Slot(1)].Open = on;
                else (p.Slot(0) == 1 ? p.Slot(2) == 0 ? s.Heater : s.Pump : p.Slot(2) == 0 ? s.Boiler : s.Turbine)[p.Slot(1)] = on;
            }
            // Beide sehen in derselben Sekunde dieselbe Sonne und denselben Bedarf
            int day = (int)((w.Tick / World.TicksPerSecond + 1) * World.TicksPerSecond % World.DayTicks);
            r.Step(w.Countries[0].SolarMw * LevelWorld.SunAt(day) / 1000, LevelWorld.NeedAt(w.Countries[0].DayMw, day));
            w.Step();
            if (w.Tick % World.TicksPerSecond == 0) for (int i = 0; i < 2; i++) worst = Math.Max(worst, Math.Abs(w.Facilities[i].Stock - r._stores[i].Heat));
        }
        double sold = (w.Countries[0].Sold - sold0 - r._sold) / r._sold, money = ((w.Coins - coins0) / (double)LevelWorld.Coin - r._money) / r._money;
        return (worst / 420_000, sold, money, $"größte Abweichung im Füllstand {worst / 4_200:0.000} %, verkaufter Strom {sold * 100:+0.000;-0.000} %, Geld {money * 100:+0.000;-0.000} %");
    }

    public static void Report(Action<string, bool, string> Check)
    {
        const int h = 1000;
        void Same(string what, double most, (double stock, double sold, double money, string text) r) => Check(what, r.stock < most && Math.Abs(r.sold) < most && Math.Abs(r.money) < most, r.text);
        Same("Einzeln gerechnet, drei Tage, alles läuft: gleich bis auf Rundung", 0.005, Compare(false, 3));
        Same("Einzeln gerechnet, Pumpe von Anfang an aus: gleich bis auf Rundung", 0.005, Compare(false, 3, (0, "2.3.2", false)));
        Same("Einzeln gerechnet, Pumpe und Turbine mitten im Tag aus und wieder an: gleich bis auf Rundung", 0.005, Compare(false, 3, (3 * h, "2.3.2", false), (9 * h, "2.3.2", true), (14 * h, "3.1.2", false), (30 * h, "3.1.2", true)));
        // Hier darf es abweichen, das soll man wissen
        Console.WriteLine($"       Ein Tank mittags für einen halben Tag zu: {Compare(false, 3, (6 * h, "1.5", false), (18 * h, "1.5", true)).text}");
        Console.WriteLine($"       Jeder Strang mit eigenen Tanks statt Sammelleitung, Pumpe aus: {Compare(true, 3, (0, "2.3.2", false)).text}");
    }
}
