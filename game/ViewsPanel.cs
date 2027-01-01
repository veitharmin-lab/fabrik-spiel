using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Die drei Ansichten der oberen Leiste: eine wählen, Anzeigen an- und abwählen, umsortieren. Jede Änderung ist oben sofort zu sehen.</summary>
public sealed partial class ViewsPanel : PanelContainer
{
    public required Func<World> Game;
    public required Action Closed;
    readonly Button[] _tabs = new Button[Readouts.Views];
    readonly VBoxContainer _list = new();
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    readonly Label _key = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
    string _built = "";

    public override void _Ready()
    {
        Visible = false;
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 2);
        AddChild(margin);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        margin.AddChild(box);
        box.AddChild(Hud.Head(T("Anzeigen oben"), Closed));
        var tabs = new HBoxContainer();
        box.AddChild(tabs);
        for (int i = 0; i < _tabs.Length; i++)
        {
            int mine = i;
            var b = _tabs[i] = Hud.MakeButton(new Vector2(0, 44));
            (b.ToggleMode, b.ThemeTypeVariation, b.SizeFlagsHorizontal, b.Text) = (true, UiTheme.ToolButton, SizeFlags.ExpandFill, T($"Ansicht {Readouts.ViewName(i)}"));
            b.Pressed += () => Readouts.View = mine;
            tabs.AddChild(b);
        }
        _list.AddThemeConstantOverride("separation", 4);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll.AddChild(_list);
        box.AddChild(_scroll);
        var foot = new HBoxContainer();
        box.AddChild(foot);
        foot.AddChild(_key);
        var reset = Hud.MakeButton(new Vector2(150, 40));
        reset.Text = T("Wie am Anfang");
        reset.Pressed += () => Readouts.Choose(Readouts.View, null);
        foot.AddChild(reset);
    }

    /// <summary>Jedes Bild, solange es offen ist. Neu gebaut wird nur, wenn sich etwas geändert hat.</summary>
    /// <param name="tall">so hoch darf es werden</param>
    public void Refresh(float tall)
    {
        var sim = Game();
        for (int i = 0; i < _tabs.Length; i++) _tabs[i].SetPressedNoSignal(i == Readouts.View);
        _key.Text = T($"[{Settings.Label(Act.NextView)}] schaltet weiter");
        var there = Readouts.All.Where(r => r.Exists(sim)).ToList();
        string state = $"{Layouts.Version} {string.Join(',', there.Select(r => r.Id))}";
        if (state != _built) { _built = state; Build(there); }
        float whole = _list.GetCombinedMinimumSize().Y, chrome = GetCombinedMinimumSize().Y - _scroll.CustomMinimumSize.Y;
        float rows = Math.Clamp(whole, 120, Math.Max(120, tall - chrome));
        if (_scroll.CustomMinimumSize.Y != rows) _scroll.CustomMinimumSize = new Vector2(0, rows);
        if (Size != GetCombinedMinimumSize()) Size = GetCombinedMinimumSize();
    }

    void Build(List<Readouts.Readout> there)
    {
        foreach (var old in _list.GetChildren()) { _list.RemoveChild(old); old.QueueFree(); }
        int view = Readouts.View;
        var chosen = Readouts.Chosen(view); // auch was es noch nicht gibt, behält seinen Platz
        var shown = chosen.Where(id => there.Exists(r => r.Id == id)).ToList();
        foreach (string id in shown.Concat(there.Select(r => r.Id).Except(shown)))
        {
            var what = Readouts.Of(id)!;
            int at = shown.IndexOf(id);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            var b = Hud.MakeButton(new Vector2(0, 42));
            (b.ToggleMode, b.ButtonPressed, b.ThemeTypeVariation, b.Alignment, b.SizeFlagsHorizontal) = (true, at >= 0, UiTheme.ToolButton, HorizontalAlignment.Left, SizeFlags.ExpandFill);
            (b.Icon, b.Text) = (UiTheme.Picture(what.Sign, 13, 11), what.Name);
            b.Pressed += () => Readouts.Choose(view, at >= 0 ? chosen.Where(o => o != id) : chosen.Append(id));
            row.AddChild(b);
            row.AddChild(Move("zeichen_hoch", at > 0 ? shown[at - 1] : null));
            row.AddChild(Move("zeichen_runter", at >= 0 && at < shown.Count - 1 ? shown[at + 1] : null));
            _list.AddChild(row);

            Button Move(string sign, string? other)
            {
                var m = Hud.MakeButton(new Vector2(42, 42));
                (m.Icon, m.IconAlignment, m.Disabled) = (UiTheme.Picture(sign), HorizontalAlignment.Center, other == null);
                if (other != null) m.Pressed += () => Readouts.Choose(view, chosen.Select(o => o == id ? other : o == other ? id : o));
                return m;
            }
        }
    }
}
