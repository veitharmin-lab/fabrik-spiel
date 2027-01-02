using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Bänder, Kabel, Masten, Bahnhof, Fernleitung, Gehilfen, Baupläne. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    static IEnumerable<Article> Lines() =>
    [
        Building(EntityKind.Belt, w =>
        [
            T("Bringt Kohle und andere Ware zum nächsten Gebäude, immer in die Richtung, in die es zeigt. Strom braucht es nicht."),
            T("Von der Seite kann ein zweites Band einmünden. Auf dem gemeinsamen Stück passt aber nicht mehr durch als auf einem einzelnen Band."),
            T("Nimmt das Gebäude am Ende nichts mehr an, bleibt die Ware liegen und staut sich zurück. Dann warten auch die Maschinen, die auf das Band abladen."),
            w.Digs(ItemType.CopperOre) ? T("Liegt verschiedene Ware auf einem Band, hält das vorderste Stück alles auf, solange das Gebäude gerade dieses nicht braucht.") : null,
        ], EntityKind.Splitter, EntityKind.Crossing, EntityKind.Miner),

        Building(EntityKind.Splitter, _ =>
        [
            T("Verteilt ein Band auf bis zu drei: geradeaus, nach rechts und nach links. Hinein kommt die Ware nur von hinten."),
            T("Jede Sorte Ware geht für sich der Reihe nach an die Ausgänge, und der Teller in der Mitte dreht sich dabei mit. Ist ein Ausgang voll, bekommen die anderen seinen Teil."),
            T("Zur Seite gibt er nur etwas ab, wenn es dort weitergeht. Ein Band, das bloß daran vorbeiläuft, bekommt nichts."),
        ], EntityKind.Belt, EntityKind.Crossing),

        Building(EntityKind.Crossing, _ =>
        [
            T("Hier kreuzen sich zwei Bänder, ohne dass Ware von einem auf das andere gerät. Eine Bahn läuft oben, die andere darunter hindurch."),
            T("Jede Bahn läuft in die Richtung, die ihr die Bänder davor und dahinter vorgeben. Mehrere Brücken hintereinander zählen dabei als eine."),
            T("Ziehst du ein Band quer über ein durchlaufendes hinweg, entsteht die Brücke von selbst. Hörst du auf dem anderen Band auf, mündet deins dort ein."),
        ], EntityKind.Belt, EntityKind.Splitter),

        Building(EntityKind.Cable, w =>
        [
            T("Bringt Strom vom Kraftwerk zur Stadt. Führt es bis an einen Strommast, versorgt es auch die Maschinen daran."),
            T("Mehr, als ein Kabel trägt, passt nicht hindurch, auch wenn das Kraftwerk mehr liefern könnte. Fehlt deshalb in der Stadt Strom, leuchtet das volle Kabel am hellsten und zittert."),
            T("Helle Abschnitte wandern mit dem Strom, und je mehr fließt, desto dichter folgen sie aufeinander. Ein graues Kabel hängt an nichts, das gerade Strom liefert."),
            w.IsVisible(Upgrade.CableCapacity) ? T("Ein Upgrade gilt sofort für alle Kabel, die schon liegen.") : null,
        ], EntityKind.Pole, "verluste", "netz"),

        Building(EntityKind.Pole, w =>
        [
            T("Versorgt alle Maschinen in seinem Umkreis mit Strom. Dabei geht nichts verloren, und es passt beliebig viel hindurch."),
            T("Hinein kommt der Strom aus allem im Umkreis, was welchen liefert, oder aus einem Kabel, das bis an den Mast führt. Zurück in ein Kabel fließt nichts."),
            w.Wet ? T("Masten, die nah genug beieinanderstehen, verbinden sich von selbst. Reicht der Strom nicht für alle, bekommen ihn die Wasserpumpen zuerst, und die übrigen Maschinen laufen alle gleich viel langsamer.")
                : T("Masten, die nah genug beieinanderstehen, verbinden sich von selbst. Reicht der Strom nicht für alle, laufen die Maschinen daran alle gleich viel langsamer."),
            T("Kupferfarbene Leitungen stehen unter Strom. Graue sind verbunden, aber es kommt nichts an."),
        ], EntityKind.Cable, EntityKind.Miner, "netz"),

        Building(EntityKind.GridStation, w =>
        [
            T("Schickt Strom aus der Region hinaus. An drei Seiten nimmt es Kabel auf, an der vierten beginnt die Fernleitung."),
            w.ContractsKnown ? T("Es bekommt nur, was die eigene Fabrik, die Verträge und die Städte übrig lassen. Wird der Strom knapp, fehlt er deshalb hier eher als bei Verträgen und Städten.")
                : T("Es bekommt nur, was die eigene Fabrik und die Städte übrig lassen. Wird der Strom knapp, fehlt er deshalb hier eher als in den Städten."),
            T("Solange die Fernleitung nicht bis zum Kartenrand reicht, fließt hier nichts. In jeder Region gibt es höchstens ein Umspannwerk."),
            w.StateOf(EntityKind.GridStation) != BuildState.Free ? T("Bauen lässt es sich erst, wenn alle Städte der Region fertig gebaut sind.") : null,
        ], "fernleitung", EntityKind.GridTower, EntityKind.Cable),

        Building(EntityKind.GridTower, _ =>
        [
            T("Trägt die Fernleitung vom Umspannwerk bis zum Kartenrand."),
            T("Ein neuer Mast hängt sich von selbst an das nächste Stück, das schon mit dem Umspannwerk verbunden ist. Steht er zu weit weg, bleibt er ohne Leitung."),
            T("Vom Umspannwerk geht die Leitung nur an der Seite ab, die keine Kabel aufnimmt. Ist der Kartenrand nah genug, führt sie vom letzten Mast von selbst hinaus."),
            T("Masten, die nicht auf dem Weg zum Rand liegen, führen keinen Strom."),
        ], EntityKind.GridStation, "fernleitung"),

        Building(EntityKind.Freight, w =>
        [
            T("Schickt Teile aus den Fabriken mit dem Zug ins Lager der Firma."),
            w.Realm.Top != null ? T("Baust du auf der Landkarte, bezahlt das Lager von selbst einen Teil des Preises.") : null,
            T("Die Bänder liefern hinten an. Was das Lager nicht gebrauchen kann, zum Beispiel Kohle, bleibt davor liegen. Auch ein Teil, von dem das Lager voll ist, nimmt der Bahnhof nicht mehr an."),
            T($"Ein Kran lädt die Teile auf den Wagen und braucht dafür Strom. Der Zug fährt, sobald von den wartenden Teilen keins mehr daraufpasst, spätestens aber {FreightRules.WaitTicks / (World.TicksPerSecond * 60)} Minuten nach dem ersten Stück."),
        ], EntityKind.Furnace, EntityKind.GeneratorWorks, EntityKind.Belt, EntityKind.Pole),

        Topic("verluste", "zeichen_kabel", () => T("Verluste in Kabeln"), w => w.StateOf(EntityKind.Cable) != BuildState.Hidden, w =>
        [
            T("In langen Kabeln geht unterwegs Strom verloren. Die Kraftwerke müssen ihn zusätzlich liefern, Geld bringt er nicht. Über Strommasten geht nichts verloren, in die Stadt bringen sie den Strom aber nicht."),
            T($"Gezählt wird, wie weit der Strom in verbundenen Kabeln im Schnitt läuft. Die ersten {Units.Length(PowerRules.CableFreeCells)} kosten nichts, danach gehen zurzeit {Units.LossPerKm(w.CableLossPpm)} verloren. Wie voll die Kabel sind, ändert an diesem Anteil nichts."),
            T("Ist der Verlust groß, flimmert die ganze Leitung leicht. Ein Klick auf das Kabel zeigt, wie viel es ist."),
            w.IsVisible(Upgrade.CableCapacity) ? T("Mit jedem Upgrade verlieren alle Kabel etwas weniger.") : null,
        ], EntityKind.Cable, "netz", EntityKind.Pole, Tech.HighVoltage),

        Topic("gehilfen", "zeichen_bauen", () => T("Gehilfen"), w => w.HelperVisible, w =>
        [
            T("Gehilfen fliegen zu dem, was du geplant hast, und bauen es für dich oder reißen es ab."),
            w.HelperLevel > 0 ? T($"Jeder Gehilfe baut im Umkreis von {Units.Length(w.HelperReach)}. Ohne Arbeit folgen sie dir, mit {Settings.Label(Act.Helpers)} schickst du sie zu der Stelle unter der Maus. {(w.HasCameras ? T("Was du einmal geplant hast, bauen sie überall, auch wo es inzwischen dunkel ist.") : T("Einzelne Bänder, Kabel und Maschinen bauen sie nur in deiner Sichtweite."))}") : null,
            T($"Du selbst baust im Umkreis von {Units.Length(CrewRules.PlayerReach)} sofort. Was weiter weg ist, wartet als Planung, bis du oder ein Gehilfe nah genug ist."),
            T($"Kohle schaufeln Gehilfen nicht, das geht nur von Hand. Hältst du mit leerer Hand die Maustaste auf einem freien Kohlefeld in deiner Nähe gedrückt, füllt sich dein Rucksack, er fasst {Units.Mass(CrewRules.PocketSize)}. Ein Klick auf ein Kohlekraftwerk in Reichweite schaufelt die Kohle hinein."),
        ], "sicht", "bauplaene", EntityKind.Plant, Tech.LongArms, Tech.BigSwarm),

        // Regeln in Sight.cs. Was bei Stromausfall geschieht, steht je Spielstand fest
        Topic("sicht", "zeichen_sicht", () => T("Sicht"), _ => true, w =>
        [
            T($"Du siehst {Units.Length(CrewRules.Sight)} weit, dahinter ist es dunkel. Planen und abreißen kannst du nur, wo es hell ist."),
            w.HasCameras ? T($"Kameras sehen, was an deinem Stromnetz liegt: {Units.Length(SightRules.Around)} um Masten, Kraftwerke und angeschlossene Städte und {Units.Length(SightRules.AlongCable)} neben Kabeln. Auch dort kannst du planen und abreißen, egal, wo du stehst.") : null,
            !w.HasCameras ? null : w.SightRule == SightRule.Live ? T("Das geht nur, solange Strom da ist. Fällt er aus, wird es dort dunkel.")
                : T("Ein Kraftwerk muss dafür einmal gelaufen sein. Fällt der Strom aus, bleibt es hell. Dunkel wird es erst, wenn die Leitung zu keinem Kraftwerk mehr führt."),
            !w.HasCameras ? null : w.HelperLevel > 0 ? T("Gehilfen fliegen hin und bauen dort für dich, auch wenn es inzwischen dunkel geworden ist.") : T("Ohne Gehilfen wartet, was du weit weg planst, bis du selbst dort bist."),
        ], "gehilfen", "netz", "abreissen", Tech.Cameras),

        Topic("bauplaene", "zeichen_bauplan", () => T("Baupläne"), w => w.BlueprintsFree, w =>
        [
            T($"Ein Bauplan merkt sich ein Stück Fabrik, das du beliebig oft wieder hinlegen kannst. Mit {Settings.Label(Act.Blueprint)} ziehst du einen Bereich auf, höchstens {Units.Length(BlueprintRules.MaxSide)} breit und hoch. Auch was nur hineinragt oder erst geplant ist, gehört dazu."),
            T("Beim Hinlegen entstehen Planungen, die noch nichts kosten. Bezahlt wird jedes Teil erst, wenn es gebaut wird. Reicht das Geld nicht, wartet der Rest."),
            T("Was keinen Platz hat, bleibt weg. Was dort schon steht, wird nicht noch einmal gebaut. Gehilfen bauen den Plan auch zu Ende, wenn du weggehst."),
            T($"Mit {Settings.Label(Act.Rotate)} drehst du den Bauplan vorher. Dabei rücken manche Gebäude ein Stück, oder es kommen Bänder dazu, damit möglichst alles verbunden bleibt."),
        ], "gehilfen", EntityKind.Belt, EntityKind.Crossing),

        Topic("abreissen", "zeichen_abreissen", () => T("Abreißen"), w => true, w =>
        [
            T($"Das Abrisswerkzeug liegt auf {Settings.Label(Act.Demolish)}. Ein Klick nimmt ein einzelnes Teil weg. Wer zieht, markiert einen Bereich und liest daneben, was verschwindet und was danach ausfällt. Abgerissen wird er erst nach der Bestätigung."),
            T("Mit leerer Hand geht es auch mit der rechten Maustaste. Hältst du sie gedrückt, streichst du damit über Bänder und Kabel."),
            T("Du bekommst den vollen Preis zurück. Was darin gespeichert ist, zum Beispiel Kohle, geht verloren."),
            Catalog.Pieces.Any(k => Shown(w, k)) ? T("Was statt Geld ein fertiges Stück gekostet hat, kommt zurück ins Lager.") : null,
            w.HelperVisible ? T($"Was weiter als {Units.Length(CrewRules.PlayerReach)} weg ist, bleibt vorgemerkt, bis du oder ein Gehilfe nah genug ist. Im Dunkeln geht es nicht.")
                : T($"Was weiter als {Units.Length(CrewRules.PlayerReach)} weg ist, bleibt vorgemerkt, bis du näher kommst. Im Dunkeln geht es nicht."),
        ], "sicht", "bauplaene", "gehilfen", "teile"),

        Topic("fernleitung", "zeichen_verbindung", () => T("Fernleitung"), w => w.StateOf(EntityKind.GridStation) != BuildState.Hidden, w =>
        [
            T("Über die Fernleitung geht Strom aus der Region hinaus zu anderen Regionen. Sie beginnt am Umspannwerk und führt über Fernmasten bis zum Kartenrand."),
            T("Auf ihr geht nichts verloren, und sie trägt beliebig viel. Hinaus kommt aber nur, was Fabrik und Städte übrig lassen und was durch die Kabel bis zum Umspannwerk passt."),
            w.FinaleDone ? T("Diese Region ist versorgt. Seitdem geht ins Land, was sie auf Dauer übrig hat, höchstens aber so viel, wie dort abgenommen wird.")
                : T($"Sind alle Städte fertig gebaut und reicht die Leitung bis zum Rand, sollen {Units.Power(w.FinaleKw)} hinaus. Fehlt einen Tag und eine Nacht lang nirgends Strom, ist die Region versorgt. Bleibt er irgendwo länger als {ContractRules.GraceTicks / World.TicksPerSecond} Sekunden weg, beginnt diese Zeit von vorn."),
        ], EntityKind.GridStation, EntityKind.GridTower, "staedte"),
    ];
}
