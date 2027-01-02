namespace Fabrik.Sim;

// Netze, die von der Sonne leben: Für sie rechnet DayPlan bei jeder Verteilung einen ganzen Tag voraus. Alle anderen Netze zählen freie
// Leistung wie bisher (CountFree in Power.cs), deshalb laufen Spiele ohne Sonne genauso weiter.

public sealed partial class City
{
    /// <summary>Ihr Netz hat Sonne, aber nachts reicht der Strom schon für das nicht, was heute da ist. Dann wächst sie nicht weiter.</summary>
    internal bool NightShort;
    /// <summary>So viel mehr Tagesbedarf trägt ihr Netz auch durch die Nacht. Nur so viele Häuser wachsen gleichzeitig, damit das letzte Stockwerk nicht zu viel ist.</summary>
    internal int NightRoomKw = int.MaxValue;
    int KwFor(int lot) => KwOf(AreaOf(lot), 100);
    /// <summary>So viel braucht das nächste Stockwerk, und so viel brauchen alle, an denen gebaut wird.</summary>
    internal int NextKw => _sites.Count > 0 ? KwFor(_sites[0].Lot) : NextLot() is >= 0 and var lot ? KwFor(lot) : 0;
    internal int GrowingKw { get { int kw = 0; foreach (var s in _sites) kw += KwFor(s.Lot); return kw; } }
    /// <summary>Bedarf des jetzigen Ausbaus zu einer anderen Uhrzeit.</summary>
    internal int KwLater(int dayTick) => KwOf(Steps, CityRules.LoadPercent(Type, dayTick));
}

public sealed partial class World
{
    /// <summary>Je Netz der Tagesplan, null bei Netzen ohne Sonne. Gilt bis zur nächsten Verteilung.</summary>
    DayPlan?[] _plans = [];
    /// <summary>In diesen Netzen gibt es Sonne, bekannt seit dem letzten Umbau.</summary>
    bool[] _sunny = [];
    bool AnySun => Array.IndexOf(_sunny, true) >= 0;
    /// <summary>Je Mast-Netz die Nummern der Netze, die hineinspeisen.</summary>
    int[][] _poleIslands = [];

    /// <summary>Was CountCoal beim letzten Blick auf die Uhr ergab.</summary>
    int _coalPermille;

    /// <summary>Alles, was sich zwischen zwei Verteilungen ändert, ohne eine neue auszulösen, wird nur im festen Takt abgelesen und steht im Spielstand.</summary>
    void LookAhead()
    {
        foreach (var s in _stores) s.Planned = s.Stored;
        KeepForDeals();
        _coalPermille = Knows(Tech.Solar) ? CountCoal() : 0;
    }

    /// <summary>Lebt diese Stadt auch von der Sonne?</summary>
    public bool HasSun(City c) => _cities.IndexOf(c) is >= 0 and var i && _islandOf.Length == _sources.Count + _cities.Count && IslandOf(i) < _sunny.Length && _sunny[IslandOf(i)];

    /// <summary>Stehen Windräder, Solarfelder und so weiter an den Kabeln dieser Stadt oder an Masten, die sie sich mit anderen Netzen teilt?</summary>
    public bool Near<T>(City c) where T : Source
    {
        int at = _cities.IndexOf(c); if (at < 0 || _islandOf.Length != _sources.Count + _cities.Count || _groupOf.Length != _net.Length) return false;
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is T && _groupOf[_joints.Length + i] == GroupOf(at)) return true;
        return false;
    }

    /// <summary>Nach jedem Umbau: Wo scheint die Sonne hinein? Speicher geben dort erst nach der Kohle ab.</summary>
    void FindSun()
    {
        var lit = new bool[_net.Length]; var queue = new Queue<int>(); int n = _cables.Count;
        for (int i = 0; i < _sources.Count; i++) if (_sources[i].Charges && _sources[i] is not Inverter { ModulesKw: 0 }) { lit[n + i] = true; queue.Enqueue(n + i); }
        while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()]) if (!lit[e.To] && e.Cap > 0) { lit[e.To] = true; queue.Enqueue(e.To); } // in eine Stadt geht Strom nur hinein
        foreach (var s in _stores) s.InReach = s.Heated || lit[n + _sources.IndexOf(s)];
        _sunny = new bool[_islandOf.Length + 1];
        for (int i = 0; i < _sources.Count; i++) _sunny[_islandOf[i]] |= _sources[i] is Inverter { ModulesKw: > 0 } or SandStore { Heated: true };
        for (int i = 0; i < _sources.Count; i++) if (_sources[i] is Store s) s.Late = _sunny[_islandOf[i]];
    }

    /// <summary>
    /// So viel Promille ihrer Leistung halten die Kohlekraftwerke auf Dauer, gemessen an dem, was die Minen mit vollem Strom fördern und die Koker an Koks geben. Mit Sonne stehen sie am Tag
    /// still, dann ist jeder Bunker voll, auch wenn nachts nur halb so viel Kohle nachkommt. Was ohne Kabel, ohne Pumpe oder ohne Kohle nur noch dasteht, zählt nicht mit,
    /// und auch nicht die Minen, deren Kohle nur dorthin führt.
    /// </summary>
    internal int CountCoal()
    {
        if (_plants.Count == 0) return 0;
        long energy = 0, size = 0, steps = 0;
        bool Runs(int i) => _plants[i].HasUse && (_plants[i].Endless || _plantCoalKw[i] > 0 || _plants[i] is { Stock: > 0, WaterKw: > 0 });
        bool known = _plantCoalKw.Length == _plants.Count && _coalWaySteps.Length == _coalWayKw.Length, any = known && Enumerable.Range(0, _plants.Count).Any(Runs); var used = new bool[_coalWaySteps.Length];
        for (int i = 0; i < _plants.Count; i++)
        {
            if (any && !Runs(i)) continue;
            var p = _plants[i]; if (known) used[_coalWay[i]] = true; long kw = MaxKwOf(p.Kind); energy += kw / 1000 * EnergyOf(p.Kind, p.Fuel); size += kw / 1000;
        }
        foreach (var m in _miners) if (m.Ore == ItemType.Coal) steps += m.OwnPower || m.Feeder != null ? m.Cells * MinerSpeedPercent : 0;
        if (known) for (int i = 0; i < used.Length; i++) if (!used[i]) steps -= _coalWaySteps[i];
        long mined = steps * (energy / size) / Miner.ProgressNeeded;
        foreach (var m in _works)
            if (m.Feeder != null) foreach (var part in m.Recipe.In)
                if (part.Item == ItemType.Coal) mined -= part.Count * (energy / size) / (m.Recipe.Steps * m.Recipe.StepTicks);
        return (int)Math.Clamp((mined + CokePower(energy / size)) / size, 0, 1000);
    }

    /// <summary>
    /// Zurück nach so langer Zeit: Die Speicher sind so voll, wie sie es um diese Uhrzeit wären, wenn alles weitergelaufen ist. Sonst stünde man am Abend
    /// mit dem Vorrat vom Morgen da, und die Nacht wäre dunkel, obwohl dort nichts fehlt. Nur in Netzen mit Sonne, die anderen kennen keinen Tag.
    /// </summary>
    /// <param name="landKw">so viel ging die ganze Zeit über die Fernleitung hinaus</param>
    internal void CatchUp(long ticks, int landKw)
    {
        int steps = (int)Math.Min(ticks / DayPlan.StepTicks, 2 * DayPlan.Steps);
        if (steps == 0 || _stores.Count == 0 || !Knows(Tech.Solar)) return;
        Settle();
        int from = (DayTick / DayPlan.StepTicks - steps + 2 * DayPlan.Steps) % DayPlan.Steps;
        var spare = _plans.Select((p, net) => p != null && _exportNets.Contains(net) ? p.SpareFlatNow(from * DayPlan.StepTicks) : 0).ToArray(); long all = spare.Sum();
        for (int net = 0; net < _plans.Length; net++) _plans[net]?.Pass(from, steps, all == 0 ? 0 : Math.Min(landKw, all) * spare[net] / all);
        foreach (var s in _stores)
            if (PlanAt(_islandOf[_sources.IndexOf(s)]) is { } plan)
                s.Planned = s.Stored = plan.Free >= 0 ? plan.FillOf(s) : Math.Max(s.Stored, plan.FillOf(s)); // trägt es sich nicht selbst, ist die Rechnung zu grob, um etwas wegzunehmen
        foreach (var t in _sunTowers) // was an keinem Kabel hängt, hat der Turm längst mit gefüllt. Sonst fiele ab jetzt alle Hitze erst dort hinein
        {
            if (t.NoonKw == 0 || !t.Stores.Exists(s => s.ReachesCity)) continue;
            long level = t.Stores.Where(s => s.ReachesCity).Max(s => s.Stored);
            foreach (var s in t.Stores) if (!s.ReachesCity) s.Planned = s.Stored = Math.Max(s.Stored, Math.Min(s.Capacity, level));
        }
        _dirty = true; // ab hier rechnet alles neu, genau wie nach dem Laden
    }

    /// <summary>Stellt für jedes Netz mit Sonne zusammen, was es über den Tag braucht und hat.</summary>
    void PlanDays(int[] supplied)
    {
        _plans = [];
        if (!AnySun) return;
        _plans = new DayPlan?[_sunny.Length];
        for (int i = 0; i < _plans.Length; i++) if (_sunny[i]) _plans[i] = new DayPlan();
        for (int i = 0; i < _sources.Count; i++)
        {
            if (_plans[_islandOf[i]] is not { } plan) continue;
            switch (_sources[i])
            {
                case Plant p: long mined = Math.Min((long)MaxKwOf(p.Kind) * _coalPermille / 1000, p.AvailableKw); plan.SteadyKw += mined; plan.ThinKw += mined - OwnCoalKw(i); break;
                case Burner b: plan.SteadyKw += Math.Min(b.SteadyKw, b.AvailableKw); break;
                case Turbine t: plan.WindKw += (long)t.MaxKw * WindRules.CountPercent / 100; break;
                case Inverter v: plan.AddInverter(v.ModulesKw, v.MaxKw); break;
            }
        }
        foreach (var plan in _plans) if (plan != null) plan.ThinKw = Math.Max(0, plan.ThinKw); // ein Kraftwerk mit vielen Minen gleicht im selben Netz eins mit wenigen aus
        for (int pass = 0; pass < 2; pass++) // Batterien zuerst, sie laden auch zuerst
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_sources[i] is not Store { InReach: true } s || s is Battery != (pass == 0) || _plans[_islandOf[i]] is not { } plan) continue;
                plan.AddStore(s);
            }
        for (int i = 0; i < _cities.Count; i++)
        {
            var c = _cities[i];
            if (!c.Connected || _plans[IslandOf(i)] is not { } plan) continue;
            long loss = supplied[i] > 0 ? Math.Min(500, 1000L * _lastLoss[i] / supplied[i]) : 0;
            for (int s = 0; s < DayPlan.Steps; s++)
            {
                int at = DayPlan.TickOf(s);
                plan.LoadKw[s] += (long)(c.KwLater(at) + (c.Contract?.Kw ?? 0)) * (1000 + loss) / 1000;
                if (!c.Built) plan.Shape[s] = Math.Max(plan.Shape[s], (int)(CityRules.LoadPercent(c.Type, at) * (1000 + loss) / 1000));
            }
        }
        for (int i = 0; i < _poleNets.Count; i++)
        {
            int kw = _poleNets[i].NeedKw + (LabMode == LabMode.First ? _poleNets[i].LabNeedKw : 0);
            foreach (int net in _poleIslands[i]) _plans[net]?.AddLoad(kw / _poleIslands[i].Length);
        }
        foreach (var t in _sunTowers) if (t is { NoonKw: > 0, Stores.Count: > 0 }) ShareHeat(t); // erst hier, dafür muss der Bedarf schon feststehen
        foreach (var plan in _plans) plan?.Close(); // die Fernleitung fehlt hier mit Absicht: Sie bekommt nur, was übrig ist
    }

    /// <summary>In Netzen mit Sonne für Verträge frei: nur, wofür die Minen an den eigenen Kraftwerken auch Kohle bringen.</summary>
    int FreeForDeals(int net, int[] free) => (int)Math.Max(int.MinValue / 4, free[net] - (PlanAt(net)?.ThinKw ?? 0));
    /// <summary>So viel bringen die Minen an seinem eigenen Kohlenweg auf Dauer. Was sich mehrere teilen, zählt nach ihrer Größe, aber keinem mehr, als bis zu ihm gelangt.</summary>
    long OwnCoalKw(int plant)
    {
        if (_plants[plant].Endless) return MaxKwOf(_plants[plant]);
        long Cap(int i) => _plants[i].HasUse ? Math.Min(MaxKwOf(_plants[i]), _plantCoalKw[i]) : 0; // ohne Kabel verbrennt es nichts
        long all = 0; for (int i = 0; i < _plants.Count; i++) if (_coalWay[i] == _coalWay[plant]) all += Cap(i);
        return Math.Min(Cap(plant), _coalWayKw[_coalWay[plant]] * Cap(plant) / Math.Max(1, all));
    }

    /// <summary>Vor der Fernleitung: Trägt ein Netz mit Sonne nicht alles durch die Nacht, gibt es nur ab, was es Tag und Nacht übrig hat. Sonst liefen den Städten nachts die Speicher leer.</summary>
    void HoldForNight()
    {
        foreach (int net in _exportNets) if (PlanAt(net) is { } plan && !plan.LastsFromNow(DayTick, 0, ExportWantKw, keep: DayPlan.ExportKeep)) Hold(net, plan.SpareFlatNow(DayTick));
    }
    DayPlan? PlanAt(int net) => net < _plans.Length ? _plans[net] : null;

    /// <summary>In Netzen mit Sonne zählt nur, was auch nachts reicht. Überschreibt, was CountFree dort gezählt hat.</summary>
    void CountNights(int[] free)
    {
        for (int i = 0; i < _plans.Length; i++) if (_plans[i] is { } plan) free[i] = (int)Math.Clamp(plan.Free, int.MinValue / 4, int.MaxValue / 4);
    }

    /// <summary>
    /// In Netzen mit Sonne wächst eine Stadt nur, wenn das nächste Stockwerk auf Dauer hell bleibt und auch schon heute Nacht. Sonst stünde sie
    /// am ersten Abend mit leeren Speichern im Dunkeln.
    /// </summary>
    void LimitGrowth(int[] free)
    {
        for (int i = 0; i < _cities.Count; i++) (_cities[i].NightShort, _cities[i].NightRoomKw) = (false, int.MaxValue);
        for (int net = 0; net < _plans.Length; net++)
        {
            if (_plans[net] is not { } plan) continue;
            int used = 0;
            for (int i = 0; i < _cities.Count; i++)
            {
                var c = _cities[i];
                if (!c.Connected || c.Built || IslandOf(i) != net) continue;
                c.NightRoomKw = Math.Max(0, free[net] - used - plan.MeanLoadKw / 50); // etwas Luft, der Verlust in den Kabeln ist nachts ein anderer
                c.NightShort = free[net] < 0 || c.NextKw > c.NightRoomKw || !plan.LastsFromNow(DayTick, used + c.NextKw, 0, keep: DayPlan.GrowKeep);
                if (!c.NightShort) used += Math.Min(c.NightRoomKw, Math.Max(c.NextKw, c.GrowingKw));
            }
        }
    }

    /// <summary>Trägt das Netz dieser Stadt einen Vertrag, auf Dauer und auch schon in dieser Nacht, selbst wenn kein Wind weht? Ohne Sonne immer wahr.</summary>
    internal bool NightHolds(int city, int needKw, bool full = false) => IslandOf(city) >= _plans.Length || _plans[IslandOf(city)] is not { } plan || plan.Carries(DayTick, needKw, full);
    /// <summary>Trüge das Netz das Angebot auch mit vollen Speichern nicht durch eine Nacht ohne Wind? Dann hilft Warten nicht.</summary>
    public bool StoresTooSmall(City c, Offer o) => HasSun(c) && !NightHolds(_cities.IndexOf(c), o.NeedKw, full: true);

    /// <summary>Tagesplan des Netzes dieser Stadt, null ohne Sonne. Gilt bis zur nächsten Verteilung.</summary>
    internal DayPlan? PlanOf(City c) => HasSun(c) && IslandOf(_cities.IndexOf(c)) is var i && i < _plans.Length ? _plans[i] : null;

    /// <summary>So viel fehlt nachts, um das Angebot auf Dauer zu tragen.</summary>
    public int NightShortKw(City city, Offer o)
    {
        int i = _cities.IndexOf(city);
        return i < 0 || !HasSun(city) || IslandOf(i) >= _plans.Length || _plans[IslandOf(i)] is not { } plan ? 0 : (int)plan.Lacks(o.NeedKw, thin: true);
    }
}
