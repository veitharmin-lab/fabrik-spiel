using Fabrik.Sim;

/// <summary>Figur, Gehilfen und Bauaufträge.</summary>
static class CrewTests
{
    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }
        World New() => new(64, 40, 1);
        void Earn(World w, long amount) { w.Money = Math.Max(w.Money, amount); }

        {   // In Reichweite sofort, sonst Bauplan
            var w = New();
            var p = w.Player;
            int x = (int)p.X, y = (int)p.Y + 2;
            long money = w.Money;
            w.TryPlan(EntityKind.Belt, x, y, Dir.East);
            Check("In Reichweite steht es ohne Bauzeit", w.At(x, y) is Belt && w.Orders.Count == 0 && w.Money == money - 1);
            w.TryPlan(EntityKind.Belt, x, y, Dir.North);
            Check("Band umdrehen", w.At(x, y) is Belt { Dir: Dir.North } && w.Money == money - 1);
            w.TryPlan(EntityKind.Belt, x + 12, y + 8, Dir.East);
            Steps(w, 200);
            Check("Außer Reichweite bleibt es ein Bauplan", w.At(x + 12, y + 8) == null && w.Orders.Count == 1);
            p.MoveX = 1; p.MoveY = 0.8;
            Steps(w, 20 * 8);
            Check("Hinlaufen reicht zum Bauen", w.At(x + 12, y + 8) is Belt);
            Check("Außer Sicht kann man nichts planen", !w.TryPlan(EntityKind.Belt, 1, 1, Dir.East));
        }
        {   // Preise bei Auftrag, Abbruch und Abriss
            var w = New();
            Earn(w, 1000);
            long money = w.Money;
            int x = (int)w.Player.X - 1, y = w.StartY + 9;
            w.TryPlan(EntityKind.Plant, x, y, Dir.East);
            Check("Geplantes zählt beim Preis mit", w.CostOf(EntityKind.Plant) > 50);
            Check("Geplantes Feld ist belegt", !w.TryPlan(EntityKind.Belt, x + 1, y + 1, Dir.East));
            w.CancelOrder(x + 1, y + 1);
            Check("Abbruch erstattet voll", w.Money == money && w.Orders.Count == 0 && w.CostOf(EntityKind.Plant) == 50);
            w.TryPlan(EntityKind.Plant, x, y, Dir.East);
            w.TryPlan(EntityKind.Plant, x - 3, y, Dir.East);
            w.Player.MoveY = 1; Steps(w, 40); w.Player.MoveY = 0;
            Check("Zwei Kraftwerke gebaut", w.Plants.Count == 2 && w.Money == money - 50 - 62, $"{money - w.Money}");
            w.TryPlanRemove(x, y); w.TryPlanRemove(x - 1, y);
            var back = w.TakeRefunds();
            Check("Anzeige nennt den Betrag, der zurückkam", back.Length == 3 && back[1].Money == 62 && back[2].Money == 50 && w.TakeRefunds().Length == 0, string.Join(" ", back.Select(r => r.Money)));
            Check("Abriss erstattet voll", w.Plants.Count == 0 && w.Money == money);
            Check("Stadt bleibt", !w.TryPlanRemove(w.City.X, w.City.Y));
        }
        {   // Abbauen und Laufen
            var w = New();
            var p = w.Player;
            var ore = (from oy in Enumerable.Range(0, w.Height) from ox in Enumerable.Range(0, w.Width) where w.HasCoal(ox, oy) select (ox, oy)).ToList();
            p.MineTarget = ore.OrderByDescending(o => Math.Abs(o.ox - p.X)).First();
            Steps(w, 100);
            Check("Ferne Kohle geht nicht", p.CoalByHand == 0);
            p.MineTarget = ore.First(o => p.CanReach(o.ox, o.oy));
            long money = w.Money;
            Steps(w, 100);
            Check("Abbau hat festes Tempo", p.CoalByHand == 100 / CrewRules.MineTicks && w.Money == money && p.Pocket == p.CoalByHand, $"{p.CoalByHand}");
            Steps(w, 2000);
            Check("Rucksack wird voll", p.Pocket == CrewRules.PocketSize);
            w.TryPlace(EntityKind.Plant, w.StartX, w.StartY, Dir.East);
            p.MineTarget = null; p.MoveX = 1;
            Steps(w, 100);
            Check("Gebäude halten die Figur auf", p.X < w.StartX);
            p.MoveX = -1; p.MoveY = -1;
            Steps(w, 1000);
            Check("Figur bleibt auf der Karte", p.X > 0 && p.Y > 0);
        }
        {   // Auf der eigenen Baustelle stehen
            var w = New();
            var p = w.Player;
            Earn(w, 1000);
            w.TryPlan(EntityKind.Plant, (int)p.X, (int)p.Y, Dir.East);
            Check("Figur rückt beiseite", w.Plants.Count == 1 && w.At((int)p.X, (int)p.Y) == null);
        }
        {   // Kabel aus der Ferne unter einem Band planen und wieder abreißen
            var w = New();
            Earn(w, 1000);
            int x = (int)w.Player.X, y = (int)w.Player.Y + 8;
            w.TryPlace(EntityKind.Belt, x, y, Dir.East);
            Check("Kabel unter dem Band planen", w.TryPlan(EntityKind.Cable, x, y, Dir.East) && w.Orders.Count == 1);
            w.Player.MoveY = 1; Steps(w, 30); w.Player.MoveY = 0;
            Check("Kabel liegt unter dem Band", w.CableAt(x, y) != null && w.At(x, y) is Belt);
            Check("Abriss nimmt erst das Band, dann das Kabel", w.TryPlanRemove(x, y) && w.At(x, y) == null && w.CableAt(x, y) != null
                && w.TryPlanRemove(x, y) && w.CableAt(x, y) == null && w.Money == 1000);
            w.TryPlace(EntityKind.Belt, x, y, Dir.East); w.TryPlace(EntityKind.Cable, x, y, Dir.East);
            Check("Wer das Kabel meint, bekommt das Kabel, das Band bleibt", w.Do(CommandType.Remove, x, y, c: Command.Wire) == 1 && w.CableAt(x, y) == null && w.At(x, y) is Belt
                && w.Do(CommandType.Remove, x, y, c: Command.Wire) == 0 && w.At(x, y) is Belt);
            w.TryPlace(EntityKind.Cable, x, y, Dir.East); w.Player.MoveY = -1; Steps(w, 30); w.Player.MoveY = 0;
            Check("Aus der Ferne lassen sich beide einzeln vormerken und zurücknehmen", w.Do(CommandType.Remove, x, y, c: Command.Wire) == 1 && w.Do(CommandType.Remove, x, y) == 1 && w.Orders.Count == 2
                && w.Do(CommandType.Cancel, x, y, c: Command.Wire) == 1 && w.Orders is [{ Kind: EntityKind.Belt, Type: OrderType.Remove }] && w.Do(CommandType.Cancel, x, y) == 1 && w.Orders.Count == 0);
        }
        foreach (int level in Enumerable.Range(1, CrewRules.Helpers.Length))
        {   // Gehilfen bauen, was die Figur nicht erreicht
            var w = New();
            var stage = CrewRules.Helpers[level - 1];
            Check("Gehilfe kostet Geld", !w.TryBuyHelper());
            Earn(w, 1_000_000);
            for (int i = 0; i < level; i++) w.TryBuyHelper();
            Check($"{stage.Name}: Anzahl", w.Helpers.Count == stage.Count);
            double Away() => w.Helpers.Max(h => Math.Max(Math.Abs(h.X - w.Player.X), Math.Abs(h.Y - w.Player.Y)));
            Check($"{stage.Name}: ist sofort bei der Figur", Away() < 0.01);
            double far = 0;
            w.Player.MoveY = 1;
            for (int i = 0; i < 60; i++) { w.Step(); far = Math.Max(far, Away()); }
            w.Player.MoveY = -1;
            for (int i = 0; i < 60; i++) { w.Step(); far = Math.Max(far, Away()); }
            w.Player.MoveY = 0;
            Check($"{stage.Name}: bleibt beim Laufen an der Figur", far < 2.5, $"{far:F1} Felder");
            int n = 0, y = w.StartY + 9;
            for (int i = 0; i < 6; i++) if (w.TryPlan(EntityKind.Belt, w.StartX - 5 + i, y, Dir.East)) n++;
            int ticks = 0;
            while (w.Belts.Count < n && ticks < 4000) { w.Step(); ticks++; }
            Check($"{stage.Name}: baut allein", n == 6 && w.Belts.Count >= n, $"{ticks / 20.0:F1} s");
            int fx = (int)w.Player.X - 14, fy = (int)w.Player.Y + 8;
            Check($"{stage.Name}: lässt sich hinschicken", w.SendHelpers(fx + 0.5, fy + 0.5) && !w.SendHelpers(1, 1));
            Steps(w, 200);
            Check($"{stage.Name}: baut am Posten ohne Wartezeit", !w.Player.CanReach(fx, fy) && w.TryPlan(EntityKind.Belt, fx, fy, Dir.East) && w.At(fx, fy) is Belt);
            Check($"{stage.Name}: reißt dort ab", w.TryPlanRemove(fx, fy) && w.At(fx, fy) == null);
            w.SendHelpers(w.Player.X, w.Player.Y);
            Steps(w, 200);
            Check($"{stage.Name}: folgt wieder", w.Post == null && w.Helpers.All(h => w.Player.CanReach((int)h.X, (int)h.Y)));
        }
    }
}
