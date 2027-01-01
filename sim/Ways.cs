using System.Numerics;

namespace Fabrik.Sim;

// Kürzeste Wege im Stromnetz, für Distribute in Power.cs
public partial class World
{
    sealed partial class Rooms
    {
        /// <summary>Die Verbindungen hintereinander, erst alle vom Knoten 0, dann alle vom Knoten 1. Dem Zeiger jeder einzelnen zu folgen dauerte dreimal so lange.</summary>
        public int[] First = [0];
        public readonly (int nr, int to, int length)[] Out = new (int, int, int)[count];
        public readonly int[] Place = new int[count]; // wo die Verbindung in Out steht

        public void Order(List<Edge>[] net)
        {
            First = new int[net.Length + 1]; int at = 0;
            for (int i = 0; i < net.Length; i++)
            {
                foreach (var e in net[i]) { Out[at] = (e.Nr, e.To, 1 + e.Cells); Place[e.Nr] = at++; }
                First[i + 1] = at;
            }
        }
        public ReadOnlySpan<(int nr, int to, int length)> From(int node) => Out.AsSpan(First[node], First[node + 1] - First[node]);
        public bool IsFull(int nr) => (Full[nr >> 6] & 1UL << nr) != 0;
    }

    /// <summary>
    /// Die kürzesten Wege von überall zu einem Ziel. Sie hängen nur davon ab, welche Verbindungen voll sind, nicht davon, wie viel durch die anderen fließt.
    /// Dieselben Lagen kommen in jeder Rechnung hundertfach wieder, deshalb bleiben sie bis zum nächsten Umbau liegen.
    /// </summary>
    sealed class Ways
    {
        public int Goal, Group, Hash;
        public int[] Closed = [];
        public ulong[] Full = [];
        public int[] Next = [], Far = []; // je Knoten: Nummer der Verbindung zum Ziel hin, -1 = keine, und wie weit es ist
        public bool[] Reaches = [];       // auch das Ziel selbst und die Knoten, durch die nichts geht

        public void Sign(int goal, int group, int[] closed, ulong[] full)
        {
            (Goal, Group, Closed, Full) = (goal, group, closed, full);
            ulong h = (ulong)goal << 32 | (uint)group;
            foreach (ulong bits in full) h = (h ^ bits) * 0x9E3779B97F4A7C15 ^ h >> 29;
            Hash = (int)(h ^ h >> 32);
        }
        public bool SameAim(Ways w) => Goal == w.Goal && Group == w.Group && Closed.AsSpan().SequenceEqual(w.Closed);
    }

    /// <summary>Verglichen wird alles, eine zufällig gleiche Prüfzahl ändert also nie etwas.</summary>
    sealed class SameWays : IEqualityComparer<Ways>
    {
        public bool Equals(Ways? a, Ways? b) => a!.SameAim(b!) && a.Full.AsSpan().SequenceEqual(b!.Full);
        public int GetHashCode(Ways w) => w.Hash;
    }

    /// <summary>Knoten nach ihrer Entfernung, je Entfernung ein Fach. Das nächste Fach zu öffnen geht viel schneller, als einen Haufen sortiert zu halten.</summary>
    sealed class Shelf
    {
        int[] _top = [], _under = new int[256], _node = new int[256]; // je Fach der oberste Zettel, je Zettel der darunter und sein Knoten
        int _left, _used;
        public int Way { get; private set; }
        public void Add(int way, int node)
        {
            if (_left++ == 0) (_used, Way) = (0, way); else if (way < Way) Way = way;
            if (way >= _top.Length) { int old = _top.Length; Array.Resize(ref _top, Math.Max(way + 1, old * 2)); Array.Fill(_top, -1, old, _top.Length - old); }
            if (_used == _node.Length) { Array.Resize(ref _under, _used * 2); Array.Resize(ref _node, _used * 2); }
            (_under[_used], _node[_used]) = (_top[way], node); _top[way] = _used++;
        }
        /// <summary>Der nächste Knoten, seine Entfernung steht danach in Way. Welcher von gleich weit entfernten zuerst kommt, darf keine Rolle spielen.</summary>
        public bool Take(out int node)
        {
            node = 0; if (_left == 0) return false;
            while (_top[Way] < 0) Way++;
            int one = _top[Way]; (_top[Way], node) = (_under[one], _node[one]); _left--;
            return true;
        }
    }

    /// <summary>So viel Byte dürfen gemerkte Wege belegen, danach fängt der Zettel von vorn an. Mit einem Viertel davon sucht eine sehr große Fabrik dreimal so oft. Nur Tests setzen etwas anderes.</summary>
    internal int WaysMemory = 128 << 20;
    readonly Dictionary<Ways, Ways> _ways = new(new SameWays());
    readonly Stack<Ways> _waysLeft = new();
    readonly Ways _asked = new();
    readonly Shelf _near = new();
    readonly List<int> _changed = [], _lost = [];
    Ways? _lastWays;
    /// <summary>Nur für Tests: jede Suche neu rechnen, das Ergebnis muss dasselbe sein. Und wie oft gefragt, gesucht und davon nur ausgebessert wurde.</summary>
    internal bool ForgetWays;
    internal long WaysAsked, WaysSearched, WaysMended;

    Ways FindWays(int goal, int group, int[] closed, bool strangers)
    {
        WaysAsked++;
        _asked.Sign(goal, group, closed, _rooms.Full);
        if (!ForgetWays && _ways.TryGetValue(_asked, out var known)) return _lastWays = known;
        WaysSearched++;
        int size = _net.Length; var last = ForgetWays ? null : _lastWays;
        if ((long)(_ways.Count + 1) * (size * 9 + _rooms.Full.Length * 8) > WaysMemory) { foreach (var old in _ways.Values) if (old != last) _waysLeft.Push(old); _ways.Clear(); }
        var ways = _waysLeft.TryPop(out var used) ? used : new Ways { Full = new ulong[_rooms.Full.Length], Next = new int[size], Far = new int[size], Reaches = new bool[size] };
        _rooms.Full.CopyTo(ways.Full, 0);
        (ways.Goal, ways.Group, ways.Closed, ways.Hash) = (goal, group, closed, _asked.Hash);
        if (last != null && last.SameAim(ways) && Differences(last.Full, ways.Full) && Mend(last, ways, strangers)) WaysMended++;
        else
        {
            Array.Fill(ways.Next, -1); Array.Fill(ways.Far, int.MaxValue);
            foreach (int c in closed) ways.Far[c] = -1; // kürzer geht es nicht, also kommt niemand hinein
            ways.Far[goal] = 0; _near.Add(0, goal);
            Spread(ways, strangers);
        }
        for (int i = 0; i < size; i++) ways.Reaches[i] = ways.Next[i] >= 0;
        foreach (int c in closed) ways.Reaches[c] = true;
        ways.Reaches[goal] = true;
        if (!ForgetWays) _ways.Add(ways, ways);
        return _lastWays = ways;
    }

    /// <summary>
    /// Rückwärts vom Ziel: von überall der kürzeste Weg dorthin, auf dem noch Platz ist. Gleich lange Wege entscheidet immer dieselbe Regel, siehe Nicer.
    /// Nur deshalb findet das Ausbessern genau dieselben Wege wie eine neue Suche.
    /// </summary>
    void Spread(Ways ways, bool strangers)
    {
        var (next, far, near, rooms, goal) = (ways.Next, ways.Far, _near, _rooms, ways.Goal); var full = ways.Full;
        while (near.Take(out int at))
        {
            int way = near.Way;
            if (way > far[at]) continue; // inzwischen gab es einen kürzeren Weg hierher
            foreach (var (nr, to, more) in rooms.From(at))
            {
                int length = way + more, known = far[to], back = nr ^ 1;
                if (length > known || (full[back >> 6] & 1UL << back) != 0 || strangers && at == goal && _groupOf[to] != ways.Group) continue;
                if (length < known) { far[to] = length; next[to] = back; near.Add(length, to); }
                else if (next[to] >= 0 && Nicer(ways, back, next[to])) next[to] = back;
            }
        }
    }

    /// <summary>Von zwei gleich langen Wegen gilt der, dessen nächster Knoten näher am Ziel liegt, dann der mit der kleineren Nummer, dann die dort zuerst angeschlossene Leitung.</summary>
    bool Nicer(Ways ways, int one, int other)
    {
        int a = _rooms.Ends[one], b = _rooms.Ends[other];
        if (a == b) return _rooms.Place[one ^ 1] < _rooms.Place[other ^ 1];
        return ways.Far[a] != ways.Far[b] ? ways.Far[a] < ways.Far[b] : a < b;
    }

    /// <summary>Welche Verbindungen sind voll geworden oder wieder frei? Bei zu vielen lohnt sich das Ausbessern nicht.</summary>
    bool Differences(ulong[] old, ulong[] full)
    {
        _changed.Clear();
        for (int i = 0; i < full.Length; i++)
            for (ulong bits = old[i] ^ full[i]; bits != 0; bits &= bits - 1) { if (_changed.Count == 200) return false; _changed.Add(i << 6 | BitOperations.TrailingZeroCount(bits)); }
        return true;
    }

    /// <summary>Zwischen zwei Suchen ändern sich meist nur ein paar Verbindungen. Dann reicht es, die Wege neu zu suchen, die darüber führten oder jetzt darüber kürzer sind.
    /// Führte ein Viertel aller Wege darüber, geht eine neue Suche schneller, dann tut es nichts.</summary>
    bool Mend(Ways old, Ways ways, bool strangers)
    {
        var (next, far, rooms, goal) = (ways.Next, ways.Far, _rooms, ways.Goal);
        old.Next.CopyTo(next, 0); old.Far.CopyTo(far, 0); _lost.Clear();
        // Wer über eine jetzt volle Verbindung ging, verliert seinen Weg, und mit ihm alle dahinter
        foreach (int nr in _changed) if (rooms.IsFull(nr) && next[rooms.Ends[nr ^ 1]] == nr) Lose(rooms.Ends[nr ^ 1]);
        for (int i = 0; i < _lost.Count; i++)
        {
            if (_lost.Count > next.Length / 4) return false;
            foreach (var (nr, to, _) in rooms.From(_lost[i])) if (next[to] == (nr ^ 1)) Lose(to);
        }
        foreach (int node in _lost)
            foreach (var (nr, _, _) in rooms.From(node)) Try(nr);
        foreach (int nr in _changed) Try(nr);
        Spread(ways, strangers);
        return true;

        void Lose(int node) { next[node] = -1; far[node] = int.MaxValue; _lost.Add(node); }
        // Geht es vom Anfang dieser Verbindung über sie kürzer als bisher?
        void Try(int nr)
        {
            int from = rooms.Ends[nr ^ 1], to = rooms.Ends[nr];
            if (far[to] is < 0 or int.MaxValue || rooms.IsFull(nr) || strangers && to == goal && _groupOf[from] != ways.Group) return;
            int length = far[to] + rooms.Out[rooms.Place[nr]].length;
            if (length < far[from]) { far[from] = length; next[from] = nr; _near.Add(length, from); }
            else if (length == far[from] && next[from] >= 0 && Nicer(ways, nr, next[from])) next[from] = nr;
        }
    }
}
