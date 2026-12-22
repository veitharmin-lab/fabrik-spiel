using Fabrik.Sim;

/// <summary>Figur, Gehilfen und Bauaufträge.</summary>
static class CrewTests
{
    public static void Run(Action<string, bool, string> check)
    {
        void Check(string name, bool ok, string info = "") => check(name, ok, info);
        void Steps(World w, int n) { for (int i = 0; i < n; i++) w.Step(); }
        World New() => new(64, 40, 1);
        void Earn(World w, long amount) { while (w.Money < amount) w.Sell(ItemType.IronOre); }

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
            int x = (int)w.Player.X - 1, y = w.Hub.Y + 9;
            w.TryPlan(EntityKind.Smelter, x, y, Dir.East);
            Check("Geplantes zählt beim Preis mit", w.CostOf(EntityKind.Smelter) > 25);
            Check("Geplantes Feld ist belegt", !w.TryPlan(EntityKind.Belt, x + 1, y + 1, Dir.East));
            w.CancelOrder(x + 1, y + 1);
            Check("Abbruch erstattet voll", w.Money == money && w.Orders.Count == 0 && w.CostOf(EntityKind.Smelter) == 25);
            w.TryPlan(EntityKind.Smelter, x, y, Dir.East);
            w.TryPlan(EntityKind.Smelter, x - 2, y, Dir.East);
            w.Player.MoveY = 1; Steps(w, 40); w.Player.MoveY = 0;
            Check("Zwei Öfen gebaut", w.Machines.Count == 2 && w.Money == money - 25 - 29, $"{money - w.Money}");
            w.TryPlanRemove(x, y); w.TryPlanRemove(x - 1, y);
            Check("Abriss erstattet voll", w.Machines.Count == 0 && w.Money == money);
            Check("Basis und Markt bleiben", !w.TryPlanRemove(w.Hub.X, w.Hub.Y) && !w.TryPlanRemove(w.Market.X, w.Market.Y));
        }
        {   // Abbauen und Laufen
            var w = New();
            var p = w.Player;
            var ore = (from oy in Enumerable.Range(0, w.Height) from ox in Enumerable.Range(0, w.Width) where w.HasOre(ox, oy) select (ox, oy)).ToList();
            p.MineTarget = ore.OrderByDescending(o => Math.Abs(o.ox - p.X)).First();
            Steps(w, 100);
            Check("Fernes Erz geht nicht", p.OreByHand == 0);
            p.MineTarget = ore.First(o => p.CanReach(o.ox, o.oy));
            long money = w.Money;
            Steps(w, 100);
            Check("Abbau hat festes Tempo", p.OreByHand == 100 / CrewRules.MineTicks && w.Money == money + p.OreByHand, $"{p.OreByHand}");
            p.MineTarget = null; p.MoveX = 1;
            Steps(w, 100);
            Check("Gebäude halten die Figur auf", p.X < w.Hub.X);
            p.MoveX = -1; p.MoveY = -1;
            Steps(w, 1000);
            Check("Figur bleibt auf der Karte", p.X > 0 && p.Y > 0);
        }
        {   // Auf der eigenen Baustelle stehen
            var w = New();
            var p = w.Player;
            Earn(w, 1000);
            w.TryPlan(EntityKind.Smelter, (int)p.X, (int)p.Y, Dir.East);
            Check("Figur rückt beiseite", w.Machines.Count == 1 && w.At((int)p.X, (int)p.Y) == null);
        }
        foreach (int level in Enumerable.Range(1, CrewRules.Helpers.Length))
        {   // Gehilfen bauen, was die Figur nicht erreicht
            var w = New();
            var stage = CrewRules.Helpers[level - 1];
            Check("Gehilfe kostet Geld", !w.TryBuyHelper());
            Earn(w, 1_000_000);
            for (int i = 0; i < level; i++) w.TryBuyHelper();
            Check($"{stage.Name}: Anzahl", w.Helpers.Count == stage.Count);
            int n = 0, y = w.Hub.Y + 9;
            for (int i = 0; i < 6; i++) if (w.TryPlan(EntityKind.Belt, w.Hub.X - 5 + i, y, Dir.East)) n++;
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
