using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Spielt den Weg aus der Region mit Maus und Tastatur durch: Leitung, Ausfall, Bestehen, Landkarte, Reise hin und zurück.
public partial class DevTools
{
    /// <summary>Aufruf: --karte=3,wiese --playtest=abschluss, mit Bildern --playtest=abschluss,ORDNER</summary>
    async Task PlaytestFinale(string? to)
    {
        GetWindow().MousePassthrough = true;
        Sim.Wet = false; // hier geht es nicht ums Wasser, die Kraftwerke stehen ohne Pumpen da
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        Label? Text(string part) => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.Contains(part));
        bool Shows(string part) => Text(part) != null;
        Task ClickOn(string part) => Click(Text(part)!.GetGlobalRect().GetCenter());
        void Run(int ticks) { for (int i = 0; i < ticks; i++) { Refuel(Sim); Sim.Step(); } }

        await BuildFinale("staedte"); await Frames(5);
        Main.View.TimeOfDay = 0.3f;
        Check("Alle Städte fertig: Die Fernleitung fehlt noch", Shows("Jetzt fehlt noch die Fernleitung hinaus"));
        await Picture("1-staedte");
        await ClickOn("Jetzt fehlt noch die Fernleitung hinaus"); await Frames(3);
        Check("Ein Klick darauf zeigt Umspannwerk und Fernmast im Katalog", Shows("Umspannwerk") && Shows("Fernmast"));
        await Picture("2-katalog");
        await Press(Key.Escape);

        PlaceExport(false); Run(20);
        var s = Sim.Station!;
        await GoTo(s.X - 6, s.Y + 3); await Click(Screen(s.X + 2, s.Y + 2)); await Frames(3);
        Check("Am Umspannwerk steht, dass das Kabel fehlt", Main.Detail == s && Shows("kein Kabel") && Shows("0 von 20 min"));
        await Picture("3-ohne-kabel");
        PowerExportStation(); Run(100); await Frames(3);
        Check("Mit Strom läuft die Zeit", Sim.Finale == FinaleStage.Running && Shows("Noch 20 min ohne Ausfall") && Shows("schickt Strom hinaus"));
        Run(World.DayTicks / 3); await Frames(3);
        Check("Ein Drittel ist geschafft", Shows("6 von 20 min") || Shows("7 von 20 min"));
        await Picture("4-laeuft");
        await Press(Key.Escape);
        await Click(Screen(Sim.Towers[^1].X + 1, Sim.Towers[^1].Y + 1)); await Frames(2); await Press(Key.Escape);

        // Ein Kraftwerk der letzten Stadt geht leer aus
        var town = Sim.Cities[^1];
        _refuel = false;
        for (int i = 0; i < 4000 && Sim.FinaleTries == 0; i++) { foreach (var p in Sim.Plants) p.Coal = IsNear(p, town) ? 0 : p.Spec.Capacity; Sim.Step(); }
        await Frames(3);
        Check("Ein Ausfall fängt von vorn an und nennt die Stadt", Sim.FinaleClean == 0 && Shows($"Stromausfall in {town.Name}") && Shows("Der Tag beginnt von vorn"));
        await Picture("5-ausfall");
        _refuel = true;
        Run(1000); Check("Danach zählt es wieder", Sim.Finale == FinaleStage.Running);
        Run(ExportRules.CleanTicks); await Frames(3);
        Check("Nach einem Tag und einer Nacht ist die Region geschafft", Sim.FinaleDone && Shows("Weiter ins Land"));
        string home = Sim.Realm.MapOf(Layer.Country).Places[0].Name;
        Check("Es steht auch groß da", Shows($"{home} ist versorgt"));
        await Wait(1.2f); await Picture("6-geschafft");

        // Ins Land
        await RealmReady(); await ClickOn("Weiter ins Land"); await Frames(3);
        for (int i = 0; i < 4000 && !(Main.OnMap && Desk.Visible && Desk.Layer == Layer.Country); i++) await Frames(1);
        Check("Der Klick fliegt hinaus aufs Land, der Nebel weicht", Sim.Realm[Layer.Country] != null && Main.OnMap && Desk.Visible);
        Check("Dazu steht da, was wartet", Shows("warten auf Strom"));
        await Wait(1.5f); await Picture("6b-land-geht-auf");
        if (Desk.Part<BoardOpening>().Busy) await Press(Key.Escape); // überspringt nur das Aufgehen, danach führte Esc nach Hause
        await OnMap();
        Check("Danach ist seine Bedienung da", Desk.Part<BoardBar>().Modulate.A > 0.9f && !Desk.Part<BoardOpening>().Busy);
        await Picture("7-land");
        var window = GetTree().Root.FindChildren("*", "", true, false).OfType<RegionsWindow>().First();
        await PanelOf(2, "Selbst bauen");
        Check("Am Ort steht „Selbst bauen“, das öffnet sein Fenster", window.Visible && window.Picked == 2);
        await Press(Key.Escape);
        Main.Hud.OpenRegions(); await Frames(3);
        Check("Ohne Ort zeigt es die eigene Region", window.Visible && Shows("hier bist du gerade"));
        async Task Settled() { for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 120 && !window.Settled;) await Wait(0.1f); await Frames(20); } // gezeichnet wird nebenher, auf einem belegten Rechner dauert das
        await Settled();
        Check("Die eigene Region ist zu sehen", window.Settled && !window.Go.Visible && window.Fits);
        await Picture("7-hier");
        var land = Sim.Realm.MapOf(Layer.Country);
        for (int i = 1; i < land.Places.Count; i++)
        {
            await Click(window.PointOf(i)); await Frames(2);
            var plan = Sim.Regions.PlanOf(i)!;
            Check($"{land.Places[i].Name}: Name, Städte und Reise stehen da", window.Picked == i && Shows(land.Places[i].Name) && Shows($"{plan.CityCount} Städte") && window.Go is { Visible: true, Disabled: false });
            await Frames(2); Check("  auch Quarzsand und Rohöl, und alles passt ins Fenster", Shows("Quarzsand") && Shows("Rohöl") && window.Fits);
            if (i > 2) continue;
            await Settled(); Check("  und ihr Bild", window.Settled); await Picture($"8-region-{i}");
        }
        await Press(Key.Escape); Check("Esc schließt das Fenster, man bleibt auf der Karte", !window.Visible && Main.OnMap);
        await Home();
        await Frames(2); await ClickOn("Andere Regionen ansehen"); await Frames(3);
        Check("Eine Zeile oben links öffnet es wieder", window.Visible);
        Main.Hud.TravelFailed(1); await Frames(3);
        Check("Geht eine Reise nicht, steht es da", window.Picked == 1 && Shows("Die Reise dorthin ging gerade nicht"));
        await Click(window.PointOf(2)); await Frames(3); Check("  und nur dort", !Shows("ging gerade nicht"));
        await Press(Key.Escape);

        // Hin
        int goal = Enumerable.Range(1, land.Places.Count - 1).First(i => land.Places[i].Climate != land.Places[0].Climate);
        Main.Hud.OpenRegions(goal); await Settled();
        var old = Sim; long money = Sim.Money, tick = Sim.Tick; int plants = Sim.Plants.Count;
        await Click(window.Go.GetGlobalTransformWithCanvas() * (window.Go.Size / 2)); await Frames(2);
        Check("Die Reise beginnt, alles steht still", Main.Traveling && Main.Stopped);
        await Wait(1f); await Picture("9-unterwegs");
        await Arrived();
        Check("Angekommen in der anderen Region", Sim != old && Sim.Regions.Active == goal && Sim.Plants.Count == 0 && Sim.Money >= money && Sim.Tick >= tick && Sim.BiomeId == Sim.Regions.PlanOf(goal)!.Biome.Id);
        await Wait(1.2f); Main.View.TimeOfDay = 0.3f; await Picture("10-dort");
        Check("Oben links steht die Heimat. Ohne Minen bringt sie nichts, hier legt die Prüfung die Kohle nach", Shows("Die andere Region ruht"));
        long was = Sim.Tick; await Wait(1); Check("Die Zeit läuft weiter", Sim.Tick > was);
        Check("Upgrades und Kraftwerk 2 sind dabei", Sim.StateOf(EntityKind.Plant2) == BuildState.Free && Sim.StageOf(EntityKind.Plant2) == UpgradeRules.Stages);
        // Mit der Hand bauen geht wie immer
        Main.Take(EntityKind.Pole);
        var free = (from y in Enumerable.Range(-4, 9) from x in Enumerable.Range(-4, 9) let a = (x: (int)Sim.Player.X + x, y: (int)Sim.Player.Y + y) where Sim.Fits(EntityKind.Pole, a.x, a.y) && Math.Abs(x) + Math.Abs(y) == 3 select a).First();
        await Click(Screen(free.x, free.y)); await Wait(2.5f);
        Check("Dort lässt sich bauen", Sim.Poles.Count == 1);
        Main.Select(Tool.None);
        await RegionReady(); Main.JumpTo(0); await Wait(0.5f); await Picture("11-dort-weit"); Main.JumpTo(1);

        // Auch wenn hier alle Städte fertig sind und die Fernleitung fehlt, kommt man heim
        var steps = Sim.Cities.Select(c => c.Steps).ToArray();
        foreach (var c in Sim.Cities) c.SetSteps(c.MaxSteps);
        await Wait(0.3f);
        Check("Neben der Abschlussaufgabe bleibt der Weg zurück", Shows("Jetzt fehlt noch die Fernleitung hinaus") && Shows("Die andere Region"));
        await Picture("11-dort-fertig");
        for (int i = 0; i < steps.Length; i++) Sim.Cities[i].SetSteps(steps[i]);

        // Und zurück
        window = GetTree().Root.FindChildren("*", "", true, false).OfType<RegionsWindow>().First();
        await Frames(3); await ClickOn("Die andere Region"); await Frames(3);
        Check("Klick auf die Zeile öffnet die Regionen", window.Visible && window.Picked == goal);
        await Press(Key.Escape);
        // Die große Karte zeigt nach der Reise dieselbe Welt, jetzt mit zwei eigenen Fabriken
        await RealmReady(); Main.FlyTo(Layer.Country); await OnMap();
        var board = Sim.Realm[Layer.Country]!;
        Check("Die große Karte ist auch nach der Reise da", Main.OnMap && Desk.Sim == Sim && Desk.Board == board && board.Places[goal].Own && board.Places[0].Own);
        await Wait(1); await Picture("12-land-zwei");
        await PanelOf(0, "Hinfahren"); await Settled();
        Check("Die Heimat ruht und ist zu sehen", window.Picked == 0 && Shows("Sie ruht und bringt nichts") && window.Go is { Visible: true, Disabled: false });
        await Picture("13-heimat-ruht");
        old = Sim;
        await Click(window.Go.GetGlobalTransformWithCanvas() * (window.Go.Size / 2)); await Frames(2); await Arrived();
        Check($"Zurück zu Hause steht alles noch ({Sim != old}, Region {Sim.Regions.Active}, {Sim.Plants.Count} von {plants} Kraftwerken, {Sim.Station != null}, {Sim.LineComplete}, {Sim.FinaleDone}, Karte {Main.OnMap})", Sim != old && Sim.Regions.Active == 0 && Sim.Plants.Count == plants && Sim.Station != null && Sim.LineComplete && Sim.FinaleDone && !Main.OnMap);
        await Wait(1.2f); await Picture("14-daheim");
        Check("Kein zweites „ist versorgt“", !Shows($"{home} ist versorgt"));
        var read = SaveGame.Read(SaveGame.Write(Sim));
        Check("Der Spielstand hält beide Regionen", read.Checksum() == Sim.Checksum() && read.Regions.IsIdle(goal));

        async Task OnMap() { for (double t = 0; t < 40 && !(Main.OnMap && Desk.Layer == Layer.Country); t += 0.1) await Wait(0.1f); Desk.Part<BoardOpening>().Skip(); await Speed(); await Wait(1); }
        async Task Home() { Main.FlyHome(); await Speed(); for (double t = 0; t < 20 && Main.InRealm; t += 0.1) await Wait(0.1f); await Wait(1); }
        async Task PanelOf(int place, string button)
        {
            await Click(Maps.PointOf(Sim.Realm[Layer.Country]!.Places[place].Cell)); await Frames(5);
            await Click(TryPrice(button).GetGlobalRect().GetCenter()); await Frames(4);
        }
        // Netze und Leitungen stehen erst nach dem ersten Schritt der neuen Region. Ohne Bildschirm sind fünf Bilder manchmal kürzer als ein Schritt
        async Task Arrived() { for (double t = 0; t < 40 && Main.Traveling; t += 0.1) await Wait(0.1f); long since = Sim.Tick; for (double t = 0; t < 5 && Sim.Tick == since; t += 0.05) await Wait(0.05f); await Frames(5); }
        static bool IsNear(Plant p, City c) => new Rect2I(c.X, c.Y, c.Layout.Width, c.Layout.Height).Grow(6).HasPoint(new Vector2I(p.X, p.Y));
    }
}
