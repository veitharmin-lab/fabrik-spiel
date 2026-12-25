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
public partial class RealmView : Node2D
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
        public float Lift = 1;          // 0 = noch ganz im Nebel, 1 = offen
        public Task<(Image, Image)>? Painting;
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
        s.Ground.SetShaderParameter("heimat", spec.Layer == Layer.Country ? new Vector2(at.X + 0.5f, at.Y + 0.5f) : cells / 2);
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

    /// <summary>Offene Ebene vor der Kamera, null = die Region. Solange der Nebel noch zieht, ist nichts anklickbar.</summary>
    public Layer? Active => Camera.Active is { } l && Of(l).Lift >= 1 ? l : null;
    /// <summary>Feld der Karte unter einem Punkt des Schirms oder -1.</summary>
    public int CellAt(Vector2 screen) => Active is { } l ? Camera.CellAt(l, screen) : -1;
    /// <summary>Mitte eines Felds auf dem Schirm. front unter etwa 0,1 heißt: auf der Rückseite der Kugel.</summary>
    public (Vector2 at, float front) ScreenOf(Layer l, int cell) => Camera.ScreenOf(l, cell);
    /// <summary>So groß ist ein Feld gerade auf dem Schirm.</summary>
    public Vector2 CellSize(Layer l) => new Vector2(RealmArt.CellW, RealmArt.CellH) * ZoomOf(l);
    /// <summary>Bildschirmpunkte je Bildpunkt der Karte.</summary>
    public float ZoomOf(Layer l) => (float)(Camera.Map(l).Spec.KmPerCell / Camera.Km / RealmArt.CellW);

    /// <summary>Färbt die Felder beim Bauen ein. null nimmt alles wieder weg.</summary>
    public void Mark(Layer l, Func<int, CellMark>? of)
    {
        var s = Of(l); var map = Camera.Map(l);
        var data = new byte[map.Count];
        if (of != null) for (int i = 0; i < data.Length; i++) data[i] = (byte)of(i);
        s.MarkTexture.Update(Image.CreateFromData(map.Width, map.Height, false, Image.Format.R8, data));
        s.Ground.SetShaderParameter("raster", of == null ? 0f : 0.6f);
    }

    /// <summary>Hebt die Grenze eines Orts hervor, -1 = keine.</summary>
    public void Point(Layer l, int place) => Of(l).Ground.SetShaderParameter("gezeigt", (float)place);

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
            Finish(s, task.Result.Item1, task.Result.Item2);
        }
        foreach (var s in _sheets)
        {
            if (s.Painted || s.Layer > Camera.Farthest) continue;
            var (map, l) = (Camera.Map(s.Layer), s.Layer);
            s.Painting = Task.Run(() =>
            {
                if (l == Layer.Planet) { var g = RealmGlobePaint.Paint(_shape, map, _seed); return (g.Ground, g.Info); }
                var p = RealmPaint.Paint(_shape, map, _seed, _shrink!);
                return (p.Ground, p.Info);
            });
            return;
        }
    }

    static void Finish(Sheet s, Image ground, Image info)
    {
        s.Ground.SetShaderParameter("boden", ImageTexture.CreateFromImage(ground));
        var i = ImageTexture.CreateFromImage(info);
        s.Ground.SetShaderParameter("angaben", i); s.Ground.SetShaderParameter("besitz", i);
        if (s.Layer == Layer.Planet) s.Ground.SetShaderParameter("bild", true);
    }

    // ---- Jedes Bild ----

    void UpdateOpened()
    {
        Layer? top = null;
        foreach (var l in Layers.All) if (_boardOf(l.Layer) != null) top = l.Layer;
        Camera.Opened = top;
    }

    /// <summary>Bewegt die Kamera und stellt alles danach ein.</summary>
    public void Step(double delta, long tick, int day)
    {
        var screen = GetViewportRect().Size;
        if (Camera.Screen != screen) Camera.Resize(screen);
        UpdateOpened();
        PaintNext();
        var before = (Camera.Lon, Camera.Lat, Camera.Km);
        Camera.Step(delta);
        Clock = (tick, day);
        foreach (var s in _sheets) if (Camera.Opened >= s.Layer && s.Painted) s.Lift = Math.Min(1, s.Lift + (float)delta / LiftSeconds);
        Arrange(before != (Camera.Lon, Camera.Lat, Camera.Km));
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
            bool open = Camera.Opened >= s.Layer, lifting = open && s.Lift < 1;
            float haze = Camera.Haze(s.Layer), mist = open ? Mathf.Lerp(1, haze, s.Lift < 1 ? 0 : 1) : 1;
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
        float far = Camera.Map(s.Layer).Width * 0.8f;
        void Set(string name, Variant value) { s.Ground.SetShaderParameter(name, value); s.Clouds!.SetShaderParameter(name, value); }
        var g = s.Ground;
        g.SetShaderParameter("zoom", zoom); g.SetShaderParameter("dunst", mist);
        g.SetShaderParameter("frei", lifting ? Reach(s.Lift, far) : 0f);
        // Ganz außen blendet sich der Umriss einer Karte im Nebel erst ein
        float fresh = s.Layer == Layer.Continent ? 1 - Mathf.SmoothStep(3f, 5f, (float)Camera.Near(Layer.Country)) : 1;
        g.SetShaderParameter("alpha", alpha * fresh);
        Set("tag", (float)Clock.day / World.DayTicks); Set("zone", (float)spec.ZoneTicks / World.DayTicks); Set("zug", Drift(s.Layer) * spec.Width);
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
        Season = w.Season(Clock.tick) / 10f;
        float outline = Camera.Farthest == Layer.Planet ? 1 - Mathf.SmoothStep(3f, 5f, (float)Camera.Near(Layer.Continent)) : 0;
        g.SetShaderParameter("schirm", Camera.Screen); g.SetShaderParameter("zentrum", Camera.Middle);
        g.SetShaderParameter("mitte", new Vector2(Mathf.DegToRad((float)Camera.Lon), Mathf.DegToRad((float)Camera.Lat)));
        g.SetShaderParameter("radius", (float)(PlanetShape.Radius / Camera.Km));
        g.SetShaderParameter("rund", outline > 0 ? Camera.Round : 0f);
        g.SetShaderParameter("kosinus", (float)Camera.GlobeCos);
        g.SetShaderParameter("umrisse", outline); g.SetShaderParameter("dunst", mist);
        g.SetShaderParameter("frei", lifting ? Reach(s.Lift, 3.3f) : 0f);
        g.SetShaderParameter("tag", (float)Clock.day / World.DayTicks); g.SetShaderParameter("jahreszeit", Season * 10);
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
    }
}
