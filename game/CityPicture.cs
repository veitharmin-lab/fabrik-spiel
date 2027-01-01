using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Eine Stadt, wie sie gerade dasteht: dieselben Häuser und Lichter wie auf der Karte, nur ohne Landschaft. Oder nur ihr Wahrzeichen.</summary>
public partial class CityPicture : Control
{
    World? _world;
    City? _city;
    List<CityPart> _parts = [];
    /// <summary>Nur das größte Gebäude, fertig gebaut.</summary>
    public bool Landmark;
    double _age;

    public CityPicture()
    {
        Material = Atlas.PixelMaterial();
        TextureFilter = TextureFilterEnum.Linear; // der Shader macht daraus scharfe Pixel
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Show(World w, City c)
    {
        if (_city == c) return;
        (_world, _city) = (w, c);
        _parts = CityPart.Of(w, c).OrderBy(p => p.Front).ToList();
        QueueRedraw();
    }

    public override void _Process(double delta) { if ((_age += delta) > 0.5 && IsVisibleInTree()) { _age = 0; QueueRedraw(); } }

    public override void _Draw()
    {
        if (_world == null || _city == null) return;
        const float tw = WorldView.TileW, th = WorldView.TileH;
        if (Landmark)
        {
            var best = _parts.Where(p => p.Lot >= 0).MaxBy(p => p.W * p.H * 10 + p.Body.Length)!;
            var body = best.Body[^1];
            var size = body.Source.Size * Atlas.Scale;
            float fit = Math.Min(Size.X / size.X, Size.Y / size.Y);
            DrawSetTransform((Size - size * fit) / 2, 0, new Vector2(fit, fit));
            Atlas.Draw(this, body, -body.Offset, Colors.White);
            return;
        }
        var l = _city.Layout;
        const float roof = 70; // so hoch ragen Häuser über die oberste Reihe
        var all = new Vector2(l.Width * tw, l.Height * th + roof);
        float scale = Math.Min(1.5f, Math.Min(Size.X / all.X, Size.Y / all.Y));
        DrawSetTransform(new Vector2((Size.X - all.X * scale) / 2, Size.Y - all.Y * scale) + new Vector2(-l.X * tw, roof - l.Y * th) * scale, 0, new Vector2(scale, scale));
        for (int y = l.Y; y < l.Y + l.Height; y++)
            for (int x = l.X; x < l.X + l.Width; x++)
                if (l.Occupies(x, y)) CityGrounds.Draw(this, _world, _city, x, y, new Vector2(x * tw, y * th));
        var dark = CityLook.Of(_world.BiomeId).Unlit;
        foreach (var p in _parts) if (p.Shadow[Stage(p)] is { } s) Atlas.Draw(this, s, p.Origin, Colors.White);
        foreach (var p in _parts)
        {
            int stage = Stage(p), lit = p.Lot >= 0 ? _city.LitFloors(p.Lot) : 0;
            Atlas.Draw(this, p.Body[stage], p.Origin, p.Lot >= 0 && stage > 0 && lit == 0 ? dark : Colors.White);
            if (p.Lot < 0) continue;
            if (p.OneLight) { if (lit > 0) Atlas.Draw(this, WorldView.LowerFloors(p.Light[stage - 1], stage - lit), p.Origin, Colors.White); }
            else for (int i = 0; i < lit; i++) Atlas.Draw(this, p.Light[i], p.Origin, Colors.White);
            if (CityLandmark.On(_world, p) is not { } mark) continue;
            Atlas.Draw(this, mark.Shadow, mark.At, Colors.White); Atlas.Draw(this, mark.Tower, mark.At, Colors.White);
            if (mark.Light is { } light) Atlas.Draw(this, light, mark.At, Colors.White);
        }
    }

    int Stage(CityPart p) => p.Lot < 0 ? 0 : _city!.Floors(p.Lot);
}
