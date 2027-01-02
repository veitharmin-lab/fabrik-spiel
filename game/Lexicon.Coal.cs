using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Kohle, Kohlekraftwerke und Wasser. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    static IEnumerable<Article> Coal()
    {
        static string Kilos(int gramsPerTick) => Units.Rate(gramsPerTick * World.TicksPerSecond / 1000.0);
        static string WeakPump() => T($"Mit weniger Strom fördert sie weniger, ganz ohne Strom noch {WaterRules.IdlePercent} %. So springt ein Kraftwerk auch nach einem Stromausfall wieder an. Reicht der Strom nicht für alle Maschinen, bekommen Pumpen ihn zuerst.");
        // So viel Prozent Druck fehlen je Abschnitt, und nach so vielen Feldern ist keiner mehr da
        int loss = 100 - WaterRules.PercentAfter(WaterRules.FreeCells + WaterRules.LossCells), dry = WaterRules.FreeCells + WaterRules.LossCells * 100 / loss;
        return
        [
            Topic("wasser", "zeichen_rohr", () => T("Wasser"), w => w.Wet, w =>
            [
                T($"Kohlekraftwerke brauchen neben Kohle auch Wasser, für je {Units.Power(World.PlantBaseKw)} sind es {Kilos(WaterRules.ThirstOf(World.PlantBaseKw))}. Es zählt, was sie gerade wirklich liefern. Kommt zu wenig Wasser an, sinkt ihre Leistung, und ohne Wasser stehen sie still."),
                T($"Jedes Kraftwerk holt sein Wasser zuerst von der nächsten Pumpe. Durch ein Rohr passen höchstens {Kilos(WaterRules.PipeGrams)}. Schaffen die Pumpen nicht genug für alle an einer Leitung, bekommt jedes Kraftwerk den gleichen Anteil von seinem Bedarf."),
                T($"Auf den ersten {Units.Length(WaterRules.FreeCells)} Rohr bleibt der Druck voll. Danach gehen alle {Units.Length(WaterRules.LossCells)} {loss} % verloren, und nach {Units.Length(dry)} kommt nichts mehr an. Gezählt wird ab der Pumpe, aus der das Wasser kommt."),
                w.StateOf(EntityKind.Booster) != BuildState.Hidden ? T("Hinter einer Druckstation ist der Druck wieder voll, und der Weg zählt von vorn.") : null,
                w.StateOf(EntityKind.Purifier) != BuildState.Hidden ? T("Aufbereitetes Wasser fließt in hellen Rohren und mischt sich nicht mit anderem. Kraftwerk 3 läuft nur damit, die beiden ersten nehmen beides.") : null,
            ], EntityKind.WellPump, EntityKind.ShorePump, EntityKind.Booster, EntityKind.Purifier, EntityKind.Pipe),

            Building(EntityKind.Miner, w =>
            [
                T("Gräbt, was unter ihr liegt, und legt es vorn auf ein Band oder direkt in die Maschine davor. Liegt nur unter einem Teil ihrer Fläche etwas, fördert sie entsprechend weniger. Leer wird ein Vorkommen nie."),
                T("Ihren Strom holt sie sich über einen Mast. Kommt weniger an, gräbt sie langsamer, ohne Strom steht sie still."),
                T("Ist das Band voll, stauen sich die Stücke auf der Rutsche, und das Schaufelrad bleibt stehen. Strom braucht sie auch dann."),
                w.Digs(ItemType.IronOre) || w.Digs(ItemType.CopperOre) ? T("Sie gräbt auch Erz. Liegen mehrere Sorten unter ihr, nimmt sie nur die, von der dort am meisten ist.") : null,
            ], EntityKind.Belt, EntityKind.Pole, EntityKind.Plant, EntityKind.Mill),

            Building(EntityKind.Mill, w =>
            [
                T($"Mahlt Kohle zu Kohlenstaub. Kraftwerk 2 macht daraus {PlantSpec.Second.DustPercent * 100 / PlantSpec.Second.CoalPercent - 100} % mehr Strom als aus gleich viel Kohle. Kraftwerk 1 nimmt keinen Staub an."),
                w.StateOf(EntityKind.Plant3) == BuildState.Free ? T($"Kraftwerk 3 holt aus dem Staub {PlantSpec.Third.DustPercent * 100 / PlantSpec.First.CoalPercent - 100} % mehr als Kraftwerk 1 aus der Kohle.") : null,
                T("Kohle kommt hinten hinein, der Staub rutscht vorn auf ein Band oder direkt ins Kraftwerk. Es wird genauso viel Staub, wie Kohle hineingeht."),
                T("Bekommt sie weniger Strom, mahlt sie langsamer, ohne Strom steht sie still. Ist das Band vorn voll, staut sich der Staub auf der Rutsche, und die Trommel bleibt stehen."),
            ], EntityKind.Plant2, EntityKind.Plant3, EntityKind.Miner, EntityKind.Belt, EntityKind.Pole),

            Building(EntityKind.WellPump, w =>
            [
                T("Holt Grundwasser für Kohlekraftwerke aus dem Boden. Sie passt direkt an den blauen Anschluss eines Kraftwerks, sonst führt ein Rohr dorthin."),
                T("Wasser geht vorn und hinten hinaus. Stehen mehrere hintereinander, fließt ihr Wasser zusammen."),
                WeakPump(),
                T("Ist die Leitung voll, fördert sie nur so viel, wie verbraucht wird. Dann dreht sie sich langsamer."),
            ], "wasser", EntityKind.Pipe, EntityKind.Plant, EntityKind.Pole),

            Building(EntityKind.ShorePump, w =>
            [
                T("Holt Wasser für Kohlekraftwerke aus einem Fluss oder See. Sie steht am Ufer, ein Teil auf dem Land und ein Teil im Wasser."),
                T($"Das Wasser geht nur vorn hinaus. Zeigt dieser Auslass ins Wasser, passt dort kein Rohr hin. Mehr als {Kilos(WaterRules.PipeGrams)} gehen durch ein Rohr nie, auch nicht mit mehreren Pumpen."),
                WeakPump(),
            ], "wasser", EntityKind.Pipe, EntityKind.Booster, EntityKind.Pole),

            Building(EntityKind.Booster, w =>
            [
                T("Bringt Wasser in langen Rohren wieder auf vollen Druck. Hinter ihr zählt der Weg von vorn, als stünde dort eine Pumpe. Eigenes Wasser fördert sie nicht."),
                T("Wasser geht hinten hinein und vorn hinaus, nie zurück. Führt ein Rohr außen um sie herum, steht sie still."),
                T($"Mit weniger Strom schiebt sie weniger, ganz ohne Strom noch {WaterRules.IdlePercent} %. Auch wenn schon vor ihr Druck verloren geht, schafft sie entsprechend weniger."),
                T("Der Zeiger an der Station zeigt, wie voll die Leitung hinter ihr ist."),
            ], "wasser", EntityKind.Pipe, EntityKind.WellPump, EntityKind.ShorePump),

            Building(EntityKind.Purifier, w =>
            [
                T("Filtert Wasser so rein, wie es Kraftwerk 3 braucht. Hinten kommt Wasser hinein, vorn geht gleich viel aufbereitetes hinaus. In den Säulen sieht man, wie es von Stufe zu Stufe klarer wird."),
                T($"Sie schafft {Kilos(WaterRules.PurifierGrams)}, so viel, wie durch ein Rohr passt. Mit weniger Strom wird es weniger, ganz ohne Strom bleiben {WaterRules.IdlePercent} %."),
                T("Druck gibt sie nicht dazu. Der Weg des Wassers zählt ab der Pumpe weiter, als wäre sie ein Stück Rohr."),
            ], "wasser", EntityKind.Plant3, EntityKind.Pipe, EntityKind.Pole),

            Building(EntityKind.Plant, w =>
            [
                T("Verbrennt Kohle und macht daraus Strom für Städte und Maschinen. Kohle kommt hinten hinein, vorn schließt das Kabel an. Je dichter der Rauch, desto mehr liefert es."),
                T("Es verbrennt nur so viel Kohle, wie gerade nötig ist. Ist der Bunker voll und eine Stadt angeschlossen, geht übriger Strom billig ins Netz. Kommt zu wenig Kohle nach, sinkt die Leistung, bis sie zum Nachschub passt."),
                w.Wet ? T("Es braucht auch Wasser. Seine zwei blauen Anschlüsse sind innen verbunden, ein Rohr kann auf der anderen Seite weitergehen.") : null,
                w.IsVisible(Upgrade.Plant1) ? T("Eine Ausbaustufe gilt sofort für jedes Kraftwerk 1. Der Verbrauch wächst mit der Leistung.") : null,
            ], EntityKind.Miner, EntityKind.Cable, "wasser", "netz"),

            Building(EntityKind.Plant2, w =>
            [
                T($"Macht Strom aus Kohle oder Kohlenstaub. Aus gleich viel Kohle holt es {PlantSpec.Second.CoalPercent * 100 / PlantSpec.First.CoalPercent - 100} % mehr Strom als Kraftwerk 1, aus Kohlenstaub {PlantSpec.Second.DustPercent * 100 / PlantSpec.First.CoalPercent - 100} % mehr."),
                T("Beides kommt hinten hinein, jeder Brennstoff in seine eigene Kammer. Zuerst verbrennt es den Staub, dabei glühen die runden Brenner. Kommt zu wenig nach, sinkt die Leistung, bis sie zum Nachschub passt."),
                w.Wet ? T("Auch Kraftwerk 2 braucht Wasser, für dieselbe Leistung so viel wie Kraftwerk 1.") : null,
                w.IsVisible(Upgrade.Plant2) ? T("Ausgebaut wird es getrennt von Kraftwerk 1. Eine Stufe gilt sofort für jedes Kraftwerk 2.") : null,
            ], EntityKind.Mill, EntityKind.Plant, EntityKind.Cable, "wasser"),

            Building(EntityKind.Plant3, w =>
            [
                T($"Holt aus Kohlenstaub {PlantSpec.Third.DustPercent * 100 / PlantSpec.Second.DustPercent - 100} % mehr Strom als Kraftwerk 2. Mit roher Kohle läuft es auch, dann ist es nicht sparsamer."),
                w.Wet ? T("Es braucht aufbereitetes Wasser, für dieselbe Leistung so viel wie die anderen Kraftwerke. Gewöhnliches Wasser nimmt es nicht an.") : null,
                w.Wet ? T($"Ab Ausbaustufe {Enumerable.Range(1, UpgradeRules.Stages).First(s => WaterRules.ThirstOf(PlantSpec.Third.BaseKw / 100 * World.PowerPercentAt(s - 1)) > WaterRules.PipeGrams)} braucht es mehr, als durch ein Rohr passt. Dann kommt an den zweiten Anschluss eine eigene Leitung, mit eigener Wasseraufbereitung.") : null,
                w.IsVisible(Upgrade.Plant3) ? T("Eine Ausbaustufe gilt sofort für jedes Kraftwerk 3.") : null,
            ], EntityKind.Purifier, EntityKind.Mill, EntityKind.Cable, "wasser"),
        ];
    }
}
