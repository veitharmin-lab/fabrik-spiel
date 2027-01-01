using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// --playtest=bedienung[,ORDNER]: obere Leiste mit ihren Ansichten. Mit Ordner entstehen Bilder.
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
}
