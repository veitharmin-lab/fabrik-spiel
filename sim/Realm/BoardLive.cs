namespace Fabrik.Sim;

// Was ein Brett in der letzten Sekunde gemessen hat. Darauf bauen Konkurrenten, Ansehen und Wachstum in der nächsten auf, deshalb gehört es
// in den Spielstand: Sonst liefe das Spiel nach dem Laden für ein paar Sekunden anders weiter.
public sealed partial class Board
{
    /// <param name="Sum">Einnahmen je Minute, angefangene zehn Sekunden, geliefert, Bedarf, Verlust, genug Kunden für die Prüfung</param>
    /// <param name="Mw">Leistung je Werksart</param>
    /// <param name="Places">je Ort: Bedarf, geliefert, sauber, zugekauft, sicher, Grund, Rest beim Bezahlen, Anteil der anderen, Preis, Preis des Zukaufs, von anderen gehalten, dazu für die Vorschau Verlust, Wachstum je Sekunde, Größe davor, Kundenwechsel, Anteil davor</param>
    internal sealed record Live(long[] Sum, int[] Mw, long[][] Places);

    internal Live SaveLive() => new([IncomePerMinute, _minute, _minuteSeconds, SuppliedMw, DemandMw, LostMw, MarketReady ? 1 : 0], (int[])MwOf.Clone(),
        _places.Select(p => new long[] { p.DemandMw, p.SuppliedMw, p.CleanMw, p.BoughtMw, p.Firm ? 1 : 0, (long)p.Limit, _paid[p.Index], p.RivalPermille, p.PricePercent, p.TradeCost, p.Held ? 1 : 0, p.LostMw, p.Pace, p.SizeWas, p.Drift, p.ShareWas }).ToArray());

    internal void LoadLive(Live? d)
    {
        if (d == null || d.Places.Length != _places.Count || d.Sum.Length != 7) return;
        Wire();
        (IncomePerMinute, _minute, _minuteSeconds, SuppliedMw, DemandMw, LostMw) = (d.Sum[0], d.Sum[1], (int)d.Sum[2], (int)d.Sum[3], (int)d.Sum[4], (int)d.Sum[5]);
        MarketReady = d.Sum[6] != 0;
        Array.Copy(d.Mw, MwOf, Math.Min(d.Mw.Length, MwOf.Length));
        foreach (var p in _places)
        {
            var q = d.Places[p.Index];
            (p.DemandMw, p.SuppliedMw, p.CleanMw, p.BoughtMw, p.Firm, p.Limit, _paid[p.Index]) = ((int)q[0], (int)q[1], (int)q[2], (int)q[3], q[4] != 0, (PlaceLimit)q[5], q[6]);
            (p.RivalPermille, p.PricePercent, p.TradeCost, p.Held) = ((int)Math.Clamp(q[7], 0, 1000), (int)Math.Clamp(q[8], 0, 200), (int)Math.Clamp(q[9], 0, 1000), q[10] != 0);
            if (q.Length > 15) (p.LostMw, p.Pace, p.SizeWas, p.Drift, p.ShareWas) = ((int)q[11], (int)q[12], (int)q[13], (int)q[14], (int)q[15]);
        }
    }
}
