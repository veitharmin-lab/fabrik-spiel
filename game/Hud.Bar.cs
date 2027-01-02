using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Bauleiste mit acht freien Plätzen und der Baukatalog, aus dem man sie füllt. Aufbau nach ui/katalog/katalog.md. Belegungen und Lieblinge: Hud.Slots.cs.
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
    readonly Button[] _groups = new Button[Catalog.Groups.Length + 1]; // die letzte sind die Lieblinge
    readonly ColorRect[] _groupNews = new ColorRect[Catalog.Groups.Length + 1];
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
    static void PlaceDot(ColorRect dot, bool visible) { dot.Visible = visible; float wide = dot.GetParent<Control>().Size.X; dot.Position = wide > 70 ? new Vector2(wide - 16, 8) : new Vector2(wide - 10, 2); } // neben dem Zeichen steht dort die Taste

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
        BuildSets(row);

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
            b.ButtonDown += () => Hold(Main.Sim.Bar[mine], mine);
            b.Pressed += () => { if (!_dragging) Main.SelectSlot(mine); };
        }
        row.AddChild(new Control { CustomMinimumSize = new Vector2(14, 0) });
        _demolish = Slot(Act.Demolish, UiTheme.Picture("zeichen_abreissen"));
        _demolish.Pressed += () => Main.Select(Tool.Demolish);
        _openCatalog = Slot(Act.Catalog, UiTheme.Picture("zeichen_bauen"), T("\nBauen"));
        _openCatalog.GetChild<TextureRect>(0).OffsetBottom = -28; // über dem Wort
        _openCatalog.Pressed += ToggleCatalog;
        _catalogNews = Dot(_openCatalog);

        _hints = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        bottom.AddChild(_hints);
    }

    /// <summary>Ein Gebäude im Katalog: Name, Bild mit der wichtigsten Wirkung und den Kosten, darunter weitere Werte und, solange gesperrt, was noch fehlt.</summary>
    sealed class Card
    {
        public required Catalog.Item Item;
        public required Button Button;
        public required TextureRect Picture;
        public required Label Effect;
        public required UiBlocks.CostTag Cost;
        public required VBoxContainer Body;
        public required GridContainer Facts;
        public required UiBlocks.NeedRow Need;
        public required Button Star, Book;
        public string Shown = "";
    }

    void BuildCatalog(Control root)
    {
        var box = Panel(root, Control.LayoutPreset.TopLeft);
        _catalog = (Control)box.GetParent().GetParent();
        _catalog.CustomMinimumSize = new Vector2(654 + GroupWidth, 0); // mit Platz für den Rollbalken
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
            var b = _groups[g] = MakeButton(new Vector2(GroupWidth, 56));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Alignment = HorizontalAlignment.Left;
            b.Text = g == Favorites ? T("Lieblinge") : Catalog.Groups[g];
            b.Icon = UiTheme.Picture(g < GroupSigns.Length ? GroupSigns[g] : "zeichen_stern", 12, 10);
            b.Pressed += () => { if (_group != mine) _catalogScroll.ScrollVertical = 0; _group = mine; }; // jede Gruppe fängt oben an
            _groupNews[g] = Dot(b);
            left.AddChild(b);
        }
        left.MoveChild(_groups[Favorites], 0);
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

    const int CardWidth = 286, CardTop = 148, GroupWidth = 190, SignsFrom = CardWidth - 76; // ab hier liegen beim Draufzeigen Buch und Stern
    static readonly string[] GroupSigns = ["zeichen_rohstoffe", "zeichen_strom", "zeichen_werk", "zeichen_verbindung", "zeichen_forschung", "zeichen_bauplan"];

    Card MakeCard(Catalog.Item item)
    {
        var b = MakeButton(new Vector2(CardWidth, 202));
        b.SizeFlagsVertical = Control.SizeFlags.Fill;
        b.ButtonDown += () => Hold(item.Kind);
        b.Pressed += () => { if (!_dragging && Main.Sim.StateOf(item.Kind) == BuildState.Free) { _catalogOpen = false; Main.Take(item.Kind); } };
        T Put<T>(T c, Vector2 at, Vector2 size) where T : Control { c.MouseFilter = Control.MouseFilterEnum.Ignore; (c.Position, c.Size) = (at, size); b.AddChild(c); return c; }
        var name = Put(new Label { Text = item.Name, ThemeTypeVariation = UiTheme.Title }, new Vector2(14, 8), new Vector2(226, 0));
        int letters = 24; while (UiTheme.SemiBold.GetStringSize(item.Name, HorizontalAlignment.Left, -1, letters).X > SignsFrom - 14) letters--; // ein langer Name wird etwas kleiner, sonst läge das Buch darauf
        name.AddThemeFontSizeOverride("font_size", letters);
        var pic = Put(new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered }, new Vector2(12, 48), new Vector2(88, 92));
        // Rechts neben dem Bild: oben, was es bringt, unten bündig mit dem Bild, was es kostet
        var side = Put(new VBoxContainer(), new Vector2(112, 46), new Vector2(162, 94));
        side.AddThemeConstantOverride("separation", 4);
        var effect = new Label { ThemeTypeVariation = UiTheme.Effect, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        side.AddChild(effect);
        var cost = new UiBlocks.CostTag();
        side.AddChild(cost);
        var body = Put(new VBoxContainer(), new Vector2(14, CardTop), new Vector2(258, 0));
        body.AddThemeConstantOverride("separation", 8);
        var facts = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
        facts.AddThemeConstantOverride("v_separation", 0);
        body.AddChild(facts);
        var need = new UiBlocks.NeedRow();
        body.AddChild(need);
        return new Card { Item = item, Button = b, Picture = pic, Effect = effect, Cost = cost, Body = body, Facts = facts, Need = need, Star = MakeStar(b, item.Kind), Book = MakeBook(b, item.Kind) };
    }

    public void ToggleCatalog() => _catalogOpen = !_catalogOpen;

    /// <summary>Öffnet den Katalog bei diesen Gebäuden, auch wenn sie weiter unten stehen.</summary>
    async void ShowInCatalog(params EntityKind[] kinds)
    {
        (_catalogOpen, _group) = (true, Array.Find(Catalog.Items, i => i.Kind == kinds[0])!.Group);
        foreach (var k in kinds.Reverse()) // das erste zuletzt, ganz zu sehen sein muss nur das
        {
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // erst dann stehen die Karten an ihrem Platz
            if (!IsInstanceValid(this)) return;
            _catalogScroll.EnsureControlVisible(_cards.First(c => c.Item.Kind == k).Button);
        }
    }

    /// <summary>Aus dem Katalog lässt sich nur Freies ziehen. In der Leiste kann nach einer Reise auch Gesperrtes liegen, das darf man herausnehmen.</summary>
    /// <param name="slot">der Platz in der Leiste, von dem es kommt. Daneben losgelassen, ist er leer</param>
    void Hold(EntityKind k, int slot = -1)
    {
        if (k == World.Empty || slot < 0 && Main.Sim.StateOf(k) != BuildState.Free) return;
        (_held, _heldFrom, _heldSlot, _dragging) = (k, Mouse, slot, false);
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
        if (_dragging && SlotAt(Mouse) is >= 0 and var slot) Assign(slot, kind);
        else if (Leaving) Assign(_heldSlot, World.Empty);
        _held = null;
        // Der Knopf meldet sich erst nach diesem Ereignis, das Loslassen nach dem Ziehen darf nicht als Klick zählen
        Callable.From(() => _dragging = false).CallDeferred();
    }

    /// <summary>Aus der Leiste herausgezogen: Loslassen leert den Platz.</summary>
    bool Leaving => _dragging && _held != null && _heldSlot >= 0 && !_toolBar.GetGlobalRect().HasPoint(Mouse);

    int SlotAt(Vector2 at) => Array.FindIndex(_slots, s => s.GetGlobalRect().HasPoint(at));

    void UpdateBar()
    {
        var sim = Main.Sim;
        UpdateSets(sim);
        int over = _dragging && _held != null ? SlotAt(Mouse) : -1;
        for (int i = 0; i < _slots.Length; i++)
        {
            var kind = sim.Bar[i];
            bool empty = kind == World.Empty;
            _slots[i].Disabled = empty && over != i;
            _slotPictures[i].Texture = empty ? null : Icon(kind, gray: sim.StateOf(kind) != BuildState.Free); // nach einer Reise kann etwas wieder gesperrt sein, der Platz bleibt ihm
            _slots[i].SetPressedNoSignal(_dragging ? over == i : !empty && Main.KindOf(Main.Tool) == kind);
        }
        _demolish.SetPressedNoSignal(Main.Tool == Tool.Demolish);
        _openCatalog.SetPressedNoSignal(_catalogOpen);
        _ghost.Visible = _dragging && _held != null;
        _ghost.Position = (Mouse - _ghost.Size / 2).Round();
        _ghost.Modulate = Leaving ? new Color(1, 1, 1, 0.4f) : Colors.White; // verblasst, weil der Platz gleich leer ist
        _hints.Visible = sim.Earned == 0; // nur bis die Stadt zum ersten Mal Strom bekommt, danach stehen die Tasten in den Einstellungen

        if (_seen.Count == 0) { foreach (var i in Catalog.Items) _seen[i.Kind] = sim.StateOf(i.Kind); _hadPlans = sim.BlueprintsFree; }
        if (sim.BlueprintsFree && !_hadPlans) _hadPlans = _plansNew = true;
        if (!sim.BlueprintsFree && _group == Catalog.Blueprints) _group = 0;
        bool any = false;
        for (int g = 0; g < _groups.Length; g++)
        {
            bool news = g == Catalog.Blueprints && _plansNew;
            _groups[g].Visible = g == Catalog.Blueprints ? sim.BlueprintsFree : Array.Exists(Catalog.Items, i => InGroup(i, g) && sim.StateOf(i.Kind) != BuildState.Hidden);
            foreach (var i in Catalog.Items)
            {
                if (!InGroup(i, g)) continue;
                if (_catalogOpen && _group == g) _seen[i.Kind] = sim.StateOf(i.Kind);
                news |= g != Favorites && _seen[i.Kind] != sim.StateOf(i.Kind);
            }
            PlaceDot(_groupNews[g], news);
            if (g == Favorites && _group == g && !_groups[g].Visible) _group = 0; // der letzte ist gerade keiner mehr
            _groups[g].SetPressedNoSignal(g == _group);
            any |= news;
        }
        PlaceDot(_catalogNews, any);

        _catalog.Visible = _catalogOpen;
        if (!_catalogOpen) return;
        _catalog.Position = new Vector2(12, _infoPanel.GetRect().End.Y + 8).Round();
        foreach (var c in _cards) UpdateCard(c);
        UpdateBlueprints(_group == Catalog.Blueprints);
        // So hoch, wie die Gebäude es brauchen, aber nie bis über die Leiste
        float frame = _catalog.GetCombinedMinimumSize().Y - _catalogBody.CustomMinimumSize.Y, room = _toolBar.Position.Y - 8 - _catalog.Position.Y - frame;
        float tall = Mathf.Round(Mathf.Clamp(_catalogGrid.GetCombinedMinimumSize().Y, Mathf.Min(300, room), Mathf.Max(210, room)));
        int shown = _groups.Count(b => b.Visible);
        float each = Mathf.Floor(Mathf.Clamp((tall - 8 * (shown - 1)) / shown, 34, 56)); // wird es eng, rücken die Gruppen zusammen
        foreach (var b in _groups) if (b.CustomMinimumSize.Y != each) b.CustomMinimumSize = new Vector2(GroupWidth, each);
        if (_catalogBody.CustomMinimumSize.Y != tall) _catalogBody.CustomMinimumSize = new Vector2(0, tall);
        if (_catalog.Size.Y > _catalog.GetCombinedMinimumSize().Y) _catalog.Size = Vector2.Zero;
        _catalogHint.Text = _group == Catalog.Blueprints ? T($"[{Settings.Label(Act.Blueprint)}] Bereich aufnehmen, [{Settings.Label(Act.Rotate)}] drehen. Was nicht passt, bleibt weg") : T("Anklicken baut gleich. In die Leiste ziehen belegt einen Platz, herausziehen leert ihn");
    }

    /// <summary>Zwischen Zahl und Einheit bricht keine Zeile um, auch nicht hinter dem Schrägstrich in „kg/s“ (dafür steht dort U+2060).</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"(?<=\d) (?=\S)")] private static partial System.Text.RegularExpressions.Regex NumberWithUnit();

    void UpdateCard(Card c)
    {
        var sim = Main.Sim;
        var kind = c.Item.Kind;
        var state = sim.StateOf(kind);
        c.Button.Visible = InGroup(c.Item, _group) && state != BuildState.Hidden;
        if (!c.Button.Visible) return;
        UpdateSigns(c);
        bool free = state == BuildState.Free;
        c.Button.Disabled = !free;
        c.Picture.Texture = Icon(kind, !free);
        bool piece = World.NeedsPiece(kind);
        c.Cost.Visible = free || !piece; // wie viele fertig dastehen, zählt erst, wenn man sie aufstellen darf
        c.Cost.Set(PriceOf(kind), piece ? sim.PiecesOf(kind) > 0 : sim.CostOf(kind) <= sim.Money, piece ? UiBlocks.CostTag.Stock : UiBlocks.CostTag.Money);
        c.Need.Visible = !free;
        if (!free) { var (done, need, _) = Missing(sim, kind); c.Need.Set(MissingText(sim, kind), false, done, need); }

        var facts = Catalog.Facts(sim, kind);
        float tall = Math.Max(202, CardTop + c.Body.GetCombinedMinimumSize().Y + 18);
        if (c.Button.CustomMinimumSize.Y != tall) c.Button.CustomMinimumSize = new Vector2(CardWidth, tall);
        string text = string.Join("|", facts);
        if (text == c.Shown) return;
        c.Shown = text;
        foreach (var old in c.Facts.GetChildren()) { c.Facts.RemoveChild(old); old.QueueFree(); }
        c.Effect.Text = facts.Count > 0 ? $"{char.ToUpper(facts[0].word[0])}{facts[0].word[1..]} {NumberWithUnit().Replace(facts[0].value, "\u00A0").Replace("/", "/\u2060")}" : ""; // der erste Wert ist immer, wofür man es baut
        c.Facts.Visible = facts.Count > 1;
        foreach (var (word, value) in facts.Skip(1))
        {
            c.Facts.AddChild(new Label { Text = word, MouseFilter = Control.MouseFilterEnum.Ignore });
            var v = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
            v.AddThemeColorOverride("font_color", UiTheme.Text);
            c.Facts.AddChild(v);
        }
    }

    /// <summary>Was noch fehlt, bis es frei ist: wie viel davon geschafft ist, wie viel es braucht, und der Satz dazu.</summary>
    static (long done, long need, string text) Missing(World sim, EntityKind kind) => kind switch
    {
        EntityKind.Lab => (sim.Cities.Count(o => o.Connected), ResearchRules.FromCity, T("Städte am Netz: {0} von {1}")),
        EntityKind.GeneratorWorks or EntityKind.RotorWorks or EntityKind.Turbine2 => (sim.BuiltOf(EntityKind.Turbine), PartRules.TurbinesToUnlock, T("Windräder gebaut: {0} von {1}")),
        EntityKind.GridStation or EntityKind.GridTower => (sim.Cities.Count(o => o.Built), sim.Cities.Count, T("Städte fertig gebaut: {0} von {1}")),
        EntityKind.Freight => (0, 1, T("Kommt mit der Landkarte")),
        EntityKind.Column or EntityKind.MotorHall => (sim.OilBurned, OilRules.BurnedToUnlock, T("Rohöl verbrannt:")),
        _ when World.NeededFor(kind) is { } tech => (Math.Min(sim.Points, ResearchTree.Of(tech).Points), ResearchTree.Of(tech).Points, T($"Erst erforschen: {ResearchTree.Of(tech).Name}")),
        _ => (sim.CoalMined, MillRules.CoalToUnlock, ""),
    };

    static string MissingText(World sim, EntityKind kind)
    {
        var (done, need, text) = Missing(sim, kind);
        return text is "" or [.., ':'] ? $"{(text == "" ? T("Kohle abgebaut:") : text)} {Units.Filled(Math.Min(done, need), need)}" : string.Format(text, Math.Min(done, need), need);
    }
}
