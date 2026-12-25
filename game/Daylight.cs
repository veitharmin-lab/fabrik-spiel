using System;
using System.Text.Json;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Farbstimmung über der Spielwelt nach der Uhr der Simulation. Alle Farben stehen in pixel/nacht.json.</summary>
public partial class Daylight : CanvasModulate
{
    readonly (float at, Color color, float glow)[] _course;
    readonly Color _pool;
    readonly float _poolStrength;
    /// <summary>Damit färbt man ein, was selbst leuchtet: hebt die Tagesfarbe genau auf.</summary>
    public Color Bright { get; private set; } = Colors.White;
    /// <summary>Lichtschein am Boden, tags durchsichtig.</summary>
    public Color Pool { get; private set; }

    public Daylight()
    {
        var all = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/nacht.json")).RootElement;
        static Color Rgb(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        var course = all.GetProperty("verlauf");
        _course = new (float, Color, float)[course.GetArrayLength()];
        for (int i = 0; i < _course.Length; i++) _course[i] = (course[i][0].GetSingle(), Rgb(course[i][1]), course[i][2].GetSingle());
        _pool = new Color(all.GetProperty("schein").GetString()!);
        _poolStrength = all.GetProperty("schein_staerke").GetSingle();
    }

    /// <param name="t">Anteil am Tag, 0 = Sonnenaufgang</param>
    public void Show(float t)
    {
        int i = _course.Length - 1;
        while (i > 0 && _course[i].at > t) i--;
        var a = _course[i]; var b = _course[(i + 1) % _course.Length];
        float end = i == _course.Length - 1 ? 1 : b.at, f = Mathf.Clamp((t - a.at) / Math.Max(end - a.at, 0.0001f), 0, 1);
        Color = a.color.Lerp(b.color, f);
        Bright = new Color(1 / Color.R, 1 / Color.G, 1 / Color.B);
        Pool = new Color(_pool * Bright, _poolStrength * Mathf.Lerp(a.glow, b.glow, f));
    }
}
