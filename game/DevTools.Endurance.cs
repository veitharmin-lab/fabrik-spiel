using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Lange gespielt: Fenster auf und zu, durch alle Ebenen, laden und reisen, immer wieder. Danach dürfen weder Knoten noch Bilder mehr geworden sein.
// Dazu, wie viel jedes Bild rechnet, in der Fabrik und auf jeder Karte.
// Aufruf: --laden=STAND.json --playtest=ansammeln oder --playtest=ansammeln,RUNDEN,TEIL mit TEIL kosten, fenster, ebenen, laden, reisen. Der Stand braucht ein offenes Land.
public partial class DevTools
{
    readonly record struct Weight(double Nodes, double Orphans, double Objects, double Resources, double TextureMb, double StaticMb, double HeapMb)
    {
        public override string ToString() => $"{Nodes:0} Knoten, {Orphans:0} lose, {Objects:0} Objekte, {Resources:0} Ressourcen, Bilder {TextureMb:0} MB, Speicher {StaticMb:0} MB, dazu C# {HeapMb:0} MB";
    }

    /// <param name="clean">vorher wegräumen, was niemand mehr braucht. Ohne sieht man, was sich im Spiel wirklich ansammelt</param>
    async Task<Weight> Weigh(bool clean)
    {
        if (clean) for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(3); }
        double Now(Performance.Monitor m) => Performance.GetMonitor(m);
        return new(Now(Performance.Monitor.ObjectNodeCount), Now(Performance.Monitor.ObjectOrphanNodeCount), Now(Performance.Monitor.ObjectCount), Now(Performance.Monitor.ObjectResourceCount),
            Now(Performance.Monitor.RenderTextureMemUsed) / 1048576, Now(Performance.Monitor.MemoryStatic) / 1048576, GC.GetTotalMemory(false) / 1048576.0);
    }

    /// <summary>Was ein Bild kostet: Rechenzeit ohne Grafikkarte, neuer Speicher in C# und was zu zeichnen ist.</summary>
    async Task<double> Cost(string where)
    {
        RenderingServer.RenderLoopEnabled = true; await Frames(3); RenderingServer.RenderLoopEnabled = false; await Frames(20);
        var time = new List<double>(); long bytes = GC.GetAllocatedBytesForCurrentThread(); const int n = 200; ulong last = Time.GetTicksUsec();
        for (int i = 0; i < n; i++) { await Frames(1); ulong now = Time.GetTicksUsec(); time.Add((now - last) / 1000.0); last = now; }
        bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / n; time.Sort();
        GD.Print($"--     {where}: rechnet {time[n / 2]:0.0} ms je Bild, 95 % unter {time[n * 95 / 100]:0.0}, neuer Speicher {bytes / 1024.0:0} KB je Bild, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} Aufrufe, {Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame):0} Dinge");
        return bytes / 1024.0;
    }

    /// <summary>Kosten je Bild in jeder Ansicht und mit jedem Fenster.</summary>
    async Task PlaytestCosts()
    {
        // 400 KB sind reichlich bemessen, das fängt nur, was aus dem Ruder läuft
        Main.JumpTo(0.4f); Check("Fabrik weit: wenig neuer Speicher je Bild", await Cost("Fabrik, weit") < 400);
        Main.JumpTo(0.7f); Check("Fabrik: wenig neuer Speicher je Bild", await Cost("Fabrik") < 400);
        Main.JumpTo(0); Check("Region: wenig neuer Speicher je Bild", await Cost("Region") < 400);
        foreach (var b in Sim.Realm.Boards.ToList()) { Main.FlyTo(b.Spec.Layer); await Speed(); Check($"{b.Spec.Name}: wenig neuer Speicher je Bild", await Cost(b.Spec.Name) < 400); }
        Main.FlyTo((Layer?)null); await Speed();
        foreach (var (name, open) in new (string, Action)[] { ("Baukatalog", () => Main.Hud.ToggleCatalog()), ("Upgrades", () => Main.Hud.ToggleUpgrades()), ("Verträge", () => Main.Hud.ToggleContracts()), ("Forschung", () => Main.Hud.ToggleResearch()), ("Übersicht", () => Main.Hud.OpenOverview(Overview.Page.Power)), ("Regionen", () => Main.Hud.OpenRegions()), ("Werte", () => Main.Hud.ShowDetail(Sim.Plants.FirstOrDefault())) })
        {
            open(); await Frames(5); await Cost($"Fenster {name}"); await Press(Key.Escape); await Frames(3);
        }
    }

    async Task PlaytestEndurance(string[] asked)
    {
        int rounds = asked.Length > 0 ? int.Parse(asked[0]) : 3; bool Part(string name) => asked.Length < 2 || asked[1] == name;
        GetWindow().MousePassthrough = true;
        (Engine.MaxFps, RenderingServer.RenderLoopEnabled) = (0, false); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        await MapsReady(); Maps.SkipLift(); await Frames(5);
        if (Part("kosten")) await PlaytestCosts();

        async Task Repeat(string what, int times, Func<int, Task> once, int warm = 2, double nodes = 40, double megabytes = 25)
        {
            for (int i = 0; i < warm; i++) await once(i); // was beim ersten Mal entsteht und bleiben darf
            var before = await Weigh(true); var most = before;
            for (int i = 0; i < times; i++) { await once(i); var now = await Weigh(false); if (now.TextureMb > most.TextureMb) most = now; }
            var after = await Weigh(true);
            GD.Print($"--     {what} vorher:  {before}"); GD.Print($"--     {what} nachher: {after}"); GD.Print($"--     {what} dazwischen höchstens Bilder {most.TextureMb:0} MB");
            Check($"{times} mal {what}: Es sammelt sich nichts an", after.Nodes <= before.Nodes + nodes && after.Orphans <= before.Orphans + 2 && after.TextureMb <= before.TextureMb + megabytes && after.Resources <= before.Resources + 60);
            Check($"{times} mal {what}: Auch zwischendurch stapeln sich keine Bilder", most.TextureMb <= before.TextureMb + 400);
        }
        if (Part("fenster")) await Repeat("alle Fenster auf und zu", rounds * 5, async i =>
        {
            foreach (var k in new[] { Key.B, Key.U, Key.V, Key.T }) { await Press(k); await Frames(2); await Press(Key.Escape); }
            Main.Hud.OpenOverview((Overview.Page)(i % 5)); await Frames(2); await Press(Key.Escape);
            Main.Hud.ShowDetail(Sim.Plants.FirstOrDefault()); await Frames(2); await Press(Key.Escape);
            Main.Hud.OpenRegions(i % Sim.Realm.MapOf(Layer.Country).Places.Count); for (int f = 0; f < 200 && !Main.Hud.RegionsSettled; f++) { OS.DelayMsec(5); await Frames(1); } await Press(Key.Escape);
            Main.Hud.OpenMenu(); await Frames(2); await Press(Key.Escape); await Frames(1);
        }, 5);
        if (Part("ebenen")) await Repeat("durch alle Ebenen", rounds * 2, async i =>
        {
            foreach (var b in Sim.Realm.Boards.ToList()) { Main.FlyTo(b.Spec.Layer); await Speed(); Desk.Select(b.Places[i % b.Places.Count]); await Frames(3); Desk.Select(null); await Frames(2); }
            Main.FlyTo((Layer?)null); await Speed();
        });
        async Task Settled() { await MapsReady(); await Frames(10); }
        if (Part("laden")) await Repeat("laden", rounds * 2, async i => { Main.Enter(SaveGame.Read(SaveGame.Write(Sim))); await Settled(); });
        if (!Part("reisen")) { RenderingServer.RenderLoopEnabled = true; return; }
        int home = Sim.Regions.Active, away = Sim.Realm[Layer.Country]!.Places.Where(p => Sim.Regions.CanTravel(p.Index)).Select(p => (int?)p.Index).FirstOrDefault() ?? -1;
        if (away < 0) GD.Print("--     kein Ort zum Hinreisen in diesem Stand");
        else await Repeat("hin und zurück reisen", rounds, async i =>
        {
            foreach (int to in new[] { away, home })
            {
                var old = Sim;
                if (!Sim.Regions.IsIdle(to) && Sim.Plants.Count == 0) Sim.TryPlace(EntityKind.Pole, Sim.StartX + 2, Sim.StartY + 2, Dir.East);
                Main.Travel(to);
                for (ulong since = Time.GetTicksMsec(); Time.GetTicksMsec() - since < 90_000 && (Main.Traveling || Sim == old);) { OS.DelayMsec(5); await Frames(1); }
                if (Sim == old) throw new Exception($"Die Reise nach {to} ging nicht");
                await Settled();
            }
        });
        RenderingServer.RenderLoopEnabled = true; await Frames(3);
    }
}
