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
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Until(() => w.HasCameras, 2); await Frames(2);
        Check("Erforscht: Aus „Heute“ und „Danach“ wird „Vorher“ und „Heute“, die Kosten sind weg", FindLabel("Vorher") != null && FindLabel("Danach") == null && FindLabel("Kosten") == null && FindExact("Erforscht").Disabled);
        await Press(Key.Escape); await Frames(1);
        await Until(() => Bright(at.X, at.Y) >= 1, 4);
        Check("Dort wird es hell, mit weichem Rand", Bright(at.X, at.Y) >= 1 && Enumerable.Range(0, w.Width).Any(x => Bright(x, at.Y) is > 0.1f and < 0.9f));
        await Look(); await Shot("sicht-mit");

        // Aus der Ferne bauen
        Main.Take(EntityKind.Pole); await Frames(2); Move(Screen(at.X, at.Y)); await Frames(3);
        Check("Mit Gehilfen steht kein Hinweis da", !Main.View.RemoteTip("x").Contains('\n'));
        await Click(Screen(at.X, at.Y)); await Frames(2);
        bool planned = w.Orders.Count == 1;
        await Press(Key.Q); var me = (w.Player.X, w.Player.Y);
        await Until(() => w.At(at.X, at.Y) is Pole, 60); await Frames(2);
        Check("Ein Klick dort, und die Drohnen fliegen hin und bauen, die Figur bleibt stehen", planned && w.At(at.X, at.Y) is Pole && (w.Player.X, w.Player.Y) == me);
        await Shot("sicht-gebaut");

        // In der Fernsicht etwas in die Hand nehmen: hell fliegt zur Maus, dunkel zur Figur
        foreach (bool lit in new[] { true, false })
        {
            Main.JumpTo(0); await Frames(6);
            if (!Main.IsFar) { Check("Fernsicht", false); break; }
            var goal = lit ? place : WorldView.CellCenter(at.X, 8);
            Move(Main.ToScreen * goal); await Frames(2);
            if (lit) await Shot("sicht-fern");
            await Press(Key.Key5); await Until(() => !Main.IsFar && Math.Abs(Main.CameraZoom - 0.7f) < 0.01f, 6); await Wait(0.5);
            var there = lit ? goal : Main.View.PositionOf(w.Player);
            Check(lit ? "Aus der Fernsicht fliegt man zum Bauen dorthin, wo die Maus ist" : "  und ohne Kamera dort zur Figur" + $" ({Main.CameraAt.DistanceTo(there):0} daneben)", Main.Tool != Tool.None && Main.CameraAt.DistanceTo(there) < 40);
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
