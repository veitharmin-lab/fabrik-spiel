using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Spielstand des zweiten Versuchs. Jede Bauart steht nur einmal darin, egal wie oft sie gesetzt ist.</summary>
public static class BuildSave
{
    public const int Version = 1;
    const string Kind = "kilowatt-county-entwurf";

    sealed record Data(string Kind, int Version, long Tick, long Coins, int NextId, int[] Flow, long Sold, long Missed, long MissedAtNoon, int QuietNights, List<string> Designs, List<PlantData> Plants, Gaze? Gaze = null);
    sealed record PlantData(int Id, int Design, int X, int Y, long Stock, int Taken, int Load, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<string>? Off);

    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Write(BuildWorld w, Gaze? gaze = null)
    {
        var designs = w.Plants.Select(p => p.Design.Text).Distinct().ToList();
        return JsonSerializer.Serialize(new Data(Kind, Version, w.Tick, w.Coins, w.NextId, [w.Sun, w.Need, w.Direct, w.Charged, w.Discharged], w.Sold, w.Missed, w.MissedAtNoon, w.QuietNights, designs,
            w.Plants.Select(p => new PlantData(p.Id, designs.IndexOf(p.Design.Text), p.X, p.Y, p.Stock, p.Taken, p.Load, p.Off.Count == 0 ? null : p.Off.Select(o => o.ToString()).ToList())).ToList(), gaze), Options);
    }

    public static (BuildWorld World, Gaze? Gaze) Read(string json)
    {
        Data d;
        try { d = JsonSerializer.Deserialize<Data>(json, Options) ?? throw new InvalidDataException("Der Spielstand ist leer"); }
        catch (JsonException e) { throw new InvalidDataException("Die Datei ist kein lesbarer Spielstand", e); }
        if (d.Kind != Kind) throw new InvalidDataException("Das ist kein Spielstand dieses Versuchs");
        if (d.Version != Version) throw new InvalidDataException("Der Spielstand stammt aus einer anderen Fassung");
        if (d.Designs == null || d.Plants == null || d.Flow is not { Length: 5 } f || d.Tick < 0) throw new InvalidDataException("Im Spielstand fehlt etwas");
        var w = new BuildWorld { Tick = d.Tick, Coins = d.Coins, Sun = f[0], Need = f[1], Direct = f[2], Charged = f[3], Discharged = f[4], Sold = d.Sold, Missed = d.Missed, MissedAtNoon = d.MissedAtNoon, QuietNights = d.QuietNights };
        var designs = d.Designs.Select(t => Site.Parse(t ?? "")).ToList();
        foreach (var p in d.Plants)
        {
            if (p.Id <= 0 || w.Find(p.Id) != null || p.Design < 0 || p.Design >= designs.Count || p.Stock < 0) throw new InvalidDataException($"Anlage {p.Id} passt nicht in diesen Spielstand");
            var plant = new Estate(p.Id, designs[p.Design], p.X, p.Y) { Stock = p.Stock, Taken = p.Taken, Load = p.Load };
            foreach (string text in p.Off ?? [])
            {
                PartPath path; try { path = PartPath.Parse(text); } catch (Exception e) when (e is FormatException or OverflowException or ArgumentException) { throw new InvalidDataException($"Adresse {text} ist beschädigt", e); }
                if (plant.At(path) == null) throw new InvalidDataException($"Teil {text} gibt es in Anlage {p.Id} nicht");
                plant.Switch(path, false);
            }
            w.Put(plant);
        }
        w.NextId = Math.Max(w.NextId, d.NextId);
        return (w, d.Gaze);
    }

    /// <summary>Prüfwert über die ganze Welt, ohne die Kamera.</summary>
    public static ulong Checksum(BuildWorld w)
    {
        ulong h = 14695981039346656037;
        foreach (char c in Write(w)) h = (h ^ c) * 1099511628211;
        return h;
    }
}
