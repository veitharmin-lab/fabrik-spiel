namespace Fabrik.Sim;

// Vorschau auf den nächsten Tag. Rechnet dieselbe Reihenfolge wie die echte Sekunde in Distribute, nur gröber: jede halbe Minute ein Punkt,
// Stichleitungen zusammengefasst, Verluste pauschal. Dafür kennt sie volle und ausgefallene Leitungen und bleibt schnell genug für die Oberfläche.
public sealed partial class Board
{
    /// <summary>
    /// Ein Punkt der Vorschau in MW. Missing fehlt trotz allem, Spare bliebe übrig und könnte in Speicher. Jam ist der Teil von Missing, für den
    /// es Strom gäbe, er kommt nur nicht durch die Leitungen. Apart ist der Teil von Missing, den Werke in einem einzigen anderen, nicht verbundenen Netz übrig
    /// haben, während im eigenen höchstens noch Speicher einspringen könnten.
    /// </summary>
    public readonly record struct Ahead(int Demand, int Steady, int Weather, int Store, int Missing, int Spare, int Jam = 0, int Apart = 0);

    /// <summary>
    /// Der nächste Tag in Schritten: was gebraucht wird, was die Werke dann hergeben und was davon ankommt. Orte, die gerade wachsen, wachsen weiter,
    /// solange es reicht, und Kunden wechseln weiter wie zuletzt: An einem Tag kommt so leicht ein Drittel dazu.
    /// </summary>
    /// <param name="exam">So, als liefe ab sofort die Prüfung. Auf dem Kontinent fehlt dann zu jeder Zeit die Leitung, deren Ausfall am meisten schadet</param>
    public Ahead[] Outlook(int steps = 120, bool exam = false)
    {
        Settle();
        _whatIf = exam && Spec.Layer == Layer.Planet;
        var day = new DaySketch(this, exam).Run();
        _whatIf = false;
        var all = new Ahead[Math.Max(1, steps)];
        for (int i = 0; i < all.Length; i++)
        {
            // Zwischen den groben Punkten liegt alles auf der Geraden, nur der Bedarf ist genau
            double at = Math.Clamp((i + 0.5) * day.Length / all.Length - 0.5, 0, day.Length - 1), part = at % 1;
            var (a, b) = (day[(int)at], day[Math.Min((int)at + 1, day.Length - 1)]);
            double Mix(double from, double to) => from + (to - from) * part;
            int dayTick = (int)((DayTick + (long)i * World.DayTicks / all.Length) % World.DayTicks), demand = 0, none = 0;
            foreach (var p in _places)
                if (p.Own) continue;
                else if (p.Connected) demand += DemandAt(p, dayTick, a.Days[p.Index]);
                else none += DemandAt(p, dayTick); // hier fehlt immer alles
            all[i] = new Ahead(demand + none, (int)Mix(a.Steady, b.Steady), (int)Mix(a.Weather, b.Weather), (int)Mix(a.Store, b.Store), none + (int)(demand * Mix(a.Missing, b.Missing)), (int)Mix(a.Spare, b.Spare), (int)(demand * Mix(a.Jam, b.Jam)), (int)(demand * Mix(a.Apart, b.Apart)));
        }
        return all;
    }

    /// <summary>Ist es in so vielen Ticks bei der Heimat Nacht?</summary>
    public bool NightAhead(int ticks) => Weather.IsNight(_places[0].Site.X, _places[0].Site.Y, Now + ticks, (DayTick + ticks) % World.DayTicks);

    /// <summary>Der Tag im Groben. Lebt nur für eine Vorschau.</summary>
    sealed class DaySketch
    {
        const int Count = 40, Seconds = World.DayTicks / World.TicksPerSecond / Count;
        /// <param name="Missing">Anteil am Bedarf, Jam und Apart ebenso</param>
        /// <param name="Days">Bedarf am Tag je Ort</param>
        public record struct Point(double Steady, double Weather, double Store, double Missing, double Spare, double Jam, double Apart, long[] Days);

        /// <summary>Ein Werk an seinem Knoten im verkleinerten Netz. Stub ist die Stichleitung, wenn sie weniger trägt als das Werk schafft.</summary>
        sealed class Unit
        {
            public Station S = null!; public int At, Peak, Firm; public Line? Stub; public long Loss;
            public long Stock, Room;           // Speicher und Stauseen
            public int Can, Upper, Want;       // was es jetzt gibt, davon aus der oberen Hälfte, und was ein Speicher noch nähme
            public int Pipe = -1, Unsold, Back; // Back: ab dieser Sekunde läuft ein abgeschaltetes Werk wieder
        }

        readonly Board _b;
        readonly bool _exam;
        readonly PushNet _net = new();
        readonly List<(Line Line, int Arc, int A, int B)> _lines = new();
        readonly List<Unit> _units = new(), _coal, _nuclear;
        readonly List<(Line Line, List<Unit> Behind)> _stubs = new(); // Fernleitungen, an denen nur Werke hängen
        readonly int _nodes, _source, _sink;
        readonly int[] _from, _place, _other, _group;
        readonly double _loss;
        readonly double[] _lossTo; // je Ort, der Weg dorthin zählt auf vollen Leitungen mit
        readonly long[] _size, _average;
        readonly double[] _yours, _drift; // Anteil der Kunden in Tausendsteln und wie viele gerade in zehn Sekunden dazukommen
        readonly bool[] _grows, _serves;
        readonly Dictionary<Field, long> _fields; // Reviere, die im Lauf des Tages leer werden

        public DaySketch(Board b, bool exam)
        {
            (_b, _exam) = (b, exam);
            _loss = b.SuppliedMw > 0 ? 1 + Math.Min(0.3, (double)b.LostMw / b.SuppliedMw) : 1.03;
            _lossTo = b._places.Select(p => p.SuppliedMw - p.BoughtMw is > 0 and var got ? 1 + Math.Min(0.4, (double)p.LostMw / got) : _loss).ToArray();
            _fields = b.Map.Fields.ToDictionary(f => f, f => f.Left);
            _size = b._places.Select(p => (long)p.Size).ToArray();
            _yours = b._places.Select(p => 1000.0 - p.RivalPermille).ToArray();
            _drift = b._places.Select(p => exam || b.Exam is ExamState.Coming or ExamState.Running ? 0.0 : -p.Drift).ToArray(); // in der Prüfung wechselt keiner
            _serves = b._places.Select(p => p.Connected && !p.Own).ToArray();
            _grows = b._places.Select(p => p.Connected && !p.Own && !p.Built && p.Limit is PlaceLimit.None or PlaceLimit.NoPower or PlaceLimit.Evening or PlaceLimit.FullLine).ToArray();
            var used = new bool[b._component.Length]; foreach (var p in b._places) used[b._component[p.Index]] |= !p.Own || p.Connected; // Werke, an denen kein Ort hängt, zählen nicht
            // Werke am Ende einer Leitung an ihren Nachbarn heranziehen, solange die Leitung dabei keine Rolle spielt oder nur dieses eine Werk bremst
            int total = b._realNodes, places = b._places.Count;
            var lines = b._lines.Where(l => l.Edge >= 0).Select(l => (Line: l, A: b.NodeAt(l.A), B: b.NodeAt(l.B))).Where(l => used[b._component[l.A]]).ToArray();
            int[] degree = new int[total], only = new int[total], kids = new int[total], up = new int[total], core = new int[total];
            var peak = new long[total]; var way = new long[total]; var over = new Line?[total]; var gone = new bool[lines.Length];
            Array.Fill(up, -1);
            foreach (var s in b._stations) if (s.Node >= 0 && (s.Spec.MakesPower || s.Spec.IsStore || s.Kind == StationKind.Institute)) peak[s.Node] = b.PeakMw(s);
            for (int i = 0; i < lines.Length; i++) { degree[lines[i].A]++; degree[lines[i].B]++; only[lines[i].A] ^= i; only[lines[i].B] ^= i; }
            var ends = new Queue<int>(Enumerable.Range(places, total - places).Where(n => degree[n] == 1));
            while (ends.TryDequeue(out int n))
            {
                if (degree[n] != 1) continue;
                int i = only[n], to = lines[i].A == n ? lines[i].B : lines[i].A;
                long least = LeastOf(lines[i].Line);
                if (peak[n] > least && kids[n] > 0) continue;
                if (peak[n] > least) over[n] = lines[i].Line;
                (up[n], gone[i], way[n]) = (to, true, (long)LineRules.LossOf(lines[i].Line.Level) * lines[i].Line.Length);
                degree[n]--; only[to] ^= i; kids[to]++; peak[to] += Math.Min(peak[n], least);
                if (--degree[to] == 1 && to >= places) ends.Enqueue(to);
            }
            _group = new int[total];
            for (int n = 0; n < total; n++) if (up[n] < 0 && used[b._component[n]] || n < places) { _group[_nodes] = b._component[n]; core[n] = _nodes++; }
            (_source, _sink) = (_nodes, _nodes + 1);
            _net.Reset(_nodes + 2, lines.Length + 3 * _nodes);
            for (int i = 0; i < lines.Length; i++) if (!gone[i]) _lines.Add((lines[i].Line, _net.Add(core[lines[i].A], core[lines[i].B]), core[lines[i].A], core[lines[i].B]));
            (_from, _place, _other, _held) = (new int[_nodes], new int[_nodes], new int[_nodes], new int[_nodes]);
            for (int n = 0; n < _nodes; n++) (_from[n], _place[n], _other[n]) = (_net.Add(_source, n), _net.Add(n, _sink), _net.Add(n, _sink));
            _average = new long[b._component.Length];
            foreach (var s in b._stations)
            {
                if (s.Node < 0 || s.Kind == StationKind.Hub || !used[b._component[s.Node]]) continue;
                long loss = 0; int n = s.Node; for (; up[n] >= 0; n = up[n]) loss += way[n];
                _units.Add(new Unit
                {
                    S = s, At = core[n], Peak = b.PeakMw(s), Firm = b.FirmMw(s), Stub = over[s.Node], Loss = loss, Stock = s.Stock, Room = s.Kind == StationKind.Hydro ? b.LakeRoom(s) : s.Spec.IsStore ? b.StoreRoom(s) : 0,
                    Pipe = s.Kind == StationKind.Gas && b._pipeOf.TryGetValue(s.Cell, out int g) && g < b._pipes.Count ? g : -1, Unsold = s.Unsold, Back = s.Kind == StationKind.Nuclear ? s.Rest : 0,
                });
                _average[b._component[s.Node]] += b.MeanMw(s);
            }
            foreach (var p in b._places) _average[b._component[p.Index]] += b.CopyMw(p) + (p.Own ? p.OfferMw : 0);
            _coal = _units.Where(u => u.S.Kind == StationKind.Coal).ToList();
            // Wer jetzt schon kaum etwas loswird, schaltet auch zuerst ab. Danach das Werk mit dem weitesten Weg
            _nuclear = _units.Where(u => u.S.Kind == StationKind.Nuclear || u.S.Kind == StationKind.Fusion && u.S.Lit).OrderByDescending(u => u.S.Unsold > 0 || u.S.Rest > 0 || u.S.Load * 100L < u.S.Can * 70L).ThenByDescending(u => u.Loss).ToList();
            if (b.Spec.Layer != Layer.Continent || !exam && b.Exam is not (ExamState.Coming or ExamState.Running)) return;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!gone[i] || !lines[i].Line.Far) continue;
                int leaf = up[lines[i].A] == lines[i].B ? lines[i].A : lines[i].B; var behind = new List<Unit>();
                foreach (var u in _units) for (int n = u.S.Node; n >= 0; n = up[n]) if (n == leaf) { behind.Add(u); break; }
                if (behind.Count > 0) _stubs.Add((lines[i].Line, behind));
            }
        }

        long LeastOf(Line l) { long cap = (long)LineRules.MwOf(l.Level, _b.Spec) * _b.LinePercent / 100; return l.Exposed && _b.Spec.Layer == Layer.Planet ? cap * (100 - _b.StormLines) / 100 : cap; }
        int CapOf(Line l, long tick, int storm)
        {
            if (l.OutUntil > tick) return 0;
            long cap = (long)LineRules.MwOf(l.Level, _b.Spec) * _b.LinePercent / 100;
            return (int)(storm > 0 && l.Exposed ? cap * (1000 - storm * _b.StormLines / 100) / 1000 : cap);
        }

        long _tick; int _storm, _open; bool _labsFirst;
        readonly int[] _held;
        int Clip(Unit u, long mw) => (int)(u.Stub == null ? mw : Math.Min(mw, CapOf(u.Stub, _tick, _storm)));
        void OpenLines() { foreach (var (line, arc, _, _) in _lines) _net.Room[arc] = _net.Room[arc + 1] = CapOf(line, _tick, _storm); for (int n = 0; n < _nodes; n++) foreach (int arc in (ReadOnlySpan<int>)[_from[n], _place[n], _other[n]]) _net.Room[arc] = _net.Room[arc + 1] = 0; }
        /// <summary>Schickt los, was in mw steht, und lässt darin, was keiner nimmt.</summary>
        int Give(int[] mw)
        {
            if (_open <= 0) return 0;
            bool any = false;
            for (int n = 0; n < _nodes; n++) any |= (_net.Room[_from[n]] = mw[n]) > 0;
            if (!any) return 0;
            int sent = 0;
            if (_labsFirst)
            {
                // Mit Vorrang nehmen sich die Institute von jeder Quelle zuerst
                for (int n = 0; n < _nodes; n++) (_held[n], _net.Room[_place[n]]) = (_net.Room[_place[n]], 0);
                sent = _net.Push(_source, _sink);
                for (int n = 0; n < _nodes; n++) _net.Room[_place[n]] = _held[n];
            }
            sent += _net.Push(_source, _sink); _open -= sent;
            for (int n = 0; n < _nodes; n++) { mw[n] = _net.Room[_from[n]]; _net.Room[_from[n]] = 0; }
            return sent;
        }

        public Point[] Run()
        {
            var all = new Point[Count];
            int[] Mw() => new int[_nodes];
            // Was es gibt, in der Reihenfolge des Netzes. X davor ist, was davon am Anfang da war
            int[] always = Mw(), wind = Mw(), cheap = Mw(), fuel = Mw(), own = Mw(), dear = Mw(), last = Mw();
            int[] always0 = Mw(), cheap0 = Mw(), fuel0 = Mw(), dear0 = Mw(), last0 = Mw();
            int[] coal = Mw(), coalPeak = Mw(), kept = Mw(), spare = Mw(), spare0 = Mw(), spareFuel = Mw(), wish = Mw(), firm = Mw(), fusion = Mw(), glow = Mw();
            long[] left = new long[_b._component.Length], idle = new long[left.Length], stuck = new long[left.Length]; var nets = _group.Take(_nodes).Distinct().ToArray(); var pipeUsed = new long[_b._pipes.Count]; var pipeNeed = new long[_b._pipes.Count]; var wells = new long[_b._pipes.Count];
            long skyNeed = 1, oilNeed = Math.Max(1, _b.OilNeed()), oil = _b.OilStock, oilRoom = _b.OilRoom, rigs = 0;
            foreach (var s in _b._stations) if (s.Kind == StationKind.OilRig) rigs += _b.RigMw(s);
            foreach (var u in _units) { if (u.S.Kind == StationKind.Receiver) skyNeed += u.Peak; if (u.Pipe >= 0) pipeNeed[u.Pipe] += u.Peak; }
            foreach (var u in _coal) coal[u.At] += u.S.Last;
            for (int j = 0; j < Count; j++)
            {
                int now = j * Seconds;
                _tick = _b.Now + (long)(now + Seconds / 2) * World.TicksPerSecond; _storm = _b.SolarStorm(_tick);
                int dayTick = (int)((_b.DayTick + _tick - _b.Now) % World.DayTicks), calm = _exam && _b.Spec.Layer == Layer.Country && _b.ExamCalm(_tick) == 100 ? CalmPercent : 100;
                if (j % 4 == 0) Plan(firm);

                // ---- Was es gibt ----
                foreach (var a in (ReadOnlySpan<int[]>)[always, wind, cheap, fuel, own, dear, last, wish, kept, coalPeak, fusion]) Array.Clear(a);
                Array.Clear(wells); Array.Clear(pipeUsed); Array.Clear(stuck);
                int Cut(Unit u, long mw) { int can = Clip(u, mw); stuck[_group[u.At]] += mw - can; return can; } // was am Ende einer Leitung nicht wegkommt, steckt auch fest
                for (int i = 0; i < wells.Length; i++) foreach (int w in _b._pipes[i]) if (_b.Map.FieldOn(_b._stations[w].Cell) is { } f && _fields[f] > 0) wells[i] += _b.PeakMw(_b._stations[w]);
                double steady = 0, weather = 0, store = 0, need = 0; long sky = _b.SkyAt(_tick), oilCan = Math.Min(oilNeed, oil / Seconds + rigs), oilUsed = 0;
                foreach (var u in _units)
                {
                    int mw = 0;
                    switch (u.S.Kind)
                    {
                        case StationKind.Institute: continue;
                        case StationKind.Coal: u.Can = u.S.Coal.Any(f => _fields[f] > 0) ? Cut(u, u.Peak) : 0; coalPeak[u.At] += u.Can; continue;
                        case StationKind.Gas: if (u.Pipe >= 0) mw = Cut(u, (long)u.Peak * Math.Min(wells[u.Pipe], pipeNeed[u.Pipe]) / pipeNeed[u.Pipe]); dear[u.At] += mw; steady += mw; break;
                        case StationKind.Oil: mw = Cut(u, u.Peak * oilCan / oilNeed); dear[u.At] += mw; steady += mw; break;
                        case StationKind.Receiver: mw = Cut(u, Math.Min(u.Peak, sky * u.Peak / skyNeed)); wind[u.At] += mw; weather += mw; break;
                        case StationKind.Fusion: mw = u.S.Lit && now >= u.Back ? Cut(u, u.Peak) : 0; cheap[u.At] += mw; fusion[u.At] += mw; steady += mw; break;
                        case StationKind.Nuclear: mw = now >= u.Back ? Cut(u, u.Peak) : 0; always[u.At] += mw; steady += mw; break;
                        default:
                            if (u.Room > 0)
                            {
                                if (u.S.Kind == StationKind.Hydro) u.Stock = Math.Min(u.Room, u.Stock + (long)_b.Inflow(u.S) * Seconds);
                                mw = Clip(u, Math.Min(u.Peak, u.Stock / Seconds)); u.Upper = (int)Math.Clamp((u.Stock - u.Room / 2) / Seconds, 0, mw);
                                cheap[u.At] += u.Upper; last[u.At] += mw - u.Upper;
                            }
                            else if (u.S.Spec.Merit == Merit.Weather) { mw = Cut(u, (long)_b.WeatherMw(u.S, u.Peak, _b.Map.X(u.S.Cell), _b.Map.Y(u.S.Cell), _tick, dayTick) * calm / 100); wind[u.At] += mw; weather += mw; }
                            else { mw = Cut(u, u.S.Can); always[u.At] += mw; steady += mw; }
                            break;
                    }
                    u.Can = mw;
                }
                for (int n = 0; n < _nodes; n++)
                {
                    int step = (int)((long)coalPeak[n] * Seconds / 150); // so schnell regelt Kohle
                    kept[n] = Math.Clamp(coal[n] - step, 0, coalPeak[n]); always[n] += kept[n]; fuel[n] = Math.Min(coalPeak[n], coal[n] + step) - kept[n]; steady += kept[n] + fuel[n];
                }
                foreach (var p in _b._places) { int copy = _b.CopyMw(p); if (p.Own) own[p.Index] = p.OfferMw; dear[p.Index] += copy; steady += copy + own[p.Index]; }

                // ---- Verteilen ----
                OpenLines();
                foreach (var p in _b._places) if (!p.Own && p.Connected) { int mw = (int)(_b.DemandAt(p, dayTick, DayOf(p)) * _lossTo[p.Index]); _net.Room[_place[p.Index]] = mw; need += mw; }
                _open = (int)need;
                AskLabs();
                always.CopyTo(always0, 0); cheap.CopyTo(cheap0, 0); fuel.CopyTo(fuel0, 0); dear.CopyTo(dear0, 0); last.CopyTo(last0, 0);
                Give(always); Give(wind); Give(cheap); Give(fuel); Give(own); Give(dear);
                for (int n = 0; n < _nodes; n++) { _open -= _net.Room[_other[n]]; _net.Room[_other[n]] = 0; } // die Reserve bleibt den Orten
                _labsFirst = false;
                Give(last);
                Array.Clear(left); Array.Clear(idle);
                foreach (var a in (ReadOnlySpan<int[]>)[always, wind, cheap, fuel, own, dear, last]) for (int n = 0; n < _nodes; n++) left[_group[n]] += a[n];
                foreach (var a in (ReadOnlySpan<int[]>)[always, wind, fuel, own, dear]) for (int n = 0; n < _nodes; n++) idle[_group[n]] += a[n]; // ohne Speicher und Stauseen, die sind bald leer
                double missing = 0, jam = 0, apart = 0;
                for (int g = 0; g < left.Length; g++) left[g] += stuck[g];
                foreach (var p in _b._places)
                {
                    int gap = _net.Room[_place[p.Index]], i = p.Index;
                    if (gap > 0) { missing += gap; long there = Math.Min(gap, left[_group[i]]); jam += there; left[_group[i]] -= there; Borrow(_group[i], gap); }
                    // Orte, die ein Konkurrent führt, wachsen auch ohne dich
                    if (p.GrowthPercent == 0) _size[i] = Math.Min(Place.Full, _size[i] + (long)p.Pace * Seconds);
                    else if (_grows[i] && gap == 0) _size[i] = Math.Min(Place.Full, _size[i] + (long)_b.GrowthAt(p) * Seconds);
                    // Neue Kunden kommen nur, wo es für sie reicht. Je weiter der Wechsel ist, desto langsamer geht er
                    if (_drift[i] < 0 || _drift[i] > 0 && gap == 0 && _serves[i]) _yours[i] = Math.Clamp(_yours[i] + _drift[i] * Seconds / DriftSeconds, 0, 1000);
                    _drift[i] *= 0.9;
                }
                void Borrow(int net, long gap)
                {
                    long behind = Math.Min(gap, stuck[net]); stuck[net] -= behind; gap -= behind;
                    long own = Math.Min(gap, idle[net]); idle[net] -= own; gap -= own;
                    int most = -1; foreach (int n in nets) if (n != net && (most < 0 || idle[n] > idle[most])) most = n;
                    if (most < 0) return;
                    long other = Math.Min(gap, idle[most]); apart += other; idle[most] -= other;
                }
                if (Tested(_tick))
                {
                    for (int n = 0; n < _nodes; n++) spare[n] = always[n] + wind[n] + cheap[n] + own[n] + dear[n] + last[n] + Math.Min(fuel[n], coalPeak[n] / 12); // Kohle kommt in der kurzen Zeit nicht weit
                    double worst = WorstOutage(spare, j % 3 == 0);
                    missing += worst; jam += worst;
                }
                for (int n = 0; n < _nodes; n++) _net.Room[_place[n]] = 0;
                all[j] = new Point(steady, weather, 0, need == 0 ? 0 : missing / need, 0, need == 0 ? 0 : jam / need, need == 0 ? 0 : apart / need, _b._places.Select(DayOf).ToArray());

                // ---- Vorräte ----
                foreach (var u in _units)
                {
                    int n = u.At; u.Want = 0;
                    if (u.S.Kind == StationKind.Oil) oilUsed += Part(u.Can, dear0[n] - dear[n], dear0[n]);
                    else if (u.Pipe >= 0) pipeUsed[u.Pipe] += Part(u.Can, dear0[n] - dear[n], dear0[n]);
                    if (u.Room == 0) continue;
                    long used = Part(u.Upper, cheap0[n] - cheap[n], cheap0[n]) + Part(u.Can - u.Upper, last0[n] - last[n], last0[n]);
                    u.Stock -= used * Seconds;
                    if (u.S.Kind == StationKind.Hydro) { steady += used; if (u.Stock >= u.Room) wind[n] += (int)Math.Max(0, Math.Min(u.Can, _b.Inflow(u.S)) - used); }
                    else { store += used; if (used == 0) u.Want = Clip(u, Math.Min(u.Peak, (u.Room - u.Stock) * 100 / u.S.Spec.Efficiency / Seconds)); }
                }
                oil = Math.Clamp(oil + (rigs - oilUsed) * Seconds, 0, oilRoom);
                for (int i = 0; i < wells.Length; i++)
                    if (wells[i] > 0) foreach (int w in _b._pipes[i]) if (_b.Map.FieldOn(_b._stations[w].Cell) is { } f && _fields[f] > 0) _fields[f] -= pipeUsed[i] * _b.PeakMw(_b._stations[w]) / wells[i] * _b.FieldUse / 100 * Seconds;

                // ---- Was übrig ist: erst nach oben, dann in die Speicher, zuletzt in die Institute ----
                for (int n = 0; n < _nodes; n++) { glow[n] = (int)Part(fusion[n], cheap[n], cheap0[n]); spare[n] = spare0[n] = always[n] + wind[n] + glow[n]; spareFuel[n] = fuel[n] + own[n]; }
                if (_b.ExportWish > 0) { wish[0] = _b.ExportWish; Fill(spare, wish); Fill(spareFuel, wish); wish[0] = 0; }
                Load(spare, false); Load(spareFuel, true); // mit Kohle nur bis zur Hälfte
                if (_nuclear.Count > 0 && _b.Labs == LabMode.Rest) { Array.Clear(wish); foreach (var u in _units) if (u.S.Kind == StationKind.Institute) wish[u.At] += Clip(u, u.Peak); Fill(spare, wish); }
                void Load(int[] mw, bool half)
                {
                    Array.Clear(wish); bool any = false;
                    foreach (var u in _units) if (u.Want > 0) { if (half) u.Want = (int)Math.Clamp((u.Room / 2 - u.Stock) * 100 / u.S.Spec.Efficiency / Seconds, 0, u.Want); wish[u.At] += u.Want; any |= u.Want > 0; }
                    if (!any) return;
                    var asked = (int[])wish.Clone(); Fill(mw, wish);
                    foreach (var u in _units) if (u.Want > 0) { int got = (int)Part(u.Want, asked[u.At] - wish[u.At], asked[u.At]); u.Want -= got; u.Stock = Math.Min(u.Room, u.Stock + (long)(got / _loss) * u.S.Spec.Efficiency / 100 * Seconds); }
                }

                // ---- Kohle regelt nach, Atomkraft ohne Abnehmer schaltet ab ----
                for (int n = 0; n < _nodes; n++)
                {
                    int unsold = (int)Part(always[n], spare[n], spare0[n]);
                    coal[n] = coalPeak[n] == 0 ? 0 : fuel0[n] - Math.Min(fuel[n], spareFuel[n]) + (int)Part(kept[n], always0[n] - unsold, always0[n]);
                    always[n] = always0[n] - unsold; // so viel ging wirklich weg
                }
                foreach (var u in _coal)
                {
                    if (u.Can == 0) continue;
                    Field? full = null; foreach (var f in u.S.Coal) if (full == null || _fields[f] > _fields[full]) full = f;
                    _fields[full!] -= Part(coal[u.At], u.Can, coalPeak[u.At]) * _b.FieldUse / 100 * Seconds;
                }
                // Wer genau auf seinem Strom sitzen bleibt, weiß das grobe Netz nicht. Atomkraft steht meist weit draußen, also trifft es sie, in der Reihenfolge von _nuclear
                Array.Clear(left);
                for (int n = 0; n < _nodes; n++) left[_group[n]] += always0[n] - always[n];
                foreach (var u in _nuclear)
                {
                    if (u.Can == 0) continue;
                    bool hot = u.S.Kind == StationKind.Fusion;
                    long sold = hot ? Part(u.Can, fusion[u.At] - Part(glow[u.At], spare[u.At], spare0[u.At]), fusion[u.At]) : Math.Max(0, u.Can - left[_group[u.At]]);
                    if (!hot) left[_group[u.At]] -= u.Can - sold;
                    u.Unsold = sold * 100L < u.Can * (hot ? 15L : 70L) ? u.Unsold + Seconds : hot ? 0 : Math.Max(0, u.Unsold - 2 * Seconds);
                    if (u.Unsold >= 60) (u.Unsold, u.Back) = (0, hot ? int.MaxValue : now + Seconds + _b.NuclearRest);
                }
                (all[j].Steady, all[j].Store, all[j].Spare) = (steady, store, Math.Max(0, steady + weather + store + missing - need));
            }
            return all;
        }
        long DayOf(Place p) => (long)((p.Site.StartMw + (p.Site.GoalMw - p.Site.StartMw) * _size[p.Index] / Place.Full) * _yours[p.Index] / 1000);
        static long Part(long of, long part, long all) => all <= 0 ? 0 : of * part / all;

        void AskLabs()
        {
            if (!(_labsFirst = _b.Labs == LabMode.First)) return;
            foreach (var u in _units) if (u.S.Kind == StationKind.Institute) { int mw = (int)(Clip(u, u.Peak) * _loss); _net.Room[_other[u.At]] += mw; _open += mw; }
        }

        /// <summary>Schickt mw zu denen, die noch etwas nehmen. Danach steht in beiden, was übrig blieb.</summary>
        void Fill(int[] mw, int[] wish)
        {
            _open = 0;
            for (int n = 0; n < _nodes; n++) { _net.Room[_other[n]] = wish[n]; _open += wish[n]; }
            Give(mw);
            for (int n = 0; n < _nodes; n++) { wish[n] = _net.Room[_other[n]]; _net.Room[_other[n]] = 0; }
        }

        /// <summary>Wer darf weiter wachsen? Wie in Board.Plan: nur wer am schlimmsten Abend alles bekäme und im Schnitt genug hat.</summary>
        void Plan(int[] firm)
        {
            Array.Clear(firm);
            foreach (var u in _units) if (u.S.Kind != StationKind.Institute) firm[u.At] += Clip(u, u.Firm);
            var need = new long[_average.Length];
            OpenLines(); _open = 0;
            foreach (var p in _b._places)
            {
                firm[p.Index] += _b.CopyMw(p) + (p.Own ? p.OfferMw : 0);
                if (p.Own || !p.Connected) continue;
                long day = DayOf(p);
                int mw = (int)(day * Math.Max(100, p.Type.EveningPercent) / 100 * (100 + (p.Built ? 0 : p.Type.ReservePercent)) / 100 * _lossTo[p.Index]);
                _net.Room[_place[p.Index]] = mw; _open += mw; need[_group[p.Index]] += day * MeanLoad(p.Type) / 100;
            }
            AskLabs(); Give(firm); _labsFirst = false;
            foreach (var p in _b._places)
            {
                if (_net.Room[_place[p.Index]] > 0) _grows[p.Index] = _serves[p.Index] = false;
                if (_average[_group[p.Index]] * 93 < need[_group[p.Index]] * 100) _grows[p.Index] = false;
            }
        }

        // ---- Belastungsprobe ----

        int[] _calm = [];
        readonly List<(int, int)> _flows = new();
        readonly HashSet<int> _missed = new();
        const int Outages = ExamLength / World.TicksPerSecond / OutageEvery;
        /// <summary>
        /// So viel fehlt zusätzlich, wenn gerade die Fernleitung ausfällt, die am meisten schadet. Der verteilte Strom steht noch im Netz: Für jede Leitung
        /// wird nur gesucht, wie viel von ihrem Strom einen anderen Weg oder ein anderes Werk findet.
        /// </summary>
        /// <param name="free">Was je Knoten noch einspringen könnte</param>
        /// <param name="all">Alle prüfen. Sonst nur die, die beim letzten Mal gefehlt haben, und die allervollsten</param>
        int WorstOutage(int[] free, bool all)
        {
            int size = _net.Arcs, worst = 0;
            if (_calm.Length < size) _calm = new int[size];
            for (int n = 0; n < _nodes; n++) _net.Room[_from[n]] = free[n];
            Array.Copy(_net.Room, _calm, size);
            // In einer Prüfung kommen nur die vollsten dran. Mit denen anzufangen spart auch Zeit: Mehr als sie trägt, kann eine Leitung nicht kosten
            _flows.Clear();
            for (int i = 0; i < _lines.Count; i++) if (_lines[i].Line.Far && Math.Abs(_calm[_lines[i].Arc + 1] - _calm[_lines[i].Arc]) / 2 is > 0 and var flow) _flows.Add((-flow, i));
            for (int i = 0; i < _stubs.Count; i++)
            {
                // Hier hängen nur Werke: Was sie liefern, muss von woanders zu ihrem Knoten kommen
                int n = _stubs[i].Behind[0].At; long lost = 0;
                foreach (var u in _stubs[i].Behind) lost += u.Can;
                if ((int)Math.Min(lost - _calm[_from[n]], _calm[_from[n] + 1]) is > 0 and var gap) _flows.Add((-gap, _lines.Count + i));
            }
            _flows.Sort(); if (all) _missed.Clear();
            for (int k = 0; k < Math.Min(_flows.Count, Outages); k++)
            {
                var (minus, i) = _flows[k];
                if (-minus <= worst) break;
                if (!all && k >= 5 && !_missed.Contains(i)) continue;
                int got;
                if (i < _lines.Count)
                {
                    var (_, arc, a, b) = _lines[i]; _net.Room[arc] = _net.Room[arc + 1] = 0;
                    got = _calm[arc + 1] > _calm[arc] ? _net.Push(a, b, -minus) : _net.Push(b, a, -minus);
                }
                else { int n = _stubs[i - _lines.Count].Behind[0].At; _net.Room[_from[n]] = _net.Room[_from[n] + 1] = 0; got = _net.Push(_source, n, -minus); }
                if (-minus > got) _missed.Add(i);
                worst = Math.Max(worst, -minus - got);
                Array.Copy(_calm, _net.Room, size);
            }
            return worst;
        }

        bool Tested(long tick) => _b.Spec.Layer == Layer.Continent && (_exam || _b.Exam is ExamState.Coming or ExamState.Running && tick >= _b.ExamStart && tick <= _b.ExamStart + ExamLength);
    }
}
