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
        Sim.Realm.EndingSeen = true; // sonst käme die Schrift vom Ende dazwischen, die prüft --playtest=anzeige
        var realm = Sim.Realm; var land = realm.Top!; var layer = land.Spec.Layer; string here = land.Spec.Name, first = RealmTree.In(layer).First().Name;
        await MapsReady(); Maps.SkipLift(); await Frames(5);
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
            await Click(Mid(FindLabel(open.Name)!) - new Vector2(0, 58) * BoardUi.Unit); await Frames(3);
            await Click(Mid(FindExact("Erforschen"))); await Frames(3);
            Check($"Erforscht: {open.Name}", realm.Research.Knows(open.Tech) && FindExact("Erforscht").Disabled);
        }
        if (Sim.LabsFree)
        {
            await Click(Mid(FindExact("Region"))); await Frames(3);
            Check("Knopf „Region“ zeigt die Forschung der Fabrik", FindLabel("Schnelle Mühlen") != null);
            foreach (var b in realm.Boards)
            {
                await Click(Mid(FindExact(b.Spec.Name))); await Frames(3);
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
        int Pick() => Enumerable.Range(0, land.Map.Count).Where(c => land.Why(kind, c) == BuildLimit.None && land.Quote(kind, c).To >= 0 && land.Places.All(p => land.Map.Distance(p.Cell, c) > 250) && !Desk.Covers(Maps.PointOf(c)) && !Desk.Covers(Maps.PointOf(c) + new Vector2(0, 120)) && GetViewport().GetVisibleRect().Grow(-60).HasPoint(Maps.PointOf(c))).OrderByDescending(c => (land.Places.All(p => Maps.PointOf(p.Cell).DistanceTo(Maps.PointOf(c)) > 280), land.MeanPercent(kind, c))).First(); // möglichst weit weg von allen Schildern
        int cell = Pick();
        Move(Maps.PointOf(cell)); await Frames(4);
        await Shot("bauen");
        await Press(Key.Space); await Frames(3);
        Check("Pause steht auch auf der Karte", Main.Paused && FindLabel("PAUSE") is { } word && word.IsVisibleInTree());
        await Shot("pause");
        if (Desk.Covers(Maps.PointOf(cell))) { cell = Pick(); Move(Maps.PointOf(cell)); await Frames(4); } // liegt jetzt unter dem Schild der Pause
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
        await Click(Mid(TryPrice("Abreißen"))); await Frames(4);
        Check("Knopf in der Tafel fragt erst", land.StationAt(cell) != null && TryButton("Wirklich abreißen?") != null); await Shot("werk-wirklich");
        await Wait(0.6f); await Click(Mid(TryPrice("Wirklich abreißen?"))); await Frames(4);
        Check("Der zweite Klick reißt es ab", land.StationAt(cell) == null && Desk.Selected == null);
        await PlaytestBoardDemolish(land, kind, Pick, Shot);

        await PlaytestSight(land, Shot);
        await PlaytestLines(land, Shot);
        await PlaytestForecast(land, Shot);
        await PlaytestHaste(land);

        // Große Fenster über der Karte
        await Press(Key.V); await Frames(3);
        bool deals = Main.Hud.WindowOpen;
        foreach (var k in new[] { Key.Key1, Key.X, Key.C, Key.B, Key.U, Key.R }) await Press(k);
        await Frames(3);
        Check("Tasten der Fabrik tun auf der Karte nichts, auch nicht mit offenem Fenster", Main.OnMap && Desk.Tool == BoardTool.None && Main.Tool == Tool.None);
        await Press(Key.Escape); await Frames(3);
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
            await Click(Mid(TryPrice(Sim.Regions.IsIdle(goal.Index) ? "Hinfahren" : "Selbst bauen"))); await Frames(4);
            Check("Die Tafel eines Orts führt zum Fenster mit der Region", Main.Hud.WindowOpen);
            await Shot("region");
            var old = Sim; Main.Travel(goal.Index);
            for (ulong since = Time.GetTicksMsec(); Time.GetTicksMsec() - since < 90_000 && (Main.Traveling || Sim == old);) { OS.DelayMsec(5); await Frames(1); } // echte Zeit, die neue Region entsteht nebenher
            Check($"Reise nach {goal.Name}", Sim != old && Sim.Regions.Active == goal.Index);
            await MapsReady(); await Frames(5);
            Check("Man steht in der neuen Fabrik, die Karte ist zu", !Main.OnMap && !Desk.Visible);
            Main.FlyTo(Layer.Country); await Speed(); await Frames(10);
            Check("Die Karte zeigt danach dieselbe Welt weiter", Main.OnMap && Desk.Visible && Desk.Board == Sim.Realm[Layer.Country] && Desk.Sim == Sim);
            await Shot("danach");
        }
        else GD.Print("--     kein Ort zum Hinreisen in diesem Stand");

        // Eine Ebene hinunter und wieder hinauf
        if (layer > Layer.Country)
        {
            // Mitten im Ziehen einer Leitung geht es woandershin
            await Click(Mid(((Button)Desk.Part<BoardBar>().FindChild("Netz", true, false)))); await Press(Key.Key1); await Frames(3);
            var start = Maps.PointOf(land.Places.Where(p => IsFree(p.Cell, 20)).Select(p => p.Cell).First());
            Move(start); Mouse(start, MouseButton.Left, true); await Frames(2); Move(start + new Vector2(60, 30)); await Frames(2);
            Main.FlyTo(layer - 1); await Speed(); await Frames(10);
            Mouse(start + new Vector2(60, 30), MouseButton.Left, false); await Frames(3);
            Check("Ein Wechsel der Ebene mitten beim Ziehen lässt nichts in der Hand", Desk.Layer == layer - 1 && Desk.Tool == BoardTool.None && Desk.Selected == null && !Desk.Part<BoardHand>().Drawing);
            Main.FlyTo(layer); await Speed(); await Frames(10);
            await Click(Mid(((Button)Desk.Part<BoardLayers>().FindChild(Layers.Of(layer - 1).Name, true, false)))); await Speed(); await Frames(10);
            Check("Die Leiste links führt eine Ebene tiefer", Desk.Layer == layer - 1);
            await Shot("darunter");
            Main.FlyTo(layer); await Speed(); await Frames(10);
        }

        if (layer < Layer.Planet && realm.CanOpen(layer + 1)) { await PlaytestOpening(land, Shot); }
        if (Sim.LabsFree) await PlaytestNamesakes(Shot);

        await Click(Desk.Part<BoardLayers>().FindChild("Region", true, false) is Button regionButton ? Mid(regionButton) : throw new Exception("Knopf Region fehlt"));
        await Speed(); await Frames(5);
        Check("Regionsknopf zeigt die ganze Region", !Main.InRealm && Main.AtFarthest && Main.IsFar);
        Maps.FlyTo(layer); await Speed(); await Frames(5);
        // Zurück zur Figur
        await Click(Desk.Part<BoardLayers>().FindChild("Fabrik", true, false) is Button back ? Mid(back) : throw new Exception("Knopf Fabrik fehlt")); await Speed(); await Frames(5);
        Check("Knopf „Fabrik“ führt zurück zur Figur", !Main.InRealm && !Main.IsFar && !Desk.Visible && Main.BarFits);
    }

    /// <summary>Auf einem ausgelasteten Rechner dauert das Malen der Karten länger, als RealmReady wartet.</summary>
    async Task MapsReady() { for (int i = 0; ; i++) try { await RealmReady(); return; } catch (Exception e) when (i < 5) { GD.Print($"       {e.Message}, warte weiter"); } }

    /// <summary>Warten, bis die Karte stillsteht.</summary>
    async Task Calm() { for (int i = 0; i < 600 && (i < 3 || Maps.Camera.Moving); i++) await Frames(1); await Frames(3); }
    bool IsFree(int cell, float room = 0) => !Desk.Panels.Any(r => r.Grow(room).HasPoint(Maps.PointOf(cell) / BoardUi.Unit)) && GetViewport().GetVisibleRect().HasPoint(Maps.PointOf(cell));

    /// <summary>Was man anklickt, liegt danach frei, die Schilder bleiben stehen, und jedes Feld lässt sich unter den Leisten hervorziehen.</summary>
    async Task PlaytestSight(Board land, Func<string, Task> shot)
    {
        Main.FlyTo(land.Spec.Layer); await Calm();
        var plates = Desk.Part<BoardPlates>(); var home = land.Places[0];
        // Ein Ort weit links: Die Tafel geht auf, sonst rührt sich nichts
        var left = land.Places.Where(p => IsFree(p.Cell) && plates.Standing.ContainsKey(p) && Desk.Free.Grow(-10).Encloses(plates.RectOf(p))).OrderBy(p => Maps.PointOf(p.Cell).X).First();
        var before = plates.Standing; var stood = Maps.PointOf(home.Cell);
        await Click(Maps.PointOf(left.Cell)); await Calm();
        Check("Ein Klick auf einen Ort zeigt seine Tafel", Desk.Selected == left && Desk.Part<BoardDetails>().Panels.Any());
        Check("Liegt er schon frei, bleibt die Karte stehen", Maps.PointOf(home.Cell).DistanceTo(stood) < 2);
        var now = plates.Standing; var panel = Desk.Part<BoardDetails>().Panels.First();
        Check("Die Schilder bleiben auf ihrer Seite, außer die Tafel läge darauf", before.All(p => !now.TryGetValue(p.Key, out var at) || at.Offset.Dot(p.Value.Offset) > 0 || panel.Intersection(p.Value.Rect).Area > p.Value.Rect.Area / 2));
        await Press(Key.Escape); await Calm();
        // Etwas ganz rechts, dort liegt gleich die Tafel
        var right = land.Places.Where(p => IsFree(p.Cell)).OrderByDescending(p => Maps.PointOf(p.Cell).X).First();
        await shot("frei-vorher");
        await Click(Maps.PointOf(right.Cell)); await Calm();
        await shot("frei-nachher");
        Check($"Der Ort ganz rechts ({right.Name}) rückt unter der Tafel hervor", Desk.Selected == right && IsFree(right.Cell, 8));
        Check($"Kein Schild liegt halb unter einem Kasten{string.Join("", plates.Clipped.Select(n => ", " + n))}", !plates.Clipped.Any());
        var here = Maps.PointOf(right.Cell);
        await Press(Key.Escape); await Calm();
        Check("Geht die Tafel zu, bleibt die Karte liegen", Desk.Selected == null && Maps.PointOf(right.Cell).DistanceTo(here) < 2);
        await Click(Maps.PointOf(right.Cell)); await Frames(1);
        Move(Maps.PointOf(home.Cell));

        // Ziehen, rechte Taste, zurück und loslassen
        await Press(Key.Escape); await Calm();
        var at = Maps.PointOf(right.Cell);
        Move(at); Mouse(at, MouseButton.Left, true); await Frames(2); Move(at + new Vector2(40, 10)); await Frames(2); Mouse(at + new Vector2(40, 10), MouseButton.Right, true); await Frames(2); Mouse(at + new Vector2(40, 10), MouseButton.Right, false);
        Move(at); await Frames(2); Mouse(at, MouseButton.Left, false); await Frames(3);
        Check("Ziehen, rechte Taste dazu und loslassen wählt nichts aus", Desk.Selected == null);

        // Mit einem Werk in der Hand jede Ecke erreichen
        if (land.Spec.Layer != Layer.Planet)
        {
            await Press(Key.Key2); await Frames(3); await Press(Key.Key1); await Frames(3);
            // Die Maus über das ganze Bild: Was sie zu sagen hat, liegt nie unter einem Kasten
            var view = GetViewport().GetVisibleRect().Size; int hidden = 0, seen = 0;
            for (int y = 1; y < 18; y++) for (int x = 1; x < 24; x += 2)
            {
                Move(new Vector2(view.X * x / 24, view.Y * y / 18)); await Frames(1);
                if (Desk.Part<BoardHand>().NoteRect is not { } note) continue;
                seen++;
                if (!new Rect2(Vector2.Zero, Desk.Size).Encloses(note) || Desk.Panels.Any(r => r.Grow(-2).Intersects(note))) { hidden++; GD.Print($"       verdeckt bei {x}, {y}: {note}"); }
            }
            Check($"Der Text an der Maus liegt immer frei ({seen} Stellen)", seen > 10 && hidden == 0);
            var map = land.Map; bool all = true;
            foreach (var (x, y) in new[] { (0, 0), (map.Width - 1, 0), (0, map.Height - 1), (map.Width - 1, map.Height - 1), (map.Width / 2, map.Height - 1), (map.Width / 3, 0) })
            {
                for (int i = 0; i < 30; i++) Maps.Camera.DragBy(new Vector2((map.Width / 2 - x) * 5, (map.Height / 2 - y) * 5)); // bis zum Anschlag
                await Frames(4);
                bool free = IsFree(map.Cell(x, y));
                // In die andere Richtung darf es dabei zu weit sein, dann zieht man eben zurück
                for (int i = 0; i < 40 && !free; i++) { var p = Maps.PointOf(map.Cell(x, y)); var to = Desk.Free.GetCenter() * BoardUi.Unit; Maps.Camera.DragBy((to - p).LimitLength(60)); await Frames(1); free = IsFree(map.Cell(x, y)); }
                if (!free) GD.Print($"       Feld {x}, {y} bleibt unter {Desk.Panels.FirstOrDefault(r => r.HasPoint(Maps.PointOf(map.Cell(x, y)) / BoardUi.Unit))}, liegt bei {Maps.PointOf(map.Cell(x, y))}");
                all &= free;
                if (x > 0 && y == map.Height - 1) await shot($"ecke-{x}");
            }
            Check("Beim Bauen lässt sich jedes Feld unter den Leisten hervorschieben", all);
            await Press(Key.Q); await Press(Key.Escape);
        }
        Main.FlyTo(land.Spec.Layer); await Calm();
    }

    /// <summary>Leitung ziehen, anklicken, verstärken, abreißen.</summary>
    async Task PlaytestLines(Board land, Func<string, Task> shot)
    {
        var bar = Desk.Part<BoardBar>();
        await Click(Mid(((Button)bar.FindChild("Netz", true, false)))); await Frames(3);
        await Press(Key.Key1); await Frames(3);
        Check("Gruppe Netz, Platz 1 ist die Leitung", Desk.Tool == BoardTool.Line && Desk.LineKind == LineKind.Power);
        if (!Main.Paused) await Press(Key.Space); // sonst kommt beim Nachrechnen der Kosten Geld herein
        // Punkte auf dem Weg, an denen nichts anderes liegt
        // Auf der Kugel laufen Leitungen im Bogen, deshalb Feld für Feld
        System.Collections.Generic.List<Vector2> Bare(int a, int b) => Enumerable.Range(3, 15).Select(i => land.CellBetween(a, b, i, 20)).Where(c => c >= 0 && Maps.InView(c)).Select(Maps.PointOf).Where(p => !Desk.Covers(p) && Desk.Part<BoardPlates>().At(p / BoardUi.Unit) == null && Maps.CellAt(p) is >= 0 and var c && land.StationAt(c) == null && land.PlaceAt(c) == null).ToList();
        bool Open(int c) => IsFree(c, 20) && Maps.InView(c) && land.Ends(LineKind.Power, c);
        var nodes = land.Places.Select(p => p.Cell).Concat(land.Stations.Select(s => s.Cell)).Where(Open).ToList();
        var pair = nodes.SelectMany(a => nodes.Where(b => a < b && land.CanJoin(LineKind.Power, a, b) && land.Map.Distance(a, b) > 250 && Bare(a, b).Count(p => Maps.LineAt(p) == null) > 2).Select(b => (a, b))).OrderByDescending(p => Bare(p.a, p.b).Count(q => Maps.LineAt(q) == null)).ThenBy(p => land.Map.Distance(p.a, p.b)).Cast<(int a, int b)?>().FirstOrDefault();
        if (pair is not { } line) { GD.Print("--     hier passt keine Leitung mehr hin"); await Press(Key.Space); await Press(Key.Q); await Press(Key.Escape); return; }
        var (from, to) = (Maps.PointOf(line.a), Maps.PointOf(line.b));
        int had = land.Lines.Count; long money = Sim.Money, price = Sim.Realm.PriceAfterParts(LineKind.Power, land.LineCost(LineKind.Power, line.a, line.b)).Cash;
        bool dry = Enumerable.Range(0, 60).All(i => land.CellBetween(line.a, line.b, i, 60) is >= 0 and var c && land.Map.Ground[c] != Fabrik.Sim.Ground.Sea);
        if (dry) Check("Der Preis je km auf dem Platz der Leiste stimmt", Math.Abs((double)BoardBar.PerKm(land, LineKind.Power) * land.Map.Distance(line.a, line.b) * land.Spec.KmPerCell / 100 / land.LineCost(LineKind.Power, line.a, line.b) - 1) < 0.03);
        // Erst abbrechen: rechte Taste mitten im Ziehen
        Move(from); Mouse(from, MouseButton.Left, true); await Frames(2); Move(from.Lerp(to, 0.5f)); await Frames(3);
        await shot("leitung-ziehen");
        Mouse(from.Lerp(to, 0.5f), MouseButton.Right, true); await Frames(1); Mouse(from.Lerp(to, 0.5f), MouseButton.Right, false); Move(to); await Frames(1); Mouse(to, MouseButton.Left, false); await Frames(3);
        Check("Rechte Taste bricht die angefangene Leitung ab, das Werkzeug bleibt in der Hand", land.Lines.Count == had && Desk.Tool == BoardTool.Line && Desk.Selected == null);
        await DragTo(from, to);
        var made = land.Lines.FirstOrDefault(l => l.Kind == LineKind.Power && (l.A == line.a && l.B == line.b || l.A == line.b && l.B == line.a));
        Check("Von Knoten zu Knoten ziehen baut die Leitung", made != null && land.Lines.Count == had + 1);
        Check("Bezahlt ist genau, was an der Maus stand", money - price == Sim.Money);
        await Press(Key.Q); await Press(Key.Escape); await Frames(2);
        Check("Danach ist die Hand leer", Desk.Tool == BoardTool.None && !Maps.Camera.Moving);
        if (made == null) { await Press(Key.Space); return; }
        var on = Bare(line.a, line.b).SelectMany(p => Enumerable.Range(-5, 11).Select(i => p + new Vector2(0, i * 5))).Where(p => !Desk.Covers(p) && Maps.LineAt(p) == made && land.StationAt(Maps.CellAt(p)) == null && land.PlaceAt(Maps.CellAt(p)) == null && Desk.Part<BoardPlates>().At(p / BoardUi.Unit) == null).ToList(); // sie hängt durch
        Check("Die neue Leitung lässt sich treffen", on.Count > 0);
        if (on.Count == 0) { await Press(Key.Space); Sim.Do(CommandType.BoardCut, line.a, line.b, c: (int)land.Spec.Layer); return; }
        await Click(on[on.Count / 2]); await Calm();
        Check("Klick auf die Leitung zeigt ihre Werte", Desk.Selected == made && FindLabel("trägt gerade") != null && FindLabel("Die Leitung ist voll") == null);
        bool early = FindLabel("bräuchte abends") != null;
        for (int i = 0; i < 6 * World.TicksPerSecond; i++) Sim.Step(); // alle fünf Sekunden wird geplant
        await Frames(4);
        Check("Was sie abends bräuchte, steht erst da, wenn es gerechnet ist", !early && made.EveningFlow >= 0 && FindLabel("bräuchte abends") != null);
        await shot("leitung");
        if (land.LineCap > 1)
        {
            await Click(Mid(TryPrice("Ausbauen"))); await Frames(4);
            Check("Ausbauen macht sie stärker", land.Lines.Any(l => l.Level == 2 && (l.A == line.a && l.B == line.b || l.A == line.b && l.B == line.a)));
        }
        await Click(Mid(TryPrice("Abreißen"))); await Frames(4); bool asks = land.Lines.Count > had;
        await Wait(0.6f); await Click(Mid(TryPrice("Wirklich abreißen?"))); await Frames(4);
        Check("Abreißen nimmt sie beim zweiten Klick wieder weg", asks && land.Lines.Count == had && Desk.Selected == null);
        await Press(Key.Space);
        Main.FlyTo(land.Spec.Layer); await Calm();
    }

    /// <summary>Große Vorschau, Prüfung starten, Verlauf und Ausgang.</summary>
    async Task PlaytestForecast(Board land, Func<string, Task> shot)
    {
        var (year, home, wrong) = (new Board(land.Seed, land.Map), land.Places[0].Site, 0); // ein leeres Brett, damit es nicht am Tag des Spielstands hängt
        for (int day = 0; day < Weather.YearDays; day++)
        {
            long start = (long)day * World.DayTicks; int clock = day * 5_000 % World.DayTicks; // jeden Tag zu einer anderen Uhrzeit
            year.Step(start, clock); var ahead = new ForecastDay(year, false);
            int off = Enumerable.Range(0, World.DayTicks / 100).Count(i => ahead.IsNight(i * 100.0 / World.DayTicks) != (year.Weather.Sun(home.X, home.Y, start + i * 100, (clock + i * 100) % World.DayTicks) == 0));
            if (off > 2) wrong++; // am Anfang und am Ende der Nacht darf je eine Stelle danebenliegen
        }
        Check("Der Nachtstreifen der Vorschau liegt an jedem Tag des Jahres dort, wo die Heimat keine Sonne hat", wrong == 0);
        var part = Desk.Part<BoardForecast>();
        if (!part.Panels.Any()) { GD.Print("--     noch kein Ort am Netz, also keine Vorschau"); return; }
        float small = part.Panels.First().Size.X;
        await Press(Settings.KeyOf(Act.Forecast)); await Frames(4);
        Check("Taste N öffnet die große Vorschau", part.Panels.Single().Size.X > small && (FindLabel("Bedarf") != null || Desk.Size.Y < 700)); // bei sehr großer Schrift bleibt nur der Graph
        Check("Die große Vorschau verdeckt weder Geld noch Leisten", !BoardProbe.Misfits(Desk).Any());
        await shot("vorschau");
        await Press(Key.Escape); await Frames(3);
        Check("Esc macht sie wieder klein", part.Panels.Single().Size.X == small && Main.OnMap);
        Settings.Bind(Act.Forecast, Key.J); await Press(Key.N); await Frames(3); bool old = part.Panels.Single().Size.X > small; await Press(Key.J); await Frames(3);
        Check("Die Taste der Vorschau lässt sich umlegen", !old && part.Panels.Single().Size.X > small);
        await Press(Key.J); Settings.Bind(Act.Forecast, Key.N); await Frames(3);
        await Click(part.Panels.Single().Position * BoardUi.Unit + new Vector2(120, 60) * BoardUi.Unit); await Frames(3);
        await Press(Key.Key1); await Frames(4);
        Check("Eine Gruppe der Bauleiste schließt sie auch", part.Panels.Single().Size.X == small);
        await Press(Key.Escape); await Frames(3);

        var kept = (land.Exam, land.ExamStart, land.ExamDark);
        foreach (var p in land.Places) if (!p.Own && p.Size < Fabrik.Sim.Place.Full) { GD.Print("--     noch nicht alle Orte fertig, keine Prüfung"); return; }
        land.Exam = ExamState.Ready; Sim.Step(); await Frames(5);
        if (!land.MarketReady)
        {
            Check("Ohne genug Kunden steht da, wie viele fehlen", FindLabelWith("Nötig sind") != null && TryButton("Prüfung starten") == null);
            await shot("pruefung-kunden");
            await Click(Mid(FindExact("Konkurrenten"))); await Frames(5);
            Check("Der Knopf führt dann zu den Konkurrenten", Main.Hud.WindowOpen && FindLabelWith("darf die Prüfung starten") != null);
            await shot("pruefung-konkurrenten");
            await Press(Key.Escape); await Frames(3);
            (land.Exam, land.ExamStart, land.ExamDark) = kept; await Frames(3);
            return;
        }
        await shot("pruefung-bereit");
        await Click(Mid(FindExact("Prüfung starten"))); await Frames(4);
        Check("Knopf startet die Prüfung", land.Exam == ExamState.Coming && FindLabelWith(land.Spec.Exam) != null && FindLabelWith($"in {BoardForecast.Span((land.ExamStart - land.Now + World.TicksPerSecond - 1) / World.TicksPerSecond)}") != null);
        await shot("pruefung-kommt");
        if (!Main.Paused) await Press(Key.Space);
        while (land.Exam == ExamState.Coming) Sim.Step();
        for (int i = 0; i < 10 * World.TicksPerSecond; i++) Sim.Step();
        await Frames(5);
        Check("Während der Prüfung steht da, wie lange es schon dunkel war", land.Exam == ExamState.Running && FindLabelWith($"dunkel {land.ExamDark} von") != null);
        Check("Die Überschrift läuft nicht in die Dunkelzeit", part.Tidy);
        await shot("pruefung-laeuft");
        land.Exam = ExamState.Failed; await Frames(5);
        Check("Nach dem Scheitern kann man es noch einmal versuchen", !FindExact("Noch einmal").Disabled);
        await shot("pruefung-gescheitert");
        await Press(Key.Space);
        (land.Exam, land.ExamStart, land.ExamDark) = kept; await Frames(5);
    }

    /// <summary>Hektisch durcheinander drücken und klicken, ohne Geld. Danach muss alles wieder aufzuräumen sein.</summary>
    async Task PlaytestHaste(Board land)
    {
        long money = Sim.Money; Sim.Money = 0; bool paused = Main.Paused; if (!paused) await Press(Key.Space);
        int stations = land.Stations.Count, lines = land.Lines.Count, n = 0;
        foreach (var p in land.Places.Concat(land.Places))
        {
            await Press(Key.Key1 + n % 5); if (n % 2 == 0) await Press(Key.Key1 + n % 3);
            if (n % 4 == 3) await Press(Settings.KeyOf(Act.Forecast));
            var at = Maps.PointOf(p.Cell);
            if (Desk.Covers(at)) at = Desk.Free.GetCenter() * BoardUi.Unit; // sonst träfe es irgendwann den Knopf zur nächsten Ebene
            for (int i = 0; i <= n % 3; i++) { Move(at); Mouse(at, MouseButton.Left, true); Mouse(at, MouseButton.Left, false); }
            if (n % 5 == 4) { Mouse(at, MouseButton.Right, true); Mouse(at, MouseButton.Right, false); }
            await Frames(1); n++;
        }
        for (int i = 0; i < 6 && (Desk.Tool != BoardTool.None || Desk.Selected != null); i++) await Press(Key.Escape);
        Check("Hektisches Klicken ohne Geld baut nichts, und Esc räumt alles auf", land.Stations.Count == stations && land.Lines.Count <= lines + 1 && Desk.Tool == BoardTool.None && Desk.Selected == null && Main.OnMap);
        for (int i = 0; i < 3; i++) if (Desk.Panels.Count() > 7) await Press(Key.Escape);
        Sim.Money = money; if (!paused) await Press(Key.Space);
        Main.FlyTo(land.Spec.Layer); await Calm();
    }

    /// <summary>Die nächste Ebene geht auf: Überspringen, zweimal Esc, und die Bedienung ist gleich da.</summary>
    async Task PlaytestOpening(Board land, Func<string, Task> shot)
    {
        var up = land.Spec.Layer + 1; var opening = Desk.Part<BoardOpening>();
        await Click(Mid(FindExact(up == Layer.Continent ? "Zum Kontinent" : "Zum Planeten"))); await Frames(4);
        Check("Der Knopf nach der Prüfung öffnet die nächste Ebene", Sim.Realm[up] != null && opening.Busy);
        ulong began = Time.GetTicksMsec(); await Until(() => Time.GetTicksMsec() - began > 1800, 5); // mitten in der Schrift
        await shot("aufgehen");
        await Press(Key.Escape); await Frames(1);
        Check("Esc überspringt die Schrift", !opening.Busy);
        await Press(Key.Escape); await Press(Key.Escape); await Frames(2);
        ulong since = Time.GetTicksMsec();
        while (Desk.Layer != up && Time.GetTicksMsec() - since < 30_000) await Frames(1);
        Check($"Noch einmal Esc führt nicht in die Fabrik zurück, und die Bedienung ist nach {(Time.GetTicksMsec() - since) / 1000.0:0.0} s da", Desk.Layer == up && Main.OnMap);
        await Until(() => !opening.Settling && !Maps.Lifting, 10); await Frames(10);
        await shot("aufgegangen");
    }

    /// <summary>Mitte auf dem Schirm, auch bei anderer Größe der Oberfläche.</summary>
    static Vector2 Mid(Control c) => c.GetGlobalTransformWithCanvas() * (c.Size / 2);

    /// <summary>Knopf mit Preis in der Tafel, gefunden an seinem Text.</summary>
    Button TryPrice(string text) => Desk.FindChildren("*", nameof(Button), true, false).OfType<Button>().First(b => b.IsVisibleInTree() && (b.Text == text || b.FindChildren("*", nameof(Label), true, false).OfType<Label>().Any(l => l.Text == text)));
}
