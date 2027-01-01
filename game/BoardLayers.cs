using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Knöpfe für die Ebenen am linken Rand, die größte oben, ganz unten die Fabrik. Was als Nächstes kommt, ist grau, was danach kommt, nur ein
/// schwarzer Umriss ohne Namen. Aufbau nach ui/ebenen, Punkt 1.
/// </summary>
public partial class BoardLayers : BoardPart
{
    static readonly Vector2 Corner = new(14, 196);
    const int Side = 52;

    /// <summary>Weg in die Fabrik. Ist nichts gesetzt, landet man in der Region und muss selbst heranzoomen.</summary>
    public Action? ToFactory;
    /// <summary>Weg zur ganzen eigenen Region, von dort sieht man sie vollständig.</summary>
    public Action? ToRegion;

    /// <param name="Layer">null = Region oder Fabrik</param>
    sealed record Step(Layer? Layer, string Name, string Picture, Button Button, TextureRect Icon, Label Label);
    readonly List<Step> _steps = new();
    readonly PanelContainer _panel = new() { Position = Corner };
    Layer? _top;

    public override void _Ready()
    {
        AddChild(_panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(box);
        for (int i = Layers.All.Count - 1; i >= 0; i--) { var l = Layers.All[i]; Add(box, l.Layer, l.Name, $"zeichen_{l.Id}", () => Ui.Map.FlyTo(l.Layer)); }
        Add(box, null, T("Region"), "zeichen_region", () => { if (ToRegion is { } go) go(); else Ui.Map.FlyTo(null); });
        Add(box, null, T("Fabrik"), "zeichen_fabrik", () => { if (ToFactory is { } go) go(); else Ui.Map.FlyTo(null); });
    }

    void Add(Container box, Layer? layer, string name, string picture, Action press)
    {
        var b = Hud.MakeButton(new Vector2(Side, Side));
        b.ToggleMode = true;
        b.ThemeTypeVariation = UiTheme.ToolButton;
        b.Name = name;
        b.Pressed += press;
        box.AddChild(b);
        var icon = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore, Texture = UiTheme.Picture(picture) };
        b.AddChild(icon);
        icon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        icon.OffsetBottom = -4; // unten sitzt die Kante des Knopfs
        var label = new Label { Text = name, ThemeTypeVariation = UiTheme.Name, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeColorOverride("font_outline_color", new Color("14181d"));
        AddChild(label);
        _steps.Add(new Step(layer, name, picture, b, icon, label));
    }

    /// <summary>Wo der Name der offenen Ebene steht, da soll kein Schild hin.</summary>
    internal Rect2? NameRect => _steps.Find(s => s.Label.Visible && s.Button.ButtonPressed) is { } on ? on.Label.GetRect() : null;

    public override void Refresh(double delta)
    {
        var top = Ui.Realm.Top!.Spec.Layer;
        if (_top != top) { _top = top; Open(top); }
        foreach (var s in _steps)
        {
            bool here = s.Layer != null && s.Layer == Ui.Layer;
            if (s.Button.ButtonPressed != here) s.Button.SetPressedNoSignal(here); // ein Klick schaltet den Knopf erst einmal selbst um
            s.Label.Visible = s.Button.Visible && (here || s.Button.IsHovered() && !(s.Layer is { } l && (int)l > (int)top + 1));
            if (!s.Label.Visible) continue;
            s.Label.Position = Corner + new Vector2(_panel.Size.X + 14, s.Button.Position.Y + 16 + (Side - s.Label.Size.Y) / 2 - 2).Round();
            if (Ui.Part<BoardForecast>().Panels.Any(r => r.Intersects(s.Label.GetRect()))) s.Label.Visible = false; // die große Vorschau reicht bis hierher
        }
    }

    /// <summary>Welche Bilder die Knöpfe zeigen, wenn diese Ebene die höchste offene ist.</summary>
    void Open(Layer top)
    {
        foreach (var s in _steps)
        {
            int above = s.Layer is { } l ? (int)l - (int)top : 0;
            s.Button.Disabled = above > 0;
            s.Icon.Texture = UiTheme.Picture(s.Picture + (above <= 0 ? "" : above == 1 ? "_grau" : "_schwarz"));
        }
    }
}
