using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>
/// Spielt den Versuch selbst durch, mit echten Mausklicks und dem Mausrad, und macht Bilder.
/// --pruefen            alle Prüfungen, Ende mit 1 bei einem Fehler
/// --bilder=ordner      dazu oder allein: Bilder vom Weg hinein und hinaus. Mit --wege=name:x:y:zoom;… eigene Stellen
/// </summary>
sealed class ProbeScript(Ebenenprobe p, Dictionary<string, string> args)
{
    int _ok, _bad;
    string? Folder => args.GetValueOrDefault("bilder") is { Length: > 0 } f ? f : null;

    public async Task Run()
    {
        try
        {
            p.GetWindow().Size = new Vector2I(1600, 900); // ohne Bildschirm ist das Fenster sonst quadratisch
            // Gezeichnet wird nur kurz vor jedem Bild, das spart auf Rechnern ohne Grafikkarte fast die ganze Zeit
            RenderingServer.RenderLoopEnabled = false; await Frames(3);
            while (!p.TownsReady) await Frames(2);
            if (args.TryGetValue("wege", out var ways)) await Ways(ways);
            else if (!args.ContainsKey("pruefen")) await Tour();
            if (args.ContainsKey("pruefen")) { await Check(); GD.Print($"{_ok} OK, {_bad} FEHLER"); }
        }
        catch (Exception e) { GD.PrintErr(e.ToString()); _bad++; }
        p.GetTree().Quit(_bad == 0 ? 0 : 1);
    }

    // ---- Werkzeug ----

    async Task Frames(int n, double delta = 1 / 60.0, bool run = false)
    {
        for (int i = 0; i < n; i++)
        {
            if (run) p.Advance(delta);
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
    async Task Click(Vector2 at)
    {
        Push(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }); await Frames(1);
        Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false }); await Frames(2);
    }
    async Task Wheel(Vector2 at, int steps) { for (int i = 0; i < Math.Abs(steps); i++) { Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = steps > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 }); await Frames(1); } }
    async Task Press(Key k) { Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true }); Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false }); await Frames(1); }
    static IEnumerable<Node> All(Node n) => n.GetChildren().SelectMany(c => All(c).Prepend(c));
    Button? Find(string text) => All(p.Ui).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
    async Task Push(string text) { var b = Find(text) ?? throw new InvalidOperationException($"Knopf fehlt: {text}"); if (b.Disabled) throw new InvalidOperationException($"Knopf ist aus: {text}"); await Click(b.GetGlobalRect().GetCenter()); }
    bool Says(string text) => All(p.Ui).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.Contains(text));
    void Is(string what, bool good, string seen = "") { if (good) _ok++; else _bad++; GD.Print($"{(good ? "OK    " : "FEHLER")} {what}{(seen == "" ? "" : $" ({seen})")}"); }
    Vector2 Screen(int store, string path) { var (x, y, _, _) = p.Place(new Pick(Pick.Kind.Facility, store, PartPath.Parse(path))); return p.Cam.ToScreen(x, y); }
    void Seconds(int n) => p.World.Run(n * LevelWorld.TicksPerSecond);

    // ---- Bilder ----

    async Task Ways(string ways)
    {
        foreach (var w in ways.Split(';')) { var t = w.Split(':'); double N(int i) => double.Parse(t[i], CultureInfo.InvariantCulture); p.Cam.JumpTo(N(1), N(2), N(3)); if (t.Length > 4) while (p.World.DayTick < N(4) * LevelWorld.DayTicks) p.World.Step(); await Frames(3); await Shot(t[0]); }
    }

    async Task Tour()
    {
        Seconds(5);
        await Shot("01-land");
        var (x, y) = Probe.Middle(Probe.First); double s = p.Cam.Widest; int i = 2;
        foreach (double zoom in new[] { 0.35, 0.6, 1.0, 1.6, 2.6, 4.5, 8, 16, 32, 60 }) { p.Cam.JumpTo(x, y, zoom); await Shot($"{i++:00}-zoom-{zoom.ToString(CultureInfo.InvariantCulture)}"); }
    }

    // ---- Prüfungen ----

    async Task Check()
    {
        var mid = new Vector2(800, 450);
        LevelWorld W() => p.World; Facility One() => p.World.Find(1)!; Facility Two() => p.World.Find(2)!;
        Seconds(3); await Frames(3);
        Is("Beide Speicher laden von Anfang an", One().Taken == 1000 && Two().Taken == 1000, $"{One().Taken} und {Two().Taken} MW");

        // 1. Mit dem Mausrad vom Land bis zur Maschine, die Maus liegt irgendwo auf dem Speicher
        var at = Screen(1, "") + new Vector2(6, -8); Is("Im Land trifft die Maus Speicher 1", p.At(at) == new Pick(Pick.Kind.Facility, 1));
        await Click(at); Is("Ein Klick wählt Speicher 1, die Tafel zeigt ihn", p.Sel.Id == 1 && Says(T($"Wärmespeicher {1}")));
        await Shot("p1-land");
        var levels = new List<Level>(); bool seen = true; double before = 0;
        for (int i = 0; i < 40 && p.Cam.Scale < 34; i++)
        {
            await Wheel(at, 1); if (levels.Count == 0 || levels[^1] != p.Cam.Level) levels.Add(p.Cam.Level);
            var spot = Screen(1, ""); seen &= new Rect2(0, 0, 1600, 900).HasPoint(spot); before = spot.DistanceTo(mid);
        }
        Is("Das Mausrad führt durch Land, Region und Fabrik", levels.SequenceEqual([Level.Country, Level.Region, Level.Factory]), string.Join(", ", levels));
        Is("Speicher 1 bleibt dabei immer im Bild und rückt zur Mitte", seen && before < 120, $"{before:0} Punkte daneben");
        await Shot("p2-fabrik");

        // 2. Pumpe 3 ausschalten, wie ein Spieler: Ladestation ansehen, Maschine anklicken, Knopf drücken
        p.GoTo(new Pick(Pick.Kind.Facility, 1, PartPath.Parse("2"))); await Arrive();
        await Click(Screen(1, "2.3.2")); Is("Ein Klick auf die Maschine wählt Pumpe 3", p.Sel.Path.ToString() == "2.3.2" && Says(T($"Pumpe {3}")), p.Sel.Path.ToString());
        await Shot("p3-pumpe");
        string lack = T($"Lädt höchstens {750:#,0} statt {1000:#,0} MW.") + " " + T($"Grund: {T($"Pumpe {3}")} ({T("Ladestation")}) ist abgeschaltet."); int two = Two().Ability.Charge; await Push(T("Ausschalten")); Seconds(2); await Frames(2);
        Is("Speicher 1 lädt nur noch mit 750 MW", One().Taken == 750, $"{One().Taken} MW"); Is("Speicher 2 lädt unverändert mit 1.000 MW", Two().Taken == 1000 && Two().Ability.Charge == two, $"{Two().Taken} MW");
        await Shot("p4-pumpe-aus");

        // 3. Hinauszoomen: dieselbe Anlage, die Störung sichtbar, die Wahl gemerkt
        var still = p.Sel; await Wheel(new Vector2(820, 430), -34);
        Is("Nach dem Hinauszoomen sieht man das Land", p.Cam.Level == Level.Country); Is("Gewählt ist immer noch Speicher 1, die Pumpe bleibt gemerkt", p.Sel == still && p.Shown == new Pick(Pick.Kind.Facility, 1));
        Is("Speicher 1 ist noch im Bild", new Rect2(0, 0, 1600, 900).HasPoint(Screen(1, "")));
        Is("Die Tafel nennt den Grund", Says(lack), string.Join(" | ", All(p.Ui).OfType<Label>().Where(l => l.Text.Contains("750")).Select(l => l.Text)));
        await Shot("p5-land-gestoert");

        // 4. Speicher 2 anklicken: unversehrt. Dann zurück zur Ursache
        await Press(Godot.Key.Key1); await Arrive(); p.Cam.JumpTo(Probe.MapTiles.X / 2, Probe.MapTiles.Y / 2, 0); await Frames(2);
        await Click(Screen(2, "")); Is("Speicher 2 meldet keine Störung", p.Sel.Id == 2 && !Says(lack[..12]));
        await Click(Screen(1, "")); await Push(T("Zur Ursache")); await Arrive();
        Is("„Zur Ursache“ führt genau zu dieser Pumpe", p.Sel.Path.ToString() == "2.3.2" && p.Cam.Level == Level.Factory && new Rect2(300, 150, 1000, 600).HasPoint(Screen(1, "2.3.2")));

        // 5. Speichern, woanders hin, laden
        double cx = p.Cam.X, cy = p.Cam.Y, cs = p.Cam.Scale; await Press(Godot.Key.F5); ulong sum = LevelSave.Checksum(W()); long tick = W().Tick;
        await Push(T("Einschalten")); Seconds(30); p.Cam.JumpTo(2000, 2000, 1); await Frames(2); await Press(Godot.Key.F9); await Frames(2);
        Is("Nach dem Laden ist die Welt dieselbe", LevelSave.Checksum(W()) == sum && W().Tick == tick); Is("Die Pumpe ist wieder aus, nur sie", One().Changes.Count == 1 && One().Changes[0].Key.ToString() == "2.3.2" && Two().Changes.Count == 0);
        Is("Man schaut wieder auf dieselbe Stelle", Math.Abs(p.Cam.X - cx) < 0.01 && Math.Abs(p.Cam.Y - cy) < 0.01 && Math.Abs(p.Cam.Scale / cs - 1) < 1e-6 && p.Sel.Path.ToString() == "2.3.2");

        // 6. Einschalten, alles wie vorher
        await Push(T("Einschalten")); Seconds(2); await Frames(2); Is("Nach dem Einschalten lädt Speicher 1 wieder mit 1.000 MW", One().Taken == 1000 && One().Changes.Count == 0); Is("Die Störung ist von der Tafel verschwunden", !Says(T("Abgeschaltet.")));

        // 7. Anbauen macht ihn besser als geliefert
        p.GoTo(new Pick(Pick.Kind.Facility, 1, PartPath.Parse("2"))); await Arrive(); await Click(Screen(1, "2.5")); long money = W().Coins;
        Is("Der freie Platz lässt sich anklicken", p.Sel.Path.ToString() == "2.5", p.Sel.Path.ToString()); await Push(T($"Strang anbauen für {Names.Dollars(2800)}")); await Frames(2); Is("Ein fünfter Strang kostet 2.800 $ und hebt das Laden", One().Ability.Charge > 1000 && money - W().Coins == 2800L * LevelWorld.Coin, $"{One().Ability.Charge} MW");
        await Shot("p6-angebaut");

        // 8. Hinschauen ändert nichts: dieselbe Zeit mit wilder und mit ruhiger Kamera
        string start = p.Written(); var r = new Random(5);
        for (int i = 0; i < 120; i++) { p.Cam.JumpTo(r.NextDouble() * Probe.MapTiles.X, r.NextDouble() * Probe.MapTiles.Y, Math.Pow(2, r.NextDouble() * 9 - 2.5)); p.Choose(new Pick(Pick.Kind.Facility, 1 + r.Next(2), PartPath.Parse(new[] { "", "1", "2.1.1", "3.2" }[r.Next(4)]))); p.World.Run(47); await Frames(1); }
        ulong wild = LevelSave.Checksum(W()); var calm = LevelSave.Read(start).World; calm.Run(120 * 47); Is("120 zufällige Blicke ändern an Strom, Inhalt und Geld nichts", LevelSave.Checksum(calm) == wild);

        // 9. Die Kamera ohne Sprung: in kleinen Schritten hinein und hinaus bleibt die Mitte stehen
        p.Choose(Pick.None); var (fx, fy) = Probe.Middle(Probe.Second); p.Cam.JumpTo(fx, fy, 0.45); double off = 0;
        for (int i = 0; i < 70; i++) { await Wheel(mid, i < 35 ? 1 : -1); off = Math.Max(off, p.Cam.ToScreen(fx, fy).DistanceTo(mid)); } Is("Hinein und hinaus über derselben Stelle, nichts verrutscht", off < 1, $"höchstens {off:0.00} Punkte");

        // 10. Die Knöpfe unten bleiben beim gewählten Objekt
        p.Choose(new Pick(Pick.Kind.Facility, 2, PartPath.Parse("3.2.2")));
        foreach (var (name, level) in new[] { (T("Region"), Level.Region), (T("Fabrik"), Level.Factory), (T("Land"), Level.Country) }) { await Push(name); await Arrive(); Is($"Knopf „{name}“ zeigt Speicher 2, nicht Speicher 1", p.Cam.Level == level && new Rect2(100, 100, 1400, 700).HasPoint(Screen(2, "3.2.2"))); }

        // 11. Kein Text ragt hinaus oder fehlt
        foreach (string lang in Languages.Current == Language.German ? new[] { "English", "Deutsch" } : ["Deutsch", "English"])
        {
            await Push(lang); foreach (string path in new[] { "", "1", "2", "3", "1.4", "2.1.1", "2.5", "3.5" }) { p.Choose(new Pick(Pick.Kind.Facility, 1, PartPath.Parse(path))); p.Cam.JumpTo(fx, fy, 34); await Frames(2); foreach (var c in All(p.Ui).OfType<Control>().Where(c => c.IsVisibleInTree() && c is PanelContainer)) if (!new Rect2(-1, -1, 1602, 902).Encloses(c.GetGlobalRect())) Is($"{lang}: Tafel zu „{path}“ passt ins Fenster", false, c.GetGlobalRect().ToString()); }
            foreach (var other in new[] { new Pick(Pick.Kind.Solar, 0), new Pick(Pick.Kind.Town, Probe.TownOfFirst), new Pick(Pick.Kind.Town, 1) }) { p.Choose(other); await Frames(2); } // auch Solarfeld und Orte, angeschlossen und nicht
            var boxes = All(p.Ui).OfType<PanelContainer>().Where(c => c.IsVisibleInTree()).Select(c => c.GetGlobalRect()).ToList(); bool clash = false; for (int i = 0; i < boxes.Count; i++) for (int j = 0; j < i; j++) clash |= boxes[i].Grow(-1).Intersects(boxes[j].Grow(-1)); Is($"{lang}: Tafeln überdecken sich nicht", !clash);
            p.Choose(new Pick(Pick.Kind.Facility, 1)); await Frames(2); await Shot("p7-" + lang);
        }
        Is("Zu jedem Text gibt es eine englische Fassung", Languages.Missing.Count == 0, string.Join(" | ", Languages.Missing));
    }
}
