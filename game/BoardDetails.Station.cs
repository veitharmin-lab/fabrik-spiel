using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Tafel zu Werken, Speichern, Leitungen und Rohren.
public partial class BoardDetails
{
    // ---- Kurz ----

    TipCard.Content TipFor(Station s) => new(s.Spec.Name, s switch
    {
        { Spec.IsStore: true } => s.Load > 0 ? $"gibt {BoardText.Mw(s.Load)} ab" : s.Taken > 0 ? $"lädt mit {BoardText.Mw(s.Taken)}" : $"{Percent((double)s.Stock / Math.Max(1, Board.StoreRoom(s)))} gefüllt",
        { Kind: StationKind.Hub } => "",
        { Kind: StationKind.SpacePort } => Board.Satellites == 1 ? "ein Satellit" : $"{Board.Satellites} Satelliten",
        { Kind: StationKind.Institute } => $"verbraucht {BoardText.Mw(s.Taken)}",
        { Kind: StationKind.GasWell } => $"fördert {BoardText.Mw(WellFlow(s))}",
        { Kind: StationKind.OilRig } => TanksFull ? "die Tanks sind voll" : $"fördert {BoardText.Mw(Board.RigMw(s))}",
        { Kind: StationKind.Fusion, Lit: false } => s.Heat >= 0 ? $"zündet, {IgnitedPercent(s)} %" : "nicht gezündet",
        _ => $"liefert {BoardText.Mw(s.Load)}",
    });

    TipCard.Content TipFor(Line l) => l.Kind == LineKind.Pipe ? new("Gasrohr", BoardText.Mw(PipeOf(l.A).Flow))
        : new("Leitung", l.OutUntil > Board.Now ? "ausgefallen" : BoardText.Mw(Math.Abs(l.Flow), LimitOf(l)));

    // ---- Werke ----

    /// <summary>Höchste Stufe, die für dieses Werk schon erforscht ist. Die einzige Stelle, die danach fragt.</summary>
    int LevelCap(Station s) => Board.LevelCap(s.Kind);
    /// <summary>Welche Forschung den Ausbau freigibt.</summary>
    static string First(RealmTech? tech) => tech is { } t ? $"\nErst erforschen: {RealmTree.Of(t).Name}" : "";
    /// <summary>Forschungspunkte pro Minute aus so viel Strom.</summary>
    double PointsPerMinute(int mw) => mw * 60.0 * Board.StudyPercent / 100 / RealmResearchRules.EnergyPerPoint(Board.Spec.Layer);

    void Fill(Station s)
    {
        var spec = s.Spec;
        Head($"ebene_{spec.Id}", spec.Name, spec.Levels > 1 ? $"Stufe {s.Level} von {spec.Levels}" : spec.Tip);
        Rule();
        int peak = Board.PeakMw(s);
        if ((spec.IsStore || s.Kind == StationKind.Institute) && Trouble(s) is { } apart) Note(apart);
        if (spec.IsStore) StoreRows(s, peak);
        else if (s.Kind == StationKind.Fusion && !s.Lit) FusionRows(s);
        else if (spec.MakesPower)
        {
            if (Trouble(s) is { } trouble) Note(trouble);
            Bar(s.Load, peak);
            Pair("liefert gerade", BoardText.Mw(s.Load, peak));
            if (spec.Merit == Merit.Weather && s.Kind != StationKind.Receiver || s.Kind == StationKind.Hydro) Pair("im Schnitt", BoardText.Mw(Board.MeanMw(s)));
        }
        SpecialRows(s, peak);
        if (s.Kind == StationKind.Coal && Board.CanConvert(s))
        {
            Rule();
            Offer("umbau", "Das Feld ist leer", "Das alte Werk kann Wärme speichern.", "Zum Wärmespeicher umbauen", Ui.Realm.PriceAfterParts(StationKind.HeatStore, Board.ConvertCost(s)), null, () => Ui.Send(CommandType.BoardAct, s.Cell, (int)Realm.Act.Convert));
        }
        else if (s.Level < spec.Levels && (s.Kind != StationKind.Institute || Ui.Realm.Research.Left(Board.Spec.Layer)))
        {
            Rule();
            int next = s.Level + 1;
            bool locked = next > LevelCap(s);
            Offer("ausbau", $"Ausbauen auf Stufe {next}", Effect(s, next) + (locked ? First(RealmTree.NeededFor(Board.Spec.Layer, s.Spec.Group, next)) : ""), "Ausbauen", Ui.Realm.PriceAfterParts(s.Kind, Board.CostOf(s.Kind, next)), locked ? "noch nicht erforscht" : null, () => Ui.Send(CommandType.BoardUpgrade, s.Cell));
        }
        Rule();
        var (cash, parts) = Ui.Realm.RefundAfterParts(Board, s);
        Price("abriss", "Abreißen", $"bringt {BoardText.Money(cash)}{(parts.Any(n => n > 0) ? " und Teile" : "")}", () => Ui.Send(CommandType.BoardRemove, s.Cell));
    }

    string Effect(Station s, int level)
    {
        string most = BoardText.Mw(Board.PeakMw(s.Kind, level));
        if (s.Spec.IsStore) return $"{most}, hält gleich lang";
        if (s.Kind == StationKind.Hydro) return $"bis {most}, aber nicht mehr Wasser";
        if (s.Kind == StationKind.Institute) return $"nutzt bis {most}, bis {PointsPerMinute(Board.PeakMw(s.Kind, level)):0.#} Punkte pro Minute";
        return s.Spec.Merit == Merit.Weather && s.Kind != StationKind.Receiver ? $"bis {most}, im Schnitt {BoardText.Mw((double)Board.MeanMw(s) * StationSpec.LevelPercent[level] / StationSpec.LevelPercent[s.Level])}" : $"bis {most}";
    }

    /// <summary>Warum ein Werk gar nichts liefern kann.</summary>
    string? Trouble(Station s)
    {
        if (!Board.Lines.Any(l => l.Kind == LineKind.Power && (l.A == s.Cell || l.B == s.Cell))) return "Noch ohne Leitung";
        return s.Kind switch
        {
            StationKind.Nuclear when s.Rest > 0 => $"Steht noch still für {BoardText.Time(s.Rest)}",
            // Das merkt man sonst erst, wenn es dunkel ist
            StationKind.Nuclear when s.Unsold > 10 => $"Zu wenig Abnehmer, steht in {60 - s.Unsold} s still",
            StationKind.Fusion when s.Lit && s.Unsold > 10 => $"Zu wenig Abnehmer, geht in {60 - s.Unsold} s aus",
            StationKind.Coal when Board.CoalNear(s.Cell) == null && !Board.CanConvert(s) => "Das Kohlefeld ist leer",
            StationKind.Gas when PipeOf(s.Cell).Wells.Count == 0 => "Noch ohne Rohr vom Gasfeld",
            StationKind.Gas when PipeOf(s.Cell).Room == 0 => "Das Gasfeld ist leer",
            StationKind.Oil when Board.OilStock == 0 => "Kein Öl in den Tanks",
            StationKind.Receiver when Board.Satellites == 0 => "Noch kein Satellit am Himmel",
            StationKind.Receiver when Board.SatellitesLed == 0 => "Ohne Weltraumbahnhof steuert niemand die Satelliten",
            StationKind.Receiver when Board.SkyAt(Board.Now) < Board.SkyMw * 0.95 => "Sonnensturm, die Satelliten schützen sich",
            _ => null,
        };
    }

    /// <summary>Was es nur bei diesem Werk gibt.</summary>
    void SpecialRows(Station s, int peak)
    {
        int near = Board.NeighbourPercent(s.Kind, s.Cell);
        switch (s.Kind)
        {
            case StationKind.Wind: Pair("Nachbarn im Wind", near == 100 ? "keine" : $"nehmen {100 - near} %"); break;
            case StationKind.Solar: Pair("Bonus durch Nachbarn", near == 100 ? "keiner" : $"+{near - 100} %"); break;
            case StationKind.Algae: Pair("gewachsen", Percent(s.Stock / 1e6)); if (Board.Spec.Layer != Layer.Planet) Pair("Bonus durch Abgase", near == 100 ? "keiner" : $"+{near - 100} %"); break;
            case StationKind.Updraft: Pair("freie Fläche rundum", near == 100 ? "alles frei" : $"{near} %"); break;
            case StationKind.Coal: if (Board.CoalNear(s.Cell) is { } coal) FieldRows(coal, Board.Stations.Where(o => o.Kind == StationKind.Coal && Board.CoalNear(o.Cell) == coal).Sum(o => o.Load)); break;
            case StationKind.Gas:
            {
                var pipe = PipeOf(s.Cell);
                if (pipe.Wells.Count == 0) break;
                Pair("Gas im Rohr", BoardText.Mw(pipe.Flow, pipe.Room));
                break;
            }
            case StationKind.GasWell:
            {
                int flow = WellFlow(s);
                if (Board.Map.FieldOn(s.Cell) is { Empty: true }) { Note("Das Gasfeld ist leer"); break; }
                if (PipeOf(s.Cell).Plants == 0) Note("Noch ohne Rohr zu einem Gaskraftwerk");
                Bar(flow, peak);
                Pair("geht durch das Rohr", BoardText.Mw(flow, Board.WellMw(s)));
                if (Board.Map.FieldOn(s.Cell) is { } gas) FieldRows(gas, Board.Stations.Where(o => o.Kind == StationKind.GasWell && Board.Map.FieldOn(o.Cell) == gas).Sum(WellFlow));
                break;
            }
            case StationKind.OilRig:
            {
                int flow = Board.RigMw(s); bool empty = Board.Map.FieldOn(s.Cell) is { Empty: true };
                if (empty) Note("Das Ölfeld ist leer");
                else if (TanksFull) Pair("fördert höchstens", BoardText.Mw(flow));
                else { Bar(flow, peak); Pair("fördert gerade", BoardText.Mw(flow, peak)); }
                Pair("alle Tanks zusammen", $"{Percent((double)Board.OilStock / Math.Max(1, Board.OilRoom))} voll");
                if (!empty && Board.Map.FieldOn(s.Cell) is { } oil) FieldRows(oil, 0);
                break;
            }
            case StationKind.Oil: Pair("alle Tanks zusammen", $"{Percent((double)Board.OilStock / Math.Max(1, Board.OilRoom))} voll"); break;
            case StationKind.Geo: if (Board.Map.FieldOn(s.Cell) is { } heat) Pair("Wärme im Boden", $"{heat.Percent} %"); break;
            case StationKind.Waste: if (Board.TownNear(s.Cell) is { } town) Pair("Müll aus", town.Name); break;
            case StationKind.Hydro:
                Pair("im Stausee", Percent((double)s.Stock / Math.Max(1, Board.LakeRoom(s))));
                Pair("der Fluss bringt", BoardText.Mw(Board.Inflow(s)));
                break;
            case StationKind.Receiver: if (Board.Satellites > 0) Pair("alle Satelliten zusammen", BoardText.Mw(Board.SkyAt(Board.Now))); break;
            case StationKind.Hub:
                var ends = Board.Lines.Where(l => l.Kind == LineKind.Power && (l.A == s.Cell || l.B == s.Cell)).ToList();
                Pair("Leitungen", $"{ends.Count}");
                Pair("es fließt hindurch", BoardText.Mw(ends.Sum(l => (long)Math.Abs(l.Flow)) / 2));
                break;
            case StationKind.Institute:
                if (!Ui.Realm.Research.Left(Board.Spec.Layer)) { Note("Hier ist alles erforscht"); break; }
                Bar(s.Taken, peak);
                Pair("verbraucht", BoardText.Mw(s.Taken, peak));
                Pair("Punkte pro Minute", $"{PointsPerMinute(s.Taken):0.#}");
                Labs();
                break;
            case StationKind.SpacePort: PortRows(); break;
        }
    }

    /// <summary>Dann steht die Förderung still, bis wieder Öl verbrannt wird.</summary>
    bool TanksFull => Board.OilStock * 100 >= Board.OilRoom * 99;

    void FieldRows(Field f, int perSecond)
    {
        Pair("noch im Feld", Percent((double)f.Left / f.Max));
        if (perSecond > 0) Pair("reicht noch", Lasts(f.Left * 100.0 / perSecond / Math.Max(1, Board.FieldUse)));
    }

    // ---- Speicher ----

    void StoreRows(Station s, int peak)
    {
        long room = Math.Max(1, Board.StoreRoom(s)); int back = s.Taken * s.Spec.Efficiency / 100;
        Note("Vorrat");
        Bar(s.Stock, room);
        Pair("gefüllt", Percent((double)s.Stock / room));
        if (s.Load > 0) { Pair("gibt gerade ab", BoardText.Mw(s.Load, peak)); Pair("reicht noch", Lasts((double)s.Stock / s.Load)); }
        else if (back > 0 && s.Stock < room) { Pair("lädt gerade mit", BoardText.Mw(s.Taken, peak)); Pair("voll in", Lasts((double)(room - s.Stock) / back)); }
        else { Pair("gibt höchstens ab", BoardText.Mw(peak)); Pair("reicht voll für", Lasts((double)room / peak)); }
    }

    // ---- Fusion ----

    static int IgnitedPercent(Station s) => Math.Clamp(s.Heat * 100 / 60, 0, 100); // bei 60 brennt sie

    void FusionRows(Station s)
    {
        int need = Board.IgnitionMw(s); bool on = s.Heat >= 0;
        if (Trouble(s) is { } trouble) Note(trouble);
        Bar(on ? s.Taken : Math.Min(need, SpareFor(s)), need);
        Pair("zum Zünden nötig", BoardText.Mw(need));
        Pair(on ? "bekommt gerade" : "dafür gerade frei", BoardText.Mw(on ? s.Taken : SpareFor(s)));
        Price("zuenden", on ? "Zünden abbrechen" : "Zünden", on ? $"{IgnitedPercent(s)} %" : Board.IgniteSpeed > 1 ? $"{60 / Board.IgniteSpeed} s lang" : "eine Minute lang", () => Ui.Send(CommandType.BoardAct, s.Cell, (int)Realm.Act.Ignite));
    }

    /// <summary>
    /// Strom, der gerade übrig ist und auch bis hierher durchkommt. Beim Zünden wird nicht geladen, und die Speicher helfen mit.
    /// Volle Leitungen lassen nichts mehr durch, deshalb wird gesucht, wie viel auf allen Wegen zusammen noch passt.
    /// </summary>
    internal long SpareFor(Station fusion)
    {
        const int all = -1, sky = -2; // davor liegen alle Quellen, und alle Empfangsstationen teilen sich einen Himmel
        var room = new Dictionary<int, Dictionary<int, long>>();
        void Way(int a, int b, long there, long back)
        {
            foreach (var (from, to, mw) in new[] { (a, b, there), (b, a, back) })
            {
                if (!room.TryGetValue(from, out var ways)) room[from] = ways = new();
                ways[to] = ways.GetValueOrDefault(to) + Math.Max(0, mw);
            }
        }
        long load = 0;
        foreach (var s in Board.Stations)
        {
            long spare = s.Kind == StationKind.Gas ? Math.Min(s.Can, PipeOf(s.Cell).Room) - s.Load : s.Spec.MakesPower ? s.Can - s.Load : 0;
            if (s.Spec.IsStore || s.Kind == StationKind.Institute && Board.Labs == LabMode.Rest) spare = Math.Max(0, spare) + s.Taken;
            if (s.Kind == StationKind.Receiver) load += s.Load;
            if (spare > 0) Way(s.Kind == StationKind.Receiver ? sky : all, s.Cell, spare, 0);
        }
        Way(all, sky, Board.SkyAt(Board.Now) - load, 0);
        foreach (var p in Board.Places) Way(all, p.Cell, Math.Max(0, (p.Own ? p.OfferMw : 0) - p.TakenMw) + Math.Max(0, Board.CopyMw(p) - p.CopyLoad), 0);
        foreach (var l in Board.Lines) if (l.Kind == LineKind.Power) Way(l.A, l.B, l.Limit - l.Flow, l.Limit + l.Flow);
        long found = 0;
        for (int tries = 0; tries < 500; tries++)
        {
            // Kürzester Weg, auf dem noch etwas passt
            var from = new Dictionary<int, int> { [all] = all }; var next = new Queue<int>([all]);
            while (next.TryDequeue(out int at) && !from.ContainsKey(fusion.Cell)) foreach (var (to, mw) in room.GetValueOrDefault(at) ?? []) if (mw > 0 && from.TryAdd(to, at)) next.Enqueue(to);
            if (!from.ContainsKey(fusion.Cell)) break;
            long fits = long.MaxValue;
            for (int c = fusion.Cell; c != all; c = from[c]) fits = Math.Min(fits, room[from[c]][c]);
            for (int c = fusion.Cell; c != all; c = from[c]) { room[from[c]][c] -= fits; room[c][from[c]] = room[c].GetValueOrDefault(from[c]) + fits; }
            found += fits;
        }
        return found;
    }

    // ---- Weltraumbahnhof ----

    void PortRows()
    {
        int room = Board.SatelliteRoom;
        Pair("Satelliten", $"{Board.Satellites} von {room}");
        Pair("alle zusammen", BoardText.Mw(Board.SkyAt(Board.Now)));
        Pair("Empfang reicht für", BoardText.Mw(Board.Stations.Where(o => o.Kind == StationKind.Receiver).Sum(o => (long)Board.PeakMw(o))));
        Rule();
        double left = (Board.LaunchDone - Board.Now) / (double)World.TicksPerSecond;
        string? why = Board.LaunchDone > 0 ? $"noch {BoardText.Time(Math.Max(0, left))}" : Board.Satellites >= room ? "kein Platz mehr" : null;
        int cell = ((Station)Ui.Selected!).Cell;
        Offer("start", "Nächster Satellit", $"bringt {BoardText.Mw((double)Board.SatelliteMw * Board.Spec.Scale * (100 + Board.PowerBonus[(int)StationGroup.Tech]) / 100)}", "Satellit starten", Ui.Realm.LaunchAfterParts(Board), why, () => Ui.Send(CommandType.BoardAct, cell, (int)Realm.Act.Launch));
    }

    // ---- Institute ----

    /// <summary>Gilt für alle Institute dieser Ebene, wie in der Fabrik für alle Labore.</summary>
    void Labs()
    {
        var research = Ui.Realm.Research; var layer = Board.Spec.Layer;
        Rule();
        Note("Strom für alle Institute");
        foreach (var (mode, word) in new[] { (LabMode.Rest, "Übriger"), (LabMode.First, "Vorrang"), (LabMode.Off, "Aus") })
            _rows.Add(new(DetailPanel.Kind.Button, word, At: research.ModeOf(layer) == mode ? 2 : 1, Press: () => { Ui.Sim.Do(CommandType.BoardResearch, (int)mode, 1, c: (int)layer); _again = true; }));
        if (Tight < 2) Text(research.ModeOf(layer) switch { LabMode.Rest => "Sie nehmen nur, was sonst keiner braucht.", LabMode.First => "Sie gehen vor. Den Orten kann Strom fehlen.", _ => "Alle Institute stehen still." });
        if (Research != null) { Rule(); _rows.Add(new(DetailPanel.Kind.Button, "Forschung", Press: Research)); }
    }

    // ---- Leitungen und Rohre ----

    void Fill(Line l)
    {
        bool pipe = l.Kind == LineKind.Pipe;
        Head(pipe ? "zeichen_rohr" : "zeichen_kabel", pipe ? "Gasrohr" : "Leitung", $"{NameAt(l.A)} und {NameAt(l.B)}");
        Rule();
        if (pipe)
        {
            var net = PipeOf(l.A);
            Bar(net.Flow, net.Room);
            Pair("Gas im Rohr", BoardText.Mw(net.Flow, net.Room));
            Pair("Länge", BoardText.Km(Board, l.Length));
        }
        else
        {
            int flow = Math.Abs(l.Flow), most = LimitOf(l); bool dark = Board.Places.Any(p => p.Connected && !p.FullyLit);
            if (l.OutUntil > Board.Now) Note($"Ausgefallen, noch {BoardText.Time((l.OutUntil - Board.Now) / (double)World.TicksPerSecond)}", dark); // Orange nur, wenn wirklich jemandem Strom fehlt
            else if (BoardUi.IsFull(l)) Note("Die Leitung ist voll", dark);
            Bar(flow, most);
            Pair("Länge", BoardText.Km(Board, l.Length));
            Pair("trägt gerade", BoardText.Mw(flow, most));
            Pair("bräuchte abends", BoardText.Mw(l.EveningFlow));
            Pair("geht verloren", Loss(l, l.Level));
            if (l.Level < LineRules.Levels)
            {
                Rule();
                int next = l.Level + 1;
                bool locked = next > Board.LineCap;
                Offer("ausbau", $"Ausbauen auf Stufe {next}", $"bis {BoardText.Mw(BoardUi.MostOf(Board, next))}{(Loss(l, next) is var less && less != Loss(l, l.Level) ? $", verliert nur {less}" : "")}{(locked ? First(RealmTree.NeededForLine(Board.Spec.Layer, next)) : "")}", "Ausbauen", Ui.Realm.PriceAfterParts(l.Kind, Board.LineCost(l.Kind, l.A, l.B, next)), locked ? "noch nicht erforscht" : null, () => Ui.Send(CommandType.BoardUpgradeLine, l.A, l.B, l.Kind));
            }
        }
        Rule();
        Price("abriss", "Abreißen", "bringt nichts", () => Ui.Send(CommandType.BoardCut, l.A, l.B, l.Kind));
    }

    /// <summary>Was sie höchstens trägt. Der Rechenkern weiß es bei einer neuen Leitung erst nach der nächsten Sekunde.</summary>
    int LimitOf(Line l) => l.Limit > 0 ? l.Limit : BoardUi.MostOf(Board, l.Level);
    string Loss(Line l, int level) => $"{(double)LineRules.LossOf(level) * l.Length / 100 * Board.LossPercent / 100 / 10_000:0.#} %";
    string NameAt(int cell) => Board.StationAt(cell)?.Spec.Name ?? Board.PlaceAt(cell)?.Name ?? "";

    /// <summary>Alle Felder, die von hier aus über Leitungen oder Rohre zusammenhängen.</summary>
    HashSet<int> Reach(int from, LineKind kind)
    {
        var seen = new HashSet<int> { from };
        for (bool more = true; more;)
        {
            more = false;
            foreach (var l in Board.Lines) if (l.Kind == kind && seen.Contains(l.A) != seen.Contains(l.B)) { seen.Add(l.A); seen.Add(l.B); more = true; }
        }
        return seen;
    }

    /// <summary>Ein Rohrnetz: seine Bohrungen, was sie zusammen hergeben und was gerade hindurchgeht.</summary>
    (List<Station> Wells, int Plants, int Room, int Flow) PipeOf(int cell)
    {
        var all = Reach(cell, LineKind.Pipe).Select(Board.StationAt).Where(s => s != null).Select(s => s!).ToList();
        var wells = all.Where(s => s.Kind == StationKind.GasWell).ToList();
        return (wells, all.Count(s => s.Kind == StationKind.Gas), wells.Sum(Board.WellMw), all.Where(s => s.Kind == StationKind.Gas).Sum(s => s.Load));
    }
    /// <summary>Bohrungen am selben Rohr teilen sich die Arbeit nach dem, was sie können.</summary>
    int WellFlow(Station well) => PipeOf(well.Cell) is { Room: > 0 } pipe ? (int)((long)pipe.Flow * Board.WellMw(well) / pipe.Room) : 0;
}
