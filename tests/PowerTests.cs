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
            Check("20 Stück Kohle bringen 13 $", w.Money - money is 13 or 14, $"{w.Money - money}");
            Check("Danach ist es wieder dunkel", w.City.SuppliedKw == 0 && c.State == CableState.Dead);
        }
        {   // Stadt wächst nur bei vollem Licht
            var w = New();
            var p = Line(w, 6);
            int[] Lots() => Enumerable.Range(0, City.LotCount).Where(l => w.City.BuildingProgress(l) >= 0).ToArray();
            Check("Ohne Strom wird nicht gebaut", w.City.ActiveSites == 0 && Lots().Length == 0);
            p.Coal = 6; w.Step();
            Check("Ohne vollen Bunker wächst nur ein Haus", w.City.ActiveSites == 1 && w.City.ReserveKw == 0);
            int lot = Lots()[0], high = w.City.Floors(lot);
            for (int t = 0; t < 20 * 600 && w.City.Floors(lot) == high; t++) { if (p.Coal < 6) p.Coal = 6; w.Step(); }
            Check("Das Gerüst steht dort, wo das nächste Stockwerk entsteht", w.City.Floors(lot) == high + 1 && w.City.Steps == 4);
            w = New(); p = Line(w, 6); w.City.SetSteps(8); Fuel(w); w.Step();
            Check("Wenig Reserve: ein Haus", w.City.ReserveKw == 2000 && Lots().Length == 1);
            w.City.SetSteps(5); Fuel(w); w.Step();
            Check("Mehr Reserve: zwei Häuser", w.City.ReserveKw == 5000 && Lots().Length == 2);
            w.City.SetSteps(2); Fuel(w); w.Step();
            Check("Viel Reserve: drei verschiedene Häuser", w.City.ReserveKw == City.UsefulReserveKw && Lots().Length == 3);
            var json = SaveGame.Write(w); var again = SaveGame.Read(json);
            Check("Baustellen überstehen Speichern", SaveGame.Write(again) == json && again.City.SaveSites().Length == 3);
            for (int t = 0; t < 40; t++) { p.Coal = 4; w.Step(); }
            Check("Angefangenes wird fertig gebaut, auch ohne Reserve", w.City.ReserveKw == 0 && Lots().Length == 3);
            w.City.SetSteps(City.MaxSteps - 2); w.City.SuppliedKw = City.GoalKw; w.City.ReserveKw = 99_000;
            for (int t = 0; t < 20 * 600 && w.City.Steps < City.MaxSteps; t++) { w.City.SuppliedKw = City.GoalKw; w.City.Grow(); }
            Check("Am Ende geht die Stadt genau auf", w.City.Complete && Lots().Length == 0 && Enumerable.Range(0, City.LotCount).All(l => w.City.Floors(l) == City.MaxFloors));
            w = New(); p = Line(w, 6);
            for (int i = 0; i < 300; i++) { Fuel(w); Steps(w, 20); }
            Check("Versorgte Stadt wächst", w.City.Steps is >= 6 and <= 9, $"{w.City.Steps}");
            for (int i = 0; i < 600; i++) { Fuel(w); Steps(w, 20); }
            int lit = Enumerable.Range(0, City.LotCount).Count(w.City.IsLit), built = Enumerable.Range(0, City.LotCount).Count(l => w.City.Floors(l) > 0);
            Check("Zu wenig Strom: ein Teil wird dunkel, Wachstum hält an", w.City.Steps is >= 11 and <= 13 && w.City.SuppliedKw == 10_000 && lit > 0 && lit < built && Enumerable.Range(0, City.LotCount).Sum(w.City.LitFloors) == 10, $"{w.City.Steps} Stufen, {lit} von {built} Häusern hell");
            w.TryPlace(EntityKind.Plant, p.X, p.Y + 4, Dir.East);
            for (int y = p.Y + 4; y > p.Y + 1; y--) w.TryPlace(EntityKind.Cable, p.X + 3, y, Dir.East);
            for (int i = 0; i < 180; i++) { Fuel(w); Steps(w, 20); }
            Check("Zweites Kraftwerk hilft", w.City.Steps > 13, $"{w.City.Steps}");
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
        {   // Zwei Kraftwerke laufen in ein Kabel zusammen
            var w = New();
            int y = w.City.Y + 3, x = w.City.X - 1;
            var a = Line(w, 10);
            w.TryPlace(EntityKind.Plant, x - 12, y + 3, Dir.East);
            var b = w.Plants[^1];
            for (int i = x - 9; i <= x - 4; i++) w.TryPlace(EntityKind.Cable, i, y + 4, Dir.East);
            for (int i = y + 3; i > y; i--) w.TryPlace(EntityKind.Cable, x - 4, i, Dir.North);
            Cable joint = w.CableAt(x - 4, y)!, last = w.CableAt(x, y)!, side = w.CableAt(x - 4, y + 2)!;
            w.City.SetSteps(8); Fuel(w); w.Step();
            Check("Beide Kraftwerke speisen ein", a.LoadKw == 4000 && b.LoadKw == 4000 && side.State == CableState.Flowing, $"{a.LoadKw} {b.LoadKw}");
            Check("An der Verbindung addiert sich der Strom", joint.FlowTo(Dir.West) == -4000 && joint.FlowTo(Dir.South) == -4000 && joint.FlowTo(Dir.East) == 8000);
            var copy = SaveGame.Read(SaveGame.Write(w)); copy.Step();
            Check("Zusammengeführte Kabel laden", copy.Plants.All(p => p.LoadKw == 4000));
            w.City.SetSteps(30); w.TryPlace(EntityKind.Plant, x - 10, y - 4, Dir.South);
            w.TryPlace(EntityKind.Cable, x - 9, y - 1, Dir.South);
            Fuel(w); w.Step();
            Check("Die Grenze gilt für die Summe", w.City.SuppliedKw == w.CableMaxKw && last.State == CableState.Strained && side.State != CableState.Strained, $"{w.City.SuppliedKw} {last.State} {side.State}");
            Check("Volles Kabel wird als Grund genannt", w.Plants.All(p => p.LimitNow == PlantLimit.CableFull));
            Check("Auch dann speist jedes ein", w.Plants.Count == 3 && w.Plants.All(p => p.LoadKw > 5000), string.Join(" ", w.Plants.Select(p => p.LoadKw)));
            w.TryPlace(EntityKind.Plant, 2, 2, Dir.East); w.City.SetSteps(8); Fuel(w); w.Step();
            Check("Ein Kraftwerk ohne Anschluss stört die Aufteilung nicht", w.Plants[3].LoadKw == 0 && w.Plants.Take(3).All(p => p.LoadKw is > 2600 and < 2700), string.Join(" ", w.Plants.Select(p => p.LoadKw)));
        }
        {   // Eine einzige Kohle reicht für volle Leistung, und der Grund für den Wert stimmt
            var w = New();
            var p = Line(w, 6);
            w.City.SetSteps(10); w.Step();
            Check("Ohne Kohle steht das dabei", p.LimitNow == PlantLimit.NoCoal);
            p.Coal = 1; w.Step();
            Check("Eine Kohle startet sofort mit voller Leistung", p.LoadKw == 10_000 && w.City.FullyLit && p.LimitNow == PlantLimit.None);
            Steps(w, 60);
            Check("Danach ist der Ofen aus", p.AvailableKw == 0 && p.LimitNow == PlantLimit.NoCoal);
            Steps(w, 20 * 15); p.Coal = 1; w.Step();
            Check("Auch die nächste einzelne Kohle bringt volle Leistung", p.LoadKw == 10_000);
            w.City.SetSteps(3); Fuel(w); w.Step();
            Check("Stadt braucht nicht mehr", p.LoadKw == 3000 && p.LimitNow == PlantLimit.CityFull);
            w.City.SetSteps(10);
            for (int t = 0; t < 20 * 120; t++) { if (t % 27 == 0) p.Coal = Math.Min(p.Coal + 1, 2); w.Step(); }
            Check("Zu wenig Kohle", p.LoadKw is > 0 and < 10_000 && p.LimitNow == PlantLimit.LittleCoal, $"{p.LoadKw} {p.LimitNow}");
            w.Remove(w.City.X - 1, w.City.Y + 3); Fuel(w); w.Step();
            Check("Kabel führt nicht zur Stadt", p.LimitNow == PlantLimit.NoCity);
            foreach (var c in w.Cables.ToList()) w.Remove(c.X, c.Y);
            w.Step();
            Check("Kein Kabel", p.LimitNow == PlantLimit.NoCable);
        }
        {   // Kohle pro Sekunde
            var w = new World(64, 40, 7);
            Starter.Build(w);
            var m = w.Miners[0]; var b = w.Belts[0]; var p = w.Plants[0];
            Check("Neue Mine zeigt gleich ihren möglichen Wert", w.MinerRate(4) == 0.5 && Math.Abs(w.PlantMaxRate - 3 * w.MinerRate(4)) < 0.001 && w.BeltMaxRate == 3.75);
            w.City.SetSteps(3);
            for (int i = 0; i < 20 * 40; i++) { w.City.SetSteps(3); w.Step(); }
            Check("Anzeige stimmt mit der Förderung überein", Math.Abs(w.RateOf(m) - w.MinerRate(m.CoalCells)) < 0.02 && Math.Abs(w.RateOf(b) - w.RateOf(m)) < 0.02, $"{w.RateOf(m):0.00} {w.RateOf(b):0.00}");
            long burned = w.CoalBurned; int kw = p.LoadKw; double rate = w.RateOf(p);
            for (int i = 0; i < 20 * 100; i++) { w.City.SetSteps(3); w.Step(); }
            Check("Anzeige stimmt mit dem Verbrauch überein", Math.Abs((w.CoalBurned - burned) / 100.0 - rate) < 0.02, $"{(w.CoalBurned - burned) / 100.0:0.00} {rate:0.00}");
            w.Remove(p.X, p.Y); Steps(w, 20 * 60);
            Check("Bei Stau zeigen Mine und Band null", w.RateOf(m) == 0 && w.RateOf(b) == 0);
        }
        {   // Nach einem Mangel fährt es hoch, und der Rest unter einem Stockwerk hat seinen eigenen Grund
            var w = New();
            var p = Line(w, 6);
            w.City.SetSteps(20);
            for (int t = 0; t < 20 * 120; t++) { if (t % 27 == 0) p.Coal = Math.Min(p.Coal + 1, 2); w.Step(); }
            bool starved = p.LimitNow == PlantLimit.LittleCoal, honest = true;
            for (int t = 0; t < 20 * 60; t++) { Fuel(w); w.Step(); honest &= p.LimitNow != PlantLimit.LittleCoal; }
            Check("Voller Bunker nach Mangel heißt Hochfahren", starved && honest && p.LimitNow == PlantLimit.None, $"{p.LimitNow}");
            w.TryBuy(Upgrade.PlantPower); Fuel(w); w.Step();
            Check("12 von 12,5 MW nennt den Rest als Grund", p.LoadKw == 12_000 && p.LimitNow == PlantLimit.Remainder, $"{p.LoadKw} {p.LimitNow}");
        }
        {   // Anzeige pro Sekunde nach dem Laden und nach Upgrades
            var w = new World(64, 40, 7) { Money = 100_000 };
            Starter.Build(w); w.City.SetSteps(100); Steps(w, 20 * 40);
            var copy = SaveGame.Read(SaveGame.Write(w));
            Check("Nach dem Laden stimmt die Bandanzeige sofort", copy.RateOf(copy.Belts[0]) == w.RateOf(w.Belts[0]) && w.RateOf(w.Belts[0]) > 0.4, $"{copy.RateOf(copy.Belts[0]):0.00}");
            for (int i = 0; i < 4; i++) w.TryBuy(Upgrade.MinerSpeed);
            int t = 0;
            while (t < 600 && Math.Abs(w.RateOf(w.Belts[0]) - w.MinerRate(w.Miners[0].CoalCells)) > 0.06) { w.Step(); t++; }
            Check("Nach vier Upgrades stimmt sie schnell", t <= 100, $"{t / 20.0} s");
        }
        {   // Zufällige Netze: Ungleich verteilt ist die Last nur, wenn ein Kabel voll ist
            var rng = new Random(5); int uneven = 0, wrong = 0, nets = 0; string example = "";
            for (int n = 0; n < 400; n++)
            {
                var w = New(1_000_000);
                for (int i = 0; i < 5; i++) w.TryPlace(EntityKind.Plant, w.City.X - 5 - rng.Next(12), w.City.Y - 4 + rng.Next(14), Dir.East);
                foreach (var p in w.Plants.ToList()) // von jedem Kraftwerk ein Weg mit Umwegen zu einem Stadtanschluss
                {
                    int x = p.X + 3, y = p.Y + rng.Next(3), goal = w.City.Y + 2 + rng.Next(3);
                    for (int k = 0; k < 60; k++)
                    {
                        w.TryPlace(EntityKind.Cable, x, y, Dir.East);
                        if (x < w.City.X - 1 && rng.Next(3) > 0) x++; else if (x == w.City.X - 1 || rng.Next(2) == 0) y += Math.Sign(goal - y);
                    }
                }
                w.City.SetSteps(5 + rng.Next(40));
                foreach (var p in w.Plants) p.Coal = rng.Next(1, Plant.CoalCapacity);
                w.Step();
                var on = w.Plants.Where(p => p.ReachesCity).ToList();
                if (on.Count < 2) continue;
                nets++;
                double lo = on.Min(p => (double)p.LoadKw / p.AvailableKw), hi = on.Max(p => (double)p.LoadKw / p.AvailableKw);
                if (hi - lo < 0.002) continue;
                uneven++;
                if (!w.Cables.Any(c => c.LoadKw >= w.CableMaxKw - PowerRules.HouseKw)) { wrong++; example = $"Netz {n}, Bedarf {w.City.DemandKw}: " + string.Join(" ", on.Select(p => $"{p.LoadKw}/{p.AvailableKw}")); }
            }
            Check("Ungleiche Last nur bei vollem Kabel", wrong == 0, $"{uneven} von {nets} ungleich, davon {wrong} ohne volles Kabel {example}");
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
            for (int t = 0; t < 20 * 120; t++) { if (t % 27 == 0) p.Coal++; w.Step(); if (t > 400 && w.City.SuppliedKw == 0) dark++; }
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
        foreach (int rate in new[] { 18, 20, 25, 36, 53, 80 })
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
            Check("Gleichmäßige Einnahmen stehen ruhig", seen.SetEquals(new long[] { 60 }), string.Join(" ", seen));
            Check("Nach dem Laden stehen sie sofort da", SaveGame.Read(SaveGame.Write(w)).IncomePerMinute == 60);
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
            node.Remove("CityFloors"); node.Remove("CitySites");
            node["CityGrowth"] = 20_000;
            node["CoalSold"] = 40; // stammt vom früheren Kohleverkauf
            foreach (var q in node["Plants"]!.AsArray()) q!.AsObject().Remove("Steam");
            foreach (var q in node["Miners"]!.AsArray()) q!.AsObject().Remove("OwnPower");
            node.Remove("Poles");
            var old = SaveGame.Read(node.ToJsonString());
            Check("Alter Spielstand behält die Stadt", old.City.Steps == w.City.Steps && old.City.SaveSites() is [[_, 20_000]]);
            Steps(old, 200);
            Check("Alter Spielstand lädt und läuft weiter, auch ohne Masten", old.Money > w.Money && old.City.FullyLit && old.Miners[0] is { Working: true, Feeder: null });
        }
        {   // Alles abreißen und das Geld in Upgrades stecken: Ein Kraftwerk an der Stadt geht immer noch
            var w = new World(64, 40, 7);
            Starter.Build(w); w.Money += 1000;
            foreach (var e in w.Belts.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Cables).Concat(w.Poles).ToList()) w.Remove(e.X, e.Y);
            while (Enum.GetValues<Upgrade>().Any(w.TryBuy) || w.TryBuyHelper()) { }
            Check("Ein Kraftwerk bleibt immer bezahlbar", w.Money >= w.CostOf(EntityKind.Plant) && w.Plants.Count == 0, $"{w.Money} $");
            w.Money = 50;
            var ore = (from y in Enumerable.Range(0, w.Height) from x in Enumerable.Range(0, w.Width) where w.CanMine(x, y) && w.Player.CanReach(x, y) select (x, y)).First();
            w.Player.MineTarget = ore; Steps(w, CrewRules.PocketSize * CrewRules.MineTicks); w.Player.MineTarget = null;
            bool built = w.TryPlace(EntityKind.Plant, w.City.X - 3, w.City.Y + 2, Dir.East);
            w.Player.X = w.City.X - 4; w.Player.Y = w.City.Y + 3;
            int coal = w.Shovel(w.Plants[0]); Steps(w, 20 * 60);
            Check("Von dort kommt man mit Handkohle wieder hoch", built && coal == CrewRules.PocketSize && w.Money >= 15, $"{w.Money} $ nach einer Minute");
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
            int dark = 0;
            for (int t = 0; t < 20 * 60; t++) { w.Step(); if (w.City.SuppliedKw > 0 && !w.City.FullyLit) dark++; }
            Check("Eine Mine hält das erste Licht ruhig", dark == 0, $"{dark} Ticks zu dunkel");
            Check("Erste Fabrik versorgt die Stadt", w.City.FullyLit && w.EnergySold > 0, $"{w.IncomePerMinute} $ pro Minute");
        }
        {   // Drei Minen für ein Kraftwerk: zwei direkt daran geben zwei Drittel, mit Bändern sind es drei
            foreach (int mines in new[] { 1, 2, 3 })
            {
                var w = New(); w.City.SetSteps(10);
                var p = Line(w, 6);
                for (int t = 0; t < 20 * 300; t++) { if (t % 40 == 0) p.Coal = Math.Min(Plant.CoalCapacity, p.Coal + mines); w.Step(); }
                long sold = w.EnergySold;
                for (int t = 0; t < 20 * 300; t++) { if (t % 40 == 0) p.Coal = Math.Min(Plant.CoalCapacity, p.Coal + mines); w.City.SetSteps(10); w.Step(); }
                double mw = (w.EnergySold - sold) / 6000.0 / 1000;
                Check($"{mines} von 3 Minen bringen {mines} Drittel der Leistung", Math.Abs(mw - 10 * mines / 3.0) < 0.4, $"{mw:0.0} MW");
            }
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

    /// <param name="Seconds">Zeit je Handgriff: hinlaufen, überlegen, Mine samt Band oder Kraftwerk samt Kabel bauen</param>
    /// <param name="AheadKw">So viel Reserve will er haben, bevor er aufhört zu bauen</param>
    sealed record Style(string Name, double Seconds, int AheadKw, bool Upgrades);

    /// <summary>
    /// Wie lange dauert die erste Stadt? Preise, Netz und Stadt sind echt, nur der Weg der Kohle ist vereinfacht:
    /// Alle Minen speisen alle Kraftwerke. Wer nicht baut, wartet entweder auf Geld oder darauf, dass die Stadt wächst.
    /// </summary>
    public static void Balance(bool verbose)
    {
        foreach (var style in new[] { new Style("gut", 25, 10_000, true), new Style("mittel", 45, 5_000, true), new Style("langsam", 75, 0, true), new Style("ohne Upgrades", 25, 10_000, false) })
        {
            var w = New(0);
            for (int i = 0; i < 12; i++) w.TryPlaceFree(i);
            w.Money = 30; // nach der ersten Mine, dem ersten Kraftwerk und der Leitung
            int plants = 1, mines = 1; double busy = 0, poor = 0, idle = 0, until = 0;
            double supply = 0; int next = 0; long sites = 0; int longestIdle = 0, run = 0;
            var log = new List<string>();
            while (w.Tick < 20 * 3600 * 4 && !w.City.Complete)
            {
                double mineKw = (double)PlantBase / PowerRules.MinesPerPlant * w.MinerSpeedPercent / 100 - w.MinerKw; // abzüglich Eigenverbrauch
                supply += mines * mineKw / PowerRules.CoalEnergy; // Bänder verteilen die Kohle gleichmäßig
                for (int k = 0; k < plants && supply >= 1; k++)
                {
                    next = (next + 1) % plants;
                    if (w.Plants[next].Coal < Plant.CoalCapacity) { supply--; w.Plants[next].Coal++; }
                }
                supply = Math.Min(supply, mines); // sonst stehen die Minen
                double now = w.Tick / 20.0;
                if (now < until) { busy++; run = 0; }
                else
                {
                    double plantKw = (double)plants * w.PlantMaxKw - mines * w.MinerKw, coalKw = mines * mineKw;
                    bool stuck = !w.City.FullyLit && Math.Min(plantKw, coalKw) > w.City.DemandKw + 1000;
                    long mine = (long)(Prices.Mine * Math.Pow(Prices.MineGrowth, mines)) + 10, plant = (long)(Prices.Plant * Math.Pow(Prices.PlantGrowth, plants)) + 15;
                    long price; Action buy; string what;
                    void Take(Upgrade u, out long c, out Action a, out string n) { c = w.CostOf(u); a = () => w.TryBuy(u); n = u.ToString(); }
                    if (stuck) Take(Upgrade.CableCapacity, out price, out buy, out what);
                    else if (coalKw <= plantKw && mines < plants * PowerRules.MinesPerPlant)
                    {
                        (price, buy, what) = (mine, () => { w.Money -= mine; mines++; }, "Mine");
                        long c = w.CostOf(Upgrade.MinerSpeed);
                        if (style.Upgrades && c > 0 && c / (coalKw * 25 / w.MinerSpeedPercent) < mine / mineKw) Take(Upgrade.MinerSpeed, out price, out buy, out what);
                    }
                    else
                    {
                        (price, buy, what) = (plant, () => { w.Money -= plant; plants++; }, "Kraftwerk");
                        long c = w.CostOf(Upgrade.PlantPower);
                        if (plants == 12 || style.Upgrades && c > 0 && c / (plants * 2500.0) < (double)plant / w.PlantMaxKw) Take(Upgrade.PlantPower, out price, out buy, out what);
                    }
                    int goal = Math.Min(City.GoalKw, w.City.DemandKw + style.AheadKw);
                    if (!stuck && w.City.FullyLit && Math.Min(plantKw, coalKw) >= goal) { idle++; longestIdle = Math.Max(longestIdle, ++run); }
                    else if (price < 0 || w.Money < price) { poor++; longestIdle = Math.Max(longestIdle, ++run); }
                    else { buy(); until = now + (what is "Mine" or "Kraftwerk" ? style.Seconds : 5); log.Add($"{now / 60:F0}:{what}"); run = 0; }
                }
                w.Step();
                sites += w.City.ActiveSites;
                if (verbose && w.Tick % (20 * 300) == 0) Console.WriteLine($"  Minute {w.Tick / 1200,2}: {w.City.Steps,3} MW, {plants} Kraftwerke, {mines} Minen, {w.Money} $, {w.IncomePerMinute} $/min");
            }
            double all = w.Tick;
            Console.WriteLine($"{style.Name}: {(w.City.Complete ? "fertig" : "NICHT fertig")} nach {all / 1200:F0} Minuten, {plants} Kraftwerke, {mines} Minen, {log.Count} Käufe, baut {busy / all:P0}, wartet auf Geld {poor / all:P0}, auf die Stadt {idle / all:P0}, am längsten {longestIdle / 20} s, im Schnitt {sites / all:F1} Baustellen, übrig {w.Money} $");
            if (verbose) Console.WriteLine("  " + string.Join(" ", log));
        }
    }
    const int PlantBase = World.PlantBaseKw;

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
        ok &= w.TryPlace(EntityKind.Pole, x, row, Dir.East);
        w.Plants[^1].Coal = 4; // von Hand angeheizt
        return ok;
    }
}
