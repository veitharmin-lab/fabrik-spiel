using System.Text.RegularExpressions;
using Fabrik.Sim;
using Fabrik.Testlabor;

/// <summary>Hält jede Vertragsvorlage des Testlabors noch, was ihre Frage verspricht? Gebaut werden sie in DealScenes.</summary>
static class DealSceneTests
{
    const int Second = World.TicksPerSecond, Minute = 60 * Second;
    static readonly string[] Ids = ["frei", "gebunden", "bruch", "bonus", "angebot", "lieferung", "ausfall"];

    public static void Run(Checker check, LabCatalog lab)
    {
        World Load(string id) { var w = SaveGame.Read(lab.Prepare(lab.Find(id)!, out _)); w.Step(); return w; } // ein Angebot gibt es erst einen Schritt nach dem Laden

        var wrong = new List<string>();
        foreach (string id in Ids)
        {
            var t = Town(Load(id)); var (de, en) = lab.Find(id)!.Frage; int mw = (t.Contract?.Kw ?? t.Offer?.Kw ?? 0) / 1000;
            if (Regex.Matches(de + " " + en, @"(\d+) MW").Any(m => m.Groups[1].Value != mw.ToString())) wrong.Add($"{id}: nicht {mw} MW");
            if (Regex.Matches(de, @"\w+stadt\b").Any(m => m.Value != t.Type.Name)) wrong.Add($"{id}: es ist eine {t.Type.Name}");
        }
        check("Leistung und Stadt in den Vertragsfragen stimmen", wrong.Count == 0, string.Join(", ", wrong));

        // A bis C: derselbe Augenblick, nur Unterschrift und ein Stück Kabel sind anders
        World a = Load("frei"), b = Load("gebunden"), c = Load("bruch"), d = Load("bonus"); World[] all = [a, b, c, d];
        var gap = b.Cables.Where(k => c.CableAt(k.X, k.Y) == null).ToList(); int Parts(World w) => w.Cables.Count + w.Belts.Count + w.Miners.Count + w.Plants.Count + w.Poles.Count + w.WaterPumps.Count;
        check("A, B und C beginnen im selben Augenblick, C fehlt nur ein Stück Kabel", a.Tick == b.Tick && b.Tick == c.Tick && Parts(a) == Parts(b) && Parts(b) == Parts(c) + 1 && gap.Count == 1, $"{Parts(a)}, {Parts(b)} und {Parts(c)} Teile");
        if (gap.Count != 1) return;
        check("  und das neben der Figur", Near(c, gap[0].X, gap[0].Y, 5, 5), $"Figur {c.Player.X:0} {c.Player.Y:0}, Lücke {gap[0].X} {gap[0].Y}");
        bool start = Deal(a) == DealStand.Ready; long bonus = d.ContractBonus; Go(d, 15); bool early = d.ContractBonus > bonus;
        foreach (var w in all) Go(w, w == d ? 45 : 60);
        check("  eine Minute lang: A unterschreibbar, B liefert, C fällt aus", start && Deal(a) == DealStand.Ready && Deal(b) == DealStand.Runs && b.Fines == 0 && Deal(c) == DealStand.Fails && c.Fines > 0, $"{Deal(a)}, {Deal(b)}, {Deal(c)}");
        check("  der Tagesbonus kommt in D beim Zusehen", !early && d.ContractBonus > bonus, $"{d.ContractBonus - bonus} $");
        check("  danach liegen die vier deutlich auseinander", c.Money + 200 < a.Money && a.Money + 200 < b.Money && b.Money + 200 < d.Money, string.Join(", ", all.Select(w => $"{w.Money} $")));
        int back = c.TryPlace(EntityKind.Cable, gap[0].X, gap[0].Y, Dir.East) ? Until(c) : -1;
        check("  mit dem Kabel läuft C gleich wieder", back is >= 0 and <= 10, $"nach {back} s");
        check("  A, B und D bleiben zwanzig Minuten hell", Bright(a, 19 * 60) && Bright(b, 19 * 60) && Bright(d, 19 * 60) && b.Fines + d.Fines == 0, "");

        // Angebot: Wer unterschreibt, hat mehr Geld und die kleinere Stadt. Dunkel wird es so und so nicht
        World no = Load("angebot"), yes = Load("angebot"); int cranes = Town(no).ActiveSites, size = Town(no).DayKw; bool signed = yes.TrySign(DealScenes.Town); Go(yes, 5); int idle = Town(yes).ActiveSites;
        bool lasts = Bright(no, 180) && Deal(no) == DealStand.Ready; int grown = Town(no).DayKw, busy = Town(no).ActiveSites; bool lit = Bright(no, 420) & Bright(yes, 595);
        check("Angebot prüfen: lässt sich drei Minuten lang unterschreiben, und der Strom reicht nicht für beides", signed && lasts && lit && yes.Money > no.Money + 1_000 && Town(no).DayKw - size > 2 * (Town(yes).DayKw - size),
            $"nach zehn Minuten mit Vertrag {yes.Money} $ und {Town(yes).DayKw / 1000} MW Stadt, ohne {no.Money} $ und {Town(no).DayKw / 1000} MW");
        check("  nach der Unterschrift stehen gleich alle Kräne, ohne sie baut die Stadt sichtbar weiter", cranes == CityRules.MaxSites && idle == 0 && busy > 0 && grown > size * 21L / 20, $"{cranes} Kräne, mit Vertrag {idle}, ohne nach drei Minuten {busy} und {(grown - size) / 1000} MW mehr");

        var l = Load("lieferung"); long age = l.Tick - Town(l).Contract!.SignedAt;
        check("Laufender Vertrag: über einen Tag alt, mit Bonus und ohne Strafe", age > World.DayTicks && l.ContractBonus > 0 && l.Fines == 0 && Bright(l, 300) && Deal(l) == DealStand.Runs, $"{age / Minute} min");

        // Vertragsstrafe: Alle Kabel liegen, dem Kraftwerk fehlt die Kohle, weil das Band kurz davor aufhört
        var f = Load("ausfall"); var cold = f.Plants.Where(p => p.Coal == 0).ToList(); var holes = new List<(int X, int Y)>(); var way = cold.Count == 1 ? cold[0].Dir : Dir.East;
        if (cold.Count == 1) for (int x = way == Dir.East ? cold[0].X - 1 : cold[0].X + cold[0].Size, y = cold[0].Y + 1; holes.Count < 5 && f.At(x, y) == null; x -= way.Dx()) holes.Add((x, y));
        check("Vertragsstrafe: Die Kabel liegen, aber vor einem Kraftwerk fehlt Band, und die Figur sieht es", Deal(f) == DealStand.Fails && f.Fines > 0 && f.Plants.All(p => p.ReachesCity) && holes.Count is > 0 and < 5 && holes.All(h => Near(f, h.X, h.Y, 14, 8)), $"{cold.Count} ohne Kohle, {holes.Count} Felder Lücke");
        check("  sonst fehlt nichts: Minen und Pumpen haben Strom, und kein Mast verdeckt die Lücke", f.FactoryKw == f.FactoryNeedKw && f.Poles.All(p => p.Live) && !f.Poles.Any(p => holes.Any(h => Math.Abs(p.X - h.X) < 2 && p.Y - h.Y is 1 or 2)), $"{f.FactoryKw} von {f.FactoryNeedKw} kW");
        long paid = f.Money; int again = holes.All(h => f.TryPlace(EntityKind.Belt, h.X, h.Y, way)) ? Until(f) : -1;
        check("  mit dem Band läuft die Lieferung gleich wieder, und das bleibt so", again is >= 0 and <= 15 && Bright(f, 300) && Deal(f) == DealStand.Runs, $"nach {again} s, von {paid} $");
    }

    static City Town(World w) => w.Cities[DealScenes.Town];
    static DealStand Deal(World w) => w.StandOf(Town(w));
    static void Go(World w, int seconds) { for (int i = 0; i < seconds * Second; i++) w.Step(); }
    static bool Near(World w, int x, int y, int wide, int high) => Math.Abs(x - w.Player.X) < wide && Math.Abs(y - w.Player.Y) < high;
    /// <summary>So lange ist keine angeschlossene Stadt dunkel, und kein Vertrag fällt aus.</summary>
    static bool Bright(World w, int seconds) { bool all = true; for (int s = 0; s < seconds; s++) { Go(w, 1); all &= w.Cities.All(c => !c.Connected || c.Lit && c.Contract is not { Failing: true }); } return all; }
    /// <summary>So viele Sekunden dauert es, bis der Vertrag wieder läuft und die Stadt hell ist, -1 wenn das in einer Minute nicht kommt.</summary>
    static int Until(World w) { for (int s = 0; s <= 60; s++) { if (Deal(w) == DealStand.Runs && Town(w).FullyLit) return s; Go(w, 1); } return -1; }
}
