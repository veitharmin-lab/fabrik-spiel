namespace Fabrik.Sim;

/// <summary>
/// Markt am anderen Ende der Karte. Lagert Platten und verkauft sie, solange der Kurs über
/// dem Mindestkurs des Spielers liegt. Der Kurs folgt einer schwankenden Nachfrage und fällt
/// mit jeder verkauften Platte. Alle Werte zum Ausbalancieren stehen hier oben.
/// </summary>
public sealed class Market(int x, int y, int seed) : Entity(EntityKind.Market, x, y, Dir.West)
{
    public const int UnlockPlates = 250;      // so viele Platten muss man vorher verkauft haben
    public const long UnlockCost = 1000;
    public const int Capacity = 100;          // Lagerplätze am Markt
    public const int DemandMin = 130, DemandMax = 260, DemandStart = 180; // Prozent vom Basispreis
    public const int DemandChangeSeconds = 45, DemandStepPercent = 2;     // neues Ziel, Schritt pro Sekunde
    public const int PriceFloor = 40;
    const int SaleDrop = 800;                 // Tausendstel Prozent Kursverlust je Platte, sinkt mit Werbung
    const int RecoverPerSecond = 40;          // jede Sekunde geht 1/40 des Drucks zurück
    const int TicksPerSale = 2;
    public const int MinPriceLow = 50, MinPriceHigh = 250, MinPriceStep = 10;
    public const int HistorySeconds = 180;

    readonly Random _rng = new(seed);
    readonly List<int> _history = new();
    int _demandTarget = DemandStart;
    int _pressure;                            // Tausendstel Prozent
    long _cents;                              // Bruchteile eines Dollars, noch nicht ausgezahlt

    public bool Open { get; internal set; }
    public int Stock { get; private set; }
    public int Demand { get; private set; } = DemandStart;
    public long Sold { get; private set; }
    /// <summary>Mehrerlös in Cent gegenüber dem Sofortverkauf in der Basis.</summary>
    public long ExtraCents { get; private set; }
    /// <summary>Unter diesem Kurs wird nicht verkauft, sondern gelagert.</summary>
    public int MinPrice { get; private set; } = 100;
    /// <summary>Aktueller Kurs in Prozent vom Basispreis.</summary>
    public int Price => Math.Max(PriceFloor, Demand - _pressure / 1000);
    /// <summary>Kurs je Sekunde, ältester zuerst.</summary>
    public IReadOnlyList<int> History => _history;

    public void ChangeMinPrice(int steps) =>
        MinPrice = Math.Clamp(MinPrice + steps * MinPriceStep, MinPriceLow, MinPriceHigh);

    internal override bool TryInsert(World w, ItemType type, Dir from, int pos, int moved)
    {
        if (!Open) return false;
        if (type != ItemType.IronPlate) { w.Sell(type); return true; } // Erz verstopft das Band nicht
        if (Stock >= Capacity) return false;
        Stock++;
        return true;
    }

    internal void Step(World w)
    {
        if (!Open) return;
        if (w.Tick % World.TicksPerSecond == 0)
        {
            if (w.Tick / World.TicksPerSecond % DemandChangeSeconds == 0) _demandTarget = _rng.Next(DemandMin, DemandMax + 1);
            Demand += Math.Clamp(_demandTarget - Demand, -DemandStepPercent, DemandStepPercent);
            _pressure -= _pressure / RecoverPerSecond;
            if (_history.Count == HistorySeconds) _history.RemoveAt(0);
            _history.Add(Price);
        }
        if (Stock == 0 || Price < MinPrice || w.Tick % TicksPerSale != 0) return;
        Stock--; Sold++;
        int cents = w.PlateValue * Price;     // Prozent von ganzen Dollar sind Cent
        ExtraCents += cents - w.PlateValue * 100;
        _cents += cents;
        w.CreditPlate(_cents / 100);
        _cents %= 100;
        _pressure += SaleDrop * 100 / w.MarketDemandPercent;
    }
}
