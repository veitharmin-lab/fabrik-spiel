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

/// <summary>Wiese und Kohlegrund der ganzen Karte als ein Rechteck, der Shader malt es ohne Kachelraster.</summary>
public partial class Ground : ColorRect
{
    public Ground(World sim)
    {
        Size = new Vector2(sim.Width * WorldView.TileW, sim.Height * WorldView.TileH);
        ZIndex = -2;
        MouseFilter = MouseFilterEnum.Ignore;
        var coal = Image.CreateEmpty(sim.Width, sim.Height, false, Image.Format.R8);
        for (int y = 0; y < sim.Height; y++)
            for (int x = 0; x < sim.Width; x++)
                if (sim.HasCoal(x, y)) coal.SetPixel(x, y, Colors.White);
        var mat = new ShaderMaterial { Shader = Atlas.GroundShader() };
        mat.SetShaderParameter("kohle", ImageTexture.CreateFromImage(coal));
        mat.SetShaderParameter("karte", new Vector2(sim.Width, sim.Height));
        Material = mat;
    }
}

/// <summary>Kohlebrocken, Gras und Steine auf einem Stück Boden. Wird nur neu gezeichnet, wenn dort gebaut oder abgerissen wurde.</summary>
public partial class GroundChunk : Node2D
{
    public const int Size = 8;
    public required World Sim;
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

    public override void _Process(double delta)
    {
        ulong now = Built();
        if (now == _built) return;
        _built = now;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int y = CellY; y < Mathf.Min(CellY + Size, Sim.Height); y++)
            for (int x = CellX; x < Mathf.Min(CellX + Size, Sim.Width); x++)
            {
                uint r = Shapes.Hash(x, y);
                var o = new Vector2(x * WorldView.TileW, y * WorldView.TileH);
                if (Sim.HasCoal(x, y))
                {
                    int i = (int)(r % 8);
                    Atlas.Draw(this, Atlas.OreShadow[i], o, Colors.White);
                    Atlas.Draw(this, Atlas.Ore[i], o, Colors.White);
                }
                else if (WorldView.IsFree(Sim, x, y))
                {
                    if (r % 100 < 30) Atlas.Draw(this, Atlas.Grass[r / 100 % 6], o, Colors.White);
                    else if (r % 100 < 33)
                    {
                        uint i = r / 100 % 3;
                        Atlas.Draw(this, Atlas.StoneShadow[i], o, Colors.White);
                        Atlas.Draw(this, Atlas.Stone[i], o, Colors.White);
                    }
                }
            }
    }
}
