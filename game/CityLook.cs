using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Fabrik;

/// <summary>Welche Bilder eine Stadt benutzt. Steht in pixel/staedte.json: standard gilt überall, jedes Biom kann einzelne Einträge ersetzen.</summary>
public sealed class CityLook
{
    static readonly JsonElement All = JsonDocument.Parse(FileAccess.GetFileAsString("res://game/pixel/staedte.json")).RootElement;
    static readonly Dictionary<string, CityLook> Known = new();

    readonly Dictionary<string, string[]> _names = new(); // "gruppe/name"
    public readonly string[] Cars;
    public readonly Color Unlit;

    public static CityLook Of(string biome) => Known.TryGetValue(biome, out var look) ? look : Known[biome] = new(biome);

    CityLook(string biome)
    {
        var standard = All.GetProperty("standard");
        List<JsonElement> layers = [standard];
        if (All.GetProperty("biome").TryGetProperty(biome, out var own)) layers.Add(own);
        foreach (var layer in layers)
            foreach (var group in layer.EnumerateObject().Where(g => g.Value.ValueKind == JsonValueKind.Object))
                foreach (var entry in group.Value.EnumerateObject())
                    _names[$"{group.Name}/{entry.Name}"] = List(entry.Value);
        JsonElement Last(string name) => layers.Last(l => l.TryGetProperty(name, out _)).GetProperty(name);
        Cars = List(Last("autos"));
        var dark = Last("ohne_strom");
        Unlit = new Color(dark[0].GetSingle(), dark[1].GetSingle(), dark[2].GetSingle());
    }

    static string[] List(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().Select(v => v.GetString()!).ToArray() : [e.GetString()!];

    public bool HasBuilding(string kind) => _names.ContainsKey("bauarten/" + kind);
    /// <summary>Bildnamen einer Bauart, ein Eintrag je Variante.</summary>
    public string[] Building(string kind) => _names["bauarten/" + kind];
    public string Decor(string kind, uint pick) => _names.TryGetValue("schmuck/" + kind, out var l) ? l[pick % l.Length] : kind;
    public string Ground(string kind) => _names["boden/" + kind][0];
    /// <summary>Fester Boden unter Baufeldern dieses Stadttyps, null = das Gelände bleibt sichtbar.</summary>
    public string? UnderLots(string type) => _names.TryGetValue("unter_baufeldern/" + type, out var l) && l[0] != "" ? l[0] : null;
}
