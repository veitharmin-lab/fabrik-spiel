using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Nur zum Prüfen, läuft nie im normalen Spiel. Aufruf: godot --path . -- --playtest --shot=bild.png
/// --demo baut direkt eine Beispielfabrik, --playtest spielt mit simulierter Maus und Tastatur,
/// auch einzeln als --playtest=fabrik und --playtest=team, dazu --playtest=forschung, --playtest=wind, --playtest=bahnhof, --playtest=solar, --playtest=oel, --playtest=wasser, --playtest=speichern, --playtest=klang, --playtest=abriss[,ORDNER] und --playtest=baender[,ORDNER für Bilder].
/// </summary>
public partial class DevTools : Node
{
    public required Main Main;
    World Sim => Main.Sim;
    int _failed;

    public override async void _Ready()
    {
        string? shot = null;
        bool play = false, factory = false, team = false; // die Teile hängen nicht voneinander ab und dürfen gleichzeitig laufen
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--demo") BuildDemo();
            if (a == "--shapes") BuildShapes();
            if (a == "--werk") BuildWorks();
            if (a == "--ohne-hud") HideHud();
            if (a.StartsWith("--steh=")) { var p = a["--steh=".Length..].Split('x'); (Sim.Player.X, Sim.Player.Y) = (int.Parse(p[0]) + 0.5, int.Parse(p[1]) + 0.5); await Frames(2); } // die Figur auf dieses Feld stellen
            if (a.StartsWith("--stufen=")) SetStages(a["--stufen=".Length..]);
            if (a.StartsWith("--lage=")) SetSupply(a["--lage=".Length..]);
            if (a == "--cables") BuildCables();
            if (a == "--merge") BuildMerge();
            if (a == "--figures") Main.View.ShowFigures = true;
            if (a.StartsWith("--city=")) BuildCities(int.Parse(a["--city=".Length..]));
            if (a.StartsWith("--steps=")) for (int i = int.Parse(a["--steps=".Length..]); i > 0; i--) Sim.Step();
            if (a == "--blackout") { while (Sim.Plants.Count > 1) Sim.Remove(Sim.Plants[^1].X, Sim.Plants[^1].Y); Sim.Step(); }
            if (a.StartsWith("--detail=")) { await Frames(8); var c = a["--detail=".Length..].Split('x'); await Click(new Vector2(int.Parse(c[0]), int.Parse(c[1]))); }
            if (a.StartsWith("--plans=")) await BuildPlans(a["--plans=".Length..]);
            if (a.StartsWith("--crew=")) BuildCrewDemo(int.Parse(a["--crew=".Length..]));
            if (a.StartsWith("--at=")) { var p = a["--at=".Length..].Split('x'); await Frames(2); Main.LookBy(WorldView.CellCenter(int.Parse(p[0]), int.Parse(p[1])) - Main.View.PositionOf(Sim.Player)); }
            if (a.StartsWith("--zoom=")) { if (Main.Region != null) await RegionReady(); Main.JumpTo(float.Parse(a["--zoom=".Length..], System.Globalization.CultureInfo.InvariantCulture)); await Frames(20); }
            if (a.StartsWith("--region-game=")) BuildRegionGame(int.Parse(a["--region-game=".Length..]));
            if (a == "--region-sun") BuildRegionSun();
            if (a == "--region-oil") BuildRegionOil();
            if (a.StartsWith("--oel-plan=")) await OilPlans(a["--oel-plan=".Length..]);
            if (a.StartsWith("--rohre=")) { GetWindow().MousePassthrough = true; await Frames(3); Main.Select(Tool.Pipe); await DragPipes([.. a["--rohre=".Length..].Split(',').Select(c => c.Split('x')).Select(c => (int.Parse(c[0]), int.Parse(c[1])))]); }
            if (a.StartsWith("--finale=")) await BuildFinale(a["--finale=".Length..]);
            if (a.StartsWith("--linepictures=")) { await LinePictures(a["--linepictures=".Length..]); GetTree().Quit(); return; }
            if (a == "--regiontest") { await PlaytestRegion(); play = true; }
            if (a.StartsWith("--realmtest")) { await PlaytestRealm(a.Contains('=') ? int.Parse(a["--realmtest=".Length..]) : 3); play = true; }
            if (a.StartsWith("--realmfilm=")) { await FilmRealm(a["--realmfilm=".Length..]); GetTree().Quit(); return; }
            if (a == "--regionplates") { await Frames(3); await RegionReady(); Main.JumpTo(0); await Frames(10); CheckPlates("Karte"); play = true; }
            if (a == "--regionfilm") { await FilmRegion(); GetTree().Quit(); return; }
            if (a == "--regionpace") { await PaceRegion(); play = true; }
            if (a.StartsWith("--clip=")) { await Clip(a["--clip=".Length..]); return; }
            if (a == "--wide") { await Frames(2); Main.JumpTo(0.4f); }
            if (a == "--demolished") { await Frames(3); Sim.Remove(Sim.Plants[0].X, Sim.Plants[0].Y); await Frames(20); }
            if (a == "--upgrades") { await Frames(3); await Press(Key.U); }
            if (a == "--cable-page") { await Frames(3); await Click(FindExact("Kabel").GetGlobalRect().GetCenter()); }
            if (a == "--plant-page") { await Frames(3); await Click(FindExact("Kraftwerke").GetGlobalRect().GetCenter()); }
            if (a.StartsWith("--earned=")) Sim.Credit(long.Parse(a["--earned=".Length..]));
            if (a.StartsWith("--story=")) Story(int.Parse(a["--story=".Length..]));
            if (a.StartsWith("--overview=")) // Reiter und Zeitraum, z. B. --overview=2,3
            {
                var p = a["--overview=".Length..].Split(',');
                await Frames(3);
                Main.OpenOverview((Overview.Page)int.Parse(p[0]));
                await Frames(3);
                if (p.Length > 1) await Click(FindExact(new[] { "1 min", "10 min", "1 Std", "Alles" }[int.Parse(p[1])]).GetGlobalRect().GetCenter());
            }
            if (a == "--contracts") { await Frames(3); Main.ToggleContracts(); await Frames(3); }
            if (a == "--sign") Sim.Do(CommandType.SignContract, 1);
            if (a == "--region") await Click(FindExact("Regionen").GetGlobalRect().GetCenter());
            if (a == "--menu") { await Frames(3); await Press(Key.Escape); }
            if (a.StartsWith("--labs=")) PlaceLabs(Sim, int.Parse(a["--labs=".Length..]));
            if (a.StartsWith("--known=")) foreach (var id in a["--known=".Length..].Split(',')) Sim.Learn(ResearchTree.All.First(t => t.Id == id).Tech);
            if (a.StartsWith("--points=")) { var n = a["--points=".Length..].Split(',').Select(int.Parse).ToArray(); Sim.Points = n[0]; for (int i = 1; i < n.Length; i++) Sim.GiveProbes((Probe)(i - 1), n[i]); }
            if (a == "--research") { await Frames(3); Main.ToggleResearch(); await Frames(3); }
            if (a.StartsWith("--pick=")) { await Click(FindExactLabel(a["--pick=".Length..].Replace('_', ' ')) + new Vector2(0, -50)); Move(new Vector2(60, 880)); }
            if (a == "--fuel") GetTree().ProcessFrame += () => { Refuel(Sim); }; // für Bilder: Die Bunker bleiben voll
            if (a == "--at-lab") { await Frames(2); var l = Sim.Labs[0]; Main.LookBy(WorldView.CellCenter(l.X + 1, l.Y + 1) - Main.View.PositionOf(Sim.Player)); await Frames(3); }
            if (a == "--lab-open") { await Click(Screen(Sim.Labs[0].X + 1, Sim.Labs[0].Y + 1)); Move(new Vector2(60, 880)); }
            if (a == "--lab-hover") { GetWindow().MousePassthrough = true; await Frames(3); Move(Screen(Sim.Labs[0].X + 1, Sim.Labs[0].Y + 1)); }
            if (a == "--double") Settings.Bind(Act.Slot5, Key.Q);
            if (a.StartsWith("--ui=")) Settings.SetUiScale(int.Parse(a["--ui=".Length..]));
            if (a == "--poles") BuildPoles();
            if (a == "--mills") BuildMills();
            if (a.StartsWith("--wind=")) BuildWind(a["--wind=".Length..]);
            if (a.StartsWith("--solar=")) { BuildSolar(a["--solar=".Length..]); await Frames(3); }
            if (a.StartsWith("--oel=")) { BuildOil(a["--oel=".Length..]); await Frames(3); }
            if (a.StartsWith("--wasser=")) { BuildWater(a["--wasser=".Length..]); await Frames(3); }
            if (a.StartsWith("--wasser-plan=")) await WaterPlans(a["--wasser-plan=".Length..]);
            if (a.StartsWith("--baender=")) { BuildBelts(a["--baender=".Length..]); await Frames(3); }
            if (a.StartsWith("--drag=")) await DragSolar(a["--drag=".Length..]);
            if (a.StartsWith("--freight-plans=")) await FreightPlans(a["--freight-plans=".Length..]);
            if (a.StartsWith("--freight=")) BuildFreight(a["--freight=".Length..]);
            if (a.StartsWith("--wind-plans=")) await WindPlans(a["--wind-plans=".Length..]);
            if (a.StartsWith("--wind-deal=")) await WindDeal(a["--wind-deal=".Length..]);
            if (a.StartsWith("--cell=")) { GetWindow().MousePassthrough = true; await Frames(8); var c = a["--cell=".Length..].Split('x'); Move(Screen(int.Parse(c[0]), int.Parse(c[1]))); await Frames(3); } // auf dieses Feld zeigen
            if (a.StartsWith("--open=")) { GetWindow().MousePassthrough = true; await Frames(8); var c = a["--open=".Length..].Split('x'); await Click(Screen(int.Parse(c[0]), int.Parse(c[1]))); }
            if (a == "--to-ore") { await Frames(2); var at = (from y in Enumerable.Range(4, Sim.Height - 8) from x in Enumerable.Range(4, Sim.Width - 8) where Sim.OreAt(x, y) == ItemType.IronOre && Sim.OreAt(x + 3, y + 3) == ItemType.IronOre orderby Math.Abs(x - Sim.StartX) + Math.Abs(y - Sim.StartY) select (x, y)).First(); GD.Print($"Eisen bei {at}"); (Sim.Player.X, Sim.Player.Y) = (at.x, at.y); (Sim.Player.PrevX, Sim.Player.PrevY) = (at.x, at.y); await Frames(5); }
            if (a.StartsWith("--time=")) Main.View.TimeOfDay = float.Parse(a["--time=".Length..], System.Globalization.CultureInfo.InvariantCulture);
            if (a == "--loss") BuildLongLine();
            if (a.StartsWith("--catalog=")) { Main.ToggleCatalog(); await Frames(3); await Click(FindExact(Catalog.Groups[int.Parse(a["--catalog=".Length..])]).GetGlobalRect().GetCenter()); Move(new Vector2(1500, 60)); }
            if (a.StartsWith("--reveal=")) await Reveal(a["--reveal=".Length..]);
            if (a.StartsWith("--mined=")) { Sim.SecondStageSeen = true; Sim.CoalMined = long.Parse(a["--mined=".Length..]); }
            if (a == "--close-problem") Main.ShowCloseProblem();
            if (a.StartsWith("--at-city")) for (int i = a.Contains('=') ? int.Parse(a["--at-city=".Length..]) : 1; i > 0; i--) { Main.ToggleCityView(); await Frames(2); }
            if (a.StartsWith("--money=")) Sim.Money = long.Parse(a["--money=".Length..]);
            if (a.StartsWith("--tool=")) Main.Select(Enum.Parse<Tool>(a["--tool=".Length..]));
            if (a.StartsWith("--mouse=")) { var at = a["--mouse=".Length..].Split('x'); GetWindow().MousePassthrough = true; await Frames(8); Move(new Vector2(int.Parse(at[0]), int.Parse(at[1]))); }
            if (a is "--playtest" or "--playtest=fabrik") play = factory = true;
            if (a is "--playtest" or "--playtest=team") play = team = true;
            if (a == "--playtest=forschung") { try { await Frames(3); await PlaytestResearch(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=sicht")) { try { await Frames(3); await PlaytestSight(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=stufen")) { try { await Frames(3); await PlaytestSteps(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=wind") { try { await Frames(3); await PlaytestWind(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=solar") { try { await Frames(3); await PlaytestSolar(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=oel") { try { await Frames(3); await PlaytestOil(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=wasser") { try { await Frames(3); await PlaytestWater(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=werk")) { try { await Frames(3); await PlaytestWorks(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=wachstum")) { try { await Frames(3); await PlaytestGrowth(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=stadt")) { try { await Frames(3); await PlaytestCity(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=kontur")) { try { await Frames(3); await PlaytestRoutes(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=abriss")) { try { await Frames(3); await PlaytestDemolish(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=baender")) { try { await Frames(3); await PlaytestBelts(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=abschluss")) { try { await Frames(3); await PlaytestFinale(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=weg")) { try { await Frames(3); await PlaytestPath(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=land")) { await Frames(3); await PlaytestBoard(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); play = true; }
            if (a.StartsWith("--playtest=anzeige")) { try { await Frames(3); await PlaytestDisplay(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=speichern") { await Frames(3); await PlaytestSaving(); play = true; }
            if (a.StartsWith("--playtest=dauer")) { var p = a.Split(','); await Frames(3); await PlaytestLong(p.Length > 1 ? int.Parse(p[1]) : 120, p.Length > 2 ? int.Parse(p[2]) : 40); play = true; }
            if (a == "--playtest=bahnhof") { try { await Frames(3); await PlaytestFreight(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=fenster")) { try { await Frames(3); await PlaytestWindows(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : ""); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=ansammeln")) { try { await Frames(3); await PlaytestEndurance(a.Split(',')[1..]); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=vertraege") { try { await Frames(3); await PlaytestDeals(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--playtest=klang") { try { await Frames(3); await PlaytestSound(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=labor")) { try { await Frames(3); await PlaytestLab(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--playtest=bedienung")) { try { await Frames(3); await PlaytestHandling(a.Contains(',') ? a[(a.IndexOf(',') + 1)..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--klangfilm") { await FilmSound(); GetTree().Quit(); return; }
            if (a.StartsWith("--klangreise=")) { await TourSound(a["--klangreise=".Length..]); GetTree().Quit(); return; }
            if (a == "--start") { try { await PlaytestStart(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a == "--landtest") { await PlaytestLand(); play = true; }
            if (a == "--windowtest") { await PlaytestWindow(); play = true; }
            if (a == "--pacing") { await Measure("Normales Fenster"); GetTree().Quit(); return; }
            if (a.StartsWith("--sichern=")) { System.IO.File.WriteAllText(a["--sichern=".Length..], SaveGame.Write(Sim)); GetTree().Quit(); return; }
            if (a == "--sprachwechsel") { try { await SwitchLanguage(); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--texte")) { try { await ReadTexts(a.Contains('=') ? a["--texte=".Length..] : null); } catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; } play = true; }
            if (a.StartsWith("--shot=")) shot = a["--shot=".Length..];
        }
        await Frames(5);
        try { if (factory) await PlaytestFactory(); if (team) await PlaytestTeam(); }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
        if (shot == null && !play) return;
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        if (shot != null) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); // kommt ohne Fenster nie
        if (shot != null) GD.Print($"Bild: {GetViewport().GetTexture().GetImage().SavePng(shot)}");
        TellMissing();
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    /// <summary>Was mit --sprache=en deutsch geblieben ist.</summary>
    internal static void TellMissing() { foreach (string text in Languages.Missing) GD.Print($"OHNE ÜBERSETZUNG {text}"); }

    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    void Check(string name, bool ok) { GD.Print($"{(ok ? "OK    " : "FEHLER")} {name}"); if (!ok) _failed++; }
    Vector2 Screen(int x, int y) => Main.GetCanvasTransform() * WorldView.CellCenter(x, y);
    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    MouseButtonMask _held; // gedrückte Tasten der Maus, wie sie ein echtes Ereignis auch mitbringt
    Vector2 _movedTo;
    void Move(Vector2 p) { Push(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = p - _movedTo, ButtonMask = _held }); _movedTo = p; }
    void Mouse(Vector2 p, MouseButton b, bool down)
    {
        var bit = b switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, MouseButton.Middle => MouseButtonMask.Middle, _ => (MouseButtonMask)0 };
        _held = down ? _held | bit : _held & ~bit;
        Push(new InputEventMouseButton { Position = p, GlobalPosition = p, ButtonIndex = b, Pressed = down, ButtonMask = _held });
    }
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

    async Task PlaytestTeam()
    {
        GetWindow().MousePassthrough = true;
        await Frames(3);
        CheckSmooth();
        PlaytestSave();
        PlaytestOldFiles();
        await PlaytestBefore();
        if (OperatingSystem.IsWindows()) await PlaytestClose(); // nur dort sperrt eine offene Datei auch das Ersetzen
        else GD.Print("--     Schließen bei gesperrter Datei: nur unter Windows prüfbar");
        await PlaytestHelper();
        await PlaytestTurns();
        await Measure("Normale Ansicht");
        for (int i = 0; i < 15; i++) Mouse(Screen((int)Sim.Player.X, (int)Sim.Player.Y), MouseButton.WheelDown, true);
        await Measure("Ganz herausgezoomt");
        await PlaytestSaveProblems(); // zuletzt, danach steht das Spiel
    }

    /// <summary>In alle acht Richtungen laufen: Die Figur schaut dorthin und behält die Richtung beim Stehen.</summary>
    async Task PlaytestTurns()
    {
        (Key[] keys, int facing)[] ways = { (new[] { Key.D }, 0), (new[] { Key.A }, 4), (new[] { Key.S }, 2), (new[] { Key.W }, 6),
            (new[] { Key.D, Key.S }, 1), (new[] { Key.A, Key.W }, 5), (new[] { Key.A, Key.S }, 3), (new[] { Key.D, Key.W }, 7) };
        int right = 0;
        foreach (var (keys, facing) in ways)
        {
            foreach (var k in keys) Hold(k, true);
            await Wait(0.25);
            bool going = Main.View.Facing == facing;
            foreach (var k in keys) Hold(k, false);
            await Wait(0.15);
            if (going && Main.View.Facing == facing) right++;
        }
        Check($"Figur schaut in {right} von 8 Richtungen richtig", right == 8);
    }

    async Task PlaytestFactory()
    {
        int hx = Sim.StartX, row = Sim.StartY + 1;
        await Frames(3); await Press(Key.U); // zu früh, darf das Fenster später nicht aufspringen lassen
        GetWindow().Size = new Vector2I(1600, 900); // ohne Bildschirm ist das Fenster sonst quadratisch
        GetWindow().MousePassthrough = true; // echte Mausbewegungen sollen den Test nicht stören
        await Frames(3);
        var coal = Screen(hx - 7, row - 1);
        Move(coal); await Frames(1);
        Mouse(coal, MouseButton.Left, true); await Wait(3); Mouse(coal, MouseButton.Left, false); await Frames(2);
        Check($"Kohle bei gedrückter Maus abgebaut ({Sim.Player.Pocket})", Sim.Player.Pocket is >= 3 and <= 5 && Sim.Player.MineTarget == null);
        await PlaytestWalk();
        Sim.Money = 1000;

        await Press(Key.Key3);
        await Click(Screen(hx - 4, row - 4));
        Check("Kraftwerk steht sofort", Sim.At(hx - 3, row - 3) is Plant { Dir: Dir.East });
        await Press(Key.Q);
        await Click(Screen(hx - 3, row - 3));
        Check($"Kohle per Klick ins Kraftwerk geschaufelt ({Sim.Plants[0].Coal})", Sim.Player.Pocket == 0 && Sim.Plants[0].Coal + Sim.CoalBurned is >= 3 and <= 5);

        await Press(Key.Key1);
        await Drag(new(hx - 6, row - 2), new(hx - 5, row - 2));
        Check("Band per Ziehen gebaut", Sim.At(hx - 6, row - 2) is Belt { Dir: Dir.East } && Sim.At(hx - 5, row - 2) is Belt { Dir: Dir.East });
        await Press(Key.Key2);
        await Click(Screen(hx - 8, row - 3)); await Built();
        Check("Mine gebaut, steht ohne Strom still", Sim.At(hx - 8, row - 3) is Miner { Dir: Dir.East, Working: false, Power: 0 });
        Move(Screen(hx - 8, row - 3)); await Frames(2);
        await Press(Key.Key5);
        await Click(Screen(hx - 5, row - 4)); await Built(); await Press(Key.Q); await Wait(0.2);
        Check("Strommast versorgt sie", Sim.At(hx - 5, row - 4) is Pole { Live: true } && Sim.Miners[0] is { Power: 100, Working: true });

        // Leitung zur Stadt: Entferntes bleibt Bauplan, bis die Figur vorbeiläuft
        await Press(Key.Key4);
        int cy = row - 3, sx = Sim.City.X - 1;
        await Drag(new(hx - 1, cy), new(hx + 6, cy));
        Check("Kabel per Ziehen verlegt", Sim.CableAt(hx - 1, cy) != null && Sim.Cables.Count + Sim.Orders.Count == 8);
        await Press(Key.Q);
        // am Kraftwerk vorbei, dann nördlich an der Leitung entlang
        await Walk(Key.D, () => Sim.Player.X > hx - 0.6);
        await Walk(Key.W, () => Sim.Player.Y < cy - 0.5);
        await Walk(Key.D, () => Sim.Player.X > sx - 3);
        await Press(Key.Key4);
        await Wait(0.3);
        await Drag(new(hx + 6, cy), new(sx, cy)); await Drag(new(sx, cy), new(sx, Sim.City.Y + 2));
        await Walk(Key.D, () => Sim.Player.X > sx - 2); await Built(); // von einem Fleck aus sind nicht beide Enden sicher in Reichweite
        await Press(Key.Q);
        await Until(() => Sim.City.FullyLit, 15);
        Check($"Stadt ist hell ({Sim.City.SuppliedKw} von {Sim.City.DemandKw} kW)", Sim.City.FullyLit);
        long earned = Sim.Earned;
        await Until(() => Sim.Earned > earned, 5);
        Check("Strom bringt Geld", Sim.Earned > earned);

        long cost = Sim.CostOf(Upgrade.MinerSpeed);
        Check("Teure Upgrades sind am Anfang noch nicht zu sehen", !Sim.IsVisible(Upgrade.CableCapacity));
        Sim.Credit(cost);
        await Frames(3);
        bool Shown(string text) => FindLabel(text) != null || TryButton(text) != null;
        Check("Upgrades sind zugeklappt, auch wenn man U zu früh gedrückt hat", !Shown("Schnellere Minen") && Shown("[U] Upgrades"));
        await Press(Key.U); await Frames(2);
        Check("Taste U öffnet das Fenster", Shown("Schnellere Minen") && !Shown("[U] Upgrades"));
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt es", !Shown("Schnellere Minen"));
        await Click(FindButton("[U] Upgrades").GetGlobalRect().GetCenter()); await Frames(3);
        await Click(BuyButton("Schnellere Minen").GetGlobalRect().GetCenter());
        Check("Upgrade per Knopf gekauft", Sim.LevelOf(Upgrade.MinerSpeed) == 1);
        await Press(Key.U); await Frames(2);
        Check("Taste U schließt es auch", !Shown("Schnellere Minen"));
        Sim.Credit(200);
        await Press(Key.U); await Frames(3);
        await Click(FindExact("Kabel").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Reiter Kabel zeigt nur Kabel", Shown("Mehr Strom") && !Shown("Schnellere Minen"));
        int carried = Sim.CableMaxKw;
        await Click(BuyButton("Mehr Strom").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Kabel-Upgrade gilt sofort", Sim.CableMaxKw > carried);
        await Press(Key.U);

        await Click(Screen(sx, cy), MouseButton.Right);
        await Until(() => Sim.City.SuppliedKw == 0, 3);
        Check("Kabel durchtrennt, Stadt ist dunkel", Sim.CableAt(sx, cy) == null && Sim.City.SuppliedKw == 0);
        await Press(Key.Key4); await Click(Screen(sx, cy)); await Press(Key.Q); await Wait(0.3);
        Check("Kabel geflickt, Stadt ist wieder hell", Sim.City.FullyLit);

        await Press(Key.Key3); await Click(Screen(hx - 3, row - 3), MouseButton.Right);
        Check("Rechtsklick mit Bauteil legt nur weg", Main.Tool == Tool.None && Sim.At(hx - 3, row - 3) is Plant);

        await PlaytestBehindBar();
        await PlaytestThroughBar();
        await PlaytestTip();
        await PlaytestDetails();
        await PlaytestFacts();
        await PlaytestCatalog();
        await PlaytestOverview();
        await PlaytestContracts();
        await PlaytestBlueprints();
        await PlaytestResearch();
        await PlaytestSettings();

        await Press(Key.Space);
        long tick = Sim.Tick; await Wait(0.3);
        Check("Pause hält an", Sim.Tick == tick);
        await Press(Key.Space); await Wait(0.3);
        Check("Pause endet", Sim.Tick > tick);
    }

    /// <summary>Menü öffnen, eine Taste umlegen, doppelt belegen, zurücksetzen und die Datei wieder einlesen.</summary>
    async Task PlaytestSettings()
    {
        bool Any(string text, bool exact = false)
        {
            foreach (var n in GetTree().Root.FindChildren("*", "", true, false))
                if (n is Control { } c && c.IsVisibleInTree() && (c is Label l && (exact ? l.Text == text : l.Text.Contains(text)) || c is Button b && b.Text.Contains(text))) return true;
            return false;
        }
        await Press(Key.Escape); await Frames(3);
        Check("Esc öffnet das Menü", Any("Einstellungen"));
        long tick = Sim.Tick; await Wait(0.3);
        Check("Im Menü steht das Spiel", Sim.Tick == tick);
        await Click(KeyButton(Act.Slot4).GetGlobalRect().GetCenter()); await Frames(2);
        await Press(Key.K); await Frames(3);
        Check("Neue Taste steht im Menü und in der Bauleiste", Settings.KeyOf(Act.Slot4) == Key.K && Any("K", true));
        await Click(KeyButton(Act.Slot5).GetGlobalRect().GetCenter()); await Frames(2);
        await Press(Key.K); await Frames(3);
        Check("Doppelte Belegung wird gemeldet", Any("K liegt doppelt: Leiste Platz 4, Leiste Platz 5"));
        string path = ProjectSettings.GlobalizePath("user://pruefung.cfg");
        Settings.Load(path); // gibt es noch nicht
        Settings.Bind(Act.Slot5, Key.P); Settings.SetUiScale(125); await Frames(3);
        Settings.ResetKeys(); Settings.Bind(Act.Slot5, Key.P); Settings.SetUiScale(125); Settings.Load(path); await Frames(3);
        Check("Einstellungen überstehen einen Neustart", Settings.KeyOf(Act.Slot5) == Key.P && Settings.UiScale == 125);
        Check($"Bei 125 % passt die Bauleiste ins Bild", Main.BarFits);
        System.IO.File.WriteAllText(path, "[bild]\nbilder=\"quatsch\"\n[tasten]\nPole=\"Escape\"\n");
        Settings.Load(path);
        Check("Falsche Werte in der Datei schaden nicht", Settings.Rate == 0 && Settings.KeyOf(Act.Slot5) == Key.Key5);
        System.IO.File.Delete(path); Settings.FilePath = null;
        Settings.SetUiScale(100); Settings.ResetKeys(); await Frames(3);
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt das Menü", !Any("Einstellungen"));
    }

    /// <summary>Startbildschirm: Wort eintippen, Landschaft wählen, warten, loslaufen.</summary>
    async Task PlaytestStart()
    {
        await Frames(5);
        Check("Am Anfang wählt man eine Landschaft", FindLabel("Neues Spiel") != null && FindLabel("Bergland") != null);
        foreach (var n in GetTree().Root.FindChildren("*", "LineEdit", true, false)) if (n is LineEdit { } e && e.IsVisibleInTree()) e.Text = "Kohle";
        await Click(FindExact("Schwer").GetGlobalRect().GetCenter()); await Frames(2);
        await Click(FindLabel("Bergland")!.GetGlobalRect().GetCenter()); await Frames(3);
        Check("Währenddessen steht da, dass man wartet", Sim == null && FindLabel("Die Karte entsteht, das dauert ein paar Sekunden.") != null);
        for (double t = 0; t < 240 && Sim == null; t += 0.1) await Wait(0.1); // auf vollem Rechner dauert es
        await Frames(5);
        Check("Danach steht man auf der Karte", Sim is { BiomeId: "bergland", Difficulty: Difficulty.Hard, Cities.Count: >= 8 and <= 12 } && Sim.Seed == MapGenerator.SeedFromText("Kohle") && FindLabel("Neues Spiel") == null);
        string saved = SaveGame.Write(Sim!);
        Check($"Der Spielstand ist klein ({saved.Length / 1024} KB) und lädt gleich", saved.Length < 400_000 && SaveGame.Write(SaveGame.Read(saved)) == saved);
        long tick = Sim!.Tick; await Wait(0.5);
        Check("Und es läuft", Sim.Tick > tick);
    }

    /// <summary>Bildrate im dichtesten Wald und zwischen den Felsen, nah und ganz herausgezoomt.</summary>
    async Task PlaytestLand()
    {
        await Frames(5);
        foreach (var (kind, name) in new[] { (Terrain.Forest, "Wald"), (Terrain.Rock, "Felsen") })
        {
            int best = -1, bx = 0, by = 0;
            for (int y = 25; y < Sim.Height - 25; y += 6)
                for (int x = 32; x < Sim.Width - 32; x += 6)
                {
                    int n = 0;
                    for (int cy = y - 24; cy < y + 24; cy += 3) for (int cx = x - 30; cx < x + 30; cx += 3) if (Sim.TerrainAt(cx, cy) == kind) n++;
                    if (n > best) (best, bx, by) = (n, x, y);
                }
            Main.LookBy(WorldView.CellCenter(bx, by) - Main.View.PositionOf(Sim.Player)); await Frames(3);
            await Measure($"{Sim.BiomeId}, {name}, normal");
            Main.JumpTo(0.4f);
            await Measure($"{Sim.BiomeId}, {name}, ganze Fabrikansicht");
            Main.JumpTo(0.7f);
            Main.LookBy(Main.View.PositionOf(Sim.Player) - WorldView.CellCenter(bx, by));
        }
    }

    /// <summary>Vollbild und Fenstergröße, braucht einen echten Bildschirm.</summary>
    async Task PlaytestWindow()
    {
        await Frames(5);
        string path = Settings.FilePath = ProjectSettings.GlobalizePath("user://pruefung.cfg");
        var screen = DisplayServer.ScreenGetSize();
        Settings.SetFullscreen(true); await Wait(1);
        Check($"Vollbild füllt den Bildschirm ({DisplayServer.WindowGetSize()} von {screen})", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == screen);
        Settings.SetFullscreen(false); await Wait(1);
        var (seen, room) = (DisplayServer.WindowGetSizeWithDecorations(), Settings.Room.Size);
        Check($"Ohne gewählte Größe passt das Fenster samt Rand auf den Bildschirm ({seen} auf {room}, {DisplayServer.WindowGetMode()})", seen.X <= room.X + 20 && seen.Y <= room.Y + 20); // ausgefüllt ragt Windows mit dem unsichtbaren Rand etwas hinaus
        Settings.SetWindowSize(Settings.FittingSizes()[0]); await Wait(1);
        Check($"Fenster hat die gewählte Größe ({DisplayServer.WindowGetSize()})", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed && DisplayServer.WindowGetSize() == Settings.FittingSizes()[0]);
        Settings.SetRate(30); Settings.SetVSync(false);
        Check("Bildrate begrenzt", Engine.MaxFps == 30);
        Settings.SetRate(0); Settings.SetVSync(true);
        Settings.FilePath = null; System.IO.File.Delete(path);
    }

    Button KeyButton(Act act)
    {
        string name = Array.Find(Settings.Defaults, d => d.act == act).name;
        foreach (var n in GetTree().Root.FindChildren("*", "Label", true, false))
            if (n is Label l && l.IsVisibleInTree() && l.Text == name && l.GetParent().GetChildOrNull<Button>(1) is { } b) return b;
        throw new Exception($"Taste fehlt: {name}");
    }

    /// <summary>Taste halten, bis die Figur da ist. Bleibt sie hängen, schlägt der Test fehl, statt endlos zu warten.</summary>
    async Task Walk(Key k, Func<bool> there)
    {
        Hold(k, true);
        for (double t = 0; t < 8 && !there(); t += 0.05) await Wait(0.05);
        Hold(k, false);
        if (!there()) throw new Exception($"Figur kommt mit {k} nicht weiter: {Sim.Player.X:F1}, {Sim.Player.Y:F1}");
    }

    /// <summary>Band über die untere Leiste ziehen und dort loslassen.</summary>
    async Task PlaytestBehindBar()
    {
        var bar = Main.SlotRect(0).GetCenter();
        var from = bar - new Vector2(0, 260);
        int before = Sim.Belts.Count + Sim.Orders.Count;
        await Press(Key.Key1);
        Move(from); Mouse(from, MouseButton.Left, true); await Frames(2);
        Move(bar); await Frames(3); Mouse(bar, MouseButton.Left, false); await Frames(2);
        Move(from + new Vector2(200, 0)); await Frames(3);
        Check($"Hinter der Leiste wird nichts gebaut ({Sim.Belts.Count + Sim.Orders.Count - before} statt 1)", Sim.Belts.Count + Sim.Orders.Count - before <= 1);
        await Press(Key.Q);
    }

    /// <summary>Ein Band und ein Kabel quer durch die Leiste und dahinter wieder heraus, langsam und mit einem Sprung.</summary>
    async Task PlaytestThroughBar()
    {
        var bar = Main.SlotRect(2);
        float edge = Main.SlotRect(0).Position.X; // links und rechts der Leiste ist gleich viel Platz
        var left = new Vector2(edge / 2, bar.GetCenter().Y);
        var right = new Vector2(1600 - edge / 2, left.Y);
        foreach (var (key, steps) in new[] { (Key.Key1, 1), (Key.Key1, 40), (Key.Key4, 1), (Key.Key4, 40) })
        {
            Sim.Money = 1000;
            await Press(key);
            Move(left); Mouse(left, MouseButton.Left, true); await Frames(2);
            for (int i = 1; i <= steps; i++) { Move(left.Lerp(right, (float)i / steps)); await Frames(1); }
            await Frames(2); Mouse(right, MouseButton.Left, false); await Frames(2);
            int hidden = 0, seen = 0; // sichtbar: links und rechts neben der Leiste
            void Count(int x, int y) { if (Main.HudCovers(Screen(x, y))) hidden++; else if (Screen(x, y).Y > bar.Position.Y - 60) seen++; }
            foreach (var o in Sim.Orders) Count(o.X, o.Y);
            foreach (var b in Sim.Belts) Count(b.X, b.Y);
            foreach (var c in Sim.Cables) Count(c.X, c.Y);
            Check($"{(key == Key.Key1 ? "Band" : "Kabel")} quer durch die Leiste: {hidden} unsichtbare, {seen} sichtbare Teile", hidden <= 2 && seen > 2); // ein Feld, das am Rand halb hervorschaut, darf man bebauen, wenn man darauf zeigt
            foreach (var o in new List<Order>(Sim.Orders)) Sim.CancelOrder(o.X, o.Y);
            await Press(Key.Q);
        }
    }

    /// <summary>Klick zeigt alle Werte, Kohle im Rucksack kommt weiter ins Kraftwerk.</summary>
    async Task PlaytestDetails()
    {
        var p = Sim.Plants[0];
        var at = Screen(p.X + 1, p.Y + 1);
        int pocket = Sim.Player.Pocket;
        Sim.Player.Pocket = 0;
        Move(at); await Frames(3);
        Check("Kraftwerk beim Draufzeigen: kurze Karte", Main.TipRect.Size is { X: > 0, Y: < 75 });
        await Click(at); await Frames(3);
        Check("Klick aufs Kraftwerk öffnet die Werte, die kurze Karte verschwindet", Main.Detail == p && FindLabel("Bunker") != null && Main.TipRect.Size.X == 0);
        await Click(FindExact("Verlauf").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Verlauf öffnet die Übersicht, das Werte-Fenster liegt nicht darüber", FindLabel("Übersicht") != null && FindLabel("Bunker") == null);
        await Press(Key.Escape); await Press(Key.Escape); await Frames(2);
        Check("Esc schließt erst die Übersicht, dann die Werte", Main.Detail == null && FindLabel("Bunker") == null && FindLabel("Übersicht") == null);
        if (Sim.Player.CanReach(p.X, p.Y, p.Size))
        {
            Sim.Player.Pocket = 3; p.Coal = 2;
            await Click(at); await Frames(2);
            Check("Mit Kohle im Rucksack schaufelt der Klick", Sim.Player.Pocket == 0 && Main.Detail == null);
        }
        else GD.Print("--     Kraftwerk nicht in Reichweite, Schaufeln nicht geprüft");
        Sim.Player.Pocket = pocket;
        Main.ToggleCityView(); await Frames(3);
        await Click(Screen(Sim.City.X + 3, Sim.City.Y + 3)); await Frames(3);
        Check("Klick auf die Stadt zeigt Level und Bedarf", Main.Detail == Sim.City && FindLabel($"Level {Sim.City.Level} von 5") != null && FindLabel("bekommt") != null);
        Check("Daneben steht, ab wie viel Strom das nächste Level kommt", Sim.City.Built || FindLabelWith($"Level {Sim.City.Level + 1} ab {Units.AtLeast(Sim.City.NextLevelKw)}") != null);
        await Press(Key.Escape); Main.ToggleCityView(); await Frames(2);
    }

    /// <summary>Zeigt auf jeden Knopf der Bauleiste: Die Werte stehen darüber und verdecken keinen Knopf.</summary>
    async Task PlaytestFacts()
    {
        for (int i = 0; i < World.BarSlots; i++)
        {
            if (Sim.Bar[i] == World.Empty) continue;
            string name = Catalog.Of(Sim.Bar[i]).Name;
            var button = Main.SlotRect(i);
            Move(button.GetCenter()); await Frames(3);
            Check($"Werte zu {name} beim Draufzeigen", Main.TipRect.Size.X > 0 && Main.TipRect.End.Y <= button.Position.Y);
        }
    }

    /// <summary>Zeigt nacheinander auf die Stadt am rechten, dann am unteren Bildrand.</summary>
    async Task PlaytestTip()
    {
        Main.ToggleCityView(); await Frames(3);
        var size = GetViewport().GetVisibleRect().Size;
        var city = Screen(Sim.City.X + Sim.City.Layout.Width / 2, Sim.City.Y + Sim.City.Layout.Height / 2);
        foreach (var edge in new[] { new Vector2(size.X - 4, size.Y / 2), new Vector2(size.X / 2, size.Y - 4) })
        {
            Main.LookBy((city - edge) / Main.GetCanvasTransform().Scale); await Frames(3);
            Move(edge); await Frames(3);
            var tip = Main.TipRect;
            Check($"Text an der Maus bleibt im Bild ({tip})", tip.Size.X > 0 && new Rect2(Vector2.Zero, size).Encloses(tip));
            Main.LookBy((edge - city) / Main.GetCanvasTransform().Scale); await Frames(2);
        }
        Main.ToggleCityView(); await Frames(2);
    }

    /// <summary>Schließen, während ein anderes Programm die Datei sperrt. Eigener Ordner, der echte Spielstand bleibt unberührt.</summary>
    async Task PlaytestClose()
    {
        string real = SaveFile.FilePath, dir = System.IO.Directory.CreateTempSubdirectory("fabrik-test").FullName;
        var leave = Main.Leave;
        int left = 0;
        SaveFile.FilePath = System.IO.Path.Combine(dir, SaveFile.Name);
        Main.Leave = () => left++;
        try
        {
            SaveFile.Open(); SaveFile.Write(Sim);
            string before = System.IO.File.ReadAllText(SaveFile.FilePath);
            Main.Saving = true;
            using (new System.IO.FileStream(SaveFile.FilePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
            {
                Main.Notification((int)Node.NotificationWMCloseRequest); await Frames(2);
                Check("Schließen bei gesperrter Datei fragt nach", left == 0 && Main.Closing != null);
                Main.Closing!.GetCancelButton().EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
                long tick = Sim.Tick; await Wait(0.3);
                Check("Weiterspielen geht danach", left == 0 && Main.Closing == null && Sim.Tick > tick);
                Main.Notification((int)Node.NotificationWMCloseRequest); await Frames(2);
                Main.Closing!.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
                Check("Noch gesperrt, also wird wieder gefragt", left == 0 && Main.Closing != null);
            }
            Main.Closing!.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
            Check("Wieder frei: gespeichert und beendet", left == 1 && System.IO.File.ReadAllText(SaveFile.FilePath) != before);
        }
        finally { Main.Saving = false; Main.Leave = leave; SaveFile.Unlock(); SaveFile.FilePath = real; System.IO.Directory.Delete(dir, true); }
    }

    async Task Drag(Vector2I from, Vector2I to)
    {
        Move(Screen(from.X, from.Y)); Mouse(Screen(from.X, from.Y), MouseButton.Left, true); await Frames(2);
        Move(Screen(to.X, to.Y)); await Frames(2); // schnelle Mausbewegung mit Sprung
        Mouse(Screen(to.X, to.Y), MouseButton.Left, false); await Frames(2);
    }

    /// <summary>Schreibt in einen eigenen Ordner, der echte Spielstand bleibt unberührt.</summary>
    void PlaytestSave()
    {
        string real = SaveFile.FilePath, dir = System.IO.Directory.CreateTempSubdirectory("fabrik-test").FullName;
        SaveFile.FilePath = System.IO.Path.Combine(dir, SaveFile.Name);
        try
        {
            Check("Ohne Datei beginnt ein neues Spiel", SaveFile.Open().State == SaveFile.State.None);
            bool ok = SaveFile.Write(Sim) && SaveFile.Write(Sim);
            string saved = SaveGame.Write(Sim);
            Check("Gespeichert und gleich wieder geladen", ok && SaveFile.Open().World is { } w && SaveGame.Write(w) == saved);
            using (new System.IO.FileStream(SaveFile.FilePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
                Check("Gesperrte Datei wird erkannt und nicht ersetzt", SaveFile.Open().State == SaveFile.State.Busy);
            Check("Danach ist alles noch da", System.IO.File.ReadAllText(SaveFile.FilePath) == saved);
            SaveFile.Unlock();
            using (new System.IO.FileStream(SaveFile.FilePath + ".offen", System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
                Check("Zweites Fenster darf weder laden noch speichern", SaveFile.Open().State == SaveFile.State.OtherWindow && !SaveFile.Write(Sim));
            System.IO.File.WriteAllText(SaveFile.FilePath, "{ kaputt");
            Check("Kaputte Datei wird gemeldet und bleibt liegen", SaveFile.Open().State == SaveFile.State.Unreadable && System.IO.File.ReadAllText(SaveFile.FilePath) == "{ kaputt");
            string Named(string kind) => System.IO.Path.Combine(dir, $"{SaveStem}.{kind}.json");
            Check("Vom Laden vorhin liegt eine Sicherung da, sie ist der ganze Stand", SaveFile.Backup() is var (copy, _, _) && System.IO.File.ReadAllText(copy) == saved && SaveFile.UseBackup(copy) && System.IO.File.Exists(copy) && SaveFile.Open().World is { } same && SaveGame.Write(same) == saved);
            Check("Der kaputte Stand liegt daneben", System.IO.Directory.GetFiles(dir, "*defekt*") is [var broken] && System.IO.File.ReadAllText(broken) == "{ kaputt");
            System.IO.Directory.CreateDirectory(SaveFile.FilePath + ".neu");
            Check("Kein Platz für die Sicherung: der jetzige Stand bleibt, wo er ist", SaveFile.Backup() is var (much, _, _) && !SaveFile.UseBackup(much) && System.IO.File.ReadAllText(SaveFile.FilePath) == saved);
            System.IO.Directory.Delete(SaveFile.FilePath + ".neu");
            var eve = new System.DateTime(2026, 12, 24, 18, 5, 0); foreach (string one in System.IO.Directory.GetFiles(dir, $"{SaveStem}.sicherung-*.json")) System.IO.File.Delete(one);
            System.IO.File.SetLastWriteTime(SaveFile.FilePath, eve); Check("Eine Sicherung trägt das Datum des Spielstands, nicht das der Kopie", SaveFile.Open().World != null && SaveFile.Backup() is (_, var when, _) && when == eve);
            var later = SaveGame.Read(saved); for (int i = 0; i < 10; i++) later.Step();
            System.IO.File.WriteAllText(Named("sicherung-20990101"), SaveGame.Write(later));
            Check("Auf Wunsch eine ältere Sicherung", SaveFile.Backup() is var (last, _, _) && last.EndsWith("20990101.json") && SaveFile.Backup(later.Tick) is var (older, _, _) && System.IO.File.ReadAllText(older) == saved && SaveFile.Backup(0) == null);
            string[] All(string kind) => System.IO.Directory.GetFiles(dir, $"{SaveStem}.{kind}-*.json");
            int mine = All("sicherung").Length;
            Check("Ein neues Spiel bekommt keine Sicherung vom alten angeboten", mine >= 2 && SaveFile.SetAside("alt") && SaveFile.Backup() == null && All("sicherung").Length == 0 && All("altsicherung").Length == mine);
            Check("  und am selben Tag seine eigene", SaveFile.Write(later) && SaveFile.Open().World != null && SaveFile.Backup() is var (own, _, _) && System.IO.File.ReadAllText(own) == SaveGame.Write(later));
            string update = Named($"sicherung-{DateTime.Now:yyyyMMdd}-000000-andere"); System.IO.File.Move(All("sicherung").Single(), update); SaveFile.Write(Sim);
            Check("Nach einem Update gibt es am selben Tag eine neue Sicherung", SaveFile.Open().World != null && All("sicherung").Length == 2 && SaveFile.Backup() is var (fresh, _, _) && System.IO.File.ReadAllText(fresh) == saved);
            Check("  aber nur eine", SaveFile.Open().World != null && All("sicherung").Length == 2);
            string stuck = update.Replace(".sicherung-", ".altsicherung-"); System.IO.Directory.CreateDirectory(stuck); System.IO.File.WriteAllText(System.IO.Path.Combine(stuck, "x"), "");
            Check("Lässt sich eine Sicherung nicht umbenennen, geht das neue Spiel trotzdem los", SaveFile.SetAside("neu") && !System.IO.File.Exists(SaveFile.FilePath));
            System.IO.Directory.Delete(stuck, true); foreach (string rest in All("*sicherung")) System.IO.File.Delete(rest);
            Check("  zurück zum alten", SaveFile.LastGames() is [var (first, _, _)] && SaveFile.BringBack(first) && System.IO.File.ReadAllText(SaveFile.FilePath) == saved);
            for (int day = 1; day <= 7; day++) System.IO.File.WriteAllText(Named($"sicherung-2099010{day}"), day == 7 ? "{ kaputt" : saved);
            Check("Eine kaputte Sicherung wird übersprungen, fünf bleiben", SaveFile.Open().World != null && All("sicherung").Length == 5 && SaveFile.Backup() is var (second, _, _) && second.EndsWith("20990106.json"));
            Check("Nach „Neues Spiel“ kommt man zurück", SaveFile.LastGames().Length == 0 && SaveFile.SetAside("alt") && SaveFile.Open().State == SaveFile.State.None && SaveFile.LastGames() is [var (old, _, _)] && SaveFile.BringBack(old)
                && SaveFile.LastGames().Length == 0 && SaveFile.Open().World is { } again && SaveGame.Write(again) == saved);
            System.IO.File.WriteAllText(Named("alt-1"), saved);
            Check("Ein vorhandener Spielstand wird dabei nie ersetzt", !SaveFile.BringBack(Named("alt-1")) && System.IO.File.Exists(Named("alt-1")));
            System.IO.File.Delete(SaveFile.FilePath + ".neu"); System.IO.Directory.CreateDirectory(SaveFile.FilePath + ".neu"); // so geht das Schreiben auf jedem System schief
            Check("Schreibfehler: der alte Stand bleibt ganz", !SaveFile.Write(Sim) && SaveFile.Open().World is { } kept && SaveGame.Write(kept) == saved);
        }
        finally { SaveFile.Unlock(); SaveFile.FilePath = real; System.IO.Directory.Delete(dir, true); }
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
        Sim.Credit(400);
        await Frames(2);
        await Press(Key.U); await Frames(3);
        await Click(BuyButton("Kleiner Gehilfe").GetGlobalRect().GetCenter());
        Check("Gehilfe per Knopf gekauft", Sim.Helpers.Count == 1);
        await Press(Key.U);
        int x = (int)Sim.Player.X, y = (int)Sim.Player.Y - 6;
        await Press(Key.Key1);
        await Click(Screen(x, y)); await Press(Key.Q);
        Check("Baustelle liegt außer Reichweite der Figur", Sim.OrderAt(x, y) != null && !Sim.Player.CanReach(x, y));
        await Built();
        Check("Gehilfe hat dort gebaut", Sim.At(x, y) is Belt);
        int px = (int)Sim.Player.X - 7, py = (int)Sim.Player.Y - 2;
        Move(Screen(px, py)); await Frames(2); await Press(Key.F); await Wait(4);
        await Press(Key.Key1); await Click(Screen(px, py)); await Press(Key.Q);
        Check("Bot per Taste geschickt, baut dort sofort", Sim.Post != null && !Sim.Player.CanReach(px, py) && Sim.At(px, py) is Belt);
        Sim.Remove(px, py);
    }

    /// <summary>Figur und Gehilfen bei der Arbeit, für Bilder.</summary>
    void BuildCrewDemo(int level)
    {
        BuildDemo();
        Sim.Money = 1_000_000;
        while (Sim.HelperLevel < level) Sim.TryBuyHelper();
        int hx = Sim.StartX, hy = Sim.StartY;
        Sim.Player.Y = Sim.Player.PrevY = hy + 4;
        for (int i = 0; i < 60; i++) Sim.Step();
        for (int i = 0; i < 9; i++) Sim.TryPlan(EntityKind.Belt, hx + 5 + i % 3, hy - 2 + i / 3 * 3, Dir.East);
        for (int i = 0; i < 3; i++) Sim.TryPlan(EntityKind.Plant, hx - 9 + i * 3, hy + 9, Dir.East);
        Main.Select(Tool.Plant);
    }

    Button? TryButton(string text)
    {
        foreach (var n in GetTree().Root.FindChildren("*", "Button", true, false))
            if (n is Button b && b.IsVisibleInTree() && b.Text.Contains(text)) return b;
        return null;
    }
    Button FindButton(string text) => TryButton(text) ?? throw new Exception($"Knopf fehlt: {text}");

    Label? FindLabel(string text)
    {
        text = T(text); // Prüfläufe nennen die Texte auf Deutsch, auch mit --sprache=en
        foreach (var n in GetTree().Root.FindChildren("*", "Label", true, false))
            if (n is Label l && l.IsVisibleInTree() && l.Text == text) return l;
        return null;
    }
    /// <summary>Preisknopf in der Zeile eines Upgrades.</summary>
    Button BuyButton(string name) => FindLabel(name)!.GetParent().GetParent().GetChild<Button>(-1);
    /// <summary>Karte im Baukatalog.</summary>
    Vector2 CardAt(string name) => CardOf(name)!.GetGlobalRect().GetCenter();
    /// <summary>Der Name kann auch in den Werten einer anderen Karte stehen, nur die Überschrift hängt direkt am Knopf.</summary>
    Button? CardOf(string name) => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text == T(name) && l.GetParent() is Button)?.GetParent<Button>();

    async Task DragTo(Vector2 from, Vector2 to)
    {
        Move(from); Mouse(from, MouseButton.Left, true); await Frames(2);
        for (int i = 1; i <= 5; i++) { Move(from.Lerp(to, i / 5f)); await Frames(1); }
        Mouse(to, MouseButton.Left, false); await Frames(3);
    }

    /// <summary>Baukatalog: Freischaltung, in die Leiste ziehen, Plätze tauschen, anklicken und bauen.</summary>
    async Task PlaytestCatalog()
    {
        Sim.Money = 100_000;
        long mined = Sim.CoalMined;
        await Press(Key.B); await Frames(3);
        Check("Taste B öffnet den Baukatalog, die Mühle fehlt noch", FindLabel("Mine") != null && FindLabel("Kohlemühle") == null);
        Sim.SecondStageSeen = true; Sim.CoalMined = 312; await Press(Key.Space); await Frames(3); // angehalten, sonst zählt die Mine dazwischen weiter
        Check("Dann steht sie gesperrt darin", FindLabel("Kohlemühle") != null && CardOf("Kohlemühle")!.Disabled && FindLabel($"Kohle abgebaut: {Sim.CoalMined} von 500 kg") != null);
        await Press(Key.Space);
        await DragTo(CardAt("Kohlemühle"), Main.SlotRect(5).GetCenter()); await Click(CardAt("Kohlemühle")); await Frames(2);
        Check("Gesperrtes lässt sich weder ziehen noch wählen", Sim.Bar[5] == World.Empty && Main.Tool == Tool.None);
        Sim.CoalMined = Math.Max(mined, MillRules.CoalToUnlock); await Frames(3);
        await DragTo(CardAt("Kohlemühle"), Main.SlotRect(5).GetCenter());
        Check("Mühle in die Leiste gezogen, Katalog bleibt offen", Sim.Bar[5] == EntityKind.Mill && Main.Tool == Tool.None && FindLabel("Kohlemühle") != null);
        await DragTo(Main.SlotRect(5).GetCenter(), Main.SlotRect(0).GetCenter());
        Check("Zwei Plätze getauscht", Sim.Bar[0] == EntityKind.Mill && Sim.Bar[5] == EntityKind.Belt && Main.Tool == Tool.None);
        await DragTo(Main.SlotRect(0).GetCenter(), Main.SlotRect(5).GetCenter());
        await Click(FindExact("Kraftwerke").GetGlobalRect().GetCenter()); await Frames(3);
        await Click(CardAt("Kraftwerk 2")); await Frames(3);
        Check("Anklicken schließt den Katalog und nimmt es in die Hand", Main.Tool == Tool.Plant2 && FindLabel("Kraftwerk 2") == null);
        await Place(EntityKind.Plant2);
        await Click(Main.SlotRect(5).GetCenter()); await Frames(2);
        Check("Klick auf die Leiste nimmt die Mühle", Main.Tool == Tool.Mill);
        await Place(EntityKind.Mill);
        await Press(Key.Q); await Press(Key.B); await Frames(2); await Press(Key.Escape); await Frames(2);
        Check("Esc schließt den Katalog", FindLabelWith("In die Leiste ziehen") == null);
    }

    /// <summary>Übersicht: Klick auf die Anzeigen öffnet den passenden Reiter, Zeitraum, Zeile anklicken, schließen.</summary>
    async Task PlaytestOverview()
    {
        Label Shown(string start)
        {
            foreach (var n in GetTree().Root.FindChildren("*", "Label", true, false)) if (n is Label l && l.IsVisibleInTree() && l.Text.StartsWith(start)) return l;
            throw new Exception($"Text fehlt: {start}");
        }
        await Click(Main.Hud.ReadoutRect("rucksack").GetCenter()); await Frames(3);
        bool Mined() => FindLabel(Units.Mass(Sim.CoalMined)) != null; // die Zahl im Fenster folgt einmal je Sekunde
        await Until(Mined, 3);
        Check("Klick auf den Rucksack öffnet die Rohstoffe", FindLabel("Übersicht") != null && FindLabel("Kohle abgebaut") != null && Mined());
        long tick = Sim.Tick; await Frames(20);
        Check("Das Spiel läuft dahinter weiter", Sim.Tick > tick);
        await Click(FindExact("Strom").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Reiter Strom", FindLabel("Kraftwerke könnten liefern") != null && FindLabel("Kohle abgebaut") == null);
        await Click(FindExact("Alles").GetGlobalRect().GetCenter()); await Click(Shown("Verlust in Kabeln").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Zeitraum und Zeile angeklickt, das Fenster bleibt offen", FindLabel("Höchstwert") != null && FindExact("Alles").ButtonPressed);
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt die Übersicht", FindLabel("Übersicht") == null);
        await Click(Main.Hud.ReadoutRect("geld").GetCenter()); await Frames(3);
        Check("Klick auf das Geld öffnet das Geld", FindLabel("Strom verkauft") != null && FindLabel("Gehilfen") != null);
        await Press(Key.B); await Frames(2);
        Check("Der Baukatalog löst sie ab", FindLabel("Übersicht") == null && FindLabel("Bauen") != null);
        await Press(Key.B); await Frames(2);
    }

    /// <summary>Volle Bunker, und für Verträge gilt der Nachschub als gesichert, auch ohne Minen.</summary>
    static void Refuel(World w) { foreach (var p in w.Plants) { p.Coal = p.Spec.Capacity; p.Endless = true; } }

    /// <summary>Verträge: Knopf erscheint mit dem Angebot, unterschreiben, Reiter, kündigen nur mit zweitem Klick.</summary>
    async Task PlaytestContracts()
    {
        var old = Sim;
        await Press(Key.V); await Frames(2);
        Check("Ohne Angebot gibt es kein Vertragsfenster", FindLabel("Verträge") == null);
        // Eine eigene kleine Welt mit zwei Städten nebeneinander
        var two = CityPlans.Roll(1, 2);
        var w = new World(old.Width, old.Height, 1, null, two.Select((p, i) => City.Square(6 + i * 40, 16, p)).ToList()) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps);
        w.Boost(3); for (int i = 0; i < 4; i++) w.TryBuy(Upgrade.CableCapacity);
        foreach (var (x, y, d) in new[] { (53, 17, Dir.West), (42, 17, Dir.East), (47, 23, Dir.North), (47, 12, Dir.South) }) w.TryPlace(EntityKind.Plant2, x, y, d);
        void Fuel() { Refuel(w); }
        Fuel(); for (int i = 0; i < 5; i++) w.Step();
        Main.Sim = w; Main.Saving = false;
        var city = w.Cities[1];
        await Frames(3);
        await Click(FindExact("[V] Verträge").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Knopf öffnet das Vertragsfenster mit dem Angebot", FindLabelWith("Dein erster Vertrag") != null && FindLabel(Units.Power(city.Offer!.Value.Kw)) != null);
        Fuel(); await Click(FindExact("Unterschreiben").GetGlobalRect().GetCenter()); await Frames(6);
        Check("Unterschrieben, der Strom fließt", city.Contract is { ShortTicks: 0 } c && c.SuppliedKw == c.Kw && FindLabel("Läuft seit heute") != null);
        for (int i = 0; i < World.TicksPerSecond; i++) w.Step(); // das Ansehen rechnet einmal je Sekunde
        Fuel(); await Frames(6);
        Check("Mit dem ersten Vertrag kommt das Ansehen dazu, die Konkurrenten erst im Land", TryButton("Ansehen") != null && TryButton("Konkurrenten") == null);
        await Click(FindExact("Regionen").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Reiter Regionen zeigt nur den Ausblick", FindLabel("Läuft seit heute") == null && FindLabelWith("Ganze Regionen als Kunden") != null);
        await Click(FindExact("Städte").GetGlobalRect().GetCenter()); await Frames(2);
        await Click(FindExact("Kündigen").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Kündigen fragt nach", city.Contract != null);
        await Click(FindExact("Wirklich kündigen").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Zweiter Klick kündigt", city.Contract == null && city.Offer == null);
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt das Fenster", FindLabel("Verträge") == null);
        Main.Sim = old;
        await Frames(2);
    }

    Vector2 FindExactLabel(string text) => FindLabel(text)!.GetGlobalRect().GetCenter();

    /// <summary>Stellt einen Mast und Labore an das erste Kraftwerk, bei dem Platz ist.</summary>
    static void PlaceLabs(World w, int count)
    {
        w.Money = Math.Max(w.Money, 1_000_000_000);
        foreach (var p in w.Plants.ToArray())
            for (int i = 0; i < 400 && w.Labs.Count < count; i++)
            {
                int x = p.X - 9 + i % 20, y = p.Y - 9 + i / 20;
                if (!w.InPoleReach(x, y).Contains(p) || !w.TryPlace(EntityKind.Pole, x, y, Dir.East)) continue;
                for (int k = 0; k < 169 && w.Labs.Count < count; k++) if (w.PoleFor(x - 6 + k % 13, y - 6 + k / 13, 3) != null) w.TryPlace(EntityKind.Lab, x - 6 + k % 13, y - 6 + k / 13, Dir.East);
                if (w.Labs.Count == 0) w.Remove(x, y);
            }
        for (int i = 0; i < 260; i++) { Refuel(w); w.Step(); }
    }

    /// <summary>Labor: gesperrt, frei, bauen, Werte und Vorrang. Forschungsfenster: Stufe wählen, erforschen, neue Richtungen.</summary>
    async Task PlaytestResearch()
    {
        var old = Sim;
        await Press(Key.T); await Frames(2);
        Check("Ohne zweite Stadt gibt es kein Forschungsfenster", FindLabel("Forschung") == null && TryButton("[T] Forschung") == null);
        var w = new World(old.Width, old.Height, 1, null, CityPlans.Roll(1, 2).Select((p, i) => City.Square(6 + i * 40, 16, p)).ToList()) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        Main.Sim = w; Main.Saving = false;
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps * 70 / 100); w.Cities[1].SetSteps(w.Cities[1].MaxSteps / 10);
        void Fuel() { Refuel(w); }
        w.TryPlace(EntityKind.Plant2, 13, 17, Dir.West);
        for (int i = 0; i < 40; i++) { Fuel(); w.Step(); }
        await Frames(3); await Press(Key.B); await Frames(3);
        await Click(FindExact("Forschung").GetGlobalRect().GetCenter()); await Frames(3);
        Check($"Labor steht gesperrt im Katalog, eine von zwei Städten", FindLabel("Labor") != null && FindLabel("Städte am Netz: 1 von 2") != null);
        w.TryPlace(EntityKind.Plant2, 42, 17, Dir.East); for (int i = 0; i < 40; i++) { Fuel(); w.Step(); }
        await Frames(3);
        await Click(CardAt("Labor")); await Frames(3);
        Check("Mit der zweiten Stadt frei, liegt in der Hand", Main.Tool == Tool.Lab && w.LabsFree);
        await Place(EntityKind.Lab);
        await Press(Key.Q);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps / 20); // es soll Strom übrig sein
        PlaceLabs(w, 1); await Frames(3);
        var lab = w.Labs[0];
        Check("Am Mast bekommt das Labor übrigen Strom", lab.Power == 100 && w.LabMode == LabMode.Rest);
        Main.LookBy(WorldView.CellCenter(lab.X + 1, lab.Y + 1) - Main.View.PositionOf(w.Player)); await Frames(3);
        var at = Screen(lab.X + 1, lab.Y + 1);
        w.Player.Pocket = 0; Fuel(); Move(at); await Frames(3);
        Check("Kurze Karte: Punkte und Strom", Main.TipRect.Size is { X: > 0, Y: < 75 } && FindLabel("10 Punkte pro Minute") != null);
        await Click(at); await Frames(3);
        Check("Klick öffnet die Werte", Main.Detail == lab && FindLabel("Strom für alle Labore") != null);
        await Click(FindExact("Vorrang").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Vorrang gewählt", w.LabMode == LabMode.First && FindExact("Vorrang").ButtonPressed && !FindExact("Übriger").ButtonPressed);
        await Click(FindExact("Aus").GetGlobalRect().GetCenter()); await Until(() => lab.Power == 0, 2); await Frames(2);
        Check("Aus: Das Labor steht dunkel da", w.LabMode == LabMode.Off && lab.Power == 0 && FindLabel("ausgeschaltet") != null);
        await Click(FindExact("Übriger").GetGlobalRect().GetCenter()); await Frames(3);
        await Click(FindExact("Forschung").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Knopf öffnet das Forschungsfenster, nur Kohle, Bots und Kameras sind da", FindLabel("Schnelle Mühlen") != null && FindLabel("Schnelle Rotoren") != null && FindLabel("Kameras") != null && FindLabel("Messtechnik") == null);
        Check("Das Werte-Fenster macht dem Forschungsfenster Platz", Main.Detail == lab && FindLabel("Strom für alle Labore") == null);
        Check("Die übernächste Stufe hat keinen Namen", FindLabel("Sparsame Motoren") != null && FindLabel("Heißer Kessel") == null);
        w.Points = 0; await Frames(2);
        Check("Ohne Punkte geht nichts", FindExact("Erforschen").Disabled);
        Check("Rechts steht, was es bringt: heute 1,5, danach 2,25 kg/s", FindLabel("Eine Kohlemühle mahlt") != null && FindLabel("1,5 kg/s") != null && FindLabel("2,25 kg/s") != null && FindLabel("Danach") != null && FindLabel("0 von 150") != null);
        Check("  und was danach kommt, aber keine Voraussetzung", FindLabel("Öffnet danach") != null && FindLabel("Voraussetzung") == null);
        w.Points = 150; await Frames(2);
        long tick = w.Tick;
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Until(() => w.Knows(Tech.FastMills) && w.Tick > tick, 2); await Frames(2);
        Check("Erforscht, die Punkte sind weg, das Spiel läuft weiter", w.Knows(Tech.FastMills) && w.Points < 5 && w.Tick > tick && FindLabel("Heißer Kessel") != null);
        w.BlueprintsFree = true; await Frames(3);
        Check("Mit der dritten Stadt kommen die drei anderen Richtungen", FindLabel("Messtechnik") != null && FindLabel("Sprengtrupp") != null && FindLabel("Rauchfilter") != null);
        w.Points = 99_999; w.GiveProbes(Probe.Green, 99); w.Learn(Tech.SmokeFilters); await Frames(2);
        await Click(FindExactLabel("Windrad") - new Vector2(0, 58)); await Frames(3);
        Check("Das Windrad lässt sich erforschen", !FindExact("Erforschen").Disabled);
        var known = ResearchTree.All.Where(t => t.Step < 3 && !w.Knows(t.Tech)).ToArray();
        foreach (var t in known) w.Learn(t.Tech);
        w.Points = 99_999; await Frames(3);
        Check("Alle Stufen passen ins Feld, und was es noch nicht gibt, steht nicht da", ResearchWindow.AllFit && FindLabel("Kristallmodule") != null && FindLabel("Elektro-Ofen") != null && FindLabel("Eigenes Depot") == null && FindLabel("Dampf") == null);
        w.GiveProbes(Probe.Blue, 999);
        await Click(FindExactLabel("Atomkraft") - new Vector2(0, 58)); await Frames(3);
        Check("Atomkraft sieht man, kann sie hier aber nicht erforschen", FindLabel("Sehr viel Strom aus sehr wenig Brennstoff.") != null && FindExact("Erforschen").Disabled);
        Check("  der Hinweis sagt, dass es sie ab dem Land gibt, und Kosten stehen keine da", FindLabel("Ab dem Land kannst du Atomkraft erforschen.") != null && FindLabel("Kosten") == null);
        await Press(Key.Escape); await Frames(2);
        Check("Esc schließt das Fenster, die Werte des Labors sind wieder da", FindLabel("Messtechnik") == null && FindLabel("Strom für alle Labore") != null);
        await Press(Key.T); await Frames(2); await Press(Key.V); await Press(Key.B); await Frames(3);
        Check("Der Baukatalog löst es ab, auch die Werte des Labors", FindLabel("Messtechnik") == null && FindLabel("Strom für alle Labore") == null && FindLabel("Bauen") != null);
        await Press(Key.Escape); Main.LookBy(Main.View.PositionOf(w.Player) - WorldView.CellCenter(lab.X + 1, lab.Y + 1));
        Main.Sim = old;
        await Frames(2);
    }

    /// <summary>Baupläne: erst gesperrt, dann mit der Maus aufnehmen, drehen, hinlegen, zurücknehmen, aus dem Katalog holen und löschen.</summary>
    async Task PlaytestBlueprints()
    {
        var old = Sim;
        var w = new World(old.Width, old.Height, 7) { Money = 100_000 };
        Main.Sim = w; Main.Saving = false;
        await Frames(3);
        await Press(Key.C); await Press(Key.B); await Frames(3);
        Check("Baupläne gibt es am Anfang noch nicht", Main.Tool == Tool.None && FindLabel("Bereich aufnehmen") == null && TryButton("Baupläne") == null);
        await Press(Key.Escape);
        w.BlueprintsFree = true;
        int x = w.StartX - 2, y = w.StartY - 2;
        for (int i = 0; i < 4; i++) w.TryPlace(EntityKind.Belt, x + i, y, Dir.East);
        w.TryPlace(EntityKind.Plant, x + 4, y - 1, Dir.East);
        await Frames(3);
        await Press(Key.C);
        await DragTo(Screen(x, y - 1), Screen(x + 4, y)); await Frames(2);
        Check("Mit C und der Maus aufgenommen, liegt in der Hand", w.Blueprints.Count == 1 && w.Blueprints[0].Parts.Length == 5 && Main.Held == w.Blueprints[0]);
        await Press(Key.R);
        Check("R dreht ihn", Main.HeldTurned!.Width == 3 && Main.HeldTurned.Height == 7);
        for (int i = 0; i < 3; i++) await Press(Key.R);
        var at = Screen(x + 3, y + 5);
        await Click(at); await Frames(2);
        Check("Hingelegt, die Teile warten oder stehen schon", w.Orders.Count + w.Belts.Count + w.Plants.Count == 10);
        await Until(() => w.Orders.Count == 0, 1);
        await Press(Key.Q); Check("Q legt ihn weg", Main.Held == null && Main.Tool == Tool.None);
        await Press(Key.B); await Frames(3);
        await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); await Frames(3);
        await Click(CardAt("10 MW")); await Frames(2);
        Check("Aus dem Katalog in die Hand genommen", Main.Held == w.Blueprints[0] && FindLabel("Bereich aufnehmen") == null);
        int rest = w.Orders.Count; // was vom ersten Mal noch wartet
        await Click(Screen(x - 5, y + 5)); await Press(Key.Q); await Wait(0.3); // weiter weg, wartet auf die Figur
        int waiting = w.Orders.Count; long money = w.Money;
        var o = w.Orders.Count > 0 ? w.Orders[^1] : null;
        if (o != null) await Click(Screen(o.X, o.Y), MouseButton.Right);
        Check($"Rechtsklick nimmt den ganzen Bauplan zurück ({waiting - rest} Teile)", waiting > rest && w.Orders.Count == rest && w.Money == money);
        await Press(Key.B); await Frames(3);
        Move(CardAt("10 MW")); await Frames(3);
        await Click(FindExact("×").GetGlobalRect().GetCenter()); await Frames(2);
        Check("Löschen fragt nach", w.Blueprints.Count == 1);
        await Click(FindExact("Löschen?").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Zweiter Klick löscht", w.Blueprints.Count == 0 && FindLabel("10 MW") == null);
        await Press(Key.Escape); await Frames(2);
        Main.Sim = old;
        await Frames(2);
    }

    /// <summary>Setzt, was in der Hand ist, auf einen freien Platz in Reichweite und reißt es wieder ab.</summary>
    async Task Place(EntityKind kind)
    {
        int size = World.SizeOf(kind), px = (int)Sim.Player.X, py = (int)Sim.Player.Y;
        for (int y = py - 5; y < py + 5; y++)
            for (int x = px - 5; x < px + 5; x++)
            {
                if (!Sim.Fits(kind, x, y) || Main.HudCovers(Screen(x, y)) || !Sim.Player.CanReach(x + size / 2, y + size / 2)) continue;
                // Der Mauszeiger sitzt in der Mitte des Gebäudes
                await Click(Screen(x + (size - 1) / 2, y + (size - 1) / 2)); await Built();
                foreach (var e in new Entity?[] { Sim.At(x, y), Sim.At(x + 1, y + 1), Sim.At(x + (size - 1) / 2, y + (size - 1) / 2) })
                    if (e?.Kind == kind) { Check($"{Catalog.Of(kind).Name} per Klick gebaut", true); Sim.Remove(e.X, e.Y); return; }
                Check($"{Catalog.Of(kind).Name} per Klick gebaut", false); return;
            }
        throw new Exception($"Kein Platz für {kind}");
    }

    Button FindExact(string text)
    {
        text = T(text);
        foreach (var n in GetTree().Root.FindChildren("*", "Button", true, false))
            if (n is Button b && b.IsVisibleInTree() && b.Text == text) return b;
        throw new Exception($"Knopf fehlt: {text}");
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
            int hx = w.StartX, y0 = w.StartY - 1;
            w.Money = 1000;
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
            w.Miners[0].OwnPower = true;
            for (int i = 0; i < 200; i++) w.Step();
            w.Remove(x0 - 2, y0);
            w.Step();

            const int sub = 4;
            float allowed = (float)w.BeltSpeed / Belt.Length * WorldView.TileW / sub + 0.05f;
            float items = 0;
            List<Vector2>? oldItems = null;
            for (int f = 0; f < 200 * sub; f++)
            {
                if (f % sub == 0) w.Step();
                var ni = new List<Vector2>();
                foreach (var b in w.Belts)
                    foreach (var it in b.Items) ni.Add(WorldView.ItemPosition(b, it, (float)(f % sub) / sub));
                items = Mathf.Max(items, Jump(oldItems, ni));
                oldItems = ni;
            }
            Check($"Items laufen glatt ({oldItems!.Count} Stück, größter Schritt {items:F2} px, erlaubt {allowed:F2})", oldItems.Count > 0 && items <= allowed);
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

    /// <summary>Mine und Kraftwerk in allen vier Richtungen, mit Band und Kabel an den Anschlüssen.</summary>
    void BuildShapes()
    {
        Sim.Money = 100_000;
        int hx = Sim.StartX, hy = Sim.StartY;
        foreach (Dir d in Enum.GetValues<Dir>())
        {
            bool done = false;
            for (int y = hy - 8; y < hy + 1 && !done; y++)
                for (int x = hx - 12; x < hx - 2 && !done; x++)
                {
                    bool free = true;
                    for (int cy = y - 2; cy < y + 4; cy++) for (int cx = x - 2; cx < x + 4; cx++) free &= Sim.At(cx, cy) == null;
                    if (!free || !Sim.TryPlace(EntityKind.Miner, x, y, d)) continue;
                    var (ox, oy) = World.OutputCell(x, y, 2, d);
                    for (int i = 0; i < 2; i++) Sim.TryPlace(EntityKind.Belt, ox + d.Dx() * i, oy + d.Dy() * i, d);
                    done = true;
                }
            int px = hx - 11 + (int)d * 6, py = hy + 6;
            Sim.TryPlace(EntityKind.Plant, px, py, d);
            Sim.TryPlace(EntityKind.Cable, px + 1 + d.Dx() * 2, py + 1 + d.Dy() * 2, d);
            Sim.TryPlace(EntityKind.Belt, px + 1 - d.Dx() * 2, py + 1 - d.Dy() * 2, d);
            Sim.Plants[^1].Coal = 6 * (1 + (int)d);
        }
        for (int i = 0; i < 300; i++) Sim.Step();
        HideHud();
        Main.Select(Tool.Plant); // Bauvorschau rechts oben
        Push(new InputEventMouseMotion { Position = new Vector2(1300, 200) });
    }

    void HideHud() { foreach (var c in Main.GetChildren()) if (c is CanvasLayer l) l.Visible = false; }

    /// <summary>Alle Kabelzustände nebeneinander vor einer halb dunklen Stadt.</summary>
    void BuildCables()
    {
        Sim.Money = 100_000;
        var city = Sim.City;
        city.SetSteps(45);
        int x = city.X - 1, y = city.Y + 2;
        void Row(int from, int to, int row) { for (int cx = from; cx <= to; cx++) Sim.TryPlace(EntityKind.Cable, cx, row, Dir.East); }
        Row(x - 8, x, y);                                              // drei Kraftwerke auf einem Kabel: an der Grenze
        for (int i = 0; i < 3; i++) Sim.TryPlace(EntityKind.Plant, x - 8 + i * 3, y - 3, Dir.South);
        Sim.TryPlace(EntityKind.Plant, x - 8, y + 1, Dir.East);        // eigene Leitung mit halber Last
        Row(x - 5, x, y + 2);
        Row(x - 5, x - 1, y + 4);                                      // tot, hängt an nichts
        Row(x - 5, x - 5, y + 3);                                      // unter Spannung, führt nirgends hin
        Sim.Remove(x - 5, y + 4);
        Sim.TryPlace(EntityKind.Belt, x - 2, y + 1, Dir.South); Sim.TryPlace(EntityKind.Belt, x - 2, y + 2, Dir.South); Sim.TryPlace(EntityKind.Belt, x - 2, y + 3, Dir.South);
        foreach (var p in Sim.Plants) p.Coal = Plant.CoalCapacity;
        Sim.Plants[^1].Coal = 1;
        Sim.Player.X = Sim.Player.PrevX = x - 3; Sim.Player.Y = Sim.Player.PrevY = y + 7;
        for (int i = 0; i < 5; i++) Sim.Step();
        HideHud();
    }

    /// <summary>Alle Städte zu so viel Prozent gebaut, mit Kraftwerken direkt an ihren Anschlüssen.</summary>
    void BuildCities(int percent)
    {
        Sim.Money = 1_000_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        Sim.Boost(); for (int i = 0; i < World.MaxUpgradeLevel; i++) Sim.TryBuy(Upgrade.CableCapacity);
        foreach (var c in Sim.Cities)
        {
            c.SetSteps(c.MaxSteps * percent / 100);
            foreach (var s in c.Layout.Sockets)
            {
                const int size = 4;
                int x = c.X + s.X, y = c.Y + s.Y;
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                Sim.TryPlace(EntityKind.Plant2, px, py, s.Dir.Opposite());
            }
        }
        for (int i = 0; i < 60; i++) { Refuel(Sim); Sim.Step(); }
    }

    /// <summary>
    /// Ein erfundenes Spiel von so vielen Minuten, damit die Übersicht etwas zu zeigen hat: Städte wachsen nacheinander,
    /// Kraftwerke und Upgrades kommen dazu, ab und zu fehlt eine Weile die Kohle.
    /// </summary>
    void Story(int minutes)
    {
        Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        var spots = Sim.Cities.SelectMany((c, i) => c.Layout.Sockets.Select((s, k) => (c, s, minute: 2 + i * 45 + k * 14))).OrderBy(e => e.minute).ToList();
        var stages = new[] { Upgrade.MinerSpeed, Upgrade.BeltSpeed, Upgrade.Plant1, Upgrade.CableCapacity, Upgrade.Plant2 };
        for (int t = 0; t < minutes * 60; t++)
        {
            while (spots.Count > 0 && spots[0].minute * 60 <= t)
            {
                var (c, s, _) = spots[0]; spots.RemoveAt(0);
                var kind = c == Sim.City ? EntityKind.Plant : EntityKind.Plant2;
                int size = World.SizeOf(kind), x = c.X + s.X, y = c.Y + s.Y;
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                Sim.Credit(Math.Max(0, Sim.CostOf(kind) - Sim.Money));
                Sim.TryPlace(kind, px, py, s.Dir.Opposite());
            }
            if (t % 1500 == 1499) { Sim.TryBuy(stages[t / 1500 % stages.Length]); Sim.TryBuyHelper(); }
            bool short_ = t % 2400 is > 2250 and < 2300 || minutes * 60 - t is > 200 and < 235;
            for (int i = 0; i < World.TicksPerSecond; i++)
            {
                if (!short_) foreach (var p in Sim.Plants) { int need = p.Spec.Capacity - p.Coal; if (need < 5) continue; p.Coal += need; Sim.CoalMined += need; }
                Sim.Step();
            }
        }
    }

    /// <summary>Zwei Kraftwerke, deren Kabel vor der Stadt in eines zusammenlaufen.</summary>
    void BuildMerge()
    {
        Sim.Money = 100_000;
        var city = Sim.City;
        city.SetSteps(14);
        int x = city.X - 1, y = city.Y + 3;
        void Row(int from, int row) { for (int cx = from; cx < x - 3; cx++) Sim.TryPlace(EntityKind.Cable, cx, row, Dir.East); }
        Sim.TryPlace(EntityKind.Plant, x - 11, y - 1, Dir.East); Row(x - 8, y);
        Sim.TryPlace(EntityKind.Plant, x - 11, y + 2, Dir.East); Row(x - 8, y + 3);
        for (int cy = y; cy <= y + 3; cy++) Sim.TryPlace(EntityKind.Cable, x - 3, cy, Dir.North);
        for (int cx = x - 2; cx <= x; cx++) Sim.TryPlace(EntityKind.Cable, cx, y, Dir.East);
        foreach (var p in Sim.Plants) p.Coal = Plant.CoalCapacity;
        Sim.Player.X = Sim.Player.PrevX = x - 4; Sim.Player.Y = Sim.Player.PrevY = y + 5;
        for (int i = 0; i < 5; i++) Sim.Step();
    }

    /// <summary>Minen in allen Richtungen an verbundenen Masten, eine außer Reichweite, dazu ein Mast an einem Kabel.</summary>
    void BuildPoles()
    {
        BuildDemo();
        Sim.Money = 100_000;
        int hx = Sim.StartX, hy = Sim.StartY;
        int n = 0;
        for (int y = hy - 6; y < hy + 6; y++)
            for (int x = hx - 14; x < hx - 3 && n < 5; x++)
                if (Sim.Fits(EntityKind.Miner, x, y) && Sim.CoalUnder(x, y) >= 3 && Sim.TryPlace(EntityKind.Miner, x, y, (Dir)(n % 4))) n++;
        Sim.TryPlace(EntityKind.Pole, hx - 6, hy + 4, Dir.East);
        Sim.TryPlace(EntityKind.Pole, hx + 2, hy + 4, Dir.East);
        Sim.TryPlace(EntityKind.Pole, hx + 8, hy - 1, Dir.East); // steht am Kabel
        Sim.TryPlace(EntityKind.Pole, hx - 2, hy + 14, Dir.East); // allein, tot
        foreach (var p in Sim.Plants) p.Coal = Plant.CoalCapacity;
        for (int i = 0; i < 60; i++) Sim.Step();
    }

    /// <summary>Eine lange Leitung in Schleifen, für Verlust und Flimmern.</summary>
    void BuildLongLine()
    {
        Sim.Money = 100_000; Sim.City.SetSteps(12);
        int y = Sim.City.Y + 2, right = Sim.City.X - 1, left = 6;
        void Line(int x0, int x1, int row) { for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++) Sim.TryPlace(EntityKind.Cable, x, row, Dir.East); }
        Line(left, right, y);
        for (int i = 1; i <= 4; i++) { int row = y + i * 2; Line(left, right - 1, row); Sim.TryPlace(EntityKind.Cable, i % 2 == 1 ? left : right - 1, row - 1, Dir.South); }
        Sim.TryPlace(EntityKind.Plant, right - 1, y + 7, Dir.West); Sim.TryPlace(EntityKind.Plant, right - 4, y + 9, Dir.North);
        foreach (var p in Sim.Plants) p.Coal = Plant.CoalCapacity;
        for (int i = 0; i < 20; i++) Sim.Step();
    }

    /// <summary>Mühle und Kraftwerk 2 in allen vier Richtungen, zwei mit Staub und zwei mit Kohle.</summary>
    void BuildMills()
    {
        Sim.Money = 1_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        Sim.City.SetSteps(60);
        int hx = Sim.StartX - 16, hy = Sim.StartY - 4;
        foreach (Dir d in Enum.GetValues<Dir>())
        {
            int x = hx + (int)d * 8, dx = d.Dx(), dy = d.Dy();
            Sim.TryPlace(EntityKind.Mill, x, hy, d);
            var (ox, oy) = World.OutputCell(x, hy, 2, d);
            for (int i = 0; i < 2; i++) Sim.TryPlace(EntityKind.Belt, ox + dx * i, oy + dy * i, d);
            Sim.TryPlace(EntityKind.Pole, x + 3, hy + 3, d);
            Sim.TryPlace(EntityKind.Plant2, x, hy + 6, d);
        }
        for (int i = 0; i < 600; i++)
        {
            foreach (var m in Sim.Mills) m.Input = 4;
            foreach (var p in Sim.Plants) { p.Coal = 12 * (1 + (int)p.Dir); p.Dust = p.Dir is Dir.East or Dir.South ? 40 : 0; }
            Sim.Step();
        }
    }

    /// <summary>
    /// Vier gleiche Reihen aus drei Minen und einem Kraftwerk, daneben Kohle für eine zweite Hälfte. Dann aufnehmen (mark), in der Hand
    /// halten (hand, gedreht), hinlegen (baustelle) oder im Katalog ansehen (katalog).
    /// </summary>
    async Task BuildPlans(string what)
    {
        Sim.Money = 1_000_000; Sim.BlueprintsFree = true;
        int x = Sim.StartX - 13, y = Sim.StartY - 7;
        for (int cy = y; cy < y + 20; cy++) for (int cx = x; cx < x + 26; cx++) { while (Sim.Remove(cx, cy)) { } }
        for (int side = 0; side < 2; side++) for (int row = 0; row < 4; row++) Sim.PutCoal(x + side * 13, y + row * 5, 4);
        for (int row = 0; row < 4; row++)
        {
            int top = y + row * 5;
            Sim.TryPlace(EntityKind.Miner, x, top, Dir.South); Sim.TryPlace(EntityKind.Miner, x + 2, top, Dir.South); Sim.TryPlace(EntityKind.Miner, x, top + 3, Dir.North);
            for (int cx = x; cx < x + 5; cx++) Sim.TryPlace(EntityKind.Belt, cx, top + 2, Dir.East);
            Sim.TryPlace(EntityKind.Pole, x + 3, top + 3, Dir.East);
            Sim.TryPlace(EntityKind.Plant, x + 5, top + 1, Dir.East);
            for (int cy = top; cy < top + 5; cy++) Sim.TryPlace(EntityKind.Cable, x + 8, cy, Dir.East);
        }
        foreach (var p in Sim.Plants) p.Coal = 12;
        for (int i = 0; i < 400; i++) Sim.Step();
        await Frames(3);
        var (from, to) = (Screen(x, y), Screen(x + 8, y + 19));
        if (what == "mark") { await Press(Key.C); Move(from); Mouse(from, MouseButton.Left, true); await Frames(2); Move(Screen(x + 7, y + 13)); return; }
        Sim.Do(CommandType.SaveBlueprint, y * Sim.Width + x, (y + 9) * Sim.Width + x + 8);
        Sim.Do(CommandType.SaveBlueprint, y * Sim.Width + x, (y + 4) * Sim.Width + x + 8);
        Sim.Do(CommandType.SaveBlueprint, y * Sim.Width + x, (y + 19) * Sim.Width + x + 8);
        if (what == "katalog") { Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); Move(new Vector2(700, 200)); return; }
        Main.TakeBlueprint(Sim.Blueprints[2]);
        if (what == "gedreht") await Press(Key.R);
        Move(Screen(x + 13 + 4, y + 10)); await Frames(3);
        if (what != "baustelle") return;
        for (int i = 0; i < 3; i++) Sim.TryBuyHelper();
        Sim.Money = 1200;
        Mouse(Screen(x + 13 + 4, y + 10), MouseButton.Left, true); await Frames(2); Mouse(Screen(x + 13 + 4, y + 10), MouseButton.Left, false);
        await Press(Key.Q);
        for (int i = 0; i < 50; i++) Sim.Step();
        Main.Do(Act.Pause);
    }

    /// <summary>Kleine laufende Fabrik mit Leitung zur Stadt.</summary>
    void BuildDemo()
    {
        Sim.Money = 1000;
        int x = Sim.StartX - 5, belt = Sim.StartY - 1, wire = belt - 1;
        Sim.TryPlace(EntityKind.Miner, x - 2, belt - 1, Dir.East);
        Sim.TryPlace(EntityKind.Miner, x - 4, belt - 2, Dir.South);
        for (int cx = x - 4; cx < x - 2; cx++) Sim.TryPlace(EntityKind.Belt, cx, belt, Dir.East);
        Sim.TryPlace(EntityKind.Belt, x, belt, Dir.East);
        Sim.TryPlace(EntityKind.Plant, x + 1, belt - 2, Dir.East);
        for (int cx = x + 4; cx < Sim.City.X; cx++) Sim.TryPlace(EntityKind.Cable, cx, wire, Dir.East);
        for (int cy = wire + 1; cy <= Sim.City.Y + 2; cy++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, cy, Dir.South);
        Sim.TryPlace(EntityKind.Pole, x, belt - 2, Dir.East);
        Sim.Plants[^1].Coal = 6; // von Hand angeheizt
        for (int i = 0; i < 2400; i++) Sim.Step();
    }
}
