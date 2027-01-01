using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Öl: Tiefpumpen, Rohre, Tanks, Ölkraftwerk, Kolonne, Dieselgeneratorfarm, Koker und Einpresssonde.
public partial class DevTools
{
    /// <summary>Wiese mit einem Ölfeld links oben und genug Verbrauch rechts. Erz muss von Anfang an daliegen, der Boden wird nur einmal gemalt.</summary>
    internal static World OilWorld(string what)
    {
        const int width = 128, height = 92;
        var p = what.Split(','); int[] start = p.Length > 2 ? p[2].Split('x').Select(int.Parse).ToArray() : [30, 14];
        var plan = CityPlans.Roll(1, 1)[0] with { GoalKw = 180_000 };
        var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (start[0], start[1]) }, [City.Square(width - 16, 40, plan)])
            { Money = 5_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        if (p[0].EndsWith("alle")) for (int i = 0; i < 8; i++) w.PutOre(ItemType.Oil, 3 + 8 * i, 3, 8);
        else { w.PutOre(ItemType.Oil, 4, 4, 7); w.PutCoal(6, 62, 6); }
        return w;
    }
    void LearnOil(bool all = true) { foreach (var t in all ? new[] { Tech.SmokeFilters, Tech.Blasting, Tech.Oil, Tech.Gas } : [Tech.SmokeFilters, Tech.Blasting, Tech.Oil]) Sim.Learn(t); }

    /// <summary>
    /// werk: Pumpen, Kolonne, Koker und Dieselgeneratorfarmen mit allem, was dazwischen gehört. stufe1: Pumpen, Rohre und Ölkraftwerke. alle: jede Maschine in
    /// allen vier Richtungen, dazu Rohre in jeder Form. leer: noch nichts erforscht. Hinter einem Komma die Uhrzeit von 0 bis 1, dahinter das Feld, auf dem man steht.
    /// </summary>
    void BuildOil(string what)
    {
        var p = what.Split(','); double time = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0.36;
        Main.Saving = false; Sim.LabsFree = true; Sim.Points = 2_000; Sim.GiveProbes(Probe.Red, 40);
        if (p[0] == "leer") return;
        LearnOil(); if (p[0] != "stufe1") Sim.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        while (Sim.LevelOf(Upgrade.CableCapacity) < 6 && Sim.TryBuy(Upgrade.CableCapacity)) { }
        Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        Action keep = () => { };
        if (p[0] == "alle") keep = BuildAllOil(); else if (p[0] == "stufe1") BuildFirstOil(); else BuildOilWorks();
        Sim.JumpTo(World.DayTicks + (long)(time * World.DayTicks) / 100 * 100);
        for (int i = 0; i < 300; i++) { keep(); Sim.Step(); }
    }

    /// <summary>Zieht eine Leitung von Ecke zu Ecke, so wie es die Maus täte: geradeaus über eine andere hinweg wird es eine Brücke.</summary>
    void Pipes(params (int x, int y)[] corners)
    {
        var (px, py) = (Sim.Player.X, Sim.Player.Y); // gebaut wird nur in der Nähe, danach steht die Figur wieder, wo sie war
        var (x, y) = corners[0]; Lay(x, y, Dir.East, PipeRules.Single);
        for (int i = 1; i < corners.Length; i++)
            while ((x, y) != corners[i])
            {
                var d = corners[i].x > x ? Dir.East : corners[i].x < x ? Dir.West : corners[i].y > y ? Dir.South : Dir.North;
                x += d.Dx(); y += d.Dy();
                Lay(x, y, d, (x, y) != corners[i] && Sim.PipeAt(x, y) != null && Sim.CanCross(x, y, d) ? PipeRules.Crossed : PipeRules.Drawn);
            }
        (Sim.Player.X, Sim.Player.Y) = (px, py);
        void Lay(int x, int y, Dir d, int how)
        {
            (Sim.Player.X, Sim.Player.Y) = (x + 0.5, y + 0.5);
            if (Sim.Do(CommandType.Plan, x, y, EntityKind.Pipe, d, how) != 1) GD.PrintErr($"Rohr passt nicht auf {x}, {y}");
        }
    }
    void Put(EntityKind kind, int x, int y, Dir d = Dir.East) { if (!Sim.TryPlace(kind, x, y, d)) GD.PrintErr($"{kind} passt nicht auf {x}, {y}"); }
    void Wire(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Sign(x1 - x0), dy = Math.Sign(y1 - y0), x = x0, y = y0;
        while (true) { if (Sim.CableAt(x, y) == null) Sim.TryPlace(EntityKind.Cable, x, y, dx != 0 ? Dir.East : Dir.South); if ((x, y) == (x1, y1)) return; x += dx; y += dy; }
    }

    void BuildFirstOil()
    {
        for (int i = 0; i < 4; i++) Put(EntityKind.Pump, i % 2 == 0 ? 5 : 8, 4 + 3 * (i / 2), i % 2 == 0 ? Dir.East : Dir.West);
        Pipes((7, 4), (7, 16), (30, 16)); Put(EntityKind.Tank, 18, 17); Put(EntityKind.Tank, 20, 17);
        for (int i = 0; i < 2; i++) { Put(EntityKind.OilPlant, 31, 11 + 4 * i); if (i == 0) Pipes((28, 16), (28, 12), (30, 12)); }
        Wire(34, 6, 34, 20); Wire(34, 20, 34, 43); Wire(34, 43, Sim.City.X - 1, 43);
        foreach (var (x, y) in new[] { (10, 7), (13, 12), (21, 14), (29, 14), (33, 9) }) Put(EntityKind.Pole, x, y);
        Sim.City.SetSteps(Sim.City.MaxSteps);
        for (int i = 0; i < 6_000; i++) Sim.Step();
    }

    void BuildOilWorks()
    {
        for (int i = 0; i < 4; i++) Put(EntityKind.Pump, i % 2 == 0 ? 5 : 8, 4 + 3 * (i / 2), i % 2 == 0 ? Dir.East : Dir.West);
        Pipes((7, 4), (7, 20), (19, 20)); Put(EntityKind.Tank, 14, 21);
        Put(EntityKind.Column, 20, 19); // Schweröl kommt bei 23, 21 heraus, Diesel bei 23, 19, Gas bei 21, 22
        Pipes((23, 19), (40, 19)); Put(EntityKind.Tank, 30, 17); Pipes((23, 21), (40, 21), (40, 40)); Put(EntityKind.Tank, 41, 30);
        for (int i = 0; i < 3; i++) { Pipes((36, 19), (36, 14 - 4 * i), (43, 14 - 4 * i)); Put(EntityKind.MotorHall, 44, 13 - 4 * i); }
        Put(EntityKind.OilPlant, 44, 35); Pipes((40, 36), (43, 36));
        Put(EntityKind.Coker, 28, 30); Pipes((40, 40), (25, 40), (25, 31), (27, 31)); Pipes((32, 31), (34, 31), (34, 19)); Belts(32, 33, Dir.East, 4); Put(EntityKind.Plant2, 36, 31);
        Put(EntityKind.Injector, 5, 9); Pipes((21, 22), (21, 24), (3, 24), (3, 10), (4, 10)); Pipes((29, 34), (29, 36), (21, 36), (21, 24));
        Wire(48, 4, 48, 43); Wire(39, 33, 47, 33); foreach (var b in Sim.Burners) Wire(b.X + 3, b.Y + 1, 47, b.Y + 1);
        Wire(48, 43, Sim.City.X - 1, 43);
        foreach (var (x, y) in new[] { (10, 6), (9, 12), (13, 18), (19, 17), (26, 18), (26, 26), (33, 24), (41, 26), (47, 30), (12, 16) }) Put(EntityKind.Pole, x, y);
        Put(EntityKind.Plant, 60, 60); var start = Sim.Plants[^1]; Wire(63, 61, 63, 44);
        Sim.City.SetSteps(Sim.City.MaxSteps);
        for (int i = 0; i < 9_000; i++) { start.Coal = Math.Max(start.Coal, i < 4_000 ? 10 : 0); Sim.Step(); }
    }

    /// <summary>Jede Maschine nach Osten, Süden, Westen und Norden, mit Rohren an jedem Anschluss, darunter jede Rohrform. Heraus kommt, was sie am Laufen hält.</summary>
    Action BuildAllOil()
    {
        EntityKind[] kinds = [EntityKind.Pump, EntityKind.Injector, EntityKind.OilPlant, EntityKind.MotorHall, EntityKind.Column, EntityKind.Coker];
        int[] rows = [4, 4, 14, 14, 24, 34];
        for (int k = 0; k < kinds.Length; k++)
            for (Dir d = 0; d <= Dir.North; d++)
            {
                int x = (k is 1 or 3 ? 34 : 4) + (int)d * (kinds[k] is EntityKind.Column or EntityKind.Coker ? 13 : 7), y = rows[k];
                Put(kinds[k], x, y, d); if (Sim.At(x, y) is not IPiped e) continue;
                foreach (var q in e.Ports) { int ax = q.X + q.Side.Dx(), ay = q.Y + q.Side.Dy(); Pipes((ax, ay), (ax + 2 * q.Side.Dx(), ay + 2 * q.Side.Dy())); }
                if (e is Burner b) { var (ox, oy) = World.OutputCell(x, y, 3, d); Wire(ox, oy, ox + d.Dx(), oy + d.Dy()); }
                if (kinds[k] == EntityKind.Coker) { var (ox, oy) = World.OutputCell(x, y, 4, d); Belts(ox, oy, d, 3); }
                var body = (Entity)e; Put(EntityKind.Pole, x + (d == Dir.West ? body.Size : -1), y + (d is Dir.South ? body.Size - 1 : -1));
            }
        // Rohre: Kreuzung, Brücke, Ring, T-Stücke, Tanks in jeder Lage und jeder Stoff in jeder Höhe
        int by = 45;
        Pipes((4, by), (10, by)); Pipes((7, by - 2), (7, by + 2)); Pipes((13, by - 1), (17, by - 1), (17, by + 2), (13, by + 2), (13, by - 1)); Pipes((15, by - 1), (15, by + 2)); Pipes((17, by), (20, by));
        Pipes((23, by), (29, by)); Pipes((26, by - 2), (26, by)); Pipes((26, by), (26, by + 2)); Put(EntityKind.Pipe, 32, by);
        Put(EntityKind.Tank, 36, by); Pipes((34, by), (35, by)); Pipes((38, by), (40, by)); Pipes((36, by - 2), (36, by - 1)); Pipes((36, by + 2), (36, by + 4)); Put(EntityKind.Tank, 42, by); Put(EntityKind.Tank, 44, by); Put(EntityKind.Tank, 42, by + 2);
        for (int f = 0; f < 4; f++)
            for (int level = 0; level < 4; level++)
            {
                int x = 4 + level * 13, y = by + 7 + f * 4;
                Pipes((x, y), (x + 8, y), (x + 8, y + 2)); Put(EntityKind.Tank, x + 9, y);
                Set(Sim.PipeAt(x, y)!.Main.Net, (Fluid)(f + 1), new[] { 0.05, 0.35, 0.7, 1 }[level]);
            }
        return () =>
        {
            foreach (var e in Sim.Pumps) if (e.Dir == Dir.North) Set(e.Ports[0].Net, Fluid.Crude, 1); else e.Ports[0].Net.Grams = 0;
            foreach (var e in Sim.Injectors) { e.Power = 100; Set(e.Ports[0].Net, Fluid.Gas, e.Dir == Dir.North ? 0 : 0.8); }
            foreach (var e in Sim.Burners) Set(e.Net, e.Kind == EntityKind.MotorHall ? Fluid.Diesel : e.Dir == Dir.South ? Fluid.Heavy : Fluid.Crude, e.Dir == Dir.North ? 0 : 0.8);
            foreach (var e in Sim.Refiners)
            {
                e.Power = 100; Set(e.Ports[0].Net, e.Kind == EntityKind.Coker ? Fluid.Heavy : Fluid.Crude, e.Dir == Dir.North ? 0 : 0.9);
                for (int o = 0; o < e.Spec.Out.Length; o++) if (e.Dir != Dir.North) Set(e.Ports[o + 1].Net, e.Spec.Out[o].Fluid, e.Dir == Dir.South && e.Spec.Out[o].Fluid == Fluid.Gas ? 1 : 0.3);
            }
            foreach (var e in Sim.Pumps) e.Power = 100;
        };
        static void Set(PipeNet net, Fluid f, double level) { net.Fluid = f; net.Grams = (long)(net.Room * level); }
    }

    /// <summary>Mit dem Rohr in der Hand von Feld zu Feld, die Maustaste bleibt unten.</summary>
    async Task DragPipes(params (int x, int y)[] corners)
    {
        Move(Screen(corners[0].x, corners[0].y)); await Frames(2);
        Mouse(Screen(corners[0].x, corners[0].y), MouseButton.Left, true); await Frames(2);
        foreach (var (x, y) in corners[1..]) { Move(Screen(x, y)); await Frames(3); }
    }
    async Task LayPipes(params (int x, int y)[] corners) { await DragPipes(corners); Mouse(Screen(corners[^1].x, corners[^1].y), MouseButton.Left, false); await Until(() => Sim.Orders.Count == 0, 10); await Frames(2); }

    /// <summary>Von der Forschung über die erste Pumpe bis zur Raffinerie, dann auf alles zeigen und klicken.</summary>
    async Task PlaytestOil()
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        async Task Group(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact(name).GetGlobalRect().GetCenter()); await Frames(3); }
        async Task Take(string group, string name) { await Group(group); await Reveal(name); await Click(CardAt(name)); await Frames(3); }
        World Fresh(string what) => Main.Sim = OilWorld(what);
        async Task Stand(double x, double y) { (Sim.Player.X, Sim.Player.Y) = (x, y); (Sim.Player.PrevX, Sim.Player.PrevY) = (x, y); await Frames(4); }
        var w = Sim;

        // Erforschen
        w.LabsFree = true; w.Points = 5_000; w.GiveProbes(Probe.Red, 100); w.Learn(Tech.Blasting); await Frames(3);
        await Group("Kraftwerke");
        Check("Vorher steht das Ölkraftwerk gesperrt da, mit dem Grund", FindLabel("Ölkraftwerk") != null && FindLabel("Erst erforschen: Öl") != null);
        var wide = GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.ThemeTypeVariation == UiTheme.Name && l.GetParent() is Button b && l.Position.X + l.GetMinimumSize().X > b.CustomMinimumSize.X - 6).Select(l => l.Text).ToList();
        Check($"Im Katalog passt jeder Name in seine Karte{string.Concat(wide.Select(n => $", {n} nicht"))}", wide.Count == 0);
        await Press(Key.Escape);
        await Stand(10.5, 8.5); Move(Screen(5, 8)); await Frames(3);
        Check("Auf dem Ölfeld steht, dass man es noch nicht braucht", FindLabel("Rohöl") != null && FindLabel("noch nicht zu gebrauchen") != null);
        await Press(Key.T); await Frames(3);
        await Click(new Vector2(590, FindExactLabel("Öl").Y)); await Frames(3);
        Check("Im Forschungsfenster gewählt", FindLabel("Ein neuer Brennstoff aus der Tiefe. Dazu Pumpen, Rohre, Tanks und das Ölkraftwerk.") != null);
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Until(() => w.Knows(Tech.Oil), 2); await Press(Key.Escape); await Frames(2);
        Check("Öl ist erforscht", w.Knows(Tech.Oil));
        Move(Screen(5, 8)); await Frames(3);
        Check("Jetzt nennt das Feld, was es auf Dauer hergibt", FindLabelWith("auf Dauer bis ") != null && FindLabel("noch nicht zu gebrauchen") == null);
        await Group("Fabriken"); Check("Die Raffinerie kommt erst, wenn genug Öl verbrannt ist", FindLabel("Raffinerie") != null && FindLabelWith("Rohöl verbrannt: 0 ") != null); await Press(Key.Escape);

        // Die erste Pumpe
        await Take("Rohstoffe", "Tiefpumpe");
        Check("Tiefpumpe liegt in der Hand", Main.Tool == Tool.Pump);
        Move(Screen(15, 6)); await Frames(3);
        Check("Neben dem Feld passt sie nicht, und es steht da, warum", !w.Fits(EntityKind.Pump, Main.Spot.X, Main.Spot.Y) && FindLabel("nur auf einem Ölfeld") != null);
        Move(Screen(6, 6)); await Frames(3);
        Check($"Auf dem Feld steht, was sie auf Dauer bringt: {FindLabelWith("auf Dauer ")?.Text}", w.Fits(EntityKind.Pump, Main.Spot.X, Main.Spot.Y) && FindLabelWith("auf Dauer ") != null && Main.TipRect.Size is { X: > 0, Y: < 104 });
        await Click(Screen(6, 6)); await Until(() => w.Pumps.Count == 1, 3);
        Move(Screen(8, 9)); await Frames(3);
        Check($"Bei der zweiten steht der Zuwachs: {FindLabelWith("mehr")?.Text}", FindLabelWith("alle Pumpen darauf zusammen ") != null && Main.TipRect.Size.Y < 120);
        await Press(Key.Q); await Look(w.Pumps[0], "kein Rohr am Auslass");

        // Rohre ziehen
        await Stand(12.5, 8.5);
        var pump = w.Pumps[0]; var port = pump.Ports[0]; int px = port.X + port.Side.Dx(), py = port.Y + port.Side.Dy();
        await Take("Kraftwerke", "Ölkraftwerk"); Move(Screen(15, 7)); await Frames(3); await Click(Screen(15, 7)); await Until(() => w.Burners.Count == 1, 3); await Press(Key.Q); await Frames(2);
        var plant = w.Burners[0]; var flange = plant.Ports[0];
        await Look(plant, "kein Rohr am Einlass");
        await Take("Verbindungen", "Rohr"); Check("Rohr liegt in der Hand", Main.Tool == Tool.Pipe);
        Move(Screen(px, py)); await Frames(3); Check("Es sagt, dass man ziehen soll", FindLabel("ziehen, um zu verbinden") != null);
        await LayPipes((px, py), (flange.X - 1, py), (flange.X - 1, flange.Y));
        Check($"Die Leitung verbindet Pumpe und Kraftwerk ({w.Pipes.Count} Rohre)", port.Net == flange.Net && w.PipeNets.Count(n => n.Tanks == 0) >= 1);
        await Press(Key.Q); await Look(plant, "kein Kabel");
        int count = w.Pipes.Count;
        // Quer darüber gezogen wird es eine Brücke, hineingezogen ein Abzweig
        await Take("Verbindungen", "Rohr"); int mid = px + 2;
        await LayPipes((mid, py - 2), (mid, py + 2));
        Check("Quer darüber entsteht eine Brücke", w.PipeAt(mid, py) is { IsBridge: true } b1 && b1.Over!.Net != b1.Main.Net && port.Net == flange.Net);
        await LayPipes((mid + 2, py - 2), (mid + 2, py));
        Check("Hineingezogen wird es ein Abzweig", w.PipeAt(mid + 2, py) is { IsBridge: false } b2 && w.PipeAt(mid + 2, py - 2)!.Main.Net == port.Net && b2.Joined == 13);
        await DragPipes((mid + 3, py - 2), (mid + 3, py), (mid + 3, py - 2)); Mouse(Screen(mid + 3, py - 2), MouseButton.Left, false); await Frames(5);
        Check("Zurückgezogen bleibt die Leitung, wie sie war", w.PipeAt(mid + 3, py) is { Links: 5 });
        // An einem Mast ist Schluss, dahinter geht es nicht heimlich weiter
        await Stand(mid + 0.5, py + 5.5); w.TryPlace(EntityKind.Pole, mid - 1, py + 4, Dir.East); await Frames(2);
        await LayPipes((mid - 3, py + 4), (mid + 1, py + 4));
        Check($"Am Mast hält die Leitung an und nennt ihn: {Main.View.LastPopup}", w.PipeAt(mid - 2, py + 4) != null && w.PipeAt(mid, py + 4) == null && w.PipeAt(mid + 1, py + 4) == null && !Main.Laying && Main.View.LastPopup == "Strommast im Weg");
        // Schräg über eine Leitung gezogen geht es auch erst einmal hinüber
        await Stand(mid + 3.5, py + 5.5); await LayPipes((mid + 1, py + 6), (mid + 6, py + 6));
        await LayPipes((mid + 3, py + 4), (mid + 3, py + 6), (mid + 6, py + 7));
        Check("Schräg darüber gibt auch eine Brücke", w.PipeAt(mid + 3, py + 6) is { IsBridge: true } slant && slant.Over!.Net != slant.Main.Net && w.PipeAt(mid + 6, py + 7)?.Main.Net == slant.Over.Net);
        // Hinter der Leiste unten entsteht nichts. Kommt man wieder hervor, hängt sich die Leitung an nichts, was man nicht sah
        await Stand(mid + 0.5, py + 5.5);
        await LayPipes((mid + 1, py + 6), (mid + 1, py + 7)); int laid = w.Pipes.Count;
        await DragPipes((mid - 1, py + 7)); var bar = GetViewport().GetVisibleRect().Size - new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 20); Move(bar); await Frames(3); bool still = Main.Laying && w.Pipes.Count == laid + 1;
        Move(Screen(mid - 3, py + 7)); await Frames(3); Mouse(Screen(mid - 3, py + 7), MouseButton.Left, false); await Frames(5);
        Check($"Über die Leiste und zurück zieht man einfach weiter ({w.Pipes.Count - laid} Rohre)", still && w.PipeAt(mid - 3, py + 7) != null);
        await Stand(12.5, 8.5);
        await Press(Key.Q); await Press(Key.X); await Click(Screen(mid, py + 1)); await Until(() => w.PipeAt(mid, py + 1) == null, 3); await Press(Key.Q);
        Check("Abreißen nimmt nur das Rohr", w.PipeAt(mid, py) is { IsBridge: true } && port.Net == flange.Net);

        // Tank, Kabel und Strom
        await Take("Verbindungen", "Tank"); Move(Screen(flange.X - 3, py + 1)); await Frames(3); Check("Tank nennt, was er fasst", FindLabel($"fasst {Units.Mass(PipeRules.TankRoom / 1000)}") != null);
        await Click(Screen(flange.X - 3, py + 1)); await Until(() => w.Tanks.Count == 1, 3); await Press(Key.Q); await Frames(2);
        Check("Der Tank hängt von selbst am Rohr darüber", w.Tanks[0].Node.Net == port.Net);
        Cables(plant.X + 3, w.City.X - 1, plant.Y + 1); for (int y = plant.Y + 1; y <= w.City.Y + 2; y++) w.TryPlace(EntityKind.Cable, w.City.X - 1, y, Dir.South);
        w.City.SetSteps(5); for (int i = 0; i < 1_500; i++) w.Step(); await Frames(5);
        Check($"Das Kraftwerk verbrennt Öl und die Stadt bekommt Strom ({w.OilKw} kW, {w.OilBurned} kg)", w.OilKw > 0 && w.City.SuppliedKw > 0 && w.OilBurned > 0 && FindLabelWith("Ölkraftwerke: ") != null);
        string Says(int free) => ContractsWindow.Sheet.Verdict(w, w.City, new Offer(13_000, 400, 13_000, false, false, free, 30_000, 13_000));
        Check($"Ohne Windrad spricht ein Vertrag nicht von Flaute: {Says(0)}", w.City.OnWind && w.Turbines.Count == 0 && Says(0) == $"Es fehlen {Units.Power(13_000)}" && Says(4_000) == $"Es fehlen {Units.Power(9_000)}");
        await Look(pump); await Look(plant); await Look(w.Tanks[0]); await Look(w.PipeAt(px + 1, py)!); await Look(w.PipeAt(mid, py)!);

        // Die ganze Raffinerie bei Tag und Nacht
        w = Fresh(""); await Frames(3); BuildOil("werk"); await Frames(5);
        Check($"Die Raffinerie läuft: Diesel {w.DieselKw} kW, Öl {w.OilKw} kW, Kohle {w.PlantsKw} kW, Stadt {w.City.SuppliedKw} kW", w.DieselKw > 50_000 && w.City.SuppliedKw > 70_000 && w.Refiners.All(r => r.GramsPerSecond > 0) && w.Injectors[0].GramsPerSecond > 0 && FindLabelWith("Öl und Diesel: ") != null);
        Entity[] Some() => [.. w.Pumps, .. w.Tanks, .. w.Burners, .. w.Refiners, .. w.Injectors, .. w.Plants, .. w.Pipes.Where(q => q.IsBridge)];
        foreach (var e in Some()) await Look(e);
        // In die Leitung zum Koker tropft es nur hindurch, dort darf nichts flackern
        foreach (var e in new Entity[] { w.Tanks[2], w.PipeAt(30, 21)!, w.Tanks[1], w.Refiners[1], w.Burners.First(b => b.Kind == EntityKind.OilPlant) })
        {
            var way = WorldView.CellCenter(e.X + 1, e.Y + 1) - Main.View.PositionOf(w.Player); Main.LookBy(way); await Frames(2); Move(Screen(e.X + e.Size / 2, e.Y + e.Size / 2)); await Frames(2);
            string last = Main.TipText, all = last; int changes = 0; for (int i = 0; i < 60; i++) { w.Step(); await Frames(1); if (Main.TipText != last) { changes++; last = Main.TipText; all += " | " + last; } }
            Check($"{Catalog.Of(e.Kind).Name} {e.X}, {e.Y}: die kurze Karte bleibt ruhig ({changes} Wechsel: {(all.Length > 200 ? all[..200] : all)})", Main.Pointed == e && changes <= 3);
            Main.LookBy(-way); await Frames(1);
        }
        await Look(w.Burners.First(b => b.Kind == EntityKind.OilPlant && b.AvailableKw == 0), "kein Schweröl übrig"); // das nimmt alles der Koker, so ist es gewollt
        Main.OpenOverview(Overview.Page.Power); await Frames(3);
        Check("Übersicht zeigt Öl und Diesel", FindLabel("Alle Quellen könnten liefern") != null && FindLabel("Strom aus Diesel") != null && FindLabel("Strom aus Öl") != null && FindLabel("Windstärke") == null);
        Main.OpenOverview(Overview.Page.Resources); await Frames(3);
        Check("Rohstoffe mit Rohöl und Koks", FindLabel("Rohöl gefördert") != null && FindLabel("Koks gemacht") != null);
        await Press(Key.Escape);
        w.JumpTo(w.Tick / World.DayTicks * World.DayTicks + World.DayTicks * 8 / 10); for (int i = 0; i < 300; i++) w.Step(); await Frames(5);
        Check($"Nachts läuft sie genauso ({w.DieselKw + w.OilKw} kW)", w.DieselKw + w.OilKw > 70_000);

        // Mit Rohren gehen zwei Stoffe nie zusammen
        var column = w.Refiners.First(r => r.Kind == EntityKind.Column); var diesel = w.PipeAt(26, 19)!; long was = diesel.Main.Net.Grams;
        await Stand(26.5, 22.5);
        Main.Select(Tool.Pipe); await Frames(2);
        await DragPipes((25, 19), (25, 20), (25, 21)); Mouse(Screen(25, 21), MouseButton.Left, false); await Frames(5);
        Check("Diesel lässt sich nicht in Schweröl ziehen", w.PipeAt(25, 19)!.Main.Net != w.PipeAt(25, 21)!.Main.Net && w.PipeAt(26, 19)!.Main.Net.Fluid == Fluid.Diesel);
        await Press(Key.Q);

        // Bauplan aus einem Stück
        w.Do(CommandType.SaveBlueprint, 17 * w.Width + 19, 24 * w.Width + 41); await Frames(2);
        var plan = w.Blueprints[^1]; var (gives, holds) = Catalog.About(w, plan);
        Check($"Bauplan: {gives}, {holds}, {Catalog.PriceOf([.. plan.Parts.Select(q => q.Kind)], w.CostOf(plan))}", gives.Contains("Diesel") && holds.Contains("Raffinerie"));
        await Group("Baupläne"); Check("Er steht im Katalog", FindLabel(gives) != null); await Press(Key.Escape);

        // Kabelwechsel an derselben Halle. Die beiden anderen Hallen bleiben getrennt.
        var halls = w.Burners.Where(b => b.Kind == EntityKind.MotorHall).ToArray();
        var motor = halls[0];
        async Task CheckMotor(bool connected)
        {
            for (int i = 0; i < 80; i++) w.Step();
            await Frames(3);
            if (connected) await Look(motor); else await Look(motor, "kein Kabel");
            var offset = WorldView.CellCenter(motor.X + 1, motor.Y + 1) - Main.View.PositionOf(w.Player);
            Main.LookBy(offset); await Frames(2);
            Move(Screen(motor.X + 1, motor.Y + 1)); await Frames(3);
            string output = Units.Power(motor.LoadKw, motor.MaxKw);
            Check($"Dieselgeneratorfarm Kabel={connected}, Leistung {output}, Hinweis {Main.TipText}",
                motor.HasUse == connected && (connected ? motor.LoadKw > 0 : motor.LoadKw == 0)
                && Main.Pointed == motor && (connected ? !Main.TipText.Contains("kein Kabel") : Main.TipText.Contains("kein Kabel"))
                && (Main.TipText.Contains(output) || FindLabel(output) != null));
            Main.LookBy(-offset); await Frames(2);
        }
        foreach (var h in halls) w.Remove(h.X + 3, h.Y + 1);
        await CheckMotor(false);
        Put(EntityKind.Cable, motor.X + 3, motor.Y + 1);
        await CheckMotor(true);
        w.Remove(motor.X + 3, motor.Y + 1);
        await CheckMotor(false);

        // Jede Maschine in vier Richtungen
        w = Fresh("alle"); await Frames(3); BuildOil("alle"); await Frames(5);
        Check($"Jede Maschine in vier Richtungen steht ({w.Refiners.Count + w.Burners.Count + w.Pumps.Count + w.Injectors.Count})", w.Refiners.Count == 8 && w.Burners.Count == 8 && w.Pumps.Count == 4 && w.Injectors.Count == 4);
        foreach (var e in w.Refiners.Concat<Entity>(w.Burners).Concat(w.Pumps).Concat(w.Injectors).Concat(w.Tanks).ToArray()) await Look(e);
        foreach (string group in new[] { "Rohstoffe", "Kraftwerke", "Fabriken", "Verbindungen" })
        {
            await Group(group); var cards = Cards();
            Check($"{group}: Alle Werte stehen auf ihren Karten ({cards.Count} Zeilen)", cards.Count > 4 && cards.All(c => c.card.Encloses(c.text)));
            foreach (var (text, card) in cards.Where(c => !c.card.Encloses(c.text)).Take(4)) GD.Print($"       {text} ragt aus {card}");
        }
        await Press(Key.Escape); await Frames(2);
        Check($"Kurze Karte und Fenster stimmen bei {_looked} Gebäuden", _looked > 60);
    }

    /// <summary>Baupläne aus der Raffinerie. „hand“ nimmt den letzten gleich in die Hand, sonst steht der Katalog offen.</summary>
    async Task OilPlans(string what)
    {
        int w = Sim.Width; void Save(int x0, int y0, int x1, int y1) => Sim.Do(CommandType.SaveBlueprint, y0 * w + x0, y1 * w + x1);
        Save(3, 3, 11, 13); Save(17, 16, 34, 25); Save(24, 29, 39, 41); Save(35, 4, 48, 16); Save(13, 18, 41, 26);
        await Frames(3);
        if (what == "hand") { Main.TakeBlueprint(Sim.Blueprints[^4]); Move(new Vector2(800, 380)); await Frames(3); return; }
        Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); Move(new Vector2(700, 60)); await Frames(5);
    }

    /// <summary>Auf einer echten Karte: Pumpen auf dem nächsten Ölfeld, daneben Tanks, Kraftwerke, Kolonne, Koker und Dieselgeneratorfarm.</summary>
    void BuildRegionOil()
    {
        LearnOil(); Sim.Money = 1_000_000_000; Sim.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        var (ox, oy) = (from y in Enumerable.Range(4, Sim.Height - 8) from x in Enumerable.Range(4, Sim.Width - 8) where Sim.OreAt(x, y) == ItemType.Oil orderby Math.Abs(x - Sim.StartX) + Math.Abs(y - Sim.StartY) select (x, y)).First();
        int n = 0;
        for (int y = oy - 12; y < oy + 12; y += 3) for (int x = ox - 12; x < ox + 12; x += 4) if (n < 6 && Sim.OilUnder(x, y).Cells == 4 && Sim.TryPlace(EntityKind.Pump, x, y, Dir.East)) n++;
        (int x, int y) Near(EntityKind k, int cx, int cy) => (from j in Enumerable.Range(cy - 16, 32) from i in Enumerable.Range(cx - 16, 32) where Sim.Fits(k, i, j) && Sim.OreAt(i, j) == ItemType.None orderby Math.Abs(i - cx) + Math.Abs(j - cy) select (i, j)).First();
        foreach (var (k, dx, dy) in new[] { (EntityKind.OilPlant, 14, 0), (EntityKind.OilPlant, 14, 4), (EntityKind.Tank, 12, 10), (EntityKind.Tank, 14, 10), (EntityKind.Column, 18, 10), (EntityKind.Coker, 24, 10), (EntityKind.MotorHall, 24, 2) })
            if (Near(k, ox + dx, oy + dy) is var (px, py)) Put(k, px, py);
        for (int x = ox - 6; x < ox + 20; x++) if (Sim.Fits(EntityKind.Pipe, x, oy + 8)) Sim.TryPlace(EntityKind.Pipe, x, oy + 8, (Dir)5);
        (Sim.Player.X, Sim.Player.Y) = (Sim.Player.PrevX, Sim.Player.PrevY) = (ox + 8, oy + 6);
        GD.Print($"Ölfeld bei {ox}, {oy} mit {Sim.FieldAt(ox, oy)?.Cells} Kacheln, {n} Pumpen, {Sim.OilFields.Count} Felder auf der Karte");
    }
}
