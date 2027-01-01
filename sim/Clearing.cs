namespace Fabrik.Sim;

// Einen ganzen Bereich abreißen. Was die Anzeige vorher sagt und was der Befehl tut, kommt aus derselben Liste: ClearingOf.

/// <summary>Was ein Abriss in einem Rechteck träfe und was man dafür zurückbekommt.</summary>
public sealed class Clearing(int x, int y, int width, int height)
{
    public readonly int X = x, Y = y, Width = width, Height = height;
    /// <summary>Was schon steht, auch wenn es nur mit einer Ecke hineinragt.</summary>
    public readonly List<Entity> Parts = new();
    /// <summary>Was hier erst geplant ist. Es wird gestrichen.</summary>
    public readonly List<Order> Plans = new();
    /// <summary>Gebautes und Geplantes je Art.</summary>
    public readonly SortedDictionary<EntityKind, int> Kinds = new();
    /// <summary>So viele Teile bleiben stehen, weil sie außer Sicht sind, und so viele waren schon vorgemerkt.</summary>
    public int Hidden, Marked;
    /// <summary>Genau das kommt zurück, wenn es jetzt abgerissen wird.</summary>
    public long Money;
    /// <summary>Fertige Stücke, die wieder ins Lager gehen.</summary>
    public readonly SortedDictionary<EntityKind, int> Pieces = new();
    /// <summary>Was dabei verloren geht: Kohle und andere Teile in Stück, Strom und Wärme in kW mal Tick, Öl und Gas in Gramm. Wasser kostet nichts und steht deshalb nicht dabei.</summary>
    public int Coal, Goods;
    public long Stored;
    public readonly SortedDictionary<Fluid, long> Fluids = new();
    public int Count => Parts.Count + Plans.Count;
}

public sealed partial class World
{
    /// <summary>
    /// Alles zwischen zwei Ecken, das gerade in Sicht ist. Höchstens so groß wie ein Bauplan. Städte bleiben stehen, schon Vorgemerktes zählt nicht noch einmal.
    /// </summary>
    public Clearing ClearingOf(int x0, int y0, int x1, int y1)
    {
        const int far = BlueprintRules.MaxSide - 1;
        x1 = Math.Clamp(x1, x0 - far, x0 + far); y1 = Math.Clamp(y1, y0 - far, y0 + far);
        int left = Math.Max(0, Math.Min(x0, x1)), top = Math.Max(0, Math.Min(y0, y1)), right = Math.Min(Width - 1, Math.Max(x0, x1)), bottom = Math.Min(Height - 1, Math.Max(y0, y1));
        var c = new Clearing(left, top, Math.Max(0, right - left + 1), Math.Max(0, bottom - top + 1));
        var paid = new int[Enum.GetValues<EntityKind>().Length];

        bool First(int x, int y, int ex, int ey) => x == Math.Max(ex, left) && y == Math.Max(ey, top); // jedes Teil nur an seinem ersten Feld
        void Add(Entity? e, int x, int y)
        {
            if (e == null || !CanRemove(e) || !First(x, y, e.X, e.Y)) return;
            if (OrderOn(e.Kind, e.X, e.Y) is { Type: OrderType.Remove }) { c.Marked++; return; }
            if (!InSight(e.X + e.Size / 2.0, e.Y + e.Size / 2.0)) { c.Hidden++; return; }
            c.Parts.Add(e); paid[(int)e.Kind]++;
            Tally(c.Kinds, e.Kind, 1);
            AddLoss(c, e);
        }
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                Add(At(x, y), x, y); Add(CableAt(x, y), x, y); Add(PipeAt(x, y), x, y);
                foreach (var layer in _orderAt)
                {
                    if (!layer.TryGetValue((x, y), out var o) || o.Type != OrderType.Build || !First(x, y, o.X, o.Y)) continue;
                    if (!InSight(o)) { c.Hidden++; continue; }
                    c.Plans.Add(o); Tally(c.Kinds, o.Kind, 1);
                    if (!o.Unpaid) paid[(int)o.Kind]++;
                }
            }
        // Jedes weitere derselben Art bringt weniger: zurück kommt immer der Preis des zuletzt gekauften
        for (int k = 0; k < paid.Length; k++)
        {
            var kind = (EntityKind)k;
            if (paid[k] == 0) continue;
            if (IsFlat(kind)) { c.Money += paid[k] * RefundOf(kind); continue; }
            for (int i = 0, owned = Owned(kind); i < paid[k]; i++) c.Money += PriceOf(kind, owned - 1 - i);
        }
        return c;
    }

    static void Tally(SortedDictionary<EntityKind, int> sums, EntityKind k, int n) => sums[k] = sums.GetValueOrDefault(k) + n;

    static void AddLoss(Clearing c, Entity e)
    {
        int coal = CoalIn(e), all = e switch
        {
            Belt or Splitter or Crossing => ItemsOn(e).Count,
            Miner m => m.Output,
            Works m => m.Stock.Sum() + m.Output + Enumerable.Range(0, m.Recipe.In.Length).Sum(i => Enumerable.Range(0, m.Done).Sum(s => m.Recipe.Takes(i, s))), // auch was im angefangenen Stück schon steckt
            _ => coal,
        };
        c.Coal += coal; c.Goods += all - coal;
        if (e is Store s) c.Stored += s.Stored;
        IEnumerable<PipeNode?> nodes = e switch { OilTank t => [t.Node], Pipe p => [p.Main, p.Over], IPiped m => m.Ports, _ => [] };
        foreach (var n in nodes) if (n?.Net is { Room: > 0, Grams: > 0, Fluid: not (Fluid.Water or Fluid.Pure) } net) c.Fluids[net.Fluid] = c.Fluids.GetValueOrDefault(net.Fluid) + (long)((Int128)net.Grams * n.Room / net.Room);
        if (NeedsPiece(e.Kind)) Tally(c.Pieces, e.Kind, 1);
        if (e is Works w) for (int i = 0; i < w.Yard.Length; i++) if (w.Yard[i] > 0 && w.Spec.Recipes[i].Builds is { } big) Tally(c.Pieces, big, w.Yard[i]);
    }

    /// <summary>
    /// Räumt ein Rechteck: Geplantes ist sofort gestrichen, in Reichweite steht gleich nichts mehr, der Rest wird eine gemeinsame Baustelle. Die Gehilfen
    /// räumen sie auch allein zu Ende, aber nur das, was jetzt in Sicht ist. Gibt zurück, wie viele Teile es waren.
    /// </summary>
    /// <param name="corner">zweite Ecke als y * Breite + x</param>
    int RemoveArea(int x0, int y0, int corner) => corner < 0 || corner >= Width * Height || !InBounds(x0, y0) ? 0 : Clear(ClearingOf(x0, y0, corner % Width, corner / Width));

    /// <param name="all">gleich alles, auch außer Reichweite: für die Vorschau der Folgen</param>
    internal int Clear(Clearing c, bool all = false)
    {
        foreach (var o in c.Plans) Drop(o);
        int site = 0; bool piped = false;
        _pipesHeld = true; // hundert Rohre auf einmal: das Netz wird erst am Ende neu gerechnet
        foreach (var e in c.Parts)
        {
            if (OrderOn(e.Kind, e.X, e.Y) is { } turn) Drop(turn);
            piped |= IsPiped(e.Kind);
            if (all || InReach(e.X, e.Y, e.Size)) Remove(e);
            else AddOrder(new Order(OrderType.Remove, e.Kind, e.X, e.Y, e.Dir) { Site = site == 0 ? site = ++_placed : site });
        }
        _pipesHeld = false;
        if (piped) RebuildPipes();
        return c.Count;
    }
}
