using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Stadt angeklickt oder draufgezeigt: was sie gerade bringt, was das nächste Level ändert und woran es hängt.
// Die Zahlen zum nächsten Level rechnet City.Ahead in der Simulation, hier stehen nur die Worte dazu.
public partial class Hud
{
    static string LevelOf(City c) => T($"Level {c.Level} von {c.MaxLevel}");
    /// <summary>Das letzte Level steht mit dem Bedarf am Tag da. Braucht sie abends mehr, muss das hier dabeistehen.</summary>
    static string FullyBuilt(City c) => c.Built ? T("höchstens") : c.PeakKw > c.GoalKw ? T("voll ausgebaut, abends") : T("voll ausgebaut");

    /// <summary>Was wirklich klemmt. Ist nur gerade kein Strom übrig, steht das ruhig bei NextLevel.</summary>
    internal static string? Problem(City c, World w) => c.Limit switch
    {
        _ when !c.Connected => c.Built ? T("kein Kabel") : T("noch kein Kabel"), // auch eine fertige Stadt kann ihr Kabel verlieren
        _ when !c.Lit => Units.Power(c.DemandKw - c.SuppliedKw) is var lacks && c.ShortAtEvening ? T($"abends fehlen {lacks}") : T($"es fehlen {lacks}"),
        CityLimit.NoCoal => T("braucht Kohle per Band"),
        CityLimit.Soot => T("Schornstein zu nah"),
        _ => null,
    };

    /// <summary>„Level 3 ab 50 MW“: Der Bedarf am Tag zählt, damit die Schwelle nicht mit der Uhrzeit wandert. Will sie Reserve, steht sie dabei.</summary>
    static string NextLevel(City c)
    {
        int next = c.Level + 1, kw = c.NextLevelKw, spare = Units.RoundUp(c.NextLevelNeedsKw) - Units.RoundUp(kw); // so gerundet, dass beides zusammen aufgeht
        return spare > 0 ? T($"Level {next} ab {Units.AtLeast(kw)} und {Units.AtLeast(spare)} Reserve")
            : c.LoadPercent == 100 ? T($"Level {next} ab {Units.AtLeast(kw)}") : T($"Level {next} ab {Units.AtLeast(kw)} tagsüber");
    }

    /// <summary>Wann sie dort ist, oder was dafür noch fehlt.</summary>
    static string UntilLevel(City c, World w) => c.Limit == CityLimit.NoWind ? LastingLack(w) : c.Limit == CityLimit.NoNight ? T("nachts reicht es nicht")
        : c.TicksToLevel() is { } ticks ? T($"in {Left(ticks)}") : c.Ahead(w) is not { LacksKw: > 0 and var kw } ? T("gerade ist nichts frei")
        : c.CableShort ? T("Kabel schafft nicht so viel") : T($"{Units.AtLeast(kw)} mehr nötig"); // „fehlen“ heißt, dass es jetzt schon dunkel ist

    /// <summary>Was eine Stadt auf diesem Level außer Geld bringt: ein Wort dafür und wie viel. Null, wenn nichts.</summary>
    static (string word, string much)? PerkOf(City c, World w, int level) => w.LabsFree && w.PerkPercent(c, level) is > 0 and var percent ? (T("macht Labore schneller"), T($"{percent} %")) : null;

    /// <summary>In $ pro Minute, mit dem, was über ihren Vertrag läuft.</summary>
    static long Earns(City c) => World.IncomeAt(c.SuppliedKw, c.Plan.DollarsPerMwh) + (c.Contract is { } v ? World.IncomeAt(v.SuppliedKw, v.Price) : 0);

    TipCard.Content TipFor(City c)
    {
        var sim = Main.Sim;
        bool done = c.Built && c.Lit;
        return new(c.Name, "", Problem(c, sim), LevelOf(c), done ? null : c,
            [(c.LoadPercent > 100 ? T("braucht abends") : c.LoadPercent < 100 ? T("braucht nachts") : T("braucht"), Units.Power(c.DemandKw)), done ? ("", T($"+{Earns(c):N0} $ pro Minute")) : (FullyBuilt(c), Units.Power(c.PeakKw))],
            done ? PerkOf(c, sim, c.Level) : c.Built || Problem(c, sim) != null ? null : (NextLevel(c), UntilLevel(c, sim)));
    }

    void CityRows(List<DetailPanel.Row> rows, City c)
    {
        var sim = Main.Sim;
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));

        rows.Add(new(DetailPanel.Kind.Head, c.Name, c.Type.Wish, Icon: "symbol_haus_hell")); Line();
        var (stopped, hint) = Say(c, sim);
        rows.Add(new(DetailPanel.Kind.Town, LevelOf(c), stopped != null ? c.Built ? T("Zu wenig Strom") : T("Der Bau ruht") : c.Built ? T("fertig gebaut") : UntilLevel(c, sim), Town: LevelBar.Reading.Of(c)));
        if (stopped != null) rows.Add(new(DetailPanel.Kind.Note, "", stopped, true));
        if (hint != null) rows.Add(new(DetailPanel.Kind.Text, "", hint));
        if (stopped != null || hint != null) Line();

        // Jetzt
        Pair(T("bekommt"), Units.Filled(c.SuppliedKw, c.DemandKw, power: true));
        // Das Level hängt am Bedarf des Tages. Abends und nachts ist der sonst nicht zu sehen
        string evening = Units.Power(c.EveningKw), day = Units.Power(c.DayKw);
        if (c.LoadPercent != 100 && !c.Built) Pair(T("tagsüber braucht sie"), c.EveningKw > Math.Max(c.DemandKw, c.DayKw) ? T($"{day}, abends {evening}") : day);
        else if (c.EveningKw > c.DemandKw && !c.Built) Pair(T("abends braucht sie"), evening);
        if (c.WantsCoal && !c.Built) Pair(T("Kohle"), T($"{Units.Rate(c.CoalRate(sim.Tick))} von {Units.Rate(c.CoalNeed)}"));
        if (c.Connected) Pair(T("bringt dir gerade"), T($"{Earns(c):N0} $ pro Minute"));
        if (PerkOf(c, sim, c.Level) is var (perk, much)) Pair(perk, c.Connected && c.Lit ? much : T($"{much}, ruht gerade"));

        // Das nächste Level
        if (c.Ahead(sim) is { } next)
        {
            Line();
            rows.Add(new(DetailPanel.Kind.Title, NextLevel(c)));
            Pair(T("mehr Strom"), next.MoreEveningKw > next.MoreKw ? T($"{Units.Power(next.MoreKw)}, abends {Units.Power(next.MoreEveningKw)}") : Units.Power(next.MoreKw));
            if (next.MoreCoal > 0) Pair(T("mehr Kohle"), Units.Rate(next.MoreCoal));
            Pair(T("zahlt einmalig"), sim.ProbesForLevel(c) is > 0 and var probes ? T($"etwa {next.Once:N0} $ und {probes} Proben") : T($"etwa {next.Once:N0} $"));
            Pair(T("zahlt auf Dauer mehr"), T($"bis {next.MorePerMinute:N0} $ pro Minute"));
            if (PerkOf(c, sim, next.Level) is var (word, then)) Pair(word, then);
            Line();
        }
        Pair(FullyBuilt(c), Units.Power(c.PeakKw));
        if (c.WantsCoal && !c.Built) Pair(T("Kohle bis dahin"), T($"höchstens {Units.Rate(c.CoalNeedAtPeak)}")); // fertig gebaut braucht sie keine mehr
        if (c.Contract is { } deal) { Pair(T("Vertrag"), Units.Filled(deal.SuppliedKw, deal.Kw, power: true)); rows.Add(new(DetailPanel.Kind.Button, T("Vertrag"), Press: () => OpenContract(c))); }
        rows.Add(new(DetailPanel.Kind.Button, T("Verlauf"), Press: () => OpenOverview(Overview.Page.Cities)));
    }

    /// <summary>So lange bleibt ein Satz mindestens stehen, in Ticks.</summary>
    const int Steady = 3 * World.TicksPerSecond;
    (City? City, bool Wired, string? Stopped, string? Hint, long Since, long Seen) _cityNews;

    /// <summary>
    /// Was klemmt und was man dazu wissen muss. Geht die Kohle aus, flackert der Strom mehrmals in der Sekunde. Dann bleibt der ernstere Satz stehen,
    /// sonst spränge das ganze Fenster hin und her.
    /// </summary>
    (string? Stopped, string? Hint) Say(City c, World w)
    {
        static int Weight(string? stopped, string? hint) => (stopped != null ? 2 : 0) + (hint != null ? 1 : 0);
        var (stopped, hint) = (Stopped(c, w), Hint(c, w));
        bool open = _cityNews.City == c && _cityNews.Wired == c.Connected && w.Tick - _cityNews.Seen is >= 0 and < World.TicksPerSecond; // das Fenster war eben schon da
        if (open && Weight(stopped, hint) < Weight(_cityNews.Stopped, _cityNews.Hint) && w.Tick - _cityNews.Since < Steady) _cityNews = _cityNews with { Seen = w.Tick };
        else _cityNews = (c, c.Connected, stopped, hint, w.Tick, w.Tick);
        return (_cityNews.Stopped, _cityNews.Hint);
    }

    /// <summary>Was wirklich klemmt, als Satz in Orange. Sonst null.</summary>
    static string? Stopped(City c, World w) => c.Limit switch
    {
        _ when !c.Connected => c.Built ? T("Es kommt kein Kabel mehr an.") : T("Es kommt noch kein Kabel an."),
        _ when !c.Lit => (c.CableShort ? T("Mehr Strom passt nicht durch die Kabel zu ihr. ") : "") + Lacks(c.DemandKw - c.SuppliedKw, c.ShortAtEvening, w.WaitsForDeals(c)),
        CityLimit.NoCoal => T("Es fehlt Kohle, sie kommt per Band."),
        CityLimit.Soot => T($"Ein Kraftwerk mit Schornstein steht zu nah, näher als {Units.Length(c.SmokeRadius)}."),
        _ => null,
    };

    /// <summary>Was man dazu noch wissen muss, ganz ruhig. Null, wenn die Zeile über dem Balken schon alles sagt.</summary>
    static string? Hint(City c, World w)
    {
        if (c.Ahead(w) is not { } next || c.Connected && !c.Lit) return null;
        int spare = w.SpareByDayKw(c);
        string more = Units.AtLeast(next.LacksKw), free = Units.Power(spare);
        bool night = spare < c.NetSpareKw; // gerade ist mehr frei, aber nur bis zum Morgen
        string? missing = next.LacksKw == 0 ? null : c.Type.ReservePercent > 0 ? T($"Für Level {next.Level} sind {more} mehr nötig, die Reserve mitgezählt.") : T($"Für Level {next.Level} sind {more} mehr nötig.");
        switch (c.Limit)
        {
            case CityLimit.NoCable:
                if (spare == 0) return null;
                if (missing != null) return night ? T($"Tagsüber sind {free} frei. {missing}") : T($"Frei sind {free}. {missing}");
                int far = c.LevelWith(spare); // gerechnet mit dem Tag, abends kann es trotzdem knapp werden
                if (spare >= c.PeakKw && far == c.MaxLevel) return T("Für die ganze Stadt ist genug Strom frei.");
                return night ? T($"Tagsüber sind {free} frei, das reicht bis Level {far}.") : c.PeakKw > c.GoalKw ? T($"Frei sind {free}, das reicht tagsüber bis Level {far}.") : T($"Frei sind {free}, das reicht bis Level {far}.");
            case CityLimit.NoCoal or CityLimit.Soot: return missing;
            case CityLimit.NoWind: return w.Burners.Count == 0 ? T("Über Flauten hinweg reicht der Wind nicht für mehr.") : w.Turbines.Count == 0 ? T("Es kommt nicht genug Öl nach, um noch mehr zu versorgen.") : T("Auf Dauer reicht der Strom nicht für mehr, weder aus Wind noch aus Öl.");
            case CityLimit.NoNight: return T("Durch die Nacht reicht der Strom nicht für mehr. Es fehlen Speicher, oder die Sonne füllt sie am Tag nicht.");
            case CityLimit.NoReserve: return c.SpareKw >= c.NeededReserveKw ? T($"Sie will {Units.Power(c.NeededReserveKw)} Reserve. Gerade ist weniger frei, auf Dauer reicht es.") : T($"Sie will {Units.Power(c.NeededReserveKw)} Reserve, frei sind {Units.Power(c.SpareKw)}.");
            case CityLimit.NoSpare when w.WaitsForOthers(c): return T("Dieselben Minen versorgen noch andere Kraftwerke, und dort füllt sich der Bunker nicht.");
            case CityLimit.NoSpare when c.WaitsForBunker: return T("Sie baut weiter, sobald im Bunker am Kraftwerk mehr Kohle liegt.");
            case CityLimit.NoSpare when missing == null: return c.LoadPercent > 100 ? T("Abends ist für sie kein Strom mehr frei, tagsüber schon.") : T("Gerade ist für sie kein Strom mehr frei, auf Dauer schon.");
            case CityLimit.NoSpare: return c.CableShort ? T("Mehr Strom passt nicht durch die Kabel zu ihr. ") + missing : null;
        }
        // Sie wächst
        if (missing != null)
        {
            if (c.GrowsToKw <= c.DayKw) return T("Auf Dauer ist für sie kein Strom mehr frei. ").Trim(); // sie baut noch mit Strom, für den bald die Kohle fehlt
            string till = Units.Power(c.GrowsToKw);
            return c.LoadPercent == 100 ? T($"Sie wächst noch bis {till}.") : T($"Sie wächst noch bis {till} tagsüber.");
        }
        int faster = Math.Max(1, c.ActiveSites) * c.ReservePerSite - c.ReserveKw;
        return c.ActiveSites < CityRules.MaxSites && c.HasFreeLot && faster > 0 ? T($"Mit {Units.Power(faster)} mehr freiem Strom wächst sie schneller.") : null;
    }

    void OpenContract(City c)
    {
        if (!_contracts.Visible) ToggleContracts();
        _contracts.Pick(c);
    }
}
