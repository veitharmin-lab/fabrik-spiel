using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;

namespace Fabrik.Ebenen;

/// <summary>Ein Land des Prototyps: eine Sonne, ein Ort und die Speicher dazwischen.</summary>
public sealed class Country(int id, int solarMw, int dayMw)
{
    public readonly int Id = id, SolarMw = solarMw, DayMw = dayMw;
    /// <summary>Strombilanz der letzten Sekunde, MW.</summary>
    public int Sun { get; internal set; }
    public int Need { get; internal set; }
    public int Direct { get; internal set; }
    public int Charged { get; internal set; }
    public int Discharged { get; internal set; }
    public int Short => Need - Direct - Discharged;
    public int Unused => Sun - Direct - Charged;
    /// <summary>Seit Beginn, MW mal Sekunde.</summary>
    public long Sold { get; internal set; }
    public long Missed { get; internal set; }
    internal readonly SortedList<int, Facility> Facilities = new();
}

public enum Act : byte { Switch, Build, Remove, Found, Demolish }

/// <summary>Alles, was ein Spieler tun kann. Facility ist die Nummer der Anlage, bei Found das Land.</summary>
public readonly record struct LevelOrder(long Tick, Act Type, int Facility, PartPath Path = default, bool On = false, int X = 0, int Y = 0);

/// <summary>
/// Die Welt des Prototyps. Strom, Inhalt und Geld rechnet sie einmal je Sekunde auf der obersten Ebene jeder Anlage, das Innere liefert dafür nur seine Fähigkeit.
/// Sie weiß nichts von Kamera, Zoom oder offenen Ansichten. Deshalb kann Hinschauen nichts ändern.
/// </summary>
public sealed class LevelWorld
{
    public const int TicksPerSecond = World.TicksPerSecond, DayTicks = World.DayTicks;
    /// <summary>1 $ sind so viele Teile. Damit bleibt MW mal Sekunde mal Preis je MWh eine ganze Zahl.</summary>
    public const int Coin = 3600;
    public const int PricePerMwh = 90;
    public const int RefundPercent = 50; // wie beim Abriss im Spiel

    public long Tick { get; internal set; }
    public int DayTick => (int)(Tick % DayTicks);
    /// <summary>In Teilen, siehe Coin.</summary>
    public long Coins { get; internal set; }
    public long Money => Coins >= 0 ? Coins / Coin : -((-Coins + Coin - 1) / Coin);
    public readonly List<Country> Countries = new();
    readonly SortedList<int, Facility> _facilities = new();
    public IList<Facility> Facilities => _facilities.Values;
    internal int NextId = 1;
    /// <summary>Schreibt alle Befehle mit, wenn gesetzt.</summary>
    public List<LevelOrder>? Log;

    public Facility? Find(int id) => _facilities.GetValueOrDefault(id);
    internal void Put(Facility p) { _facilities.Add(p.Id, p); Countries.First(c => c.Id == p.Country).Facilities.Add(p.Id, p); NextId = Math.Max(NextId, p.Id + 1); }

    /// <summary>Anlage beim Aufbau einer Vorlage hinstellen, ohne zu bezahlen.</summary>
    public Facility Place(string plan, int country, int x, int y) { var p = new Facility(NextId, PlanBook.Get(plan), country, x, y); Put(p); return p; }

    // ---- Befehle ----

    public bool Do(Act type, int plant, PartPath path = default, bool on = false, int x = 0, int y = 0) => Do(new LevelOrder(Tick, type, plant, path, on, x, y));

    public bool Do(LevelOrder o)
    {
        if (o.Tick != Tick) throw new InvalidOperationException($"Befehl für Tick {o.Tick} kommt in Tick {Tick}");
        Log?.Add(o);
        if (o.Type == Act.Found) return Found(o);
        if (Find(o.Facility) is not { } p || !p.Has(o.Path)) return false;
        var now = p.StateOf(o.Path);
        switch (o.Type)
        {
            case Act.Switch:
                if (now == PartState.Missing || (now == PartState.Running) == o.On) return false;
                p.Set(o.Path, o.On ? PartState.Running : PartState.Off);
                return true;
            case Act.Build:
                if (now != PartState.Missing || o.Path.Depth == 0 || p.Effective(o.Path.Parent) == PartState.Missing || !Pay(p.PlanAt(o.Path).Cost)) return false;
                p.Set(o.Path, PartState.Running);
                return true;
            case Act.Remove:
                if (now == PartState.Missing || o.Path.Depth == 0) return false;
                int before = p.Worth();
                p.Set(o.Path, PartState.Missing);
                Coins += (long)(before - p.Worth()) * Coin * RefundPercent / 100;
                return true;
            case Act.Demolish:
                Coins += (long)p.Worth() * Coin * RefundPercent / 100;
                _facilities.Remove(p.Id); Countries.First(c => c.Id == p.Country).Facilities.Remove(p.Id);
                return true;
        }
        return false;
    }

    bool Found(LevelOrder o)
    {
        var plan = PlanBook.Get(PlanBook.HeatStore);
        if (Countries.All(c => c.Id != o.Facility) || _facilities.Values.Any(p => p.Country == o.Facility && Math.Abs(p.X - o.X) < 2 && Math.Abs(p.Y - o.Y) < 2) || !Pay(plan.Cost)) return false;
        Put(new Facility(NextId, plan, o.Facility, o.X, o.Y));
        return true;
    }

    bool Pay(int dollars)
    {
        if (Coins < (long)dollars * Coin) return false;
        Coins -= (long)dollars * Coin;
        return true;
    }

    // ---- Zeit ----

    public void Step()
    {
        Tick++;
        if (Tick % TicksPerSecond != 0) return;
        foreach (var c in Countries) Second(c);
    }
    public void Run(long ticks) { for (long i = 0; i < ticks; i++) Step(); }

    /// <summary>Sonne in Tausendsteln, morgens 0, höchster Stand nach 36 Prozent des Tages, ab 72 Prozent dunkel. Dieselben Zeiten wie im Spiel.</summary>
    public static int SunAt(int dayTick)
    {
        int t = (int)((long)dayTick * 1000 / DayTicks), off = Math.Abs(t - 360);
        if (off >= 360) return 0;
        return Math.Min(1000, (int)((long)(360 * 360 - off * off) * 1400 / (360 * 360))); // oben abgeflacht, mittags steht sie lange hoch
    }
    /// <summary>Abends brauchen die Leute mehr, nachts weniger.</summary>
    public static int NeedAt(int dayMw, int dayTick) => (int)((long)dayMw * CityRules.LoadPercent(130, 70, dayTick) / 100);

    readonly List<int> _wish = new();

    void Second(Country c)
    {
        (c.Sun, c.Need) = (c.SolarMw * SunAt(DayTick) / 1000, NeedAt(c.DayMw, DayTick));
        c.Direct = Math.Min(c.Sun, c.Need);
        var here = c.Facilities.Values; // nach Nummer geordnet, also überall in derselben Reihenfolge
        int efficiency = PlanBook.Spec.Efficiency;

        // Was übrig ist, geht in die Speicher, was fehlt, kommt heraus. Dieselben Formeln wie Board.StoreWish und Board.Use
        _wish.Clear(); foreach (var p in here) _wish.Add((int)Math.Clamp((p.Ability.Room - p.Stock) * 100 / efficiency, 0, p.Ability.Charge));
        c.Charged = Share(c.Sun - c.Direct);
        for (int i = 0; i < here.Count; i++) here[i].Taken = _wish[i];
        _wish.Clear(); foreach (var p in here) _wish.Add((int)Math.Min(p.Ability.Discharge, p.Stock));
        c.Discharged = Share(c.Need - c.Direct);
        for (int i = 0; i < here.Count; i++)
        {
            var p = here[i];
            p.Load = _wish[i];
            p.Stock += (long)p.Taken * efficiency / 100 - p.Load; // wird der Platz kleiner als der Inhalt, geht nichts verloren, es kommt nur nichts mehr hinein
        }
        int sold = c.Direct + c.Discharged;
        c.Sold += sold; c.Missed += c.Need - sold;
        Coins += (long)sold * PricePerMwh - (long)c.Discharged * PlanBook.Spec.Run;
    }

    /// <summary>Verteilt höchstens so viel auf die Wünsche, anteilig und ganzzahlig. Ergebnis: die Summe.</summary>
    int Share(int most)
    {
        long all = 0; foreach (int w in _wish) all += w;
        if (all <= most) return (int)all;
        // Aufgelaufene Summen statt einzelner Anteile: So bleibt nie ein Rest, und niemand bekommt mehr, als er wollte
        long sum = 0; int given = 0;
        for (int i = 0; i < _wish.Count; i++) { sum += _wish[i]; int until = (int)(sum * most / all); _wish[i] = until - given; given = until; }
        return most;
    }
}
