using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Blick auf die Welt über der Region: ein Ort (Länge, Breite) in der Mitte des Schirms und so viele km je Bildschirmpunkt.
/// Dieselbe Kamera reicht von der Heimatregion bis zur ganzen Kugel. Land und Kontinent sind flache Karten, die Kugel ist nah heran genauso
/// flach und rundet sich erst beim Rauszoomen. Rechnet nur, zeichnet nichts.
/// </summary>
public sealed class RealmCamera
{
    /// <summary>Die Karten sind nach hinten gestaucht wie die Fabrik: ein Feld ist 64 x 50 Einheiten groß.</summary>
    public const double Tilt = (double)WorldView.TileH / WorldView.TileW;
    /// <summary>So viele Felder breit liegt die Heimatregion auf der Landkarte.</summary>
    public const int HomeCells = 3;
    /// <summary>So nah darf man auf einer Karte heran, 1 = die ganze Karte passt genau auf den Schirm.</summary>
    public const double FlatNear = 2.4, GlobeNear = 1.7;
    const double Earth = PlanetShape.Radius, PerDegree = PlanetShape.KmPerDegree;

    readonly BoardMap[] _maps;
    public BoardMap Map(Layer l) => _maps[(int)l];

    public double Lon, Lat, Km;
    public double GoalKm { get; private set; }
    public Vector2 Screen { get; private set; } = new(1600, 900);
    /// <summary>Weiter hinaus als bis zu dieser Ebene geht es noch nicht.</summary>
    public Layer Farthest = Layer.Country;
    /// <summary>Die höchste Ebene, die schon offen ist. null = noch in der Region.</summary>
    public Layer? Opened;

    (Vector2 mouse, double lon, double lat)? _hold; // dieser Ort bleibt beim Hineinzoomen unter der Maus
    (double lon, double lat)? _fly;
    Vector2 _spin; // Schwung der Kugel in Bildschirmpunkten je Sekunde

    public RealmCamera(BoardMap country, BoardMap continent, BoardMap planet)
    {
        _maps = [country, continent, planet];
        (Lon, Lat) = HomeOf(Layer.Country);
        Km = GoalKm = RegionKm;
    }

    // ---- Größen ----

    public void Resize(Vector2 screen) => Screen = screen;

    /// <summary>km je Bildschirmpunkt, bei denen die Ebene genau auf den Schirm passt.</summary>
    public double Fit(Layer l)
    {
        if (l == Layer.Planet) return Earth / (0.415 * Math.Min(Screen.X, Screen.Y));
        var s = Map(l).Spec;
        return Math.Max(s.Width * s.KmPerCell / (double)Screen.X, s.Height * s.KmPerCell * Tilt / Screen.Y);
    }
    /// <summary>Hier übernimmt die Regionsansicht: Die Region füllt den Schirm wie bei RegionView.FarthestZoom.</summary>
    public double RegionKm => HomeCells * Map(Layer.Country).Spec.KmPerCell * Math.Max(1 / (double)Screen.X, Tilt / Screen.Y) / 0.82;
    /// <summary>Vergrößerung einer Ebene, 1 = passt genau.</summary>
    public double Near(Layer l) => Fit(l) / Km;

    /// <summary>Wie sehr eine Ebene von zu nah gesehen im Nebel liegt: 0 = klar, 1 = nur noch Nebel. So weit ist dann die Ebene darunter zu sehen.</summary>
    public float Haze(Layer l)
    {
        var (from, to) = l == Layer.Planet ? (2.8, 4.4) : (2.5, 4.4);
        return Ease(Math.Log(Near(l) / from) / Math.Log(to / from));
    }
    /// <summary>0 = die Kugel ist noch flach.</summary>
    public float Round => 1 - Ease(Math.Log(Near(Layer.Planet) / 1.55) / Math.Log(2.9 / 1.55));

    static float Ease(double t) { t = Math.Clamp(t, 0, 1); return (float)(t * t * (3 - 2 * t)); }

    /// <summary>Die Ebene, die man gerade vor sich hat. null = man ist noch oder wieder in der Region.</summary>
    public Layer? Active
    {
        get
        {
            Layer? best = null;
            foreach (var l in Layers.All) if (Farthest >= l.Layer && Haze(l.Layer) < 0.5f) best = l.Layer;
            return best;
        }
    }

    // ---- Welt und Schirm ----

    /// <summary>Kosinus der Breite, für den die flachen Karten gerade gezeichnet sind. Wechselt unmerklich vom Land zum Kontinent.</summary>
    double FlatCos
    {
        get
        {
            double t = Ease(Math.Log(Near(Layer.Country) / 0.42) / Math.Log(0.95 / 0.42));
            return PlanetShape.SinCos(Map(Layer.Continent).Lat).Cos * (1 - t) + PlanetShape.SinCos(Map(Layer.Country).Lat).Cos * t;
        }
    }
    public double GlobeCos => FlatCos;

    static double Wrap(double degrees) => degrees - Math.Floor(degrees / 360 + 0.5) * 360;

    Vector2 FlatOf(double lon, double lat) => new((float)(Wrap(lon - Lon) * PerDegree * FlatCos / Km), (float)(-(lat - Lat) * PerDegree * Tilt / Km));

    (Vector2 at, float depth) RoundOf(double lon, double lat)
    {
        double dl = double.DegreesToRadians(Wrap(lon - Lon)), f = double.DegreesToRadians(lat), f0 = double.DegreesToRadians(Lat), r = Earth / Km;
        double east = Math.Cos(f) * Math.Sin(dl), front = Math.Cos(f) * Math.Cos(dl), up = Math.Sin(f);
        return (new Vector2((float)(r * east), (float)(-r * (up * Math.Cos(f0) - front * Math.Sin(f0)))), (float)(up * Math.Sin(f0) + front * Math.Cos(f0)));
    }

    /// <summary>Punkt auf dem Schirm. depth unter 0 liegt auf der Rückseite der Kugel.</summary>
    public (Vector2 at, float depth) Project(double lon, double lat, bool globe)
    {
        float k = globe ? Round : 0;
        if (k <= 0) return (Screen / 2 + FlatOf(lon, lat), 1);
        var (at, depth) = RoundOf(lon, lat);
        if (k >= 1 || depth <= 0.02f) return (Screen / 2 + at, depth);
        // Dazwischen mischt der Shader die beiden Umkehrungen, also hier Schritt für Schritt dieselbe Stelle suchen
        at = FlatOf(lon, lat).Lerp(at, k);
        for (int i = 0; i < 5; i++)
        {
            var (l0, b0) = Locate(at, k); var (l1, b1) = Locate(at + new Vector2(1, 0), k); var (l2, b2) = Locate(at + new Vector2(0, 1), k);
            double a = Wrap(l1 - l0), b = Wrap(l2 - l0), c = b1 - b0, d = b2 - b0, det = a * d - b * c, x = Wrap(lon - l0), y = lat - b0;
            if (Math.Abs(det) < 1e-12) break;
            var step = new Vector2((float)((d * x - b * y) / det), (float)((a * y - c * x) / det));
            at += step.LimitLength(400);
            if (step.LengthSquared() < 0.01f) break;
        }
        return (Screen / 2 + at, depth);
    }

    (double lon, double lat) Locate(Vector2 p, float round)
    {
        double flatLon = p.X * Km / (PerDegree * FlatCos), flatLat = Lat - p.Y * Km / (PerDegree * Tilt);
        if (round <= 0) return (Lon + flatLon, flatLat);
        double r = Earth / Km, x = p.X / r, y = p.Y / r, n = Math.Sqrt(x * x + y * y);
        if (n > 0.9995) (x, y) = (x / n * 0.9995, y / n * 0.9995);
        double z = Math.Sqrt(1 - x * x - y * y), f0 = double.DegreesToRadians(Lat);
        double lon = double.RadiansToDegrees(Math.Atan2(x, z * Math.Cos(f0) + y * Math.Sin(f0))), lat = double.RadiansToDegrees(Math.Asin(Math.Clamp(z * Math.Sin(f0) - y * Math.Cos(f0), -1, 1)));
        return (Lon + flatLon * (1 - round) + lon * round, flatLat * (1 - round) + lat * round);
    }

    /// <summary>Ort der Welt unter einem Punkt des Schirms, null neben der Kugel.</summary>
    public (double lon, double lat)? At(Vector2 screen, bool globe)
    {
        var p = screen - Screen / 2;
        float k = globe ? Round : 0;
        if (k > 0.5f && p.Length() > Earth / Km) return null;
        return Locate(p, k);
    }

    // ---- Felder ----

    /// <summary>x und y in Feldern, die Mitte des ersten Felds ist 0,5 | 0,5.</summary>
    public (Vector2 at, float depth) ScreenOf(Layer l, double x, double y) => Project(Map(l).LonOf(x - 0.5), Map(l).LatOf(y - 0.5), l == Layer.Planet);
    public (Vector2 at, float depth) ScreenOf(Layer l, int cell) => ScreenOf(l, Map(l).X(cell) + 0.5, Map(l).Y(cell) + 0.5);

    public (double x, double y)? PointAt(Layer l, Vector2 screen)
    {
        if (At(screen, l == Layer.Planet) is not { } p) return null;
        var m = Map(l);
        if (l == Layer.Planet) return ((Wrap(p.lon - m.Lon) + 180) * m.Width / 360, (90 - p.lat) * m.Height / 180);
        return (m.Width / 2.0 + Wrap(p.lon - m.Lon) * PerDegree * PlanetShape.SinCos(m.Lat).Cos / m.Spec.KmPerCell, m.Height / 2.0 - (p.lat - m.Lat) * PerDegree / m.Spec.KmPerCell);
    }
    /// <summary>Feld unter einem Punkt des Schirms oder -1.</summary>
    public int CellAt(Layer l, Vector2 screen) => PointAt(l, screen) is { } p ? Map(l).Cell((int)Math.Floor(p.x), (int)Math.Floor(p.y)) : -1;

    /// <summary>Rechteck einer flachen Karte auf dem Schirm.</summary>
    public Rect2 RectOf(Layer l) => RectOf(l, 0, 0, Map(l).Width, Map(l).Height);
    Rect2 RectOf(Layer l, double x, double y, double w, double h)
    {
        var a = Project(Map(l).LonOf(x - 0.5), Map(l).LatOf(y - 0.5), false).at; var b = Project(Map(l).LonOf(x + w - 0.5), Map(l).LatOf(y + h - 0.5), false).at;
        return new Rect2(a, b - a);
    }
    /// <summary>Hier liegt die Heimatregion auf dem Schirm. Daran richtet sich die Regionsansicht aus.</summary>
    public Rect2 RegionRect { get { var p = Map(Layer.Country).Places[0]; return RectOf(Layer.Country, p.X - (HomeCells - 1) / 2.0, p.Y - (HomeCells - 1) / 2.0, HomeCells, HomeCells); } }

    /// <summary>Bildschirmpunkte je Einheit (halber Bildpunkt) auf dieser Karte, für alles, was darauf steht.</summary>
    public float ScaleOf(Layer l) => (float)(Map(l).Spec.KmPerCell / Km / WorldView.TileW) * (l == Layer.Planet ? 1.0f : 1);

    (double lon, double lat) HomeOf(Layer l) { var p = Map(l).Places[0]; return (Map(l).LonOf(p.X), Map(l).LatOf(p.Y)); }

    // ---- Bewegen ----

    double FarthestKm => Fit(Farthest);

    /// <summary>f über 1 geht heran. Näher als auf eine Karte passt, geht es nur dort, wo darunter eine eigene Ebene liegt.</summary>
    public void ZoomBy(double f, Vector2 mouse)
    {
        _fly = null; _spin = Vector2.Zero;
        double goal = Math.Clamp(GoalKm / f, RegionKm * 0.98, FarthestKm);
        if (f > 1)
        {
            foreach (var l in Layers.All)
            {
                if (l.Layer > Farthest || Haze(l.Layer) > 0.5f && l.Layer != Active) continue;
                double least = Fit(l.Layer) / (l.Layer == Layer.Planet ? GlobeNear : FlatNear);
                if (goal < least && l.Layer == Active && !OverInner(l.Layer, mouse)) goal = Math.Max(goal, Math.Min(least, GoalKm));
            }
            if (At(mouse, true) is { } p) _hold = (mouse, p.lon, p.lat);
        }
        else _hold = null;
        GoalKm = goal;
    }

    /// <summary>Zeigt die Maus auf die Karte, die auf dieser Ebene liegt? Etwas Rand zählt mit, sie ist von weit weg klein.</summary>
    bool OverInner(Layer l, Vector2 mouse)
    {
        var r = l == Layer.Country ? RegionRect : RectOf(l - 1);
        return r.Grow(Math.Max(12, r.Size.X * 0.15f)).HasPoint(mouse);
    }

    /// <summary>Zieht die Karte mit der Maus. Auf der Kugel dreht sie sich und läuft etwas nach.</summary>
    public void DragBy(Vector2 by, double delta = 0)
    {
        (_fly, _hold) = (null, null);
        Turn(by);
        if (Round > 0.5f && delta > 0) _spin = _spin.Lerp(by / (float)delta, 0.35f);
    }
    public void Release() { if (_spin.Length() < 60) _spin = Vector2.Zero; }
    public void Hold() => _spin = Vector2.Zero;

    void Turn(Vector2 by)
    {
        float k = Round;
        double flat = Km / PerDegree, turn = double.RadiansToDegrees(Km / Earth);
        Lon = Wrap(Lon - by.X * (flat / FlatCos * (1 - k) + turn / Math.Max(0.35, Math.Cos(double.DegreesToRadians(Lat))) * k));
        Lat += by.Y * (flat / Tilt * (1 - k) + turn * k);
    }

    /// <summary>Fährt zu einem Feld und so nah heran, dass near mal so viel zu sehen ist wie die ganze Karte. 1 = alles.</summary>
    public void FlyTo(Layer l, double x, double y, double near)
    {
        _spin = Vector2.Zero; _hold = null;
        _fly = (Map(l).LonOf(x - 0.5), Map(l).LatOf(y - 0.5));
        GoalKm = Math.Clamp(Fit(l) / near, RegionKm * 0.98, FarthestKm);
    }
    /// <summary>Fährt so weit hinaus, bis diese Ebene ganz zu sehen ist.</summary>
    public void Show(Layer l) => FlyTo(l, Map(l).Places[0].X + 0.5, Map(l).Places[0].Y + 0.5, 1);

    /// <summary>Ohne Fahrt, für Bilder und den Wechsel aus der Region.</summary>
    public void JumpTo(double km, double? lon = null, double? lat = null)
    {
        (_fly, _hold, _spin) = (null, null, Vector2.Zero);
        Km = GoalKm = Math.Clamp(km, RegionKm * 0.98, FarthestKm);
        if (lon is { } x) Lon = x;
        if (lat is { } y) Lat = y;
        Bound();
    }

    public bool Moving => Km != GoalKm || _fly != null || _spin != Vector2.Zero;

    public void Step(double delta)
    {
        GoalKm = Math.Clamp(GoalKm, RegionKm * 0.98, FarthestKm);
        double old = Km;
        // Große Sprünge gehen gleichmäßig, das letzte Stück läuft weich aus
        double left = Math.Log(GoalKm / Km), step = left * (1 - Math.Exp(-9 * delta)), most = 3.2 * delta;
        Km = Math.Abs(left) < 0.0015 ? GoalKm : Km * Math.Exp(Math.Clamp(step, -most, most));
        if (_fly is { } to)
        {
            double part = Km == GoalKm ? 1 - Math.Exp(-8 * delta) : 1 - Math.Exp(-8 * delta * Math.Max(1, 1.2 / (Math.Abs(left) + 0.4)));
            Lon = Wrap(Lon + Wrap(to.lon - Lon) * part); Lat += (to.lat - Lat) * part;
            if (Km == GoalKm && (Project(to.lon, to.lat, true).at - Screen / 2).Length() < 0.5f) _fly = null;
        }
        else if (_hold is { } h && Km != old)
        {
            for (int i = 0; i < 2; i++) if (At(h.mouse, true) is { } now) { Lon = Wrap(Lon + Wrap(h.lon - now.lon)); Lat += h.lat - now.lat; }
        }
        if (Km == GoalKm && _hold != null) _hold = null;
        if (_spin != Vector2.Zero) { Turn(_spin * (float)delta); _spin *= MathF.Exp(-2.6f * (float)delta); if (_spin.Length() < 4) _spin = Vector2.Zero; }
        Bound();
    }

    /// <summary>Hält die Karten im Bild: Wer nah dran ist, kommt nicht über den Rand, und weit draußen rückt die Karte in die Mitte.</summary>
    void Bound()
    {
        Lat = Math.Clamp(Lat, -78, 78);
        double halfX = Screen.X / 2 * Km, halfY = Screen.Y / 2 * Km / Tilt; // was auf den Schirm passt, in km
        // Von außen nach innen, die innerste Karte hat das letzte Wort
        for (int i = (int)Layer.Continent; i >= -1; i--)
        {
            double lon, lat, w, h;
            if (i >= 0) { var m = Map((Layer)i); (lon, lat, w, h) = (m.Lon, m.Lat, m.Width * m.Spec.KmPerCell / 2.0, m.Height * m.Spec.KmPerCell / 2.0); }
            else { (lon, lat) = HomeOf(Layer.Country); w = h = HomeCells * Map(Layer.Country).Spec.KmPerCell / 2.0; }
            // Sobald die Karte kleiner ist als der Schirm, muss sie nur noch ganz zu sehen sein, und das lässt bald nach
            double smaller = Math.Max(halfX / w, halfY / h), loose = i == -1 ? Math.Max(0, smaller - 1.35) : Math.Max(0, smaller - 1.15);
            if (loose > (i == (int)Layer.Continent ? 1.6 : 2.4) || i < (int)Layer.Planet && Opened is { } o && (int)o > i && loose > 1.2) continue;
            double roomX = Math.Abs(w - halfX) * (halfX > w ? Math.Min(1, loose * 0.8) : 1) + halfX * Math.Max(0, loose - 0.8) * 1.6;
            double roomY = Math.Abs(h - halfY) * (halfY > h ? Math.Min(1, loose * 0.8) : 1) + halfY * Math.Max(0, loose - 0.8) * 1.6;
            double x = Wrap(Lon - lon) * PerDegree * FlatCos, y = (Lat - lat) * PerDegree;
            Lon = Wrap(lon + Math.Clamp(x, -roomX, roomX) / (PerDegree * FlatCos)); Lat = lat + Math.Clamp(y, -roomY, roomY) / PerDegree;
        }
    }
}
