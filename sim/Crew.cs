namespace Fabrik.Sim;

// Figur, Gehilfen und Bauaufträge. Alle Stellschrauben stehen in CrewRules.

/// <param name="Count">Anzahl gleichzeitig</param>
/// <param name="Speed">Flugtempo in Feldern pro Sekunde</param>
/// <param name="Reach">Baubereich um jeden einzelnen Bot in Feldern</param>
public sealed record HelperStage(string Name, long Cost, int Count, double Speed, double Reach);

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
    readonly Dictionary<(int, int), Order> _orderAt = new();
    readonly int[] _planned = new int[Enum.GetValues<EntityKind>().Length];

    public IReadOnlyList<Helper> Helpers => _helpers;
    public IReadOnlyList<Order> Orders => _orders;
    /// <summary>0 = noch kein Gehilfe.</summary>
    public int HelperLevel { get; private set; }
    public HelperStage? NextHelper => HelperLevel < CrewRules.Helpers.Length ? CrewRules.Helpers[HelperLevel] : null;
    public Order? OrderAt(int x, int y) => _orderAt.GetValueOrDefault((x, y));
    /// <summary>Hierhin sind die Bots geschickt. Ohne Posten folgen sie der Figur.</summary>
    public (double x, double y)? Post { get; private set; }
    public double HelperReach => HelperLevel == 0 ? 0 : CrewRules.Helpers[HelperLevel - 1].Reach;

    public bool InSight(double x, double y) => Worker.Distance(x, y, Player.X, Player.Y, 0) <= CrewRules.Sight;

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
        if (NextHelper is not { } next || next.Cost > Money) return false;
        Money -= next.Cost;
        HelperLevel++;
        while (_helpers.Count < next.Count)
            _helpers.Add(new Helper { X = Hub.X + 1.5, Y = Hub.Y + 1.5, PrevX = Hub.X + 1.5, PrevY = Hub.Y + 1.5 });
        return true;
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
        bool there = k == EntityKind.Belt && (At(x, y) is Belt || OrderAt(x, y) is { Kind: EntityKind.Belt }) || k == EntityKind.Cable && CableAt(x, y) != null;
        return there ? 0 : Math.Max(0, CostOf(k) - Money);
    }

    /// <summary>Ist der Platz geeignet und in Sicht? Das Geld spielt hier keine Rolle.</summary>
    public bool FitsPlan(EntityKind k, int x, int y)
    {
        if (!InSight(x + SizeOf(k) / 2.0, y + SizeOf(k) / 2.0)) return false;
        if (k == EntityKind.Belt)
        {
            if (OrderAt(x, y) is { } o) return o.Kind == EntityKind.Belt && o.Type != OrderType.Remove;
            if (At(x, y) is Belt) return true;
        }
        if (k == EntityKind.Cable && CableAt(x, y) != null) return true; // liegt schon
        int size = SizeOf(k);
        for (int cy = y; cy < y + size; cy++)
            for (int cx = x; cx < x + size; cx++)
                if (_orderAt.ContainsKey((cx, cy))) return false;
        return Fits(k, x, y);
    }

    /// <summary>
    /// In Reichweite der Figur oder eines Bots steht das Gebäude sofort, sonst bleibt ein Bauplan liegen.
    /// Bezahlt wird gleich, ein Abbruch erstattet alles.
    /// </summary>
    public bool TryPlan(EntityKind k, int x, int y, Dir dir)
    {
        if (!CanPlan(k, x, y)) return false;
        if (k == EntityKind.Cable && CableAt(x, y) != null) return true;
        if (OrderAt(x, y) == null && InReach(x, y, SizeOf(k)))
        {
            TryPlace(k, x, y, dir);
            StepAside();
            return true;
        }
        if (k == EntityKind.Belt)
        {
            if (OrderAt(x, y) is { } planned) { planned.Dir = dir; return true; }
            if (At(x, y) is Belt old)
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
    public bool TryPlanRemove(int x, int y)
    {
        if (Top(x, y) is not { } e || !CanRemove(e)) return false;
        if (!InSight(x + 0.5, y + 0.5)) return false;
        if (OrderAt(x, y) is { } o)
        {
            if (o.Type == OrderType.Remove) return true;
            CancelOrder(x, y);
        }
        if (InReach(e.X, e.Y, e.Size)) return Remove(e);
        AddOrder(new Order(OrderType.Remove, e.Kind, e.X, e.Y, e.Dir));
        return true;
    }

    public bool CancelOrder(int x, int y)
    {
        if (OrderAt(x, y) is not { } o) return false;
        Close(o);
        if (o.Type == OrderType.Build) Refund(o.Kind);
        return true;
    }

    /// <summary>Kohle aus dem Rucksack ins Kraftwerk schaufeln. Gibt die Stückzahl zurück.</summary>
    public int Shovel(Plant plant)
    {
        if (!Player.CanReach(plant.X, plant.Y, plant.Size)) return 0;
        int n = Math.Min(Player.Pocket, Plant.CoalCapacity - plant.Coal);
        Player.Pocket -= n; plant.Coal += n;
        return n;
    }

    /// <summary>Notgroschen: Der Firmensitz kauft Kohle aus dem Rucksack, damit man nie ganz festsitzt.</summary>
    public int SellPocket()
    {
        if (!Player.CanReach(Hub.X, Hub.Y, Hub.Size)) return 0;
        int dollars = Player.Pocket / CoalPerDollar;
        Player.Pocket -= dollars * CoalPerDollar;
        CoalSold += dollars * CoalPerDollar;
        Credit(dollars);
        _income[IncomeSlot] += (long)dollars * PowerRules.EnergyPerDollar;
        return dollars;
    }

    // ---- Aufträge ----

    void AddOrder(Order o)
    {
        _orders.Add(o);
        for (int cy = o.Y; cy < o.Y + o.Size; cy++)
            for (int cx = o.X; cx < o.X + o.Size; cx++) _orderAt[(cx, cy)] = o;
    }

    void Close(Order o)
    {
        o.Closed = true;
        _orders.Remove(o);
        for (int cy = o.Y; cy < o.Y + o.Size; cy++)
            for (int cx = o.X; cx < o.X + o.Size; cx++) _orderAt.Remove((cx, cy));
    }

    void Refund(EntityKind k) { _planned[(int)k]--; Money += CostOf(k); }

    void Carry(Order o)
    {
        Close(o);
        switch (o.Type)
        {
            case OrderType.Build:
                Refund(o.Kind); // TryPlace zieht denselben Preis gleich wieder ab
                TryPlace(o.Kind, o.X, o.Y, o.Dir);
                StepAside();
                break;
            case OrderType.Rotate when At(o.X, o.Y) is Belt:
                TryPlace(o.Kind, o.X, o.Y, o.Dir);
                break;
            case OrderType.Remove:
                if ((o.Kind == EntityKind.Cable ? CableAt(o.X, o.Y) : At(o.X, o.Y)) is { } e && e.Kind == o.Kind) Remove(e);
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
            if (_orders[i].DistanceTo(p.X, p.Y) <= CrewRules.PlayerReach) Carry(_orders[i]);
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

    /// <summary>Über Bänder kann man laufen, durch Gebäude nicht.</summary>
    bool Blocked(double x, double y)
    {
        for (int i = 0; i < 4; i++)
            if (At((int)(x + (i % 2 == 0 ? -0.22 : 0.22)), (int)(y + (i < 2 ? -0.15 : 0.15))) is { } e and not Belt) return true;
        return false;
    }

    bool InSight(Order o) => InSight(o.X + o.Size / 2.0, o.Y + o.Size / 2.0);

    void StepHelper(Helper h, int index)
    {
        var stage = CrewRules.Helpers[HelperLevel - 1];
        h.PrevX = h.X; h.PrevY = h.Y;
        if (h.Job is { } job && (job.Closed || !InSight(job))) { job.Claim = null; h.Job = null; }
        if (h.Job == null)
        {
            double bestDist = double.MaxValue;
            foreach (var o in _orders)
            {
                if (o.Claim != null || !InSight(o)) continue;
                double d = o.DistanceTo(h.X, h.Y);
                if (d < bestDist) { h.Job = o; bestDist = d; }
            }
            if (h.Job != null) h.Job.Claim = h;
        }

        double speed = stage.Speed / TicksPerSecond;
        if (h.Job is { } todo)
        {
            if (todo.DistanceTo(h.X, h.Y) > stage.Reach) FlyTo(h, todo.X + todo.Size / 2.0, todo.Y + todo.Size / 2.0, speed);
            else Carry(todo);
            return;
        }
        // Ohne Arbeit am Posten oder um die Figur schweben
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
