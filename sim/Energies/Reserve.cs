namespace Fabrik.Sim;

// Verträge gehen vor: Wird ein Speicher knapp, hebt er den Rest für sie auf, und die Städte werden zuerst dunkel. Sonst zehrte eine Stadt, die nach dem
// Unterschreiben weiterwächst, am selben Vorrat, und der Vertrag kostete in der nächsten Flaute Strafe. Wo kein Vertrag hinkommt, und wo die Kohle ihn
// allein trägt, gibt jeder Speicher alles her.

public static class ReserveRules
{
    /// <summary>Mehr als so viel von seinem Platz hält kein Speicher zurück. Ohne Sonne ist es immer genau so viel.</summary>
    public const int MostPercent = 50;
    /// <summary>So viel Prozent vom Platz müssen wieder dazukommen, bis auch die Städte wieder daraus leben. Sonst ginge ihr Licht dauernd an und aus.</summary>
    public const int ReleasePercent = 5;
    /// <summary>So viel Prozent kommen auf einen Vertrag obendrauf, für den Verlust in den Kabeln.</summary>
    public const int LossPercent = 10;
    /// <summary>So viel Prozent vom Platz bleiben mit Sonne zusätzlich liegen, sonst wären die Speicher genau bei Sonnenaufgang leer: Den letzten Rest gibt keiner mehr her.</summary>
    public const int SparePercent = 2;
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
    /// <summary>Ein oder mehrere Verträge und alles, was ihnen Strom bringt. Durch andere Städte geht keiner hindurch: Was dahinter steht, gehört nicht dazu.</summary>
    sealed class DealArea
    {
        /// <summary>Was Verträge und Fabrik zusammen brauchen, mit Verlust, und was Kohle und Öl davon sicher bringen.</summary>
        public long FirmKw, SteadyKw;
        /// <summary>Wind im Schnitt.</summary>
        public long WindKw;
        /// <summary>Was die Sonne in jedem Schritt des Tages mindestens bringt, und was die Städte daneben brauchen.</summary>
        public readonly long[] SunKw = new long[DayPlan.Steps], TownKw = new long[DayPlan.Steps];
        public bool Sunny;
        public readonly List<Store> Stores = [];

        /// <summary>
        /// So viel müssen die Speicher den Verträgen noch geben, bis die Sonne sie wieder füllt, als wehte bis dahin kein Wind, mindestens aber durch eine Flaute,
        /// die jetzt anfängt. In kW mal Tick, dazu, wie lange. Was Kohle, Öl und Sonne sicher bringen, muss nicht im Speicher liegen. Gegen Morgen wird es
        /// immer weniger, deshalb bleibt ein Netz, dessen Speicher für die ganze Nacht reichen, auch mit Vertrag hell.
        /// </summary>
        public (long Need, int Ticks) Until(int dayTick)
        {
            long need = 0, calm = 0; int left = DayPlan.CalmTicks, needs = 0, calms = 0; bool empties = true;
            for (int n = 0; n < DayPlan.Steps && (empties || left > 0); n++)
            {
                int at = (dayTick / DayPlan.StepTicks + n) % DayPlan.Steps, ticks = DayPlan.StepTicks - (n > 0 ? 0 : dayTick % DayPlan.StepTicks), still = Math.Min(left, ticks);
                long sure = SteadyKw + SunKw[at], lacks = Math.Max(0, FirmKw - sure); left -= still;
                empties &= sure + WindKw < FirmKw + TownKw[at]; // ab hier füllen sie sich wieder
                if (lacks == 0) continue;
                calm += Math.Min(lacks, WindKw) * still; calms += still;
                if (empties) { need += lacks * ticks; needs += ticks; }
            }
            return need >= calm ? (need, needs) : (calm, calms);
        }
    }

    /// <summary>Wird nur im festen Takt gerechnet und steht im Spielstand, sonst hinge das Ergebnis daran, wann gespeichert wurde.</summary>
    void KeepForDeals()
    {
        foreach (var s in _stores) s.Keep = 0;
        foreach (var a in DealAreas())
        {
            if (a.Stores.Count == 0 || a.FirmKw <= a.SteadyKw) continue;
            if (!a.Sunny) { foreach (var s in a.Stores) s.Keep = s.Capacity / 100 * ReserveRules.MostPercent; continue; } // nur der Wind füllt sie wieder, und die nächste Flaute kann gleich kommen
            var (need, ticks) = a.Until(DayTick); if (need == 0) continue;
            need += a.Stores.Sum(s => s.Capacity) / 100 * ReserveRules.SparePercent;
            // Aufgeteilt nach dem, was jeder in dieser Zeit noch geben kann: Solange alle zusammen genug haben, hält keiner etwas zurück, auch nicht der leerste.
            // Sind aber fast alle leer und nur einer ist noch voll, ist dessen Leistung für die Verträge zu klein, und die anderen müssen ihren Rest behalten
            long Gives(Store s) => Math.Min(s.Planned, (long)s.MaxKw * (ticks + DayPlan.StepTicks)); long all = a.Stores.Sum(Gives);
            foreach (var s in a.Stores) { long half = s.Capacity / 100 * ReserveRules.MostPercent; s.Keep = all <= need ? half : (long)Int128.Min(half, (Int128)need * Gives(s) / all); }
        }
    }

    /// <summary>Stellt zusammen, was welchen Verträgen hilft. Hängen mehrere an denselben Kabeln, teilen sie sich alles.</summary>
    List<DealArea> DealAreas()
    {
        var all = new List<DealArea>(); int n = _joints.Length, cities = n + _sources.Count, factory = cities + _cities.Count;
        if (_stores.Count == 0 || _net.Length < factory) return all;
        bool Deal(int node) => node >= cities && node < factory && _cities[node - cities] is { Connected: true, Contract: not null };
        var gives = new bool[cities]; var of = new DealArea?[factory]; var queue = new Queue<int>();
        for (int i = cities; i < factory; i++) if (Deal(i)) queue.Enqueue(i);
        while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()]) if (e.To < cities && !gives[e.To] && e.Back.Cap > 0) { gives[e.To] = true; queue.Enqueue(e.To); } // rückwärts, von der Stadt zu den Quellen
        for (int i = cities; i < factory; i++)
        {
            if (!Deal(i) || of[i] != null) continue;
            var a = of[i] = new DealArea(); all.Add(a); queue.Enqueue(i);
            while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()]) if ((e.To < cities ? gives[e.To] : Deal(e.To)) && of[e.To] == null) { of[e.To] = a; queue.Enqueue(e.To); }
        }
        if (all.Count == 0) return all;

        for (int i = 0; i < _sources.Count; i++)
        {
            if (of[n + i] is not { } a) continue;
            switch (_sources[i])
            {
                case Plant: a.SteadyKw += OwnCoalKw(i); break;
                case Burner b: a.SteadyKw += b.SteadyKw; break;
                case Turbine t: a.WindKw += (long)t.MaxKw * WindRules.CountPercent / 100; break;
                case Inverter v: a.Sunny |= v.ModulesKw > 0; for (int k = 0; k < DayPlan.Steps; k++) a.SunKw[k] += v.At(DayPlan.LowArc[k]); break;
                case Store s: a.Sunny |= s.Heated; a.Stores.Add(s); break;
            }
        }
        if (_sunTowers.Count > 0)
        {
            var at = new Dictionary<Store, DealArea>(); foreach (var a in all) foreach (var s in a.Stores) at[s] = a;
            foreach (var t in _sunTowers)
            {
                long room = t.Stores.Sum(s => s.Capacity);
                foreach (var s in t.Stores) if (at.TryGetValue(s, out var a)) for (int k = 0; k < DayPlan.Steps; k++) a.SunKw[k] += (long)t.SteadyNoonKw * DayPlan.LowArc[k] / SunRules.Full * s.Capacity / room;
            }
        }
        for (int i = 0; i < _cities.Count; i++)
        {
            var c = _cities[i]; if (!c.Connected) continue;
            foreach (var a in _net[cities + i].Select(e => e.To < cities ? of[e.To] : null).Distinct())
            {
                if (a == null) continue;
                if (Deal(cities + i)) a.FirmKw += c.Contract!.Kw * (100L + ReserveRules.LossPercent) / 100;
                for (int k = 0; k < DayPlan.Steps; k++) a.TownKw[k] += c.KwLater(DayPlan.TickOf(k));
            }
        }
        for (int i = 0; i < _poleNets.Count; i++) // die eigene Fabrik geht allem vor
            foreach (var a in _net[factory + 1 + i].Select(e => e.To < factory ? of[e.To] : null).Distinct()) if (a != null) a.FirmKw += _poleNets[i].NeedKw / _poleIslands[i].Length;
        return all;
    }

    /// <summary>Ist es in dieser Stadt dunkel, weil ein Speicher seinen Rest für Verträge aufhebt? Nur, wenn dessen Strom für ein Stockwerk mehr auch noch durch die Kabel passte.</summary>
    public bool WaitsForDeals(City c)
    {
        int at = _cities.IndexOf(c), n = _joints.Length, could = 0, floor = c.StepKw * 5 / 4; if (at < 0 || _dirty || !c.Connected || c.FullyLit || _net.Length <= n + _sources.Count + at) return false;
        var seen = new bool[n + _sources.Count]; var queue = new Queue<int>([n + _sources.Count + at]);
        while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()])
        {
            if (e.To >= seen.Length || seen[e.To] || e.Back.Cap - e.Back.Flow < floor) continue; // mit dem, was unterwegs verloren geht
            seen[e.To] = true; queue.Enqueue(e.To);
            if (e.To >= n && _sources[e.To - n] is Store { Keeps: true } s && (could += s.AvailableKw - s.LoadKw) >= floor) return true;
        }
        return false;
    }
}
