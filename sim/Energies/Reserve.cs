namespace Fabrik.Sim;

// Verträge gehen vor: Wird ein Speicher knapp, hebt er den Rest für sie auf, und die Städte werden zuerst dunkel. Sonst zehrte eine Stadt, die nach dem
// Unterschreiben weiterwächst, am selben Vorrat, und der Vertrag kostete in der nächsten Flaute Strafe. Wo kein Vertrag hinkommt, und wo die Kohle ihn
// allein trägt, gibt jeder Speicher alles her. Gerechnet wird je Kabelnetz zwischen den Städten, denn durch eine Stadt fließt nichts hindurch.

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
    /// <summary>Speicher, die Verträge erreichen, mit allem, was sie füllt und leert. Zwei Kabelnetze an derselben Stadt sind zwei Bereiche.</summary>
    sealed class DealArea
    {
        /// <summary>Was Verträgen und Fabrik fehlt, mit Verlust, nachdem Kohle und Öl gebracht haben, was durch die Kabel passt.</summary>
        public long LackKw;
        /// <summary>Wind im Schnitt.</summary>
        public long WindKw;
        /// <summary>In jedem Schritt des Tages: was die Module mindestens bringen, was dazu die Türme in den Sand bringen, und was die Städte daneben noch brauchen, nachdem auch sie Kohle und Öl bekommen haben.</summary>
        public readonly long[] SunKw = new long[DayPlan.Steps], HeatKw = new long[DayPlan.Steps], TownKw = new long[DayPlan.Steps];
        public bool Sunny;
        public readonly List<Store> Stores = [];
        /// <summary>So viel Hitze bekommt jeder mittags von den Türmen, in kW.</summary>
        public readonly Dictionary<Store, long> Heat = [];
        public long StoresKw => Stores.Sum(s => (long)s.MaxKw);

        /// <summary>
        /// So viel müssen die Speicher den Verträgen noch geben, bis die Sonne sie wieder füllt, als wehte bis dahin kein Wind, mindestens aber durch eine Flaute,
        /// die jetzt anfängt. In kW mal Tick, dazu das Meiste auf einmal. Gegen Morgen wird es immer weniger, deshalb bleibt ein Netz, dessen Speicher für
        /// die ganze Nacht reichen, auch mit Vertrag hell.
        /// </summary>
        public Want Until(int dayTick)
        {
            Want night = default, calm = default; int left = DayPlan.CalmTicks; bool empties = true;
            for (int n = 0; n < DayPlan.Steps && (empties || left > 0); n++)
            {
                int at = (dayTick / DayPlan.StepTicks + n) % DayPlan.Steps, ticks = DayPlan.StepTicks - (n > 0 ? 0 : dayTick % DayPlan.StepTicks), still = Math.Min(left, ticks);
                long lacks = Math.Max(0, LackKw - SunKw[at]); left -= still;
                empties &= SunKw[at] + HeatKw[at] + WindKw < LackKw + TownKw[at]; // ab hier füllen sie sich wieder
                if (lacks == 0) continue;
                if (still > 0) calm = calm.And(Math.Min(lacks, WindKw) * still, lacks, still, at);
                if (empties) night = night.And(lacks * ticks, lacks, ticks, at);
            }
            return night.Need >= calm.Need ? night : calm;
        }
        /// <param name="Arc">So viel Sonne bekommen die Türme in dieser Zeit noch, als Ticks bei voller Mittagssonne</param>
        public readonly record struct Want(long Need, long PeakKw, long Arc)
        {
            public Want And(long need, long kw, int ticks, int step) => new(Need + need, Math.Max(PeakKw, kw), Arc + (long)DayPlan.LowArc[step] * ticks / SunRules.Full);
        }

        /// <summary>
        /// So viel gibt jeder dafür höchstens her. Alle geben gleich viel ab, die leersten sind also zuerst leer, und danach müssen die übrigen es allein
        /// schaffen. Deshalb zählt keiner länger, als die Leistung derer reicht, die mindestens so lange durchhalten.
        /// </summary>
        public long[] Gives(Want want)
        {
            long lasts = 0, power = 0; var full = Stores.Select(s => s.Ready ? (s.Planned + Heat.GetValueOrDefault(s) * want.Arc) / s.MaxKw : 0).ToArray(); // in Ticks bei voller Leistung. Ist er eben leergelaufen, gibt er erst mit etwas Polster wieder
            foreach (int i in Enumerable.Range(0, full.Length).OrderByDescending(i => full[i])) { lasts = full[i]; power += Stores[i].MaxKw; if (power >= want.PeakKw) break; }
            return [.. full.Select((t, i) => Math.Min(t, lasts) * Stores[i].MaxKw)];
        }
    }

    /// <summary>Wird nur im festen Takt gerechnet und steht im Spielstand, sonst hinge das Ergebnis daran, wann gespeichert wurde.</summary>
    void KeepForDeals()
    {
        foreach (var s in _stores) s.Keep = 0;
        foreach (var a in DealAreas())
        {
            if (a.Stores.Count == 0 || a.LackKw <= 0) continue;
            if (!a.Sunny) { foreach (var s in a.Stores) s.Keep = Half(s); continue; } // nur der Wind füllt sie wieder, und die nächste Flaute kann gleich kommen
            var want = a.Until(DayTick); if (want.Need == 0) continue;
            long need = want.Need + a.Stores.Sum(s => s.Capacity) / 100 * ReserveRules.SparePercent, all = 0; var gives = a.Gives(want); foreach (long kw in gives) all += kw;
            // Solange alle zusammen genug haben, hält keiner etwas zurück, auch nicht der leerste
            for (int i = 0; i < gives.Length; i++) a.Stores[i].Keep = Math.Max(a.Stores[i].Keep, all <= need ? Half(a.Stores[i]) : (long)Int128.Min(Half(a.Stores[i]), (Int128)need * gives[i] / all));
        }
        static long Half(Store s) => s.Capacity / 100 * ReserveRules.MostPercent;
    }

    /// <summary>Stellt zusammen, was welchen Verträgen hilft. Hängen mehrere an denselben Kabeln, teilen sie sich alles.</summary>
    List<DealArea> DealAreas()
    {
        var all = new List<DealArea>(); int n = _joints.Length, cities = n + _sources.Count, factory = cities + _cities.Count;
        if (_stores.Count == 0 || _net.Length < factory) return all;
        bool Deal(int node) => _cities[node - cities] is { Connected: true, Contract: not null };
        var gives = new bool[cities]; var of = new DealArea?[cities]; var queue = new Queue<int>();
        for (int i = cities; i < factory; i++) if (Deal(i)) queue.Enqueue(i);
        while (queue.Count > 0) foreach (var e in _net[queue.Dequeue()]) if (e.To < cities && !gives[e.To] && e.Back.Cap > 0) { gives[e.To] = true; queue.Enqueue(e.To); } // rückwärts, von der Stadt zu den Quellen
        for (int i = cities; i < factory; i++)
        {
            if (!Deal(i)) continue;
            foreach (var start in _net[i])
            {
                if (start.To >= cities || !gives[start.To] || of[start.To] != null) continue;
                var a = of[start.To] = new DealArea(); all.Add(a); queue.Enqueue(start.To);
                while (queue.Count > 0)
                {
                    int node = queue.Dequeue(); if (node >= n && !_sources[node - n].IsHub) continue; // auch durch ein Kraftwerk fließt nichts hindurch
                    foreach (var e in _net[node]) if (e.To < cities && gives[e.To] && of[e.To] == null) { of[e.To] = a; queue.Enqueue(e.To); }
                }
            }
        }
        if (all.Count == 0) return all;
        List<DealArea> At(int node) => [.. _net[node].Select(e => e.To < cities ? of[e.To] : null).Append(node < cities ? of[node] : null).OfType<DealArea>().Distinct()];

        var steady = new long[_sources.Count]; var at = new Dictionary<Store, List<DealArea>>(); var fed = new bool[_groups + 1]; // was dort an Masten hängt, hat auch in der Flaute Strom
        for (int i = 0; i < _sources.Count; i++) fed[_groupOf[n + i]] |= _sources[i] is Plant or Burner or Store;
        for (int i = 0; i < _sources.Count; i++)
        {
            if (_sources[i] is Plant) steady[i] = OwnCoalKw(i); else if (_sources[i] is Burner b) steady[i] = SureKw(b, fed);
            foreach (var a in At(n + i))
                if (_sources[i] is Turbine t) a.WindKw += (long)t.MaxKw * WindRules.CountPercent / 100;
                else if (_sources[i] is Inverter v) { a.Sunny |= v.ModulesKw > 0; for (int k = 0; k < DayPlan.Steps; k++) a.SunKw[k] += v.At(DayPlan.LowArc[k]); }
                else if (_sources[i] is Store s) { a.Sunny |= s.Heated; a.Stores.Add(s); at[s] = At(n + i); }
        }
        foreach (var t in _sunTowers)
        {
            long room = t.Stores.Sum(s => s.Capacity);
            foreach (var s in t.Stores)
            {
                long noon = (long)t.SteadyNoonKw * s.Capacity / room;
                foreach (var a in at.GetValueOrDefault(s, [])) { a.Heat[s] = a.Heat.GetValueOrDefault(s) + noon; for (int k = 0; k < DayPlan.Steps; k++) a.HeatKw[k] += noon * DayPlan.LowArc[k] / SunRules.Full; }
            }
        }

        // Was Kohle und Öl sicher bringen, muss nicht im Speicher liegen. Erst bekommt es die Fabrik, dann die Verträge, und nur, was durch die Kabel passt
        var open = new int[_rooms.Room.Length]; foreach (var edges in _net) foreach (var e in edges) open[e.Nr] = e.Cap;
        for (int i = 0; i < _poleNets.Count; i++)
        {
            long lacks = _poleNets[i].NeedKw - Bring(factory + 1 + i, _poleNets[i].NeedKw, steady, open); if (lacks <= 0) continue;
            var near = At(factory + 1 + i).Where(a => a.Stores.Count > 0).ToList(); long kw = near.Sum(a => a.StoresKw); foreach (var a in near) a.LackKw += lacks * a.StoresKw / kw; // alle geben gleich viel von ihrer Leistung
        }
        for (int i = cities; i < factory; i++)
        {
            if (!Deal(i)) continue;
            long kw = _cities[i - cities].Contract!.Kw * (100L + ReserveRules.LossPercent) / 100, lacks = kw - Bring(i, kw, steady, open);
            foreach (var a in At(i)) a.LackKw += lacks;
        }
        if (all.Exists(a => a.Sunny && a.LackKw > 0)) for (int i = 0; i < _cities.Count; i++) // ohne Sonne spielen die Städte keine Rolle
        {
            if (_cities[i] is not { Connected: true } c) continue;
            var needs = new int[DayPlan.Steps]; for (int k = 0; k < needs.Length; k++) needs[k] = c.KwLater(DayPlan.TickOf(k));
            long got = Bring(cities + i, needs.Max(), steady, open); foreach (var a in At(cities + i)) for (int k = 0; k < needs.Length; k++) a.TownKw[k] += Math.Max(0, needs[k] - got);
        }
        return all;
    }

    /// <summary>
    /// Was käme davon bis zum Ziel? Immer auf dem kürzesten Weg, der noch Platz hat. Nur gerechnet, am Netz ändert sich nichts.
    /// </summary>
    /// <param name="left">so viel hat jede Quelle dafür übrig. Was ankommt, ist danach abgezogen</param>
    /// <param name="room">so viel passt noch durch jede Verbindung</param>
    long Bring(int goal, long want, long[] left, int[] room)
    {
        int n = _joints.Length, factory = LabNode - _poleNets.Count - 1; long got = 0; var way = new Edge?[_net.Length]; var queue = new Queue<int>();
        while (got < want)
        {
            int from = -1; Array.Clear(way); queue.Clear(); queue.Enqueue(goal);
            while (queue.Count > 0 && from < 0) foreach (var e in _net[queue.Dequeue()]) // rückwärts, vom Ziel zu den Quellen
            {
                if (e.To == goal || e.To == factory || e.To >= LabNode || way[e.To] != null || room[e.Back.Nr] <= 0) continue;
                way[e.To] = e.Back; queue.Enqueue(e.To); if (e.To >= n && e.To < n + left.Length && left[e.To - n] > 0) { from = e.To; break; }
            }
            if (from < 0) break;
            long part = Math.Min(want - got, left[from - n]); for (int at = from; at != goal; at = way[at]!.To) part = Math.Min(part, room[way[at]!.Nr]);
            for (int at = from; at != goal; at = way[at]!.To) { var e = way[at]!; room[e.Nr] -= (int)part; room[e.Back.Nr] += (int)part; }
            left[from - n] -= part; got += part;
        }
        return got;
    }

    /// <summary>
    /// Ist es in dieser Stadt dunkel, weil ein Speicher seinen Rest für Verträge aufhebt? Nur, wenn dessen Strom für ein Stockwerk mehr auch noch durch die
    /// Kabel passte, und wenn ihn nicht vorher eine andere Stadt oder ein Labor bekäme.
    /// </summary>
    public bool WaitsForDeals(City c)
    {
        int at = _cities.IndexOf(c), n = _joints.Length, cities = n + _sources.Count; if (at < 0 || _dirty || !c.Connected || c.FullyLit || _net.Length <= cities + at || !_stores.Exists(s => s.Keeps)) return false;
        long floor = c.StepKw * 5L / 4; // mit dem, was unterwegs verloren geht
        var left = new long[_sources.Count]; var room = (int[])_rooms.Room.Clone();
        for (int i = 0; i < left.Length; i++)
        {
            if (_sources[i] is Store { Keeps: true } s && _groupOf[n + i] == GroupOf(at)) left[i] = Math.Max(0, s.AvailableKw - s.LoadKw);
        }
        if (LabMode == LabMode.First) for (int i = 0; i < _poleNets.Count; i++) if (_poleNets[i].LabNeedKw > _poleNets[i].LabKw) Bring(LabNode - _poleNets.Count + i, _poleNets[i].LabNeedKw - _poleNets[i].LabKw, left, room);
        // Erst kommt jede Stadt der Reihe nach bis zu ihrem Bedarf vom Tag dran, dann jede mit dem, was sie abends mehr braucht
        bool evening = c.SuppliedKw + c.StepKw > Math.Min(c.DemandKw, c.DayKw); // nur ganze Stockwerke leuchten
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < _cities.Count; i++)
            {
                if (i == at && pass == (evening ? 1 : 0)) return Bring(cities + at, floor, left, room) >= floor;
                var o = _cities[i]; int day = Math.Min(o.DemandKw, o.DayKw), lacks = pass == 0 ? day - o.SuppliedKw : o.DemandKw - Math.Max(day, o.SuppliedKw);
                if (i != at && o.Connected && lacks > 0) Bring(cities + i, lacks * 105L / 100, left, room); // ein wenig geht unterwegs verloren
            }
        return false;
    }
}
