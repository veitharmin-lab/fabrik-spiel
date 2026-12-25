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
    static readonly (int w, int h, int ui)[] Formats = [(1600, 900, 100), (1280, 720, 100), (1280, 720, 125), (1920, 1080, 125), (2560, 1440, 100), (1920, 1200, 125)];

    async Task PlaytestWindows(string? to)
    {
        GetWindow().MousePassthrough = true;
        await UnlockAll(); await Frames(5);
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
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
        var kinds = await OneOfEach();
        foreach (var (w, h, ui) in Formats)
        {
            GetWindow().Size = new Vector2I(w, h); Settings.SetUiScale(ui); await Frames(5);
            bool first = (w, h, ui) == Formats[0]; string size = $"{w}x{h} {ui}"; flaws = 0;
            Move(new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 4)); await Look($"{size} fabrik", true);
            for (int g = 0; g < Catalog.Groups.Length; g++)
            {
                if (g == 0) await Press(Key.B);
                await Frames(2); await Click(Mid(FindExact(Catalog.Groups[g]))); Move(Vector2.One * 4); await Look($"{size} katalog {g}", true);
                foreach (var s in Scrolls()) { s.ScrollVertical = 99_999; await Look($"{size} katalog {g} unten", true); }
            }
            await Press(Key.Escape);
            await Press(Key.U); await Look($"{size} upgrades", true); await Click(Mid(FindExact("Kabel"))); await Look($"{size} kabel"); await Press(Key.Escape);
            foreach (var e in kinds) { hud.ShowDetail(e); await Look($"{size} werte {e.Kind}", first || ui == 125); }
            hud.ShowDetail(null);
            foreach (var page in Enum.GetValues<Overview.Page>())
            {
                hud.OpenOverview(page); await Frames(2);
                foreach (var range in first ? new[] { "1 min", "10 min", "1 Std", "Alles" } : ["10 min"]) { await Click(Mid(FindExact(range))); await Look($"{size} übersicht {page} {range}", range == "10 min"); }
            }
            await Press(Key.Escape);
            await Press(Key.V);
            foreach (var tab in new[] { "Verträge", "Ansehen", "Konkurrenten" }) if (TryButton(tab) is { } b) { await Click(Mid(b)); await Look($"{size} {tab}", true); }
            await Press(Key.Escape);
            await Press(Key.T); await Look($"{size} forschung", true);
            foreach (var l in new[] { "Region", "Land", "Kontinent", "Planet" })
            {
                if (GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == l) is not { } b) continue;
                await Click(Mid(b)); await Look($"{size} forschung {l}", true);
                if (!first) continue;
                foreach (var node in GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().Where(n => n.IsVisibleInTree() && n.Size == new Vector2(80, 80) && !n.Disabled).ToList()) { node.EmitSignal(BaseButton.SignalName.Pressed); await Look($"{size} forschung {l} {FindLabelsAt(node)}"); }
            }
            await Press(Key.Escape);
            hud.OpenRegions(); await Look($"{size} regionen", true); await Press(Key.Escape);
            hud.OpenMenu(); await Look($"{size} einstellungen", true); await Press(Key.Escape);
            Check($"{size} %: nichts ist abgeschnitten, nichts liegt aufeinander", flaws == 0);
        }
        Settings.SetUiScale(100); GetWindow().Size = new Vector2I(1600, 900); await Frames(5);
    }

    string FindLabelsAt(Button node) => node.GetParent().GetChildren().OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "").OrderBy(l => l.GetGlobalRect().GetCenter().DistanceTo(node.GetGlobalRect().GetCenter())).FirstOrDefault()?.Text.Replace('\n', ' ') ?? "";
    IEnumerable<ScrollContainer> Scrolls() => GetTree().Root.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(s => s.IsVisibleInTree() && s.GetVScrollBar() is { Visible: true } bar && bar.MaxValue > bar.Page + 1).ToList();

    /// <summary>Alles, was es im Spiel gibt, zugleich frei: jedes Gebäude, jede Stufe außer der letzten je Richtung, alle drei Ebenen.</summary>
    async Task UnlockAll()
    {
        Sim.Money = 1_840_000_000; Sim.SecondStageSeen = Sim.BlueprintsFree = true; Sim.CoalMined = Math.Max(Sim.CoalMined, MillRules.CoalToUnlock);
        if (Sim.Plants.Count == 0) { BuildRegionGame(6); Sim.Money = 1_840_000_000; }
        foreach (var t in ResearchTree.All) if (t.Ready && !Sim.Knows(t.Tech)) Sim.Learn(t.Tech);
        foreach (var k in Enum.GetValues<EntityKind>()) if (World.NeedsPiece(k)) Sim.GivePieces(k, 40);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) Sim.CountBuilt(EntityKind.Turbine);
        Sim.Used[(int)ItemType.Oil] = Math.Max(Sim.OilBurned, OilRules.BurnedToUnlock);
        foreach (var c in Sim.Cities) c.SetSteps(c.MaxSteps);
        OpenLayers(3);
        for (int i = 0; i < 100; i++) Sim.Step();
        await Frames(3);
        await RegionReady();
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
            if (n is CanvasItem { Visible: false } or CanvasItem { Modulate.A: < 0.05f } or CanvasLayer { Visible: false }) return;
            if (n is Control c)
            {
                var at = c.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, c.Size);
                string text = n is Label l ? l.Text : n is Button b ? b.Text : "";
                if (c is PanelContainer) box = at;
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
                    float wide = text == "" ? 0 : button.GetThemeFont("font").GetStringSize(text, HorizontalAlignment.Left, -1, button.GetThemeFontSize("font_size")).X;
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
        var tops = Main.Hud.GetChild(0).GetChildren().OfType<Control>().Where(c => c.IsVisibleInTree() && c.Modulate.A > 0.05f).ToList();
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
        for (int i = 0; i < boxes.Count; i++) for (int k = 0; k < i; k++) if (boxes[i] is not TipCard && boxes[k] is not TipCard && boxes[i].GetRect().Intersection(boxes[k].GetRect()) is { Size: { X: > 2, Y: > 2 } } both) found.Add($"Zwei Kästen liegen übereinander, {both}");
        return found;
    }
}
