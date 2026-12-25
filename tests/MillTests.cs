using Fabrik.Sim;

/// <summary>Kohlemühle, Kraftwerk 2 und wann man sie bauen darf.</summary>
static class MillTests
{
    static World Free() => new(64, 40, 7) { Money = 1_000_000, SecondStageSeen = true, CoalMined = MillRules.CoalToUnlock };
    static void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        {   // Freischalten
            var w = new World(64, 40, 7) { Money = 1_000_000 };
            Check("Am Anfang ist von der zweiten Stufe nichts zu sehen", w.StateOf(EntityKind.Plant2) == BuildState.Hidden && w.StateOf(EntityKind.Miner) == BuildState.Free);
            w.TryPlace(EntityKind.Plant, w.City.X - 3, w.City.Y + 2, Dir.East); w.TryPlace(EntityKind.Plant, w.City.X - 6, w.City.Y + 2, Dir.East);
            Check("Das zweite Kraftwerk zeigt sie gesperrt", w.StateOf(EntityKind.Plant2) == BuildState.Locked && !w.TryPlace(EntityKind.Plant2, w.City.X - 6, w.City.Y + 8, Dir.East));
            w.Remove(w.City.X - 6, w.City.Y + 2);
            w.SetBar(5, EntityKind.Plant2);
            Check("Gesperrtes kommt nicht in die Leiste, Gesehenes bleibt", w.Bar[5] == World.Empty && SaveGame.Read(SaveGame.Write(w)).StateOf(EntityKind.Mill) == BuildState.Locked);
            w.CoalMined = MillRules.CoalToUnlock;
            Check("Genug Kohle schaltet sie frei", w.TryPlace(EntityKind.Plant2, w.City.X - 6, w.City.Y + 8, Dir.East));
            w.SetBar(5, EntityKind.Plant2); w.SetBar(0, EntityKind.Plant2);
            Check("Leiste tauscht und wird gespeichert", SaveGame.Read(SaveGame.Write(w)).Bar is [EntityKind.Plant2, _, _, _, _, EntityKind.Belt, ..]);
        }
        {   // Mühle: hinten Kohle, vorn Staub
            var w = Free();
            int x = 6, y = 4;
            bool ok = w.TryPlace(EntityKind.Mill, x, y, Dir.East) && w.TryPlace(EntityKind.Pole, x, y - 1, Dir.East) && w.TryPlace(EntityKind.Plant, x + 1, y - 4, Dir.East);
            for (int i = 0; i < 6; i++) ok &= w.TryPlace(EntityKind.Belt, x - 6 + i, y, Dir.East);
            for (int i = 0; i < 4; i++) ok &= w.TryPlace(EntityKind.Belt, x + 2 + i, y + 1, Dir.East);
            ok &= w.TryPlace(EntityKind.Plant2, x + 6, y, Dir.East);
            var mill = w.Mills[0]; var two = w.Plants[1];
            Check("Mühle nimmt Kohle nur hinten", ok && mill.TryInsert(w, ItemType.Coal, Dir.West, 0, 0) && !mill.TryInsert(w, ItemType.Coal, Dir.North, 0, 0) && !mill.TryInsert(w, ItemType.Dust, Dir.West, 0, 0));
            Steps(w, 100);
            Check("Ohne Strom steht die Mühle", !mill.Working && mill.Output == 0);
            long milled = 0;
            for (int t = 0; t < 20 * 60; t++) { w.Plants[0].Coal = 10; w.Belts[0].TryInsert(w, ItemType.Coal, Dir.West, 0, 0); w.Step(); if (t == 20 * 10) milled = w.CoalMilled; if (t == 20 * 30) milled = w.CoalMilled - milled; } // danach ist der Bunker voll
            double rate = milled / 20.0;
            Check("Mühle mahlt 1,5 Stück je Sekunde", Math.Abs(rate - World.MillMaxRate) < 0.1, $"{rate:0.00}");
            Check("Der Staub kommt in Kraftwerk 2 an", two.Dust > 0 && two.Coal == 0 && mill.Power == 100, $"{two.Dust}");
            int items = 0; foreach (var b in w.Belts) foreach (var i in b.Items) if (i.Type == ItemType.Dust) items++;
            Check("Aus jedem Stück Kohle wird ein Stück Staub", w.CoalMilled == items + mill.Output + two.Dust + (two.Fire > 0 ? 1 : 0), $"{w.CoalMilled} {items} {mill.Output} {two.Dust}");
            Check("Kraftwerk 1 nimmt keinen Staub", !w.Plants[0].TryInsert(w, ItemType.Dust, Dir.West, 0, 0));
            string json = SaveGame.Write(w); var copy = SaveGame.Read(json);
            Steps(w, 500); Steps(copy, 500);
            Check("Laden und weiterlaufen ergibt dasselbe", SaveGame.Write(copy) == SaveGame.Write(w));
        }
        foreach (var (fuel, percent) in new[] { (ItemType.Coal, 120), (ItemType.Dust, 150) })
        {   // Wie viel Strom steckt in einem Stück?
            var w = Free();
            w.City.SetSteps(60);
            w.TryPlace(EntityKind.Plant2, w.City.X - 4, w.City.Y + 1, Dir.East);
            var p = w.Plants[0];
            if (fuel == ItemType.Coal) p.Coal = 30; else p.Dust = 30;
            w.Step();
            Check($"Kraftwerk 2 liefert 30 MW ({fuel})", w.City.SuppliedKw == 30_000);
            Steps(w, 3000);
            Check($"{fuel} bringt {percent} % vom Strom in Kraftwerk 1", Math.Abs(w.EnergySold + p.Fire - 30L * PowerRules.CoalEnergy * percent / 100) < 30, $"{w.EnergySold}");
        }
        foreach (int gap in new[] { 5, 8, 14, 27, 40 })
        {   // Knapper Nachschub: ruhiges Licht, fast keine Energie verschenkt. Mit einer einzigen Mine darf der große Ofen kurz ausgehen
            var w = Free();
            w.City.SetSteps(60);
            w.TryPlace(EntityKind.Plant2, w.City.X - 4, w.City.Y + 1, Dir.East);
            var p = w.Plants[0]; int changes = 0, dark = 0, last = 0; long sold = 0;
            for (int t = 0; t < 20 * 480; t++)
            {
                if (t % gap == 0 && p.Coal < p.Spec.Capacity) p.Coal++;
                w.City.SetSteps(60); w.Step();
                if (t == 20 * 240) sold = w.EnergySold;
                if (t > 20 * 240) { if (last != w.City.SuppliedKw) changes++; if (w.City.SuppliedKw == 0) dark++; }
                last = w.City.SuppliedKw;
            }
            double mw = (w.EnergySold - sold) / 4800.0 / 1000, could = Math.Min(30, 1.2 * PowerRules.CoalEnergy / gap / 1000.0);
            Check($"Kraftwerk 2 mit Kohle alle {gap / 20.0:0.00} s bleibt ruhig", dark <= 20 && changes <= 40 && mw > could * 0.85 - 0.5, $"{changes} Wechsel, {dark} dunkel, {mw:0.0} von {could:0.0} MW");
        }
        {   // Lohnt sich die Mühle?
            double gain = World.MillMaxRate * (150 - 120) / 100 * PowerRules.CoalEnergy / 20;
            Check("Mühle bringt mehr, als sie verbraucht", gain > 2 * MillRules.Kw, $"{gain:0} kW gegen {MillRules.Kw} kW");
        }
    }
}
