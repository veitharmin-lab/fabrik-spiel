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
    int[] _dist = [], _via = [], _heap = [], _pos = [];
    int _size;

    public void Reset(int nodes, int edges)
    {
        (_nodes, _edges) = (nodes, 0);
        _first = new int[nodes]; Array.Fill(_first, -1);
        _next = new int[edges * 2]; _to = new int[edges * 2];
        Cap = new int[edges]; Flow = new int[edges]; Loss = new int[edges]; _oneWay = new bool[edges];
        _dist = new int[nodes]; _via = new int[nodes]; _heap = new int[nodes]; _pos = new int[nodes];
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
        while (true)
        {
            // Von allen Quellen zugleich nach außen suchen, der erste offene Bedarf gewinnt
            _size = 0;
            Array.Fill(_dist, int.MaxValue); Array.Fill(_pos, -1);
            for (int n = 0; n < _nodes; n++) if (give[n] > 0) { _dist[n] = 0; _via[n] = -1; Push(n); }
            int goal = -1;
            while (_size > 0)
            {
                int n = Pop();
                if (want[n] > 0) { goal = n; break; }
                for (int h = _first[n]; h >= 0; h = _next[h])
                {
                    int e = h >> 1, m = _to[h];
                    int step = Loss[e];
                    // Wer gegen den Strom läuft, spart ihn: dann zählt der Weg nichts
                    if ((h & 1) == 0 ? Flow[e] < 0 : Flow[e] > 0) step = 0;
                    if (_dist[n] + step >= _dist[m] || Room(h) <= 0) continue;
                    _dist[m] = _dist[n] + step; _via[m] = h;
                    Push(m);
                }
            }
            if (goal < 0) return;
            int loss = 0, room = int.MaxValue, at = goal;
            for (; _via[at] >= 0; at = _to[_via[at] ^ 1]) { room = Math.Min(room, Room(_via[at])); loss += Loss[_via[at] >> 1]; }
            loss = Math.Min(loss, Million * 9 / 10);
            int need = (int)Math.Min(int.MaxValue, ((long)want[goal] * Million + Million - loss - 1) / (Million - loss));
            int amount = Math.Min(Math.Min(give[at], room), need);
            int got = Math.Min(want[goal], (int)((long)amount * (Million - loss) / Million));
            for (int n = goal; _via[n] >= 0; n = _to[_via[n] ^ 1]) Flow[_via[n] >> 1] += (_via[n] & 1) == 0 ? amount : -amount;
            give[at] -= amount;
            want[goal] -= got;
            sent?.Invoke(at, goal, amount, got);
        }
    }

    // ---- Kleiner Haufen nach Entfernung ----

    void Push(int n)
    {
        int i = _pos[n];
        if (i < 0) { i = _size++; _pos[n] = i; _heap[i] = n; }
        while (i > 0)
        {
            int up = (i - 1) / 2;
            if (!Before(_heap[i], _heap[up])) break;
            Swap(i, up); i = up;
        }
    }
    int Pop()
    {
        int top = _heap[0]; _pos[top] = -1;
        if (--_size > 0)
        {
            _heap[0] = _heap[_size]; _pos[_heap[0]] = 0;
            for (int i = 0; ;)
            {
                int a = 2 * i + 1, best = i;
                if (a < _size && Before(_heap[a], _heap[best])) best = a;
                if (a + 1 < _size && Before(_heap[a + 1], _heap[best])) best = a + 1;
                if (best == i) break;
                Swap(i, best); i = best;
            }
        }
        return top;
    }
    bool Before(int a, int b) => _dist[a] < _dist[b] || _dist[a] == _dist[b] && a < b; // bei Gleichstand immer dieselbe Reihenfolge
    void Swap(int i, int j) { (_heap[i], _heap[j]) = (_heap[j], _heap[i]); _pos[_heap[i]] = i; _pos[_heap[j]] = j; }
}
