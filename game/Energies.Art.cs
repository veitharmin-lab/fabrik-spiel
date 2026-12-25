using Fabrik.Sim;

namespace Fabrik;

public static partial class Atlas
{
    /// <summary>Bilder für Module, Spiegel und Sonnenturm. Reihenfolge der Lagen: ui/solar/anleitung_solar1.md und anleitung_solar2.md.</summary>
    public static class Sun
    {
        /// <summary>Ein Modul, drei Fassungen gegen Wiederholung. Je Seite liegt entweder eine Schiene zum Nachbarn oder ein staubiger Rand.</summary>
        public sealed class ModuleArt(string name)
        {
            public readonly Sprite[] Body = Frames(name, 3), Shine = Frames(name + "_glanz", 8);
            public readonly Sprite[] Rail = PerDir(d => All[$"{name}_schiene_{d}"]), Edge = PerDir(d => All[$"{name}_rand_{d}"]);
            public readonly Sprite Soot = All[name + "_russ"];
        }
        static readonly ModuleArt Plain = new("modul"), Crystal = new("kristallmodul");
        public static ModuleArt ModuleOf(EntityKind k) => k == EntityKind.CrystalModule ? Crystal : Plain;
        public static readonly Sprite ModuleShadow = All["modul_schatten"];

        /// <summary>Schiene am Wechselrichter, wo ein Modul anliegt, und so viele offene Klappen wie Last.</summary>
        public static readonly Sprite[] InverterRail = PerDir(d => All[$"wechselrichter_schiene_{d}"]), InverterLoad = Numbered("wechselrichter_last", 1);
        /// <summary>Turbinenrad auf dem Sandspeicher.</summary>
        public static readonly Sprite[] Wheel = Frames("sandspeicher_dampf", 4);

        /// <summary>[Himmelsrichtung, 0 = Osten, im Uhrzeigersinn in Sechzehnteln][0 steil, 1 flach]</summary>
        public static readonly Sprite[][] Mirror = Many(16, h => Many(2, n => All[$"spiegel_{h}_{n}"])), MirrorShadow = Many(16, h => Many(2, n => All[$"spiegel_{h}_{n}_schatten"]));
        /// <summary>Nach unten geklappt, nachts und ohne Turm.</summary>
        public static readonly Sprite MirrorDown = All["spiegel_nacht"], MirrorDownShadow = All["spiegel_nacht_schatten"];

        public static readonly Sprite Tower = All["sonnenturm"], TowerShadow = All["sonnenturm_schatten"];
        /// <summary>Licht im Kopf, 0 = aus bis 5 = hell. Dazu rieselnder Sand, das Becherwerk und die offenen Rutschen.</summary>
        public static readonly Sprite[] Head = Frames("sonnenturm_kopf", 6), Sand = Frames("sonnenturm_sand", 4), Lift = Frames("sonnenturm_lauf", 4), Spout = PerDir(d => All[$"sonnenturm_rutsche_{d}"]);
    }
}
