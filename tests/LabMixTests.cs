using Fabrik.Sim;

/// <summary>Labore im Zusammenspiel: im gedrehten Bauplan, neben dem Verkauf von übrigem Strom, und Forschung, die mitten im Spiel fertig wird.</summary>
static class LabMixTests
{
    static World Empty() => new(200, 120, 1) { Money = 100_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, BlueprintsFree = true, LabsFree = true };
    static void Go(World w, int ticks) { for (int i = 0; i < ticks; i++) { foreach (var p in w.Plants) p.Coal = p.Spec.Capacity; w.Step(); } }

    public static void Run(Action<string, bool, string> check)
    {
        foreach (var dir in Enum.GetValues<Dir>())
        {   // Kraftwerk 2, Mast, zwei Labore und eine Mine aufnehmen, gedreht hinlegen, von Gehilfen bauen lassen: Die Kopie läuft wie das Original
            var w = Empty();
            int x = w.StartX - 4, y = w.StartY + 2;
            w.PutCoal(x + 5, y + 5, 2);
            bool built = w.TryPlace(EntityKind.Plant2, x, y, Dir.East) & w.TryPlace(EntityKind.Pole, x + 4, y + 4, Dir.East) & w.TryPlace(EntityKind.Lab, x + 5, y, Dir.East)
                & w.TryPlace(EntityKind.Lab, x, y + 5, Dir.East) & w.TryPlace(EntityKind.Miner, x + 5, y + 5, Dir.West);
            w.Do(CommandType.SaveBlueprint, y * w.Width + x, (y + 7) * w.Width + x + 7);
            var plan = w.Blueprints.Count > 0 ? w.Blueprints[^1].Turned(dir) : null;
            var mine = plan?.Parts.FirstOrDefault(p => p.Kind == EntityKind.Miner) ?? default;
            int left = x + 1, top = y - 14;
            w.PutCoal(left + mine.X, top + mine.Y, 2);
            int added = w.Do(CommandType.PlaceBlueprint, left, top, dir: dir, c: w.Blueprints.Count - 1);
            for (int i = 0; i < 4; i++) w.Do(CommandType.BuyHelper);
            Go(w, 1200);
            check($"Bauplan mit Laboren, gedreht {dir}: Gehilfen bauen alles, und die Kopie läuft", built && added == 5 && w.Orders.Count == 0 && w.Labs.Count == 4 && w.Labs.All(l => l.Power == 100) && w.Miners.All(m => m.Feeder?.Live == true),
                $"{added} Teile, offen {w.Orders.Count}, Strom {string.Join("/", w.Labs.Select(l => l.Power))} %");
            check($"Danach abreißen erstattet alles, gedreht {dir}", Demolish(w), "");
        }
        {   // Weite Masten: Labor in 5 Feldern Abstand geht erst mit der Forschung an, und zwei Mastnetze wachsen zusammen, ohne Umbau
            var w = Empty(); int x = 60, y = 60;
            w.TryPlace(EntityKind.Plant2, x, y, Dir.East); w.TryPlace(EntityKind.Pole, x + 4, y + 1, Dir.East);
            w.TryPlace(EntityKind.Pole, x + 15, y + 1, Dir.East); w.TryPlace(EntityKind.Lab, x + 21, y, Dir.East);
            Go(w, 100); int before = w.LabKw, wires = w.PoleWires.Count;
            w.Learn(Tech.WidePoles); Go(w, 3);
            check("Weite Masten wirken sofort auf stehende Masten", before == 0 && wires == 0 && w.PoleWires.Count == 1 && w.LabKw == ResearchRules.LabKw, $"{before} dann {w.LabKw} kW");
            var twin = SaveGame.Read(SaveGame.Write(w)); Go(twin, 50); Go(w, 50);
            check("und bleiben nach dem Laden weit", twin.LabKw == w.LabKw && twin.PoleWires.Count == 1 && twin.Checksum() == w.Checksum(), $"{twin.LabKw} kW");
        }
        {   // Hochspannung halbiert den Verlust sofort, Städte und Verkauf merken nichts Schlechtes
            var w = new World(300, 60, 1) { Money = 100_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock, LabsFree = true };
            var c = w.City; c.SetSteps(c.MaxSteps);
            var s = c.Layout.Sockets.First(q => q.Dir == Dir.West); int sy = c.Y + s.Y, end = c.X + s.X - 1;
            for (int i = end; i > end - 150; i--) w.TryPlace(EntityKind.Cable, i, sy, Dir.East);
            w.TryPlace(EntityKind.Plant2, end - 150 - World.SizeOf(EntityKind.Plant2) + 1, sy - 1, Dir.East);
            for (int i = 0; i < 4; i++) w.TryBuy(Upgrade.PlantPower);
            Go(w, 200); int loss = w.LossKw, got = w.SuppliedKw;
            w.Learn(Tech.HighVoltage); Go(w, 2);
            check("Hochspannung wirkt sofort auf stehende Kabel", loss > 0 && Math.Abs(w.LossKw * 2 - loss) < loss / 4 && w.SuppliedKw >= got, $"Verlust {loss} dann {w.LossKw} kW, Stadt {got} dann {w.SuppliedKw} kW");
        }
        {   // Übriger Strom: erst das Labor, was dann noch bleibt, geht ins Netz, und nichts wird doppelt verkauft
            var w = Empty(); var c = w.City; c.SetSteps(1);
            for (int i = 0; i < 4; i++) w.TryBuy(Upgrade.CableCapacity); // das Kabel darf hier nicht bremsen
            var s = c.Layout.Sockets.First(q => q.Dir == Dir.West); int sy = c.Y + s.Y, end = c.X + s.X - 1;
            for (int i = end; i > end - 10; i--) w.TryPlace(EntityKind.Cable, i, sy, Dir.East);
            w.TryPlace(EntityKind.Plant2, end - 10 - World.SizeOf(EntityKind.Plant2) + 1, sy - 1, Dir.East);
            Go(w, 400); int alone = w.Plants[0].SurplusKw;
            ResearchTests.AddLab(w, w.Plants[0]); Go(w, 400); var p = w.Plants[0]; int shared = p.SurplusKw;
            check("Das Labor kommt vor dem Verkauf, der Rest geht weiter ins Netz", w.LabKw == ResearchRules.LabKw && alone - shared == w.LabKw && shared > 0 && p.LoadKw + shared <= w.MaxKwOf(p), $"Verkauf {alone} dann {shared} kW, Labor {w.LabKw} kW");
        }
    }

    static bool Demolish(World w)
    {
        long worth = w.Money;
        foreach (var k in new[] { EntityKind.Lab, EntityKind.Miner, EntityKind.Plant2 }) { int n = k switch { EntityKind.Lab => w.Labs.Count, EntityKind.Miner => w.Miners.Count, _ => w.Plants.Count }; for (int i = 0; i < n; i++) worth += World.PriceOf(k, i); }
        worth += w.Poles.Count * w.CostOf(EntityKind.Pole);
        foreach (var e in w.Labs.Concat<Entity>(w.Miners).Concat(w.Plants).Concat(w.Poles).ToArray()) w.Remove(e.X, e.Y);
        return w.Money == worth && w.Labs.Count + w.Miners.Count + w.Plants.Count + w.Poles.Count == 0;
    }
}
