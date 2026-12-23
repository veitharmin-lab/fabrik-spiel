using Fabrik.Sim;

/// <summary>Strommasten und Eigenverbrauch.</summary>
static class PoleTests
{
    static void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }

    /// <summary>Freie Welt mit einer Mine auf voller Kohle und einem Kraftwerk, das weit weg an der Stadt steht.</summary>
    static (World w, Miner m, Plant p) Far()
    {
        var w = new World(64, 40, 1) { Money = 1_000_000 };
        var (x, y) = (from cy in Enumerable.Range(10, 20) from cx in Enumerable.Range(10, 20) where w.CoalUnder(cx, cy) == 4 && w.Fits(EntityKind.Miner, cx, cy) orderby cx descending select (cx, cy)).First();
        w.TryPlace(EntityKind.Miner, x, y, Dir.West);
        w.TryPlace(EntityKind.Plant, w.City.X - 3, w.City.Y + 2, Dir.East);
        w.Plants[0].Coal = Plant.CoalCapacity;
        return (w, w.Miners[0], w.Plants[0]);
    }

    /// <summary>Masten von der Mine zum Kraftwerk, erst waagerecht, dann senkrecht, wo gerade Platz ist.</summary>
    static void Row(World w, Miner m, Plant p)
    {
        int x = m.X + 2, y = m.Y, goal = p.Y - 1;
        while (!w.TryPlace(EntityKind.Pole, x, y, Dir.East)) x++;
        while (x < p.X - 4) { x += Math.Min(6, p.X - 4 - x + 2); while (!w.TryPlace(EntityKind.Pole, x, y, Dir.East)) x--; }
        while (Math.Abs(goal - y) > 2) { y += Math.Clamp(goal - y, -5, 5); int cx = x; while (!w.TryPlace(EntityKind.Pole, cx, y, Dir.East)) cx--; }
    }

    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        {   // Eine Mine braucht Strom
            var (w, m, p) = Far();
            Steps(w, 100);
            Check("Ohne Mast steht die Mine", !m.Working && m.Progress == 0 && w.FactoryNeedKw == 300 && w.FactoryKw == 0);
            w.TryPlace(EntityKind.Pole, m.X + 3, m.Y, Dir.East); w.Step();
            Check("Ein Mast ohne Strom hilft nicht", m.Feeder != null && !m.Working && !w.Poles[0].Live);
            w.Remove(m.X + 3, m.Y); Row(w, m, p);
            p.Coal = 24; w.Step(); w.Step();
            Check("Eine Reihe Masten bringt den Strom", m.Working && m.Power == 100 && w.FactoryKw == 300 && w.PoleWires.Count == w.Poles.Count - 1, $"{w.Poles.Count} Masten");
            Check("Das Kraftwerk liefert für beide", p.LoadKw == w.City.SuppliedKw + 300);
            var copy = SaveGame.Read(SaveGame.Write(w)); Steps(copy, 200); Steps(w, 200);
            Check("Masten laden und laufen gleich weiter", SaveGame.Write(copy) == SaveGame.Write(w) && copy.Poles.Count == w.Poles.Count);
            w.Remove(w.Poles[1].X, w.Poles[1].Y); int done = m.Progress; Steps(w, 100);
            Check("Lücke in der Reihe: alles dahinter steht", !m.Working && w.PoleWires.Count == w.Poles.Count - 2 && m.Progress == done);
        }
        {   // Kabel bis zum Mast
            var (w, m, p) = Far();
            w.Remove(p.X, p.Y);
            int y = w.City.Y + 3;
            w.TryPlace(EntityKind.Plant, w.City.X - 10, y - 1, Dir.East); p = w.Plants[0];
            for (int x = w.City.X - 7; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            w.TryPlace(EntityKind.Pole, m.X + 3, m.Y, Dir.East); var pole = w.Poles[0];
            // vom Kabel an der Stadt oben herum zum Mast
            int tx = w.City.X - 5;
            for (int cy = y - 1; cy >= pole.Y; cy--) w.TryPlace(EntityKind.Cable, tx, cy, Dir.East);
            for (int cy = y + 1; cy <= pole.Y; cy++) w.TryPlace(EntityKind.Cable, tx, cy, Dir.East);
            for (int x = tx - 1; x > pole.X; x--) w.TryPlace(EntityKind.Cable, x, pole.Y, Dir.East);
            p.Coal = 24; w.Step(); w.Step();
            var last = w.CableAt(pole.X + 1, pole.Y);
            Check("Ein Kabel zum Mast versorgt den Umkreis", m.Working && last?.FlowTo(Dir.West) == 300 && last.Linked(Dir.West), $"{last?.LoadKw}");
        }
        {   // Masten ersetzen keine Leitung zur Stadt
            var w = new World(64, 40, 1) { Money = 1_000_000 };
            int y = w.City.Y + 3;
            w.TryPlace(EntityKind.Plant, w.City.X - 12, y - 1, Dir.East);
            w.TryPlace(EntityKind.Pole, w.City.X - 8, y, Dir.East); w.TryPlace(EntityKind.Pole, w.City.X - 3, y, Dir.East);
            for (int x = w.City.X - 2; x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            w.Plants[0].Coal = 24; Steps(w, 5);
            Check("Masten speisen weder Stadt noch Kabel", w.City.SuppliedKw == 0 && w.Cables[0].State == CableState.Dead && w.Poles.All(q => q.Live));
        }
        {   // Vorrang der Fabrik, langsamer bei Mangel
            var (w, m, p) = Far();
            Row(w, m, p);
            w.City.SetSteps(60); p.Coal = 24; w.Step();
            Check("Bei Strommangel kommt die Fabrik zuerst", w.FactoryKw == 300 && w.City.SuppliedKw == 9000 && !w.City.FullyLit, $"{w.FactoryKw} {w.City.SuppliedKw}");
            p.Coal = 0; p.Fire = 15_000; Steps(w, 1);
            Check("Der letzte Rest gehört den Minen", m.Power == 100 && w.City.SuppliedKw == 0);
            p.Coal = 0; Steps(w, 100);
            Check("Nach dem Ausfall steht alles", !m.Working && w.City.SuppliedKw == 0);
            w.Player.X = p.X - 1; w.Player.Y = p.Y + 1; w.Player.Pocket = 1; w.Shovel(p); Steps(w, 2);
            Check("Eine Kohle von Hand bringt sie wieder in Gang", m.Working);
        }
        {   // Zu viel Stadt für eine Mine: Die Fabrik darf sich nicht selbst abwürgen
            var w = new World(64, 40, 7);
            Starter.Build(w); w.City.SetSteps(100);
            int stopped = 0;
            for (int t = 0; t < 20 * 600; t++) { w.Step(); if (w.Miners[0].Power < 100) stopped++; }
            Check("Bei Strommangel laufen die Minen weiter", stopped == 0 && w.City.SuppliedKw > 0, $"{stopped} Ticks ohne Strom, Stadt {w.City.SuppliedKw}");
        }
        {   // Eine einzige Mine: weniger Licht, aber ruhig
            var w = new World(64, 40, 7) { Money = 1000 };
            int x = w.StartX - 5, y = w.StartY - 1;
            w.TryPlace(EntityKind.Miner, x - 2, y - 1, Dir.East); w.TryPlace(EntityKind.Belt, x, y, Dir.East);
            w.TryPlace(EntityKind.Plant, x + 1, y - 2, Dir.East); w.TryPlace(EntityKind.Pole, x, y - 2, Dir.East);
            for (int cx = x + 4; cx < w.City.X; cx++) w.TryPlace(EntityKind.Cable, cx, y - 1, Dir.East);
            for (int cy = y; cy <= w.City.Y + 2; cy++) w.TryPlace(EntityKind.Cable, w.City.X - 1, cy, Dir.East);
            w.Plants[0].Coal = 6; Steps(w, 20 * 240);
            int dark = 0, changes = 0, last = w.City.SuppliedKw;
            for (int t = 0; t < 20 * 120; t++) { w.Step(); if (w.City.SuppliedKw == 0) dark++; if (w.City.SuppliedKw != last) changes++; last = w.City.SuppliedKw; }
            Check("Eine einzige Mine hält die Stadt ruhig hell", dark == 0 && changes <= 4, $"{dark} Ticks dunkel, {changes} Wechsel, Stadt {last} von {w.City.DemandKw}, Dampf {w.Plants[0].Steam}, {w.Miners[0].CoalCells} Felder");
        }
        {   // Zufällige Fabriken: nichts geht verloren, nichts kommt dazu, niemand bekommt zu viel
            var rng = new Random(3); int wrong = 0, served = 0;
            for (int n = 0; n < 150; n++)
            {
                var w = new World(64, 40, 7) { Money = 10_000_000 };
                for (int i = 0; i < 4; i++) w.TryPlace(EntityKind.Plant, 14 + rng.Next(28), 8 + rng.Next(22), (Dir)rng.Next(4));
                for (int i = 0; i < 40; i++) w.TryPlace(EntityKind.Miner, rng.Next(60), rng.Next(38), Dir.East);
                for (int i = 0; i < 25; i++) w.TryPlace(EntityKind.Pole, rng.Next(64), rng.Next(40), Dir.East);
                for (int k = 0; k < 6; k++) { int y = w.City.Y + 2 + rng.Next(3) - (k > 2 ? rng.Next(6) : 0); for (int x = 12 + rng.Next(10); x < w.City.X; x++) w.TryPlace(EntityKind.Cable, x, y, Dir.East); }
                w.City.SetSteps(rng.Next(3, 50));
                foreach (var p in w.Plants) p.Coal = rng.Next(0, 25);
                Steps(w, 2);
                int load = w.Plants.Sum(p => p.LoadKw);
                served += w.FactoryKw;
                if (load != w.City.SuppliedKw + w.FactoryKw + w.LossKw || w.LossKw < 0 || w.FactoryKw > w.FactoryNeedKw || w.Plants.Any(p => p.LoadKw > p.AvailableKw || p.LoadKw < 0) || w.Cables.Any(c => c.LoadKw > w.CableMaxKw)) wrong++;
                if (w.Miners.Any(m => m.Power > 100 || m.Feeder == null && m.Power > 0)) wrong++;
            }
            Check("In 150 zufälligen Fabriken geht die Strombilanz auf", wrong == 0 && served > 0, $"{wrong} falsch");
        }
    }
}
