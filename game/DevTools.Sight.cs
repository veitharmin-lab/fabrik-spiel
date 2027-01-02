using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kameras und Forschungsfenster am Bildschirm. Aufruf: --laden=testlabor/vorlagen/kameras-aus.json --playtest=sicht oder mit Bildern --playtest=sicht,ORDNER
public partial class DevTools
{
    async Task PlaytestSight(string? folder)
    {
        async Task Shot(string name) { if (folder != null) await SaveShot($"{folder}/{name}.png"); }
        float Bright(double x, double y) => Main.View.BrightAt((int)x, (int)y);
        var w = Sim; var town = w.Cities[1]; Main.Saving = false;
        // Ein freies Feld bei der zweiten Stadt, weit weg von der Figur
        var at = (from y in Enumerable.Range(town.Y - 9, town.Layout.Height + 18) from x in Enumerable.Range(town.X - 9, town.Layout.Width + 18) where w.Fits(EntityKind.Pole, x, y) select new Vector2I(x, y))
            .MinBy(c => c.DistanceTo(new Vector2I(town.X + town.Layout.Width + 5, town.Y + 4)));
        var place = WorldView.CellCenter(at.X, at.Y);
        async Task Look() { Main.LookBy(place - Main.CameraAt); await Frames(3); }

        await Look();
        Check("Ohne Kameras ist es dort dunkel", !w.HasCameras && Bright(at.X, at.Y) == 0 && !w.InSight(at.X + 0.5, at.Y + 0.5));
        Main.Take(EntityKind.Pole); await Frames(2);
        await Click(Screen(at.X, at.Y)); await Frames(2);
        Check("  und bauen kann man dort nicht", w.Orders.Count == 0 && w.At(at.X, at.Y) == null);
        await Press(Key.Q); await Shot("sicht-ohne");

        // Erforschen im Fenster
        w.Points = 200; await Press(Key.T); await Frames(4);
        await Click(FindExactLabel("Kameras") - new Vector2(0, 58)); await Frames(4);
        Check("Das Fenster sagt, wie weit sie sehen", FindLabel("Sicht um Masten") != null && FindLabelWith("60 m") != null && FindLabelWith("20 m") != null && !FindExact("Erforschen").Disabled);
        await Shot("forschung-kameras");
        int crew = w.HelperLevel;
        foreach (int level in new[] { 0, crew })
        {
            w.HireForTest(level); await Click(FindExactLabel("Schnelle Rotoren") - new Vector2(0, 58)); await Frames(2); await Wait(0.6);
            Check(level == 0 ? "Ohne Gehilfen steht bei ihren Stufen, wann sie wirken" : "  mit Gehilfen stehen Zahlen da", (FindLabelWith(T("Wirkt, sobald du Gehilfen hast.")) != null) == (level == 0) && (FindLabel("Gehilfen fliegen") != null) == (level > 0));
        }
        await Click(FindExactLabel("Kameras") - new Vector2(0, 58)); await Frames(2);
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Until(() => w.HasCameras, 2); await Frames(2);
        Check("Erforscht: Aus „Heute“ und „Danach“ wird „Vorher“ und „Heute“, die Kosten sind weg", FindLabel("Vorher") != null && FindLabel("Danach") == null && FindLabel("Kosten") == null && FindExact("Erforscht").Disabled);
        await Press(Key.Escape); await Frames(1);
        await Until(() => Bright(at.X, at.Y) >= 1, 4);
        Check("Dort wird es hell, mit weichem Rand", Bright(at.X, at.Y) >= 1 && Enumerable.Range(0, w.Width).Any(x => Bright(x, at.Y) is > 0.1f and < 0.9f));
        await Look(); await Shot("sicht-mit");

        // Kleine Karte in der Ferne: Erst ohne Gehilfen sagt sie, dass man selbst hinmuss, und lässt dabei nichts weg
        string alone = T("ohne Gehilfen musst du selbst hin");
        var bare = (from y in Enumerable.Range(0, w.Height) from x in Enumerable.Range(0, w.Width) where w.Watched(x + 1, y + 1) && w.FitsPlan(EntityKind.Lab, x, y) && w.PoleFor(x, y, World.SizeOf(EntityKind.Lab)) == null && Worker.Distance(w.Player.X, w.Player.Y, x, y, 2) > 60 select new Vector2I(x, y)).First();
        var wire = w.Cables.First(c => c.Y < town.Y + town.Layout.Height && w.Watched(c.X, c.Y) && w.At(c.X, c.Y) == null);
        async Task<string> Tip(Tool tool, int x, int y) { Main.LookBy(WorldView.CellCenter(x, y) - Main.CameraAt); Main.Select(tool); await Frames(2); Move(Screen(x, y)); await Frames(3); return Main.TipText; }
        static bool Has(string tip, string part) => tip.Contains(part, StringComparison.OrdinalIgnoreCase); // im Englischen beginnt jede Zeile groß
        foreach (int level in new[] { 0, crew })
        {
            w.HireForTest(level);
            string lab = await Tip(Tool.Lab, bare.X, bare.Y); if (level == 0) await Shot("sicht-ohne-gehilfen");
            string cable = await Tip(Tool.Cable, at.X, at.Y), gone = await Tip(Tool.Demolish, wire.X, wire.Y), full = await Tip(Tool.Lab, town.X + 2, town.Y + 2), home = await Tip(Tool.Cable, (int)w.Player.X + 2, (int)w.Player.Y + 2);
            Check(level == 0 ? "Ohne Gehilfen steht unter dem Rest, dass man selbst hinmuss, auch bei Kabel und Abriss" : "  mit Gehilfen steht es nirgends", Has(lab, T("\nkein Strommast in der Nähe").Trim()) && new[] { lab, cable, gone }.All(s => Has(s, alone) == (level == 0)) && gone.Contains('$'));
            Check("  und nie, wo nichts geht oder man selbst steht", !Has(full, alone) && !Has(home, alone));
            // Einen Bereich markieren und wieder verwerfen: erst an der Maus, dann in der Übersicht daneben
            await Tip(Tool.Demolish, wire.X, wire.Y); var (from, to) = (Screen(wire.X - 2, wire.Y - 2), Screen(wire.X + 2, wire.Y + 2));
            Move(from); await Frames(2); Mouse(from, MouseButton.Left, true); await Frames(2); Move((from + to) / 2); await Frames(2); Move(to); await Frames(3); string pulled = Main.TipText;
            Mouse(to, MouseButton.Left, false); await Until(() => Main.Hud.ClearingReady, 15); await Frames(2); if (level == 0) await Shot("sicht-abriss");
            Check("  genauso beim Abriss eines Bereichs" + $" ({pulled.Trim()})", Main.Clearing is { Parts.Count: > 0, Hidden: 0 } && Has(pulled, alone) == (level == 0) && Has(Main.Hud.ClearingText, alone) == (level == 0));
            Main.DropClearing(); await Frames(2);
        }

        // Nur wo ein Klick wirklich etwas anlegt: nicht ohne Geld, nicht auf einem Kabel, das schon liegt. Beim Abriss zählt die Ecke, nach der sich auch der Klick richtet
        w.HireForTest(0);
        long money = w.Money; w.Money = 0; string broke = await Tip(Tool.Lab, bare.X, bare.Y); w.Money = money;
        string lies = await Tip(Tool.Cable, wire.X, wire.Y); int before = w.Orders.Count; await Click(Screen(wire.X, wire.Y)); await Frames(2);
        Check("Ohne Geld oder auf einem liegenden Kabel steht es nicht", !Has(broke, alone) && !Has(lies, alone) && w.Orders.Count == before);
        var rim = (from y in Enumerable.Range(0, w.Height) from x in Enumerable.Range(0, w.Width)
            where !w.Watched(x + 0.5, y + 0.5) && w.Watched(x + 1.5, y + 1.5) && w.Fits(EntityKind.Lab, x, y) && Worker.Distance(w.Player.X, w.Player.Y, x, y, 3) > 40 select new Vector2I(x, y)).First();
        w.TryPlace(EntityKind.Lab, rim.X, rim.Y, Dir.East);
        string half = await Tip(Tool.Demolish, rim.X + 1, rim.Y + 1); await Click(Screen(rim.X + 1, rim.Y + 1)); await Frames(2);
        Check("  und am Rand der Sicht sagt die Karte dasselbe wie der Klick" + $" ({half.Trim()})", Has(half, alone) == w.Orders.Count > before && w.At(rim.X, rim.Y) is Lab);
        // Ein großer Bereich, der neben der Figur beginnt und weit weg endet
        var near = new Vector2I((int)w.Player.X, (int)w.Player.Y); double Away(Entity e) => Worker.Distance(w.Player.X, w.Player.Y, e.X, e.Y, e.Size);
        var last = w.Cables.Where(c => w.Watched(c.X, c.Y) && Away(c) > CrewRules.Sight + 4).MinBy(Away)!; var tail = new Vector2I(last.X, last.Y);
        Main.Select(Tool.None); Main.Select(Tool.Demolish); Main.JumpTo(0.5f); await Frames(2); Main.LookBy((WorldView.CellCenter(near.X, near.Y) + WorldView.CellCenter(tail.X, tail.Y)) / 2 - Main.CameraAt); await Frames(3);
        Move(Screen(near.X, near.Y)); await Frames(2); Mouse(Screen(near.X, near.Y), MouseButton.Left, true); await Frames(2); Move(Screen((near.X + tail.X) / 2, (near.Y + tail.Y) / 2)); await Frames(2); Move(Screen(tail.X, tail.Y)); await Frames(3);
        Mouse(Screen(tail.X, tail.Y), MouseButton.Left, false); await Until(() => Main.Hud.ClearingReady, 15); await Frames(2); await Shot("sicht-abriss-weit");
        Check("  und bei einem Bereich, der bei der Figur beginnt, zählt auch sein fernes Ende", Main.Clearing is { } wide && wide.Parts.Any(p => Away(p) > CrewRules.Sight) && Has(Main.Hud.ClearingText, alone));
        Main.DropClearing(); w.HireForTest(crew); Main.JumpTo(0.7f);
        Main.Select(Tool.None); await Look();

        // Neu aufgebaut, etwa nach einem Wechsel der Sprache: gleich im ersten Bild hell
        Main.Enter(w); Check("Neu geladen ist es sofort hell", Bright(at.X, at.Y) >= 1); await Frames(4); await Look();

        // Aus der Ferne bauen
        Main.Take(EntityKind.Pole); await Frames(2); Move(Screen(at.X, at.Y)); await Frames(3);
        await Click(Screen(at.X, at.Y)); await Frames(2);
        bool planned = w.Orders.Count == 1;
        await Press(Key.Q); var me = (w.Player.X, w.Player.Y);
        await Until(() => w.At(at.X, at.Y) is Pole, 60); await Frames(2);
        Check("Ein Klick dort, und die Drohnen fliegen hin und bauen, die Figur bleibt stehen", planned && w.At(at.X, at.Y) is Pole && (w.Player.X, w.Player.Y) == me);
        await Shot("sicht-gebaut");

        // In der Fernsicht etwas in die Hand nehmen: hell fliegt zur Maus, dicht daneben zur nächsten hellen Stelle, das Schild einer Stadt zur Stadt, dunkel zur Figur
        var end = Enumerable.Range(at.X, w.Width - at.X).First(x => !w.Watched(x, at.Y)); // rechts davon ist es dunkel
        bool Lit(Vector2 mouse) { var ground = Main.ToScreen.AffineInverse() * mouse; return w.Watched(ground.X / WorldView.TileW, ground.Y / WorldView.TileH); }
        await RegionReady(); // das Bild der Region braucht auf einem langsamen Rechner länger
        foreach (string how in new[] { "hell", "daneben", "Schild", "dunkel" })
        {
            Main.JumpTo(0); await Until(() => Main.IsFar && Main.Region!.PlatesShown >= 1, 6); await Frames(6);
            if (!Main.IsFar) { Check("Fernsicht", false); break; }
            var edge = WorldView.CellCenter(end - 1, at.Y); var mouse = Main.ToScreen * (how == "hell" ? place : how == "daneben" ? edge : WorldView.CellCenter(at.X, 8));
            if (how == "daneben") mouse.X += 12;
            if (how == "Schild") 
            {
                var plate = Main.Region!.Plates.RectOf(town)!.Value.Grow(-4);
                mouse = new[] { plate.Position, plate.End, new(plate.End.X, plate.Position.Y), new(plate.Position.X, plate.End.Y) }.FirstOrDefault(m => !Lit(m), plate.Position);
            }
            Move(mouse); await Frames(2); await Shot($"sicht-fern-{how}");
            bool dark = !Lit(mouse), named = Main.Region!.Plates.At(mouse) == town;
            await Press(Key.Key5); await Until(() => !Main.IsFar && Math.Abs(Main.CameraZoom - 0.7f) < 0.01f, 6); await Wait(0.5);
            var there = how switch { "hell" => place, "daneben" => edge, "Schild" => RegionView.RectOf(town).GetCenter(), _ => Main.View.PositionOf(w.Player) };
            Check(how switch { "hell" => "Aus der Fernsicht fliegt man zum Bauen dorthin, wo die Maus ist", "daneben" => "  knapp neben der Sicht an ihren Rand", "Schild" => "  vom Schild einer Stadt zur Stadt, auch wenn der Boden darunter dunkel ist", _ => "  und ohne Kamera dort zur Figur" } + $" ({Main.CameraAt.DistanceTo(there):0} daneben)",
                Main.Tool != Tool.None && Main.CameraAt.DistanceTo(there) < (how == "daneben" ? 200 : 40) && dark == (how != "hell") && named == (how == "Schild"));
            await Press(Key.Q);
        }
        // Über einer Leiste oder dem Katalog zeigt die Maus auf keinen Ort: zurück dorthin, wo man vorher war
        foreach (bool lit in new[] { true, false })
        {
            if (lit) await Look(); else { Main.FlyHome(); await Wait(1.5); }
            Main.JumpTo(0); await Until(() => Main.IsFar, 6); await Frames(6);
            var size = GetViewport().GetVisibleRect().Size; Move((from y in Enumerable.Range(1, 40) from x in Enumerable.Range(1, 60) select new Vector2(size.X * x / 61, size.Y * y / 41)).First(Main.Hud.Covers)); await Frames(2);
            await Press(Key.Key5); await Until(() => !Main.IsFar && Math.Abs(Main.CameraZoom - 0.7f) < 0.01f, 6); await Wait(0.5);
            float off = Main.CameraAt.DistanceTo(lit ? place : Main.View.PositionOf(w.Player));
            Check((lit ? "Über einer Leiste gewählt, geht es dorthin zurück, wo man vor dem Herauszoomen war" : "  oder zur Figur") + $" ({off:0} daneben)", Main.Tool != Tool.None && off < 40);
            await Press(Key.Q);
        }
    }

    /// <summary>Jede Stufe auf jeder offenen Ebene, erst mit allem, was noch fehlt, dann erforscht: Die rechte Seite muss ins Fenster passen und sagen, was sich ändert.</summary>
    async Task PlaytestSteps(string? folder)
    {
        GetWindow().MousePassthrough = true; Main.Saving = false;
        var w = Main.Sim; await Frames(3);
        w.LabsFree = w.BlueprintsFree = true; if (w.HelperLevel == 0) w.HireForTest(3);
        await Press(Key.T); await Frames(3);
        var window = GetTree().Root.FindChildren("*", "", true, false).OfType<ResearchWindow>().First();
        List<string> big = [], empty = [], wordy = []; int seen = 0;
        async Task Look(Layer? on, int step, string name, bool says)
        {
            window.Pick(on, step); await Frames(2); seen++;
            if (!window.Fits) big.Add($"{name} {window.Extent}"); if (window.EffectLines > (on == null ? 2 : 3)) wordy.Add(name);
            if (says && !window.Says) empty.Add(name);
        }
        if (w.Realm[Layer.Country] is { } land)
        {
            land.Add(new Station(StationKind.Institute, Enumerable.Range(0, land.Map.Count).First(c => land.Why(StationKind.Institute, c) == BuildLimit.None))); land.Labs = LabMode.Off;
            await Until(() => w.Realm.Research.PointsPerMinute(Layer.Country) == 0, 5); window.Pick(Layer.Country, (int)RealmTech.FossilThree); await Frames(2);
            Check("Stehen die Institute still, steht trotzdem da, woher die Proben kommen", FindLabelWith(T("Deine Institute stehen gerade still.") + " " + T("Rote Proben")) != null);
        }
        w.Points = 1; foreach (var p in Enum.GetValues<Probe>()) w.GiveProbes(p, 0);
        foreach (var t in ResearchTree.All)
        {
            if (t.Planned) continue;
            await Look(null, (int)t.Tech, t.Name, t.Ready);
            if (folder != null && t.Tech is Tech.Solar or Tech.Oil or Tech.Blasting) await SaveShot($"{folder}/stufe-{t.Id}.png");
            if (!t.Ready) continue;
            w.Learn(t.Tech); await Look(null, (int)t.Tech, t.Name, true);
        }
        foreach (var b in w.Realm.Boards)
            foreach (var t in RealmTree.In(b.Spec.Layer))
            {
                bool news = !w.Realm.Research.Knows(t.Tech); // hinter einer schon erforschten höheren Stufe ändert sie nichts mehr
                await Look(b.Spec.Layer, (int)t.Tech, t.Name, news);
                if (folder != null && t.Step == 3) await SaveShot($"{folder}/stufe-{b.Spec.Id}-{t.Id}.png");
                w.Realm.Research.Learn(t.Tech); await Look(b.Spec.Layer, (int)t.Tech, t.Name, news);
            }
        Check($"Forschungsfenster: Alles passt auf die rechte Seite ({seen} Ansichten){(big.Count > 0 ? ", zu groß: " + string.Join(", ", big.Distinct()) : "")}", big.Count == 0);
        Check($"  und jede Stufe zeigt Zahlen oder neue Gebäude{(empty.Count > 0 ? ", nicht: " + string.Join(", ", empty.Distinct()) : "")}", empty.Count == 0);
        Check($"  und die Wirkung bleibt kurz{(wordy.Count > 0 ? ", nicht: " + string.Join(", ", wordy.Distinct()) : "")}", wordy.Count == 0);
        await Press(Key.Escape);
    }
    async Task SaveShot(string file) { await Frames(3); GetViewport().GetTexture().GetImage().SavePng(file); }
}
