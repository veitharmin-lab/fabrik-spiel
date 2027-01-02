using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Alle Fenster des ganzen Spiels auf einmal: alles freigeschaltet, jede Seite, jede Größe. Sucht selbst nach abgeschnittenem und übereinander liegendem Text.
// Aufruf: --karte=3,wiese --playtest=fenster, mit Bildern --playtest=fenster,ORDNER, mit einem eigenen Stand --laden=STAND.json davor.
public partial class DevTools
{
    static readonly (int w, int h, int ui)[] Formats = [(1600, 900, 100), (1280, 720, 100), (1280, 720, 125), (1920, 1080, 125), (2560, 1440, 100), (1920, 1200, 125), (1600, 900, 80), (1366, 768, 100), (1280, 800, 100)];

    /// <param name="what">leer oder ORDNER für Bilder, dahinter mit Komma, welche Größen (Nummern aus Formats), „-“ = nur das Verhalten der Fenster</param>
    async Task PlaytestWindows(string what)
    {
        GetWindow().MousePassthrough = true;
        var asked = what.Split(','); string? to = asked[0] == "" ? null : asked[0];
        var chosen = asked.Length < 2 ? Formats : Formats.Where((_, i) => asked[1].Contains($"{i}")).ToArray();
        RenderingServer.RenderLoopEnabled = false; // gemalt wird nur für Bilder, sonst dauert es auf einem Rechner ohne Grafikkarte ewig
        async Task Picture(string name) { if (to == null) return; RenderingServer.RenderLoopEnabled = true; await Snap($"{to}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        var hud = Main.Hud;
        int flaws = 0;
        async Task Look(string name, bool picture = false)
        {
            await Frames(3);
            var found = Flaws().Distinct().ToList();
            foreach (var f in found) GD.Print($"       {name}: {f}");
            flaws += found.Count;
            if (picture || found.Count > 0) await Picture(name.Replace(' ', '-').Replace(',', '-').ToLowerInvariant());
        }
        // Solange noch etwas zu erforschen ist, zeigen die Karten im Katalog, was fehlt
        await UnlockAll(async round =>
        {
            await Press(Key.B);
            for (int g = 0; g < Catalog.Blueprints; g++)
            {
                await Frames(2); if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == Catalog.Groups[g]) is not { } group) continue; // noch nichts darin
                await Click(Mid(group)); Move(Vector2.One * 4); await Look($"gesperrt {round} katalog {g}", true);
                foreach (var s in Scrolls()) { s.ScrollVertical = 99_999; await Look($"gesperrt {round} katalog {g} unten", true); }
            }
            await Press(Key.Escape);
        });
        Check("Auch halb gesperrt ist im Katalog nichts abgeschnitten", flaws == 0);
        await Frames(5);
        if (asked.Length < 2 || asked[1].Contains('-')) { await WindowManners(125, Picture); await WindowManners(100, Picture); }
        var kinds = await OneOfEach();
        foreach (var (w, h, ui) in chosen)
        {
            GetWindow().Size = new Vector2I(w, h); Settings.SetUiScale(ui); await Frames(5);
            bool first = (w, h, ui) == chosen[0]; string size = $"{w}x{h} {ui}"; flaws = 0;
            Move(new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 4)); await Look($"{size} fabrik", true);
            await Crisis(true); await Look($"{size} fabrik ausfall", true);
            float end = hud.InfoRect.End.Y; await Frames(1);
            // „Noch frei“ und „Übriger Strom“ stehen hier noch da, bei einem echten Ausfall kämen dafür höchstens Labore und Kabelverlust
            Check($"{size} %: Die Liste oben links bleibt auch bei vielen Ausfällen über der Bauleiste ({end:0} von {hud.BarRect.Position.Y:0})", end == hud.InfoRect.End.Y && end + 8 <= hud.BarRect.Position.Y);
            await Crisis(false);
            await ClearingBesideBars(size, name => Look(name, true));
            await Press(Key.B);
            for (int g = 0; g < Catalog.Groups.Length; g++)
            {
                await Frames(2); await Click(Mid(FindExact(Catalog.Groups[g]))); Move(Vector2.One * 4); if (g > 0 && Scrolls().Any(s => s.ScrollVertical > 0)) Check($"{size} %: Die Gruppe {Catalog.Groups[g]} fängt oben an", false); await Look($"{size} katalog {g}", true);
                foreach (var s in Scrolls()) { s.ScrollVertical = 99_999; await Look($"{size} katalog {g} unten", true); }
            }
            await Press(Key.Escape);
            await Press(Key.U); await Look($"{size} upgrades", true); await Click(Mid(FindExact("Kabel"))); await Look($"{size} kabel"); await Press(Key.Escape);
            foreach (var e in kinds) { hud.ShowDetail(e); await Look($"{size} werte {e.Kind}", first && ui == 100); }
            hud.ShowDetail(null);
            foreach (var page in Enum.GetValues<Overview.Page>())
            {
                hud.OpenOverview(page); await Frames(2);
                foreach (var range in first ? new[] { "1 min", "10 min", "1 Std", "Alles" } : ["10 min"]) { await Click(Mid(FindExact(range))); await Look($"{size} übersicht {page} {range}", range == "10 min"); }
            }
            await Press(Key.Escape);
            await Press(Key.V);
            foreach (var tab in new[] { "Verträge", "Ansehen", "Konkurrenten" }) if (TryButton(T(tab)) is { } b) { await Click(Mid(b)); await Look($"{size} {tab}", true); }
            if (first && ui == 100 && Languages.Current == Language.German) Words(hud); // vergleicht ganze deutsche Sätze
            await Press(Key.Escape);
            await Press(Key.T); await Look($"{size} forschung", true);
            foreach (var l in new[] { "Region", "Land", "Kontinent", "Planet" })
            {
                if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == T(l)) is not { } b) continue;
                await Click(Mid(b)); await Look($"{size} forschung {l}", true);
                if (!first) continue;
                foreach (var node in GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().Where(n => n.IsVisibleInTree() && n.Size == new Vector2(80, 80) && !n.Disabled).ToList()) { node.EmitSignal(BaseButton.SignalName.Pressed); await Look($"{size} forschung {l} {FindLabelsAt(node)}"); }
            }
            await Press(Key.Escape);
            hud.OpenRegions(); await Look($"{size} regionen", true); await Press(Key.Escape);
            hud.OpenMenu(); await Look($"{size} einstellungen", true); await Press(Key.Escape);
            Check($"{size} %: nichts ist abgeschnitten, nichts liegt aufeinander", flaws == 0);
        }
        Settings.SetUiScale(100); GetWindow().Size = new Vector2I(1600, 900); RenderingServer.RenderLoopEnabled = true; await Frames(5);
    }

    /// <summary>Nie zwei Fenster zugleich, Esc schließt eins nach dem anderen, und durch ein Fenster geht kein Klick und kein Mausrad.</summary>
    async Task WindowManners(int ui, Func<string, Task> picture)
    {
        GetWindow().Size = new Vector2I(1600, 900); Settings.SetUiScale(ui); await Frames(5);
        var hud = Main.Hud; var plant = Sim.Plants[0];
        Task Now(Action a) { a(); return Frames(1); }
        // Was sich mit einer Taste öffnen lässt, geht immer. Der Rest nur, solange kein großes Fenster davorliegt
        (string name, bool key, Func<Task> open)[] ways =
        [
            ("Baukatalog", true, () => Press(Key.B)), ("Upgrades", true, () => Press(Key.U)), ("Verträge", true, () => Press(Key.V)), ("Forschung", true, () => Press(Key.T)),
            ("Übersicht", false, () => Now(() => hud.OpenOverview(Overview.Page.Money))), ("Regionen", false, () => Now(() => hud.OpenRegions())), ("Werte", false, () => Now(() => hud.ShowDetail(plant))),
            ("Anzeigen", false, () => Now(hud.ToggleViews)), ("Lexikon", true, () => Press(Key.L)),
        ];
        var unknown = hud.WindowNames.Except(ways.Select(w => w.name)).Except(["Einstellungen"]).ToList();
        Check($"{ui} %: Jedes angemeldete Fenster wird hier geprüft{string.Concat(unknown.Select(n => $", {n} fehlt"))}", unknown.Count == 0);
        async Task CloseAll() { for (int i = 0; i < 9 && hud.OpenWindows.Any(); i++) await Press(Key.Escape); await Frames(2); }
        await CloseAll();
        if (Main.Tool != Tool.None) Main.Select(Tool.None);
        foreach (var a in ways)
        {
            await a.open(); await Frames(2);
            Check($"{ui} %: {a.name} geht auf", hud.OpenWindows.SequenceEqual([a.name]));
            foreach (var b in ways)
            {
                if (a == b || !b.key && hud.WindowOpen) continue;
                await b.open(); await Frames(2);
                var both = hud.OpenWindows.ToList();
                if (both.Count != 1 || both[0] != b.name) Check($"{ui} %: Erst {a.name}, dann {b.name}: offen ist {(both.Count == 0 ? "nichts" : string.Join(" und ", both))}", false);
                await CloseAll(); await a.open(); await Frames(2);
            }
            await Press(Key.Escape); await Frames(2);
            Check($"{ui} %: Esc schließt {a.name} und sonst nichts", !hud.OpenWindows.Any() && !hud.MenuOpen);
            await CloseAll();
        }
        await Press(Key.Escape); await Frames(2);
        Check($"{ui} %: Ist nichts mehr offen, öffnet Esc die Einstellungen", hud.OpenWindows.SequenceEqual(["Einstellungen"]));
        await Press(Key.B); await Press(Key.V); await Frames(2);
        Check($"{ui} %: Über den Einstellungen geht nichts anderes auf", hud.OpenWindows.SequenceEqual(["Einstellungen"]));
        await Press(Key.Escape); await Frames(2);

        // Auf jede Stelle eines Fensters klicken und drehen, an der kein Knopf liegt. Dahinter darf sich nichts rühren
        async Task Holds(string name, Func<string> behind)
        {
            await Frames(3);
            string was = behind(); int through = 0, spots = 0;
            foreach (var r in hud.OpenRects.ToList())
                for (int i = 0; i < 16; i++)
                {
                    var at = (r.Position + r.Size * new Vector2((i % 4 + 0.5f) / 4, i / 4 is 0 ? 0.03f : i / 4 is 3 ? 0.97f : (i / 4 + 0.5f) / 4)) * Settings.UiScale / 100f;
                    Move(at); await Frames(1);
                    if (GetViewport().GuiGetHoveredControl() is BaseButton or LineEdit or Godot.Range) continue;
                    spots++;
                    foreach (var button in new[] { MouseButton.WheelUp, MouseButton.WheelDown, MouseButton.WheelDown, MouseButton.Left, MouseButton.Right }) { Mouse(at, button, true); Mouse(at, button, false); }
                    await Frames(1);
                    if (behind() != was) { through++; GD.Print($"       {name}: bei {at} ging es durch, {GetViewport().GuiGetHoveredControl()}: {was} wurde {behind()}"); was = behind(); }
                }
            await Frames(5);
            Check($"{ui} %: {name} hält Klicks und Mausrad auf ({spots} Stellen)", spots > 0 && through == 0 && behind() == was);
        }
        foreach (var a in ways.Append(("Einstellungen", false, () => Now(hud.OpenMenu))))
        {
            await CloseAll(); if (Main.Tool != Tool.Belt) Main.Select(Tool.Belt); // damit ein Klick auch etwas täte
            await a.open();
            await Holds(a.Item1, () => $"{Sim.Belts.Count + Sim.Orders.Count} Bänder, {Main.Tool}, Zoom {Main.CameraZoom}, offen {string.Join(",", hud.OpenWindows)}");
        }
        await CloseAll(); if (Main.Tool != Tool.None) Main.Select(Tool.None);

        // Der Hinweis oben links führt zum Umspannwerk, auch wenn es im vollen Katalog weit unten steht
        if (Sim.Station == null)
        {
            await Click(Mid(FindLabel("Jetzt fehlt noch die Fernleitung hinaus")!)); await Frames(12);
            bool Seen(string card) => CardOf(card) is { } c && c.GetParent().GetParent<Control>().GetGlobalRect().Encloses(c.GetGlobalRect().Grow(-2));
            Check($"{ui} %: Klick auf „Jetzt fehlt noch die Fernleitung hinaus“ zeigt das Umspannwerk", Seen("Umspannwerk") && (Seen("Fernmast") || ui > 100));
            if (!Seen("Umspannwerk")) GD.Print($"       offen {string.Join(",", hud.OpenWindows)}, Karte {CardOf("Umspannwerk")?.GetGlobalRect()}, Ausschnitt {CardOf("Umspannwerk")?.GetParent().GetParent<Control>().GetGlobalRect()}");
            await picture($"katalog-{ui}-fernleitung");
            await CloseAll();
        }

        // Eine unsichtbare Leiste nimmt keinen Klick
        hud.OpenOverview(Overview.Page.Money); await Frames(3);
        var slot = Main.SlotRect(0).GetCenter() * Settings.UiScale / 100f;
        if (!hud.BarShown) { await Click(slot); await Frames(2); Check($"{ui} %: Was unter der Übersicht verschwindet, lässt sich auch nicht anklicken", Main.Tool == Tool.None); }
        await CloseAll();

        // Auf der Landkarte dasselbe
        await Press(Key.U); await Frames(2);
        Main.FlyTo(Layer.Country); await Speed(); await Frames(5);
        Check($"{ui} %: Hinaus mit offenen Upgrades: Auf der Karte sind sie zu, die Knöpfe oben rechts sind da", Main.OnMap && !hud.OpenWindows.Any() && hud.CornerShown);
        int set = hud.BarSet, view = Readouts.View; await Press(Settings.KeyOf(Act.NextBar)); await Press(Settings.KeyOf(Act.NextView)); await Frames(2);
        Check($"{ui} %: Auf der Karte schalten die Tasten der Fabrikleisten nichts um", hud.BarSet == set && Readouts.View == view && Main.OnMap);
        foreach (var a in ways.Take(6).Skip(2).Append(("Einstellungen", false, () => Now(hud.OpenMenu))))
        {
            await a.open(); await Frames(2);
            Check($"{ui} %: Karte, {a.Item1} geht auf, und dahinter ragt nichts hervor", hud.OpenWindows.SequenceEqual([a.Item1]) && (hud.MenuOpen || !Desk.IsVisibleInTree() && (!hud.CornerShown || !hud.OpenRects.Any(r => r.Intersects(hud.CornerRect)))));
            await picture($"karte-{ui}-{a.Item1.ToLowerInvariant()}");
            await Holds($"Karte, {a.Item1}", () => $"Bildbreite {Maps.Camera.Km:0} km, gewählt {Desk.Selected}, in der Hand {Desk.Tool}, offen {string.Join(",", hud.OpenWindows)}");
            await Press(Key.Escape); await Frames(2);
            Check($"{ui} %: Karte, Esc schließt {a.Item1} und sonst nichts", !hud.OpenWindows.Any() && Main.OnMap);
        }
        // Die Leisten der Karte selbst
        Check($"{ui} %: Karte, danach sind die Leisten wieder da", Desk.IsVisibleInTree());
        Desk.Select(Desk.Board.Places[1]); await Speed(); await Frames(5); await picture($"karte-{ui}-tafel");
        double wide = Maps.Camera.Km; int moved = 0; var boxes = Desk.Panels.ToList();
        foreach (var r in boxes)
        {
            Move(r.GetCenter() * BoardUi.Unit); await Frames(1);
            foreach (var button in new[] { MouseButton.WheelUp, MouseButton.WheelUp, MouseButton.WheelDown }) { Mouse(r.GetCenter() * BoardUi.Unit, button, true); Mouse(r.GetCenter() * BoardUi.Unit, button, false); }
            await Frames(8);
            if (Maps.Camera.Km != wide) { moved++; GD.Print($"       über {r} zoomt die Karte"); await Speed(); wide = Maps.Camera.Km; }
        }
        Check($"{ui} %: Karte, alle {boxes.Count} Kästen halten das Mausrad auf", boxes.Count > 3 && moved == 0);
        Desk.Select(null);
        // Während einer Prüfung steht neben dem Satz über den Tag am meisten
        foreach (var b in Sim.Realm.Boards.ToList())
        {
            Main.FlyTo(b.Spec.Layer); await Speed(); await Frames(5);
            var was = (b.Exam, b.ExamStart, b.ExamDark);
            (b.Exam, b.ExamStart, b.ExamDark) = (ExamState.Running, b.Now, 12);
            await Press(Settings.KeyOf(Act.Forecast)); await Frames(4); await picture($"karte-{ui}-vorschau-{b.Spec.Layer}");
            var bad = BoardProbe.Misfits(Desk).ToList(); foreach (var m in bad) GD.Print($"       {m}");
            Check($"{ui} %: {b.Spec.Exam}, in der Vorschau ist nichts abgeschnitten ({Desk.Panels.Max(r => r.Size.X):0} breit)", bad.Count == 0 && Desk.Panels.Any(r => r.Size.X > 700));
            await Press(Key.Escape); (b.Exam, b.ExamStart, b.ExamDark) = was; await Frames(2);
        }
        Desk.Part<BoardOpening>().Skip(); Desk.Part<BoardOpening>().LetGo(); // auf dem Planeten hält das Spiel die Prüfung jetzt für geschafft
        Main.FlyTo((Layer?)null); await Speed();
        Check("Keine Taste ist doppelt belegt, und jede steht in den Einstellungen", Settings.Defaults.Select(d => d.key).Distinct().Count() == Settings.Defaults.Length && Enum.GetValues<Act>().All(a => Settings.Defaults.Any(d => d.act == a)));
    }

    /// <summary>Kleine Zeilen, die von dem abhängen, was davor dort stand oder was sonst noch im Netz hängt. Das Vertragsfenster ist offen.</summary>
    void Words(Hud hud)
    {
        var window = GetTree().Root.FindChildren("*", "", true, false).OfType<ContractsWindow>().First(); var town = Sim.Cities[^1]; var was = (town.Contract, town.Offer);
        (town.Contract, town.Offer) = (new Contract { Kw = 40_000, Price = 400, ShortTicks = ContractRules.GraceTicks + 1 }, null); window.Pick(town);
        var line = window.FindChildren("*", "Label", true, false).OfType<Label>().First(l => l.IsVisibleInTree() && l.Text.EndsWith("Fällt gerade aus")); var warn = line.GetThemeColor("font_color");
        (town.Contract, town.Offer) = (null, new Offer(40_000, 400, 41_000, true)); window.Pick(town);
        Check($"Ein neues Angebot steht nicht in der Warnfarbe vom letzten Ausfall ({line.Text})", line.IsVisibleInTree() && !line.Text.EndsWith("Fällt gerade aus") && line.GetThemeColor("font_color") != warn);
        (town.Contract, town.Offer) = was; window.Pick(town);
        var fed = Sim.Cities.First(c => c.Connected); string Says(Offer o) => ContractsWindow.Sheet.Verdict(Sim, fed, o); int MW = 1_000; bool wind = fed.OnWind; // Bedarf 40 MW, frei, davon auf Dauer
        Check($"Ein Vertrag, nach dem die Speicher leer blieben, ist zu groß, statt dass etwas fehlt ({Says(new(39 * MW, 400, 40 * MW, false, true, 45 * MW, 33 * MW, 0, 7 * MW))})", !Sim.HasSun(fed) && Says(new(39 * MW, 400, 40 * MW, false, true, 45 * MW, 33 * MW, 0, 7 * MW)) == $"Der Vertrag ist um {Units.Power(7 * MW)} zu groß, die Speicher würden danach nie wieder voll");
        string both = Says(new(39 * MW, 400, 40 * MW, false, true, 30 * MW, 25 * MW)), coal = Says(new(39 * MW, 400, 40 * MW, false, true, 45 * MW, 25 * MW)), power = Says(new(39 * MW, 400, 40 * MW, false, true, 30 * MW, 30 * MW));
        Check($"Das Vertragsfenster nennt den größeren Mangel, mit {(wind ? "Wind" : "Kohle")} ({both}, {coal}, {power})", both.StartsWith($"Auf Dauer fehlen {Units.Power(15 * MW)}") && coal.StartsWith($"Auf Dauer fehlen {Units.Power(15 * MW)}") && power == $"{(wind ? "Auf Dauer fehlen" : "Es fehlen")} {Units.Power(10 * MW)}" && (wind || both.EndsWith("Kraftwerke und Kohle reichen dafür nicht") && coal.EndsWith("die Minen bringen zu wenig Kohle")));
        var kept = new SandStore(0, 0); kept.Stored = kept.Capacity * 4 / 10; kept.Keep = kept.Capacity / 2; kept.Refresh(); var cell = new Battery(0, 0); cell.Stored = cell.Capacity * 4 / 10; cell.Keep = cell.Capacity / 2; cell.Refresh();
        Check($"Ein Speicher unter seiner Reserve sagt, dass der Rest den Verträgen gehört ({hud.BatteryDoes(cell)})", kept.Keeps && hud.SandDoes(kept) == "hebt den Rest für Verträge auf" && hud.BatteryDoes(cell) == hud.SandDoes(kept));
        string half = Hud.KeepsFor(kept); kept.Keep /= 2; string rest = Hud.KeepsFor(kept); kept.Stored = 0; kept.Refresh(); cell.Stored = 0; cell.Refresh();
        Check($"Ist es die untere Hälfte, steht das dort, sonst der Rest, bis wieder Strom kommt ({half} {rest})", half.StartsWith("Die untere Hälfte ist für Verträge") && rest.Contains("bis wieder genug Sonne oder Wind kommt"));
        Check($"Ein ganz leerer Speicher hebt nichts mehr auf, er ist leer ({hud.BatteryDoes(cell)})", kept.Keeps && hud.SandDoes(kept).StartsWith("leer") && hud.BatteryDoes(cell).StartsWith("leer"));
        Check($"Auch abends steht an der dunklen Stadt, dass die Speicher für Verträge zurückhalten ({Hud.Lacks(5_000, true, true)})", new[] { true, false }.All(e => Hud.Lacks(5_000, e, true).EndsWith("es fehlen 5 MW. Die Speicher heben ihren Rest für Verträge auf.", StringComparison.OrdinalIgnoreCase) && Hud.Lacks(5_000, e, false).EndsWith("es fehlen 5 MW.", StringComparison.OrdinalIgnoreCase)));
        Check("Ein leerer Sandspeicher wartet auf das, was ihn füllt", Sim.Turbines.Count > 0 && hud.SandDoes(new SandStore(0, 0)) == "leer, wartet auf Wind" && hud.SandDoes(new SandStore(0, 0) { Pot = 1 }) == "leer, wartet auf Sonne" && hud.SandDoes(new SandStore(0, 0) { Late = true }) == "leer, wartet auf Sonne");
    }

    /// <summary>So viel wie möglich zugleich oben links: Überall fällt der Vertrag aus, es ist noch viel zu bauen und abzureißen, und das Spiel steht.</summary>
    async Task Crisis(bool on)
    {
        if (on != Main.Paused) await Press(Key.Space); // bei Pause rechnet nichts, dann bleibt es so stehen
        foreach (var c in Sim.Cities) c.Contract = on ? new Contract { Kw = 40_000, Price = 400, ShortTicks = ContractRules.GraceTicks + 1 } : null;
        if (on)
        {
            Enumerable.Range(20, 30).Any(d => Sim.TryPlan(EntityKind.Belt, Sim.StartX + d, Sim.StartY, Dir.East) && Sim.Orders.Count > 0);
            foreach (var p in Sim.Plants) if (Sim.TryPlanRemove(p.X, p.Y) && Sim.Orders.Any(o => o.Type == OrderType.Remove)) break;
        }
        else foreach (var o in Sim.Orders.ToList()) Sim.CancelOrder(o.X, o.Y);
        await Frames(4);
    }

    string FindLabelsAt(Button node) => node.GetParent().GetChildren().OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "").OrderBy(l => l.GetGlobalRect().GetCenter().DistanceTo(node.GetGlobalRect().GetCenter())).FirstOrDefault()?.Text.Replace('\n', ' ') ?? "";
    IEnumerable<ScrollContainer> Scrolls() => GetTree().Root.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(s => s.IsVisibleInTree() && s.GetVScrollBar() is { Visible: true } bar && bar.MaxValue > bar.Page + 1).ToList();

    /// <summary>Alles, was es im Spiel gibt, zugleich frei: jedes Gebäude, jede Stufe außer der letzten je Richtung, alle drei Ebenen.</summary>
    /// <param name="look">wird vor jeder Runde Forschung gerufen</param>
    async Task UnlockAll(Func<int, Task> look)
    {
        Sim.Money = 1_840_000_000; Sim.SecondStageSeen = Sim.BlueprintsFree = true; Sim.CoalMined = Math.Max(Sim.CoalMined, MillRules.CoalToUnlock);
        if (Sim.Plants.Count == 0) { BuildRegionGame(6); Sim.Money = 1_840_000_000; }
        // Öl in die Nähe, für Pumpe und Einpresssonde
        var (oilX, oilY) = (from y in Enumerable.Range(Sim.StartY - 50, 100) from x in Enumerable.Range(Sim.StartX - 50, 100) where Enumerable.Range(0, 4).All(i => Sim.Fits(EntityKind.Plant2, x + i % 2 * 4, y + i / 2 * 4)) select (x, y)).First();
        Sim.PutOre(ItemType.Oil, oilX, oilY, 8);
        for (int round = 0; ResearchTree.All.Where(t => t.Ready && !Sim.Knows(t.Tech)).ToList() is { Count: > 0 } left; round++)
        {
            await Frames(3); await look(round);
            var next = left.Where(t => Sim.StateOf(t.Tech) == TechState.Open).ToList();
            foreach (var t in next.Count > 0 ? next : left) Sim.Learn(t.Tech);
        }
        foreach (var k in Enum.GetValues<EntityKind>()) if (World.NeedsPiece(k)) Sim.GivePieces(k, 40);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) Sim.CountBuilt(EntityKind.Turbine);
        Sim.Used[(int)ItemType.Oil] = Math.Max(Sim.OilBurned, OilRules.BurnedToUnlock);
        foreach (var c in Sim.Cities) c.SetSteps(c.MaxSteps);
        for (int n = 1; n <= 3; n++) { OpenLayers(n); await Frames(3); Desk.Part<BoardOpening>().Skip(); Desk.Part<BoardOpening>().LetGo(); }
        for (int i = 0; i < 100; i++) Sim.Step();
        await MapsReady(); Maps.SkipLift();
        Main.FlyTo((Layer?)null); await Speed();
    }

    /// <summary>Von jeder Art eines, irgendwo auf der Karte, für die Fenster mit den Werten.</summary>
    async Task<List<Entity>> OneOfEach()
    {
        var all = new List<Entity>();
        foreach (var k in Enum.GetValues<EntityKind>())
        {
            Entity? e = k == EntityKind.City ? Sim.City : null;
            for (int y = Sim.StartY - 60; y < Sim.StartY + 60 && e == null; y++)
                for (int x = Sim.StartX - 60; x < Sim.StartX + 60 && e == null; x++)
                {
                    if (Sim.InBounds(x, y) && Sim.At(x, y) is { } there && there.Kind == k) e = there;
                    else if (Sim.Fits(k, x, y) && Sim.TryPlace(k, x, y, Dir.East)) e = k == EntityKind.Cable ? Sim.CableAt(x, y) : k == EntityKind.Pipe ? Sim.PipeAt(x, y) : Sim.At(x, y);
                }
            if (e == null) GD.Print($"--     kein Platz für {k}"); else if (e is not Belt) all.Add(e);
        }
        Check($"Jedes Gebäude ist frei ({all.Count})", Catalog.Items.All(i => Sim.StateOf(i.Kind) == BuildState.Free));
        for (int i = 0; i < 60; i++) Sim.Step();
        await Frames(3);
        return all.Where(e => Sim.Cities.Contains(e) || (e is Cable ? Sim.CableAt(e.X, e.Y) : e is Pipe ? Sim.PipeAt(e.X, e.Y) : Sim.At(e.X, e.Y)) == e).ToList();
    }

    /// <summary>
    /// Sucht in allem, was gerade zu sehen ist: Text, der nicht in sein Feld passt, aus dem Bild oder aus seinem Kasten ragt, Knöpfe und Texte, die
    /// aufeinander liegen, und Kästen, die einander halb verdecken. Was sich hineinrollen lässt, zählt nicht.
    /// </summary>
    List<string> Flaws()
    {
        var found = new List<string>();
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        float unit = Settings.UiScale / 100f;
        var things = new List<(Control what, Rect2 at, string name)>();
        void Walk(Node n, Rect2 seen, Rect2? box, bool rolls)
        {
            if (n is TipCard or CanvasItem { Visible: false } or CanvasItem { Modulate.A: < 0.05f } or CanvasLayer { Visible: false }) return;
            if (n is Control c)
            {
                var at = c.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, c.Size);
                string text = n is Label l ? l.Text : n is Button b ? b.Text : "";
                if (c is PanelContainer or Button { Text: "" }) box = at; // auch eine Karte im Katalog ist ein Knopf
                if (c is Label label && text != "")
                {
                    var ink = Ink(label);
                    if (label.AutowrapMode == TextServer.AutowrapMode.Off && label.ClipText && label.GetThemeFont("font").GetMultilineStringSize(text, HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X > label.Size.X + 1) found.Add($"„{text}“ ist abgekürzt");
                    else if (label.GetVisibleLineCount() < label.GetLineCount()) found.Add($"„{text}“ zeigt nur {label.GetVisibleLineCount()} von {label.GetLineCount()} Zeilen");
                    if (!rolls && !seen.Grow(1).Encloses(ink)) found.Add($"„{text}“ ist abgeschnitten, {ink} in {seen}");
                    else if (!rolls && box is { } frame && !frame.Encloses(ink)) found.Add($"„{text}“ ragt aus dem Kasten, {ink} in {frame}");
                    var shown = ink.Intersection(seen);
                    if (shown.HasArea()) things.Add((c, shown, $"„{text}“"));
                }
                if (c is Button button)
                {
                    float wide = text == "" ? -99 : button.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, button.GetThemeFontSize("font_size")).X;
                    float room = button.Size.X - button.GetThemeStylebox("normal").GetMinimumSize().X - (button.Icon != null ? button.Icon.GetWidth() + button.GetThemeConstant("h_separation") : 0);
                    if (!text.Contains('\n') && wide > room + 1) found.Add($"Knopf „{text}“ ist zu schmal, {wide:0} in {room:0}");
                    if (!rolls && !seen.Grow(1).Encloses(at)) found.Add($"Knopf „{text}“ ist abgeschnitten, {at} in {seen}");
                    var shown = at.Intersection(seen);
                    if (shown.HasArea()) things.Add((c, shown, $"Knopf „{text}“"));
                }
                if (c.ClipContents || c is ScrollContainer) { seen = seen.Intersection(at); rolls |= c is ScrollContainer; }
            }
            foreach (var child in n.GetChildren()) Walk(child, seen, box, rolls);
        }
        Rect2 Ink(Label l)
        {
            Rect2? all = null; string text = l.Text;
            for (int i = 0; i < text.Length; i++) if (!char.IsWhiteSpace(text[i]) && l.GetCharacterBounds(i) is { Size.X: > 0 } r) all = all?.Merge(r) ?? r;
            return l.GetGlobalTransformWithCanvas() * (all ?? default);
        }
        Walk(Main.Hud, screen, null, false);
        // Die Fenster ganz oben: Liegt eines über einem anderen, zählt nur das obere
        var tops = Main.Hud.GetChild(0).GetChildren().OfType<Control>().Where(c => c is not TipCard && c.IsVisibleInTree() && c.Modulate.A > 0.05f).ToList(); // der Text an der Maus darf überall liegen
        Control TopOf(Control c) { Node n = c; while (n.GetParent() != Main.Hud.GetChild(0)) n = n.GetParent(); return (Control)n; }
        bool Covered(Control what, Rect2 at) => tops.Skip(tops.IndexOf(TopOf(what)) + 1).Any(t => t is ColorRect or ContractsWindow or ResearchWindow or RegionsWindow);
        things.RemoveAll(t => Covered(t.what, t.at));
        for (int i = 0; i < things.Count; i++)
            for (int k = 0; k < i; k++)
            {
                var (a, b) = (things[i], things[k]);
                var both = a.at.Intersection(b.at);
                if (both.Size.X <= 2 * unit || both.Size.Y <= 4 * unit || a.what.IsAncestorOf(b.what) || b.what.IsAncestorOf(a.what)) continue;
                found.Add($"{a.name} liegt auf {b.name}, {both}");
            }
        var boxes = tops.OfType<PanelContainer>().ToList();
        for (int i = 0; i < boxes.Count; i++) for (int k = 0; k < i; k++) if (boxes[i].GetRect().Intersection(boxes[k].GetRect()) is { Size: { X: > 2, Y: > 2 } } both) found.Add($"Zwei Kästen liegen übereinander, {both}");
        return found;
    }
}
