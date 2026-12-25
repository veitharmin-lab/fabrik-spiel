using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Landkarte im echten Spiel mit simulierter Maus und Tastatur, von der Fabrik hinaus und wieder zurück.
// Aufruf: --laden=STAND.json --playtest=land oder mit Bildern --playtest=land,ORDNER. Der Stand braucht ein offenes Land.
public partial class DevTools
{
    BoardUi Desk => Main.BoardUi!;

    async Task PlaytestBoard(string? folder)
    {
        try { await PlaytestBoardSteps(folder); }
        catch (Exception e) { GD.PrintErr(e.ToString()); _failed++; }
    }

    async Task PlaytestBoardSteps(string? folder)
    {
        async Task Shot(string name)
        {
            if (folder == null) return;
            await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
        }
        GetWindow().Size = new Vector2I(1600, 900); await Frames(3);
        var middle = GetViewport().GetVisibleRect().Size / 2;
        // Gespielt wird auf der obersten offenen Ebene
        var realm = Sim.Realm; var land = realm.Top!; var layer = land.Spec.Layer; string here = land.Spec.Name, first = RealmTree.In(layer).First().Name;
        await RealmReady(); Maps.SkipLift(); await Frames(5);
        Check("In der Fabrik ist von der Landkarte nichts zu sehen", !Desk.Visible && !Main.OnMap && Main.BarFits);

        // Hinaus
        Main.FlyTo(layer); await Speed(); await Frames(10);
        Check($"{here}: Dort übernimmt seine Bedienung", Main.OnMap && Desk.Visible && Desk.Layer == layer && Desk.Part<BoardBar>().Panels.Any());
        Check("Von der Fabrik bleiben nur die Knöpfe oben rechts", !Main.HudPanels.Any(r => r.HasPoint(new Vector2(60, 60))) && Main.Hud.OverMap.Count() == 1);
        await Shot("karte");

        // Forschung dieser Ebene
        realm.Research.Give(layer, 100_000, 5_000);
        await Press(Key.T); await Frames(4);
        Check("Taste T öffnet die Forschung, gleich bei dieser Ebene", FindLabel("Forschung") != null && FindLabel("Industrie") != null && FindLabel(first) != null && ResearchWindow.StepsFit);
        await Shot("forschung");
        if (RealmTree.In(layer).FirstOrDefault(t => realm.Research.WhyNot(t.Tech) == ResearchLimit.None) is { } open)
        {
            await Click(FindExactLabel(open.Name) - new Vector2(0, 58)); await Frames(3);
            await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Frames(3);
            Check($"Erforscht: {open.Name}", realm.Research.Knows(open.Tech) && FindExact("Erforscht").Disabled);
        }
        if (Sim.LabsFree)
        {
            await Click(FindExact("Region").GetGlobalRect().GetCenter()); await Frames(3);
            Check("Knopf „Region“ zeigt die Forschung der Fabrik", FindLabel("Schnelle Mühlen") != null);
            foreach (var b in realm.Boards)
            {
                await Click(FindExact(b.Spec.Name).GetGlobalRect().GetCenter()); await Frames(3);
                Check($"Knopf „{b.Spec.Name}“ zeigt seine Stufen", RealmTree.In(b.Spec.Layer).All(t => realm.Research.StateOf(t.Tech) <= RealmTechState.Dark || FindLabel(t.Name) != null) && ResearchWindow.StepsFit);
                if (b != land) await Shot($"forschung-{b.Spec.Id}");
            }
        }
        await Press(Key.Escape); await Frames(3);
        Check("Esc schließt nur das Fenster, man bleibt auf der Karte", FindLabel(first) == null && Main.OnMap);

        // Bauen
        Sim.Credit(1_000_000_000); await Frames(2);
        var group = layer == Layer.Planet ? Key.Key1 : Key.Key2; // auf dem Planeten gibt es nichts Fossiles mehr
        await Press(group); await Frames(3); await Press(Key.Key1); await Frames(3);
        Check($"Taste {group.ToString()[3..]} und dann 1 nimmt ein grünes Werk in die Hand", Desk.Tool == BoardTool.Station && Desk.Kind.Spec().Group == StationGroup.Green);
        var kind = Desk.Kind;
        int cell = Enumerable.Range(0, land.Map.Count).Where(c => land.Why(kind, c) == BuildLimit.None && land.Quote(kind, c).To >= 0 && land.Places.All(p => land.Map.Distance(p.Cell, c) > 250) && !Desk.Covers(Maps.PointOf(c)) && GetViewport().GetVisibleRect().Grow(-60).HasPoint(Maps.PointOf(c))).OrderByDescending(c => land.MeanPercent(kind, c)).First();
        Move(Maps.PointOf(cell)); await Frames(4);
        await Shot("bauen");
        await Press(Key.Space); await Frames(3);
        Check("Pause steht auch auf der Karte", Main.Paused && FindLabel("PAUSE") is { } word && word.IsVisibleInTree());
        await Shot("pause");
        long money = Sim.Money, price = realm.PriceAfterParts(land, kind, cell).Cash;
        await Click(Maps.PointOf(cell)); await Frames(2);
        Check("Klick baut es", land.StationAt(cell)?.Kind == kind);
        Check("Bezahlt ist genau der Preis", money - price == Sim.Money);
        await Press(Key.Space); await Frames(2);
        await Click(Maps.PointOf(cell), MouseButton.Right); await Frames(3);
        Check("Rechtsklick legt es weg", Desk.Tool == BoardTool.None);
        await Click(Maps.PointOf(cell)); await Frames(4);
        Check("Klick auf das Werk zeigt seine Werte", Desk.Selected == land.StationAt(cell) && FindLabel("im Schnitt") != null);
        await Shot("werk");
        await Click(TryPrice("Abreißen").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Knopf in der Tafel reißt es ab", land.StationAt(cell) == null && Desk.Selected == null);

        // Große Fenster über der Karte
        await Press(Key.V); await Frames(3);
        bool deals = Main.Hud.WindowOpen; await Press(Key.Escape); await Frames(3);
        Check("Das Vertragsfenster geht auch über der Karte auf und wieder zu", deals && !Main.Hud.WindowOpen && Main.OnMap);
        await Click(new Vector2(60, 50)); await Frames(3);
        Check("Klick auf das Geld öffnet die Übersicht", FindLabel("Übersicht") != null);
        await Press(Key.Escape); await Frames(3);

        // Reise in eine andere Region
        var goal = layer == Layer.Country ? land.Places.FirstOrDefault(p => Sim.Regions.CanTravel(p.Index)) : null;
        if (goal != null)
        {
            Desk.Select(goal); await Frames(4);
            await Shot("ort");
            await Click(TryPrice(Sim.Regions.IsIdle(goal.Index) ? "Hinfahren" : "Selbst bauen").GetGlobalRect().GetCenter()); await Frames(4);
            Check("Die Tafel eines Orts führt zum Fenster mit der Region", Main.Hud.WindowOpen);
            await Shot("region");
            var old = Sim; Main.Travel(goal.Index);
            for (ulong since = Time.GetTicksMsec(); Time.GetTicksMsec() - since < 90_000 && (Main.Traveling || Sim == old);) { OS.DelayMsec(5); await Frames(1); } // echte Zeit, die neue Region entsteht nebenher
            Check($"Reise nach {goal.Name}", Sim != old && Sim.Regions.Active == goal.Index);
            await RealmReady(); await Frames(5);
            Check("Man steht in der neuen Fabrik, die Karte ist zu", !Main.OnMap && !Desk.Visible);
            Main.FlyTo(Layer.Country); await Speed(); await Frames(10);
            Check("Die Karte zeigt danach dieselbe Welt weiter", Main.OnMap && Desk.Visible && Desk.Board == Sim.Realm[Layer.Country] && Desk.Sim == Sim);
            await Shot("danach");
        }
        else GD.Print("--     kein Ort zum Hinreisen in diesem Stand");

        // Eine Ebene hinunter und wieder hinauf
        if (layer > Layer.Country)
        {
            await Click(((Button)Desk.Part<BoardLayers>().FindChild(Layers.Of(layer - 1).Name, true, false)).GetGlobalRect().GetCenter()); await Speed(); await Frames(10);
            Check("Die Leiste links führt eine Ebene tiefer", Desk.Layer == layer - 1);
            await Shot("darunter");
            Main.FlyTo(layer); await Speed(); await Frames(10);
        }

        // Zurück zur Figur
        await Click(Desk.Part<BoardLayers>().FindChild("Fabrik", true, false) is Button back ? back.GetGlobalRect().GetCenter() : throw new Exception("Knopf Fabrik fehlt")); await Speed(); await Frames(5);
        Check("Knopf „Fabrik“ führt zurück zur Figur", !Main.InRealm && !Main.IsFar && !Desk.Visible && Main.BarFits);
    }

    /// <summary>Knopf mit Preis in der Tafel, gefunden an seinem Text.</summary>
    Button TryPrice(string text) => Desk.FindChildren("*", nameof(Button), true, false).OfType<Button>().First(b => b.IsVisibleInTree() && (b.Text == text || b.FindChildren("*", nameof(Label), true, false).OfType<Label>().Any(l => l.Text == text)));
}
