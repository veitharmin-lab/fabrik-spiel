using Fabrik.Sim;

/// <summary>Baupläne: merken, drehen, hinlegen, aufbauen.</summary>
static class BlueprintTests
{
    static World Empty(long money = 1_000_000)
    {
        var w = new World(200, 120, 1) { Money = money, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true };
        return w;
    }

    static int Cell(World w, int x, int y) => y * w.Width + x;
    static int Save(World w, int x0, int y0, int x1, int y1) => w.Do(CommandType.SaveBlueprint, Cell(w, x0, y0), Cell(w, x1, y1));

    /// <summary>
    /// Vier Minen an einem Band, das in ein Kraftwerk führt, in der Mitte eine Kurve und ein Kabel unter dem Band. Die Kohle legt der Test selbst.
    /// </summary>
    static BlueprintPart[] Factory()
    {
        var parts = new List<BlueprintPart>();
        for (int y = 1; y <= 8; y++) parts.Add(new(EntityKind.Belt, 2, y, y < 8 ? Dir.South : Dir.East));
        parts.Add(new(EntityKind.Miner, 0, 0, Dir.East)); parts.Add(new(EntityKind.Miner, 3, 0, Dir.West));
        parts.Add(new(EntityKind.Miner, 0, 2, Dir.East)); parts.Add(new(EntityKind.Miner, 3, 2, Dir.West));
        parts.Add(new(EntityKind.Pole, 3, 5, Dir.East));
        parts.Add(new(EntityKind.Plant, 3, 7, Dir.East));
        for (int x = 0; x <= 2; x++) parts.Add(new(EntityKind.Cable, x, 6, Dir.East));
        return parts.ToArray();
    }

    /// <summary>Baut die Teile direkt hin und lässt sie laufen. Ergebnis: verbrannte Kohle.</summary>
    static long Output(World w, BlueprintPart[] parts, int left, int top)
    {
        foreach (var p in parts)
        {
            if (p.Kind == EntityKind.Miner) w.PutCoal(left + p.X, top + p.Y, 2);
            if (!w.TryPlace(p.Kind, left + p.X, top + p.Y, p.Dir)) return -1;
        }
        foreach (var m in w.Miners) m.OwnPower = true;
        w.City.SetSteps(w.City.MaxSteps);
        for (int t = 0; t < 20 * 120; t++) { w.Step(); foreach (var p in w.Plants) { w.Money += p.Coal; p.Coal = 0; } }
        return w.Money;
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }

        {   // Drehen: In jeder Richtung kommt im Kraftwerk gleich viel an, viermal drehen ergibt wieder dasselbe
            var plan = new Blueprint(Factory());
            var got = new List<long>();
            foreach (var d in Enum.GetValues<Dir>()) got.Add(Output(Empty(0).With(1_000_000), plan.Turned(d).Parts, 20, 20));
            var spent = Enum.GetValues<Dir>().Select(d => plan.Turned(d).Count(EntityKind.Belt)).ToArray();
            for (int i = 0; i < 4; i++) got[i] += spent[i] * Prices.Belt; // ein zusätzliches Stück Band darf etwas kosten
            Check("Gedreht liefert ein Bauplan gleich viel", got.All(g => g > 1_000_000 - 500 && Math.Abs(g - got[0]) <= 4), string.Join(" ", got) + ", Bänder " + string.Join(" ", spent));
            Check("Maße drehen sich mit", plan.Turned(Dir.South).Width == plan.Height && plan.Turned(Dir.South).Height == plan.Width);
        }
        {   // Jedes Gebäude mit Rutsche an ein Band gesetzt: Sie trifft es nach jedem Drehen noch
            bool ok = true; var kinds = Enum.GetValues<EntityKind>().Where(World.HasChute).ToArray(); string bad = "";
            foreach (var d in Enum.GetValues<Dir>())
                foreach (var kind in kinds)
                {
                    int size = World.SizeOf(kind); var (ox, oy) = World.OutputCell(5, 5, size, d);
                    var plan = new Blueprint([new(kind, 5, 5, d), new(EntityKind.Belt, ox, oy, d), new(EntityKind.Belt, ox + d.Dx(), oy + d.Dy(), d)]);
                    foreach (var turn in Enum.GetValues<Dir>())
                    {
                        var parts = plan.Turned(turn).Parts;
                        var m = parts.First(p => p.Kind == kind);
                        var at = World.OutputCell(m.X, m.Y, size, m.Dir);
                        int length = 0;
                        for (var b = parts.FirstOrDefault(p => p.Kind == EntityKind.Belt && (p.X, p.Y) == at); b != default; b = parts.FirstOrDefault(p => p.Kind == EntityKind.Belt && (p.X, p.Y) == (b.X + b.Dir.Dx(), b.Y + b.Dir.Dy()))) length++;
                        if (length != parts.Count(p => p.Kind == EntityKind.Belt)) { ok = false; bad += $" {kind} {d} gedreht um {turn}"; }
                    }
                }
            Check("Rutschen treffen nach jedem Drehen ihr Band", ok && kinds.Length == 10, $"{kinds.Length} Arten{bad}");
        }
        {   // Merken, hinlegen, Gehilfen bauen ihn auf, auch wenn die Figur weggeht
            var w = Empty();
            int x = w.StartX - 6, y = w.StartY + 6;
            foreach (var p in Factory()) { if (p.Kind == EntityKind.Miner) w.PutCoal(x + p.X, y + p.Y, 2); w.TryPlace(p.Kind, x + p.X, y + p.Y, p.Dir); }
            int before = w.Belts.Count + w.Miners.Count + w.Plants.Count + w.Cables.Count + w.Poles.Count;
            Check("Leerer Bereich ergibt keinen Bauplan", Save(w, x, y - 5, x + 3, y - 4) == 0);
            Check("Bereich merken, Hineinragendes gehört dazu", Save(w, x, y + 1, x + 4, y + 8) == 1 && w.Blueprints[0].Parts.SequenceEqual(new Blueprint(Factory()).Parts), $"{w.Blueprints[0].Parts.Length} Teile");
            Check("Derselbe Bereich ergibt keinen zweiten", Save(w, x, y, x + 5, y + 9) == 1 && w.Blueprints.Count == 1);
            Check("Auf sich selbst gelegt gibt es nichts zu bauen", w.Do(CommandType.PlaceBlueprint, x, y) == 0 && w.Orders.Count == 0);

            int nx = x + 12, ny = y; long money = w.Money;
            foreach (var p in Factory()) if (p.Kind == EntityKind.Miner) w.PutCoal(nx + p.X, ny + p.Y, 2);
            long price = w.CostOf(w.Blueprints[0], nx, ny);
            int n = w.Do(CommandType.PlaceBlueprint, nx, ny);
            Check("Hinlegen kostet noch nichts", n == Factory().Length && w.Money == money && w.Orders.Count == n);
            Check("Geplantes ist auch ein Bauplan", Save(w, nx, ny, nx + 5, ny + 9) == 1);
            Check("Zweimal hinlegen verdoppelt nichts", w.Do(CommandType.PlaceBlueprint, nx, ny) == 0 && w.Orders.Count == n);
            Check("Wegnehmen nimmt den ganzen Bauplan, ohne Geld zu schenken", w.Do(CommandType.Cancel, nx + 3, ny + 8) == 1 && w.Orders.Count == 0 && w.Money == money);

            w.Do(CommandType.PlaceBlueprint, nx, ny);
            for (int i = 0; i < 4; i++) w.Do(CommandType.BuyHelper);
            money = w.Money;
            var left = SaveGame.Read(SaveGame.Write(w));
            Check("Baupläne und Baustelle stehen im Spielstand", left.Blueprints.Count == 1 && left.Orders.Count == n && left.BlueprintsFree && left.Checksum() == w.Checksum());
            w.Player.MoveX = 1; Steps(w, 20 * 2); w.Player.MoveX = 1; // läuft weiter weg, als sie sehen kann
            int t = 0; while (w.Orders.Count > 0 && t++ < 4000) w.Step();
            int now = w.Belts.Count + w.Miners.Count + w.Plants.Count + w.Cables.Count + w.Poles.Count;
            Check("Gehilfen bauen ihn allein zu Ende", now == before + n && money - w.Money == price, $"{(t + 40) / 20.0:F1} s, {money - w.Money} $ von {price} $");
        }
        {   // Zu wenig Geld: Es geht weiter, sobald welches da ist
            var w = Empty(30_000);
            for (int i = 0; i < 4; i++) w.Do(CommandType.BuyHelper);
            w.Money = 1_000_000;
            int x = w.StartX - 6, y = w.StartY + 6;
            foreach (var p in Factory()) { if (p.Kind == EntityKind.Miner) w.PutCoal(x + p.X, y + p.Y, 2); w.TryPlace(p.Kind, x + p.X, y + p.Y, p.Dir); }
            Save(w, x, y, x + 5, y + 9);
            w.Money = 25;
            int added = w.Do(CommandType.PlaceBlueprint, x + 12, y);
            Steps(w, 400);
            Check("Ohne Geld bleibt der Rest liegen", w.Orders.Count > 0 && w.Orders.Count < added && w.Money is >= 0 and < 62, $"{w.Orders.Count} von {added} offen, {w.Money} $");
            Check("Minen ohne Kohle bleiben weg, der Rest wird gebaut", added == Factory().Length - 4 && w.Orders.All(o => o.Kind == EntityKind.Plant));
            w.Money = 1000; Steps(w, 100);
            Check("Mit Geld geht es weiter", w.Orders.Count == 0 && w.Plants.Count == 2);
        }
        {   // Kabel und Band auf demselben Feld, beide nur geplant
            var w = Empty();
            int x = w.StartX, y = w.StartY + 14;
            Check("Band und Kabel auf demselben Feld planen", w.TryPlan(EntityKind.Cable, x, y, Dir.East) && w.TryPlan(EntityKind.Belt, x, y, Dir.East) && !w.TryPlan(EntityKind.Pole, x, y, Dir.East) && w.Orders.Count == 2);
            Check("Einzeln wieder streichen", w.CancelOrder(x, y) && w.OrderAt(x, y) is { Kind: EntityKind.Cable } && w.CancelOrder(x, y) && w.Orders.Count == 0 && w.Money == 1_000_000);
        }
        {   // Größter Bauplan: Hinlegen und Bauen darf das Spiel nicht anhalten
            var w = new World(300, 200, 1) { Money = 200_000, BlueprintsFree = true };
            for (int i = 0; i < 4; i++) w.Do(CommandType.BuyHelper);
            w.Money = 200_000;
            for (int cy = 2; cy < 66; cy++) for (int cx = 2; cx < 66; cx++) if ((cx + cy) % 2 == 0) w.TryPlace(EntityKind.Belt, cx, cy, Dir.East); else w.TryPlace(EntityKind.Cable, cx, cy, Dir.East);
            w.Player.X = w.Player.PrevX = 150; w.Player.Y = w.Player.PrevY = 150;
            int saved = Save(w, 2, 2, 65, 65);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int n = w.Do(CommandType.PlaceBlueprint, 118, 118);
            double place = clock.Elapsed.TotalMilliseconds; var ticks = new List<double>();
            for (int i = 0; i < 1000; i++) { clock.Restart(); w.Step(); ticks.Add(clock.Elapsed.TotalMilliseconds); }
            ticks.Sort(); double usual = ticks[^50], worst = ticks[^1]; // einzelne Ausreißer kommen vom Rechner
            Check("Größter Bauplan bleibt flüssig", saved == 1 && n > 3000 && place < 200 && usual < 25 && worst < 250, $"{n} Teile, hinlegen {place:F0} ms, Ticks meist unter {usual:F1}, höchstens {worst:F1} ms, noch {w.Orders.Count} offen, Geld {w.Money}, steht {Enumerable.Range(118,64).Sum(y=>Enumerable.Range(118,64).Count(x=>w.At(x,y)!=null))}");
        }
        {   // Ab der dritten Stadt, und Grenzen
            var w = Empty(); w.BlueprintsFree = false;
            w.TryPlace(EntityKind.Pole, w.StartX, w.StartY + 6, Dir.East);
            Check("Vorher gibt es keine Baupläne", Save(w, w.StartX - 1, w.StartY + 5, w.StartX + 1, w.StartY + 7) == 0);
            var plans = CityPlans.Roll(1, 3);
            var three = new World(140, 60, 1, null, plans.Select((p, i) => City.Square(6 + i * 40, 16, p)).ToList());
            Steps(three, 5); three.Cities[0].Connected = three.Cities[1].Connected = true;
            Steps(three, 40); bool early = three.BlueprintsFree;
            three.Cities[2].Connected = true; Steps(three, 40);
            Check("Frei mit der dritten Stadt am Netz", !early && three.BlueprintsFree);
            var far = Empty();
            for (int cx = 1; cx < 80; cx++) far.TryPlace(EntityKind.Cable, cx, 3, Dir.East);
            Check("Zu großer Bereich wird abgelehnt", Save(far, 0, 0, 90, 6) == 0 && Save(far, 0, 0, 40, 6) == 1);
            Check("Löschen", far.Do(CommandType.DeleteBlueprint, c: 1) == 0 && far.Do(CommandType.DeleteBlueprint) == 1 && far.Blueprints.Count == 0);
            Check("Außer Sicht lässt sich nichts hinlegen", Save(far, 0, 0, 40, 6) == 1 && far.Do(CommandType.PlaceBlueprint, 1, 100) == 0);
        }
    }

    static World With(this World w, long money) { w.Money = money; return w; }
}
