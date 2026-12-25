using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

public static class Shapes
{
    /// <summary>Fester Zufall je Feld, damit Schmuck und Kohle immer gleich aussehen.</summary>
    public static uint Hash(int x, int y)
    {
        uint h = unchecked((uint)(x * 73856093 ^ y * 19349663));
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995);
        return h ^ h >> 15;
    }
}

/// <summary>Der Boden der ganzen Karte als ein Rechteck, der Shader malt ihn ohne Kachelraster.</summary>
public partial class Ground : ColorRect
{
    public Ground(World sim, LandStyle style)
    {
        Size = new Vector2(sim.Width * WorldView.TileW, sim.Height * WorldView.TileH);
        ZIndex = -2;
        MouseFilter = MouseFilterEnum.Ignore;
        Material = style.Material();
    }
}

/// <summary>Kohle- und Erzbrocken, Brücken, Stadtboden, Gras und Steine auf einem Stück Boden. Wird nur neu gezeichnet, wenn dort gebaut oder abgerissen wurde.</summary>
public partial class GroundChunk : Node2D
{
    public const int Size = 8;
    public required World Sim;
    public required LandStyle Style;
    public required int CellX, CellY;
    ulong _built;

    /// <summary>Bit je Feld, auf dem etwas steht.</summary>
    ulong Built()
    {
        ulong bits = 0;
        for (int i = 0; i < Size * Size; i++)
            if (!WorldView.IsFree(Sim, CellX + i % Size, CellY + i / Size)) bits |= 1ul << i;
        return bits;
    }

    /// <summary>Ruft die Welt für alles auf, was im Bild ist.</summary>
    public void Refresh()
    {
        ulong now = Built();
        if (now == _built) return;
        _built = now;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Erst alle Schatten: Öllachen ragen etwas über ihr Feld, sonst schnitten sich Nachbarn an
        for (int y = CellY; y < Mathf.Min(CellY + Size, Sim.Height); y++)
            for (int x = CellX; x < Mathf.Min(CellX + Size, Sim.Width); x++)
                if (Atlas.Fields.TryGetValue(Sim.OreAt(x, y), out var field)) Atlas.Draw(this, field.Shadows[Shapes.Hash(x, y) % 8], new Vector2(x * WorldView.TileW, y * WorldView.TileH), Colors.White);
        for (int y = CellY; y < Mathf.Min(CellY + Size, Sim.Height); y++)
            for (int x = CellX; x < Mathf.Min(CellX + Size, Sim.Width); x++)
            {
                var o = new Vector2(x * WorldView.TileW, y * WorldView.TileH);
                if (Atlas.Fields.TryGetValue(Sim.OreAt(x, y), out var field)) Atlas.Draw(this, field.Lumps[Shapes.Hash(x, y) % 8], o, Colors.White);
                else if (Sim.TerrainAt(x, y) == Terrain.Bridge) Style.DrawBridge(this, x, y, o);
                else if (Sim.At(x, y) is City city) CityGrounds.Draw(this, Sim, city, x, y, o);
                else if (WorldView.IsFree(Sim, x, y)) Style.DrawGrowth(this, x, y, o);
            }
    }
}
