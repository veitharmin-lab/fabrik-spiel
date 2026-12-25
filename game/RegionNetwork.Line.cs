using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die Fernleitung von weit oben: ein kräftiger Strich vom Umspannwerk bis über den Rand in den Nebel, denn dort warten die Nachbarn.
public partial class RegionNetwork
{
    /// <summary>So weit reicht sie in den Nebel, in Feldern.</summary>
    const float IntoFog = 46;

    IEnumerable<Entity> LineParts()
    {
        Region.World.FollowLine(); // die Fabrik wird von hier oben nicht gezeichnet, die Masten sollen trotzdem richtig stehen
        return Sim.Station is { } s ? Sim.Towers.Prepend<Entity>(s) : Sim.Towers;
    }

    void DrawLongLine()
    {
        if (Sim.Towers.Count == 0) return;
        List<Vector2> ends = [];
        foreach (var t in Sim.Towers) if (t.From != null) { ends.Add(Middle(t.From)); ends.Add(Middle(t)); }
        float width = Wide(18, 2.6f);
        var color = Sim.ExportKw > 0 ? Flowing : Dead;
        Lines(ends, Shade, width * 1.8f);
        Lines(ends, color, width);
        if (Sim.ExitTower is not { } last) return;
        var from = Middle(last);
        var to = from + new Vector2(Sim.ExitSide.Dx() * WorldView.TileW, Sim.ExitSide.Dy() * WorldView.TileH) * IntoFog;
        DrawPolylineColors([from, to], [Shade, new Color(Shade, 0)], width * 1.8f);
        DrawPolylineColors([from, to], [color, new Color(color, 0)], width);
    }
}
