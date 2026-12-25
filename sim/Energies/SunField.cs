namespace Fabrik.Sim;

// Module und Wechselrichter. Ein Modul ist keine eigene Quelle: Alle, die Seite an Seite liegen, bilden eine Fläche, und die
// Wechselrichter an ihr teilen sich, was sie bringt. So rechnet das Netz auch mit tausend Modulen schnell.

/// <summary>Liegt dicht über dem Boden, man kann darüber laufen, und Kabel gehen darunter hindurch.</summary>
public sealed class SunModule(int x, int y, EntityKind kind) : Entity(kind, x, y, Dir.East)
{
    public int BaseKw => Kind == EntityKind.CrystalModule ? SunRules.CrystalKw : SunRules.ModuleKw;
    /// <summary>So viele Seiten schützt ein Nachbar vor Staub.</summary>
    public int Covered { get; internal set; }
    /// <summary>Ein Schornstein in der Nähe macht es grau.</summary>
    public bool Sooty { get; internal set; }
    /// <summary>So viel Prozent bleiben mit Staub, Ruß und Klima.</summary>
    public int YieldPercent { get; internal set; }
    public SunField Field { get; internal set; } = null!;
    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved) => false;
}

/// <summary>Zusammenhängende Module mit den Wechselrichtern daran.</summary>
public sealed class SunField
{
    public readonly List<SunModule> Modules = new();
    public readonly List<Inverter> Inverters = new();
    /// <summary>Alle Module zusammen am Mittag, ohne Upgrades. Mal hundert, damit der Ertrag nicht rundet.</summary>
    internal long BaseKw100;
}

/// <summary>Sammelt den Strom einer Fläche und gibt ihn auf allen vier Seiten ab, höchstens so viel, wie durch ein Kabel passt.</summary>
public sealed class Inverter : Source
{
    public Inverter(int x, int y) : base(EntityKind.Inverter, x, y, Dir.East) => FeedsLabs = true;
    internal override int Rank => 0;
    public override bool IsHub => true;
    internal override bool Charges => true;
    internal override bool MaySell => true;
    internal override int CalmKw => 0; // nachts kommt nichts
    /// <summary>Alle Flächen, die er berührt.</summary>
    public readonly List<SunField> Fields = new();
    /// <summary>Mehr geht nicht hindurch, mit Upgrades.</summary>
    public int MaxKw { get; internal set; }
    /// <summary>Sein Anteil am Mittag. Ist er größer als MaxKw, wird die Spitze gekappt, dafür läuft er länger voll.</summary>
    public int ModulesKw { get; internal set; }
    public int NoonKw => Math.Min(MaxKw, ModulesKw);
    internal int At(int arc) => (int)Math.Min(MaxKw, (long)ModulesKw * arc / SunRules.Full);
    internal override int DayKw(World w) => DayPlan.MeanSunKw(ModulesKw, MaxKw);
    internal override int ReserveKw => At(SunRules.Full) * SunRules.MeanPercent / 100 - LoadKw; // nur ohne Tagesrechnung von Bedeutung
}

public sealed partial class World
{
    readonly List<SunModule> _modules = new();
    readonly List<Inverter> _inverters = new();
    readonly List<SunField> _fields = new();
    public IReadOnlyList<SunModule> Modules => _modules;
    public IReadOnlyList<Inverter> Inverters => _inverters;
    public IReadOnlyList<SunField> SunFields => _fields;
    /// <summary>Etwas steht anders als vorher, was Flächen, Ruß oder Spiegel angeht.</summary>
    bool _sunDirty = true;

    /// <summary>Höhe der Sonne, SunRules.Full ist der Mittag.</summary>
    public int SunArc { get; private set; }
    /// <summary>So viel Prozent vom Licht kommen in diesem Klima an.</summary>
    public int SunPercent => BiomeId == Biomes.Desert.Id ? SunRules.DesertPercent : SunRules.ElsewherePercent;
    /// <summary>Was alle Module gerade liefern.</summary>
    public int SunKw => _inverters.Sum(i => i.LoadKw);
    /// <summary>Was sie gerade könnten.</summary>
    public int SunPossibleKw => _inverters.Sum(i => i.AvailableKw);

    public int InverterMaxKw => SunRules.InverterKw / 4 * (4 + LevelOf(Upgrade.PlantPower));
    /// <summary>Ein Modul am Mittag, ganz ohne Staub.</summary>
    public int ModuleKwOf(EntityKind k) => (k == EntityKind.CrystalModule ? SunRules.CrystalKw : SunRules.ModuleKw) / 4 * (4 + LevelOf(Upgrade.PlantPower)) * SunPercent / 100;

    static bool IsModule(EntityKind k) => k is EntityKind.Module or EntityKind.CrystalModule;
    /// <summary>Darunter ist Platz für Kabel.</summary>
    internal static bool OverCables(EntityKind k) => k is EntityKind.Belt or EntityKind.Mirror || IsModule(k);
    /// <summary>Hier kommt man zu Fuß darüber oder dazwischen hindurch.</summary>
    static bool CanWalkOver(EntityKind k) => OverCables(k) || k == EntityKind.Pole;

    /// <summary>Alles, was an den vier Seiten eines Gebäudes liegt, von Osten im Uhrzeigersinn. Größeres kommt mehrfach.</summary>
    internal IEnumerable<Entity> Around(int x, int y, int size)
    {
        for (int i = 0; i < size; i++) if (At(x + size, y + i) is { } e) yield return e;
        for (int i = size - 1; i >= 0; i--) if (At(x + i, y + size) is { } e) yield return e;
        for (int i = size - 1; i >= 0; i--) if (At(x - 1, y + i) is { } e) yield return e;
        for (int i = 0; i < size; i++) if (At(x + i, y - 1) is { } e) yield return e;
    }

    /// <summary>So viele Seiten einer Fläche von 3 mal 3 Feldern liegen hinter einem Modul oder Wechselrichter.</summary>
    int CoveredAt(int x, int y)
    {
        int n = 0;
        for (var d = Dir.East; d <= Dir.North; d++) if (At(x + 1 + 2 * d.Dx(), y + 1 + 2 * d.Dy()) is SunModule or Inverter) n++;
        return n;
    }

    /// <summary>Was Ruß macht.</summary>
    IEnumerable<Source> Chimneys() => _burners.Count == 0 ? _plants : _plants.Concat<Source>(_burners.Where(b => b.Kind == EntityKind.OilPlant));
    /// <summary>Steht ein Schornstein so nah, dass sich hier Ruß absetzt?</summary>
    public bool SootyAt(int x, int y, int size)
    {
        const int r = SunRules.SootReach;
        foreach (var p in Chimneys()) if (p.X < x + size + r && p.X + p.Size > x - r && p.Y < y + size + r && p.Y + p.Size > y - r) return true;
        return false;
    }

    int YieldOf(int covered, bool sooty) => (SunRules.AlonePercent + SunRules.SidePercent * covered) * (sooty ? 100 - SunRules.SootPercent : 100) / 100;
    /// <summary>Ertrag eines Moduls an dieser Stelle in Prozent, ohne Klima.</summary>
    public int ModuleYieldAt(int x, int y) => YieldOf(CoveredAt(x, y), SootyAt(x, y, 3));

    /// <summary>Nach jedem Umbau: Welche Module gehören zusammen, was bringen sie, und wer sammelt es ein? Dazu Spiegel, Türme und Speicher.</summary>
    void RebuildSun()
    {
        SunArc = SunRules.ArcAt(DayTick);
        if (_sunDirty)
        {
            _sunDirty = false;
            FindFields();
            AimMirrors();
        }
        RebuildStores();
        RebuildTowers();
    }

    void FindFields()
    {
        _fields.Clear();
        foreach (var i in _inverters) i.Fields.Clear();
        foreach (var m in _modules) m.Field = null!;
        var queue = new Queue<SunModule>();
        foreach (var first in _modules)
        {
            if (first.Field != null) continue;
            var field = new SunField();
            _fields.Add(field);
            first.Field = field; queue.Enqueue(first);
            while (queue.TryDequeue(out var m))
            {
                field.Modules.Add(m);
                (m.Covered, m.Sooty) = (CoveredAt(m.X, m.Y), SootyAt(m.X, m.Y, m.Size));
                m.YieldPercent = YieldOf(m.Covered, m.Sooty);
                field.BaseKw100 += (long)m.BaseKw * m.YieldPercent;
                foreach (var e in Around(m.X, m.Y, m.Size))
                    if (e is SunModule { Field: null } next) { next.Field = field; queue.Enqueue(next); }
                    else if (e is Inverter i && !field.Inverters.Contains(i)) { field.Inverters.Add(i); i.Fields.Add(field); }
            }
        }
    }

    /// <summary>Erst wenn feststeht, wer am Netz hängt: Ein Wechselrichter ohne Anschluss nimmt den anderen an derselben Fläche nichts weg.</summary>
    void ShareSun()
    {
        int quarters = 4 + LevelOf(Upgrade.PlantPower);
        foreach (var i in _inverters) (i.MaxKw, i.ModulesKw) = (InverterMaxKw, 0);
        foreach (var f in _fields)
        {
            if (f.Inverters.Count == 0) continue;
            long kw = f.BaseKw100 * quarters * SunPercent / 40_000;
            int users = f.Inverters.Count(i => i.HasUse), all = users > 0 ? users : f.Inverters.Count;
            foreach (var i in f.Inverters) if (users == 0 || i.HasUse) { i.ModulesKw += (int)(kw / all); kw -= kw / all; all--; }
        }
        foreach (var i in _inverters) i.AvailableKw = i.At(SunArc);
    }

    /// <summary>Alle paar Sekunden steht die Sonne ein Stück weiter. Hat sich dadurch etwas geändert?</summary>
    bool StepSun()
    {
        if (Tick % SunRules.Hold != 0 && SunArc >= 0) return false;
        SunArc = SunRules.ArcAt(DayTick);
        LookAhead();
        if (_inverters.Count + _mirrors.Count == 0) return false;
        foreach (var i in _inverters) i.AvailableKw = i.At(SunArc);
        return true; // auch nachts: Verträge richten sich danach, was noch in den Speichern ist
    }
}
