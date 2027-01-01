using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Alle Regionen des Lands: links die gewählte von oben, so wie sie wirklich ist, rechts die Landkarte und was dort anders wird.
/// Von hier aus reist man hin. Das Spiel läuft dahinter weiter.
/// </summary>
public partial class RegionsWindow : Control
{
    public required Main Main;
    public required Action Closed;
    World Sim => Main.Sim;

    static readonly Color Ground = new("20262c"), Line = new("39434c"), Hollow = new("14181d"), Copper = new("c47c50"), Steel = new("9aa6ad");
    static readonly Vector2 Window = new(1520, 856), Field = new(998, 780);
    const float Side = 472;

    /// <summary>Alles, was man zum Zeigen einer Region braucht. Entsteht nebenher.</summary>
    /// <param name="Fresh">der Plan dazu, solange dort noch nichts steht</param>
    sealed record Preview(World World, Image Ground, RegionSurvey Survey, RegionPlan? Fresh);

    int _picked;
    readonly Dictionary<int, Preview> _known = new(); // nur solange das Fenster offen ist
    Task<Preview>? _painting;
    int _paintingFor;
    RegionCanvas.Shrinker? _shrinkThere, _shrinkHere; // eins für nebenher, eins für hier
    RegionSurvey? _here;
    Task<Image>? _landPainting;
    ImageTexture? _land;

    PanelContainer _panel = null!;
    Control _field = null!;
    Names _names = null!;
    LandMap _map = null!;
    Label _wait = null!, _name = null!, _where = null!, _about = null!, _cities = null!, _power = null!, _mark = null!, _copy = null!, _note = null!;
    readonly Label[] _ore = new Label[RegionSurvey.Kinds.Length];
    readonly DetailPanel.Gauge[] _oreBar = new DetailPanel.Gauge[RegionSurvey.Kinds.Length];
    Button _do = null!;
    RegionPicture? _picture;
    Control _side = null!;
    Preview? _shown;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.35f) };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = Ground, BorderColor = new("5d6a75"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ExpandMarginLeft = 2, ExpandMarginRight = 2, ExpandMarginTop = 2, ExpandMarginBottom = 2,
        });
        AddChild(_panel);
        var all = Box<VBoxContainer>(0);
        _panel.AddChild(all);

        var edge = Pad(40, 0, 28, 0);
        edge.CustomMinimumSize = new Vector2(0, 72);
        all.AddChild(edge);
        var head = Box<HBoxContainer>(26);
        edge.AddChild(head);
        var title = Text(T("Regionen"), 34, UiTheme.Text);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        var x = Hud.MakeButton(new Vector2(44, 44));
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        x.Icon = UiTheme.Picture("zeichen_schliessen");
        x.IconAlignment = HorizontalAlignment.Center;
        x.Pressed += Closed;
        head.AddChild(x);
        all.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });

        var body = Box<HBoxContainer>(0);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        all.AddChild(body);
        body.AddChild(_field = new Control { CustomMinimumSize = Field, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore });
        var dark = new ColorRect { Color = Hollow, MouseFilter = MouseFilterEnum.Ignore };
        _field.AddChild(dark);
        dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _field.AddChild(_wait = Text("", 22, UiTheme.Muted, false));
        _wait.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        (_wait.HorizontalAlignment, _wait.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        _field.AddChild(_names = new Names { MouseFilter = MouseFilterEnum.Ignore, Size = Field });

        body.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(2, 0), MouseFilter = MouseFilterEnum.Ignore });
        var side = Pad(24, 20, 24, 20);
        side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(_side = side);
        var right = Box<VBoxContainer>(5);
        side.AddChild(right);
        right.AddChild(_map = new LandMap { Of = this, CustomMinimumSize = new Vector2(Side, Mathf.Round(Side * 28 * RealmArt.CellH / (44 * RealmArt.CellW))) });
        right.AddChild(Pair(_name = Text("", 30, UiTheme.Text), _where = Text("", 18, UiTheme.Muted, false)));
        right.AddChild(_about = Wrap(Text("", 20, UiTheme.Text, false)));
        right.AddChild(new HSeparator());
        right.AddChild(Pair(_cities = Text("", 20, UiTheme.Text), _power = Text("", 20, UiTheme.Text)));
        right.AddChild(new HSeparator());
        right.AddChild(Pair(Text(T("Im Boden"), 20, UiTheme.Text), _mark = Text(T("heller Strich: so viel wie hier"), 18, UiTheme.Muted, false)));
        var ores = Box<VBoxContainer>(0);
        right.AddChild(ores);
        for (int i = 0; i < _ore.Length; i++)
        {
            var row = Box<HBoxContainer>(12);
            var what = Text(Catalog.Of(RegionSurvey.Kinds[i]).Name, 18, UiTheme.Muted, false);
            what.CustomMinimumSize = new Vector2(104, 0);
            row.AddChild(what);
            row.AddChild(_oreBar[i] = new DetailPanel.Gauge { CustomMinimumSize = new Vector2(0, 18), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter });
            row.AddChild(_ore[i] = Text("", 18, UiTheme.Text));
            (_ore[i].CustomMinimumSize, _ore[i].HorizontalAlignment) = (new Vector2(84, 0), HorizontalAlignment.Right);
            ores.AddChild(row);
        }
        right.AddChild(new HSeparator());
        right.AddChild(_copy = Wrap(Text("", 18, UiTheme.Muted, false)));
        right.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        right.AddChild(_note = Wrap(Text("", 18, UiTheme.Muted, false)));
        right.AddChild(_do = Hud.MakeButton(new Vector2(0, 52)));
        _do.Text = T("Hinreisen");
        _do.Pressed += () => { Closed(); Main.Travel(_picked); };
        VisibilityChanged += () => { if (!Visible) Forget(); };
        Visible = false;
    }

    // ---- Bausteine ----

    static T Box<T>(int gap) where T : BoxContainer, new() { var b = new T { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static MarginContainer Pad(int left, int top, int right, int bottom)
    {
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var (side, v) in new[] { ("left", left), ("top", top), ("right", right), ("bottom", bottom) }) m.AddThemeConstantOverride("margin_" + side, v);
        return m;
    }
    static Label Text(string text, int size, Color color, bool strong = true)
    {
        var l = new Label { Text = text, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        l.AddThemeFontOverride("font", strong ? UiTheme.SemiBold : UiTheme.Medium);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
    static Label Wrap(Label l) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l; }
    static HBoxContainer Pair(Label left, Label right)
    {
        var row = Box<HBoxContainer>(10);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(left); row.AddChild(right);
        return row;
    }

    // ---- Bedienen ----

    public void Open(int place)
    {
        (_picked, _stuck) = (place, -1);
        Visible = true;
        Refresh();
    }

    /// <summary>Malt schon einmal die Landkarte, damit sie beim ersten Öffnen da ist.</summary>
    public void Prepare()
    {
        if (_land != null || _landPainting != null || _landFailed) return;
        var (seed, climate, map) = (Sim.Regions.HomeSeed, Climates.Of(Sim.Regions.HomeBiomeId), Sim.Realm.MapOf(Layer.Country));
        _landPainting = Background.Run(() =>
        {
            var img = RealmPaint.Paint(new PlanetShape(seed, climate), map, seed, new RegionCanvas.Shrinker()).Ground;
            img.GenerateMipmaps();
            return img;
        });
    }

    /// <summary>Die Bilder sind groß, sie bleiben nur, solange man sie sieht.</summary>
    void Forget()
    {
        _known.Clear(); _here = null; _shown = null;
        if (_painting == null) _shrinkThere = null;
        _shrinkHere = null;
        _picture?.QueueFree(); _picture = null;
    }

    /// <summary>Fertig gemalt, und die gewählte Region ist zu sehen. Für Prüfläufe.</summary>
    internal bool Settled => Visible && _land != null && _painting == null && _shown != null && _shown == _known.GetValueOrDefault(_picked);
    internal int Picked => _picked;
    /// <summary>Passt alles hinein? Sonst wächst das Fenster unten aus dem Bild.</summary>
    internal bool Fits => _side.GetCombinedMinimumSize() is var least && least.X <= Window.X - Field.X && least.Y <= Field.Y;

    public override void _Process(double delta)
    {
        if (_landPainting is { IsCompleted: true } land)
        {
            _landPainting = null;
            if (land.IsFaulted) { GD.PrintErr($"Landkarte: {land.Exception}"); _landFailed = true; } // dann eben nur die Orte
            else _land = ImageTexture.CreateFromImage(land.Result);
        }
        if (_painting is { IsCompleted: true } done)
        {
            _painting = null;
            if (done.IsFaulted) { GD.PrintErr($"Region {_paintingFor}: {done.Exception}"); _failed = _paintingFor; }
            else if (Visible)
            {
                if (_known.Count >= 3) _known.Remove(_known.Keys.First(k => k != _picked)); // die älteste, jede belegt etwa 40 MB
                _known[_paintingFor] = done.Result;
                if (done.Result.Fresh is { } plan) Sim.Regions.Supply(plan, done.Result.World);
            }
            if (!Visible) _shrinkThere = null;
        }
        if (!Visible) return;
        var room = GetParent<Control>().Size;
        Size = room;
        float fit = Math.Min(1, Math.Min((room.X - 32) / Window.X, (room.Y - 32) / Window.Y));
        (_panel.Size, _panel.Scale) = (Window, new Vector2(fit, fit));
        _panel.Position = ((room - Window * fit) / 2).Round();
        Prepare();
        Paint();
        Refresh();
    }
    int _failed = -1, _stuck = -1;
    bool _landFailed;
    /// <summary>Dorthin ging die Reise nicht, das steht jetzt im Fenster.</summary>
    public void Stuck(int place) { Open(place); _stuck = place; }

    /// <summary>Immer nur eine Region auf einmal, die gewählte zuerst.</summary>
    void Paint()
    {
        if (_painting != null || _known.ContainsKey(_picked) || _failed == _picked) return;
        var (sim, place) = (Sim, _picked);
        var plan = sim.Regions.PlanOf(place);
        bool here = place == sim.Regions.Active, idle = sim.Regions.IsIdle(place);
        if (!here && !idle && plan == null) return;
        CityLook.Of(here ? sim.BiomeId : idle ? sim.Regions.Idle.First(r => r.Place == place).BiomeId : plan!.Biome.Id); // merkt sich seine Listen, das muss hier passieren
        var shrink = _shrinkThere ??= new();
        _paintingFor = place;
        _painting = Background.Run(() =>
        {
            var w = here ? sim : idle ? sim.Regions.Look(place)! : plan!.Build();
            if (idle) w.Step(); // sonst wären alle Kabel noch tot
            return new Preview(w, RegionGround.Paint(w, new LandStyle(w), shrink).ToImage(), RegionSurvey.Of(w), here || idle ? null : plan);
        });
    }

    void Show(Preview? p)
    {
        if (p == _shown) return;
        _shown = p;
        _picture?.QueueFree(); _picture = null;
        _names.World = p?.World;
        if (p == null) return;
        var size = new Vector2(p.World.Width * WorldView.TileW, p.World.Height * WorldView.TileH);
        float zoom = Math.Max(Field.X / size.X, Field.Y / size.Y);
        _picture = new RegionPicture(p.World, ImageTexture.CreateFromImage(p.Ground), _shrinkHere ??= Main.Region is { Ready: true } r ? r.Shrink : new()) { Scale = new Vector2(zoom, zoom), Position = (Field - size * zoom) / 2 };
        _field.AddChild(_picture);
        _field.MoveChild(_picture, 2);
        (_names.At, _names.Zoom) = (_picture.Position, zoom);
        _names.QueueRedraw();
    }

    // ---- Inhalt ----

    BoardMap Land => Sim.Realm.MapOf(Layer.Country);
    Place? PlaceOf(int i) => Sim.Realm[Layer.Country] is { } b && i < b.Places.Count ? b.Places[i] : null;
    static string Hectares(int cells) => T($"{cells * Units.MetersPerCell * Units.MetersPerCell / 10_000:0.0} ha");
    static readonly TextList Winds = ["Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten", "Norden", "Nordosten"];

    long _left, _leftAt = -1;
    /// <summary>Rechnet einen ganzen Tag durch, deshalb nur einmal je Sekunde.</summary>
    long IncomeIfLeft()
    {
        long second = Sim.Tick / World.TicksPerSecond;
        if (second != _leftAt) (_leftAt, _left) = (second, Sim.Regions.IncomeIfLeft);
        return _left;
    }

    void Refresh()
    {
        var (land, regions) = (Land, Sim.Regions);
        if (_picked >= land.Places.Count) _picked = regions.Active;
        var site = land.Places[_picked];
        bool here = _picked == regions.Active;
        var idle = regions.Idle.FirstOrDefault(r => r.Place == _picked);
        var plan = here || idle != null ? null : regions.PlanOf(_picked);
        var seen = _known.GetValueOrDefault(_picked);
        Show(seen);
        _wait.Text = seen != null ? "" : _failed == _picked ? T("Davon gibt es kein Bild") : T("Die Karte entsteht");
        _map.QueueRedraw();

        _name.Text = site.Title;
        var from = land.Places[regions.Active];
        var way = new Vector2(site.X - from.X, site.Y - from.Y);
        _where.Text = $"{site.Climate.Name()}, " + (here ? T("hier bist du gerade") : T($"{Math.Round(way.Length() * land.Spec.KmPerCell / 10) * 10:N0} km im {Winds[Mathf.PosMod(Mathf.RoundToInt(way.Angle() / (Mathf.Pi / 4)), 8)]}"));
        _about.Text = here ? Sim.Finale == FinaleStage.Running ? T("Gehst du jetzt, beginnt der Tag ohne Ausfall später von vorn.") : IncomeIfLeft() is > 0 and var left ? T($"Gehst du weg, bringt sie etwa {left:N0} $ pro Minute.") : T("Gehst du weg, bringt sie nichts.")  : idle != null ? idle.IncomePerMinute > 0 ? T($"Sie ruht und bringt {idle.IncomePerMinute:N0} $ pro Minute.") : T("Sie ruht und bringt nichts.") : plan!.Biome.Description;

        int count = here ? Sim.Cities.Count : idle?.Cities ?? plan!.CityCount, built = here ? Sim.Cities.Count(c => c.Built) : idle?.Built ?? 0;
        _cities.Text = plan != null ? T($"{count} Städte") : T($"{built} von {count} Städten fertig");
        IEnumerable<CityPlan>? cities = here ? Sim.Cities.Select(c => c.Plan) : plan?.Cities ?? seen?.World.Cities.Select(c => c.Plan);
        _power.Text = cities == null ? "" : Units.Power(cities.Sum(c => (double)c.GoalKw));

        _here ??= _known.GetValueOrDefault(regions.Active)?.Survey ?? RegionSurvey.Of(Sim);
        for (int i = 0; i < _ore.Length; i++)
        {
            int there = seen?.Survey.Ore[i] ?? 0; double most = Math.Max(1, Math.Max(there, _here.Ore[i]) * 1.1);
            _ore[i].Text = seen == null ? "" : there == 0 ? T("keins") : Hectares(there);
            _oreBar[i].Set(there / most, seen == null || here ? -1 : _here.Ore[i] / most);
        }
        _mark.Visible = !here;

        var place = PlaceOf(_picked);
        bool learned = Sim.Realm[Layer.Country]?.Learned.Contains(site.Climate) == true;
        _copy.Text = plan == null || place is { Copy: > 0 } ? "" : learned ? T("So eine hast du schon fertig gebaut. Auf der Landkarte kannst du sie hierher kopieren.") : T("Hier ist vieles anders. Eine fertige Region zum Kopieren hast du dafür noch nicht.");
        _copy.Visible = _copy.Text != "";

        bool can = regions.CanTravel(_picked);
        _do.Disabled = !can;
        _do.Visible = !here;
        _note.Text = _stuck == _picked ? T("Die Reise dorthin ging gerade nicht. Hier ist alles, wie es war.") : here ? "" : !can ? Sim.Realm[Layer.Country]?.Exam is ExamState.Coming or ExamState.Running ? T("Während der Prüfung geht das nicht.") : T("Sie hängt schon an deinem Netz im Land.") : idle != null ? T("Alles steht noch so da, wie du es verlassen hast.") : T("Dort fängst du neu an, mit deinem Geld, deinen Upgrades und Bauplänen. Nur umsehen geht auch.");
    }

    /// <summary>Namen der Städte auf dem Bild, darunter, was sie fertig gebaut brauchen.</summary>
    sealed partial class Names : Control
    {
        public World? World;
        public Vector2 At;
        public float Zoom;

        public override void _Draw()
        {
            if (World == null) return;
            foreach (var c in World.Cities)
            {
                var town = RegionView.RectOf(c);
                var foot = At + new Vector2(town.GetCenter().X, town.End.Y) * Zoom;
                if (foot.Y + 46 > Size.Y) foot.Y = At.Y + town.Position.Y * Zoom - 48; // unten ist kein Platz mehr
                Write(foot + new Vector2(0, 20), c.Name, UiTheme.SemiBold, 18, UiTheme.Text);
                Write(foot + new Vector2(0, 38), Units.Power(c.GoalKw), UiTheme.Medium, 16, new Color("c3c8c8"));
            }
        }

        void Write(Vector2 middle, string text, Font font, int size, Color color)
        {
            float wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            var at = new Vector2(Mathf.Clamp(middle.X - wide / 2, 8, Size.X - wide - 8), middle.Y).Round();
            DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 6, new Color(Hollow, 0.85f));
            DrawString(font, at, text, HorizontalAlignment.Left, -1, size, color);
        }
    }

    /// <summary>Die Landkarte im Kleinen. Kupfern ist, was dir gehört, Stahl, was an deinem Netz hängt, hohl, was noch wartet.</summary>
    sealed partial class LandMap : Control
    {
        public required RegionsWindow Of;
        int _over = -1;
        const float Dot = 14;

        Vector2 PointOf(int i) { var (land, p) = (Of.Land, Of.Land.Places[i]); return new Vector2((p.X + 0.5f) / land.Width, (p.Y + 0.5f) / land.Height) * Size; }
        internal Vector2 PointOnScreen(int i) => GetGlobalTransformWithCanvas() * PointOf(i);

        int Near(Vector2 at)
        {
            int best = -1; float least = 34;
            for (int i = 0; i < Of.Land.Places.Count; i++) if (PointOf(i).DistanceTo(at) is var d && d < least) (best, least) = (i, d);
            return best;
        }

        public override void _GuiInput(InputEvent ev)
        {
            if (ev is InputEventMouse m) _over = Near(m.Position);
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _over >= 0) { Of._picked = _over; Of._failed = -1; AcceptEvent(); }
            MouseDefaultCursorShape = _over >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        }
        public override void _Notification(int what) { if (what == NotificationMouseExit) _over = -1; }

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Hollow);
            if (Of._land != null) DrawTextureRect(Of._land, new Rect2(Vector2.Zero, Size), false);
            var places = Of.Land.Places;
            var taken = new List<Rect2>();
            for (int i = 0; i < places.Count; i++) taken.Add(new Rect2(PointOf(i), Vector2.Zero).Grow(Dot / 2 + 2));
            foreach (int i in Enumerable.Range(0, places.Count).OrderBy(i => i == Of._picked ? 0 : i == _over ? 1 : i == Of.Sim.Regions.Active ? 2 : 3))
            {
                var at = PointOf(i).Round();
                var p = Of.PlaceOf(i);
                bool mine = i == Of.Sim.Regions.Active || Of.Sim.Regions.IsIdle(i), wired = p is { Connected: true } or { Copy: > 0 };
                var box = new Rect2(at, Vector2.Zero).Grow(Dot / 2);
                DrawRect(box.Grow(2), Hollow);
                DrawRect(box, mine ? Copper : wired ? Steel : new Color(Hollow, 0.8f));
                if (!mine && !wired) DrawRect(box.Grow(-1), Steel, false, 2);
                if (i == Of._picked) DrawRect(box.Grow(5), UiTheme.Text, false, 2);
                else if (i == _over) DrawRect(box.Grow(5), Steel, false, 2);
                string name = places[i].Title;
                var size = new Vector2(UiTheme.SemiBold.GetStringSize(name, HorizontalAlignment.Left, -1, 16).X, 17);
                foreach (var side in new[] { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0) })
                {
                    var text = new Rect2(at + side * (size / 2 + new Vector2(Dot, Dot - 3)) - size / 2, size);
                    text.Position = new Vector2(Mathf.Clamp(text.Position.X, 3, Size.X - size.X - 3), text.Position.Y).Round();
                    if (text.Position.Y < 1 || text.End.Y > Size.Y - 1 || taken.Where((_, k) => k != i).Any(t => t.Intersects(text))) continue;
                    taken.Add(text);
                    var foot = text.Position + new Vector2(0, 14);
                    DrawStringOutline(UiTheme.SemiBold, foot, name, HorizontalAlignment.Left, -1, 16, 5, new Color(Hollow, 0.85f));
                    DrawString(UiTheme.SemiBold, foot, name, HorizontalAlignment.Left, -1, 16, i == Of._picked || i == _over ? UiTheme.Text : new Color("c3c8c8"));
                    break;
                }
            }
            DrawRect(new Rect2(Vector2.Zero, Size), Line, false, 2);
        }
    }

    /// <summary>Wo man eine Region auf der kleinen Karte anklickt, in Bildschirmpunkten. Für Prüfläufe.</summary>
    internal Vector2 PointOf(int place) => _map.PointOnScreen(place);
    internal Button Go => _do;
}
