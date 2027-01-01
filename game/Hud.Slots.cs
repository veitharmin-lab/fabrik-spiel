using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die Bauleiste nach eigenem Geschmack: Plätze leeren, drei Belegungen zum Umschalten, dazu Lieblinge im Katalog.
// Was gerade in der Leiste liegt, steht im Spielstand (World.Bar) und gewinnt beim Laden. Die Belegungen liegen in Layouts und gelten für alle Spiele.
// Geschrieben wird nur, wenn man selbst umsortiert oder umschaltet, ein geladener Stand bleibt deshalb, wie er war.
public partial class Hud
{
    public const int BarSets = 3;
    readonly Button[] _sets = new Button[BarSets];
    /// <summary>Welche Belegung gerade in der Leiste liegt.</summary>
    public int BarSet { get; private set; }
    World? _barOf;
    int _heldSlot = -1; // von diesem Platz wird gezogen, -1 = aus dem Katalog
    /// <summary>Was beim Umschalten noch gesperrt war. Es kommt auf seinen Platz, sobald es frei ist.</summary>
    EntityKind[]? _later;

    static string Board(int set) => "leiste" + (set + 1);

    /// <summary>Die gemerkte Belegung, null = noch nie benutzt. Was es nicht mehr gibt, bleibt leer.</summary>
    static EntityKind[]? Kept(int set)
    {
        if (Layouts.Of(Board(set)) is not { Count: World.BarSlots } names) return null;
        var bar = new EntityKind[World.BarSlots];
        for (int i = 0; i < bar.Length; i++) bar[i] = Enum.TryParse(names[i], out EntityKind k) && Array.Exists(Catalog.Items, o => o.Kind == k) && Array.IndexOf(bar, k, 0, i) < 0 ? k : World.Empty;
        return bar;
    }

    /// <summary>Merkt sich die Leiste, wie sie daliegt. Was nur gesperrt ist, behält in der gemerkten Belegung seinen Platz.</summary>
    /// <param name="cleared">dieser Platz wurde gerade geleert</param>
    void Keep(int cleared = -1)
    {
        var bar = Main.Sim.Bar.ToArray();
        if (Kept(BarSet) is { } old)
            for (int i = 0; i < bar.Length; i++)
                if (i != cleared && bar[i] == World.Empty && old[i] != World.Empty && Main.Sim.StateOf(old[i]) != BuildState.Free && !bar.Contains(old[i])) bar[i] = old[i];
        Layouts.Set(Board(BarSet), bar.Select(k => k == World.Empty ? "-" : $"{k}"));
    }

    void Assign(int slot, EntityKind kind)
    {
        if (Main.Sim.Do(CommandType.SetBar, slot, kind: kind) == 0) return;
        if (_later != null) _later[slot] = World.Empty;
        Keep(kind == World.Empty ? slot : -1);
    }

    /// <summary>Legt eine andere Belegung in die Leiste. Eine, die noch nie benutzt wurde, beginnt als Abbild der jetzigen.</summary>
    public void UseSet(int set)
    {
        if (set == BarSet) return;
        Keep();
        BarSet = set;
        if (Kept(set) is not { } want) { Keep(); return; }
        for (int i = 0; i < want.Length; i++)
        {
            var k = Main.Sim.StateOf(want[i]) == BuildState.Free ? want[i] : World.Empty;
            if (Main.Sim.Bar[i] != k) Main.Sim.Do(CommandType.SetBar, i, kind: k);
        }
        _later = want;
    }

    public void NextSet() => UseSet((BarSet + 1) % BarSets);

    void BuildSets(Control row)
    {
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 4);
        row.AddChild(column);
        for (int i = 0; i < BarSets; i++)
        {
            int mine = i;
            var b = _sets[i] = MakeButton(new Vector2(38, 32));
            (b.ToggleMode, b.ThemeTypeVariation) = (true, UiTheme.ToolButton);
            b.Pressed += () => UseSet(mine);
            column.AddChild(b);
            b.AddChild(new Pips { Count = i + 1, On = () => BarSet == mine, MouseFilter = Control.MouseFilterEnum.Ignore });
        }
    }

    /// <summary>Ein, zwei oder drei Punkte nebeneinander, wie auf einem Würfel.</summary>
    sealed partial class Pips : Control
    {
        public required int Count;
        public required Func<bool> On;
        bool _on;
        public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        public override void _Process(double delta) { if (On() != _on) { _on = !_on; QueueRedraw(); } }
        public override void _Draw()
        {
            const int dot = 4, gap = 4;
            var at = ((Size - new Vector2(Count * dot + (Count - 1) * gap, dot)) / 2).Round() - new Vector2(0, 2); // unten sitzt die Kante des Knopfs
            for (int i = 0; i < Count; i++) DrawRect(new Rect2(at + new Vector2(i * (dot + gap), 0), new Vector2(dot, dot)), _on ? UiTheme.Bright : UiTheme.Muted);
        }
    }

    int SetAt(Vector2 at) => Array.FindIndex(_sets, b => b.GetGlobalRect().HasPoint(at));
    string SetTip(int set) => T($"Belegung {set + 1}\n[{Settings.Label(Act.NextBar)}] schaltet weiter");

    /// <summary>Nur für Prüfläufe.</summary>
    internal Rect2 SetRect(int set) => _sets[set].GetGlobalRect();
    internal Rect2 StarRect(EntityKind k) => _cards.First(c => c.Item.Kind == k).Star.GetGlobalRect();

    /// <summary>Jedes Bild vor der Leiste.</summary>
    void UpdateSets(World sim)
    {
        if (_barOf != sim)
        {   // Neu geladen oder woanders: Es gilt die Belegung, der die Leiste am meisten gleicht
            (_barOf, _later) = (sim, null);
            BarSet = Enumerable.Range(0, BarSets).MaxBy(n => Kept(n) is { } bar ? bar.Where((k, i) => k != World.Empty && k == sim.Bar[i]).Count() : 0);
        }
        if (_later != null)
            for (int i = 0; i < _later.Length; i++)
                if (_later[i] is var k && k != World.Empty && sim.Bar[i] == World.Empty && sim.StateOf(k) == BuildState.Free && !sim.Bar.Contains(k)) sim.Do(CommandType.SetBar, i, kind: k);
        for (int i = 0; i < _sets.Length; i++) _sets[i].SetPressedNoSignal(i == BarSet);
    }

    // ---- Lieblinge im Katalog ----

    /// <summary>Die Gruppe der Lieblinge steht ganz oben, sobald es einen gibt.</summary>
    static readonly int Favorites = Catalog.Groups.Count;
    const string FavoriteBoard = "lieblinge";
    Texture2D? _star, _starEmpty;

    static bool IsFavorite(EntityKind k) => Layouts.Of(FavoriteBoard)?.Contains($"{k}") == true;
    static void ToggleFavorite(EntityKind k)
    {
        IEnumerable<string> now = Layouts.Of(FavoriteBoard) ?? [];
        Layouts.Set(FavoriteBoard, now.Contains($"{k}") ? now.Where(o => o != $"{k}") : now.Append($"{k}"));
    }

    bool InGroup(Catalog.Item item, int group) => group == Favorites ? IsFavorite(item.Kind) : item.Group == group;

    /// <summary>Der Stern oben rechts auf einer Karte. Leer erscheint er erst, wenn die Maus auf der Karte liegt.</summary>
    static Button MakeStar(Button card, EntityKind kind)
    {
        var star = new Button { Flat = true, FocusMode = Control.FocusModeEnum.None, IconAlignment = HorizontalAlignment.Center, Position = new Vector2(CardWidth - 44, 4), Size = new Vector2(36, 36) };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) star.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        star.Pressed += () => ToggleFavorite(kind);
        card.AddChild(star);
        return star;
    }

    void UpdateStar(Card c)
    {
        bool on = IsFavorite(c.Item.Kind), over = c.Star.GetGlobalRect().HasPoint(Mouse);
        c.Star.Visible = on || c.Button.GetGlobalRect().HasPoint(Mouse) && !_dragging;
        c.Star.Icon = on ? _star ??= UiTheme.Picture("zeichen_stern") : _starEmpty ??= UiTheme.Picture("zeichen_stern_leer");
        c.Star.Modulate = on || over ? Colors.White : new Color(1, 1, 1, 0.6f);
    }
}
