using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik.Ebenen;

/// <summary>
/// Ein Wärmespeicher auf allen Ebenen: sein Zeichen auf der Landkarte, sein Gelände mit drei Bereichen, seine Maschinen. Alles liegt an derselben Stelle der einen Welt.
/// Was er zeigt, liest er aus <see cref="Inside"/>, gerechnet wird hier nichts.
/// </summary>
public partial class FacilityView : Node2D
{
    public Facility Facility { get; private set; }
    public readonly double X, Y;
    public Vector2 Corner => new((float)(X - Facility.Plan.Width / 2.0), (float)(Y - Facility.Plan.Height / 2.0));
    public List<PartView> Parts { get; private set; } = new();

    readonly Picture _sign, _signShadow, _tank, _tankShadow, _grid, _gridShadow, _gridBack, _gridBackShadow;
    readonly Node2D _real;
    (long second, int version) _read = (-1, -1);
    double _scale, _time;
    int _beat;
    Color _bright = Colors.White;

    /// <summary>Wo die Leitungen des Landes ankommen und abgehen, in Feldern der Welt.</summary>
    public (double x, double y) PowerIn => (Corner.X + 7.5, Corner.Y + 14);
    public (double x, double y) PowerOut => (Corner.X + 104, Corner.Y + 14);

    public FacilityView(Facility f)
    {
        Facility = f; (X, Y) = Probe.Middle((f.X, f.Y));
        var look = RealmArt.Station(StationKind.HeatStore, 3);
        (_sign, _signShadow) = (Pictures.OfMap(look.Body[0], "speicher"), Pictures.OfMap(look.Shadow!.Value, "speichers"));
        (_tank, _tankShadow) = (Pictures.Named("sandspeicher"), Pictures.Named("sandspeicher_schatten"));
        (_grid, _gridShadow, _gridBack, _gridBackShadow) = (Pictures.Named("umspannwerk_E"), Pictures.Named("umspannwerk_E_schatten"), Pictures.Named("umspannwerk_W"), Pictures.Named("umspannwerk_W_schatten"));
        TextureFilter = TextureFilterEnum.LinearWithMipmaps; Material = Pictures.Material();
        AddChild(_real = new Node2D { TextureFilter = TextureFilterEnum.LinearWithMipmaps, Material = Pictures.Material() });
        _real.Draw += DrawInside;
    }

    /// <summary>Nach dem Laden ist es dieselbe Anlage mit derselben Nummer, aber ein neues Objekt.</summary>
    public void Use(Facility f) { Facility = f; _read = (-1, -1); }

    public void Show(LevelCamera cam, long tick, double time, Color sky)
    {
        (_scale, _time) = (cam.Scale, time);
        _bright = new Color(1 / Math.Max(0.2f, sky.R), 1 / Math.Max(0.2f, sky.G), 1 / Math.Max(0.2f, sky.B));
        Position = cam.ToScreen(X, Y); Scale = Vector2.One * (float)(cam.Scale / WorldView.TileW);
        Visible = new Rect2(Vector2.Zero, cam.Screen).Grow((float)(140 * cam.Scale) + 60).HasPoint(Position);
        var now = (tick / LevelWorld.TicksPerSecond, Facility.Version);
        bool fresh = now != _read;
        if (fresh) { Parts = Inside.Of(Facility); _read = now; }
        if (!Visible) return;
        float real = Melt.Real(cam.Scale);
        _real.Visible = real > 0; _real.Modulate = new Color(1, 1, 1, real);
        int beat = (int)(time * 12);
        if (_real.Visible && (fresh || beat != _beat)) { _beat = beat; _real.QueueRedraw(); }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float a = Melt.Sign(_scale); if (a <= 0) return;
        float size = Melt.Size(_scale, 0.42f); DrawSetTransform(new Vector2(0, (1 - size) * 26 * WorldView.TileH), 0, Vector2.One * size); // das Zeichen sinkt auf die Stelle des echten Geländes
        var corner = -new Vector2(0.5f, 0.5f) * Probe.CellTiles * Probe.Tile;
        _signShadow.Draw(this, corner, new Color(1, 1, 1, a * 0.8f)); _sign.Draw(this, corner, new Color(1, 1, 1, a));
    }

    // ---- Das Innere ----

    enum Kind { Heat, Steam, Copper }
    static readonly Color Dark = new("2b2c2e"), Steel = new("7f8584"), SteelLight = new("a9aea9"), HeatRing = new("8a5136"), HeatGlow = new("f09a45"), White = new("c3c8c4"), WhiteLight = new("e4e6df"), SteamRing = new("8f9694"), SteamGlow = new("ffffff"),
        Copper = new("a5603a"), CopperLight = new("d99463"), Isolator = new("ddd8c8"), CopperGlow = new("ffdf9e");

    Vector2 At(double x, double y) => new Vector2((float)x - Facility.Plan.Width / 2f, (float)y - Facility.Plan.Height / 2f) * Probe.Tile;

    void DrawInside()
    {
        var on = _real;
        var charger = Parts.FirstOrDefault(p => p.Plan.Id == PlanBook.Charger); var exchanger = Parts.FirstOrDefault(p => p.Plan.Id == PlanBook.Exchanger); var field = Parts.FirstOrDefault(p => p.Plan.Id == PlanBook.Field);
        bool loads = charger.Flow > 0 && field.State == PartState.Running, gives = exchanger.Flow > 0 && field.State == PartState.Running;

        // Platten unter den drei Bereichen, daran erkennt man sie schon von Weitem
        foreach (var p in Parts.Where(p => p.Path.Depth == 1)) Slab(on, p.X, p.Y, p.Plan.Width, p.Plan.Height);

        // Rohre und Schienen zuerst, die Maschinen stehen darauf
        var feeds = Parts.Where(p => p.Plan.Id == PlanBook.ChargeLine && p.State != PartState.Missing).ToList(); var outs = Parts.Where(p => p.Plan.Id == PlanBook.SteamLine && p.State != PartState.Missing).ToList();
        const double middle = 21.9;
        if (feeds.Count > 0)
        {
            double top = Math.Min(17.5, feeds.Min(p => p.Y + 1.7)), low = feeds.Max(p => p.Y + 1.7);
            Pipe(on, Kind.Copper, 9.5, 17.5, 11.6, 17.5, loads); Pipe(on, Kind.Copper, 11.6, top, 11.6, low, loads);
            foreach (var p in feeds) Pipe(on, Kind.Copper, 11.6, p.Y + 1.7, p.X + 0.3, p.Y + 1.7, p.Flow > 0);
            foreach (var p in feeds) { Pipe(on, Kind.Heat, p.X + 2.8, p.Y + 1.7, p.X + 7.3, p.Y + 1.7, p.Flow > 0); Pipe(on, Kind.Heat, p.X + 8.7, p.Y + 1.7, 27, p.Y + 1.7, p.Flow > 0); }
            Pipe(on, Kind.Heat, 27, top, 27, middle, loads); if (low > middle) Pipe(on, Kind.Heat, 27, low, 27, middle, loads);
        }
        Pipe(on, Kind.Heat, 27, middle, 41, middle, loads);
        var rows = Parts.Where(p => p.Plan.Id == PlanBook.Tank).Select(p => p.Y).Distinct().OrderBy(y => y).ToList();
        if (rows.Count > 0)
        {
            double top = rows[0] + 3.9, low = rows[^1] + 3.9;
            foreach (double x in new[] { 41.0, 70.5 }) Pipe(on, Kind.Heat, x, top, x, low, loads || gives);
            foreach (int y in rows) Pipe(on, Kind.Heat, 41, y + 3.9, 70.5, y + 3.9, loads || gives);
            foreach (var t in Parts.Where(p => p.Plan.Id == PlanBook.Tank && p.State != PartState.Missing)) Pipe(on, Kind.Heat, t.X + 1.5, t.Y + 3.9, t.X + 1.5, t.Y + 2.6, t.Flow != 0);
        }
        Pipe(on, Kind.Heat, 70.5, middle, 84.5, middle, gives);
        if (outs.Count > 0)
        {
            double top = Math.Min(17.5, outs.Min(p => p.Y + 1.7)), low = outs.Max(p => p.Y + 1.7);
            Pipe(on, Kind.Heat, 84.5, middle, 84.5, top, gives); if (low > middle) Pipe(on, Kind.Heat, 84.5, middle, 84.5, low, gives);
            foreach (var p in outs) { Pipe(on, Kind.Heat, 84.5, p.Y + 1.7, p.X + 0.3, p.Y + 1.7, p.Flow > 0); Pipe(on, Kind.Steam, p.X + 2.8, p.Y + 1.7, p.X + 7.3, p.Y + 1.7, p.Flow > 0); Pipe(on, Kind.Copper, p.X + 9.7, p.Y + 1.7, 99.4, p.Y + 1.7, p.Flow > 0); }
            Pipe(on, Kind.Copper, 99.4, top, 99.4, low, gives); Pipe(on, Kind.Copper, 99.4, 17.5, 102, 17.5, gives);
        }

        // Freie Plätze, dann alles Gebaute von hinten nach vorn
        foreach (var p in Parts.Where(p => p.Plan.Rule == Rule.Machine && p.State == PartState.Missing)) Footing(on, p);
        var tint = Colors.White; var shade = new Color(1, 1, 1, 0.8f);
        _gridShadow.Draw(on, At(5, 15), shade); _gridBackShadow.Draw(on, At(101, 15), shade);
        var built = Parts.Where(p => p.Plan.Rule == Rule.Machine && p.State != PartState.Missing).OrderBy(p => p.Y + p.Plan.Height).ToList();
        foreach (var p in built) if (p.Plan.Id == PlanBook.Tank) _tankShadow.Draw(on, At(p.X, p.Y), shade); else Shadow(on, p);
        bool grids = false;
        foreach (var p in built)
        {
            if (!grids && p.Y + p.Plan.Height > 20) { grids = true; _grid.Draw(on, At(5, 15), tint); _gridBack.Draw(on, At(101, 15), tint); }
            Machine(on, p);
        }
        if (!grids) { _grid.Draw(on, At(5, 15), tint); _gridBack.Draw(on, At(101, 15), tint); }
    }

    void Machine(CanvasItem on, PartView p)
    {
        var at = At(p.X, p.Y); int turn = 1 + _beat / 2 % 4, warm = p.Flow <= 0 ? 0 : p.Flow * 10 < (p.Plan.Own.Charge + p.Plan.Own.Discharge) * 6 ? 1 : 2;
        switch (p.Plan.Id)
        {
            case PlanBook.Tank:
                _tank.Draw(on, at);
                int step = p.State != PartState.Running || p.Fill < 20 ? 0 : Math.Min(6, 1 + p.Fill * 6 / 1000);
                if (step > 0) Pictures.Named($"sandspeicher_stand_{step}").Draw(on, at, _bright); // glühender Sand leuchtet auch nachts
                Pictures.Named($"sandspeicher_dampf_{(p.Flow < 0 ? _beat / 2 % 4 : 0)}").Draw(on, at);
                break;
            case PlanBook.Heater: Pictures.Named($"erhitzer_{warm}").Draw(on, at); break;
            case PlanBook.Boiler: Pictures.Named($"dampfkessel_{warm}").Draw(on, at); break;
            case PlanBook.Pump: Pictures.Named($"pumpe_{(p.Flow > 0 ? turn : 0)}").Draw(on, at); break;
            case PlanBook.Turbine: Pictures.Named($"turbine_{(p.Flow > 0 ? turn : 0)}").Draw(on, at); break;
        }
        Lamp(on, p, at);
    }

    /// <summary>Kleine Lampe am Sockel: grün läuft, blass bereit, rot abgeschaltet. Was wegen eines Nachbarn im Strang steht, bleibt blass.</summary>
    void Lamp(CanvasItem on, PartView p, Vector2 at)
    {
        var self = Facility.StateOf(p.Path);
        var c = self == PartState.Off ? new Color("ff5a36") : p.State != PartState.Running ? new Color("8c8f88") : p.Flow != 0 ? new Color("8fd05f") : new Color("c9ccb8");
        var spot = at + new Vector2(8, p.Plan.Height * WorldView.TileH - 14);
        on.DrawRect(new Rect2(spot - Vector2.One * 2, new Vector2(12, 12)), Dark);
        on.DrawRect(new Rect2(spot, new Vector2(8, 8)), self == PartState.Running && p.Flow == 0 ? c : c * _bright);
        if (self == PartState.Off) on.DrawRect(new Rect2(spot - Vector2.One * 6, new Vector2(20, 20)), new Color(1, 0.35f, 0.2f, 0.22f) * _bright);
    }

    void Shadow(CanvasItem on, PartView p)
    {
        var size = new Vector2(p.Plan.Width, p.Plan.Height) * Probe.Tile; var at = At(p.X, p.Y);
        on.DrawRect(new Rect2(at + new Vector2(size.X * 0.5f, 18), new Vector2(size.X * 0.5f + 22, size.Y - 20)), new Color(0.06f, 0.07f, 0.10f, 0.30f));
    }

    /// <summary>Fundament mit Ankerbolzen: Hier kann noch etwas hin.</summary>
    static void FootingFrame(CanvasItem on, Vector2 at, Vector2 size)
    {
        on.DrawRect(new Rect2(at, size), new Color("6f6b5f")); on.DrawRect(new Rect2(at + Vector2.One * 4, size - Vector2.One * 8), new Color("8b8676"));
        on.DrawRect(new Rect2(at + new Vector2(4, 4), new Vector2(size.X - 8, 4)), new Color("a39e8c"));
        foreach (var k in new[] { new Vector2(0.12f, 0.16f), new(0.88f, 0.16f), new(0.12f, 0.84f), new(0.88f, 0.84f) })
        {
            var b = (at + size * k).Snapped(Vector2.One * 2); on.DrawRect(new Rect2(b - Vector2.One * 4, Vector2.One * 8), new Color("4c4a44")); on.DrawRect(new Rect2(b - Vector2.One * 4, new Vector2(6, 4)), new Color("b9b5a6"));
        }
    }
    void Footing(CanvasItem on, PartView p) => FootingFrame(on, At(p.X, p.Y) + new Vector2(8, 10), new Vector2(p.Plan.Width, p.Plan.Height) * Probe.Tile - new Vector2(16, 16));

    void Slab(CanvasItem on, double x, double y, int w, int h)
    {
        var at = At(x, y); var size = new Vector2(w, h) * Probe.Tile;
        on.DrawRect(new Rect2(at + new Vector2(0, 6), size), new Color("57544a"));
        on.DrawRect(new Rect2(at, size), new Color("9b9684"));
        on.DrawRect(new Rect2(at, new Vector2(size.X, 4)), new Color("b5b09d")); on.DrawRect(new Rect2(at, new Vector2(4, size.Y)), new Color("aba693"));
        // Fugen zwischen den Betonplatten
        var gap = new Color(0.33f, 0.32f, 0.28f, 0.35f);
        for (int i = 4; i < w; i += 4) on.DrawRect(new Rect2(at + new Vector2(i * WorldView.TileW, 4), new Vector2(2, size.Y - 4)), gap);
        for (int i = 4; i < h; i += 4) on.DrawRect(new Rect2(at + new Vector2(4, i * WorldView.TileH), new Vector2(size.X - 4, 2)), gap);
    }

    /// <summary>
    /// Ein gerades Stück Rohr oder Schiene. Wohin es fließt, sieht man nur an den Ringen, über die ein Schimmer läuft: glühend bei Hitze, hell bei Dampf.
    /// </summary>
    void Pipe(CanvasItem on, Kind kind, double x1, double y1, double x2, double y2, bool flows)
    {
        Vector2 a = At(x1, y1).Snapped(Vector2.One * 2), b = At(x2, y2).Snapped(Vector2.One * 2);
        bool flat = Math.Abs(a.Y - b.Y) < 1; float length = flat ? Math.Abs(b.X - a.X) : Math.Abs(b.Y - a.Y); if (length < 2) return;
        var from = new Vector2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)); bool back = flat ? b.X < a.X : b.Y < a.Y;
        var (half, body, light, ring, glow) = kind switch { Kind.Heat => (12f, Steel, SteelLight, HeatRing, HeatGlow), Kind.Steam => (9f, White, WhiteLight, SteamRing, SteamGlow), _ => (5f, Copper, CopperLight, Isolator, CopperGlow) };
        Rect2 Part(float along, float across, float l, float w) => flat ? new(from + new Vector2(along, across), new Vector2(l, w)) : new(from + new Vector2(across, along), new Vector2(w, l));
        on.DrawRect(new Rect2(Part(0, -half, length, 2 * half).Position + new Vector2(6, 12), Part(0, -half, length, 2 * half).Size), new Color(0.06f, 0.07f, 0.10f, 0.28f));
        on.DrawRect(Part(-half, -half, length + 2 * half, 2 * half), Dark);
        on.DrawRect(Part(-half + 2, -half + 2, length + 2 * half - 4, 2 * half - 4), body);
        on.DrawRect(Part(-half + 2, -half + 4, length + 2 * half - 4, Math.Max(2, half * 0.4f)), light);
        float every = kind == Kind.Copper ? 48 : 56; int n = Math.Max(1, (int)(length / every)); float gap = length / n;
        for (int i = 0; i < n; i++)
        {
            float mid = Mathf.Round((i + 0.5f) * gap / 2) * 2; int order = back ? n - 1 - i : i;
            float wave = flows ? Math.Max(0, 1 - Math.Abs(Mathf.PosMod(order - _beat * 0.25f + 1.5f, 5) - 1.5f) / 1.5f) : 0;
            var c = flows ? ring.Lerp(glow, 0.25f + 0.75f * wave) : ring;
            float w = kind == Kind.Copper ? 6 : 8, over = kind == Kind.Copper ? 2 : 3;
            on.DrawRect(Part(mid - w / 2 - 2, -half - over - 1, w + 4, 2 * half + 2 * over + 2), Dark);
            on.DrawRect(Part(mid - w / 2, -half - over + 1, w, 2 * half + 2 * over - 2), wave > 0.2f && kind != Kind.Copper ? c * new Color(1, 1, 1).Lerp(_bright, wave) : c);
        }
    }
}
