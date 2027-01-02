using Fabrik.Sim;
using static OilTests;
using static WindTests;

/// <summary>Geplante Rohre, Tanks und Abrisse zusammen: Was angenommen wird, steht am Ende auch, und was nicht geht, sperrt nicht den Rest. Gehört zu Teil "aufbereitung".</summary>
static class PipePlanTests
{
    public static void Run(Action<string, bool, string> check) => TestParts.Run(check, Leftovers, Blocked, Marked, Over, Joins);

    /// <summary>Links Wasser, daneben ein Ölfeld, rechts eine fertige Stadt. Alles erforscht.</summary>
    static World Field()
    {
        const int width = 56, height = 40; var map = new MapData(width, height, 1, Biomes.Meadow) { Start = (20, 20) }; for (int i = 0; i < width * height; i++) if (i % width < 5) map.Cells[i] = Terrain.Water;
        var w = new World(width, height, 1, map, [City.Square(width - 9, height / 2 - 3, CityPlans.Of(0, 1) with { Type = CityTypes.Small })]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = 500, Wet = true, BlueprintsFree = true };
        foreach (var t in new[] { Tech.Waterworks, Tech.Purification, Tech.Blasting, Tech.Oil, Tech.Gas }) w.Learn(t);
        w.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock; w.PutOre(ItemType.Oil, 12, 8, 7); return w;
    }
    static void Stand(World w, double x, double y) => (w.Player.X, w.Player.Y) = (x, y);
    static bool Plan(World w, EntityKind k, int x, int y, Dir d = Dir.East, int how = 0) => w.Do(CommandType.Plan, x, y, k, d, how) != 0;
    /// <summary>Zieht in einer Zeile und sagt, wie viele Rohre gingen.</summary>
    static int Pull(World w, int from, int to, int y) { int n = 0; var d = to > from ? Dir.East : Dir.West; for (int x = from; x != to + d.Dx(); x += d.Dx(), n++) if (!Plan(w, EntityKind.Pipe, x, y, d, n == 0 ? PipeRules.Single : PipeRules.Drawn)) break; return n; }
    static void Build(World w, int level = 2) { w.HireForTest(level); Go(w, 6_000); }
    static string Open(World w) => $"{w.Orders.Count} offen {string.Join(", ", w.Orders.Select(o => $"{o.Kind} {o.X},{o.Y}"))}";

    /// <summary>Eine alte Leitung bekommt einen Tank und Diesel. Vorher lief Rohöl darin: Die Pumpe steht noch und ist nur vorgemerkt, oder sie ist weg und ein Rest steht in den Rohren.</summary>
    static void Leftovers(Checker Check)
    {
        string got = "";
        foreach (bool marked in new[] { true, false }) foreach (bool near in new[] { true, false }) foreach (int level in new[] { 1, 4 })
        {
            var w = Field(); Put<Pump>(w, EntityKind.Pump, 12, 9, Dir.East); Draw(w, (14, 10), (22, 10)); Go(w, 200); Put<Refiner>(w, EntityKind.Column, 30, 8, Dir.West); // Diesel bei (29, 10)
            if (!marked) { Stand(w, 12, 11); w.Do(CommandType.Remove, 12, 9); }
            if (near) Stand(w, 14, 22); else Stand(w, 24, 24);
            if (marked) w.Do(CommandType.Remove, 12, 9);
            bool tank = Plan(w, EntityKind.Tank, near ? 14 : 20, 11), line = Pull(w, 29, 23, 10) == 7 && Plan(w, EntityKind.Pipe, 22, 10, Dir.West, PipeRules.Drawn); int orders = w.Orders.Count; bool held = false;
            w.HireForTest(level); for (int i = 0; i < 6_000; i++) { w.Step(); held |= w.Orders.Any(o => w.Spoils(o) == Fluid.Crude); }
            if (!tank || !line || !held || w.Orders.Count > 0 || w.Tanks is not [var t] || t.Node.Net != w.PipeAt(29, 10)!.Main.Net || t.Node.Net.Fluid != Fluid.Diesel) got += $" {(marked ? "Pumpe vorgemerkt" : "Rest in den Rohren")}, Figur {(near ? "links" : "rechts")}, Stufe {level}: Tank {tank}, Leitung {line}, gewartet {held}, {orders} geplant, {Open(w)};";
        }
        Check("Geplante Rohre: Ein neuer Tank wartet, bis das alte Rohöl aus der Leitung ist, und die Dieselleitung wird fertig", got == "", got);
        {   // Ohne neuen Stoff in Sicht wartet nichts: Der Tank soll das Rohöl ja haben
            var w = Field(); Put<Pump>(w, EntityKind.Pump, 12, 9, Dir.East); Draw(w, (14, 10), (22, 10)); Go(w, 200); Stand(w, 18, 24); bool tank = Plan(w, EntityKind.Tank, 14, 11) && Pull(w, 23, 26, 10) == 4; Build(w);
            Check("Geplante Rohre: Ein Tank an der laufenden Rohölleitung wird einfach gebaut", tank && w.Orders.Count == 0 && w.Tanks[0].Node.Net is { Fluid: Fluid.Crude, Grams: > 0 }, Open(w));
        }
    }

    /// <summary>Ein Teil, das nie gebaut werden kann, sperrt nicht die ganze Leitung.</summary>
    static void Blocked(Checker Check)
    {
        {   // Eine Pumpe im Bauplan neben geplantem aufbereitetem Wasser bleibt weg, wie von Hand
            var w = Field(); Put<Booster>(w, EntityKind.Purifier, 10, 20, Dir.East); Put<WaterPump>(w, EntityKind.WellPump, 30, 30, Dir.East); int nr = w.Do(CommandType.SaveBlueprint, 30 * w.Width + 30, 31 * w.Width + 31); w.Remove(30, 30);
            Stand(w, 20, 32); int laid = Pull(w, 13, 20, 21), parts = w.Do(CommandType.PlaceBlueprint, 21, 20, default, Dir.East, nr - 1), far = w.Do(CommandType.PlaceBlueprint, 24, 20, default, Dir.East, nr - 1);
            bool branch = Plan(w, EntityKind.Pipe, 15, 22, Dir.South, PipeRules.Drawn); Build(w);
            Check("Baupläne: Neben geplanten Rohren passt nur, was auch von Hand passt", nr == 1 && laid == 8 && parts == 0 && far == 1 && branch && w.Orders.Count == 0, $"{laid} Rohre, {parts} und {far} Teile, Abzweig {branch}, {Open(w)}");
        }
        {   // Ein Bauplan, der selbst zwei Leitungen verbände: Das Teil dazwischen bleibt weg, der Rest geht
            var w = Field(); Put<WaterPump>(w, EntityKind.WellPump, 10, 20, Dir.East); Draw(w, (12, 21), (14, 21)); Put<Booster>(w, EntityKind.Purifier, 24, 20, Dir.West); Draw(w, (23, 21), (22, 21)); // vorn Wasser bis 14, hinten aufbereitetes ab 22
            Draw(w, (15, 30), (21, 30)); int nr = w.Do(CommandType.SaveBlueprint, 30 * w.Width + 15, 30 * w.Width + 21); foreach (int x in Enumerable.Range(15, 7)) w.Remove(x, 30);
            w.PipeAt(14, 21)!.Set(5); w.PipeAt(22, 21)!.Set(5); Stand(w, 18, 33); var plan = w.Blueprints[nr - 1]; var ends = new Blueprint([.. plan.Parts.Select((p, i) => i == 0 || i == plan.Parts.Length - 1 ? p with { Dir = (Dir)5 } : p)]);
            var fits = w.FitsOf(ends, 15, 21); Check("Baupläne: Verbände er zwei Wasser, bleibt nur ein Teil weg", fits.Count(f => f == PartFit.Blocked) == 1 && fits.Count(f => f == PartFit.Free) == 6 && w.FitsOf(ends, 15, 24).All(f => f == PartFit.Free), string.Join(" ", fits));
        }
        {   // Der Abriss ist zurückgenommen, jetzt kann ein Rohr nie gebaut werden. Am Tank daneben geht es trotzdem weiter
            var w = Field(); Put<Refiner>(w, EntityKind.Column, 30, 20); Stand(w, 22, 32); bool tank = Plan(w, EntityKind.Tank, 33, 21); w.Do(CommandType.Remove, 30, 20); bool pipe = Plan(w, EntityKind.Pipe, 33, 20); w.Do(CommandType.Cancel, 30, 20); Build(w); Stand(w, 24, 30);
            bool waits = w.Orders is [var o] && w.Mixes(o), beside = w.PipeClash(35, 22, Dir.East, 0) == null, plant = w.PlanClash(EntityKind.OilPlant, 35, 21, Dir.East) == null, second = Plan(w, EntityKind.Tank, 33, 23);
            Check("Geplante Rohre: Ein Rohr, das nie gebaut werden kann, hält den Rest der Leitung nicht auf", tank && pipe && waits && beside && plant && second, $"Tank {tank}, Rohr {pipe}, wartet {waits}, Rohr daneben {beside}, Ölkraftwerk {plant}, zweiter Tank {second}");
        }
    }

    /// <summary>Was zum Abriss vorgemerkt ist, zählt auch gleich daneben nicht mehr. Gebaut wird erst, wenn es weg ist.</summary>
    static void Marked(Checker Check)
    {
        string got = "";
        foreach (bool all in new[] { false, true })
        {
            var w = Field(); Put<WaterPump>(w, EntityKind.WellPump, 10, 20, Dir.East); Draw(w, (12, 21), (20, 21)); var port = OilRules.PortsAt(EntityKind.Purifier, 0, 0, Dir.West).First(p => p.Gives); int x = 21 - port.X, y = 21 - port.Y;
            Stand(w, 24, 31); bool before = w.PlanClash(EntityKind.Purifier, x, y, Dir.West) == null; w.Do(CommandType.Remove, 10, 20); if (all) for (int i = 12; i <= 20; i++) w.Do(CommandType.Remove, i, 21);
            bool now = Plan(w, EntityKind.Purifier, x, y, Dir.West); Build(w, 1); if (before || !now || w.Orders.Count > 0 || w.Boosters.Count != 1 || w.WaterPumps.Count != 0) got += $" {(all ? "alles" : "nur die Pumpe")} vorgemerkt: vorher {before}, jetzt {now}, {Open(w)};";
        }
        Check("Geplante Rohre: Eine vorgemerkte Pumpe stört auch den direkten Nachbarn nicht mehr", got == "", got);
        {   // In Reichweite stünde es sofort, neben der Pumpe, die noch läuft
            var w = Field(); Put<WaterPump>(w, EntityKind.WellPump, 10, 20, Dir.East); Draw(w, (12, 21), (20, 21)); var port = OilRules.PortsAt(EntityKind.Purifier, 0, 0, Dir.West).First(p => p.Gives); Stand(w, 22, 24); w.Do(CommandType.Remove, 10, 20);
            Check("Geplante Rohre: In Reichweite der Figur zählt, was jetzt noch dasteht", w.Orders.Count == 1 && w.PlanClash(EntityKind.Purifier, 21 - port.X, 21 - port.Y, Dir.West) != null);
        }
    }

    /// <summary>Hinüber über ein Rohr, das noch eine alte offene Seite hat.</summary>
    static void Over(Checker Check)
    {
        var w = Field(); Put<Pump>(w, EntityKind.Pump, 12, 9, Dir.East); Draw(w, (14, 10), (20, 10), (20, 26)); Draw(w, (20, 20), (23, 20)); for (int x = 21; x <= 23; x++) w.Remove(x, 20);
        Put<WaterPump>(w, EntityKind.WellPump, 26, 15, Dir.East); Draw(w, (25, 16), (21, 16), (21, 24)); Stand(w, 23, 20); int links = w.PipeAt(20, 20)!.Links;
        bool lies = w.LiesAcross(20, 20, Dir.West), into = w.PipeClash(20, 20, Dir.West, PipeRules.Drawn) == null, over = Plan(w, EntityKind.Pipe, 20, 20, Dir.West, PipeRules.Crossed); var p = w.PipeAt(20, 20)!;
        Check("Rohre: Auch über ein Rohr mit alter offener Seite kommt man mit einer Brücke, und nichts mischt sich", links == 11 && lies && !into && over && p.IsBridge && p.On(Dir.North).Net != p.On(Dir.East).Net && p.On(Dir.East).Net == w.PipeAt(21, 20)!.Main.Net, $"Seiten {links}, hinüber {over}, hinein {into}");
    }

    /// <summary>Vor einem geplanten Kraftwerk zieht man genauso in die Leitung hinein wie vor einem gebauten.</summary>
    static void Joins(Checker Check)
    {
        var got = new List<string>();
        foreach (bool built in new[] { true, false })
        {
            var w = Field(); var port = OilRules.PortsAt(EntityKind.Plant2, 0, 0, Dir.North).First(p => p.Side == Dir.West); int x = 25 - port.X, y = 20 - port.Y; if (built) Stand(w, 24, 22); else Stand(w, 14, 31);
            bool plant = Plan(w, EntityKind.Plant2, x, y, Dir.North); Stand(w, 14, 31); int down = 0; for (int i = 14; i <= 26; i++) if (Plan(w, EntityKind.Pipe, 24, i, Dir.South, i == 14 ? PipeRules.Single : PipeRules.Drawn)) down++;
            int across = Pull(w, 18, 23, 20); bool over = w.CanCross(24, 20, Dir.East) || w.LiesAcross(24, 20, Dir.East), last = Plan(w, EntityKind.Pipe, 24, 20, Dir.East, PipeRules.Crossed); Build(w); var net = w.Plants[0].Ports.First(p => p.Side == Dir.West).Net;
            got.Add($"{plant} {down} {across} {over} {last} {w.Orders.Count} {net == w.PipeAt(20, 20)!.Main.Net} {net == w.PipeAt(24, 15)!.Main.Net}");
        }
        Check("Geplante Rohre: Vor einem geplanten Kraftwerk entsteht keine Brücke, es hängt an beiden Leitungen", got[0] == got[1] && got[0] == "True 13 6 False True 0 True True", string.Join("; ", got));
    }
}
