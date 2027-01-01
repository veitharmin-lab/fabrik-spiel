using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Farbiger Umriss um die Strecke unter der Maus, sonst nichts: Die Mitte bleibt, wie sie ist. Die Gruppe sammelt die Bilder aller Felder,
/// der Shader macht daraus eine einzige Außenkante, deshalb gibt es an den Feldgrenzen keine Nähte.
/// </summary>
public partial class RouteOutline : CanvasGroup
{
    /// <summary>Von Veith festgelegt: Rohr blau, Band grün, Strom gelb.</summary>
    internal static Color ColorOf(EntityKind k) => new(k switch { EntityKind.Pipe => "53dfff", EntityKind.Belt => "7fff9b", _ => "ffe451" });
    /// <summary>Breite des Strichs in Bildpunkten der Grafik, weit draußen nie schmaler als so viele Punkte auf dem Schirm.</summary>
    const float Wide = 2, Least = 1.5f;

    readonly ShaderMaterial _rim = new() { Shader = GD.Load<Shader>("res://game/pixel/kontur.gdshader") };
    readonly Node2D _shape = new() { Name = "Form", TextureFilter = TextureFilterEnum.Linear };

    /// <summary>Was gerade umrandet ist.</summary>
    internal Route? Shown { get; private set; }

    /// <param name="paint">zeichnet die Strecke auf den Knoten</param>
    internal RouteOutline(System.Action<CanvasItem, Route> paint)
    {
        Material = _rim; Visible = false; (FitMargin, ClearMargin) = (12, 12);
        _shape.Material = Atlas.PixelMaterial();
        _shape.Draw += () => { if (Shown is { } r) paint(_shape, r); };
        AddChild(_shape);
    }

    internal void Show(Route? r, Color light)
    {
        Shown = r; Visible = r != null;
        if (r == null) return;
        _rim.SetShaderParameter("farbe", ColorOf(r.Kind));
        float pixel = Atlas.Scale * (GetViewport().GetScreenTransform() * GetCanvasTransform()).Scale.X;
        _rim.SetShaderParameter("breite", Vector2.One * Mathf.Max(Least, Mathf.Round(Wide * pixel)));
        _shape.QueueRedraw();
    }
}
