using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Wind, Erze, Fabriken und Batterien.
public partial class DevTools
{
    void Clear(int x0, int y0, int x1, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) while (Sim.Remove(x, y)) { } }
    void Belts(int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) Sim.TryPlace(EntityKind.Belt, x + d.Dx() * i, y + d.Dy() * i, d); }
    void Cables(int x0, int x1, int y) { for (int x = x0; x <= x1; x++) Sim.TryPlace(EntityKind.Cable, x, y, Dir.East); }

    /// <summary>
    /// kette: Eisen, Kohle und Kupfer werden zu Windrädern, vier davon stehen am Kabel zur Stadt.
    /// alle: jede Fabrik in allen vier Richtungen, mit Teilen und Fertigem, darunter Windräder und Batterien mit Kabeln auf jeder Seite.
    /// </summary>
    void BuildWind(string what)
    {
        Sim.Money = 1_000_000; Sim.SecondStageSeen = true; Sim.CoalMined = MillRules.CoalToUnlock;
        foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace }) Sim.Learn(t);
        foreach (var k in new[] { EntityKind.Turbine, EntityKind.Turbine2, EntityKind.Battery }) Sim.GivePieces(k, 20);
        for (int i = 0; i < PartRules.TurbinesToUnlock; i++) Sim.CountBuilt(EntityKind.Turbine);
        if (what == "alle") BuildAllWorks(SunWorks, Atlas.Hubs.Keys.Except(SunHubs)); else BuildChain();
    }

    /// <param name="without">Fabriken, die nicht dabei sind</param>
    void BuildAllWorks(EntityKind[] without, IEnumerable<EntityKind> hubs)
    {
        int x0 = 3, y0 = 3, row = 0;
        Clear(0, 0, 50, 39);
        foreach (var spec in WorksSpec.All.Where(s => Atlas.Works.ContainsKey(s.Kind) && !without.Contains(s.Kind)))
        {
            foreach (Dir d in Enum.GetValues<Dir>())
            {
                int x = x0 + (row % 2) * 26 + (int)d * 6, y = y0 + row / 2 * 7;
                if (!Sim.TryPlace(spec.Kind, x, y, d)) { GD.PrintErr($"{spec.Kind} {d} passt nicht auf {x}, {y}"); continue; }
                Sim.TryPlace(EntityKind.Pole, x + spec.Size, y + (d == Dir.East ? 0 : 1), d);
                var (dx, dy) = (d.Dx(), d.Dy());
                if (spec.HasChute) { var (ox, oy) = World.OutputCell(x, y, spec.Size, d); Belts(ox, oy, d, 1); }
                for (int i = 0; i < spec.Size; i++) // Bänder in die Rückseite
                {
                    var (cx, cy) = d switch { Dir.East => (x - 1, y + i), Dir.West => (x + spec.Size, y + i), Dir.South => (x + i, y - 1), _ => (x + i, y + spec.Size) };
                    if (i != 1) Sim.TryPlace(EntityKind.Belt, cx, cy, d);
                }
            }
            row++;
        }
        int ty = y0 + (row + 1) / 2 * 7 + 3, tx = x0 + 2;
        foreach (var k in hubs)
        {
            int size = World.SizeOf(k);
            Sim.TryPlace(k, tx, ty, Dir.East);
            for (int i = 0; i < size; i++) { Sim.TryPlace(EntityKind.Cable, tx + size, ty + i, Dir.East); Sim.TryPlace(EntityKind.Cable, tx - 1, ty + i, Dir.East); Sim.TryPlace(EntityKind.Cable, tx + i, ty - 1, Dir.East); Sim.TryPlace(EntityKind.Cable, tx + i, ty + size, Dir.East); }
            Sim.TryPlace(k, tx + 9, ty, Dir.East); // eins ohne Kabel
            tx += 18;
        }
        Sim.TryPlace(EntityKind.Plant, 45, 34, Dir.East);
        for (int i = 0; i < 500; i++)
        {
            foreach (var p in Sim.Plants) p.Coal = p.Spec.Capacity;
            foreach (var m in Sim.Factories)
            {
                m.Power = 100;
                if (m.Dir != Dir.North) foreach (var part in m.Spec.Inputs) m.Stock[(int)part] = Math.Max(m.Stock[(int)part], m.Spec.RoomFor(part) / (m.Dir == Dir.West ? 3 : 1));
                if (!m.Spec.HasChute) m.Yard[^1] = (int)m.Dir;
            }
            foreach (var b in Sim.Stores) b.Stored = b.Capacity * 2 / 3;
            Sim.Step();
        }
    }

    void BuildChain()
    {
        int x0 = 6, y0 = 6, by = y0 + 2;
        Clear(0, 0, Sim.City.X - 2, 34);
        for (int y = 0; y < 35; y++) for (int x = 0; x < Sim.City.X - 1; x++) if (Sim.HasCoal(x, y)) Sim.PutOre(ItemType.None, x, y, 1);
        Sim.PutOre(ItemType.IronOre, x0, y0, 5); Sim.PutOre(ItemType.CopperOre, x0 + 8, y0 - 2, 4); Sim.PutCoal(x0 + 1, by + 4, 4);
        Sim.TryPlace(EntityKind.Miner, x0, y0, Dir.South); Sim.TryPlace(EntityKind.Miner, x0 + 2, y0, Dir.South); Sim.TryPlace(EntityKind.Miner, x0, y0 + 3, Dir.North);
        Belts(x0, by, Dir.East, 6);
        Sim.TryPlace(EntityKind.Miner, x0 + 3, by + 4, Dir.East);
        Belts(x0 + 5, by + 5, Dir.North, 3); Belts(x0 + 5, by + 2, Dir.East, 1);
        Sim.TryPlace(EntityKind.Furnace, x0 + 6, by, Dir.East);
        Belts(x0 + 9, by + 2, Dir.East, 4);
        Sim.TryPlace(EntityKind.Miner, x0 + 8, y0 - 1, Dir.South); Sim.TryPlace(EntityKind.Miner, x0 + 10, y0 - 1, Dir.South);
        Belts(x0 + 8, y0 + 1, Dir.East, 5);
        Sim.TryPlace(EntityKind.Hall, x0 + 13, by - 1, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x0 + 3, y0 + 4, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 10, by + 1, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 12, y0 - 1, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x0 + 14, by + 4, Dir.East); Sim.TryPlace(EntityKind.Pole, x0 + 14, by + 8, Dir.East); // der letzte steht am Kabel
        // Ein Kraftwerk für den Anfang, dann vier Windräder in einer Kette bis zur Stadt
        int line = by + 9;
        Sim.TryPlace(EntityKind.Plant, x0 + 10, line - 1, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity;
        Cables(x0 + 13, Sim.City.X - 1, line);
        for (int y = Math.Min(line, Sim.City.Y + 2); y <= Math.Max(line, Sim.City.Y + 2); y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.South);
        foreach (var (tx, ty) in new[] { (x0 + 16, line + 1), (x0 + 26, line + 1), (x0 + 30, line - 9), (x0 + 38, line - 9) }) Sim.TryPlace(EntityKind.Turbine, tx, ty, Dir.East);
        for (int y = line - 7; y < line; y++) Sim.TryPlace(EntityKind.Cable, x0 + 30, y, Dir.South);
        Cables(x0 + 32, x0 + 37, line - 8);
        if (Atlas.Hubs.ContainsKey(EntityKind.Battery)) Sim.TryPlace(EntityKind.Battery, x0 + 20, line + 1, Dir.East);
        Sim.City.SetSteps(30);
        for (int i = 0; i < 4000; i++) { if (i < 3000) Sim.Plants[^1].Coal = Math.Max(Sim.Plants[^1].Coal, 10); Sim.Step(); }
    }

    /// <summary>Baupläne der Windkette im Katalog. Mit „hand“ hängt der letzte an der Maus.</summary>
    async Task WindPlans(string what)
    {
        Sim.BlueprintsFree = true; int w = Sim.Width; Main.Sim.GivePieces(EntityKind.Turbine, -Sim.PiecesOf(EntityKind.Turbine) + 1);
        void Save(int x0, int y0, int x1, int y1) => Sim.Do(CommandType.SaveBlueprint, y0 * w + x0, y1 * w + x1);
        Save(5, 5, 23, 14); Save(12, 8, 15, 10); Save(20, 16, 34, 20); Save(36, 8, 46, 11); Save(26, 18, 28, 20);
        await Frames(3);
        if (what == "hand") { Main.TakeBlueprint(Sim.Blueprints[^2]); Move(new Vector2(800, 500)); await Frames(3); return; }
        Main.ToggleCatalog(); await Frames(3); await Click(FindExact("Baupläne").GetGlobalRect().GetCenter()); Move(new Vector2(700, 60)); await Frames(5);
    }

    /// <summary>Vertragsfenster zur Windkette. flaute, schwach oder stark sagt, bei wie viel Wind, „kohle“ dahinter stellt ein volles Kraftwerk ans Kabel.</summary>
    async Task WindDeal(string what)
    {
        var c = Sim.City; c.SetSteps(what.Contains("klein") ? 1 : 8); c.Offered = true; c.Trust = 1;
        var p = Sim.Plants[^1]; void Fuel() { if (what.Contains("kohle")) p.Coal = p.Spec.Capacity; else p.Coal = 0; }
        for (int i = 0; i < 40_000; i++) { int now = Sim.WindPercent; if (i > 400 && (what.StartsWith("flaute") ? now < 4 : what.StartsWith("schwach") ? now is > 10 and < 20 : now > 70)) break; Fuel(); Sim.Step(); }
        for (int i = 0; i < 40; i++) { Fuel(); Sim.Step(); }
        GD.Print($"Wind {Sim.WindPercent}, frei {Sim.FreeKw} und {Sim.SpareKw}, {c.Offer}, Flaute {(c.Offer is { } o ? Sim.CalmShortKw(c, o) : 0)}");
        await Frames(3); Main.ToggleContracts(); await Frames(3);
    }

    // ---- Durchspielen mit Maus und Tastatur ----

    /// <summary>Von „noch nicht erforscht“ bis zur laufenden Windradfabrik, dann auf alles zeigen und klicken.</summary>
    async Task PlaytestWind()
    {
        var old = Sim;
        World Fresh() => new(old.Width, old.Height, 1, null, [City.Square(old.City.X, old.City.Y, CityPlans.Roll(1, 1)[0])]) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        var w = Fresh();
        Main.Sim = w; Main.Saving = false;
        Clear(0, 0, w.City.X - 2, w.Height - 1);
        async Task Group(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact(name).GetGlobalRect().GetCenter()); await Frames(3); }
        await Frames(3); await Press(Key.B); await Frames(3);
        await Group("Fabriken");
        Check("Vor der Forschung ist von den Windfabriken nichts zu sehen", CardOf("Glasofen") != null && CardOf("Schmelzofen") == null && CardOf("Montagehalle") == null);
        w.Learn(Tech.SmokeFilters); await Frames(3); await Group("Fabriken");
        Check("Dann stehen sie gesperrt da, mit dem Grund", FindLabel("Schmelzofen") != null && FindLabel("Erst erforschen: Windrad") != null && FindLabel("Generatorwerk") == null);
        await Group("Kraftwerke");
        Check("Auch das Windrad, die Batterie noch nicht", FindLabel("Windrad") != null && FindLabel("Batterie") == null);
        w.Learn(Tech.Wind);
        foreach (var kind in new[] { EntityKind.Furnace, EntityKind.Hall })
        {
            await Group("Fabriken"); await Click(CardAt(Catalog.Of(kind).Name)); await Frames(3);
            Check($"{Catalog.Of(kind).Name} liegt in der Hand", Main.KindOf(Main.Tool) == kind);
            await Place(kind); await Press(Key.Q); await Frames(2);
        }

        await Group("Kraftwerke");
        Check("Noch kein Windrad fertig, das steht dabei", FindLabel("keins fertig") != null);
        await Click(CardAt("Windrad")); await Frames(2);
        int tx = (int)w.Player.X + 2, ty = (int)w.Player.Y - 1;
        Move(Screen(tx, ty)); await Frames(3);
        Check("Vorschau mit kurzer Karte", Main.TipRect.Size is { X: > 0, Y: < 100 });
        long money = w.Money;
        await Click(Screen(tx, ty)); await Wait(1);
        Check("Ohne fertiges Stück bleibt es geplant und wartet", w.Turbines.Count == 0 && w.Orders.Count == 1 && FindLabel("Noch zu bauen: 1, wartet auf Windräder") != null);
        w.GivePieces(EntityKind.Turbine, 1); await Until(() => w.Turbines.Count == 1, 3); await Press(Key.Q); await Frames(3);
        Check("Mit einem Stück steht es, Geld kostet es keins", w.Turbines.Count == 1 && w.PiecesOf(EntityKind.Turbine) == 0 && w.Money == money && w.Orders.Count == 0);
        await Look(w.Turbines[0], "kein Kabel");
        w.GivePieces(EntityKind.Turbine, 1); w.TryPlace(EntityKind.Turbine, tx + 2, ty, Dir.East); await Frames(2);
        await Look(w.Turbines[0], "keine Stadt am Kabel");
        float turned = Main.View.RotorWay; await Press(Key.Escape); if (!Main.Stopped) await Press(Key.Escape); await Wait(0.3f); turned = Main.View.RotorWay; await Wait(0.5f);
        Check("Im Menü stehen die Rotoren still", Main.Stopped && Main.View.RotorWay == turned);
        await Press(Key.Escape); await Wait(0.5f); Check("Danach drehen sie wieder", !Main.Stopped && Main.View.RotorWay != turned);
        w.Remove(tx + 2, ty); w.GivePieces(EntityKind.Turbine, -w.PiecesOf(EntityKind.Turbine)); await Frames(2);
        w.TryPlan(EntityKind.Turbine, tx + 5, ty, Dir.East); await Group("Kraftwerke"); await Click(CardAt("Windrad")); Move(Screen(tx + 3, ty)); await Frames(3);
        Check("Die Vorschau rechnet auch mit geplanten Nachbarn", FindLabel($"zu nah am nächsten, nur {w.WindPreview(EntityKind.Turbine, tx + 3, ty).yield} % vom Wind") != null);
        await Press(Key.Q); await Press(Key.X); Move(Screen(tx + 5, ty)); await Frames(3);
        Check("Ein einzelnes geplantes Windrad ist kein Bauplan", FindLabel("Planung zurücknehmen") != null);
        await Press(Key.Q); w.Do(CommandType.Cancel, tx + 5, ty); await Frames(2);
        await Click(Screen(w.Turbines[0].X, w.Turbines[0].Y), MouseButton.Right); await Until(() => w.Turbines.Count == 0, 3); await Frames(2);
        Check("Abreißen gibt das Stück zurück", w.Turbines.Count == 0 && w.PiecesOf(EntityKind.Turbine) == 1);
        await Press(Key.Q);

        Main.Sim = w = Fresh(); await Frames(3);
        BuildWind("kette");
        for (int i = 0; i < 12000 && w.WindPercent < 50; i++) w.Step(); // bei wenig Wind braucht die Fabrik alles selbst
        for (int i = 0; i < 100; i++) w.Step();
        await Frames(5);
        Check($"Die Kette läuft: {w.MadeOf(ItemType.Steel)} kg Stahl, {w.WindKw} kW aus Wind, Stadt mit {w.City.SuppliedKw} kW", w.MadeOf(ItemType.Steel) > 100 && w.WindKw > 0 && w.City.SuppliedKw > 0);
        int before = w.PiecesOf(EntityKind.Turbine);
        for (int i = 0; i < 20 * 150; i++) w.Step();
        Check("Aus der Montagehalle kommen Windräder", w.PiecesOf(EntityKind.Turbine) > before);
        foreach (var e in w.Factories.Concat<Entity>(w.Turbines).Concat(w.Batteries).Concat(w.Miners).ToArray()) await Look(e);
        Main.OpenOverview(Overview.Page.Power); await Frames(3);
        Check("Übersicht zeigt, woher der Strom kommt", FindLabel("Alle Quellen könnten liefern") != null && FindLabel("Strom aus Wind") != null && FindLabel("Windstärke") != null);
        Main.OpenOverview(Overview.Page.Resources); await Frames(3);
        Check("Rohstoffe mit Erz und Stahl, ohne Lithium", FindLabel("Eisenerz abgebaut") != null && FindLabel("Stahl gemacht") != null && FindLabel("Lithium abgebaut") == null);
        await Press(Key.Escape); await Frames(2);

        Main.Sim = w = Fresh(); await Frames(3);
        BuildWind("alle"); await Frames(5);
        Check($"Jede Fabrik in vier Richtungen steht ({w.Factories.Count})", w.Factories.Count >= (WorksSpec.All.Length - SunWorks.Length) * 4 - 1 && Atlas.Works.Count == WorksSpec.All.Length && Atlas.Hubs.Count == 5);
        foreach (var e in w.Factories.Concat<Entity>(w.Turbines).Concat(w.Batteries).ToArray()) await Look(e);
        foreach (string group in new[] { "Kraftwerke", "Fabriken" })
        {
            await Group(group);
            var cards = Cards();
            Check($"{group}: Alle Werte stehen auf ihren Karten ({cards.Count} Zeilen)", cards.Count > 4 && cards.All(c => c.card.Encloses(c.text)));
        }
        await Press(Key.Escape); await Frames(2);
        Check($"Kurze Karte und Fenster stimmen bei {_looked} Gebäuden", _looked > 40);
        Main.Sim = old; await Frames(2);
    }

    /// <summary>Alle Texte in den Karten des Katalogs mit ihrer Karte.</summary>
    List<(Rect2 text, Rect2 card)> Cards()
    {
        var all = new List<(Rect2, Rect2)>();
        foreach (var n in GetTree().Root.FindChildren("*", "GridContainer", true, false))
            if (n is GridContainer { Columns: 2 } g && g.IsVisibleInTree() && g.GetParent() is Button card)
                foreach (var c in g.GetChildren()) if (c is Label l) all.Add((l.GetGlobalRect(), card.GetGlobalRect()));
        return all;
    }

    /// <summary>Zeigt auf ein Gebäude und klickt es an: kurze Karte, dann das Fenster mit allen Werten, das ganz im Bild liegt.</summary>
    async Task Look(Entity e, string? problem = null)
    {
        string name = $"{Catalog.Of(e.Kind).Name} {e.X}, {e.Y}";
        var way = WorldView.CellCenter(e.X + 1, e.Y + 1) - Main.View.PositionOf(Sim.Player);
        Main.LookBy(way); await Frames(2);
        var at = Screen(e.X + e.Size / 2, e.Y + e.Size / 2);
        Sim.Player.Pocket = 0; Move(at); await Frames(2);
        bool tip = Main.Pointed == e && Main.TipRect.Size is { X: > 0, Y: < 104 } && (problem == null || FindLabel(problem) != null);
        await Click(at); await Frames(2);
        var size = GetViewport().GetVisibleRect().Size;
        var panel = GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<DetailPanel>().First();
        bool open = Main.Detail == e && panel.IsVisibleInTree() && new Rect2(Vector2.Zero, size).Encloses(panel.GetGlobalRect());
        if (!tip || !open || problem != null) Check($"{name}: kurze Karte {Main.TipRect.Size}, Fenster {panel.GetGlobalRect()}", tip && open);
        else _looked++;
        await Press(Key.Escape); Main.LookBy(-way); await Frames(1);
    }
    int _looked;
}
