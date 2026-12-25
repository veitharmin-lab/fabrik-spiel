namespace Fabrik.Sim;

/// <summary>
/// Sieht einen Spielstand durch, bevor daraus eine Welt wird. Ist er beschädigt, soll das Laden ihn ablehnen und nicht das Spiel Minuten später
/// abstürzen oder hängen bleiben. Geprüft wird nur, was wirklich etwas kaputt macht: Nummern in Listen, Stellen auf der Karte, Zähler, bis zu denen jemand zählt.
/// </summary>
static class SaveCheck
{
    /// <summary>Mehr Geld, Zeit oder Strom kommt in keinem Spiel zusammen, und hundertmal so viel passt noch in eine Zahl.</summary>
    const long Much = 10_000_000_000_000_000;

    static void Need(bool ok, string what) { if (!ok) throw new InvalidDataException($"Der Spielstand ist beschädigt: {what}"); }
    static void In(long n, long from, long to, string what) { if (n < from || n > to) throw new InvalidDataException($"Der Spielstand ist beschädigt: {what} {n}"); }
    static void Known<T>(T value, string what) where T : struct, Enum => Need(Enum.IsDefined(value), $"{what} {value}");

    internal static void Check(SaveGame.Data d)
    {
        In(d.Width, 1, 4096, "Breite"); In(d.Height, 1, 4096, "Höhe"); In(d.Tick, 0, Much, "Zeit");
        void At(int x, int y, EntityKind kind) { int size = World.SizeOf(kind); if (x < 0 || y < 0 || x > d.Width - size || y > d.Height - size) throw new InvalidDataException($"Der Spielstand ist beschädigt: {kind} auf {x}, {y}"); }
        void Stand(double x, double y, string who) => Need(x >= 0 && y >= 0 && x <= d.Width && y <= d.Height, $"{who} steht bei {x}, {y}");

        Need(d.Levels.Length <= World.UpgradeCount, "Upgrades"); foreach (int level in d.Levels) In(level, 0, World.MaxUpgradeLevel, "Upgrade der Stufe");
        In(d.HelperLevel, 0, CrewRules.Helpers.Length, "Gehilfen der Stufe"); Need(d.Helpers.Length <= 1000, "zu viele Gehilfen");
        foreach (var h in d.Helpers) Stand(h[0], h[1], "Gehilfe");
        Stand(d.Player.X, d.Player.Y, "Figur"); if (d.Post is { } post) Stand(post[0], post[1], "Post");
        foreach (var o in d.Orders) { Known(o.Type, "Auftrag"); Known(o.Kind, "Gebäude"); Known(o.Dir, "Richtung"); At(o.X, o.Y, o.Kind); }

        foreach (var b in d.Belts)
        {
            Known(b.Dir, "Richtung"); At(b.X, b.Y, EntityKind.Belt); Marks(b.Rate);
            foreach (var i in b.Items) { Known(i.Type, "Teil"); Known(i.From, "Richtung"); In(i.Pos, 0, Belt.Length, "Teil liegt bei"); }
        }
        foreach (var m in d.Miners) { Known(m.Dir, "Richtung"); At(m.X, m.Y, EntityKind.Miner); Marks(m.Rate); }
        foreach (var p in d.Plants) { Need(p.Kind is EntityKind.Plant or EntityKind.Plant2, $"Kraftwerk {p.Kind}"); Known(p.Dir, "Richtung"); Known(p.Fuel, "Brennstoff"); At(p.X, p.Y, p.Kind); }
        foreach (var m in d.Mills ?? []) { Known(m.Dir, "Richtung"); At(m.X, m.Y, EntityKind.Mill); Marks(m.Rate); }
        foreach (var c in d.Cables) At(c[0], c[1], EntityKind.Cable);
        foreach (var p in d.Poles ?? []) At(p[0], p[1], EntityKind.Pole);
        foreach (var l in d.Research?.Labs ?? []) At(l[0], l[1], EntityKind.Lab);
        if (d.Research is { } study) Known(study.Mode, "Labore");
        foreach (var k in d.Bar ?? []) Known(k, "Leiste");
        foreach (var plan in d.Blueprints ?? []) foreach (var p in plan) { Known((EntityKind)p[0], "Bauplan"); Known((Dir)p[3], "Richtung"); In(p[1], -4096, 4096, "Bauplan bei"); In(p[2], -4096, 4096, "Bauplan bei"); }

        if (d.Parts is { } parts)
        {
            foreach (var m in parts.Works)
            {
                Need(WorksSpec.Of(m.Kind) != null, $"Fabrik {m.Kind}"); Known(m.Dir, "Richtung"); At(m.X, m.Y, m.Kind); Marks(m.Rate);
                In(m.Done, 0, WorksSpec.Of(m.Kind)!.Recipes[Math.Clamp(m.Making, 0, WorksSpec.Of(m.Kind)!.Recipes.Length - 1)].Steps, "Arbeitsschritt");
            }
            foreach (var t in parts.Turbines) { Need((EntityKind)t[0] is EntityKind.Turbine or EntityKind.Turbine2, "Windrad"); At(t[1], t[2], (EntityKind)t[0]); }
            foreach (var b in parts.Batteries) At(b.X, b.Y, EntityKind.Battery);
        }
        if (d.Energies is { } sun)
        {
            foreach (var m in sun.Modules) At(m[0], m[1], EntityKind.Module);
            foreach (var i in sun.Inverters) At(i[0], i[1], EntityKind.Inverter);
            foreach (var s in sun.Sand) At(s.X, s.Y, EntityKind.SandStore);
            foreach (var m in sun.Mirrors) At(m[0], m[1], EntityKind.Mirror);
            foreach (var t in sun.Towers) At(t[0], t[1], EntityKind.SunTower);
        }

        Need(d.Cities is not { Length: 0 or > 100 }, "Zahl der Städte");
        foreach (var c in d.Cities ?? [])
        {
            const int Most = 100_000_000; // kW, zusammen passen die Städte damit noch in eine Zahl
            In(c.GoalKw, 1, Most, "Bedarf einer Stadt"); Marks(c.Rate);
            if (c.Deal?.Contract is { } v) { In(v[0], 0, Most, "Vertrag über"); In(v[1], 0, 1_000_000, "Vertrag zu"); }
        }
        if (d.Regions is not { } firm) return;
        int places = d.Realm?.Boards is [{ } land, ..] ? land.Places.Length : int.MaxValue; // eine Region ohne Karte darüber bekommt ihren Platz erst nach der Reise
        In(firm.Active, 0, places - 1, "Region"); var seen = new HashSet<int> { firm.Active };
        In(firm.Now.Length, 4, 5, "Region merkt sich"); foreach (long n in firm.Now) In(n, -Much, Much, "Region hat");
        foreach (var m in firm.DayMinutes ?? []) { In(m[0], 0, World.DayTicks / World.TicksPerSecond / 60 - 1, "Minute des Tages"); foreach (long n in m) In(n, -Much, Much, "Minute mit"); }
        foreach (var r in firm.Idle)
        {
            In(r.Place, 0, places - 1, "Region"); Need(seen.Add(r.Place), "eine Region gibt es zweimal"); In(r.Probes.Length, 0, Enum.GetValues<Probe>().Length, "Proben"); Need(r.Packed != null && r.Biome != null, "eine Region ist leer");
            foreach (int n in r.Probes) In(n, 0, 1_000_000, "Proben");
            foreach (long n in new[] { r.DayMoney, r.DayStudy, r.DaySurplus, r.RestMoney, r.RestStudy, r.Coal }) In(n, -Much, Much, "Region bringt");
        }
        if (firm.Export is not { } line) return;
        if (line.Station is { } g) { Known((Dir)g[2], "Richtung"); At(g[0], g[1], EntityKind.GridStation); }
        foreach (var t in line.Towers) At(t[0], t[1], EntityKind.GridTower);
        In(line.WantKw, 0, int.MaxValue / 8, "Fernleitung mit"); In(line.Finale.Length, 5, 5, "Abschlussaufgabe");
        void Marks(long[]? rate) { foreach (long t in rate ?? []) In(t, -Much, Much, "Messpunkt"); }
    }
}
