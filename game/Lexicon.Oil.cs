using System.Collections.Generic;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Öl. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    static IEnumerable<Article> Oil() =>
    [
        Building(EntityKind.Pump, w =>
        [
            T("Holt Rohöl aus dem Feld, auf dem sie steht, und gibt es vorn in ein Rohr. Steht sie nur zum Teil auf Öl, fördert sie weniger."),
            T($"Alle Pumpen auf einem Feld teilen sich dessen Druck. Je niedriger er ist, desto langsamer fördern sie, und unter {OilRules.LeastPercent} % setzen sie aus."),
            T("Aus dem Gestein fließt Öl nach, am meisten, wenn das Feld halb voll ist. Mit zu vielen Pumpen sinkt der Druck unter die Hälfte, und zusammen fördern sie weniger. Ganz leer wird ein Feld nie."),
            T($"Ist die Leitung voll, wartet sie. Ganz ohne Strom schafft sie noch {OilRules.IdlePercent} %."),
        ], EntityKind.Pipe, EntityKind.Injector, "oelweg"),

        Building(EntityKind.Injector, w =>
        [
            T($"Drückt Gas in das Ölfeld, auf dem sie steht. Jedes Kilo Gas schiebt {Units.Mass(InjectorRules.Lift)} Öl aus dem Gestein dorthin, wo die Pumpen es erreichen."),
            T("Dadurch steigt der Druck im Feld, und alle Pumpen darauf fördern schneller. Ist das Feld voll, wartet die Sonde."),
            T("Das Gas kommt durch ein Rohr aus der Raffinerie oder dem Koker. Mit zu wenig Strom presst sie weniger davon ein, ganz ohne Strom steht sie still."),
        ], EntityKind.Pump, EntityKind.Column, EntityKind.Coker, "oelweg"),

        Building(EntityKind.OilPlant, w =>
        [
            T("Verbrennt Rohöl oder Schweröl und macht daraus Strom. Beides bringt gleich viel und kommt hinten durch ein Rohr herein."),
            T("Kohlekraftwerke sind vor ihm dran, es liefert, was dann noch fehlt. Reicht das Öl nicht für alle Ölkraftwerke an der Leitung, laufen alle gleich viel schwächer."),
            w.StateOf(EntityKind.Column) != BuildState.Hidden ? T($"Ist seine Leitung zu {OilRules.OverFrom} % voll mit Schweröl, liefert es schon vor der Kohle, bis der Stand unter {OilRules.OverTo} % sinkt. Vom Rohöl nimmt sich eine Raffinerie an derselben Leitung ihren Teil zuerst.") : null,
            w.Wet ? T("Anders als ein Kohlekraftwerk braucht es kein Wasser.") : null,
        ], EntityKind.Pipe, EntityKind.Column, "netz", "oelweg"),

        Building(EntityKind.MotorHall, w =>
        [
            T($"Hier machen Dieselgeneratoren aus Diesel Strom. Aus gleich viel Brennstoff holen sie {(double)w.BurnerKwOf(EntityKind.MotorHall) / BurnerSpec.MotorHall.Grams * BurnerSpec.OilPlant.Grams / w.BurnerKwOf(EntityKind.OilPlant):0.#}-mal so viel Strom wie ein Ölkraftwerk."),
            T("Sie kommt nach Kohle und Öl dran und liefert erst, wenn beides nicht reicht."),
            T($"Ist die Leitung für Diesel zu {OilRules.OverFrom} % voll, liefert sie schon vor der Kohle, bis der Stand unter {OilRules.OverTo} % sinkt."),
            T("Ohne Diesel stehen die Generatoren. Solange niemand ihren Strom braucht, drehen sie langsam, und die Lampen sind aus."),
        ], EntityKind.Column, EntityKind.Tank, "netz", "oelweg"),

        Building(EntityKind.Column, w =>
        [
            T("Zerlegt Rohöl in Schweröl, Diesel und etwas Gas, jedes hat seinen eigenen Ausgang. Ihr Rohöl nimmt sie sich, bevor Ölkraftwerke an derselben Leitung etwas bekommen."),
            T("Schweröl und Diesel müssen beide abfließen. Ist eine der beiden Leitungen voll, steht sie still, bis dort wieder Platz ist."),
            T("Gas hält sie nicht auf. Was davon nicht ins Rohr passt, verbrennt oben als Flamme."),
            T($"Mit zu wenig Strom arbeitet sie langsamer, ganz ohne schafft sie noch {OilRules.IdlePercent} %."),
        ], EntityKind.Coker, EntityKind.OilPlant, EntityKind.MotorHall, "oelweg"),

        Building(EntityKind.Coker, w =>
        [
            T("Macht aus Schweröl noch einmal Diesel und etwas Gas. Übrig bleibt Koks, der in Kraftwerken so gut brennt wie Kohle."),
            T($"Der Koks kommt vorn über eine Rutsche auf ein Band oder direkt in die Maschine davor. In die Rutsche passen {Units.Mass(Refiner.CokeRoom)}, ist sie voll, steht der Koker still."),
            T("Ist die Leitung für Diesel fast voll, wartet er, damit die Raffinerie ihren Diesel noch loswird. Gas, das nicht ins Rohr passt, verbrennt oben als Flamme."),
            T($"Mit zu wenig Strom arbeitet er langsamer, ganz ohne schafft er noch {OilRules.IdlePercent} %."),
        ], EntityKind.Column, EntityKind.Injector, EntityKind.Belt, "oelweg"),

        // Wo Kraftwerke Wasser brauchen, gibt es Rohre lange vor dem Öl
        Building(EntityKind.Pipe, w =>
        [
            !w.Knows(Tech.Oil) ? T("Bringt Wasser von den Pumpen zu den Kraftwerken.") : w.Wet ? T("Bringt Öl, Diesel, Gas oder Wasser von einem Gebäude zum anderen.") : T("Bringt Öl, Diesel oder Gas von einem Gebäude zum anderen."),
            w.Knows(Tech.Oil) ? T("Alles, was zusammenhängt, ist eine Leitung, und darin ist immer nur ein Stoff. Ein Rohr, das zwei Stoffe zusammenbrächte, lässt sich nicht bauen.") : null,
            T("Rohre verbinden sich nur, wo man eins in das andere zieht. Zieht man quer darüber weiter, wird es eine Brücke, und beide bleiben getrennt. Anschlüsse von Gebäuden greifen von selbst in das Rohr davor."),
            !w.Wet ? T("Wie lang eine Leitung ist, spielt keine Rolle.")
                : w.Knows(Tech.Oil) ? T($"Öl, Diesel und Gas kommen beliebig weit. Wasser kommt nur {Units.Length(WaterRules.FreeCells)} weit mit vollem Druck, danach wird es immer weniger.")
                : T($"Das Wasser kommt {Units.Length(WaterRules.FreeCells)} weit mit vollem Druck, danach wird es immer weniger."),
        ], EntityKind.Tank, EntityKind.WellPump, "wasser", "oelweg"),

        Building(EntityKind.Tank, w =>
        [
            T("Macht eine Leitung für Öl, Diesel oder Gas größer. Er füllt sich mit dem, was gerade niemand braucht, und gibt es wieder her, wenn zu wenig nachkommt."),
            T("Rohre und Tanks einer Leitung sind immer gleich voll. Das Dach schwimmt auf dem Inhalt und zeigt, wie viel darin ist."),
            T("Solange er etwas enthält, passt kein anderer Stoff in seine Leitung. Wird er abgerissen, geht sein Inhalt verloren."),
        ], EntityKind.Pipe, EntityKind.Pump, "oelweg"),

        Topic("oelweg", "zeichen_rohr", () => T("Was aus Rohöl wird"), w => w.StateOf(EntityKind.OilPlant) != BuildState.Hidden, w =>
        [
            w.Knows(Tech.Oil) ? T("Die Tiefpumpe holt Rohöl aus dem Boden, solange in der Leitung Platz ist. Es fließt nur durch Rohre, nicht über Bänder, und brennt im Ölkraftwerk so, wie es ist.")
                : T("Rohöl ist ein Brennstoff, der durch Rohre fließt und nicht über Bänder. Im Ölkraftwerk brennt es so, wie es aus dem Boden kommt."),
            w.StateOf(EntityKind.Column) != BuildState.Hidden ? T($"Die Raffinerie zerlegt Rohöl in Schweröl, Diesel und etwas Gas. Schweröl brennt auch im Ölkraftwerk, Diesel nur in der {Low(Catalog.Of(EntityKind.MotorHall).Name)}.")
                : T("Was gerade niemand verbrennt, bleibt in der Leitung, bis es gebraucht wird."),
            w.StateOf(EntityKind.Injector) != BuildState.Hidden ? T("Der Koker macht aus Schweröl noch einmal Diesel, dazu Gas und Koks, der wie Kohle brennt. Die Einpresssonde drückt das Gas zurück ins Feld, und dort kommt mehr Rohöl heraus.")
                : w.StateOf(EntityKind.Coker) != BuildState.Hidden ? T("Der Koker macht aus Schweröl noch einmal Diesel, dazu Gas und Koks, der wie Kohle brennt.") : null,
            w.StateOf(EntityKind.Column) != BuildState.Hidden ? T($"Ist die Leitung für Schweröl oder Diesel voll, steht die Raffinerie still, bis dort wieder Platz ist. Schon ab {OilRules.OverFrom} % liefern die Kraftwerke an dieser Leitung vor der Kohle. Gas hält nichts auf, denn was nicht ins Rohr passt, verbrennt als Flamme.") : null,
        ], EntityKind.Pump, EntityKind.Column, EntityKind.Coker, EntityKind.Tank),
    ];
}
