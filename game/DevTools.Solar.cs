using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Prüfungen und Bilder für Solar: Module, Wechselrichter, Sandspeicher, Spiegel und Sonnenturm.
public partial class DevTools
{
    static readonly EntityKind[] SunWorks = [EntityKind.GlassFurnace, EntityKind.ModuleWorks, EntityKind.MirrorWorks, EntityKind.SiliconFurnace, EntityKind.CrystalPuller];
    static readonly EntityKind[] SunHubs = [EntityKind.Inverter, EntityKind.SandStore];

    /// <summary>Wiese ohne Kohle. Erz muss von Anfang an daliegen, der Boden wird nur einmal gemalt.</summary>
    internal static World SunWorld(string what)
    {
        const int width = 120, height = 76;
        var p = what.Split(','); int[] start = p.Length > 2 ? p[2].Split('x').Select(int.Parse).ToArray() : [44, 18];
        var w = new World(width, height, 1, new MapData(width, height, 1, Biomes.Meadow) { Start = (start[0], start[1]) }, [City.Square(width - 14, 26, CityPlans.Roll(1, 1)[0])])
            { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        w.PutOre(ItemType.Quartz, 5, 14, 5); w.PutOre(ItemType.CopperOre, 16, 22, 4);
        return w;
    }
    void LearnSun() { foreach (var t in new[] { Tech.SmokeFilters, Tech.Wind, Tech.Solar, Tech.SunTower, Tech.Crystals }) Sim.Learn(t); }

    /// <summary>
    /// park: Module, Speicher, Turm mit Spiegeln und eine Modulfabrik. alle: jede Fabrik in allen vier Richtungen. turm: ein Turm mit Speichern auf jeder Seite
    /// und Spiegeln rundherum. leer: noch nichts erforscht. Hinter einem Komma die Uhrzeit von 0 bis 1, 0.36 ist Mittag, dahinter das Feld, auf dem man steht.
    /// </summary>
    void BuildSolar(string what)
    {
        var p = what.Split(','); double time = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0.36;
        Main.Saving = false; Sim.LabsFree = true; Sim.Points = 2_000; Sim.GiveProbes(Probe.Green, 40);
        if (p[0] == "leer") return;
        LearnSun();
        Clear(0, 0, Sim.City.X - 1, Sim.Height - 1);
        foreach (var k in Catalog.Pieces) Sim.GivePieces(k, 2_000);
        if (p[0] == "alle") BuildAllWorks([.. WorksSpec.All.Select(s => s.Kind).Except(SunWorks)], SunHubs);
        else if (p[0] == "turm") BuildTower(50, 36, 4);
        else BuildPark();
        Sim.JumpTo(World.DayTicks + (long)(time * World.DayTicks) / 100 * 100);
        for (int i = 0; i < 300; i++) Sim.Step();
    }

    void Solar(int x, int y, int wide, int tall, EntityKind kind) { for (int j = 0; j < tall; j++) for (int i = 0; i < wide; i++) Sim.TryPlace(kind, x + 3 * i, y + 3 * j, Dir.East); }

    void BuildPark()
    {
        int line = 12;
        Solar(28, 8, 7, 3, EntityKind.Module);
        Sim.TryPlace(EntityKind.Inverter, 49, 8, Dir.East); Sim.TryPlace(EntityKind.Inverter, 49, 14, Dir.East);
        for (int y = 9; y <= 15; y++) Sim.TryPlace(EntityKind.Cable, 52, y, Dir.South);
        Cables(53, Sim.City.X - 1, line);
        for (int y = line; y <= Sim.City.Y + 2; y++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, y, Dir.South);
        Solar(60, 4, 4, 2, EntityKind.CrystalModule); Sim.TryPlace(EntityKind.Inverter, 72, 5, Dir.East);
        for (int y = 8; y < line; y++) Sim.TryPlace(EntityKind.Cable, 73, y, Dir.South);
        Sim.TryPlace(EntityKind.SandStore, 56, line + 1, Dir.East); Sim.TryPlace(EntityKind.SandStore, 60, line + 1, Dir.East);
        foreach (var s in Sim.SandStores) s.Stored = s.Capacity / 2;
        // Fabrik: Quarzsand und Kupfer werden Module
        for (int x = 5; x < 11; x += 2) Sim.TryPlace(EntityKind.Miner, x, 15, Dir.North);
        Belts(5, 14, Dir.East, 6); Sim.TryPlace(EntityKind.GlassFurnace, 11, 12, Dir.East); Belts(14, 14, Dir.East, 4);
        Sim.TryPlace(EntityKind.Miner, 16, 22, Dir.North); Belts(16, 16, Dir.East, 2); for (int y = 21; y > 16; y--) Sim.TryPlace(EntityKind.Belt, 16, y, Dir.North);
        Sim.TryPlace(EntityKind.ModuleWorks, 18, 13, Dir.East);
        foreach (var (x, y) in new[] { (9, 11), (15, 11), (12, 18), (15, 21), (23, 12), (30, 7), (38, 7), (46, 7) }) Sim.TryPlace(EntityKind.Pole, x, y, Dir.East);
        Sim.TryPlace(EntityKind.Plant, 86, 9, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity;
        foreach (var m in Sim.Factories) foreach (var part in m.Spec.Inputs) if (part != ItemType.Crystal) m.Stock[(int)part] = m.Spec.RoomFor(part) / 2;
        Sim.TryPlace(EntityKind.Pole, 65, 43, Dir.East);
        BuildTower(58, 46, 1);
        for (int y = line + 1; y < 45; y++) Sim.TryPlace(EntityKind.Cable, 66, y, Dir.South);
        Cables(65, 66, 45); Sim.TryPlace(EntityKind.Pole, 57, 45, Dir.East);
        Sim.City.SetSteps(30);
        for (int i = 0; i < 600; i++) { Sim.Plants[^1].Coal = Math.Max(Sim.Plants[^1].Coal, 10); Sim.Step(); }
    }

    /// <summary>Auf einer echten Karte rund um den Start: Modulflächen mit Wechselrichtern, ein Turm mit Spiegeln und Speichern.</summary>
    void BuildRegionSun()
    {
        LearnSun(); Sim.Money = 1_000_000_000;
        foreach (var k in Catalog.Pieces) Sim.GivePieces(k, 5_000);
        int x = (int)Sim.Player.X, y = (int)Sim.Player.Y;
        (int x, int y) Near(EntityKind k, int cx, int cy) => (from j in Enumerable.Range(cy - 12, 24) from i in Enumerable.Range(cx - 12, 24) where Sim.Fits(k, i, j) orderby Math.Abs(i - cx) + Math.Abs(j - cy) select (i, j)).First();
        var (tx, ty) = Near(EntityKind.SunTower, x, y); Sim.TryPlace(EntityKind.SunTower, tx, ty, Dir.East);
        Sim.TryPlace(EntityKind.SandStore, tx + 4, ty, Dir.East); Sim.TryPlace(EntityKind.SandStore, tx - 3, ty, Dir.East);
        foreach (var (mx, my) in Sim.AreaSpots(EntityKind.Mirror, tx - 18, ty - 20, tx + 20, ty + 8)) Sim.TryPlace(EntityKind.Mirror, mx, my, Dir.East);
        foreach (var (kind, sx) in new[] { (EntityKind.Module, tx + 24), (EntityKind.CrystalModule, tx - 50) })
        {
            foreach (var (mx, my) in Sim.AreaSpots(kind, sx, ty - 14, sx + 26, ty + 6)) Sim.TryPlace(kind, mx, my, Dir.East);
            var (ix, iy) = Near(EntityKind.Inverter, sx + 13, ty + 8); Sim.TryPlace(EntityKind.Inverter, ix, iy, Dir.East);
        }
        Sim.JumpTo(World.DayTicks + World.DayTicks * 36 / 100); for (int i = 0; i < 300; i++) Sim.Step();
        GD.Print($"{Sim.Modules.Count} Module, {Sim.Mirrors.Count} Spiegel, {Sim.Inverters.Count} Wechselrichter um {tx}, {ty}");
    }

    void BuildTower(int x, int y, int sides)
    {
        Sim.TryPlace(EntityKind.SunTower, x, y, Dir.East);
        foreach (var (sx, sy) in new[] { (x + 4, y), (x, y + 4), (x - 3, y), (x, y - 3) }.Take(sides)) Sim.TryPlace(EntityKind.SandStore, sx, sy, Dir.East);
        Sim.TryPlace(EntityKind.Pole, x - 1, y + 4, Dir.East);
        if (sides > 1) { Sim.TryPlace(EntityKind.Plant, x + 10, y + 14, Dir.East); Sim.Plants[^1].Coal = Sim.Plants[^1].Spec.Capacity; Cables(x + 13, Sim.City.X - 1, y + 15); for (int cy = Sim.City.Y + 2; cy <= y + 15; cy++) Sim.TryPlace(EntityKind.Cable, Sim.City.X - 1, cy, Dir.South); Sim.TryPlace(EntityKind.Pole, x + 9, y + 13, Dir.East); Sim.TryPlace(EntityKind.Pole, x + 5, y + 8, Dir.East); }
        foreach (var (mx, my) in Sim.AreaSpots(EntityKind.Mirror, x - 21, y - 19, x + 22, y + 18)) Sim.TryPlace(EntityKind.Mirror, mx, my, Dir.East);
        Sim.Step(); int n = 0; foreach (var s in Sim.SandStores) s.Stored = s.Capacity / 5 * (1 + n++ % 4);
    }

    /// <summary>Zieht eine Fläche und lässt die Maustaste unten: Art, von Feld bis Feld, etwa Module,30x20,45x29.</summary>
    async Task DragSolar(string what)
    {
        var p = what.Split(','); int[] From(string s) => s.Split('x').Select(int.Parse).ToArray(); int[] a = From(p[1]), b = From(p[2]);
        GetWindow().MousePassthrough = true; await Frames(3);
        Main.Select(Enum.Parse<Tool>(p[0])); Move(Screen(a[0], a[1])); await Frames(2);
        Mouse(Screen(a[0], a[1]), MouseButton.Left, true); await Frames(1); Move(Screen(b[0], b[1])); await Frames(4);
    }

    /// <summary>Von der Forschung über das erste Modul bis zum Sonnenturm, dann auf alles zeigen und klicken.</summary>
    async Task PlaytestSolar()
    {
        GetWindow().MousePassthrough = true; Main.Saving = false; await Frames(3);
        async Task Group(string name) { if (FindLabel("Bauen") == null) { await Press(Key.B); await Frames(3); } await Click(FindExact(name).GetGlobalRect().GetCenter()); await Frames(3); }
        async Task Take(string group, string name) { await Group(group); await Reveal(name); await Click(CardAt(name)); await Frames(3); }
        World Fresh() => Main.Sim = SunWorld("");
        var w = Sim;

        // Erforschen
        w.LabsFree = true; w.Points = 5_000; w.GiveProbes(Probe.Green, 100); await Frames(3);
        await Group("Kraftwerke");
        Check("Vor dem Rauchfilter ist von der Sonne noch nichts zu sehen", FindLabel("Kraftwerk 1") != null && FindLabel("Solarmodul") == null);
        await Press(Key.Escape); w.Learn(Tech.SmokeFilters); await Frames(3);
        await Group("Kraftwerke");
        Check("Vorher steht das Solarmodul gesperrt da, mit dem Grund, vom Sonnenturm weiß man nichts", FindLabel("Solarmodul") != null && FindLabel("Erst erforschen: Solarmodule") != null && FindLabel("Sonnenturm") == null);
        await Press(Key.Escape); await Press(Key.T); await Frames(3);
        await Click(FindExactLabel("Solarmodule") - new Vector2(0, 58)); await Frames(3);
        Check("Im Forschungsfenster gewählt", FindLabel("Strom aus Licht, solange die Sonne scheint. Dazu Glasofen, Modulwerk und Sandspeicher für die Nacht.") != null);
        await Click(FindExact("Erforschen").GetGlobalRect().GetCenter()); await Until(() => w.Knows(Tech.Solar), 2); await Press(Key.Escape); await Frames(2);
        Check("Solarmodule sind erforscht", w.Knows(Tech.Solar));

        // Ein einzelnes Modul, dann eine Fläche
        await Take("Kraftwerke", "Solarmodul");
        Check("Solarmodul liegt in der Hand", Main.Tool == Tool.Module);
        int px = (int)w.Player.X, py = (int)w.Player.Y;
        Move(Screen(px + 1, py - 4)); await Frames(3);
        Check($"Vorschau: {FindLabel("am Mittag 2,2 MW, noch keins fertig, nur geplant") != null}", Main.TipRect.Size is { X: > 0, Y: < 100 } && FindLabel("am Mittag 2,2 MW, noch keins fertig, nur geplant") != null);
        await Click(Screen(px + 1, py - 4)); await Frames(3);
        Check("Ohne fertiges Modul bleibt es geplant", w.Modules.Count == 0 && w.Orders.Count == 1 && FindLabel("Noch zu bauen: 1, wartet auf Solarmodule") != null);
        w.GivePieces(EntityKind.Module, 1); await Until(() => w.Modules.Count == 1, 3); await Frames(3);
        Check("Mit einem steht es", w.Modules.Count == 1 && w.Orders.Count == 0 && w.PiecesOf(EntityKind.Module) == 0);
        Move(Screen(px - 1, py - 3)); await Frames(2);
        Check("Daneben rastet das nächste in dasselbe Raster ein", Main.Spot == new Vector2I(px - 2, py - 4));
        w.GivePieces(EntityKind.Module, 40);
        Move(Screen(px - 2, py - 1)); await Frames(2); Mouse(Screen(px - 2, py - 1), MouseButton.Left, true); await Frames(2); Move(Screen(px + 1, py + 2)); await Frames(3);
        Check("Beim Ziehen steht da, wie viele es werden und was sie bringen", Main.Dragging && Main.AreaSpots.Count == 4 && FindLabelWith("4 Solarmodule, am Mittag ") != null);
        Mouse(Screen(px + 1, py + 2), MouseButton.Left, false); await Until(() => w.Modules.Count == 5, 10); await Press(Key.Q); await Frames(2);
        Check($"Die Fläche ist gebaut ({w.Modules.Count} Module)", w.Modules.Count == 5 && w.Orders.Count == 0 && w.SunFields.Count == 1);
        await Look(w.Modules[0], "kein Wechselrichter daneben");
        await Take("Kraftwerke", "Wechselrichter");
        Move(Screen(px + 5, py - 1)); await Frames(3);
        Check("Der Wechselrichter rastet an der Fläche ein und nennt den Mittag", Main.Spot == new Vector2I(px + 4, py - 1) && FindLabelWith(" von 5 Modulen") != null);
        await Click(Screen(px + 5, py - 1)); await Until(() => w.Inverters.Count == 1, 3); await Press(Key.Q); await Frames(3);
        await Look(w.Inverters[0], "kein Kabel");
        await Press(Key.X); await Click(Screen(px + 2, py - 3)); await Until(() => w.Modules.Count == 4, 3); await Press(Key.Q);
        Check("Abreißen gibt das Modul zurück", w.PiecesOf(EntityKind.Module) == 37);

        // Ein ganzer Park bei Tag und Nacht
        w = Fresh(); await Frames(3); BuildSolar("park"); await Frames(5);
        Check($"Der Park läuft: {w.SunKw} kW Sonne, Turm {w.HeatKw} kW, Stadt {w.City.SuppliedKw} kW", w.SunKw > 20_000 && w.HeatKw > 5_000 && w.City.SuppliedKw > 10_000 && FindLabelWith("Solarmodule: ") != null);
        int made = w.PiecesOf(EntityKind.Module) + w.PiecesOf(EntityKind.CrystalModule);
        for (int i = 0; i < 20 * 150; i++) w.Step();
        Check($"Aus dem Modulwerk kommen Module ({w.PiecesOf(EntityKind.Module) + w.PiecesOf(EntityKind.CrystalModule) - made})", w.PiecesOf(EntityKind.Module) + w.PiecesOf(EntityKind.CrystalModule) > made);
        Entity[] Some() => [w.Modules[0], w.Modules[^1], .. w.Inverters, .. w.SandStores, w.Mirrors.MinBy(m => m.X)!, w.Mirrors.MaxBy(m => m.X)!, .. w.SunTowers, .. w.Factories];
        foreach (var e in Some()) await Look(e);
        Main.OpenOverview(Overview.Page.Power); await Frames(3);
        Check("Übersicht zeigt Sonne und Speicher", FindLabel("Alle Quellen könnten liefern") != null && FindLabel("Strom aus Sonne") != null && FindLabel("Strom aus Sandspeichern") != null && FindLabel("Hitze vom Sonnenturm, als Strom") != null && FindLabel("Windstärke") == null);
        Main.OpenOverview(Overview.Page.Resources); await Frames(3);
        Check("Rohstoffe mit Quarzsand und Glas", FindLabel("Quarzsand abgebaut") != null && FindLabel("Glas gemacht") != null && FindLabel("Silizium gemacht") == null);
        await Press(Key.Escape);
        w.JumpTo(w.Tick / World.DayTicks * World.DayTicks + World.DayTicks * 8 / 10); for (int i = 0; i < 300; i++) w.Step(); await Frames(5);
        Check($"Nachts geben die Sandspeicher {w.SandKw} kW, die Module nichts", w.SunKw == 0 && w.SandKw > 5_000 && FindLabel("Solarmodule: Nacht") != null || FindLabelWith("Solarmodule: Nacht") != null);
        foreach (var e in Some()) await Look(e);

        // Bauplan aus einem Stück Park
        w.Do(CommandType.SaveBlueprint, 8 * w.Width + 40, 16 * w.Width + 52); await Frames(2);
        var plan = w.Blueprints[^1]; var (gives, holds) = Catalog.About(w, plan);
        Check($"Bauplan: {gives}, {holds}, {Catalog.PriceOf([.. plan.Parts.Select(q => q.Kind)], w.CostOf(plan))}", gives.StartsWith("bis ") && holds.Contains("Solarmodule, 2 Wechselrichter"));
        await Group("Baupläne"); Check("Er steht im Katalog", FindLabel(gives) != null); await Press(Key.Escape);

        // Jede Fabrik in vier Richtungen
        w = Fresh(); await Frames(3); BuildSolar("alle"); await Frames(5);
        Check($"Jede Solarfabrik in vier Richtungen steht ({w.Factories.Count})", w.Factories.Count == SunWorks.Length * 4 && w.Inverters.Count == 2 && w.SandStores.Count == 2);
        foreach (var e in w.Factories.Concat<Entity>(w.Stores).ToArray()) await Look(e);
        foreach (string group in new[] { "Kraftwerke", "Fabriken" })
        {
            await Group(group); var cards = Cards();
            Check($"{group}: Alle Werte stehen auf ihren Karten ({cards.Count} Zeilen)", cards.Count > 4 && cards.All(c => c.card.Encloses(c.text)));
            foreach (var (text, card) in cards.Where(c => !c.card.Encloses(c.text)).Take(4)) GD.Print($"       {text} ragt aus {card}");
        }
        await Press(Key.Escape); await Frames(2);
        Check($"Kurze Karte und Fenster stimmen bei {_looked} Gebäuden", _looked > 40);
    }

    /// <summary>Rollt den Katalog so weit, dass die Karte ganz zu sehen ist.</summary>
    async Task Reveal(string name)
    {
        for (Node? n = CardOf(name); n != null; n = n.GetParent())
            if (n is ScrollContainer s) { if (n.GetChild(0) is Control all) s.ScrollVertical = (int)(CardOf(name)!.GlobalPosition.Y - all.GlobalPosition.Y) - 100; await Frames(2); return; }
    }

    Label? FindLabelWith(string part) => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.Contains(part));
}
