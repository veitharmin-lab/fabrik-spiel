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

    /// <summary>alle: Splitter und Brücken in jeder Lage. werk: ein Kohleband versorgt drei Kraftwerke, ein Erzband läuft quer hindurch. An offenen Enden staut es sich.</summary>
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
                "      >>>+>>");
            Belts(21, 21, Dir.South, 45); // das Erz fährt noch lange weiter
            Wire(27, 10, 27, 24); Wire(27, 24, Sim.City.X - 1, 24); Wire(Sim.City.X - 1, 24, Sim.City.X - 1, 43); Sim.City.SetSteps(Sim.City.MaxSteps);
            foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity / 2;
        }
        for (int i = 0; i < 700; i++) { FeedBelts(every); Sim.Step(); }
        long fed = Sim.Tick; GetTree().ProcessFrame += () => { if (Sim.Tick != fed) { fed = Sim.Tick; FeedBelts(every); } };
    }

    async Task PlaytestBelts(string? to)
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        var w = Sim; Clear(0, 0, w.City.X - 1, w.Height - 1);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        async Task Stand(double x, double y) { (w.Player.X, w.Player.Y) = (x, y); (w.Player.PrevX, w.Player.PrevY) = (x, y); await Frames(4); }
        async Task Take(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact("Verbindungen").GetGlobalRect().GetCenter()); await Frames(3); await Reveal(name); await Click(CardAt(name)); await Frames(3); }
        async Task Release((int x, int y) at) { Mouse(Screen(at.x, at.y), MouseButton.Left, false); await Frames(2); await Settle(); }
        async Task Settle() // zu jedem Bauplan hingehen, danach wieder hierher
        {
            var (x, y) = (w.Player.X, w.Player.Y);
            for (int i = 0; i < 60 && w.Orders.Count > 0; i++) { await Stand(w.Orders[0].X + 0.5, w.Orders[0].Y + 1.5); await Until(() => w.Orders.Count == 0, 0.2); }
            await Stand(x, y);
        }
        string At(int x, int y) => w.At(x, y) switch { null => ".", Belt b => ">v<^"[(int)b.Dir].ToString(), Splitter s => "ESWN"[(int)s.Dir].ToString(), Crossing c => "+", var e => e.Kind.ToString() };
        string Row(int x, int y, int n) => string.Concat(Enumerable.Range(x, n).Select(i => At(i, y)));
        string Column(int x, int y, int n) => string.Concat(Enumerable.Range(y, n).Select(i => At(x, i)));
        // Läuft hier etwas hindurch? Vorn hinein, hinten muss es ankommen
        bool Runs(int x0, int y0, int x1, int y1, ItemType what)
        {
            foreach (var b in w.Belts) if ((b.X, b.Y) == (x0, y0)) b.TryInsert(w, what, b.Dir.Opposite(), 0, 0);
            for (int i = 0; i < 1_000; i++) { w.Step(); if (w.At(x1, y1) is Belt end && end.Items.ToArray().Any(t => t.Type == what)) return true; }
            return false;
        }

        // Quer über ein Band gezogen wird es eine Brücke
        await Stand(24.5, 16.5);
        await Take("Förderband"); Check("Das Förderband liegt in der Hand", Main.Tool == Tool.Belt);
        await DragPipes((14, 12), (22, 12)); await Release((22, 12));
        Check($"Ein Band nach Osten: {Row(14, 12, 9)}", Row(14, 12, 9) == ">>>>>>>>>");
        long money = w.Money;
        await DragPipes((17, 9), (17, 12)); Check($"Auf dem Band steht, was geht: {Main.TipText}", Main.TipText.Contains("Loslassen: mündet ein") && Main.TipText.Contains("Weiterziehen: Brücke, 10 $") && Main.TipRect.Size.Y < 104);
        await Picture("1-quer-darauf");
        Move(Screen(17, 15)); await Frames(3); Check($"Dahinter ist der Hinweis weg: {Main.TipText}", !Main.TipText.Contains("Loslassen"));
        await Release((17, 15));
        Check($"Weitergezogen entsteht die Brücke: {Column(17, 9, 7)}, {Row(14, 12, 9)}", Column(17, 9, 7) == "vvv+vvv" && Row(14, 12, 9) == ">>>+>>>>>");
        Check($"Sie kostet, was dransteht ({money - w.Money} $)", money - w.Money == 6 * w.CostOf(EntityKind.Belt) + w.CostOf(EntityKind.Crossing) - w.CostOf(EntityKind.Belt));
        Check("Unten hindurch und oben hinüber läuft jedes für sich", Runs(17, 9, 17, 15, ItemType.IronOre) && Runs(14, 12, 22, 12, ItemType.Coal) && !((Belt)w.At(22, 12)!).Items.ToArray().Any(t => t.Type == ItemType.IronOre));

        // Losgelassen mündet es ein, wie bisher
        await DragPipes((20, 9), (20, 12)); await Release((20, 12));
        Check($"Losgelassen mündet es ein: {Column(20, 9, 4)}, {Row(14, 12, 9)}", Column(20, 9, 4) == "vvv>" && Row(14, 12, 9) == ">>>+>>>>>" && Runs(20, 9, 22, 12, ItemType.IronOre));
        await DragPipes((21, 9), (21, 12), (21, 10)); await Release((21, 10));
        Check($"Zurückgezogen bleibt die Linie: {Row(14, 12, 9)}", Row(14, 12, 9) == ">>>+>>>>>");

        // Ein Feld zu weit und wieder zurück: Die Brücke verschwindet, es mündet ein. Auch über zwei Linien hinweg
        await DragPipes((21, 9), (21, 12), (21, 13), (21, 12)); Check($"Wieder auf dem Band steht der Hinweis: {Main.TipText}", Main.TipText.Contains("Loslassen: mündet ein")); await Release((21, 12));
        Check($"Zu weit gezogen und zurück mündet es ein: {Column(21, 9, 6)}, {Row(14, 12, 9)}", Column(21, 9, 6) == "vvv>.." && Row(14, 12, 9) == ">>>+>>>>>" && Runs(21, 9, 22, 12, ItemType.IronOre));
        await DragPipes((18, 14), (18, 12), (18, 10), (18, 13)); await Release((18, 13));
        Check($"Bis vor das Band zurück bleibt nur das Stück davor: {Column(18, 9, 6)}, {Row(14, 12, 9)}", Column(18, 12, 3) == ">^^" && Row(14, 12, 9) == ">>>+>>>>>");
        // Steht dahinter etwas im Weg, führt keine Brücke dagegen
        Put(EntityKind.Pole, 15, 13); await DragPipes((15, 10), (15, 12)); string wall = Main.TipText; Move(Screen(15, 14)); await Frames(3); await Release((15, 14));
        Check($"Vor einem Mast mündet es ein: {Column(15, 10, 3)}, {Row(14, 12, 9)}, {wall}", wall == "mündet ein" && Column(15, 10, 3) == "vv>" && Row(14, 12, 9) == ">>>+>>>>>");

        // Mit einem Sprung der Maus über drei Linien, die in verschiedene Richtungen laufen
        foreach (int y in new[] { 18, 19, 21 }) for (int x = 14; x < 23; x++) Put(EntityKind.Belt, x, y, y == 19 ? Dir.West : Dir.East);
        await DragPipes((16, 23), (16, 16)); await Release((16, 16));
        Check($"Drei Linien in einem Zug: {Column(16, 16, 8)}", Column(16, 16, 8) == "^^++^+^^" && new[] { 18, 19, 21 }.All(y => w.At(16, y) is Crossing c && c.Under.Dir == Dir.North && c.Over.Dir == (y == 19 ? Dir.West : Dir.East)));
        Check("Hindurch läuft es auch", Runs(16, 23, 16, 16, ItemType.IronOre) && Runs(22, 19, 14, 19, ItemType.Coal) && Runs(14, 18, 22, 18, ItemType.Coal));
        await DragPipes((19, 22), (19, 21), (19, 20), (22, 20)); await Release((22, 20));
        Check($"Zwischen zwei Linien abbiegen geht: {Row(18, 20, 6)}", Row(18, 20, 6) == ".>>>>." && w.At(19, 21) is Crossing && w.At(19, 19) is Belt { Dir: Dir.West } && Runs(19, 22, 22, 20, ItemType.IronOre));

        // Noch einmal über dieselbe Brücke gezogen bleibt sie, nur die Richtung folgt
        await DragPipes((16, 16), (16, 23)); await Release((16, 23));
        Check($"Andersherum darüber gezogen: {Column(16, 16, 8)}", w.Crossings.Count == 5 && w.At(16, 18) is Crossing);

        // Anfang, Ende und Kurve einer Linie sind keine Brücke
        Clear(26, 8, 36, 24); for (int x = 27; x < 31; x++) Put(EntityKind.Belt, x, 12, Dir.East); Put(EntityKind.Belt, 31, 12, Dir.South); Put(EntityKind.Belt, 31, 13, Dir.South); Put(EntityKind.Belt, 31, 14, Dir.South);
        await DragPipes((31, 10), (31, 12)); bool bend = Main.Across == null; await Release((31, 12));
        await DragPipes((27, 10), (27, 12)); bool start = Main.Across == null; await Release((27, 12));
        Check($"An Kurve und Anfang mündet es nur ein: {Row(27, 12, 5)}", bend && start && Row(27, 12, 5) == ">>>>v" && Runs(27, 10, 31, 14, ItemType.IronOre) && Runs(31, 10, 31, 14, ItemType.Coal));
        await Stand(30.5, 16.5);

        // Reicht das Geld nicht, hört es davor auf
        w.Money = 5; await DragPipes((29, 11), (29, 12)); w.Money = 3; Move(Screen(29, 14)); await Frames(3); Mouse(Screen(29, 14), MouseButton.Left, false); await Frames(3);
        Check($"Zu wenig Geld: {Main.View.LastPopup}, {Row(27, 12, 5)}", Main.View.LastPopup.StartsWith("Brücke, es fehlen ") && Row(27, 12, 5) == ">>>>v" && w.At(29, 13) == null);
        w.Money = 5_000_000;

        // Weit weg ist es erst Bauplan, auch da kreuzen sich Bänder
        await Press(Key.Q); await Stand(30.5, 30.5); Clear(14, 24, 50, 40);
        await Take("Förderband"); w.Money = 5_000_000;
        await DragPipes((22, 28), (38, 28)); Mouse(Screen(38, 28), MouseButton.Left, false); await Frames(2);
        await DragPipes((36, 25), (36, 32)); Mouse(Screen(36, 32), MouseButton.Left, false); await Frames(2);
        bool far = w.Orders.Any(q => q.Kind == EntityKind.Crossing); await Settle();
        Check($"Auch durch geplante Bänder: {Column(36, 25, 8)}, {w.Orders.Count} offen", far && Column(36, 25, 8) == "vvv+vvvv" && w.Orders.Count == 0);
        await Press(Key.Q);

        // Splitter aus dem Katalog
        Clear(14, 24, 50, 40); await Stand(30.5, 30.5);
        for (int x = 24; x < 36; x++) Put(EntityKind.Belt, x, 28, Dir.West);
        await Take("Splitter"); Check("Der Splitter liegt in der Hand", Main.Tool == Tool.Splitter);
        while (Main.BuildDir != Dir.North) await Press(Key.R); Move(Screen(30, 28)); await Frames(3);
        Check($"Über dem Band dreht er sich von selbst mit: {Main.BuildDir}, {Main.TipText}", Main.BuildDir == Dir.West && Main.TipRect.Size is { X: > 0, Y: < 104 });
        await Picture("2-splitter-in-der-hand");
        await Click(Screen(30, 28)); await Until(() => w.Splitters.Count == 1, 3);
        Check($"Gesetzt ersetzt er das Band: {Row(28, 28, 5)}", Row(28, 28, 5) == "<<W<<");
        Move(Screen(26, 26)); await Frames(3); await Press(Key.R); var turned = Main.BuildDir; await Frames(3); Check($"R dreht ihn danach von Hand ({turned})", turned != Dir.West && Main.BuildDir == turned);
        await Press(Key.Q); await Frames(2);
        await Take("Förderband");
        await DragPipes((30, 28), (30, 25)); await Release((30, 25)); await DragPipes((30, 28), (30, 32), (26, 32)); await Release((26, 32));
        Check($"Vom Splitter weg gezogen: {Column(30, 25, 8)}, {Row(26, 32, 5)}", Column(30, 25, 8) == "^^^Wvvv<" && Row(26, 32, 5) == "<<<<<");
        await Press(Key.Q); var split = w.Splitters[0];
        for (int i = 0; i < 1_200; i++)
        {
            FeedBelts(16); w.Step();
            if (i % 40 == 0) foreach (var (x, y) in new[] { (24, 28), (30, 25), (26, 32) }) { var d = w.At(x, y)!.Dir; w.Remove(x, y); Put(EntityKind.Belt, x, y, d); } // hinten leeren
        }
        await Frames(3);
        Move(Screen(30, 28)); await Frames(3); Check($"Darauf zeigen: {Main.TipText}", Main.Pointed == split && Main.TipText.Contains("kg/s") && Main.TipRect.Size.Y < 104);
        await Picture("3-splitter-gezeigt");
        await Look(split);
        await Click(Screen(30, 28)); await Frames(3); await Picture("4-splitter-einzelheiten"); await Press(Key.Escape);
        double[] outs = [.. Enumerable.Range(0, 3).Select(i => w.RateOf(split.Out(i)))];
        Check($"Alle drei bekommen gleich viel: {string.Join(", ", outs.Select(o => Units.Rate(o)))}", outs.Min() > 0 && outs.Max() < outs.Min() * 1.35);

        // Auf eine Kurve gesetzt, zeigt der Eingang dorthin, wo es herkommt. Auch wenn man im selben Bild hinfährt und klickt
        for (int x = 33; x < 36; x++) Put(EntityKind.Belt, x, 25, Dir.West); for (int y = 25; y < 28; y++) Put(EntityKind.Belt, 32, y, Dir.South); for (int x = 33; x < 37; x++) Put(EntityKind.Belt, x, 31, Dir.East);
        await Stand(32.5, 28.5); await Take("Splitter"); Move(Screen(34, 31)); await Frames(3); var first = Main.BuildDir; await Click(Screen(32, 25)); await Until(() => w.At(32, 25) is Splitter, 3);
        Check($"Auf der Kurve liegt er richtig: {first}, dann {w.At(32, 25)?.Dir}", first == Dir.East && w.At(32, 25) is Splitter { Dir: Dir.West }); await Press(Key.Q); await Frames(2);
        Clear(31, 25, 36, 27); Clear(33, 31, 36, 31); await Stand(30.5, 30.5);
        // In der Pause gesetzt, weiß er schon, was anliegt
        await Press(Key.Space); await Take("Splitter"); await Click(Screen(30, 30)); await Until(() => w.At(30, 30) is Splitter, 2); await Press(Key.Q); Move(Screen(30, 30)); await Frames(3);
        Check($"In der Pause: {Main.TipText}", w.At(30, 30) is Splitter && !Main.TipText.Contains("kein Band")); await Press(Key.Space); await Frames(3);
        w.Remove(30, 30); Put(EntityKind.Belt, 30, 30, Dir.South);

        // Aus dem Katalog setzt man eine Brücke auch einzeln
        await Take("Bandbrücke"); Move(Screen(27, 28)); await Frames(3); Check($"Brücke in der Hand: {Main.TipText}", Main.Tool == Tool.Crossing && Main.TipRect.Size is { X: > 0, Y: < 104 });
        await Picture("5-bruecke-in-der-hand");
        await Click(Screen(27, 28)); await Until(() => w.At(27, 28) is Crossing, 3); await Press(Key.Q); await Frames(2);
        foreach (int x in new[] { 24, 25, 26, 28, 29 }) { w.Remove(x, 28); Put(EntityKind.Belt, x, 28, Dir.West); }
        Check($"Auf das Band gesetzt, es läuft weiter: {Row(24, 28, 7)}", w.At(27, 28) is Crossing { Over.Dir: Dir.West } && Runs(29, 28, 24, 28, ItemType.IronOre));
        Move(Screen(27, 28)); await Frames(3); Check($"Auf die Brücke zeigen: {Main.TipText}", Main.Pointed is Crossing && Main.TipRect.Size is { X: > 0, Y: < 104 });
        await Picture("6-bruecke-gezeigt");
        await Click(Screen(27, 28)); await Frames(2); Check("Ein Klick darauf zeigt, was auf dem Band fährt", Main.Detail is Crossing && FindLabel("führt zu") != null && Main.TipRect.Size.X == 0); await Click(Screen(27, 28)); await Frames(2); Check("Noch einer schließt es", Main.Detail == null);

        // Mit C aufnehmen, daneben setzen
        int splitters = w.Splitters.Count, crossings = w.Crossings.Count;
        await Press(Key.C); await Drag(new(26, 25), new(33, 32)); await Frames(5);
        Check("Als Bauplan aufgenommen", Main.Held is { } held && held.Parts.Any(p => p.Kind == EntityKind.Splitter) && held.Parts.Any(p => p.Kind == EntityKind.Crossing));
        await Press(Key.R); await Frames(2); Move(Screen(39, 29)); await Frames(3); await Picture("7-bauplan");
        await Click(Screen(39, 29)); await Press(Key.Q); await Settle(); await Frames(3);
        Check($"Gedreht gesetzt: {w.Splitters.Count} Splitter, {w.Crossings.Count} Brücken", w.Splitters.Count == splitters + 1 && w.Crossings.Count == crossings + 1);
        await Picture("8-bauplan-gesetzt");

        // Das Band direkt über einer Brücke trifft man in seiner Mitte, das Deck auch
        Put(EntityKind.Belt, 27, 27, Dir.South); await Frames(3); Move(Screen(27, 27)); await Frames(3); bool above = Main.Pointed is Belt { Y: 27 }; Move(Screen(27, 28) - new Vector2(0, 22)); await Frames(3);
        Check($"Band über der Brücke und Brücke lassen sich beide treffen: {Main.Pointed?.Kind}", above && Main.Pointed is Crossing); w.Remove(27, 27);

        // Abreißen
        await Stand(30.5, 30.5); await Press(Key.X); await Click(Screen(30, 28)); await Click(Screen(27, 28)); await Until(() => w.At(27, 28) == null && w.At(30, 28) == null, 3); await Press(Key.Q);
        Check($"Abgerissen: {Row(24, 28, 8)}", w.At(27, 28) == null && w.At(30, 28) == null);

        // Speichern und laden
        var again = SaveGame.Read(SaveGame.Write(w));
        Check("Gespeichert und geladen bleibt alles gleich", SaveGame.Write(again) == SaveGame.Write(w) && again.Splitters.Count == w.Splitters.Count && again.Crossings.Count == w.Crossings.Count);

        // Von Weitem
        BuildBelts("werk"); await Frames(3);
        for (int i = 0; i < 1_500; i++) { FeedBelts(5); w.Step(); }
        Check($"Ein Splitter versorgt drei Kraftwerke: {string.Join(", ", w.Plants.Select(p => p.LoadKw))} kW", w.Plants.Count == 3 && w.Plants.All(p => p.LoadKw > 2_000));
        await Stand(22.5, 17.5); await Frames(10); await Picture("9-werk");
    }
}
