using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Umriss beim Draufzeigen: Bänder, Kabel und Rohre übereinander, mit Kurven, Brücken, Splitter und Abzweigen.
public partial class DevTools
{
    void BuildRoutes()
    {
        Main.Saving = false; LearnOil(); Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        Pipes((19, 11), (19, 28)); Pipes((8, 26), (24, 26)); Pipes((22, 26), (22, 22), (25, 22)); // unter dem Band durch, über eine Leitung hinweg, und ein Abzweig
        Lay(8, 14,
            ">>>>v     ^    ",
            "    v     ^    ",
            ">>>>+>>>>>E>>>>",
            "    v     v    ",
            "    v<<<  v    ",
            "    v          ",
            "    >>>>       ");
        Wire(10, 11, 10, 23); Wire(8, 23, 20, 23); Wire(15, 23, 15, 21); Wire(12, 12, 12, 18); // über zwei Bänder, mit Abzweigen, und über die Brücke
        Main.View.TimeOfDay = 0.3f;
        for (int i = 0; i < 500; i++)
        {
            if (i % 14 == 0) foreach (var (x, y) in new[] { (8, 14), (8, 16), (15, 18) }) (Sim.At(x, y) as Belt)?.TryInsert(Sim, ItemType.Coal, ((Belt)Sim.At(x, y)!).Dir.Opposite(), 0, 0);
            Sim.Step();
        }
    }

    async Task PlaytestRoutes(string? to)
    {
        GetWindow().MousePassthrough = true; await Frames(3);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        BuildRoutes(); void Stand(double x, double y) { (Sim.Player.X, Sim.Player.Y) = (x, y); (Sim.Player.PrevX, Sim.Player.PrevY) = (x, y); }
        Stand(16.5, 21); Main.JumpTo(0.85f); await Frames(12);
        // Feld und dazu, wie viele Einheiten neben seiner Mitte die Maus steht
        async Task<string> Over(int x, int y, float dx = 0, float dy = 0)
        {
            Move(Main.GetCanvasTransform() * (WorldView.CellCenter(x, y) + new Vector2(dx, dy))); await Frames(3);
            return Main.View.Outlined is { } r ? $"{r.Kind} " + string.Join(" ", r.Pieces.Select(p => $"{p.On.X},{p.On.Y}").Order(StringComparer.Ordinal)) : "nichts";
        }
        static string Cells(string kind, params (int x0, int y0, int x1, int y1)[] parts) => $"{kind} " + string.Join(" ", parts.SelectMany(p =>
            from y in Enumerable.Range(p.y0, p.y1 - p.y0 + 1) from x in Enumerable.Range(p.x0, p.x1 - p.x0 + 1) select $"{x},{y}").Order(StringComparer.Ordinal));
        async Task Expect(string what, string cells, string? picture, params (int x, int y, float dx, float dy)[] at)
        {
            foreach (var (x, y, dx, dy) in at) { string got = await Over(x, y, dx, dy); Check($"{what} ({x}, {y})", got == cells); if (got != cells) GD.Print($"       gezeigt: {got}\n       richtig: {cells}"); }
            if (picture != null) await Picture(picture);
        }

        // Band
        string main = Cells("Belt", (8, 16, 17, 16)), under = Cells("Belt", (8, 14, 12, 14), (12, 15, 12, 19), (12, 20, 15, 20));
        await Expect("Band über die Brücke bis zum Splitter", main, "band", (8, 16, 0, 15), (12, 16, 20, -10), (16, 16, 0, 0));
        await Expect("Band unter der Brücke durch, um zwei Kurven, an der Einmündung vorbei", under, "band-unten", (12, 14, -15, 10), (12, 16, -20, 20), (12, 19, 0, 0), (14, 20, 0, 0));
        await Expect("Das einmündende Band für sich", Cells("Belt", (13, 18, 15, 18)), null, (14, 18, 0, 0));
        await Expect("Der Splitter für sich", Cells("Belt", (18, 16, 18, 16)), null, (18, 16, 0, 0));
        await Expect("Hinter dem Splitter ein eigenes Band", Cells("Belt", (19, 16, 22, 16)), null, (21, 16, 0, 0));

        // Kabel, auch wo es über Bändern und der Brücke liegt. Daneben trifft man das Band
        string cable = Cells("Cable", (10, 11, 10, 23));
        await Expect("Kabel über zwei Bänder bis zum Abzweig", cable, "kabel", (10, 12, 0, 0), (10, 16, 0, 0), (10, 21, 0, 0));
        await Expect("Kabel hoch über der Brücke", Cells("Cable", (12, 12, 12, 18)), "kabel-bruecke", (12, 13, 0, 0), (12, 16, 0, -20));
        await Expect("Zwischen zwei Abzweigen nur dieses Stück", Cells("Cable", (10, 23, 15, 23)), null, (13, 23, 0, 0));
        await Expect("Der Abzweig für sich", Cells("Cable", (15, 23, 15, 23)), null, (15, 23, 0, -15));

        // Rohr
        string down = Cells("Pipe", (19, 11, 19, 28)), along = Cells("Pipe", (8, 26, 22, 26));
        await Expect("Rohr unter dem Band und der anderen Leitung durch", down, "rohr", (19, 13, 0, 0), (19, 21, 0, 0), (19, 26, 0, 0));
        await Expect("Rohr über die andere Leitung hinweg bis zum Abzweig", along, "rohr-quer", (9, 26, 0, 0), (19, 26, -24, 0));
        await Expect("Vom Abzweig um die Kurve", Cells("Pipe", (22, 22, 22, 26), (23, 22, 25, 22)), null, (22, 24, 0, 0));

        // Wann er verschwindet
        await Expect("Auf freiem Feld nichts", "nichts", null, (26, 18, 0, 0));
        await Over(8, 16, 0, 15); Main.Select(Tool.Belt); await Frames(3); bool held = Main.View.Outlined == null; Main.Select(Tool.Demolish); await Frames(3);
        Check("Mit etwas in der Hand nichts", held && Main.View.Outlined == null && await Over(10, 16) == "nichts");
        // Abreißen trifft, worauf die Maus zeigt: auf dem Kabel das Kabel, daneben das Band
        await Picture("abriss-kabel"); bool wire = Main.DemolishTarget is Cable; await Over(10, 16, 20, 20); await Picture("abriss-band");
        Check("Das Abrisswerkzeug meint auf dem Kabel das Kabel und daneben das Band", wire && Main.DemolishTarget is Belt);
        Main.Select(Tool.None); Stand(9, 18); await Frames(20); // in Reichweite verschwindet es sofort
        async Task Away(int x, int y, float dx = 0, float dy = 0) { await Over(x, y, dx, dy); await Click(Main.GetCanvasTransform() * (WorldView.CellCenter(x, y) + new Vector2(dx, dy)), MouseButton.Right); await Frames(3); }
        string There() => $"{Sim.CableAt(10, 16)?.Kind} {Sim.At(10, 16)?.Kind}"; var turn = Sim.At(10, 16)!.Dir;
        string what = There(); await Away(10, 16); what += " | " + There(); await Away(10, 16); what += " | " + There(); Sim.TryPlace(EntityKind.Belt, 10, 16, turn); Sim.TryPlace(EntityKind.Cable, 10, 16, Dir.East); await Frames(3);
        await Away(10, 16, 20, 20); what += " | " + There(); Sim.TryPlace(EntityKind.Belt, 10, 16, turn); await Frames(3);
        Check($"Rechtsklick nimmt erst das Kabel, dann das Band, neben dem Kabel gleich das Band ({what})", what == "Cable Belt |  Belt |   | Cable " && There() == "Cable Belt");
        Stand(16.5, 21); await Frames(20); await Over(10, 16);
        Check("Danach wieder da", Main.View.Outlined?.Kind == EntityKind.Cable);
        Move(new Vector2(60, 40)); await Frames(3); Check("Über der Anzeige nichts", Main.View.Outlined == null);

        // Die Farben der Stufen bleiben, auch nachts und von Weitem
        SetStages("8,8,8,8"); await Over(10, 12); Main.View.TimeOfDay = 0.8f; await Frames(3); await Picture("nacht-kabel"); await Over(9, 16, 0, 15); await Picture("nacht-band");
        Main.JumpTo(0.45f); await Frames(8); await Over(9, 16, 0, 15); await Picture("weit");
        Stand(15, 17.7); Main.JumpTo(2.5f); await Frames(8); await Over(15, 16, 0, 10); await Picture("nah");
        Main.View.TimeOfDay = null;
    }
}
