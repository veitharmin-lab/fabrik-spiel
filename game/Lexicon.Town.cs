using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Städte, Strom, Geld und Forschung. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    static IEnumerable<Article> Town() =>
    [
        Topic("staedte", "zeichen_stadt", () => T("Städte"), _ => true, w =>
        [
            T($"Städte kaufen deinen Strom. Sie wachsen Stockwerk für Stockwerk, solange Strom für sie frei ist. Je mehr frei ist, an desto mehr Häusern wird gleichzeitig gebaut, höchstens an {CityRules.MaxSites}."),
            T("Frei ist nur, was auf Dauer übrig bleibt. Bei Kohle zählt, was die Minen nachliefern, nicht der Vorrat im Bunker. Mit Strom aus Kohle beginnt sie neue Häuser erst, wenn der Bunker zu drei Vierteln voll ist."),
            T("Das Level zeigt, wie weit eine Stadt gebaut ist. Mit jedem Stockwerk braucht sie mehr Strom. Beim höchsten Level ist sie fertig."),
            T("Ist kein Strom mehr frei, wächst sie nicht weiter, bleibt aber hell. Bekommt sie weniger, als sie braucht, gehen von außen nach innen die Lichter aus, und der Bau ruht. Kleiner wird sie nie."),
            Sentences(
                w.Cities.Any(c => c.Type is { CoalGramsPerMw: > 0 } or { CleanAirRadius: > 0 } or { ReservePercent: > 0 }) ? T("Manche Städte wachsen nicht mit Strom allein.") : null,
                w.Cities.Any(c => c.Type.CoalGramsPerMw > 0) ? T("Industriestädte brauchen auch Kohle per Band.") : null,
                w.Cities.Any(c => c.Type.CleanAirRadius > 0) ? T("Kurorte dulden kein Kraftwerk mit Schornstein in der Nähe.") : null,
                w.Cities.Any(c => c.Type.ReservePercent > 0) ? T($"Rechenstädte wachsen nur, wenn {CityTypes.Drawn.Max(t => t.ReservePercent)} % mehr Strom da ist, als sie gerade brauchen.") : null,
                w.LabsFree && w.Cities.Any(c => c.Perk == CityPerk.Labs) ? T("Solange eine Rechenstadt hell ist, forschen alle Labore schneller, mit jedem Level ab dem zweiten etwas mehr.") : null),
        ], "netz", "geld", "tageslauf"),

        Topic("netz", "zeichen_strom", () => T("Stromnetz"), _ => true, w =>
        [
            T("Reicht der Strom nicht für alle, gilt eine feste Reihenfolge. Zuerst kommen die Maschinen deiner eigenen Fabrik, denn ohne Minen kommt keine Kohle nach. Reicht es nicht einmal für sie, laufen sie langsamer."),
            w.ContractsKnown
                ? T("Danach kommen die Verträge, dann die Städte, immer in derselben Reihenfolge, von der Kleinstadt bis zu der, die am größten wird. Reicht es abends nicht für alle, bekommt zuerst jede Stadt so viel wie am Tag und erst danach mehr.")
                : T("Danach kommen die Städte, immer in derselben Reihenfolge, von der Kleinstadt bis zu der, die am größten wird. Reicht es abends nicht für alle, bekommt zuerst jede Stadt so viel wie am Tag und erst danach mehr."),
            w.StateOf(EntityKind.Lab) != BuildState.Hidden ? T("Labore kommen normalerweise zuletzt und bekommen nur, was übrig bleibt. In ihrem Fenster lässt sich das ändern, dann sind sie vor den Städten dran.") : null,
            w.StateOf(EntityKind.Battery) != BuildState.Hidden || w.StateOf(EntityKind.SandStore) != BuildState.Hidden ? T("Speicher laden nur mit übrigem Strom, nie mit Strom aus Kohle. Später geben sie ihn wieder ab.") : null,
        ], "staedte", "verluste", "speicher", EntityKind.Lab),

        Topic("geld", "zeichen_geld", () => T("Geld"), _ => true, w =>
        [
            T("Geld gibt es für Strom, der in einer Stadt ankommt. Jede Stadt zahlt ihren eigenen Preis, er steht in ihrem Fenster. Was unterwegs in den Kabeln verloren geht, bezahlt niemand."),
            T($"Strom, den gerade niemand braucht, geht für {PowerRules.SurplusPrice} $/MWh ins Netz, solange eine Stadt angeschlossen ist. Das ist viel weniger, als Städte zahlen. Kohlekraftwerke verkaufen ihn erst, wenn ihr Bunker voll ist."),
            T("Erreicht eine Stadt ein neues Level, zahlt sie einmal extra. Je größer sie dann ist, desto mehr ist es."),
            w.ContractsKnown ? T("Mit einem Vertrag zahlt eine Stadt mehr für dieselbe Menge Strom, solange er nicht ausfällt.") : null,
        ], "vertraege", "staedte", "netz", "verluste"),

        Topic("vertraege", "zeichen_vertrag", () => T("Verträge"), w => w.ContractsKnown, w =>
        [
            T($"Mit einem Vertrag lieferst du einer Stadt Tag und Nacht gleich viel Strom, zusätzlich zu dem, was sie selbst braucht. Sie zahlt dafür mindestens {ContractRules.PricePercent - 100} % mehr. Unterschreiben kannst du nur, wenn dein Strom auf Dauer dafür reicht. Was die Häuser brauchen, zählt dabei nicht als frei."),
            T("Ob er sich lohnt, rechnet das Vertragsfenster aus: Es lässt den nächsten Tag zweimal laufen, mit und ohne den Vertrag, und baut dabei nichts um. Der Unterschied ist meist kleiner als das, was die Stadt zahlt, weil du denselben Strom sonst woanders verkauft hättest."),
            T($"Jeder Tag ohne Ausfall bringt einen Bonus, {ContractRules.BonusPercent} % von dem, was der Vertrag am Tag zahlt. Fehlt länger als {ContractRules.GraceTicks / World.TicksPerSecond} Sekunden Strom, kostet jede angefangene Minute {ContractRules.FinePercent} % davon. Der Ausfall endet erst, wenn der Strom wieder {ContractRules.SteadyTicks / World.TicksPerSecond} Sekunden am Stück fließt."),
            T($"Tage ohne Ausfall bringen Vertrauen, in höchstens {ContractRules.MaxTrust} Stufen. Mit jeder bietet die Stadt mehr Leistung zu einem besseren Preis an. Ein Ausfall kostet eine Stufe. Eine Kündigung auch, und dann macht die Stadt einen Tag lang kein Angebot. Erst wenn eine Stadt dir vertraut, meldet sich die nächste."),
            T("Verträge kommen gleich nach deiner eigenen Fabrik dran, vor allen Häusern. Wird der Strom knapp, gehen zuerst in den Städten die Lichter aus."),
        ], "geld", "netz", "speicher", "staedte"),

        Topic("forschen", "zeichen_forschung", () => T("Punkte und Proben"), w => w.LabsFree, w =>
        [
            T("Forschung bringt neue Gebäude und macht vorhandene besser. Jede Stufe kostet Forschungspunkte aus Laboren, die meisten dazu Proben aus Städten. Die erste Stufe einer Richtung braucht fast immer nur Punkte."),
            T($"Proben liefern die Städte von selbst. Die Farbe hängt von der Art der Stadt ab. Jede Stadt schickt alle {ResearchRules.ProbeTicks / (60 * World.TicksPerSecond)} Minuten eine, solange alle ihre Lichter an sind."),
            w.ContractsKnown ? T("Aus einer Stadt mit Vertrag kommen sie schneller, solange der Vertrag seinen vollen Strom bekommt.") : null,
            T($"Punkte sammeln sich ohne Grenze. Proben sammeln sich nur, bis sie für die nächsten {ResearchRules.StepsAhead} Stufen einer Richtung reichen."),
        ], EntityKind.Lab, "staedte"),

        Building(EntityKind.Lab, w =>
        [
            T("Macht aus Strom die Punkte, mit denen du forschst. Es braucht kein Band, nur einen Strommast in der Nähe. Kommt Strom an, leuchten Fenster und Kuppel."),
            T("Normalerweise nimmt es nur Strom, den die Städte nicht brauchen. Kohlekraftwerke geben erst etwas ab, wenn ihr Bunker fast voll ist. Kommt weniger an als nötig, forscht es langsamer."),
            w.ContractsKnown ? T("In seinem Fenster lässt sich das für alle Labore zusammen ändern. Mit Vorrang kommen sie gleich nach den Verträgen und vor den Städten dran, dann kann dort Strom fehlen.")
                : T("In seinem Fenster lässt sich das für alle Labore zusammen ändern. Mit Vorrang kommen sie vor den Städten dran, dann kann dort Strom fehlen."),
            w.ResearchLeft ? null : T("Alles ist erforscht, deshalb nehmen Labore keinen Strom mehr."),
        ], "forschen", "netz", EntityKind.Pole),
    ];
}
