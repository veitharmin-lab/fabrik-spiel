using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// --playtest=stadt[,ORDNER] mit --karte=2,wiese: Was das Fenster einer Stadt sagt, in jeder Lage. Mit Ordner entsteht von jeder Lage ein Bild.
public partial class DevTools
{
    /// <summary>Stellt so viele Kraftwerke direkt an die Anschlüsse dieser Stadt. Sie laufen, solange _refuel an ist.</summary>
    void PlantsAt(City c, int count, int skip = 0)
    {
        foreach (var s in c.Layout.Sockets.Skip(skip))
        {
            if (count == 0) return;
            int x = c.X + s.X, y = c.Y + s.Y;
            var (px, py) = s.Dir switch { Dir.East => (x + 1, y - 1), Dir.West => (x - 4, y - 1), Dir.South => (x - 1, y + 1), _ => (x - 1, y - 4) };
            if (Sim.TryPlace(EntityKind.Plant2, px, py, s.Dir.Opposite())) count--;
        }
    }
    void PlantsAway(City c) { foreach (var p in Sim.Plants.Where(p => new Rect2I(c.X, c.Y, c.Layout.Width, c.Layout.Height).Grow(6).HasPoint(new Vector2I(p.X, p.Y))).ToList()) Sim.Remove(p.X, p.Y); }
    void Advance(int ticks) { for (int i = 0; i < ticks; i++) { Refuel(Sim); Sim.Step(); } }

    async Task PlaytestCity(string? to)
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; _refuel = true; await Frames(3);
        int pictures = 0;
        // Gezeichnet wird nur für die Bilder, sonst dauert es ohne Grafikkarte Minuten. Braucht --fixed-fps 60. Kommen einmal Partikel auf der Grafikkarte ins Spiel, muss das wieder weg.
        if (to != null) RenderingServer.RenderLoopEnabled = false;
        async Task Picture(string name) { if (to == null) return; RenderingServer.RenderLoopEnabled = true; await Snap($"{to}/{++pictures:00}-{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        City Of(string type) => Sim.Cities.First(c => c.Type.Id == type);
        bool Has(string part) => Shows(T(part));
        // findet auch auf Englisch, dort beginnen die Zeilen groß
        bool Shows(string text) => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        string Mw(int kw) => Units.Power(kw);
        string Percent(int n) => T($"{n} %");

        // Fenster öffnen, prüfen, dass es ganz auf den Schirm passt, und ein Bild machen
        async Task Look(string name, City c, Action? check = null)
        {
            (Sim.Player.X, Sim.Player.Y) = (c.X + c.Layout.Width / 2f, c.Y + c.Layout.Height + 2); (Sim.Player.PrevX, Sim.Player.PrevY) = (Sim.Player.X, Sim.Player.Y);
            await Frames(3); Main.Hud.ShowDetail(c); await Frames(4);
            var panel = Main.Hud.FindChildren("*", "", true, false).OfType<DetailPanel>().First(p => p.IsVisibleInTree()).GetGlobalRect(); var all = Main.Hud.GetViewport().GetVisibleRect();
            Check($"{name}: Das Fenster passt auf den Schirm ({panel.Size.X:0} x {panel.Size.Y:0})", panel.End.Y <= all.End.Y && panel.Position.X >= 0 && panel.Size.X < 437);
            check?.Invoke();
            await Picture(name);
            Main.Hud.ShowDetail(null); await Frames(2);
        }

        Sim.Wet = false; // hier geht es nicht ums Wasser, die Kraftwerke stehen ohne Pumpen da
        Sim.Money = 1_000_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock; Main.View.TimeOfDay = 0.3f;
        var home = Sim.Cities[0]; home.SetSteps(home.MaxSteps); PlantsAt(home, 9); Advance(20);

        var centre = Of("rechenstadt"); centre.SetSteps(centre.MaxSteps / 4);
        await Look("ohne-kabel", centre, () => Check($"Ohne Kabel steht da nur das Kabel, und wie weit der freie Strom reicht ({Mw(centre.NetSpareKw)} frei)", centre.Ahead(Sim)!.Value.Need == LevelNeed.Cable && Has("Es kommt noch kein Kabel an.") && Shows(Mw(centre.NetSpareKw)) && centre.NetSpareKw > 0));
        while (Sim.LevelOf(Upgrade.Plant2) < 6 && Sim.TryBuy(Upgrade.Plant2)) { }
        while (Sim.LevelOf(Upgrade.CableCapacity) < 8 && Sim.TryBuy(Upgrade.CableCapacity)) { }
        PlantsAt(centre, 4); Advance(60);
        var next = centre.Ahead(Sim)!.Value;
        Check("Sobald zwei Städte am Netz sind, gibt es Labore", Sim.LabsFree);
        await Look("waechst", centre, () =>
        {
            Check($"Zum nächsten Level stehen Mehrverbrauch ({Mw(next.MoreKw)}), Zahlung ({next.Once} $) und Mehreinnahmen da", Has("mehr Strom") && Has("zahlt einmalig") && Has("zahlt auf Dauer mehr") && Shows($"{centre.Ahead(Sim)!.Value.MorePerMinute:N0}"));
            Check("Und was sie den Laboren bringt, jetzt und dann", Shows(Percent(5 * (centre.Level - 1))) && Shows(Percent(5 * centre.Level)));
        });
        PlantsAway(centre); PlantsAt(centre, 2); centre.SetSteps(centre.MaxSteps * 30 / 100); Advance(60);
        for (int i = 0; i < 400 && centre.Ahead(Sim) is { Need: LevelNeed.None }; i++) Advance(100);
        await Look("strom-verteilt", centre, () => Check($"Ist der Strom verteilt, steht da, wie viel noch her muss ({centre.Ahead(Sim)!.Value.Need}, {Mw(centre.Ahead(Sim)!.Value.LacksKw)})", centre.Ahead(Sim)!.Value.LacksKw > 0 && Shows(Units.AtLeast(centre.Ahead(Sim)!.Value.LacksKw))));
        centre.SetSteps(centre.MaxSteps * 60 / 100); Advance(30);
        await Look("dunkel", centre, () => Check("Im Dunkeln steht, wie viel fehlt, und der Vorteil ruht", centre.Ahead(Sim)!.Value.Need == LevelNeed.Light && Shows(Mw(centre.DemandKw - centre.SuppliedKw)) && Shows(T("{0}, ruht gerade").Replace("{0}", Percent(5 * (centre.Level - 1))))));

        var works = Of("industriestadt"); works.SetSteps(works.MaxSteps / 5); PlantsAt(works, 4); Advance(40);
        await Look("ohne-kohle", works, () => Check("Industriestadt: Es fehlt Kohle, nicht Strom", works.Ahead(Sim)!.Value.Need == LevelNeed.Coal && Has("Es fehlt Kohle, sie kommt per Band.") && Has("mehr Kohle") && Has("Kohle bis dahin")));
        var spa = Of("kurort"); spa.SetSteps(spa.MaxSteps / 5); PlantsAt(spa, 3); Advance(40);
        await Look("schornstein", spa, () => Check("Kurort: Es liegt am Schornstein, nicht am Strom", spa.Ahead(Sim)!.Value.Need == LevelNeed.Air && Shows(Units.Length(spa.SmokeRadius))));
        var homes = Of("wohnstadt"); homes.SetSteps(homes.MaxSteps / 3); PlantsAt(homes, 4); Advance(40);
        await Look("wohnstadt", homes, () => Check("Die Wohnstadt verspricht den Laboren nichts", !Has("macht Labore schneller") && Has("mehr Strom")));

        // Fertig: kein nächstes Level, dafür der Nutzen, auch beim Draufzeigen
        PlantsAway(centre); PlantsAt(centre, 9); centre.SetSteps(centre.MaxSteps); Advance(60);
        await Look("fertig", centre, () => Check("Fertige Stadt: kein nächstes Level, aber der Nutzen", !Has("mehr Strom") && Has("bringt dir gerade") && Shows(Percent(5 * (centre.MaxLevel - 1)))));
        var tip = Main.Hud.TipFor(centre); var poor = Main.Hud.TipFor(homes);
        Check("Draufzeigen auf die fertige Stadt: Bedarf, Einnahmen und Vorteil", centre.Lit && tip.Pairs is { Length: 2 } && tip.Next is var (_, value) && value == Percent(5 * (centre.MaxLevel - 1)));
        Check("Draufzeigen sonst: Bedarf jetzt, höchster Bedarf und das nächste Level", poor.Pairs is { Length: 2 } both && both[0].value == Mw(homes.DemandKw) && both[1].value == Mw(homes.PeakKw) && poor.Next != null);

        // Der Funkturm zeigt Level und Vorteil an der Stadt selbst
        CityLandmark? Tower(City c) => CityPart.Of(Sim, c).Select(p => CityLandmark.On(Sim, p)).SingleOrDefault(m => m != null);
        var full = Tower(centre);
        centre.SetSteps(centre.MaxSteps / 2); Advance(20); var half = Tower(centre); PlantsAway(centre); Advance(20); var dark = Tower(centre);
        centre.SetSteps(1); var none = Tower(centre);
        Check("Ihr Funkturm wächst mit dem Level, leuchtet nur bei vollem Licht und fehlt auf Level 1", full is { Light: not null } && half is { Light: not null } && half.Value.Tower.Source.Size.Y < full.Value.Tower.Source.Size.Y && dark is { Light: null } && none == null);
        Check("Andere Städte haben keinen", Sim.Cities.All(c => c.Perk == CityPerk.Labs || Tower(c) == null));
        PlantsAt(centre, 9); centre.SetSteps(centre.MaxSteps); Advance(60);

        // Auch eine fertige Stadt kann ihr Kabel verlieren
        PlantsAway(centre); Advance(40);
        await Look("kabel-weg", centre, () => Check("Fertig, aber ohne Kabel: Das Fenster sagt es", Has("Es kommt kein Kabel mehr an.") && Has("Zu wenig Strom")));
        Check("und das Draufzeigen auch", Main.Hud.TipFor(centre).Problem == T("kein Kabel"));
        PlantsAt(centre, 9); Advance(60);

        // Labor: Der Anteil der Rechenstädte steht dabei
        var plant = Sim.Plants.First(); bool placed = false;
        for (int r = 1; r < 14 && !placed; r++) for (int y = plant.Y - r; y <= plant.Y + 4 + r && !placed; y++) for (int x = plant.X - r; x <= plant.X + 4 + r && !placed; x++)
            if (Sim.Fits(EntityKind.Lab, x, y) && (Sim.PoleFor(x, y, 3) != null || Sim.TryPlace(EntityKind.Pole, x - 1, y - 1, Dir.East) && Sim.PoleFor(x, y, 3) != null)) placed = Sim.TryPlace(EntityKind.Lab, x, y, Dir.East);
        Sim.Do(CommandType.SetLabs, (int)LabMode.First); Advance(40);
        if (Sim.Labs.Count > 0)
        {
            Main.Hud.ShowDetail(Sim.Labs[0]); await Frames(4);
            Check($"Im Labor steht, was die Rechenstädte beitragen ({Sim.Labs[0].Power} % Strom)", Has("davon durch Rechenstädte"));
            await Picture("labor");
            Main.Hud.ShowDetail(null);
        }
        else Check("Ein Labor steht", false);
        // Die vollsten Fenster bei großer Schrift auf einem kleinen Schirm: nichts unter dem Rand, und der Satz zappelt nicht
        foreach (var (c, name) in new[] { (works, "ohne-kohle"), (centre, "dunkel") })
        {
            c.Contract = new() { Kw = 20_000, Price = 500, SignedAt = Sim.Tick };
            if (c == centre) { PlantsAway(c); PlantsAt(c, 2); c.SetSteps(c.MaxSteps * 60 / 100); }
            Advance(60); GetWindow().Size = new Vector2I(1280, 720); Settings.SetUiScale(125); await Frames(4);
            await Look($"{name}-gross", c);
            Settings.SetUiScale(100); GetWindow().Size = new Vector2I(1600, 900); c.Contract = null; await Frames(4);
        }
        // Die letzte Kohle: Mal ist es hell, mal dunkel. Das Fenster darf dabei nicht dauernd umbauen. Das Spiel ruht, nur diese Schleife rechnet, und jede Runde dauert, bis das Licht wirklich umspringt: So hängt nichts davon ab, wie schnell der Rechner ist
        bool paused = Main.Paused; if (!paused) Main.Do(Act.Pause);
        Main.Hud.ShowDetail(centre); var heights = new System.Collections.Generic.List<float>(); bool lit = centre.Lit; int flips = 0;
        for (int round = 0; round < 12; round++)
        {
            bool coal = !centre.Lit;
            for (int i = 0; i < 400 && centre.Lit != coal; i++)
            {
                foreach (var p in Sim.Plants) p.Coal = coal ? p.Spec.Capacity : 0;
                centre.SetSteps(centre.MaxSteps / 10); Sim.Step(); if (i % 8 == 0) await Frames(1);
            }
            await Frames(1); if (centre.Lit != lit) { lit = centre.Lit; flips++; }
            heights.Add(Main.Hud.FindChildren("*", "", true, false).OfType<DetailPanel>().First(p => p.IsVisibleInTree()).Size.Y);
        }
        if (!paused) Main.Do(Act.Pause);
        Check($"Flackert der Strom, bleibt das Fenster ruhig ({flips} Wechsel, {heights.Zip(heights.Skip(1)).Count(h => h.First != h.Second)} mal andere Höhe)", flips > 5 && heights.Zip(heights.Skip(1)).Count(h => h.First != h.Second) <= 2);
        Main.Hud.ShowDetail(null); await Frames(2);

        // Nachts ist mehr frei, aber nur bis zum Morgen: Ohne Kabel nennt das Fenster, was am Tag bleibt. Dafür laufen nur so viele Kraftwerke, dass es knapp ist
        var off = Sim.Plants.Select(p => (p.X, p.Y, p.Dir)).ToList(); foreach (var (x, y, _) in off) Sim.Remove(x, y);
        spa.SetSteps(1); homes.SetSteps(homes.MaxSteps / 2); PlantsAt(homes, homes.DayKw / Sim.MaxKwOf(EntityKind.Plant2) + 1); Advance(100);
        for (int i = 0; i < World.DayTicks / 100 && homes.LoadPercent != homes.Type.NightPercent; i++) Advance(100);
        await Look("nachts-ohne-kabel", spa, () => Check($"Nachts zählt ohne Kabel, was am Tag frei bleibt ({Mw(Sim.SpareByDayKw(spa))}, gerade {Mw(spa.NetSpareKw)})", Sim.SpareByDayKw(spa) is > 0 and var left && left < spa.NetSpareKw && Shows(Mw(left))));
        PlantsAway(homes); foreach (var (x, y, d) in off) Sim.TryPlace(EntityKind.Plant2, x, y, d);
        Advance(40);

        // Jede Stadtart auf drei Leveln, nur für die Bilder
        if (to != null)
        {
            Main.Hud.Visible = false;
            foreach (var c in Sim.Cities.DistinctBy(c => c.Type.Id))
                foreach (int level in new[] { 1, c.Perk == CityPerk.Labs ? 3 : 2, (c.MaxLevel + 1) / 2, c.MaxLevel }.Distinct())
                {
                    c.SetSteps(level == 1 ? 1 : c.MaxSteps * (level - 1) / (c.MaxLevel - 1) + 1); Advance(20);
                    (Sim.Player.X, Sim.Player.Y) = (c.X + c.Layout.Width / 2f, c.Y + c.Layout.Height / 2f); (Sim.Player.PrevX, Sim.Player.PrevY) = (Sim.Player.X, Sim.Player.Y);
                    Main.JumpTo(0.5f); await Frames(8); await Picture($"{c.Type.Id}-{c.Level}");
                    if (c.Perk == CityPerk.Labs) { Main.JumpTo(1.5f); await Frames(8); await Picture($"{c.Type.Id}-{c.Level}-nah"); }
                }
            Main.Hud.Visible = true;
        }
        _refuel = false; RenderingServer.RenderLoopEnabled = true;
    }
}
