using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Zeigt Level und Vorteil an der Stadt selbst. Bisher nur für die Rechenstadt: ein Funkturm in der Sprache des Labors auf ihrer ersten Halle,
/// mit jedem Level ab dem zweiten ein Stockwerk höher. Sein Licht brennt, solange die Stadt den Laboren hilft. Bilder: tools/bilder/werk/wahrzeichen.js.
/// </summary>
public readonly record struct CityLandmark(Vector2 At, Sprite Tower, Sprite Shadow, Sprite? Light)
{
    const int Storeys = 14;
    static readonly Sprite[] Towers = Pictures(""), Shadows = Pictures("_schatten"), Lights = Pictures("_licht");
    static Sprite[] Pictures(string end) => Enumerable.Range(1, Storeys).Select(n => Atlas.Named($"rechenturm_{n}{end}")).ToArray();

    /// <summary>Das Wahrzeichen auf diesem Baufeld, null = hier steht keins.</summary>
    public static CityLandmark? On(World w, CityPart p)
    {
        var c = p.City;
        if (p.Lot < 0 || c.Perk != CityPerk.Labs || c.Floors(p.Lot) == 0 || w.PerkPercent(c, c.Level) == 0) return null;
        if (c.Layout.Lots[p.Lot].Kind != "rechenhalle" || c.Layout.Lots.FindIndex(l => l.Kind == "rechenhalle") != p.Lot) return null;
        // Mitten auf dem vordersten oder linken Teil der Halle, der steht ab dem ersten Stockwerk
        var at = p.Origin + new Vector2(p.W == 2 ? WorldView.TileW / 2 : 0, p.H * WorldView.TileH - 88);
        int n = System.Math.Min(c.Level - 1, Storeys) - 1;
        return new(at, Towers[n], Shadows[n], c.Connected && c.Lit ? Lights[n] : null);
    }
}

public partial class WorldView
{
    void DrawLandmark(CityPart p)
    {
        if (CityLandmark.On(Sim, p) is not { } mark) return;
        Pic(mark.Shadow, mark.At); Pic(mark.Tower, mark.At);
        if (mark.Light is { } light) Pic(light, mark.At, _daylight.Bright);
    }
}
