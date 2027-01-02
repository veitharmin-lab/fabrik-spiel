using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik;

// Lexikon: Fabriken. Aufbau und Regeln stehen in Lexicon.cs.
public static partial class Lexicon
{
    /// <summary>So viele davon stecken in einem fertigen Stück.</summary>
    static int InEach(EntityKind piece, ItemType part) => WorksSpec.All.SelectMany(s => s.Recipes).First(r => r.Builds == piece).In.First(p => p.Item == part).Count;
    static int YardOf(EntityKind k) => WorksSpec.Of(k)!.Yard;
    static bool Shown(World w, EntityKind k) => w.StateOf(k) != BuildState.Hidden;
    /// <summary>Ganze Sätze hintereinander in einem Absatz. null lässt einen weg.</summary>
    static string? Sentences(params string?[] all) => all.Any(s => s != null) ? string.Join(" ", all.Where(s => s != null)) : null;

    static IEnumerable<Article> Works() =>
    [
        Topic("teile", "zeichen_lager", () => T("Fertige Stücke"), w => Catalog.Pieces.Any(k => Shown(w, k)), w =>
        [
            Sentences( // die Zahl steht im Katalog erst, wenn man eins aufstellen darf
                T("Manches kostet kein Geld, sondern ein fertiges Stück aus einer Fabrik."),
                Catalog.Pieces.Any(k => w.StateOf(k) == BuildState.Free) ? T("Im Katalog steht dann statt des Preises, wie viele davon fertig sind.") : null),
            Sentences(
                Shown(w, EntityKind.BatteryWorks) ? T("Windräder kommen aus der Montagehalle, Batterien aus dem Batteriewerk.") : Shown(w, EntityKind.Hall) ? T("Windräder kommen aus der Montagehalle.") : null,
                Shown(w, EntityKind.MirrorWorks) ? T("Solarmodule kommen aus dem Modulwerk, Spiegel aus dem Spiegelwerk.") : Shown(w, EntityKind.ModuleWorks) ? T("Solarmodule kommen aus dem Modulwerk.") : null),
            Sentences(
                T("Stellst du eins hin, kommt es aus dem Lager oder vom Hof einer Fabrik, egal wie weit sie weg ist. Ist gerade keins fertig, bleibt der Platz geplant."),
                w.HelperLevel > 0 ? T("Sobald es eins gibt, baut ein Gehilfe es auf oder du selbst, wenn du nah genug bist.") : T("Sobald es eins gibt und du nah genug bist, steht es dort.")),
            T("Reißt du eins ab, kommt es zurück ins Lager. Reißt du die Fabrik ab, behältst du auch alles, was auf ihrem Hof liegt."),
        ], EntityKind.Hall, EntityKind.BatteryWorks, EntityKind.ModuleWorks, EntityKind.MirrorWorks),

        Building(EntityKind.Furnace, w =>
        [
            T("Macht aus Eisenerz und Kohle Stahl, den man für Windräder braucht. Erz und Kohle kommen hinten hinein, der Stahl geht vorn über die Rutsche auf ein Band oder direkt in die Maschine davor."),
            T("Beides darf auf demselben Band kommen. Im Ofen hat jede Sorte ihren eigenen Platz. Ist er voll, wartet das Band, sobald diese Sorte vorn liegt."),
            T("Fehlt Erz oder Kohle, steht der Ofen still und raucht nicht mehr. Kommt zu wenig Strom an, schmilzt er langsamer."),
            Shown(w, EntityKind.Coker) ? T("Statt Kohle nimmt er auch Koks.") : null,
        ], EntityKind.Miner, EntityKind.Hall, EntityKind.ElectricFurnace, EntityKind.Pole),

        Building(EntityKind.Hall, w =>
        [
            T("Baut aus Stahl und Kupfererz Windräder. Die Teile kommen hinten hinein, fertige Windräder bleiben vorn auf dem Hof liegen, bis du sie aufstellst."),
            Shown(w, EntityKind.Turbine2) ? T($"Liegen Stahl, ein Generator und Rotorblätter bereit, baut sie ein großes Windrad. Es braucht {InEach(EntityKind.Turbine2, ItemType.Blade)} Rotorblätter, aber kein Kupfererz. Liegt kein Generator oder kein Rotorblatt da, wenn sie anfängt, baut sie ein kleines.") : null,
            T("Man sieht das Windrad in der Mitte wachsen. Fehlt zwischendurch ein Teil, macht die Halle später am selben Windrad weiter."),
            T($"Der Hof fasst {YardOf(EntityKind.Hall)} Stück. Ist er voll, wartet die Halle."),
        ], EntityKind.Furnace, EntityKind.Turbine, EntityKind.GeneratorWorks, "teile"),

        Building(EntityKind.GeneratorWorks, _ =>
        [
            T("Macht aus Stahl und Kupfererz Generatoren. Die Montagehalle baut sie in große Windräder ein."),
            T("Solange das Werk arbeitet, dreht sich der Generator auf seinem Gestell. Fehlt Stahl oder Kupfererz, bleibt er stehen, und später geht die Arbeit am selben Generator weiter."),
            T("Fertige gehen vorn über die Rutsche hinaus, auf ein Band oder direkt in die Maschine davor. Ist die Rutsche voll, wartet das Werk."),
        ], EntityKind.RotorWorks, EntityKind.Hall, EntityKind.Turbine2),

        Building(EntityKind.RotorWorks, _ =>
        [
            T($"Macht aus Stahl Rotorblätter. Jedes große Windrad braucht {InEach(EntityKind.Turbine2, ItemType.Blade)} davon."),
            T("Ein Blatt entsteht nach und nach unter der Presse. Fehlt Stahl, hält sie an und macht später am selben Blatt weiter. Kommt zu wenig Strom an, arbeitet sie langsamer."),
            T("Fertige Blätter gehen vorn über die Rutsche hinaus, auf ein Band oder direkt in die Maschine davor. Ist die Rutsche voll, wartet das Werk."),
        ], EntityKind.GeneratorWorks, EntityKind.Hall, EntityKind.Turbine2),

        Building(EntityKind.ElectricFurnace, _ =>
        [
            T("Macht aus Eisenerz Stahl, ganz ohne Kohle. Es geht genauso schnell wie im Schmelzofen, und aus derselben Menge Erz wird genauso viel Stahl."),
            T($"Die Hitze kommt allein aus Strom. Deshalb braucht er {Units.Power(WorksSpec.Of(EntityKind.ElectricFurnace)!.Kw)}, der Schmelzofen nur {Units.Power(WorksSpec.Of(EntityKind.Furnace)!.Kw)}."),
            T("Den Strom nimmt er auch, während er auf Erz wartet. Kommt weniger an, schmilzt er langsamer, ohne Strom steht er still."),
        ], EntityKind.Furnace, EntityKind.Hall, EntityKind.Pole),

        Building(EntityKind.CellWorks, _ =>
        [
            T("Macht aus Lithium und Kupfererz Zellen. Aus Zellen und Stahl entstehen Batterien."),
            T("Das Lithium fördert eine Mine, genau wie Kohle und Erz. Lithium und Kupfererz kommen hinten hinein, auch gemischt auf einem Band, und von beidem wird gleich viel verbraucht."),
            T("Fehlt eins davon, steht die Walze still. Das tut sie auch, wenn vorn die Rutsche voll ist und niemand die Zellen abnimmt."),
        ], EntityKind.Miner, EntityKind.BatteryWorks, EntityKind.Battery),

        Building(EntityKind.BatteryWorks, _ =>
        [
            T("Baut aus Stahl und Zellen Batterien. Fertige bleiben auf dem Hof liegen, bis du sie aufstellst."),
            T("Eine Batterie entsteht nach und nach, in der Mitte sieht man, wie weit sie ist. Stahl und Zellen werden dabei gleich schnell verbraucht. Fehlt eins davon, macht das Werk später an derselben Batterie weiter."),
            T($"Der Hof fasst {YardOf(EntityKind.BatteryWorks)} Batterien. Ist er voll, wartet das Werk."),
        ], EntityKind.CellWorks, EntityKind.Furnace, EntityKind.Battery, "teile"),

        Building(EntityKind.GlassFurnace, w =>
        [
            Shown(w, EntityKind.MirrorWorks) ? T("Schmilzt Quarzsand zu Glas. Das braucht man für Solarmodule und Spiegel.") : T("Schmilzt Quarzsand zu Glas. Das braucht man für Solarmodule."),
            T("Den Sand fördert eine Mine. Er kommt hinten hinein, das Glas geht vorn über die Rutsche auf ein Band oder direkt in die Maschine davor."),
            T("Kohle braucht er nicht, die Hitze kommt allein aus Strom. Den nimmt er auch, während er auf Sand wartet. Kommt weniger an, schmilzt er langsamer."),
        ], EntityKind.Miner, EntityKind.ModuleWorks, EntityKind.MirrorWorks, EntityKind.Pole),

        Building(EntityKind.ModuleWorks, w =>
        [
            T("Baut aus Glas und Kupfererz Solarmodule. Fertige bleiben auf dem Hof liegen, bis du sie aufstellst."),
            Shown(w, EntityKind.CrystalPuller) ? T("Liegt dazu ein Kristall bereit, wird daraus ein Kristallmodul. Liegt keiner da, wenn das Werk anfängt, baut es ein einfaches Solarmodul.") : null,
            T("Auf dem Tisch in der Mitte sieht man, wie weit das Modul ist. Fehlt etwas, bleibt der Greifarm stehen, und das Werk macht später am selben Modul weiter."),
            T($"Der Hof fasst {YardOf(EntityKind.ModuleWorks)} Module. Ist er voll, wartet das Werk."),
        ], EntityKind.GlassFurnace, EntityKind.Module, EntityKind.CrystalModule, "teile"),

        Building(EntityKind.MirrorWorks, _ =>
        [
            T("Baut aus Glas und Kupfererz Spiegel für den Sonnenturm. Fertige bleiben auf dem Hof liegen, bis du sie aufstellst."),
            T("Solange das Werk arbeitet, dreht sich der runde Tisch in der Mitte. Fehlt Glas oder Kupfererz, bleibt er stehen, und das Werk macht später am selben Spiegel weiter."),
            T($"Der Hof fasst {YardOf(EntityKind.MirrorWorks)} Spiegel. Je mehr dort liegen, desto voller sieht er aus. Ist kein Platz mehr, wartet das Werk."),
        ], EntityKind.GlassFurnace, EntityKind.Mirror, EntityKind.SunTower, "teile"),

        Building(EntityKind.SiliconFurnace, w =>
        [
            T("Macht aus Quarzsand und Kohle Silizium. Im Kristallzieher wachsen daraus Kristalle."),
            T("Sand und Kohle kommen hinten hinein, auch gemischt auf einem Band. Fehlt eins davon, steht der Ofen still."),
            T("Neben der Kohle braucht er viel Strom, auch während er auf Sand oder Kohle wartet. Kommt weniger an, schmilzt er langsamer."),
            Shown(w, EntityKind.Coker) ? T("Statt Kohle nimmt er auch Koks.") : null,
        ], EntityKind.CrystalPuller, EntityKind.Miner, EntityKind.Pole),

        Building(EntityKind.CrystalPuller, _ =>
        [
            T("Macht aus Silizium Kristalle. Im Modulwerk entstehen damit Kristallmodule."),
            T($"Ein Kristall wächst bei vollem Strom {Catalog.FirstOf(EntityKind.CrystalPuller).Seconds:0} Sekunden lang an einem Stück, zu sehen im hellen Fenster. Bekommt der Kristallzieher weniger als {WorksSpec.Of(EntityKind.CrystalPuller)!.LeastPower} % von seinem Strom, reißt der Kristall, und das Silizium darin ist verloren."),
            T("Nach einem Riss hängt im Fenster nur noch ein kleiner Rest, bis ein neuer Kristall beginnt."),
            T("Fehlt nur Silizium, reißt nichts. Der Kristall wartet und wächst weiter, sobald wieder welches da ist."),
        ], EntityKind.SiliconFurnace, EntityKind.ModuleWorks, EntityKind.CrystalModule, "netz"),
    ];
}
