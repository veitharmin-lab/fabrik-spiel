namespace Fabrik.Sim;

// Baupläne: ein Stück Fabrik, das man sich merkt und woanders wieder hinlegt. Die Gehilfen bauen es dort auf.
// Hingelegte Teile kosten erst Geld, wenn sie wirklich gebaut werden, deshalb darf ein Bauplan teurer sein als das Konto.

public static class BlueprintRules
{
    public const int FromCity = 3;   // ab so vielen Städten am Netz gibt es Baupläne
    public const int MaxSide = 64;   // Kantenlänge in Feldern, später je Stufe (Stadt, Region, Land) mehr
    public const int MaxCount = 60;
}

/// <summary>Ein Teil darin, X und Y ab der linken oberen Ecke. Bei Rohren stehen in Dir die Seiten.</summary>
public readonly record struct BlueprintPart(EntityKind Kind, int X, int Y, Dir Dir)
{
    public int Size => World.SizeOf(Kind);
}

/// <summary>Was aus einem Teil an seiner Stelle würde.</summary>
public enum PartFit : byte { Free, There, Blocked }

public sealed class Blueprint
{
    public readonly BlueprintPart[] Parts;
    public readonly int Width, Height;
    readonly Blueprint?[] _turned = new Blueprint?[4];

    /// <param name="parts">an beliebiger Stelle, der Bauplan beginnt immer bei 0</param>
    public Blueprint(IEnumerable<BlueprintPart> parts)
    {
        var all = parts.ToList();
        int x = all.Min(p => p.X), y = all.Min(p => p.Y);
        Parts = all.Select(p => p with { X = p.X - x, Y = p.Y - y }).OrderBy(p => p.Y).ThenBy(p => p.X).ThenBy(p => p.Kind).ToArray();
        Width = Parts.Max(p => p.X + p.Size); Height = Parts.Max(p => p.Y + p.Size);
    }

    public int Count(EntityKind k) => Parts.Count(p => p.Kind == k);

    /// <summary>So oft im Uhrzeigersinn gedreht, wie die Richtung von Osten weg ist.</summary>
    public Blueprint Turned(Dir dir) => dir == Dir.East ? this : _turned[(int)dir] ??= Turn((int)dir);

    /// <summary>
    /// So viele Teile sieht sich das Nachrücken für den ganzen Bauplan höchstens an, in beiden Durchgängen zusammen, sonst stünde das Spiel beim
    /// Drehen eines großen, vollen Bauplans still. Jede Lage, jede Runde und jeder Blick auf einen Rohranschluss geht alle Teile durch und kostet
    /// deshalb nach ihrer Zahl.
    /// </summary>
    const int MaxWork = 30_000_000;

    /// <summary>So viele Stationen verfolgt das Zählen beim Drehen höchstens, sonst dauert es bei Bandschleifen über den ganzen Bauplan über eine Sekunde. Reicht das nicht, gilt die Lage aus 0.12.</summary>
    const int MaxSteps = 6_000_000;

    /// <summary>
    /// Die Rutsche von Mine, Mühle und Fabriken sitzt nicht in der Mitte und nicht in jeder Richtung an derselben Ecke. Endet sie nach dem
    /// Drehen neben ihrem Band, bei kleinen Gebäuden ein Feld, bei großen zwei, kommen dort Bänder dazu, damit nichts abreißt. Ist dafür kein
    /// Platz, weil sie direkt an einem Splitter oder einer Brücke sitzt, rückt das Gebäude zur Seite, wenn es dort hinpasst. Was ohne Band
    /// dazwischen in dieses Gebäude liefert, rückt mit, und was dabei im Weg steht und selbst zur Seite muss, rückt gleichzeitig. Passen nicht
    /// alle mit, rückt das Gebäude allein, wenn es das auch in 0.12 tat. In einem zweiten Durchgang rückt nach, was sonst das Gebäude davor nicht
    /// mehr träfe, und nur dorthin, wo es niemandem etwas verdirbt. Hielten in der Lage aus 0.12 mehr Verbindungen, gilt die. Weniger als dort
    /// sind es deshalb nie.
    /// </summary>
    Blueprint Turn(int times)
    {
        (int x, int y) Move(int x, int y, int size)
        {
            for (int i = 0, h = Height, w = Width; i < times; i++, (w, h) = (h, w)) (x, y) = (h - y - size, x);
            return (x, y);
        }
        Dir Around(Dir d) => (Dir)(((int)d + times) & 3);

        var before = Cells(Parts);
        var fresh = Parts.Select(p => { var (x, y) = Move(p.X, p.Y, p.Size); return new BlueprintPart(p.Kind, x, y, p.Kind == EntityKind.Pipe ? (Dir)Pipe.Turn((int)p.Dir, times) : World.Turns(p.Kind) ? Around(p.Dir) : Dir.East); }).ToArray(); // so liegt alles, bevor etwas nachrückt
        var chutes = Enumerable.Range(0, Parts.Length).Where(i => World.HasChute(Parts[i].Kind) && before.ContainsKey(Out(Parts[i]))).ToArray();
        // Was ohne Band dazwischen hinten in ein Kraftwerk, eine Mühle, eine Fabrik oder den Güterbahnhof liefert
        var fronts = chutes.Where(i => Parts[before[Out(Parts[i])]] is var to && !World.IsBelting(to.Kind) && Takes(to, Parts[i].Dir)).ToDictionary(i => i, i => before[Out(Parts[i])]);
        var feeders = fronts.ToLookup(f => f.Value, f => f.Key);
        var others = Enumerable.Range(0, Parts.Length).Where(i => World.HasChute(Parts[i].Kind) && !fronts.ContainsKey(i)).ToArray(); // brauchen Platz vor der Rutsche

        // Die Lage, die gerade entsteht, und welches Teil auf welchem Feld steht
        List<BlueprintPart> turned = []; Dictionary<(int, int), int> after = []; HashSet<int> open = []; // noch nicht nachgerückt und noch ohne neue Bänder
        List<(int I, (int x, int y) At)>? ways = null; // was vor welcher Rutsche frei bleiben soll, neu gerechnet, sobald etwas gerückt ist
        bool follow = false; int budget = MaxWork; // follow heißt, der zweite Durchgang läuft
        var old = Lay(null); var now = Lay(old);
        if (now.SequenceEqual(old)) return new Blueprint(now);
        int steps = MaxSteps; bool better = Kept(now).CompareTo(Kept(old)) >= 0;
        return new Blueprint(better && steps >= 0 ? now : old);

        // Ohne old wie in 0.12: Eins nach dem anderen kommt dran, und nur das Gebäude an der Brücke oder am Splitter selbst rückt, notfalls weg von
        // seinen Rohren. Wo 0.12 abstürzte, weil das Ziel schon weg war, bleibt es stehen
        List<BlueprintPart> Lay(List<BlueprintPart>? old)
        {
            (turned, after, open, ways, follow) = ([.. fresh], Cells(fresh), [.. chutes], null, false);
            if (old != null)
            {
                Settle(); foreach (int i in chutes) if (old[i] != fresh[i] && Open(i) && Tight(i) && Takes(Parts[before[Out(Parts[i])]], Parts[i].Dir)) Shift(i, true);
                follow = true; Settle();
            }
            foreach (int i in chutes)
            {
                if (!Open(i) || Tight(i) && Shift(i, old == null) || !after.ContainsKey(Goal(i))) continue; // ein neues Band kann einer Rutsche am Splitter den Weg verbaut haben
                open.Remove(i); var (wanted, end) = (Goal(i), Out(turned[i]));
                var way = wanted.x > end.x ? Dir.East : wanted.x < end.x ? Dir.West : wanted.y > end.y ? Dir.South : Dir.North;
                for (; end != wanted && !after.ContainsKey(end); end = (end.x + way.Dx(), end.y + way.Dy())) { after[end] = turned.Count; turned.Add(new BlueprintPart(EntityKind.Belt, end.x, end.y, way)); }
                // Ein Splitter nimmt nur hinten an. Auf dieser Seite war nichts, sonst käme das Band hier nicht heran, also verliert er keinen Ausgang
                if (end == wanted && after[end] is var s && turned[s].Kind == EntityKind.Splitter && wanted != Out(turned[i])) turned[s] = turned[s] with { Dir = way };
            }
            return turned;
        }

        // So viele Rutschen, Bänder, Splitter und Brücken erreichen in dieser Lage noch alles, was sie im Bauplan erreichten. Bei Gleichstand zählt,
        // wie viele Gebäude ihre Ware noch bekommen
        (int Whole, int Fed) Kept(List<BlueprintPart> lay)
        {
            var (was, has) = (World.Links(Parts, 0), World.Links(lay, times)); var (want, have) = (new int[was.Length], new int[has.Length]); var (whole, fed) = (0, 0);
            for (int n = 1; n <= Parts.Length && steps >= 0; n++)
            {
                var all = Reach(was, n, want); if (all.Count == 0) continue;
                var still = Reach(has, n, have).FindAll(k => k < want.Length && want[k] == n);
                if (still.Count == all.Count) whole++;
                if (World.HasChute(Parts[n - 1].Kind)) fed += still.Count(k => !World.IsBelting(Parts[k / 4].Kind));
            }
            return (whole, fed);
        }
        List<int> Reach(List<int>[] links, int n, int[] seen)
        {
            var got = new List<int>(); for (int k = 4 * n - 4; k < 4 * n; k++) Add(links[k]);
            for (int k = 0; k < got.Count; k++) Add(links[got[k]]);
            steps -= got.Count; return got;
            void Add(List<int> next) { foreach (int k in next) if (seen[k] != n) { seen[k] = n; got.Add(k); } }
        }

        static (int x, int y) Out(BlueprintPart p) => World.OutputCell(p.X, p.Y, p.Size, p.Dir);
        (int x, int y) Goal(int i) { var (x, y) = Out(Parts[i]); return Move(x, y, 1); }

        // Erst rückt alles nach, sonst lägen dort schon Bänder. Wo nicht alle hinpassen, zählt am meisten, was Zubringer mitnimmt
        void Settle() { foreach (int i in chutes.OrderBy(i => feeders[i].Any() ? 0 : 1)) if (Open(i) && Tight(i)) Shift(i); }

        // Noch zu tun, und das Ziel liegt noch da. Im zweiten Durchgang zählt, wo das Gebäude davor jetzt steht
        bool Open(int i) => open.Contains(i) && (after.ContainsKey(Goal(i)) || follow && fronts.ContainsKey(i));

        // Die Rutsche liegt daneben, und ein Band hilft nicht. Auf einem gewöhnlichen Band kommt die Ware überall an, da bleibt das Gebäude stehen.
        // In ein anderes Gebäude käme sie über ein Band nur von der Seite, und dort nimmt es nichts an
        bool Tight(int i)
        {
            var (wanted, end) = (Goal(i), Out(turned[i])); if (follow && fronts.TryGetValue(i, out int f)) return !Covers(turned[f], end);
            return end != wanted && (turned[after[wanted]].Kind == EntityKind.Crossing || after.TryGetValue(end, out int there) && (World.IsJunction(turned[there].Kind) || turned[after[wanted]].Kind == EntityKind.Splitter));
        }

        // Klappt das Gebäude um die Achse, auf der seine Rutsche liegen soll, und alle Zubringer mit. So trifft jede Rutsche dazwischen wieder. Ist für
        // einen Zubringer dort kein Platz, tut es auch ein Feld daneben, solange er noch trifft. Geht nur, wenn dabei keiner etwas anderes berührt und
        // jedes Band, das hineinführt, immer noch hineinführt. Steht eine andere Kette im Weg, die selbst nachrücken muss oder schon nachgerückt ist,
        // dann klappen beide zusammen, sonst warteten zwei Gebäude an derselben Brücke aufeinander. Findet ein Zubringer allein keinen Platz, geht es
        // vielleicht zusammen mit dem Gebäude davor, wenn das selbst einer ist. Hängt einer an Rohren, bleibt er stehen
        bool Shift(int i, bool alone = false)
        {
            var heads = new List<int> { i }; var chain = new List<(int I, int To, int Head)>(); var then = new List<BlueprintPart>();
            List<int> rest = [], belts = []; HashSet<int> mine = [], met = []; // alles andere, davon die Bänder, was hier nachrückt, und was dabei schon im Weg stand
            int tries = 200; // sonst dauert es bei langen Ketten ohne Platz ewig
            do
            {
                if (chain.Count(c => c.To < 0) == heads.Count) return !alone && follow && fronts.ContainsKey(Next(i)) && Shift(Next(i)); // nichts mehr dazugekommen
                if (!alone && (budget -= 5 * turned.Count) < 0) return false; // ab hier bleibt stehen, was noch steht
                chain = heads.ConvertAll(h => (h, -1, h));
                for (int n = 0; n < chain.Count && !alone; n++) foreach (int j in feeders[chain[n].I]) chain.Add((j, n, chain[n].Head));
                mine = chain.Select(c => c.I).ToHashSet(); rest = Enumerable.Range(0, turned.Count).Where(k => !mine.Contains(k)).ToList();
                belts = rest.FindAll(k => World.IsBelting(turned[k].Kind));
            } while (!Place(0));
            ways = null; foreach (int j in mine) foreach (var cell in Area(turned[j])) if (after.GetValueOrDefault(cell, -1) == j) after.Remove(cell);
            for (int n = 0; n < then.Count; n++) { int j = chain[n].I; open.Remove(j); turned[j] = then[n]; foreach (var cell in Area(then[n])) after[cell] = j; }
            return true;

            bool Place(int n)
            {
                if (n == chain.Count) return true;
                var (j, to, head) = chain[n]; var old = fresh[j]; var axis = Goal(head); bool across = old.Dir.Dy() != 0; IEnumerable<int> spots = [Along(axis)]; // hierhin darf die Rutsche zeigen
                if (to >= 0)
                {
                    var (front, was) = (then[to], fresh[chain[to].I]); int same = Start(front) + front.Size - 1 - (Along(Goal(j)) - Start(was));
                    spots = Enumerable.Range(Start(front), front.Size).OrderBy(c => Math.Abs(c - same)); // gespiegelt zuerst
                }
                else if (follow && fronts.TryGetValue(j, out int f)) spots = Enumerable.Range(Start(turned[f]), turned[f].Size).OrderBy(c => Math.Abs(c - Along(axis))); // davor steht alles still
                var fed = belts.FindAll(k => Leads(turned[k], turned[j])); // was hineinführt
                foreach (int spot in spots)
                {
                    if (!alone) budget -= turned.Count; int by = spot - Along(Out(old)); var p = across ? old with { X = old.X + by } : old with { Y = old.Y + by };
                    if (--tries < 0 || then.Exists(q => Touches(p, q)) || fed.Exists(k => !Leads(turned[k], p))) continue;
                    var block = rest.FindAll(k => Touches(p, turned[k])); if (!alone) foreach (int k in block) if (met.Add(k) && Head(k, i) is >= 0 and var h && !heads.Contains(h)) heads.Add(h);
                    if (block.Count > 0 || !alone && p != turned[j] && (Piped(turned[j]) || Piped(p) || follow && Spoils(turned[j], p))) continue;
                    then.Add(p); if (Place(n + 1)) return true; then.RemoveAt(n);
                }
                return false;
                // Stünde das Gebäude dort statt hier, nähme es einer Rutsche den Platz für ihr Band, oder ein Band liefe neu hinein
                bool Spoils(BlueprintPart here, BlueprintPart there) => (ways ??= others.SelectMany(k => Way(k).Select(c => (k, c))).ToList()).Exists(w => Covers(there, w.At) && !Covers(here, w.At) && !mine.Contains(w.I)) || belts.Exists(k => Into(turned[k], there) && !Into(turned[k], here));
                // Hängt es dort an Rohren? Die verlöre es, oder es träfe fremde
                bool Piped(BlueprintPart p) => Ports(p).Any(q => { budget -= turned.Count; return rest.Exists(k => Covers(turned[k], q.To) && (turned[k].Kind is EntityKind.Pipe or EntityKind.Tank || Ports(turned[k]).Contains((q.To, q.At)))); });
                int Along((int x, int y) at) => across ? at.x : at.y;
                int Start(BlueprintPart p) => across ? p.X : p.Y;
            }
        }

        // Das vorderste Gebäude in der Reihe vor k, das nachrücken muss oder schon nachgerückt ist, vielleicht k selbst. Sonst -1. Was auch vor i steht,
        // zählt nicht, das rückt für i nicht zur Seite. Ein Zubringer, der sein Gebäude jetzt an anderer Stelle trifft als vorher, macht auch Platz
        int Head(int k, int i)
        {
            int head = -1; if (!World.HasChute(turned[k].Kind)) return head;
            for (; k >= 0 && !Before(k, i); k = Next(k)) if (turned[k] != fresh[k] || Open(k) && (Tight(k) || follow && fronts.ContainsKey(k) && Out(turned[k]) != Goal(k))) head = k;
            return head;
        }
        // Hier kommen noch Bänder von dieser Rutsche zu ihrem Ziel hin. Hat sie im Bauplan keins, zählt das Feld davor
        IEnumerable<(int x, int y)> Way(int k)
        {
            var (end, goal) = (Out(turned[k]), Goal(k)); if (!before.ContainsKey(Out(Parts[k]))) { yield return end; yield break; }
            for (; end != goal; end = (end.x + Math.Sign(goal.x - end.x), end.y + Math.Sign(goal.y - end.y))) yield return end;
        }
        // Anschlüsse für Rohre und das Feld davor. Von allem mit einer Rutsche hat nur der Koker welche
        static IEnumerable<((int x, int y) At, (int x, int y) To)> Ports(BlueprintPart p) => OilRules.PortsAt(p.Kind, p.X, p.Y, p.Dir).Select(q => ((q.X, q.Y), (q.X + q.Side.Dx(), q.Y + q.Side.Dy())));
        // Gibt dieses Band, dieser Splitter oder diese Brücke etwas in das Gebäude?
        static bool Into(BlueprintPart p, BlueprintPart to) => Leads(p, to) && (p.Kind == EntityKind.Crossing ? Takes(p, to.Dir) : p.Kind == EntityKind.Splitter ? p.Dir != to.Dir.Opposite() : p.Dir == to.Dir);
        int Next(int i) => fronts.GetValueOrDefault(i, -1); // worin i ohne Band dazwischen liefert
        bool Before(int k, int i) { while (i >= 0 && i != k) i = Next(i); return i == k; }
        static bool Touches(BlueprintPart a, BlueprintPart b) => a.X < b.X + b.Size && b.X < a.X + a.Size && a.Y < b.Y + b.Size && b.Y < a.Y + a.Size;
        static bool Covers(BlueprintPart p, (int x, int y) at) => at.x >= p.X && at.x < p.X + p.Size && at.y >= p.Y && at.y < p.Y + p.Size;
        // Wie World.Takes, nur im Bauplan
        static bool Takes(BlueprintPart p, Dir way) => p.Kind switch
        {
            EntityKind.Belt => p.Dir != way.Opposite(),
            EntityKind.Crossing => Crossing.WaysOf(p.Dir) is var (over, under) && (over == way || under == way),
            EntityKind.Splitter or EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.Mill or EntityKind.Freight => p.Dir == way,
            _ => WorksSpec.Of(p.Kind) != null && p.Dir == way,
        };
        static bool Leads(BlueprintPart p, BlueprintPart to) => Covers(to, (p.X + to.Dir.Dx(), p.Y + to.Dir.Dy()));

        // Kabel und Rohre liegen darunter und halten niemanden auf
        static IEnumerable<(int, int)> Area(BlueprintPart p) => Enumerable.Range(0, World.LayerOf(p.Kind) == 0 ? p.Size * p.Size : 0).Select(i => (p.X + i % p.Size, p.Y + i / p.Size));
        static Dictionary<(int, int), int> Cells(IReadOnlyList<BlueprintPart> parts)
        {
            var at = new Dictionary<(int, int), int>(); for (int i = 0; i < parts.Count; i++) foreach (var cell in Area(parts[i])) at[cell] = i;
            return at;
        }
    }

    internal int[][] Save() => Parts.Select(p => new[] { (int)p.Kind, p.X, p.Y, (int)p.Dir }).ToArray();
    internal static Blueprint Load(int[][] parts) => new(parts.Select(p => new BlueprintPart((EntityKind)p[0], p[1], p[2], (Dir)p[3])));
}

public sealed partial class World
{
    readonly List<Blueprint> _blueprints = new();
    int _placed; // laufende Nummer der hingelegten Baupläne
    public IReadOnlyList<Blueprint> Blueprints => _blueprints;
    /// <summary>Einmal freigeschaltet bleibt es dabei, auch wenn eine Stadt später kein Kabel mehr hat.</summary>
    public bool BlueprintsFree { get; internal set; }

    void NoteBlueprints() => BlueprintsFree |= _cities.Count(c => c.Connected) >= BlueprintRules.FromCity;

    /// <summary>
    /// Wohin jedes dieser Teile etwas weitergibt, wenn sonst nichts da steht. Dafür stehen sie kurz in einer eigenen Welt, so gelten dieselben Regeln
    /// wie im Spiel. Jedes Teil hat vier Nummern. Eine Brücke braucht für jede Richtung eine, gezählt wie vor dem Drehen, alles andere nimmt auf der
    /// ersten an. Rutschen geben auf der zweiten ab, denn in einem Gebäude endet der Weg.
    /// </summary>
    /// <param name="times">so oft ist der Bauplan gedreht</param>
    internal static List<int>[] Links(IReadOnlyList<BlueprintPart> parts, int times)
    {
        int left = parts.Min(p => p.X), top = parts.Min(p => p.Y);
        var w = new World(parts.Max(p => p.X + p.Size) - left, parts.Max(p => p.Y + p.Size) - top, 0, null, []) { _pipesHeld = true };
        var all = parts.Select(p => LayerOf(p.Kind) == 0 ? w.Create(p.Kind, p.X - left, p.Y - top, p.Dir) : null).ToArray(); foreach (var e in all) if (e != null) w.Add(e);
        w.Aim(); var number = new Dictionary<Entity, int>(); var links = new List<int>[4 * all.Length]; for (int i = 0; i < links.Length; i++) links[i] = [];
        for (int i = 0; i < all.Length; i++) if (all[i] is Crossing c) foreach (var lane in new[] { c.Over, c.Under }) number[lane] = 4 * i + ((int)lane.Dir - times & 3); else if (all[i] is { } e) number[e] = 4 * i;
        foreach (var (e, i) in number)
            if (e is Splitter s) { for (int k = 0; k < Splitter.Ways; k++) if (s.After(k) is { } to) links[i].Add(number[to]); }
            else if ((e is Belt || HasChute(e.Kind)) && Takes(e.Target, e.Dir)) links[e is Belt ? i : i + 1].Add(number[e.Target!]);
        return links;
    }

    /// <summary>Alles in diesem Rechteck, auch wenn es nur hineinragt, und schon Geplantes. Null, wenn dort nichts ist oder es zu groß wird.</summary>
    public Blueprint? Capture(int x0, int y0, int x1, int y1)
    {
        var parts = new HashSet<BlueprintPart>();
        for (int y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
            {
                if (At(x, y) is { Kind: not EntityKind.City } e && !IsExport(e.Kind) && !(e is SunModule or Belt && OrderOn(e.Kind, x, y) is { Type: OrderType.Build })) parts.Add(new(e.Kind, e.X, e.Y, e.Dir));
                if (CableAt(x, y) != null) parts.Add(new(EntityKind.Cable, x, y, Dir.East));
                if (PipeAt(x, y) is { } pipe && OrderOn(EntityKind.Pipe, x, y) == null) parts.Add(new(EntityKind.Pipe, x, y, pipe.Dir));
                foreach (var o in new[] { OrderOn(EntityKind.Belt, x, y), OrderOn(EntityKind.Cable, x, y), OrderOn(EntityKind.Pipe, x, y) })
                    if (o is { Type: OrderType.Build } && !IsExport(o.Kind)) parts.Add(new(o.Kind, o.X, o.Y, Turns(o.Kind) || o.Kind == EntityKind.Pipe ? o.Dir : Dir.East));
            }
        if (parts.Count == 0) return null;
        var plan = new Blueprint(parts);
        return Math.Max(plan.Width, plan.Height) > BlueprintRules.MaxSide ? null : plan;
    }

    /// <summary>Merkt sich den Bereich. Ergebnis ist die Nummer ab 1, bei einem gleichen Bauplan dessen Nummer.</summary>
    int SaveBlueprint(int from, int to)
    {
        if (!BlueprintsFree || Capture(from % Width, from / Width, to % Width, to / Width) is not { } plan) return 0;
        int same = _blueprints.FindIndex(b => b.Parts.AsSpan().SequenceEqual(plan.Parts));
        if (same >= 0) return same + 1;
        if (_blueprints.Count >= BlueprintRules.MaxCount) return 0;
        _blueprints.Add(plan);
        return _blueprints.Count;
    }

    bool DeleteBlueprint(int number)
    {
        if (number < 0 || number >= _blueprints.Count) return false;
        _blueprints.RemoveAt(number);
        return true;
    }

    /// <summary>Steht es dort schon, ist Platz, oder ist etwas im Weg? Einer Mine kann auch die Kohle fehlen, und ein Rohr kann den falschen Stoff führen.</summary>
    public PartFit FitOf(in BlueprintPart p, int left, int top)
        => SpotOf(p, left, top) is var fit && fit == PartFit.Free && IsPiped(p.Kind) && LaterClash(p.Kind, left + p.X, top + p.Y, p.Dir) != null ? PartFit.Blocked : fit;

    /// <summary>Dasselbe für alle Teile zusammen: Verbänden sie erst miteinander zwei Stoffe, bleibt das Teil weg, an dem sie zusammenkämen.</summary>
    public PartFit[] FitsOf(Blueprint plan, int left, int top)
    {
        var fits = Array.ConvertAll(plan.Parts, p => SpotOf(p, left, top)); var piped = Enumerable.Range(0, fits.Length).Where(i => fits[i] == PartFit.Free && IsPiped(plan.Parts[i].Kind)).ToList();
        var walk = new PipeWalk(this); var seen = new HashSet<PipeNode>(); bool mixes = false;
        PipeNode[] Hold(int i) { var p = plan.Parts[i]; return walk.Hold(p.Kind, left + p.X, top + p.Y, p.Dir); }
        foreach (var n in piped.SelectMany(Hold).ToList()) if (!mixes && !seen.Contains(n)) { mixes = walk.Allows(n) == 0; seen.UnionWith(walk.From(n)); }
        if (!mixes) return fits;
        walk = new PipeWalk(this);
        foreach (int i in piped) if (Array.Exists(Hold(i), n => walk.Clash(n) != null)) { fits[i] = PartFit.Blocked; walk.Drop(plan.Parts[i].Kind, left + plan.Parts[i].X, top + plan.Parts[i].Y); }
        return fits;
    }

    /// <summary>Ohne zu fragen, ob sich dabei zwei Stoffe mischen.</summary>
    PartFit SpotOf(in BlueprintPart p, int left, int top)
    {
        int x = left + p.X, y = top + p.Y;
        if (p.Kind == EntityKind.Pipe && PipeLinks(x, y) is >= 0 and var links) return Holds(links, (int)p.Dir) ? PartFit.There : PartFit.Blocked;
        bool turns = Turns(p.Kind);
        Entity? e = EntityOn(p.Kind, x, y);
        if (e != null && e.Kind == p.Kind && e.X == x && e.Y == y && (!turns || e.Dir == p.Dir) && OrderOn(p.Kind, x, y) == null) return PartFit.There;
        if (p.Kind == EntityKind.Module && e is SunModule { Kind: EntityKind.CrystalModule } && e.X == x && e.Y == y) return PartFit.There; // liegt schon in besser da
        if (e is Crossing over && OrderOn(p.Kind, x, y) == null && (p.Kind == EntityKind.Crossing || p.Kind == EntityKind.Belt && over.Lane(p.Dir) != null)) return PartFit.There; // darüber oder darunter läuft es schon
        if (OrderOn(p.Kind, x, y) is { Type: OrderType.Build } o && o.Kind == p.Kind && o.X == x && o.Y == y && (!turns || o.Dir == p.Dir)) return PartFit.There;
        if (p.Kind == EntityKind.Belt && OrderOn(p.Kind, x, y) is { Kind: EntityKind.Crossing, Type: OrderType.Build } planned && Crossing.WaysOf(planned.Dir) is var (above, below) && (above == p.Dir || below == p.Dir)) return PartFit.There;
        if (IsJunction(p.Kind) && OrderOn(p.Kind, x, y) is { Kind: EntityKind.Belt, Type: not OrderType.Remove }) return PartFit.Free; // wie auf einem liegenden Band
        return NoOrders(p.Kind, x, y) && Fits(p.Kind, x, y) ? PartFit.Free : PartFit.Blocked;
        // Eine Brücke verbindet nur, was gerade hindurchläuft
        static bool Holds(int there, int wanted) => (there & wanted) == wanted && (there != PipeRules.Bridge || wanted == PipeRules.Bridge || (wanted & 5) == 0 || (wanted & 10) == 0);
    }

    /// <summary>Was die noch fehlenden Teile an dieser Stelle zusammen kosten.</summary>
    public long CostOf(Blueprint plan, int left, int top) => CostOf(plan, FitsOf(plan, left, top));
    public long CostOf(Blueprint plan, PartFit[] fits)
    {
        Span<int> n = stackalloc int[_planned.Length];
        for (int i = 0; i < fits.Length; i++) if (fits[i] == PartFit.Free) n[(int)plan.Parts[i].Kind]++;
        long sum = 0;
        for (int k = 0; k < n.Length; k++)
        {
            if (n[k] == 0) continue;
            var kind = (EntityKind)k;
            if (IsFlat(kind)) sum += n[k] * CostOf(kind);
            else for (int i = 0, owned = Owned(kind); i < n[k]; i++) sum += PriceOf(kind, owned + i);
        }
        return sum;
    }

    /// <summary>Was alle Teile zusammen kosten würden, egal wo.</summary>
    public long CostOf(Blueprint plan)
    {
        long sum = 0;
        foreach (var kinds in plan.Parts.GroupBy(p => p.Kind))
            if (IsFlat(kinds.Key)) sum += kinds.Count() * CostOf(kinds.Key);
            else for (int i = 0, owned = Owned(kinds.Key); i < kinds.Count(); i++) sum += PriceOf(kinds.Key, owned + i);
        return sum;
    }

    /// <summary>Alles, was noch zu bauen ist, ist zu teuer oder wartet auf ein fertiges Stück.</summary>
    public bool OutOfMoney => _orders.Count > 0 && _orders.TrueForAll(o => !Payable(o)) && _orders.Exists(TooDear);

    /// <summary>Legt den Bauplan hin. Was nicht passt, bleibt weg, der Rest wird gebaut. Ergebnis: Zahl der neuen Teile.</summary>
    int PlaceBlueprint(int number, int left, int top, Dir dir)
    {
        if (!BlueprintsFree || number < 0 || number >= _blueprints.Count || dir is < Dir.East or > Dir.North) return 0;
        var plan = _blueprints[number].Turned(dir);
        if (!InSight(left + plan.Width / 2.0, top + plan.Height / 2.0)) return 0;
        int added = 0; var fits = FitsOf(plan, left, top);
        for (int i = 0; i < fits.Length; i++)
        {
            if (fits[i] != PartFit.Free) continue;
            var p = plan.Parts[i];
            if (added++ == 0) _placed++;
            if (IsJunction(p.Kind) && OrderOn(p.Kind, left + p.X, top + p.Y) is { } belt) Drop(belt);
            AddOrder(new Order(OrderType.Build, p.Kind, left + p.X, top + p.Y, p.Dir) { Site = _placed, Unpaid = true });
        }
        return added;
    }

    /// <summary>Alles Ungebaute, das mit diesem Teil zusammen hingelegt wurde, wieder wegnehmen.</summary>
    void CancelSite(int site)
    {
        foreach (var o in _orders.ToArray()) if (o.Site == site) Drop(o);
    }
}
