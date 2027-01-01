using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Bauleiste mit acht freien Plätzen und der Baukatalog, aus dem man sie füllt. Aufbau nach ui/katalog/katalog.md.
public partial class Hud
{
    static readonly Color TooExpensive = new("949b9b");
    readonly Button[] _slots = new Button[World.BarSlots];
    readonly TextureRect[] _slotPictures = new TextureRect[World.BarSlots];
    readonly List<(Label label, Act act)> _keyLabels = new();
    Button _demolish = null!, _openCatalog = null!;
    ColorRect _catalogNews = null!;

    Control _catalog = null!;
    ScrollContainer _catalogScroll = null!;
    readonly Button[] _groups = new Button[Catalog.Groups.Length];
    readonly ColorRect[] _groupNews = new ColorRect[Catalog.Groups.Length];
    readonly List<Card> _cards = new();
    int _group;
    bool _catalogOpen, _hadPlans;
    /// <summary>In welchem Zustand man ein Gebäude zuletzt im Katalog gesehen hat.</summary>
    readonly Dictionary<EntityKind, BuildState> _seen = new();

    // Ziehen: aus dem Katalog in die Leiste oder innerhalb der Leiste
    EntityKind? _held;
    Vector2 _heldFrom;
    bool _dragging;
    TextureRect _ghost = null!;

    static ColorRect Dot(Control on) { var d = new ColorRect { Color = UiTheme.Text, Size = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore }; on.AddChild(d); return d; }
    static void PlaceDot(ColorRect dot, bool visible) { dot.Visible = visible; dot.Position = new Vector2(dot.GetParent<Control>().Size.X - 16, 8); }

    readonly Dictionary<string, Texture2D> _pictures = new();
    Texture2D Icon(EntityKind k, bool gray = false)
    {
        string name = Catalog.Of(k).Icon, key = gray ? name + "_grau" : name;
        if (!_pictures.TryGetValue(key, out var t)) _pictures[key] = t = gray ? UiTheme.Gray(name) : UiTheme.Picture(name);
        return t;
    }

    static TextureRect PictureOn(Control parent)
    {
        var p = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(p);
        return p;
    }

    void BuildBar(Control root)
    {
        var bottom = Panel(root, Control.LayoutPreset.CenterBottom);
        _toolBar = (Control)bottom.GetParent().GetParent();
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 6);
        bottom.AddChild(row);

        Button Slot(Act act, Texture2D? icon, string text = "")
        {
            var b = MakeButton(new Vector2(96, 104));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Text = text;
            row.AddChild(b);
            var pic = PictureOn(b);
            pic.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            pic.OffsetTop = 6; pic.OffsetBottom = -4;
            pic.Texture = icon;
            var key = new Label { ThemeTypeVariation = UiTheme.KeyCap, MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(8, 6) };
            b.AddChild(key);
            _keyLabels.Add((key, act));
            return b;
        }
        for (int i = 0; i < _slots.Length; i++)
        {
            int mine = i;
            var b = _slots[i] = Slot(Act.Slot1 + i, null);
            _slotPictures[i] = b.GetChild<TextureRect>(0);
            b.ButtonDown += () => Hold(Main.Sim.Bar[mine]);
            b.Pressed += () => { if (!_dragging) Main.SelectSlot(mine); };
        }
        row.AddChild(new Control { CustomMinimumSize = new Vector2(14, 0) });
        _demolish = Slot(Act.Demolish, UiTheme.Picture("zeichen_abreissen"));
        _demolish.Pressed += () => Main.Select(Tool.Demolish);
        _openCatalog = Slot(Act.Catalog, null, T("\nBauen"));
        _openCatalog.Pressed += ToggleCatalog;
        _catalogNews = Dot(_openCatalog);

        _hints = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        bottom.AddChild(_hints);
    }

    /// <summary>Ein Gebäude im Katalog: Bild, Name, Preis, Werte und, solange gesperrt, was noch fehlt.</summary>
    sealed class Card
    {
        public required Catalog.Item Item;
        public required Button Button;
        public required TextureRect Picture;
        public required Label Price;
        public required GridContainer Facts;
        public required Control Lock;
        public required Label Progress;
        public required ProgressBar Bar;
        public string Shown = "";
    }

    void BuildCatalog(Control root)
    {
        var box = Panel(root, Control.LayoutPreset.TopLeft);
        _catalog = (Control)box.GetParent().GetParent();
        _catalog.CustomMinimumSize = new Vector2(826, 0); // mit Platz für den Rollbalken
        box.AddChild(Head(T("Bauen"), ToggleCatalog));
        var body = _catalogBody = new HBoxContainer { CustomMinimumSize = new Vector2(0, 300) };
        body.AddThemeConstantOverride("separation", 14);
        box.AddChild(body);
        var left = new VBoxContainer();
        left.AddThemeConstantOverride("separation", 8);
        body.AddChild(left);
        for (int g = 0; g < _groups.Length; g++)
        {
            int mine = g;
            var b = _groups[g] = MakeButton(new Vector2(172, 56));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Alignment = HorizontalAlignment.Left;
            b.Text = Catalog.Groups[g];
            b.Pressed += () => { if (_group != mine) _catalogScroll.ScrollVertical = 0; _group = mine; }; // jede Gruppe fängt oben an
            _groupNews[g] = Dot(b);
            left.AddChild(b);
        }
        var scroll = _catalogScroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 14);
        scroll.AddChild(_catalogGrid = grid);
        foreach (var item in Catalog.Items) { var card = MakeCard(item); _cards.Add(card); grid.AddChild(card.Button); }
        BuildBlueprintGroup(grid);
        box.AddChild(_catalogHint = new Label());

        _ghost = PictureOn(root);
        _ghost.Visible = false;
        _ghost.ZIndex = 1;
    }

    Card MakeCard(Catalog.Item item)
    {
        var b = MakeButton(new Vector2(286, 202));
        b.SizeFlagsVertical = Control.SizeFlags.Fill;
        b.ButtonDown += () => Hold(item.Kind);
        b.Pressed += () => { if (!_dragging && Main.Sim.StateOf(item.Kind) == BuildState.Free) { _catalogOpen = false; Main.Take(item.Kind); } };
        var pic = PictureOn(b);
        pic.Position = new Vector2(12, 10); pic.Size = new Vector2(88, 92);
        T Text<T>(T label, Vector2 at) where T : Control { label.MouseFilter = Control.MouseFilterEnum.Ignore; label.Position = at; b.AddChild(label); return label; }
        var name = Text(new Label { Text = item.Name, ThemeTypeVariation = UiTheme.Name }, new Vector2(112, 28));
        int size = 20; while (size > 15 && UiTheme.SemiBold.GetStringSize(item.Name, HorizontalAlignment.Left, -1, size).X > 162) size--; // „Grundwasserpumpe“ ragte sonst über den Rand
        if (size < 20) name.AddThemeFontSizeOverride("font_size", size);
        var price = Text(new Label(), new Vector2(112, 56));
        var facts = Text(new GridContainer { Columns = 2, Size = new Vector2(258, 0) }, new Vector2(14, 108));
        facts.AddThemeConstantOverride("v_separation", 0);
        var locked = Text(new VBoxContainer { Size = new Vector2(258, 0) }, new Vector2(14, 194));
        locked.AddChild(new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });
        var progress = new Label();
        locked.AddChild(progress);
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 16), MouseFilter = Control.MouseFilterEnum.Ignore };
        locked.AddChild(bar);
        return new Card { Item = item, Button = b, Picture = pic, Price = price, Facts = facts, Lock = locked, Progress = progress, Bar = bar };
    }

    public void ToggleCatalog()
    {
        _catalogOpen = !_catalogOpen;
        if (!_catalogOpen) return;
        _upgradesOpen = _overview.Visible = _contracts.Visible = _research.Visible = _regions.Visible = false; // beide zusammen verdecken zu viel
        Detail = null;
    }

    /// <summary>Öffnet den Katalog bei diesen Gebäuden, auch wenn sie weiter unten stehen.</summary>
    async void ShowInCatalog(params EntityKind[] kinds)
    {
        (_upgradesOpen, _catalogOpen, _group) = (false, true, Array.Find(Catalog.Items, i => i.Kind == kinds[0])!.Group);
        foreach (var k in kinds.Reverse()) // das erste zuletzt, ganz zu sehen sein muss nur das
        {
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // erst dann stehen die Karten an ihrem Platz
            if (!IsInstanceValid(this)) return;
            _catalogScroll.EnsureControlVisible(_cards.First(c => c.Item.Kind == k).Button);
        }
    }

    /// <summary>Etwas in der Leiste, das man noch nicht oder nicht mehr bauen darf, gibt es nicht. Nur Freies lässt sich ziehen.</summary>
    void Hold(EntityKind k)
    {
        if (k == World.Empty || Main.Sim.StateOf(k) != BuildState.Free) return;
        (_held, _heldFrom, _dragging) = (k, Mouse, false);
    }

    public override void _Input(InputEvent ev)
    {
        if (_held is not { } kind) return;
        if (ev is InputEventMouseMotion && !_dragging && Mouse.DistanceTo(_heldFrom) > 6)
        {
            _dragging = true;
            _ghost.Texture = Icon(kind);
            _ghost.Size = _ghost.Texture.GetSize();
        }
        if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) return;
        if (_dragging && SlotAt(Mouse) is >= 0 and var slot) Main.Sim.Do(CommandType.SetBar, slot, kind: kind);
        _held = null;
        // Der Knopf meldet sich erst nach diesem Ereignis, das Loslassen nach dem Ziehen darf nicht als Klick zählen
        Callable.From(() => _dragging = false).CallDeferred();
    }

    int SlotAt(Vector2 at) => Array.FindIndex(_slots, s => s.GetGlobalRect().HasPoint(at));

    void UpdateBar()
    {
        var sim = Main.Sim;
        int over = _dragging && _held != null ? SlotAt(Mouse) : -1;
        for (int i = 0; i < _slots.Length; i++)
        {
            var kind = sim.Bar[i];
            bool empty = kind == World.Empty;
            _slots[i].Disabled = empty && over != i;
            _slotPictures[i].Texture = empty ? null : Icon(kind);
            _slots[i].SetPressedNoSignal(_dragging ? over == i : !empty && Main.KindOf(Main.Tool) == kind);
        }
        _demolish.SetPressedNoSignal(Main.Tool == Tool.Demolish);
        _openCatalog.SetPressedNoSignal(_catalogOpen);
        _ghost.Visible = _dragging && _held != null;
        _ghost.Position = (Mouse - _ghost.Size / 2).Round();
        _hints.Visible = sim.Earned == 0; // nur bis die Stadt zum ersten Mal Strom bekommt, danach stehen die Tasten in den Einstellungen

        if (_seen.Count == 0) { foreach (var i in Catalog.Items) _seen[i.Kind] = sim.StateOf(i.Kind); _hadPlans = sim.BlueprintsFree; }
        if (sim.BlueprintsFree && !_hadPlans) _hadPlans = _plansNew = true;
        if (!sim.BlueprintsFree && _group == Catalog.Blueprints) _group = 0;
        bool any = false;
        for (int g = 0; g < _groups.Length; g++)
        {
            bool news = g == Catalog.Blueprints && _plansNew;
            _groups[g].Visible = g == Catalog.Blueprints ? sim.BlueprintsFree : Array.Exists(Catalog.Items, i => i.Group == g && sim.StateOf(i.Kind) != BuildState.Hidden);
            foreach (var i in Catalog.Items)
            {
                if (i.Group != g) continue;
                if (_catalogOpen && _group == g) _seen[i.Kind] = sim.StateOf(i.Kind);
                news |= _seen[i.Kind] != sim.StateOf(i.Kind);
            }
            PlaceDot(_groupNews[g], news);
            _groups[g].SetPressedNoSignal(g == _group);
            any |= news;
        }
        PlaceDot(_catalogNews, any);

        _catalog.Visible = _catalogOpen;
        if (!_catalogOpen) return;
        _catalog.Position = new Vector2(Math.Min(_infoPanel.GetRect().End.X + 12, _root.Size.X - _catalog.Size.X - 12), 12);
        foreach (var c in _cards) UpdateCard(c);
        UpdateBlueprints(_group == Catalog.Blueprints);
        // So hoch, wie die Gebäude es brauchen, aber nie bis über die Leiste
        float tall = Mathf.Clamp(_catalogGrid.GetCombinedMinimumSize().Y, 300, Mathf.Max(300, _root.Size.Y - 330));
        if (_catalogBody.CustomMinimumSize.Y != tall) _catalogBody.CustomMinimumSize = new Vector2(0, tall);
        if (_catalog.Size.Y > _catalog.GetCombinedMinimumSize().Y) _catalog.Size = Vector2.Zero;
        _catalogHint.Text = _group == Catalog.Blueprints ? T($"[{Settings.Label(Act.Blueprint)}] Bereich aufnehmen, [{Settings.Label(Act.Rotate)}] drehen. Was nicht passt, bleibt weg") : T("In die Leiste ziehen, oder anklicken und gleich bauen");
    }

    void UpdateCard(Card c)
    {
        var sim = Main.Sim;
        var kind = c.Item.Kind;
        var state = sim.StateOf(kind);
        c.Button.Visible = c.Item.Group == _group && state != BuildState.Hidden;
        if (!c.Button.Visible) return;
        bool free = state == BuildState.Free;
        c.Button.Disabled = !free;
        c.Picture.Texture = Icon(kind, !free);
        c.Price.Text = free ? PriceOf(kind) : T("noch gesperrt");
        c.Price.AddThemeColorOverride("font_color", free && (World.NeedsPiece(kind) ? sim.PiecesOf(kind) > 0 : sim.CostOf(kind) <= sim.Money) ? UiTheme.Text : TooExpensive);
        c.Lock.Visible = !free;
        // Was noch fehlt, bis es frei ist
        (long done, long need, string text0) = kind switch
        {
            EntityKind.Lab => (sim.Cities.Count(o => o.Connected), ResearchRules.FromCity, T("Städte am Netz: {0} von {1}")),
            EntityKind.GeneratorWorks or EntityKind.RotorWorks or EntityKind.Turbine2 => (sim.BuiltOf(EntityKind.Turbine), PartRules.TurbinesToUnlock, T("Windräder gebaut: {0} von {1}")),
            EntityKind.GridStation or EntityKind.GridTower => (sim.Cities.Count(o => o.Built), sim.Cities.Count, T("Städte fertig gebaut: {0} von {1}")),
            EntityKind.Freight => (0, 1, T("Kommt mit der Landkarte")),
            EntityKind.Column or EntityKind.MotorHall => (sim.OilBurned, OilRules.BurnedToUnlock, T("Rohöl verbrannt:")),
            _ when World.NeededFor(kind) is { } tech => (Math.Min(sim.Points, ResearchTree.Of(tech).Points), ResearchTree.Of(tech).Points, T($"Erst erforschen: {ResearchTree.Of(tech).Name}")),
            _ => (sim.CoalMined, MillRules.CoalToUnlock, ""),
        };
        c.Progress.Text = text0 is "" or [.., ':'] ? $"{(text0 == "" ? T("Kohle abgebaut:") : text0)} {Units.Filled(Math.Min(done, need), need)}" : string.Format(text0, Math.Min(done, need), need);
        c.Bar.MaxValue = need;
        c.Bar.Value = done;

        var facts = Catalog.Facts(sim, kind);
        int low = Math.Max(202, 118 + 28 * facts.Count); // Platz für alle Werte
        c.Button.CustomMinimumSize = new Vector2(286, free ? low : low + 70);
        c.Lock.Position = new Vector2(14, low - 8);
        string text = string.Join("|", facts);
        if (text == c.Shown) return;
        c.Shown = text;
        foreach (var old in c.Facts.GetChildren()) { c.Facts.RemoveChild(old); old.QueueFree(); }
        foreach (var (word, value) in facts)
        {
            c.Facts.AddChild(new Label { Text = word, MouseFilter = Control.MouseFilterEnum.Ignore });
            var v = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
            v.AddThemeColorOverride("font_color", UiTheme.Text);
            c.Facts.AddChild(v);
        }
    }
}
