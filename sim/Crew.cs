namespace Fabrik.Sim;

// Figur, Gehilfen und Bauaufträge. Alle Stellschrauben stehen in CrewRules.

/// <param name="Count">Anzahl gleichzeitig</param>
/// <param name="Speed">Flugtempo in Feldern pro Sekunde</param>
/// <param name="Reach">Baubereich um jeden einzelnen Bot in Feldern</param>
public sealed record HelperStage(string Name, long Cost, int Count, double Speed, double Reach)
{
    public string Name { get => T(field); init; } = Name;
}

public static class CrewRules
{
    public const double PlayerSpeed = 5;    // Felder pro Sekunde
    public const double PlayerReach = 4;    // Felder, für Bauen, Abreißen und Abbauen
    public const double Sight = 20;         // Felder, so weit kann man planen und Bots schicken
    public const int MineTicks = 16;        // ein Stück Kohle von Hand
    public const int PocketSize = 24;       // so viel Kohle passt in den Rucksack

    /// <summary>Stufen der Gehilfen. Eine neue Zeile genügt für eine weitere Stufe.</summary>
    public static readonly HelperStage[] Helpers =
    {
        new("Kleiner Gehilfe", 150, 1, 3.5, 2),
        new("Flinker Gehilfe", 1_000, 1, 6, 3),
        new("Baudrohnen", 5_000, 3, 9, 3),
        new("Bauschwarm", 20_000, 8, 14, 5),
    };
}

public enum OrderType : byte { Build, Rotate, Remove }

/// <summary>Bauplan, wo gerade niemand hinkommt. Sobald die Figur oder ein Bot in Reichweite ist, wird er sofort umgesetzt.</summary>
public sealed class Order(OrderType type, EntityKind kind, int x, int y, Dir dir)
{
    public readonly OrderType Type = type;
    public readonly EntityKind Kind = kind;
    public readonly int X = x, Y = y;
    public Dir Dir { get; internal set; } = dir;
    public int Size => World.SizeOf(Kind);
    internal bool Closed; // fertig oder abgebrochen
    internal Helper? Claim;
    /// <summary>Aus welchem hingelegten Bauplan er stammt, 0 = einzeln geplant.</summary>
    public int Site { get; internal set; }
    /// <summary>Kostet erst Geld, wenn es gebaut wird.</summary>
    public bool Unpaid { get; internal set; }

    public double DistanceTo(double px, double py) => Worker.Distance(px, py, X, Y, Size);
}

/// <summary>Jemand, der in der Welt steht und arbeitet. Positionen in Feldern, Feld (3,4) reicht von 3 bis 4.</summary>
public abstract class Worker
{
    public double X { get; internal set; }
    public double Y { get; internal set; }
    public double PrevX { get; internal set; } // Stand vor dem Tick, zum weichen Zeichnen
    public double PrevY { get; internal set; }
    /// <summary>Abstand eines Punktes zum nächsten Rand einer quadratischen Fläche.</summary>
    internal static double Distance(double px, double py, double x, double y, int size)
    {
        double dx = Math.Max(Math.Max(x - px, px - x - size), 0), dy = Math.Max(Math.Max(y - py, py - y - size), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

public sealed class Player : Worker
{
    /// <summary>Gewünschte Laufrichtung, wird von der Eingabe gesetzt.</summary>
    public double MoveX, MoveY;
    /// <summary>Kohlefeld, das gerade abgebaut werden soll.</summary>
    public (int x, int y)? MineTarget;
    /// <summary>Im letzten Tick wurde wirklich abgebaut.</summary>
    public bool Mining { get; internal set; }
    public long CoalByHand { get; internal set; }
    /// <summary>Kohle im Rucksack.</summary>
    public int Pocket { get; internal set; }
    internal int MineProgress;

    public bool CanReach(int x, int y, int size = 1) => Distance(X, Y, x, y, size) <= CrewRules.PlayerReach;
}

public sealed class Helper : Worker
{
    /// <summary>Bauplan, zu dem er unterwegs ist.</summary>
    public Order? Target => Job;
    internal Order? Job;
}

public sealed partial class World
{
    public Player Player { get; } = new();
    readonly List<Helper> _helpers = new();
    readonly List<Order> _orders = new();
    readonly Dictionary<(int, int), Order>[] _orderAt = [new(), new(), new()]; // je Ebene: oben, Kabel, Rohre
    readonly int[] _planned = new int[Enum.GetValues<EntityKind>().Length];

    public IReadOnlyList<Helper> Helpers => _helpers;
    public IReadOnlyList<Order> Orders => _orders;
    /// <summary>0 = noch kein Gehilfe.</summary>
    public int HelperLevel { get; private set; }
    public HelperStage? NextHelper => HelperLevel < CrewRules.Helpers.Length ? CrewRules.Helpers[HelperLevel] : null;
    /// <summary>Was oben geplant ist, sonst das Kabel, sonst das Rohr.</summary>
    public Order? OrderAt(int x, int y) { foreach (var layer in _orderAt) if (layer.TryGetValue((x, y), out var o)) return o; return null; }
    /// <summary>Auftrag auf der Ebene dieser Art.</summary>
    public Order? OrderOn(EntityKind k, int x, int y) => _orderAt[LayerOf(k)].GetValueOrDefault((x, y));
    /// <summary>Hierhin sind die Bots geschickt. Ohne Posten folgen sie der Figur.</summary>
    public (double x, double y)? Post { get; private set; }
    /// <summary>Flugtempo in Feldern pro Sekunde.</summary>
    public double HelperSpeed => HelperLevel == 0 ? 0 : CrewRules.Helpers[HelperLevel - 1].Speed * (Knows(Tech.FastRotors) ? ResearchRules.HelperSpeedPercent : 100) / 100;
    /// <summary>So viele Gehilfen hat man auf dieser Stufe.</summary>
    public int HelperCount => HelperLevel == 0 ? 0 : CrewRules.Helpers[HelperLevel - 1].Count + (Knows(Tech.BigSwarm) ? ResearchRules.MoreHelpers : 0);
    public double HelperReach => HelperLevel == 0 ? 0 : CrewRules.Helpers[HelperLevel - 1].Reach + (Knows(Tech.LongArms) ? ResearchRules.HelperReach : 0);

    /// <summary>Darf man hier planen? Um die Figur herum, mit Kameras auch überall am eigenen Stromnetz.</summary>
    public bool InSight(double x, double y) => Worker.Distance(x, y, Player.X, Player.Y, 0) <= CrewRules.Sight || Watched(x, y);

    /// <summary>Kann die Figur oder ein Bot hier sofort bauen?</summary>
    public bool InReach(int x, int y, int size)
    {
        if (Player.CanReach(x, y, size)) return true;
        foreach (var h in _helpers) if (Worker.Distance(h.X, h.Y, x, y, size) <= HelperReach) return true;
        return false;
    }

    // ---- Befehle ----

    public bool TryBuyHelper()
    {
        if (NextHelper is not { } next || !CanAfford(next.Cost)) return false;
        Money -= next.Cost;
        HelperLevel++;
        HireHelpers();
        return true;
    }

    /// <summary>Für Prüfungen.</summary>
    internal void HireForTest(int level)
    {
        HelperLevel = level;
        foreach (var h in _helpers.Skip(HelperCount).ToList()) { if (h.Job != null) h.Job.Claim = null; _helpers.Remove(h); } // auch wieder weniger
        HireHelpers();
    }

    void HireHelpers()
    {
        while (_helpers.Count < HelperCount) // sie sind einfach da, bei der Figur
            _helpers.Add(new Helper { X = Player.X, Y = Player.Y, PrevX = Player.X, PrevY = Player.Y });
    }

    /// <summary>Bots zu einer Stelle im Sichtbereich schicken. Neben der Figur heißt: wieder folgen.</summary>
    public bool SendHelpers(double x, double y)
    {
        if (_helpers.Count == 0 || !InSight(x, y)) return false;
        Post = Worker.Distance(x, y, Player.X, Player.Y, 0) <= CrewRules.PlayerReach / 2 ? null : (x, y);
        return true;
    }

    public bool CanPlan(EntityKind k, int x, int y) => FitsPlan(k, x, y) && MissingFor(k, x, y) == 0;

    /// <summary>So viel Geld fehlt noch. Was schon da ist, zum Beispiel ein Band zum Umdrehen, kostet nichts.</summary>
    public long MissingFor(EntityKind k, int x, int y)
    {
        bool there = IsBelting(k) && (At(x, y)?.Kind == k || OrderOn(k, x, y)?.Kind == k) || k == EntityKind.Cable && CableAt(x, y) != null || k == EntityKind.Pipe && (PipeAt(x, y) ?? (object?)OrderOn(k, x, y)) != null;
        return there ? 0 : Math.Max(0, CostOf(k) - Money);
    }

    /// <summary>Ist der Platz geeignet und in Sicht? Das Geld spielt hier keine Rolle.</summary>
    public bool FitsPlan(EntityKind k, int x, int y)
    {
        if (!InSight(x + SizeOf(k) / 2.0, y + SizeOf(k) / 2.0)) return false;
        if (IsBelting(k))
        {
            if (OrderOn(k, x, y) is { } o) return o.Type != OrderType.Remove && (o.Kind == k || IsJunction(k) && o.Kind == EntityKind.Belt);
            if (At(x, y)?.Kind == k) return true;
        }
        if (k == EntityKind.Cable && CableAt(x, y) != null) return true; // liegt schon
        if (k == EntityKind.Pipe && (OrderOn(k, x, y) is { Type: not OrderType.Remove } || PipeAt(x, y) != null && OrderOn(k, x, y) == null)) return true;
        return NoOrders(k, x, y) && Fits(k, x, y);
    }

    /// <summary>Ist hier noch nichts anderes geplant? Nur was in verschiedenen Ebenen liegt, verträgt sich auf einem Feld.</summary>
    bool NoOrders(EntityKind k, int x, int y)
    {
        int size = SizeOf(k), layer = LayerOf(k);
        for (int cy = y; cy < y + size; cy++)
            for (int cx = x; cx < x + size; cx++)
            {
                if (layer > 0 && _orderAt[layer].ContainsKey((cx, cy))) return false;
                if (_orderAt[0].TryGetValue((cx, cy), out var top) && !(layer > 0 && OverCables(top.Kind))) return false;
                if (layer == 0 && !OverCables(k) && (_orderAt[1].ContainsKey((cx, cy)) || _orderAt[2].ContainsKey((cx, cy)))) return false;
            }
        return true;
    }

    /// <summary>
    /// In Reichweite der Figur oder eines Bots steht das Gebäude sofort, sonst bleibt ein Bauplan liegen.
    /// Bezahlt wird gleich, ein Abbruch erstattet alles.
    /// </summary>
    /// <param name="how">nur bei Rohren, siehe PipeRules.Single</param>
    public bool TryPlan(EntityKind k, int x, int y, Dir dir, int how = 0)
    {
        if (k == EntityKind.Pipe) return TryPlanPipe(x, y, dir, how);
        if (!CanPlan(k, x, y) || PlanClash(k, x, y, dir) != null) return false;
        if (k == EntityKind.Cable && CableAt(x, y) != null) return true;
        if (NeedsPiece(k) && (PiecesOf(k) == 0 || !InReach(x, y, SizeOf(k))))
        {   // Nichts wird vorher zurückgelegt: Wer zuerst dran ist, bekommt das nächste fertige Stück. Bots bauen es auch allein, deshalb eine eigene Baustelle
            AddOrder(new Order(OrderType.Build, k, x, y, Dir.East) { Site = ++_placed, Unpaid = true });
            return true;
        }
        if (IsJunction(k) && OrderOn(k, x, y) is { Kind: EntityKind.Belt } belt) Drop(belt); // das geplante Band braucht es dann nicht mehr
        if (OrderOn(k, x, y) == null && InReach(x, y, SizeOf(k)) && Spoils(k, x, y, dir) == Fluid.None)
        {
            TryPlace(k, x, y, dir);
            StepAside();
            return true;
        }
        if (IsBelting(k))
        {
            if (OrderOn(k, x, y) is { } planned) { planned.Dir = dir; return true; }
            if (At(x, y) is { } old && old.Kind == k)
            {
                if (old.Dir != dir) AddOrder(new Order(OrderType.Rotate, k, x, y, dir));
                return true;
            }
        }
        Money -= CostOf(k);
        _planned[(int)k]++;
        AddOrder(new Order(OrderType.Build, k, x, y, dir));
        return true;
    }

    /// <summary>In Reichweite sofort abreißen, sonst vormerken.</summary>
    /// <param name="wire">Das Kabel, auch wenn darunter noch ein Band liegt. Sonst erst das Band</param>
    public bool TryPlanRemove(int x, int y, bool wire = false)
    {
        if ((wire ? CableAt(x, y) : Top(x, y)) is not { } e || !CanRemove(e)) return false;
        if (!InSight(x + 0.5, y + 0.5)) return false;
        if (OrderOn(e.Kind, x, y) is { } o)
        {
            if (o.Type == OrderType.Remove) return true;
            Drop(o);
        }
        if (InReach(e.X, e.Y, e.Size)) return Remove(e);
        AddOrder(new Order(OrderType.Remove, e.Kind, e.X, e.Y, e.Dir));
        return true;
    }

    public bool CancelOrder(int x, int y, bool wire = false)
    {
        if ((wire ? OrderOn(EntityKind.Cable, x, y) : OrderAt(x, y)) is not { } o) return false;
        if (o.Site > 0) CancelSite(o.Site); else Drop(o);
        return true;
    }

    void Drop(Order o)
    {
        Close(o);
        if (o.Type != OrderType.Build || o.Unpaid) return;
        Note(new Refund(o.X, o.Y, o.Size, RefundOf(o.Kind), 0));
        Refund(o.Kind);
    }

    /// <summary>Kohle aus dem Rucksack ins Kraftwerk schaufeln. Gibt die Stückzahl zurück.</summary>
    public int Shovel(Plant plant)
    {
        if (!Player.CanReach(plant.X, plant.Y, plant.Size)) return 0;
        int n = Math.Min(Player.Pocket, plant.Spec.Capacity - plant.Coal);
        Player.Pocket -= n; plant.Coal += n;
        return n;
    }

    // ---- Aufträge ----

    /// <summary>Ändert sich mit jedem neuen oder erledigten Auftrag, daran erkennt die Grafik, wann sie neu nachsehen muss.</summary>
    public int OrderVersion { get; private set; }

    void AddOrder(Order o)
    {
        _orders.Add(o);
        OrderVersion++;
        var layer = _orderAt[LayerOf(o.Kind)];
        for (int cy = o.Y; cy < o.Y + o.Size; cy++)
            for (int cx = o.X; cx < o.X + o.Size; cx++) layer[(cx, cy)] = o;
    }

    void Close(Order o)
    {
        o.Closed = true;
        _orders.Remove(o);
        OrderVersion++;
        var layer = _orderAt[LayerOf(o.Kind)];
        for (int cy = o.Y; cy < o.Y + o.Size; cy++)
            for (int cx = o.X; cx < o.X + o.Size; cx++) layer.Remove((cx, cy));
    }

    void Refund(EntityKind k) { _planned[(int)k]--; Money += CostOf(k); }

    /// <summary>Reicht das Geld dafür, und gibt es ein fertiges Stück, wenn es eins braucht? Einzeln Geplantes ist schon bezahlt.</summary>
    bool Payable(Order o) => o.Type != OrderType.Build || !TooDear(o) && (!NeedsPiece(o.Kind) || PiecesOf(o.Kind) > 0) && !Mixes(o) && Spoils(o) == Fluid.None;
    /// <summary>Hier kämen gerade zwei Stoffe zusammen. Solange wartet das Teil.</summary>
    public bool Mixes(Order o) => o.Type == OrderType.Build && IsPiped(o.Kind) && Clash(o.Kind, o.X, o.Y, o.Dir) != null;
    bool TooDear(Order o) => o.Unpaid && Money < CostOf(o.Kind);

    void Carry(Order o)
    {
        Close(o);
        switch (o.Type)
        {
            case OrderType.Build:
                if (!o.Unpaid) Refund(o.Kind); // TryPlace zieht denselben Preis gleich wieder ab
                TryPlace(o.Kind, o.X, o.Y, o.Dir);
                StepAside();
                break;
            case OrderType.Rotate when At(o.X, o.Y)?.Kind == o.Kind:
                TryPlace(o.Kind, o.X, o.Y, o.Dir);
                break;
            case OrderType.Remove:
                if (EntityOn(o.Kind, o.X, o.Y) is { } e && e.Kind == o.Kind) Remove(e);
                break;
        }
    }

    // ---- Ablauf ----

    void StepCrew()
    {
        StepPlayer();
        if (Post is var (px, py) && !InSight(px, py)) Post = null; // außer Sicht kommen sie zurück
        for (int i = 0; i < _helpers.Count; i++) StepHelper(_helpers[i], i);
    }

    void StepPlayer()
    {
        var p = Player;
        p.PrevX = p.X; p.PrevY = p.Y;
        double len = Math.Sqrt(p.MoveX * p.MoveX + p.MoveY * p.MoveY);
        if (len > 0)
        {
            double step = CrewRules.PlayerSpeed / TicksPerSecond / Math.Max(len, 1);
            // Achsen einzeln, damit man an Wänden entlanggleitet
            WalkTo(p.X + p.MoveX * step, p.Y);
            WalkTo(p.X, p.Y + p.MoveY * step);
        }

        p.Mining = p.MineTarget is var (mx, my) && CanMine(mx, my) && p.CanReach(mx, my) && p.Pocket < CrewRules.PocketSize;
        if (p.Mining)
        {
            if (++p.MineProgress >= CrewRules.MineTicks)
            {
                p.MineProgress = 0;
                p.CoalByHand++;
                p.Pocket++;
                CoalMined++;
            }
        }
        else p.MineProgress = 0;

        // Beim Vorbeilaufen alles umsetzen, was in Reichweite liegt
        for (int i = _orders.Count - 1; i >= 0; i--)
            if (_orders[i].DistanceTo(p.X, p.Y) <= CrewRules.PlayerReach && Payable(_orders[i])) Carry(_orders[i]);
    }

    void WalkTo(double x, double y)
    {
        x = Math.Clamp(x, 0.3, Width - 0.3);
        y = Math.Clamp(y, 0.3, Height - 0.3);
        // Wer eingebaut wurde, darf immer heraus
        if (Blocked(x, y) && !Blocked(Player.X, Player.Y)) return;
        Player.X = x; Player.Y = y;
    }

    /// <summary>Wer an der Baustelle im Weg steht, rückt auf den nächsten freien Platz.</summary>
    void StepAside()
    {
        if (!Blocked(Player.X, Player.Y)) return;
        for (double r = 0.2; r < 6; r += 0.2)
            for (int i = 0; i < 16; i++)
            {
                double x = Player.X + Math.Cos(i * Math.PI / 8) * r, y = Player.Y + Math.Sin(i * Math.PI / 8) * r;
                if (x < 0.3 || y < 0.3 || x > Width - 0.3 || y > Height - 0.3 || Blocked(x, y)) continue;
                Player.X = x; Player.Y = y;
                return;
            }
    }

    /// <summary>Über Bänder und an Masten vorbei kann man laufen, durch Städte auf ihren Straßen, durch Gebäude nicht.</summary>
    bool Blocked(double x, double y)
    {
        for (int i = 0; i < 4; i++)
        {
            int cx = (int)(x + (i % 2 == 0 ? -0.22 : 0.22)), cy = (int)(y + (i < 2 ? -0.15 : 0.15));
            if (At(cx, cy) is { } e && !CanWalkOver(e.Kind) && !(e is City c && !c.Layout.Blocks(cx, cy)) || !Walkable(cx, cy)) return true;
        }
        return false;
    }

    bool InSight(Order o) => InSight(o.X + o.Size / 2.0, o.Y + o.Size / 2.0);
    /// <summary>Einzelnes machen Bots nur in Sicht der Figur, einen hingelegten Bauplan bauen sie auch allein zu Ende. Mit Kameras alles, auch wenn es dort inzwischen dunkel ist.</summary>
    bool Wanted(Order o) => o.Site > 0 || HasCameras || InSight(o);
    bool Doable(Order o) => Wanted(o) && Payable(o);

    void StepHelper(Helper h, int index)
    {
        h.PrevX = h.X; h.PrevY = h.Y;
        if (h.Job is { } job && (job.Closed || !Doable(job))) { job.Claim = null; h.Job = null; }
        if (h.Job == null)
        {
            double bestDist = double.MaxValue;
            Span<sbyte> pays = stackalloc sbyte[2 * _planned.Length + 1]; // gleiche Teile kosten gleich viel: je Art einmal nachsehen, bei großen Flächen sind es Hunderte
            foreach (var o in _orders)
            {
                if (o.Claim != null || !Wanted(o)) continue;
                double d = o.DistanceTo(h.X, h.Y) + (o.Site > 0 ? Width + Height : 0); // Einzelnes will man meistens gleich haben
                if (d >= bestDist) continue;
                if (IsPiped(o.Kind) && (Mixes(o) || Spoils(o) != Fluid.None)) continue;
                ref sbyte pay = ref pays[o.Type == OrderType.Build ? 2 * (int)o.Kind + (o.Unpaid ? 1 : 0) : ^1];
                if (pay == 0) pay = Payable(o) ? (sbyte)1 : (sbyte)-1;
                if (pay > 0) { h.Job = o; bestDist = d; }
            }
            if (h.Job != null) h.Job.Claim = h;
        }

        double speed = HelperSpeed / TicksPerSecond;
        if (h.Job is { } todo)
        {
            if (todo.DistanceTo(h.X, h.Y) > HelperReach) FlyTo(h, todo.X + todo.Size / 2.0, todo.Y + todo.Size / 2.0, speed);
            else Carry(todo);
            return;
        }
        // Ohne Arbeit am Posten oder um die Figur schweben. Bei der Figur hält auch der langsamste Schritt.
        if (Post == null) speed = Math.Max(speed, CrewRules.PlayerSpeed * 1.3 / TicksPerSecond);
        var (cx, cy) = Post ?? (Player.X, Player.Y);
        double angle = Math.PI * 0.85 + index * Math.Tau / _helpers.Count;
        FlyTo(h, cx + Math.Cos(angle) * 1.3, cy + Math.Sin(angle) * 1.1, speed);
    }

    /// <summary>Gehilfen fliegen, deshalb brauchen sie keine Wegsuche.</summary>
    static void FlyTo(Helper h, double x, double y, double step)
    {
        double dx = x - h.X, dy = y - h.Y, d = Math.Sqrt(dx * dx + dy * dy);
        double f = d <= step ? 1 : step / d;
        h.X += dx * f; h.Y += dy * f;
    }
}
