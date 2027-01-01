namespace Fabrik.Ebenen;

/// <summary>Fertige Anfänge zum Ausprobieren.</summary>
public static class Templates
{
    /// <summary>Zwei gleiche Wärmespeicher in einem Land, kurz nach Sonnenaufgang. Die Felder der Karte gibt die Ansicht vor.</summary>
    public static LevelWorld TwoStores((int X, int Y) first, (int X, int Y) second)
    {
        var w = new LevelWorld { Coins = 60_000L * LevelWorld.Coin, Tick = LevelWorld.DayTicks * 17 / 100 };
        w.Countries.Add(new Country(0, 4_600, 1_500));
        w.Place(PlanBook.HeatStore, 0, first.X, first.Y).Stock = 60_000;
        w.Place(PlanBook.HeatStore, 0, second.X, second.Y).Stock = 60_000;
        return w;
    }
}
