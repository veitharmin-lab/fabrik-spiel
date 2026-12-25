namespace Fabrik.Sim;

/// <summary>
/// Verteilt Strom in einem Netz aus Knoten und Leitungen. Jeder Schritt schickt vom nächsten freien Angebot zum nächsten offenen Bedarf,
/// bis nichts mehr geht. Was sich auf einer Leitung entgegenkommt, hebt sich auf. Nah am Werk wird zuerst alles satt,
/// am Ende der Leitung fehlt es zuerst. Verluste zählen je Weg und kommen beim Bedarf als weniger an.
/// </summary>
internal sealed class FlowNet
{
    const int Million = 1_000_000;
    int _nodes, _edges;
    int[] _first = [], _next = [], _to = []; // je Leitung zwei Einträge: 2 * e läuft von A nach B, 2 * e + 1 zurück
    public int[] Cap = [], Flow = [], Loss = [];
    bool[] _oneWay = [];
    int[] _dist = [], _via = [], _order = [];
    long[] _heap = [], _gross = [], _net = [];
    int _size;

    public void Reset(int nodes, int edges)
    {
        (_nodes, _edges) = (nodes, 0);
        _first = new int[nodes]; Array.Fill(_first, -1);
        _next = new int[edges * 2]; _to = new int[edges * 2];
        Cap = new int[edges]; Flow = new int[edges]; Loss = new int[edges]; _oneWay = new bool[edges];
        _dist = new int[nodes]; _via = new int[nodes]; _heap = new long[nodes + edges * 2];
        _order = new int[nodes]; _gross = new long[nodes]; _net = new long[nodes];
    }

    public int Add(int a, int b, int loss, bool oneWay = false)
    {
        int e = _edges++;
        _to[2 * e] = b; _next[2 * e] = _first[a]; _first[a] = 2 * e;
        _to[2 * e + 1] = a; _next[2 * e + 1] = _first[b]; _first[b] = 2 * e + 1;
        Loss[e] = loss; _oneWay[e] = oneWay;
        return e;
    }

    public void Clear() => Array.Clear(Flow);

    int Room(int half)
    {
        int e = half >> 1;
        return (half & 1) == 0 ? Cap[e] - Flow[e] : (_oneWay[e] ? 0 : Cap[e]) + Flow[e];
    }

    /// <summary>
    /// give und want sind Megawatt je Knoten und werden heruntergezählt. sent meldet Quelle, Ziel, abgeschickt und angekommen.
    /// </summary>
    public void Run(int[] give, int[] want, Action<int, int, int, int>? sent = null)
    {
        int sources = 0, goals = 0;
        for (int n = 0; n < _nodes; n++) { if (give[n] > 0) sources++; if (want[n] > 0) goals++; }
        while (sources > 0 && goals > 0)
        {
            // Von allen Quellen zugleich nach außen suchen, der erste offene Bedarf gewinnt. Gibt es mehr Quellen als Bedarf, dasselbe von hinten
            bool back = goals <= sources;
            int[] from = back ? want : give, to = back ? give : want;
            _size = 0;
            Array.Fill(_dist, int.MaxValue);
            for (int n = 0; n < _nodes; n++) if (from[n] > 0) { _dist[n] = 0; _via[n] = -1; Push(n); }
            int end = -1;
            for (int n; (n = Pop()) >= 0;)
            {
                if (to[n] > 0) { end = n; break; }
                for (int h = _first[n]; h >= 0; h = _next[h])
                {
                    int m = _to[h], way = back ? h ^ 1 : h, e = h >> 1; // way führt so herum, wie der Strom fließen soll
                    // Wer gegen den Strom läuft, spart ihn: dann zählt der Weg nichts
                    int d = _dist[n] + (((way & 1) == 0 ? Flow[e] < 0 : Flow[e] > 0) ? 0 : Loss[e]);
                    if (d >= _dist[m] || Room(way) <= 0) continue;
                    _dist[m] = d; _via[m] = way;
                    Push(m);
                }
            }
            if (end < 0) return;
            int loss = 0, room = int.MaxValue, start = end;
            for (; _via[start] >= 0; start = _to[back ? _via[start] : _via[start] ^ 1]) { room = Math.Min(room, Room(_via[start])); loss += Loss[_via[start] >> 1]; }
            loss = Math.Min(loss, Million * 9 / 10);
            var (source, goal) = back ? (end, start) : (start, end);
            int need = (int)Math.Min(int.MaxValue, ((long)want[goal] * Million + Million - loss - 1) / (Million - loss));
            int amount = Math.Min(Math.Min(give[source], room), need);
            int got = Math.Min(want[goal], (int)((long)amount * (Million - loss) / Million));
            for (int n = end; _via[n] >= 0; n = _to[back ? _via[n] : _via[n] ^ 1]) Flow[_via[n] >> 1] += (_via[n] & 1) == 0 ? amount : -amount;
            if ((give[source] -= amount) == 0) sources--;
            if ((want[goal] -= got) == 0) goals--;
            sent?.Invoke(source, goal, amount, got);
        }
    }

    /// <summary>
    /// So viel käme noch bei goal an, wenn dort beliebig viel gebraucht würde. Jeder schickt alles auf seinem kürzesten Weg, gebucht wird nichts.
    /// Gibt es mehrere Wege, ist es weniger als möglich, aber nie mehr.
    /// </summary>
    public long Reach(int[] give, int goal)
    {
        _size = 0; int seen = 0;
        Array.Fill(_dist, int.MaxValue);
        _dist[goal] = 0; _via[goal] = -1; Push(goal);
        for (int n; (n = Pop()) >= 0;)
        {
            _order[seen++] = n;
            for (int h = _first[n]; h >= 0; h = _next[h])
            {
                int m = _to[h], here = h ^ 1, d = Math.Min(_dist[n] + Loss[h >> 1], Million); // here führt von m hierher
                if (d >= _dist[m] || Room(here) <= 0) continue;
                _dist[m] = d; _via[m] = here;
                Push(m);
            }
        }
        // Von außen nach innen: Was ein Knoten bekommt und hat, gibt er weiter, soweit die Leitung reicht
        Array.Clear(_gross); Array.Clear(_net);
        for (int i = seen - 1; i > 0; i--)
        {
            int n = _order[i], to = _to[_via[n]];
            long gross = _gross[n] + give[n], net = _net[n] + (long)give[n] * (Million - Math.Min(_dist[n], Million * 9 / 10)) / Million, pass = Math.Min(gross, Room(_via[n]));
            if (pass <= 0) continue;
            _gross[to] += pass; _net[to] += net * pass / gross;
        }
        return _net[goal] + give[goal];
    }

    // ---- Kleiner Haufen: oben die Entfernung, unten der Knoten. Bei Gleichstand gilt immer dieselbe Reihenfolge ----

    void Push(int n)
    {
        long key = (long)_dist[n] << 32 | (uint)n; int i = _size++;
        for (int up; i > 0 && _heap[up = (i - 1) / 2] > key; i = up) _heap[i] = _heap[up];
        _heap[i] = key;
    }
    /// <summary>Nächster Knoten oder -1. Wer inzwischen einen kürzeren Weg hat, liegt doppelt darin und wird übergangen.</summary>
    int Pop()
    {
        while (_size > 0)
        {
            long top = _heap[0], last = _heap[--_size]; int i = 0;
            for (int a; (a = 2 * i + 1) < _size; i = a)
            {
                if (a + 1 < _size && _heap[a + 1] < _heap[a]) a++;
                if (_heap[a] >= last) break;
                _heap[i] = _heap[a];
            }
            _heap[i] = last;
            if (top >> 32 == _dist[(int)top]) return (int)top;
        }
        return -1;
    }
}
