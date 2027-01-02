using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Abreißen mit der Maus: einzelne Teile, ein ganzer Bereich mit Übersicht und Antwort, und die reine Luft um den Kurort. Auf der kleinen Wiese,
// mit --laden=tests/spielstaende/labor/windpark.json in einer echten Fabrik mit Kurort.
public partial class DevTools
{
    async Task PlaytestDemolish(string? to)
    {
        GetWindow().Size = new Vector2I(1600, 900); GetWindow().MousePassthrough = true; await Frames(3);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        void Stand(double x, double y) { (Sim.Player.X, Sim.Player.Y) = (x, y); (Sim.Player.PrevX, Sim.Player.PrevY) = (x, y); }
        async Task Pull((int x, int y) from, (int x, int y) until, bool let = true)
        {
            Move(Screen(from.x, from.y)); await Frames(2); Mouse(Screen(from.x, from.y), MouseButton.Left, true); await Frames(2);
            Move(Screen((from.x + until.x) / 2, (from.y + until.y) / 2)); await Frames(2); Move(Screen(until.x, until.y)); await Frames(3);
            if (let) { Mouse(Screen(until.x, until.y), MouseButton.Left, false); await Frames(2); }
        }
        Task Known() => Until(() => Main.Hud.ClearingKnown, 15);
        if (Sim.Cities.Count > 1) { await PlaytestAir(Picture, Stand, Pull, Known); return; }

        // Eine kleine laufende Fabrik: sechs Minen, ein Band, ein Kraftwerk, ein Kabel zur Stadt
        Main.Saving = false; Sim.Money = 50_000; Main.View.TimeOfDay = 0.3f;
        Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        for (int x = 10; x < 20; x++) Sim.TryPlace(EntityKind.Belt, x, 20, Dir.East);
        Sim.TryPlace(EntityKind.Plant, 20, 19, Dir.East);
        foreach (int x in new[] { 10, 13, 16 }) { Sim.PutCoal(x, 18, 2); Sim.PutCoal(x, 21, 2); Sim.TryPlace(EntityKind.Miner, x, 18, Dir.South); Sim.TryPlace(EntityKind.Miner, x, 21, Dir.North); }
        Sim.TryPlace(EntityKind.Pole, 15, 18, Dir.East); Sim.TryPlace(EntityKind.Pole, 20, 17, Dir.East);
        for (int x = 23; x < Sim.City.X; x++) Sim.TryPlace(EntityKind.Cable, x, 20, Dir.East);
        for (int y = Math.Min(20, Sim.City.Y + 3); y <= Math.Max(20, Sim.City.Y + 3); y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.East);
        foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity;
        for (int i = 0; i < 1200; i++) Sim.Step();
        Stand(18.5, 23.5); Main.JumpTo(0.85f); await Frames(12);
        Check("Die Fabrik versorgt die Stadt", Sim.City.SuppliedKw > 0);

        // Ein Klick nimmt ein Teil, auch mit zittriger Hand
        Main.Select(Tool.Demolish); await Frames(2);
        int belts = Sim.Belts.Count; long money = Sim.Money;
        Move(Screen(19, 20)); await Frames(3); Check($"An der Maus steht, was es zurückgibt ({Main.TipText.Trim()})", Main.TipText.Contains($"+{Sim.RefundOf(EntityKind.Belt)} $"));
        await Click(Screen(19, 20)); await Frames(3);
        Check("Ein Klick nimmt ein Band, ohne zu fragen", Sim.Belts.Count == belts - 1 && Sim.Money > money && !Main.Hud.ClearingShown);
        Sim.TryPlace(EntityKind.Belt, 19, 20, Dir.East); await Frames(2);

        // Ziehen markiert nur
        Main.Do(Act.Pause); await Frames(2); // angehalten, damit sich die Zahlen zwischen Anzeige und Abriss nicht ändern. Abreißen geht trotzdem
        belts = Sim.Belts.Count; money = Sim.Money; int miners = Sim.Miners.Count;
        await Pull((15, 17), (23, 22), let: false);
        Check("Beim Ziehen steht an der Maus, wie viel es ist", Main.Clearing is { Count: > 8 } && Main.TipText.Contains("Teile") && !Main.Hud.ClearingShown); await Picture("ziehen");
        Mouse(Screen(23, 22), MouseButton.Left, false); await Frames(3);
        Check("Losgelassen fragt es erst, und noch ist nichts weg", Main.Hud.ClearingShown && Sim.Belts.Count == belts && Sim.Plants.Count == 1 && Sim.Orders.Count == 0);
        await Known(); await Picture("frage"); GD.Print(Main.Hud.ClearingText);
        string text = Main.Hud.ClearingText; var area = Main.Clearing!;
        Check("Die Übersicht nennt Geld, Teile, was verloren geht und was ausfällt", text.Contains($"+{area.Money:N0} $") && text.Contains("1\u00a0Kraftwerk") && text.Contains("Kohle gehen verloren") && text.Contains("es fehlen"));
        bool clear = true; // ganz im Bild, und das Kraftwerk, um das es geht, bleibt zu sehen
        foreach (int ui in new[] { 150, 100 })
        {
            Settings.SetUiScale(ui); await Frames(6); var room = Main.Hud.ClearingRect; float unit = ui / 100f;
            clear &= new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size / unit).Encloses(room) && !room.HasPoint(Screen(19, 20) / unit);
            if (ui > 100) { Main.View.TimeOfDay = 0.9f; await Frames(4); await Picture("frage-gross-nacht"); Main.View.TimeOfDay = 0.3f; }
        }
        Check("Sie steht ganz im Bild und nicht auf dem Bereich, auch bei größerer Anzeige", clear);

        // Katalog, Menü und Werte daneben: Die Übersicht macht Platz oder liegt obenauf, die Auswahl bleibt
        Main.Hud.ToggleCatalog(); await Frames(4); bool gone = !Main.Hud.ClearingShown && Main.ClearingAsks; Main.Hud.ToggleCatalog(); await Frames(4); bool again = Main.Hud.ClearingShown;
        Main.Hud.OpenMenu(); await Frames(4); gone &= !Main.Hud.ClearingShown && Main.ClearingAsks; await Press(Key.Escape); await Frames(4);
        Check("Unter Katalog und Menü ruht die Frage, danach steht sie wieder da", gone && again && Main.Hud.ClearingShown && !Main.Hud.MenuOpen && Main.Clearing?.Count == area.Count);
        Main.Hud.ShowDetail(Sim.Plants[0]); await Frames(4); await Known(); await Picture("frage-werte"); await Click(FindExact("Abbrechen").GetGlobalRect().GetCenter()); await Frames(3);
        Check("Auch neben den Werten eines Kraftwerks kommt man an die Knöpfe", Main.Detail != null && !Main.Hud.ClearingShown && !Main.ClearingAsks && Sim.Plants.Count == 1); Main.Hud.ShowDetail(null);

        // Was inzwischen dazukommt, macht die Antwort von eben ungültig
        await Pull((15, 17), (23, 22)); await Known(); bool ready = Main.Hud.ClearingReady; int had = Main.Clearing!.Count;
        Sim.TryPlace(EntityKind.Pole, 22, 17, Dir.East); await Frames(3); bool stale = !Main.Hud.ClearingReady; await Known();
        Check("Kommt etwas dazu, ist die Antwort erst wieder möglich, wenn die Folgen neu feststehen", ready && stale && Main.Hud.ClearingReady && Main.Clearing!.Count == had + 1);
        await Press(Key.Escape); Sim.Remove(22, 17); await Frames(2); money = Sim.Money; belts = Sim.Belts.Count;

        await PlaytestClearingCatchesUp(Stand); await PlaytestClearingPlaces(Picture); ClearingWords();
        money = Sim.Money; belts = Sim.Belts.Count; Main.JumpTo(0.85f); await Frames(12);

        // Wer auf leeren Boden drückt und dann ein Gebäude unter die Maus bekommt, reißt es nicht ab
        Move(Screen(21, 23)); await Frames(2); Mouse(Screen(21, 23), MouseButton.Left, true); await Frames(2); var still = Main.MouseScreen; double wasY = Sim.Player.Y;
        Stand(Sim.Player.X, wasY - 1); await Frames(20); Mouse(still, MouseButton.Left, false); await Frames(3);
        Check("Auf leeren Boden gedrückt und weitergelaufen: nichts weg", Sim.Plants.Count == 1 && Sim.Miners.Count == miners && Sim.Belts.Count == belts && Sim.Orders.Count == 0);
        Main.DropClearing(); Stand(18.5, wasY); await Frames(20);

        // Fünf Wege, es zu lassen
        foreach (string way in new[] { "Esc", "Rechtsklick", "Abbrechen", "Klick daneben", "Werkzeug wechseln" })
        {
            if (Main.Tool != Tool.Demolish) Main.Select(Tool.Demolish);
            await Pull((15, 17), (23, 22)); await Frames(2); bool asked = Main.Hud.ClearingShown;
            switch (way)
            {
                case "Esc": await Press(Key.Escape); break;
                case "Rechtsklick": await Click(Screen(25, 24), MouseButton.Right); break;
                case "Abbrechen": await Click(FindExact("Abbrechen").GetGlobalRect().GetCenter()); break;
                case "Klick daneben": await Click(Screen(13, 20)); break;
                default: await Press(Key.Q); break;
            }
            await Frames(3);
            Check($"{way}: nichts abgerissen, keine Frage mehr", asked && !Main.Hud.ClearingShown && Main.Clearing == null && Sim.Belts.Count == belts && Sim.Miners.Count == miners && Sim.Plants.Count == 1 && Sim.Orders.Count == 0 && Sim.Money == money);
            if (way is "Esc" or "Rechtsklick") Check($"{way}: das Werkzeug bleibt in der Hand", Main.Tool == Tool.Demolish && !Main.Hud.MenuOpen);
        }
        Main.Select(Tool.Demolish); await Pull((26, 24), (30, 27)); Check("Wo nichts steht, fragt es auch nicht", !Main.Hud.ClearingShown && Main.View.LastPopup == "hier steht nichts");

        // Und die Antwort ja: genau das Angezeigte
        await Pull((23, 22), (15, 17)); await Known(); area = Main.Clearing!; int planned = area.Count; money = Sim.Money;
        await Click(Main.Hud.ClearingYes.GetGlobalRect().GetCenter()); await Frames(3);
        long now = Sim.Money - money, later = 0; int waits = Sim.Orders.Count;
        Check("Bestätigt: in Reichweite ist es weg, der Rest vorgemerkt", !Main.Hud.ClearingShown && Main.Tool == Tool.Demolish && Sim.Plants.Count == 0 && waits < planned && Sim.Orders.All(o => o.Type == OrderType.Remove)); await Picture("bestaetigt");
        if (waits > 0) { Move(Screen(Sim.Orders[0].X, Sim.Orders[0].Y)); await Frames(3); Check("Am Vorgemerkten steht, dass ein Klick den Abriss zurücknimmt", Main.TipText.Contains("Abriss zurücknehmen")); }
        Main.Do(Act.Pause); Stand(19.2, 20.5); await Until(() => Sim.Orders.Count == 0, 5); later = Sim.Money - money;
        Check($"Am Ende ist genau das Angezeigte gekommen ({area.Money} $, sofort {now} $, am Ende {later} $, offen {Sim.Orders.Count})", Sim.Orders.Count == 0 && later == area.Money);

        // Rechte Maustaste: ein Strich über Kabel nimmt nur Kabel, und je Druck höchstens ein Gebäude
        Main.Select(Tool.None); await Frames(2); Stand(13.5, 23.4); for (int x = 8; x < 20; x++) { if (Sim.At(x, 20) == null) Sim.TryPlace(EntityKind.Belt, x, 20, Dir.East); Sim.TryPlace(EntityKind.Cable, x, 20, Dir.East); } await Frames(12);
        belts = Sim.Belts.Count; miners = Sim.Miners.Count; int cables = Sim.Cables.Count;
        async Task Stroke(float up, params (int x, int y)[] way)
        {
            Vector2 On((int x, int y) c) => Main.GetCanvasTransform() * (WorldView.CellCenter(c.x, c.y) - new Vector2(0, up));
            Move(On(way[0])); await Frames(2); Mouse(On(way[0]), MouseButton.Right, true); await Frames(2);
            foreach (var c in way[1..]) { Move(On(c)); await Frames(2); }
            Mouse(On(way[^1]), MouseButton.Right, false); await Frames(2);
        }
        await Stroke(WorldView.CableHeight, (11, 20), (12, 20), (13, 20), (13, 21), (13, 22));
        Check("Ein Strich über Kabel nimmt nur Kabel, Band und Mine bleiben", Sim.Cables.Count == cables - 3 && Sim.Belts.Count == belts && Sim.Miners.Count == miners);
        await Stroke(0, (11, 20), (12, 20), (13, 20));
        Check("Der nächste Strich nimmt das Band darunter", Sim.Belts.Count == belts - 3 && Sim.Miners.Count == miners);
        await Stroke(0, (10, 21), (11, 21), (12, 21), (13, 21), (14, 21));
        Check("Je Druck höchstens ein Gebäude", Sim.Miners.Count == miners - 1);
        await PlaytestClearingWhileBuilt(Picture);
        await Frames(2);
    }

    /// <summary>Ein Gehilfe baut weiter, was man gerade als Ganzes wegräumen will. Die Auswahl bleibt dabei dieselbe, also auch die Antwort.</summary>
    async Task PlaytestClearingWhileBuilt(Func<string, Task> picture)
    {
        Main.Do(Act.Pause); Main.Select(Tool.Demolish); Sim.HireForTest(1); int y0 = (int)Sim.Player.Y - 1, x0 = (int)Sim.Player.X + 12; Main.JumpTo(0.5f); await Frames(12);
        for (int y = y0; y < y0 + 8; y++) for (int x = x0; x < x0 + 8; x++) Sim.Do(CommandType.Plan, x, y, EntityKind.Belt, Dir.East);
        int all = Sim.Orders.Count; Main.MarkArea(new(x0, y0), new(x0 + 7, y0 + 7)); await Until(() => Main.Hud.ClearingReady, 15); Main.Do(Act.Pause);
        int from = Main.Clearing!.Plans.Count, until = from, locked = 0, looks = 0; string money = Main.Hud.ClearingText.Split('\n')[0];
        for (var patience = System.Diagnostics.Stopwatch.StartNew(); patience.Elapsed.TotalSeconds < 60 && until > all / 4; looks++) { await Frames(1); if (!Main.Hud.ClearingReady) locked++; until = Main.Clearing?.Plans.Count ?? 0; }
        await picture("gehilfe-baut");
        Check($"Während ein Gehilfe im Bereich baut, bleibt „Abreißen“ frei ({all} geplant, offen {from}, dann {until}, {locked} von {looks} Bildern gesperrt)", all == 64 && from > until && locked == 0 && Main.Hud.ClearingText.StartsWith(money));
        await Click(Main.Hud.ClearingYes.GetGlobalRect().GetCenter()); await Frames(3); int left = Sim.Orders.Count(o => o.Type == OrderType.Build);
        Check("Und ein Klick streicht, was noch geplant war", !Main.ClearingAsks && left == 0);

        // Räumt er im Bereich gerade Vorgemerktes weg, ändert das die Auswahl auch nicht
        for (int x = x0; x < x0 + 6; x++) Sim.TryPlace(EntityKind.Cable, x, y0 + 9, Dir.East);
        int marks = Sim.Orders.Count; Main.MarkArea(new(x0, y0), new(x0 + 7, y0 + 9)); await Until(() => Main.Hud.ClearingReady, 15); locked = 0;
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 60 && Sim.Orders.Count > 0;) { await Frames(1); if (!Main.Hud.ClearingReady) locked++; }
        Check($"Auch während er Vorgemerktes wegräumt ({marks} Aufträge, am Ende {Sim.Orders.Count}, {Main.Clearing?.Count} ausgewählt, {locked} Bilder gesperrt)", marks > 0 && Sim.Orders.Count == 0 && locked == 0 && Main.Clearing?.Count == 6);
        Main.DropClearing(); await Frames(2);

        // Ersetzt er etwas, sind es danach weniger Teile, aber dieselben Plätze
        for (int y = y0 + 11; y < y0 + 15; y++) for (int x = x0; x < x0 + 8; x++) Sim.TryPlace(EntityKind.Belt, x, y, Dir.East);
        for (int y = y0 + 11; y < y0 + 15; y += 2) for (int x = x0; x < x0 + 8; x += 2) Sim.Do(CommandType.Plan, x, y, EntityKind.Splitter, Dir.East);
        int swaps = Sim.Orders.Count; Main.MarkArea(new(x0, y0 + 11), new(x0 + 7, y0 + 14)); await Until(() => Main.Hud.ClearingReady, 15); locked = 0;
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 60 && Sim.Orders.Count > 0;) { await Frames(1); if (!Main.Hud.ClearingReady) locked++; }
        Check($"Und während er Bänder durch Splitter ersetzt ({swaps} Aufträge, am Ende {Sim.Orders.Count}, {locked} Bilder gesperrt)", swaps > 0 && Sim.Orders.Count == 0 && locked == 0 && Main.Hud.ClearingText.Contains("Splitter")); Main.DropClearing(); await Frames(2);
    }

    /// <summary>Was man bei offener Frage im Vorbeigehen baut, ändert die Folgen. Die Übersicht holt das nach, ohne den Knopf zu sperren.</summary>
    async Task PlaytestClearingCatchesUp(Action<double, double> stand)
    {
        double px = Sim.Player.X, py = Sim.Player.Y; var wire = Sim.Cables.Where(c => c.Y == 20).OrderBy(c => c.X).ElementAt(3); var plant = Sim.Plants[0]; int lights = Sim.City.SuppliedKw; bool paused = Main.Paused; if (!paused) Main.Do(Act.Pause);
        stand(wire.X - 12, 23.5); Main.JumpTo(0.5f); await Frames(12); var (wx, wy) = (wire.X, wire.Y); Sim.Remove(wx, wy); Sim.Do(CommandType.Plan, wx, wy, EntityKind.Cable, Dir.East); for (int i = 0; i < 40; i++) Sim.Step();
        bool cut = Sim.City.SuppliedKw == 0 && Sim.Orders.Count == 1; if (Main.Tool != Tool.Demolish) Main.Select(Tool.Demolish); Main.MarkArea(new(plant.X, plant.Y), new(wx + 1, plant.Y + 2)); await Until(() => Main.Hud.ClearingKnown, 15); string before = Main.Hud.ClearingText; int locked = 0;
        stand(wx - 1, wy + 2); for (int i = 0; i < 40; i++) Sim.Step();
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 20 && !Main.Hud.ClearingText.Contains("es fehlen");) { await Frames(1); if (!Main.Hud.ClearingReady) locked++; }
        Check($"Wer im Vorbeigehen das Kabel zur Stadt schließt, liest danach, dass ihr Strom fehlen wird ({locked} Bilder gesperrt)", lights > 0 && cut && !before.Contains("es fehlen") && Sim.Orders.Count == 0 && Sim.City.SuppliedKw > 0 && Main.Hud.ClearingText.Contains("es fehlen") && locked == 0);
        Main.DropClearing(); if (!paused) Main.Do(Act.Pause); stand(px, py); Main.JumpTo(0.85f); await Frames(12);
    }

    /// <summary>Wo auch immer der Bereich liegt und die Maus loslässt: Die Übersicht klappt nicht unter ihr auf und bleibt dann, wo sie ist.</summary>
    async Task PlaytestClearingPlaces(Func<string, Task> picture)
    {
        var hud = Main.Hud; var bad = new System.Collections.Generic.List<string>(); int asked = 0, jumps = 0;
        foreach (var (size, ui) in new[] { (new Vector2I(1280, 720), 125), (new Vector2I(1600, 900), 100), (new Vector2I(1280, 720), 150) })
        {
            GetWindow().Size = size; Settings.SetUiScale(ui); await Frames(12); float unit = ui / 100f; var screen = GetViewport().GetVisibleRect().Size; var there = Main.GetCanvasTransform().AffineInverse();
            Vector2I w0 = WorldView.ToCell(there * (screen * new Vector2(.32f, .65f))), w1 = WorldView.ToCell(there * (screen * new Vector2(.76f, .65f))); var laid = Enumerable.Range(w0.X, w1.X - w0.X + 1).Where(x => Sim.At(x, w0.Y) == null && Sim.TryPlace(EntityKind.Cable, x, w0.Y, Dir.East)).ToList(); // damit dort etwas steht
            foreach (var (a, b) in new[] { (new Vector2(.3f, .58f), new Vector2(.78f, .72f)), (new(.3f, .3f), new(.78f, .8f)), (new(.05f, .1f), new(.95f, .85f)), (new(.55f, .4f), new(.7f, .6f)), (new(.3f, .5f), new(.45f, .6f)) })
                foreach (var (from, to) in new[] { (a, b), (b, a), (new Vector2(a.X, b.Y), new Vector2(b.X, a.Y)), (new Vector2(b.X, a.Y), new Vector2(a.X, b.Y)) })
                {
                    Vector2I one = WorldView.ToCell(there * (screen * from)), two = WorldView.ToCell(there * (screen * to)); Move(screen * to); await Frames(1);
                    Main.MarkArea(one, two); await Frames(2); if (!hud.ClearingShown) continue;
                    asked++; var box = hud.ClearingRect; string where = $"{size.X} bei {ui} %, {from} bis {to}";
                    if (box.HasPoint(screen * to / unit)) bad.Add($"{where}: unter der Maus");
                    if (!new Rect2(Vector2.Zero, screen / unit).Encloses(box)) bad.Add($"{where}: nicht ganz im Bild");
                    if (box.Intersects(hud.CornerRect) || box.Intersects(hud.BarRect)) bad.Add($"{where}: auf Knöpfen oder Bauleiste");
                    Move(box.GetCenter() * unit); await Frames(2); if (!hud.ClearingRect.Position.IsEqualApprox(box.Position) && hud.ClearingRect.Size == box.Size) jumps++;
                    Main.DropClearing(); await Frames(1);
                }
            // Der breite, flache Bereich aus der Gegenprüfung: Ein zweiter Klick, ohne die Maus zu bewegen, reißt nichts ab
            void Tidy() { foreach (int x in laid) Sim.Remove(x, w0.Y); }
            if (size.X > 1280 || ui > 125) { Tidy(); continue; }
            var (p, q) = (screen * new Vector2(.3f, .58f), screen * new Vector2(.78f, .72f)); int plants = Sim.Plants.Count, cables = Sim.Cables.Count;
            bool asks = true, leapt = false;
            foreach (var slip in new[] { Vector2.Zero, new(9, 0), new(-7, 3) }) // auch wenn die Hand beim Loslassen verrutscht
            {
                Main.Select(Tool.None); Main.Select(Tool.Demolish); await Frames(2);
                Move(p); await Frames(2); Mouse(p, MouseButton.Left, true); await Frames(2); Move((p + q) / 2); await Frames(2); Move(q); await Frames(3); Mouse(q, MouseButton.Left, false); await Frames(3);
                asks &= hud.ClearingShown; var first = hud.ClearingRect; Move(q + slip); await Until(() => hud.ClearingKnown, 15); await Frames(2); if (slip == Vector2.Zero) await picture("breit");
                leapt |= Mathf.Abs(hud.ClearingRect.Position.X - first.Position.X) > 1; Mouse(q + slip, MouseButton.Left, true); await Frames(1); Mouse(q + slip, MouseButton.Left, false); await Frames(3); asks &= !Main.ClearingAsks;
            }
            Check("Nach einem breiten Bereich reißt ein zweiter Klick an derselben Stelle nichts ab", asks && Sim.Plants.Count == plants && Sim.Cables.Count == cables && Sim.Orders.Count == 0);
            Check("Und kommen die Folgen dazu, bleibt die Übersicht auf ihrer Seite", !leapt); Tidy();
        }
        Check($"Die Übersicht klappt nie unter der Maus, auf Knöpfen oder außerhalb auf ({asked} Bereiche{string.Concat(bad.Take(6).Select(b => "; " + b))})", asked >= 40 && bad.Count == 0);
        Check($"Und sie weicht der Maus danach nicht aus ({jumps} Sprünge)", jumps == 0);

        // Im Testlabor liegt oben ein Zettel. Er macht Platz, wo sie ihn bräuchte, und kommt danach wieder
        GetWindow().Size = new Vector2I(1600, 900); Settings.SetUiScale(125); await Frames(12);
        Testlab.Catalog ??= Fabrik.Testlabor.LabCatalog.Load(Testlab.FindFolder()); Testlab.Current = new("abriss", "", DateTime.Now, Sim.Tick, 0, 0);
        var note = new TestlabNote { Main = Main }; Main.AddChild(note); await Frames(6); var paper = note.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>().First();
        bool before = note.Visible; var view = GetViewport().GetVisibleRect().Size; var back = Main.GetCanvasTransform().AffineInverse(); int hidden = 0, beside = 0, covered = 0;
        foreach (var (from, to) in new[] { (new Vector2(.35f, .22f), new Vector2(.6f, .69f)), (new(.25f, .04f), new(.5f, .78f)), (new(.3f, .5f), new(.45f, .7f)), (new(.55f, .4f), new(.7f, .6f)) })
        {
            Move(view * to); Main.MarkArea(WorldView.ToCell(back * (view * from)), WorldView.ToCell(back * (view * to))); await Until(() => hud.ClearingShown, 5); await Frames(2); if (!hud.ClearingShown) continue;
            if (hidden + beside == 0) { await Until(() => hud.ClearingKnown, 15); await picture("labor-zettel"); }
            if (note.Visible) beside++; else hidden++;
            if (note.Visible && paper.GetRect().Intersects(hud.ClearingRect)) covered++;
            Main.DropClearing(); await Frames(3); if (!note.Visible) covered++;
        }
        Check($"Im Testlabor macht der Zettel der Übersicht Platz und kommt danach wieder ({hidden} Mal weg, {beside} Mal daneben)", before && hidden + beside >= 3 && covered == 0);
        // Wer ihn daneben aufklappt, verliert ihn nicht, und was nur für die Übersicht zugeklappt war, geht danach wieder auf
        var full = paper.Size; int lost = 0, opened = 0; Move(view * new Vector2(.5f, .9f));
        foreach (var (from, to) in new[] { (new Vector2(.25f, .2f), new Vector2(.4f, .6f)), (new(.35f, .2f), new(.5f, .6f)), (new(.45f, .3f), new(.6f, .6f)) })
        {
            Main.MarkArea(WorldView.ToCell(back * (view * from)), WorldView.ToCell(back * (view * to))); await Until(() => hud.ClearingKnown, 15); await Frames(2); if (!note.Visible) { Main.DropClearing(); await Frames(3); continue; }
            await Click((paper.Position + new Vector2(60, 24)) * 1.25f); await Frames(3); opened++; if (!note.Visible || paper.GetRect().Intersects(hud.ClearingRect)) lost++;
            Main.DropClearing(); await Frames(3); if (paper.Size.Y < full.Y) { await Click((paper.Position + new Vector2(60, 24)) * 1.25f); await Frames(3); }
        }
        Check($"Ein Klick auf den Zettel neben der Übersicht lässt ihn nicht verschwinden ({opened} Mal geklickt, {lost} Mal weg)", opened > 0 && lost == 0);
        note.QueueFree(); Testlab.Current = null; Settings.SetUiScale(100); await Frames(12);
    }

    /// <summary>Die Zeilen, die im Lauf nur kurz oder selten zu sehen sind.</summary>
    void ClearingWords()
    {
        var plant = Sim.Plants[0]; int asked = 0; string save = SaveGame.Write(Sim);
        var some = ClearingOutlook.Of(save, plant.X, plant.Y, plant.X, plant.Y, () => ++asked >= 240); var all = ClearingOutlook.Of(save, plant.X, plant.Y, plant.X, plant.Y);
        Check("Solange er rechnet, steht das da, auch wenn schon Folgen feststehen", some.Any && Hud.CheckedSoFar(some, false) == "prüft, wem danach Strom fehlt" && Hud.CheckedSoFar(null, false) == Hud.CheckedSoFar(some, false));
        Check($"Hört er früher auf, steht da, bis wann geprüft ist ({Hud.CheckedSoFar(some, true)})", Hud.CheckedSoFar(some, true) == "Geprüft sind nur die nächsten 4 Minuten." && all.Any && Hud.CheckedSoFar(all, true) == "");
        // Fällt nichts aus, steht da, dass es am Abriss liegt. Geht den Städten ohnehin gleich der Strom aus, behauptet die Übersicht nicht das Gegenteil
        int bx = plant.X - 12, by = plant.Y + 8; Sim.TryPlace(EntityKind.Belt, bx, by, Dir.East); var fine = ClearingOutlook.Of(SaveGame.Write(Sim), bx, by, bx, by);
        var poor = SaveGame.Read(SaveGame.Write(Sim)); foreach (var m in poor.Miners.ToList()) poor.Remove(m.X, m.Y); foreach (var p in poor.Plants) p.Coal = 30; var dark = ClearingOutlook.Of(SaveGame.Write(poor), bx, by, bx, by); Sim.Remove(bx, by);
        Check($"Ohne Folgen steht da, dass durch den Abriss nichts ausfällt ({Hud.CheckedSoFar(fine, true)})", fine is { Any: false, Anyway: false } && Hud.CheckedSoFar(fine, true) == "Durch den Abriss fällt in den nächsten 10 Minuten nirgends der Strom aus.");
        Check($"Wird es ohnehin dunkel, steht das da ({Hud.CheckedSoFar(dark, true)})", dark is { Any: false, Anyway: true } && Hud.CheckedSoFar(dark, true) == "In den nächsten 10 Minuten fehlt Strom, aber nicht wegen des Abrisses.");
        var line = new Clearing(0, 0, 1, 1); (line.Kinds[EntityKind.GridTower], line.Kinds[EntityKind.GridStation]) = (2, 1);
        Check($"Zwei Fernmasten heißen auch so ({Hud.ClearingParts(line)})", Hud.ClearingParts(line).Contains("2\u00a0Fernmasten") && Hud.ClearingParts(line).Contains("1\u00a0Umspannwerk"));
    }

    /// <summary>Land, Kontinent, Planet: Mit dem Abrisswerkzeug gilt erst der zweite Klick, und er sagt, welche Leitungen mitgehen.</summary>
    async Task PlaytestBoardDemolish(Board land, StationKind kind, Func<int> pick, Func<string, Task> shot)
    {
        int cell = pick(); Desk.Send(CommandType.BoardBuild, cell, (int)kind);
        int other = Enumerable.Range(0, land.Map.Count).Where(c => land.Why(kind, c) == BuildLimit.None && land.Map.Distance(cell, c) > 60 && !Desk.Covers(Maps.PointOf(c)) && GetViewport().GetVisibleRect().Grow(-60).HasPoint(Maps.PointOf(c))).OrderBy(c => land.Map.Distance(cell, c)).First();
        Desk.Send(CommandType.BoardBuild, other, (int)kind);
        Desk.Send(CommandType.BoardJoin, cell, other); await Frames(4);
        int On(int c) => land.Lines.Count(l => l.A == c || l.B == c); int lines = On(cell); // ein neues Werk schließt sich selbst an
        Check($"Zwei Werke stehen, am ersten hängen {lines} Leitungen", land.StationAt(cell) != null && land.StationAt(other) != null && lines > 0);
        string Note() => Desk.Part<BoardHand>().Note; long money = Sim.Money; var at = Maps.PointOf(cell);
        await Press(Key.X); await Frames(3); Move(at); await Frames(4);
        Check($"Mit dem Abrisswerkzeug steht dort, was es bringt und was mitgeht ({Note().ReplaceLineEndings(", ")})", Desk.Tool == BoardTool.Demolish && Note().Contains(lines == 1 ? "mit einer Leitung" : $"mit {lines} Leitungen") && Note().Contains('+'));
        for (int i = 0; i < 2; i++) { Mouse(at, MouseButton.Left, true); Mouse(at, MouseButton.Left, false); } // im selben Bild, sonst ist es auf einem langsamen Rechner kein Doppelklick mehr
        await Frames(3);
        Check("Der erste Klick fragt, ein Doppelklick ist keine Antwort", land.StationAt(cell) != null && Note().Contains("Nochmal klicken")); await shot("werk-nochmal");
        Move(at + new Vector2(0, 90)); await Frames(4); Move(at); await Frames(4); bool forgot = !Note().Contains("Nochmal klicken");
        await Wait(0.6f); await Click(at); await Frames(4);
        Check("Wer wegzieht, fängt von vorn an", forgot && land.StationAt(cell) != null && Note().Contains("Nochmal klicken"));
        await Until(() => !Note().Contains("Nochmal klicken"), 6); Check("Nach ein paar Sekunden ist die Frage vorbei", land.StationAt(cell) != null && Note().Contains('+'));
        await Click(at); await Wait(0.6f); await Click(at); await Frames(4);
        Check("Der zweite Klick reißt es samt Leitung ab", land.StationAt(cell) == null && On(cell) == 0 && Sim.Money > money);
        await Press(Key.Escape); await Frames(2); Desk.Send(CommandType.BoardRemove, other); await Frames(4);
        Check("Danach ist die Hand wieder leer", Desk.Tool == BoardTool.None && land.StationAt(other) == null);
    }

    /// <summary>Im Windpark: die Zone von nah und fern, das Kraftwerk in der Hand, und was ein großer Abriss dort anrichtet.</summary>
    async Task PlaytestAir(Func<string, Task> picture, Action<double, double> stand, Func<(int, int), (int, int), bool, Task> pull, Func<Task> known)
    {
        Main.Saving = false; Main.View.TimeOfDay = 0.3f; Sim.Money = Math.Max(Sim.Money, 10_000_000);
        var spa = Sim.Cities.First(c => c.Type.CleanAirRadius > 0); var near = Sim.Plants.Where(p => spa.IsNear(p.X, p.Y, p.Size)).ToList();
        Check("Zu Beginn sieht man nichts davon", Main.View.ZonesShown.Count == 0);
        stand(spa.X + spa.Layout.Width + 1.5, spa.Y + spa.Layout.Height + 1.5); Main.JumpTo(0.45f); await Frames(12);
        Move(Screen(spa.X + spa.Layout.Width / 2, spa.Y + spa.Layout.Height * 3 / 4)); await Frames(4); // die Mitte liegt unter der Leiste oben
        Check("Zeigt man auf den Kurort, sieht man seine Zone und die zu nahen Kraftwerke", Main.View.ZonesShown.Count == 1 && Main.View.ZonesShown[0] == spa.CleanZone && Main.View.TooNearShown.Count == near.Count && near.Count > 0); await picture("kurort-nah");
        Move(new Vector2(4, 4)); await Frames(4); Check("Ohne Maus darauf ist sie wieder weg", Main.View.ZonesShown.Count == 0);

        // Ein Kraftwerk in der Hand: innen und außen an der Kante, die Zeile an der Maus sagt dasselbe wie die Prüfung
        Main.Take(EntityKind.Plant); var z = spa.CleanZone!.Value; bool inside = false, outside = false; int wrong = 0;
        foreach (int off in new[] { -1, 0, 1, 2 }) for (int y = z.Y; y < z.Bottom - 3; y += 2)
        {
            int x = z.Right + off; stand(x + 4.5, y + 2.5);
            if (!Sim.FitsPlan(EntityKind.Plant, x, y)) continue;
            await Frames(4); Move(Screen(x, y)); await Frames(4);
            if (Main.Spot != new Vector2I(x, y)) continue;
            bool says = Main.TipText.Contains("zu nah am Kurort"); if (says != spa.IsNear(x, y, 3) || Main.View.ZonesShown.Count == 0) wrong++;
            if (says && !inside) { inside = true; await picture("kurort-hand-innen"); }
            if (!says && !outside) { outside = true; await picture("kurort-hand-aussen"); }
            if (inside && outside) break;
        }
        Check("Die Zeile an der Maus stimmt auf beiden Seiten der Kante mit der Prüfung überein", inside && outside && wrong == 0);
        Main.Take(EntityKind.Miner); await Frames(4); Check("Mit einer Mine in der Hand sieht man keine Zone", Main.View.ZonesShown.Count == 0);
        Main.Select(Tool.None);

        // Von Weitem
        await RegionReady(); var middle = new Vector2((spa.X + spa.Layout.Width / 2f) * WorldView.TileW, (spa.Y + spa.Layout.Height / 2f) * WorldView.TileH);
        stand(spa.X + spa.Layout.Width + 1.5, spa.Y + spa.Layout.Height + 1.5); Main.JumpTo(0.16f); await Frames(20); Move(Main.GetCanvasTransform() * middle); await Frames(6);
        Check("Auch in der Region zeigt der Kurort seine Zone", Main.IsFar && Main.View.ZonesShown.Count == 1 && Main.View.TooNearShown.Count == near.Count); await picture("kurort-fern");
        Move(new Vector2(4, 4)); await Frames(4); bool none = Main.View.ZonesShown.Count == 0; Main.JumpTo(0.5f); await Frames(12); Main.Take(EntityKind.Plant); Main.JumpTo(0.16f); await Frames(20);
        Check("Mit einem Kraftwerk in der Hand sieht man die Zonen aller Kurorte, die noch wachsen, ohne darauf zu zeigen", none && Main.IsFar && Main.View.ZonesShown.Count == Sim.Cities.Count(c => !c.Built && c.CleanZone != null) && Main.View.ZonesShown.Contains(spa.CleanZone!.Value)); await picture("kurort-fern-hand"); Main.Select(Tool.None); await Frames(2);
        Main.JumpTo(0.5f); await Frames(12);

        // Ein großer Abriss am Kraftwerk neben einer Stadt, der schon Strom fehlt. Das stärkste taugt dafür nicht: Oft springen andere für es ein
        var hungry = Sim.Cities.Where(c => c.SuppliedKw > 0 && c.SuppliedKw < c.DemandKw).MaxBy(c => c.DemandKw - c.SuppliedKw)!;
        var plant = Sim.Plants.Where(p => p.LoadKw > 0).MinBy(p => Math.Abs(p.X - hungry.X) + Math.Abs(p.Y - hungry.Y))!; stand(plant.X - 1.5, plant.Y + 1.5); await Frames(12);
        Main.Select(Tool.Demolish); await pull((plant.X - 8, plant.Y - 5), (plant.X + 7, plant.Y + 7), true); await known();
        var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 200; i++) Sim.ClearingOf(plant.X - 20, plant.Y - 20, plant.X + 20, plant.Y + 20);
        GD.Print($"{Main.Hud.ClearingText}\n  Auswahl von 41 x 41 Feldern: {clock.Elapsed.TotalMilliseconds / 200:0.00} ms");
        Check("Auch in der großen Fabrik weiß die Übersicht, was ausfällt", Main.Hud.ClearingShown && Main.Hud.ClearingText.Contains("es fehlen")); await picture("windpark-frage");
        int there = Sim.Plants.Count; await Press(Key.Escape); await Frames(3); Check("Und lässt es auf Esc bleiben", !Main.Hud.ClearingShown && Sim.Plants.Count == there);
    }
}
