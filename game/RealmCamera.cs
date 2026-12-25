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
    public const double FlatNear = 3, GlobeNear = 2.7;
    /// <summary>So groß ist eine Karte, die genau passt: Oben, unten und an den Seiten bleibt Platz für die Leisten.</summary>
    const double WideShare = 0.88, HighShare = 0.80, GlobeShare = 0.35; // die Kugel passt genau zwischen die Leisten oben und unten
    /// <summary>Schneller fährt sie nie hinaus oder hinein: So oft das e-fache in der Sekunde.</summary>
    public const double Speed = 3.2;
    const double Earth = PlanetShape.Radius, PerDegree = PlanetShape.KmPerDegree;

    readonly BoardMap[] _maps;
    public BoardMap Map(Layer l) => _maps[(int)l];

    public double Lon, Lat, Km;
    public double GoalKm { get; private set; }
    public Vector2 Screen { get; private set; } = new(1600, 900);
    /// <summary>Die höchste Ebene, die schon offen ist. null = noch in der Region.</summary>
    public Layer? Opened;
    /// <summary>In dieser Region ist man gerade, als Nummer des Orts auf der Landkarte. 0 = die erste.</summary>
    public int Region;
    /// <summary>Weiter hinaus geht es nicht: eine Ebene über der offenen, die liegt noch im Nebel.</summary>
    public Layer Farthest => Opened is { } o ? (Layer)Math.Min((int)o + 1, (int)Layer.Planet) : Layer.Country;

    (Vector2 mouse, double lon, double lat)? _hold; // dieser Ort bleibt beim Hineinzoomen unter der Maus
    (double lon, double lat)? _fly;
    (double lon, double lat, double km) _from; // dort begann die Fahrt
    double _slack; // so viele Bildschirmpunkte darf eine Karte noch weiter hinaus, weil eine Fahrt abgebrochen wurde. Schrumpft schnell
    double _pace = 8; // so schnell nähert sich die Fahrt ihrem Ziel, wenn sich die Vergrößerung nicht ändert
    /// <summary>So viele Bildschirmpunkte verdecken die Leisten links, oben, rechts und unten. So weit darf eine Karte über den Rand, damit jedes Feld frei zu sehen ist.</summary>
    double[] _bars = new double[4];
    readonly double[][] _give = [new double[4], new double[4]]; // je flacher Karte: so weit darf sie gerade wirklich
    public void Cover(double left, double top, double right, double bottom) => _bars = [left, top, right, bottom];
    /// <summary>Fährt gerade hinaus. Dann gleitet alles geradlinig an seinen Platz, und der Rand der Karten hält niemanden fest.</summary>
    bool Leaving => _fly != null && GoalKm > _from.km * 1.02;

    public RealmCamera(BoardMap country, BoardMap continent, BoardMap planet)
    {
        _maps = [country, continent, planet];
        (Lon, Lat) = RegionAt;
        Km = GoalKm = RegionKm;
    }

    // ---- Größen ----

    public void Resize(Vector2 screen) => Screen = screen;

    /// <summary>km je Bildschirmpunkt, bei denen die Ebene genau auf den Schirm passt.</summary>
    public double Fit(Layer l)
    {
        if (l == Layer.Planet) return Earth / (GlobeShare * Math.Min(Screen.X * 0.8, Screen.Y));
        var s = Map(l).Spec;
        return Math.Max(s.Width * s.KmPerCell / (Screen.X * WideShare), s.Height * s.KmPerCell * Tilt / (Screen.Y * HighShare));
    }
    /// <summary>Hier übernimmt die Regionsansicht: Die Region füllt den Schirm wie bei RegionView.FarthestZoom.</summary>
    public double RegionKm => HomeCells * Map(Layer.Country).Spec.KmPerCell * Math.Max(1 / (double)Screen.X, Tilt / Screen.Y) / 0.82;
    /// <summary>Vergrößerung einer Ebene, 1 = passt genau.</summary>
    public double Near(Layer l) => Fit(l) / Km;

    /// <summary>Wie sehr eine Ebene von zu nah gesehen im Nebel liegt: 0 = klar, 1 = nur noch Nebel. So weit ist dann die Ebene darunter zu sehen.</summary>
    public float Haze(Layer l)
    {
        var (from, to) = l == Layer.Planet ? (2.8 * Wide, 4.5 * Wide) : (3.1, 4.9);
        return Ease(Math.Log(Near(l) / from) / Math.Log(to / from));
    }
    /// <summary>Wie dicht der Nebel über dem Boden einer offenen Ebene liegt, solange man die darunter vor sich hat. Er lichtet sich viel früher als alles, was darauf steht: So hört keine Karte an einer Kante auf.</summary>
    public float Veil(Layer l)
    {
        var (from, to) = l == Layer.Planet ? (2.8 * Wide, 14.0 * Wide) : (3.1, 20.0);
        return Ease(Math.Log(Near(l) / from) / Math.Log(to / from));
    }
    /// <summary>Auf breiten Schirmen rundet sich die Kugel schon näher heran, sonst wäre an den Seiten plötzlich das All zu sehen. 1 bis 16:9.</summary>
    double Wide => Math.Max(1, (Screen * new Vector2(0.5f, 0.526f)).Length() / (2.8 * GlobeShare * Math.Min(Screen.X * 0.8, Screen.Y)));
    /// <summary>0 = die Kugel ist noch flach. Das gibt es nur über dem eigenen Kontinent, damit dessen Karte genau daraufpasst.</summary>
    public float Round
    {
        get
        {
            var home = Map(Layer.Continent);
            double away = Math.Sqrt(Math.Pow(Wrap(Lon - home.Lon) * FlatCos, 2) + Math.Pow(Lat - home.Lat, 2));
            return Math.Max(1 - Ease(Math.Log(Near(Layer.Planet) / 1.5) / Math.Log(2.8 * Wide / 1.5)), Ease((away - 14) / 22));
        }
    }
    /// <summary>Mitte des Bilds. Auf den Karten liegt sie etwas tiefer als die Mitte des Schirms, oben sind die Leisten höher.</summary>
    public Vector2 Middle => Screen * new Vector2(0.5f, 0.5f + 0.026f * (1 - Ease(Math.Log(Near(Layer.Country) / 3) / Math.Log(3.4))));

    static float Ease(double t) { t = Math.Clamp(t, 0, 1); return (float)(t * t * (3 - 2 * t)); }

    /// <summary>Die offene Ebene, die man gerade vor sich hat. null = man ist noch oder wieder in der Region.</summary>
    public Layer? Active
    {
        get
        {
            Layer? best = null;
            foreach (var l in Layers.All) if (Opened >= l.Layer && Haze(l.Layer) < 0.5f) best = l.Layer;
            return best == Opened && best is { } top && Near(top) < 0.5 ? null : best; // hinausgeschaut in den Nebel, die eigene Karte ist nur noch ein kleiner Fleck
        }
    }
    /// <summary>Man ist über den Karten und nicht mehr bei der Region: Ziehen und Tasten bewegen die Karte.</summary>
    public bool OverMaps => Opened != null && Haze(Layer.Country) < 0.5f;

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
        if (k <= 0) return (Middle + FlatOf(lon, lat), globe ? RoundOf(lon, lat).depth : 1); // auch flach liegt die andere Seite der Welt hinten
        var (at, depth) = RoundOf(lon, lat);
        if (k >= 1 || depth <= 0.02f) return (Middle + at, depth);
        // Dazwischen mischt der Shader die beiden Umkehrungen, also hier Schritt für Schritt dieselbe Stelle suchen
        at = FlatOf(lon, lat).Lerp(at, k);
        double perPoint = PerDegree / Km, cos = Math.Cos(double.DegreesToRadians(lat));
        float most = (float)(Earth / Km) * 0.3f;
        for (int i = 0; ; i++)
        {
            var (l0, b0) = Locate(at, k);
            double x = Wrap(lon - l0), y = lat - b0, miss = Math.Sqrt(x * x * cos * cos + y * y) * perPoint; // in Bildschirmpunkten
            if (miss < 0.05) break;
            // Ganz am Rand der Kugel gibt es keine eindeutige Stelle, was dort liegt, sieht man ohnehin nicht
            if (i == 12) { if (miss > 2) depth = -1; break; }
            var (l1, b1) = Locate(at + new Vector2(1, 0), k); var (l2, b2) = Locate(at + new Vector2(0, 1), k);
            double a = Wrap(l1 - l0), b = Wrap(l2 - l0), c = b1 - b0, d = b2 - b0, det = a * d - b * c;
            if (Math.Abs(det) < 1e-14) { depth = -1; break; }
            at += new Vector2((float)((d * x - b * y) / det), (float)((a * y - c * x) / det)).LimitLength(most);
        }
        return (Middle + at, Outside(at, k) ? -1 : depth);
    }

    /// <summary>Neben der Kugel. Sobald sie sich rundet, ist sie größer als der Schirm, und ihr Rand ist überall die Grenze. So auch in realm_kugel.gdshader.</summary>
    bool Outside(Vector2 p, float round) => round > 0.01f && p.Length() > Earth / Km;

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
        var p = screen - Middle;
        float k = globe ? Round : 0;
        return Outside(p, k) ? null : Locate(p, k);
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
    public Rect2 RegionRect { get { var p = Map(Layer.Country).Places[Region]; return RectOf(Layer.Country, p.X - (HomeCells - 1) / 2.0, p.Y - (HomeCells - 1) / 2.0, HomeCells, HomeCells); } }

    /// <summary>Bildschirmpunkte je Einheit (halber Bildpunkt) auf dieser Karte, für alles, was darauf steht.</summary>
    public float ScaleOf(Layer l) => (float)(Map(l).Spec.KmPerCell / Km / WorldView.TileW) * (l == Layer.Planet ? 1.0f : 1);

    (double lon, double lat) RegionAt { get { var m = Map(Layer.Country); var p = m.Places[Region]; return (m.LonOf(p.X), m.LatOf(p.Y)); } }

    // ---- Bewegen ----

    double FarthestKm => Fit(Farthest);

    /// <summary>f über 1 geht heran. Näher als auf eine Karte passt, geht es nur dort, wo darunter eine eigene Ebene liegt.</summary>
    public void ZoomBy(double f, Vector2 mouse)
    {
        if (_fly != null && f > 1 == GoalKm > Km) GoalKm = Km; // gegen die Fahrt gedreht: von hier aus zurück
        Let();
        double goal = Math.Clamp(GoalKm / f, NearestKm, FarthestKm);
        if (f > 1)
        {
            // Auf einer offenen Karte ist irgendwann Schluss, außer dort, wo die Ebene darunter liegt
            foreach (var l in Layers.All)
            {
                if (Opened is not { } o || l.Layer > o) break;
                double stop = StopKm(l.Layer);
                if (goal < stop && (GoalKm >= stop * 0.999 || Active == l.Layer) && !OverInner(l.Layer, mouse)) goal = Math.Max(goal, Math.Min(GoalKm, stop));
            }
            if (Opened != null && At(mouse, true) is { } p) _hold = (mouse, p.lon, p.lat);
        }
        else _hold = null;
        GoalKm = goal;
    }
    /// <summary>Bricht eine Fahrt ab. Was dabei weit außen lag, gleitet zurück, statt zu springen.</summary>
    void Let()
    {
        if (Leaving) _slack = Screen.X;
        _fly = null;
    }
    double StopKm(Layer l) => Fit(l) / (l == Layer.Planet ? GlobeNear : FlatNear);
    /// <summary>Näher als die ganze Region: So weit rechnet diese Kamera noch mit, damit der Übergang nicht stockt.</summary>
    double NearestKm => RegionKm * 0.4;

    /// <summary>Zeigt die Maus auf die Heimat? Es zählt die Stelle, an der die kleinere Karte liegt, und der Ort, der für sie steht. Etwas Rand gehört dazu, beides ist von weit weg klein.</summary>
    bool OverInner(Layer l, Vector2 mouse)
    {
        if (l == Layer.Planet)
        {
            // Auf der Kugel ist die Karte des Kontinents kein Rechteck, also in Grad vergleichen
            var m = Map(Layer.Continent);
            if (At(mouse, true) is not { } on) return false;
            double w = m.Width * m.Spec.KmPerCell / 2.0, h = m.Height * m.Spec.KmPerCell / 2.0, edge = Math.Max(12 * Km, w * 0.2);
            if (Math.Abs(Wrap(on.lon - m.Lon)) * PerDegree * PlanetShape.SinCos(m.Lat).Cos < w + edge && Math.Abs(on.lat - m.Lat) * PerDegree < h + edge) return true;
        }
        else
        {
            var r = l == Layer.Country ? RegionRect : RectOf(l - 1);
            if (r.Grow(Math.Max(12, r.Size.X * 0.15f)).HasPoint(mouse)) return true;
        }
        var home = Map(l).Places[l == Layer.Country ? Region : 0];
        return PointAt(l, mouse) is { } p && Math.Abs(p.x - home.X - 0.5) < 1.7 && Math.Abs(p.y - home.Y - 0.5) < 1.7;
    }

    /// <summary>Zieht die Karte um so viele Bildschirmpunkte. Auf der Kugel dreht sie sich.</summary>
    public void DragBy(Vector2 by)
    {
        if (_fly != null) GoalKm = Km;
        Let(); _hold = null;
        Move(by);
    }
    void Move(Vector2 by)
    {
        float k = Round;
        double flat = Km / PerDegree, turn = double.RadiansToDegrees(Km / Earth);
        Lon = Wrap(Lon - by.X * (flat / FlatCos * (1 - k) + turn / Math.Max(0.35, Math.Cos(double.DegreesToRadians(Lat))) * k));
        Lat += by.Y * (flat / Tilt * (1 - k) + turn * k);
    }

    /// <summary>Fährt zu einem Feld und so nah heran, dass near mal so viel zu sehen ist wie die ganze Karte. 1 = alles.</summary>
    public void FlyTo(Layer l, double x, double y, double near)
    {
        _hold = null; _pace = 8;
        _fly = (Map(l).LonOf(x - 0.5), Map(l).LatOf(y - 0.5)); _from = (Lon, Lat, Km); _slack = 0;
        GoalKm = Math.Clamp(Fit(l) / near, NearestKm, FarthestKm);
    }
    /// <summary>Schiebt den Blick sanft, bis dieses Feld an diesem Punkt des Schirms liegt, soweit der Rand der Karte es zulässt. Die Vergrößerung bleibt.</summary>
    public void SlideTo(Layer l, double x, double y, Vector2 point)
    {
        Let(); _hold = null;
        var was = (Lon, Lat, Km); double[][] give = [[.. _give[0]], [.. _give[1]]];
        Km = GoalKm;
        if (ScreenOf(l, x, y).depth < 0.3f) (Lon, Lat) = (Map(l).LonOf(x - 0.5), Map(l).LatOf(y - 0.5)); // von der Rückseite der Kugel erst nach vorn
        for (int i = 0; i < 12; i++)
        {
            var by = point - ScreenOf(l, x, y).at;
            if (by.Length() < 0.5f) break;
            Move(by); Bound();
        }
        _fly = (Lon, Lat); _from = was; _pace = 6;
        (Lon, Lat, Km) = was;
        for (int i = 0; i < 2; i++) give[i].CopyTo(_give[i], 0);
    }
    /// <summary>Fährt so weit hinaus, bis diese Ebene ganz zu sehen ist. Die Kugel dreht sich dabei zur Heimat.</summary>
    public void Show(Layer l)
    {
        var m = Map(l);
        if (l == Layer.Planet) FlyTo(l, m.Places[0].X + 0.5, m.Places[0].Y + 0.5, 1); else FlyTo(l, m.Width / 2.0, m.Height / 2.0, 1);
    }

    /// <summary>Fährt in die Heimatregion hinein, bis die Regionsansicht übernimmt.</summary>
    public void FlyHome()
    {
        var p = Map(Layer.Country).Places[Region];
        FlyTo(Layer.Country, p.X + 0.5, p.Y + 0.5, 1);
        GoalKm = NearestKm;
    }

    /// <summary>Ohne Fahrt, für Bilder und den Wechsel aus der Region.</summary>
    public void JumpTo(double km, double? lon = null, double? lat = null)
    {
        (_fly, _hold, _slack) = (null, null, 0);
        Km = GoalKm = Math.Clamp(km, NearestKm, FarthestKm);
        if (lon is { } x) Lon = x;
        if (lat is { } y) Lat = y;
        Bound();
    }

    /// <summary>Übernimmt mitten in der Fahrt von der Regionsansicht. Die Region steht dabei in der Mitte.</summary>
    public void Enter(double km, double goal)
    {
        _led = false;
        JumpTo(km, RegionAt.lon, RegionAt.lat);
        GoalKm = Math.Clamp(goal, NearestKm, FarthestKm);
    }

    /// <summary>Folgt der Regionsansicht: Die Mitte der Region liegt an diesem Punkt des Schirms.</summary>
    public void Follow(double km, Vector2 region)
    {
        (_fly, _hold, _led) = (null, null, true);
        Km = GoalKm = km;
        (Lon, Lat) = RegionAt;
        var off = region - Middle;
        Lon = Wrap(Lon - off.X * Km / (PerDegree * FlatCos)); Lat += off.Y * Km / (PerDegree * Tilt);
    }

    public bool Moving => Km != GoalKm || _fly != null;

    bool _led; // dieses Bild gibt die Regionsansicht vor

    public void Step(double delta)
    {
        if (_led) { _led = false; return; }
        GoalKm = Math.Clamp(GoalKm, NearestKm, FarthestKm);
        double old = Km, oldLon = Lon, oldLat = Lat;
        // Große Sprünge gehen gleichmäßig, das letzte Stück läuft weich aus
        double left = Math.Log(GoalKm / Km), step = left * (1 - Math.Exp(-9 * delta)), most = Speed * delta;
        Km = Math.Abs(left) < 0.0015 ? GoalKm : Km * Math.Exp(Math.Clamp(step, -most, most));
        _slack = _slack < 1 ? 0 : _slack * Math.Exp(-5 * delta);
        if (_fly is { } far && Leaving && Km != GoalKm)
        {
            double f = (Km - _from.km) / (GoalKm - _from.km); // so bleibt auf dem Schirm ein Punkt fest, um den herum es hinausgeht
            Lon = Wrap(_from.lon + Wrap(far.lon - _from.lon) * f); Lat = _from.lat + (far.lat - _from.lat) * f;
        }
        else if (_fly is { } to)
        {
            double part = Km == GoalKm ? 1 - Math.Exp(-_pace * delta) : 1 - Math.Exp(-8 * delta * Math.Max(1, 1.2 / (Math.Abs(left) + 0.4)));
            Lon = Wrap(Lon + Wrap(to.lon - Lon) * part); Lat += (to.lat - Lat) * part;
        }
        else if (_hold is { } h && Km != old)
        {
            for (int i = 0; i < 2; i++) if (At(h.mouse, true) is { } now) { Lon = Wrap(Lon + Wrap(h.lon - now.lon)); Lat += h.lat - now.lat; }
        }
        if (Km == GoalKm) _hold = null;
        Bound();
        // Angekommen, oder der Rand der Karte lässt nicht mehr zu
        if (_fly != null && Km == GoalKm && Math.Abs(Wrap(Lon - oldLon)) * PerDegree / Km < 0.02 && Math.Abs(Lat - oldLat) * PerDegree / Km < 0.02) _fly = null;
    }

    /// <summary>
    /// Hält die Karten im Bild. Am Rand bleibt etwas Spielraum, damit nichts unter den Leisten festhängt. Beim Hineinzoomen in die eigene Karte
    /// rückt sie rechtzeitig in die Mitte, beim Rauszoomen wird man nach und nach frei.
    /// </summary>
    void Bound()
    {
        // Die Kugel kippt nicht weiter, auf den flachen Karten darf die Heimat auch weit im Norden liegen
        double pole = 62 + 23 * Ease((Near(Layer.Planet) - 1.5) / 1.3);
        Lat = Math.Clamp(Lat, -pole, pole);
        double halfX = Screen.X / 2 * Km, halfY = Screen.Y / 2 * Km / Tilt; // was auf den Schirm passt, in km
        if (Leaving) return;
        // Von außen nach innen, die innerste Karte hat das letzte Wort
        for (int i = (int)Layer.Continent; i >= -1; i--)
        {
            var outer = (Layer)(i + 1);
            double tight = Ease((Near(outer) / (outer == Layer.Planet ? GlobeNear : FlatNear) - 1) / 0.6);
            double lon, lat, w, h, wide = 1; // wide: so viel vom Spielraum am Rand gilt gerade
            // Über der höchsten offenen Karte liegt nur Nebel. Schaut man dort hinaus, rückt sie in die Mitte, es gibt sonst nichts zu sehen
            if (outer == Farthest && Opened < Farthest) { tight = 1; wide = Ease((Near((Layer)i) - 0.5) / 0.4); }
            if (tight <= 0) continue;
            if (i >= 0) { var m = Map((Layer)i); (lon, lat, w, h) = (m.Lon, m.Lat, m.Width * m.Spec.KmPerCell / 2.0, m.Height * m.Spec.KmPerCell / 2.0); }
            else { (lon, lat) = RegionAt; w = h = HomeCells * Map(Layer.Country).Spec.KmPerCell / 2.0; }
            double x = Wrap(Lon - lon) * PerDegree * FlatCos, y = (Lat - lat) * PerDegree, perY = Km / Tilt;
            double innerX = Math.Max(0, w - halfX), innerY = Math.Max(0, h - halfY), freeX = (halfX + w) * (1 - tight), freeY = (halfY + h) * (1 - tight), least = 0.15 * Screen.X;
            double Room(int side, double used, double per)
            {
                if (i < 0) return 0;
                // Geht eine Tafel zu, bleibt die Karte liegen: Der Rand rückt nur so weit nach, wie sie ihn gerade nicht braucht
                double low = Middle.Y - Screen.Y / 2, bar = _bars[side] + (side == 1 ? -low : side == 3 ? low : 0), give = _give[i][side] = Math.Max(bar, Math.Min(_give[i][side], used / per));
                return (Math.Max(side % 2 == 0 ? least : least * Tilt, give) + _slack) * wide * per;
            }
            double west = Room(0, -x - innerX, Km), north = Room(1, y - innerY, perY), east = Room(2, x - innerX, Km), south = Room(3, -y - innerY, perY);
            Lon = Wrap(lon + Math.Clamp(x, -innerX - west - freeX, innerX + east + freeX) / (PerDegree * FlatCos)); Lat = lat + Math.Clamp(y, -innerY - south - freeY, innerY + north + freeY) / PerDegree;
        }
    }
}
