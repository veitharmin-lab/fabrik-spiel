using System;
using System.Linq;
using Fabrik.Sim;
using Fabrik.Testlabor;
using Godot;

namespace Fabrik;

/// <summary>Auswahl des Testlabors: links die Vorlagen, rechts die Testfrage und der Start, darunter angefangene Partien. Kommt statt des Startbildschirms bei --labor.</summary>
public sealed partial class TestlabScreen : CanvasLayer
{
    /// <summary>Zeigt diesen Bildschirm neu, nach dem Wechsel der Sprache.</summary>
    public required Action Again;
    /// <summary>Die Partie ist gewählt (<see cref="Testlab.Current"/>), jetzt soll sie anfangen.</summary>
    public required Action Play;
    static string _last = "gebunden"; // nach einer Partie steht man wieder bei ihrer Vorlage
    internal LabEntry? Chosen { get; private set; }
    Label _title = null!, _question = null!, _before = null!, _fault = null!;
    LineEdit _money = null!, _name = null!;

    public override void _Ready()
    {
        AddChild(new StartPicture());
        var room = new Control { Theme = UiTheme.Shared, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(room);
        room.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Both };
        room.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 10);
        panel.AddChild(margin);
        var all = Column(margin, 12);

        var head = new HBoxContainer();
        all.AddChild(head);
        head.AddChild(new Label { Text = T("Testlabor"), ThemeTypeVariation = UiTheme.Title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var other = Languages.All[Languages.Current == Fabrik.Sim.Language.German ? 1 : 0];
        head.AddChild(Key(other.Name, 110, () => { Settings.SetLanguage(other.Language); Again(); }));
        head.AddChild(Key(T("Spiel beenden"), 150, () => GetTree().Quit()));
        if (Testlab.Catalog is not { } lab) { all.AddChild(Text(T("Hier liegen keine Vorlagen. Der Ordner „testlabor“ muss neben dem Programm liegen."), 600)); return; }

        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 28);
        all.AddChild(sides);

        // Links die Vorlagen nach Gruppen
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(430, 690) };
        sides.AddChild(scroll);
        var list = Column(scroll, 4); list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var group = new ButtonGroup();
        foreach (var (id, name) in lab.Groups)
        {
            list.AddChild(new Label { Text = name.ToString() });
            foreach (var e in lab.Entries.Where(e => e.Gruppe == id))
            {
                var b = Key(e.Titel.ToString(), 400, () => Choose(e));
                (b.ThemeTypeVariation, b.ToggleMode, b.ButtonGroup, b.Alignment, b.Name) = (UiTheme.ToolButton, true, group, HorizontalAlignment.Left, e.Id);
                b.ButtonPressed = e.Id == _last;
                list.AddChild(b);
            }
        }

        // Rechts, was man damit prüft
        const float wide = 560;
        var right = Column(sides, 10); right.CustomMinimumSize = new Vector2(wide, 0);
        right.AddChild(_title = new Label { ThemeTypeVariation = UiTheme.Name });
        right.AddChild(_question = Text("", wide, 78));
        right.AddChild(_before = Text("", wide, 52));
        LineEdit Field(string name, string hint)
        {
            var row = new HBoxContainer(); right.AddChild(row);
            row.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(120, 0) });
            var edit = new LineEdit { PlaceholderText = hint, MaxLength = 40, CustomMinimumSize = new Vector2(0, 42), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddChild(edit); return edit;
        }
        _money = Field(T("Budget in $"), T("leer lassen = wie in der Vorlage"));
        _name = Field(T("Name"), T("leer lassen = Name der Vorlage"));
        var go = Key(T("Neue Testpartie starten"), wide, Start); go.Name = "Start";
        right.AddChild(go);
        right.AddChild(_fault = Text("", wide, 26));
        _fault.AddThemeColorOverride("font_color", Chart.Warning);
        right.AddChild(new HSeparator());
        right.AddChild(new Label { Text = T("Angefangene Partien") });
        var games = Testlab.Saved();
        if (games.Count == 0) right.AddChild(Text(T("Noch keine. Jede Partie speichert für sich, dein gewöhnliches Spiel bleibt unberührt."), wide));
        else
        {
            var past = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            right.AddChild(past);
            var rows = Column(past, 4); rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            foreach (var g in games.Take(30))
            {
                var b = Key($"{Units.Day(g.Begun)} · {Testlab.NameOf(g)}", wide - 30, () => { _last = g.Template; Testlab.Open(g); Play(); });
                (b.Alignment, b.ClipText) = (HorizontalAlignment.Left, true);
                rows.AddChild(b);
            }
        }
        Choose(lab.Find(_last) ?? lab.Entries[0]);
    }

    void Choose(LabEntry e)
    {
        Chosen = e; _last = e.Id; _fault.Text = "";
        _title.Text = e.Titel.ToString();
        _question.Text = e.Frage.ToString();
        _before.Text = Testlab.Saved().FirstOrDefault(g => g.Template == e.Id && g.Result != null)?.Result is { } r ? T($"Zuletzt: {r.Money:N0} $ nach {r.Seconds} Sekunden") + (r.Contracts > 0 ? T($", davon aus Verträgen {r.Contracts:N0} $") : "") + (r.Fines > 0 ? T($", Strafen {r.Fines:N0} $") : "")
            : e.Halt is { } s ? T($"Hält nach {s} Sekunden Spielzeit an und merkt sich das Ergebnis.") : "";
    }

    internal void Start()
    {
        if (Chosen is not { } e) return;
        string digits = new([.. _money.Text.Where(c => !char.IsWhiteSpace(c) && c is not ('.' or ',' or '$'))]);
        long money = 0;
        if (digits != "" && (!long.TryParse(digits, out money) || money is < 0 or > 10_000_000_000)) { _fault.Text = T("Budget: ganze Dollar, höchstens 10 Milliarden"); return; }
        try { Testlab.Open(Testlab.Begin(e, digits == "" ? null : money, null, _name.Text)); }
        catch (Exception x) when (x is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { GD.PrintErr($"Testpartie: {x}"); _fault.Text = T("Die Partie ließ sich nicht anlegen. Ist noch Platz auf dem Datenträger?"); return; }
        Play();
    }

    static VBoxContainer Column(Control parent, int gap) { var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", gap); parent.AddChild(box); return box; }
    static Label Text(string text, float width, float height = 0) => new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(width, height) };
    static Button Key(string text, float width, Action pressed) { var b = Hud.MakeButton(new Vector2(width, 42)); b.Text = text; b.Pressed += pressed; return b; }
}
