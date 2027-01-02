using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Baukräne von weit oben, einer je Baustelle, an der gerade etwas wächst. Eine eigene Lage, damit dafür nicht jedes Mal das Bild der ganzen Stadt neu gemalt
/// werden muss. Ein Kran wird auf dem Schirm nie kleiner als ein paar Bildpunkte, sonst sähe man ihn von hier nicht mehr.
/// </summary>
public partial class RegionCranes : Node2D
{
    public required Func<RegionCanvas.Shrinker> Shrink;
    public required World Sim;
    public required WorldView World;
    const ulong Every = 400; // Millisekunden
    const float Least = 17; // so hoch mindestens, in Bildpunkten des Schirms
    readonly System.Collections.Generic.Dictionary<Sprite, ImageTexture> _pictures = new();
    ulong _drawnAt; float _zoom = 1, _drawnZoom = 1;

    /// <summary>So viele Kräne stehen im Bild der Region.</summary>
    public int Count { get; private set; }

    public override void _Ready() => Material = RegionView.PictureMaterial();

    public void Refresh(float zoom)
    {
        _zoom = zoom; ulong now = Time.GetTicksMsec();
        if (_drawnAt != 0 && now - _drawnAt < Every && Math.Abs(zoom / _drawnZoom - 1) < 0.03f) return;
        (_drawnAt, _drawnZoom) = (now, zoom);
        int sites = 0; foreach (var c in Sim.Cities) sites += c.ActiveSites;
        if (sites > 0 || Count > 0) QueueRedraw();
    }

    public override void _Draw()
    {
        Count = 0;
        foreach (var parts in World.CityParts)
        {
            if (parts[0].City.ActiveSites == 0) continue;
            foreach (var p in parts) if (p.Lot >= 0 && p.City.BuildingProgress(p.Lot) >= 0) { DrawCrane(p); Count++; }
        }
    }

    void DrawCrane(CityPart p)
    {
        int mast = WorldView.MastOf(p, WorldView.StageOf(p));
        float size = Math.Max(1, Least / (Atlas.Crane.Mast[mast].Source.Size.Y * Atlas.Scale * _zoom));
        uint own = LandStyle.Hash(p.X, p.Y);
        int step = (int)((Sim.Tick / 30 + own) % 8), turn = (13 + (int)(own % 3) + (step < 4 ? step : 7 - step)) % Atlas.Crane.Turns; // er schwenkt langsam hin und her
        var foot = p.Origin + new Vector2(0, WorldView.TileH); // am Boden bleibt er stehen, wenn er größer gezeichnet wird als sonst
        Pic(Atlas.Crane.Mast[mast], Vector2.Zero); Pic(Atlas.Crane.Jib[turn], Atlas.Crane.Head[mast]);

        void Pic(in Sprite s, Vector2 at)
        {
            if (!_pictures.TryGetValue(s, out var t)) _pictures[s] = t = Shrink().Texture(s);
            DrawTextureRect(t, new Rect2(foot + (at + s.Offset - new Vector2(0, WorldView.TileH)) * size, t.GetSize() * RegionCanvas.Dot * size), false);
        }
    }
}
