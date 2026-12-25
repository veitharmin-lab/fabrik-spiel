namespace Fabrik.Sim;

// Gebäude, die aus Teilen neue Teile machen: Schmelzofen, Montagehalle und alles, was für größere Windräder und Batterien
// dazukommt. Was sie brauchen und können, steht nur in der Tabelle WorksSpec, ein neues Gebäude ist eine weitere Zeile.

/// <param name="Count">so viele je Durchgang</param>
/// <param name="Room">so viele warten höchstens im Gebäude</param>
public readonly record struct Part(ItemType Item, int Count, int Room);

/// <summary>Was in einem Durchgang entsteht. Er läuft in gleichen Schritten, jeder verbraucht seinen Anteil.</summary>
/// <param name="Out">kommt vorn auf das Band, None = etwas Großes, das auf dem Hof liegen bleibt</param>
/// <param name="Builds">das Große</param>
/// <param name="StepTicks">Ticks je Schritt bei vollem Strom</param>
public sealed record Recipe(Part[] In, ItemType Out, int Count, EntityKind? Builds, int Steps, int StepTicks)
{
    /// <summary>So viele davon gehen in diesem Schritt hinein. Der erste Schritt nimmt immer etwas, damit nichts ohne Teile beginnt.</summary>
    public int Takes(int part, int step) => (In[part].Count * (step + 1) + Steps - 1) / Steps - (In[part].Count * step + Steps - 1) / Steps;
    public double Seconds => (double)Steps * StepTicks / World.TicksPerSecond;
}

/// <param name="Yard">so viele fertige Stücke liegen höchstens auf dem Hof</param>
/// <param name="LeastPower">fällt der Strom unter so viel Prozent, ist das angefangene Stück verloren</param>
public sealed record WorksSpec(EntityKind Kind, int Size, int Kw, double Price, double Growth, int Calm, Recipe[] Recipes, int Yard = WorksSpec.YardRoom, int LeastPower = 0)
{
    public const int OutputRoom = 6, YardRoom = 10;

    public static readonly WorksSpec[] All =
    [
        // 1,5 Erz und 0,5 Kohle je Sekunde werden 1 Stahl
        new(EntityKind.Furnace, 3, 500, 400, 1.2, 8, [new([new(ItemType.IronOre, 3, 12), new(ItemType.Coal, 1, 4)], ItemType.Steel, 2, null, 1, 40)]),
        // Gibt es Generator und Blätter, baut sie das große Windrad, sonst das kleine
        new(EntityKind.Hall, 4, 500, 1_200, 1.25, 5, [
            new([new(ItemType.Steel, 60, 16), new(ItemType.Generator, 1, 2), new(ItemType.Blade, 3, 6)], ItemType.None, 1, EntityKind.Turbine2, 60, 20),
            new([new(ItemType.Steel, 120, 16), new(ItemType.CopperOre, 60, 8)], ItemType.None, 1, EntityKind.Turbine, 60, 20)]),
        new(EntityKind.GeneratorWorks, 3, 500, 2_000, 1.25, 5, [new([new(ItemType.Steel, 30, 8), new(ItemType.CopperOre, 60, 12)], ItemType.Generator, 1, null, 30, 40)]),
        new(EntityKind.RotorWorks, 3, 500, 1_500, 1.25, 5, [new([new(ItemType.Steel, 10, 8)], ItemType.Blade, 1, null, 10, 40)]),
        new(EntityKind.ElectricFurnace, 3, 10_000, 6_000, 1.25, 8, [new([new(ItemType.IronOre, 3, 12)], ItemType.Steel, 2, null, 1, 40)]),
        new(EntityKind.CellWorks, 3, 1_000, 4_000, 1.25, 5, [new([new(ItemType.Lithium, 1, 6), new(ItemType.CopperOre, 1, 6)], ItemType.Cell, 2, null, 1, 30)]),
        // Solar: alles aus Sand
        new(EntityKind.GlassFurnace, 3, 5_000, 1_500, 1.2, 8, [new([new(ItemType.Quartz, 1, 8)], ItemType.Glass, 1, null, 1, 20)]),
        new(EntityKind.ModuleWorks, 4, 500, 2_500, 1.25, 5, [
            new([new(ItemType.Crystal, 1, 2), new(ItemType.Glass, 60, 16), new(ItemType.CopperOre, 30, 8)], ItemType.None, 1, EntityKind.CrystalModule, 60, 20),
            new([new(ItemType.Glass, 60, 16), new(ItemType.CopperOre, 30, 8)], ItemType.None, 1, EntityKind.Module, 60, 20)], 40),
        new(EntityKind.MirrorWorks, 3, 500, 4_000, 1.25, 5, [new([new(ItemType.Glass, 20, 16), new(ItemType.CopperOre, 10, 8)], ItemType.None, 1, EntityKind.Mirror, 20, 20)], 60),
        new(EntityKind.SiliconFurnace, 3, 10_000, 6_000, 1.25, 8, [new([new(ItemType.Quartz, 3, 12), new(ItemType.Coal, 1, 4)], ItemType.Silicon, 1, null, 1, 80)]),
        // Der Kristall wächst eine Minute lang an einem Stück. Sackt der Strom ab, reißt er
        new(EntityKind.CrystalPuller, 3, 6_000, 9_000, 1.25, 5, [new([new(ItemType.Silicon, 15, 15)], ItemType.Crystal, 1, null, 15, 80)], LeastPower: 90),
        new(EntityKind.BatteryWorks, 4, 500, 5_000, 1.25, 5, [new([new(ItemType.Steel, 120, 16), new(ItemType.Cell, 120, 16)], ItemType.None, 1, EntityKind.Battery, 60, 20)]),
    ];
    static readonly WorksSpec?[] ByKind = Enum.GetValues<EntityKind>().Select(k => All.FirstOrDefault(s => s.Kind == k)).ToArray();
    public static WorksSpec? Of(EntityKind k) => (int)k < ByKind.Length ? ByKind[(int)k] : null;

    /// <summary>Kommt vorn etwas auf ein Band heraus?</summary>
    public bool HasChute => Recipes[0].Out != ItemType.None;
    public int RoomFor(ItemType t) { int most = 0; foreach (var r in Recipes) foreach (var p in r.In) if (p.Item == t) most = Math.Max(most, p.Room); return most; }
    /// <summary>Alles, was hineindarf, der Reihe nach ohne Doppelte.</summary>
    public IEnumerable<ItemType> Inputs => Recipes.Reverse().SelectMany(r => r.In).Select(p => p.Item).Distinct();
}

/// <summary>Teile kommen hinten auf ganzer Breite herein, Fertiges geht vorn über die Rutsche hinaus oder bleibt vorn auf dem Hof liegen.</summary>
public sealed class Works(EntityKind kind, int x, int y, Dir dir) : Entity(kind, x, y, dir)
{
    public readonly WorksSpec Spec = WorksSpec.Of(kind)!;
    internal readonly int[] Stock = new int[PartRules.ItemTypes];
    /// <summary>Fertige Stücke in der Rutsche.</summary>
    public int Output { get; internal set; }
    /// <summary>Fertiges auf dem Hof, je Rezept.</summary>
    internal readonly int[] Yard = new int[WorksSpec.Of(kind)!.Recipes.Length];
    public int YardCount { get { int n = 0; foreach (int y in Yard) n += y; return n; } }
    /// <summary>Woran es arbeitet und wie viele Schritte davon fertig sind.</summary>
    internal int Making = WorksSpec.Of(kind)!.Recipes.Length - 1;
    internal int Done;
    internal int Progress;
    public Recipe Recipe => Spec.Recipes[Making];
    public bool Working { get; private set; }
    /// <summary>So viel Prozent des nötigen Stroms kommen an.</summary>
    public int Power { get; internal set; }
    /// <summary>Der Platz für Fertiges ist voll.</summary>
    public bool Full => Spec.HasChute ? Output >= WorksSpec.OutputRoom : YardCount >= Spec.Yard;
    /// <summary>Wie weit das jetzige Stück ist, von 0 bis 1.</summary>
    public double Part => (Done + (double)Progress / (Recipe.StepTicks * 100)) / Recipe.Steps;
    internal RateMeter Meter;

    const int Watch = 5 * World.TicksPerSecond;
    int _busy; readonly int[] _idle = new int[PartRules.ItemTypes];
    /// <summary>In den letzten fünf Sekunden im Schnitt so viel Prozent der Zeit gearbeitet. Reine Anzeige wie Lacks, steht nicht im Spielstand.</summary>
    public int BusyPercent { get; private set; }
    /// <summary>So oft ist ein angefangenes Stück gerissen, seit das Spiel läuft. Reine Anzeige.</summary>
    public int Lost { get; private set; }
    /// <summary>Teile, auf die es dabei am längsten gewartet hat. None, wenn alles rechtzeitig kam.</summary>
    public ItemType Lacks { get; private set; }

    void Note(World w)
    {
        if (Working) _busy++;
        else if (Power > 0 && !Full) foreach (var t in Missing()) { _idle[(int)t]++; break; }
        if (w.Tick % Watch != 0) return;
        int most = 0;
        for (int i = 1; i < _idle.Length; i++) if (_idle[i] > _idle[most]) most = i;
        Lacks = _idle[most] * 10 > Watch ? (ItemType)most : ItemType.None; // kurze Lücken zählen nicht
        BusyPercent = _busy * 100 / Watch;
        _busy = 0; Array.Clear(_idle);
    }

    public int StockOf(ItemType t) => Stock[(int)t];
    /// <summary>Teile, die für den nächsten Schritt fehlen. Leer, wenn alles da ist.</summary>
    public IEnumerable<ItemType> Missing()
    {
        for (int i = 0; i < Recipe.In.Length; i++) if (Stock[(int)Recipe.In[i].Item] < Recipe.Takes(i, Done)) yield return Recipe.In[i].Item;
    }

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (type == ItemType.Coke) type = ItemType.Coal; // brennt genauso
        if (from != Dir.Opposite() || Stock[(int)type] >= Spec.RoomFor(type)) return false;
        Stock[(int)type]++;
        return true;
    }

    bool Can(int recipe, int step)
    {
        var r = Spec.Recipes[recipe];
        for (int i = 0; i < r.In.Length; i++) if (Stock[(int)r.In[i].Item] < r.Takes(i, step)) return false;
        return true;
    }

    internal void Step(World w)
    {
        // Solange noch nichts drinsteckt, gilt das erste Rezept, für das alles da ist
        if (Done == 0) for (int i = 0; i < Spec.Recipes.Length; i++) if (Can(i, 0)) { if (Making != i) (Making, Progress) = (i, 0); break; }
        Working = Power > 0 && Power >= Spec.LeastPower && !Full && Can(Making, Done);
        Note(w);
        if (Power < Spec.LeastPower && Done > 0) { Done = Progress = 0; Lost++; } // das angefangene Stück ist hin
        if (Working)
        {
            var r = Recipe;
            Progress += Power;
            if (Progress >= r.StepTicks * 100)
            {
                Progress -= r.StepTicks * 100;
                for (int i = 0; i < r.In.Length; i++) { int n = r.Takes(i, Done); Stock[(int)r.In[i].Item] -= n; w.Used[(int)r.In[i].Item] += n; }
                if (++Done == r.Steps)
                {
                    Done = 0;
                    if (r.Builds is { } big) { Yard[Making]++; w.CountBuilt(big); Meter.Mark(w.Tick); }
                    else { Output += r.Count; w.Made[(int)r.Out] += r.Count; Meter.Mark(w.Tick); }
                }
            }
        }
        if (Output > 0 && Target != null && Target.TryInsert(w, Recipe.Out, Dir.Opposite(), 0, w.BeltSpeed)) Output--;
    }
}

public static class PartRules
{
    /// <summary>So lang sind Listen je Teil.</summary>
    public static readonly int ItemTypes = Enum.GetValues<ItemType>().Length;
    /// <summary>So viele kleine Windräder müssen fertig sein, dann gibt es die Fabriken für das große.</summary>
    public const int TurbinesToUnlock = 10;
}

public sealed partial class World
{
    readonly List<Works> _works = new();
    public IReadOnlyList<Works> Factories => _works;
    /// <summary>Alles, was je gefördert oder hergestellt wurde, und was davon in andere Teile ging. Kohle zählt nur bei Used, sie hat eigene Zähler.</summary>
    internal readonly long[] Made = new long[PartRules.ItemTypes], Used = new long[PartRules.ItemTypes];
    public long MadeOf(ItemType t) => t == ItemType.Coal ? CoalMined : Made[(int)t];
    public long UsedOf(ItemType t) => Used[(int)t];
    /// <summary>Fertig geworden, je Gebäudeart.</summary>
    readonly long[] _built = new long[Enum.GetValues<EntityKind>().Length];
    public long BuiltOf(EntityKind k) => _built[(int)k];
    internal void CountBuilt(EntityKind k) => _built[(int)k]++;

    /// <summary>Wird aus Teilen gebaut statt mit Geld: Man braucht ein fertiges Stück aus einer Halle.</summary>
    public static bool NeedsPiece(EntityKind k) => k is EntityKind.Turbine or EntityKind.Turbine2 or EntityKind.Battery or EntityKind.Module or EntityKind.CrystalModule or EntityKind.Mirror;
    /// <summary>Abgebaute Stücke, sie liegen in keinem Hof.</summary>
    readonly int[] _spare = new int[Enum.GetValues<EntityKind>().Length];

    /// <summary>So viele fertige Stücke gibt es: auf allen Höfen und zurückgenommene.</summary>
    public int PiecesOf(EntityKind k)
    {
        int n = _spare[(int)k];
        foreach (var w in _works) for (int i = 0; i < w.Yard.Length; i++) if (w.Spec.Recipes[i].Builds == k) n += w.Yard[i];
        return n;
    }
    internal void GivePieces(EntityKind k, int n) => _spare[(int)k] += n;

    /// <summary>Nimmt eins weg, zurückgenommene zuerst, dann vom vollsten Hof.</summary>
    bool TakePiece(EntityKind k)
    {
        if (_spare[(int)k] > 0) { _spare[(int)k]--; return true; }
        Works? best = null; int at = 0;
        foreach (var w in _works)
            for (int i = 0; i < w.Yard.Length; i++)
                if (w.Spec.Recipes[i].Builds == k && w.Yard[i] > 0 && (best == null || w.YardCount > best.YardCount)) (best, at) = (w, i);
        if (best == null) return false;
        best.Yard[at]--;
        return true;
    }

    /// <summary>Fertige Stücke pro Sekunde bei vollem Strom und vollem Nachschub.</summary>
    public static double MaxRateOf(Recipe r) => r.Count / r.Seconds;
    /// <summary>So viele kommen gerade heraus. Bis die ersten fertig sind, zählt der Strom.</summary>
    public double RateOf(Works m) => Math.Min(MaxRateOf(m.Recipe), m.Meter.PerSecond(Tick) * m.Recipe.Count ?? (m.Working ? MaxRateOf(m.Recipe) * m.Power / 100 : 0));
}
