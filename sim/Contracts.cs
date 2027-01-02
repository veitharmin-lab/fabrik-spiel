namespace Fabrik.Sim;

// Verträge mit Städten: feste Leistung rund um die Uhr, zusätzlich zu dem, was die Stadt selbst verbraucht.
// Sie bringen mehr je MWh und einen Bonus je Tag ohne Ausfall, dafür kostet ein Ausfall Strafe und Vertrauen.
// Laufzeit und Kündigung sind noch nicht entschieden: Verträge laufen, bis man kündigt, das kostet eine Stufe Vertrauen und einen Tag Wartezeit.

/// <summary>Stellschrauben der Verträge.</summary>
public static class ContractRules
{
    public const int FirstCityPercent = 60;      // so weit muss die erste Stadt gebaut sein, bevor das erste Angebot kommt
    public const int SharePercent = 20;          // Leistung des ersten Vertrags, gemessen an der Endgröße der Stadt
    public const int RoundKw = 5_000;
    public const int GrowPercent = 25;           // je Stufe Vertrauen bietet sie so viel mehr Leistung an
    public const int PricePercent = 120, PricePerTrust = 5; // gemessen am normalen Preis der Stadt
    public const int BonusPercent = 10, FinePercent = 4;    // gemessen an den Einnahmen eines vollen Tages
    public const int MaxTrust = 5;
    public const int GraceTicks = 5 * World.TicksPerSecond;  // so lange darf der Strom kurz wegbleiben
    public const int SteadyTicks = 5 * World.TicksPerSecond; // so lange muss er danach fließen, bis der Ausfall vorbei ist, Flackern zählt so als einer
    public const int FineEvery = 60 * World.TicksPerSecond;  // danach kostet jede angefangene Minute
    public const int CancelWaitDays = 1;         // so lange bietet sie nach einer Kündigung nichts an
    /// <summary>So viele Tage ohne Ausfall braucht es für die nächste Stufe Vertrauen. Die erste geht schnell.</summary>
    public static int DaysFor(int trust) => trust == 0 ? 1 : 2;
    /// <summary>In dieser Reihenfolge kommen die Städte mit Angeboten: Stadt 2 zuerst, die erste zuletzt.</summary>
    public static int CityAt(int turn, int cities) => (turn + 1) % cities;
}

/// <summary>Ein laufender Vertrag.</summary>
public sealed class Contract
{
    public int Kw { get; internal set; }
    /// <summary>In $ je MWh.</summary>
    public int Price { get; internal set; }
    public long SignedAt { get; internal init; }
    public int SuppliedKw { get; internal set; }
    /// <summary>So lange fehlte im laufenden Ausfall schon Strom, in Ticks. Kurze Pausen dazwischen beenden ihn nicht.</summary>
    public int ShortTicks { get; internal set; }
    /// <summary>So lange fließt er seit der letzten Lücke wieder, zählt nur bis der Ausfall vorbei ist.</summary>
    internal int Steady;
    /// <summary>Korrektur am nächsten Bonus: Die Zeit vor einer Erweiterung zählt nur mit der alten Leistung.</summary>
    internal long BonusShift;
    /// <summary>So lange läuft es ohne Ausfall.</summary>
    public long CleanTicks { get; internal set; }
    /// <summary>Bonus abzüglich Strafen bisher.</summary>
    public long Extra { get; internal set; }
    /// <summary>Der Ausfall ist länger als die Schonfrist.</summary>
    public bool Failing => ShortTicks >= ContractRules.GraceTicks;
    public long DayIncome => IncomePerDay(Kw, Price);
    public long Bonus => BonusFor(Kw, Price);
    public long Fine => FineFor(Kw, Price);
    /// <summary>Was am Ende des laufenden Tages wirklich kommt.</summary>
    public long NextBonus => Bonus + BonusShift;
    /// <summary>Der Ausfall ist über die Schonfrist, und es fehlt auch gerade etwas.</summary>
    public bool Lacking => Failing && SuppliedKw < Kw;

    public static long IncomePerDay(int kw, int price) => (long)kw * price * World.DayTicks / World.RevenuePerDollar;
    public static long BonusFor(int kw, int price) => IncomePerDay(kw, price) * ContractRules.BonusPercent / 100;
    public static long FineFor(int kw, int price) => IncomePerDay(kw, price) * ContractRules.FinePercent / 100;
}

/// <summary>Was eine Stadt gerade anbietet, als neuen Vertrag oder statt des laufenden.</summary>
/// <param name="NeedKw">So viel müssten die Kraftwerke dafür zusätzlich liefern, mit Verlust im Kabel</param>
/// <param name="Fits">Es käme ganz an, ohne dass irgendwo etwas fehlt</param>
/// <param name="Calm">Auch in einer Flaute wären alle Verträge in diesem Netz versorgt. Ohne das passt es nicht</param>
/// <param name="CalmShortKw">Und wenn nicht: So viel fehlt dafür. Null, wenn es an den Kabeln liegt</param>
/// <param name="FreeKw">So viel könnte das Netz dieser Stadt gerade mehr geben. Verträge gehen der Fernleitung und dem Verkauf vor</param>
/// <param name="LastsKw">Und so viel auf Dauer, mit der Kohle, die die Minen nachliefern. Unter null, wenn sie schon jetzt nicht reicht</param>
public readonly record struct Offer(int Kw, int Price, int NeedKw, bool Fits, bool Calm = true, int FreeKw = 0, int LastsKw = 0, int CalmShortKw = 0, int DrainKw = 0)
{
    public long Bonus => Contract.BonusFor(Kw, Price);
    public long Fine => Contract.FineFor(Kw, Price);
}

public sealed partial class City
{
    public Contract? Contract { get; internal set; }
    /// <summary>0 bis MaxTrust. Bleibt nach einer Kündigung bestehen.</summary>
    public int Trust { get; internal set; }
    /// <summary>Volle Tage ohne Ausfall seit der letzten Stufe.</summary>
    public int TrustDays { get; internal set; }
    public long NoOfferUntil { get; internal set; }
    /// <summary>Hat sie sich schon einmal gemeldet?</summary>
    public bool Offered { get; internal set; }
    public Offer? Offer { get; internal set; }

    public int OfferKw
    {
        get
        {
            long first = Math.Max(1, ((long)GoalKw * ContractRules.SharePercent / 100 + ContractRules.RoundKw / 2) / ContractRules.RoundKw) * ContractRules.RoundKw;
            return (int)((first * (100 + ContractRules.GrowPercent * Trust) / 100 + 500) / 1000 * 1000);
        }
    }
    public int OfferPrice => Plan.DollarsPerMwh * (ContractRules.PricePercent + ContractRules.PricePerTrust * Trust) / 100;
}

public sealed partial class World
{
    /// <summary>Einmal gesehen bleibt gesehen.</summary>
    public bool ContractsKnown => Realm.RegionDone || _cities.Exists(c => c.Offered); // wer schon eine Region geschafft hat, kennt sie auch in der nächsten
    /// <summary>Alles aus Verträgen: Strom, dazu Bonus.</summary>
    public long ContractIncome => _contractRevenue / RevenuePerDollar + ContractBonus;
    public long ContractBonus { get; internal set; }
    public long Fines { get; internal set; }
    internal long _contractRevenue;

    bool MayOffer(City c) => c.Offered && Tick >= c.NoOfferUntil && Welcome(c) && (c.Contract == null || c.OfferKw > c.Contract.Kw);

    /// <summary>Welche Stadt meldet sich neu? Die nächste kommt erst, wenn die vorige Vertrauen gefasst hat.</summary>
    void FindOffers()
    {
        if (_cities.Count < 2 || _cities[0].Steps * 100L < (long)_cities[0].MaxSteps * ContractRules.FirstCityPercent) return;
        for (int turn = 0; turn < _cities.Count; turn++)
        {
            var c = _cities[ContractRules.CityAt(turn, _cities.Count)];
            if (!Welcome(c)) continue; // ihre Leute wollen gerade nichts mit dir zu tun haben
            if (!c.Offered) { c.Offered = true; _gridDirty = true; return; }
            if (c.Trust == 0) return;
        }
    }

    /// <summary>Zusätzliche Leistung je Stadt, die sie gern hätte. Null, wo es kein Angebot gibt oder kein Kabel.</summary>
    int ExtraOf(City c) => MayOffer(c) && c.Connected ? c.OfferKw - (c.Contract?.Kw ?? 0) : 0;

    /// <summary>So ginge es dem Netz mit einem Vertrag mehr.</summary>
    /// <param name="CalmShortKw">so viel fehlt in einer Flaute dafür</param>
    /// <param name="DrainKw">und um so viel ist es zu groß, damit die Speicher auf Dauer wieder voll werden</param>
    sealed record Trial(int NeedKw, int[] Arrived, int LossPermille, bool Calm = true, int CalmShortKw = 0, int DrainKw = 0);

    /// <summary>Speist an diesen Masten etwas anderes als Kohle mit? Lässt es nach, holt sich die Fabrik von den Kohlenetzen daneben mehr.</summary>
    bool Changing(int group) { for (int i = 0; i < _sources.Count; i++) if (_sources[i] is not Plant && _groupOf[_joints.Length + i] == group) return true; return false; }

    /// <summary>Rechnet jedes Angebot einmal durch das Netz. Danach muss das echte Netz neu gerechnet werden.</summary>
    Trial?[] TryOffers(int[] demand, int[] first, int[]? day, bool[] seen)
    {
        var tried = new Trial?[_cities.Count];
        for (int i = 0; i < tried.Length; i++)
        {
            int extra = ExtraOf(_cities[i]);
            if (extra == 0) continue;
            int[] wanted = [.. demand], ahead = [.. first];
            int[]? then = day == null ? null : [.. day];
            wanted[i] += extra; ahead[i] += extra; if (then != null) then[i] += extra;
            bool calm = true; long lacks = 0; int drain = 0, net = IslandOf(i);
            if (_cities[i].OnWind || Changing(GroupOf(i))) // Auf Wind und Sonne darf sich ein Vertrag nicht verlassen, sonst kostete jede Flaute und jede Nacht Strafe
            {
                _calm = true;
                var alone = Deliver(ahead, ahead, seen, out _);
                _calm = false;
                for (int k = 0; k < alone.Length; k++) if (IslandOf(k) == net) lacks += Math.Max(0, ahead[k] - alone[k]); // was in einem anderen Netz fehlt, geht dieses nichts an
                calm = lacks == 0;
                if (!_sunny[net])
                {
                    long room = LastingRoom(net, GroupOf(i), calm: true); calm &= room >= 0; lacks = Math.Max(0, lacks - room); // unter null ist der Bunker leer, bevor die Flaute vorbei ist
                    if (calm) drain = DrainKw(net, room);
                }
            }
            var arrived = Deliver(wanted, ahead, seen, out _, then);
            tried[i] = new(PlantsKw, arrived, (int)Math.Min(500, 1000L * _lastLoss[i] / Math.Max(1, arrived[i])), calm, calm ? 0 : (int)Math.Min(lacks, int.MaxValue), drain);
        }
        return tried;
    }

    void SetOffers(Trial?[] tried, int[] demand, int[] supplied, int plantsKw, int[] free, int[] now)
    {
        for (int i = 0; i < tried.Length; i++)
        {
            var c = _cities[i];
            if (!MayOffer(c)) { c.Offer = null; continue; }
            int extra = c.OfferKw - (c.Contract?.Kw ?? 0);
            bool fits = false, calm = true;
            int need = extra, has = 0, lasts = 0;
            if (tried[i] is { } t)
            {
                fits = supplied[i] >= demand[i] && t.Arrived[i] >= demand[i] + extra;
                for (int k = 0; k < tried.Length && fits; k++) fits = k == i || t.Arrived[k] >= supplied[k];
                if (fits) need = Math.Max(extra, t.NeedKw - plantsKw); // weniger, als ankommt, braucht es nie
                else // kommt nicht alles an, hilft der Verlust im selben Verhältnis als Schätzung
                    need = extra + (int)((long)extra * t.LossPermille / 1000);
                calm = t.Calm;
                int net = IslandOf(i);
                if (_sunny[net])
                {
                    calm = (calm || !fits) && NightHolds(i, need); // kommt er schon wegen der Kabel nicht an, liegt es nicht an den Speichern
                    (has, lasts) = (now[net], Math.Max(0, FreeForDeals(net, free)));
                    if (fits && calm) (has, lasts) = (Math.Max(has, need), Math.Max(lasts, need)); // frei ist dort mit dem Bedarf am Abend gerechnet, ein Vertrag braucht immer gleich viel
                }
                else
                {
                    lasts = (int)Math.Clamp(LastingRoom(net, GroupOf(i), calm: false, free), int.MinValue, int.MaxValue);
                    if (t.DrainKw > 0) lasts = Math.Min(lasts, need - t.DrainKw);
                    int steady = 0; // Sturm zählt nicht als frei, ein halb leerer Bunker schon
                    for (int k = 0; k < _sources.Count; k++) if (_islandOf[k] == net && _sources[k] is { ReachesCity: true } p) { int more = p.RestKw; has += more; steady += p is Plant ? more : p.ReserveKw; }
                    has = Math.Clamp(has, 0, Math.Max(0, steady));
                    if (fits && lasts >= need) has = Math.Max(has, need); // ein Teil kommt über die Masten aus einem anderen Netz
                    fits &= lasts >= need; // guter Wind, eine volle Batterie oder ein voller Bunker helfen eine Weile, der Vertrag läuft länger
                }
            }
            c.Offer = new(c.OfferKw, LoyalPrice(c), need, fits && calm, calm, has, lasts, tried[i]?.CalmShortKw ?? 0, tried[i]?.DrainKw ?? 0);
        }
    }

    void StepContracts()
    {
        FindOffers();
        for (int i = 0; i < _cities.Count; i++)
        {
            var city = _cities[i];
            if ((city.Offer != null) != MayOffer(city)) _gridDirty = true; // Wartezeit vorbei
            if (city.Contract is not { } c) continue;
            bool full = c.SuppliedKw >= c.Kw, failing = c.Failing;
            if (full && c.ShortTicks > 0 && ++c.Steady >= ContractRules.SteadyTicks) c.ShortTicks = c.Steady = 0;
            _gridDirty |= failing && !c.Failing;
            if (c.ShortTicks == 0 && full)
            {
                if (++c.CleanTicks % DayTicks != 0) continue;
                long bonus = c.NextBonus;
                c.BonusShift = 0;
                Credit(bonus); ContractBonus += bonus; c.Extra += bonus; city.DealBonus += bonus;
                if (city.Trust < ContractRules.MaxTrust && ++city.TrustDays >= ContractRules.DaysFor(city.Trust)) { city.Trust++; city.TrustDays = 0; _gridDirty = true; }
                continue;
            }
            if (!full) { c.ShortTicks++; c.Steady = 0; }
            if (!c.Failing) { c.CleanTicks++; if (c.CleanTicks % DayTicks == 0) c.CleanTicks--; continue; } // ein Tag endet nicht mitten in der Schonfrist
            if (full) continue; // die Pause ist zu kurz, der Ausfall läuft weiter, kostet aber gerade nichts
            c.CleanTicks = c.BonusShift = 0; city.TrustDays = 0;
            if (c.ShortTicks == ContractRules.GraceTicks) { city.Trust = Math.Max(0, city.Trust - 1); _gridDirty = true; }
            if ((c.ShortTicks - ContractRules.GraceTicks) % ContractRules.FineEvery != 0) continue;
            PayFine(city, c);
        }
    }

    /// <summary>Niemand geht pleite: Das Geld für ein erstes Kraftwerk bleibt immer übrig.</summary>
    void PayFine(City city, Contract c)
    {
        long fine = Math.Clamp(Money - PlantReserve, 0, c.Fine);
        Money -= fine; Fines += fine; c.Extra -= fine; city.DealFines += fine;
    }

    /// <summary>Nimmt das Angebot der Stadt an, neu oder statt des laufenden Vertrags. Nur, wenn der Strom dafür reicht.</summary>
    public bool TrySign(int city)
    {
        if (city < 0 || city >= _cities.Count || _cities[city].Offer == null) return false; // direkt nach dem Laden gibt es noch keins
        if (_dirty) { Rebuild(); SolveGrid(); _gridDirty = true; } // in der Pause umgebaut: Das Angebot von eben gilt nicht mehr
        if (_cities[city] is not { Offer: { Fits: true } o } c) return false;
        if (c.Contract == null) c.Contract = new Contract { SignedAt = Tick };
        c.Contract.BonusShift -= (o.Bonus - c.Contract.Bonus) * (c.Contract.CleanTicks % DayTicks) / DayTicks;
        (c.Contract.Kw, c.Contract.Price) = (o.Kw, o.Price);
        c.Offer = null;
        c.Contract.SuppliedKw = o.Kw; // genau so kommt es ab dem nächsten Tick an
        SolveGrid(); // gleich jetzt: In der Pause vergeht kein Tick, und eine zweite Stadt darf nicht denselben Strom versprochen bekommen
        _gridDirty = true;
        return true;
    }

    public bool TryCancel(int city)
    {
        if (city < 0 || city >= _cities.Count || _cities[city] is not { Contract: not null } c) return false;
        if (c.Contract is { ShortTicks: > 0, Failing: false } late) PayFine(c, late); // Kündigen rettet nicht vor der Strafe
        c.Contract = null;
        c.Trust = Math.Max(0, c.Trust - 1); c.TrustDays = 0;
        c.NoOfferUntil = Tick + ContractRules.CancelWaitDays * DayTicks;
        c.Offer = null;
        if (!_cities.Exists(o => o.Contract != null)) { foreach (var s in _stores) s.Keep = 0; RefreshStores(); } // gleich jetzt, nicht erst beim nächsten Blick auf die Uhr. Hat eine andere noch einen, dauert es höchstens fünf Sekunden
        CountDeals(); _gridDirty = true;
        return true;
    }
}
