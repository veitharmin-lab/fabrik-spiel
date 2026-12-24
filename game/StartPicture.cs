using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Abendlandschaft hinter dem Startbildschirm: sechs Ebenen je Landschaft, zusammengesetzt und bewegt von startbild.gdshader.
/// Der Shader rechnet mit der echten Fenstergröße, das Bild muss nur das ganze Fenster füllen. Maße in game/pixel/start/startbild.md.
/// </summary>
public partial class StartPicture : Control
{
    const string Folder = "res://game/pixel/start/";
    const float FadeTime = 0.4f;
    static readonly string[] Layers = ["himmel", "wolken", "berge", "mitte", "licht", "vorn"];
    readonly Dictionary<string, ImageTexture[]> _pictures = [];
    ColorRect _back = null!, _front = null!;
    string _shown = Biomes.Meadow.Id, _wanted = Biomes.Meadow.Id;
    float _fade; // 0 bis 1, so weit ist die neue Landschaft schon zu sehen

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        // alle vorab, damit der Wechsel beim Draufzeigen nicht stockt
        foreach (var b in Biomes.All) if (FileAccess.FileExists($"{Folder}{b.Id}_{Layers[0]}.png")) _pictures[b.Id] = Array.ConvertAll(Layers, l => Load($"{b.Id}_{l}"));
        _back = Layer(); _front = Layer();
        Fill(_back, _shown);
        _front.Visible = false;
    }

    /// <summary>Weich zu dieser Landschaft wechseln. Hat sie kein eigenes Bild, bleibt das alte stehen.</summary>
    public void Show(Biome biome) { if (_pictures.ContainsKey(biome.Id)) _wanted = biome.Id; }

    public override void _Process(double delta)
    {
        if (!_front.Visible)
        {
            if (_wanted == _shown) return;
            Fill(_front, _shown = _wanted); // kommt mittendrin ein neuer Wunsch, wird erst dieser Wechsel fertig
            _fade = 0;
            _front.Visible = true;
        }
        _fade = Math.Min(1, _fade + (float)delta / FadeTime);
        ((ShaderMaterial)_front.Material).SetShaderParameter("deckung", _fade);
        if (_fade < 1) return;
        Fill(_back, _shown);
        _front.Visible = false;
    }

    ColorRect Layer()
    {
        var r = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = GD.Load<Shader>(Folder + "startbild.gdshader") } };
        AddChild(r);
        r.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return r;
    }

    void Fill(ColorRect r, string biome)
    {
        for (int i = 0; i < Layers.Length; i++) ((ShaderMaterial)r.Material).SetShaderParameter(Layers[i], _pictures[biome][i]);
    }

    /// <summary>Kleines Bild für den Knopf einer Landschaft, ohne Landschaft das gemischte.</summary>
    public static Texture2D? Card(Biome? biome)
    {
        var name = $"karte_{biome?.Id ?? "zufall"}";
        return FileAccess.FileExists($"{Folder}{name}.png") ? Load(name) : null;
    }

    // Alpha bleibt, wie es ist: Darin stehen das Wasser und die Nummern der Fenster
    static ImageTexture Load(string name) => ImageTexture.CreateFromImage(Atlas.ReadImage($"start/{name}.png"));
}
