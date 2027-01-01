namespace Fabrik.Sim;

public sealed partial class World
{
    /// <summary>Alles aus den neuen Energien, was in dieser Region steht. Fertige Stücke und Zähler stehen bei den Teilen (PartsData).</summary>
    /// <param name="Modules">x, y, 1 = Kristallmodul</param>
    /// <param name="Towers">x, y</param>
    /// <param name="Coal">siehe _coalPermille</param>
    internal sealed record EnergiesData(int[][] Modules, int[][] Inverters, StoreData[] Sand, int[][] Mirrors, int[][] Towers, int Coal, OilData? Oil = null);
    internal sealed record StoreData(int X, int Y, long Stored, bool Ready, bool Room, bool Over, long Planned, bool Half = false, long Keep = 0, bool Holding = false);

    /// <summary>Null, solange es nichts davon geben kann. So bleiben Spielstände ohne neue Energien, wie sie waren.</summary>
    EnergiesData? SaveEnergies() => _modules.Count + _inverters.Count + _sandStores.Count + _mirrors.Count + _sunTowers.Count == 0 && !Knows(Tech.Solar) && SaveOil() == null ? null : new(
        _modules.Select(m => new[] { m.X, m.Y, m.Kind == EntityKind.CrystalModule ? 1 : 0 }).ToArray(),
        _inverters.Select(i => new[] { i.X, i.Y }).ToArray(),
        _sandStores.Select(s => new StoreData(s.X, s.Y, s.Stored, s.Ready, s.Room, s.Over, s.Planned, s.Half, s.Keep, s.Holding)).ToArray(),
        _mirrors.Select(m => new[] { m.X, m.Y }).ToArray(),
        _sunTowers.Select(t => new[] { t.X, t.Y }).ToArray(), _coalPermille, SaveOil());

    void LoadEnergies(EnergiesData? d)
    {
        if (d == null) return;
        _coalPermille = d.Coal;
        foreach (var m in d.Modules) Add(new SunModule(m[0], m[1], m[2] == 1 ? EntityKind.CrystalModule : EntityKind.Module));
        foreach (var i in d.Inverters) Add(new Inverter(i[0], i[1]));
        foreach (var s in d.Sand) Add(new SandStore(s.X, s.Y) { Stored = s.Stored, Ready = s.Ready, Room = s.Room, Over = s.Over, Planned = s.Planned, Half = s.Half, Keep = s.Keep, Holding = s.Holding });
        foreach (var m in d.Mirrors) Add(new Mirror(m[0], m[1]));
        foreach (var t in d.Towers) Add(new SunTower(t[0], t[1]));
        LoadOil(d.Oil);
    }
}
