using System.Collections.Generic;
using Fabrik.Sim;

namespace Fabrik;

public static partial class Atlas
{
    /// <summary>Bilder für Rohre, Tank und alles rund ums Öl. Reihenfolge der Lagen: ui/oel/anleitung_oel1.md und anleitung_oel2.md.</summary>
    public static class Oil
    {
        /// <summary>Index ist (int)Fluid.</summary>
        static readonly string[] Stuff = ["", "roh", "schwer", "diesel", "gas", "wasser", "reinwasser"];
        static Sprite[][] PerFluid(string name) => Many(Stuff.Length, f => f == 0 ? [] : Numbered($"{name}_{Stuff[f]}", 1));

        /// <summary>Ein Rohr in seiner Farbe: grau, für Wasser blau, für aufbereitetes Wasser hell.</summary>
        public sealed class PipeLook(string name)
        {
            /// <summary>Index sind die Seiten, an denen es weitergeht, ein Bit je Richtung.</summary>
            public readonly Sprite[] Pipe = Frames(name, 16);
            /// <summary>Gerades Rohr auf einem Sockel. Hier und bei den Gläsern: 0 = von Ost nach West, 1 = von Nord nach Süd.</summary>
            public readonly Sprite[] Saddle = [All[name + "_5b"], All[name + "_10b"]];
            /// <summary>Rohr an einem Flansch, der nach vorn zeigt. Sonst sähe man seinen Deckel.</summary>
            public readonly Sprite FrontJoint = All[name + "_anschluss_S"];
        }
        static readonly PipeLook[] Pipes = [new("rohr"), new("wasserrohr"), new("reinrohr")];
        static int ColorOf(Fluid f) => f switch { Fluid.Water => 1, Fluid.Pure => 2, _ => 0 };
        public static PipeLook PipeOf(Fluid f) => Pipes[ColorOf(f)];
        public static readonly Sprite[] PipeShadow = Many(16, i => All[$"rohr_{i}_schatten"]), SaddleShadow = [All["rohr_5b_schatten"], All["rohr_10b_schatten"]], Glass = [All["rohr_glas_5"], All["rohr_glas_10"]];
        /// <summary>[Richtung][Stoff][Füllstand 0 bis 2]</summary>
        public static readonly Sprite[][][] Inside = [PerFluid("rohr_glas_5"), PerFluid("rohr_glas_10")];
        static readonly Sprite[][] Bridges = Many(3, u => Many(3, o => All[$"rohr_bruecke_{"gwr"[u]}{"gwr"[o]}"]));
        /// <summary>Unten läuft es von Ost nach West, darüber von Nord nach Süd.</summary>
        public static Sprite Bridge(Fluid under, Fluid over) => Bridges[ColorOf(under)][ColorOf(over)];
        public static readonly Sprite BridgeShadow = All["rohr_bruecke_schatten"];
        /// <summary>[Seite] Flansch am Rand eines Kraftwerks, ein Feld groß.</summary>
        public static Sprite[] InletOf(EntityKind plant) => plant == EntityKind.Plant3 ? PureInlet : WaterInlet;
        static readonly Sprite[] WaterInlet = PerDir(d => All[$"wasseranschluss_{d}"]), PureInlet = PerDir(d => All[$"reinwasseranschluss_{d}"]);
        /// <summary>[Richtung][Stellung 0 bis 4] Zeiger am Manometer der Druckstation.</summary>
        public static readonly Sprite[][] Needle = PerDir(d => Numbered($"druckstation_{d}_druck", 1));

        public static readonly Sprite Tank = All["tank"], TankShadow = All["tank_schatten"];
        /// <summary>Das Dach schwimmt auf dem Inhalt, 0 = ganz unten.</summary>
        public static readonly Sprite[] TankRoof = Frames("tank_dach", 6);
        /// <summary>[Stoff][Stand 0 bis 4]</summary>
        public static readonly Sprite[][] TankGlass = PerFluid("tank_glas");

        /// <summary>Eine Anlage mit allen Lagen, die es für sie gibt. Was fehlt, ist leer.</summary>
        public sealed class Machine(string name, string run, string level)
        {
            static Sprite[][] Layer(string name, string layer, int from) => PerDir(d => layer == "" ? [] : Numbered($"{name}_{d}_{layer}", from));
            public readonly Sprite[] Body = PerDir(d => All[$"{name}_{d}"]), Shadow = PerDir(d => All[$"{name}_{d}_schatten"]);
            /// <summary>Feuer, flackert.</summary>
            public readonly Sprite[][] Glow = Layer(name, "glut", 1);
            /// <summary>Was sich beim Arbeiten bewegt.</summary>
            public readonly Sprite[][] Run = Layer(name, run, 0);
            /// <summary>Öl im Schauglas oder Koks in der Trommel.</summary>
            public readonly Sprite[][] Level = Layer(name, level, 1);
            /// <summary>Flamme auf dem dünnen Rohr, wenn das Gas nirgends hin kann.</summary>
            public readonly Sprite[][] Flame = Layer(name, "fackel", 0);
            /// <summary>Lampen unter dem Dach, an, solange sie Strom liefert.</summary>
            public readonly Sprite[]? Lamps = All.ContainsKey($"{name}_E_licht") ? PerDir(d => All[$"{name}_{d}_licht"]) : null;
        }
        public static readonly Dictionary<EntityKind, Machine> Machines = new()
        {
            [EntityKind.Pump] = new("tiefpumpe", "nick", ""), [EntityKind.OilPlant] = new("oelkraftwerk", "", "stand"), [EntityKind.Column] = new("kolonne", "", ""), [EntityKind.MotorHall] = new("motorenhalle", "lauf", ""),
            [EntityKind.Coker] = new("koker", "bohrer", "koks"), [EntityKind.Injector] = new("einpresssonde", "lauf", ""),
            [EntityKind.WellPump] = new("grundwasserpumpe", "lauf", ""), [EntityKind.ShorePump] = new("uferpumpe", "lauf", ""), [EntityKind.Booster] = new("druckstation", "lauf", ""), [EntityKind.Purifier] = new("wasseraufbereitung", "lauf", ""),
        };
    }
}
