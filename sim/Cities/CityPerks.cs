namespace Fabrik.Sim;

// Was eine größere Stadt außer Geld bringt. Je Stadttyp höchstens eine Sache, sie wächst mit jedem Level ab dem zweiten.
// Werte sind Vorschläge: Das Testlabor vergleicht andere, siehe World.Perks. Bisher hat nur die Rechenstadt einen Vorteil.

public enum CityPerk : byte { None, Labs }

/// <param name="LabsPercent">So viel schneller forschen alle Labore der Region je Level einer Rechenstadt</param>
/// <param name="Probes">So viele Proben ihrer Sorte gibt es dafür bei jedem Aufstieg sofort</param>
public sealed record CityPerkRules(int LabsPercent, int Probes)
{
    public static readonly CityPerkRules Standard = new(5, 5);
}

public sealed partial class City
{
    public CityPerk Perk => Type.Id == "rechenstadt" ? CityPerk.Labs : CityPerk.None;
    /// <summary>Proben vom letzten Aufstieg, für die Anzeige. Im Lager war vielleicht nicht für alle Platz.</summary>
    public int GotProbes { get; internal set; }
    /// <summary>Ein Aufstieg, für den es noch Proben gibt. Steht nie im Spielstand: Im selben Schritt sind sie verteilt.</summary>
    internal bool RoseNow;
}

public sealed partial class World
{
    /// <summary>In jeder gewöhnlichen Partie CityPerkRules.Standard. Abweichendes steht im Spielstand, damit das Testlabor dieselbe Lage mit anderen Werten zeigen kann.</summary>
    public CityPerkRules Perks { get; internal set; } = CityPerkRules.Standard;

    /// <summary>So viele Prozent bringt diese Stadt auf diesem Level, wenn sie hell ist.</summary>
    public int PerkPercent(City c, int level) => c.Perk == CityPerk.Labs ? Perks.LabsPercent * (level - 1) : 0;
    /// <summary>Was alle Rechenstädte den Laboren gerade bringen. Solange einer Licht fehlt, ruht ihr Teil.</summary>
    public int LabPerkPercent { get { int sum = 0; foreach (var c in _cities) if (c.Connected && c.Lit) sum += PerkPercent(c, c.Level); return sum; } }

    /// <summary>So viel machen Labore aus ihrem Strom, 10.000 = ohne Forschung und ohne Rechenstadt. Die Städte zählen zusammen, mit Messtechnik wird malgenommen: So stimmt „10 % schneller“ immer.</summary>
    public int LabRate => OwnLabPercent * (100 + LabPerkPercent);
    int OwnLabPercent => Knows(Tech.Instruments) ? ResearchRules.LabPercent : 100;
    /// <summary>Dasselbe, egal ob gerade irgendwo Licht fehlt. Damit rechnet, was eine Region an einem ganzen Tag höchstens schafft.</summary>
    internal int BestLabRate { get { int sum = 100; foreach (var c in _cities) if (c.Connected) sum += PerkPercent(c, c.Level); return OwnLabPercent * sum; } }

    /// <summary>So viele Proben gäbe es für den nächsten Aufstieg dieser Stadt. Mehr, als ins Lager passt, gibt es nicht.</summary>
    public int ProbesForLevel(City c)
    {
        var kind = ResearchTree.ProbeOf(c.Type);
        return !LabsFree || c.Perk == CityPerk.None ? 0 : Math.Clamp(ProbeRoom(kind) - ProbesOf(kind), 0, Perks.Probes);
    }

    /// <summary>Verteilt die Proben für Städte, die in diesem Schritt ein Level erreicht haben.</summary>
    void GiveLevelProbes()
    {
        foreach (var c in _cities)
        {
            if (!c.RoseNow) continue;
            c.RoseNow = false;
            var kind = ResearchTree.ProbeOf(c.Type);
            if ((c.GotProbes = ProbesForLevel(c)) > 0) AddProbes((int)kind, (long)c.GotProbes * ResearchRules.ProbeTicks, (long)ProbeRoom(kind) * ResearchRules.ProbeTicks);
        }
    }
}
