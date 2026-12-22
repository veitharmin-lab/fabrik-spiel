using Fabrik.Sim;

/// <summary>Kohle, Kraftwerk, Kabel, Stadt und Speichern.</summary>
static class PowerTests
{
    static void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }
    static World New(long money = 100_000) => new(64, 40, 1) { Money = money };

    /// <summary>Kraftwerk mit Ausgang nach Osten und gerader Leitung zum Stadtanschluss in Zeile row (2 bis 4).</summary>
    static Plant Line(World w, int distance, int row = 3)
    {
        int y = w.City.Y + row, x = w.City.X - distance;
        w.TryPlace(EntityKind.Plant, x - 3, y - 1, Dir.East);
        for (; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
        return w.Plants[^1];
    }

    static void Fuel(World w) { foreach (var p in w.Plants) p.Coal = Plant.CoalCapacity; }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);

        {   // Strom fließt, bringt Geld, und jede Kohle wird abgerechnet
            var w = New();
            var p = Line(w, 6);
            var c = w.Cables[2];
            Steps(w, 5);
            Check("Ohne Kohle ist alles dunkel", w.City.SuppliedKw == 0 && c.State == CableState.Dead && !Enumerable.Range(0, City.LotCount).Any(w.City.IsLit));
            p.Coal = 20;
            w.Step();
            Check("Mit Kohle geht das Licht an", w.City.FullyLit && p.LoadKw == 3000);
            Check("Kabel zeigt Richtung und Menge", c.State == CableState.Flowing && c.FlowTo(Dir.East) == 3000 && c.FlowTo(Dir.West) == -3000 && c.LoadKw == 3000);
            long money = w.Money;
            Steps(w, 20 * 60 * 5);
            Check("Energie geht nicht verloren", w.EnergySold == 20L * PowerRules.CoalEnergy - p.Fire && p.Fire < PowerRules.HouseKw && p.Coal == 0, $"{w.EnergySold}");
            Check("Ein Stück Kohle bringt 4 $", w.Money - money is 79 or 80, $"{w.Money - money}");
            Check("Danach ist es wieder dunkel", w.City.SuppliedKw == 0 && c.State == CableState.Dead);
        }
        {   // Stadt wächst nur bei vollem Licht
            var w = New();
            var p = Line(w, 6);
            for (int i = 0; i < 60; i++) { Fuel(w); Steps(w, 20); }
            Check("Versorgte Stadt wächst", w.City.Steps is >= 6 and <= 8, $"{w.City.Steps}");
            for (int i = 0; i < 600; i++) { Fuel(w); Steps(w, 20); }
            int lit = Enumerable.Range(0, City.LotCount).Count(w.City.IsLit), built = Enumerable.Range(0, City.LotCount).Count(l => w.City.Floors(l) > 0);
            Check("Zu wenig Strom: ein Teil wird dunkel, Wachstum hält an", w.City.Steps == 11 && w.City.SuppliedKw == 10_000 && lit > 0 && lit < built && Enumerable.Range(0, City.LotCount).Sum(w.City.LitFloors) == 10, $"{w.City.Steps} Stufen, {lit} von {built} Häusern hell");
            w.TryPlace(EntityKind.Plant, p.X, p.Y + 4, Dir.East);
            for (int y = p.Y + 4; y > p.Y + 1; y--) w.TryPlace(EntityKind.Cable, p.X + 3, y, Dir.East);
            for (int i = 0; i < 60; i++) { Fuel(w); Steps(w, 20); }
            Check("Zweites Kraftwerk hilft", w.City.Steps > 12, $"{w.City.Steps}");
        }
        {   // Grenze eines Kabels, zweite Leitung
            var w = New();
            w.City.SetSteps(50);
            int y = w.City.Y + 2, x = w.City.X - 1;
            Line(w, 9, 2);                                                   // speist von Westen
            w.TryPlace(EntityKind.Plant, x - 3, y - 3, Dir.South);           // zwei von Norden dazu
            w.TryPlace(EntityKind.Plant, x - 6, y - 3, Dir.South);
            Fuel(w); Steps(w, 1);
            Check("Drei Kraftwerke am Netz", w.Plants.Count == 3 && w.Plants.All(p => p.AvailableKw == 10_000));
            Check("Ein Kabel hat eine Grenze", w.City.SuppliedKw == w.CableMaxKw && w.CableAt(x, y)!.State == CableState.Strained, $"{w.City.SuppliedKw}");
            w.TryPlace(EntityKind.Cable, x, y + 1, Dir.East);
            Fuel(w); Steps(w, 1);
            Check("Engpass bleibt im einzelnen Stück davor", w.City.SuppliedKw == w.CableMaxKw);
            for (int i = x - 8; i < x; i++) w.TryPlace(EntityKind.Cable, i, y + 1, Dir.East);
            Fuel(w); Steps(w, 1);
            Check("Zweite Leitung hebt die Grenze auf", w.City.SuppliedKw == 30_000, $"{w.City.SuppliedKw}");
            Check("Was hineinfließt, fließt auch hinaus", w.Cables.All(c => c.Flow.Sum() == 0));
        }
        {   // Anschlüsse
            var w = New();
            var p = Line(w, 6);
            Fuel(w);
            Check("Bänder liefern nur in den Bunker", p.TryInsert(w, ItemType.Coal, Dir.West, 0, 0) == false && !p.TryInsert(w, ItemType.Coal, Dir.East, 0, 0));
            p.Coal = 0;
            Check("Bunker nimmt Kohle", p.TryInsert(w, ItemType.Coal, Dir.West, 0, 0) && !p.TryInsert(w, ItemType.Coal, Dir.North, 0, 0) && !p.TryInsert(w, ItemType.Coal, Dir.East, 0, 0));
            w.TryPlace(EntityKind.Cable, p.X, p.Y + 3, Dir.East);
            Fuel(w); w.Step();
            Check("Kabel neben der Halle bleibt tot", w.CableAt(p.X, p.Y + 3)!.State == CableState.Dead);
            Check("Stadt nimmt Kabel nur an den Anschlüssen", !w.Links(w.City.X - 1, w.City.Y, Dir.East) && w.Links(w.City.X - 1, w.City.Y + 3, Dir.East));
            w.Remove(w.City.X - 1, w.City.Y + 3); w.Step();
            Check("Durchtrenntes Kabel: Spannung ja, Fluss nein", w.City.SuppliedKw == 0 && w.CableAt(w.City.X - 3, w.City.Y + 3)!.State == CableState.Idle);
        }
        {   // Knapper Nachschub gibt schwaches, aber ruhiges Licht
            var w = New();
            w.City.SetSteps(50);
            var p = Line(w, 6);
            int dark = 0;
            for (int t = 0; t < 20 * 120; t++) { if (t % 80 == 0) p.Coal++; w.Step(); if (t > 400 && w.City.SuppliedKw == 0) dark++; }
            Check("Halber Nachschub flackert nicht auf null", dark == 0, $"{dark} dunkle Ticks");
        }
        {   // Volles Kabel ohne Mangel ist keine Überlast
            var w = New();
            w.City.SetSteps(20);
            int y = w.City.Y + 2, x = w.City.X - 1;
            Line(w, 9, 2);
            w.TryPlace(EntityKind.Plant, x - 3, y - 3, Dir.South);
            Fuel(w); w.Step();
            var last = w.CableAt(x, y)!;
            Check("20 von 20 MW bei heller Stadt ist keine Überlast", last.LoadKw == 20_000 && w.City.FullyLit && last.State == CableState.Flowing, $"{last.LoadKw} {last.State}");
            w.City.SetSteps(25); w.Step();
            Check("Fehlt nur Kraftwerksleistung, ist das Kabel nicht schuld", last.LoadKw == 20_000 && last.State == CableState.Flowing);
            w.TryPlace(EntityKind.Plant, x - 6, y - 3, Dir.South); Fuel(w); w.Step();
            Check("Hält das Kabel Strom zurück, ist es überlastet", last.State == CableState.Strained);
        }
        foreach (Dir d in Enum.GetValues<Dir>())
        {   // Kraftwerk direkt an der Stadt
            var w = New();
            var c = w.City;
            var (x, y) = d switch { Dir.East => (c.X - 3, c.Y + 2), Dir.West => (c.X + 7, c.Y + 2), Dir.South => (c.X + 2, c.Y - 3), _ => (c.X + 2, c.Y + 7) };
            w.TryPlace(EntityKind.Plant, x, y, d); Fuel(w); w.Step();
            Check($"Kraftwerk direkt an der Stadt liefert ({d})", c.FullyLit && w.Plants[0].LoadKw == 3000);
            w.Remove(x, y); w.TryPlace(EntityKind.Plant, x, y, d.Next()); Fuel(w); w.Step();
            Check($"Mit der Seite zur Stadt liefert es nicht ({d})", c.SuppliedKw == 0);
        }
        foreach (int rate in new[] { 54, 60, 75, 107, 160 })
        {   // Knapper Nachschub: Licht ruhig, Geld und Licht passen zusammen
            var w = New();
            w.City.SetSteps(10);
            var p = Line(w, 6);
            int changes = 0, last = -1; bool match = true; long sold = 0;
            for (int t = 0; t < 20 * 600; t++)
            {
                if (t % rate == 0 && p.Coal < Plant.CoalCapacity) p.Coal++;
                w.Step();
                match &= w.EnergySold - sold == 1000L * Enumerable.Range(0, City.LotCount).Sum(w.City.LitFloors);
                sold = w.EnergySold;
                if (t > 20 * 120 && last != w.City.SuppliedKw) changes++;
                last = w.City.SuppliedKw;
            }
            Check($"Ein Stück Kohle alle {rate / 20.0:0.0} s: Licht bleibt ruhig", changes <= 16, $"{changes} Wechsel in 8 Minuten, zuletzt {last / 1000} MW");
            Check("Geld kommt nur für Stockwerke mit Licht", match);
        }
        {   // Anzeige der Einnahmen
            var w = New();
            w.City.SetSteps(11);
            Line(w, 6);
            var seen = new HashSet<long>();
            for (int t = 0; t < 20 * 60; t++) { Fuel(w); w.Step(); if (t > 20 * 15) seen.Add(w.IncomePerMinute); }
            Check("Gleichmäßige Einnahmen stehen ruhig", seen.SetEquals(new long[] { 120 }), string.Join(" ", seen));
            Check("Nach dem Laden stehen sie sofort da", SaveGame.Read(SaveGame.Write(w)).IncomePerMinute == 120);
        }
        {   // Zu wenig Geld ist etwas anderes als ein belegter Platz
            var w = New(5);
            int x = (int)w.Player.X - 1, y = (int)w.Player.Y + 2;
            Check("Fehlendes Geld wird genannt", w.FitsPlan(EntityKind.Plant, x, y) && !w.CanPlan(EntityKind.Plant, x, y) && w.MissingFor(EntityKind.Plant, x, y) == 45);
            Check("Belegter Platz passt nicht", !w.FitsPlan(EntityKind.Plant, w.City.X, w.City.Y));
        }
        {   // Spielstände der ersten Fassung haben die neuen Felder nicht
            var w = new World(64, 40, 7);
            Starter.Build(w); Steps(w, 600);
            var node = System.Text.Json.Nodes.JsonNode.Parse(SaveGame.Write(w))!.AsObject();
            node.Remove("Income");
            node["CoalSold"] = 40; // stammt vom früheren Kohleverkauf
            foreach (var q in node["Plants"]!.AsArray()) q!.AsObject().Remove("Steam");
            var old = SaveGame.Read(node.ToJsonString()); Steps(old, 200);
            Check("Alter Spielstand lädt und läuft weiter", old.Money > w.Money && old.City.FullyLit);
        }
        {   // Alles abreißen und das Geld in Upgrades stecken: Ein Kraftwerk an der Stadt geht immer noch
            var w = new World(64, 40, 7);
            Starter.Build(w); w.Money += 1000;
            foreach (var e in w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Cables).ToList()) w.Remove(e.X, e.Y);
            while (Enum.GetValues<Upgrade>().Any(w.TryBuy) || w.TryBuyHelper()) { }
            Check("Ein Kraftwerk bleibt immer bezahlbar", w.Money >= w.CostOf(EntityKind.Plant) && w.Plants.Count == 0, $"{w.Money} $");
            w.Money = 50;
            var ore = (from y in Enumerable.Range(0, w.Height) from x in Enumerable.Range(0, w.Width) where w.CanMine(x, y) && w.Player.CanReach(x, y) select (x, y)).First();
            w.Player.MineTarget = ore; Steps(w, CrewRules.PocketSize * CrewRules.MineTicks); w.Player.MineTarget = null;
            bool built = w.TryPlace(EntityKind.Plant, w.City.X - 3, w.City.Y + 2, Dir.East);
            w.Player.X = w.City.X - 4; w.Player.Y = w.City.Y + 3;
            int coal = w.Shovel(w.Plants[0]); Steps(w, 20 * 60);
            Check("Von dort kommt man mit Handkohle wieder hoch", built && coal == CrewRules.PocketSize && w.Money >= 40, $"{w.Money} $ nach einer Minute");
        }
        {   // Ein alter Spielstand ohne alles darf auch nicht festsitzen
            var w = new World(64, 40, 7) { Money = 3 };
            Check("Alter leerer Spielstand bekommt ein Kraftwerk zusammen", SaveGame.Read(SaveGame.Write(w)).Money == 50);
            var rich = new World(64, 40, 7) { Money = 120 };
            Starter.Build(rich); rich.Money = 0;
            Check("Wer ein Kraftwerk hat, bekommt nichts geschenkt", SaveGame.Read(SaveGame.Write(rich)).Money == 0);
        }
        {   // Von Hand schaufeln
            var w = New();
            w.TryPlace(EntityKind.Plant, (int)w.Player.X - 1, (int)w.Player.Y + 2, Dir.East);
            w.Player.Pocket = 10;
            Check("Kohle ins Kraftwerk schaufeln", w.Shovel(w.Plants[0]) == 10 && w.Player.Pocket == 0 && w.Plants[0].Coal == 10);
        }
        {   // Der ganze Weg vom Startgeld: Mine, Band, Kraftwerk, Kabel, Stadt
            var w = new World(64, 40, 7);
            Check("Startgeld reicht für die erste Leitung", Starter.Build(w), $"übrig {w.Money} $");
            Steps(w, 20 * 60);
            Check("Erste Fabrik versorgt die Stadt", w.City.FullyLit && w.EnergySold > 0, $"{w.IncomePerMinute} $ pro Minute");
        }
        {   // Speichern und Laden
            var w = new World(64, 40, 7) { Money = 5000 };
            Starter.Build(w);
            w.TryBuyHelper(); w.TryBuy(Upgrade.PlantPower);
            Steps(w, 20 * 90);
            w.TryPlan(EntityKind.Belt, w.StartX, w.StartY + 14, Dir.South);
            w.TryPlan(EntityKind.Miner, 24, 18, Dir.East);
            w.Player.Pocket = 7;
            string json = SaveGame.Write(w);
            var copy = SaveGame.Read(json);
            Check("Laden ergibt denselben Stand", SaveGame.Write(copy) == json, $"{json.Length / 1024} KB");
            Steps(w, 3000); Steps(copy, 3000);
            Check("Geladenes Spiel läuft genau gleich weiter", SaveGame.Write(copy) == SaveGame.Write(w));
            bool refused = false;
            try { SaveGame.Read(json[..(json.Length / 2)]); } catch (Exception) { refused = true; }
            Check("Kaputter Spielstand wird erkannt", refused);
        }
    }

    /// <summary>Wie schnell wächst die Stadt, wenn man Geld sofort in Kraftwerk, Mine und Kabel steckt?</summary>
    public static void Balance()
    {
        var w = New(0);
        long spent = 120, shown = 0; int plants = 0;
        for (int i = 0; i < 12; i++) { w.TryPlaceFree(i); }
        for (int t = 0; t < 20 * 3600 && !w.City.Complete; t++)
        {
            long price = w.CostAt(plants);
            if (w.Money >= price && w.City.DemandKw > plants * w.PlantMaxKw * 0.8 && plants < 12) { w.Money -= price; spent += price; plants++; }
            for (int i = 0; i < plants; i++) w.Plants[i].Coal = Plant.CoalCapacity;
            if (!w.City.FullyLit && plants * w.PlantMaxKw > w.City.DemandKw) w.TryBuy(Upgrade.CableCapacity);
            w.Step();
            if (t / 3600 > shown / 3) { shown = t / 1200; Console.WriteLine($"Minute {shown,2}: {w.City.Steps,3} MW, {plants} Kraftwerke, {w.Money} $, {w.IncomePerMinute} $/min"); }
        }
        Console.WriteLine($"Fertig nach {w.Tick / 1200.0:F1} Minuten, {spent} $ ausgegeben");
    }

    static long CostAt(this World _, int n) => n == 0 ? 0 : (long)(50 * Math.Pow(1.22, n) + 10 * Math.Pow(1.12, n) + 50);

    static void TryPlaceFree(this World w, int i)
    {
        // Abstrakt: zwölf Kraftwerke auf zwei Leitungen, ohne Kohle bleiben sie aus
        w.Money = 100_000;
        bool west = i % 2 == 0;
        int x = w.City.X - 5 - i / 2 * 4, y = west ? w.City.Y - 4 : w.City.Y + City.Cells + 1;
        w.TryPlace(EntityKind.Plant, x, y, west ? Dir.South : Dir.North);
        int row = west ? y + 3 : y - 1;
        for (int cx = x; cx < w.City.X + 5; cx++) w.TryPlace(EntityKind.Cable, cx, row, Dir.East);
        w.Money = 0;
    }
}

/// <summary>Kleinste sinnvolle Fabrik auf der Karte mit Startwert 7, nur mit dem Startgeld.</summary>
static class Starter
{
    public static bool Build(World w)
    {
        int row = w.StartY - 2, x = w.StartX - 5;
        bool ok = w.TryPlace(EntityKind.Miner, x - 2, row, Dir.East);
        int belt = row + 1;
        ok &= w.TryPlace(EntityKind.Belt, x, belt, Dir.East);
        ok &= w.TryPlace(EntityKind.Plant, x + 1, belt - 2, Dir.East);
        for (int cx = x + 4; cx < w.City.X; cx++) ok &= w.TryPlace(EntityKind.Cable, cx, belt - 1, Dir.East);
        ok &= w.TryPlace(EntityKind.Cable, w.City.X - 1, belt, Dir.East); // hinunter zum Stadtanschluss
        ok &= w.TryPlace(EntityKind.Cable, w.City.X - 1, belt + 1, Dir.East);
        return ok;
    }
}
