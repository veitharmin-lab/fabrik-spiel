namespace Fabrik.Sim;

/// <summary>
/// Sieht einen Spielstand durch, bevor daraus eine Welt wird. Ist er beschädigt, soll das Laden ihn ablehnen und nicht das Spiel Minuten später
/// abstürzen oder hängen bleiben. Geprüft wird nur, was wirklich etwas kaputt macht: Nummern in Listen, Stellen auf der Karte, Zähler, bis zu denen jemand zählt.
/// </summary>
static class SaveCheck
{
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok, string what) { if (!ok) throw new InvalidDataException($"Der Spielstand ist beschädigt: {what}"); }
    static void In(long n, long from, long to, string what) { if (n < from || n > to) throw new InvalidDataException($"Der Spielstand ist beschädigt: {what} {n}"); }
    static void Known<T>(T value, string what) where T : struct, Enum => Need(Enum.IsDefined(value), $"{what} {value}");

    internal static void Check(SaveGame.Data d)
    {
        In(d.Version, SaveGame.OldestVersion, SaveGame.Version, "Format"); // auch in ruhenden Regionen, die sind für sich gepackt
        Need(d is { Poles: not null, Mills: not null, Bar: not null, Cities: not null, Research: not null, Parts: not null, Regions: not null, Sight: not null }, "es fehlt ein Teil");
        In(d.Width, 1, 4096, "Breite"); In(d.Height, 1, 4096, "Höhe"); In(d.Tick, 0, long.MaxValue / 1000, "Zeit");
        void At(int x, int y, EntityKind kind) { int size = World.SizeOf(kind); if (x < 0 || y < 0 || x > d.Width - size || y > d.Height - size) throw new InvalidDataException($"Der Spielstand ist beschädigt: {kind} auf {x}, {y}"); }
        void Stand(double x, double y, string who, int off) => Need(x >= -off && y >= -off && x <= d.Width + off && y <= d.Height + off, $"{who} steht bei {x}, {y}");

        // Bei einem Rohr steht statt der Richtung, zu welchen Seiten es offen ist
        void Turn(int dir, EntityKind kind) { if (kind == EntityKind.Pipe) Need(dir is >= 0 and <= PipeRules.Any or PipeRules.Bridge, $"Rohr {dir}"); else Known((Dir)dir, "Richtung"); }

        In(d.Levels.Length, World.UpgradeCount, World.UpgradeCount, "Zahl der Upgrades"); for (int i = 0; i < d.Levels.Length; i++) In(d.Levels[i], 0, UpgradeRules.MostOf((Upgrade)i), "Upgrade der Stufe");
        In(d.HelperLevel, 0, CrewRules.Helpers.Length, "Gehilfen der Stufe"); Need(d.Helpers.Length <= (d.HelperLevel == 0 ? 0 : 1000), "zu viele Gehilfen");
        foreach (var h in d.Helpers) Stand(h[0], h[1], "Gehilfe", 1000);
        Stand(d.Player.X, d.Player.Y, "Figur", 1); if (d.Post is { } post) Stand(post[0], post[1], "Post", 1000); // Gehilfen fliegen, auch ein Stück neben der Karte
        foreach (var o in d.Orders) { Known(o.Type, "Auftrag"); Known(o.Kind, "Gebäude"); Turn((int)o.Dir, o.Kind); At(o.X, o.Y, o.Kind); }

        foreach (var b in d.Belts)
        {
            Known(b.Dir, "Richtung"); At(b.X, b.Y, EntityKind.Belt);
            foreach (var i in b.Items) { Known(i.Type, "Teil"); Known(i.From, "Richtung"); In(i.Pos, 0, Belt.Length, "Teil liegt bei"); }
        }
        void Items(SaveGame.ItemData[] items, int most, int from, int to)
        {
            In(items.Length, 0, most, "Teile auf einem Feld:");
            foreach (var i in items) { Known(i.Type, "Teil"); Known(i.From, "Richtung"); In(i.Pos, from, to, "Teil liegt bei"); to = i.Pos; } // das vorderste zuerst
        }
        foreach (var s in d.Junctions?.Splitters ?? [])
        {
            Known(s.Dir, "Richtung"); At(s.X, s.Y, EntityKind.Splitter); In(s.Turns.Length, 0, PartRules.ItemTypes, "Waren:"); foreach (int t in s.Turns) In(t, 0, Splitter.Ways - 1, "Ausgang"); In(s.Out.Length, Splitter.Ways, Splitter.Ways, "Ausgänge:"); In(s.Rates.Length, Splitter.Ways + 1, Splitter.Ways + 1, "Messwerte:");
            Items(s.In, SplitterLane.Capacity, 0, Splitter.Middle - 1); foreach (var lane in s.Out) Items(lane, SplitterLane.Capacity, Splitter.Middle, Belt.Length - 1);
        }
        foreach (var c in d.Junctions?.Crossings ?? [])
        {
            Known(c.Dir, "Richtung"); At(c.X, c.Y, EntityKind.Crossing); In(c.Rates.Length, 2, 2, "Messwerte:");
            Items(c.Over, Belt.Capacity, 0, Belt.Length); Items(c.Under, Belt.Capacity, 0, Belt.Length);
        }
        foreach (var m in d.Miners) { Known(m.Dir, "Richtung"); At(m.X, m.Y, EntityKind.Miner); }
        foreach (var p in d.Plants) { Need(PlantSpec.Is(p.Kind), $"Kraftwerk {p.Kind}"); Known(p.Dir, "Richtung"); Known(p.Fuel, "Brennstoff"); At(p.X, p.Y, p.Kind); In(p.Press, 0, Plant.FullSteam, "Dampfdruck von"); In(p.LoadKw, 0, 1_000_000, "Last von"); In(p.WaterKw, 0, int.MaxValue / 8, "Wasser für"); In(p.Thirst, 0, 10_000, "Wasserrest"); In(p.Lately, 0, 1_000_000, "Wasserbedarf"); In(p.Before, 0, 1_000_000, "Wasserbedarf"); Need(!(p.Dry && d.Wet), "Kraftwerk ohne Wasseranschluss"); }
        foreach (var m in d.Mills) { Known(m.Dir, "Richtung"); At(m.X, m.Y, EntityKind.Mill); }
        foreach (var c in d.Cables) At(c[0], c[1], EntityKind.Cable);
        foreach (var p in d.Poles) At(p[0], p[1], EntityKind.Pole);
        foreach (var l in d.Research.Labs) At(l[0], l[1], EntityKind.Lab);
        Known(d.Research.Mode, "Labore");
        Known(d.Sight.Rule, "Sicht"); foreach (var s in d.Sight.Ran) At(s[0], s[1], EntityKind.Cable);
        if (d.Research.Perks is { } perks) { In(perks.Length, 2, 2, "Vorteile der Städte:"); foreach (int n in perks) In(n, 0, 1000, "Vorteil einer Stadt"); }
        foreach (var k in d.Bar) Known(k, "Leiste");
        foreach (var plan in d.Blueprints ?? []) foreach (var p in plan) { Known((EntityKind)p[0], "Bauplan"); Turn(p[3], (EntityKind)p[0]); In(p[1], -4096, 4096, "Bauplan bei"); In(p[2], -4096, 4096, "Bauplan bei"); }

        foreach (var m in d.Parts.Works)
        {
            Need(WorksSpec.Of(m.Kind) != null, $"Fabrik {m.Kind}"); Known(m.Dir, "Richtung"); At(m.X, m.Y, m.Kind);
            In(m.Done, 0, WorksSpec.Of(m.Kind)!.Recipes[Math.Clamp(m.Making, 0, WorksSpec.Of(m.Kind)!.Recipes.Length - 1)].Steps, "Arbeitsschritt");
        }
        foreach (var t in d.Parts.Turbines) { Need((EntityKind)t[0] is EntityKind.Turbine or EntityKind.Turbine2, "Windrad"); At(t[1], t[2], (EntityKind)t[0]); }
        foreach (var b in d.Parts.Batteries) At(b.X, b.Y, EntityKind.Battery);
        if (d.Energies is { } sun)
        {
            foreach (var m in sun.Modules) At(m[0], m[1], EntityKind.Module);
            foreach (var i in sun.Inverters) At(i[0], i[1], EntityKind.Inverter);
            foreach (var s in sun.Sand) At(s.X, s.Y, EntityKind.SandStore);
            foreach (var m in sun.Mirrors) At(m[0], m[1], EntityKind.Mirror);
            foreach (var t in sun.Towers) At(t[0], t[1], EntityKind.SunTower);
        }
        if (d.Energies?.Oil is { } oil)
        {
            void Piped(int kind, int x, int y, int dir, params EntityKind[] of) { Need(Array.IndexOf(of, (EntityKind)kind) >= 0, $"Öl {kind}"); Known((Dir)dir, "Richtung"); At(x, y, (EntityKind)kind); }
            foreach (var p in oil.Pipes) { At(p[0], p[1], EntityKind.Pipe); Turn(p[2], EntityKind.Pipe); }
            foreach (var t in oil.Tanks) At(t[0], t[1], EntityKind.Tank);
            foreach (var p in oil.Pumps) { Piped((int)EntityKind.Pump, p[0], p[1], p[2], EntityKind.Pump); In(p[3], 0, 1_000_000_000, "Pumpe mit"); }
            foreach (var b in oil.Burners) { Piped(b[0], b[1], b[2], b[3], EntityKind.OilPlant, EntityKind.MotorHall); In(b[4], 0, 1_000_000_000, "Feuer"); In(b[5], 0, 1_000_000_000, "Leistung"); }
            foreach (var o in oil.Refiners) Piped(o[0], o[1], o[2], o[3], EntityKind.Column, EntityKind.Coker);
            foreach (var i in oil.Injectors) Piped((int)EntityKind.Injector, i[0], i[1], i[2], EntityKind.Injector);
            foreach (var p in oil.Water?.Pumps ?? []) { Need(p.Length == 6, "eine Wasserpumpe ist nicht vollständig"); Piped(p[0], p[1], p[2], p[3], EntityKind.WellPump, EntityKind.ShorePump); }
            foreach (var b in oil.Water?.Boosters ?? []) { Need(b.Length == 6, "eine Druckstation ist nicht vollständig"); Piped(b[5], b[0], b[1], b[2], EntityKind.Booster, EntityKind.Purifier); }
            foreach (var n in oil.Nets) In(n[1], 0, long.MaxValue / 1000, "Leitung mit");
            foreach (long gone in oil.Rest) In(gone, 0, long.MaxValue / 1000, "Öl gezählt");
        }

        In(d.Cities.Length, 1, 100, "Zahl der Städte:");
        foreach (var c in d.Cities)
        {
            const int Most = 100_000_000; // kW, zusammen passen die Städte damit noch in eine Zahl
            In(c.GoalKw, 1, Most, "Bedarf einer Stadt");
            if (c.Layout is { } l) { In(l.Width, 1, d.Width, "Breite einer Stadt"); In(l.Height, 1, d.Height, "Höhe einer Stadt"); In(l.X, 0, d.Width - l.Width, "Stadt bei"); In(l.Y, 0, d.Height - l.Height, "Stadt bei"); }
            if (c.Deal?.Contract is { } v) { In(v[0], 0, Most, "Vertrag über"); In(v[1], 0, 1_000_000, "Vertrag zu"); }
        }
        var firm = d.Regions;
        Need(d.Rivals != null || d.Realm?.Boards is not [{ }, ..], "die Konkurrenten im Land fehlen");
        int places = d.Realm?.Boards is [{ } land, ..] ? land.Places.Length : int.MaxValue; // eine Region ohne Karte darüber bekommt ihren Platz erst nach der Reise
        In(firm.Active, 0, places - 1, "Region"); var seen = new HashSet<int> { firm.Active };
        const long Plenty = long.MaxValue / 1_000_000;
        int measured = 6 + Enum.GetValues<PowerClass>().Length; In(firm.Now.Length, measured, measured, "Region merkt sich"); In(firm.Now[3], 0, Plenty, "Fernleitung der Region mit"); In(firm.Now[5], 0, Plenty, "Fernleitung der Region mit");
        foreach (var m in firm.DayMinutes) { In(m[0], 0, World.DayTicks / World.TicksPerSecond / 60 - 1, "Minute des Tages"); foreach (long n in m.Skip(5)) In(n, 0, Plenty, "Strom einer Minute mit"); }
        foreach (long n in firm.Now.Skip(6)) In(n, 0, Plenty, "Strom der Region mit");
        foreach (var r in firm.Idle)
        {
            In(r.Place, 0, places - 1, "Region"); Need(seen.Add(r.Place), "eine Region gibt es zweimal"); In(r.Probes.Length, 0, Enum.GetValues<Probe>().Length, "Proben"); Need(r.Packed != null && r.Biome != null, "eine Region ist leer");
            if (Regions.Opened(r.Packed) is { } resting) Check(resting); // nach alten Regeln gepackt käme man sonst nie wieder hin, ohne dass es jemand sagt
            foreach (int n in r.Probes) In(n, 0, 1_000_000, "Proben");
            foreach (long n in new[] { r.DaySurplus, r.DaySent, r.DayRoom }) In(n, 0, Plenty, "Strom einer Region");
        }
        if (firm.Export is not { } line) return;
        if (line.Station is { } g) { Known((Dir)g[2], "Richtung"); At(g[0], g[1], EntityKind.GridStation); }
        foreach (var t in line.Towers) At(t[0], t[1], EntityKind.GridTower);
        In(line.WantKw, 0, int.MaxValue / 8, "Fernleitung mit"); In(line.Finale.Length, 5, 5, "Abschlussaufgabe");
        if (line.Offered is { } offered) { In(offered.Length, 3, 3, "Angebot ans Land:"); In(offered[0], 0, int.MaxValue / 8, "Angebot ans Land mit"); In(offered[1], 0, int.MaxValue / 8, "Angebot ans Land mit"); In(offered[2], 0, long.MaxValue / 1000, "Angebot ans Land bei Schritt"); }
    }
}
