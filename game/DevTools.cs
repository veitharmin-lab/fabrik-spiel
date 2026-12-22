using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Nur zum Prüfen, läuft nie im normalen Spiel. Aufruf: godot --path . -- --playtest --shot=bild.png
/// --demo baut direkt eine Beispielfabrik, --playtest spielt mit simulierter Maus und Tastatur.
/// </summary>
public partial class DevTools : Node
{
    public required Main Main;
    World Sim => Main.Sim;
    int _failed;

    public override async void _Ready()
    {
        string? shot = null;
        bool play = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--demo") BuildDemo();
            if (a == "--shapes") BuildShapes();
            if (a == "--market") BuildMarketDemo();
            if (a.StartsWith("--crew=")) BuildCrewDemo(int.Parse(a["--crew=".Length..]));
            if (a == "--wide") for (int i = 0; i < 15; i++) Mouse(new Vector2(800, 400), MouseButton.WheelDown, true);
            if (a == "--at-market") Main.ToggleMarketView();
            if (a == "--playtest") play = true;
            if (a == "--pacing") { await Measure("Normales Fenster"); GetTree().Quit(); return; }
            if (a.StartsWith("--shot=")) shot = a["--shot=".Length..];
        }
        await Frames(5);
        try { if (play) await Playtest(); }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
        if (shot == null && !play) return;
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        if (shot != null) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); // kommt ohne Fenster nie
        if (shot != null) GD.Print($"Bild: {GetViewport().GetTexture().GetImage().SavePng(shot)}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    void Check(string name, bool ok) { GD.Print($"{(ok ? "OK    " : "FEHLER")} {name}"); if (!ok) _failed++; }
    Vector2 Screen(int x, int y) => Main.GetCanvasTransform() * WorldView.CellCenter(x, y);
    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    void Move(Vector2 p) => Push(new InputEventMouseMotion { Position = p, GlobalPosition = p });
    void Mouse(Vector2 p, MouseButton b, bool down) =>
        Push(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = b, Pressed = down });
    async Task Click(Vector2 p, MouseButton b = MouseButton.Left)
    {
        Move(p); Mouse(p, b, true); await Frames(2); Mouse(p, b, false); await Frames(1);
    }
    async Task Press(Key k)
    {
        Push(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = true });
        Push(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = false });
        await Frames(1);
    }

    async Task Playtest()
    {
        CheckSmooth();
        int hx = Sim.Hub.X, row = Sim.Hub.Y + 1;
        GetWindow().MousePassthrough = true; // echte Mausbewegungen sollen den Test nicht stören
        await Frames(3);
        long start = Sim.Money;
        var ore = Screen(hx - 7, row - 1);
        Move(ore); await Frames(1);
        Mouse(ore, MouseButton.Left, true); await Wait(3); Mouse(ore, MouseButton.Left, false); await Frames(2);
        Check($"Erz bei gedrückter Maus abgebaut ({start} -> {Sim.Money})", Sim.Money - start is >= 5 and <= 9 && Sim.Player.MineTarget == null);
        await PlaytestWalk();
        while (Sim.Money < 210) Sim.Sell(ItemType.IronOre);

        await Press(Key.Key1);
        Move(Screen(hx - 7, row)); Mouse(Screen(hx - 7, row), MouseButton.Left, true); await Frames(2);
        Move(Screen(hx - 5, row)); await Frames(2); // schnelle Mausbewegung mit Sprung
        Mouse(Screen(hx - 5, row), MouseButton.Left, false); await Built();
        Check("Band per Ziehen gebaut", Sim.At(hx - 6, row) is Belt { Dir: Dir.East } && Sim.At(hx - 5, row) is Belt { Dir: Dir.East });

        await Press(Key.Key3);
        await Click(Screen(hx - 4, row - 1));
        Check("Ofen steht sofort", Sim.At(hx - 3, row) is Smelter);
        await Press(Key.Key1);
        await Click(Screen(hx - 2, row));
        await Click(Screen(hx - 1, row));

        await Press(Key.Key2);
        await Press(Key.R); // Ost nach Süd
        await Click(Screen(hx - 7, row - 2)); await Built();
        Check("Mine nach Süden gebaut", Sim.At(hx - 7, row - 2) is Miner { Dir: Dir.South });
        await Press(Key.R); await Press(Key.R);
        await Click(Screen(hx - 7, row + 1)); await Built();
        Check("Mine nach Norden gebaut", Sim.At(hx - 7, row + 1) is Miner { Dir: Dir.North });
        await Press(Key.Q);

        long plates = Sim.PlatesSold;
        await Until(() => Sim.PlatesSold > plates, 20);
        Check("Platten kommen in Echtzeit an", Sim.PlatesSold > plates);

        long cost = Sim.CostOf(Upgrade.MinerSpeed);
        while (Sim.Money < cost) Sim.Sell(ItemType.IronOre);
        await Frames(2);
        var btn = (Button)GetTree().Root.FindChildren("*", "Button", true, false)[0];
        await Click(btn.GetGlobalRect().GetCenter());
        Check($"Upgrade per Knopf gekauft (Geld {Sim.Money}, Knopf {btn.GetGlobalRect()}, aus={btn.Disabled}, \"{btn.Text}\")", Sim.LevelOf(Upgrade.MinerSpeed) == 1);

        await Click(Screen(hx - 6, row - 2) - new Vector2(0, 30), MouseButton.Right); // auf das Dach
        await Built();
        Check($"Mine per Rechtsklick abgerissen (Maus in Feld {Main.Hover}, Ziel {hx - 6},{row - 2})", Sim.At(hx - 7, row - 2) == null);
        await Press(Key.Space);
        long tick = Sim.Tick; await Wait(0.3);
        Check("Pause hält an", Sim.Tick == tick);
        await Press(Key.Space); await Wait(0.3);
        Check("Pause endet", Sim.Tick > tick);
        await PlaytestHelper();
        await PlaytestMarket();
        Mouse(Screen(hx, row), MouseButton.WheelUp, true); await Frames(2);
        await Measure("Normale Ansicht");
        for (int i = 0; i < 15; i++) Mouse(Screen(hx, row), MouseButton.WheelDown, true);
        await Measure("Ganz herausgezoomt");
    }

    /// <summary>Warten, bis alle Baupläne umgesetzt sind.</summary>
    async Task Built()
    {
        for (int i = 0; i < 100 && Sim.Orders.Count > 0; i++) await Wait(0.1);
        await Frames(2);
    }

    void Hold(Key k, bool down) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = down });

    async Task PlaytestWalk()
    {
        double x = Sim.Player.X, y = Sim.Player.Y;
        Hold(Key.S, true); await Wait(1); Hold(Key.S, false); await Wait(0.2);
        Check($"Figur läuft nach unten ({Sim.Player.Y - y:F1} Felder)", Sim.Player.Y - y is > 3.5 and < 6.5 && Sim.Player.X == x);
        Hold(Key.W, true); await Wait(0.3);
        while (Sim.Player.Y > y + 0.2) await Frames(1);
        Hold(Key.W, false); await Wait(0.2);
        var mid = GetViewport().GetVisibleRect().GetCenter();
        Check("Kamera folgt der Figur", Screen((int)Sim.Player.X, (int)Sim.Player.Y).DistanceTo(mid) < 60);
    }

    async Task PlaytestHelper()
    {
        while (Sim.Money < 400) Sim.Sell(ItemType.IronOre);
        await Frames(2);
        await Click(FindButton("Kleiner Gehilfe").GetGlobalRect().GetCenter());
        Check("Gehilfe per Knopf gekauft", Sim.Helpers.Count == 1);
        int x = Sim.Hub.X + 1, y = Sim.Hub.Y + 6;
        await Press(Key.Key1);
        await Click(Screen(x, y)); await Press(Key.Q);
        Check("Baustelle liegt außer Reichweite der Figur", Sim.OrderAt(x, y) != null && !Sim.Player.CanReach(x, y));
        await Built();
        Check("Gehilfe hat dort gebaut", Sim.At(x, y) is Belt);
        int px = Sim.Hub.X - 1, py = Sim.Hub.Y - 5;
        Move(Screen(px, py)); await Frames(2); await Press(Key.F); await Wait(4);
        await Press(Key.Key1); await Click(Screen(px, py)); await Press(Key.Q);
        Check("Bot per Taste geschickt, baut dort sofort", Sim.Post != null && !Sim.Player.CanReach(px, py) && Sim.At(px, py) is Belt);
        Sim.Remove(px, py);
    }

    /// <summary>Figur und Gehilfen bei der Arbeit, für Bilder.</summary>
    void BuildCrewDemo(int level)
    {
        BuildDemo();
        while (Sim.HelperLevel < level) { while (Sim.Money < Sim.NextHelper!.Cost) Sim.Sell(ItemType.IronPlate); Sim.TryBuyHelper(); }
        while (Sim.Money < 2000) Sim.Sell(ItemType.IronPlate);
        int hx = Sim.Hub.X, hy = Sim.Hub.Y;
        Sim.Player.Y = Sim.Player.PrevY = hy + 4;
        for (int i = 0; i < 60; i++) Sim.Step();
        for (int i = 0; i < 9; i++) Sim.TryPlan(EntityKind.Belt, hx + 5 + i % 3, hy - 2 + i / 3 * 3, Dir.East);
        for (int i = 0; i < 3; i++) Sim.TryPlan(EntityKind.Smelter, hx - 9 + i * 3, hy + 9, Dir.East);
        Main.Select(Tool.Smelter);
    }

    Button FindButton(string text)
    {
        foreach (var n in GetTree().Root.FindChildren("*", "Button", true, false))
            if (n is Button b && b.IsVisibleInTree() && b.Text.Contains(text)) return b;
        throw new Exception($"Knopf fehlt: {text}");
    }

    async Task PlaytestMarket()
    {
        while (!Sim.MarketAvailable || Sim.Money < Market.UnlockCost + 100) Sim.Sell(ItemType.IronPlate);
        await Frames(2);
        await Click(FindButton("Markt eröffnen").GetGlobalRect().GetCenter());
        Check("Markt per Knopf eröffnet", Sim.Market.Open);
        await Frames(3);
        await Click(FindButton("Basis:").GetGlobalRect().GetCenter());
        Check("Basis per Knopf auf Lieferung gestellt", Sim.Hub.Shipping);
        int min = Sim.Market.MinPrice;
        await Click(FindButton("+").GetGlobalRect().GetCenter());
        Check("Mindestkurs per Knopf erhöht", Sim.Market.MinPrice == min + Market.MinPriceStep);
        await Click(FindButton("−").GetGlobalRect().GetCenter());
        BuildMarketBelt();
        await Until(() => Sim.Market.Sold > 0, 25);
        Check($"Platten am Markt verkauft ({Sim.Market.Sold})", Sim.Market.Sold > 0);
    }

    void BuildMarketBelt()
    {
        var (x, y) = World.OutputCell(Sim.Hub.X, Sim.Hub.Y, Sim.Hub.Size, Sim.Hub.Dir);
        for (; x < Sim.Market.X; x++) Sim.TryPlace(EntityKind.Belt, x, y, Dir.East);
    }

    void BuildMarketDemo()
    {
        BuildDemo();
        while (!Sim.MarketAvailable || Sim.Money < Market.UnlockCost + 300) Sim.Sell(ItemType.IronPlate);
        Sim.TryOpenMarket(); Sim.SetShipping(true); BuildMarketBelt();
        for (int i = 0; i < 4000; i++) Sim.Step();
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--base") < 0) Main.ToggleMarketView();
    }

    /// <summary>
    /// Rundkurs in beide Richtungen: Jede gezeichnete Position muss in kleinen Schritten aus einer
    /// Position des vorigen Bildes folgen, auch in Kurven und beim Wechsel auf das nächste Band.
    /// </summary>
    void CheckSmooth()
    {
        foreach (bool clockwise in new[] { true, false })
        {
            var w = new World(64, 40, 7);
            var view = new WorldView { Main = new Main { Sim = w } };
            int hx = w.Hub.X, y0 = w.Hub.Y - 1;
            for (int i = 0; i < 300; i++) w.HandMine(hx - 7, y0 + 1);
            int x0 = hx - 5, x1 = x0 + 3, y1 = y0 + 2;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    if (x > x0 && x < x1 && y > y0 && y < y1) continue;
                    Dir d = clockwise
                        ? (y == y0 && x < x1 ? Dir.East : x == x1 && y < y1 ? Dir.South : y == y1 && x > x0 ? Dir.West : Dir.North)
                        : (x == x0 && y < y1 ? Dir.South : y == y1 && x < x1 ? Dir.East : x == x1 && y > y0 ? Dir.North : Dir.West);
                    w.TryPlace(EntityKind.Belt, x, y, d);
                }
            w.TryPlace(EntityKind.Miner, x0 - 2, y0, Dir.East);
            for (int i = 0; i < 200; i++) w.Step();
            w.Remove(x0 - 2, y0);
            w.Step();

            const int sub = 4;
            float allowed = (float)w.BeltSpeed / Belt.Length * WorldView.TileW / sub + 0.05f;
            float items = 0, arrows = 0;
            List<Vector2>? oldItems = null, oldArrows = null;
            for (int f = 0; f < 200 * sub; f++)
            {
                if (f % sub == 0) w.Step();
                var ni = new List<Vector2>(); var na = new List<Vector2>();
                float phase = (float)f * w.BeltSpeed / sub / Belt.Length * 2 % 1;
                foreach (var b in w.Belts)
                {
                    foreach (var it in b.Items) ni.Add(WorldView.ItemPosition(b, it, (float)(f % sub) / sub));
                    for (int i = 0; i < 2; i++) na.Add(view.RibCenter(b.X, b.Y, b.Dir, i, phase));
                }
                items = Mathf.Max(items, Jump(oldItems, ni)); arrows = Mathf.Max(arrows, Jump(oldArrows, na));
                oldItems = ni; oldArrows = na;
            }
            Check($"Items laufen glatt ({oldItems!.Count} Stück, größter Schritt {items:F2} px, erlaubt {allowed:F2})", oldItems.Count > 0 && items <= allowed);
            Check($"Bandrillen laufen glatt (größter Schritt {arrows:F2} px, erlaubt {allowed:F2})", arrows <= allowed);
            view.Main.Free(); view.Free();
        }
    }

    static float Jump(List<Vector2>? before, List<Vector2> now)
    {
        float worst = 0;
        if (before == null) return 0;
        foreach (var p in now)
        {
            float best = float.MaxValue;
            foreach (var q in before) best = Mathf.Min(best, p.DistanceTo(q));
            worst = Mathf.Max(worst, best);
        }
        return worst;
    }

    async Task Until(Func<bool> done, double maxSec) { for (double t = 0; t < maxSec && !done(); t += 0.1) await Wait(0.1); }
    async Task Wait(double sec) => await ToSignal(GetTree().CreateTimer(sec), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Bildabstände messen. Große Ausreißer sieht man als Ruckeln.</summary>
    async Task Measure(string view)
    {
        await Wait(0.5);
        var ms = new List<double>();
        ulong start = Time.GetTicksUsec(), last = start;
        while (last - start < 3_000_000)
        {
            await Frames(1);
            ulong now = Time.GetTicksUsec();
            ms.Add((now - last) / 1000.0); last = now;
        }
        ms.Sort();
        GD.Print($"{view}: {ms.Count / 3} Bilder/s, Abstand Mitte {ms[ms.Count / 2]:F2} ms, 99 % unter {ms[ms.Count * 99 / 100]:F1} ms, größter {ms[^1]:F1} ms");
    }

    /// <summary>Mine und Ofen in allen vier Richtungen, je mit Band am Ausgang und einem Zulauf am Ofen.</summary>
    void BuildShapes()
    {
        int hx = Sim.Hub.X, hy = Sim.Hub.Y;
        for (int y = hy - 4; y < hy + 5 && Sim.Money < 900; y++)
            for (int x = hx - 12; x < hx; x++)
                for (int i = 0; i < 40; i++) Sim.HandMine(x, y);
        void Exit(int x, int y, Dir d, int n)
        {
            var (ox, oy) = World.OutputCell(x, y, 2, d);
            for (int i = 0; i < n; i++) Sim.TryPlace(EntityKind.Belt, ox + d.Dx() * i, oy + d.Dy() * i, d);
        }
        foreach (Dir d in Enum.GetValues<Dir>())
        {
            bool done = false;
            for (int y = hy - 8; y < hy + 1 && !done; y++)
                for (int x = hx - 12; x < hx - 2 && !done; x++)
                {
                    bool free = true;
                    for (int cy = y - 2; cy < y + 4; cy++) for (int cx = x - 2; cx < x + 4; cx++) free &= Sim.At(cx, cy) == null;
                    if (!free || !Sim.TryPlace(EntityKind.Miner, x, y, d)) continue;
                    Exit(x, y, d, 2); done = true;
                }
            GD.Print($"Mine {d}: {done}");
            int sx = hx - 9 + (int)d * 5, sy = hy + 6;
            Sim.TryPlace(EntityKind.Smelter, sx, sy, d);
            Exit(sx, sy, d, 2);
            var o = d.Next(); // Zulauf von der Seite rechts der Ausgabe
            var (ix, iy) = World.OutputCell(sx, sy, 2, o);
            Sim.TryPlace(EntityKind.Belt, ix, iy, o.Opposite());
        }
        for (int i = 0; i < 1000; i++) Sim.Step();
        foreach (var c in Main.GetChildren()) if (c is CanvasLayer l) l.Visible = false;
        Main.Select(Tool.Smelter); // Bauvorschau rechts neben der Basis
        Push(new InputEventMouseMotion { Position = new Vector2(1300, 250) });
    }

    void BuildDemo()
    {
        int hx = Sim.Hub.X, hy = Sim.Hub.Y;
        for (int y = hy - 4; y < hy + 5 && Sim.Money < 400; y++)
            for (int x = hx - 12; x < hx; x++)
                for (int i = 0; i < 20; i++) Sim.HandMine(x, y);
        int row = hy + 1;
        for (int x = hx - 9; x < hx - 4; x++) Sim.TryPlace(EntityKind.Belt, x, row, Dir.East);
        Sim.TryPlace(EntityKind.Smelter, hx - 4, row - 1, Dir.East);
        for (int x = hx - 2; x < hx; x++) Sim.TryPlace(EntityKind.Belt, x, row, Dir.East);
        Sim.TryPlace(EntityKind.Miner, hx - 9, row - 2, Dir.South);
        Sim.TryPlace(EntityKind.Miner, hx - 7, row - 2, Dir.South);
        Sim.TryPlace(EntityKind.Miner, hx - 9, row + 1, Dir.North);
        Sim.TryPlace(EntityKind.Miner, hx - 7, row + 1, Dir.North);
        int rx = hx - 3, ry = hy + 6; // Rundkurs zum Ansehen der Kurven
        for (int x = rx; x < rx + 4; x++) { Sim.TryPlace(EntityKind.Belt, x, ry, Dir.East); Sim.TryPlace(EntityKind.Belt, x + 1, ry + 2, Dir.West); }
        Sim.TryPlace(EntityKind.Belt, rx + 4, ry, Dir.South); Sim.TryPlace(EntityKind.Belt, rx + 4, ry + 1, Dir.South);
        Sim.TryPlace(EntityKind.Belt, rx, ry + 2, Dir.North); Sim.TryPlace(EntityKind.Belt, rx, ry + 1, Dir.North);
        for (int i = 0; i < 1200; i++) Sim.Step();
    }
}
