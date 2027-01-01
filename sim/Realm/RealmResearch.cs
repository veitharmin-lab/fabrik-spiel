namespace Fabrik.Sim;

// Forschung über der Region. Jede Ebene hat ihren eigenen Baum aus vier Zweigen mit je vier Stufen. Punkte kommen aus Instituten, Proben aus
// versorgten Orten. Was einmal erforscht ist, gilt auch auf allen Ebenen darüber. Eine Stufe ist eine Zeile in RealmTree.All, samt Wirkung.

/// <summary>Alle Stellschrauben der Forschung je Ebene.</summary>
public static class RealmResearchRules
{
    /// <summary>So viele MW braucht ein Forschungspunkt eine Minute lang. Auf den größeren Ebenen mal Scale.</summary>
    public const int MwPerPoint = 15;
    public static long EnergyPerPoint(Layer l) => MwPerPoint * 60L * Layers.Of(l).Scale;
    /// <summary>So viele Sekunden braucht ein versorgter Ort für eine Probe, wenn alle Kunden dir gehören.</summary>
    public const int ProbeSeconds = 60;
    /// <summary>Für so viele Stufen eines Zweigs passen Proben ins Lager.</summary>
    public const int StepsAhead = 2;
    /// <summary>Preis je Stufe. Die erste braucht keine Proben, sonst käme niemand hinein. Weiter oben sind die Institute von Anfang an größer.</summary>
    static readonly (int Points, int Probes)[] OnCountry = [(200, 0), (1_000, 15), (3_000, 40), (7_000, 90)], Above = [(600, 0), (1_800, 15), (4_500, 45), (10_000, 90)];
    public static (int Points, int Probes)[] Costs(Layer l) => l == Layer.Country ? OnCountry : Above;
    /// <summary>Wer in der Fabrik so viele Stufen einer Richtung kennt, zahlt auf dem Land für die ersten Stufen des passenden Zweigs weniger.</summary>
    public const int FactorySteps = 3, HeadStartSteps = 2, HeadStartPercent = 50;
}

/// <summary>Zweige im Baum, in der Reihenfolge der Proben: rot, grün, blau, weiß.</summary>
public enum RealmBranch : byte { Industry, Green, Tech, Net }

/// <summary>Die Nummern stehen in Befehlen, Neues nur hinten anhängen.</summary>
public enum RealmTech : byte
{
    // Land
    Gas = 0, FossilTwo = 1, SecondLife = 2, FossilThree = 3,
    Rivers = 4, GreenTwo = 5, GreenPower = 6, GreenThree = 7,
    Institutes = 8, Nuclear = 9, Restart = 10, NuclearThree = 11,
    HighVoltage = 12, StoreTwo = 13, LineThree = 14, StoreThree = 15,
    // Kontinent
    Oil = 16, Exhaust = 17, HotSteam = 18, DeepMining = 19,
    Coasts = 20, Kites = 21, Updrafts = 22, GreenGrid = 23,
    Lightning = 24, Exchange = 25, StrongCores = 26, Superconductor = 27,
    CheapLines = 28, SeaCables = 29, BigStores = 30, CheapBuild = 31,
    // Planet
    Ocean = 32, Prefab = 33, BoomTowns = 34, ThirdCopy = 35,
    Aurora = 36, GreenWorld = 37, HighWinds = 38, GreenPeak = 39,
    Space = 40, Fusion = 41, Shielding = 42, FastIgnition = 43,
    ThickLines = 44, StormProof = 45, HugeStores = 46, WorldGrid = 47,
}

/// <summary>Was man von einer Stufe sieht: die nächste ganz, die danach grau, die übernächste schwarz, weiter nichts. Ready heißt offen und bezahlbar.</summary>
public enum RealmTechState : byte { Hidden, Dark, Next, Open, Ready, Done }

/// <summary>Warum eine Stufe gerade nicht erforscht werden kann.</summary>
public enum ResearchLimit : byte { None, NoLayer, Done, EarlierFirst, Points, Probes }

/// <param name="Id">Steht im Spielstand, nie ändern</param>
/// <param name="Text">Was sie bringt, ein Satz für den Spieler</param>
/// <param name="Apply">Ihre Wirkung auf ein Brett. Läuft bei jedem Equip neu, nach der Tabelle von oben nach unten</param>
public sealed record RealmTechInfo(RealmTech Tech, Layer Layer, RealmBranch Branch, int Step, string Id, string Name, string Text, Action<Board>? Apply = null)
{
    // Beim Lesen übersetzt, siehe Texts.cs
    public string Name { get => T(field); init; } = Name;
    public string Text { get => T(field); init; } = Text;
    /// <summary>Diese Werke gibt es erst damit.</summary>
    public StationKind[] Frees { get; init; } = [];
    /// <summary>Werke dieser Gruppen dürfen damit bis zu dieser Stufe wachsen.</summary>
    public (StationGroup Group, int Level)[] Caps { get; init; } = [];
    /// <summary>Leitungen dürfen damit bis zu dieser Stufe wachsen, 0 = ändert nichts.</summary>
    public int LineCap { get; init; }
    public int Points => RealmResearchRules.Costs(Layer)[Step].Points;
    public int Probes => RealmResearchRules.Costs(Layer)[Step].Probes;
    public Probe Kind => RealmTree.ProbeOf(Branch);
}

public static class RealmTree
{
    /// <summary>Damit fängt das Land an. Weiter oben ist alles frei, was es darunter schon gab.</summary>
    public static readonly StationKind[] First = [StationKind.Hub, StationKind.Institute, StationKind.Coal, StationKind.Wind, StationKind.Solar, StationKind.Waste, StationKind.Battery, StationKind.Copy];

    const Layer L = Layer.Country, K = Layer.Continent, P = Layer.Planet;
    const RealmBranch Red = RealmBranch.Industry, Green = RealmBranch.Green, Blue = RealmBranch.Tech, White = RealmBranch.Net;
    static void More(Board b, StationGroup g, int percent) => b.PowerBonus[(int)g] += percent;
    static int Less(int value, int percent) => value * (100 - percent) / 100;

    public static readonly RealmTechInfo[] All = Check(
    [
        new(RealmTech.Gas, L, Red, 0, "gas", "Erdgas", "Gaskraftwerke und Bohrungen. Gas springt sofort an, wenn Strom fehlt.") { Frees = [StationKind.Gas, StationKind.GasWell] },
        new(RealmTech.FossilTwo, L, Red, 1, "kessel", "Größere Kessel", "Kohle und Gas lassen sich bis Stufe 2 ausbauen.") { Caps = [(StationGroup.Fossil, 2)] },
        new(RealmTech.SecondLife, L, Red, 2, "zweitesleben", "Zweites Leben", "Leere Kohlekraftwerke werden Wärmespeicher, leere Gasfelder speichern Wasserstoff.") { Frees = [StationKind.HeatStore, StationKind.Hydrogen] },
        new(RealmTech.FossilThree, L, Red, 3, "grosskraftwerk", "Großkraftwerke", "Kohle und Gas lassen sich bis Stufe 3 ausbauen.") { Caps = [(StationGroup.Fossil, 3)] },
        new(RealmTech.Rivers, L, Green, 0, "fluesse", "Flüsse und Quellen", "Staudämme am Fluss und Erdwärme aus der Tiefe.") { Frees = [StationKind.Hydro, StationKind.Geo] },
        new(RealmTech.GreenTwo, L, Green, 1, "rotoren", "Größere Rotoren", "Grüne Werke lassen sich bis Stufe 2 ausbauen.") { Caps = [(StationGroup.Green, 2)] },
        new(RealmTech.GreenPower, L, Green, 2, "feinschliff", "Feinschliff", "Grüne Werke leisten 15 % mehr.", b => More(b, StationGroup.Green, 15)),
        new(RealmTech.GreenThree, L, Green, 3, "parks", "Große Parks", "Grüne Werke lassen sich bis Stufe 3 ausbauen.") { Caps = [(StationGroup.Green, 3)] },
        new(RealmTech.Institutes, L, Blue, 0, "institute", "Bessere Institute", "Institute machen aus demselben Strom 50 % mehr Punkte und lassen sich bis Stufe 2 ausbauen.", b => b.StudyPercent += 50) { Caps = [(StationGroup.Net, 2)] },
        new(RealmTech.Nuclear, L, Blue, 1, "atom", "Atomkraft", "Atomkraftwerke. Sehr viel Strom, Tag und Nacht gleich.") { Frees = [StationKind.Nuclear] },
        new(RealmTech.Restart, L, Blue, 2, "neustart", "Schneller Neustart", "Abgeschaltete Atomkraftwerke ruhen nur halb so lange. Atomkraft geht bis Stufe 2, Institute bis Stufe 3.", b => b.NuclearRest /= 2) { Caps = [(StationGroup.Tech, 2), (StationGroup.Net, 3)] },
        new(RealmTech.NuclearThree, L, Blue, 3, "reaktoren", "Große Reaktoren", "Atomkraftwerke lassen sich bis Stufe 3 ausbauen.") { Caps = [(StationGroup.Tech, 3)] },
        new(RealmTech.HighVoltage, L, White, 0, "hochspannung", "Hochspannung", "Pumpspeicher am Hang. Leitungen lassen sich bis Stufe 2 ausbauen.") { Frees = [StationKind.Pumped], LineCap = 2 },
        new(RealmTech.StoreTwo, L, White, 1, "speicher", "Größere Speicher", "Speicher lassen sich bis Stufe 2 ausbauen.") { Caps = [(StationGroup.Storage, 2)] },
        new(RealmTech.LineThree, L, White, 2, "hoechstspannung", "Höchstspannung", "Leitungen lassen sich bis Stufe 3 ausbauen und verlieren 25 % weniger.", b => b.LossPercent = Less(b.LossPercent, 25)) { LineCap = 3 },
        new(RealmTech.StoreThree, L, White, 3, "landesnetz", "Landesnetz", "Speicher lassen sich bis Stufe 3 ausbauen. Bauen kostet 10 % weniger.", b => b.CostPercent = Less(b.CostPercent, 10)) { Caps = [(StationGroup.Storage, 3)] },

        new(RealmTech.Oil, K, Red, 0, "oel", "Öl", "Ölkraftwerke an der Küste und Ölförderung.") { Frees = [StationKind.Oil, StationKind.OilRig] },
        new(RealmTech.Exhaust, K, Red, 1, "abgas", "Abgasleitung", "Algen wachsen an Schornsteinen dreimal statt doppelt so gut. Ein Viertel vom Strom aus Kohle, Öl und Gas zählt als sauber.", b => { b.AlgaeExtra = 200; b.FossilClean = 25; }),
        new(RealmTech.HotSteam, K, Red, 2, "heissdampf", "Heißdampf", "Kohle, Öl und Gas leisten 20 % mehr.", b => More(b, StationGroup.Fossil, 20)),
        new(RealmTech.DeepMining, K, Red, 3, "tiefbau", "Tiefbau", "Kohle, Öl und Gas halten doppelt so lange, und ihre Werke leisten noch einmal 15 % mehr.", b => { b.FieldUse = 50; More(b, StationGroup.Fossil, 15); }),
        new(RealmTech.Coasts, K, Green, 0, "kuesten", "Küsten", "Gezeitenwerke und Algenfarmen.") { Frees = [StationKind.Tide, StationKind.Algae] },
        new(RealmTech.Kites, K, Green, 1, "drachen", "Höhendrachen", "Drachen, die im Starkwind weit oben fliegen.") { Frees = [StationKind.Kite] },
        new(RealmTech.Updrafts, K, Green, 2, "aufwind", "Aufwindturm", "Türme, die auch nachts Strom aus der Sonne machen.") { Frees = [StationKind.Updraft] },
        new(RealmTech.GreenGrid, K, Green, 3, "gruenerkontinent", "Grüner Kontinent", "Grüne Werke leisten 20 % mehr.", b => More(b, StationGroup.Green, 20)),
        new(RealmTech.Lightning, K, Blue, 0, "blitz", "Blitzfänger", "Strom aus Gewittern, wenn die Sonne fehlt.") { Frees = [StationKind.Lightning] },
        new(RealmTech.Exchange, K, Blue, 1, "austausch", "Austausch", "Institute und Orte bringen 50 % mehr Punkte und Proben.", b => { b.StudyPercent += 50; b.ProbePercent += 50; }),
        new(RealmTech.StrongCores, K, Blue, 2, "kerne", "Starke Kerne", "Atomkraft und andere Technik leisten 20 % mehr.", b => More(b, StationGroup.Tech, 20)),
        new(RealmTech.Superconductor, K, Blue, 3, "supraleiter", "Supraleiter", "Leitungen verlieren 50 % weniger.", b => b.LossPercent = Less(b.LossPercent, 50)),
        new(RealmTech.CheapLines, K, White, 0, "trassen", "Gerade Trassen", "Leitungen kosten 25 % weniger.", b => b.LineCostPercent = Less(b.LineCostPercent, 25)),
        new(RealmTech.SeaCables, K, White, 1, "seekabel", "Seekabel", "Über Wasser kosten Leitungen kaum mehr als an Land.", b => b.SeaPercent = 130),
        new(RealmTech.BigStores, K, White, 2, "speicherseen", "Tiefe Speicher", "Speicher fassen 40 % mehr.", b => b.StorePercent += 40),
        new(RealmTech.CheapBuild, K, White, 3, "baukasten", "Baukasten", "Bauen kostet 12 % weniger.", b => b.CostPercent = Less(b.CostPercent, 12)),

        new(RealmTech.Ocean, P, Red, 0, "meereswaerme", "Meereswärme", "Kraftwerke in warmen Meeren. Tag und Nacht gleich.") { Frees = [StationKind.Ocean] },
        new(RealmTech.Prefab, P, Red, 1, "fertigteile", "Fertigteile", "Bauen kostet 12 % weniger.", b => b.CostPercent = Less(b.CostPercent, 12)),
        new(RealmTech.BoomTowns, P, Red, 2, "aufschwung", "Aufschwung", "Orte wachsen 25 % schneller.", b => b.GrowthPercent += 25),
        new(RealmTech.ThirdCopy, P, Red, 3, "bauplan3", "Ganze Städte", "Baupläne haben eine dritte Stufe.", b => b.CopyLevels = 3),
        new(RealmTech.Aurora, P, Green, 0, "polarlicht", "Polarlicht", "Netze im Eis. Im Sonnensturm werden sie richtig stark.") { Frees = [StationKind.Aurora] },
        new(RealmTech.GreenWorld, P, Green, 1, "gruenewelt", "Grüne Welt", "Grüne Werke leisten 15 % mehr.", b => More(b, StationGroup.Green, 15)),
        new(RealmTech.HighWinds, P, Green, 2, "hoehenwind", "Hoch hinaus", "Höhendrachen und Aufwindtürme leisten 40 % mehr.", b => { b.KindBonus[(int)StationKind.Kite] += 40; b.KindBonus[(int)StationKind.Updraft] += 40; }),
        new(RealmTech.GreenPeak, P, Green, 3, "gruenerplanet", "Grüner Planet", "Grüne Werke leisten noch einmal 25 % mehr.", b => More(b, StationGroup.Green, 25)),
        new(RealmTech.Space, P, Blue, 0, "weltraum", "Weltraum", "Weltraumbahnhof und Empfang. Satelliten kennen keine Nacht.") { Frees = [StationKind.SpacePort, StationKind.Receiver] },
        new(RealmTech.Fusion, P, Blue, 1, "fusion", "Fusion", "Fusionskraftwerke. Das Zünden braucht sehr viel Strom, danach brennen sie fast endlos.") { Frees = [StationKind.Fusion] },
        new(RealmTech.Shielding, P, Blue, 2, "abschirmung", "Abschirmung", "Satelliten liefern auch im Sonnensturm. Technik leistet 15 % mehr.", b => { b.StormSky = 0; More(b, StationGroup.Tech, 15); }),
        new(RealmTech.FastIgnition, P, Blue, 3, "zuendung", "Schnelle Zündung", "Fusion zündet doppelt so schnell und braucht dafür nur halb so viel Strom. Technik leistet 10 % mehr.", b => { b.IgniteSpeed = 2; b.IgnitePercent = 20; More(b, StationGroup.Tech, 10); }),
        new(RealmTech.ThickLines, P, White, 0, "dickekabel", "Dicke Kabel", "Leitungen verlieren 30 % weniger.", b => b.LossPercent = Less(b.LossPercent, 30)),
        new(RealmTech.StormProof, P, White, 1, "sturmfest", "Sturmfeste Leitungen", "Der Sonnensturm schadet langen Leitungen nicht mehr.", b => b.StormLines = 0),
        new(RealmTech.HugeStores, P, White, 2, "riesenspeicher", "Riesige Speicher", "Speicher fassen 80 % mehr.", b => b.StorePercent += 80),
        new(RealmTech.WorldGrid, P, White, 3, "weltnetz", "Weltnetz", "Leitungen tragen 50 % mehr, und Bauen kostet 10 % weniger.", b => { b.LinePercent += 50; b.CostPercent = Less(b.CostPercent, 10); }),
    ]);

    static RealmTechInfo[] Check(RealmTechInfo[] all)
    {
        for (int i = 0; i < all.Length; i++) if ((int)all[i].Tech != i) throw new InvalidOperationException($"{all[i].Id} steht an der falschen Stelle");
        return all;
    }

    public static RealmTechInfo Of(RealmTech t) => All[(int)t];
    public static IEnumerable<RealmTechInfo> In(Layer l) => All.Where(t => t.Layer == l);
    /// <summary>Ein Zweig in der Reihenfolge, in der man ihn erforscht.</summary>
    public static IReadOnlyList<RealmTechInfo> In(Layer l, RealmBranch b) => Rows[(int)l * 4 + (int)b];
    static readonly RealmTechInfo[][] Rows = Enumerable.Range(0, Layers.All.Count * 4).Select(i => All.Where(t => (int)t.Layer * 4 + (int)t.Branch == i).OrderBy(t => t.Step).ToArray()).ToArray();

    static readonly TextList BranchNames = ["Industrie", "Grün", "Technik", "Netz"];
    public static string Name(this RealmBranch b) => BranchNames[(int)b];
    public static Probe ProbeOf(RealmBranch b) => (Probe)b;
    /// <summary>Welche Proben ein Ort liefert.</summary>
    public static Probe ProbeOf(PlaceType t) => t == PlaceTypes.Industry ? Probe.Red : t == PlaceTypes.Holiday ? Probe.Green : t == PlaceTypes.Computing ? Probe.Blue : Probe.White;

    // ---- Wofür braucht man was ----

    /// <summary>Diese Forschung braucht ein Werk auf dieser Ebene, null = keine.</summary>
    public static RealmTech? NeededFor(Layer l, StationKind k) => Array.Find(All, t => t.Layer == l && t.Frees.Contains(k))?.Tech;
    /// <summary>Diese Forschung braucht eine Ausbaustufe, null = keine.</summary>
    public static RealmTech? NeededFor(Layer l, StationGroup g, int level) => level < 2 ? null : Array.Find(All, t => t.Layer == l && t.Caps.Any(c => c.Group == g && c.Level >= level))?.Tech;
    /// <summary>Dasselbe für Stromleitungen.</summary>
    public static RealmTech? NeededForLine(Layer l, int level) => level < 2 ? null : Array.Find(All, t => t.Layer == l && t.LineCap >= level)?.Tech;
}

/// <summary>Was auf den Ebenen erforscht ist, dazu Punkte und Proben je Ebene.</summary>
public sealed partial class RealmResearch
{
    static readonly int Probes = Enum.GetValues<Probe>().Length;
    readonly Realm _realm;
    readonly bool[] _known = new bool[RealmTree.All.Length];
    readonly Account[] _of = Layers.All.Select(_ => new Account()).ToArray();
    internal RealmResearch(Realm realm) => _realm = realm;

    sealed class Account
    {
        public long Studied, Spent;                  // Strom in den Instituten, in MW mal Sekunde
        public readonly long[] Probe = new long[Probes]; // in Tausendsteln von Sekunden
        public LabMode Mode;
    }

    // ---- Was man weiß ----

    public bool Knows(RealmTech t) => _known[(int)t];

    public RealmTechState StateOf(RealmTech tech)
    {
        var t = RealmTree.Of(tech);
        if (Knows(tech)) return RealmTechState.Done;
        if (_realm[t.Layer] == null) return RealmTechState.Hidden;
        return Missing(t) switch { 0 => WhyNot(tech) == ResearchLimit.None ? RealmTechState.Ready : RealmTechState.Open, 1 => RealmTechState.Next, 2 => RealmTechState.Dark, _ => RealmTechState.Hidden };
    }
    /// <summary>So viele Stufen fehlen in diesem Zweig noch davor.</summary>
    int Missing(RealmTechInfo t) { int n = 0; foreach (var o in RealmTree.In(t.Layer, t.Branch)) if (o.Step < t.Step && !Knows(o.Tech)) n++; return n; }

    /// <summary>Was gerade dagegen spricht. Punkte gehen vor, danach fehlen nur noch Proben.</summary>
    public ResearchLimit WhyNot(RealmTech tech)
    {
        var t = RealmTree.Of(tech);
        if (Knows(tech)) return ResearchLimit.Done;
        if (_realm[t.Layer] == null) return ResearchLimit.NoLayer;
        if (Missing(t) > 0) return ResearchLimit.EarlierFirst;
        var (points, probes) = Cost(tech);
        return Points(t.Layer) < points ? ResearchLimit.Points : ProbesOf(t.Layer, t.Kind) < probes ? ResearchLimit.Probes : ResearchLimit.None;
    }

    /// <summary>Preis in Punkten und Proben, mit dem Vorsprung aus der Fabrik.</summary>
    public (int Points, int Probes) Cost(RealmTech tech)
    {
        var t = RealmTree.Of(tech);
        bool less = t.Layer == Layer.Country && t.Step < RealmResearchRules.HeadStartSteps && HasHeadStart(t.Branch);
        return (less ? t.Points * RealmResearchRules.HeadStartPercent / 100 : t.Points, t.Probes);
    }
    /// <summary>Die Fabrik hat die passende Richtung weit erforscht: Kohle für Industrie, Wind für Grün, Technik für Technik, Bots für das Netz.</summary>
    public bool HasHeadStart(RealmBranch b) => ResearchTree.All.Count(t => t.Branch != Branch.Sight && (int)ResearchTree.ProbeOf(t.Branch) == (int)b && _realm.World.Knows(t.Tech)) >= RealmResearchRules.FactorySteps;

    /// <summary>Gibt es auf dieser Ebene noch etwas, wofür man Punkte braucht?</summary>
    public bool Left(Layer l) { foreach (var t in RealmTree.All) if (t.Layer == l && !Knows(t.Tech)) return true; return false; }

    // ---- Punkte und Proben ----

    /// <summary>Ganze Forschungspunkte auf dem Konto dieser Ebene.</summary>
    public long Points(Layer l) => _of[(int)l].Studied / RealmResearchRules.EnergyPerPoint(l);
    /// <summary>Alles, was hier je erforscht wurde, in Punkten.</summary>
    public long PointsMade(Layer l) => (_of[(int)l].Studied + _of[(int)l].Spent) / RealmResearchRules.EnergyPerPoint(l);
    public double PointsPerMinute(Layer l) => _realm[l] is not { } b ? 0 : b.Stations.Where(s => s.Kind == StationKind.Institute).Sum(s => (long)s.Taken) * 0.6 * b.StudyPercent / RealmResearchRules.EnergyPerPoint(l);
    /// <summary>Forschungspunkte pro Minute aus einem Institut, wenn es genug Strom bekommt.</summary>
    public double PointsOf(Board b, int level) => b.PeakMw(StationKind.Institute, level) * 0.6 * b.StudyPercent / RealmResearchRules.EnergyPerPoint(b.Spec.Layer);

    const long ProbeSize = RealmResearchRules.ProbeSeconds * 1000L;
    public int ProbesOf(Layer l, Probe p) => (int)(_of[(int)l].Probe[(int)p] / ProbeSize);
    public double ProbesPerMinute(Layer l, Probe p) => _realm[l] is not { } b ? 0 : b.Places.Where(o => RealmTree.ProbeOf(o.Type) == p).Sum(o => ProbeSpeed(b, o)) * 60.0 / ProbeSize;
    /// <summary>So schnell liefert ein Ort Proben, 1000 = alle Kunden gehören dir und haben Strom.</summary>
    public static int ProbeSpeed(Board b, Place p)
    {
        bool lit = p.Own ? p.Built && !p.IsHome : p.Connected && p.FullyLit && p.BoughtMw == 0;
        return lit ? (1000 - p.RivalPermille) * b.ProbePercent / 100 : 0;
    }
    /// <summary>So viele passen höchstens ins Lager: genug für die nächsten Stufen.</summary>
    public int ProbeRoom(Layer l, Probe p)
    {
        int room = 0, ahead = 0;
        foreach (var t in RealmTree.In(l, (RealmBranch)p)) if (!Knows(t.Tech) && ahead++ < RealmResearchRules.StepsAhead) room += t.Probes;
        return room;
    }

    /// <summary>Welchen Strom die Institute dieser Ebene bekommen.</summary>
    public LabMode ModeOf(Layer l) => _of[(int)l].Mode;

    /// <summary>Einmal je Sekunde nach dem Brett: abholen, was Institute und Orte gebracht haben.</summary>
    internal void Step(Board b)
    {
        var a = _of[(int)b.Spec.Layer];
        a.Studied += b.Study * b.StudyPercent / 100; b.Study = 0;
        foreach (var p in b.Places)
        {
            int speed = ProbeSpeed(b, p), i = (int)RealmTree.ProbeOf(p.Type);
            if (speed > 0) a.Probe[i] = Math.Max(a.Probe[i], Math.Min(a.Probe[i] + speed, ProbeRoom(b.Spec.Layer, (Probe)i) * ProbeSize));
        }
    }

    // ---- Befehle ----

    internal bool Research(Layer l, int tech)
    {
        if (tech < 0 || tech >= _known.Length || RealmTree.All[tech].Layer != l || WhyNot((RealmTech)tech) != ResearchLimit.None) return false;
        var (points, probes) = Cost((RealmTech)tech);
        var a = _of[(int)l];
        long energy = points * RealmResearchRules.EnergyPerPoint(l);
        a.Studied -= energy; a.Spent += energy; a.Probe[(int)RealmTree.All[tech].Kind] -= probes * ProbeSize;
        Learn((RealmTech)tech);
        return true;
    }
    internal void Learn(RealmTech t) { _known[(int)t] = true; _realm.Refit(); }

    internal bool SetMode(Layer l, int mode)
    {
        if (mode < 0 || mode > (int)LabMode.Off) return false;
        _of[(int)l].Mode = (LabMode)mode;
        _realm.Refit();
        return true;
    }
    internal void Give(Layer l, long points, int probes) { _of[(int)l].Studied += points * RealmResearchRules.EnergyPerPoint(l); for (int i = 0; i < Probes; i++) _of[(int)l].Probe[i] += probes * ProbeSize; }

    // ---- Wirkung ----

    /// <summary>Für Prüfungen am Rechenkern: Alles ist offen, nichts verbessert.</summary>
    internal bool Off;

    /// <summary>Setzt am Brett alles neu, was die Forschung freigibt und verbessert.</summary>
    internal void Equip(Board b)
    {
        var l = b.Spec.Layer;
        b.Reset(l == Layer.Country && !Off ? 1 : LineRules.Levels);
        b.Labs = Left(l) ? ModeOf(l) : LabMode.Off;
        if (Off) return;
        b.Unlocked = [.. l == Layer.Country ? RealmTree.First : Stations.All.Where(s => s.On.Any(o => o < l)).Select(s => s.Kind)];
        foreach (var t in RealmTree.All)
        {
            if (!Knows(t.Tech) || t.Layer > l) continue;
            foreach (var k in t.Frees) b.Unlocked.Add(k);
            foreach (var (group, level) in t.Caps) b.RaiseCap(group, level);
            b.LineCap = Math.Max(b.LineCap, t.LineCap);
            t.Apply?.Invoke(b);
        }
    }

    // ---- Spielstand ----

    /// <param name="Known">Ids der erforschten Stufen</param>
    internal sealed record Data(string[] Known, LayerData[] Layers);
    internal sealed record LayerData(long Studied, long Spent, long[] Probes, LabMode Mode);

    internal Data Save() => new(RealmTree.All.Where(t => Knows(t.Tech)).Select(t => t.Id).ToArray(), _of.Select(a => new LayerData(a.Studied, a.Spent, (long[])a.Probe.Clone(), a.Mode)).ToArray());

    internal void Load(Data? d)
    {
        if (d == null) { Adopt(); return; }
        foreach (var t in RealmTree.All) _known[(int)t.Tech] = d.Known.Contains(t.Id);
        for (int i = 0; i < Math.Min(_of.Length, d.Layers.Length); i++)
        {
            var (a, q) = (_of[i], d.Layers[i]);
            (a.Studied, a.Spent, a.Mode) = (q.Studied, q.Spent, q.Mode);
            for (int p = 0; p < Math.Min(Probes, q.Probes.Length); p++) a.Probe[p] = q.Probes[p];
        }
    }

    /// <summary>Spielstand aus der Zeit vor der Forschung: Die ersten Stufen und alles, was schon steht, gelten als erforscht.</summary>
    void Adopt()
    {
        void Up(RealmTech? tech) { if (tech is { } t) foreach (var o in RealmTree.In(RealmTree.Of(t).Layer, RealmTree.Of(t).Branch)) if (o.Step <= RealmTree.Of(t).Step) _known[(int)o.Tech] = true; }
        foreach (var b in _realm.Boards)
        {
            var l = b.Spec.Layer;
            foreach (var t in RealmTree.In(l)) if (t.Step == 0) Up(t.Tech);
            foreach (var s in b.Stations) { Up(RealmTree.NeededFor(l, s.Kind)); Up(RealmTree.NeededFor(l, s.Spec.Group, s.Level)); }
            foreach (var line in b.Lines) Up(RealmTree.NeededForLine(l, line.Level));
        }
    }
}

// ---- Anschluss an Ebenen und Brett ----

public sealed partial class Realm
{
    public RealmResearch Research => _research ??= new RealmResearch(this);
    RealmResearch? _research;
}

public sealed partial class Board
{
    // Diese Werte setzt RealmResearch.Equip. Ohne Forschung (Tests) ist alles offen und nichts verbessert.
    readonly int[] _caps = Enumerable.Repeat(LineRules.Levels, Enum.GetValues<StationGroup>().Length).ToArray();
    /// <summary>Bis zu dieser Stufe dürfen Werke einer Gruppe wachsen. Institute gehören zum Netz.</summary>
    public int LevelCap(StationGroup g) => _caps[(int)g];
    /// <summary>Dasselbe für ein bestimmtes Werk, manche haben von sich aus weniger Stufen.</summary>
    public int LevelCap(StationKind k) => Math.Min(k.Spec().Levels, LevelCap(k.Spec().Group));
    /// <summary>Bis zu dieser Stufe dürfen Stromleitungen wachsen.</summary>
    public int LineCap { get; internal set; } = LineRules.Levels;
    /// <summary>Mehr Leistung in Prozent für einzelne Werke, zusätzlich zur Gruppe.</summary>
    public readonly int[] KindBonus = new int[Enum.GetValues<StationKind>().Length];
    /// <summary>Leitungen billiger, und was ein Feld über Wasser im Vergleich zu Land kostet, in Prozent.</summary>
    public int LineCostPercent = 100, SeaPercent = LineRules.SeaPercent;
    /// <summary>Mehr Punkte aus demselben Strom, mehr Proben aus den Orten.</summary>
    public int StudyPercent = 100, ProbePercent = 100;
    /// <summary>Welchen Strom die Institute bekommen.</summary>
    public LabMode Labs { get; internal set; }
    /// <summary>So viele Baupläne passen in einen Ort.</summary>
    public int CopyLevels { get; internal set; } = 2;
    internal const int FullRest = 240;
    internal int AlgaeExtra = 100, FossilClean, FieldUse = 100, NuclearRest = FullRest, IgniteSpeed = 1, IgnitePercent = 40, StormSky = 90, StormLines = 45;

    /// <summary>Alles wie ohne Forschung, die Ausbaustufen bis cap.</summary>
    internal void Reset(int cap)
    {
        Array.Fill(_caps, cap); LineCap = cap;
        Array.Clear(PowerBonus); Array.Clear(KindBonus);
        CostPercent = LossPercent = LinePercent = StorePercent = GrowthPercent = LineCostPercent = StudyPercent = ProbePercent = AlgaeExtra = FieldUse = 100;
        (SeaPercent, CopyLevels, FossilClean, NuclearRest, IgniteSpeed, IgnitePercent, StormSky, StormLines) = (LineRules.SeaPercent, 2, 0, FullRest, 1, 40, 90, 45);
    }
    internal void RaiseCap(StationGroup g, int level) => _caps[(int)g] = Math.Max(_caps[(int)g], level);
}
