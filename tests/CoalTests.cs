using Fabrik.Sim;

/// <summary>
/// Reicht die Kohle auf Dauer? Was FindCoalWays für jedes Kraftwerk ausrechnet, muss dort auch ankommen, und ein Vertrag, den das Spiel
/// anbietet, muss einen ganzen Tag halten. Mehr Karten: tests vertraege 200
/// </summary>
static class CoalTests
{
    public static void Run(Action<string, bool, string> check, int maps) => TestParts.Run(check, Ways, Reasons, Calms, Exports, Shared, Tight, Scarce, Blinks, Forks, Mixed, Dust, Branches, Retired, Ovens, Strangers, Idle, Fresh, Saves, Cold, C => Promises(C, maps));

    static World Empty() => new(120, 80, 1) { Money = 10_000_000, BlueprintsFree = true, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
    static T Put<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity => w.TryPlace(k, x, y, d) && w.At(x, y) is T e ? e : throw new Exception($"{k} passt nicht auf {x}, {y}");
    static void Line(World w, int x, int y, Dir d, int n) { for (int i = 0; i < n; i++) Put<Belt>(w, EntityKind.Belt, x + i * d.Dx(), y + i * d.Dy(), d); }
    /// <summary>Ein Band nach Osten mit Minen darüber und darunter. Es endet vor Spalte x + long.</summary>
    static void Mines(World w, int x, int y, int mines, int length, bool power = true)
    {
        Line(w, x, y, Dir.East, length);
        for (int i = 0; i < mines; i++)
        {
            int mx = x + i / 2 * 2, my = i % 2 == 0 ? y - 2 : y + 1;
            w.PutCoal(mx, my, 2); Put<Miner>(w, EntityKind.Miner, mx, my, i % 2 == 0 ? Dir.South : Dir.North).OwnPower = power;
        }
    }

    static void Ways(Checker Check)
    {
        void Same(string name, World w, int groups, double least = 0.97)
        {
            w.Step(); var said = w.Plants.Select((p, i) => w._coalWay[i]).Distinct().Select(i => w._coalWayKw[i]).ToArray();
            var got = new long[w.Plants.Count];
            for (int t = 0; t < 20 * 400; t++) { w.Step(); for (int i = 0; i < got.Length; i++) { var p = w.Plants[i]; if (t >= 20 * 100) got[i] += (long)p.Coal * w.EnergyOf(p.Kind, ItemType.Coal) + (long)p.Dust * w.EnergyOf(p.Kind, ItemType.Dust); p.Coal = p.Dust = 0; } }
            var came = w.Plants.Select((p, i) => (Way: w._coalWay[i], Kw: got[i] / (20 * 300))).GroupBy(p => p.Way).Select(g => g.Sum(p => p.Kw)).ToArray();
            Check($"Kohlenweg: {name}", said.Length == groups && came.Zip(said).All(p => p.First <= p.Second * 1.02 && p.First >= p.Second * least), $"gerechnet {string.Join("/", said)}, angekommen {string.Join("/", came)} kW");
        }
        var w = Empty(); Mines(w, 10, 20, 4, 8); Put<Plant>(w, EntityKind.Plant, 18, 19); Same("vier Minen an einem Band", w, 1);
        w = Empty(); Mines(w, 10, 20, 24, 28); Put<Plant>(w, EntityKind.Plant2, 38, 19); Same("mehr Minen, als das Band trägt", w, 1, 0.9);
        w = Empty(); Mines(w, 10, 20, 5, 8); Put<Splitter>(w, EntityKind.Splitter, 18, 20); Line(w, 19, 20, Dir.East, 3); Put<Plant>(w, EntityKind.Plant, 22, 19); Line(w, 18, 21, Dir.South, 5); Put<Plant>(w, EntityKind.Plant, 17, 26, Dir.South);
        Same("ein Splitter teilt auf zwei Kraftwerke auf", w, 1);
        w = Empty(); Mines(w, 10, 20, 24, 28); Put<Splitter>(w, EntityKind.Splitter, 38, 20); Line(w, 39, 20, Dir.East, 3); Put<Plant>(w, EntityKind.Plant2, 42, 19); Line(w, 38, 21, Dir.South, 5); Put<Plant>(w, EntityKind.Plant2, 37, 26, Dir.South);
        Same("vor einem Splitter trägt auch nur ein Band, dahinter kommt nicht mehr an", w, 1, 0.9);
        w = Empty(); Mines(w, 10, 20, 24, 28); Put<Splitter>(w, EntityKind.Splitter, 38, 20); Line(w, 39, 20, Dir.East, 3); Put<Plant>(w, EntityKind.Plant2, 42, 19); Line(w, 38, 21, Dir.South, 5); Put<Plant>(w, EntityKind.Plant2, 37, 26, Dir.South);
        Mines(w, 24, 28, 6, 13); Same("hinter dem Splitter kommt eigene Kohle dazu", w, 1, 0.85);
        w = Empty(); Mines(w, 10, 20, 12, 14); Put<Mill>(w, EntityKind.Mill, 24, 19); w.Step(); var (mx, my) = World.OutputCell(24, 19, w.Mills[0].Size, w.Mills[0].Dir); Line(w, mx, my, Dir.East, 2); Put<Plant>(w, EntityKind.Plant2, mx + 2, my - 1);
        Mines(w, 10, 28, 2, 8); Put<Plant>(w, EntityKind.Plant, 18, 27); Put<Pole>(w, EntityKind.Pole, 21, 25); Put<Pole>(w, EntityKind.Pole, 23, 22); Same("eine Mühle schafft nur, was sie mahlt", w, 2, 0.85);
        w = Empty(); Mines(w, 10, 20, 4, 12); Put<Crossing>(w, EntityKind.Crossing, 22, 20); Line(w, 23, 20, Dir.East, 2); Put<Plant>(w, EntityKind.Plant, 25, 19);
        Mines(w, 10, 10, 2, 12); Line(w, 22, 10, Dir.South, 10); Line(w, 22, 21, Dir.South, 3); Put<Plant>(w, EntityKind.Plant, 21, 24, Dir.South);
        Same("zwei Bänder kreuzen sich, jedes behält seine Kohle", w, 2);
        w = Empty(); Mines(w, 10, 20, 4, 8, power: false); Put<Plant>(w, EntityKind.Plant, 18, 19); w.Step(); Check("Kohlenweg: Minen ohne Strom zählen nicht", w._coalWayKw is [0]);
        w = Empty(); Mines(w, 10, 20, 4, 8); Put<Plant>(w, EntityKind.Plant, 18, 19, Dir.South); w.Step(); Check("Kohlenweg: Von der falschen Seite kommt nichts hinein", w._coalWayKw is [0]);
        w = Empty(); Mines(w, 10, 20, 3, 8); Put<Mill>(w, EntityKind.Mill, 18, 19); Put<Pole>(w, EntityKind.Pole, 19, 23); w.Step();
        var (ox, oy) = World.OutputCell(w.Mills[0].X, w.Mills[0].Y, w.Mills[0].Size, w.Mills[0].Dir); Line(w, ox, oy, Dir.East, 2); Put<Plant>(w, EntityKind.Plant2, ox + 2, oy - 1); w.Step();
        long coal = 3L * 4 * w.MinerSpeedPercent, dust = coal * w.EnergyOf(EntityKind.Plant2, ItemType.Dust) / Miner.ProgressNeeded;
        Check("Kohlenweg: Durch die Mühle zählt sie als Staub", w._coalWayKw is [var kw] && kw == dust, $"{string.Join("/", w._coalWayKw)}, Staub {dust}");
        JunctionTests.Knot(w); w.Step(); Check("Kohlenweg: Ein Band im Kreis stört nicht", w._coalWayKw is [var again] && again == dust);
    }

    /// <summary>Eine Stadt, ein Kraftwerk mit vollem Bunker, und die Zahl der Minen entscheidet.</summary>
    internal static World Two(int mines)
    {
        var plans = CityPlans.Roll(1, 2);
        var w = new World(160, 60, 1, null, [City.Square(20, 26, plans[0]), City.Square(120, 26, plans[1])]) { Money = 1_000_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        w.Boost(4); for (int i = 0; i < 6; i++) { w.TryBuy(Upgrade.CableCapacity); w.TryBuy(Upgrade.BeltSpeed); }
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps); w.Cities[1].SetSteps(1);
        Mines(w, 60, 28, mines, 50); Put<Plant>(w, EntityKind.Plant2, 110, 27);
        for (int x = 110 + World.SizeOf(EntityKind.Plant2); x < 120; x++) w.TryPlace(EntityKind.Cable, x, 28, Dir.East);
        w.Plants[0].Coal = w.Plants[0].Spec.Capacity; for (int i = 0; i < 40; i++) w.Step();
        return w;
    }

    static void Reasons(Checker Check)
    {
        var few = Two(2); var o = few.Cities[1].Offer;
        Check("Voller Bunker, aber nur zwei Minen: Der Vertrag nennt die Kohle als Grund", o is { Fits: false } && few.Plants[0].Stocked && o.Value.FreeKw >= o.Value.NeedKw && o.Value.LastsKw < o.Value.NeedKw && !few.TrySign(1), $"{o}");
        var many = Two(40); o = many.Cities[1].Offer;
        Check("Mit genug Minen passt er", o is { Fits: true }, $"{o}, Minen {many._coalWayKw[0]} kW");
        var near = Two(12); o = near.Cities[1].Offer;
        Check("Reicht die Kohle nur knapp, steht da, was auf Dauer übrig bleibt", o is { Fits: true } n && n.LastsKw < n.FreeKw && n.LastsKw >= n.NeedKw && n.LastsKw == near.Cities[1].NetFreeKw, $"{o}, frei {near.Cities[1].NetFreeKw}");
        for (int i = 0; i < 1_500; i++) many.Step(); // bis das Band voll ist
        many.Plants[0].Coal = 5; many._gridDirty = true; many.Step(); o = many.Cities[1].Offer;
        Check("Ein fast leerer Bunker sperrt ihn nicht, wenn die Minen genug bringen", o is { Fits: true } l && l.FreeKw >= l.NeedKw && many.TrySign(1), $"{o}, Vorrat {many.Plants[0].Stock}");
        for (int i = 0; i < World.DayTicks; i++) many.Step();
        Check("Und hält einen Tag", many.Cities[1].Contract is { ShortTicks: 0 } && many.Fines == 0, $"Strafen {many.Fines} $");
    }

    /// <summary>Unterschreibt in einer Kopie und spielt so lange weiter. Gibt zurück, ob der Vertrag in dieser Zeit ausfiel.</summary>
    static bool Fails(World of, int city, bool anyway = false, int ticks = World.DayTicks) => Fails(of, city, anyway, ticks, out _);
    /// <param name="dark">so viele Ticks fehlte der Stadt etwas</param>
    static bool Fails(World of, int city, bool anyway, int ticks, out int dark, bool sign = true)
    {
        var w = SaveGame.Read(SaveGame.Write(of)); w.Step(); var c = w.Cities[city]; int steps = c.Steps; dark = 0;
        if (sign && !w.TrySign(city)) { if (!anyway) return false; Force(w, city); }
        for (int n = 0; n < ticks; n++) { w.Step(); if (c.Steps > steps) c.SetSteps(steps); if (!c.Lit) dark++; if (c.Contract is { Failing: true }) return true; }
        return false;
    }
    static void Force(World w, int city)
    {
        var c = w.Cities[city]; var o = c.Offer ?? new Offer(c.OfferKw, w.LoyalPrice(c), 0, false);
        c.Contract ??= new Contract { SignedAt = w.Tick }; (c.Contract.Kw, c.Contract.Price, c.Contract.SuppliedKw) = (o.Kw, o.Price, o.Kw); c.Offer = null; w._gridDirty = true;
    }

    /// <summary>Zwölf Windräder oder weniger, dazu ein Kraftwerk an einem Band mit so vielen Minen.</summary>
    internal static World Wind(int mines, int town, int turbines)
    {
        var w = WindTests.Two(1, 60_000, 25_000); w.Boost(4); for (int i = 0; i < 6; i++) w.TryBuy(Upgrade.CableCapacity);
        var a = w.Cities[0]; a.SetSteps(a.MaxSteps * town / 60); WindTests.Park(w, turbines);
        Mines(w, 4, 54, mines, 26); var p = Put<Plant>(w, EntityKind.Plant2, 30, 53); p.Coal = p.Spec.Capacity; WindTests.Wire(w, 34, 54, 58, 54); WindTests.Wire(w, 58, 54, 58, 31);
        a.Offered = true; return w;
    }

    /// <summary>Viel Wind und ein Kraftwerk mit zu wenigen Minen: Der Bunker hilft nur kurz, die Flaute dauert länger.</summary>
    static void Calms(Checker Check)
    {
        int fits = 0, failed = 0, turns = 0, refused = 0, held = 0; var bad = new List<string>(); var lines = new List<string>();
        foreach (var (mines, town, turbines) in new[] { (1, 3, 12), (1, 15, 12), (2, 3, 12), (2, 15, 12), (3, 3, 12), (3, 20, 12), (4, 10, 12), (6, 15, 12), (12, 20, 12), (12, 10, 4), (6, 3, 4) })
        {
            var w = Wind(mines, town, turbines); int next = 0, f = 0, x = 0, r = 0, h = 0, turned = 0; bool? last = null; int steps = w.Cities[0].Steps;
            for (int t = 0; t < World.DayTicks * 3; t++)
            {
                w.Step(); if (w.Cities[0].Steps > steps) w.Cities[0].SetSteps(steps);
                if (w.Cities[0].Offer is not { } o) continue;
                if (last is { } was && was != o.Fits) turned++; last = o.Fits;
                if (t < next) continue; next = t + 1_300;
                if (o.Fits) { f++; if (Fails(w, 0)) { x++; if (bad.Count < 6) bad.Add($"{mines} Minen, Stadt {town} MW, Tick {t}, Wind {w.WindPercent} %: {o}"); } }
                else if (o.FreeKw >= o.NeedKw) { r++; if (!Fails(w, 0, true, World.DayTicks * 10, out int dark) && !Fails(w, 0, true, World.DayTicks * 10, out int before, sign: false) && dark < before + World.DayTicks / 2) h++; }
            }
            fits += f; failed += x; refused += r; held += h; turns += turned; lines.Add($"{mines} Minen, Stadt {town} MW, {turbines} Räder: {f} passten, {x} fielen aus, {r} abgelehnt, davon hätten {h} gehalten, {turned} Wechsel");
        }
        foreach (string l in lines) Console.WriteLine("       " + l);
        Check("Im Windnetz hält jeder angebotene Vertrag auch die Flaute durch", fits > 30 && failed == 0, $"{fits} unterschrieben, {failed} ausgefallen {string.Join("; ", bad)}");
        Check("Und abgelehnt wird nur, was ausfiele oder der Stadt das Licht nähme", refused > 30 && held <= refused / 10, $"{refused} abgelehnt, {held} hätten gehalten");
    }

    /// <summary>Ein Kraftwerk, das seine letzte Kohle für einen Vertrag aufhebt, tut das auch nach dem Laden. Stände ohne diese Angabe und mit unsinniger laden trotzdem.</summary>
    static void Saves(Checker Check)
    {
        // Die Stadt leert den Bunker, der Vertrag hält weiter
        var w = SaveGame.Read(SaveGame.Write(Wind(3, 10, 4))); int held = 0, apart = 0, loads = 0; string first = "", text = ""; // erst nach dem Laden hat die Stadt eine Art, die im Spielstand steht
        for (int t = 0; t < World.DayTicks && w.Cities[0].Contract == null; t++) { w.Step(); w.TrySign(0); }
        for (int t = 0; t < World.DayTicks; t++)
        {
            w.Step(); if (!w.Plants[0].Holding || held++ % 10 != 0) continue;
            loads++; var l = SaveGame.Read(text = SaveGame.Write(w));
            if (l.Plants[0] is not { Holding: true } p || p.FirmKw != w.Plants[0].FirmKw) { apart++; first = "steht nicht im Spielstand"; continue; }
            for (int i = 0; i < 40; i++) w.Step(); for (int i = 0; i < 40; i++) l.Step(); t += 40;
            if (w.Checksum() != l.Checksum()) { apart++; if (first == "") first = $"zuerst bei Schritt {w.Tick}"; }
        }
        Check("Hebt ein Kraftwerk Kohle für einen Vertrag auf, geht es nach dem Laden genauso weiter", loads > 5 && apart == 0, $"{loads} Mal geladen, {apart} Mal anders {first}");
        foreach (int odd in new[] { int.MinValue, -1, int.MaxValue })
        {
            var l = SaveGame.Read(System.Text.RegularExpressions.Regex.Replace(text, "\"FirmKw\":-?\\d+,\"Holding\":(true|false)", $"\"FirmKw\":{odd},\"Holding\":true"));
            var right = SaveGame.Read(text); for (int i = 0; i < 3; i++) { l.Step(); right.Step(); }
            bool fine = l.Plants[0].FirmKw == right.Plants[0].FirmKw && l.Plants[0].Holding == right.Plants[0].Holding;
            for (int i = 0; i < 2_000; i++) l.Step();
            Check($"Ein unsinniger Wert ({odd}) ist nach dem ersten Rechnen weg", fine && l.Cities[0].Contract is { Failing: false }, $"{l.Plants[0].FirmKw} kW, Vertrag {l.Cities[0].Contract?.SuppliedKw} von {l.Cities[0].Contract?.Kw} kW");
        }
    }

    /// <summary>Ein Ofen mit weniger als keiner Glut gibt es nur in beschädigten Spielständen. 0.12 hat sie gespielt, also darf auch jetzt nichts hängen bleiben.</summary>
    static void Cold(Checker Check)
    {
        int cases = 0, stuck = 0; string first = "";
        foreach (int fire in new[] { -1, -1_000_000, int.MinValue }) foreach (int coal in new[] { 0, 3 }) foreach (bool deal in new[] { false, true })
        {
            var w = SaveGame.Read(SaveGame.Write(DealYards.Fork(6, 0, true, 100_000))); if (deal) Force(w, 1); for (int i = 0; i < 200; i++) w.Step();
            var l = SaveGame.Read(System.Text.RegularExpressions.Regex.Replace(SaveGame.Write(w), "\"Coal\":\\d+,\"Fire\":-?\\d+", $"\"Coal\":{coal},\"Fire\":{fire}")); cases++;
            bool odd = l.Plants.All(p => p.Fire == fire && p.Coal == coal);
            if (!odd || !Task.Run(() => { for (int i = 0; i < 3_000; i++) l.Step(); }).Wait(TimeSpan.FromSeconds(60))) { stuck++; if (first == "") first = $"zuerst mit {fire} und {coal} Stück Kohle, Vertrag {deal}, gelesen {odd}"; }
        }
        Check("Ein Kraftwerk mit unsinniger Glut im Spielstand hängt das Spiel nicht auf", cases == 12 && stuck == 0, $"{cases} Stände, {stuck} hängen {first}");
    }

    /// <summary>Verträge gehen der Fernleitung vor. Dass sie die Bunker leer hält, darf keinen sperren.</summary>
    static void Exports(Checker Check)
    {
        foreach (var (mines, evening) in new[] { (8, 100), (8, 105), (16, 100), (7, 100) })
        {
            var w = ExportTests.Mined(mines, evening, 100); w.Money = 100_000_000; w.Do(CommandType.RealmOpen, 0); w.Do(CommandType.Trade, 0); var b = w.Realm[Layer.Country]!;
            foreach (var p in b.Places.Skip(1).OrderBy(p => b.Map.Distance(b.Places[0].Cell, p.Cell))) if (ExportTests.Road(w, b, b.Places[0].Cell, p.Cell)) break;
            foreach (var c in w.Cities) c.Offered = true;
            for (int i = 0; i < 6_000; i++) w.Step();
            int seen = 0, fits = 0, full = 0, next = 0, tried = 0, failed = 0; long sent = 0, stock = 0;
            for (int t = 0; t < World.DayTicks; t++)
            {
                w.Step(); if (w.Cities[1].Offer is not { } o) continue;
                seen++; sent += w.ExportKw; stock += w.Plants.Sum(p => p.Stock); if (o.Fits) fits++; if (w.Plants.All(p => p.Stocked)) full++;
                if (o.Fits && t >= next) { next = t + 3_000; tried++; if (Fails(w, 1)) failed++; }
            }
            Check($"Neben der Fernleitung bleibt der Vertrag möglich und hält ({mines} Minen je Kraftwerk, abends {evening} %)", seen > 0 && sent / seen > 5_000 && fits >= seen * 9 / 10 && failed == 0,
                $"{fits} von {seen} Ticks, {tried} unterschrieben, {failed} ausgefallen, hinaus im Schnitt {sent / Math.Max(1, seen)} kW, Vorrat {stock / Math.Max(1, seen) / 3}, alle Bunker voll in {full} Ticks; {w.Cities[1].Offer}");
        }
    }

    /// <summary>Zwei Städte in zwei Kabelnetzen, jede mit eigenem Kraftwerk. An gemeinsamen Masten dazwischen stehen Elektro-Öfen.</summary>
    /// <param name="wired">Hängt das Kraftwerk der ersten Stadt an ihrem Kabel, oder nur an den Masten?</param>
    static World Pair(int first, int second, int furnaces, bool wired = true, int goal = 40_000)
    {
        City Town(int x, int y) => City.Square(x, y, CityPlans.Of(0, 1) with { GoalKw = goal, Type = CityTypes.Small with { EveningPercent = 100, NightPercent = 100 } });
        var w = new World(140, 90, 1, new MapData(140, 90, 1, Biomes.Meadow) { Start = (4, 84) }, [Town(110, 16), Town(110, 56)]) { Money = 100_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
        WindTests.Learn(w, Tech.SmokeFilters, Tech.Wind, Tech.Batteries, Tech.ElectricFurnace);
        for (int i = 0; i < 6; i++) { w.TryBuy(Upgrade.CableCapacity); w.TryBuy(Upgrade.BeltSpeed); }
        foreach (var (y, mines) in new[] { (20, first), (60, second) })
        {
            Mines(w, 10, y, mines, 40); var p = Put<Plant>(w, EntityKind.Plant2, 50, y - 1); p.Coal = p.Spec.Capacity; if (wired || y > 20) WindTests.Wire(w, 54, y, 109, y); else Put<Pole>(w, EntityKind.Pole, 56, 21);
        }
        for (int y = 21; y < 60; y += 6) Put<Pole>(w, EntityKind.Pole, 60, y); Put<Pole>(w, EntityKind.Pole, 60, 59);
        for (int i = 0; i < furnaces; i++) Put<Works>(w, EntityKind.ElectricFurnace, 62, 30 + 6 * i);
        foreach (var c in w.Cities) c.SetSteps(1); w.Cities[1].Offered = true; w.Cities[1].Trust = 0;
        return w;
    }

    /// <summary>Zwei Kabelnetze an denselben Masten teilen sich die Fabrik. Dann kann das eine dem anderen Luft verschaffen.</summary>
    static void Shared(Checker Check)
    {
        foreach (int mines in new[] { 16, 3 })
        {
            var w = Pair(mines, mines, 4); for (int i = 0; i < 400; i++) w.Step();
            int most = 0; for (int steps = 1; steps <= w.Cities[1].MaxSteps; steps++) // so weit, dass das eigene Kraftwerk allein nicht mehr reicht
            {
                w.Cities[1].SetSteps(steps); w._gridDirty = true; w.Step(); if (w.Cities[1].Offer is not { } o) continue;
                int own = w.Plants[1].AvailableKw - w.Plants[1].LoadKw; if (o.Fits && own < o.NeedKw) most = steps; if (own < o.NeedKw - 12_000) break;
            }
            if (mines == 3) { Check("Ohne Kohle hilft auch der andere nicht", most == 0, $"{w.Cities[1].Offer}"); continue; }
            if (most > 0) { w.Cities[1].SetSteps(most); w._gridDirty = true; w.Step(); }
            Check("Über gemeinsame Masten hilft das andere Netz mit, und der Vertrag hält", most > 0 && w.Cities[1].Offer is { Fits: true } && !w.SameNet(w.Cities[0], w.Cities[1]) && !Fails(w, 1),
                $"Stufe {most}, Fabrik {w.FactoryKw} kW, Lasten {string.Join("/", w.Plants.Select(p => $"{p.LoadKw} von {p.AvailableKw}"))}, {w.Cities[1].Offer}");
        }
    }

    /// <summary>Gemeinsame Fabrik und knappe Kohle: Was ein Netz dem anderen abnehmen kann, zählt nur einmal, und nur, solange es dort noch etwas abzunehmen gibt.</summary>
    static void Tight(Checker Check)
    {
        int signed = 0, helped = 0; var bad = new List<string>();
        foreach (bool wired in new[] { true, false }) foreach (int furnaces in new[] { 1, 2 }) foreach (int first in new[] { 6, 16 }) for (int mines = 3; mines <= 8; mines++)
        {
            var w = Pair(first, mines, furnaces, wired, 60_000); for (int i = 0; i < 400; i++) w.Step();
            for (int trust = 0; trust <= ContractRules.MaxTrust; trust++)
            {
                var c = w.Cities[1]; c.Trust = trust; w._gridDirty = true; for (int i = 0; i < 200; i++) { w.Step(); c.SetSteps(1); }
                if (c.Offer is not { Fits: true } o) continue;
                bool help = w.Plants[1].AvailableKw - w.Plants[1].LoadKw < o.NeedKw; string about = $"{(wired ? "" : "nur Masten, ")}{furnaces} Öfen, {first}+{mines} Minen, Vertrauen {trust}: {o}";
                if (Fails(w, 1)) { bad.Add(about); break; }
                signed++; if (help) helped++; w.TrySign(1);
            }
        }
        Check("Gemeinsame Fabrik, knappe Kohle: Jeder angebotene Vertrag und jede Erweiterung hält", signed > 40 && bad.Count == 0, $"{signed} unterschrieben, {bad.Count} ausgefallen {string.Join("; ", bad.Take(4))}");
        {   // Zwei Kraftwerke, eins hängt nur an den Masten. Es übernimmt die Fabrik, und das andere wird frei
            var w = Pair(16, 16, 2, false, 90_000); w.Cities[1].Trust = 0; int most = 0; bool holds = true;
            for (int trust = 0; trust <= ContractRules.MaxTrust; trust++)
            {
                w.Cities[1].Trust = trust; w._gridDirty = true; for (int i = 0; i < 400; i++) { w.Step(); w.Cities[1].SetSteps(1); }
                if (w.Cities[1].Offer is not { Fits: true } o) continue; int own = w.Plants[1].AvailableKw - w.Plants[1].LoadKw; if (own >= o.NeedKw) continue;
                most = o.NeedKw - own; holds &= !Fails(w, 1);
            }
            Check("Auch ein Kraftwerk, das nur an den Masten hängt, nimmt dem anderen die Fabrik ab", most > 0 && holds, $"{most} kW kämen von dort, {w.Cities[1].Offer}, Lasten {string.Join("/", w.Plants.Select(p => $"{p.LoadKw} von {p.AvailableKw}"))}");
        }
        {   // In der Pause das einzige Kraftwerk abgerissen: Das Angebot von eben gilt nicht mehr
            var w = Two(40); bool fits = w.Cities[1].Offer is { Fits: true }; w.Remove(w.Plants[0].X, w.Plants[0].Y);
            Check("Nach einem Abriss in der Pause lässt sich der Vertrag nicht mehr unterschreiben", fits && w.Do(CommandType.SignContract, 1) == 0 && w.Cities[1].Contract == null, $"passte {fits}, Vertrag {w.Cities[1].Contract?.Kw}");
        }
    }

    /// <summary>Ein Vertrag, für den die Kohle nicht reicht: Er pendelt sich ein, statt mit jedem Stück Kohle an und aus zu gehen, und nach dem Laden geht alles genauso weiter.</summary>
    static void Scarce(Checker Check)
    {
        int most = 0, full = 0; string where = ""; // mit einer einzigen Mine blinkte es schon immer 1.800 mal am Tag, jedes Stück Kohle reicht dann nur für Sekunden
        for (int mines = 1; mines <= 14; mines++)
        {
            var w = Two(mines); var c = w.Cities[1]; Force(w, 1); int turns = 0, last = 0, lack = 0;
            for (int t = 0; t < World.DayTicks * 2; t++)
            {
                w.Step(); if (c.Steps > 6) c.SetSteps(6); if (t < World.DayTicks) continue;
                int now = c.Contract!.SuppliedKw; if (now != last) turns++; if (now < c.Contract.Kw) lack++; last = now;
            }
            if (lack == 0) full++; if (turns > most) (most, where) = (turns, $"bei {mines} Minen");
        }
        Check("Ein Vertrag mit zu wenig Kohle flackert nicht", most is > 0 and < 2_000, $"höchstens {most} Wechsel am Tag {where}");
        Check("Und reicht die Kohle nur für ihn, fehlt ihm nichts", full >= 4, $"mit {full} von 14 Minenzahlen ohne Lücke");

        int loads = 0, apart = 0; string first = "";
        foreach (var (a, b, turbines) in new[] { (1, 1, 0), (3, 2, 0), (5, 3, 0), (8, 1, 0), (4, 4, 0), (6, 5, 0), (6, 4, 8), (3, 2, 6) })
        {
            var w = SaveGame.Read(SaveGame.Write(Beside(a, b, turbines))); for (int i = 0; i < 200; i++) w.Step(); Force(w, 0); w.Cities[0].Contract!.Kw = 35_000; for (int i = 0; i < 3_000; i++) w.Step();
            for (int n = 0; n < 150; n++)
            {
                for (int i = 0; i < 53; i++) w.Step(); var l = SaveGame.Read(SaveGame.Write(w)); loads++;
                for (int i = 0; i < 40; i++) { w.Step(); l.Step(); }
                if (w.Checksum() != l.Checksum()) { apart++; if (first == "") first = $"zuerst mit {a}+{b} Minen vor Tick {w.Tick}"; }
            }
        }
        Check("Zwei Kraftwerke mit zu wenig Kohle an einem Vertrag: Nach dem Laden geht es genauso weiter", loads > 1_000 && apart == 0, $"{loads} mal geladen, {apart} anders {first}");
    }

    /// <summary>
    /// Neben einem Vertrag reicht die Kohle nicht mehr ganz für eine zweite Stadt. Das Kraftwerk hebt den Rest für den Vertrag auf, und sein Druck muss sich trotzdem
    /// auf den Nachschub einpendeln. Sonst geht das Licht der Stadt alle zwei Sekunden an und aus, und jedes Mal wird das ganze Netz neu verteilt.
    /// </summary>
    static void Blinks(Checker Check)
    {
        int worst = 0, short_ = 0, cases = 0; string where = ""; var gate = new object();
        void Watch(string name, World w, int deal, int city)
        {
            w = SaveGame.Read(SaveGame.Write(w)); var d = w.Cities[0]; var c = w.Cities[city]; int size = d.Steps;
            void Step() { w.Step(); if (city != 0 && d.Steps > size) d.SetSteps(size); }
            for (int i = 0; i < 400; i++) Step();
            d.Offered = true; d.Contract = new Contract { SignedAt = w.Tick, Kw = deal, Price = 50, SuppliedKw = deal }; w._gridDirty = true; for (int i = 0; i < World.DayTicks; i++) Step();
            int turns = 0, lack = 0; bool lit = c.Lit; for (int i = 0; i < World.DayTicks * 2; i++) { Step(); if (c.Lit != lit) turns++; lit = c.Lit; if (d.Contract!.SuppliedKw < deal) lack++; }
            lock (gate) { cases++; short_ += lack; if (turns / 2 > worst) (worst, where) = (turns / 2, name); }
        }
        World Side(int[] mines)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 100_000), DealYards.Town(150, 56, 100_000));
            for (int i = 0; i < mines.Length; i++) DealYards.Row(w, 20 + 14 * i, mines[i], i == 0 ? 149 : 100);
            WindTests.Wire(w, 100, 20, 100, 60); WindTests.Wire(w, 100, 60, 149, 60); w.Cities[0].SetSteps(1); w.Cities[1].SetSteps(4); return w;
        }
        Parallel.Invoke(new ParallelOptions { MaxDegreeOfParallelism = 4 }, [
            .. new (int[] Mines, int Deal)[] { ([6], 15_000), ([5, 2], 20_000), ([4, 3], 20_000), ([3, 2], 12_000), ([4, 4], 25_000), ([5, 5, 5], 40_000), ([6, 1, 4], 30_000) }.Select(s => (Action)(() => Watch($"{string.Join("+", s.Mines)} Minen, {s.Deal / 1000} MW", Side(s.Mines), s.Deal, 1))),
            () => { var w = DealYards.Fork(6, 0, true, 100_000); w.Cities[0].SetSteps(1); w.Cities[1].SetSteps(4); Watch("Splitter mit 6 Minen, 15 MW", w, 15_000, 1); },
            () => Watch("Sonne, 6 Batterien, 4 Minen, 25 MW", LullTests.Build(new LullTests.Site(1, 12, 0, 6, 0, 1, 4, "", 8)), 25_000, 0)]);
        Check("Knappe Kohle neben einem Vertrag: Die Städte blinken nicht", cases == 9 && worst <= 100, $"höchstens {worst} mal am Tag an oder aus ({where})");
        Check("Und der Vertrag bekommt trotzdem alles", short_ == 0, $"{short_} Ticks zu wenig");
    }

    /// <summary>Zwei Kraftwerke an einem Splitter. Was erst hinter ihm dazukommt, gelangt nur zu einem davon.</summary>
    static void Forks(Checker Check)
    {
        var w = DealYards.Fork(2, 14, false, 125_000); w.Step();
        Check("Kohlenweg: Minen am Ast des Nachbarn zählen nur für ihn", w._coalWay[0] == w._coalWay[1] && w._plantCoalKw[1] == 2 * 4_000 && w._plantCoalKw[0] == 16 * 4_000, $"{string.Join("/", w._plantCoalKw)} kW");
        var cases = new List<(string, Func<World>)>();
        foreach (var (stem, branch) in new[] { (2, 14), (1, 8), (3, 12) }) foreach (int goal in new[] { 50_000, 75_000, 100_000, 125_000, 175_000 }) foreach (bool same in new[] { false, true })
            if (stem < 3 || goal >= 100_000 && !same) cases.Add(($"{stem} Minen am Stamm, {branch} am Ast, Stadt {goal} kW, {(same ? "ein Netz" : "zwei Netze")}", () => DealYards.Fork(stem, branch, same, goal)));
        cases.Add(("genug am Stamm", () => DealYards.Fork(12, 2, false, 75_000)));
        var (signed, failed, first) = DealYards.Count(cases, city: 1);
        Check("Kein Vertrag baut auf Kohle, die nur beim Nachbarn ankommt", signed > 0 && failed == 0, $"{cases.Count} Anlagen, {signed} unterschrieben, {failed} ausgefallen {first}");
    }

    /// <summary>Kraftwerk 1 holt aus demselben Stück Kohle weniger heraus als Kraftwerk 2.</summary>
    static void Mixed(Checker Check)
    {
        var cases = new List<(string, Func<World>)>(); var alike = new List<(string, Func<World>)>();
        foreach (var (mines, goal, trust) in new[] { (7, 100_000, 1), (8, 100_000, 2), (10, 125_000, 2), (12, 125_000, 3), (14, 125_000, 4), (12, 100_000, 1) })
            foreach (var kind in new[] { EntityKind.Plant, EntityKind.Plant2 })
                (kind == EntityKind.Plant ? cases : alike).Add(($"{mines} Minen", () => { var w = DealYards.Fork(mines, 0, true, goal, kind); w.Cities[0].SetSteps(1); (w.Cities[1].Offered, w.Cities[1].Trust) = (true, trust); w.Boost(3); return w; }));
        var (signed, failed, first) = DealYards.Count(cases, city: 1, days: 3, grow: true); var same = DealYards.Count(alike, city: 1, days: 3, grow: true);
        Check("Verschiedene Kraftwerke an einem Band: Was angeboten wird, hält drei Tage", signed > 0 && failed == 0 && same is { Signed: > 0, Failed: 0 }, $"{cases.Count} Anlagen, {signed} unterschrieben, {failed} ausgefallen {first}, bei gleichen Kraftwerken {same.Signed} und {same.Failed} {same.First}");
    }

    /// <summary>Kraftwerk 2 und 3 an einem Band mit Kohlenstaub: Jedes verbrennt seinen Anteil mit seinem eigenen Wert.</summary>
    static void Dust(Checker Check)
    {
        const EntityKind Two = EntityKind.Plant2, Three = EntityKind.Plant3; var rows = new List<string>(); bool close = true;
        foreach (int mines in new[] { 4, 12 })
            foreach (var (a, b) in new[] { (Two, Two), (Three, Three), (Three, Two), (Two, Three) })
            {
                var w = DealYards.Dusty(mines, a, b, 60_000); DealYards.Plant(w, 62, 31, EntityKind.Plant).Endless = true; w.Boost(5); long got = 0; w.Step(); // das dritte versorgt nur die Mühlen
                for (int t = 0; t < 8_000; t++)
                {
                    w.Step(); foreach (var c in w.Cities) c.SetSteps(1);
                    foreach (var p in w.Plants.Take(2)) { if (t >= 2_000) got += (long)p.Dust * w.EnergyOf(p.Kind, ItemType.Dust) + p.LoadKw; p.Dust = 0; }
                }
                long said = w._coalWayKw[w._coalWay[0]]; got /= 6_000; close &= got <= said * 1.02 && got >= said * 0.97; rows.Add($"{mines} Minen {a}+{b}: {said}, {got} kW");
            }
        Check("Verschiedene Kraftwerke an einem Band mit Kohlenstaub: Es kommt an, was gerechnet ist", close, string.Join("; ", rows));

        long alone = DealYards.Dusty(8, Two, Two, 60_000) is var two && Stepped(two) ? two._coalWayKw[0] : 0; var still = DealYards.Dusty(8, Two, Three, 60_000, dry: true); still.Step();
        Check("Ein Kraftwerk 3 ohne Pumpe steht still: Den Staub verbrennt das andere", still._coalWayKw is [var kw] && kw == alone && still._plantShareKw[1] == 0 && still._plantShareKw[0] == kw, $"{string.Join("/", still._coalWayKw)} kW, zwei Kraftwerke 2 {alone} kW");

        var cases = from m in new[] { 7, 9, 10, 12 } from goal in new[] { 60_000, 125_000 } from trust in new[] { 2, 4 } from steps in new[] { 3, 20 } from flip in new[] { false, true }
                    select ($"{m} Minen, {goal} kW, Vertrauen {trust}, {steps} Stockwerke{(flip ? ", getauscht" : "")}", (Func<World>)(() => { var w = DealYards.Dusty(m, flip ? Two : Three, flip ? Three : Two, goal); w.Boost(3); w.Cities[0].SetSteps(steps); (w.Cities[1].Offered, w.Cities[1].Trust) = (true, trust); return w; }));
        var (signed, failed, first) = DealYards.Count(cases, city: 1, settle: 3_000, days: 3);
        Check("Kraftwerk 2 und 3 an einem Staubband: Was angeboten wird, hält drei Tage", signed > 10 && failed == 0, $"{signed} unterschrieben, {failed} ausgefallen {first}");
        static bool Stepped(World w) { w.Step(); return true; }
    }

    /// <summary>In Netzen mit Sonne zählen Kraftwerke nicht mit, die nur noch dastehen. Sonst bremst jedes stehen gelassene die Städte, als fehlte nachts Kohle.</summary>
    static void Retired(Checker Check)
    {
        World Sunny(Action<World>? add = null)
        {
            var w = DealYards.Dusty(12, EntityKind.Plant3, EntityKind.Plant3, 60_000); w.Boost(2); DealYards.Solar(w, 112, 64); DealYards.Solar(w, 121, 64); WindTests.Wire(w, 111, 61, 111, 68); WindTests.Wire(w, 112, 68, 130, 68);
            add?.Invoke(w); foreach (var c in w.Cities) c.SetSteps(3); for (int i = 0; i < 4 * World.DayTicks; i++) w.Step(); return w;
        }
        void Old(World w, bool wired, int mines = 0)
        {
            for (int i = 0; i < 2; i++) { Put<Plant>(w, EntityKind.Plant2, 96, 79 + 10 * i); if (wired) WindTests.Wire(w, 100, 80 + 10 * i, 110, 80 + 10 * i); }
            if (wired) WindTests.Wire(w, 110, 61, 110, 90); if (mines > 0) { DealYards.Line(w, 56, 80, Dir.East, 40); DealYards.Mines(w, 56, 80, mines); }
        }
        var all = new[] { Sunny(), Sunny(w => Old(w, false)), Sunny(w => Old(w, true)), Sunny(w => Old(w, false, 16)) }; var steps = all.Select(w => w.Cities.Sum(c => c.Steps)).ToArray();
        Check("Sonne: alte Kraftwerke ohne Kabel oder ohne Kohle bremsen keine Stadt, und ihre Minen zählen nicht für die anderen", steps[0] > 60 && steps.All(s => Math.Abs(s - steps[0]) <= 2), $"Stockwerke {string.Join("/", steps)}");
    }

    /// <summary>Kraftwerk 2 mit Minen und zwei Solarfeldern für zwei Städte. Daneben ein altes Kraftwerk ohne Kabel, an dessen Band noch Öfen hängen.</summary>
    static World Sunlit(int mines, int old = 0, int ovens = 0)
    {
        var w = DealYards.Land(DealYards.Town(150, 16, 60_000), DealYards.Town(150, 56, 60_000)); DealYards.Row(w, 20, mines); WindTests.Wire(w, 110, 20, 110, 68); WindTests.Wire(w, 110, 60, 149, 60);
        DealYards.Solar(w, 112, 64); DealYards.Solar(w, 121, 64); WindTests.Wire(w, 111, 68, 130, 68);
        if (old > 0)
        {
            DealYards.Line(w, 10, 90, Dir.East, 30); DealYards.Mines(w, 10, 90, old); int x = 40;
            for (int i = 0; i < ovens; i++, x += 5) { Put<Splitter>(w, EntityKind.Splitter, x, 90); DealYards.Line(w, x + 1, 90, Dir.East, 4); DealYards.Line(w, x, 91, Dir.South, 2); Put<Works>(w, EntityKind.Furnace, x - 1, 93, Dir.South); }
            DealYards.Plant(w, x, 89, EntityKind.Plant); for (int k = 38; k < 112; k += 6) Put<Pole>(w, EntityKind.Pole, k, 97); for (int y = 91; y > 66; y -= 6) Put<Pole>(w, EntityKind.Pole, 109, y);
        }
        w.Boost(2); foreach (var c in w.Cities) c.SetSteps(3); return w;
    }
    /// <summary>So viele Ticks fehlte einer Stadt am Ende Strom.</summary>
    static int Dark(World w, int days, int last, int city = -1)
    {
        int dark = 0;
        for (int t = 0; t < days * World.DayTicks; t++) { w.Step(); if (t >= (days - last) * World.DayTicks && (city < 0 ? w.SuppliedKw < w.DemandKw : w.Cities[city].SuppliedKw < w.Cities[city].DemandKw)) dark++; }
        return dark;
    }

    /// <summary>In Netzen mit Sonne zählt je Kohlenweg, was dessen Öfen übrig lassen. Öfen und Minen an einem anderen Band gehen die Stadt nichts an.</summary>
    static void Ovens(Checker Check)
    {
        var bare = Sunlit(8, 8, 6); var busy = Sunlit(8, 8, 6); (bare.Player.X, bare.Player.Y) = (39.5, 91.5); bare.Remove(39, 90); Dark(bare, 4, 1); Dark(busy, 4, 1); int a = bare.Cities.Sum(c => c.Steps), b = busy.Cities.Sum(c => c.Steps);
        Check("Sonne: Öfen am Band eines alten Kraftwerks bremsen die Stadt nicht mehr, als sie Strom brauchen", busy.Factories.All(f => f.Feeder != null) && a > 20 && Math.Abs(a - b) <= 2, $"Stockwerke {a} und {b}");
        int way = busy._coalWay[1]; long eats = 6L * busy.EnergyOf(EntityKind.Plant, ItemType.Coal) / 40;
        Check("Kohlenweg: Was Öfen am selben Band brauchen, geht in Netzen mit Sonne ab", busy._coalWayKw[way] > eats && Math.Abs(busy._coalWayKw[way] - eats - busy._coalWayRestKw[way]) <= 10 && busy._coalWayRestKw[1 - way] == busy._coalWayKw[1 - way], $"{string.Join("/", busy._coalWayKw)} kW, übrig {string.Join("/", busy._coalWayRestKw)}, Öfen {eats}");

        var w = Sunlit(6, 8); int before = Dark(w, 5, 2), had = w.Cities.Sum(c => c.Steps); long steady = w.PlanOf(w.Cities[0])!.SteadyKw;
        var old = w.Plants[1]; (w.Player.X, w.Player.Y) = (old.X - 0.5, old.Y - 0.5); w.Remove(old.X, old.Y); int after = Dark(w, 5, 2);
        Check("Sonne: Wird nur das alte Kraftwerk abgerissen, zählen seine Minen trotzdem nicht", w.Plants.Count == 1 && before == 0 && after == 0 && had > 15, $"dunkel {before} und {after} Ticks, Stockwerke {had} und {w.Cities.Sum(c => c.Steps)}, auf Dauer {steady} und {w.PlanOf(w.Cities[0])!.SteadyKw} kW");
    }

    /// <summary>Zwei Netze ohne Verbindung, nur das untere hat Sonne. Die vielen Minen oben helfen ihm nicht.</summary>
    static void Strangers(Checker Check)
    {
        World Two(int above, int below)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 60_000), DealYards.Town(150, 56, 100_000)); if (above > 0) DealYards.Row(w, 20, above); DealYards.Row(w, 60, below);
            DealYards.Solar(w, 112, 64); DealYards.Solar(w, 121, 64); WindTests.Wire(w, 110, 60, 110, 68); WindTests.Wire(w, 111, 68, 130, 68); w.Boost(2); foreach (var c in w.Cities) c.SetSteps(3); return w;
        }
        var alone = Two(0, 4); var with = Two(12, 4); int a = Dark(alone, 6, 3, 1), b = Dark(with, 6, 3, 1);
        Check("Sonne: Minen an einem fremden Netz lassen die Stadt nicht zu weit wachsen", a == 0 && b == 0 && alone.Cities[1].Steps > 8 && with.Cities[1].Steps == alone.Cities[1].Steps, $"dunkel {a} und {b} Ticks, Stockwerke {alone.Cities[1].Steps} und {with.Cities[1].Steps}");
    }

    /// <summary>Am einen Ast haben die Minen Mühlen, der andere bleibt roh: Staub zählt nur bei dem Kraftwerk, zu dem er gelangt. Und eins ohne Kabel nimmt nichts weg.</summary>
    static void Branches(Checker Check)
    {
        World Branch(int stem, int branch, EntityKind first, EntityKind second)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 200_000), DealYards.Town(150, 56, 200_000)); w.Learn(Tech.Purification); w.Learn(Tech.FastMills);
            DealYards.Line(w, 10, 40, Dir.East, 30); DealYards.Mines(w, 10, 40, stem); Put<Splitter>(w, EntityKind.Splitter, 40, 40); DealYards.Line(w, 41, 40, Dir.East, 29);
            for (int i = 0; i < branch; i++)
            {
                int x = 44 + i / 2 * 2, y = i % 2 == 0 ? 36 : 43; var d = i % 2 == 0 ? Dir.South : Dir.North;
                w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y, d).OwnPower = true; Put<Mill>(w, EntityKind.Mill, x, i % 2 == 0 ? 38 : 41, d);
            }
            DealYards.Plant(w, 70, 39, first); DealYards.Line(w, 40, 41, Dir.South, 29); DealYards.Line(w, 40, 70, Dir.East, 30); DealYards.Plant(w, 70, 69, second);
            WindTests.Wire(w, 74, 40, 110, 40); WindTests.Wire(w, 74, 70, 110, 70); WindTests.Wire(w, 110, 20, 110, 70); WindTests.Wire(w, 111, 20, 149, 20); WindTests.Wire(w, 111, 60, 149, 60);
            for (int x = 41; x <= 69; x += 7) { Put<Pole>(w, EntityKind.Pole, x, 35); Put<Pole>(w, EntityKind.Pole, x + 1, 45); }
            Put<Pole>(w, EntityKind.Pole, 72, 44); Put<Pole>(w, EntityKind.Pole, 72, 37); return w;
        }
        var rows = new List<string>(); bool close = true;
        void Compare(string name, World w)
        {
            DealYards.Plant(w, 62, 31, EntityKind.Plant).Endless = true; w.Boost(5); long got = 0; w.Step(); // das dritte versorgt nur die Mühlen
            for (int t = 0; t < 8_000; t++)
            {
                w.Step(); foreach (var c in w.Cities) c.SetSteps(1);
                foreach (var p in w.Plants.Take(2)) if (p.HasUse) { if (t >= 2_000) got += (long)p.Dust * w.EnergyOf(p.Kind, ItemType.Dust) + (long)p.Coal * w.EnergyOf(p.Kind, ItemType.Coal) + p.LoadKw; p.Dust = p.Coal = 0; }
            }
            long said = w._coalWayKw[w._coalWay[0]]; got /= 6_000; close &= got <= said * 1.02 && got >= said * 0.97; rows.Add($"{name}: {said}, {got} kW");
        }
        const EntityKind Two = EntityKind.Plant2, Three = EntityKind.Plant3;
        foreach (var (stem, branch) in new[] { (8, 8), (4, 12) }) foreach (var (a, b) in new[] { (Three, Two), (Two, Three) }) Compare($"{stem} roh, {branch} mit Mühle, {a}+{b}", Branch(stem, branch, a, b));
        Check("Mühlen nur an einem Ast: Der Staub zählt nur, wo er hinkommt", close, string.Join("; ", rows)); rows.Clear(); close = true;
        foreach (int mines in new[] { 8, 12 })
        {
            var w = DealYards.Dusty(mines, Three, Two, 200_000); for (int x = 74; x < 110; x++) { (w.Player.X, w.Player.Y) = (x + 0.5, 51.5); w.Remove(x, 50); }
            foreach (int x in new[] { 62, 69 }) { (w.Player.X, w.Player.Y) = (x + 0.5, 46.5); w.Remove(x, 45); }
            foreach (int y in new[] { 35, 40, 45 }) Put<Pole>(w, EntityKind.Pole, 13, y); Compare($"{mines} Minen, das zweite ohne Kabel", w); close &= !w.Plants[1].HasUse;
        }
        Check("Ein Kraftwerk ohne Kabel nimmt dem anderen am selben Band nichts weg", close, string.Join("; ", rows));
    }

    /// <summary>Was gerade nicht arbeiten kann, bringt auch keine Kohle: eine Mühle ohne Mast, ein Koker ohne Schweröl.</summary>
    static void Idle(Checker Check)
    {
        World Mill(bool power)
        {
            var w = DealYards.Land(DealYards.Town(150, 16, 50_000)); DealYards.Line(w, 10, 20, Dir.East, 26); DealYards.Mines(w, 10, 20, 6); var mill = Put<Mill>(w, EntityKind.Mill, 36, 19); w.Step();
            var (x, y) = World.OutputCell(36, 19, mill.Size, mill.Dir); DealYards.Line(w, x, y, Dir.East, 60 - x); DealYards.Plant(w, 60, y - 1); WindTests.Wire(w, 64, y, 149, y);
            if (power) { for (int p = 40; p < 70; p += 6) Put<Pole>(w, EntityKind.Pole, p, y + 3); Put<Pole>(w, EntityKind.Pole, 68, y + 1); }
            w.Cities[0].SetSteps(3); return w;
        }
        var (with, without) = (DealYards.Try(Mill(true), 0), DealYards.Try(Mill(false), 0));
        Check("Eine Mühle zählt für einen Vertrag nur mit Strom", with is { Signed: true, Failed: false } && !without.Signed, $"mit Mast {with}, ohne {without.Offer}");

        var c = DealYards.Land(DealYards.Town(150, 16, 50_000)); WindTests.Learn(c, Tech.Blasting, Tech.Oil, Tech.Gas); c.Used[(int)ItemType.Oil] = OilRules.BurnedToUnlock;
        DealYards.Row(c, 20, 2); c.Step(); long before = c._coalWayKw[0];
        for (int y = 21; y < 30 && c.Refiners.Count == 0; y++) if (c.TryPlace(EntityKind.Coker, 34, y, Dir.North)) { c.Step(); if (c.Refiners[^1].Target == null) c.Remove(34, y); }
        c.Step(); Check("Ein Koker ohne Schweröl bringt keinen Koks", c.Refiners is [{ Target: Belt }] && c._coalWayKw[0] == before, $"{before} und {c._coalWayKw[0]} kW");
    }

    /// <summary>Direkt nach dem Laden hat noch keine Stadt ein Angebot. Wer trotzdem unterschreibt, bekommt nichts, und das Spiel läuft weiter, als hätte er es nicht versucht.</summary>
    static void Fresh(Checker Check)
    {
        int tried = 0, signed = 0, apart = 0;
        for (int seed = 1; seed <= 6; seed++) for (int wait = 50; wait < World.DayTicks; wait += 1_811)
        {
            var w = LullTests.Build(new LullTests.Site(seed, 22, 4, 4, 2 * seed, 0, 0, "", 4, 25_000 * seed)); w.City.Offered = true; for (int i = 0; i < wait; i++) w.Step(); if (w.City.Offer == null) continue;
            string save = SaveGame.Write(w); var (a, b) = (SaveGame.Read(save), SaveGame.Read(save)); tried++;
            if (a.Do(CommandType.SignContract, 0) != 0) signed++;
            for (int i = 0; i < 100; i++) { a.Step(); b.Step(); }
            if (a.Checksum() != b.Checksum()) apart++;
        }
        Check("Laden und sofort unterschreiben geht erst mit einem Angebot", tried > 20 && signed == 0 && apart == 0, $"{tried} Versuche, {signed} angenommen, {apart} liefen danach anders");
    }

    /// <summary>Zwei Kraftwerke an einem Kabel, jedes mit eigenen Minen, dazu vielleicht ein paar Windräder.</summary>
    static World Beside(int a, int b, int turbines)
    {
        var w = WindTests.Two(1, 60_000, 25_000); w.Boost(4); for (int i = 0; i < 6; i++) w.TryBuy(Upgrade.CableCapacity);
        w.Cities[0].SetSteps(w.Cities[0].MaxSteps / 4); if (turbines > 0) WindTests.Park(w, turbines); else WindTests.Wire(w, 58, 30, 59, 30);
        foreach (var (y, mines) in new[] { (54, a), (47, b) }) { Mines(w, 4, y, mines, 26); Put<Plant>(w, EntityKind.Plant2, 30, y - 1).Coal = 20; WindTests.Wire(w, 34, y, y == 54 ? 58 : 57, y); }
        WindTests.Wire(w, 58, 54, 58, 31); w.Cities[0].Offered = true; return w;
    }

    /// <summary>Echte Karte mit Minen, Bändern und Masten, mal reichlich, mal knapp versorgt.</summary>
    static World? Real(int seed)
    {
        var r = new Random(seed);
        var site = new Site(seed, Biomes.All[seed % Biomes.All.Count]); var w = site.World;
        w.Money = 5_000_000; w.SecondStageSeen = true; w.CoalMined = MillRules.CoalToUnlock;
        for (int i = r.Next(4); i > 0; i--) { w.Boost(1); w.TryBuy(Upgrade.CableCapacity); }
        for (int i = r.Next(9); i > 0; i--) { w.TryBuy(Upgrade.MinerSpeed); w.TryBuy(Upgrade.BeltSpeed); }
        for (int i = 0, many = r.Next(2, 6); i < many; i++)
        {
            var c = w.Cities[i % 2]; var kind = r.Next(2) == 0 ? EntityKind.Plant2 : EntityKind.Plant;
            if (site.Find(kind, r.Next(2, 15), Site.Middle(c, true), Site.Middle(c, false), 110, 6) is { } line && site.Build(line) is { } p) site.Connect(p, c);
        }
        if (r.Next(2) == 0 && w.Cables.Count > 0) site.Branch(w.Cities[1]);
        w.City.SetSteps(w.City.MaxSteps * r.Next(61, 90) / 100);
        return w.Plants.Count == 0 ? null : w;
    }

    static void Promises(Checker Check, int maps)
    {
        int signed = 0, coal = 0, odd = 0, apart = 0; var bad = new List<string>(); var gate = new object();
        Parallel.For(1, maps + 1, new ParallelOptions { MaxDegreeOfParallelism = 6 }, seed =>
        {
            if (Real(seed) is not { } w) return;
            int s = 0, k = 0, held = 0, differs = 0; var broke = new List<string>(); int next = 0;
            for (int t = 0; t < World.DayTicks * 2; t++)
            {
                w.Step();
                if (t < next) continue;
                int i = w.Cities.ToList().FindIndex(c => c.Offer is { Fits: true });
                if (i < 0 && t > 1_000) i = w.Cities.ToList().FindIndex(c => c.Offer is { } q && q.FreeKw >= q.NeedKw); // vorher ist die Kohle noch unterwegs
                if (i < 0) continue;
                next = t + 1_500; var o = w.Cities[i].Offer!.Value; bool lacks = w.Cities[i].SuppliedKw < w.Cities[i].DemandKw; var y = SaveGame.Read(SaveGame.Write(w));
                w.Step(); y.Step(); t++;
                if (!w.Cities.Select(c => c.Offer).SequenceEqual(y.Cities.Select(c => c.Offer))) differs++;
                if (o.Fits) { if (!y.TrySign(i)) continue; s++; }
                else { if (!lacks) k++; Force(y, i); } // trotzdem, um zu sehen, ob die Warnung stimmt. Fehlt der Stadt schon vorher Strom, stimmt sie ohnehin
                bool failing = false; int lit = y.Cities.Count(c => c.FullyLit), dark = 0;
                for (int n = 0; n < World.DayTicks && !failing; n++) { y.Step(); failing = y.Cities[i].Contract is { Failing: true }; if (y.Cities.Count(c => c.FullyLit) < lit) dark++; }
                if (o.Fits && failing) broke.Add($"\n   Karte {seed}, {y.Cities[i].Type.Name}, Tick {w.Tick}: {o}");
                if (!o.Fits && !lacks && !failing && dark < World.DayTicks / 20) held++;
            }
            lock (gate) { signed += s; coal += k; odd += held; apart += differs; bad.AddRange(broke); }
        });
        Check($"{maps} echte Fabriken: Was angeboten wird, hält einen Tag ohne Ausfall", (maps < 20 || signed > maps / 20) && bad.Count == 0, $"{signed} unterschrieben{string.Concat(bad)}");
        Check("Warnt das Fenster vor zu wenig Kohle, fehlt danach auch Strom", (maps < 20 || coal > maps / 20) && odd <= coal / 20, $"{coal} Warnungen, {odd} davon ohne Folgen");
        Check("Nach dem Laden steht dasselbe Angebot da", apart == 0, $"{apart} anders");
    }
}
