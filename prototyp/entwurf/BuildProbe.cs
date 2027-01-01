using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Ebenen;
using Fabrik.Sim;
using Godot;
using Probe = Fabrik.Ebenen.Probe;

namespace Fabrik.Entwurf;

/// <summary>
/// Spielt den Versuch selbst durch, mit echten Mausklicks, Mausrad und Tasten, und macht Bilder.
/// --pruefen            alle Prüfungen, Ende mit 1 bei einem Fehler
/// --bilder=ordner      dazu oder allein: Bilder vom Bauen und vom Weg hinaus. Mit --fenster=1280x720 in einer anderen Größe
/// </summary>
sealed class BuildProbe(Baustelle p, Dictionary<string, string> args)
{
    int _ok, _bad;
    string? Folder => args.GetValueOrDefault("bilder") is { Length: > 0 } f ? f : null;

    public async Task Run()
    {
        try
        {
            p.GetWindow().Size = args.GetValueOrDefault("fenster")?.Split('x') is [var w, var h] ? new Vector2I(int.Parse(w), int.Parse(h)) : new Vector2I(1600, 900); // ohne Bildschirm ist das Fenster sonst quadratisch
            // Gezeichnet wird nur kurz vor jedem Bild, das spart auf Rechnern ohne Grafikkarte fast die ganze Zeit
            RenderingServer.RenderLoopEnabled = false; await Frames(3);
            p.Home(); while (!p.TownsReady) await Frames(2);
            if (!args.ContainsKey("pruefen")) await Tour(); else { await Check(); GD.Print($"{_ok} OK, {_bad} FEHLER"); }
        }
        catch (Exception e) { GD.PrintErr(e.ToString()); _bad++; }
        p.GetTree().Quit(_bad == 0 ? 0 : 1);
    }

    // ---- Werkzeug ----

    async Task Frames(int n, double delta = 1 / 60.0)
    {
        for (int i = 0; i < n; i++)
        {
            p.Frame(delta);
            if (RenderingServer.RenderLoopEnabled) await p.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); else await p.ToSignal(p.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
    async Task Arrive() { int n = 0; do await Frames(1, 1 / 20.0); while (p.Cam.Flying && ++n < 400); await Frames(2); }
    async Task Shot(string name)
    {
        if (Folder == null) return;
        RenderingServer.RenderLoopEnabled = true; await Frames(3); Directory.CreateDirectory(Folder); p.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Folder, name + ".png")); RenderingServer.RenderLoopEnabled = false;
    }
    void Push(InputEvent e) => p.GetViewport().PushInput(e, true);
    async Task Hover(Vector2 at) { Push(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Frames(1); }
    async Task Drag(Vector2 from, Vector2 to, int steps = 1, MouseButton button = MouseButton.Left)
    {
        Push(new InputEventMouseMotion { Position = from, GlobalPosition = from }); await Frames(1);
        Push(new InputEventMouseButton { Position = from, GlobalPosition = from, ButtonIndex = button, Pressed = true }); await Frames(1);
        for (int i = 1; i <= steps && from != to; i++) { var at = from.Lerp(to, i / (float)steps); Push(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = (to - from) / steps }); await Frames(1); }
        Push(new InputEventMouseButton { Position = to, GlobalPosition = to, ButtonIndex = button, Pressed = false }); await Frames(2);
    }
    Task Click(Vector2 at) => Drag(at, at);
    async Task Wheel(Vector2 at, int steps) { for (int i = 0; i < Math.Abs(steps); i++) { Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = steps > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 }); await Frames(1); } }
    async Task Press(Key k) { Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true }); Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false }); await Frames(1); }
    static IEnumerable<Node> All(Node n) => n.GetChildren().SelectMany(c => All(c).Prepend(c));
    /// <summary>Ein Knopf nach seiner Aufschrift. Bei den Werkzeugen steht sie in einer Zeile darin.</summary>
    Button? Find(string text)
    {
        var all = All(p.Ui).OfType<Button>().Where(b => b.IsVisibleInTree()).ToList(); // zuerst die Werkzeuge, denn auf dem Weg oben steht oft derselbe Name
        return all.FirstOrDefault(b => b.ToggleMode && All(b).OfType<Label>().FirstOrDefault()?.Text == text) ?? all.FirstOrDefault(b => b.Text == text);
    }
    async Task Push(string text) { var b = Find(text) ?? throw new InvalidOperationException($"Knopf fehlt: {text}"); if (b.Disabled) throw new InvalidOperationException($"Knopf ist aus: {text}"); await Click(b.GetGlobalRect().GetCenter()); }
    bool Says(string text) => All(p.Ui).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.Contains(text));
    void Is(string what, bool good, string seen = "") { if (good) _ok++; else _bad++; GD.Print($"{(good ? "OK    " : "FEHLER")} {what}{(seen == "" ? "" : $" ({seen})")}"); }
    BuildWorld W => p.World;
    Vector2 Screen(int plant, string path) { var (x, y, _, _) = p.Place(new Pick(Pick.Kind.Facility, plant, PartPath.Parse(path))); return p.Cam.ToScreen(x, y); }
    /// <summary>Eine Stelle in einem Hof, in Feldern.</summary>
    Vector2 Spot(int plant, int yard, double x, double y) { var v = p.View(plant)!; var (cx, cy) = Site.Corner(yard); return p.Cam.ToScreen(v.Corner.X + cx + x, v.Corner.Y + cy + y); }
    Vector2 Map((int x, int y) cell) => p.Cam.ToScreen((cell.x + 0.5) * Probe.CellTiles, (cell.y + 0.5) * Probe.CellTiles);
    void Seconds(int n) => W.Run(n * BuildWorld.TicksPerSecond);
    void UntilHour(int hour) { do W.Step(); while (Names.Clock(W.DayTick) != hour * 60); }
    async Task GoYard(int plant, int yard) { p.GoTo(new Pick(Pick.Kind.Facility, plant, PartPath.Whole.Child(yard))); await Arrive(); }

    // ---- Bilder ----

    async Task Tour()
    {
        await Shot("01-land-leer");
        p.Choose(new Pick(Pick.Kind.Facility, 1)); p.GoTo(Level.Region); await Arrive(); await Shot("02-gelaende-leer");
        await GoYard(1, 0); await Shot("03-hof-leer");
        foreach (var d in Sample.Charger(1, 0)) W.Do(d); W.Do(new(0, Act.Build, 1, Yard: 0, X: 26, Y: 4, Kind: Machine.Heater)); Seconds(2);
        await Push(Names.Of(Machine.Pump)); await Hover(Spot(1, 0, 24, 14)); await Shot("04-ladestation");
        await Push(T("Rohr")); var a = Spot(1, 0, 20.5, 10.5); await Hover(a); Push(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Left, Pressed = true }); await Hover(Spot(1, 0, 24.5, 10.5)); await Hover(Spot(1, 0, 26.5, 7.5)); await Shot("05-rohr-ziehen"); Push(new InputEventMouseButton { Position = a, GlobalPosition = a, ButtonIndex = MouseButton.Left, Pressed = false }); await Press(Key.Escape);
        W.Do(new(0, Act.Clear, 1, Yard: 0, X: 18, Y: 0, ToX: 32, ToY: 20));
        foreach (var d in Sample.Field(1, 1).Concat(Sample.Exchanger(1, 2))) W.Do(d); Seconds(60);
        await GoYard(1, 1); await Shot("06-speicherfeld"); await GoYard(1, 2); await Shot("07-waermeuebergabe");
        p.Choose(new Pick(Pick.Kind.Facility, 1)); p.GoTo(Level.Region); await Arrive(); await Shot("08-region"); await Push(T("Ladestation")); await Hover(Spot(1, 3, 16, 12)); await Shot("09-hof-kopieren"); await Press(Key.Escape);
        foreach (double zoom in new[] { 2.2, 1.4, 0.9, 0.55 }) { var (x, y) = Probe.Middle(Probe.First); p.Cam.JumpTo(x, y, zoom); await Shot("10-zoom-" + zoom.ToString(CultureInfo.InvariantCulture)); }
        p.GoTo(Level.Country); await Arrive(); await Shot("11-land-speicher");
        await Push(T($"Wärmespeicher {1}")); await Hover(Map((24, 22))); await Shot("12-land-setzen"); await Click(Map((24, 22))); await Press(Key.Escape);
        UntilHour(23); Seconds(5); await Shot("13-land-nacht"); await GoYard(1, 2); await Shot("14-nacht-hof"); await GoYard(1, 1); await Shot("15-nacht-tanks");
    }

    // ---- Prüfungen ----

    Tool _held;
    /// <summary>Führt einen Bauschritt so aus wie ein Mensch: Werkzeug anklicken, dann auf dem Hof klicken oder ziehen.</summary>
    async Task Play(Deed d)
    {
        _held = d.Type switch { Act.Build => new(Tool.Kind.Machine, d.Kind), Act.Pipe => new(Tool.Kind.Pipe), _ => new(Tool.Kind.Clear) };
        if (p.Tool != _held) await Push(_held.What switch { Tool.Kind.Machine => Names.Of(d.Kind), Tool.Kind.Pipe => T("Rohr"), _ => T("Abreißen") });
        if (d.Type == Act.Build) { double half = MachineSpec.Of(d.Kind).Size / 2.0; await Click(Spot(d.Plant, d.Yard, d.X + half, d.Y + half)); }
        else await Drag(Spot(d.Plant, d.Yard, d.X + 0.5, d.Y + 0.5), Spot(d.Plant, d.Yard, d.ToX + 0.5, d.ToY + 0.5), 3);
    }
    async Task Play(IEnumerable<Deed> all) { foreach (var d in all) await Play(d); await Press(Key.Escape); }
    string Seen => string.Join(" | ", All(p.Ui).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text));

    async Task Check()
    {
        var mid = new Vector2(800, 450); Estate One() => W.Find(1)!; Estate Two() => W.Find(2)!; var screen = new Rect2(0, 0, 1600, 900);
        await Frames(2);
        Is("Am Anfang gibt es ein leeres Gelände und sonst nichts zu setzen", W.Plants.Count == 1 && One().Design == Site.Empty && Find(T("Neues Gelände")) != null && Find(T($"Wärmespeicher {1}")) == null);
        Is("Gelände 1 liegt beim Start frei im Bild", p.Ui.Free.HasPoint(Screen(1, "")) && !p.Ui.Covers(Screen(1, "")), Screen(1, "").ToString());
        await Shot("p0-start");

        // 1. Mit dem Mausrad hinein bis auf einen Hof
        await Click(Screen(1, "")); var levels = new List<Level>(); bool seen = true;
        Is("Ein Klick wählt Gelände 1", p.Sel == new Pick(Pick.Kind.Facility, 1) && Says(T($"Gelände {1}")));
        p.Choose(new Pick(Pick.Kind.Facility, 1, PartPath.Parse("1")));
        for (int i = 0; i < 40 && p.Cam.Scale < 24; i++) { await Wheel(Screen(1, "1"), 1); if (levels.Count == 0 || levels[^1] != p.Cam.Level) levels.Add(p.Cam.Level); seen &= screen.HasPoint(Screen(1, "1")); }
        Is("Das Mausrad führt durch Land, Region und Fabrik, der Hof bleibt im Bild", levels.SequenceEqual([Level.Country, Level.Region, Level.Factory]) && seen, string.Join(", ", levels));

        // 2. Ladestation von Hand: erst ohne Rohre, dann angeschlossen
        await GoYard(1, 0); var port = Spot(1, 0, Yard.PortX + 0.5, Yard.PortY + 0.5); Is("Der ganze Hof samt Anschluss ist zu sehen", p.Ui.Free.Grow(8).HasPoint(Spot(1, 0, 0, 0)) && p.Ui.Free.Grow(8).HasPoint(Spot(1, 0, Yard.Width, Yard.Height)) && !p.Ui.Covers(port), $"{Spot(1, 0, 0, 0)} bis {Spot(1, 0, Yard.Width, Yard.Height)}");
        Is("Auf dem Hof selbst steht kein Knopf „Hier bauen“, in der Region schon", Find(T("Hier bauen")) == null); await Press(Key.Key2); await Arrive(); await Click(Spot(1, 0, 5, 5)); await Push(T("Hier bauen")); await Arrive(); Is("„Hier bauen“ führt auf diesen Hof", p.Cam.Level == Level.Factory && p.Sel.Path.ToString() == "1");
        int late = Enumerable.Range(0, BuildWorld.DayTicks / 100).Count(i => LevelWorld.SunAt(i * 100) > 0 && Names.Clock(i * 100) is < 360 or > 1260); Is("Sonnenstrom gibt es nur zwischen 6 und 21 Uhr", late == 0);
        long money = W.Coins; await Push(Names.Of(Machine.Heater)); await Drag(Spot(1, 0, 5.5, 4.5), Spot(1, 0, 14.5, 4.5), 6); var yard = One().Site.YardAt(0);
        Is("Ziehen setzt vier Erhitzer Wand an Wand", yard?.Count(Machine.Heater) == 4 && yard.Places == 4 && yard[3]!.Value.X - yard[0]!.Value.X == 9, yard?.Text ?? "nichts"); Is("Sie kosten zusammen 8.000 $", money - W.Coins == 8000L * BuildWorld.Coin);
        var before = One().Design; await Click(Spot(1, 0, 6, 5)); Is("Auf einer Maschine lässt sich nichts bauen", One().Design == before && p.Tool.What == Tool.Kind.Machine);
        await Push(Names.Of(Machine.Pump)); await Drag(Spot(1, 0, 6, 7), Spot(1, 0, 12, 7), 6); Is("Vier Pumpen stehen direkt darunter", One().Site.YardAt(0)!.Count(Machine.Pump) == 4, One().Site.YardAt(0)!.Text);
        await Drag(mid, mid + new Vector2(40, 10), 3, MouseButton.Right); Is("Mit der rechten Taste schieben legt das Werkzeug nicht weg", p.Tool.What == Tool.Kind.Machine); await GoYard(1, 0);
        Is("Die Tafel sagt, dass die Verbindung fehlt", Says(T($"{8} Maschinen haben keine Verbindung zum Anschluss unten am Rand.")), Seen); await Shot("p1-unverbunden");
        await Push(T("Rohr")); await Drag(Spot(1, 0, 6.5, 8.5), Spot(1, 0, 16.5, 24.5), 8); await Press(Key.Escape);
        Is("Ein gezogenes Rohr schließt alle an, die Ladestation lädt 1.000 MW", One().Site.YardAt(0)!.Own.Charge == 1000, One().Site.YardAt(0)!.Text); Is("Die Warnung ist weg, der Hof heißt Ladestation", !BuildUi.Limits(One().Site.YardAt(0)!).Any() && !Says(T($"{8} Maschinen haben keine Verbindung zum Anschluss unten am Rand.")) && Names.Of(One(), PartPath.Parse("1")) == T("Ladestation"));
        Is("Der erste Testschritt ist abgehakt", p.Steps.Done[0]); await Shot("p2-ladestation");

        // R dreht beim Ziehen den Knick
        await Push(T("Rohr")); foreach (bool turn in new[] { false, true })
        {
            var (here, there) = (Spot(1, 0, 20.5, 3.5), Spot(1, 0, 28.5, 8.5)); await Hover(here); Push(new InputEventMouseButton { Position = here, GlobalPosition = here, ButtonIndex = MouseButton.Left, Pressed = true }); await Hover(Spot(1, 0, 24.5, 3.5)); await Hover(there); if (turn) await Press(Key.R);
            Push(new InputEventMouseButton { Position = there, GlobalPosition = there, ButtonIndex = MouseButton.Left, Pressed = false }); await Frames(1); var bent = One().Site.YardAt(0)!; Is(turn ? "R dreht den Knick" : "Ein Rohr knickt erst am Ende der gezogenen Richtung", bent.PipeAt(28, 3) != turn && bent.PipeAt(20, 8) == turn && bent.PipeAt(20, 3) && bent.PipeAt(28, 8)); W.Do(new(0, Act.Clear, 1, Yard: 0, X: 19, Y: 0, ToX: 32, ToY: 12));
        }
        await Press(Key.Escape);

        // Ohne dritte und vierte Pumpe sagt die Tafel, was bremst. Ein Rechteck zum Abreißen, mit vollem Geld zurück
        money = W.Coins; await Play(new Deed(0, Act.Clear, 1, Yard: 0, X: 9, Y: 6, ToX: 12, ToY: 7)); await Press(Key.Escape);
        Is("Ein Rechteck reißt zwei Pumpen ab, das Geld kommt voll zurück", One().Site.YardAt(0)!.Count(Machine.Pump) == 2 && W.Coins - money == 1600L * BuildWorld.Coin); Is("Die Tafel nennt das schwächere Glied", Says(T($"{Names.Many(Machine.Heater)} schaffen {1000:#,0} MW, {Names.Many(Machine.Pump)} nur {500:#,0} MW.")), Seen);
        await Shot("p3-gebremst"); W.Do(new(0, Act.ClearYard, 1, Yard: 0)); await Frames(1);

        // 3. Der ganze Speicher Klick für Klick
        foreach (var (slot, all) in new[] { (0, Sample.Charger(1, 0)), (1, Sample.Field(1, 1)), (2, Sample.Exchanger(1, 2)) }) { await GoYard(1, slot); await Play(all); }
        var own = One().Design.Own; Is("Klick für Klick gebaut leistet er so viel wie der fertige im Spiel", own == new Ability(1000, 1000, 420_000, 1200) && One().Design.Cost == 40_000, $"{own}, {One().Design.Cost} $");
        Seconds(3); await Frames(2); Is("Er lädt sofort mit Sonnenstrom", One().Taken == 1000, $"{One().Taken} MW"); await Shot("p4-uebergabe");

        // 4. Region: ein eigener Hof als Element
        p.GoTo(new Pick(Pick.Kind.Facility, 1)); await Arrive(); Is("In der Region stehen genau die drei eigenen Höfe zur Wahl", W.YardDesigns().Count() == 3 && Find(T("Ladestation")) != null && Find(Names.Of(Machine.Heater)) == null);
        await Push(T("Speicherfeld")); await Hover(Spot(1, 3, 16, 12)); await Shot("p5-hof-setzen"); await Click(Spot(1, 1, 16, 12)); Is("Auf einen bebauten Hof geht es nicht", One().Design.Cost == 40_000);
        await Click(Spot(1, 3, 16, 12)); Is("Ein Klick setzt das Speicherfeld noch einmal, doppelt so viel Platz", One().Design.Own.Room == 840_000 && ReferenceEquals(One().Site.YardAt(3), One().Site.YardAt(1))); await Press(Key.Escape);
        Is("Der neue Hof ist gewählt", p.Sel.Path.ToString() == "4", p.Sel.Path.ToString()); await Push(T($"Hof räumen, {Names.Dollars(16_800)} zurück")); Is("Geräumt, alles wie vorher", One().Design.Cost == 40_000);

        await GoYard(1, 1); await Push(T("Noch einmal setzen")); bool kept = p.Tool == new Tool(Tool.Kind.Yard, default, 1, 1); await Arrive(); Is("„Noch einmal setzen“ führt vom Hof in die Region, das Speicherfeld in der Hand", kept && p.Cam.Level == Level.Region && p.Tool.What == Tool.Kind.Yard); await Press(Key.Escape);
        p.Choose(new Pick(Pick.Kind.Facility, 1)); await Frames(1); await Push(T("Noch einmal setzen")); await Arrive(); Is("Bei der ganzen Anlage führt es bis ins Land", p.Cam.Level == Level.Country && p.Tool == new Tool(Tool.Kind.Copy, default, 1)); await Press(Key.Escape);

        // 5. Land: aus dem Gelände ist ein Speicher geworden, man setzt ihn noch einmal
        await Press(Key.Key1); await Arrive(); Is("Auf der Landkarte heißt es jetzt Wärmespeicher 1", Names.Of(One()) == T($"Wärmespeicher {1}") && Find(T($"Wärmespeicher {1}")) != null);
        await Push(T($"Wärmespeicher {1}")); int plants = W.Plants.Count; var town = p.Map.Places[Probe.TownOfFirst]; await Click(Map((town.X, town.Y))); Is("Auf einer Stadt lässt sich nicht bauen", W.Plants.Count == plants); await Hover(Map((24, 22))); await Shot("p6-speicher-setzen");
        money = W.Coins; await Click(Map((24, 22))); Is("Ein Klick setzt ihn ein zweites Mal für 40.000 $", W.Plants.Count == 2 && Two().Design == One().Design && money - W.Coins == 40_000L * BuildWorld.Coin); await Press(Key.Escape);
        Seconds(3); await Frames(2); Is("Auch der zweite lädt sofort", Two().Taken == 1000, $"{Two().Taken} MW"); await Shot("p7-zwei-speicher");

        // 6. Jeder bleibt eigenständig
        await GoYard(1, 0); await Click(Screen(1, "1.6")); Is("Ein Klick auf die Maschine wählt Pumpe 3", p.Sel.Path.ToString() == "1.6" && Says(T($"Pumpe {3}")), p.Sel.Path.ToString()); await Push(T("Ausschalten")); Seconds(2); await Frames(2);
        Is("Pumpe aus: Speicher 1 lädt 750 MW, Speicher 2 weiter 1.000 MW", One().Taken == 750 && Two().Taken == 1000, $"{One().Taken} und {Two().Taken}");
        await Press(Key.Key1); await Arrive(); Is("Im Land sieht man es an Speicher 1", p.Shown == new Pick(Pick.Kind.Facility, 1) && Baustelle.Fault(One()) != null && Baustelle.Fault(Two()) == null); await Shot("p8-gestoert");
        await Push(T("Zur Ursache")); await Arrive(); Is("„Zur Ursache“ führt zu dieser Pumpe", p.Sel.Path.ToString() == "1.6" && p.Ui.Free.HasPoint(Screen(1, "1.6")));
        await GoYard(2, 0); await Click(Screen(2, "1.1")); await Push(T($"Abreißen, {Names.Dollars(2000)} zurück")); Is("Ein Abriss in Speicher 2 lässt Speicher 1 unberührt", Two().Design.Own.Charge == 750 && One().Design.Own.Charge == 1000);
        p.GoTo(new Pick(Pick.Kind.Facility, 2)); await Arrive(); await Push(T($"Umbauen wie Speicher {1} für {Names.Dollars(2000)}")); Is("Umbauen wie Speicher 1 kostet nur den Unterschied", Two().Design == One().Design);

        // 7. Speichern, woanders hin, laden
        await GoYard(1, 0); await Click(Screen(1, "1.6")); double cx = p.Cam.X, cy = p.Cam.Y, cs = p.Cam.Scale; await Press(Key.F5); ulong sum = BuildSave.Checksum(W); await Push(T("Einschalten")); W.Do(new(0, Act.Demolish, 2)); Seconds(20); p.Cam.JumpTo(2000, 2000, 1); await Frames(2); await Press(Key.F9); await Frames(2);
        Is("Nach dem Laden ist die Welt dieselbe, samt Blick und Wahl", BuildSave.Checksum(W) == sum && W.Plants.Count == 2 && p.Sel.Path.ToString() == "1.6" && Math.Abs(p.Cam.X - cx) < 0.01 && Math.Abs(p.Cam.Y - cy) < 0.01 && Math.Abs(p.Cam.Scale / cs - 1) < 1e-6);
        await Push(T("Einschalten")); Seconds(2); Is("Wieder eingeschaltet lädt er voll", One().Taken == 1000);

        // 8. Ein Werkzeug gilt nur auf seiner Ebene, und bauen kann nur, wer Geld hat
        await Push(T("Rohr")); await Press(Key.Key2); await Arrive(); Is("Beim Wechsel der Ebene legt man das Werkzeug weg", p.Tool.What == Tool.Kind.None);
        await Press(Key.Key1); await Arrive(); Is("Ohne Geld ist der Speicher nicht zu haben, ein Gelände schon", Find(T($"Wärmespeicher {1}")) is { Disabled: true } == W.Money < 40_000 && Find(T("Neues Gelände")) is { Disabled: false }, $"{W.Money} $");

        // 9. Durch die Nacht, dabei schaut die Kamera wild umher
        string start = p.Written(); var r = new Random(5); long from = W.Tick; await Shot("p9-vor-der-nacht");
        for (int i = 0; i < 120; i++) { p.Cam.JumpTo(r.NextDouble() * Probe.MapTiles.X, r.NextDouble() * Probe.MapTiles.Y, Math.Pow(2, r.NextDouble() * 9 - 2.5)); p.Choose(new Pick(Pick.Kind.Facility, 1 + r.Next(2), PartPath.Parse(new[] { "", "1", "2.1", "5", "3.2" }[r.Next(5)]))); W.Run(2 * BuildWorld.DayTicks / 120); await Frames(1); }
        ulong wild = BuildSave.Checksum(W); var calm = BuildSave.Read(start).World; calm.Run(W.Tick - from); Is("120 zufällige Blicke ändern an Strom, Inhalt und Geld nichts", BuildSave.Checksum(calm) == wild);
        Is("Zwei selbst gebaute Speicher bringen beide Städte durch die Nacht", W.QuietNights >= 1, $"{W.QuietNights} Nächte"); await Frames(2); Is("Alle fünf Testschritte sind abgehakt", p.Steps.Done.All(d => d), string.Join(", ", p.Steps.Done));
        UntilHour(23); p.Choose(new Pick(Pick.Kind.Facility, 1)); p.GoTo(Level.Country); await Arrive(); await Shot("p10-nacht");

        // 10. Die Kamera ohne Sprung
        p.Choose(Pick.None); var (fx, fy) = Probe.Middle(Probe.Second); p.Cam.JumpTo(fx, fy, 0.45); double off = 0; for (int i = 0; i < 70; i++) { await Wheel(mid, i < 35 ? 1 : -1); off = Math.Max(off, p.Cam.ToScreen(fx, fy).DistanceTo(mid)); } Is("Hinein und hinaus über derselben Stelle, nichts verrutscht", off < 1, $"höchstens {off:0.00} Punkte");

        // 11. Kein Text ragt hinaus oder fehlt, in beiden Sprachen und auf jeder Ebene
        W.Do(new(0, Act.Found, X: 20, Y: 20)); W.Do(new(0, Act.Build, 1, Yard: 4, X: 3, Y: 3, Kind: Machine.Boiler)); W.Do(new(0, Act.Build, 1, Yard: 5, X: 16, Y: 21, Kind: Machine.Pump)); W.Do(new(0, Act.Build, 1, Yard: 3, X: 15, Y: 21, Kind: Machine.Tank)); int third = W.Plants[^1].Id;
        foreach (string lang in Languages.Current == Fabrik.Sim.Language.German ? new[] { "English", "Deutsch" } : ["Deutsch", "English"])
        {
            await Push(lang); string bad = "";
            foreach (var (plant, path) in new[] { (1, ""), (2, ""), (2, "3"), (1, "1"), (1, "2"), (1, "3"), (1, "4"), (1, "5"), (1, "6"), (1, "1.1"), (1, "1.2"), (1, "2.1"), (1, "3.1"), (1, "3.2"), (1, "5.1"), (third, ""), (third, "1") }) foreach (double zoom in new[] { 0.42, p.NearRegion, p.NearYard }) { p.Choose(new Pick(Pick.Kind.Facility, plant, PartPath.Parse(path))); var (u, v, _, _) = p.Place(p.Sel); p.Cam.JumpTo(u, v, zoom); await Frames(2); bad += Clash($"{plant}:{path} bei {zoom:0.0}"); }
            foreach (var other in new[] { new Pick(Pick.Kind.Solar, 0), new Pick(Pick.Kind.Town, Probe.TownOfFirst), new Pick(Pick.Kind.Town, 1) }) { p.Choose(other); await Frames(2); bad += Clash(other.ToString()); }
            p.Choose(Pick.None); foreach (var (zoom, tools) in new[] { (0.42, new[] { new Tool(Tool.Kind.Found), new Tool(Tool.Kind.Copy, default, 1) }), (p.NearRegion, [new Tool(Tool.Kind.Yard, default, 1, 0)]), (p.NearYard, [new Tool(Tool.Kind.Machine), new Tool(Tool.Kind.Pipe), new Tool(Tool.Kind.Clear)]) }) { p.Cam.JumpTo(fx, fy, zoom); await Frames(1); foreach (var t in tools) { p.Hold(t); await Frames(2); bad += Clash(t.ToString()); } p.Hold(Tool.None); }
            var gone = PartPath.Parse("1.6"); foreach (var (path, zoom) in new[] { ("", 0.42), ("1", p.NearRegion), ("1.6", p.NearYard) }) { W.Do(new(0, Act.Switch, 1, gone)); p.Choose(new Pick(Pick.Kind.Facility, 1, PartPath.Parse(path))); p.Cam.JumpTo(fx, fy, zoom); await Frames(2); bad += Clash($"abgeschaltet {path}"); W.Do(new(0, Act.Switch, 1, gone, true)); }
            Is($"{lang}: alle Tafeln passen ins Fenster und überdecken sich nicht", bad == "", bad); foreach (var h in Enum.GetValues<Hindrance>()) foreach (var t in Enum.GetValues<Act>()) _ = Baustelle.Reason(new Ghost(new Deed(0, t), h));
            p.Choose(new Pick(Pick.Kind.Facility, 1)); p.Cam.JumpTo(fx, fy, 0.42); await Frames(2); await Shot("p11-" + lang);
        }
        Is("Zu jedem Text gibt es eine englische Fassung", Languages.Missing.Count == 0, string.Join(" | ", Languages.Missing));
        await Push(T("Von vorn")); Is("„Von vorn“ beginnt wieder mit einem leeren Gelände", W.Plants.Count == 1 && One().Design == Site.Empty && p.Steps.Done.All(d => !d));
    }
    string Clash(string where)
    {
        var boxes = All(p.Ui).OfType<PanelContainer>().Where(c => c.IsVisibleInTree()).Select(c => c.GetGlobalRect()).ToList(); string bad = "";
        foreach (var b in boxes) if (!new Rect2(-1, -1, 1602, 902).Encloses(b)) bad += $" {where}: ragt hinaus {b};";
        for (int i = 0; i < boxes.Count; i++) for (int j = 0; j < i; j++) if (boxes[i].Grow(-1).Intersects(boxes[j].Grow(-1))) bad += $" {where}: {boxes[i]} über {boxes[j]};";
        return bad;
    }
}
