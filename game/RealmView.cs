using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Wie ein Feld beim Bauen aussieht. Die Zahlen stehen auch in realm.gdshaderinc.</summary>
public enum CellMark : byte { None, Bad, Poor, Fair, Good, Best, Here }

/// <summary>
/// Alles über der Region auf einem Bild: Land, Kontinent und die Weltkugel im All. Die Karten liegen genau ineinander, beim Rauszoomen löst eine
/// die andere ab. Über der höchsten offenen Ebene liegt die nächste im Nebel, nur als Umriss. Rechnet in Bildschirmpunkten und hängt nicht an der Fabrik.
/// </summary>
public partial class RealmView : Node2D, IBoardMap
{
    /// <summary>So lange lichtet sich der Nebel, wenn eine Ebene aufgeht, in Sekunden.</summary>
    public const float LiftSeconds = 4.5f;

    public readonly RealmCamera Camera;
    readonly int _seed;
    readonly PlanetShape _shape;
    readonly Func<Layer, Board?> _boardOf;
    readonly Weather[] _weather;
    readonly RegionCanvas.Shrinker? _shrink;

    /// <summary>Uhr des Spiels: Tick und Tageszeit.</summary>
    public (long tick, int day) Clock { get; private set; }
    /// <summary>Uhrzeit in der Mitte einer Karte, 0 bis 1. Welche Zeit wo gilt, sagt das Wetter des Rechenkerns.</summary>
    public float MiddayOf(Layer l)
    {
        var spec = Layers.Of(l);
        float t = Mathf.PosMod((WeatherOf(l).LocalDayTick(spec.Width / 2, Clock.day) - spec.ZoneTicks / (2f * spec.Width)) / World.DayTicks, 1);
        if (l != Layer.Planet || Camera.Round >= 1) return t;
        // Solange die Kugel flach unter dem Kontinent liegt, hat sie dort genau dessen Uhrzeit. Beide rechnen von ihrem eigenen Heimatort aus
        float off = MiddayOf(Layer.Continent) - t - (float)((Camera.Map(Layer.Continent).Lon - Camera.Map(Layer.Planet).Lon) / 360);
        return Mathf.PosMod(t + (Mathf.PosMod(off + 0.5f, 1) - 0.5f) * (1 - Camera.Round), 1);
    }

    /// <summary>Stand der Sonne in Grad nach Norden.</summary>
    public float Season { get; private set; }

    sealed class Sheet
    {
        public required Layer Layer;
        public required ShaderMaterial Ground;
        public required RealmThings Things;
        public Node2D? Root;            // nur Land und Kontinent
        public ShaderMaterial? Clouds;
        public ColorRect? CloudRect;
        public required Image Sky, Marks;
        public required ImageTexture SkyTexture, MarkTexture;
        public ulong SkyAt;
        public bool Painted;
        public sbyte[]? Steps;          // Einfärbung beim Bauen
        public int Hand = -1;           // Feld unter dem Werk in der Hand
        public float Lift = 1;          // 0 = noch ganz im Nebel, 1 = offen
        public Task<(Image ground, Image info, Image? caps)>? Painting;
        public Image? Pits;             // geflutete Kohlegruben, ein Bildpunkt je Feld
        public ImageTexture? PitTexture;
        public int PitState = -1;
    }
    readonly Sheet[] _sheets;
    readonly ColorRect _back;

    static Shader Load(string name) => GD.Load<Shader>($"res://game/pixel/{name}.gdshader");

    public RealmView(int seed, Climate home, Func<Layer, BoardMap> mapOf, Func<Layer, Board?> boardOf)
    {
        (_seed, _shape, _boardOf) = (seed, new PlanetShape(seed, home), boardOf);
        Camera = new RealmCamera(mapOf(Layer.Country), mapOf(Layer.Continent), mapOf(Layer.Planet));
        _weather = Layers.All.Select(l => new Weather(seed, Camera.Map(l.Layer))).ToArray();
        _shrink = new RegionCanvas.Shrinker();
        var strip = RealmSky.Strip();
        _sheets = Layers.All.Select(s => Make(s, strip)).ToArray();
        _back = new ColorRect { Material = _sheets[(int)Layer.Planet].Ground, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_back);
        AddChild(_sheets[(int)Layer.Planet].Things);
        foreach (var l in new[] { Layer.Continent, Layer.Country }) AddChild(_sheets[(int)l].Root);
        UpdateOpened();
        foreach (var s in _sheets) s.Lift = Camera.Opened >= s.Layer ? 1 : 0;
    }

    Sheet Make(LayerSpec spec, Texture2D strip)
    {
        bool globe = spec.Layer == Layer.Planet;
        Image Cells() => Image.CreateEmpty(spec.Width, spec.Height, false, Image.Format.R8);
        var (sky, marks) = (Cells(), Cells());
        var s = new Sheet
        {
            Layer = spec.Layer, Ground = new ShaderMaterial { Shader = Load(globe ? "realm_kugel" : "realm_karte") }, Things = new RealmThings(this, spec.Layer),
            Sky = sky, Marks = marks, SkyTexture = ImageTexture.CreateFromImage(sky), MarkTexture = ImageTexture.CreateFromImage(marks),
        };
        s.Ground.SetShaderParameter("wolken", s.SkyTexture);
        s.Ground.SetShaderParameter("farbfelder", s.MarkTexture);
        s.Ground.SetShaderParameter("verlauf", strip);
        var map = Camera.Map(spec.Layer);
        var at = map.Places[0];
        if (globe)
        {
            s.Ground.SetShaderParameter("laenge", Mathf.DegToRad((float)map.Lon));
            s.Ground.SetShaderParameter("heimat", new Vector2(Mathf.DegToRad((float)Camera.Map(Layer.Continent).Lon), Mathf.DegToRad((float)Camera.Map(Layer.Continent).Lat)));
            s.Ground.SetShaderParameter("stauchung", (float)RealmCamera.Tilt);
            return s;
        }
        var size = new Vector2(spec.Width * RealmArt.CellW, spec.Height * RealmArt.CellH);
        var cells = new Vector2(spec.Width, spec.Height);
        s.Ground.SetShaderParameter("felder", cells);
        s.Ground.SetShaderParameter("heimat", new Vector2(at.X + 0.5f, at.Y + 0.5f));
        s.Pits = Cells();
        s.Ground.SetShaderParameter("gruben", s.PitTexture = ImageTexture.CreateFromImage(s.Pits));
        s.Clouds = new ShaderMaterial { Shader = Load("realm_wolken") };
        s.Clouds.SetShaderParameter("wolken", s.SkyTexture);
        s.Clouds.SetShaderParameter("verlauf", strip);
        s.Clouds.SetShaderParameter("felder", cells);
        s.Root = new Node2D();
        s.Root.AddChild(new ColorRect { Material = s.Ground, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore });
        s.Root.AddChild(s.Things);
        s.Root.AddChild(s.CloudRect = new ColorRect { Material = s.Clouds, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore });
        return s;
    }

    Sheet Of(Layer l) => _sheets[(int)l];
    public Weather WeatherOf(Layer l) => _weather[(int)l];
    public RealmThings Things(Layer l) => Of(l).Things;
    /// <summary>Das Bild dieser Ebene ist fertig gemalt.</summary>
    public bool IsPainted(Layer l) => Of(l).Painted;
    /// <summary>Alles gemalt, was man im Moment sehen kann.</summary>
    public bool Settled => _sheets.All(s => s.Layer > Camera.Farthest || s.Painted);
    /// <summary>Der Nebel lichtet sich gerade.</summary>
    public bool Lifting => _sheets.Any(s => Camera.Opened >= s.Layer && s.Lift < 1);

    // ---- Was die Bedienung braucht ----

    /// <summary>Offene Ebene vor der Kamera, null = die Region. Solange der Nebel noch zieht, ist nichts anklickbar, außer man wollte nicht warten.</summary>
    public Layer? Active => Camera.Active is { } l && Of(l) is { Painted: true } s && s.Lift >= (_hurry ? 0.5f : 1) ? l : null;
    bool _hurry;
    public void Hurry() => _hurry = true;
    /// <summary>Feld der Karte unter einem Punkt des Schirms oder -1.</summary>
    public int CellAt(Vector2 screen) => Active is { } l ? Camera.CellAt(l, screen) : -1;
    /// <summary>Mitte eines Felds auf dem Schirm. front unter etwa 0,1 heißt: auf der Rückseite der Kugel.</summary>
    public (Vector2 at, float front) ScreenOf(Layer l, int cell) => Camera.ScreenOf(l, cell);
    public Vector2 PointOf(int cell) => Active is { } l && cell >= 0 ? Camera.ScreenOf(l, cell).at : new Vector2(-1e4f, -1e4f);
    public float FrontOf(int cell) => Active is { } l && cell >= 0 ? Camera.ScreenOf(l, cell).depth : 1;
    public bool InView(int cell)
    {
        if (Active is not { } l || cell < 0) return false;
        var (at, front) = Camera.ScreenOf(l, cell);
        return front > 0.12f && new Rect2(Vector2.Zero, Camera.Screen).HasPoint(at);
    }
    public float CellSize => Active is { } l ? RealmArt.CellW * ZoomOf(l) : 0;
    /// <summary>Bildschirmpunkte je Bildpunkt der Karte.</summary>
    public float ZoomOf(Layer l) => (float)(Camera.Map(l).Spec.KmPerCell / Camera.Km / RealmArt.CellW);

    // Alles, was die Bedienung zeigt, gilt für eine Ebene. Wechselt man sie, ist es wieder weg
    Layer? _shown;
    void Forget()
    {
        if (_shown is not { } l) return;
        _shown = null;
        Tint(l, null); Point(l, -1);
        var t = Things(l);
        (t.MarkedCell, t.MarkedLine, t.Ghost, t.GhostLine) = (-1, null, null, null);
    }
    bool Showing(out Layer l)
    {
        l = Active ?? Layer.Country;
        if (Active == null) return false;
        if (_shown != l) Forget();
        _shown = l;
        return true;
    }

    public void Tint(sbyte[]? steps) { if (Showing(out var l)) Tint(l, steps); }
    void Tint(Layer l, sbyte[]? steps)
    {
        var s = Of(l); var map = Camera.Map(l);
        s.Steps = steps;
        var data = new byte[map.Count];
        if (steps != null) for (int i = 0; i < Math.Min(data.Length, steps.Length); i++) data[i] = (byte)(i == s.Hand ? CellMark.Here : steps[i] < 0 ? CellMark.Bad : (CellMark)((int)CellMark.Poor + Math.Min((int)steps[i], 3)));
        s.MarkTexture.Update(Image.CreateFromData(map.Width, map.Height, false, Image.Format.R8, data));
        s.Ground.SetShaderParameter("raster", steps == null ? 0f : 0.6f);
    }

    public void PreviewStation(StationKind kind, int cell, int lineTo, bool ok)
    {
        if (!Showing(out var l)) return;
        var t = Things(l); var s = Of(l);
        t.Ghost = cell < 0 ? null : (kind, cell, ok);
        t.GhostLine = cell < 0 || lineTo < 0 || !ok ? null : (LineKind.Power, cell, lineTo, true);
        if (s.Hand == cell) return;
        s.Hand = cell;
        if (s.Steps != null) Tint(l, s.Steps);
    }

    public void PreviewLine(LineKind kind, int from, int to, bool ok)
    {
        if (Showing(out var l)) Things(l).GhostLine = from < 0 || to < 0 ? null : (kind, from, to, ok);
    }

    public void Select(int cell)
    {
        if (!Showing(out var l)) return;
        Things(l).MarkedCell = cell; Things(l).MarkedLine = null;
        var place = cell < 0 ? null : _boardOf(l)?.PlaceAt(cell);
        Point(l, place?.Index ?? -1);
    }
    public Line? LineAt(Vector2 point) => Active is { } l ? Things(l).LineAt(point) : null;
    public void Select(Line? line)
    {
        if (!Showing(out var l)) return;
        (Things(l).MarkedLine, Things(l).MarkedCell) = (line, -1);
        Point(l, -1);
    }

    /// <summary>Wer die Fahrten zwischen Fabrik und Karten steuert, im Spiel Main. null = es gibt nur die Karten.</summary>
    public Action<Layer?>? Pilot;
    public void FlyTo(Layer? layer)
    {
        UpdateOpened(); // vielleicht ist sie gerade erst aufgegangen
        if (layer is { } to && !(Camera.Opened >= to)) return;
        LetGo();
        if (Pilot != null) Pilot(layer); else if (layer is { } l) Camera.Show(l); else Camera.FlyHome();
    }
    public void LookAt(int cell, Vector2? point = null)
    {
        if (Active is not { } l || cell < 0) return;
        LetGo();
        var m = Camera.Map(l);
        if (point is { } at && Camera.Near(l) > 0.85) { Camera.SlideTo(l, m.X(cell) + 0.5, m.Y(cell) + 0.5, at); return; }
        Camera.FlyTo(l, m.X(cell) + 0.5, m.Y(cell) + 0.5, Math.Max(1, Camera.Near(l)));
    }

    public void Cover(float left, float top, float right, float bottom) => Camera.Cover(left, top, right, bottom);

    /// <summary>Hebt die Grenze eines Orts hervor, -1 = keine.</summary>
    public void Point(Layer l, int place) => Of(l).Ground.SetShaderParameter("gezeigt", (float)place);

    // ---- Maus und Tasten ----

    Vector2? _pressed;
    /// <summary>Eine Fahrt beginnt: Wer die Karte noch festhält, bricht sie damit nicht ab.</summary>
    public void LetGo() => _pressed = null;
    /// <summary>Die Maus zieht gerade die Karte. Bleibt bis zum nächsten Druck wahr, damit das Loslassen nicht als Klick zählt.</summary>
    public bool Dragged { get; private set; }

    /// <summary>Rad zoomt, Ziehen mit links oder dem Rad verschiebt oder dreht. Wahr, wenn das Ereignis damit erledigt ist.</summary>
    /// <param name="hold">Links ziehen soll etwas anderes tun, zum Beispiel eine Leitung legen</param>
    public bool Handle(InputEvent e, bool hold = false)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } b: Camera.ZoomBy(1.2, b.Position); return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } b: Camera.ZoomBy(1 / 1.2, b.Position); return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle } b:
                if (b.Pressed) Dragged = false;
                _pressed = b.Pressed && !(hold && b.ButtonIndex == MouseButton.Left) ? b.Position : null;
                return b.ButtonIndex == MouseButton.Middle;
            case InputEventMouseMotion m when _pressed is { } from:
                // Das Loslassen kann woanders angekommen sein, etwa bei einem Fenster. Und im Nebel gibt es nichts zu verschieben
                if ((m.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Middle)) == 0) { _pressed = null; return false; }
                if (Camera.Active == null) return false;
                if (!Dragged && m.Position.DistanceTo(from) < 6) return false; // eine zittrige Hand ist noch kein Ziehen
                Camera.DragBy(Dragged ? m.Relative : m.Position - from);
                Dragged = true;
                return true;
            default: return false;
        }
    }

    /// <summary>Schieben mit den Tasten, direction ist die Laufrichtung der Figur.</summary>
    public void Push(Vector2 direction, double delta) { if (direction != Vector2.Zero && Camera.Active != null) Camera.DragBy(-direction.Normalized() * (float)(700 * delta) * Camera.Screen.Y / 900); }

    // ---- Malen ----

    /// <summary>Malt höchstens eine Karte zur Zeit, die wichtigste zuerst: was offen ist, dann die eine Ebene darüber.</summary>
    void PaintNext()
    {
        foreach (var s in _sheets)
        {
            if (s.Painting is not { } task) continue;
            if (!task.IsCompleted) return;
            s.Painting = null; s.Painted = true;
            if (task.IsFaulted) { GD.PrintErr($"Karte {s.Layer}: {task.Exception}"); continue; }
            Finish(s, task.Result);
            if (Camera.Opened >= s.Layer && Camera.Haze(s.Layer) < 1 && _stepped) s.Lift = Math.Min(s.Lift, 0.35f); // man wartet schon darauf, dann soll sie nicht aufspringen
        }
        foreach (var s in _sheets)
        {
            if (s.Painted || s.Layer > Camera.Farthest) continue;
            var (map, l) = (Camera.Map(s.Layer), s.Layer);
            s.Painting = Background.Run(() =>
            {
                if (l == Layer.Planet) { var g = RealmGlobePaint.Paint(_shape, map, _seed); return (g.Ground, g.Info, g.Caps); }
                var p = RealmPaint.Paint(_shape, map, _seed, _shrink!);
                return (p.Ground, p.Info, (Image?)null);
            });
            return;
        }
    }

    static void Finish(Sheet s, (Image ground, Image info, Image? caps) p)
    {
        s.Ground.SetShaderParameter("boden", ImageTexture.CreateFromImage(p.ground));
        // Zwei Texturen aus demselben Bild: Der Filter gehört in diesem Renderer zur Textur, und die Abstände brauchen einen weichen, die Nummern einen harten
        s.Ground.SetShaderParameter("angaben", ImageTexture.CreateFromImage(p.info)); s.Ground.SetShaderParameter("besitz", ImageTexture.CreateFromImage(p.info));
        if (p.caps == null) return;
        s.Ground.SetShaderParameter("kappen", ImageTexture.CreateFromImage(p.caps));
        s.Ground.SetShaderParameter("bild", true);
    }

    // ---- Jedes Bild ----

    internal void UpdateOpened()
    {
        Layer? top = null;
        foreach (var l in Layers.All) if (_boardOf(l.Layer) != null) top = l.Layer;
        Camera.Opened = top;
    }

    /// <summary>So deutlich ist das Bild der Region noch zu sehen: Es weicht in dem Maß, in dem sich das Land lichtet.</summary>
    public float RegionShare { get; private set; } = 1;

    /// <summary>Solange man nichts davon sieht: nur malen, was man als Nächstes braucht.</summary>
    public void Prepare()
    {
        var screen = GetViewportRect().Size;
        if (Camera.Screen != screen) Camera.Resize(screen);
        UpdateOpened();
        PaintNext();
    }

    (double, double, double, Vector2) _drawn;
    bool _stepped;

    /// <summary>Bewegt die Kamera und stellt alles danach ein.</summary>
    public void Step(double delta, long tick, int day)
    {
        Prepare();
        _stepped = true;
        Camera.Step(delta);
        Clock = (tick, day);
        // Der Nebel lichtet sich erst, wenn man weit genug draußen ist, um es zu sehen
        foreach (var s in _sheets) if (Camera.Opened >= s.Layer && s.Painted && Camera.Haze(s.Layer) < 0.3f) s.Lift = Math.Min(1, s.Lift + (float)delta / LiftSeconds * (_hurry ? 3 : 1));
        if (!Lifting) _hurry = false;
        if (_shown != null && Active != _shown) Forget();
        // Ziehen und Tasten bewegen die Kamera schon vor diesem Aufruf, deshalb zählt, wo sie beim letzten Zeichnen stand
        var now = (Camera.Lon, Camera.Lat, Camera.Km, Camera.Screen);
        Arrange(_drawn != now);
        _drawn = now;
    }

    /// <summary>Alles sofort offen, ohne dass der Nebel erst zieht. Für Bilder.</summary>
    public void SkipLift() { foreach (var s in _sheets) if (Camera.Opened >= s.Layer) s.Lift = 1; }

    void Arrange(bool moved)
    {
        // Von außen nach innen: Eine Karte verschwindet in dem Maß, in dem die nächstgrößere klar wird
        float inner = 1;
        for (int i = _sheets.Length - 1; i >= 0; i--)
        {
            var s = _sheets[i];
            bool open = Camera.Opened >= s.Layer && s.Painted, lifting = open && s.Lift < 1; // vor dem ersten Bild bleibt die Karte darunter stehen
            float haze = Camera.Haze(s.Layer), mist = !open || lifting ? 1 : Camera.Veil(s.Layer);
            float things = !open ? 0 : (1 - haze) * Math.Clamp(s.Lift * 3 - 2, 0, 1) * inner;
            var board = _boardOf(s.Layer);
            Sky(s, open && inner > 0 && haze < 1);
            s.Things.Visible = things > 0; s.Things.Modulate = new Color(1, 1, 1, things);
            if (s.Layer == Layer.Planet) Globe(s, mist, lifting);
            else Flat(s, inner, mist, lifting, things);
            if (things > 0) s.Things.Refresh(board, ZoomOf(s.Layer), moved);
            // Was darunter liegt, bleibt als Fleck im Nebel stehen, bis diese Ebene offen ist
            if (open) inner = Math.Min(inner, Mathf.Lerp(1, haze, Mathf.SmoothStep(0, 1, s.Lift)));
        }
        RegionShare = inner;
        // Der Nebel hat das Licht der Tageszeit in der Fabrik, wie der über der Region
        var dim = RealmSky.At((float)Clock.day / World.DayTicks).color;
        foreach (var s in _sheets) s.Ground.SetShaderParameter("nebellicht", new Vector3(dim.R, dim.G, dim.B));
    }

    /// <summary>Der Rand des Nebels läuft von der Heimat nach außen, bis die ganze Karte frei ist.</summary>
    static float Reach(float lift, float far) => lift <= 0 ? 0 : Mathf.SmoothStep(0, 1, lift) * far + 0.01f;

    void Flat(Sheet s, float alpha, float mist, bool lifting, float things)
    {
        var rect = Camera.RectOf(s.Layer);
        var spec = Camera.Map(s.Layer).Spec;
        // Zwei Ebenen über der offenen ist nichts zu sehen, und weit weg vom Schirm auch nicht
        bool seen = s.Painted && alpha > 0.004f && s.Layer <= Camera.Farthest && (s.Layer == Layer.Country || Camera.Near(Layer.Country) < 5) && rect.Intersects(new Rect2(Vector2.Zero, Camera.Screen));
        s.Root!.Visible = seen;
        if (!seen) return;
        float zoom = rect.Size.X / (spec.Width * RealmArt.CellW);
        s.Root.Position = rect.Position; s.Root.Scale = new Vector2(zoom, rect.Size.Y / (spec.Height * RealmArt.CellH));
        float far = Camera.Map(s.Layer).Width;
        void Set(string name, Variant value) { s.Ground.SetShaderParameter(name, value); s.Clouds!.SetShaderParameter(name, value); }
        var g = s.Ground;
        g.SetShaderParameter("zoom", zoom); g.SetShaderParameter("dunst", mist);
        g.SetShaderParameter("frei", lifting ? Reach(s.Lift, far) * (1 - Camera.Haze(s.Layer)) : 0f);
        // Ganz außen blendet sich der Umriss einer Karte im Nebel erst ein
        float fresh = s.Layer == Layer.Continent ? 1 - Mathf.SmoothStep(3f, 5f, (float)Camera.Near(Layer.Country)) : 1;
        g.SetShaderParameter("alpha", alpha * fresh);
        Set("tag", MiddayOf(s.Layer)); Set("zone", (float)spec.ZoneTicks / World.DayTicks); Set("zug", Drift(s.Layer) * spec.Width);
        s.CloudRect!.Visible = things > 0;
        // Wer nah herangeht, will die Werke sehen und nicht die Wolken
        s.Clouds!.SetShaderParameter("alpha", things * Mathf.Lerp(1, 0.45f, Mathf.SmoothStep(1.2f, 2.6f, (float)Camera.Near(s.Layer))));
    }

    /// <summary>So viele Kartenbreiten sind die Wolken schon gezogen, passend zum Wetter des Rechenkerns.</summary>
    float Drift(Layer l) => (float)(Clock.tick / (World.DayTicks * (l == Layer.Country ? 0.6 : l == Layer.Continent ? 1.2 : 3)) % 4096);

    void Globe(Sheet s, float mist, bool lifting)
    {
        _back.Size = Camera.Screen;
        var g = s.Ground;
        var w = WeatherOf(Layer.Planet);
        // Solange die Kugel flach unter dem eigenen Kontinent liegt, hat sie genau dessen Licht. Erst aus der Ferne kommen Jahreszeit und tiefe Nacht dazu
        Season = w.Season(Clock.tick) / 10f * Camera.Round;
        float outline = Camera.Farthest == Layer.Planet ? 1 - Mathf.SmoothStep(3f, 5f, (float)Camera.Near(Layer.Continent)) : 0;
        g.SetShaderParameter("schirm", Camera.Screen); g.SetShaderParameter("zentrum", Camera.Middle);
        g.SetShaderParameter("mitte", new Vector2(Mathf.DegToRad((float)Camera.Lon), Mathf.DegToRad((float)Camera.Lat)));
        g.SetShaderParameter("radius", (float)(PlanetShape.Radius / Camera.Km));
        g.SetShaderParameter("rund", outline > 0 ? Camera.Round : 0f);
        g.SetShaderParameter("kosinus", (float)Camera.GlobeCos);
        g.SetShaderParameter("umrisse", outline); g.SetShaderParameter("dunst", mist);
        g.SetShaderParameter("frei", lifting ? Reach(s.Lift, 3.3f) * (1 - Camera.Haze(s.Layer)) : 0f);
        g.SetShaderParameter("tag", MiddayOf(Layer.Planet)); g.SetShaderParameter("jahreszeit", Season); g.SetShaderParameter("nachttief", Mathf.Lerp(1, 0.58f, Camera.Round));
        g.SetShaderParameter("zug", Drift(Layer.Planet) * Mathf.Tau % Mathf.Tau);
        g.SetShaderParameter("sturm", w.SolarStorm(Clock.tick) / 1000f);
        var lit = new float[8];
        if (_boardOf(Layer.Planet) is { } b) foreach (var p in b.Places) lit[p.Index] = p.IsHome || p.Own ? 1 : p.DemandMw == 0 ? 0 : Math.Min(1, (float)p.SuppliedMw / p.DemandMw);
        g.SetShaderParameter("licht", lit);
    }

    /// <summary>Wolken aus dem Wetter des Spiels, ein Bildpunkt je Feld. Viermal in der Sekunde genügt, sie ziehen langsam.</summary>
    void Sky(Sheet s, bool seen)
    {
        ulong now = Time.GetTicksMsec();
        if (!seen || s.SkyAt != 0 && now - s.SkyAt < 250) return;
        s.SkyAt = now;
        var map = Camera.Map(s.Layer); var w = WeatherOf(s.Layer);
        var data = new byte[map.Count];
        for (int y = 0, i = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++, i++) data[i] = (byte)(w.Cloud(x, y, Clock.tick) * 255 / 1000);
        s.SkyTexture.Update(Image.CreateFromData(map.Width, map.Height, false, Image.Format.R8, data));
        if (s.PitTexture == null || _boardOf(s.Layer) is not { } board) return;
        var coal = board.Map.Fields.Where(f => f.Kind == Deposit.Coal);
        int state = coal.Sum(f => f.Dug);
        if (state == s.PitState) return;
        s.PitState = state;
        var pits = new byte[map.Count];
        foreach (var f in coal) for (int i = 0; i < f.Dug; i++) pits[f.Cells[i]] = 255;
        s.PitTexture.Update(Image.CreateFromData(map.Width, map.Height, false, Image.Format.R8, pits));
    }
}
