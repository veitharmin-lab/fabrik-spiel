using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Klang prüfen und aufnehmen. --playtest=klang prüft, wann was klingt. --klangfilm spielt eine kurze Szene von der Hacke bis zum Stromausfall,
/// --klangreise=x,y,Zoom,Sekunden[,Uhrzeit];... (x = -1: bei der Figur, welt: hinaus bis zur Weltkugel) fährt durch einen Spielstand (mit --laden). Aufnehmen mit Bild und Ton:
/// xvfb-run -a godot --path . --write-movie film.avi --fixed-fps 30 -- --klangfilm
/// </summary>
public partial class DevTools
{
    readonly List<string> _heard = new();
    bool Heard(string name) => _heard.Contains(name);

    void HoldFuel() { foreach (var p in Sim.Plants) p.Coal = Math.Max(p.Coal, 12); }

    /// <summary>Kleine erste Fabrik mit drei Minen, Kraftwerk, zwei Windrädern und dem Kabel zur Stadt. Gibt zurück, wo die Minen stehen.</summary>
    Vector2I BuildSoundScene()
    {
        Sim.Money = 100_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind }) Sim.Learn(t);
        Sim.GivePieces(EntityKind.Turbine, 4);
        int x = Sim.StartX + 2, belt = Sim.StartY - 1;
        Clear(x - 12, belt - 8, Sim.City.X - 1, belt + 8);
        Sim.PutCoal(x - 9, belt - 3, 2); Sim.PutCoal(x - 6, belt - 3, 2); Sim.PutCoal(x - 8, belt + 2, 4); Sim.PutCoal(x - 11, belt + 1, 3);
        Sim.TryPlace(EntityKind.Miner, x - 9, belt - 3, Dir.South); Sim.TryPlace(EntityKind.Miner, x - 6, belt - 3, Dir.South); Sim.TryPlace(EntityKind.Miner, x - 5, belt + 1, Dir.North);
        Belts(x - 9, belt - 1, Dir.South, 1); Belts(x - 6, belt - 1, Dir.South, 1);
        for (int c = x - 9; c <= x; c++) Sim.TryPlace(EntityKind.Belt, c, belt, Dir.East);
        Sim.TryPlace(EntityKind.Plant, x + 1, belt - 1, Dir.East);
        Cables(x + 4, Sim.City.X - 1, belt);
        for (int y = Math.Min(belt, Sim.City.Y + 2); y <= Math.Max(belt, Sim.City.Y + 2); y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.South);
        for (int i = 0; i < 3; i++) Sim.TryPlace(EntityKind.Plant, x + 9 + i * 4, belt - 3, Dir.South); // damit der Strom für die Stadt reicht
        Sim.TryPlace(EntityKind.Turbine, x + 6, belt - 2, Dir.East); Sim.TryPlace(EntityKind.Turbine, x + 6, belt + 1, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x - 3, belt - 2, Dir.East); Sim.TryPlace(EntityKind.Pole, x + 1, belt - 2, Dir.East);
        Sim.City.SetSteps(Sim.City.MaxSteps / 6);
        for (int i = 0; i < 1500; i++) { HoldFuel(); Sim.Step(); }
        (Sim.Player.X, Sim.Player.Y) = (Sim.Player.PrevX, Sim.Player.PrevY) = (x - 8.5, belt + 1.4);
        return new(x, belt);
    }

    /// <summary>Die Stadt wächst um ein Level.</summary>
    void GrowCity() { int level = Sim.City.Level; for (int s = Sim.City.Steps + 2; Sim.City.Level == level && s < Sim.City.MaxSteps; s += 2) Sim.City.SetSteps(s); }

    void LookAt(double x, double y) => Main.LookBy(new Vector2((float)x * WorldView.TileW, (float)y * WorldView.TileH) - (Main.ToScreen.AffineInverse() * (GetViewport().GetVisibleRect().Size / 2)));

    /// <summary>Kamera in Ruhe von hier nach dort.</summary>
    async Task Glide(Vector2 from, Vector2 to, double seconds)
    {
        for (double t = 0; t < seconds; t += GetProcessDeltaTime()) { float u = Mathf.SmoothStep(0, 1, (float)(t / seconds)); LookAt(Mathf.Lerp(from.X, to.X, u), Mathf.Lerp(from.Y, to.Y, u)); await Frames(1); }
    }

    /// <summary>Wartet in der Zeit des Films, nicht in der des Rechners.</summary>
    async Task Roll(double seconds) { for (double t = 0; t < seconds; t += GetProcessDeltaTime()) await Frames(1); }

    async Task FilmSound()
    {
        GetWindow().MousePassthrough = true;
        double film = 0; void Mark(string what) => GD.Print($"[{film:0.0}] {what}");
        GetTree().ProcessFrame += () => film += GetProcessDeltaTime();
        Sounds.Played = name => GD.Print($"[{film:0.00}] Klang {name}");
        bool fuel = true; GetTree().ProcessFrame += () => { if (fuel) HoldFuel(); };
        var at = BuildSoundScene();
        Main.View.TimeOfDay = 0.3f; Main.JumpTo(1.1f); await Frames(3);
        LookAt(at.X - 5, at.Y + 0.5);
        Mark("Minen, Kohle von Hand");
        var coal = Screen(at.X - 10, at.Y + 2); Move(coal); await Roll(1.5);
        Mouse(coal, MouseButton.Left, true); await Roll(5); Mouse(coal, MouseButton.Left, false); await Roll(1);
        Mark("Bauen: Band, Mast, Mine, Abriss");
        (Sim.Player.X, Sim.Player.Y) = (Sim.Player.PrevX, Sim.Player.PrevY) = (at.X - 0.5, at.Y + 1.6);
        await Glide(new(at.X - 5, at.Y + 0.5f), new(at.X - 1, at.Y + 3), 1);
        await Press(Key.Key1); var a = new Vector2I(at.X - 2, at.Y + 3);
        Move(Screen(a.X, a.Y)); await Roll(.4); Mouse(Screen(a.X, a.Y), MouseButton.Left, true);
        for (int i = 1; i <= 5; i++) { await Roll(0.12); Move(Screen(a.X + i, a.Y)); }
        await Roll(.2); Mouse(Screen(a.X + 5, a.Y), MouseButton.Left, false); await Roll(.7);
        await Press(Key.Key5); await Click(Screen(a.X + 1, a.Y + 1)); await Roll(.8);
        await Press(Key.Key3); await Click(Screen(a.X + 3, a.Y + 2)); await Roll(1.8);
        await Click(Screen(a.X + 3, a.Y + 2)); await Roll(1); // steht schon etwas
        await Press(Key.Q); await Click(Screen(a.X + 3, a.Y + 2), MouseButton.Right); await Roll(1.5);
        Mark("zum Kraftwerk und zu den Windrädern");
        Move(new Vector2(800, 60));
        await Glide(new(at.X - 1, at.Y + 3), new(at.X + 5, at.Y), 3); await Roll(5);
        Mark("zur Stadt");
        var city = new Vector2(Sim.City.Layout.X + Sim.City.Layout.Width / 2f, Sim.City.Layout.Y + Sim.City.Layout.Height / 2f);
        await Glide(new(at.X + 5, at.Y), city, 3); await Roll(4);
        Mark("Stufe"); GrowCity(); await Roll(4);
        Mark("Strom weg");
        fuel = false; foreach (var p in Sim.Plants) p.Coal = 0;
        var gone = Enumerable.Range(Sim.City.X - 3, 2).ToArray(); foreach (int c in gone) Sim.Remove(c, at.Y);
        await Roll(6);
        Mark("Strom da"); fuel = true; foreach (int c in gone) Sim.TryPlace(EntityKind.Cable, c, at.Y, Dir.East); await Roll(6);
        Mark("Nacht, von oben"); Main.View.TimeOfDay = 0.85f;
        for (int i = 0; i < 60; i++) { Main.JumpTo(Mathf.Lerp(1.1f, 0.42f, Mathf.SmoothStep(0, 59, i))); await Frames(1); }
        await Roll(5); Mark("Ende");
    }

    async Task TourSound(string stops)
    {
        double film = 0; GetTree().ProcessFrame += () => film += GetProcessDeltaTime();
        Sounds.Played = name => GD.Print($"[{film:0.00}] Klang {name}");
        if (Main.Region != null) await RegionReady();
        foreach (var stop in stops.Split(';'))
        {
            if (stop.StartsWith("welt")) { await RealmReady(); Main.FlyTo(Layer.Planet); await Roll(6); GD.Print($"[{film:0.0}] Weltkugel: Wind {Main.Sound.LevelOf("wind"):0.00}"); continue; }
            var p = stop.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Main.JumpTo(p[2]); if (p[0] >= 0) LookAt(p[0], p[1]); if (p.Length > 4) Main.View.TimeOfDay = p[4];
            await Roll(p[3] - 0.05);
            GD.Print($"[{film:0.0}] {stop}: " + string.Join(", ", Sounds.All.Keys.Select(k => (k, v: Main.Sound.LevelOf(k))).Where(o => o.v > 0.05f).Select(o => $"{o.k} {o.v:0.00}")));
        }
    }

    async Task PlaytestSound()
    {
        GetWindow().MousePassthrough = true; Main.Saving = false;
        GetWindow().Size = new Vector2I(1600, 900);
        await Frames(3);
        Check($"Alle {Sounds.All.Count} Klänge geladen ({string.Join(", ", Sounds.Problems)})", Sounds.All.Count > 30 && Sounds.Problems.Count == 0);
        Check("Jeder Eintrag der Tabelle wird benutzt, jede Datei steht in der Tabelle", Unused() is "" and var none);
        Sounds.Played = _heard.Add;
        GetTree().ProcessFrame += HoldFuel;
        var at = BuildSoundScene();
        await Wait(2); Main.Enter(SaveGame.Read(SaveGame.Write(Sim))); _heard.Clear(); await Wait(2); // wie nach dem Laden: Die Oberfläche entsteht neu, die Fabrik ist schon da
        Check("Was beim Laden schon da ist, macht kein Geräusch", !Heard("bauen") && !Heard("legen") && !Heard("stufe") && !Heard("strom_da") && !Heard("vertrag") && !Heard("klick"));
        Main.JumpTo(0.9f); LookAt(at.X - 2, at.Y); await Wait(2.5);
        float Level(string s) => Main.Sound.LevelOf(s);
        Check($"Minen, Band, Kraftwerk, Windrad und Masten laufen ({Level("mine_motor"):0.00} {Level("band"):0.00} {Level("kraftwerk"):0.00} {Level("windrad"):0.00} {Level("umspannwerk"):0.00})",
            new[] { "mine_motor", "band", "kraftwerk", "windrad", "umspannwerk" }.All(s => Level(s) > 0.1f) && Level("diesel") == 0 && Level("muehle") == 0);
        Check("Das Förderrad rastet hörbar, die Kohle rutscht", _heard.Count(s => s == "mine_rad") is > 6 and < 40 && Heard("mine_kohle"));
        float near = Level("kraftwerk");
        Main.JumpTo(0.42f); await Wait(1.5);
        Check($"Von weiter oben ist es leiser ({near:0.00} zu {Level("kraftwerk"):0.00})", Level("kraftwerk") < near * 0.85f);
        Main.JumpTo(0.9f); LookAt(at.X - 2, at.Y); await Wait(1);

        await Press(Key.Space); _heard.Clear(); await Wait(2);
        Check($"In der Pause stehen die Maschinen still, der Wind weht leise ({Level("wind"):0.00})", Level("kraftwerk") == 0 && Level("mine_motor") == 0 && !Heard("mine_rad") && Level("wind") is > 0.2f and < 0.8f);
        await Press(Key.Space); await Wait(1);
        Check("Danach laufen sie wieder", Level("kraftwerk") > 0.1f);

        Sim.Player.X += 3; await Frames(3);
        async Task<bool> Makes(string name, Func<Task> what) { _heard.Clear(); await what(); await Wait(0.3); return Heard(name); }
        var coal = Screen(at.X - 6, at.Y + 4);
        Check("Hacke: leicht und fest im Wechsel", await Makes("hacke_leicht", async () => { Move(coal); Mouse(coal, MouseButton.Left, true); await Wait(2); Mouse(coal, MouseButton.Left, false); }) && _heard.Count(s => s.StartsWith("hacke")) is 4 or 5 or 6 && Heard("hacke_fest"));
        Check("Schritte beim Laufen", await Makes("schritt", async () => { Hold(Key.S, true); await Wait(1); Hold(Key.S, false); }) && _heard.Count(s => s == "schritt") is >= 2 and <= 6);
        Check("Werkzeug nehmen klickt", await Makes("klick", async () => await Press(Key.Key1)));
        int px = (int)Sim.Player.X, py = (int)Sim.Player.Y + 2;
        Check("Band legen", await Makes("legen", async () => await Drag(new(px, py), new(px + 3, py))));
        await Press(Key.Key3); var spot = Screen(px + 1, py + 2);
        Check("Kraftwerk bauen", await Makes("bauen", async () => await Click(spot)));
        Check("Noch einmal dorthin geht nicht", await Makes("geht_nicht", async () => await Click(spot)));
        await Press(Key.Q);
        Check("Abreißen", await Makes("abreissen", async () => await Click(spot, MouseButton.Right)));
        Check("Ein Fenster raschelt, ein Knopf klickt", await Makes("fenster", async () => { await Press(Key.Escape); await Wait(0.3); await Click(FindExact("Fenster").GetGlobalRect().GetCenter()); }) && Heard("klick"));

        // Lautstärke
        await Click(Beside("Lautstärke", "-")); await Frames(2);
        Check($"Regler steht jetzt auf {Settings.Volume} %, das Mischpult folgt ({AudioServer.GetBusVolumeDb(0):0.0} dB)", Settings.Volume == 60 && AudioServer.GetBusVolumeDb(0) is < -2 and > -3.5f);
        Settings.SetVolumeNature(0); Check("Natur und Stadt aus ist wirklich aus", AudioServer.IsBusMute(AudioServer.GetBusIndex("natur")) && !AudioServer.IsBusMute(AudioServer.GetBusIndex("fabrik")));
        Settings.SetVolumeNature(70); Settings.SetVolume(70);
        await Press(Key.Escape); await Wait(0.3);

        // Stadt und Erfolge
        Check("Stadt-Level", await Makes("stufe", async () => { GrowCity(); await Wait(0.6); }));
        Check("Vertrag", await Makes("vertrag", async () => { Sim.City.Contract = new Contract { Kw = 100, Price = 1 }; await Wait(0.6); }));
        Sim.City.Contract = null;
        Check("Forschung", await Makes("forschung", async () => { Sim.Learn(Tech.Batteries); await Wait(0.6); }));
        await Until(() => Sim.City.FullyLit, 5); await Wait(1.5);
        string Power() => $"{Sim.City.SuppliedKw} von {Sim.City.DemandKw} kW, Kabel {(Sim.City.Connected ? "dran" : "ab")}";
        Check($"Strom fällt aus ({Power()})", await Makes("strom_weg", async () => { Sim.Remove(Sim.City.X - 3, at.Y); await Wait(2); }) && _heard.Count(s => s == "strom_weg") == 1);
        Check($"Strom ist wieder da ({Power()})", await Makes("strom_da", async () => { Sim.TryPlace(EntityKind.Cable, Sim.City.X - 3, at.Y, Dir.East); await Wait(2.5); }));
        Main.View.TimeOfDay = 0.3f; await Wait(1.5); bool day = Level("voegel") > 0.2f && Level("nachttiere") == 0;
        Main.View.TimeOfDay = 0.85f; await Wait(3); Check("Am Tag Vögel, nachts Grillen", day && Level("voegel") == 0 && Level("nachttiere") > 0.2f);
        Main.View.TimeOfDay = null;

        // Große Fabrik: Rechenzeit und Zahl der Stimmen
        var big = new World(200, 120, 3) { Money = 1_000_000_000 };
        for (int y = 4; y < 110; y += 4) for (int x = 4; x < 190; x += 4) { big.PutCoal(x, y, 2); if (big.TryPlace(EntityKind.Miner, x, y, Dir.South)) big.Miners[^1].OwnPower = true; for (int i = 0; i < 4; i++) big.TryPlace(EntityKind.Belt, x + i, y + 2, Dir.East); }
        for (int i = 0; i < 200; i++) big.Step();
        Main.Enter(big); (big.Player.X, big.Player.Y) = (big.Player.PrevX, big.Player.PrevY) = (100, 60); await Frames(3); LookAt(100, 60); await Wait(1);
        var clock = new Stopwatch(); int frames = 200; clock.Start(); for (int i = 0; i < frames; i++) Main.Sound.Measure(); clock.Stop();
        double each = clock.Elapsed.TotalMilliseconds / frames;
        Check($"{big.Miners.Count} Minen, {big.Belts.Count} Bänder: {each:0.000} ms je Durchgang, zehnmal je Sekunde", each < 3);
        _heard.Clear(); await Wait(3);
        Check($"Auch dann klingen nur wenige Minen einzeln ({_heard.Count(s => s == "mine_rad")} Rasten in 3 s, Motor {Level("mine_motor"):0.00})", _heard.Count(s => s == "mine_rad") is > 3 and < 45 && Level("mine_motor") < 1.9f);
        GetTree().ProcessFrame -= HoldFuel; Sounds.Played = null;
    }

    /// <summary>Der Knopf mit diesem Zeichen in der Zeile mit diesem Namen.</summary>
    Vector2 Beside(string name, string sign)
    {
        var row = GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().First(l => l.Text == name && l.IsVisibleInTree() && l.GetParent().GetChildren().OfType<Button>().Any(b => b.Text == sign)).GetParent();
        return row.GetChildren().OfType<Button>().First(b => b.Text == sign).GetGlobalRect().GetCenter();
    }

    /// <summary>Dateien ohne Eintrag und Einträge, die nirgends im Code stehen.</summary>
    static string Unused()
    {
        var files = DirAccess.GetFilesAt("res://game/klang/").Where(f => f.EndsWith(".ogg")).Select(f => f[..^4]).ToHashSet();
        foreach (var s in Sounds.All.Values) if (!files.Remove(s.Name)) for (int i = 1; i <= s.Takes.Length; i++) files.Remove($"{s.Name}_{i}");
        var code = string.Concat(DirAccess.GetFilesAt("res://game/").Where(f => f.EndsWith(".cs") && !f.StartsWith("DevTools")).Select(f => FileAccess.GetFileAsString("res://game/" + f)));
        // Im fertigen Programm steckt kein Quellcode, dort zählen nur die Dateien
        string lost = string.Join(" ", files.Concat(Sounds.All.Keys.Where(k => code.Trim() != "" && !code.Contains($"\"{k}\""))));
        if (lost != "") GD.Print($"Übrig: {lost}");
        return lost;
    }
}
