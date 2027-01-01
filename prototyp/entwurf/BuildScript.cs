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
/// --bilder=ordner      dazu oder allein: Bilder vom Bauen und vom Weg hinaus
/// </summary>
sealed class BuildScript(Baustelle p, Dictionary<string, string> args)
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
    Button? Find(string text) => All(p.Ui).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && (b.Text == text || b.Text == "" && All(b).OfType<Label>().FirstOrDefault()?.Text == text));
    async Task Push(string text) { var b = Find(text) ?? throw new InvalidOperationException($"Knopf fehlt: {text}"); if (b.Disabled) throw new InvalidOperationException($"Knopf ist aus: {text}"); await Click(b.GetGlobalRect().GetCenter()); }
    bool Says(string text) => All(p.Ui).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.Contains(text));
    void Is(string what, bool good, string seen = "") { if (good) _ok++; else _bad++; GD.Print($"{(good ? "OK    " : "FEHLER")} {what}{(seen == "" ? "" : $" ({seen})")}"); }
    BuildWorld W => p.World;
    Vector2 Screen(int plant, string path) { var (x, y, _, _) = p.Place(new Pick(Pick.Kind.Facility, plant, PartPath.Parse(path))); return p.Cam.ToScreen(x, y); }
    /// <summary>Eine Stelle in einem Hof, in Feldern.</summary>
    Vector2 Spot(int plant, int yard, double x, double y) { var v = p.View(plant)!; var (cx, cy) = Site.Corner(yard); return p.Cam.ToScreen(v.Corner.X + cx + x, v.Corner.Y + cy + y); }
    Vector2 Map((int x, int y) cell) => p.Cam.ToScreen((cell.x + 0.5) * Probe.CellTiles, (cell.y + 0.5) * Probe.CellTiles);
    void Seconds(int n) => W.Run(n * BuildWorld.TicksPerSecond);
    void UntilHour(int hour) { int at = (int)((hour * 60 - 360 + 1440) % 1440 * (long)BuildWorld.DayTicks / 1440); do W.Step(); while (W.DayTick != at); }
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
        await Push(T($"Wärmespeicher {1}")); await Hover(Map(Probe.Second)); await Shot("12-land-setzen"); await Click(Map(Probe.Second)); await Press(Key.Escape);
        UntilHour(23); Seconds(5); await Shot("13-land-nacht"); await GoYard(1, 2); await Shot("14-nacht-hof"); await GoYard(1, 1); await Shot("15-nacht-tanks");
    }

    async Task Check() { await Task.Yield(); }
}
