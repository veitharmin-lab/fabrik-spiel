using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Eine ganze Region als Bild in einem Fenster: Gelände, Städte und was dort gebaut ist. Sie braucht keine laufende Fabrik dahinter.
/// Größe und Lage kommen über Scale und Position, gemessen wird wie in der Fabrikansicht.
/// </summary>
public sealed partial class RegionPicture : Node2D
{
    readonly List<CityTile> _cities;
    readonly RegionNetwork _network;

    /// <param name="ground">Gelände, siehe RegionGround.Paint</param>
    /// <param name="shrink">gehört dem Hauptthread</param>
    public RegionPicture(World w, ImageTexture ground, RegionCanvas.Shrinker shrink)
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddChild(new Sprite2D { Texture = ground, Centered = false, Scale = Vector2.One * RegionCanvas.Dot, Material = RegionView.PictureMaterial() });
        AddChild(_network = new RegionNetwork { Shrink = () => shrink, Sim = w });
        _cities = w.Cities.Select(c => new CityTile(w, CityPart.Of(w, c).ToArray(), shrink)).ToList();
        foreach (var c in _cities) AddChild(c);
    }

    public override void _Process(double delta)
    {
        float zoom = GetGlobalTransform().Scale.X;
        foreach (var c in _cities) if (c.Refresh()) break; // eine je Bild, das merkt man nicht
        foreach (var c in _cities) c.Light(Colors.White, Colors.Transparent, zoom);
        _network.Refresh(zoom);
    }
}
