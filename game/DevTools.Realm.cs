using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfläufe für den Weg von der Fabrik bis zum Planeten im echten Spiel. Brauchen eine echte Karte, etwa: --karte=3,wiese --realmtest
public partial class DevTools
{
    RealmView Maps => Main.Realm!;

    /// <summary>Öffnet das Land und was darüber liegt, ohne es zu spielen.</summary>
    void OpenLayers(int count)
    {
        Sim.Realm.RegionDone = true;
        foreach (var l in Layers.All.Take(count))
        {
            if (Sim.Realm[l.Layer] == null) Sim.Realm.Open(l.Layer);
            foreach (var p in Sim.Realm[l.Layer]!.Places) p.Size = Fabrik.Sim.Place.Full;
            Sim.Realm[l.Layer]!.Exam = ExamState.Passed;
        }
        Sim.Realm.EndingSeen = true; // sonst käme die Schrift vom Ende dazwischen
    }

    async Task RealmReady()
    {
        await RegionReady();
        ulong since = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - since < 90_000 && !Maps.Settled) { OS.DelayMsec(5); await Frames(1); }
        if (!Maps.Settled) throw new Exception("Die Landkarten werden nicht fertig");
    }

    /// <summary>Bilder im Vorbeifahren: --realmfilm=ORDNER,EBENEN. Mit einem dritten Wert zeigt es, wie sich der Nebel lichtet. Jedes Bild ist eine sechzigstel Sekunde Spielzeit weiter, gespeichert wird jedes zweite.</summary>
    async Task FilmRealm(string args)
    {
        var p = args.Split(','); int shot = 0, count = 0;
        await RealmReady();
        if (int.Parse(p[1]) < 9) OpenLayers(int.Parse(p[1]));
        await RealmReady(); Maps.SkipLift();
        async Task Roll(int frames) { for (int i = 0; i < frames; i++) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (count++ % 2 == 0) GetViewport().GetTexture().GetImage().SavePng($"{p[0]}/{shot++:0000}.png"); } }
        async Task Slowly(int notches, Vector2 at) { for (int i = Math.Abs(notches); i > 0; i--) { await Wheel(Math.Sign(notches), at); await Roll(5); } }
        var middle = new Vector2(800, 450);
        if (p.Length > 2) // eine Ebene nach der anderen geht auf, während man hinsieht
        {
            for (int n = 1; n <= 3; n++) { OpenLayers(n - 1); await RealmReady(); Maps.SkipLift(); if (n == 1) { Maps.Camera.JumpTo(99); await Wheel(-46, middle); } else Main.FlyTo((Layer)(n - 2)); await Speed(); OpenLayers(n); await RealmReady(); Main.FlyTo((Layer)(n - 1)); await Roll(330); while (Desk.Part<BoardOpening>().Busy) await Roll(1); await Roll(60); }
            return;
        }
        // Ein Rundgang: Region, Land, Kontinent, Planet, einmal drehen und zurück. 9 Ebenen heißt: so, wie der Spielstand ist
        await Roll(40);
        await Slowly(-11, middle); Move(new Vector2(1590, 560)); await Roll(50); // am Rand zeigt die Maus auf nichts
        foreach (var l in Layers.All.Where(l => Sim.Realm[l.Layer] != null)) { Main.FlyTo(l.Layer); await Roll(l.Layer == Layer.Country ? 170 : 150); }
        if (Maps.Active == Layer.Planet) for (int i = 0; i < 300; i++) { Maps.Camera.DragBy(new Vector2(-10.4f * Mathf.Cos(Mathf.DegToRad((float)Maps.Camera.Lat)) * Mathf.Sin(i / 300f * Mathf.Pi), 0)); await Roll(1); } // einmal herum
        await Roll(30);
        Main.FlyTo((Layer?)null); await Roll(270);
    }

    /// <summary>Wartet, bis die Kamera steht. Gibt zurück, wie schnell sie höchstens war: so oft das e-fache in der Sekunde.</summary>
    async Task<float> Speed()
    {
        float top = 0, last = Main.CameraZoom; double run = 0, before = 0, calm = 0; var place = Main.ToScreen.Origin;
        for (int i = 0; run < 30 && (calm < 0.25 || i < 12); i++) // nach Zeit, ein schneller Rechner malt tausend Bilder in der Sekunde
        {
            await Frames(1);
            double time = GetProcessDeltaTime();
            float now = Main.CameraZoom, step = Math.Abs(MathF.Log(now / last));
            if ((run += time) > 0.1) top = Math.Max(top, step / (float)Math.Max(Math.Max(time, before), 1 / 60.0)); // die Bewegung kann noch zum Bild davor gehören
            before = time;
            var to = Main.ToScreen.Origin;
            calm = step < 1e-4f && to.DistanceTo(place) < 0.5f ? calm + time : 0; (last, place) = (now, to);
        }
        return top;
    }

    /// <summary>Rechenzeit je Bild. Nur mit --headless --fixed-fps 60 aussagekräftig, dann wartet nichts auf den Bildschirm.</summary>
    async Task Work(string where)
    {
        await Frames(30);
        var (each, last) = (new List<double>(), Time.GetTicksUsec());
        for (int i = 0; i < 300; i++) { await Frames(1); ulong now = Time.GetTicksUsec(); each.Add((now - last) / 1000.0); last = now; }
        each.Sort();
        GD.Print($"--     {where}: rechnet {each.Average():0.0} ms je Bild, 95 % unter {each[284]:0.0}, größtes {each[^1]:0.0}");
    }

    /// <summary>Wer mitten in einer Fahrt etwas anderes will, bekommt es, und losgelassene Tasten der Maus halten nichts fest.</summary>
    async Task Interrupt(Vector2 middle, int layers)
    {
        Vector2 Figure() => Main.ToScreen * Main.View.PositionOf(Sim.Player);
        bool AtFigure() => !Main.InRealm && !Main.IsFar && Figure().DistanceTo(middle) < 40;
        Main.FlyTo(Layer.Country); await Speed();
        await Press(Key.Escape); await Wait(0.3); await Wheel(-6, middle); await Speed(); await Frames(3);
        Check($"Auf dem Heimweg umgedreht geht es wieder hinaus ({Maps.Camera.Near(Layer.Country):0.0})", Main.InRealm && Maps.Camera.Near(Layer.Country) < 6);
        Main.FlyHome(); await Speed();
        Maps.FlyTo(Layer.Country); await Wait(0.3); await Wheel(6, middle); await Speed();
        Check("Auf dem Weg hinaus umgedreht geht es wieder hinein", !Main.InRealm);
        Main.FlyHome(); await Speed(); Maps.FlyTo(Layer.Country); await Speed(); await Frames(3);
        await Click(middle); var before = (Maps.Camera.Lon, Maps.Camera.Lat);
        Move(middle + new Vector2(150, 50)); await Frames(2); Move(middle + new Vector2(220, 90)); await Frames(3);
        Check("Nach einem Klick hängt die Karte nicht an der Maus", before == (Maps.Camera.Lon, Maps.Camera.Lat));
        Main.BoardUi?.Select(null); // Esc schließt sonst zuerst die Tafel
        Move(middle); Mouse(middle, MouseButton.Left, true); await Frames(2); Move(middle + new Vector2(30, 0)); await Frames(1);
        await Press(Key.Escape); await Frames(3); Move(middle + new Vector2(40, 0)); await Speed(); Mouse(middle + new Vector2(40, 0), MouseButton.Left, false); await Frames(3);
        Check("Esc bringt auch heim, wenn man die Karte noch festhält", AtFigure());
        await Wheel(-60, middle); await Speed(); Main.JumpTo(0); await Frames(3); await Wheel(-2, middle); await Speed();
        bool between = Main.InRealm && !Main.OnMap;
        Mouse(middle, MouseButton.Middle, true); await Frames(2); Move(middle + new Vector2(100, 40)); await Frames(2); Mouse(middle, MouseButton.Middle, false); await Frames(2);
        await Wheel(30, middle); await Speed(); await Frames(3);
        Check($"Zwischen Region und Land mit dem Rad gezogen: Beim Hineinzoomen steht die Figur noch in der Mitte ({Figure().DistanceTo(middle):0})", between && Figure().DistanceTo(middle) < 40);
    }

    async Task PlaytestRealm(int layers)
    {
        try { await PlaytestRealmSteps(layers); }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
    }

    async Task PlaytestRealmSteps(int layers)
    {
        GetWindow().Size = new Vector2I(1600, 900); await Frames(3);
        var middle = GetViewport().GetVisibleRect().Size / 2;
        BuildRegionGame(5);
        await RealmReady(); await Frames(5);
        Check("In der Fabrik ist von den Karten nichts zu sehen", !Main.InRealm && !Main.IsFar && Maps.Active == null);

        await Work("Fabrik"); Main.JumpTo(0); await Work("Region"); Main.JumpTo(0.7f); await Frames(3);

        // Vor dem Land: Man sieht nur Umrisse im Nebel und kann nichts anklicken
        await Wheel(-60, middle); await Speed(); await Frames(5);
        Check($"Ohne Land endet der Weg beim Land im Nebel (Zoom {Main.CameraZoom:0.0000})", Main.InRealm && !Main.OnMap && Maps.Active == null && Math.Abs(Maps.Camera.Near(Layer.Country) - 1) < 0.02);
        Move(middle + new Vector2(300, 100)); await Frames(3);
        Check("Dort lässt sich nichts anzeigen und nichts anklicken", Main.Pointed == null && Maps.CellAt(middle) == -1);
        var rect = Main.ToScreen * new Rect2(Vector2.Zero, Main.Region!.MapSize);
        await DragTo(middle, middle + new Vector2(200, 100)); await Frames(3);
        Check("Ziehen bewegt den Nebel nicht", (Main.ToScreen * new Rect2(Vector2.Zero, Main.Region!.MapSize)).Position.DistanceTo(rect.Position) < 1);
        await Press(Key.Escape); await Speed(); await Frames(5);
        Check($"Esc führt zurück zur Figur", !Main.InRealm && !Main.IsFar && (Main.ToScreen * Main.View.PositionOf(Sim.Player)).DistanceTo(middle) < 40);

        // Übergang: Die Region bleibt an ihrem Platz, während die Kameras wechseln
        foreach (int way in new[] { -1, 1 })
        {
            Main.JumpTo(way < 0 ? 0.05f : 0); await Frames(5);
            if (way > 0) { await Wheel(-4, middle); await Speed(); }
            float worst = 0; Rect2? last = null; bool crossed = false, was = Main.InRealm;
            for (int i = 0; i < 90; i++)
            {
                if (i % 6 == 0 && i < 48) await Wheel(way, middle); else await Frames(1);
                var now = MapOnScreen; crossed |= Main.InRealm != was;
                if (last is { } l)
                {
                    // Größe und Mitte ändern sich zusammen. Springt die Mitte stärker als die Größe, sieht man einen Ruck
                    float grew = Math.Abs(now.Size.X - l.Size.X) / 2 + 3;
                    worst = Math.Max(worst, now.GetCenter().DistanceTo(l.GetCenter()) / grew);
                }
                last = now;
            }
            Check($"Übergang {(way < 0 ? "hinaus" : "hinein")} ohne Ruck ({worst:0.00})", crossed && worst < 1.2f);
        }

        OpenLayers(1); Main.JumpTo(0); await RealmReady(); await Frames(3);
        bool fog = Maps.Lifting; // das Rad überspringt die Schrift, dann zieht der Nebel gleich schneller weg
        await Wheel(-6, middle); await Speed();
        Check("Der Nebel über dem Land lichtet sich erst, wenn man hinsieht", fog && Main.InRealm);
        for (double t = 0; t < 12 && Maps.Lifting; t += 0.1) await Wait(0.1);
        Main.FlyTo(Layer.Country); await Speed(); await Frames(5);
        Check("Danach liegt das Land offen da", !Maps.Lifting && Maps.Active == Layer.Country && Main.OnMap);
        await Wheel(-60, middle); await Speed();
        Check("Weiter als bis zum Kontinent im Nebel geht es nicht", Maps.Active == null && Math.Abs(Maps.Camera.Near(Layer.Continent) - 1) < 0.02);
        Vector2 Land() => Maps.Camera.RectOf(Layer.Country).GetCenter();
        var lies = Land();
        await DragTo(middle, middle + new Vector2(400, 0)); Hold(Key.D, true); await Wait(0.4); Hold(Key.D, false); await Frames(3);
        Check("Hinausgeschaut in den Nebel lässt sich nichts verschieben", Land().DistanceTo(lies) < 1);
        Main.FlyTo(Layer.Country); await Speed();
        await DragTo(middle, middle + new Vector2(400, 100)); await Frames(3); float pulled = Land().DistanceTo(middle);
        await Wheel(-60, middle); await Speed();
        Check($"Ein verschobenes Land ({pulled:0}) rückt beim Hinausschauen in die Mitte", pulled > 100 && Land().DistanceTo(Maps.Camera.Middle) < 1);
        await Interrupt(middle, layers);
        if (layers > 1) { OpenLayers(layers); await Frames(3); await RealmReady(); Maps.SkipLift(); } // erst nach einem Bild weiß die Karte davon
        while (Desk.Part<BoardOpening>() is { Busy: true } or { Settling: true }) await Frames(1); // sie zieht sonst jede Fahrt zu sich

        foreach (var spec in Layers.All.Take(layers))
        {
            Main.JumpTo(0.7f); await Frames(3);
            Maps.FlyTo(spec.Layer); float top = await Speed(); await Frames(3);
            if (Maps.Active != spec.Layer) GD.Print($"       vor der Kamera: {Maps.Active}, Nebel zieht: {Maps.Lifting}, Schrift: {Desk.Part<BoardOpening>().Busy}");
            Check($"Fahrt aus der Fabrik zu {spec.Name} in gleichmäßigem Tempo ({top:0.0})", Maps.Active == spec.Layer && top < 5);
            // Gebaut, gelaufen und abgerissen wird hier nicht
            var (x, y, plants) = (Sim.Player.X, Sim.Player.Y, Sim.Plants.Count);
            var at = (Maps.Camera.Lon, Maps.Camera.Lat);
            Hold(Key.D, true); await Wait(0.5); Hold(Key.D, false); await Frames(3);
            Check($"{spec.Name}: Tasten schieben die Karte, die Figur bleibt stehen", (Sim.Player.X, Sim.Player.Y) == (x, y) && at != (Maps.Camera.Lon, Maps.Camera.Lat));
            await Click(middle, MouseButton.Right); await Click(middle); await Frames(3);
            Check($"{spec.Name}: Klicks auf die Karte ändern in der Fabrik nichts", Sim.Plants.Count == plants && Sim.Orders.Count == 0 && Main.Detail == null && Sim.Player.MineTarget == null);
            int wrong = 0;
            for (int cell = 0; cell < Maps.Camera.Map(spec.Layer).Count; cell += 7) if (Maps.InView(cell) && Maps.CellAt(Maps.PointOf(cell)) != cell) wrong++;
            Check($"{spec.Name}: Jedes sichtbare Feld liegt unter seinem Bild ({wrong} falsch)", wrong == 0);
            await Work(spec.Name);
        }
        Main.FlyHome(); await Speed(); await Frames(5);
        Check("Von ganz oben zurück zur Figur", !Main.InRealm && !Main.IsFar && (Main.ToScreen * Main.View.PositionOf(Sim.Player)).DistanceTo(middle) < 40);
        Maps.FlyTo(Layer.Country); await Speed(); Main.Select(Tool.Belt); await Speed(); await Frames(3);
        Check("Ein Bauteil in die Hand nehmen bringt auch von der Karte zurück", !Main.InRealm && !Main.IsFar);
        Main.Select(Tool.None);

        foreach (var (w, h) in new[] { (1280, 720), (2560, 1080), (1024, 768), (900, 1200) })
        {
            GetWindow().Size = new Vector2I(w, h); await Frames(5);
            Main.JumpTo(0); await Frames(5);
            var before = MapOnScreen;
            Maps.FlyTo(Layer.Country); await Speed(); await Frames(3);
            var r = Maps.Camera.RectOf(Layer.Country); var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
            Check($"{w} x {h}: Das Land passt auf den Schirm", screen.Encloses(r) && screen.Encloses(before));
            Main.FlyHome(); await Speed();
            Check($"{w} x {h}: und zurück", !Main.InRealm && !Main.IsFar);
        }
        GetWindow().Size = new Vector2I(1600, 900); await Frames(5);
    }
}
