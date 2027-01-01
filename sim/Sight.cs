namespace Fabrik.Sim;

// Kameras (Tech.Cameras, Arbeitstitel CCTV): Am eigenen Stromnetz sieht man alles und kann bauen lassen, ohne hinzulaufen. Wo man bauen darf, entscheidet
// weiter allein World.InSight. Einmal erteilte Aufträge bauen die Gehilfen in jedem Fall zu Ende, siehe World.Wanted in Crew.cs.

/// <summary>Alle Stellschrauben der Kameras. Alles Vorschläge, bis Veith sie gespielt hat.</summary>
public static class SightRules
{
    public const int Around = 12;    // Felder um Masten, Kraftwerke und Städte
    public const int AlongCable = 4; // Felder links und rechts vom Kabel. So lässt sich eine Leitung aus der Ferne Stück für Stück weiterbauen
}

/// <summary>Was bei Stromausfall geschieht. Steht im Spielstand, damit man im Testlabor beides vergleichen kann.</summary>
public enum SightRule : byte
{
    Stays, // Bleibt hell, solange die Leitung noch zu einem Kraftwerk führt, das schon einmal lief. Nur eine getrennte Leitung macht dunkel
    Live,  // Hell nur, solange wirklich Strom da ist
}

public sealed partial class World
{
    public SightRule SightRule { get; internal set; }
    public bool HasCameras => Knows(Tech.Cameras);

    bool[] _watched = [], _watchedBefore = [];
    bool _watchStale = true;
    int _watchCount;
    /// <summary>Ändert sich, sobald irgendwo etwas hell oder dunkel wird. Daran erkennt die Grafik, wann sie neu nachsehen muss.</summary>
    public int WatchVersion { get { Look(); return _watchCount; } }

    /// <summary>Sehen Kameras diese Stelle? Das folgt allein aus dem, was steht und welches Kraftwerk schon lief, also gleich nach dem Laden genauso.</summary>
    public bool Watched(double x, double y)
    {
        if (!HasCameras || x < 0 || y < 0 || x >= Width || y >= Height) return false;
        Look();
        return _watched[(int)y * Width + (int)x];
    }

    readonly HashSet<Pole> _lookouts = [];
    /// <summary>Hängt an diesem Mast eine Kamera, die etwas sieht? Ein Mast ohne Leitung zu einem Kraftwerk hat keine.</summary>
    public bool LooksOut(Pole p) { if (!HasCameras) return false; Look(); return _lookouts.Contains(p); }

    void StepSight()
    {
        foreach (var s in _sources)
        {
            // Ein Speicher ist kein Kraftwerk: Ist er leer, zählt er nicht mehr. Beheizter Sand aber ist das Kraftwerk zum Sonnenturm
            bool ran = s.AvailableKw > 0 || s.Ran && SightRule == SightRule.Stays && s is not Store { Heated: false };
            if (ran == s.Ran) continue;
            s.Ran = ran; _watchStale = true;
        }
    }

    void Look()
    {
        if (!_watchStale || !HasCameras) return;
        _watchStale = false;
        if (_watched.Length == 0) (_watched, _watchedBefore) = (new bool[Width * Height], new bool[Width * Height]);
        (_watched, _watchedBefore) = (_watchedBefore, _watched); Array.Clear(_watched);
        _lookouts.Clear();
        foreach (var e in OnLine())
        {
            if (e is Pole p) _lookouts.Add(p);
            if (e is City c) Light(c.X, c.Y, c.Layout.Width, c.Layout.Height, SightRules.Around);
            else Light(e.X, e.Y, e.Size, e.Size, e is Cable ? SightRules.AlongCable : SightRules.Around);
        }
        if (!_watched.AsSpan().SequenceEqual(_watchedBefore)) _watchCount++; // die meisten Umbauten ändern daran nichts
    }

    /// <summary>
    /// Alles, was über Kabel und Masten an einem Kraftwerk hängt, das schon lief. Der Strom nimmt dieselben Wege wie in RebuildGrid: in Masten und Städte nur
    /// hinein, durch Windräder und Speicher hindurch. Dort steht das aber erst nach dem nächsten Schritt, und hier muss es auch gleich nach dem Laden stimmen.
    /// </summary>
    internal HashSet<Entity> OnLine()
    {
        var found = new HashSet<Entity>(); var open = new Queue<Entity>();
        var tiles = _poles.ToLookup(p => (p.X / PoleTile, p.Y / PoleTile));
        Dictionary<Pole, List<Pole>>? shared = null; // zwei Masten am selben Gebäude gehören zusammen
        void Go(Entity? e) { if (e != null && found.Add(e)) open.Enqueue(e); }
        foreach (var s in AllSources) if (s.Ran) Go(s);
        while (open.TryDequeue(out var e))
            switch (e)
            {
                case Cable:
                    for (var d = Dir.East; d <= Dir.North; d++) if (Links(e.X, e.Y, d)) Go(CableAt(e.X + d.Dx(), e.Y + d.Dy()) ?? At(e.X + d.Dx(), e.Y + d.Dy()));
                    break;
                case Source s when s.Ran || s.IsHub:
                    for (var d = Dir.East; d <= Dir.North; d++)
                    {
                        if (!s.GivesOn(d)) continue;
                        for (int i = 0; i < s.Size; i++)
                        {
                            int x = s.X + (d == Dir.East ? s.Size - 1 : d == Dir.West ? 0 : i), y = s.Y + (d == Dir.South ? s.Size - 1 : d == Dir.North ? 0 : i);
                            if (Wired(x, y, d)) Go(CableAt(x + d.Dx(), y + d.Dy()) ?? At(x + d.Dx(), y + d.Dy()));
                        }
                    }
                    foreach (var p in PolesAt(tiles, s)) Go(p);
                    break;
                case Pole p:
                    foreach (var q in Around(tiles, p.X, p.Y, 1, PoleLink)) if (Apart(p, q.X, q.Y) <= PoleLink) Go(q);
                    shared ??= SharedBuildings(tiles);
                    if (shared.TryGetValue(p, out var others)) foreach (var q in others) Go(q);
                    break;
            }
        return found;
    }

    const int PoleTile = 16; // Masten nach Kacheln, sonst sucht jeder die ganze Karte ab
    /// <summary>Masten, die ungefähr so nah stehen.</summary>
    static IEnumerable<Pole> Around(ILookup<(int, int), Pole> tiles, int x, int y, int size, double reach)
    {
        int r = (int)Math.Ceiling(reach);
        for (int ty = Math.Max(0, y - r) / PoleTile; ty <= (y + size + r) / PoleTile; ty++)
            for (int tx = Math.Max(0, x - r) / PoleTile; tx <= (x + size + r) / PoleTile; tx++)
                foreach (var p in tiles[(tx, ty)]) yield return p;
    }
    IEnumerable<Pole> PolesAt(ILookup<(int, int), Pole> tiles, Entity e) => Around(tiles, e.X, e.Y, e.Size, PoleReach).Where(p => p.DistanceTo(e) <= PoleReach);
    /// <summary>Zu jedem Mast die anderen, mit denen er dasselbe Gebäude versorgt.</summary>
    Dictionary<Pole, List<Pole>> SharedBuildings(ILookup<(int, int), Pole> tiles)
    {
        var all = new Dictionary<Pole, List<Pole>>();
        foreach (var e in Wired())
        {
            if (PolesAt(tiles, e).ToList() is not { Count: > 1 } poles) continue;
            for (int i = 0; i < poles.Count; i++) // reihum reicht, so hängen alle zusammen
            {
                if (!all.TryGetValue(poles[i], out var list)) all[poles[i]] = list = [];
                list.Add(poles[(i + 1) % poles.Count]);
            }
        }
        return all;
    }

    /// <summary>Hell wird jedes Feld, dessen Mitte höchstens so weit vom Rand dieser Fläche liegt.</summary>
    void Light(int x, int y, int width, int height, int reach)
    {
        for (int cy = Math.Max(0, y - reach); cy < Math.Min(Height, y + height + reach); cy++)
        {
            double off = cy < y ? y - cy - 0.5 : cy >= y + height ? cy - y - height + 0.5 : 0;
            int wide = (int)(Math.Sqrt(reach * reach - off * off) + 0.5), from = Math.Max(0, x - wide), to = Math.Min(Width, x + width + wide);
            _watched.AsSpan(cy * Width + from, to - from).Fill(true);
        }
    }

    // ---- Spielstand ----

    /// <param name="Ran">Ort jeder Quelle, die schon lief</param>
    internal sealed record SightData(int[][] Ran, SightRule Rule = SightRule.Stays);
    SightData SaveSight() => new(AllSources.Where(s => s.Ran).Select(s => new[] { s.X, s.Y }).ToArray(), SightRule);
    void LoadSight(SightData? d)
    {
        if (d == null) return;
        SightRule = d.Rule;
        foreach (var at in d.Ran) if (At(at[0], at[1]) is Source s) s.Ran = true;
    }
}
