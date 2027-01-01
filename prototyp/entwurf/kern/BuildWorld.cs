using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;
using Fabrik.Sim;

namespace Fabrik.Entwurf;

public enum Act : byte
{
    Switch, // Plant, Path, On
    Build, Pipe, Clear, // Plant, Yard, X, Y, dazu Kind oder bis ToX, ToY
    CopyYard, ClearYard, // Plant, Yard, beim Kopieren aus From der Hof FromYard
    Found, Copy, // X, Y auf der Landkarte, beim Kopieren nach der Anlage From
    Refit, Demolish, // Plant, beim Umbau nach der Anlage From
}

/// <summary>Alles, was ein Spieler tun kann.</summary>
public readonly record struct Deed(long Tick, Act Type, int Plant = 0, PartPath Path = default, bool On = false, int Yard = 0, int X = 0, int Y = 0, int ToX = 0, int ToY = 0, Machine Kind = default, int From = 0, int FromYard = 0);

/// <summary>Warum etwas nicht geht.</summary>
public enum Hindrance : byte { None, Nothing, Taken, Outside, Money, TooMany }

/// <summary>
/// Die Welt des Versuchs: eine Sonne, zwei Städte und die Anlagen, die man selbst gebaut hat. Strom, Inhalt und Geld rechnet sie einmal je Sekunde an der Anlage.
/// Sie weiß nichts von Kamera, Zoom oder offenen Ansichten. Gleiche Befehle in gleichen Ticks ergeben dieselbe Welt.
/// </summary>
public sealed class BuildWorld
{
    public const int TicksPerSecond = World.TicksPerSecond, DayTicks = World.DayTicks, Coin = LevelWorld.Coin, MostPlants = 9;
    public const int SolarMw = 4_600, DayMw = 1_500, StartMoney = 90_000, StartTick = DayTicks * 17 / 100;
    const int Noon = DayTicks * 36 / 100;
    static readonly StationSpec Spec = StationKind.HeatStore.Spec();

    public long Tick { get; internal set; } = StartTick;
    public int DayTick => (int)(Tick % DayTicks);
    public long Coins { get; internal set; } = (long)StartMoney * Coin;
    public long Money => Coins >= 0 ? Coins / Coin : -((-Coins + Coin - 1) / Coin);

    // Strombilanz der letzten Sekunde, MW
    public int Sun { get; internal set; }
    public int Need { get; internal set; }
    public int Direct { get; internal set; }
    public int Charged { get; internal set; }
    public int Discharged { get; internal set; }
    public int Short => Need - Direct - Discharged;
    /// <summary>Seit Beginn, MW mal Sekunde.</summary>
    public long Sold { get; internal set; }
    public long Missed { get; internal set; }
    /// <summary>Nächte, in denen von Mittag bis Mittag nie Strom fehlte.</summary>
    public int QuietNights { get; internal set; }
    internal long MissedAtNoon = -1;

    readonly SortedList<int, Estate> _plants = new();
    public IList<Estate> Plants => _plants.Values;
    internal int NextId = 1;
    public Estate? Find(int id) => _plants.GetValueOrDefault(id);
    internal void Put(Estate p) { _plants.Add(p.Id, p); NextId = Math.Max(NextId, p.Id + 1); }

    /// <summary>Wo auf der Landkarte gebaut werden darf. Gehört zur Karte, nicht zum Spielstand.</summary>
    public Func<int, int, bool> Ground = (_, _) => true;
    /// <summary>Schreibt alle Befehle mit, wenn gesetzt.</summary>
    public List<Deed>? Log;

    // ---- Befehle ----

    public bool Do(Deed o)
    {
        o = o with { Tick = Tick }; Log?.Add(o);
        return Run(o, true) == Hindrance.None;
    }
    /// <summary>Ginge das, und wenn nicht, warum? Ändert nichts.</summary>
    public Hindrance Check(Deed o) => Run(o, false);

    Hindrance Run(Deed o, bool really)
    {
        if (o.Type is Act.Found or Act.Copy)
        {
            Element? design = o.Type == Act.Found ? Site.Empty : Find(o.From)?.Design;
            if (design == null) return Hindrance.Nothing;
            if (!Ground(o.X, o.Y)) return Hindrance.Outside;
            if (_plants.Values.Any(p => p.X == o.X && p.Y == o.Y)) return Hindrance.Taken;
            if (_plants.Count >= MostPlants) return Hindrance.TooMany;
            if (!Can(design.Cost)) return Hindrance.Money;
            if (really) { Pay(design.Cost); Put(new Estate(NextId, design, o.X, o.Y)); }
            return Hindrance.None;
        }
        if (Find(o.Plant) is not { } plant) return Hindrance.Nothing;
        switch (o.Type)
        {
            case Act.Switch:
                if (plant.At(o.Path) == null || plant.IsOff(o.Path) != o.On) return Hindrance.Nothing;
                if (really) plant.Switch(o.Path, o.On);
                return Hindrance.None;
            case Act.Demolish:
                if (really) { Pay(-plant.Design.Cost); _plants.Remove(plant.Id); }
                return Hindrance.None;
            case Act.Refit:
                return Find(o.From) is { } model && model.Design != plant.Design ? Change(model.Design) : Hindrance.Nothing;
        }
        if (plant.Design is not Site site || o.Yard is < 0 or >= Site.Yards) return Hindrance.Nothing;
        var yard = site.YardAt(o.Yard);
        switch (o.Type)
        {
            case Act.Build:
                if (!Enum.IsDefined(o.Kind)) return Hindrance.Nothing;
                int size = MachineSpec.Of(o.Kind).Size;
                if (!Yard.Inside(o.X, o.Y) || !Yard.Inside(o.X + size - 1, o.Y + size - 1)) return Hindrance.Outside;
                return (yard ?? Yard.Empty).Add(o.Kind, o.X, o.Y) is { } more ? Change(site.With(o.Yard, more)) : Hindrance.Taken;
            case Act.Pipe: return (yard ?? Yard.Empty).Pipe(o.X, o.Y, o.ToX, o.ToY, o.On) is { } longer ? Change(site.With(o.Yard, longer)) : Hindrance.Taken;
            case Act.Clear: return yard?.Clear(o.X, o.Y, o.ToX, o.ToY) is { } less ? Change(site.With(o.Yard, less)) : Hindrance.Nothing;
            case Act.ClearYard: return yard != null ? Change(site.With(o.Yard, null)) : Hindrance.Nothing;
            case Act.CopyYard:
                if (Find(o.From)?.Design is not Site from || o.FromYard is < 0 or >= Site.Yards || from.YardAt(o.FromYard) is not { } copy) return Hindrance.Nothing;
                return yard == null ? Change(site.With(o.Yard, copy)) : Hindrance.Taken;
        }
        return Hindrance.Nothing;

        // Was neu ist, kostet, was wegfällt, gibt es voll zurück, wie in der Fabrik des Spiels
        Hindrance Change(Element design)
        {
            int price = design.Cost - plant.Design.Cost;
            if (!Can(price)) return Hindrance.Money;
            if (really) { Pay(price); plant.Rebuild(design); }
            return Hindrance.None;
        }
    }
    bool Can(int dollars) => dollars <= 0 || Coins >= (long)dollars * Coin;
    void Pay(int dollars) => Coins -= (long)dollars * Coin;

    /// <summary>Was man unten gebaut hat und deshalb oben setzen kann: jede Bauart einmal, am Ort ihrer ersten Anlage. Nur was für sich schon etwas leistet.</summary>
    public IEnumerable<Estate> Designs() => _plants.Values.Where(p => p.Design.Own.Complete).DistinctBy(p => p.Design);
    public IEnumerable<(Estate Plant, int Slot, Yard Yard)> YardDesigns() =>
        _plants.Values.Where(p => p.Design is Site).SelectMany(p => Enumerable.Range(0, Site.Yards).Where(i => p.Site.YardAt(i) is { } y && y.Own != default).Select(i => (p, i, p.Site.YardAt(i)!))).DistinctBy(t => t.Item3);

    // ---- Zeit ----

    public void Step() { Tick++; if (Tick % TicksPerSecond == 0) Second(); }
    public void Run(long ticks) { for (long i = 0; i < ticks; i++) Step(); }

    readonly List<int> _wish = new();

    void Second()
    {
        (Sun, Need) = (SolarMw * LevelWorld.SunAt(DayTick) / 1000, LevelWorld.NeedAt(DayMw, DayTick));
        Direct = Math.Min(Sun, Need);
        var here = _plants.Values; // nach Nummer geordnet, also überall in derselben Reihenfolge
        int efficiency = Spec.Efficiency;
        // Was übrig ist, geht in die Speicher, was fehlt, kommt heraus. Dieselben Formeln wie auf der Landkarte des Spiels
        _wish.Clear(); foreach (var p in here) _wish.Add((int)Math.Clamp((p.Ability.Room - p.Stock) * 100 / efficiency, 0, p.Ability.Charge));
        Charged = Share(Sun - Direct);
        for (int i = 0; i < here.Count; i++) here[i].Taken = _wish[i];
        _wish.Clear(); foreach (var p in here) _wish.Add((int)Math.Min(p.Ability.Discharge, p.Stock));
        Discharged = Share(Need - Direct);
        for (int i = 0; i < here.Count; i++) { var p = here[i]; p.Load = _wish[i]; p.Stock += (long)p.Taken * efficiency / 100 - p.Load; }
        int sold = Direct + Discharged;
        Sold += sold; Missed += Need - sold;
        Coins += (long)sold * LevelWorld.PricePerMwh - (long)Discharged * Spec.Run;
        if (DayTick >= Noon && DayTick < Noon + TicksPerSecond) { if (MissedAtNoon == Missed) QuietNights++; MissedAtNoon = Missed; }
    }

    /// <summary>Verteilt höchstens so viel auf die Wünsche, anteilig und ganzzahlig. Ergebnis: die Summe.</summary>
    int Share(int most)
    {
        long all = 0; foreach (int w in _wish) all += w;
        if (all <= most) return (int)all;
        long sum = 0; int given = 0; // aufgelaufene Summen, damit nie ein Rest bleibt und niemand mehr bekommt, als er wollte
        for (int i = 0; i < _wish.Count; i++) { sum += _wish[i]; int until = (int)(sum * most / all); _wish[i] = until - given; given = until; }
        return most;
    }
}
