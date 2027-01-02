using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// --playtest=bedienung[,ORDNER]: obere Leiste mit ihren Ansichten, Bauleiste mit ihren Belegungen, Lieblinge im Katalog, Lexikon. Mit Ordner entstehen Bilder.
public partial class DevTools
{
    /// <summary>Zeigt auf eine Anzeige der oberen Leiste und liest, was aufklappt.</summary>
    async Task<string> Unfold(string id) { Move(Main.Hud.ReadoutRect(id).GetCenter() * Settings.UiScale / 100f); await Frames(3); return Main.Hud.CardText; }

    async Task PlaytestHandling(string? to)
    {
        GetWindow().MousePassthrough = true;
        async Task Picture(string name) { if (to != null) await Snap($"{to}/{name}.png"); }
        var hud = Main.Hud;
        BuildDemo(); Sim.Credit(1_234_567); for (int i = 0; i < 1200; i++) Sim.Step();
        await Frames(5);
        await TopBar(hud, Picture);
        await BuildBars(hud, Picture);
        await ReadLexicon(hud, Picture);
        Sim.Wet = true; Enumerable.Range(0, 900).Any(i => Sim.TryPlace(EntityKind.WellPump, Sim.StartX - 15 + i % 30, Sim.StartY - 15 + i / 30, Dir.East));
        string raw = await Unfold("rohstoffe"); Check($"Mit Pumpen steht auch Wasser da: {raw}", Sim.WaterPumps.Count > 0 && raw.Contains("Wasser, "));
        Layouts.Forget();
    }

    async Task TopBar(Hud hud, Func<string, Task> picture)
    {
        var far = new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 500);
        Move(far); await Frames(3);
        Check($"Die erste Ansicht steht da ({string.Join(", ", hud.ReadoutIds)})", hud.ReadoutIds.SequenceEqual(["geld", "rohstoffe", "strom", "staedte", "rucksack"]) && hud.CardRect.Size == Vector2.Zero);
        Check($"Jede Anzeige ist Zeichen und Zahl ({string.Join(" | ", hud.ReadoutIds.Select(hud.ReadoutText))})", hud.ReadoutText("geld") == Readouts.Dollars(Sim.Money) && hud.ReadoutText("strom") == Units.Power(Sim.PlantsKw) && hud.ReadoutIds.All(id => hud.ReadoutText(id).Length is > 0 and < 16));
        await picture("leiste-zu");
        foreach (string id in hud.ReadoutIds.ToList())
        {
            string text = await Unfold(id);
            Check($"Beim Draufzeigen klappt „{Readouts.Of(id)!.Name}“ auf: {text}", text.StartsWith(Readouts.Of(id)!.Name) && text.Length > Readouts.Of(id)!.Name.Length + 2 && hud.CardRect.Position.Y >= hud.InfoRect.End.Y && GetViewport().GetVisibleRect().Encloses(hud.CardRect));
            await picture($"leiste-{id}");
        }
        Move(far); await Frames(3);
        Check("Daneben klappt es wieder zu", hud.CardRect.Size == Vector2.Zero);
        await Until(() => hud.ReadoutText("rohstoffe") != Units.Rate(0), 8); // gemessen wird über die letzten Sekunden, auf einem langsamen Rechner steht dort erst noch 0
        Check("Die Rohstoffe zählen, was gerade gefördert wird", Sim.Miners.Count == 0 || hud.ReadoutText("rohstoffe") != Units.Rate(0));

        // Ansichten
        await Press(Settings.KeyOf(Act.NextView)); await Frames(3);
        Check($"Die Taste schaltet zur zweiten ({string.Join(", ", hud.ReadoutIds)})", Readouts.View == 1 && !hud.ReadoutIds.Contains("rucksack") && hud.ReadoutIds.Contains("frei"));
        Check("Was es noch nicht gibt, steht nicht da", Sim.Stores.Count > 0 || !hud.ReadoutIds.Contains("speicher"));
        await Press(Settings.KeyOf(Act.NextView)); await Press(Settings.KeyOf(Act.NextView)); await Frames(3);
        Check("Nach der dritten kommt wieder die erste", Readouts.View == 0);
        await Click(FindExact("A").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Der Knopf daneben öffnet die Auswahl", hud.OpenWindows.SequenceEqual(["Anzeigen"]) && FindLabel("Anzeigen oben") != null);
        await picture("ansichten");
        await Click(FindButton("Freier Strom").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Angeklickt steht es sofort hinten in der Leiste", hud.ReadoutIds.Last() == "frei");
        await Click(FindButton("Rucksack").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Noch einmal angeklickt verschwindet etwas", !hud.ReadoutIds.Contains("rucksack"));
        await Click(FindButton("Rohstoffe").GetParent().GetChild<Button>(2).GetGlobalRect().GetCenter()); await Frames(4);
        Check($"Umsortieren: Strom steht vor den Rohstoffen ({string.Join(", ", hud.ReadoutIds)})", hud.ReadoutIds.SequenceEqual(["geld", "strom", "rohstoffe", "staedte", "frei"]));
        await Click(FindExact("Ansicht C").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Jede Ansicht hat ihre eigene Auswahl", Readouts.View == 2 && hud.ReadoutIds.Contains("rucksack"));
        await Click(FindExact("Ansicht A").GetGlobalRect().GetCenter()); await Click(FindExact("Wie am Anfang").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Zurück auf den Anfang", hud.ReadoutIds.SequenceEqual(["geld", "rohstoffe", "strom", "staedte", "rucksack"]));
        Readouts.Choose(0, []); await Frames(3);
        Check("Auch ganz leer kommt man zur Auswahl zurück", !hud.ReadoutIds.Any() && FindExact("A").IsVisibleInTree() && hud.InfoRect.Size.X > 60);
        Readouts.Choose(0, null);
        await Press(Key.Escape); await Frames(3);

        // Was anliegt, steht in jeder Ansicht
        var town = Sim.City; var was = town.Contract; long money = Sim.Money;
        town.Contract = new Contract { Kw = 400_000, Price = 400, ShortTicks = ContractRules.GraceTicks + 1 };
        if (!Main.Paused) await Press(Key.Space);
        bool all = true;
        for (int v = 0; v < Readouts.Views; v++) { Readouts.View = v; await Frames(3); all &= FindLabelWith($"Vertrag {town.Name}: es fehlen") != null && FindLabelWith("PAUSE") != null; if (v == 0) await picture("leiste-ausfall"); }
        Check("Vertragsausfall und Pause stehen in jeder Ansicht", all);
        Readouts.View = 0; await Frames(3);
        Check($"Ein Vertrag ohne Strom macht die Städte oben nicht dunkler ({hud.ReadoutText("staedte")})", hud.ReadoutText("staedte") == $"{Math.Min(100, town.SuppliedKw * 100L / town.DemandKw)} %" && Sim.DemandKw > 400_000);
        // Viele Meldungen auf einmal: Der Kasten findet seine Breite und bleibt dabei
        Node flow = FindLabelWith("PAUSE")!; while (flow is not HFlowContainer) flow = flow.GetParent();
        var jumps = new List<string>();
        for (int wide = 240; wide <= 400; wide += 20)
        {
            var more = Enumerable.Range(0, 3).Select(_ => new Control { CustomMinimumSize = new Vector2(wide, 20) }).ToList(); more.ForEach(c => flow.AddChild(c));
            await Frames(4); var sizes = new HashSet<Vector2>(); for (int i = 0; i < 6; i++) { sizes.Add(hud.InfoRect.Size); await Frames(1); }
            if (sizes.Count > 1 || hud.InfoRect.End.X >= hud.CornerRect.Position.X) jumps.Add($"{wide}: {string.Join(" ", sizes)}");
            more.ForEach(c => { flow.RemoveChild(c); c.QueueFree(); });
        }
        Check($"Auch mit vielen Meldungen springt die Leiste nicht ({string.Join(", ", jumps)})", jumps.Count == 0);
        town.Contract = was; await Press(Key.Space); Readouts.View = 0;
        // Einzelnes wird sofort bezahlt, erst ein Bauplan wartet auf Geld
        var plant = Sim.Plants[0]; bool free = Sim.BlueprintsFree; Sim.BlueprintsFree = true;
        Sim.Do(CommandType.SaveBlueprint, plant.Y * Sim.Width + plant.X, (plant.Y + 2) * Sim.Width + plant.X + 2);
        Sim.Money = 0; Enumerable.Range(0, 900).Any(i => Sim.Do(CommandType.PlaceBlueprint, Sim.StartX - 30 + i % 30 * 2, Sim.StartY - 30 + i / 30 * 2, dir: Dir.East, c: Sim.Blueprints.Count - 1) > 0); Sim.BlueprintsFree = free; await Frames(3);
        Check($"Was auf Geld wartet, auch ({FindLabelWith("Noch zu bauen")?.Text})", FindLabelWith("wartet auf Geld") != null);
        foreach (var o in Sim.Orders.ToList()) Sim.CancelOrder(o.X, o.Y);
        Sim.Money = money; await Frames(3);

        // Bei großer Schrift rutscht, was nicht passt, in die zweite Reihe
        foreach (int ui in new[] { 125, 80, 100 })
        {
            Settings.SetUiScale(ui); Readouts.Choose(0, Readouts.All.Select(r => r.Id)); await Frames(6);
            Check($"{ui} %: Alle Anzeigen zugleich bleiben neben den Knöpfen oben rechts ({hud.InfoRect.End.X:0} von {hud.CornerRect.Position.X:0})", hud.InfoRect.End.X < hud.CornerRect.Position.X && hud.ReadoutIds.Count() >= 5);
            await picture($"leiste-alle-{ui}");
        }
        Readouts.Choose(0, null); await Frames(3);

        // Die Auswahl überlebt einen Neustart und liegt neben den Einstellungen
        string? real = Settings.FilePath; string dir = Directory.CreateTempSubdirectory("fabrik-ansichten").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "andere"));
            Settings.FilePath = Path.Combine(dir, "einstellungen.cfg"); Readouts.Choose(1, ["strom", "geld", "gibtesnicht"]); Readouts.View = 1;
            bool written = File.Exists(Path.Combine(dir, "ansichten.cfg"));
            Settings.FilePath = Path.Combine(dir, "andere", "einstellungen.cfg"); bool other = Readouts.View == 0;
            Settings.FilePath = Path.Combine(dir, "einstellungen.cfg");
            Check("Neu geladen ist alles wieder da, Unbekanntes fällt weg", written && other && Readouts.View == 1 && Readouts.Chosen(1).SequenceEqual(["strom", "geld"]));
        }
        finally { Settings.FilePath = real; Directory.Delete(dir, true); }
        await Frames(3);
    }

    /// <summary>Plätze leeren, drei Belegungen, Lieblinge.</summary>
    async Task BuildBars(Hud hud, Func<string, Task> picture)
    {
        Vector2 Slot(int i) => Main.SlotRect(i).GetCenter();
        string Bar() => string.Join(",", Sim.Bar.Select(k => k == World.Empty ? "-" : $"{k}"));
        var open = new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 480);
        Layouts.Forget(); Sim.SecondStageSeen = true; long coal = Sim.CoalMined; Sim.CoalMined = 300; await Press(Key.Space); await Frames(3); // angehalten, sonst zählt die Mine weiter
        string first = Bar();
        Check($"Ohne eigene Belegung liegt da, was der Spielstand hat ({first})", hud.BarSet == 0 && first == "Belt,Miner,Plant,Cable,Pole,-,-,-" && Layouts.Of("leiste1") == null);
        await DragTo(Slot(2), Slot(2) + new Vector2(0, -60) * Settings.UiScale / 100f); Check("Knapp daneben, noch auf der Leiste, bleibt alles", Bar() == first);
        await DragTo(Slot(2), open);
        Check($"Herausgezogen ist der Platz leer ({Bar()})", Bar() == "Belt,Miner,-,Cable,Pole,-,-,-" && Main.Tool == Tool.None);
        Move(hud.SetRect(1).GetCenter()); await Frames(3); Check("Die Knöpfe daneben sagen, was sie tun", FindLabelWith("Belegung 2") != null || FindLabelWith("schaltet weiter") != null);
        await Click(hud.SetRect(1).GetCenter()); await Frames(3);
        Check("Die zweite Belegung beginnt wie die erste", hud.BarSet == 1 && Bar() == "Belt,Miner,-,Cable,Pole,-,-,-");
        await DragTo(Slot(0), open); await DragTo(Slot(4), Slot(7)); await picture("belegung-2");
        Check($"Umsortiert ({Bar()})", Bar() == "-,Miner,-,Cable,-,-,-,Pole");
        await Press(Settings.KeyOf(Act.NextBar)); await Press(Settings.KeyOf(Act.NextBar)); await Frames(3);
        Check($"Zweimal die Taste: wieder die erste, wie man sie verlassen hat ({hud.BarSet}: {Bar()})", hud.BarSet == 0 && Bar() == "Belt,Miner,-,Cable,Pole,-,-,-");
        await Click(hud.SetRect(1).GetCenter()); await Frames(3);
        Check("Und die zweite auch", hud.BarSet == 1 && Bar() == "-,Miner,-,Cable,-,-,-,Pole");

        // Was gesperrt ist, kommt auf seinen Platz, sobald es frei ist
        Layouts.Set("leiste3", ["Mill", "-", "Belt", "GibtEsNicht", "Belt", "-", "-", "-"]);
        await Click(hud.SetRect(2).GetCenter()); await Frames(3);
        Check($"Gesperrtes, Doppeltes und Unbekanntes bleibt leer ({Bar()})", Bar() == "-,-,Belt,-,-,-,-,-");
        await DragTo(Slot(2), Slot(3)); await Frames(2);
        Check("Umsortieren vergisst Gesperrtes nicht", Layouts.Of("leiste3")!.SequenceEqual(["Mill", "-", "-", "Belt", "-", "-", "-", "-"]));
        Sim.CoalMined = Math.Max(coal, MillRules.CoalToUnlock); await Frames(3);
        Check($"Frei geworden liegt es auf seinem Platz ({Bar()})", Bar() == "Mill,-,-,Belt,-,-,-,-");

        // Beim Laden gewinnt der Spielstand
        var before = Main.Sim; string save = SaveGame.Write(Sim); int version = Layouts.Version;
        await Click(hud.SetRect(1).GetCenter()); await Frames(2);
        var loaded = SaveGame.Read(save); ulong sum = loaded.Checksum(); Main.Sim = loaded; version = Layouts.Version; await Frames(4);
        Check($"Nach dem Laden liegt da, was im Spielstand steht, und die passende Belegung leuchtet ({hud.BarSet}: {Bar()})", Bar() == "Mill,-,-,Belt,-,-,-,-" && hud.BarSet == 2 && Layouts.Version == version && loaded.Checksum() == sum);
        // Ein anderes Spiel mit anderer Leiste: Keine Belegung leuchtet, Umsortieren lässt die gemerkten in Ruhe, und jede ist noch zu haben
        string[] mine = ["Pole", "Cable", "Plant", "Miner", "Belt", "-", "Turbine2", "-"];
        Layouts.Forget(); Layouts.Set("leiste1", mine); Layouts.Set("leiste2", ["Pole", "Cable", "-", "Miner", "Belt", "-", "-", "-"]);
        async Task Load(string json) { Main.Sim = SaveGame.Read(json); await Frames(4); }
        await Load(save);
        Check($"Ein fremder Spielstand: keine Belegung leuchtet ({hud.BarSet})", hud.BarSet == -1 && Bar() == "Mill,-,-,Belt,-,-,-,-");
        await DragTo(Slot(3), Slot(5)); await Press(Settings.KeyOf(Act.NextBar)); await Frames(3);
        Check($"Danach holt die Taste die eigene, und nichts davon ist verloren ({Bar()})", hud.BarSet == 0 && Bar() == "Pole,Cable,Plant,Miner,Belt,-,-,-" && Layouts.Of("leiste1")!.SequenceEqual(mine) && Layouts.Of("leiste3") == null);
        string own = SaveGame.Write(Sim);
        await Click(hud.SetRect(1).GetCenter()); await Frames(2); string fewer = SaveGame.Write(Sim);
        await Load(own); bool one = hud.BarSet == 0; await Load(fewer);
        Check($"Zwei ähnliche Belegungen: Nach dem Laden leuchtet jedes Mal die richtige ({one}, {hud.BarSet})", one && hud.BarSet == 1);
        await Load(own); await DragTo(Slot(0), Slot(5)); await DragTo(Slot(5), open); await Frames(3);
        Check($"Umgelegt und dann herausgezogen: Es kommt nicht zurück ({Bar()})", Bar() == "-,Cable,Plant,Miner,Belt,-,-,-" && Layouts.Of("leiste1")![6] == "Turbine2");
        Layouts.Set("leiste1", ["-", "Cable", "Plant", "Miner", "Belt", "-", "Mill", "-"]); Sim.CoalMined = 300; await Load(SaveGame.Write(Sim)); bool waits = Bar().EndsWith("Belt,-,-,-");
        Sim.CoalMined = MillRules.CoalToUnlock; await Frames(3);
        Check($"Auch nach dem Laden kommt Gesperrtes auf seinen Platz, sobald es frei ist ({Bar()})", waits && Sim.Bar[6] == EntityKind.Mill);
        Sim.CoalMined = 300; await Frames(3); Main.Select(Tool.None); await Press(Key.Key7); await Frames(2);
        Check("Was wieder gesperrt ist, behält den Platz, kommt aber nicht in die Hand", Sim.Bar[6] == EntityKind.Mill && Main.Tool == Tool.None);
        Move(Slot(6)); await Frames(3); await picture("leiste-gesperrt"); Check($"Beim Draufzeigen steht, was fehlt ({Main.TipText.Trim()})", Main.TipText.Contains("Kohle abgebaut"));
        Main.Sim = before; Layouts.Forget(); await Frames(3);

        // Lieblinge
        await Press(Key.B); await Frames(4);
        Check("Ohne Lieblinge gibt es auch ihre Gruppe nicht", FindLabelWith("Anklicken baut gleich") != null && GroupButton("Lieblinge") == null);
        Move(CardAt("Kohlemühle")); await Frames(3); await picture("katalog-stern");
        await Click(hud.StarRect(EntityKind.Mill).GetCenter()); await Frames(3);
        Check("Der Stern legt eine Gruppe ganz oben an, der Katalog bleibt offen", GroupButton("Lieblinge") is { } top && top.GetGlobalRect().Position.Y < GroupButton("Rohstoffe")!.GetGlobalRect().Position.Y && Main.Tool == Tool.None);
        await Click(GroupButton("Verbindungen")!.GetGlobalRect().GetCenter()); await Frames(3);
        Move(CardAt("Förderband")); await Frames(2); await Click(hud.StarRect(EntityKind.Belt).GetCenter()); await Frames(2);
        await Click(GroupButton("Lieblinge")!.GetGlobalRect().GetCenter()); await Frames(3); await picture("lieblinge");
        Check("In der Gruppe stehen nur die Lieblinge", CardOf("Kohlemühle") != null && CardOf("Förderband") != null && CardOf("Mine") == null);
        await DragTo(CardAt("Kohlemühle"), Slot(6)); Check("Auch von dort geht es in die Leiste", Sim.Bar[6] == EntityKind.Mill);
        foreach (var k in new[] { EntityKind.Mill, EntityKind.Belt }) { Move(CardAt(Catalog.Of(k).Name)); await Frames(2); await Click(hud.StarRect(k).GetCenter()); await Frames(3); }
        Check("Ohne den letzten Stern steht wieder die erste Gruppe da", GroupButton("Lieblinge") == null && CardOf("Mine") != null);
        await Press(Key.Escape); await Press(Key.Space); Sim.CoalMined = Math.Max(coal, MillRules.CoalToUnlock); Layouts.Forget(); await Frames(3);

        Button? GroupButton(string name) => GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == T(name) && b.ToggleMode);
    }

    /// <summary>Jedes Gebäude und jede Forschung hat einen Artikel, jeder Verweis führt zu einem, Verborgenes fehlt, Schließen führt zurück.</summary>
    async Task ReadLexicon(Hud hud, Func<string, Task> picture)
    {
        var all = Lexicon.All;
        var without = Catalog.Items.Select(i => (Lexicon.Link)i.Kind).Concat(ResearchTree.All.Select(t => (Lexicon.Link)t.Tech)).Where(l => Lexicon.Of(l) == null).Select(l => l.Id).ToList();
        Check($"Jedes Gebäude und jede Forschung hat einen Artikel ({all.Count} zusammen{(without.Count > 0 ? ", es fehlen " + string.Join(", ", without) : "")})", without.Count == 0);
        var lost = all.SelectMany(a => a.See.Where(l => Lexicon.Of(l) == null).Select(l => $"{a.Id} zu {l.Id}")).ToList();
        Check($"Jeder Verweis führt zu einem Artikel ({string.Join(", ", lost)})", lost.Count == 0 && all[0].Id == "staedte");
        Check("Kein Artikel steht doppelt da", all.Select(a => a.Id).Distinct().Count() == all.Count);

        // Was es noch nicht gibt, fehlt ganz. Die Titel, nach denen gesucht wird, sind die ganzen Namen
        bool stage = Sim.SecondStageSeen; Sim.SecondStageSeen = false;
        var open = all.Where(a => a.Visible(Sim)).ToList(); var shut = all.Except(open).Where(a => a.Building != null).ToList();
        var told = open.SelectMany(a => a.Text(Sim).OfType<string>().SelectMany(t => shut.Where(h => System.Text.RegularExpressions.Regex.IsMatch(t, $@"\b{h.Title()}")).Select(h => $"{a.Id} nennt {h.Id}"))).Distinct().ToList();
        Check($"Kein offener Artikel nennt ein verborgenes Gebäude ({open.Count} offen, {shut.Count} verborgen{(told.Count > 0 ? ": " + string.Join(", ", told) : "")})", told.Count == 0 && shut.Count > 0);
        Check($"Kein Artikel ist leer oder zu lang ({all.Max(a => string.Join(' ', a.Text(Sim).OfType<string>()).Split(' ').Length)} Wörter höchstens)", all.All(a => a.Text(Sim).OfType<string>().ToList() is { Count: > 0 } t && t.All(p => p.Trim().Length > 0) && string.Join(' ', t).Split(' ').Length <= 170));
        List<string> Sight(bool cameras) => Sim.With(Tech.Cameras, cameras, w => Lexicon.Of("sicht")!.Text(w).OfType<string>().ToList());
        Check("Der Artikel zur Sicht erklärt Kameras erst, wenn man sie hat", Sight(false).Count == 1 && Sight(true).Count == 4);
        Sim.SecondStageSeen = stage; await Frames(3);

        // Wege hinein und zurück
        var far = new Vector2(GetViewport().GetVisibleRect().Size.X / 2, 500);
        hud.ShowDetail(Sim.Miners[0]); await Frames(4); await picture("werte-buch");
        await Click(hud.BookOnDetail.GetCenter()); await Frames(4);
        Check($"Der Buchknopf am Gebäude schlägt seinen Artikel auf ({hud.ReadingOf})", hud.ReadingOf == "Miner" && hud.OpenWindows.SequenceEqual(["Lexikon"]) && FindExact("Mine") != null);
        await picture("lexikon");
        await Press(Key.Escape); await Frames(4);
        Check("Esc führt zurück zu den Werten", hud.ReadingOf == null && hud.OpenWindows.SequenceEqual(["Werte"]));
        hud.ShowDetail(null); await Press(Key.B); await Frames(4);
        Move(CardAt("Kohlemühle")); await Frames(3); await Click(hud.BookRect(EntityKind.Mill).GetCenter()); await Frames(4);
        Check("Das Buch auf der Katalogkarte auch", hud.ReadingOf == "Mill" && Main.Tool == Tool.None);
        var link = Lexicon.Of(EntityKind.Mill)!.See.Select(l => Lexicon.Open(Sim, l)).OfType<Lexicon.Article>().First();
        await Click(GetTree().Root.FindChildren("*", "HFlowContainer", true, false).OfType<HFlowContainer>().Last(f => f.IsVisibleInTree()).GetChild<Button>(0).GetGlobalRect().GetCenter()); await Frames(4);
        Check($"Ein Verweis führt weiter ({hud.ReadingOf})", hud.ReadingOf == link.Id);
        await Click(hud.LexiconBack.GetCenter()); await Frames(3);
        Check("Der Pfeil zurück", hud.ReadingOf == "Mill" && hud.LexiconBack == default);
        await Press(Key.Escape); await Frames(4);
        Check("Schließen führt zurück in den Katalog", hud.OpenWindows.SequenceEqual(["Baukatalog"]));
        await Press(Key.Escape); await Frames(2);
        await Press(Settings.KeyOf(Act.Lexicon)); await Frames(4);
        Check($"Die Taste öffnet es auch so ({hud.ReadingOf})", hud.ReadingOf == "staedte"); await picture("lexikon-staedte");
        Move(far); var zoom = Main.CameraZoom; Mouse(far, MouseButton.WheelDown, true); await Frames(5); Check("Das Mausrad blättert, statt zu zoomen", Main.CameraZoom == zoom);
        await Press(Key.B); await Frames(4); Check("Ein anderes Fenster löst es ab, ohne dass etwas zurückkommt", hud.OpenWindows.SequenceEqual(["Baukatalog"]));
        await Press(Key.Escape); await Frames(3);

        // Aus der Forschung und aus den Verträgen: ein Klick hinein, Schließen führt zurück
        bool labs = Sim.LabsFree; Sim.LabsFree = true;
        var vague = ResearchTree.All.Where(t => Lexicon.Of(Lexicon.About(t.Tech)) == null).Select(t => t.Id).ToList();
        Check($"Zu jeder Forschung steht fest, welcher Artikel sie erklärt ({string.Join(", ", vague)})", vague.Count == 0);
        hud.ToggleResearch(); await Frames(4);
        var tree = GetTree().Root.FindChildren("*", "", true, false).OfType<ResearchWindow>().First();
        foreach (var tech in new[] { Tech.HighVoltage, Tech.Cameras })
        {
            tree.Pick(null, (int)tech); await Frames(3); if (tech == Tech.Cameras) await picture("forschung-buch");
            await Click(tree.BookRect.GetCenter()); await Frames(4);
            Check($"Das Buch in der Forschung erklärt, worum es geht ({tech}: {hud.ReadingOf})", hud.ReadingOf == Lexicon.About(tech).Id && hud.OpenWindows.SequenceEqual(["Lexikon"]));
            await Press(Key.Escape); await Frames(4);
            Check("  und zurück zur selben Stufe", hud.OpenWindows.SequenceEqual(["Forschung"]) && FindExactLabel(ResearchTree.Of(tech).Name) != default);
        }
        tree.Pick(null, (int)Tech.Crystals); await Frames(3);
        Check("Wo es noch nichts zu lesen gibt, fehlt das Buch", tree.BookRect == default);
        await Press(Key.Escape); await Frames(3); Sim.LabsFree = labs;
        var asker = Sim.Cities[0]; bool offered = asker.Offered; asker.Offered = true;
        await Press(Settings.KeyOf(Act.Contracts)); await Frames(4);
        if (hud.OpenWindows.SequenceEqual(["Verträge"]))
        {
            await Click(GetTree().Root.FindChildren("*", "", true, false).OfType<ContractsWindow>().First().BookRect.GetCenter()); await Frames(4);
            Check($"Das Buch bei den Verträgen ({hud.ReadingOf})", hud.ReadingOf == "vertraege"); await picture("lexikon-vertraege");
            await Press(Key.Escape); await Frames(4); Check("  und zurück zu ihnen", hud.OpenWindows.SequenceEqual(["Verträge"]));
            await Press(Key.Escape); await Frames(3);
        }
        else Check("Die Verträge lassen sich öffnen", false);
        asker.Offered = offered;

        // Alle Artikel einmal aufgeschlagen: nichts ragt hinaus
        foreach (int ui in new[] { 125, 100 })
        {
            Settings.SetUiScale(ui); await Frames(3); var wide = new List<string>();
            foreach (var a in all) { hud.ReadAbout(a.Id); await Frames(1); if (hud.ReadingOf == a.Id && !hud.LexiconFits) wide.Add(a.Id); }
            Check($"{ui} %: Kein Artikel ist breiter als die Seite ({string.Join(", ", wide)})", wide.Count == 0); await picture($"lexikon-{ui}");
            hud.CloseWindow(); await Frames(3);
        }
    }

    /// <summary>Die Frage beim Flächenabriss steht neben jeder Ecke des Bildes ganz im Bild und auf keiner der drei Leisten.</summary>
    async Task ClearingBesideBars(string size, Func<string, Task> look)
    {
        var hud = Main.Hud; var bad = new List<string>(); int asked = 0;
        Main.Select(Tool.Demolish); await Frames(2);
        var screen = GetViewport().GetVisibleRect().Size; var there = Main.GetCanvasTransform().AffineInverse(); var me = new Vector2I((int)Sim.Player.X, (int)Sim.Player.Y);
        async Task Ask(string name, Vector2I from, Vector2I to, bool picture)
        {
            Main.MarkArea(from, to); await Frames(3);
            if (!Main.ClearingAsks) return;
            await Until(() => hud.ClearingKnown, 15); await Frames(2); asked++;
            var box = hud.ClearingRect; var room = new Rect2(Vector2.Zero, screen / (Settings.UiScale / 100f));
            if (!room.Encloses(box)) bad.Add($"{name} ragt aus dem Bild ({box})");
            foreach (var (bar, r) in new[] { ("Leiste oben", hud.InfoRect), ("Knöpfe", hud.CornerRect), ("Bauleiste", hud.BarRect) }) if (r.Intersects(box)) bad.Add($"{name} auf {bar} ({box})");
            if (picture) await look($"{size} abriss {name}");
            Main.DropClearing(); await Frames(1);
        }
        foreach (var (name, at) in new[] { ("links oben", new Vector2(0.02f, 0.02f)), ("rechts oben", new Vector2(0.9f, 0.02f)), ("links unten", new Vector2(0.02f, 0.9f)), ("rechts unten", new Vector2(0.9f, 0.9f)) })
        {
            var cell = WorldView.ToCell(there * (screen * at)); var put = new List<Vector2I>();
            for (int i = 0; i < 25 && put.Count < 4; i++) { var c = cell + new Vector2I(i % 5, i / 5); if (Sim.TryPlace(EntityKind.Cable, c.X, c.Y, Dir.East)) put.Add(c); }
            await Ask(name, cell, cell + new Vector2I(4, 4), false);
            foreach (var c in put) Sim.Remove(c.X, c.Y);
        }
        await Ask("alles", me - new Vector2I(31, 31), me + new Vector2I(31, 31), true);
        Main.Select(Tool.None); await Frames(2);
        Check($"{size} %: Die Frage beim Flächenabriss liegt auf keiner Leiste ({asked} Stellen{string.Concat(bad.Select(b => ", " + b))})", bad.Count == 0 && asked >= 3);
    }
}
