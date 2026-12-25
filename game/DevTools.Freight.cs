using System;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public partial class DevTools
{
    /// <summary>Zum Ansehen: vier Bahnhöfe, einer je Richtung, mit Bändern voller Teile. Mit Komma folgen die Ticks, zum Beispiel --freight=laden,900.</summary>
    void BuildFreight(string what)
    {
        var p = what.Split(',');
        Sim.Money = 5_000_000; Sim.SecondStageSeen = true; Sim.Realm.RegionDone = true; Sim.Do(CommandType.RealmOpen, 0);
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind }) Sim.Learn(t);
        int x0 = 4, y0 = 4;
        if (Sim.Width > 100) (x0, y0) = (Sim.StartX - 15, Sim.StartY - 32); // auf einer echten Karte neben den Start
        Clear(x0 - 4, y0 - 4, Math.Min(Sim.Width, x0 + 36) - 1, Math.Min(Sim.Height, y0 + 30) - 1);
        Sim.TryPlace(EntityKind.Plant, x0 + 13, y0 + 12, Dir.East); Sim.TryPlace(EntityKind.Plant, x0 + 13, y0 + 16, Dir.East);
        int n = 0;
        foreach (var d in Enum.GetValues<Dir>())
        {
            int x = x0 + 5 + n % 2 * 16, y = y0 + 5 + n / 2 * 13; n++;
            Sim.TryPlace(EntityKind.Freight, x, y, d);
            int dx = -d.Dx(), dy = -d.Dy(); // dort hinten kommen die Bänder an
            if (p[0] == "leer") continue;
            for (int k = 0; k < 5; k++)
                for (int i = 1; i <= 4; i++)
                {
                    int ex = dx > 0 ? x + 5 : dx < 0 ? x - 1 : x + k, ey = dy > 0 ? y + 5 : dy < 0 ? y - 1 : y + k;
                    Sim.TryPlace(EntityKind.Belt, ex + dx * (i - 1), ey + dy * (i - 1), d);
                }
        }
        foreach (var (x, y) in new[] { (11, 3), (11, 11), (19, 11), (11, 17), (19, 17), (27, 11), (3, 11), (11, 24) }) Sim.TryPlace(EntityKind.Pole, x0 + x, y0 + y, Dir.East);
        var kinds = p[0] switch { "stahl" => [ItemType.Steel], "blatt" => [ItemType.Blade], "zelle" => [ItemType.Cell], _ => FreightRules.Parts.Select(q => q.Item).ToArray() };
        int ticks = p.Length > 1 ? int.Parse(p[1]) : 900;
        for (int i = 0; i < ticks; i++)
        {
            foreach (var plant in Sim.Plants) plant.Coal = plant.Spec.Capacity;
            if (p[0] != "leer" && i % 10 == 0) FeedBelts(kinds, i / 10);
            Sim.Step();
        }
        GD.Print($"Bahnhöfe {Sim.FreightYards.Count}: {string.Join(", ", Sim.FreightYards.Select(f => $"{f.Dir} {f.Filled * 100:0} % Strom {f.Power}, Züge {f.Trains}, Weg {f.Trip}"))}, Lager {Sim.Realm.Depot.Value} $");
    }

    /// <summary>Baupläne mit einem Bahnhof je Richtung, danach der Katalog. Mit „gesperrt“ steht dort der Bahnhof, bevor es das Land gibt.</summary>
    async Task FreightPlans(string what)
    {
        int w = Sim.Width;
        if (what == "gesperrt") { Sim.Realm.RegionDone = true; Sim.SecondStageSeen = true; Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Verbindungen").GetGlobalRect().GetCenter()); return; }
        BuildFreight("laden,20"); Sim.BlueprintsFree = true;
        foreach (var f in Sim.FreightYards) Sim.Do(CommandType.SaveBlueprint, (f.Y - 3) * w + f.X - 3, (f.Y + 7) * w + f.X + 7);
        await Frames(3); Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); Move(new Vector2(700, 60)); await Frames(5);
    }

    /// <summary>Legt Teile auf die äußeren Bandstücke, die auf einen Bahnhof zulaufen.</summary>
    void FeedBelts(ItemType[] kinds, int turn)
    {
        int k = 0;
        foreach (var b in Sim.Belts.ToArray())
        {
            int dx = b.Dir.Dx(), dy = b.Dir.Dy();
            if (Sim.At(b.X - dx, b.Y - dy) is Belt || Sim.At(b.X + dx * 4, b.Y + dy * 4) is not FreightYard) continue;
            b.TryInsert(Sim, kinds[(turn / 4 + k++) % kinds.Length], b.Dir.Opposite(), 0, 0);
        }
    }

    /// <summary>Von „kommt mit der Landkarte“ bis zu Zügen, die das Lager füllen, und dem Bau auf der Karte, den es mitbezahlt.</summary>
    async Task PlaytestFreight()
    {
        var old = Sim;
        World Fresh() => new(old.Width, old.Height, 1, null, [City.Square(old.City.X, old.City.Y, CityPlans.Roll(1, 1)[0])]) { Money = 5_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        var w = Fresh();
        Main.Sim = w; Main.Saving = false;
        Clear(0, 0, w.City.X - 2, w.Height - 1);
        async Task Group(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact(name).GetGlobalRect().GetCenter()); await Frames(3); }
        await Frames(3); await Group("Verbindungen");
        Check("Am Anfang ist vom Güterbahnhof nichts zu sehen", FindLabel("Strommast") != null && FindLabel("Güterbahnhof") == null);
        w.Realm.RegionDone = true; await Frames(3); await Group("Verbindungen");
        Check("Mit der fertigen Region steht er gesperrt da, mit dem Grund", FindLabel("Güterbahnhof") != null && FindLabel("Kommt mit der Landkarte") != null);
        await Reveal("Güterbahnhof"); await Click(CardAt("Güterbahnhof")); await Frames(2);
        Check("Gesperrt nimmt man ihn nicht in die Hand", Main.KindOf(Main.Tool) != EntityKind.Freight);
        w.Do(CommandType.RealmOpen, 0); await Frames(3); await Group("Verbindungen");
        var cards = Cards();
        Check($"Mit der Landkarte ist er frei, alle Werte stehen auf ihrer Karte ({cards.Count} Zeilen{string.Join("", cards.Where(c => !c.card.Encloses(c.text)).Select(c => $", {c.text} in {c.card}"))})", FindLabel("Kommt mit der Landkarte") == null && cards.Count > 4 && cards.All(c => c.card.Encloses(c.text)));
        await Reveal("Güterbahnhof"); await Click(CardAt("Güterbahnhof")); await Frames(3);
        Check("Er liegt in der Hand", Main.KindOf(Main.Tool) == EntityKind.Freight);
        long money = w.Money; await Place(EntityKind.Freight);
        Check("Er kostet 25.000 $, gleich wieder abgerissen gibt es alles zurück", w.CostOf(EntityKind.Freight) == 25_000 && w.Money == money && w.FreightYards.Count == 0);
        int px = (int)w.Player.X, py = (int)w.Player.Y;
        Move(Screen(px + 4, py)); await Frames(3);
        Check($"Vorschau mit kurzer Karte {Main.TipRect.Size}", Main.TipRect.Size is { X: > 0, Y: < 104 } && FindLabel("nimmt Teile von hinten") != null && FindLabel("kein Strommast in der Nähe") != null);
        for (int i = 0; i < 4; i++) { await Press(Key.R); await Frames(1); }
        await Press(Key.Q); await Frames(2);

        w.TryPlace(EntityKind.Freight, px + 2, py - 2, Dir.East); await Frames(2);
        await Look(w.FreightYards[0], "kein Mast in der Nähe");
        Main.OpenOverview(Overview.Page.Power); await Frames(3);
        Check("Mit dem ersten Bahnhof gibt es den Reiter Lager", TryButton("Lager") != null);
        await Press(Key.Escape); w.Remove(px + 2, py - 2); await Frames(2);
        Main.OpenOverview(Overview.Page.Power); await Frames(3);
        Check("Ohne Bahnhof und Lager gibt es ihn nicht", TryButton("Lager") == null);
        await Press(Key.Escape); await Frames(2);

        Main.Sim = w = Fresh(); await Frames(3);
        BuildFreight("laden,500"); await Frames(3);
        Check($"Vier Bahnhöfe, {w.FreightYards.Sum(f => f.Trains)} Züge, Lager {w.Realm.Depot.Value} $", w.FreightYards.Count == 4 && w.FreightYards.All(f => f.Trains >= 1 && f.Power == 100) && w.Realm.Depot.Value > 100_000);
        foreach (var f in w.FreightYards.ToArray()) await Look(f);
        Check($"Kurze Karte und Fenster stimmen bei {_looked} Bahnhöfen", _looked == 4);

        // Zug fährt sichtbar ab und kommt wieder, im Menü steht alles still
        var yard = w.FreightYards[0];
        Main.LookBy(WorldView.CellCenter(yard.X + 2, yard.Y + 2) - Main.View.PositionOf(w.Player)); await Frames(2);
        void Feed() { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; FeedBelts([ItemType.Steel], (int)w.Tick); }
        int trains = yard.Trains; bool away = false, loading = false;
        for (double t = 0; t < 60 && !(away && yard.Trains > trains && !yard.Away && yard.Loaded > 0); t += 0.05) { Feed(); away |= yard.Away; loading |= yard.Working; await Wait(0.05); }
        Check($"In Echtzeit lädt er, fährt ab und kommt wieder (lädt {loading}, fährt {away}, Züge {trains} und {yard.Trains}, beladen {yard.Loaded}, wartet {yard.Waited})", away && loading && yard.Trains > trains);
        await Press(Key.Escape); await Frames(3); int trip = yard.Trip, waited = yard.Waited; await Wait(0.5);
        Check("Im Menü steht der Zug still", Main.Stopped && yard.Trip == trip && yard.Waited == waited);
        await Press(Key.Escape); await Frames(2);

        // Detailansicht, dann der Knopf zum Verlauf
        await Click(Screen(yard.X + 2, yard.Y + 2)); await Frames(3);
        Check("Detailansicht zeigt Zug und Lager", FindLabel("Lager der Firma") != null && FindLabel("zusammen wert") != null && FindLabel("Rotorblätter") != null);
        await Click(FindExact("Verlauf").GetGlobalRect().GetCenter()); await Frames(4);
        Check("Der Knopf Verlauf öffnet das Lager", FindLabel("Zusammen wert") != null && FindLabel("ein Stück ersetzt") != null);
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        Check("Alle Reiter passen ins Bild", new[] { "Strom", "Rohstoffe", "Geld", "Städte", "Lager" }.All(n => FindExact(n) is { } b && screen.Encloses(b.GetGlobalRect())));
        await Press(Key.Escape); await Frames(2);

        // Auf der Karte bauen: Das Lager bezahlt mit
        var realm = w.Realm; var land = realm[Layer.Country]!; long worth = realm.Depot.Value;
        int cell = Enumerable.Range(0, land.Map.Count).First(c => land.Why(StationKind.Wind, c) == BuildLimit.None);
        var bill = realm.PriceAfterParts(land, StationKind.Wind, cell); money = w.Money;
        bool built = w.Do(CommandType.BoardBuild, cell, (int)StationKind.Wind, c: (int)Layer.Country) == 1;
        Check($"Ein Windpark auf dem Land kostet {bill.Cost} $, davon {bill.Percent} % aus dem Lager", built && bill.Percent > 0 && money - w.Money == bill.Cash && realm.Depot.Value < worth);
        await Wait(1.2); Main.OpenOverview(Overview.Page.Depot); await Frames(4);
        Check("Die Übersicht zählt es als verbaut", FindLabel("verbaut") != null && realm.Depot.UsedValue > 0);
        await Press(Key.Escape); await Press(Key.Escape); await Frames(2); // erst die Übersicht, dann die Detailansicht darunter

        // Lager voll: Das steht kurz dabei, sonst nichts
        foreach (var p in FreightRules.Parts) if (p.Item == ItemType.Steel) realm.Depot.Put(p.Item, w.DepotRoomFor(p.Item), w.Regions.Active);
        Move(Screen(yard.X + 2, yard.Y + 2)); await Frames(3);
        Check("Volles Lager steht in der kurzen Karte", GetTree().Root.FindChildren("*", "Label", true, false).Any(n => n is Label l && l.IsVisibleInTree() && l.Text.StartsWith("Lager voll: Stahl")));
        Main.Sim = old; await Frames(2);
    }
}
