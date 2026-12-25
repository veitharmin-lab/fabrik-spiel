using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Splitter und Bandbrücke. Regeln in docs/baender.md.
public partial class DevTools
{
    /// <summary>Eine leere Wiese mit Stadt weit rechts.</summary>
    internal static World BeltWorld()
    {
        const int width = 112, height = 72;
        var plan = CityPlans.Roll(1, 1)[0] with { GoalKw = 180_000 };
        return new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (24, 16) }, [City.Square(width - 16, 40, plan)]) { Money = 5_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
    }

    /// <summary>&gt; v &lt; ^ sind Bänder, E S W N Splitter, + Brücken. Was sonst dasteht, bleibt frei.</summary>
    void Lay(int left, int top, params string[] rows)
    {
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (">v<^".IndexOf(rows[y][x]) is >= 0 and var b) Put(EntityKind.Belt, left + x, top + y, (Dir)b);
                else if ("ESWN".IndexOf(rows[y][x]) is >= 0 and var s) Put(EntityKind.Splitter, left + x, top + y, (Dir)s);
                else if (rows[y][x] == '+') Put(EntityKind.Crossing, left + x, top + y);
    }

    /// <summary>Legt auf jedes Band, das nichts bekommt, Ware: waagerecht Kohle, senkrecht Erz. every: jeder wievielte Tick.</summary>
    void FeedBelts(int every)
    {
        if (Sim.Tick % every != 0) return;
        foreach (var b in Sim.Belts)
            if (!Sim.Hands(b.X, b.Y, b.Dir) && !Sim.Hands(b.X, b.Y, b.Dir.Next()) && !Sim.Hands(b.X, b.Y, b.Dir.Next().Opposite()))
                b.TryInsert(Sim, b.Dir.Dy() == 0 ? ItemType.Coal : ItemType.IronOre, b.Dir.Opposite(), 0, 0);
    }

    /// <summary>alle: Splitter und Brücken in jeder Lage. werk: ein Kohleband versorgt drei Kraftwerke, ein Erzband läuft hinüber. Enden sind offen, dort staut es sich.</summary>
    void BuildBelts(string what)
    {
        Main.Saving = false; Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        int every = 6;
        if (what == "alle")
        {
            Lay(12, 8,
                "  ^        ^        ^        ^  ",
                "  ^        ^        ^        ^  ",
                ">>E>>    <<W<<    <<N>>    <<+>>",
                "  v        v        ^        v  ",
                "  v        v        ^        v  ");
            Lay(12, 15,
                "  v        v        v       v^v ",
                ">>+>>    <<+<<      v     >>+++>>",
                "  v        v      <<S>>     v^v ",
                "  v        v        v     <<+++<<",
                "                    v       v^v ");
            Lay(12, 22,
                "  ^  v     ^     ",
                ">>E>>+>>>  ^     ",
                "  v  v  >>>E>>>  ",
                "  >>>+>>>  v     ",
                "     v     >>+>> ",
                "     v       ^   ");
        }
        else
        {
            every = 5;
            foreach (int y in new[] { 9, 14, 19 }) Put(EntityKind.Plant, 24, y);
            Lay(12, 10,
                "    >>>v   >",
                "    ^  v    ",
                "    ^  v    ",
                "    ^  v    ",
                ">>>>>>>v    ");
            Clear(12, 10, 23, 24);
            Lay(12, 10,
                "      >>>>>>",
                "      ^  v  ",
                "      ^  v  ",
                "      ^  v  ",
                "      ^  v  ",
                ">>>>>>E>>+>>",
                "      v  v  ",
                "      v  v  ",
                "      v  v  ",
                "      v  v  ",
                "      >>>+>>",
                "         v  ",
                "         >>>");
            Clear(21, 11, 21, 11); Lay(21, 11, "v");
            Wire(27, 10, 27, 24); Wire(27, 24, Sim.City.X - 1, 24); Wire(Sim.City.X - 1, 24, Sim.City.X - 1, 43); Sim.City.SetSteps(Sim.City.MaxSteps);
            foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity / 2;
        }
        for (int i = 0; i < 700; i++) { FeedBelts(every); Sim.Step(); }
        long fed = Sim.Tick; GetTree().ProcessFrame += () => { if (Sim.Tick != fed) { fed = Sim.Tick; FeedBelts(every); } };
    }
}
