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
        var realm = Sim.Realm; var land = realm[Layer.Country]!;
        await RealmReady(); Maps.SkipLift(); await Frames(5);
        Check("In der Fabrik ist von der Landkarte nichts zu sehen", !Desk.Visible && !Main.OnMap && Main.BarFits);

        // Hinaus aufs Land
        Main.FlyTo(Layer.Country); await Speed(); await Frames(10);
        Check("Auf dem Land übernimmt seine Bedienung", Main.OnMap && Desk.Visible && Desk.Layer == Layer.Country && Desk.Part<BoardBar>().Panels.Any());
        Check("Von der Fabrik bleiben nur die Knöpfe oben rechts", !Main.HudPanels.Any(r => r.HasPoint(new Vector2(60, 60))) && Main.Hud.OverMap.Count() == 1);
        await Shot("land");

        // Forschung für das Land
        realm.Research.Give(Layer.Country, 50_000, 500);
        await Press(Key.T); await Frames(4);
        Check("Taste T öffnet die Forschung, gleich beim Land", FindLabel("Forschung") != null && FindLabel("Industrie") != null && FindLabel("Erdgas") != null && ResearchWindow.StepsFit);
        await Shot("forschung");
        var open = RealmTree.In(Layer.Country).First(t => realm.Research.WhyNot(t.Tech) == ResearchLimit.None && t.Step > 0 || realm.Research.WhyNot(t.Tech) == ResearchLimit.None);
        await Click(FindExactLabel(open.Name) - new Vector2(0, 58)); await Frames(3);
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Frames(3);
        Check($"Erforscht: {open.Name}", realm.Research.Knows(open.Tech) && FindExact("Erforscht").Disabled);
        if (Sim.LabsFree)
        {
            await Click(FindExact("Region").GetGlobalRect().GetCenter()); await Frames(3);
            Check("Knopf „Region“ zeigt die Forschung der Fabrik", FindLabel("Erdgas") == null && FindLabel("Schnelle Mühlen") != null);
            await Click(FindExact("Land").GetGlobalRect().GetCenter()); await Frames(3);
            Check("Knopf „Land“ geht wieder zurück", FindLabel("Erdgas") != null);
        }
        await Press(Key.Escape); await Frames(3);
        Check("Esc schließt nur das Fenster, man bleibt auf dem Land", FindLabel("Erdgas") == null && Main.OnMap);

        // Bauen
        Sim.Credit(50_000_000); await Frames(2);
        await Press(Key.Key2); await Frames(3); await Press(Key.Key1); await Frames(3);
        Check("Taste 2 und dann 1 nimmt ein grünes Werk in die Hand", Desk.Tool == BoardTool.Station && Desk.Kind.Spec().Group == StationGroup.Green);
        var kind = Desk.Kind;
        int cell = Enumerable.Range(0, land.Map.Count).Where(c => land.Why(kind, c) == BuildLimit.None && land.Quote(kind, c).To >= 0 && !Desk.Covers(Maps.PointOf(c)) && GetViewport().GetVisibleRect().Grow(-60).HasPoint(Maps.PointOf(c))).OrderByDescending(c => land.MeanPercent(kind, c)).First();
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
        var goal = land.Places.FirstOrDefault(p => Sim.Regions.CanTravel(p.Index));
        if (goal != null)
        {
            Desk.Select(goal); await Frames(4);
            await Shot("ort");
            await Click(TryPrice(Sim.Regions.IsIdle(goal.Index) ? "Hinfahren" : "Selbst bauen").GetGlobalRect().GetCenter()); await Frames(4);
            Check("Die Tafel eines Orts führt zum Fenster mit der Region", Main.Hud.WindowOpen);
            await Shot("region");
            var old = Sim; Main.Travel(goal.Index);
            for (int i = 0; i < 3000 && (Main.Traveling || Sim == old); i++) await Frames(1);
            Check($"Reise nach {goal.Name}", Sim != old && Sim.Regions.Active == goal.Index);
            await RealmReady(); await Frames(5);
            Check("Man steht in der neuen Fabrik, die Karte ist zu", !Main.OnMap && !Desk.Visible);
            Main.FlyTo(Layer.Country); await Speed(); await Frames(10);
            Check("Die Karte zeigt danach dieselbe Welt weiter", Main.OnMap && Desk.Visible && Desk.Board == Sim.Realm[Layer.Country] && Desk.Sim == Sim);
            await Shot("danach");
        }
        else GD.Print("--     kein Ort zum Hinreisen in diesem Stand");

        // Zurück zur Figur
        await Click(Desk.Part<BoardLayers>().FindChild("Fabrik", true, false) is Button back ? back.GetGlobalRect().GetCenter() : throw new Exception("Knopf Fabrik fehlt")); await Speed(); await Frames(5);
        Check("Knopf „Fabrik“ führt zurück zur Figur", !Main.InRealm && !Main.IsFar && !Desk.Visible && Main.BarFits);
    }

    /// <summary>Knopf mit Preis in der Tafel, gefunden an seinem Text.</summary>
    Button TryPrice(string text) => Desk.FindChildren("*", nameof(Button), true, false).OfType<Button>().First(b => b.IsVisibleInTree() && (b.Text == text || b.FindChildren("*", nameof(Label), true, false).OfType<Label>().Any(l => l.Text == text)));
}
