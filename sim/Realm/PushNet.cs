namespace Fabrik.Sim;

/// <summary>
/// Wie viel kommt höchstens durch? Größter Fluss in einem kleinen Netz (Verfahren von Dinic), ohne Verluste und ohne Reihenfolge der Quellen.
/// Viel schneller als FlowNet, dafür nur für Vorschauen: Welche Leitung wie viel trägt, kann anders herauskommen als in Wirklichkeit.
/// </summary>
internal sealed class PushNet
{
    int _nodes, _arcs;
    int[] _first = [], _next = [], _to = [], _level = [], _at = [], _queue = [];
    /// <summary>Freier Platz je Bogen. Bogen und Gegenbogen liegen nebeneinander: 2 * e und 2 * e + 1.</summary>
    public int[] Room = [];
    public int Arcs => _arcs;

    public void Reset(int nodes, int most)
    {
        (_nodes, _arcs) = (nodes, 0);
        if (_first.Length < nodes) { _first = new int[nodes]; _level = new int[nodes]; _at = new int[nodes]; _queue = new int[nodes]; }
        if (_next.Length < 2 * most) { _next = new int[2 * most]; _to = new int[2 * most]; Room = new int[2 * most]; }
        Array.Fill(_first, -1);
    }

    /// <summary>Neue Verbindung, noch ohne Platz. Gibt den Bogen von a nach b zurück, der von b nach a ist einer weiter.</summary>
    public int Add(int a, int b)
    {
        int e = _arcs; _arcs += 2;
        (_to[e], _next[e], _first[a]) = (b, _first[a], e);
        (_to[e + 1], _next[e + 1], _first[b]) = (a, _first[b], e + 1);
        return e;
    }

    /// <summary>Schickt so viel wie möglich von from nach to, höchstens most, und bucht es in Room.</summary>
    public int Push(int from, int to, int most = int.MaxValue)
    {
        int sum = 0;
        while (sum < most && Reach(from, to))
        {
            Array.Copy(_first, _at, _nodes);
            for (int got; sum < most && (got = Send(from, to, most - sum)) > 0;) sum += got;
        }
        return sum;
    }

    /// <summary>Wie weit ist es noch bis to? Von hinten gesucht, denn meist fehlt es nur noch an wenigen Stellen, und dann ist die Suche schnell zu Ende.</summary>
    bool Reach(int from, int to)
    {
        Array.Fill(_level, -1, 0, _nodes);
        _level[to] = 0; _queue[0] = to;
        for (int head = 0, tail = 1; head < tail; head++)
        {
            int n = _queue[head];
            for (int e = _first[n]; e >= 0; e = _next[e])
            {
                int m = _to[e];
                if (Room[e ^ 1] <= 0 || _level[m] >= 0) continue;
                _level[m] = _level[n] + 1;
                if (m == from) return true;
                _queue[tail++] = m;
            }
        }
        return false;
    }

    int Send(int n, int to, int most)
    {
        if (n == to) return most;
        int sum = 0;
        for (; _at[n] >= 0; _at[n] = _next[_at[n]])
        {
            int e = _at[n], m = _to[e];
            if (Room[e] <= 0 || _level[m] != _level[n] - 1) continue;
            int got = Send(m, to, Math.Min(most - sum, Room[e]));
            if (got == 0) continue;
            Room[e] -= got; Room[e ^ 1] += got; sum += got;
            if (sum == most) return sum; // dieser Bogen kann noch Platz haben
        }
        return sum;
    }
}
