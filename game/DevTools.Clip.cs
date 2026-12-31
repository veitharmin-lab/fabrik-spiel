using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Szenen für den kurzen Film. Aufruf mit godot --write-movie szene.avi --fixed-fps 60 -- --laden=stand.json --clip=NAME
// Die Spielstände dafür baut tests -- szene. Alles läuft durch die echte Maus und Tastatur, nur der Mauszeiger wird gemalt.
public partial class DevTools
{
    Polygon2D? _cursor;
    Vector2 _at = new(800, 450);

    async Task Clip(string name)
    {
        GetWindow().MousePassthrough = true;
        Move(new Vector2(1100, 790)); // auf der Leiste, dort klappt nichts auf
        await RegionReady(); await Frames(10);
        string what = name.Split(':')[0], arg = name.Contains(':') ? name[(name.IndexOf(':') + 1)..] : "";
        GD.Print($"Szene ab Bild {Engine.GetFramesDrawn()}");
        switch (what)
        {
            case "bauen": await ClipBuild(arg); break;
            case "stadt": await ClipTown(); break;
            case "fahrt": { var p = arg.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); await Glide(new(p[0], p[1]), new(p[2], p[3]), p[4], p[5], p[6]); break; }
            case "bogen": { var p = arg.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); await Curve(new(p[0], p[1]), new(p[2], p[3]), new(p[4], p[5]), p[6], p[7], p[8]); break; }
            case "aufstellen": await ClipRaise(arg); break;
            case "karte": { var p = arg.Split(','); await ClipMap(int.Parse(p[0]), p[1]); break; }
            case "hinaus": { var p = arg.Split(','); await ClipOut(int.Parse(p[0]), int.Parse(p[1])); break; }
        }
        GD.Print($"Szene bis Bild {Engine.GetFramesDrawn()}");
        GetTree().Quit();
    }

    float CameraNow => Main.CameraZoom;
    static float Ease(float t) => t * t * (3 - 2 * t);

    /// <summary>Kamerafahrt von Feld zu Feld mit weichem Anfang und Ende, dabei den Zoom mitziehen.</summary>
    async Task Glide(Vector2 from, Vector2 to, float zoomFrom, float zoomTo, float seconds, Action? each = null)
    {
        int n = (int)(seconds * 60);
        for (int i = 0; i <= n; i++)
        {
            float t = Ease(i / (float)n); var at = from.Lerp(to, t);
            Look(at, zoomFrom * Mathf.Pow(zoomTo / zoomFrom, t));
            each?.Invoke();
            await Frames(1);
        }
    }
    /// <summary>Wie Glide, aber im Bogen an einem dritten Feld vorbei.</summary>
    async Task Curve(Vector2 from, Vector2 by, Vector2 to, float zoomFrom, float zoomTo, float seconds)
    {
        int n = (int)(seconds * 60); var bend = 2 * by - (from + to) / 2; // so geht der Bogen genau durch das Feld
        for (int i = 0; i <= n; i++)
        {
            float t = Ease(i / (float)n), u = 1 - t;
            Look(u * u * from + 2 * u * t * bend + t * t * to, zoomFrom * Mathf.Pow(zoomTo / zoomFrom, t));
            await Frames(1);
        }
    }
    Vector2 _viewed;
    void Look(Vector2 cell, float zoom)
    {
        var goal = WorldView.CellCenter((int)cell.X, (int)cell.Y) + new Vector2((cell.X - (int)cell.X) * WorldView.TileW, (cell.Y - (int)cell.Y) * WorldView.TileH) - Main.View.PositionOf(Sim.Player);
        Main.LookBy(goal - _viewed); _viewed = goal;
        Main.JumpTo(zoom);
    }

    // ---- Mauszeiger ----

    void ShowCursor()
    {
        var layer = new CanvasLayer { Layer = 120 };
        Vector2[] arrow = [new(0, 0), new(0, 22), new(5.2f, 17.4f), new(8.8f, 25.2f), new(12.4f, 23.6f), new(9, 16), new(16, 16)];
        _cursor = new Polygon2D { Polygon = arrow, Color = new Color(0.97f, 0.96f, 0.92f), Position = _at };
        _cursor.AddChild(new Line2D { Points = [.. arrow, arrow[0]], Width = 1.8f, DefaultColor = new Color(0.08f, 0.1f, 0.12f), JointMode = Line2D.LineJointMode.Round });
        layer.AddChild(_cursor); AddChild(layer);
    }
    async Task Reach(Vector2 goal, float seconds)
    {
        var from = _at; int n = Math.Max(1, (int)(seconds * 60));
        for (int i = 1; i <= n; i++) { Point(from.Lerp(goal, 1 - Mathf.Pow(1 - i / (float)n, 2.6f))); await Frames(1); }
    }
    void Point(Vector2 p) { _at = p; Move(p); if (_cursor != null) _cursor.Position = p; }
    async Task Tap(Vector2 p, float seconds) { await Reach(p, seconds); Mouse(p, MouseButton.Left, true); await Frames(3); Mouse(p, MouseButton.Left, false); await Frames(5); }
    async Task Pull(Vector2I from, Vector2I to, float there, float seconds)
    {
        await Reach(Screen(from.X, from.Y), there); Mouse(_at, MouseButton.Left, true); await Frames(2);
        await Reach(Screen(to.X, to.Y), seconds); Mouse(_at, MouseButton.Left, false); await Frames(4);
    }
    /// <summary>Gebäude in die Hand nehmen und drehen.</summary>
    async Task Take(Key key, Dir dir) { await Press(key); for (int i = 0; i < 4 && Main.BuildDir != dir; i++) await Press(Key.R); await Frames(2); }

    // ---- Szenen ----

    /// <summary>Baut mit der Maus nach, was im zweiten Spielstand schon steht: Minen, Band, Kraftwerk, Mast, Kabel.</summary>
    async Task ClipBuild(string goal)
    {
        var want = SaveGame.Read(System.IO.File.ReadAllText(goal));
        ShowCursor();
        var belts = want.Belts.OrderBy(b => b.X).ToList(); var plant = want.Plants[0];
        if (belts[0].Dir == Dir.West) belts.Reverse();
        await Frames(20);
        await Take(Key.Key2, want.Miners[0].Dir);
        foreach (var m in want.Miners.OrderBy(m => m.Dir).ThenBy(m => m.X)) { while (Main.BuildDir != m.Dir) await Press(Key.R); await Tap(Screen(m.X, m.Y), 0.42f); }
        await Press(Key.Q); await Press(Key.Key1);
        await Pull(new(belts[0].X, belts[0].Y), new(belts[^1].X, belts[^1].Y), 0.45f, 0.7f);
        await Press(Key.Q); await Take(Key.Key3, plant.Dir);
        await Tap(Screen(plant.X, plant.Y), 0.5f);
        await Press(Key.Q); await Press(Key.Key5);
        foreach (var p in want.Poles) await Tap(Screen(p.X, p.Y), 0.45f);
        await Until(() => Sim.Plants.Count > 0, 3);
        foreach (var p in Sim.Plants) p.Coal = 12; // die Kohle, mit der man es von Hand anheizt
        await Press(Key.Q); await Press(Key.Key4);
        // Kabel in geraden Stücken ziehen
        var wire = want.Cables.Select(c => new Vector2I(c.X, c.Y)).ToList();
        var line = new List<Vector2I>(); var at = wire.OrderBy(c => Math.Abs(c.X - plant.X - 1) + Math.Abs(c.Y - plant.Y - 1)).First();
        while (true) { line.Add(at); wire.Remove(at); int i = wire.FindIndex(c => (c - at).LengthSquared() == 1); if (i < 0) break; at = wire[i]; }
        var turns = line.Where((c, i) => i == 0 || i == line.Count - 1 || line[i + 1] - c != c - line[i - 1]).ToList();
        await Reach(Screen(turns[0].X, turns[0].Y), 0.4f); Mouse(_at, MouseButton.Left, true); await Frames(2);
        foreach (var t in turns.Skip(1)) await Reach(Screen(t.X, t.Y), 0.35f + 0.02f * (Screen(t.X, t.Y) - _at).Length() / 45);
        Mouse(_at, MouseButton.Left, false); await Press(Key.Q); await Frames(4);
        await Reach(new Vector2(1450, 740), 0.5f); // freie Wiese, sonst geht über der Stadt das Hinweisfeld auf
        var me = new Vector2((float)Sim.Player.X, (float)Sim.Player.Y); var town = new Vector2(Sim.City.X + Sim.City.Layout.Width / 2f, Sim.City.Y + Sim.City.Layout.Height / 2f);
        await Glide(me, town + new Vector2(-5, 0), CameraNow, 1.05f, 3.2f); // die Fenster gehen an
        await Wait(0.8);
    }
    /// <summary>Zeitraffer: eine Sekunde Spiel je Bild. Die Stadt wächst, es wird Abend, die Lichter gehen an.</summary>
    async Task ClipTown()
    {
        var c = Sim.City; var middle = new Vector2(c.X + c.Layout.Width / 2f, c.Y + c.Layout.Height / 2f);
        await Glide(middle + new Vector2(-5, 1), middle, 0.75f, 0.95f, 9, () => { for (int i = 0; i < 20; i++) Sim.Step(); foreach (var p in Sim.Plants) if (p.Coal < 4) p.Coal = 8; });
        await Glide(middle, middle, 0.95f, 0.95f, 1.2f);
    }

    /// <summary>Fertige Windräder vom Hof nehmen und mit der Maus aufstellen. arg: Felder x,y;x,y</summary>
    async Task ClipRaise(string arg)
    {
        ShowCursor();
        var spots = arg.Split(';').Select(s => s.Split(',').Select(int.Parse).ToArray()).ToArray();
        Sim.Do(CommandType.SetBar, 5, kind: EntityKind.Turbine);
        await Frames(15); await Press(Key.Key6);
        for (int k = 0; k < spots.Length; k++) await Tap(Screen(spots[k][0], spots[k][1]), 0.8f);
        await Press(Key.Q); await Press(Key.Key4);
        for (int k = 1; k < spots.Length; k++) await Pull(new(spots[k - 1][0] + 2, spots[k - 1][1] + 1), new(spots[k][0] - 1, spots[k][1] + 1), 0.6f, 0.8f);
        await Press(Key.Q); await Reach(new Vector2(1000, 620), 0.5f); await Wait(1.6);
    }

    /// <summary>Mit dem Mausrad hinaus, so viele Rasten. 11 reichen von der Fabrik bis zur ganzen Region, 80 bis zur Weltkugel.</summary>
    async Task ClipOut(int notches, int frames)
    {
        var calm = new Vector2(1490, 560); // hier liegt draußen kein Schild
        Move(calm); await Wait(1);
        for (int i = 0; i < notches; i++) { await Wheel(-1, calm); await Frames(frames); }
        await Wait(1.2);
    }

    /// <summary>Ein Bild der Landkarte (0), des Kontinents (1) oder der Weltkugel (2), ohne Tafeln unter der Maus.</summary>
    async Task ClipMap(int layer, string file)
    {
        await RealmReady(); Main.FlyTo((Layer)layer); await Wait(6);
        Move(new Vector2(1490, 560)); await Wait(1); await Snap(file);
    }
}
