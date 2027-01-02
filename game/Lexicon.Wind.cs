using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Wind, Sonne und Speicher. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    static IEnumerable<Article> Wind()
    {
        const double minute = 60.0 * World.TicksPerSecond;
        static bool Seen(World w, EntityKind k) => w.StateOf(k) != BuildState.Hidden; // wenigstens grau im Katalog
        return
        [
            Building(EntityKind.Turbine, w =>
            [
                T("Macht Strom, solange der Wind weht, und braucht dafür nichts. Dieser Strom wird vor dem aus Kohle verbraucht, Kohlekraftwerke liefern nur noch, was dann fehlt."),
                T("Doppelt so viel Wind bringt doppelt so viel Strom, in einer Flaute kommt fast nichts. Der Rotor dreht sich so schnell, wie der Wind weht. Ist das Windrad nirgends angeschlossen, bleibt er stehen."),
                T("Steht ein anderes Windrad zu nah, nimmt es ihm Wind weg. Je näher es steht, desto weniger kommt an."),
                Seen(w, EntityKind.Hall) ? T("Es kostet kein Geld, sondern ein fertiges Stück aus der Montagehalle.") : null,
            ], "wind", EntityKind.Turbine2, EntityKind.Battery, EntityKind.Hall),
            Building(EntityKind.Turbine2, w =>
            [
                T($"Liefert bei gleichem Wind {w.TurbineKwOf(EntityKind.Turbine2) / w.TurbineKwOf(EntityKind.Turbine)}-mal so viel Strom wie das kleine Windrad. In einer Flaute kommt auch hier fast nichts."),
                T("Es braucht mehr Abstand zum nächsten Windrad als das kleine. Auch ein kleines in der Nähe nimmt ihm Wind weg, selbst wenn das kleine dort noch den vollen Wind hat."),
            ], "wind", EntityKind.Turbine, EntityKind.Hall),

            Building(EntityKind.Battery, w =>
            [
                T($"Hebt Strom auf, den gerade niemand braucht, und gibt ihn später wieder ab. Von dem, was hineingeht, kommen {BatteryRules.EfficiencyPercent} % wieder heraus."),
                Seen(w, EntityKind.Inverter) ? T("Sie lädt nur mit übrigem Strom aus Wind und Sonne, nie mit Strom aus Kohle.") : T("Sie lädt nur mit übrigem Strom aus Wind, nie mit Strom aus Kohle."),
                Seen(w, EntityKind.Inverter) ? T("In der Regel liefert sie, bevor Kohle verbrannt wird. Kommt auch Strom aus Sonne in ihr Netz, hilft sie erst, wenn die Kraftwerke nicht mehr reichen. So bleibt etwas für die Nacht.") : T("Reicht der Wind nicht, liefert sie in der Regel, bevor Kohle verbrannt wird."),
                T($"An den hellen Streifen vorn siehst du, wie voll sie ist. Mit voller Leistung reicht eine volle Batterie {BatteryRules.Capacity / BatteryRules.Kw / minute:0} Minuten."),
            ], "speicher", EntityKind.Turbine, EntityKind.BatteryWorks, EntityKind.SandStore),

            Building(EntityKind.Module, w =>
            [
                T("Macht Strom aus Licht. Mittags liefert es am meisten, morgens und abends wenig, nachts nichts."),
                Seen(w, EntityKind.Inverter) ? T("Module, die Seite an Seite liegen, bilden eine Fläche. Ihr Strom kommt erst ins Netz, wenn ein Wechselrichter die Fläche berührt.") : null,
                T($"An jeder freien Seite setzt sich Staub ab und kostet {SunRules.SidePercent} %. Liegt dort ein anderes Modul oder ein Wechselrichter, bleibt sie sauber. Steht ein Kraftwerk mit Schornstein näher als {Units.Length(SunRules.SootReach)}, macht Ruß das Modul grau und nimmt ihm {SunRules.SootPercent} %."),
                T("Es liegt flach auf dem Boden. Du kannst darüber laufen, und Kabel gehen darunter hindurch."),
            ], EntityKind.Inverter, "tageslauf", EntityKind.ModuleWorks, EntityKind.SandStore),
            Building(EntityKind.CrystalModule, w =>
            [
                T($"Bringt auf demselben Platz {w.ModuleKwOf(EntityKind.CrystalModule) / w.ModuleKwOf(EntityKind.Module)}-mal so viel Strom wie ein Solarmodul."),
                T("Sonst gilt für beide dasselbe: Staub an freien Seiten und Ruß kosten Strom, und nachts kommt nichts. Beide Sorten können zusammen in einer Fläche liegen."),
                T("Ein Wechselrichter lässt mit Kristallmodulen nicht mehr Strom durch als mit Solarmodulen. Er ist also schon mit weniger Modulen ausgelastet."),
            ], EntityKind.Module, EntityKind.Inverter, EntityKind.ModuleWorks),
            Building(EntityKind.Inverter, w =>
            [
                T("Sammelt den Strom aller Module, die zusammen eine Fläche bilden, und gibt ihn auf allen vier Seiten ins Netz. Dafür muss er die Fläche berühren."),
                T("Bringen die Module mittags mehr, als durch ihn hindurchpasst, geht der Rest verloren. Dafür läuft er morgens und abends länger voll."),
                T("Berühren mehrere Wechselrichter dieselbe Fläche, teilen sie sich ihren Strom zu gleichen Teilen. Einer ohne Anschluss bekommt dabei nichts."),
                T("Je mehr er gerade liefert, desto mehr Klappen stehen auf seinem Dach offen."),
            ], EntityKind.Module, "tageslauf", "speicher", EntityKind.Cable),

            Building(EntityKind.SandStore, w =>
            [
                T("Speichert Strom als Hitze in Sand und macht daraus später wieder Strom. Auf diesem Umweg geht viel verloren, aber der Sand bleibt heiß, bis er gebraucht wird."),
                Seen(w, EntityKind.Turbine) ? T("Er lädt nur mit übrigem Strom aus Wind und Sonne, nie mit Strom aus Kohle.") : T("Er lädt nur mit übrigem Strom aus Sonne, nie mit Strom aus Kohle."),
                Seen(w, EntityKind.SunTower) ? T("Steht er an einem Sonnenturm, fällt dazu glühender Sand direkt hinein. Ist er dann fast voll, liefert er noch vor der Kohle, damit keine Hitze verloren geht.") : null,
                T("Im Fenster vorn siehst du, wie hoch der glühende Sand steht. Das Rad oben dreht sich, solange er liefert."),
            ], "speicher", EntityKind.SunTower, EntityKind.Inverter, EntityKind.Battery),
            Building(EntityKind.Mirror, w =>
            [
                T("Wirft Sonnenlicht auf die Spitze des nächsten Sonnenturms und dreht sich dafür mit der Sonne."),
                T($"Die Sonne steht im Süden. Genau nördlich vom Turm kommt deshalb das ganze Licht an, genau südlich davon nur {SunRules.DirectionPercent(0, 1)} %."),
                T("Ein Spiegel dicht davor nimmt ihm Licht weg. Je weiter der Turm weg ist, desto mehr Abstand nach vorn braucht es. Große Gebäude, Wald und Felsen dicht davor verdecken den Turm ganz."),
                T("Nachts klappt er nach unten, ohne Turm in Reichweite auch am Tag."),
            ], EntityKind.SunTower, EntityKind.SandStore, EntityKind.MirrorWorks),
            Building(EntityKind.SunTower, w =>
            [
                T("Macht aus Sonnenlicht Hitze für die Sandspeicher, die direkt an ihm stehen. Strom entsteht erst in den Speichern. Wie viel daraus später wird, steht in seinem Fenster."),
                T("Spiegel werfen das Licht auf seine Spitze. Dort rieselt Sand hindurch, wird glühend heiß und fällt in den leersten Speicher. Stehen weitere Sandspeicher an diesen, füllt er sie mit."),
                T("Sind alle voll, geht die Hitze verloren."),
                T($"Das Hebewerk für den Sand braucht Strom. Fehlt er, schafft der Turm weniger, aber immer mindestens {TowerRules.IdlePercent} %. Je heller die Spitze glüht, desto mehr Licht kommt dort an."),
            ], EntityKind.Mirror, EntityKind.SandStore, "tageslauf", EntityKind.Pole),

            Topic("tageslauf", "zeichen_tag", () => T("Tag und Nacht"), _ => true, w =>
            [
                T($"Ein Tag dauert {World.DayTicks / minute:0} Minuten, etwa {SunRules.Sunset / minute:0} davon ist es hell. Mit der Uhrzeit ändert sich auch, wie viel Strom manche Städte brauchen."),
                T($"Abends brauchen diese Städte mehr Strom als am Tag, eine Kleinstadt zum Beispiel {CityTypes.Small.EveningPercent - 100} % mehr. Der Bedarf steigt schon vor Sonnenuntergang und sinkt erst in der Nacht wieder."),
                w.Cities.FirstOrDefault(c => c.Type.Id == "wohnstadt")?.Type is { } t ? T($"Eine Wohnstadt braucht abends {t.EveningPercent - 100} % mehr als am Tag, nachts dafür {100 - t.NightPercent} % weniger.") : null,
                Seen(w, EntityKind.Module) ? T($"Solarmodule liefern mittags am meisten und nachts nichts. Über Tag und Nacht gerechnet sind es im Schnitt {SunRules.MeanPercent} % der Leistung am Mittag. Speisen sie in ein Netz ein, wachsen dessen Städte nur, wenn der Strom auch durch die Nacht reicht.") : null,
            ], "staedte", EntityKind.Module, "speicher", "wind"),
            Topic("wind", "zeichen_strom", () => T("Wind und Flaute"), w => Seen(w, EntityKind.Turbine), w =>
            [
                T($"Der Wind weht überall auf der Karte gleich stark und ändert sich ständig. Im Schnitt reicht er für {WindRules.MeanPercent} % der vollen Leistung eines Windrads."),
                T($"Etwa alle {WindRules.Cycle / minute:0} Minuten kommt eine Flaute. Dann weht ein paar Minuten lang fast nichts, höchstens {WindRules.CalmMost} %."),
                Seen(w, EntityKind.Turbine2)
                    ? T($"Windräder, die zu eng stehen, nehmen sich gegenseitig Wind weg, dabei zählt nur das nächste. Ab {Units.Length(WindRules.Spacing)} Abstand hat ein Windrad den vollen Wind, ein großes erst ab {Units.Length(WindRules.BigSpacing)}. Gemessen wird von Mitte zu Mitte.")
                    : T($"Windräder, die zu eng stehen, nehmen sich gegenseitig Wind weg, dabei zählt nur das nächste. Ab {Units.Length(WindRules.Spacing)} Abstand hat ein Windrad den vollen Wind. Gemessen wird von Mitte zu Mitte."),
                w.ContractsKnown
                    ? T($"Damit eine Stadt wächst, muss der Strom auch auf Dauer reichen. Ein Windrad zählt dabei mit höchstens {WindRules.CountPercent} % seiner vollen Leistung, auch wenn es gerade stärker weht. Ein Vertrag braucht auch in der Flaute Strom, dafür reicht Wind allein nie.")
                    : T($"Damit eine Stadt wächst, muss der Strom auch auf Dauer reichen. Ein Windrad zählt dabei mit höchstens {WindRules.CountPercent} % seiner vollen Leistung, auch wenn es gerade stärker weht."),
            ], EntityKind.Turbine, EntityKind.Turbine2, "speicher", "staedte"),
            Topic("speicher", "zeichen_speicher", () => T("Strom speichern"), w => Seen(w, EntityKind.Battery) || Seen(w, EntityKind.SandStore), w =>
            [
                T("Speicher heben übrigen Strom auf und liefern ihn, wenn er fehlt. Ist einer ganz leer, liefert er erst wieder, wenn er etwas nachgeladen hat."),
                !Seen(w, EntityKind.Inverter) ? T("Sie laden nur mit Strom aus Wind, den Fabrik und Städte nicht brauchen. Kohle wird dafür nie verbrannt.")
                    : !Seen(w, EntityKind.Turbine) ? T("Sie laden nur mit Strom aus Sonne, den Fabrik und Städte nicht brauchen. Kohle wird dafür nie verbrannt.")
                    : Seen(w, EntityKind.Battery) ? T("Sie laden nur mit Strom aus Wind und Sonne, den Fabrik und Städte nicht brauchen. Kohle wird dafür nie verbrannt. Batterien laden vor Sandspeichern, weil in ihnen weniger verloren geht.")
                    : T("Sie laden nur mit Strom aus Wind und Sonne, den Fabrik und Städte nicht brauchen. Kohle wird dafür nie verbrannt."),
                !Seen(w, EntityKind.Inverter) ? T("Weht zu wenig Wind, liefern sie, bevor Kohle verbrannt wird.")
                    : !Seen(w, EntityKind.Battery) ? T("Wo Sonne im Netz ist, liefern sie erst, wenn die Kraftwerke nicht mehr reichen. So bleibt etwas für die Nacht.") // ohne Windforschung gibt es kein Netz nur aus Wind
                    : T("Wo Sonne im Netz ist, liefern sie erst, wenn die Kraftwerke nicht mehr reichen. So bleibt etwas für die Nacht. Wo nur Wind im Netz ist, liefern sie vor der Kohle, ein Sandspeicher aber nur mit seiner oberen Hälfte."),
                w.ContractsKnown ? T($"Reichen die Kraftwerke allein nicht für einen Vertrag im Netz, heben Speicher einen Rest für ihn auf, höchstens {ReserveRules.MostPercent} % ihres Platzes. Davon bekommen die Städte nichts, sie werden dann zuerst dunkel.") : null,
            ], EntityKind.Battery, EntityKind.SandStore, "wind", "tageslauf"),
        ];
    }
}
