using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fabrik.Ebenen;

/// <summary>Wohin die Kamera schaut. Steht neben der Welt, nicht in ihr, und zählt nicht zur Prüfsumme.</summary>
public sealed record Gaze(int Facility, string Path, double X, double Y, double Zoom);

/// <summary>Spielstand des Prototyps. Eigene Datei, eigenes Format, mit dem Format des Spiels hat es nichts zu tun.</summary>
public static class LevelSave
{
    public const int Version = 1;
    const string Kind = "kilowatt-county-ebenenprobe";

    sealed record Data(string Kind, int Version, long Tick, long Coins, int NextId, List<CountryData> Countries, List<FacilityData> Facilities, Gaze? Gaze = null);
    sealed record CountryData(int Id, int SolarMw, int DayMw, long Sold, long Missed, int[] Flow);
    /// <param name="Changes">Adresse und Zustand, nur was vom Plan abweicht</param>
    sealed record FacilityData(int Id, string Plan, int Country, int X, int Y, long Stock, int Taken, int Load, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, PartState>? Changes);

    static readonly JsonSerializerOptions Options = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static string Write(LevelWorld w, Gaze? gaze = null) => JsonSerializer.Serialize(new Data(Kind, Version, w.Tick, w.Coins, w.NextId,
        w.Countries.Select(c => new CountryData(c.Id, c.SolarMw, c.DayMw, c.Sold, c.Missed, [c.Sun, c.Need, c.Direct, c.Charged, c.Discharged])).ToList(),
        w.Facilities.Select(p => new FacilityData(p.Id, p.Plan.Id, p.Country, p.X, p.Y, p.Stock, p.Taken, p.Load, p.Changes.Count == 0 ? null : p.Changes.ToDictionary(k => k.Key.ToString(), k => k.Value))).ToList(), gaze), Options);

    public static (LevelWorld World, Gaze? Gaze) Read(string json)
    {
        Data d;
        try { d = JsonSerializer.Deserialize<Data>(json, Options) ?? throw new InvalidDataException("Der Spielstand ist leer"); }
        catch (JsonException e) { throw new InvalidDataException("Die Datei ist kein lesbarer Spielstand", e); }
        if (d.Kind != Kind) throw new InvalidDataException("Das ist kein Spielstand der Ebenenprobe");
        if (d.Version > Version) throw new InvalidDataException("Der Spielstand stammt aus einer neueren Fassung");
        if (d.Countries == null || d.Facilities == null || d.Tick < 0) throw new InvalidDataException("Im Spielstand fehlt etwas");
        var w = new LevelWorld { Tick = d.Tick, Coins = d.Coins };
        foreach (var c in d.Countries)
        {
            var country = new Country(c.Id, c.SolarMw, c.DayMw) { Sold = c.Sold, Missed = c.Missed };
            if (c.Flow is { Length: 5 } f) (country.Sun, country.Need, country.Direct, country.Charged, country.Discharged) = (f[0], f[1], f[2], f[3], f[4]);
            w.Countries.Add(country);
        }
        foreach (var p in d.Facilities)
        {
            if (w.Find(p.Id) != null || w.Countries.All(c => c.Id != p.Country) || p.Stock < 0) throw new InvalidDataException($"Anlage {p.Id} passt nicht in diesen Spielstand");
            var plant = new Facility(p.Id, PlanBook.Get(p.Plan), p.Country, p.X, p.Y) { Stock = p.Stock, Taken = p.Taken, Load = p.Load };
            foreach (var (text, state) in p.Changes ?? [])
            {
                var path = PartPath.Parse(text);
                if (!plant.Has(path) || !Enum.IsDefined(state)) throw new InvalidDataException($"Teil {text} gibt es in Anlage {p.Id} nicht");
                plant.Set(path, state);
            }
            w.Put(plant);
        }
        w.NextId = Math.Max(w.NextId, d.NextId);
        return (w, d.Gaze);
    }

    /// <summary>Prüfwert über die ganze Welt, ohne die Kamera.</summary>
    public static ulong Checksum(LevelWorld w)
    {
        ulong h = 14695981039346656037;
        foreach (char c in Write(w)) h = (h ^ c) * 1099511628211;
        return h;
    }
}
