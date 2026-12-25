using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfläufe für den Weg aus der Region: Umspannwerk, Fernleitung, Abschlussaufgabe und Reise.
public partial class DevTools
{
    /// <summary>
    /// Eine fertige Region, Aufruf --karte=3,wiese --finale=TEIL. Teile: staedte (alle Städte fertig, sonst nichts), leitung (Umspannwerk mit
    /// drei Kraftwerken und Masten bis zum Rand), aus (dasselbe ohne Strom am Umspannwerk), fertig (Aufgabe bestanden).
    /// </summary>
    async Task BuildFinale(string part)
    {
        Main.Enter(Smaller(Sim, 10)); // sonst bräuchte es hundert Kraftwerke
        Sim.Money = 1_000_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        for (int i = 0; i < World.MaxUpgradeLevel; i++) { Sim.TryBuy(Upgrade.PlantPower); Sim.TryBuy(Upgrade.CableCapacity); }
        foreach (var c in Sim.Cities)
        {
            c.SetSteps(c.MaxSteps);
            foreach (var s in c.Layout.Sockets)
            {
                int x = c.X + s.X, y = c.Y + s.Y; const int size = 4;
                var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - size, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - size) };
                Sim.TryPlace(EntityKind.Plant2, px, py, s.Dir.Opposite());
            }
        }
        _refuel = true;
        void Run(int ticks) { for (int i = 0; i < ticks; i++) { foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity; Sim.Step(); } }
        Run(60);
        if (part == "staedte") return;
        PlaceExport(part != "aus");
        Run(100);
        if (part == "fertig") Run(ExportRules.CleanTicks);
        GD.Print($"Abschluss: {Sim.Finale}, {Sim.ExportKw} von {Sim.ExportWantKw} kW, {Sim.Towers.Count} Masten, Umspannwerk {Sim.Station!.X}x{Sim.Station.Y}, letzter Mast {Sim.ExitTower?.X}x{Sim.ExitTower?.Y}, dunkel {Sim.DarkSpot()}");
        await Frames(2);
    }

    async Task Snap(string file)
    {
        await Frames(6);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(file);
    }
    /// <summary>Die Figur steht dort, sonst läge die Stelle im Dunkeln.</summary>
    async Task GoTo(int x, int y) { (Sim.Player.X, Sim.Player.Y) = (x, y); await Frames(2); Main.LookBy(WorldView.CellCenter(x, y) - Main.ToScreen.AffineInverse() * (GetViewport().GetVisibleRect().Size / 2)); await Frames(3); }

    /// <summary>Bilder von allem, was zur Fernleitung gehört. Aufruf: --karte=3,wiese --finale=leitung --linepictures=ORDNER</summary>
    async Task LinePictures(string to)
    {
        GetWindow().MousePassthrough = true;
        await RegionReady();
        Main.View.TimeOfDay = 0.3f;
        var s = Sim.Station!; var last = Sim.ExitTower!;
        await GoTo(s.X - 6, s.Y + 3); await Snap($"{to}/werk.png");
        Move(Screen(s.X + 2, s.Y + 2)); await Snap($"{to}/werk-drauf.png");
        await Click(Screen(s.X + 2, s.Y + 2)); await Snap($"{to}/werk-klick.png"); await Press(Key.Escape);
        await GoTo(last.X + 6, last.Y + 3); await Snap($"{to}/rand.png");
        Move(Screen(last.X + 1, last.Y - 1)); await Snap($"{to}/mast-drauf.png");
        Main.View.TimeOfDay = 0.9f; await Snap($"{to}/nacht.png"); Main.View.TimeOfDay = 0.3f;
        // Von Hand: alles weg und neu gezogen
        while (Sim.Towers.Count > 0) Sim.Remove(Sim.Towers[0].X, Sim.Towers[0].Y);
        await GoTo(s.X - 9, s.Y + 6);
        Main.Take(EntityKind.GridTower);
        Move(Screen(s.X - 14, s.Y + 10)); await Snap($"{to}/hand-1.png");
        Sim.TryPlace(EntityKind.GridTower, s.X - 14, s.Y + 10, Dir.East); Sim.Step();
        Move(Screen(s.X - 18, s.Y + 2)); await Snap($"{to}/hand-2.png");
        Move(Screen(s.X + 3, s.Y + 14)); await Snap($"{to}/hand-3.png");
        await GoTo(12, 14); Sim.TryPlace(EntityKind.GridTower, 26, 18, Dir.East); Sim.Step();
        Move(Screen(6, 14)); await Snap($"{to}/hand-rand.png");
        Main.Select(Tool.None);
        Main.JumpTo(0.4f); await Snap($"{to}/weit.png");
        Main.JumpTo(0.2f); await Snap($"{to}/region-nah.png");
        Main.JumpTo(0); await Snap($"{to}/region.png");
    }

    /// <summary>Dieselbe Region, aber alle Städte brauchen nur einen Bruchteil.</summary>
    static World Smaller(World w, int times)
    {
        var save = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!;
        foreach (var c in save["Cities"]!.AsArray()) { c!["GoalKw"] = c["GoalKw"]!.GetValue<int>() / times; c["StartKw"] = Math.Max(1, c["StartKw"]!.GetValue<int>() / times); }
        return SaveGame.Read(save.ToJsonString());
    }

    /// <summary>Drei Kraftwerke direkt an die drei Seiten mit Isolatoren.</summary>
    void PowerExportStation()
    {
        var (x, y) = (Sim.Station!.X, Sim.Station.Y); const int s = 5, p = 4;
        foreach (var (px, py, dir) in new[] { (x + s, y, Dir.West), (x, y - p, Dir.South), (x, y + s, Dir.North) }) Sim.TryPlace(EntityKind.Plant2, px, py, dir);
    }

    /// <summary>Sucht einen Platz, an dem Umspannwerk, drei Kraftwerke und alle Masten bis zum Rand passen, und baut sie dorthin.</summary>
    void PlaceExport(bool powered)
    {
        const int s = 5, p = 4, step = 30;
        for (int y = 8; y < Sim.Height - 12; y += 2)
            for (int x = 50; x < 110; x += 2)
            {
                if (!Sim.Fits(EntityKind.GridStation, x, y)) continue;
                (int x, int y, Dir dir)[] plants = [(x + s, y, Dir.West), (x, y - p, Dir.South), (x, y + s, Dir.North)];
                if (plants.Any(q => !Sim.Fits(EntityKind.Plant2, q.x, q.y))) continue;
                var towers = new List<(int x, int y)>();
                for (int at = x - 20; at > 0; at -= step) // etwas im Zickzack, wie man es von Hand auch baut
                {
                    int found = Enumerable.Range(-12, 25).OrderBy(d => Math.Abs(d - (towers.Count % 2 == 0 ? 6 : -4))).Select(d => y + d).FirstOrDefault(ty => Sim.Fits(EntityKind.GridTower, at, ty), -1);
                    if (found < 0) break;
                    towers.Add((at, found));
                    if (at + 1 <= ExportRules.EdgeReach) break;
                }
                if (towers.Count == 0 || towers[^1].x + 1 > ExportRules.EdgeReach) continue;
                Sim.TryPlace(EntityKind.GridStation, x, y, Dir.West);
                if (powered) PowerExportStation();
                foreach (var t in towers) Sim.TryPlace(EntityKind.GridTower, t.x, t.y, Dir.East);
                return;
            }
        throw new InvalidOperationException("Kein Platz für das Umspannwerk");
    }
}
