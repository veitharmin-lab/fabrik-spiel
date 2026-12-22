using System.Diagnostics;
using Fabrik.Sim;

// Aufruf: ohne Argument alles, sonst "logic" oder "perf"
string part = args.Length > 0 ? args[0] : "all";
int failed = 0;
void Check(string name, bool ok, string info = "")
{
    Console.WriteLine($"{(ok ? "OK    " : "FEHLER")} {name} {info}");
    if (!ok) failed++;
}
void Run(World w, int ticks) { for (int i = 0; i < ticks; i++) w.Step(); }
long OnBelts(World w, ItemType t) { long n = 0; foreach (var b in w.Belts) foreach (var i in b.Items) if (i.Type == t) n++; return n; }

// Geld über Handabbau, bis genug da ist
void Earn(World w, long amount)
{
    for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++)
        if (w.HasOre(x, y) && w.At(x, y) == null) { while (w.Money < amount) w.HandMine(x, y); return; }
}
(int x, int y) FullOre(World w)
{
    int hy = w.Hub.Y;
    for (int x = w.Hub.X - 3; x > 0; x--)
        if (w.HasOre(x, hy) && w.HasOre(x + 1, hy) && w.HasOre(x, hy + 1) && w.HasOre(x + 1, hy + 1)) return (x, hy);
    throw new Exception("kein Erz");
}

if (part != "perf")
{   // Mine -> Band -> Basis
    var w = new World(64, 40, 1);
    var (mx, my) = FullOre(w);
    Check("Mine platzieren", w.TryPlace(EntityKind.Miner, mx, my, Dir.East));
    for (int x = mx + 2; x < w.Hub.X; x++) Check($"Band {x}", w.TryPlace(EntityKind.Belt, x, my + 1, Dir.East));
    Run(w, 20 * 120);
    Check("Mine liefert ca. 0,5 Erz/s", w.OreSold is >= 50 and <= 60, $"verkauft={w.OreSold}");
    var miner = (Miner)w.Machines[0];
    Check("Kein Erz verloren", w.OreMined == w.OreSold + OnBelts(w, ItemType.IronOre) + miner.Output);
}
if (part != "perf")
{   // mit Schmelzofen
    var w = new World(64, 40, 1);
    var (mx, my) = FullOre(w);
    Earn(w, 500);
    long hand = w.OreSold;
    w.TryPlace(EntityKind.Miner, mx, my, Dir.East);
    w.TryPlace(EntityKind.Belt, mx + 2, my + 1, Dir.East);
    Check("Ofen platzieren", w.TryPlace(EntityKind.Smelter, mx + 3, my, Dir.East));
    for (int x = mx + 5; x < w.Hub.X; x++) w.TryPlace(EntityKind.Belt, x, my + 1, Dir.East);
    Run(w, 20 * 300);
    var s = (Smelter)w.Machines[1]; var m = (Miner)w.Machines[0];
    Check("Platten verkauft", w.PlatesSold > 60, $"{w.PlatesSold}");
    Check("Nur Platten kommen an", w.OreSold == hand);
    Check("Erzbilanz", w.OreMined - hand == OnBelts(w, ItemType.IronOre) + m.Output + s.Input + 2 * w.PlatesMade);
    Check("Plattenbilanz", w.PlatesMade == w.PlatesSold + OnBelts(w, ItemType.IronPlate) + s.Output);
}
if (part != "perf")
{   // Stau und Ring
    var w = new World(64, 40, 1);
    var (mx, my) = FullOre(w);
    Earn(w, 500);
    long hand = w.OreMined;
    w.TryPlace(EntityKind.Miner, mx, my, Dir.East);
    int a = mx + 2, b = my + 1;
    w.TryPlace(EntityKind.Belt, a, b, Dir.East); w.TryPlace(EntityKind.Belt, a + 1, b, Dir.South);
    w.TryPlace(EntityKind.Belt, a + 1, b + 1, Dir.West); w.TryPlace(EntityKind.Belt, a, b + 1, Dir.North);
    bool spacing = true, moved = true;
    for (int i = 0; i < 20 * 200; i++)
    {
        w.Step();
        foreach (var belt in w.Belts)
        {
            var it = belt.Items;
            for (int k = 0; k < it.Length; k++)
            {
                if (it[k].Moved > w.BeltSpeed) moved = false;
                if (k > 0 && it[k - 1].Pos - it[k].Pos < Belt.Spacing) spacing = false;
            }
        }
    }
    Check("Ring verliert nichts", w.OreMined - hand == OnBelts(w, ItemType.IronOre) + ((Miner)w.Machines[0]).Output, $"auf Ring={OnBelts(w, ItemType.IronOre)}");
    Check("Abstand bleibt gewahrt", spacing);
    Check("Kein Item bewegt sich doppelt", moved);
}
if (part != "perf")
{   // Bauen, Abreißen, Upgrades
    var w = new World(64, 40, 1);
    var (mx, my) = FullOre(w);
    long before = w.Money;
    Check("Mine ohne Erz verboten", !w.TryPlace(EntityKind.Miner, w.Hub.X, w.Hub.Y - 3, Dir.East));
    Check("Basis nicht abreißbar", !w.Remove(w.Hub.X, w.Hub.Y));
    w.TryPlace(EntityKind.Miner, mx, my, Dir.East);
    Check("Doppelt belegen verboten", !w.TryPlace(EntityKind.Smelter, mx + 1, my + 1, Dir.East));
    Check("Abriss erstattet voll", w.Remove(mx + 1, my + 1) && w.Money == before);
    Check("Upgrade zu teuer", !w.TryBuy(Upgrade.PlateValue));
    Earn(w, 200);
    Check("Upgrade wirkt", w.TryBuy(Upgrade.PlateValue) && w.PlateValue == 7);
}
if (part != "perf")
{   // Markt
    var w = new World(64, 40, 1);
    Earn(w, Market.UnlockCost);
    Check("Markt erst nach genug Platten", !w.TryOpenMarket() && !w.Market.Open);
    w.SetShipping(true);
    Check("Ohne Markt keine Lieferung", !w.Hub.Shipping);
    Check("Werbung erst mit Markt", !w.TryBuy(Upgrade.MarketDemand));
    for (int i = 0; i < Market.UnlockPlates; i++) w.Sell(ItemType.IronPlate);
    long before = w.Money;
    Check("Markt eröffnen", w.TryOpenMarket() && w.Money == before - Market.UnlockCost);
    Check("Markt nicht abreißbar", !w.Remove(w.Market.X, w.Market.Y));

    w.SetShipping(true);
    void Deliver(int n) { for (int i = 0; i < n; i++) w.Hub.TryInsert(w, ItemType.IronPlate, Dir.West, 0, 0); }
    before = w.Money;
    Deliver(Hub.Capacity + 10);
    Check("Volles Lager verkauft Überschuss sofort", w.Hub.Stock == Hub.Capacity && w.Money == before + 10 * w.PlateValue);
    var (ox, oy) = World.OutputCell(w.Hub.X, w.Hub.Y, 3, Dir.East);
    for (int x = ox; x < w.Market.X; x++) w.TryPlace(EntityKind.Belt, x, oy, Dir.East);
    w.Market.ChangeMinPrice(100);

    Run(w, 20 * 200);
    Check("Mindestkurs hält Ware zurück", w.Market.Sold == 0 && w.Market.Stock == Market.Capacity, $"Lager={w.Market.Stock} verkauft={w.Market.Sold}");
    Check("Keine Platte verloren", w.Hub.Stock + OnBelts(w, ItemType.IronPlate) + w.Market.Stock + w.Market.Sold == Hub.Capacity);
    w.Market.ChangeMinPrice(-100);
    int price = w.Market.Price;
    before = w.Money; long sold = w.Market.Sold;
    for (int i = 0; i < 40; i++) w.Step();
    Check("Verkaufen drückt den Kurs", w.Market.Price < price, $"{price} -> {w.Market.Price} %");
    Check("Erlös gutgeschrieben", w.Money > before && w.Market.Sold > sold);
    Deliver(20); before = w.Money; int stock = w.Hub.Stock;
    w.SetShipping(false);
    Check("Sofortverkauf räumt das Lager", w.Hub.Stock == 0 && w.Money == before + stock * w.PlateValue);
}
if (part == "balance")
{   // Erlös je Platte bei verschiedenem Durchsatz, Vergleich mit 100 % in der Basis
    foreach (int level in new[] { 0, 4 })
        foreach (int min in new[] { 50, 100, 150 })
            foreach (double rate in new[] { 0.5, 1, 2, 4 })
            {
                double sum = 0; long atMarket = 0, all = 0;
                for (int seed = 0; seed < 10; seed++)
                {
                    var w = new World(64, 40, seed);
                    for (int i = 0; i < 30000; i++) w.Sell(ItemType.IronPlate);
                    w.TryOpenMarket();
                    for (int i = 0; i < level; i++) w.TryBuy(Upgrade.MarketDemand);
                    w.Market.ChangeMinPrice((min - w.Market.MinPrice) / Market.MinPriceStep);
                    double due = 0; long money = w.Money, n = 0;
                    for (int t = 0; t < 20 * 1800; t++)
                    {
                        for (due += rate / 20; due >= 1; due--) { n++; if (!w.Market.TryInsert(w, ItemType.IronPlate, Dir.West, 0, 0)) w.Sell(ItemType.IronPlate); }
                        w.Step();
                    }
                    sum += (w.Money - money) * 100.0 / (n * w.PlateValue); atMarket += w.Market.Sold; all += n;
                }
                Console.WriteLine($"Werbung {level}, Mindestkurs {min} %, {rate} Platten/s: {sum / 10:F0} % vom Basispreis, {100 * atMarket / all} % am Markt");
            }
}
if (part is not ("logic" or "balance"))
{   // Leistung: große Fabrik
    var w = new World(400, 200, 1);
    Earn(w, 200_000);
    for (int y = 0; y < w.Height; y++) for (int x = 0; x < w.Width; x++)
    {
        if (w.At(x, y) != null) continue;
        var d = y % 2 == 0 ? (x == w.Width - 1 ? Dir.South : Dir.East) : (x == 0 ? Dir.South : Dir.West);
        w.TryPlace(EntityKind.Belt, x, y, d);
    }
    foreach (var b in w.Belts) for (int p = 128; p >= 0; p -= 128) b.TryInsert(w, ItemType.IronOre, b.Dir.Opposite(), p, 0);
    Run(w, 100);
    var sw = Stopwatch.StartNew(); Run(w, 500); sw.Stop();
    double ms = sw.Elapsed.TotalMilliseconds / 500;
    Check("Große Fabrik schnell genug (Budget 50 ms je Tick)", ms < 10, $"{w.Belts.Count} Bänder, {OnBelts(w, ItemType.IronOre)} Items, {ms:F2} ms je Tick");
}
if (part != "perf") CrewTests.Run(Check);
Console.WriteLine(failed == 0 ? "Alle Tests bestanden." : $"{failed} Tests fehlgeschlagen.");
return failed == 0 ? 0 : 1;
