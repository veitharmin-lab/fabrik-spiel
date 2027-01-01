using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfläufe für die Regionsansicht. Brauchen eine echte Karte, etwa: --karte=3,wiese --regiontest
public partial class DevTools
{
    bool _refuel;
    /// <summary>Hält die Kraftwerke am Laufen, solange ein Prüflauf wartet.</summary>
    public override void _Process(double delta) { if (_refuel) Refuel(Sim); }

    async Task RegionReady()
    {
        ulong since = Time.GetTicksMsec(); // echte Zeit, auch wenn das Spiel mit festem Takt läuft
        while (Time.GetTicksMsec() - since < 60_000 && Main.Region is not { Ready: true }) { OS.DelayMsec(5); await Frames(1); }
        if (Main.Region is not { Ready: true }) throw new Exception("Das Regionsbild wird nicht fertig");
    }

    /// <summary>
    /// Ein Spiel mitten in der Region: Die ersten Städte sind verschieden weit und haben Strom, eine hat zu wenig, eine ist fertig.
    /// Der Rest wartet noch auf ein Kabel. Zwischen den ersten beiden liegt eine lange Leitung.
    /// </summary>
    void BuildRegionGame(int powered)
    {
        Sim.Money = 1_000_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        for (int i = 0; i < World.MaxUpgradeLevel; i++) { Sim.TryBuy(Upgrade.PlantPower); Sim.TryBuy(Upgrade.CableCapacity); }
        int[] built = [100, 70, 45, 85, 30];
        for (int n = 0; n < Math.Min(powered, Sim.Cities.Count); n++)
        {
            var c = Sim.Cities[n];
            c.SetSteps(c.MaxSteps * built[n % built.Length] / 100);
            if (n == 1) continue; // hängt nur an der langen Leitung
            foreach (var s in n == 3 ? c.Layout.Sockets.Take(1) : c.Layout.Sockets)
            {
                const int size = 4;
                int x = c.X + s.X, y = c.Y + s.Y;
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                Sim.TryPlace(n == 3 ? EntityKind.Plant : EntityKind.Plant2, px, py, s.Dir.Opposite());
            }
        }
        LongLine(Sim.Cities[0], Sim.Cities[1]);
        _refuel = true;
        for (int i = 0; i < 60; i++) { Refuel(Sim); Sim.Step(); }
    }

    /// <summary>Ein Kraftwerk neben der ersten Stadt und von dort das kürzeste Kabel zu einem Anschluss der zweiten.</summary>
    void LongLine(City a, City b)
    {
        var from = new Dictionary<(int, int), (int, int)>();
        var next = new Queue<(int x, int y)>();
        bool Free(int x, int y) => Sim.InBounds(x, y) && Sim.At(x, y) == null && Sim.GroundFits(EntityKind.Cable, x, y);
        bool Beside(City c, int x, int y) => Enumerable.Range(0, 4).Any(d => c.IsSocket(x + ((Dir)d).Dx(), y + ((Dir)d).Dy(), ((Dir)d).Opposite()));
        var spot = (from y in Enumerable.Range(a.Y - 14, 40) from x in Enumerable.Range(a.X - 14, 40) where Sim.Fits(EntityKind.Plant2, x, y) && Free(x + 4, y + 1) && Free(x + 5, y + 1) select (x, y)).First();
        Sim.TryPlace(EntityKind.Plant2, spot.x, spot.y, Dir.East);
        from[(spot.x + 4, spot.y + 1)] = (spot.x + 4, spot.y + 1); next.Enqueue((spot.x + 4, spot.y + 1));
        while (next.TryDequeue(out var c))
        {
            if (Beside(b, c.x, c.y))
            {
                for (var at = c; ; at = from[at]) { Sim.TryPlace(EntityKind.Cable, at.x, at.y, Dir.East); if (from[at] == at) return; }
            }
            for (int d = 0; d < 4; d++)
            {
                var to = (x: c.x + ((Dir)d).Dx(), y: c.y + ((Dir)d).Dy());
                if (Free(to.x, to.y) && from.TryAdd(to, c)) next.Enqueue(to);
            }
        }
    }

    /// <summary>Einmal hinaus, auf eine Stadt zeigen und dort hinein. Zum Mitschneiden: --write-movie film.avi --fixed-fps 30.</summary>
    async Task FilmRegion()
    {
        BuildRegionGame(5);
        await RegionReady(); await Frames(20);
        GD.Print($"Film ab Bild {Engine.GetProcessFrames()}");
        async Task Slowly(int notches, Vector2 at) { for (int i = Math.Abs(notches); i > 0; i--) { await Wheel(Math.Sign(notches), at); await Frames(4); } }
        await Slowly(-24, new Vector2(800, 450)); await Frames(30);
        var town = Sim.Cities[2];
        var at = Main.ToScreen * RegionView.RectOf(town).GetCenter();
        for (int i = 1; i <= 20; i++) { Move(new Vector2(800, 450).Lerp(at, i / 20f)); await Frames(1); }
        await Frames(25);
        await Slowly(18, at); await Frames(30);
    }

    async Task PaceRegion()
    {
        ulong start = Time.GetTicksMsec();
        await RegionReady();
        GD.Print($"Regionsbild fertig nach weiteren {Time.GetTicksMsec() - start} ms");
        foreach (float z in new[] { 0.7f, 0.4f, 0.3f, 0.25f, 0.15f, 0f }) { Main.JumpTo(z); await Measure($"Zoom {Main.CameraZoom:F3}"); }
    }
    async Task Wheel(int notches, Vector2 at)
    {
        Move(at);
        for (int i = Math.Abs(notches); i > 0; i--) { Mouse(at, notches > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true); await Frames(1); }
    }

    /// <summary>Warten, bis die Kamera steht. Merkt sich dabei den größten Sprung zwischen zwei Bildern.</summary>
    async Task<float> Still()
    {
        float jump = 1, last = Main.CameraZoom;
        int calm = 0;
        for (int i = 0; i < 2000 && calm < 12; i++)
        {
            await Frames(1);
            float now = Main.CameraZoom, step = Math.Max(now / last, last / now);
            jump = Math.Max(jump, step); calm = step < 1.0001f ? calm + 1 : 0; last = now;
        }
        return jump;
    }

    Rect2 MapOnScreen => Main.ToScreen * new Rect2(Vector2.Zero, Main.Region!.MapSize);

    /// <summary>Karte ganz im Bild, jede Stadt hat ein lesbares Schild, das weder andere Schilder noch die Leisten verdecken.</summary>
    void CheckPlates(string where)
    {
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        Check($"{where}: Die ganze Region ist im Bild ({MapOnScreen})", screen.Encloses(MapOnScreen));
        var plates = Sim.Cities.Select(c => Main.Region!.Plates.RectOf(c)).ToList();
        float unit = Settings.UiScale / 100f, hidden = 0;
        var panels = Main.HudPanels.Select(p => new Rect2(p.Position * unit, p.Size * unit)).ToList();
        for (int i = 0; i < plates.Count; i++)
            if (plates[i] is { } a)
            {
                float covered = a.Area - a.Intersection(screen).Area + panels.Sum(p => p.Intersection(a).Area) + plates.Where((b, j) => j != i && b != null).Sum(b => b!.Value.Intersection(a).Area);
                hidden = Math.Max(hidden, covered / a.Area);
            }
        Check($"{where}: Alle {plates.Count} Städte haben ein Schild, höchstens {hidden * 100:0} % davon verdeckt", plates.All(p => p != null) && hidden < 0.12f);
    }

    /// <summary>Hinaus und zurück, schauen statt bauen, Klick, Doppelklick, Esc, Tasten, Laufen und andere Fenstergrößen.</summary>
    async Task PlaytestRegion()
    {
        GetWindow().Size = new Vector2I(1600, 900); GetWindow().MousePassthrough = true;
        try { await PlaytestRegionSteps(); }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
    }

    async Task PlaytestRegionSteps()
    {
        BuildRegionGame(5);
        var middle = new Vector2(800, 450);
        await Frames(3);
        await RegionReady(); await Frames(5);
        var region = Main.Region!;
        Main.LookBy(new Vector2(500, 300)); await Frames(3);
        var (before, zoom) = (Main.ToScreen, Main.CameraZoom);
        Check("Nah dran sieht man nur die Fabrik", !region.Visible && !Main.IsFar && Main.BarFits);

        foreach (var (key, name) in new[] { (Key.T, "Forschung"), (Key.B, "Katalog") })
        {
            await Press(key); await Frames(3);
            var on = new Vector2(800, 250); // liegt in beiden Fenstern
            bool covered = Main.HudCovers(on);
            await Wheel(-12, on); await Frames(10);
            Check($"Das Mausrad wirkt nicht durch das Fenster {name} hindurch", covered && Mathf.IsEqualApprox(Main.CameraZoom, zoom) && !Main.IsFar);
            await Press(Key.Escape); await Frames(3);
        }
        await Wheel(-40, middle);
        float jump = await Still();
        Check($"Mausrad führt fließend ganz hinaus (größter Schritt {(jump - 1) * 100:0} %)", (Main.AtFarthest || Main.InRealm) && Main.OnlyRegion && jump < 1.6f);
        Main.JumpTo(0); await Frames(5); // was über der Region kommt, prüft --realmtest
        CheckPlates("1600 x 900");
        Check("Die Karte steht in der Mitte", MapOnScreen.GetCenter().DistanceTo(middle) < 2);
        Check("Bild und Kamera passen zusammen", (Main.GetCanvasTransform() * region.MapSize).DistanceTo(Main.ToScreen * region.MapSize) < 0.5f);

        await Wheel(40, middle); await Still();
        var back = Main.ToScreen.AffineInverse() * middle;
        Main.JumpTo(zoom); await Frames(3);
        Check($"Mausrad zurück führt an dieselbe Stelle ({back.DistanceTo(before.AffineInverse() * middle):0} Einheiten daneben)", back.DistanceTo(before.AffineInverse() * middle) < 40 && !region.Visible);

        // Nur schauen: Mit Band, Abriss und leerer Hand darf in der Fernsicht nichts passieren
        await Press(Key.Key1); Main.JumpTo(0); await Frames(5);
        string Things() => $"{Sim.Belts.Count} {Sim.Cables.Count} {Sim.Plants.Count} {Sim.Miners.Count} {Sim.Orders.Count} {Sim.Player.MineTarget} {Sim.Post} {Sim.Blueprints.Count}";
        string things = Things();
        var free = Main.ToScreen * WorldView.CellCenter(Sim.StartX + 40, Sim.StartY - 30);
        await DragTo(free, free + new Vector2(60, 0));
        await Click(free, MouseButton.Right);
        var plant = Sim.Plants[0];
        await Click(Main.ToScreen * WorldView.CellCenter(plant.X + 1, plant.Y + 1), MouseButton.Right);
        await Press(Key.F); await Frames(5);
        Check("In der Fernsicht wird nichts gebaut, abgerissen oder geschickt", Things() == things && Main.Tool == Tool.Belt && Main.IsFar);
        Check("Die Bauleiste ist dort weg", !Main.HudCovers(new Vector2(800, 850)));
        await Press(Key.Q);

        // Stadt zeigen und anklicken, über ihr Bild und über ihr Schild
        var town = Sim.Cities[2];
        var at = Main.ToScreen * RegionView.RectOf(town).GetCenter();
        Move(at); await Frames(3);
        Check("Draufzeigen zeigt die kurze Karte der Stadt", Main.Pointed == town && Main.TipRect.Size.X > 0);
        await Click(at); await Frames(3);
        Check("Ein Klick zeigt ihre Werte", Main.Detail == town && FindLabel($"Level {town.Level} von {town.MaxLevel}") != null && Main.IsFar);
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt erst die Werte", Main.Detail == null && Main.IsFar);
        // Vorkommen nennen sich, auch von so weit weg
        bool Inside(int x, int y, ItemType ore) => Enumerable.Range(0, 9).All(k => Sim.OreAt(x + k % 3 - 1, y + k / 3 - 1) == ore && Sim.At(x + k % 3 - 1, y + k / 3 - 1) == null) && GetViewport().GetVisibleRect().Grow(-150).HasPoint(Main.ToScreen * WorldView.CellCenter(x, y));
        foreach (var ore in new[] { ItemType.Coal, ItemType.IronOre })
        {
            var spots = (from cy in Enumerable.Range(1, Sim.Height / 7) from cx in Enumerable.Range(1, Sim.Width / 7) where Inside(cx * 7, cy * 7, ore) select new Vector2I(cx * 7, cy * 7)).ToList(); string said = "";
            foreach (var c in spots) { Move(Main.ToScreen * WorldView.CellCenter(c.X, c.Y)); await Frames(2); if (Main.Pointed == null && !Main.HudCovers(Main.MouseScreen)) { said = Main.TipText.Trim(); break; } } // nicht unter einem Schild oder einer Leiste
            Check($"Ein Vorkommen nennt seinen Namen: {said}", said == Catalog.Of(ore).Name);
        }
        var other = Sim.Cities[3];
        await Click(region.Plates.RectOf(other)!.Value.GetCenter()); await Frames(3);
        Check("Auch das Schild lässt sich anklicken", Main.Detail == other);
        await Click(new Vector2(400, 860)); await Frames(3);
        Check("Klick in den Nebel schließt sie, dort gibt es nichts zu holen", Main.Detail == null && Main.Pointed == null && Main.TipRect.Size.X == 0);

        await Press(Key.Escape); await Still(); await Frames(3);
        Vector2 Figure() => Main.ToScreen * Main.View.PositionOf(Sim.Player);
        Check($"Esc führt zurück zur Figur ({Figure().DistanceTo(middle):0})", !Main.IsFar && Figure().DistanceTo(middle) < 40);

        // Mit der Maus auf eine Stadt hineinzoomen
        Main.JumpTo(0); await Frames(5);
        at = Main.ToScreen * RegionView.RectOf(town).GetCenter();
        await Wheel(8, at); await Still();
        float off = (Main.ToScreen * RegionView.RectOf(town).GetCenter()).DistanceTo(at);
        Check($"Hineinzoomen geht dorthin, wo die Maus ist ({off:0} daneben, Zoom {Main.CameraZoom:0.00})", off < 60);

        Main.JumpTo(0); await Frames(5);
        at = Main.ToScreen * RegionView.RectOf(other).GetCenter();
        await Click(at);
        Push(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true });
        Mouse(at, MouseButton.Left, false);
        await Still(); await Frames(3);
        off = (Main.ToScreen * RegionView.RectOf(other).GetCenter()).DistanceTo(middle);
        Check($"Doppelklick fliegt zur Stadt ({off:0})", !Main.IsFar && off < 40 && Main.Detail == null);

        Main.JumpTo(0); await Frames(5);
        await Press(Key.M); await Still(); await Frames(3);
        off = (Main.ToScreen * RegionView.RectOf(Sim.City).GetCenter()).DistanceTo(middle);
        Check($"Die Stadttaste fliegt zur ersten Stadt ({off:0})", !Main.IsFar && off < 40);

        Main.JumpTo(0); await Frames(5);
        await Press(Key.Key1); await Still(); await Frames(3);
        Check("Ein Bauteil in die Hand nehmen bringt zurück zur Figur", !Main.IsFar && Main.Tool == Tool.Belt && Figure().DistanceTo(middle) < 40);
        await Press(Key.Q);

        // Laufen verschiebt die Karte nicht, und man kommt danach bei der Figur heraus
        Main.JumpTo(0); await Frames(5);
        double x = Sim.Player.X, y = Sim.Player.Y;
        Hold(Key.S, true); await Wait(1); Hold(Key.S, false); await Wait(0.2);
        Check("Laufen geht weiter, die Karte bleibt stehen", (Sim.Player.X, Sim.Player.Y) != (x, y) && MapOnScreen.GetCenter().DistanceTo(middle) < 2);

        // Ziehen mit der mittleren Taste, ohne dass die Karte aus dem Bild rutscht
        Main.JumpTo(0.1f); await Frames(5);
        for (int i = 0; i < 60; i++) Push(new InputEventMouseMotion { Position = middle, GlobalPosition = middle, Relative = new Vector2(200, 100), ButtonMask = MouseButtonMask.Middle });
        await Frames(3);
        Check($"Ziehen hört am Kartenrand auf ({MapOnScreen.Position})", MapOnScreen.Position.X is > 0 and < 800 && MapOnScreen.Position.Y is > 0 and < 450);

        // Eine Stadt wächst, während man zuschaut
        var growing = Sim.Cities[4];
        Main.JumpTo(0); await Frames(10);
        growing.SetSteps(growing.MaxSteps); Sim.Step(); await Frames(20);
        Check("Eine ausgebaute Stadt zeigt das höchste Level", growing.Level == growing.MaxLevel && region.Settled);

        foreach (var (w, h, ui) in new[] { (1280, 720, 100), (1600, 900, 125), (1024, 768, 100), (2560, 1080, 100), (900, 1200, 100) })
        {
            GetWindow().Size = new Vector2I(w, h); Settings.SetUiScale(ui); await Frames(5);
            Main.JumpTo(0); await Frames(10);
            CheckPlates($"{w} x {h}, Oberfläche {ui} %");
        }
        Settings.SetUiScale(100); GetWindow().Size = new Vector2I(1600, 900); await Frames(5);
        Main.JumpTo(0.7f); await Frames(5);
        Check("Danach ist die Fabrik wieder da", !region.Visible && Main.View.Visible && Main.BarFits);
    }
}
